$ErrorActionPreference='Stop'
$work=(Resolve-Path 'work8').Path
$target=Join-Path $env:ProgramFiles 'Rovunet-CI-TunPerf24'
$report="$work/reports/tun-perf24-connectivity.json"
# package.ps1 installs the pinned .11 engine donor in this fresh runner.
$donor="$work/previous-install"
if(Test-Path "$donor/Uninstall.exe"){
  $p=Start-Process "$donor/Uninstall.exe" -ArgumentList '/S' -PassThru
  if(!$p.WaitForExit(120000) -or $p.ExitCode -ne 0){throw 'Pinned donor uninstall failed'}
  Start-Sleep -Seconds 4
}
if((Test-Path $target) -or (Get-Service RovunetNetwork -ErrorAction SilentlyContinue)){throw 'Unrelated installation or service exists'}
$install=Start-Process "$work/output/setup/Rovunet.Setup.exe" -ArgumentList @('--install-elevated',('"' + $target + '"'),'0','1') -PassThru
try{
  if(!$install.WaitForExit(300000) -or $install.ExitCode -ne 0){throw 'Protected installation failed'}
  $service=Get-Service RovunetNetwork -ErrorAction SilentlyContinue
  if(!$service -or $service.Status -ne 'Running'){
    $p=Start-Process "$target/Rovunet.NetworkBroker.exe" -ArgumentList '--install-service' -PassThru
    if(!$p.WaitForExit(90000) -or $p.ExitCode -ne 0){throw 'Broker installation failed'}
  }
  $p=Start-Process "$target/Rovunet.exe" -ArgumentList @('--ui-free-tun11',('"'+$report+'"')) -PassThru
  if(!$p.WaitForExit(1800000)){$p.Kill($true);throw 'TUN benchmark timed out'}
  if($p.ExitCode -ne 0){throw "Existing TUN connectivity test failed ($($p.ExitCode))"}
  $connect=Get-Content $report -Raw|ConvertFrom-Json
  if(!$connect.passed -or !$connect.realAdapter -or @($connect.checks).Count -ne 4){throw 'Connectivity verification incomplete'}
  $perf=Get-Content "$report.performance.json" -Raw|ConvertFrom-Json
  foreach($case in $perf.cases){
    Write-Host "$($case.Kind) UDP=$($case.Udp) Before=$($case.SocksBeforeMbps) Mbps During=$($case.SocksDuringMbps) Mbps TUN=$($case.TunMbps) Mbps $($case.Verdict)"
  }
  if(!$perf.passed -or @($perf.cases).Count -ne 4 -or @($perf.cases|Where-Object {!$_.Passed -or @($_.Samples).Count -ne 6}).Count){throw 'Performance gate not met. See paired samples; no root cause inferred from external failure alone.'}
}finally{
  if(Test-Path "$target/Rovunet.NetworkBroker.exe"){
    $p=Start-Process "$target/Rovunet.NetworkBroker.exe" -ArgumentList '--remove-service' -PassThru
    if(!$p.WaitForExit(120000) -or $p.ExitCode -ne 0){throw 'Network service recovery failed'}
  }
  if(Test-Path "$target/Uninstall.exe"){
    $p=Start-Process "$target/Uninstall.exe" -ArgumentList '/S' -PassThru
    if(!$p.WaitForExit(120000) -or $p.ExitCode -ne 0){throw 'Disposable setup cleanup failed'}
  }
  $cleanup=@{serviceRemoved=($null -eq (Get-Service RovunetNetwork -ErrorAction SilentlyContinue));adapterInactive=(@(Get-NetAdapter -ErrorAction SilentlyContinue|Where-Object {$_.Name -eq 'Rovunet-TUN' -and $_.Status -eq 'Up'}).Count -eq 0)}
  $cleanup|ConvertTo-Json|Set-Content "$work/reports/tun-perf24-cleanup.json"
  if(!$cleanup.serviceRemoved -or !$cleanup.adapterInactive){throw 'Cleanup incomplete'}
}
