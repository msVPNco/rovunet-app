package main

import (
	"context"
	"crypto/rand"
	"encoding/binary"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"net/netip"
	"strings"
	"time"

	"github.com/metacubex/mihomo/adapter/outbound"
	C "github.com/metacubex/mihomo/constant"
)

type handshakeResult struct {
	Success      bool   `json:"success"`
	Stage        string `json:"stage"`
	Code         string `json:"code"`
	Milliseconds int64  `json:"milliseconds"`
}

func handshakeCode(err error) string {
	if err == nil {
		return ""
	}
	if errors.Is(err, context.DeadlineExceeded) {
		return "HANDSHAKE_TIMEOUT"
	}
	// Errors may contain peer addresses/credentials: export only an allowlisted code.
	text := strings.ToLower(err.Error())
	for _, pair := range [][2]string{{"certificate", "TLS_VERIFY_FAILED"}, {"authentication", "AUTH_REJECTED"}, {"application protocol", "ALPN_MISMATCH"}, {"timeout", "HANDSHAKE_TIMEOUT"}, {"network is unreachable", "NETWORK_UNREACHABLE"}, {"unsupported", "HANDSHAKE_UNAVAILABLE"}} {
		if strings.Contains(text, pair[0]) {
			return pair[1]
		}
	}
	return "HANDSHAKE_FAILED"
}

// TUIC5 does not acknowledge authentication; Mieru can also dial lazily. For
// those families require one authenticated, matching DNS-over-TCP response inside the
// UDP transport; this does not require UDP relay support. A successful local
// Dial/QUIC socket alone must never pass this test.
func protocolReply(ctx context.Context, proxy C.ProxyAdapter) error {
	destination := netip.MustParseAddr("1.1.1.1")
	metadata := &C.Metadata{NetWork: C.TCP, DstIP: destination, DstPort: 53}
	conn, err := proxy.DialContext(ctx, metadata)
	if err != nil {
		return err
	}
	defer conn.Close()
	deadline, _ := ctx.Deadline()
	_ = conn.SetDeadline(deadline)
	query := []byte{0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 7, 'e', 'x', 'a', 'm', 'p', 'l', 'e', 3, 'c', 'o', 'm', 0, 0, 1, 0, 1}
	if _, err = rand.Read(query[:2]); err != nil {
		return err
	}
	frame := make([]byte, len(query)+2)
	binary.BigEndian.PutUint16(frame, uint16(len(query)))
	copy(frame[2:], query)
	if _, err = conn.Write(frame); err != nil {
		return err
	}
	var header [2]byte
	if _, err = io.ReadFull(conn, header[:]); err != nil {
		return err
	}
	size := binary.BigEndian.Uint16(header[:])
	if size < 12 || size > 4096 {
		return errors.New("invalid protocol reply")
	}
	buf := make([]byte, int(size))
	if _, err = io.ReadFull(conn, buf); err != nil {
		return err
	}
	if !validProbeReply(query, buf) {
		return errors.New("invalid protocol reply")
	}
	return nil
}
func validProbeReply(query, response []byte) bool {
	if len(response) < len(query) || response[0] != query[0] || response[1] != query[1] || response[2]&0x80 == 0 || response[3]&15 != 0 || binary.BigEndian.Uint16(response[4:6]) != 1 {
		return false
	}
	// The uncompressed question must match exactly; malformed or unrelated data
	// cannot turn an authenticated transport into a successful quick result.
	return string(response[12:len(query)]) == string(query[12:])
}
func runHandshake(proxy C.ProxyAdapter, transportOnly bool) error {
	ctx, cancel := context.WithTimeout(context.Background(), 3*time.Second)
	defer cancel()
	owner := proxy
	proxy = outbound.RovunetHandshakeAdapter(proxy)
	clock := time.Now()
	stage := "udp-handshake"
	var operation func() error
	if transportOnly {
		stage = "udp-quic-handshake"
		operation = func() error {
			if handshake, ok := proxy.(interface{ RovunetQuicHandshake(context.Context) error }); ok {
				return handshake.RovunetQuicHandshake(ctx)
			}
			return errors.New("unsupported transport phase")
		}
	} else if handshake, ok := proxy.(interface{ RovunetHandshake(context.Context) error }); ok {
		operation = func() error { return handshake.RovunetHandshake(ctx) }
	} else {
		stage = "udp-protocol-reply"
		operation = func() error { return protocolReply(ctx, proxy) }
	}
	type outcome struct {
		err          error
		milliseconds int64
	}
	done := make(chan outcome, 1)
	// A misbehaving library dial must not extend the one-shot worker deadline.
	// On timeout main exits this dedicated process; OS cleanup owns any remaining
	// library goroutine. No listener, OS TUN or global proxy was ever installed.
	go func() {
		defer owner.Close()
		defer func() {
			if recover() != nil {
				done <- outcome{errors.New("handshake failed"), time.Since(clock).Milliseconds()}
			}
		}()
		err := operation()
		done <- outcome{err, time.Since(clock).Milliseconds()}
	}()
	var result outcome
	select {
	case result = <-done:
	case <-ctx.Done():
		result = outcome{ctx.Err(), time.Since(clock).Milliseconds()}
	}
	if result.err == nil && ctx.Err() != nil {
		result.err = ctx.Err()
	}
	if result.milliseconds < 1 {
		result.milliseconds = 1
	}
	data, _ := json.Marshal(handshakeResult{result.err == nil, stage, handshakeCode(result.err), result.milliseconds})
	fmt.Println(string(data))
	return nil
}
