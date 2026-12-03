//go:build darwin

package main

import (
	"errors"
	"os"
	"os/exec"
	"path/filepath"
	"strings"
)

// enableKillSwitch loads a fail-closed pf anchor before the TUN is announced.
// Any failure aborts the start and flushes whatever was loaded, so a partial
// policy never outlives a failed connection attempt.
func enableKillSwitch(tunInterface string, bypassLan bool, peers []string) error {
	rules, e := killSwitchRules(tunInterface, bypassLan, peers)
	if e != nil {
		return e
	}
	if e = os.MkdirAll(filepath.Dir(killSwitchFile), 0755); e != nil {
		return errors.New("MAC_TUN_KILL_SWITCH_FAILED")
	}
	temp := killSwitchFile + ".tmp"
	if e = os.WriteFile(temp, []byte(rules), 0644); e != nil {
		return errors.New("MAC_TUN_KILL_SWITCH_FAILED")
	}
	if e = os.Rename(temp, killSwitchFile); e != nil {
		return errors.New("MAC_TUN_KILL_SWITCH_FAILED")
	}
	if e = ensureAnchorReference(); e != nil {
		_ = disableKillSwitch()
		return e
	}
	// "pf already enabled" is not a failure; the anchor still needs loading.
	_ = pfctl("-E")
	if e = pfctlStrict("-a", killSwitchAnchor, "-f", killSwitchFile); e != nil {
		_ = disableKillSwitch()
		return e
	}
	// The main ruleset must be reloaded for the anchor reference to evaluate.
	if e = pfctlStrict("-f", pfConfFile); e != nil {
		_ = disableKillSwitch()
		return e
	}
	return nil
}

// disableKillSwitch flushes the anchor rules. pf itself stays enabled because
// other software may rely on it; an empty anchor is inert.
func disableKillSwitch() error {
	if _, e := os.Stat(killSwitchFile); e != nil {
		return nil
	}
	if e := pfctlStrict("-a", killSwitchAnchor, "-F", "rules"); e != nil {
		// Flushing an anchor that was never loaded reports an error; treat an
		// empty anchor as successfully disabled.
		if out, e2 := pfctlOutput("-a", killSwitchAnchor, "-s", "rules"); e2 == nil && strings.TrimSpace(out) == "" {
			return nil
		}
		return e
	}
	return nil
}

func ensureAnchorReference() error {
	data, e := os.ReadFile(pfConfFile)
	if e != nil {
		return errors.New("MAC_TUN_KILL_SWITCH_FAILED")
	}
	if strings.Contains(string(data), `anchor "`+killSwitchAnchor+`"`) {
		return nil
	}
	backup := pfConfFile + ".rovunet-backup"
	if _, e = os.Stat(backup); os.IsNotExist(e) {
		if e = os.WriteFile(backup, data, 0644); e != nil {
			return errors.New("MAC_TUN_KILL_SWITCH_FAILED")
		}
	}
	addition := "\n" + pfConfMarker + "\nanchor \"" + killSwitchAnchor + "\"\n"
	if e = os.WriteFile(pfConfFile, append(data, []byte(addition)...), 0644); e != nil {
		return errors.New("MAC_TUN_KILL_SWITCH_FAILED")
	}
	return nil
}

func pfctlStrict(args ...string) error {
	if _, e := pfctlOutput(args...); e != nil {
		return errors.New("MAC_TUN_KILL_SWITCH_FAILED")
	}
	return nil
}

func pfctlOutput(args ...string) (string, error) {
	cmd := exec.Command("pfctl", args...)
	cmd.Env = []string{"PATH=/usr/bin:/bin:/usr/sbin:/sbin", "LANG=C"}
	output, e := cmd.CombinedOutput()
	return string(output), e
}

func pfctl(args ...string) error {
	_, e := pfctlOutput(args...)
	return e
}
