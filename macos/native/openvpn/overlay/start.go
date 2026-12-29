// Compiled only into the OpenVPN adapter, never into Rovunet's TUN service.
package outbound

import (
	"context"
	"errors"
	"net"
	"net/netip"
	"sync/atomic"

	C "github.com/metacubex/mihomo/constant"
)

// Capture the actual connected socket. The SOCKS bridge itself is loopback,
// and independently looking up the server could allow an unrelated DNS answer.
type rovunetVPNDialer struct {
	C.Dialer
	peer atomic.Pointer[netip.Addr]
}

func (d *rovunetVPNDialer) DialContext(ctx context.Context, network, address string) (net.Conn, error) {
	conn, err := d.Dialer.DialContext(ctx, network, address)
	if err != nil {
		return nil, err
	}
	remote, err := netip.ParseAddrPort(conn.RemoteAddr().String())
	ip := remote.Addr().Unmap()
	if err != nil || !ip.IsGlobalUnicast() || ip.Zone() != "" {
		conn.Close()
		return nil, errors.New("invalid OpenVPN peer")
	}
	d.peer.CompareAndSwap(nil, &ip)
	if *d.peer.Load() != ip {
		conn.Close()
		return nil, errors.New("OpenVPN peer changed during lease")
	}
	return conn, nil
}

// Run the pinned adapter's own handshake before exposing the SOCKS listener.
// Set constraints exactly once, before the adapter becomes visible to traffic.
// Never report the remote until TLS verification and OpenVPN setup succeeded.
func RovunetStartOpenVPN(ctx context.Context, proxy C.ProxyAdapter, name string, requireServer bool, minTLS string, needPeer bool) (netip.Addr, error) {
	if wrapped, ok := proxy.(*autoCloseProxyAdapter); ok {
		proxy = wrapped.ProxyAdapter
	}
	client, ok := proxy.(*OpenVPN)
	if !ok {
		return netip.Addr{}, errors.New("expected OpenVPN adapter")
	}
	client.config.RovunetName = name
	client.config.RovunetRequireServer = requireServer
	client.config.RovunetMinTLS = minTLS
	var dialer *rovunetVPNDialer
	if needPeer {
		dialer = &rovunetVPNDialer{Dialer: client.dialer}
		client.dialer = dialer
	}
	if _, _, err := client.run(ctx); err != nil {
		return netip.Addr{}, err
	}
	if dialer != nil {
		if peer := dialer.peer.Load(); peer != nil {
			return *peer, nil
		}
		return netip.Addr{}, errors.New("OpenVPN peer unavailable")
	}
	return netip.Addr{}, nil
}
