package openvpn

import (
	"crypto/x509"
	"errors"
	"slices"

	"github.com/metacubex/tls"
)

// verify-x509-name <name> name matches the leaf CN, not the endpoint or
// a DNS SAN. This is additional to the pinned client's CA and EKU check.
func (c *ClientConfig) rovunetVerify(leaf *x509.Certificate) error {
	if c.RovunetName != "" && leaf.Subject.CommonName != c.RovunetName {
		return errors.New("unexpected OpenVPN server identity")
	}
	if c.RovunetRequireServer && !slices.Contains(leaf.ExtKeyUsage, x509.ExtKeyUsageServerAuth) {
		return errors.New("missing OpenVPN server EKU")
	}
	return nil
}

func (c *ClientConfig) rovunetMinimumTLS() uint16 {
	if c.RovunetMinTLS == "1.3" {
		return tls.VersionTLS13
	}
	return tls.VersionTLS12
}
