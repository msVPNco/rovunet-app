param(
  [Parameter(Mandatory=$true)][string]$Dotnet,
  [Parameter(Mandatory=$true)][string]$MakeNsis,
  [Parameter(Mandatory=$true)][string]$EngineDirectory,
  [Parameter(Mandatory=$true)][string]$OutputDirectory,
  [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-f]{40}$')][string]$SourceRevision,
  # Owner-only Debug package that carries the Rovunet Free test key. It is never
  # publishable: the output directory must name a debug folder, and the public
  # release path below still refuses to run with the key present.
  [switch]$DebugFree,
  # Owner decision (2026-11-25): the public 0.2.0 package carries the Rovunet
  # Free v2 trust values so the official source works out of the box. The values
  # are read from the owner's local secrets file at build time and never enter
  # the repository or the source archive.
  [switch]$PublicFree,
  [string]$FreeSecretsPath = $env:ROVUNET_FREE_CLIENT_TRUST_PATH,
  [string]$OpenVpnMsi
)
$ErrorActionPreference = 'Stop'
$sourceRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
[xml]$buildProperties = Get-Content -LiteralPath (Join-Path $sourceRoot 'Directory.Build.props') -Raw
$packageVersion = [string]$buildProperties.Project.PropertyGroup.Version
if ($packageVersion -notmatch '^\d+\.\d+\.\d+(-[A-Za-z0-9.]+)?$') { throw 'Invalid package version.' }
$outputRoot = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $outputRoot) { throw 'Choose a fresh output folder.' }
$Dotnet = [IO.Path]::GetFullPath($Dotnet)
$MakeNsis = [IO.Path]::GetFullPath($MakeNsis)
$EngineDirectory = [IO.Path]::GetFullPath($EngineDirectory)
if ((& $MakeNsis /VERSION).Trim() -ne 'v3.09') { throw 'Pinned NSIS 3.09 is required.' }
# A public package must never embed the debug Rovunet Free trust values. They only
# exist in the gitignored local props file used for owner-side Debug builds.
$debugFreeBuild = $false
$debugFreeProps = Join-Path $sourceRoot 'free-v2.local.props'
if (Test-Path -LiteralPath $debugFreeProps) {
  [xml]$debugFree = Get-Content -LiteralPath $debugFreeProps -Raw
  $debugFreeValues = @($debugFree.Project.PropertyGroup | ForEach-Object { $_.RovunetFreeAesKey; $_.RovunetFreePublicKey; $_.RovunetFreeCatalogAddress }) | Where-Object { $_ }
  if ($debugFreeValues.Count -gt 0) {
    if (-not $DebugFree) { throw 'Debug Rovunet Free keys are present; remove free-v2.local.props before a public package.' }
    if ($outputRoot -notmatch '(?i)(^|\\)debug[^\\]*($|\\)') { throw 'A Debug Free package must be written to a folder whose name starts with "debug".' }
    Write-Warning 'DEBUG FREE BUILD: this installer carries the Rovunet Free test key and must never be published.'
    $debugFreeBuild = $true
  }
}
New-Item -ItemType Directory -Path $outputRoot | Out-Null
if ($debugFreeBuild) { Set-Content -LiteralPath (Join-Path $outputRoot 'DEBUG-FREE-BUILD.txt') -Encoding utf8 -Value 'Owner-only Debug build with the Rovunet Free v2 test key. Never publish this package.' }
# A public build that ships the official Free source. The trust values are read
# once from the owner's local file and handed to MSBuild through the child
# process environment, so they are never written into the repository, the
# command line, the source manifest or this script's output.
$freeValuesPinned = $false
if ($PublicFree) {
  if ($DebugFree -or [string]::IsNullOrWhiteSpace($FreeSecretsPath) -or
      -not (Test-Path -LiteralPath $FreeSecretsPath -PathType Leaf)) {
    throw 'Public Free needs an explicit owner client-trust file via -FreeSecretsPath or ROVUNET_FREE_CLIENT_TRUST_PATH.'
  }
  $freeSecrets = Get-Content -LiteralPath $FreeSecretsPath -Raw | ConvertFrom-Json
  # A signed historical feed can still verify but have no eligible routes.
  # Legacy recognition is for migrating saved subscriptions only.
  $catalog = $null
  if (-not [Uri]::TryCreate([string]$freeSecrets.catalog_address,[UriKind]::Absolute,[ref]$catalog) -or
      $catalog.Scheme -ne 'https' -or $catalog.AbsolutePath -match '/feature/free-v2-encrypted-single-configs/free/v2/catalog\.json$') {
    throw 'Retired or invalid Free catalog. Supply the current owner client trust configuration.'
  }
  foreach ($name in @('key_id','aes_key_base64','public_key_base64','catalog_address')) {
    if ([string]::IsNullOrWhiteSpace([string]$freeSecrets.$name)) { throw "Free v2 secrets file has no $name." }
  }
  $env:RovunetFreeAesKey = [string]$freeSecrets.aes_key_base64
  $env:RovunetFreePublicKey = [string]$freeSecrets.public_key_base64
  $env:RovunetFreeCatalogAddress = [string]$freeSecrets.catalog_address
  $env:RovunetFreeKeyId = [string]$freeSecrets.key_id
  $freeValuesPinned = $true
  Set-Content -LiteralPath (Join-Path $outputRoot 'PUBLIC-FREE-BUILD.txt') -Value 'Official Free enabled from owner settings. Internal review only.'
  Write-Warning 'PUBLIC FREE BUILD: the package carries the Rovunet Free v2 catalog key.'
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
# Single-file setup publishing adds ILLink dependencies. Restore with the exact
# publish properties before freezing the source/lock files, then never restore
# during publish. A source archive must describe the package that was built.
Push-Location $sourceRoot
try {
  foreach($project in @('src/Rovunet.Desktop','src/Rovunet.Agent','tests/Rovunet.WindowsSmoke','experimental/Rovunet.NetworkBroker')) {
    & $Dotnet restore $project -r win-x64 -p:SelfContained=true
    if($LASTEXITCODE -ne 0){throw 'Pre-snapshot restore failed.'}
  }
  & $Dotnet restore installer/Rovunet.Setup -r win-x64 -p:SelfContained=true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
  if($LASTEXITCODE -ne 0){throw 'Pre-snapshot setup restore failed.'}
} finally {Pop-Location}
$commit = $SourceRevision
$revision = $commit
$sourceFiles = @(Get-ChildItem -LiteralPath $sourceRoot -Recurse -File | Where-Object {
  $relative = [IO.Path]::GetRelativePath($sourceRoot,$_.FullName)
  $relative -notmatch '(^|\\)(bin|obj|\.git|artifacts)(\\|$)' -and ($relative -notmatch '^engines\\' -or $relative -in @('engines\pins.json','engines\transports-pins.json','engines\tor-manifest.json','engines\supplemental-pins.json','engines\handshake-pins.json','engines\trust22-pins.json')) -and $relative -notmatch '\.bak-' -and $relative -ne 'SOURCE-SHA256.json' -and $relative -notin @('free-v2.local.props','local.properties') -and $_.Name -notin @('free-v2.local.props','local.properties')
})
$sourceManifest = @(foreach ($file in $sourceFiles) { @{ path=[IO.Path]::GetRelativePath($sourceRoot,$file.FullName).Replace('\','/'); sha256=(Get-FileHash -LiteralPath $file.FullName).Hash.ToLowerInvariant(); bytes=$file.Length } })
$sourceManifest | ConvertTo-Json -Depth 3 | Set-Content (Join-Path $outputRoot 'SOURCE-SHA256.json') -Encoding utf8
Add-Type -AssemblyName System.IO.Compression
$sourceStream = [IO.File]::Create((Join-Path $outputRoot "Rovunet-Windows-$packageVersion-source.zip"))
$sourceZip = [IO.Compression.ZipArchive]::new($sourceStream,[IO.Compression.ZipArchiveMode]::Create)
try { foreach ($file in $sourceFiles) { [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($sourceZip,$file.FullName,'source/'+[IO.Path]::GetRelativePath($sourceRoot,$file.FullName).Replace('\','/'),[IO.Compression.CompressionLevel]::Optimal) | Out-Null } }
finally { $sourceZip.Dispose(); $sourceStream.Dispose() }
Push-Location $sourceRoot
try {
  foreach ($entry in @(@('src/Rovunet.Desktop','desktop'),@('src/Rovunet.Agent','agent'),@('tests/Rovunet.WindowsSmoke','smoke'),@('experimental/Rovunet.NetworkBroker','broker'))) {
    $publishArgs = @("-p:SourceRevisionId=$revision")
    & $Dotnet publish $entry[0] -c Release -r win-x64 --self-contained true --no-restore -m:1 @publishArgs -o (Join-Path $outputRoot $entry[1])
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
  }
  $stage = Join-Path $outputRoot 'payload'
  New-Item -ItemType Directory -Path $stage | Out-Null
  Copy-Item -Path (Join-Path $outputRoot 'desktop/*') -Destination $stage -Recurse
  foreach ($entry in @(@('agent','Rovunet.Agent'),@('smoke','Rovunet.WindowsSmoke'),@('broker','Rovunet.NetworkBroker'))) {
    foreach ($shared in @('Rovunet.Core.dll','Rovunet.Platform.dll')) {
      if ((Get-FileHash (Join-Path $outputRoot "$($entry[0])/$shared")).Hash -ne (Get-FileHash (Join-Path $stage $shared)).Hash) { throw 'Shared assembly mismatch.' }
    }
    foreach ($ext in @('.exe','.dll','.deps.json','.runtimeconfig.json')) { Copy-Item -LiteralPath (Join-Path $outputRoot "$($entry[0])/$($entry[1])$ext") -Destination $stage }
  }
  # Verify the exact offline shell before it can enter the installer.
  $shellSource = Join-Path $sourceRoot 'src/Rovunet.Desktop/HtmlShell'
  $shellStage = Join-Path $stage 'HtmlShell'
  foreach ($asset in Get-ChildItem -LiteralPath $shellSource -Recurse -File) {
    $relativeAsset = [IO.Path]::GetRelativePath($shellSource, $asset.FullName)
    $publishedAsset = Join-Path $shellStage $relativeAsset
    if (!(Test-Path -LiteralPath $publishedAsset -PathType Leaf) -or
        (Get-FileHash -LiteralPath $publishedAsset -Algorithm SHA256).Hash -ne
        (Get-FileHash -LiteralPath $asset.FullName -Algorithm SHA256).Hash) {
      throw "Missing or mismatched desktop asset: $relativeAsset"
    }
  }
  $fontRoot = Join-Path $shellStage 'fonts'
  $fontSheet = Get-Content -LiteralPath (Join-Path $fontRoot 'fonts.css') -Raw
  $fontManifest = Get-Content -LiteralPath (Join-Path $fontRoot 'font-provenance.json') -Raw | ConvertFrom-Json
  foreach ($family in $fontManifest.fonts) {
    if (!(Test-Path -LiteralPath (Join-Path $fontRoot $family.license_file) -PathType Leaf)) { throw "Missing font license: $($family.family)" }
    foreach ($face in $family.files) {
      $fontPath = Join-Path $fontRoot $face.name
      if (!$fontSheet.Contains("url($($face.name))") -or
          (Get-FileHash -LiteralPath $fontPath -Algorithm SHA256).Hash -ne $face.sha256) {
        throw "Unresolved or mismatched font: $($face.name)"
      }
    }
  }
  $pins = @{
    'rovunet-extra.exe'='e38d18c63dc5d0b20621911ee1ecc2e9ebc56ac5cad52bbad65ec5b352cd6647'
    'xray.exe'='d5b558191cccb1e92a5772b68b8cab67717b26f634b0f15153215f65ae982a7e'
    'rovunet-transports.exe'='70059ed5ce15d1754d392d9e948b4001c049058cbdfd1902c48b6bc014c3d97a'
    'naive.exe'='ecf6f56a834a3e945e703ddb766b32c8c474e9767d472bb0b45177c33300aa79'
    'slipstream-client.exe'='206b43eacdae8c035176e458005117b7874d22ad82d896f01524f247bae6f43c'
    'rovunet-awg.exe'='60f283a80f00ed004839cf3fb8e9a129163a3bba3d4ba9f8017bc8af3a51a3fa'
    'rovunet-handshake.exe'='6bbc096a48a349de766d8ac5d84877d3981fe919649ca0b832acff33889b1b1a'
  }
  New-Item -ItemType Directory -Path (Join-Path $stage 'engines') | Out-Null
  $handshakePin=Get-Content -LiteralPath (Join-Path $sourceRoot 'engines\handshake-pins.json') -Raw|ConvertFrom-Json
  if($handshakePin.file -ne 'rovunet-handshake.exe' -or $handshakePin.sha256 -ne $pins['rovunet-handshake.exe']){throw 'Handshake provenance pin mismatch'}
  $trustPin=Get-Content -LiteralPath (Join-Path $sourceRoot 'engines\trust22-pins.json') -Raw|ConvertFrom-Json
  if($trustPin.file -ne 'rovunet-trust.exe' -or $trustPin.sha256 -notmatch '^[0-9a-f]{64}$' -or $trustPin.source -ne '3f27ef39f8c96bbfbc8b0b9bb10f5c9ef60149d8'){throw 'TrustTunnel provenance pin missing'}
  $pins['rovunet-trust.exe']=$trustPin.sha256
  Copy-Item -LiteralPath (Join-Path $sourceRoot 'engines\trust22-pins.json') -Destination (Join-Path $stage 'engines')
  foreach ($name in $pins.Keys) {
    $engine = Join-Path $EngineDirectory $name
    if ((Get-FileHash -LiteralPath $engine).Hash -ne $pins[$name]) { throw "Engine hash mismatch: $name" }
    Copy-Item -LiteralPath $engine -Destination (Join-Path $stage 'engines')
  }
  $torManifest=Join-Path $EngineDirectory 'tor-manifest.json'
  if((Get-FileHash -LiteralPath $torManifest).Hash.ToLowerInvariant() -ne '46ba15e787d7734923a6eb764268d9c4933e173d008e6bb43bfe1d3cb6ffe414'){throw 'Tor manifest mismatch'}
  $torRoot=Join-Path $EngineDirectory 'tor'
  foreach($entry in (Get-Content -LiteralPath $torManifest -Raw|ConvertFrom-Json)){
    $path=[IO.Path]::GetFullPath((Join-Path $torRoot $entry.path));if(!$path.StartsWith([IO.Path]::GetFullPath($torRoot)+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Unsafe Tor entry'}
    if((Get-FileHash -LiteralPath $path).Hash.ToLowerInvariant() -ne $entry.sha256){throw 'Tor file hash mismatch'}
  }
  Copy-Item -LiteralPath $torRoot -Destination (Join-Path $stage 'engines') -Recurse
  Copy-Item -LiteralPath $torManifest -Destination (Join-Path $stage 'engines')
  # OpenVPN 2.7.9 (OpenVPN Inc. signed MSI) plus the WireGuard LLC signed Wintun
  # driver. Every runtime file is pinned: the engine loads its DLLs from its own
  # folder, so a missing or swapped file must stop packaging, not degrade at run time.
  $openvpnPins = @{
    'openvpn.exe'='57752886d3aa913a77709095acfd45653ef41a8d25020480bfcbf5180b91f3d5'
    'wintun.dll'='e5da8447dc2c320edc0fc52fa01885c103de8c118481f683643cacc3220dafce'
    'libcrypto-3-x64.dll'='5bf6baefaa178618a3bfc1a6c6a89e4442f09d8939012b172a289203318c1d15'
    'libssl-3-x64.dll'='7100585d029b591e4dbfbf9fbfd31f1d8d46100c4804f1effc05c36d07204767'
    'libpkcs11-helper-1.dll'='f0c04a2e26f9225fbe39d4955bae938336b132b0b46fdda9dcc550d673974ce2'
    'vcruntime140.dll'='c51c64dfb7c445ecf0001f69c27e13299ddcfba0780efa72b866a7487b7491c7'
  }
  $openvpnSource = Join-Path $EngineDirectory 'openvpn'
  $openvpnStage = Join-Path $stage 'engines\openvpn'
  New-Item -ItemType Directory -Path $openvpnStage -Force | Out-Null
  foreach ($name in $openvpnPins.Keys) {
    $file = Join-Path $openvpnSource $name
    if (!(Test-Path -LiteralPath $file)) { throw "OpenVPN engine file missing: $name" }
    if ((Get-FileHash -LiteralPath $file).Hash.ToLowerInvariant() -ne $openvpnPins[$name]) { throw "OpenVPN engine hash mismatch: $name" }
    Copy-Item -LiteralPath $file -Destination $openvpnStage
  }
  Copy-Item -LiteralPath (Join-Path $EngineDirectory 'supplemental-pins.json') -Destination (Join-Path $stage 'engines')
  # The optional network service loads the same pinned WireGuard LLC Wintun DLL
  # next to xray.exe; it is copied here, not resolved from PATH.
  $wintun = Join-Path $openvpnSource 'wintun.dll'
  if (!(Test-Path -LiteralPath $wintun)) { throw 'Wintun DLL missing for the network service.' }
  if ((Get-FileHash -LiteralPath $wintun).Hash.ToLowerInvariant() -ne $openvpnPins['wintun.dll']) { throw 'Wintun hash mismatch for the network service.' }
  Copy-Item -LiteralPath $wintun -Destination (Join-Path $stage 'engines\wintun.dll')
  Copy-Item -LiteralPath (Join-Path $sourceRoot 'engines\handshake-pins.json') -Destination (Join-Path $stage 'engines')
  $freeRoot=Join-Path $EngineDirectory 'aether'
  $freePins=Get-Content (Join-Path $sourceRoot 'src/Rovunet.Core/FreeEnginePins08.cs') -Raw
  foreach($entry in @(@('Aether','aether.exe'),@('Psiphon','pt/psiphon-tunnel-core.exe'))){
    if($freePins -notmatch ('const string '+$entry[0]+'="([a-f0-9]{64})"')){throw 'Missing free engine pin'}
    if((Get-FileHash (Join-Path $freeRoot $entry[1])).Hash -ne $Matches[1]){throw 'Free engine hash mismatch'}
  }
  Copy-Item -LiteralPath $freeRoot -Destination (Join-Path $stage 'engines') -Recurse
  foreach ($folder in @('docs','licenses')) { Copy-Item -LiteralPath $folder -Destination $stage -Recurse }
  $bankStage = Join-Path $stage 'data/dns'
  New-Item -ItemType Directory -Path $bankStage -Force | Out-Null
  $catalog = @(foreach($name in @('resolvers.txt','ir_dns_lite.cidr','ir_dns.cidr','ir.cidr','ru.cidr','cn.cidr')) {
    $file=Join-Path $sourceRoot "transports/resolverdata/$name"
    $packaged=Join-Path $bankStage $name
    if($name.EndsWith('.cidr')) {
      $canonical=@(foreach($line in Get-Content -LiteralPath $file) {
        $value=$line.Split('#')[0].Trim()
        if(!$value){$line;continue}
        $parts=$value.Split('/');$ip=[Net.IPAddress]::Parse($parts[0]);$prefix=[int]$parts[1]
        if($ip.AddressFamily -ne [Net.Sockets.AddressFamily]::InterNetwork -or $prefix -lt 0 -or $prefix -gt 32){throw 'Invalid packaged bank prefix'}
        $octets=$ip.GetAddressBytes();$number=[uint64]$octets[0]*16777216+[uint64]$octets[1]*65536+[uint64]$octets[2]*256+$octets[3]
        $network=$number -band (4294967295-[uint64]([math]::Pow(2,32-$prefix)-1))
        $address=[Net.IPAddress]::new([byte[]]@((($network -shr 24)-band 255),(($network -shr 16)-band 255),(($network -shr 8)-band 255),($network-band 255)))
        $address.ToString()+'/'+$prefix
      })
      $canonical|Set-Content -LiteralPath $packaged -Encoding utf8
    } else { Copy-Item -LiteralPath $file -Destination $bankStage }
    @{ file=$name;source_sha256=(Get-FileHash -LiteralPath $file).Hash.ToLowerInvariant();sha256=(Get-FileHash -LiteralPath $packaged).Hash.ToLowerInvariant();bytes=(Get-Item -LiteralPath $packaged).Length;records=@(Get-Content -LiteralPath $packaged | Where-Object { $_.Trim().Length -gt 0 -and !$_.TrimStart().StartsWith('#') }).Count;canonical_cidrs=$name.EndsWith('.cidr') }
  })
  $catalog | ConvertTo-Json -Depth 3 | Set-Content (Join-Path $bankStage 'CATALOG-SHA256.json') -Encoding utf8
  Copy-Item -LiteralPath 'LICENSE','NOTICE.md' -Destination $stage
  Set-Content -LiteralPath (Join-Path $stage 'review-install.marker') -Value 'Rovunet-Windows' -NoNewline
  Copy-Item -LiteralPath (Join-Path $outputRoot 'SOURCE-SHA256.json') -Destination $stage
  $openVpnUrl = 'https://swupdate.openvpn.org/community/releases/OpenVPN-2.7.10-I001-amd64.msi'
  $openVpnHash = '77B20C83628280422CA04D8979FF61E5871592283231B258EEC63AFD1E8F3BC3'
  $openVpnInput = Join-Path $outputRoot 'OpenVPN-2.7.10-I001-amd64.msi'
  if ($OpenVpnMsi) {
    Copy-Item -LiteralPath ([IO.Path]::GetFullPath($OpenVpnMsi)) -Destination $openVpnInput
  } else {
    Invoke-WebRequest -Uri $openVpnUrl -OutFile $openVpnInput
  }
  if ((Get-FileHash -LiteralPath $openVpnInput).Hash -cne $openVpnHash -or
      (Get-AuthenticodeSignature -LiteralPath $openVpnInput).Status -ne 'Valid') {
    throw 'The packaged OpenVPN MSI failed the SHA-256 or Authenticode check.'
  }
  $provenance = @{ openvpn_installer = @{ url=$openVpnUrl; sha256=$openVpnHash.ToLowerInvariant(); source="https://openvpn.net/community/" }; version=$packageVersion; platform='windows-x64'; source_fingerprint=$commit; source_origin='Local review, SHA256 tree prefix'; source_baseline='0.2.5-preview.20 installed source manifest'; upstream_release='windows-v0.2.5-preview.20'; free_engine_release='CluvexStudio/Aether/v2.5.0'; free_engine_archive_sha256='5e1200abf0c4ad0ed26677d4af8622b08aa4adb8005abd9bd28ed1e03102ed0e'; html_sdk='Microsoft.Web.WebView2/1.0.4314.35'; webview_bootstrapper_sha256='cf2f2445fef0c5c14e372045f84998771eeb8bb01d59be4afd00692fa160082e'; udp_handshake_quick_test_accepted=$false; udp_handshake_scope='authenticated loopback peers and separate quick measurements; not all provider paths or TUN acceptance'; handshake_sha256='6bbc096a48a349de766d8ac5d84877d3981fe919649ca0b832acff33889b1b1a'; source_manifest_sha256=(Get-FileHash (Join-Path $outputRoot 'SOURCE-SHA256.json')).Hash.ToLowerInvariant(); signed=$false; published=$false; rebuilt_native_engines=@(); trust_sha256=$trustPin.sha256; trust_source=$trustPin.source; baseline_rebuilt_native_engines=@('rovunet-handshake.exe'); handshake_baseline_version='0.1.4-preview.4/HANDSHAKE30'; mihomo_backport='6780eeeb27c7eda5e79a6310a4f7f91ba7cb725d'; tor_manifest_sha256='46ba15e787d7734923a6eb764268d9c4933e173d008e6bb43bfe1d3cb6ffe414'; amnezia_source_pin='3f27ef39f8c96bbfbc8b0b9bb10f5c9ef60149d8'; reused_pinned_engines=@('rovunet-trust.exe','rovunet-handshake.exe','rovunet-awg.exe','rovunet-extra.exe','rovunet-transports.exe','xray.exe','naive.exe','slipstream-client.exe'); native_engine_baseline_version='0.1.2-preview.5/review4'; native_engine_baseline_go_version='go1.27.3 windows/amd64'; sdk=(& $Dotnet --version); compiler_sha256=(Get-FileHash $MakeNsis).Hash }
  $provenance | ConvertTo-Json | Set-Content (Join-Path $stage 'BUILD-PROVENANCE.json')
  $manifest = Join-Path $outputRoot 'delete-manifest.nsh'
  $lines = @(Get-ChildItem -LiteralPath $stage -File -Recurse | Where-Object { $_.FullName -notin @((Join-Path $stage 'Rovunet.exe'), (Join-Path $stage 'review-install.marker')) } | ForEach-Object {
    $relative = $_.FullName.Substring($stage.Length+1)
    'IfFileExists "$INSTDIR\' + $relative + '" 0 +3'
    'Delete "$INSTDIR\' + $relative + '"'
    'IfErrors refused'
  })
  $lines += @(Get-ChildItem -LiteralPath $stage -Directory -Recurse | Sort-Object { $_.FullName.Length } -Descending | ForEach-Object { 'RMDir "$INSTDIR\' + $_.FullName.Substring($stage.Length+1) + '"' })
  $lines | Set-Content -LiteralPath $manifest -Encoding utf8
  $backend = Join-Path $outputRoot 'review-backend.exe'
  $preflight = Join-Path $outputRoot 'preflight-manifest.nsh'
  $index = 0
  $guards = @(Get-ChildItem -LiteralPath $stage -File -Recurse | ForEach-Object {
    $index++
    $relative = $_.FullName.Substring($stage.Length+1)
    'IfFileExists "$INSTDIR\' + $relative + '" 0 preflight_' + $index
    'System::Call ''kernel32::CreateFileW(w "$INSTDIR\' + $relative + '", i 0x40000000, i 0, p 0, i 3, i 128, p 0)p.r0'''
    'StrCmp $0 -1 refused'
    'System::Call ''kernel32::CloseHandle(p r0)'''
    'preflight_' + $index + ':'
  })
  $guards | Set-Content -LiteralPath $preflight -Encoding utf8
  # Store the payload separately from registration so upgrades can skip identical files.
  $bundle=Join-Path $outputRoot 'installer.zip'
  $entries=@{}
  $archive=[IO.Compression.ZipFile]::Open($bundle,[IO.Compression.ZipArchiveMode]::Create)
  try {
    foreach($item in Get-ChildItem -LiteralPath $stage -File -Recurse -Force) {
      $relative=[IO.Path]::GetRelativePath($stage,$item.FullName).Replace('\','/')
      if($relative -eq 'review-install.marker'){continue}
      $entries.Add($relative,(Get-FileHash -LiteralPath $item.FullName).Hash)
      [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$item.FullName,$relative,[IO.Compression.CompressionLevel]::Optimal)|Out-Null
    }
  } finally { $archive.Dispose() }
  [IO.File]::WriteAllText("$bundle.json",($entries|ConvertTo-Json -Compress))
  & $MakeNsis /V2 /DINDEXED_PAYLOAD "/DREVIEW_VERSION=$packageVersion" "/DSTAGING=$stage" "/DOUTPUT=$backend" "/DDELETE_MANIFEST=$manifest" "/DPREFLIGHT_MANIFEST=$preflight" 'installer/ReviewBackend.nsi'
  if ($LASTEXITCODE -ne 0) { throw 'NSIS failed.' }
  & $Dotnet publish installer/Rovunet.Setup -c Release -r win-x64 --self-contained true --no-restore -m:1 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true "-p:SourceRevisionId=$revision" "-p:BackendPath=$backend" "-p:BundlePath=$bundle" "-p:OpenVpnMsi=$openVpnInput" -o (Join-Path $outputRoot 'setup')
  if ($LASTEXITCODE -ne 0) { throw 'Setup publish failed.' }
  Get-FileHash -LiteralPath (Join-Path $outputRoot 'setup/Rovunet.Setup.exe') | Select-Object Algorithm,Hash | ConvertTo-Json | Set-Content (Join-Path $outputRoot 'setup-sha256.json')
  foreach($file in $sourceManifest){if((Get-FileHash -LiteralPath (Join-Path $sourceRoot $file.path)).Hash.ToLowerInvariant() -ne $file.sha256){throw ('Source changed after snapshot: '+$file.path)}}
} finally { Pop-Location }
