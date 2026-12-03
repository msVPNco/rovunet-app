package main

import (
	"strings"
	"testing"
)

func TestKillSwitchRulesPermitPeersAndBlockAll(t *testing.T) {
	rules, err := killSwitchRules("utun90", true, []string{"192.0.2.7", "2001:db8::7"})
	if err != nil {
		t.Fatal(err)
	}
	for _, want := range []string{
		"pass quick on lo0 all",
		"pass quick on utun90 all",
		"pass quick to 192.0.2.7 keep state",
		"pass quick to 2001:db8::7 keep state",
		"pass quick to 192.168.0.0/16 keep state",
		"pass quick to fe80::/10 keep state",
		"block quick all",
	} {
		if !strings.Contains(rules, want) {
			t.Fatalf("missing rule %q in:\n%s", want, rules)
		}
	}
	if strings.Index(rules, "block quick all") < strings.Index(rules, "pass quick to 192.0.2.7") {
		t.Fatal("the block rule must be evaluated last")
	}
	if _, err := killSwitchRules("utun90", false, []string{"127.0.0.1"}); err == nil {
		t.Fatal("a loopback peer must be rejected")
	}
	if _, err := killSwitchRules("utun90; block all", false, []string{"192.0.2.7"}); err == nil {
		t.Fatal("an invalid interface name must be rejected")
	}
	without, err := killSwitchRules("utun90", false, []string{"192.0.2.7"})
	if err != nil {
		t.Fatal(err)
	}
	if strings.Contains(without, "192.168.0.0/16") {
		t.Fatal("LAN permits must be omitted when bypass LAN is off")
	}
}

func TestSplitBypassAndDNSRules(t *testing.T) {
	off := false
	cases := []struct {
		name string
		r    request
		want []string
		deny []string
	}{
		{"split", request{Action: "start", SocksPort: 1080, SocksUser: strings.Repeat("a", 64), SocksPassword: strings.Repeat("b", 64), SplitApps: []string{"Google Chrome"}},
			[]string{"PROCESS-NAME,Google Chrome,ROVUNET", "IP-CIDR,192.168.0.0/16,DIRECT,no-resolve", "DST-PORT,53,ROVUNET-DNS", "MATCH,DIRECT", "#ROVUNET"},
			[]string{"MATCH,ROVUNET"}},
		{"dns-off", request{Action: "start", SocksPort: 1080, SocksUser: strings.Repeat("a", 64), SocksPassword: strings.Repeat("b", 64), DnsProtection: &off},
			[]string{"DST-PORT,53,DIRECT", "#DIRECT", "MATCH,ROVUNET"},
			[]string{"#ROVUNET"}},
	}
	for _, c := range cases {
		t.Run(c.name, func(t *testing.T) {
			cfg, err := configuration(c.r, "/Applications/Rovunet.app/Contents/MacOS", nil)
			if err != nil {
				t.Fatal(err)
			}
			text := string(cfg)
			for _, want := range c.want {
				if !strings.Contains(text, want) {
					t.Fatalf("missing %q in:\n%s", want, text)
				}
			}
			for _, deny := range c.deny {
				if strings.Contains(text, deny) {
					t.Fatalf("unexpected %q in:\n%s", deny, text)
				}
			}
		})
	}
}

func TestKillSwitchRequestValidation(t *testing.T) {
	base := request{Action: "start", SocksPort: 1080, SocksUser: strings.Repeat("a", 64), SocksPassword: strings.Repeat("b", 64)}
	withKill := base
	withKill.KillSwitch = true
	if withKill.validate() == nil {
		t.Fatal("kill switch without peers or DNS protection must be rejected")
	}
	withKill.Peers = []string{"192.0.2.7"}
	if err := withKill.validate(); err != nil {
		t.Fatalf("valid kill switch request rejected: %v", err)
	}
	bad := base
	bad.Peers = []string{"127.0.0.1"}
	if bad.validate() == nil {
		t.Fatal("loopback peer must be rejected")
	}
	badApp := base
	badApp.SplitApps = []string{"a,b"}
	if badApp.validate() == nil {
		t.Fatal("a comma in a process name must be rejected")
	}
	status := request{Action: "status", BypassLan: boolPtr(true), DnsProtection: boolPtr(true)}
	if err := status.validate(); err != nil {
		t.Fatalf("status with safe defaults must be accepted: %v", err)
	}
}

func boolPtr(value bool) *bool { return &value }
