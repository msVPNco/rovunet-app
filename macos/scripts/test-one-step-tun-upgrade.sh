#!/bin/bash
# Repackage the exact accepted app component and its matching embedded TUN
# component as a single installation. Never weaken the root client's policy.
set -euo pipefail
test "${RUNNER_ENVIRONMENT:-}" = github-hosted
rid="$1"
source_run="$2"
source_sha="$3"
case "$rid" in
  osx-arm64) arch=AppleSilicon-arm64; old_sha=8430c5b9f773b6bc4437b01d5e457ed4dc185653d57220c2fb8a512a4a9c2a73 ;;
  osx-x64) arch=Intel-x64; old_sha=6dafe54c4f9faae2d4745043fe3e587caa64711431c1fc7957a7261426b33c95 ;;
  *) exit 2 ;;
esac
test "$(uname -m)" = "$(case "$rid" in osx-arm64) echo arm64;; osx-x64) echo x86_64;; esac)"
work="$(mktemp -d)"
trap 'sudo -n launchctl bootout system/org.rovunet.tun.helper >/dev/null 2>&1 || true; rm -rf "$work"' EXIT
out="$PWD/macos/artifacts/tun-upgrade/$rid"
mkdir -p "$out" "$work/components" "$work/review"
gh api "repos/$GH_REPO/actions/runs/$source_run" > "$work/run.json"
python3 - "$work/run.json" "$source_sha" <<'PY'
import json,sys
run=json.load(open(sys.argv[1]))
assert run["head_sha"]==sys.argv[2] and run["conclusion"]=="success",run
PY
gh run download "$source_run" --name "mac-beta34-review-$rid" --dir "$work/review"
(cd "$work/review"; shasum -a 256 -c SHA256SUMS.txt)
app_pkg="$work/review/Rovunet-macOS-0.2.1-beta.34-TUN-Verified-$arch.pkg"
test -f "$app_pkg"
pkgutil --expand-full "$app_pkg" "$work/expanded"
app="$(find "$work/expanded" -name Rovunet.app -type d -print)"
test -n "$app"
test "$(printf '%s\n' "$app" | wc -l | tr -d ' ')" = 1
client="$app/Contents/MacOS/engines/rovunet-tun"
helper_pkg="$app/Contents/Resources/Rovunet-TUN.pkg"
codesign --verify --deep --strict "$app"
python3 macos/scripts/verify-tun-package.py "$helper_pkg" "$client"
cp "$app_pkg" "$work/components/RovunetApp.pkg"
cp "$helper_pkg" "$work/components/RovunetTUN.pkg"
# Compose BOTH previously checked components. No new executable, no scripts
# from a user-writable installed app, and no broad trust of old CDHashes.
productbuild --synthesize --package "$work/components/RovunetApp.pkg" --package "$work/components/RovunetTUN.pkg" "$work/distribution.xml"
python3 - "$work/distribution.xml" <<'PY'
import sys,xml.etree.ElementTree as ET
p=sys.argv[1]
t=ET.parse(p)
r=t.getroot()
options=r.find('options')
if options is None: options=ET.SubElement(r,'options')
options.set('customize','never')
options.set('allow-external-scripts','no')
refs={ref.get('id') for ref in r.findall('.//pkg-ref')}
assert refs == {'org.rovunet.macos.development.pkg','org.rovunet.tun.helper.pkg'},refs
for choice in r.findall('choice'):
    if choice.find('pkg-ref') is not None:
        choice.set('start_selected','true')
        choice.set('start_enabled','false')
t.write(p,encoding='utf-8',xml_declaration=True)
PY
combined="$out/Rovunet-macOS-0.2.1-beta.34-TUN-Upgrade-$arch.pkg"
productbuild --distribution "$work/distribution.xml" --package-path "$work/components" "$combined"
# Real upgrade on a disposable runner from the pinned public Beta 34.
# The historical app and its explicit helper are installed before upgrading.
old="$work/previous.pkg"
curl -fL --retry 2 -o "$old" "https://github.com/msVPNco/rovunet-app/releases/download/macos-v0.2.1-beta.34/Rovunet-macOS-0.2.1-beta.34-$arch.pkg"
printf '%s  %s\n' "$old_sha" "$old" | shasum -a 256 -c -
sudo -n installer -allowUntrusted -pkg "$old" -target /
installed=/Applications/Rovunet.app
old_client="$installed/Contents/MacOS/engines/rovunet-tun"
sudo -n installer -allowUntrusted -pkg "$installed/Contents/Resources/Rovunet-TUN.pkg" -target /
root_helper=/Library/PrivilegedHelperTools/org.rovunet.tun.helper
policy=/Library/PrivilegedHelperTools/org.rovunet.tun.policy.json
cmp "$old_client" "$root_helper"
old_helper_sha="$(shasum -a 256 "$root_helper" | awk '{print $1}')"
# One Installer invocation must upgrade both the app and service, with no
# secondary helper installer or user modification of the policy.
sudo -n installer -allowUntrusted -pkg "$combined" -target /
codesign --verify --deep --strict "$installed"
cmp "$client" "$installed/Contents/MacOS/engines/rovunet-tun"
cmp "$client" "$root_helper"
new_helper_sha="$(shasum -a 256 "$root_helper" | awk '{print $1}')"
test "$old_helper_sha" != "$new_helper_sha"
test "$(stat -f %u "$policy")" = 0
test "$(stat -f %Lp "$policy")" = 644
cdhash="$(codesign -dv --verbose=4 "$installed/Contents/MacOS/engines/rovunet-tun" 2>&1 | sed -n 's/^CDHash=//p')"
python3 - "$policy" "$cdhash" <<'PY'
import json,sys
p=json.load(open(sys.argv[1]))
assert p['Version']==1 and sys.argv[2] in p['ClientCDHashes'], 'New client policy mismatch'
PY
# Preserve the strict acceptance gate: availability, 128 KiB HTTPS through
# utun, exact bytes and route restoration. This is not a user-machine test.
for attempt in {1..10}; do
  if [[ -S /var/run/rovunet-tun/control.sock ]]; then break; fi
  sleep 1
done
"$installed/Contents/MacOS/Rovunet" --review-package-check
python3 macos/scripts/test-installed-tun.py | tee "$out/installed-tun.json"
python3 - "$out/upgrade.json" "$rid" "$source_sha" "$source_run" "$old_sha" "$old_helper_sha" "$new_helper_sha" <<'PY'
import json,sys
path,rid,commit,run,oldpkg,old,new=sys.argv[1:]
with open(path,'w') as f:
    json.dump({'rid':rid,'source_commit':commit,'source_run':run,'previous_pkg_sha256':oldpkg,'old_helper_sha256':old,'new_helper_sha256':new,'one_installer_invocation':True,'exact_signed_client_and_root_helper_match':True,'new_code_hash_policy_verified':True,'developer_id_signed':False,'notarized':False},f,indent=2)
PY
(cd "$out"; shasum -a 256 *.pkg *.json > SHA256SUMS.txt)
