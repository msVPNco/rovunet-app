// Additive overlay in the pinned Mihomo outbound package. No OS TUN is opened.
package outbound

import (
	"context"
	"encoding/hex"
	"errors"
	"net/netip"
	"strconv"
	"strings"
	"time"

	awg3 "github.com/metacubex/amneziawg-go/device"
	awg1 "github.com/metacubex/amneziawg-go/device_v1"
	C "github.com/metacubex/mihomo/constant"
	wg "github.com/metacubex/wireguard-go/device"
)

// The configuration parser adds its finalizer wrapper, which intentionally
// exposes only the generic adapter interface. Unwrap it inside its own package.
func RovunetHandshakeAdapter(proxy C.ProxyAdapter) C.ProxyAdapter {
	if wrapped, ok := proxy.(*autoCloseProxyAdapter); ok {
		return wrapped.ProxyAdapter
	}
	return proxy
}

// Diagnostic transport phase only. This is not TUIC authentication acceptance;
// the ordinary quick path still requires a matching response inside TUIC.
func (t *Tuic) RovunetQuicHandshake(ctx context.Context) error {
	c, err := t.dial(ctx)
	if err != nil {
		return err
	}
	defer c.CloseWithError(0, "")
	select {
	case <-c.HandshakeComplete():
		return nil
	case <-c.Context().Done():
		return context.Cause(c.Context())
	case <-ctx.Done():
		return ctx.Err()
	}
}

// HY2's offer completes the TLS + HTTP/3 authentication exchange before returning
// a lazy stream. No destination request or HTTPS payload is written to that stream.
func (h *Hysteria2) RovunetHandshake(ctx context.Context) error {
	c, err := h.DialContext(ctx, &C.Metadata{NetWork: C.TCP, DstIP: netip.MustParseAddr("1.1.1.1"), DstPort: 53})
	if err != nil {
		return err
	}
	return c.Close()
}

// A local listener or initialized userspace device is not success. Trigger the
// actual Noise handshake and require the newly-created peer's handshake receipt.
func (w *WireGuard) RovunetHandshake(ctx context.Context) error {
	if err := w.init(ctx); err != nil {
		return err
	}
	peerOption := w.option.WireGuardPeerOption
	if len(w.option.Peers) > 0 {
		if len(w.option.Peers) != 1 {
			return errors.New("unsupported peers")
		}
		peerOption = w.option.Peers[0]
	}
	key, err := hex.DecodeString(peerOption.PublicKey)
	if err != nil || len(key) != 32 {
		return errors.New("invalid peer")
	}
	w.deviceMutex.Lock()
	device := w.device
	w.deviceMutex.Unlock()
	// init starts the virtual-device event loop; its EventUp may still be queued.
	// Bring the userspace device up synchronously before sending a control packet.
	if up, ok := device.(interface{ Up() error }); ok {
		if err = up.Up(); err != nil {
			return err
		}
	}
	switch d := device.(type) {
	case *wg.Device:
		var pk wg.NoisePublicKey
		copy(pk[:], key)
		p := d.LookupPeer(pk)
		if p == nil {
			return errors.New("peer missing")
		}
		err = p.SendHandshakeInitiation(false)
	case *awg1.Device:
		var pk awg1.NoisePublicKey
		copy(pk[:], key)
		p := d.LookupPeer(pk)
		if p == nil {
			return errors.New("peer missing")
		}
		err = p.SendHandshakeInitiation(false)
	case *awg3.Device:
		var pk awg3.NoisePublicKey
		copy(pk[:], key)
		p := d.LookupPeer(pk)
		if p == nil {
			return errors.New("peer missing")
		}
		err = p.SendHandshakeInitiation(false)
	default:
		return errors.New("unsupported device")
	}
	if err != nil {
		return err
	}
	getter, ok := device.(interface{ IpcGet() (string, error) })
	if !ok {
		return errors.New("receipt unavailable")
	}
	ticker := time.NewTicker(15 * time.Millisecond)
	defer ticker.Stop()
	for {
		state, err := getter.IpcGet()
		if err != nil {
			return err
		}
		for _, line := range strings.Split(state, "\n") {
			if strings.HasPrefix(line, "last_handshake_time_sec=") {
				n, _ := strconv.ParseInt(strings.TrimPrefix(line, "last_handshake_time_sec="), 10, 64)
				if n > 0 {
					return nil
				}
			}
		}
		select {
		case <-ctx.Done():
			return ctx.Err()
		case <-ticker.C:
		}
	}
}
