// Rovunet's bounded .ovpn document reader. It accepts the directives the
// pinned Mihomo OpenVPN client implements and refuses everything else, so a
// profile can never select a script, plugin, file path or alternate loader.
package main

import (
	"errors"
	"net/netip"
	"strconv"
	"strings"
)

const (
	maxDocument = 1_000_000
	maxLine     = 8192
	maxLines    = 20000
	maxBlock    = 262144
)

// profileOptions is the subset handed to the pinned OpenVPN outbound.
type profileOptions struct {
	Server        string
	Port          int
	Proto         string
	Cipher        string
	DataCiphers   []string
	Fallback      string
	Auth          string
	CompLZO       string
	NoCompression bool
	RemoteProto   string
	VerifyName    string
	RequireServer bool
	MinTLS        string
	CA            string
	Cert          string
	Key           string
	TLSAuth       string
	TLSCrypt      string
	TLSCryptV2    string
	KeyDir        string
	Username      string
	Password      string
	Ping          int
	PingRestart   int
	MTU           int
	DNS           []string
}

func documentError(code string) error { return errors.New(code) }

// splitArgs tokenizes one directive line. Double quotes group a value and a
// backslash escapes the next character inside quotes, matching OpenVPN.
func splitArgs(line string) ([]string, error) {
	var out []string
	var current strings.Builder
	quoted, escaped, started := false, false, false
	for _, r := range line {
		switch {
		case escaped:
			current.WriteRune(r)
			escaped = false
			started = true
		case r == '\\' && quoted:
			escaped = true
		case r == '"':
			quoted = !quoted
			started = true
		case (r == ' ' || r == '\t') && !quoted:
			if started {
				out = append(out, current.String())
				current.Reset()
				started = false
			}
		default:
			current.WriteRune(r)
			started = true
		}
	}
	if quoted || escaped {
		return nil, documentError("OVPN_DOCUMENT_INVALID")
	}
	if started {
		out = append(out, current.String())
	}
	return out, nil
}

func parsePort(value string) (int, error) {
	port, err := strconv.Atoi(value)
	if err != nil || port < 1 || port > 65535 {
		return 0, documentError("OVPN_DOCUMENT_INVALID")
	}
	return port, nil
}

func parsePositive(value string, min, max int) (int, error) {
	number, err := strconv.Atoi(value)
	if err != nil || number < min || number > max {
		return 0, documentError("OVPN_DOCUMENT_INVALID")
	}
	return number, nil
}

func splitHostPort(value string) (string, int, error) {
	host, port := value, 1194
	if strings.HasPrefix(value, "[") {
		end := strings.Index(value, "]")
		if end < 0 {
			return "", 0, documentError("OVPN_DOCUMENT_INVALID")
		}
		host = value[1:end]
		rest := strings.TrimPrefix(value[end+1:], ":")
		if rest != "" {
			number, err := parsePort(rest)
			if err != nil {
				return "", 0, err
			}
			port = number
		}
	} else if strings.Count(value, ":") == 1 {
		parts := strings.SplitN(value, ":", 2)
		host = parts[0]
		number, err := parsePort(parts[1])
		if err != nil {
			return "", 0, err
		}
		port = number
	}
	host = strings.TrimSpace(host)
	if host == "" || strings.ContainsAny(host, " \t,\r\n/") || len(host) > 255 {
		return "", 0, documentError("OVPN_DOCUMENT_INVALID")
	}
	return host, port, nil
}

func normalizeProto(value string) (string, error) {
	switch strings.ToLower(strings.TrimSpace(value)) {
	case "udp", "udp4", "udp6":
		return "udp", nil
	case "tcp", "tcp4", "tcp6", "tcp-client", "tcp4-client", "tcp6-client":
		return "tcp", nil
	default:
		return "", documentError("OVPN_DIRECTIVE_UNSUPPORTED")
	}
}

func ipValue(value string) bool {
	_, err := netip.ParseAddr(value)
	return err == nil
}

