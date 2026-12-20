param([switch]$Installed)
$ErrorActionPreference='Stop'
$work=(Resolve-Path 'work8').Path
$src="$work/trust22-upstream"
if($Installed){
  $test="$work/source/tests/Rovunet.Protocol25RuntimeTests/bin/Release/net10.0-windows"
  if(!(Test-Path "$test/Rovunet.Protocol25RuntimeTests.dll")){throw 'Agent harness missing'}
  Copy-Item "$work/output/payload/engines" "$test/engines" -Recurse -Force
  $env:ROVUNET_TRUST_RUNNER_DLL="$test/Rovunet.Protocol25RuntimeTests.dll"
  $env:ROVUNET_TEST_DOTNET=(Get-Command dotnet).Source
  Push-Location $src
  try{
    go test -count=1 -v -timeout 8m ./cmd/rovunet-trust
    if($LASTEXITCODE){throw 'Installed production engine TLS rejection / native relay failed'}
  }finally{Pop-Location;Remove-Item Env:ROVUNET_TRUST_RUNNER_DLL -ErrorAction SilentlyContinue}
  @{passed=$true;scope='H2/H3 real TCP and private UDP; wrong credentials/SNI; installed Agent refuses untrusted certificate and cleans up';engine=(Get-FileHash "$work/output/payload/engines/rovunet-trust.exe").Hash}|ConvertTo-Json|Set-Content "$work/reports/trust22-runtime.json"
  return
}
$pin='3f27ef39f8c96bbfbc8b0b9bb10f5c9ef60149d8'
git clone --filter=blob:none --no-checkout https://github.com/MetaCubeX/mihomo.git $src
if($LASTEXITCODE){throw 'Mihomo checkout failed'}
git -C $src config core.autocrlf false
if($LASTEXITCODE){throw 'Git line ending config failed'}
git -C $src checkout --detach $pin
if($LASTEXITCODE -or (git -C $src rev-parse HEAD) -ne $pin){throw 'Mihomo source pin mismatch'}
# Git's /dev/null sentinel must not carry a CR character from the archived Windows patch.
$rawPatch=[IO.File]::ReadAllText("$work/source/native-patches/mihomo/6780eeeb.patch")
$normalizedPatch="$work/trust22-upstream.patch"
$normalized=$rawPatch.Replace("`r`n","`n").Replace("diff --git a/adapter/inbound/util_test.go b/adapter/inbound/util_test.go`n--- /dev/null","diff --git a/adapter/inbound/util_test.go b/adapter/inbound/util_test.go`nnew file mode 100644`n--- /dev/null")
[IO.File]::WriteAllText($normalizedPatch,$normalized,[Text.UTF8Encoding]::new($false))
git -C $src apply --check $normalizedPatch
if($LASTEXITCODE){throw 'Exact SOCKS fix preflight failed'}
git -C $src apply $normalizedPatch
if($LASTEXITCODE){throw 'Exact SOCKS fix failed'}
Copy-Item "$work/source/native/trust22" "$src/cmd/rovunet-trust" -Recurse
$env:CGO_ENABLED='0'
$env:GOOS='windows'
$env:GOARCH='amd64'
$env:GOTOOLCHAIN='local'
Push-Location $src
try{
  if((go version) -notmatch 'go1\.27\.3 windows/amd64'){throw 'Go compiler version mismatch'}
  gofmt -w cmd/rovunet-trust
  if($LASTEXITCODE){throw 'gofmt failed'}
  go test -count=1 -v -timeout 8m ./cmd/rovunet-trust
  if($LASTEXITCODE){throw 'TrustTunnel native real relay tests failed'}
  go build -mod=readonly -trimpath -buildvcs=false -ldflags "-s -w" -o "$work/engines/rovunet-trust.exe" ./cmd/rovunet-trust
  if($LASTEXITCODE){throw 'TrustTunnel build failed'}
  git add -A
  if($LASTEXITCODE){throw 'Corresponding native source staging failed'}
  $tree=(git write-tree).Trim()
  if($LASTEXITCODE){throw 'Corresponding native source tree failed'}
  git archive --format=zip -o "$work/trust22-corresponding-source.zip" $tree
  if($LASTEXITCODE){throw 'Corresponding native source archive failed'}
}finally{Pop-Location}
$sha=(Get-FileHash "$work/engines/rovunet-trust.exe").Hash.ToLowerInvariant()
@{file='rovunet-trust.exe';sha256=$sha;source=$pin;patch='6780eeeb27c7eda5e79a6310a4f7f91ba7cb725d';go=(go version);correspondingSourceSha256=(Get-FileHash "$work/trust22-corresponding-source.zip").Hash.ToLowerInvariant()}|ConvertTo-Json|Set-Content "$work/source/engines/trust22-pins.json"
"namespace Rovunet.Core; public static class TrustEnginePins22 { public const string Sha256 = ""$sha""; }" | Set-Content "$work/source/src/Rovunet.Core/TrustEnginePins22.cs" -Encoding utf8
