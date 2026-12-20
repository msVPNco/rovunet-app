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
# Do not leave the test registration from baseline in place.
$proc=Start-Process "$target/Uninstall.exe" -ArgumentList '/S' -PassThru
if(!$proc.WaitForExit(120000) -or $proc.ExitCode -ne 0){throw 'Baseline uninstall failed'}
Start-Sleep -Seconds 4
$nsis=Join-Path ${env:ProgramFiles(x86)} 'NSIS/makensis.exe'
& "$work/source/scripts/package-windows.ps1" -Dotnet (Get-Command dotnet).Source -MakeNsis $nsis -EngineDirectory "$work/engines" -OutputDirectory "$work/output" -SourceRevision $env:GITHUB_SHA
$setup="$work/output/setup/Rovunet.Setup.exe"
if(!(Test-Path $setup)){throw 'Installer missing'}
$dest=New-Item -ItemType Directory "$work/candidate"
Copy-Item $setup (Join-Path $dest 'Rovunet-Windows-0.2.5-preview.13-x64-Setup.exe')
Copy-Item "$work/output/SOURCE-SHA256.json" $dest
Copy-Item "$work/output/setup-sha256.json" $dest
(Get-FileHash "$dest/Rovunet-Windows-0.2.5-preview.13-x64-Setup.exe").Hash | Set-Content "$dest/SHA256.txt"
