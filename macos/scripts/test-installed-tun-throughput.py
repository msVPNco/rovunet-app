#!/usr/bin/env python3
"""Measure exact installed TUN path using the existing authenticated TLS fixture."""
import importlib.util
import json
from pathlib import Path
import secrets
import subprocess
import time

spec = importlib.util.spec_from_file_location("smoke", Path(__file__).with_name("test-installed-tun.py"))
smoke = importlib.util.module_from_spec(spec)
spec.loader.exec_module(smoke)
# Original 128 KiB smoke still runs separately, unmodified.
smoke.PAYLOAD = secrets.token_bytes(8 * 1024 * 1024)
result = {"schema": 1, "synthetic_local_origin": True, "bytes_per_sample": len(smoke.PAYLOAD),
          "minimum_tun_mbps": 5, "samples": [], "route_restored": False, "passed": False}

def measure(relay, certificate, phase):
    user, password = (value.decode() for value in relay.credentials)
    args = ["/usr/bin/curl", "-q", "--silent", "--show-error", "--fail", "--max-time", "40",
            "--cacert", str(certificate), "--resolve", f"{smoke.HOST}:443:{smoke.TARGET}"]
    if phase == "tun":
        args += ["--noproxy", "*"]
    else:
        args += ["--noproxy", "", "--socks5", f"127.0.0.1:{relay.server_address[1]}",
                 "--proxy-user", f"{user}:{password}"]
    args += [f"https://{smoke.HOST}/"]
    relay.target_seen.clear()
    begin = time.monotonic()
    try:
        p = subprocess.run(args, stdout=subprocess.PIPE, stderr=subprocess.PIPE, timeout=45)
        body, code = p.stdout, p.returncode
    except subprocess.TimeoutExpired as e:
        body, code = e.stdout or b"", 124
    elapsed = max(time.monotonic() - begin, 0.001)
    actual = len(body)
    sample = {"phase": phase, "bytes": actual, "seconds": elapsed, "mbps": actual*8/elapsed/1e6,
              "curl_exit": code, "body_matches": body == smoke.PAYLOAD,
              "relay_seen": relay.target_seen.is_set()}
    result["samples"].append(sample)
    return code == 0 and sample["body_matches"] and sample["relay_seen"]

def benchmark(relay, certificate, original_interface):
    baseline_ok = all([measure(relay, certificate, "socks-before") for _ in range(2)])
    smoke.require(baseline_ok, "SOCKS fixture baseline incomplete")
    user, password = (value.decode() for value in relay.credentials)
    interface = None
    tests_ok = True
    with smoke.tun_client() as client:
        try:
            ready = smoke.exchange(client, timeout=40, Action="start", SocksPort=relay.server_address[1],
                                   SocksUser=user, SocksPassword=password, KillSwitch=False)
            interface = ready["Interface"]
            smoke.require(ready["State"] == "active" and ready["DNS"] and ready["IPv6"],
                          "TUN activation failed")
            smoke.require(interface.startswith("utun") and smoke.route_interface() == interface,
                          "Fixture destination not routed through TUN")
            result["interface"] = interface
            for _ in range(2):
                tests_ok = measure(relay, certificate, "socks-during") and tests_ok
                smoke.require(smoke.route_interface() == interface, "TUN route changed during benchmark")
                tests_ok = measure(relay, certificate, "tun") and tests_ok
        finally:
            try:
                if interface and interface.startswith("utun"):
                    stopped = smoke.exchange(client, timeout=10, Action="stop")
                    smoke.require(stopped["State"] == "disconnected", "TUN stop failed")
            finally:
                client.stdin.close()
                try:
                    client.wait(timeout=10)
                except subprocess.TimeoutExpired:
                    client.kill()
                    client.wait()
    result["route_restored"] = (interface not in smoke.command("/sbin/ifconfig", "-l").decode().split()
                                and smoke.route_interface() == original_interface)
    for phase in ("socks-before", "socks-during", "tun"):
        rates = [x["mbps"] for x in result["samples"] if x["phase"] == phase]
        result[phase+"_mean_mbps"] = sum(rates)/len(rates) if rates else None
    # In a local loopback fixture SOCKS can be much faster than a real WAN;
    # enforce full bodies, route restoration and a conservative stall gate,
    # report ratios but do not conflate loopback overhead with WAN performance.
    result["passed"] = (tests_ok and len(result["samples"]) == 6 and result["route_restored"]
                        and all(x["mbps"] >= result["minimum_tun_mbps"]
                                for x in result["samples"] if x["phase"] == "tun"))

smoke.test_tls_through_tun = benchmark
try:
    smoke.main()
except Exception as exc:
    # Errors from subprocesses are not echoed with fixture arguments.
    result["error"] = type(exc).__name__ + (": " + str(exc) if isinstance(exc, RuntimeError) else "")
finally:
    print(json.dumps(result, indent=2))
if not result["passed"]:
    raise SystemExit(1)
