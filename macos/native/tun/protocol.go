// Rovunet's bounded TUN control protocol. No profile, command, path or raw
// Mihomo configuration can be supplied to the privileged service.
package main

import (
	"bytes"
	"encoding/binary"
	"encoding/json"
	"errors"
	"io"
	"net/netip"
	"path/filepath"
	"regexp"
	"strings"
	"unicode"
)

const version = "0.1.0-dev.7"
const socketPath = "/var/run/rovunet-tun/control.sock"
const policyPath = "/Library/PrivilegedHelperTools/org.rovunet.tun.policy.json"
const maxFrame = 16384

type request struct {
	Action        string
	SocksPort     int
	SocksUser     string
	SocksPassword string
	// Optional TUN routing policy. Absent booleans default to the safe value:
	// bypass LAN and DNS protection on, kill switch off.
	SplitApps     []string
	KillSwitch    bool
	BypassLan     *bool
	DnsProtection *bool
	Peers         []string
	WarpGateway   string
}
type reply struct {
	State     string
	Error     string
	Version   string
	Interface string
	IPv6      bool
	DNS       bool
	UDP       bool
}
type workerRequest struct {
	Proxy request
	Base  string
}

var token = regexp.MustCompile(`^[0-9a-f]{64}$`)
var interfaceName = regexp.MustCompile(`^[a-z][a-z0-9]{1,14}[0-9]$`)

func (r request) bypassLan() bool     { return r.BypassLan == nil || *r.BypassLan }
func (r request) dnsProtection() bool { return r.DnsProtection == nil || *r.DnsProtection }