// parseDocument reads one bounded client document. Only the first remote is
// used; additional remotes are accepted but not followed.
func parseDocument(document string) (*profileOptions, error) {
	if len(document) == 0 || len(document) > maxDocument || strings.ContainsRune(document, 0) {
		return nil, documentError("OVPN_DOCUMENT_INVALID")
	}
	options := &profileOptions{Proto: "udp", Port: 1194}
	seenBlock := map[string]bool{}
	lines := strings.Split(document, "\n")
	if len(lines) > maxLines {
		return nil, documentError("OVPN_DOCUMENT_INVALID")
	}
	for index := 0; index < len(lines); index++ {
		line := strings.TrimSuffix(strings.TrimSuffix(lines[index], "\r"), " ")
		if len(line) > maxLine {
			return nil, documentError("OVPN_DOCUMENT_INVALID")
		}
		trimmed := strings.TrimSpace(line)
		if trimmed == "" || strings.HasPrefix(trimmed, "#") || strings.HasPrefix(trimmed, ";") {
			continue
		}
		if strings.HasPrefix(trimmed, "<") && !strings.HasPrefix(trimmed, "</") {
			tag := strings.ToLower(strings.TrimSuffix(strings.TrimPrefix(trimmed, "<"), ">"))
			if strings.Contains(tag, "<") || strings.Contains(tag, " ") {
				return nil, documentError("OVPN_DIRECTIVE_UNSUPPORTED")
			}
			var body strings.Builder
			closed := false
			for index++; index < len(lines); index++ {
				next := strings.TrimSuffix(lines[index], "\r")
				if strings.TrimSpace(next) == "</"+tag+">" {
					closed = true
					break
				}
				if body.Len()+len(next) > maxBlock {
					return nil, documentError("OVPN_DOCUMENT_INVALID")
				}
				body.WriteString(next)
				body.WriteString("\n")
			}
			if !closed || seenBlock[tag] {
				return nil, documentError("OVPN_DOCUMENT_INVALID")
			}
			seenBlock[tag] = true
			if err := setBlock(options, tag, body.String()); err != nil {
				return nil, err
			}
			continue
		}
		if strings.HasPrefix(trimmed, "</") {
			return nil, documentError("OVPN_DOCUMENT_INVALID")
		}
		args, err := splitArgs(trimmed)
		if err != nil || len(args) == 0 {
			return nil, documentError("OVPN_DOCUMENT_INVALID")
		}
		if err := setDirective(options, strings.ToLower(args[0]), args[1:]); err != nil {
			return nil, err
		}
	}
	if options.RemoteProto != "" {
		options.Proto = options.RemoteProto
	}
	if options.NoCompression && options.CompLZO != "" {
		return nil, documentError("OVPN_DIRECTIVE_UNSUPPORTED")
	}
	if options.Server == "" {
		return nil, documentError("OVPN_REMOTE_REQUIRED")
	}
	if options.CA == "" {
		return nil, documentError("OVPN_CA_REQUIRED")
	}
	if options.Cert == "" && options.Key == "" && options.Username == "" {
		return nil, documentError("OVPN_CREDENTIALS_REQUIRED")
	}
	return options, nil
}

func setBlock(options *profileOptions, tag, body string) error {
	switch tag {
	case "ca":
		options.CA = body
	case "cert":
		options.Cert = body
	case "key":
		options.Key = body
	case "tls-auth":
		options.TLSAuth = body
	case "tls-crypt":
		options.TLSCrypt = body
	case "tls-crypt-v2":
		options.TLSCryptV2 = body
	case "auth-user-pass":
		lines := strings.Split(strings.TrimSpace(body), "\n")
		if len(lines) != 2 {
			return documentError("OVPN_CREDENTIALS_REQUIRED")
		}
		options.Username = strings.TrimSpace(lines[0])
		options.Password = strings.TrimSpace(lines[1])
		if options.Username == "" || options.Password == "" {
			return documentError("OVPN_CREDENTIALS_REQUIRED")
		}
	default:
		return documentError("OVPN_DIRECTIVE_UNSUPPORTED")
	}
	return nil
}

