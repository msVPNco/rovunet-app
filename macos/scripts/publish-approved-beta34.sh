#!/bin/bash
set -euo pipefail
source_sha='034b4e07d3f4430d74d6e00fd07740ba08eba77a'
run_id='51045252806'
tag='macos-v0.2.1-beta.34'
version='0.2.1-beta.34'
repo='msVPNco/rovunet-app'
dist="$(pwd)/dist-beta34"
work="$(mktemp -d "$RUNNER_TEMP/rovunet-beta34.XXXXXX")"
mount=""
cleanup() {
  if [ -n "$mount" ]; then hdiutil detach "$mount" >/dev/null 2>&1 || true; fi
  rm -rf "$work"
}
trap cleanup EXIT
mkdir -p "$dist"

gh api "repos/$repo/actions/runs/$run_id" > "$work/run.json"
python3 - "$work/run.json" "$source_sha" <<'PY'
import json,sys
run=json.load(open(sys.argv[1]))
assert run['head_sha']==sys.argv[2] and run['conclusion']=='success' and run['status']=='completed'
PY

for rid in osx-arm64 osx-x64; do
  if [[ "$rid" == osx-arm64 ]]; then
    suffix='AppleSilicon-arm64'; hostarch='arm64'
    dmg_hash='80e5b135e03095a8b021ac07e2147a473217ebac8f225f5fe2f71cf5f3c46dcd'
    source_hash='4fdd3572de8ae52d88088c7c1f0ffede75d890eee6443bc5481252c180fa629b'
  else
    suffix='Intel-x64'; hostarch='x86_64'
    dmg_hash='f6dcfa8fe388cc6380537faf443d493049110cef36ed6541c420009b8f5d9abd'
    source_hash='0fc4b095562b16e6f20da254e09cb1671794ba5219ccf4e1a505b4c1414aba52'
  fi
  target="$work/$rid"
  mkdir -p "$target/artifact" "$target/root" "$target/mount"
  gh run download "$run_id" --repo "$repo" --name "mac-beta34-review-$rid" --dir "$target/artifact"
  dmg="$target/artifact/Rovunet-$version-$rid-review.dmg"
  correspondence="$target/artifact/trust22-corresponding-source-$rid.zip"
  printf '%s  %s\n' "$dmg_hash" "$dmg" | shasum -a 256 -c -
  printf '%s  %s\n' "$source_hash" "$correspondence" | shasum -a 256 -c -
  hdiutil verify "$dmg"
  mount="$target/mount"
  hdiutil attach -readonly -nobrowse -mountpoint "$mount" "$dmg"
  codesign --verify --strict --deep "$mount/Rovunet.app"
  /usr/bin/ditto "$mount/Rovunet.app" "$target/root/Rovunet.app"
  hdiutil detach "$mount"
  mount=""
  app="$target/root/Rovunet.app"
  python3 - "$app" "$rid" "$source_sha" <<'PY'
import json,pathlib,plistlib,sys
app=pathlib.Path(sys.argv[1])
info=json.loads((app/'Contents/Resources/BUILD-INFO.json').read_text(encoding='utf-8-sig'))
bundle=plistlib.loads((app/'Contents/Info.plist').read_bytes())
assert info['rid']==sys.argv[2] and info['macSourceCommit']==sys.argv[3] and info['version']=='0.2.1-beta.34',info
assert bundle['CFBundleIdentifier']=='org.rovunet.macos.development'
assert bundle['CFBundleVersion']=='0.1.7.34' and bundle['LSMinimumSystemVersion']=='15.0'
print('Exact tested source and architecture confirmed:',sys.argv[2])
PY
  codesign --verify --strict --deep "$app"
  file "$app/Contents/MacOS/Rovunet" | grep -F "$hostarch"
  # Preserve the application identity and its update path. Package only the app,
  # with no install scripts or operations on Application Support or Keychain.
  pkgbuild --analyze --root "$target/root" "$target/components.plist"
  python3 - "$target/components.plist" <<'PY'
