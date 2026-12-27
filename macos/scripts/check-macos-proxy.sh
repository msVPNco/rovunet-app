#!/bin/bash
set -euo pipefail
# Run the existing tests in a normal Mac application context. This changes
# neither the checks nor the authorization flags. No privileged operations.
cd "$(dirname "$0")/.."
source="${1:-tests/Rovunet.ProxyTests/bin/Release/net10.0}"
test "$(uname -s)" = Darwin
test -x "$source/Rovunet.ProxyTests"
mkdir -p artifacts
out="$(mktemp -d "$PWD/artifacts/rovunet-proxy.XXXXXXXX")"
trap 'rm -rf "$out"' EXIT
root="$out/ProxyChecks.app"
mac="$root/Contents/MacOS"
managed="$root/Contents/Resources"
mkdir -p "$mac" "$managed"
plutil -create xml1 "$root/Contents/Info.plist"
for e in CFBundleExecutable:Rovunet.ProxyTests CFBundleName:ProxyChecks CFBundleIdentifier:org.rovunet.local.proxytests CFBundleVersion:1 CFBundlePackageType:APPL LSMinimumSystemVersion:15.0; do plutil -insert "${e%:*}" -string "${e#*:}" "$root/Contents/Info.plist"; done
cp "$source/Rovunet.ProxyTests" "$mac/"
export DOTNET_ROOT="${DOTNET_ROOT:-$(dirname "$(python3 -c 'import shutil, os; print(os.path.realpath(shutil.which("dotnet")))')")}"
for f in "$source"/*.dll "$source"/*.json;do
  name="${f##*/}"
  cp "$f" "$managed/"
  ln -s "../Resources/$name" "$mac/$name"
done
codesign --force --timestamp=none --sign - --entitlements packaging/Rovunet.entitlements "$root"
codesign --verify --strict --deep "$root"
"$mac/Rovunet.ProxyTests" "$out/checks"
