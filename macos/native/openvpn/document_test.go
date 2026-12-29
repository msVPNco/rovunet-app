package main

import (
	"strings"
	"testing"
)

const fixtureCA = "-----BEGIN CERTIFICATE-----\nfixture-ca\n-----END CERTIFICATE-----\n"
const fixtureCert = "-----BEGIN CERTIFICATE-----\nfixture-cert\n-----END CERTIFICATE-----\n"
const fixtureKey = "-----BEGIN PRIVATE KEY-----\nfixture-key\n-----END PRIVATE KEY-----\n"

func fullDocument(extra string) string {
	return "client\ndev tun\nproto udp\nremote vpn.example.invalid 1194\nnobind\npersist-key\npersist-tun\nverb 3\n" +
		"cipher AES-256-GCM\nauth SHA256\ncomp-lzo yes\nkey-direction 1\nkeepalive 10 60\n" + extra +
		"<ca>\n" + fixtureCA + "</ca>\n<cert>\n" + fixtureCert + "</cert>\n<key>\n" + fixtureKey + "</key>\n"
}

func TestFullDocument(t *testing.T) {
	options, err := parseDocument(fullDocument(""))
	if err != nil {
		t.Fatalf("unexpected error: %v", err)
	}
	if options.Server != "vpn.example.invalid" || options.Port != 1194 || options.Proto != "udp" {
		t.Fatalf("remote mismatch: %+v", options)
	}
	if options.Cipher != "AES-256-GCM" || options.Auth != "SHA256" || options.CompLZO != "yes" || options.KeyDir != "1" {
		t.Fatalf("crypto mismatch: %+v", options)
	}
	if options.Ping != 10 || options.PingRestart != 60 {
		t.Fatalf("keepalive mismatch: %+v", options)
	}
	if !strings.Contains(options.CA, "fixture-ca") || !strings.Contains(options.Cert, "fixture-cert") || !strings.Contains(options.Key, "fixture-key") {
		t.Fatalf("inline blocks missing: %+v", options)
	}
}

func TestRemoteDefaultsAndFirstWins(t *testing.T) {
	options, err := parseDocument("client\nremote first.example.invalid\nremote second.example.invalid 443\nproto tcp-client\n<ca>\n" + fixtureCA + "</ca>\n<cert>\n" + fixtureCert + "</cert>\n<key>\n" + fixtureKey + "</key>\n")
	if err != nil {
		t.Fatalf("unexpected error: %v", err)
	}
	if options.Server != "first.example.invalid" || options.Port != 1194 || options.Proto != "tcp" {
		t.Fatalf("first remote mismatch: %+v", options)
	}
}

func TestAuthUserPassInline(t *testing.T) {
	document := "client\nremote vpn.example.invalid 443\nproto tcp\n<ca>\n" + fixtureCA + "</ca>\n<auth-user-pass>\nuser@example.invalid\nsecret\n</auth-user-pass>\n"
	options, err := parseDocument(document)
	if err != nil {
		t.Fatalf("unexpected error: %v", err)
	}
	if options.Username != "user@example.invalid" || options.Password != "secret" {
		t.Fatalf("credentials mismatch: %+v", options)
	}
}

func TestTLSCryptV2(t *testing.T) {
	block := "-----BEGIN OpenVPN tls-crypt-v2 client key-----\nfixture\n-----END OpenVPN tls-crypt-v2 client key-----\n"
	options, err := parseDocument("client\nremote vpn.example.invalid\n<ca>\n" + fixtureCA + "</ca>\n<cert>\n" + fixtureCert + "</cert>\n<key>\n" + fixtureKey + "</key>\n<tls-crypt-v2>\n" + block + "</tls-crypt-v2>\n")
	if err != nil {
		t.Fatalf("unexpected error: %v", err)
	}
	if !strings.Contains(options.TLSCryptV2, "fixture") {
		t.Fatalf("tls-crypt-v2 missing: %+v", options)
	}
}

func TestRejectedDocuments(t *testing.T) {
	base := "client\nremote vpn.example.invalid\n<ca>\n" + fixtureCA + "</ca>\n<cert>\n" + fixtureCert + "</cert>\n<key>\n" + fixtureKey + "</key>\n"
	cases := map[string]string{
		"up-script":       base + "up /bin/sh\n",
		"down-script":     base + "down /tmp/x\n",
		"plugin":          base + "plugin /tmp/evil.so\n",
		"config-include":  base + "config other.ovpn\n",
		"ca-file":         "client\nremote vpn.example.invalid\nca ca.pem\n<cert>\n" + fixtureCert + "</cert>\n<key>\n" + fixtureKey + "</key>\n",
		"auth-file":       base + "auth-user-pass creds.txt\n",
		"unknown":         base + "frobnicate yes\n",
		"tap":             "client\ndev tap\nremote vpn.example.invalid\n<ca>\n" + fixtureCA + "</ca>\n<cert>\n" + fixtureCert + "</cert>\n<key>\n" + fixtureKey + "</key>\n",
		"connection":      base + "<connection>\nremote other.example.invalid\n</connection>\n",
		"missing-ca":      "client\nremote vpn.example.invalid\n<cert>\n" + fixtureCert + "</cert>\n<key>\n" + fixtureKey + "</key>\n",
		"missing-creds":   "client\nremote vpn.example.invalid\n<ca>\n" + fixtureCA + "</ca>\n",
		"missing-remote":  "client\n<ca>\n" + fixtureCA + "</ca>\n<cert>\n" + fixtureCert + "</cert>\n<key>\n" + fixtureKey + "</key>\n",
		"unclosed-block":  "client\nremote vpn.example.invalid\n<ca>\n" + fixtureCA,
		"management":      base + "management 127.0.0.1 7505\n",
		"script-security": base + "script-security 3\n",
	}
	for name, document := range cases {
		if _, err := parseDocument(document); err == nil {
			t.Errorf("%s: expected rejection", name)
		}
	}
}