import pathlib,plistlib,sys
p=pathlib.Path(sys.argv[1]); items=plistlib.loads(p.read_bytes())
assert len(items)==1 and items[0]['RootRelativeBundlePath']=='Rovunet.app'
items[0]['BundleIsRelocatable']=False
items[0]['BundleOverwriteAction']='upgrade'
p.write_bytes(plistlib.dumps(items))
PY
  pkgbuild --root "$target/root" --component-plist "$target/components.plist" \
    --identifier org.rovunet.macos.development.pkg --version 0.1.7.34 \
    --install-location /Applications "$target/Rovunet-App.pkg"
  cat > "$target/Distribution.xml" <<XML
<?xml version="1.0" encoding="utf-8"?>
<installer-gui-script minSpecVersion="2">
  <title>Rovunet macOS 0.2.1 Beta 34 — $suffix</title>
  <product id="org.rovunet.macos.development" version="0.1.7.34"/>
  <options customize="never" require-scripts="false" hostArchitectures="$hostarch" rootVolumeOnly="true"/>
  <domains enable_localSystem="true" enable_currentUserHome="false" enable_anywhere="false"/>
  <volume-check><allowed-os-versions><os-version min="15.0"/></allowed-os-versions></volume-check>
  <choices-outline><line choice="default"><line choice="rovunet"/></line></choices-outline>
  <choice id="default" title="Rovunet 0.2.1 Beta 34"/>
  <choice id="rovunet" visible="false"><pkg-ref id="org.rovunet.macos.development.pkg"/></choice>
  <pkg-ref id="org.rovunet.macos.development.pkg" version="0.1.7.34" onConclusion="none">Rovunet-App.pkg</pkg-ref>
  <pkg-ref id="org.rovunet.macos.development.pkg"><must-close><app id="org.rovunet.macos.development"/></must-close></pkg-ref>
</installer-gui-script>
XML
  pkg="$dist/Rovunet-macOS-$version-$suffix.pkg"
  productbuild --distribution "$target/Distribution.xml" --package-path "$target" "$pkg"
  pkgutil --expand-full "$pkg" "$target/expanded"
  python3 - "$app" "$target/expanded" "$hostarch" <<'PY'
import hashlib,os,pathlib,stat,sys,xml.etree.ElementTree as ET
app=pathlib.Path(sys.argv[1]); expanded=pathlib.Path(sys.argv[2])
dist=ET.parse(expanded/'Distribution').getroot()
assert dist.find('options').get('hostArchitectures')==sys.argv[3]
matches=[p for p in expanded.rglob('Rovunet.app') if p.is_dir()]
assert len(matches)==1,matches
extracted=matches[0]
def inventory(root):
    result={}
    for parent,dirs,files in os.walk(root,followlinks=False):
        for name in dirs+files:
            path=pathlib.Path(parent)/name
            key=path.relative_to(root).as_posix()
            mode=path.lstat().st_mode
            if stat.S_ISLNK(mode): result[key]=('link',os.readlink(path))
            elif stat.S_ISREG(mode):
                with path.open('rb') as inp: digest=hashlib.file_digest(inp,'sha256').hexdigest()
                result[key]=('file',digest,mode&0o111)
            elif stat.S_ISDIR(mode): result[key]=('directory',)
            else: raise ValueError(key)
    return result
before=inventory(app);after=inventory(extracted)
assert before==after, [k for k in sorted(set(before)|set(after)) if before.get(k)!=after.get(k)][:20]
for p in expanded.rglob('PackageInfo'):
    root=ET.parse(p).getroot()
    assert root.get('identifier')=='org.rovunet.macos.development.pkg'
    assert root.get('install-location')=='/Applications'
    assert root.find('scripts') is None
