$ErrorActionPreference='Stop'
$work=(Resolve-Path 'work8').Path
$baseUrl='https://github.com/msVPNco/rovunet-app/releases/download/windows-v0.2.5-preview.11/Rovunet-Windows-0.2.5-preview.11-x64-Setup.exe'
$baseline="$work/previous.exe"
Invoke-WebRequest -Uri $baseUrl -OutFile $baseline
if((Get-FileHash $baseline).Hash -ne '76f52f55438d7aed2b06f4ac7824191be1683dd9a6dfe74639aef78694857aa5'){throw 'Previous setup digest mismatch'}
# Run the official baseline in the disposable runner under the existing test-only installation identity.
$target="$work/previous-install"
$proc=Start-Process -FilePath $baseline -ArgumentList @('--install-elevated',('"' + $target + '"'),'0','1') -PassThru
if(!$proc.WaitForExit(300000)){$proc.Kill($true);throw 'Previous installer timeout'}
if($proc.ExitCode -ne 0){throw "Previous installer code $($proc.ExitCode)"}
foreach($entry in (Get-ChildItem "$target/engines")){
  if($entry.Name -ne 'aether'){Copy-Item -LiteralPath $entry.FullName -Destination "$work/engines" -Recurse -Force}
}
# Keep the real .11 installation intact for the in-place upgrade test.
# Use the known, public, hash-pinned baseline's distributable trust metadata.
# An owner-provisioned CI secret can instead supply a rotated public catalog key.
$trustDir=New-Item -ItemType Directory "$work/trust-tool"
Copy-Item rv008/Trust.cs,rv008/Trust.csproj $trustDir
$trust=Join-Path $env:RUNNER_TEMP ("rovunet-public-free-"+[guid]::NewGuid().ToString("N")+".json")
try{
  if($env:ROVUNET_FREE_PUBLIC_JSON){
    [IO.File]::WriteAllText($trust,$env:ROVUNET_FREE_PUBLIC_JSON)
    Remove-Item Env:ROVUNET_FREE_PUBLIC_JSON
    $origin='owner-provisioned'
  }else{
    dotnet run --project "$trustDir/Trust.csproj" -c Release -- "$target/Rovunet.dll" $trust
    if($LASTEXITCODE){throw 'Public Free trust could not be recovered from the official release.'}
    $origin='sha-pinned-public-preview11'
  }
  $nsis=Join-Path ${env:ProgramFiles(x86)} 'NSIS/makensis.exe'
  & "$work/source/scripts/package-windows.ps1" -Dotnet (Get-Command dotnet).Source -MakeNsis $nsis -EngineDirectory "$work/engines" -OutputDirectory "$work/output" -SourceRevision $env:GITHUB_SHA -PublicFree -FreeSecretsPath $trust
  @{enabled=$true;origin=$origin;baselineHash=(Get-FileHash $baseline).Hash}|ConvertTo-Json|Set-Content "$work/reports/public-free-build.json"
}finally{Remove-Item -LiteralPath $trust -Force -ErrorAction SilentlyContinue}
$setup="$work/output/setup/Rovunet.Setup.exe"
if(!(Test-Path $setup)){throw 'Installer missing'}
$dest=New-Item -ItemType Directory "$work/candidate"
Copy-Item $setup (Join-Path $dest 'Rovunet-Windows-0.2.5-preview.20-x64-Setup.exe')
Copy-Item "$work/output/SOURCE-SHA256.json" $dest
Copy-Item "$work/output/Rovunet-Windows-0.2.5-preview.20-source.zip" $dest
Copy-Item "$work/trust22-corresponding-source.zip" $dest
Copy-Item "$work/source/engines/trust22-pins.json" $dest
Copy-Item "$work/output/setup-sha256.json" $dest
(Get-FileHash "$dest/Rovunet-Windows-0.2.5-preview.20-x64-Setup.exe").Hash | Set-Content "$dest/SHA256.txt"