// Aether v2.5.0, aether/src/prober.rs MASQUE IPv4 pools. Only one
// validated endpoint may be excluded. Never pass a range to the kernel.
func allowedWarpGateway(addr netip.Addr) bool {
	if !addr.Is4() {
		return false
	}
	b := addr.As4()
	switch {
	case b[0] == 162 && b[1] == 159:
		switch b[2] {
		case 36, 46, 192, 193, 195, 196, 197, 198, 199, 204:
			return true
		}
	case b[0] == 188 && b[1] == 114 && b[2] >= 96 && b[2] <= 99:
		return true
	case b[0] == 172 && b[1] == 65 && b[2] == 251:
		return true
	}
	return false
}
func (r request) validate() error {
	if r.Action == "status" || r.Action == "stop" || r.Action == "recover" {
		// The managed client always serialises the safe defaults; only a
		// non-default policy on a non-start action is rejected.
		if r.WarpGateway != "" || r.SocksPort != 0 || r.SocksUser != "" || r.SocksPassword != "" || len(r.SplitApps) != 0 || r.KillSwitch || len(r.Peers) != 0 ||
			(r.BypassLan != nil && !*r.BypassLan) || (r.DnsProtection != nil && !*r.DnsProtection) {
			return errors.New("MAC_TUN_INVALID_REQUEST")
		}
		return nil
	}
	if r.Action != "start" || r.SocksPort < 1 || r.SocksPort > 65535 || !token.MatchString(r.SocksUser) || !token.MatchString(r.SocksPassword) {
		return errors.New("MAC_TUN_INVALID_REQUEST")
	}
	if len(r.SplitApps) > 64 {
		return errors.New("MAC_TUN_INVALID_REQUEST")
	}
	for _, app := range r.SplitApps {
		if len(app) == 0 || len(app) > 128 || strings.ContainsAny(app, ",\r\n\x00") {
			return errors.New("MAC_TUN_INVALID_REQUEST")
		}
		for _, c := range app {
			if unicode.IsControl(c) {
				return errors.New("MAC_TUN_INVALID_REQUEST")
			}
		}
	}
	if r.WarpGateway != "" {
		addr, e := netip.ParseAddr(r.WarpGateway)
		if e != nil || !allowedWarpGateway(addr) || len(r.Peers) != 1 || r.Peers[0] != r.WarpGateway {
			return errors.New("MAC_TUN_INVALID_REQUEST")
		}
	}
	if len(r.Peers) > 16 {
		return errors.New("MAC_TUN_INVALID_REQUEST")
	}
	for _, text := range r.Peers {
		ip, e := netip.ParseAddr(text)
		if e != nil || ip.IsLoopback() || ip.IsUnspecified() || ip.IsMulticast() || ip.IsLinkLocalUnicast() || ip.Zone() != "" {
			return errors.New("MAC_TUN_INVALID_REQUEST")
		}
	}
	// A kill switch without tunnel DNS would block name resolution entirely,
	// and without endpoint permits it would block the tunnel's own uplink.
	if r.KillSwitch && (!r.dnsProtection() || len(r.Peers) == 0) {
		return errors.New("MAC_TUN_INVALID_REQUEST")
	}
	return nil
}
func readFrame(r io.Reader, value any) error {
	var header [4]byte
	if _, e := io.ReadFull(r, header[:]); e != nil {
		return e
	}
	size := binary.LittleEndian.Uint32(header[:])
	if size == 0 || size > maxFrame {
		return errors.New("MAC_TUN_INVALID_REQUEST")
	}
	body := make([]byte, size)
	if _, e := io.ReadFull(r, body); e != nil {
		return e
	}
	// Reject duplicate properties, including differently cased aliases.
	decoder := json.NewDecoder(bytes.NewReader(body))
	start, e := decoder.Token()
	if e != nil || start != json.Delim('{') {
		return errors.New("MAC_TUN_INVALID_REQUEST")
	}
	seen := map[string]bool{}
	for decoder.More() {
		key, e := decoder.Token()
		if e != nil {
			return e
		}
		name, ok := key.(string)
		if !ok || seen[strings.ToLower(name)] {
			return errors.New("MAC_TUN_INVALID_REQUEST")
		}
		seen[strings.ToLower(name)] = true
		var discard json.RawMessage
		if e = decoder.Decode(&discard); e != nil {
			return e
		}
	}
	if _, e = decoder.Token(); e != nil {
		return e
	}
	if decoder.Decode(new(any)) != io.EOF {
		return errors.New("MAC_TUN_INVALID_REQUEST")
	}
	decoder = json.NewDecoder(bytes.NewReader(body))
	decoder.DisallowUnknownFields()
	return decoder.Decode(value)
}
func writeFrame(w io.Writer, value any) error {
	data, e := json.Marshal(value)
	if e != nil || len(data) > maxFrame {
		return errors.New("MAC_TUN_INVALID_REQUEST")
	}
	var h [4]byte
	binary.LittleEndian.PutUint32(h[:], uint32(len(data)))
	if _, e = w.Write(h[:]); e != nil {
		return e
	}
	_, e = w.Write(data)
	return e
}
func appBase(clientPath string) (string, error) {
	clean := filepath.Clean(clientPath)
	suffix := filepath.Join("Contents", "MacOS", "engines", "rovunet-tun")
	if !filepath.IsAbs(clean) || !strings.HasSuffix(clean, suffix) || strings.ContainsAny(clean, ",\r\n\x00") || len(clean) > 2048 {
		return "", errors.New("MAC_TUN_APP_PATH_INVALID")
	}
	return filepath.Dir(filepath.Dir(clean)), nil
}
func enginePaths(base string) []string {
	names := []string{"xray", "aether", "naive", "rovunet-transports", "rovunet-extra", "rovunet-awg", "rovunet-openvpn", "slipstream-client", "tor/tor", "tor/pluggable_transports/lyrebird"}
	out := []string{}
	for _, name := range names {
		path := filepath.Join(base, "engines", name)
		// The kernel reports the executable's physical path. The packaged
		// managed-runtime layout links these engines out of MacOS.
		packagedPath := filepath.Join(filepath.Dir(base), "Resources", "runtime", "engines", name)
		if resolved, err := filepath.EvalSymlinks(path); err == nil && resolved == packagedPath {
			path = resolved
		}
		out = append(out, filepath.ToSlash(path))
	}
	return out
}