assert not list(expanded.rglob('Scripts'))
print(f'PKG verified: {len(before)} exact entries, digests, executable bits and relative symlink targets match tested app.')
print(extracted)
PY
  extracted="$(find "$target/expanded" -type d -name Rovunet.app -print)"
  codesign --verify --deep --strict "$extracted"
  # Execute the native package payload if the packaging runner architecture matches.
  if [[ "$(uname -m)" == "$hostarch" ]]; then
    "$extracted/Contents/MacOS/Rovunet" --review-package-check
    "$extracted/Contents/MacOS/Rovunet.Agent" --review-package-check
  fi
  cp "$correspondence" "$dist/"
done

python3 - "$dist" <<'PY'
import hashlib,json,pathlib,sys
out=pathlib.Path(sys.argv[1]);version='0.2.1-beta.34'
artifacts=[]
for rid,suffix in [('osx-arm64','AppleSilicon-arm64'),('osx-x64','Intel-x64')]:
    name=f'Rovunet-macOS-{version}-{suffix}.pkg'; path=out/name
    with path.open('rb') as f: digest=hashlib.file_digest(f,'sha256').hexdigest()
    artifacts.append(dict(rid=rid,minimumMacOS='15.0',fileName=name,size=path.stat().st_size,sha256=digest))
(out/'UPDATE-MANIFEST.json').write_text(json.dumps(dict(schemaVersion=1,publisher='msVPNco/rovunet-app',version=version,artifacts=artifacts),indent=2)+'\n')
PY
cat > "$dist/README-RELEASE-FA.txt" <<'EOF'
روونت macOS — نسخه آزمایشی 0.2.1 Beta 34
macOS 15 یا جدیدتر؛ بسته جداگانه Apple Silicon و Intel.
طراحی نمای باریک هماهنگ با اندروید، دکمه اتصال بزرگ‌تر در سمت راست نمای گسترده، فیلتر کشور، پنج مسیر سریع‌تر، پینگ محدود به فیلتر و حفظ Free.
تست‌های خودکار هر دو معماری موفق شدند. ID اجرای مرجع: 51045252806
بسته‌ها از برنامه دارای امضای آزمایشی بازبسته‌بندی شده‌اند؛ Developer ID/Notarization ندارند.
به‌روزرسانی فقط بسته برنامه را در Applications جایگزین می‌کند. نصب خودکار، حذف تنظیمات، داده‌ها یا Keychain اعمال نمی‌شود.
TUN عملی، بازیابی و نصب سخت‌افزاری مجدداً تأیید نشده‌اند. بسته سرویس TUN امضاشده جدید در این نسخه آزمایشی ارائه نمی‌شود.
پیش از نصب SHA-256 را تطبیق دهید.
EOF
cat > "$dist/RELEASE-NOTES.md" <<'EOF'
Rovunet macOS 0.2.1 Beta 34 (macOS 15+)

- Android-inspired compact layout and larger right-side Connect in expanded view.
- Source-scoped country and fastest-five filters, preserved ping order, TrustTunnel h2/h3 relay, official Rovunet Free metadata.
- Both native architecture CI runs passed, including shared regression, UI, protocol, DNS and network fixtures, engine integrity and packaged apphost smoke. The PKGs contain the same verified app bytes and symlinks as the review DMGs.
- This is a **prerelease**, ad-hoc application signature, unsigned installer, not notarized. Physical-device install, live public-network and privileged TUN acceptance are not established. The new signed TUN service package is not included.
- Source: 034b4e07d3f4430d74d6e00fd07740ba08eba77a
- [CI evidence](https://github.com/msVPNco/rovunet-app/actions/runs/51045252806).
- Architecture-specific PKGs and update manifest are provided. Verify SHA-256 before installing.
EOF
(cd "$dist"; shasum -a 256 *.pkg *.zip UPDATE-MANIFEST.json README-RELEASE-FA.txt > SHA256SUMS.txt; shasum -a 256 -c SHA256SUMS.txt)
