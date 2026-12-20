$ErrorActionPreference='Stop'
$target=Join-Path $env:RUNNER_TEMP 'Rovunet-Proof18'
$before=(Get-FileHash "$target/Rovunet.dll").Hash
dotnet build diagnostics/rv-win-014/Proof.csproj -c Release -p:CandidateRoot="$target" -o proof/bin
if($LASTEXITCODE){throw 'Diagnostic build failed'}
Copy-Item proof/bin/RovunetBatchDiagnostic18.* -Destination $target
if((Get-FileHash "$target/Rovunet.dll").Hash -ne $before){throw 'Installed app changed'}
$pfx=Join-Path $env:RUNNER_TEMP 'fixture18.pfx'
$cer="$pfx.cer";$cert=$null
try{
  $cert=New-SelfSignedCertificate -DnsName localhost -CertStoreLocation Cert:\LocalMachine\My -NotAfter (Get-Date).AddDays(1) -KeyExportPolicy Exportable -KeyAlgorithm RSA -KeyLength 2048 -HashAlgorithm SHA256
  Export-PfxCertificate -Cert $cert -FilePath $pfx -Password (ConvertTo-SecureString 'fixture-only' -AsPlainText -Force) | Out-Null
  Export-Certificate -Cert $cert -FilePath $cer | Out-Null
  Import-Certificate -FilePath $cer -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
  $env:ROVUNET_TEST_PFX=$pfx
  $report=Join-Path $pwd 'proof/engine18.json'
  & dotnet "$target/RovunetBatchDiagnostic18.dll" $report
  if($LASTEXITCODE){throw 'Engine proof failed'}
  Remove-Item "$target/RovunetBatchDiagnostic18.*" -Force
  $report=Join-Path $pwd 'proof/installed-speed18.json'
  $p=Start-Process "$target/Rovunet.exe" -ArgumentList @('--ui-batch-proof18',('"'+$report+'"')) -PassThru
  if(!$p.WaitForExit(480000)){$p.Kill($true);throw 'UI proof timeout'}
  if($p.ExitCode -ne 0){throw 'UI proof failed'}
}finally{
  Remove-Item Env:ROVUNET_TEST_PFX -ErrorAction SilentlyContinue
  if($cert){Remove-Item "Cert:\LocalMachine\Root\$($cert.Thumbprint)" -ErrorAction SilentlyContinue;Remove-Item "Cert:\LocalMachine\My\$($cert.Thumbprint)" -ErrorAction SilentlyContinue}
  Remove-Item $pfx,$cer -Force -ErrorAction SilentlyContinue
}
$rounds=@()
for($i=1;$i -le 3;$i++){
  $report=Join-Path $pwd "proof/installed-live-$i.json"
  $p=Start-Process "$target/Rovunet.exe" -ArgumentList @('--ui-batch-live18',('"'+$report+'"')) -PassThru
  if(!$p.WaitForExit(600000)){$p.Kill($true);throw "Live round $i timeout"}
  if(!(Test-Path $report)){throw "Live round $i report missing"}
  $r=Get-Content $report -Raw|ConvertFrom-Json
  $rounds+=@{round=$i;passed=$r.passed;agreement=$r.agreement;samples=$r.samples;checks=$r.checks}
}
$rounds|ConvertTo-Json -Depth 10 | Set-Content proof/live-repeat.json
$rounds|ConvertTo-Json -Depth 10
if(@($rounds|Where-Object {!$_.passed}).Count){throw 'One or more live comparisons lost a baseline-positive path'}
