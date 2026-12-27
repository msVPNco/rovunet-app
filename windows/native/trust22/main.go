// Rovunet's isolated, stdin-only TrustTunnel adapter.
package main

import (
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"os"
	"os/signal"
	"strconv"
	"strings"
	"syscall"

	"github.com/metacubex/mihomo/component/auth"
	"github.com/metacubex/mihomo/config"
	C "github.com/metacubex/mihomo/constant"
	"github.com/metacubex/mihomo/hub/executor"
	logrus "github.com/sirupsen/logrus"
)

type runtimeConfig struct {
	Inbounds []struct {
		Listen   string `json:"listen"`
		Port     int    `json:"port"`
		Protocol string `json:"protocol"`
		Settings struct {
			Auth     string `json:"auth"`
			Accounts []struct {
				User string `json:"user"`
				Pass string `json:"pass"`
			} `json:"accounts"`
		} `json:"settings"`
	} `json:"inbounds"`
	Outbounds []struct {
		Protocol string         `json:"protocol"`
		Settings map[string]any `json:"settings"`
	} `json:"outbounds"`
	Routing struct {
		Rules []struct {
			Type    string   `json:"type"`
			Tag     string   `json:"outboundTag"`
			Domains []string `json:"domain"`
			IPs     []string `json:"ip"`
			Network string   `json:"network"`
		} `json:"rules"`
	} `json:"routing"`
}

func convert(data []byte) ([]byte, string, auth.Authenticator, error) {
    var r runtimeConfig
    if err := json.Unmarshal(data, &r); err != nil {return nil,"",nil,err}
    invalid := errors.New("invalid trust runtime")
    if len(r.Inbounds)!=1 || len(r.Outbounds)!=2 || r.Outbounds[0].Protocol!="trusttunnel" || r.Outbounds[1].Protocol!="freedom" || len(r.Routing.Rules)!=0 {return nil,"",nil,invalid}
    in:=r.Inbounds[0]
    if in.Listen!="127.0.0.1" || in.Protocol!="socks" || in.Port<1 || in.Port>65535 || in.Settings.Auth!="password" || len(in.Settings.Accounts)!=1 {return nil,"",nil,invalid}
    a:=in.Settings.Accounts[0]
    if a.User=="" || a.Pass=="" {return nil,"",nil,invalid}
    proxy:=r.Outbounds[0].Settings
    allowed:=map[string]bool{"name":true,"type":true,"server":true,"port":true,"udp":true,"username":true,"password":true,"sni":true,"skip-cert-verify":true,"quic":true}
    for key:=range proxy { if !allowed[key] {return nil,"",nil,invalid} }
    for _,key:=range []string{"server","username","password","sni"} { v,ok:=proxy[key].(string); if !ok || strings.TrimSpace(v)=="" || len(v)>65535 || strings.ContainsAny(v,"\r\n\x00") {return nil,"",nil,invalid} }
    port,ok:=proxy["port"].(float64)
    if !ok || port<1 || port>65535 || port!=float64(int(port)) {return nil,"",nil,invalid}
    if _,ok:=proxy["quic"].(bool); !ok {return nil,"",nil,invalid}
    if proxy["type"]!="trusttunnel" || proxy["udp"]!=true || proxy["skip-cert-verify"]!=false {return nil,"",nil,invalid}
    proxy["name"]="proxy"
    cfg:=map[string]any{"mode":"rule","allow-lan":false,"bind-address":"127.0.0.1","ipv6":true,"log-level":"silent","find-process-mode":"off","geo-auto-update":false,
       "profile":map[string]bool{"store-selected":false,"store-fake-ip":false},"dns":map[string]bool{"enable":false},"ntp":map[string]bool{"enable":false},"tun":map[string]bool{"enable":false},
       "proxies":[]any{proxy},"rules":[]string{"MATCH,proxy"}}
    out,err:=json.Marshal(cfg)
    return out,"127.0.0.1:"+strconv.Itoa(in.Port),auth.NewAuthenticator([]auth.AuthUser{{User:a.User,Pass:a.Pass}}),err
}

func run() error {
	if len(os.Args) > 1 && (len(os.Args) != 2 || os.Args[1] != "--check") {
		return errors.New("arguments")
	}
	// Library logs can contain peer endpoints. Only fixed lifecycle markers leave this child.
	logrus.SetOutput(io.Discard)
	data, err := io.ReadAll(io.LimitReader(os.Stdin, 4*1024*1024+1))
	if err != nil || len(data) > 4*1024*1024 {
		return errors.New("input")
	}
	raw, address, authenticator, err := convert(data)
	if err != nil {
		return err
	}
	dir, err := os.MkdirTemp("", "rovunet-trust-")
	if err != nil {
		return err
	}
	defer os.RemoveAll(dir)
	C.SetHomeDir(dir)
	cfg, err := config.Parse(raw)
	if err != nil {
		return err
	}
	if len(os.Args) == 2 {
		for _, proxy := range cfg.Proxies {
			_ = proxy.Close()
		}
		return nil
	}
	executor.ApplyConfig(cfg, true)
	defer executor.Shutdown()
	listener, err := newLocalListener(address, authenticator)
	if err != nil {
		return err
	}
	defer listener.Close()
	fmt.Fprintln(os.Stdout, "ROVUNET_TRUST_READY")
	stop := make(chan os.Signal, 1)
	signal.Notify(stop, syscall.SIGTERM, syscall.SIGINT)
	defer signal.Stop(stop)
	<-stop
	return nil
}
func main() {
	if run() != nil {
		fmt.Fprintln(os.Stdout, "ROVUNET_TRUST_FAILED")
		os.Exit(1)
	}
}
