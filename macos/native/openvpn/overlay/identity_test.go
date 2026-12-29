package openvpn

import (
	"crypto/ecdsa"
	"crypto/elliptic"
	"crypto/rand"
	"crypto/x509"
	"crypto/x509/pkix"
	"encoding/pem"
	"math/big"
	"testing"
	"time"

	"github.com/metacubex/tls"
)

func TestRovunetPanelIdentity(t *testing.T) {
	newKey := func() *ecdsa.PrivateKey {
		k, err := ecdsa.GenerateKey(elliptic.P256(), rand.Reader)
		if err != nil {
			t.Fatal(err)
		}
		return k
	}
	caKey := newKey()
	ca := &x509.Certificate{SerialNumber: big.NewInt(1), Subject: pkix.Name{CommonName: "Fixture CA"},
		NotBefore: time.Now().Add(-time.Hour), NotAfter: time.Now().Add(time.Hour), BasicConstraintsValid: true,
		IsCA: true, KeyUsage: x509.KeyUsageCertSign}
	der, err := x509.CreateCertificate(rand.Reader, ca, ca, &caKey.PublicKey, caKey)
	if err != nil {
		t.Fatal(err)
	}
	conf := &ClientConfig{CA: pem.EncodeToMemory(&pem.Block{Type: "CERTIFICATE", Bytes: der}), RovunetName: "panel-server", RovunetRequireServer: true}
	tlsFor := func() *tls.Config {
		cfg, err := (&Client{config: conf}).tlsConfig()
		if err != nil || cfg.VerifyConnection == nil {
			t.Fatalf("missing verifier: %v", err)
		}
		return cfg
	}
	cfg := tlsFor()
	if cfg.MinVersion != tls.VersionTLS12 {
		t.Fatal("minimum TLS not enforced")
	}
	conf.RovunetMinTLS = "1.3"
	if tlsFor().MinVersion != tls.VersionTLS13 {
		t.Fatal("stricter TLS request ignored")
	}
	for _, test := range []struct {
		label, cn string
		usage     x509.ExtKeyUsage
		signer    *ecdsa.PrivateKey
		ok        bool
	}{
		{"matching identity", "panel-server", x509.ExtKeyUsageServerAuth, caKey, true},
		{"same CA, wrong CN", "panel-server-other", x509.ExtKeyUsageServerAuth, caKey, false},
		{"client certificate", "panel-server", x509.ExtKeyUsageClientAuth, caKey, false},
		{"missing explicit EKU", "panel-server", x509.ExtKeyUsageAny, caKey, false},
		{"different CA", "panel-server", x509.ExtKeyUsageServerAuth, newKey(), false},
	} {
		t.Run(test.label, func(t *testing.T) {
			leaf := &x509.Certificate{SerialNumber: big.NewInt(2), Subject: pkix.Name{CommonName: test.cn}, DNSNames: []string{"panel-server"},
				NotBefore: ca.NotBefore, NotAfter: ca.NotAfter, ExtKeyUsage: []x509.ExtKeyUsage{test.usage}}
			parent := *ca
			parent.PublicKey = &test.signer.PublicKey
			raw, err := x509.CreateCertificate(rand.Reader, leaf, &parent, &newKey().PublicKey, test.signer)
			if err != nil {
				t.Fatal(err)
			}
			cert, err := x509.ParseCertificate(raw)
			if err != nil {
				t.Fatal(err)
			}
			if (cfg.VerifyConnection(tls.ConnectionState{PeerCertificates: []*x509.Certificate{cert}}) == nil) != test.ok {
				t.Fatal("wrong verification result")
			}
		})
	}
}
