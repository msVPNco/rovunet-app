package main

import (
	"bufio"
	"crypto/rand"
	"crypto/rsa"
	"crypto/x509"
	"crypto/x509/pkix"
	"encoding/binary"
	"encoding/json"
	"encoding/pem"
	"fmt"
	"github.com/metacubex/mihomo/component/ca"
	"io"
	"math/big"
	"net"
	"net/http"
	"net/http/httptest"
	"net/netip"
	"os"
	"os/exec"
	"os/signal"
	"path/filepath"
	goruntime "runtime"

	"strings"
	"testing"
	"time"

	"github.com/metacubex/mihomo/config"
	C "github.com/metacubex/mihomo/constant"
	"github.com/metacubex/mihomo/hub/executor"
	logrus "github.com/sirupsen/logrus"
)

func runSupplementalFixture() {
	logrus.SetOutput(io.Discard)
	raw, err := io.ReadAll(os.Stdin)
	if err != nil {
		os.Exit(2)
	}
	dir, _ := os.MkdirTemp("", "rovunet-peer-")
	defer os.RemoveAll(dir)
	C.SetHomeDir(dir)
	cfg, err := config.Parse(raw)
	if err != nil {
		fmt.Println("FIXTURE_FAILED")
		os.Exit(2)
	}
	executor.ApplyConfig(cfg, true)
	defer executor.Shutdown()
	fmt.Println("FIXTURE_READY")
	ch := make(chan os.Signal, 1)
	signal.Notify(ch, os.Interrupt)
	<-ch
}

