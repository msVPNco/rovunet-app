package main

import (
	"context"
	"errors"
	C "github.com/metacubex/mihomo/constant"
	"testing"
	"time"
)

type stalledAdapter struct {
	C.ProxyAdapter
	release chan struct{}
}

func (s *stalledAdapter) DialContext(context.Context, *C.Metadata) (C.Conn, error) {
	<-s.release
	return nil, errors.New("fixture released")
}
func (s *stalledAdapter) Close() error { return nil }
func TestHandshakeBudgetSurvivesUnresponsiveLibrary(t *testing.T) {
	s := &stalledAdapter{release: make(chan struct{})}
	defer close(s.release)
	clock := time.Now()
	if err := runHandshake(s, false); err != nil {
		t.Fatal(err)
	}
	if elapsed := time.Since(clock); elapsed < 2800*time.Millisecond || elapsed > 4*time.Second {
		t.Fatal("one-shot deadline extended", elapsed)
	}
}

func TestProtocolReplyRequiresMatchingDnsMessage(t *testing.T) {
	query := []byte{3, 7, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 1, 'a', 0, 0, 1, 0, 1}
	response := append([]byte(nil), query...)
	response[2] = 0x81
	if !validProbeReply(query, response) {
		t.Fatal("matching reply rejected")
	}
	for _, kind := range []string{"id", "question", "short", "request", "rcode"} {
		t.Run(kind, func(t *testing.T) {
			bad := append([]byte(nil), response...)
			switch kind {
			case "id":
				bad[0]++
			case "question":
				bad[13] = 'b'
			case "short":
				bad = bad[:11]
			case "request":
				bad[2] = 1
			case "rcode":
				bad[3] = 3
			}
			if validProbeReply(query, bad) {
				t.Fatal("unrelated/malformed reply accepted")
			}
		})
	}
}
