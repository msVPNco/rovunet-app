# Preview20 Windows TUN throughput audit (2026-12-23)

Baseline: release tag windows-v0.2.5-preview.20, commit e415af691a813b65d20aa312382e0c9f80bf8edc.
GitHub Actions 50679606112, artifact 17388372101: verified archive digest
22e0e17a4a15b9d85302e8ef0a07d48d7f9d00cc35d1bca2462681fb9330b514.
Candidate artifact 17388596352: verified archive digest
b30189e47dc4bde4c00f51ae161611531ecaa398a4f4821a0063c5085ee26d57;
all 2211 files in SOURCE-SHA256.json matched.

## Findings
- CI did run a real installed Windows broker/adapter. free-tun11.json passed four
  Free cases (WARP TCP, WARP TCP/UDP, Psiphon TCP, WARP+Psiphon TCP), verified
  virtual DNS and route/proxy restoration, and WARP non-DNS UDP. No kill-switch
  test was claimed. Cleanup passed.
- TunTrafficProbe.Check uses ResponseHeadersRead and never consumes the
  response body. Thus existing connectivity success is not a throughput test.
- The broker starts a separate pinned Xray TUN engine, forwards via loopback
  SOCKS to the Agent's route, uses MTU 1400 and owned physical peer routes.
  FreePeer11 snapshots established TCP peer addresses before activation.
  A second userspace TCP path, MTU/fragmentation, peer changes, DNS, or external
  upstream capacity are possible contributors, not established root causes.
- No production networking changes or release are justified without data.

## Benchmark
The QA-only fixture instruments the same installed agent and broker, preserving
the existing connectivity checks. Each of four existing cases performs two
2 MiB HTTPS downloads via Agent SOCKS before TUN, and two interleaved SOCKS and
two interface-bound TUN downloads after TUN activation. Public test endpoint:
speed.cloudflare.com; fixed HTTP/1.1, verified TLS, no redirect, no TUN direct
fallback, full body count, finite timeout. Report includes bytes, TTFB, elapsed
and effective Mbps. Initial exploratory gate: baseline >=1 Mbps, TUN >=50% of
both before and simultaneous SOCKS baselines, and SOCKS during TUN >=50% of
before. A slow/unavailable external baseline is inconclusive, not success.
This measures download, not upload or all protocols/owner conditions. A passing
cloud runner cannot exclude a problem on the owner's access network. No changes
to main, published bytes, tags or the owner's Windows machine.
