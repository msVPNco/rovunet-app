$ErrorActionPreference='Stop'
$root=(Get-Location).Path
$work=Join-Path $root 'work8'
New-Item -ItemType Directory $work | Out-Null
function Fetch-Pinned([string]$Url,[string]$File,[string]$Hash) {
  Invoke-WebRequest -Uri $Url -OutFile $File
  if ((Get-FileHash -LiteralPath $File).Hash -ne $Hash) {throw "Digest mismatch: $File"}
}
$base='https://github.com/msVPNco/rovunet-app/releases/download/windows-v0.2.5-preview.11/'
Fetch-Pinned ($base+'Rovunet-Windows-0.2.5-preview.11-source.zip') "$work/base.zip" '6f4bb0687ccbf283015cee2602fab29d9cbe5a5b1adb252e139bc14954051c8a'
Expand-Archive "$work/base.zip" -DestinationPath $work
python rv008/apply.py "$work/source"
if ($LASTEXITCODE) {throw 'Exact source patch failed'}
python rv008/check-source.py "$work/source"
if ($LASTEXITCODE) {throw 'Source hash validation failed'}
python rv008/speed18.py "$work/source"
if ($LASTEXITCODE) {throw 'Preview18 exact overlay validation failed'}
python rv008/modern22.py "$work/source"
if ($LASTEXITCODE) {throw 'Preview20 exact overlay validation failed'}
python rv008/repair23.py "$work/source"
if ($LASTEXITCODE) {throw 'Free checkpoint exact repair failed'}
# Fetch the complete, unmodified upstream Aether release, including licenses.
Fetch-Pinned 'https://github.com/CluvexStudio/Aether/releases/download/v2.5.0/aether-windows-x86_64.zip' "$work/aether.zip" '5e1200abf0c4ad0ed26677d4af8622b08aa4adb8005abd9bd28ed1e03102ed0e'
Expand-Archive "$work/aether.zip" -DestinationPath "$work/aether"
$exe=@(Get-ChildItem "$work/aether" -Recurse -Filter aether.exe)
if ($exe.Count -ne 1) {throw 'Unexpected Aether archive'}
$engineDir=Join-Path $work 'engines'
New-Item -ItemType Directory $engineDir | Out-Null
$aetherDir=Join-Path $engineDir 'aether'
New-Item -ItemType Directory $aetherDir | Out-Null
foreach($name in @('aether.exe','pt','LICENSES')) {
  $entry=Join-Path $exe[0].Directory.FullName $name
  if (!(Test-Path $entry)) {throw "Missing release component $name"}
  Copy-Item -LiteralPath $entry -Destination $aetherDir -Recurse
}
# The official archive digest is pinned above. Compile individual executable
# hashes into the agent, preserving the original package as provenance.
$a=(Get-FileHash "$aetherDir/aether.exe").Hash.ToLowerInvariant()
$p=(Get-FileHash "$aetherDir/pt/psiphon-tunnel-core.exe").Hash.ToLowerInvariant()
@"
namespace Rovunet.Core;
public static class FreeEnginePins08
{
    public const string Aether="$a";
    public const string Psiphon="$p";
}
"@ | Set-Content "$work/source/src/Rovunet.Core/FreeEnginePins08.cs" -Encoding utf8
New-Item -ItemType Directory "$work/reports" | Out-Null
@{archive='5e1200abf0c4ad0ed26677d4af8622b08aa4adb8005abd9bd28ed1e03102ed0e';aether=$a;psiphon=$p} | ConvertTo-Json | Set-Content "$work/reports/free-pins.json"
python "$work/source/scripts/check-locales.py"
if ($LASTEXITCODE) {throw 'Locale check'}
