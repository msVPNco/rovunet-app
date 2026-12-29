// Rovunet's private, stdin-only OpenVPN adapter. It is a userspace client:
// the tunnel is a local SOCKS listener, so no adapter, route or root helper
// is involved. It is not a general Mihomo config loader.
package main

import (
	"bufio"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"net"
	"net/netip"
	"os"
	"os/signal"
	"strconv"
	"syscall"
	"time"

	"github.com/metacubex/mihomo/adapter/outbound"
	"github.com/metacubex/mihomo/component/auth"
	"github.com/metacubex/mihomo/config"
	C "github.com/metacubex/mihomo/constant"
	"github.com/metacubex/mihomo/hub/executor"
	logrus "github.com/sirupsen/logrus"
)

type input struct {
	RequirePeer bool   `json:"requirePeer"`
	Port        int    `json:"port"`
	Document    string `json:"document"`
}

func buildConfig(in input, options *profileOptions) ([]byte, string, error) {
	if in.Port < 1 || in.Port > 65535 {
		return nil, "", documentError("OVPN_DOCUMENT_INVALID")
	}
	proxy := map[string]any{
		"name": "proxy", "type": "openvpn", "server": options.Server, "port": options.Port,
		"proto": options.Proto, "dev": "tun", "udp": true,
	}
	if options.Cipher != "" {
		proxy["cipher"] = options.Cipher
	}
	if len(options.DataCiphers) > 0 {
		proxy["data-ciphers"] = options.DataCiphers
	}
	if options.Fallback != "" {
		proxy["data-ciphers-fallback"] = options.Fallback
	}
	if options.Auth != "" {
		proxy["auth"] = options.Auth
	}
	if options.CompLZO != "" {
		proxy["comp-lzo"] = options.CompLZO
	}
	proxy["ca"] = options.CA
	if options.Cert != "" {
		proxy["cert"] = options.Cert
	}
	if options.Key != "" {
		proxy["key"] = options.Key
	}
	if options.TLSAuth != "" {
		proxy["tls-auth"] = options.TLSAuth
	}
	if options.TLSCrypt != "" {
		proxy["tls-crypt"] = options.TLSCrypt
	}
	if options.TLSCryptV2 != "" {
		proxy["tls-crypt-v2"] = options.TLSCryptV2
	}
	if options.KeyDir != "" {
		proxy["key-direction"] = options.KeyDir
	}
	if options.Username != "" {
		proxy["username"] = options.Username
		proxy["password"] = options.Password
	}
	if options.Ping > 0 {
		proxy["ping"] = options.Ping
	}
	if options.PingRestart > 0 {
		proxy["ping-restart"] = options.PingRestart
	}
	if options.MTU > 0 {
		proxy["mtu"] = options.MTU
	}
	if len(options.DNS) > 0 {
		proxy["dns"] = options.DNS
		proxy["remote-dns-resolve"] = true
	}
	cfg := map[string]any{
		"mode": "rule", "allow-lan": false, "bind-address": "127.0.0.1", "ipv6": true,
		"log-level": "silent", "find-process-mode": "off", "geo-auto-update": false,
		"profile": map[string]bool{"store-selected": false, "store-fake-ip": false},
		"dns":     map[string]bool{"enable": false}, "ntp": map[string]bool{"enable": false},
		"tun":     map[string]bool{"enable": false},
		"proxies": []any{proxy}, "rules": []string{"MATCH,proxy"},
	}
	raw, err := json.Marshal(cfg)
	return raw, "127.0.0.1:" + strconv.Itoa(in.Port), err
}

// The private pipe carries one bounded request and a fixed lease signal.
func waitForLease(reader io.Reader) error {
	done := make(chan bool, 1)
	go func() {
		raw, err := io.ReadAll(io.LimitReader(reader, 7))
		done <- err == nil && string(raw) == "START\n"
	}()
	select {
	case ok := <-done:
		if ok {
			return nil
		}
	case <-time.After(50 * time.Second):
	}
	return errors.New("lease not active")
}

func run() error {
	// Library logs can contain peer endpoints and credentials. Only fixed
	// lifecycle markers leave this child.
	logrus.SetOutput(io.Discard)
	reader := bufio.NewReader(io.LimitReader(os.Stdin, 4*1024*1024+64))
	data, err := reader.ReadBytes('\n')
	if err == io.EOF && len(data) > 0 {
		err = nil
	}
	if err != nil || len(data) > 4*1024*1024 {
		return documentError("OVPN_DOCUMENT_INVALID")
	}
	var in input
	if json.Unmarshal(data, &in) != nil {
		return documentError("OVPN_DOCUMENT_INVALID")
	}
	options, err := parseDocument(in.Document)
	if err != nil {
		return err
	}
	raw, address, err := buildConfig(in, options)
	if err != nil {
		return err
	}
	dir, err := os.MkdirTemp("", "rovunet-openvpn-")
	if err != nil {
		return errors.New("OVPN_START_FAILED")
	}
	defer os.RemoveAll(dir)
	C.SetHomeDir(dir)
	cfg, err := config.Parse(raw)
	if err != nil {
		return documentError("OVPN_CONFIG_INVALID")
	}
	// Reserve the local port before asking the agent to activate its lease.
	// Do not accept client traffic until authentication has completed.
	socket, err := net.Listen("tcp", address)
	if err != nil {
		return errors.New("OVPN_START_FAILED")
	}
	defer socket.Close()
	var prepare func(netip.Addr) error
	if in.RequirePeer {
		prepare = func(peer netip.Addr) error {
			if _, err := fmt.Fprintln(os.Stdout, "ROVUNET_OPENVPN_PEER:"+peer.String()); err != nil {
				return err
			}
			return waitForLease(reader)
		}
	}
	proxy := cfg.Proxies["proxy"]
	if proxy == nil {
		return documentError("OVPN_CONFIG_INVALID")
	}
	if err := outbound.RovunetStartOpenVPN(proxy.Adapter(), options.VerifyName, options.RequireServer, options.MinTLS, prepare); err != nil {
		return documentError("OVPN_HANDSHAKE_FAILED")
	}
	executor.ApplyConfig(cfg, true)
	defer executor.Shutdown()
	listener := serveListener(socket, auth.NewAuthenticator(nil))
	defer listener.Close()
	fmt.Fprintln(os.Stdout, "ROVUNET_OPENVPN_READY")
	stop := make(chan os.Signal, 1)
	signal.Notify(stop, syscall.SIGTERM, syscall.SIGINT)
	defer signal.Stop(stop)
	<-stop
	return nil
}

func main() {
	if err := run(); err != nil {
		fmt.Fprintln(os.Stdout, "ROVUNET_OPENVPN_FAILED:"+err.Error())
		os.Exit(1)
	}
}
