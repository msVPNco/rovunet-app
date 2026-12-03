package outbound

import (
	"context"
	"crypto/ecdh"
	"crypto/rand"
	"encoding/base64"
	"encoding/hex"
	"io"
	"os"
	"strconv"
	"strings"
	"sync"
	"testing"
	"time"

	awg "github.com/metacubex/amneziawg-go/device_v1"
	wgconn "github.com/metacubex/wireguard-go/conn"
	wg "github.com/metacubex/wireguard-go/device"
	"github.com/metacubex/wireguard-go/tun"
)

// A userspace-only device fixture: no /dev/tun, routes, DNS or host proxy writes.
type handshakeTun struct {
	done   chan struct{}
	events chan tun.Event
	once   sync.Once
}

func newHandshakeTun() *handshakeTun {
	t := &handshakeTun{done: make(chan struct{}), events: make(chan tun.Event, 1)}
	t.events <- tun.EventUp
	return t
}
func (t *handshakeTun) File() *os.File                               { return nil }
func (t *handshakeTun) Read(_ [][]byte, _ []int, _ int) (int, error) { <-t.done; return 0, io.EOF }
func (t *handshakeTun) Write(p [][]byte, _ int) (int, error)         { return len(p), nil }
func (t *handshakeTun) MTU() (int, error)                            { return 1280, nil }
func (t *handshakeTun) Name() (string, error)                        { return "fixture-userspace-only", nil }
func (t *handshakeTun) Events() <-chan tun.Event                     { return t.events }
func (t *handshakeTun) Close() error {
	t.once.Do(func() { close(t.done); close(t.events) })
	return nil
}
func (t *handshakeTun) BatchSize() int { return 1 }

func TestRovunetNoiseHandshakeReceipt(t *testing.T) {
	for _, kind := range []string{"wireguard", "amneziawg"} {
		t.Run(kind, func(t *testing.T) { testNoiseReceipt(t, kind) })
	}
}

type fixtureDevice interface {
	Close()
	Up() error
	IpcSet(string) error
	IpcGet() (string, error)
}

func testNoiseReceipt(t *testing.T, kind string) {
	serverKey, err := ecdh.X25519().GenerateKey(rand.Reader)
	if err != nil {
		t.Fatal(err)
	}
	clientKey, err := ecdh.X25519().GenerateKey(rand.Reader)
	if err != nil {
		t.Fatal(err)
	}
	var server fixtureDevice
	if kind == "amneziawg" {
		server = awg.NewDevice(newHandshakeTun(), wgconn.NewDefaultBind(), wg.NewLogger(wg.LogLevelSilent, ""), 2)
	} else {
		server = wg.NewDevice(newHandshakeTun(), wgconn.NewDefaultBind(), wg.NewLogger(wg.LogLevelSilent, ""), 2)
	}
	defer server.Close()
	conf := "private_key=" + hex.EncodeToString(serverKey.Bytes()) + "\nlisten_port=0\npublic_key=" + hex.EncodeToString(clientKey.PublicKey().Bytes()) + "\nallowed_ip=10.63.0.2/32\n"
	if kind == "amneziawg" {
		conf = "jc=1\njmin=10\njmax=20\nh1=1234\nh2=1235\nh3=1236\nh4=1237\n" + conf
	}
	if err = server.IpcSet(conf); err != nil {
		t.Fatal(err)
	}
	if err = server.Up(); err != nil {
		t.Fatal(err)
	}
	state, err := server.IpcGet()
	if err != nil {
		t.Fatal(err)
	}
	port := 0
	for _, line := range strings.Split(state, "\n") {
		if strings.HasPrefix(line, "listen_port=") {
			port, _ = strconv.Atoi(strings.TrimPrefix(line, "listen_port="))
		}
	}
	if port == 0 {
		t.Fatal("server did not bind")
	}
	options := WireGuardOption{Name: "fixture", Ip: "10.63.0.2/32", PrivateKey: base64.StdEncoding.EncodeToString(clientKey.Bytes()), UDP: true, WireGuardPeerOption: WireGuardPeerOption{Server: "127.0.0.1", Port: port, PublicKey: base64.StdEncoding.EncodeToString(serverKey.PublicKey().Bytes()), AllowedIPs: []string{"0.0.0.0/0"}}}
	if kind == "amneziawg" {
		options.AmneziaWGOption = &AmneziaWGOption{JC: 1, JMin: 10, JMax: 20, H1: "1234", H2: "1235", H3: "1236", H4: "1237"}
	}
	client, err := NewWireGuard(options)
	if err != nil {
		t.Fatal(err)
	}
	defer client.Close()
	ctx, cancel := context.WithTimeout(context.Background(), 2*time.Second)
	defer cancel()
	if err = client.RovunetHandshake(ctx); err != nil {
		t.Fatal("real Noise receipt missing:", err)
	}
	// A wrong peer key must not pass merely because both endpoints and the local
	// userspace device are alive. The wrong handshake is dropped by the server.
	wrongKey, _ := ecdh.X25519().GenerateKey(rand.Reader)
	options.PublicKey = base64.StdEncoding.EncodeToString(wrongKey.PublicKey().Bytes())
	wrong, err := NewWireGuard(options)
	if err != nil {
		t.Fatal(err)
	}
	defer wrong.Close()
	badCtx, badCancel := context.WithTimeout(context.Background(), 180*time.Millisecond)
	defer badCancel()
	if err = wrong.RovunetHandshake(badCtx); err == nil {
		t.Fatal("wrong peer passed")
	}
}
