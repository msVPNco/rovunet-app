package main

import (
	"strings"
	"testing"
)

func TestLeaseSignal(t *testing.T) {
	for _, signal := range []string{"", "START", "start\n", "START\nMORE", "STOP\n", "START\n"} {
		if got := waitForLease(strings.NewReader(signal)) == nil; got != (signal == "START\n") {
			t.Fatal("unexpected lease activation")
		}
	}
}
