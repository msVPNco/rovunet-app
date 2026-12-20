$ErrorActionPreference='Stop'
$work=(Resolve-Path 'work8').Path
$report="$work/reports/speed18-real.json"
$pfx=Join-Path $env:RUNNER_TEMP ("rovunet-benchmark-"+[guid]::NewGuid().ToString("N")+".pfx")
$cer="$pfx.cer"
$cert=$null
try{
  Write-Host 'Creating disposable runner-local TLS fixture certificate'
  $cert=New-SelfSignedCertificate -DnsName localhost -CertStoreLocation Cert:\LocalMachine\My -NotAfter (Get-Date).AddDays(1) -KeyExportPolicy Exportable -KeyAlgorithm RSA -KeyLength 2048 -HashAlgorithm SHA256
  Export-PfxCertificate -Cert $cert -FilePath $pfx -Password (ConvertTo-SecureString 'fixture-only' -AsPlainText -Force) | Out-Null
  Export-Certificate -Cert $cert -FilePath $cer | Out-Null
  Write-Host 'Adding temporary root in the disposable runner machine store'
  Import-Certificate -FilePath $cer -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
  Write-Host 'Starting paired authenticated loopback benchmark'
  $env:ROVUNET_TEST_PFX=$pfx
  $proc=Start-Process "$work/output/payload/Rovunet.exe" -ArgumentList @('--ui-batch-proof18',('"'+$report+'"')) -PassThru
  if(!$proc.WaitForExit(900000)){$proc.Kill($true);throw 'Batch proof timed out'}
  if($proc.ExitCode -ne 0){throw 'Real batch proof failed'}
  $r=Get-Content $report -Raw|ConvertFrom-Json
  if(!$r.passed -or @($r.samples).Count -ne 6 -or @($r.checks.PSObject.Properties|Where-Object {$_.Value -ne $true}).Count){throw 'Batch proof assertions failed'}
  foreach($sample in $r.samples){Write-Host "$($sample.name) $($sample.ms) ms $($sample.passed)/$($sample.completed) expected $($sample.expected)"}
}finally{
  Remove-Item Env:ROVUNET_TEST_PFX -ErrorAction SilentlyContinue
  if($cert){
    Remove-Item "Cert:\LocalMachine\Root\$($cert.Thumbprint)" -ErrorAction SilentlyContinue
    Remove-Item "Cert:\LocalMachine\My\$($cert.Thumbprint)" -ErrorAction SilentlyContinue
  }
  Remove-Item $pfx,$cer -Force -ErrorAction SilentlyContinue
}
Write-Host 'Starting paired live signed Free catalog benchmark'
$live="$work/reports/speed18-live.json"
$proc=Start-Process "$work/output/payload/Rovunet.exe" -ArgumentList @('--ui-batch-live18',('"'+$live+'"')) -PassThru
if(!$proc.WaitForExit(720000)){$proc.Kill($true);throw 'Live paired comparison timed out'}
if($proc.ExitCode -ne 0){throw 'Live paired benchmark failed'}
$r=Get-Content $live -Raw | ConvertFrom-Json
if(!$r.passed -or @($r.samples).Count -ne 2){throw 'Live paired benchmark incomplete'}