func TestQuotedAndCommentLines(t *testing.T) {
	document := "# comment\n; another\nclient\nremote \"vpn.example.invalid\" 1194\nverify-x509-name \"My Server\" name\n<ca>\n" + fixtureCA + "</ca>\n<cert>\n" + fixtureCert + "</cert>\n<key>\n" + fixtureKey + "</key>\n"
	options, err := parseDocument(document)
	if err != nil {
		t.Fatalf("unexpected error: %v", err)
	}
	if options.Server != "vpn.example.invalid" {
		t.Fatalf("quoted remote mismatch: %+v", options)
	}
}

func TestDNSAndMTU(t *testing.T) {
	document := "client\nremote vpn.example.invalid\ndhcp-option DNS 10.8.0.1\ndhcp-option DOMAIN example.invalid\ntun-mtu 1400\n<ca>\n" + fixtureCA + "</ca>\n<cert>\n" + fixtureCert + "</cert>\n<key>\n" + fixtureKey + "</key>\n"
	options, err := parseDocument(document)
	if err != nil {
		t.Fatalf("unexpected error: %v", err)
	}
	if len(options.DNS) != 1 || options.DNS[0] != "10.8.0.1" || options.MTU != 1400 {
		t.Fatalf("dns/mtu mismatch: %+v", options)
	}
}

func TestMssfixAndRealWorldDocument(t *testing.T) {
	document := "client\ndev tun\nremote 198.51.100.10 8446 udp\nremote 198.51.100.10 443 tcp-client\nserver-poll-timeout 8\nresolv-retry infinite\nnobind\npersist-key\npersist-tun\nremote-cert-tls server\ndata-ciphers AES-256-GCM:CHACHA20-POLY1305\ndata-ciphers-fallback AES-256-GCM\nauth SHA256\ntun-mtu 1340\nmssfix 1392\nverb 3\n<ca>\n" + fixtureCA + "</ca>\n<cert>\n" + fixtureCert + "</cert>\n<key>\n" + fixtureKey + "</key>\n<tls-crypt>\n-----BEGIN OpenVPN Static key V1-----\nfixture\n-----END OpenVPN Static key V1-----\n</tls-crypt>\n"
	options, err := parseDocument(document)
	if err != nil {
		t.Fatalf("unexpected error: %v", err)
	}
	if options.Server != "198.51.100.10" || options.Port != 8446 || options.Proto != "udp" || options.MTU != 1340 {
		t.Fatalf("real-world document mismatch: %+v", options)
	}
	if len(options.DataCiphers) != 2 || options.Fallback != "AES-256-GCM" || options.TLSCrypt == "" {
		t.Fatalf("crypto mismatch: %+v", options)
	}
}

func TestSizeLimit(t *testing.T) {
	if _, err := parseDocument(strings.Repeat("a", maxDocument+1)); err == nil {
		t.Fatal("oversized document accepted")
	}
}

func TestPanelTCP(t *testing.T) {
	const panel = "client\ndev tun\nproto tcp-client\nnobind\nremote vpn.example.invalid 443\n" +
		"remote-cert-tls server\nverify-x509-name example-server name\ntls-version-min 1.2\n" +
		"data-ciphers AES-256-GCM:AES-128-GCM\nallow-compression no\n"
	doc := panel + "<ca>\n" + fixtureCA + "</ca>\n<cert>\n" + fixtureCert + "</cert>\n<key>\n" + fixtureKey +
		"</key>\n<tls-crypt>\nfixture-control-key\n</tls-crypt>\n"
	for _, content := range []string{doc, strings.ReplaceAll(doc, "\n", "\r\n")} {
		o, err := parseDocument(content)
		if err != nil || o.Proto != "tcp" || o.Port != 443 || !o.NoCompression || o.CompLZO != "" ||
			!o.RequireServer || o.MinTLS != "1.2" || o.VerifyName != "example-server" ||
			len(o.DataCiphers) != 2 || o.TLSCrypt == "" {
			t.Fatalf("panel constraints not preserved: %v", err)
		}
	}
	for _, unsupported := range []string{"allow-compression yes", "allow-compression", "allow-compression no extra",
		"allow-compression asym", "comp-lzo yes", "compress lz4", "remote-cert-tls client", "remote-cert-eku invalid",
		"verify-x509-name invalid subject", "verify-x509-name second name", "tls-version-min 1.0", "up script", "plugin plugin"} {
		if _, err := parseDocument(doc + unsupported + "\n"); err == nil {
			t.Errorf("accepted %q", unsupported)
		}
	}
}

func TestRemoteTransport(t *testing.T) {
	for _, ordered := range []string{"remote vpn.example.invalid 443 tcp-client\nproto udp\n", "proto udp\nremote vpn.example.invalid 443 tcp\n"} {
		doc := strings.Replace(fullDocument(""), "proto udp\nremote vpn.example.invalid 1194\n", ordered, 1)
		if o, err := parseDocument(doc); err != nil || o.Proto != "tcp" {
			t.Fatal("remote-specific protocol was not applied")
		}
	}
	if _, err := parseDocument(strings.Replace(fullDocument(""), "1194\n", "1194 invalid\n", 1)); err == nil {
		t.Fatal("unknown remote protocol silently ignored")
	}
}
