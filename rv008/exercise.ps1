$ErrorActionPreference='Stop'
$work=(Resolve-Path 'work8').Path
$setup="$work/output/setup/Rovunet.Setup.exe"
$sha=(Get-FileHash $setup).Hash
foreach ($test in @('preview','exercise')){
  $folder=New-Item -ItemType Directory "$work/reports/setup-$test"
  $report=Join-Path $folder 'result.json'
  $proc=Start-Process $setup -ArgumentList @("--$test",('"' + $report + '"')) -PassThru
  if(!$proc.WaitForExit(600000)){$proc.Kill($true);throw "Setup $test timeout"}
  if($proc.ExitCode -ne 0){throw "Setup $test failed $($proc.ExitCode)"}
  $r=Get-Content $report -Raw | ConvertFrom-Json
  if(!$r.passed -or @($r.checks.PSObject.Properties|Where-Object {$_.Value -ne $true}).Count){throw "Setup $test checks failed"}
}
if((Get-FileHash $setup).Hash -ne $sha){throw 'Setup modified'}
