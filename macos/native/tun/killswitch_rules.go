package main

import (
	"errors"
	"net/netip"
	"strings"
)

// Kill switch anchor. Rules live in a dedicated pf anchor so the user's own
// ruleset is untouched apart from one managed anchor reference.
const (
	killSwitchAnchor = "org.rovunet.killswitch"
	killSwitchFile   = "/etc/pf.anchors/org.rovunet.killswitch"
	pfConfFile       = "/etc/pf.conf"
	pfConfMarker     = "# Rovunet kill switch anchor (managed)"
)

// killSwitchRules builds the anchor body. Permits are narrow and explicit:
// loopback, the tunnel interface, DHCP/NDP, the pinned endpoint addresses and
// (when bypass LAN is on) on-link private ranges. Everything else is blocked.
func killSwitchRules(tunInterface string, bypassLan bool, peers []string) (string, error) {
	if !interfaceName.MatchString(tunInterface) {
		return "", errors.New("MAC_TUN_KILL_SWITCH_FAILED")
	}
	var b strings.Builder
	b.WriteString("# Rovunet kill switch (generated; do not edit)\n")
	b.WriteString("pass quick on lo0 all\n")
	b.WriteString("pass quick on " + tunInterface + " all\n")
	b.WriteString("pass quick proto udp from any port 68 to any port 67\n")
	b.WriteString("pass quick proto udp from any port 546 to any port 547\n")
	for _, text := range peers {
		ip, e := netip.ParseAddr(text)
		if e != nil || ip.IsLoopback() || ip.IsUnspecified() || ip.IsMulticast() || ip.Zone() != "" {
			return "", errors.New("MAC_TUN_KILL_SWITCH_FAILED")
		}
		b.WriteString("pass quick to " + ip.String() + " keep state\n")
	}
	if bypassLan {
		for _, cidr := range lanCIDRs {
			b.WriteString("pass quick to " + cidr + " keep state\n")
		}
	}
	b.WriteString("block quick all\n")
	return b.String(), nil
}
