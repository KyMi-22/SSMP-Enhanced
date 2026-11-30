$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$out=Join-Path $root 'build'
$refs='C:\Program Files\dotnet\packs\Microsoft.NETCore.App.Ref\9.0.17\ref\net9.0'
$options=@('/nostdlib+','/target:exe','/langversion:latest',('/out:"'+$out+'\ReceiveScratchTests.dll"'))
$options+=Get-ChildItem -LiteralPath $refs -Filter '*.dll'|ForEach-Object{'/reference:"'+$_.FullName+'"'}
$options+=@('src\ReceiveScratch.cs','tests\ReceiveScratchTests.cs')|ForEach-Object{'"'+(Join-Path $root $_)+'"'}
$response=Join-Path $out 'receive-scratch-tests.rsp'
$options|Set-Content -LiteralPath $response -Encoding utf8
& dotnet 'C:\Program Files\dotnet\sdk\9.0.315\Roslyn\bincore\csc.dll' /noconfig "@$response"
if($LASTEXITCODE -ne 0){throw 'Receive tests did not compile'}
Copy-Item -LiteralPath (Join-Path $out 'ArrivalTests.runtimeconfig.json') -Destination (Join-Path $out 'ReceiveScratchTests.runtimeconfig.json') -Force
& dotnet (Join-Path $out 'ReceiveScratchTests.dll')
if($LASTEXITCODE -ne 0){throw 'Receive tests failed'}
