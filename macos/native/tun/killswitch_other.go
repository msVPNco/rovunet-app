//go:build !darwin

package main

import "errors"

func enableKillSwitch(string, bool, []string) error {
	return errors.New("MAC_TUN_KILL_SWITCH_UNAVAILABLE")
}

func disableKillSwitch() error { return nil }
