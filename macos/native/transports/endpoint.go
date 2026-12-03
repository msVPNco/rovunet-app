// SPDX-License-Identifier: AGPL-3.0-only
package main

import (
	"context"
	"errors"
	"net"
	"net/netip"
	"time"
)

// endpointIPs is a fresh per-session bootstrap result. It never changes the
// original WS Host, TLS SNI, credentials or the saved profile. No hostname DNS
// is attempted once this list is present. Keep both address families and allow
// a later candidate to succeed even when the first endpoint is unreachable.
func dialVlessEndpoint(ctx context.Context, c config, host, port string) (net.Conn, error) {
	dialer := net.Dialer{Timeout: 20 * time.Second}
	if c.EndpointIPs == nil {
		return dialer.DialContext(ctx, "tcp", endpoint(host, port))
	}
	if len(c.EndpointIPs) == 0 || len(c.EndpointIPs) > 16 {
		return nil, errors.New("MAC_TUN_BOOTSTRAP_FAILED")
	}
	addresses := make([]string, 0, len(c.EndpointIPs))
	for _, value := range c.EndpointIPs {
		ip, err := netip.ParseAddr(value)
		if err != nil || ip.IsUnspecified() || ip.Zone() != "" {
			return nil, errors.New("MAC_TUN_BOOTSTRAP_FAILED")
		}
		addresses = append(addresses, net.JoinHostPort(ip.String(), port))
	}
	deadline, cancel := context.WithTimeout(ctx, 20*time.Second)
	defer cancel()
	type result struct {
		conn net.Conn
		err  error
	}
	results := make(chan result)
	for i, address := range addresses {
		go func(index int, target string) {
			timer := time.NewTimer(time.Duration(index) * 200 * time.Millisecond)
			defer timer.Stop()
			select {
			case <-deadline.Done():
				return
			case <-timer.C:
			}
			conn, err := dialer.DialContext(deadline, "tcp", target)
			select {
			case results <- result{conn, err}:
			case <-deadline.Done():
				if conn != nil {
					conn.Close()
				}
			}
		}(i, address)
	}
	for remaining := len(addresses); remaining > 0; remaining-- {
		select {
		case <-deadline.Done():
			return nil, deadline.Err()
		case value := <-results:
			if value.err == nil {
				return value.conn, nil
			}
		}
	}
	return nil, errors.New("MAC_TUN_ENDPOINT_UNREACHABLE")
}