func testCertificate(t *testing.T) (string, string) {
	t.Helper()
	dir := t.TempDir()
	key, err := rsa.GenerateKey(rand.Reader, 2048)
	if err != nil {
		t.Fatal(err)
	}
	template := &x509.Certificate{SerialNumber: big.NewInt(1), Subject: pkix.Name{CommonName: "localhost"}, DNSNames: []string{"localhost"}, IPAddresses: []net.IP{net.IPv4(127, 0, 0, 1)}, NotBefore: time.Now().Add(-time.Hour), NotAfter: time.Now().Add(time.Hour), KeyUsage: x509.KeyUsageCertSign | x509.KeyUsageDigitalSignature | x509.KeyUsageKeyEncipherment, ExtKeyUsage: []x509.ExtKeyUsage{x509.ExtKeyUsageServerAuth}, BasicConstraintsValid: true, IsCA: true}
	der, err := x509.CreateCertificate(rand.Reader, template, template, &key.PublicKey, key)
	if err != nil {
		t.Fatal(err)
	}
	cert := filepath.Join(dir, "cert.pem")
	private := filepath.Join(dir, "key.pem")
	os.WriteFile(cert, pem.EncodeToMemory(&pem.Block{Type: "CERTIFICATE", Bytes: der}), 0600)
	os.WriteFile(private, pem.EncodeToMemory(&pem.Block{Type: "RSA PRIVATE KEY", Bytes: x509.MarshalPKCS1PrivateKey(key)}), 0600)
	return cert, private
}
func startFixtureChild(t *testing.T, raw []byte, marker, env string, extra ...string) *exec.Cmd {
	t.Helper()
	exe, _ := os.Executable()
	cmd := exec.Command(exe, "-test.run=^$")
	cmd.Env = append(os.Environ(), env+"=1")
	cmd.Env = append(cmd.Env, extra...)
	cmd.Env = append(cmd.Env, "TEMP="+t.TempDir(), "TMP="+t.TempDir())
	cmd.Stdin = strings.NewReader(string(raw))
	pipe, _ := cmd.StdoutPipe()
	if err := cmd.Start(); err != nil {
		t.Fatal(err)
	}
	t.Cleanup(func() { cmd.Process.Kill() })
	ready := make(chan bool, 1)
	go func() {
		scan := bufio.NewScanner(pipe)
		for scan.Scan() {
			if scan.Text() == marker {
				ready <- true
				return
			}
			if strings.Contains(scan.Text(), "FAILED") {
				break
			}
		}
		ready <- false
	}()
	select {
	case ok := <-ready:
		if !ok {
			t.Fatal("fixture startup failed")
		}
	case <-time.After(15 * time.Second):
		t.Fatal("fixture startup timed out")
	}
	return cmd
}
func stopFixtureChild(t *testing.T, cmd *exec.Cmd) {
	t.Helper()
	if goruntime.GOOS == "windows" {
		cmd.Process.Kill()
	} else {
		cmd.Process.Signal(os.Interrupt)
	}
	done := make(chan error, 1)
	go func() { done <- cmd.Wait() }()
	select {
	case err := <-done:
		if err != nil && goruntime.GOOS != "windows" {
			t.Fatal(err)
		}
	case <-time.After(5 * time.Second):
		t.Fatal("shutdown timeout")
	}
}
func TestTrustTunnelEncryptedRelayAndShutdown(t *testing.T) {
	cert, key := testCertificate(t)
	for _, mode := range []string{"h2", "h3"} {
		t.Run(mode, func(t *testing.T) {
			port := freePort(t)
			local := freePort(t)
			kind := "trusttunnel"
            user := "synthetic-user"
            pass := "synthetic-password"
            quic := mode == "h3"
            network := "tcp"
            if quic { network = "udp" }
            certPEM, _ := os.ReadFile(cert)
            keyPEM, _ := os.ReadFile(key)
            listener := map[string]any{"name":"peer","type":kind,"listen":"127.0.0.1","port":port,"users":[]map[string]string{{"username":user,"password":pass}},"network":[]string{network},"certificate":string(certPEM),"private-key":string(keyPEM)}
            proxy := map[string]any{"name":"proxy","type":kind,"server":"127.0.0.1","port":port,"username":user,"password":pass,"udp":true,"sni":"localhost","skip-cert-verify":false,"quic":quic}
            link:=fmt.Sprintf("trusttunnel://%s:%s@127.0.0.1:%d?sni=localhost&quic=%t",user,pass,port,quic)
            server, _ := json.Marshal(map[string]any{"mode": "rule", "log-level": "silent", "dns": map[string]bool{"enable": false}, "listeners": []any{listener}, "rules": []string{"MATCH,DIRECT"}})
			peer := startFixtureChild(t, server, "FIXTURE_READY", "ROVUNET_SUPPLEMENTAL_FIXTURE", "DISABLE_LOOPBACK_DETECTOR=1")
			runtime := map[string]any{"inbounds": []any{map[string]any{"listen": "127.0.0.1", "port": local, "protocol": "socks", "settings": map[string]any{"auth": "password", "accounts": []any{map[string]string{"user": "test", "pass": "pass"}}}}}, "outbounds": []any{map[string]any{"protocol": kind, "settings": proxy}, map[string]any{"protocol": "freedom"}}}
			raw, _ := json.Marshal(runtime)
			child := startFixtureChild(t, raw, "ROVUNET_TRUST_READY", "ROVUNET_TRUST_TEST_CHILD", "ROVUNET_TRUST_TEST_ROOT_CERT="+cert)
			target := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) { io.WriteString(w, "protocol25-real-payload") }))
			defer target.Close()
			address := netip.MustParseAddrPort(strings.TrimPrefix(target.URL, "http://"))
			tcp, _ := socksConnect(t, local, 1, address)
			tcp.Write([]byte("GET / HTTP/1.0\r\nHost: fixture\r\n\r\n"))
			body, err := io.ReadAll(tcp)
			tcp.Close()
			if err != nil || !strings.Contains(string(body), "protocol25-real-payload") {
				t.Fatalf("TCP relay: %v", err)
			}
			echo, err := net.ListenUDP("udp4", &net.UDPAddr{IP: net.IPv4(127, 0, 0, 1)})
			if err != nil {
				t.Fatal(err)
			}
			defer echo.Close()
			go func() {
				b := make([]byte, 1024)
				for {
					n, a, e := echo.ReadFromUDP(b)
					if e != nil {
						return
					}
					echo.WriteToUDP(b[:n], a)
				}
			}()
			control, relay := socksConnect(t, local, 3, netip.MustParseAddrPort("0.0.0.0:0"))
			defer control.Close()
			udp, err := net.DialUDP("udp4", nil, net.UDPAddrFromAddrPort(relay))
			if err != nil {
				t.Fatal(err)
			}
			defer udp.Close()
			udp.SetDeadline(time.Now().Add(8 * time.Second))
			ep := echo.LocalAddr().(*net.UDPAddr).Port
			frame := append([]byte{0, 0, 0, 1, 127, 0, 0, 1, byte(ep >> 8), byte(ep)}, []byte("udp-verified")...)
			udp.Write(frame)
			b := make([]byte, 1024)
			n, err := udp.Read(b)
			if err != nil || !strings.HasSuffix(string(b[:n]), "udp-verified") {
				t.Fatalf("UDP relay: %v", err)
			}
			control.Close()
			udp.Close()

            for _, key := range []string{"password","sni"} {
                before:=proxy[key]
                proxy[key]="incorrect.invalid"
                negativeLocal:=freePort(t)
                runtime["inbounds"].([]any)[0].(map[string]any)["port"]=negativeLocal
                negRaw,_:=json.Marshal(runtime)
                negChild:=startFixtureChild(t,negRaw,"ROVUNET_TRUST_READY","ROVUNET_TRUST_TEST_CHILD","ROVUNET_TRUST_TEST_ROOT_CERT="+cert)
                if receivedPayload(negativeLocal,address) {t.Fatalf("invalid %s accepted",key)}
                stopFixtureChild(t,negChild)
                proxy[key]=before
            }

			if runner := os.Getenv("ROVUNET_TRUST_RUNNER_DLL"); runner != "" {
				payload, _ := json.Marshal(map[string]any{"raw": link, "url": target.URL, "expect": false})
				cmd := exec.Command(os.Getenv("ROVUNET_TEST_DOTNET"), runner, "--protocol")
				cmd.Stdin = strings.NewReader(string(payload))
				if output, err := cmd.CombinedOutput(); err != nil {
					t.Fatalf("Windows Agent fixture %s: %v %s", mode, err, output)
				} else {
					t.Logf("Windows Agent %s: %s", mode, output)
				}
			}
			stopFixtureChild(t, child)
			stopFixtureChild(t, peer)
			bind, err := net.Listen("tcp", fmt.Sprintf("127.0.0.1:%d", local))
			if err != nil {
				t.Fatal("retained local listener", err)
			}
			bind.Close()
		})
	}
}

