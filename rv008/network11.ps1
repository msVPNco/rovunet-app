$ErrorActionPreference='Stop'
$work=(Resolve-Path 'work8').Path
$setup="$work/output/setup/Rovunet.Setup.exe"
$target=Join-Path $env:ProgramFiles 'Rovunet-CI-Network11'
$folder=Join-Path $work 'reports'
if(Test-Path $target){throw 'An unrelated installation is present'}
$beforeService=Get-Service RovunetNetwork -ErrorAction SilentlyContinue
if($beforeService){throw 'Unrelated service is present'}
$install=Start-Process $setup -ArgumentList @('--install-elevated',('"' + $target + '"'),'0','1') -PassThru
if(!$install.WaitForExit(300000) -or $install.ExitCode -ne 0){throw 'Protected installation failed'}
try{
    $design=Join-Path $folder 'installed-design12'
    New-Item -ItemType Directory $design | Out-Null
    $p=Start-Process "$target/Rovunet.exe" -ArgumentList @('--ui-html29',('"'+ "$design/result.json" +'"')) -PassThru
    if(!$p.WaitForExit(480000)){$p.Kill($true);throw 'Installed design smoke timeout'}
    Write-Host "Installed design test exit=$($p.ExitCode)"
    (Get-FileHash "$target/HtmlShell/app.css").Hash | Set-Content "$design/installed-css-sha256.txt"
    if((Get-FileHash "$target/HtmlShell/app.css").Hash -ne (Get-FileHash "$work/source/src/Rovunet.Desktop/HtmlShell/app.css").Hash){throw 'Installed CSS differs from reviewed source'}
    $p=Start-Process "$target/Rovunet.exe" -ArgumentList @('--ui-free-catalog17',('"'+"$folder/public-free-live17.json"+'"')) -PassThru
    if(!$p.WaitForExit(600000)){$p.Kill($true);throw 'Official free catalog test timeout'}
    Write-Host "Official Free live test exit=$($p.ExitCode)"
    $service=Get-Service RovunetNetwork -ErrorAction SilentlyContinue
    if(!$service -or $service.Status -ne 'Running'){
        $p=Start-Process "$target/Rovunet.NetworkBroker.exe" -ArgumentList '--install-service' -PassThru
        if(!$p.WaitForExit(90000) -or $p.ExitCode -ne 0){throw 'Broker installation failed'}
    }
    # The fixture executes as the real GUI with a real installed Agent and broker.
    $p=Start-Process "$target/Rovunet.exe" -ArgumentList @('--ui-free-tun11',('"'+"$folder/free-tun11.json"+'"')) -PassThru
    if(!$p.WaitForExit(900000)){$p.Kill($true);throw 'TUN test timeout'}
    Write-Host "TUN test exit=$($p.ExitCode)"
}finally{
    # Remove service and owned route state even if the GUI did not return.
    if(Test-Path "$target/Rovunet.NetworkBroker.exe"){
        $p=Start-Process "$target/Rovunet.NetworkBroker.exe" -ArgumentList '--remove-service' -PassThru
        if(!$p.WaitForExit(120000) -or $p.ExitCode -ne 0){throw 'Network service recovery failed'}
    }
    if(Test-Path "$target/Uninstall.exe"){
        $p=Start-Process "$target/Uninstall.exe" -ArgumentList '/S' -PassThru
        if(!$p.WaitForExit(120000) -or $p.ExitCode -ne 0){throw 'Disposable setup cleanup failed'}
    }
    $service=Get-Service RovunetNetwork -ErrorAction SilentlyContinue
    @{serviceRemoved=($null -eq $service);adapterInactive=(@(Get-NetAdapter -ErrorAction SilentlyContinue|Where-Object {$_.Name -eq 'Rovunet-TUN' -and $_.Status -eq 'Up'}).Count -eq 0)}|ConvertTo-Json|Set-Content "$folder/free-tun-cleanup11.json"
}
