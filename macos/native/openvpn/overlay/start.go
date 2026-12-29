// Compiled only into the OpenVPN adapter, never into Rovunet's TUN service.
package outbound

import (
	"context"
	"errors"

	C "github.com/metacubex/mihomo/constant"
)

// Run the pinned adapter's own handshake before exposing the SOCKS listener.
// Set constraints exactly once, before the adapter becomes visible to traffic.
func RovunetStartOpenVPN(ctx context.Context, proxy C.ProxyAdapter, name string, requireServer bool, minTLS string) error {
	if wrapped, ok := proxy.(*autoCloseProxyAdapter); ok {
		proxy = wrapped.ProxyAdapter
	}
	client, ok := proxy.(*OpenVPN)
	if !ok {
		return errors.New("expected OpenVPN adapter")
	}
	client.config.RovunetName = name
	client.config.RovunetRequireServer = requireServer
	client.config.RovunetMinTLS = minTLS
	_, _, err := client.run(ctx)
	return err
}