func setDirective(options *profileOptions, name string, args []string) error {
	// Directives that are harmless for a userspace client. Routing, adapter
	// setup and script hooks belong to the host and are not applied here.
	switch name {
	case "client", "pull", "tls-client", "nobind", "persist-key", "persist-tun",
		"auth-nocache", "remote-random", "resolv-retry", "explicit-exit-notify",
		"redirect-gateway", "route-nopull", "pull-filter", "block-outside-dns",
		"register-dns", "route-method", "route-delay", "reneg-sec", "sndbuf",
		"rcvbuf",
		"route", "route-ipv6", "topology", "float", "comp-noadapt", "setenv",
		"setenv-safe", "verb", "mute", "auth-retry",
		"persist-remote-ip", "tls-exit", "connect-retry", "connect-retry-max",
		"connect-timeout", "server-poll-timeout", "single-session", "ping-timer-rem":
		return nil
	case "allow-compression":
		// The panel explicitly forbids compression. Never silently enable it.
		if len(args) != 1 || args[0] != "no" {
			return documentError("OVPN_DIRECTIVE_UNSUPPORTED")
		}
		options.NoCompression = true
		return nil
	case "verify-x509-name":
		if len(args) != 2 || args[1] != "name" || args[0] == "" || len(args[0]) > 255 || options.VerifyName != "" {
			return documentError("OVPN_DIRECTIVE_UNSUPPORTED")
		}
		options.VerifyName = args[0]
		return nil
	case "remote-cert-tls":
		if len(args) != 1 || args[0] != "server" {
			return documentError("OVPN_DIRECTIVE_UNSUPPORTED")
		}
		options.RequireServer = true
		return nil
	case "remote-cert-eku":
		if len(args) != 1 || (args[0] != "TLS Web Server Authentication" && args[0] != "1.3.6.1.5.5.7.3.1") {
			return documentError("OVPN_DIRECTIVE_UNSUPPORTED")
		}
		options.RequireServer = true
		return nil
	case "tls-version-min":
		if len(args) != 1 || (args[0] != "1.2" && args[0] != "1.3") || options.MinTLS != "" {
			return documentError("OVPN_DIRECTIVE_UNSUPPORTED")
		}
		options.MinTLS = args[0]
		return nil
	case "mssfix":
		// Only meaningful for a kernel adapter; validated and not applied.
		if len(args) > 2 {
			return documentError("OVPN_DOCUMENT_INVALID")
		}
		for _, value := range args {
			if value == "mtu" {
				continue
			}
			if _, err := parsePositive(value, 1, 65535); err != nil {
				return err
			}
		}
		return nil
	case "dev":
		if len(args) != 1 {
			return documentError("OVPN_DOCUMENT_INVALID")
		}
		switch strings.ToLower(args[0]) {
		case "tun", "utun":
			return nil
		default:
			return documentError("OVPN_DIRECTIVE_UNSUPPORTED")
		}
	case "remote":
		if len(args) < 1 || len(args) > 3 {
			return documentError("OVPN_DOCUMENT_INVALID")
		}
		if options.Server != "" {
			return nil
		}
		host, port, err := splitHostPort(args[0])
		if err != nil {
			return err
		}
		if len(args) >= 2 {
			if port, err = parsePort(args[1]); err != nil {
				return err
			}
		}
		if len(args) == 3 {
			if options.RemoteProto, err = normalizeProto(args[2]); err != nil {
				return err
			}
		}
		options.Server, options.Port = host, port
		return nil
	case "proto":
		if len(args) != 1 {
			return documentError("OVPN_DOCUMENT_INVALID")
		}
		proto, err := normalizeProto(args[0])
		if err != nil {
			return err
		}
		options.Proto = proto
		return nil
	case "cipher":
		if len(args) != 1 || args[0] == "" || len(args[0]) > 64 {
			return documentError("OVPN_DOCUMENT_INVALID")
		}
		options.Cipher = args[0]
		return nil
	case "data-ciphers":
		if len(args) != 1 || args[0] == "" || len(args[0]) > 512 {
			return documentError("OVPN_DOCUMENT_INVALID")
		}
		options.DataCiphers = strings.Split(args[0], ":")
		return nil
	case "data-ciphers-fallback":
		if len(args) != 1 || args[0] == "" || len(args[0]) > 64 {
			return documentError("OVPN_DOCUMENT_INVALID")
		}
		options.Fallback = args[0]
		return nil
	case "auth":
		if len(args) != 1 || args[0] == "" || len(args[0]) > 32 {
			return documentError("OVPN_DOCUMENT_INVALID")
		}
		options.Auth = args[0]
		return nil
	case "comp-lzo":
		if len(args) > 1 {
			return documentError("OVPN_DOCUMENT_INVALID")
		}
		if len(args) == 1 && strings.ToLower(args[0]) == "no" {
			options.CompLZO = ""
			return nil
		}
		if len(args) == 1 && strings.ToLower(args[0]) != "yes" && strings.ToLower(args[0]) != "adaptive" {
			return documentError("OVPN_DIRECTIVE_UNSUPPORTED")
		}
		options.CompLZO = "yes"
		return nil
	case "key-direction":
		if len(args) != 1 || (args[0] != "0" && args[0] != "1") {
			return documentError("OVPN_DOCUMENT_INVALID")
		}
		options.KeyDir = args[0]
		return nil
	case "auth-user-pass":
		// A path here would be read by the client; only inline credentials are
		// accepted, and they arrive through <auth-user-pass>.
		if len(args) != 0 {
			return documentError("OVPN_DIRECTIVE_UNSUPPORTED")
		}
		return nil
	case "ping":
		if len(args) != 1 {
			return documentError("OVPN_DOCUMENT_INVALID")
		}
		value, err := parsePositive(args[0], 1, 86400)
		if err != nil {
			return err
		}
		options.Ping = value
		return nil
	case "ping-restart":
		if len(args) != 1 {
			return documentError("OVPN_DOCUMENT_INVALID")
		}
		value, err := parsePositive(args[0], 1, 604800)
		if err != nil {
			return err
		}
		options.PingRestart = value
		return nil
	case "keepalive":
		if len(args) != 2 {
			return documentError("OVPN_DOCUMENT_INVALID")
		}
		ping, err := parsePositive(args[0], 1, 86400)
		if err != nil {
			return err
		}
		restart, err := parsePositive(args[1], 1, 604800)
		if err != nil {
			return err
		}
		options.Ping, options.PingRestart = ping, restart
		return nil
	case "tun-mtu", "mtu":
		if len(args) != 1 {
			return documentError("OVPN_DOCUMENT_INVALID")
		}
		value, err := parsePositive(args[0], 576, 9000)
		if err != nil {
			return err
		}
		options.MTU = value
		return nil
	case "dhcp-option":
		if len(args) == 2 && strings.EqualFold(args[0], "DNS") && ipValue(args[1]) {
			options.DNS = append(options.DNS, args[1])
		}
		return nil
	case "ca", "cert", "key", "tls-auth", "tls-crypt", "tls-crypt-v2":
		// Inline blocks carry these; a file path would be read by the engine.
		return documentError("OVPN_DIRECTIVE_UNSUPPORTED")
	default:
		return documentError("OVPN_DIRECTIVE_UNSUPPORTED")
	}
}
