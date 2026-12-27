#!/bin/bash
# Non-privileged Darwin socketpair tests. No installed daemon, system routes or keys.
set -euo pipefail
umask 077
cd "$(dirname "$0")/.."
[[ "$(uname -s)" == Darwin && "$(id -u)" != 0 ]] || exit 2
source_dir=$(cd "$1" && pwd)
pin=3f27ef39f8c96bbfbc8b0b9bb10f5c9ef60149d8
[[ "$(git -C "$source_dir" rev-parse HEAD)" == "$pin" ]] || exit 3
export ROVUNET_PACKET_TEST_XRAY="$PWD/engines/osx-$(uname -m)/xray"
export ROVUNET_PACKET_CONFIG_DRIVER="$PWD/tests/Rovunet.TunFixture/bin/Release/net10.0/Rovunet.TunFixture"
[[ -x "$ROVUNET_PACKET_TEST_XRAY" && -x "$ROVUNET_PACKET_CONFIG_DRIVER" ]] || exit 4
unset ROVUNET_PACKET_TRANSPORT ROVUNET_PACKET_BAD_PIN ROVUNET_PACKET_NO_BOOTSTRAP ROVUNET_OPERATIONAL_SINGLE_PROFILE
mkdir -p artifacts
out=$(mktemp -d "$PWD/artifacts/packet-run.XXXXXX")
mkdir "$out/module"
git -C "$source_dir" archive "$pin" | tar -C "$out/module" -xf -
mkdir -p "$out/module/cmd/rovunet-tun"
cp native/tun/*.go native/tun/*.s "$out/module/cmd/rovunet-tun/"
CGO_ENABLED=0 go test -C "$out/module" -mod=readonly -tags with_gvisor -ldflags=-checklinkname=0 -c -o "$out/check" ./cmd/rovunet-tun
snapshot() {
    {
        netstat -rn | awk '$1=="default" {print $1,$2,$3,$4}'
        scutil --dns | grep -E 'nameserver|if_index|domain|flags' || true
        scutil --proxy
        ifconfig -l
    } | shasum -a 256 | cut -d' ' -f1
}
start=$(snapshot)
trap '[[ "$(snapshot)" == "$start" ]] || { echo "Network changed" >&2; exit 5; }' EXIT
"$out/check" -test.v -test.skip 'TestOperational|TestDarwinPacketPath|TestTunNetworkFixture' >"$out/unit.log" 2>&1
grep -q '^--- PASS: TestAuditTokenIdentifiesSocketPeer ' "$out/unit.log"
for mtu in 1500 1400 1360 1280; do
    for kind in basic ws xhttp trojan hy2; do
        [[ "$(snapshot)" == "$start" ]] || exit 5
        export ROVUNET_PACKET_TRANSPORT=$kind
        if [[ "$kind" == basic ]]; then unset ROVUNET_PACKET_TRANSPORT; fi
        log="$out/$mtu-$kind.log"
        ROVUNET_FIXTURE_MTU=$mtu "$out/check" -test.v -test.timeout=75s -test.run '^TestDarwinPacketPath$' >"$log" 2>&1
        grep -q "isolated channel MTU=$mtu " "$log"
        [[ "$(grep -c '    --- PASS: TestDarwinPacketPath/' "$log")" == 8 ]] || exit 6
        [[ "$(snapshot)" == "$start" ]] || exit 5
        echo "PASS $mtu $kind"
    done
done
for control in BAD_PIN NO_BOOTSTRAP; do
    log="$out/negative-$control.log"
    if env "ROVUNET_PACKET_$control=1" ROVUNET_PACKET_TRANSPORT=ws ROVUNET_FIXTURE_MTU=1360 \
        "$out/check" -test.v -test.timeout=75s -test.run '^TestDarwinPacketPath$' >"$log" 2>&1; then exit 7; fi
    [[ "$(grep -c '    --- FAIL: TestDarwinPacketPath/' "$log")" == 8 ]] || exit 8
    [[ "$(snapshot)" == "$start" ]] || exit 5
    echo "PASS rejected $control"
done
