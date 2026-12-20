$ErrorActionPreference='Stop'
$work=(Resolve-Path 'work8').Path
Push-Location "$work/source"
try{
  if ((dotnet --version) -ne '10.0.403') {throw 'SDK mismatch'}
  foreach($project in @('tests/Rovunet.Tests','tests/Rovunet.FreeCatalogTests','tests/Rovunet.Protocol25RuntimeTests','src/Rovunet.Desktop','src/Rovunet.Agent','tests/Rovunet.WindowsSmoke')){
    dotnet build $project -c Release -m:1 -p:RestoreLockedMode=true --source https://api.nuget.org/v3/index.json
    if($LASTEXITCODE){throw "Build failed $project"}
  }
  dotnet tests/Rovunet.Tests/bin/Release/net10.0/Rovunet.Tests.dll
  if($LASTEXITCODE){throw 'Core tests failed'}
  dotnet tests/Rovunet.FreeCatalogTests/bin/Release/net10.0/Rovunet.FreeCatalogTests.dll
  if($LASTEXITCODE){throw 'Free catalog cryptographic tests failed'}
}finally{Pop-Location}
