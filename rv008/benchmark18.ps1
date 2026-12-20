$ErrorActionPreference='Stop'
$work=(Resolve-Path 'work8').Path
$report="$work/reports/speed18-real.json"
$pfx=Join-Path $env:RUNNER_TEMP ("rovunet-benchmark-"+[guid]::NewGuid().ToString("N")+".pfx")
$cer="$pfx.cer"
$cert=$null
try{
  $cert=New-SelfSignedCertificate -DnsName localhost -CertStoreLocation Cert:\LocalMachine\My -NotAfter (Get-Date).AddDays(1) -KeyExportPolicy Exportable -KeyAlgorithm RSA -KeyLength 2048 -HashAlgorithm SHA256
  Export-PfxCertificate -Cert $cert -FilePath $pfx -Password (ConvertTo-SecureString 'fixture-only' -AsPlainText -Force) | Out-Null
  Export-Certificate -Cert $cert -FilePath $cer | Out-Null
  Import-Certificate -FilePath $cer -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
  $env:ROVUNET_TEST_PFX=$pfx
  # Validate the actual installed/payload binaries, including 80 mixed
  # authenticated routes, with a harness that runs from the same directory
  # and therefore satisfies the original Agent parent-directory check.
  $target="$work/output/payload"
  $before=(Get-FileHash "$target/Rovunet.dll").Hash
  dotnet build rv008/speed18/diag/Proof.csproj -c Release -p:CandidateRoot="$target" -o "$work/engine-proof"
  if($LASTEXITCODE){throw 'Diagnostic build failed'}
  Copy-Item "$work/engine-proof/RovunetBatchDiagnostic18.*" -Destination $target
  Copy-Item "$target/Rovunet.runtimeconfig.json" "$target/RovunetBatchDiagnostic18.runtimeconfig.json" -Force
  try{
    & "$target/RovunetBatchDiagnostic18.exe" "$work/reports/engine18.json"
    if($LASTEXITCODE){Write-Warning 'Controlled engine proof failed; report retained for final gate'}
    if((Get-FileHash "$target/Rovunet.dll").Hash -ne $before){throw 'Payload was modified'}
  }finally{Remove-Item "$target/RovunetBatchDiagnostic18.*" -Force -ErrorAction SilentlyContinue}

  $proc=Start-Process "$work/output/payload/Rovunet.exe" -ArgumentList @('--ui-batch-proof18',('"'+$report+'"')) -PassThru
  if(!$proc.WaitForExit(900000)){$proc.Kill($true);throw 'Batch proof timed out'}
  if($proc.ExitCode -ne 0){Write-Warning 'Real UI batch proof failed; report retained for final gate'}
  $r=Get-Content $report -Raw|ConvertFrom-Json
  if(!$r.passed -or @($r.samples).Count -ne 6 -or @($r.checks.PSObject.Properties|Where-Object {$_.Value -ne $true}).Count){Write-Warning 'Batch proof assertions failed'}
  foreach($sample in $r.samples){Write-Host "$($sample.name) $($sample.ms) ms $($sample.passed)/$($sample.completed) expected $($sample.expected)"}
}finally{
  Remove-Item Env:ROVUNET_TEST_PFX -ErrorAction SilentlyContinue
  if($cert){
    Remove-Item "Cert:\LocalMachine\Root\$($cert.Thumbprint)" -ErrorAction SilentlyContinue
    Remove-Item "Cert:\LocalMachine\My\$($cert.Thumbprint)" -ErrorAction SilentlyContinue
  }
  Remove-Item $pfx,$cer -Force -ErrorAction SilentlyContinue
}
$live="$work/reports/speed18-live.json"
$proc=Start-Process "$work/output/payload/Rovunet.exe" -ArgumentList @('--ui-batch-live18',('"'+$live+'"')) -PassThru
if(!$proc.WaitForExit(720000)){$proc.Kill($true);throw 'Live paired comparison timed out'}
if($proc.ExitCode -ne 0){throw 'Live paired benchmark failed'}
$r=Get-Content $live -Raw | ConvertFrom-Json
if(!$r.passed -or @($r.samples).Count -ne 2){throw 'Live paired benchmark incomplete'}
