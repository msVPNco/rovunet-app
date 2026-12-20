$ErrorActionPreference='Stop'
$root=(Get-Location).Path
& ./rv008/prepare.ps1
if($LASTEXITCODE){throw 'Source preparation failed'}
python rv012-proof/correct-fixtures.py work8/source
if($LASTEXITCODE){throw 'Fixture-only correction failed'}
Push-Location work8/source
try{
 dotnet build src/Rovunet.Desktop -c Release -m:1 -p:RestoreLockedMode=true --source https://api.nuget.org/v3/index.json
 if($LASTEXITCODE){throw 'Build failed'}
}finally{Pop-Location}
$exe=Join-Path $root 'work8/source/src/Rovunet.Desktop/bin/Release/net10.0-windows/Rovunet.exe'
$checks=@()
foreach($test in @('--ui-html-navigation30','--ui-html-resize41')){
 $folder=Join-Path $root "work8/reports/$($test.TrimStart('-'))"
 New-Item -ItemType Directory $folder | Out-Null
 $report=Join-Path $folder 'result.json'
 $p=Start-Process $exe -ArgumentList @($test,('"'+$report+'"')) -PassThru
 if(!$p.WaitForExit(480000)){$p.Kill($true);throw 'UI test timeout'}
 $j=Get-Content $report -Raw|ConvertFrom-Json
 $fail=@($j.checks.PSObject.Properties|Where-Object {$_.Value -ne $true})
 $checks+=@{test=$test;passed=($p.ExitCode -eq 0 -and $j.passed -eq $true -and $fail.Count -eq 0);count=@($j.checks.PSObject.Properties).Count;failures=@($fail|ForEach-Object {$_.Name})}
}
$checks|ConvertTo-Json -Depth 4|Set-Content work8/reports/proof-summary.json
Get-Content work8/reports/proof-summary.json
if(@($checks|Where-Object {!$_.passed}).Count){throw 'Fixture validation failed'}
