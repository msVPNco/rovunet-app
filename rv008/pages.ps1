$ErrorActionPreference='Stop'
$work=(Resolve-Path 'work8').Path
$exe=Join-Path $work 'source/src/Rovunet.Desktop/bin/Release/net10.0-windows/Rovunet.exe'
$checks=@()
foreach ($test in @('--ui-filtered-probe-review12','--ui-quickscope35','--ui-handshake30','--ui-html29','--ui-html-controls30','--ui-html-navigation30','--ui-html-resize41')) {
  $folder=Join-Path "$work/reports" $test.TrimStart('-')
  New-Item -ItemType Directory $folder | Out-Null
  $report=Join-Path $folder 'result.json'
  $proc=Start-Process -FilePath $exe -ArgumentList @($test,('"'+$report+'"')) -PassThru
  $timedout=!$proc.WaitForExit(480000)
  if($timedout){$proc.Kill($true);$proc.WaitForExit()}
  $passed=$false
  if(!$timedout -and $proc.ExitCode -eq 0 -and (Test-Path $report)){
    $result=Get-Content $report -Raw | ConvertFrom-Json
    $items=@($result.checks.PSObject.Properties)
    $passed=$result.passed -eq $true -and $items.Count -gt 0 -and @($items|Where-Object {$_.Value -ne $true}).Count -eq 0
  }
  $checks+=@{test=$test;passed=$passed;exit=$proc.ExitCode;timeout=$timedout}
  Write-Host "$test passed=$passed"
}
$checks | ConvertTo-Json | Set-Content "$work/reports/pages.json"
if(@($checks|Where-Object {!$_.passed}).Count){throw 'One or more UI suites failed'}