func TestMain(m *testing.M) {
	if os.Getenv("ROVUNET_SUPPLEMENTAL_FIXTURE") == "1" {
		runSupplementalFixture()
		os.Exit(0)
	}
	if os.Getenv("ROVUNET_TRUST_TEST_CHILD") == "1" {
		runSupplementalClient25()
		os.Exit(0)
	}
	os.Exit(m.Run())
}
func freePort(t *testing.T) int {
	l, e := net.ListenPacket("udp", "127.0.0.1:0")
	if e != nil {
		t.Fatal(e)
	}
	defer l.Close()
	return l.LocalAddr().(*net.UDPAddr).Port
}
func readN(t *testing.T, r io.Reader, n int) []byte {
	t.Helper()
	b := make([]byte, n)
	if _, e := io.ReadFull(r, b); e != nil {
		t.Fatal(e)
	}
	return b
}
func socksConnect(t *testing.T, p, command int, target netip.AddrPort) (net.Conn, netip.AddrPort) {
	t.Helper()
	s, e := net.DialTimeout("tcp", fmt.Sprintf("127.0.0.1:%d", p), 5*time.Second)
	if e != nil {
		t.Fatal(e)
	}
	s.SetDeadline(time.Now().Add(8 * time.Second))
	s.Write([]byte{5, 1, 2})
	if string(readN(t, s, 2)) != string([]byte{5, 2}) {
		t.Fatal("auth method")
	}
	s.Write([]byte{1, 4, 't', 'e', 's', 't', 4, 'p', 'a', 's', 's'})
	if readN(t, s, 2)[1] != 0 {
		t.Fatal("auth")
	}
	ip := target.Addr().As4()
	req := []byte{5, byte(command), 0, 1, ip[0], ip[1], ip[2], ip[3], byte(target.Port() >> 8), byte(target.Port())}
	s.Write(req)
	h := readN(t, s, 4)
	if h[1] != 0 || h[3] != 1 {
		t.Fatalf("SOCKS response %v", h)
	}
	a := readN(t, s, 6)
	addr := netip.AddrPortFrom(netip.AddrFrom4([4]byte{a[0], a[1], a[2], a[3]}), binary.BigEndian.Uint16(a[4:]))
	return s, addr
}

