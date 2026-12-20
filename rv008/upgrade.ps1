$ErrorActionPreference='Stop'
$work=(Resolve-Path 'work8').Path
$target="$work/previous-install"
$setup="$work/output/setup/Rovunet.Setup.exe"
$old=(Get-Item "$target/Rovunet.dll").VersionInfo.ProductVersion
if(!$old.StartsWith('0.2.5-preview.11')){throw 'Wrong baseline installed'}
# A real DPAPI user store from the previous desktop, in the disposable runner.
$root=Join-Path $env:LOCALAPPDATA 'Rovunet'
New-Item -Path $root -ItemType Directory -Force | Out-Null
$store=Join-Path $root 'profiles.dpapi'
if(Test-Path $store){throw 'Unexpected existing profile store on CI runner'}
Add-Type -AssemblyName System.Security.Cryptography.ProtectedData
$plain=[Text.Encoding]::UTF8.GetBytes('{"Language":"en","Theme":"light","WindowWidth":480,"Profiles":[],"CountryFilter":"DE"}')
[IO.File]::WriteAllBytes($store,[Security.Cryptography.ProtectedData]::Protect($plain,$null,[Security.Cryptography.DataProtectionScope]::CurrentUser))
$before=(Get-FileHash $store).Hash
$sentinel=Join-Path $target 'upgrade-canary.txt'
[IO.File]::WriteAllText($sentinel,'preserve unrelated file')
$checks=[ordered]@{}
try{
  $oldProc=Start-Process "$target/Rovunet.exe" -PassThru
  $until=(Get-Date).AddSeconds(30)
  do {Start-Sleep -Milliseconds 500;$oldProc.Refresh()} until($oldProc.HasExited -or $oldProc.MainWindowHandle -ne 0 -or (Get-Date) -gt $until)
  $checks.oldAppRunning=(!$oldProc.HasExited -and $oldProc.MainWindowHandle -ne 0)
  if(!$checks.oldAppRunning){throw 'Previous GUI not running'}
  # The installer must close the running .11 GUI and upgrade its actual files.
  $p=Start-Process $setup -ArgumentList @('--install-elevated',('"' + $target + '"'),'0','1') -PassThru
  if(!$p.WaitForExit(300000)){$p.Kill($true);throw 'Upgrade timed out'}
  $checks.inPlaceInstallerSucceeded=$p.ExitCode -eq 0
  if(!$checks.inPlaceInstallerSucceeded){throw "Upgrade exit $($p.ExitCode)"}
  $oldProc.Refresh();$checks.previousGuiExited=$oldProc.HasExited
  $checks.newVersion=(Get-Item "$target/Rovunet.dll").VersionInfo.ProductVersion.StartsWith('0.2.5-preview.17')
  $checks.unrelatedFilePreserved=(Get-Content $sentinel -Raw) -eq 'preserve unrelated file'
  $bytes=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($store),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
  $decoded=[Text.Encoding]::UTF8.GetString($bytes)|ConvertFrom-Json
  $checks.dpapiSettingsPreserved=$decoded.Language -eq 'en' -and $decoded.Theme -eq 'light' -and $decoded.CountryFilter -eq 'DE'
  $checks.newAssemblyMatchesPayload=(Get-FileHash "$target/Rovunet.dll").Hash -eq (Get-FileHash "$work/output/payload/Rovunet.dll").Hash
}finally{
  $passed=$checks.Count -eq 7 -and (@($checks.GetEnumerator()|Where-Object {$_.Value -ne $true}).Count -eq 0)
  @{passed=$passed;checks=$checks;from=$old;to='0.2.5-preview.17';runnerOS=(Get-CimInstance Win32_OperatingSystem).Caption}|ConvertTo-Json -Depth 4|Set-Content "$work/reports/upgrade17.json"
  # Remove only CI-created files before the next test installation.
  Remove-Item -LiteralPath $sentinel -ErrorAction SilentlyContinue
  if(Test-Path $store){Remove-Item -LiteralPath $store -Force}
  if(Test-Path "$target/Uninstall.exe"){
    $p=Start-Process "$target/Uninstall.exe" -ArgumentList '/S' -PassThru
    if(!$p.WaitForExit(120000) -or $p.ExitCode -ne 0){throw 'Upgrade test uninstall failed'}
  }
  Start-Sleep -Seconds 4
}
if(!$passed){throw 'Upgrade checks failed'}
