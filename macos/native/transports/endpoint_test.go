// SPDX-License-Identifier: AGPL-3.0-only
package main

import (
	"bufio"
	"context"
	"crypto/ecdsa"
	"crypto/elliptic"
	"crypto/rand"
	"crypto/tls"
	"crypto/x509"
	"crypto/x509/pkix"
	"errors"
	"github.com/gorilla/websocket"
	"io"
	"math/big"
	"net"
	"net/http"
	"net/http/httptest"
	"strings"
	"testing"
	"time"
)

func TestMacWsTLSBootstrap(t *testing.T) {
	// Isolated test-process trust only. No Keychain or system roots are changed.
	// https://pkg.go.dev/crypto/x509#SetFallbackRoots
	t.Setenv("GODEBUG", "x509usefallbackroots=1")
	key, _ := ecdsa.GenerateKey(elliptic.P256(), rand.Reader)
	caTemplate := &x509.Certificate{SerialNumber: big.NewInt(1), Subject: pkix.Name{CommonName: "Rovunet local WS test root"}, NotBefore: time.Now().Add(-time.Hour), NotAfter: time.Now().Add(time.Hour), IsCA: true, BasicConstraintsValid: true, KeyUsage: x509.KeyUsageCertSign}
	der, err := x509.CreateCertificate(rand.Reader, caTemplate, caTemplate, &key.PublicKey, key)
	if err != nil {
		t.Fatal(err)
	}
	ca, err := x509.ParseCertificate(der)
	if err != nil {
		t.Fatal(err)
	}
	roots := x509.NewCertPool()
	roots.AddCert(ca)
	x509.SetFallbackRoots(roots)
	leafKey, _ := ecdsa.GenerateKey(elliptic.P256(), rand.Reader)
	leaf := &x509.Certificate{SerialNumber: big.NewInt(2), DNSNames: []string{"sni.fixture.invalid"}, NotBefore: time.Now().Add(-time.Hour), NotAfter: time.Now().Add(time.Hour), ExtKeyUsage: []x509.ExtKeyUsage{x509.ExtKeyUsageServerAuth}, KeyUsage: x509.KeyUsageDigitalSignature}
	leafDER, err := x509.CreateCertificate(rand.Reader, leaf, ca, &leafKey.PublicKey, key)
	if err != nil {
		t.Fatal(err)
	}
	certificate := tls.Certificate{Certificate: [][]byte{leafDER, der}, PrivateKey: leafKey}
	type observation struct{ host, path, sni string }
	seen := make(chan observation, 16)
	serve := func(cert tls.Certificate, truncate bool) *httptest.Server {
		var server *httptest.Server
		server = httptest.NewUnstartedServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
			ws, err := (&websocket.Upgrader{CheckOrigin: func(*http.Request) bool { return true }}).Upgrade(w, r, nil)
			if err != nil {
				return
			}
			defer ws.Close()
			seen <- observation{r.Host, r.URL.RequestURI(), r.TLS.ServerName}
			_, header, err := ws.ReadMessage()
			if err != nil || len(header) < 23 || header[0] != 0 {
				return
			}
			if ws.WriteMessage(websocket.BinaryMessage, []byte{0, 0}) != nil {
				return
			}
			if _, _, err = ws.ReadMessage(); err != nil {
				return
			}
			body := "ws-body"
			if truncate {
				body = "w"
			}
			_ = ws.WriteMessage(websocket.BinaryMessage, []byte("HTTP/1.1 200 OK\r\nContent-Length: 7\r\nConnection: close\r\n\r\n"+body))
		}))
		server.TLS = &tls.Config{Certificates: []tls.Certificate{cert}, MinVersion: tls.VersionTLS12}
		server.StartTLS()
		t.Cleanup(server.Close)
		return server
	}
	server := serve(certificate, false)
	_, port, _ := net.SplitHostPort(server.Listener.Addr().String())
	fields := make([]string, 88)
	fields[1] = "vless"
	fields[3] = "host.fixture.invalid"
	fields[66] = "unresolved.fixture.invalid"
	fields[67] = port
	fields[62] = "00000000-0000-4000-8000-000000000001"
	fields[63] = "tls"
	fields[64] = "ws"
	fields[65] = "/same-path?ed=0"
	fields[73] = "1"
	fields[78] = "sni.fixture.invalid"
	base := config{Fields: fields, EndpointIPs: []string{"::1", "127.0.0.2", "127.0.0.1"}}
	request := func(c config) (*http.Response, []byte, error) {
		ctx, cancel := context.WithTimeout(context.Background(), 4*time.Second)
		defer cancel()
		conn, err := vlessDial(ctx, c, "target.fixture.invalid:80")
		if err != nil {
			return nil, nil, err
		}
		defer conn.Close()
		_ = conn.SetDeadline(time.Now().Add(3 * time.Second))
		if _, err = io.WriteString(conn, "GET / HTTP/1.1\r\nHost: target.fixture.invalid\r\n\r\n"); err != nil {
			return nil, nil, err
		}
		response, err := http.ReadResponse(bufio.NewReader(conn), nil)
		if err != nil {
			return nil, nil, err
		}
		defer response.Body.Close()
		body, err := io.ReadAll(response.Body)
		return response, body, err
	}
	t.Run("no-bootstrap-fails-with-unresolvable-host", func(t *testing.T) {
		c := base
		c.EndpointIPs = nil
		if conn, err := vlessDial(context.Background(), c, "target.fixture.invalid:80"); err == nil {
			conn.Close()
			t.Fatal("expected DNS failure")
		}
	})
	t.Run("both-address-families-fallback-full-TLS-WS-VLESS-body", func(t *testing.T) {
		response, body, err := request(base)
		if err != nil || response.StatusCode != 200 || string(body) != "ws-body" {
			t.Fatalf("full body failed: %v", err)
		}
		o := <-seen
		if o.host != fields[3] || o.path != fields[65] || o.sni != fields[78] {
			t.Fatal("Host/path/SNI changed")
		}
	})
	for _, mode := range []string{"sni_split", "micro"} {
		t.Run("TLS-fragment-"+mode, func(t *testing.T) {
			c := base
			c.Fields = append([]string(nil), fields...)
			c.Fields[68] = "1"
			c.Fields[69] = mode
			c.Fields[70] = "1"
			_, body, err := request(c)
			if err != nil || string(body) != "ws-body" {
				t.Fatalf("fragment failed: %v", err)
			}
			<-seen
		})
	}
	t.Run("wrong-SNI-rejected", func(t *testing.T) {
		c := base
		c.Fields = append([]string(nil), fields...)
		c.Fields[78] = "wrong.fixture.invalid"
		if _, _, err := request(c); err == nil {
			t.Fatal("wrong certificate identity accepted")
		}
	})
	t.Run("untrusted-certificate-rejected", func(t *testing.T) {
		badDER, err := x509.CreateCertificate(rand.Reader, leaf, leaf, &leafKey.PublicKey, leafKey)
		if err != nil {
			t.Fatal(err)
		}
		bad := serve(tls.Certificate{Certificate: [][]byte{badDER}, PrivateKey: leafKey}, false)
		c := base
		c.Fields = append([]string(nil), fields...)
		_, c.Fields[67], _ = net.SplitHostPort(bad.Listener.Addr().String())
		if _, _, err := request(c); err == nil {
			t.Fatal("untrusted certificate accepted")
		}
	})
	t.Run("headers-success-does-not-hide-truncated-body", func(t *testing.T) {
		short := serve(certificate, true)
		c := base
		c.Fields = append([]string(nil), fields...)
		_, c.Fields[67], _ = net.SplitHostPort(short.Listener.Addr().String())
		response, body, err := request(c)
		if response == nil || response.StatusCode != 200 || string(body) != "w" || err == nil {
			t.Fatal("truncated successful headers treated as complete transfer")
		}
		<-seen
	})
	for _, values := range [][]string{{}, {"dns.fixture.invalid"}, {"0.0.0.0"}, {"fe80::1%en0"}} {
		t.Run("invalid-bootstrap-"+strings.Join(values, ","), func(t *testing.T) {
			c := base
			c.EndpointIPs = values
			if conn, err := dialVlessEndpoint(context.Background(), c, fields[66], port); err == nil {
				conn.Close()
				t.Fatal("invalid bootstrap accepted")
			}
		})
	}
	t.Run("cancelled-session-stops-dials", func(t *testing.T) {
		ctx, cancel := context.WithCancel(context.Background())
		cancel()
		conn, err := dialVlessEndpoint(ctx, base, fields[66], port)
		if conn != nil {
			conn.Close()
		}
		if !errors.Is(err, context.Canceled) {
			t.Fatal("cancellation not preserved")
		}
	})
}