// Isolated test child: apply the synthetic root via the engine's normal
// custom-trust list, which ApplyConfig resets. The shipped helper has no
// fixture environment switch and never loads this certificate.
func runSupplementalClient25() {
	logrus.SetOutput(io.Discard)
	raw, err := io.ReadAll(os.Stdin)
	if err != nil {
		os.Exit(2)
	}
	encoded, address, authenticator, err := convert(raw)
	if err != nil {
		os.Exit(2)
	}
	C.SetHomeDir(os.TempDir())
	certificate, err := os.ReadFile(os.Getenv("ROVUNET_TRUST_TEST_ROOT_CERT"))
	if err != nil {
		os.Exit(2)
	}
	if ca.AddCertificate(string(certificate)) != nil {
		os.Exit(2)
	}
	cfg, err := config.Parse(encoded)
	if err != nil {
		os.Exit(2)
	}
	cfg.TLS.CustomTrustCert = append(cfg.TLS.CustomTrustCert, string(certificate))
	executor.ApplyConfig(cfg, true)
	defer executor.Shutdown()
	listener, err := newLocalListener(address, authenticator)
	if err != nil {
		os.Exit(2)
	}
	defer listener.Close()
	fmt.Println("ROVUNET_TRUST_READY")
	ch := make(chan os.Signal, 1)
	signal.Notify(ch, os.Interrupt)
	<-ch
}

func TestStrictRuntime(t *testing.T) {
    sample:=map[string]any{"inbounds":[]any{map[string]any{"listen":"127.0.0.1","port":21001,"protocol":"socks","settings":map[string]any{"auth":"password","accounts":[]any{map[string]string{"user":"test","pass":"pass"}}}}},"outbounds":[]any{map[string]any{"protocol":"trusttunnel","settings":map[string]any{"name":"proxy","type":"trusttunnel","server":"127.0.0.1","port":443,"username":"u","password":"p","sni":"localhost","skip-cert-verify":false,"quic":true,"udp":true}},map[string]any{"protocol":"freedom"}}}
    raw,_:=json.Marshal(sample)
    if _,_,_,err:=convert(raw);err!=nil {t.Fatal(err)}
    settings:=sample["outbounds"].([]any)[0].(map[string]any)["settings"].(map[string]any)
    for _,v:=range []any{true,"false",nil} {
        settings["skip-cert-verify"]=v
        raw,_=json.Marshal(sample)
        if _,_,_,e:=convert(raw);e==nil {t.Fatal("TLS bypass accepted")}
    }
    settings["skip-cert-verify"]=false
    sample["routing"]=map[string]any{"rules":[]any{map[string]any{"type":"field","outboundTag":"direct","network":"tcp,udp"}}}
    raw,_=json.Marshal(sample)
    if _,_,_,e:=convert(raw);e==nil {t.Fatal("direct fallback accepted")}
    delete(sample,"routing")
    sample["inbounds"].([]any)[0].(map[string]any)["settings"].(map[string]any)["auth"]="noauth"
    raw,_=json.Marshal(sample)
    if _,_,_,e:=convert(raw);e==nil {t.Fatal("noauth accepted")}
}

func receivedPayload(port int,target netip.AddrPort) bool {
    sock,err:=net.DialTimeout("tcp",fmt.Sprintf("127.0.0.1:%d", port),3*time.Second)
    if err!=nil{return false}
    defer sock.Close()
    sock.SetDeadline(time.Now().Add(5*time.Second))
    b:=make([]byte,2)
    if _,err=sock.Write([]byte{5,1,2});err!=nil{return false}
    if _,err=io.ReadFull(sock,b); err!=nil || b[1]!=2 {return false}
    if _,err=sock.Write([]byte{1,4,'t','e','s','t',4,'p','a','s','s'});err!=nil{return false}
    if _,err=io.ReadFull(sock,b);err!=nil || b[1]!=0{return false}
    ip:=target.Addr().As4()
    if _,err=sock.Write([]byte{5,1,0,1,ip[0],ip[1],ip[2],ip[3],byte(target.Port()>>8),byte(target.Port())});err!=nil{return false}
    h:=make([]byte,10)
    if _,err=io.ReadFull(sock,h);err!=nil || h[1]!=0{return false}
    if _,err=sock.Write([]byte("GET / HTTP/1.0\r\nHost: fixture\r\n\r\n"));err!=nil{return false}
    body,_:=io.ReadAll(sock)
    return strings.Contains(string(body),"protocol25-real-payload")
}
