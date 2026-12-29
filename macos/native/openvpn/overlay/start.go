// Compiled only into the OpenVPN adapter, never into Rovunet's TUN service.
package outbound

import (
	"context"
	"errors"
	"net"
	"net/netip"
	"sync/atomic"
	"time"

	"github.com/metacubex/mihomo/component/dialer"
	C "github.com/metacubex/mihomo/constant"
	ovpn "github.com/metacubex/mihomo/transport/openvpn"
)

// Bind only the OpenVPN control/data socket to the address and interface
// actually used by the authenticated preflight. Inner connections are still
// handled by the adapter's own IP stack.
type rovunetVPNPath struct {
	remote netip.AddrPort
	local  netip.Addr
}
type rovunetVPNDialer struct {
	C.Dialer
	path atomic.Pointer[rovunetVPNPath]
}

func (d *rovunetVPNDialer) DialContext(ctx context.Context, network, address string) (net.Conn, error) {
	if pinned := d.path.Load(); pinned != nil {
		address = pinned.remote.String()
	}
	conn, err := d.Dialer.DialContext(ctx, network, address)
	if err != nil {
		return nil, err
	}
	remote, e1 := netip.ParseAddrPort(conn.RemoteAddr().String())
	local, e2 := netip.ParseAddrPort(conn.LocalAddr().String())
	ip := remote.Addr().Unmap()
	if e1 != nil || e2 != nil || !ip.IsGlobalUnicast() || ip.Zone() != "" || remote.Port() == 0 {
		conn.Close()
		return nil, errors.New("invalid OpenVPN peer")
	}
	seen := rovunetVPNPath{netip.AddrPortFrom(ip, remote.Port()), local.Addr().Unmap()}
	d.path.CompareAndSwap(nil, &seen)
	if *d.path.Load() != seen {
		conn.Close()
		return nil, errors.New("OpenVPN path changed during lease")
	}
	return conn, nil
}

func (p rovunetVPNPath) uplink() (string, error) {
	devices, err := net.Interfaces()
	if err != nil {
		return "", err
	}
	for _, device := range devices {
		if device.Flags&net.FlagUp == 0 || device.Flags&net.FlagLoopback != 0 {
			continue
		}
		addresses, e := device.Addrs()
		if e != nil {
			continue
		}
		for _, address := range addresses {
			if prefix, e := netip.ParsePrefix(address.String()); e == nil && prefix.Addr().Unmap() == p.local {
				return device.Name, nil
			}
		}
	}
	return "", errors.New("OpenVPN uplink unavailable")
}

// macOS pf starts tracking TCP from SYN. The socket used to verify the
// endpoint before the rules are installed cannot safely carry traffic after
// activation. Close it, wait for the lease, and authenticate a new session
// with the same server, credentials and certificate constraints.
func RovunetStartOpenVPN(proxy C.ProxyAdapter, name string, requireServer bool, minTLS string, prepare func(netip.Addr) error) error {
	if wrapped, ok := proxy.(*autoCloseProxyAdapter); ok {
		proxy = wrapped.ProxyAdapter
	}
	client, ok := proxy.(*OpenVPN)
	if !ok {
		return errors.New("expected OpenVPN adapter")
	}
	start := func(c *OpenVPN) error {
		c.config.RovunetName = name
		c.config.RovunetRequireServer = requireServer
		c.config.RovunetMinTLS = minTLS
		ctx, cancel := context.WithTimeout(context.Background(), 20*time.Second)
		defer cancel()
		_, _, err := c.run(ctx)
		return err
	}
	if prepare == nil {
		return start(client)
	}
	// UDP has no SYN. Keep the original datagram session.
	if client.config.Proto != ovpn.ProtoTCP {
		d := &rovunetVPNDialer{Dialer: client.dialer}
		client.dialer = d
		if err := start(client); err != nil {
			return err
		}
		if path := d.path.Load(); path != nil {
			return prepare(path.remote.Addr())
		}
		return errors.New("OpenVPN peer unavailable")
	}
	probe, err := NewOpenVPN(*client.option)
	if err != nil {
		return err
	}
	d := &rovunetVPNDialer{Dialer: probe.dialer}
	probe.dialer = d
	err = start(probe)
	_ = probe.Close()
	if err != nil {
		return err
	}
	path := d.path.Load()
	if path == nil {
		return errors.New("OpenVPN peer unavailable")
	}
	device, err := path.uplink()
	if err != nil {
		return err
	}
	if err = prepare(path.remote.Addr()); err != nil {
		return err
	}
	// Never resolve the endpoint again through the TUN being established.
	pinned := &rovunetVPNDialer{Dialer: dialer.NewDialer(dialer.WithInterface(device))}
	pinned.path.Store(path)
	client.dialer = pinned
	return start(client)
}
