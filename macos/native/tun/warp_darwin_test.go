//go:build darwin && with_gvisor

package main

import (
	"bytes"
	"context"
	"crypto/rand"
	"encoding/json"
	"fmt"
	"github.com/metacubex/gvisor/pkg/tcpip"
	"github.com/metacubex/gvisor/pkg/tcpip/adapters/gonet"
	"github.com/metacubex/gvisor/pkg/tcpip/network/ipv4"
	tunstack "github.com/metacubex/sing-tun"
	"io"
	"net"
	"net/http"
	"os"
	"os/exec"
	"strconv"
	"testing"
	"time"
)

// Opt-in live test, using only the private packet pair. No host utun or routes.
func TestIsolatedWarpHTTPS(t *testing.T) {
	port, err := strconv.Atoi(os.Getenv("ROVUNET_TEST_WARP_PORT"))
	if err != nil {
		t.Skip("requires an authenticated local WARP engine")
	}
	if port < 1 || port > 65535 {
		t.Fatal("invalid port")
	}
	r := validRequest()
	reserve := func() net.Listener {
		l, e := net.Listen("tcp4", "127.0.0.1:0")
		if e != nil {
			t.Fatal(e)
		}
		return l
	}
	h, s := reserve(), reserve()
	r.SocksPort = s.Addr().(*net.TCPAddr).Port
	for _, field := range []*string{&r.SocksUser, &r.SocksPassword} {
		var b [32]byte
		if _, e := rand.Read(b[:]); e != nil {
			t.Fatal(e)
		}
		*field = fmt.Sprintf("%x", b)
	}
	input, _ := json.Marshal(map[string]any{"link": "aether://warp", "helper": port, "http": h.Addr().(*net.TCPAddr).Port, "socks": r.SocksPort, "user": r.SocksUser, "pass": r.SocksPassword, "pin": "", "bootstrap": true})
	driver := exec.Command(os.Getenv("ROVUNET_PACKET_CONFIG_DRIVER"))
	driver.Stdin = bytes.NewReader(input)
	config, err := driver.Output()
	if err != nil {
		t.Fatal(err)
	}
	h.Close()
	s.Close()
	runFixtureXray(t, os.Getenv("ROVUNET_PACKET_TEST_XRAY"), config)
	deadline := time.Now().Add(4 * time.Second)
	for checkUplink(r) != nil {
		if time.Now().After(deadline) {
			t.Fatal("SOCKS authentication failed")
		}
		time.Sleep(25 * time.Millisecond)
	}
	st := isolatedStack(t, r, nil)
	for _, url := range []string{"https://www.cloudflare.com/cdn-cgi/trace", "https://github.com/"} {
		t.Run(url, func(t *testing.T) {
			tr := &http.Transport{DialContext: func(ctx context.Context, _, addr string) (net.Conn, error) {
				host, _, e := net.SplitHostPort(addr)
				if e != nil {
					return nil, e
				}
				resolver := &net.Resolver{PreferGo: true, Dial: func(ctx context.Context, network, address string) (net.Conn, error) {
					dest := tcpip.FullAddress{NIC: tunstack.DefaultNIC, Addr: tcpip.AddrFrom4([4]byte{198, 18, 0, 2}), Port: 53}
					if network == "tcp" {
						return gonet.DialContextTCP(ctx, st, dest, ipv4.ProtocolNumber)
					}
					return gonet.DialUDP(st, nil, &dest, ipv4.ProtocolNumber)
				}}
				ip, e := resolver.LookupIP(ctx, "ip4", host)
				if e != nil || len(ip) == 0 {
					return nil, fmt.Errorf("destination lookup failed")
				}
				return gonet.DialContextTCP(ctx, st, tcpip.FullAddress{NIC: tunstack.DefaultNIC, Addr: tcpip.AddrFrom4Slice(ip[0].To4()), Port: 443}, ipv4.ProtocolNumber)
			}}
			defer tr.CloseIdleConnections()
			client := &http.Client{Transport: tr, Timeout: 22 * time.Second, CheckRedirect: func(*http.Request, []*http.Request) error { return http.ErrUseLastResponse }}
			resp, e := client.Get(url)
			if e != nil {
				t.Fatal(e)
			}
			defer resp.Body.Close()
			body, e := io.ReadAll(io.LimitReader(resp.Body, 2<<20))
			if e != nil || resp.StatusCode != 200 || len(body) == 0 {
				t.Fatal("HTTPS response incomplete", e)
			}
			if resp.Request.URL.Hostname() == "www.cloudflare.com" {
				if !bytes.Contains(body, []byte("\nwarp=on\n")) && !bytes.Contains(body, []byte("\nwarp=plus\n")) {
					t.Fatal("no WARP evidence")
				}
			} else if !bytes.Contains(body, []byte("GitHub")) {
				t.Fatal("unexpected page")
			}
			t.Logf("verified HTTPS %d bytes", len(body))
		})
	}
}
