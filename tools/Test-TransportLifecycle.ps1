param([string]$GameRoot = 'D:\Game\Hollow Knight Silksong')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'build\transport-tests'
New-Item -ItemType Directory -Path $out -Force | Out-Null
$assembly = Join-Path $out 'TransportLifecycleTests.exe'
$refs = 'C:\Program Files\dotnet\packs\NETStandard.Library.Ref\2.1.0\ref\netstandard2.1'
$options = @('/nostdlib+', '/target:exe', '/langversion:latest', "/out:`"$assembly`"")
$options += Get-ChildItem -LiteralPath $refs -Filter '*.dll' | ForEach-Object { "/reference:`"$($_.FullName)`"" }
$options += @('core/BepInEx.dll', 'core/0Harmony.dll', 'plugins/SSMP/SSMP.dll') |
    ForEach-Object { '/reference:"' + (Join-Path $GameRoot ('BepInEx/' + $_)) + '"' }
$options += @('src/ReceiveScratch.cs', 'src/TransportLifecycleRepairs.cs', 'tests/TransportLifecycleTests.cs') |
    ForEach-Object { '"' + (Join-Path $root $_) + '"' }
$response = Join-Path $out 'transport-lifecycle.rsp'
$options | Set-Content -LiteralPath $response -Encoding utf8
& dotnet 'C:\Program Files\dotnet\sdk\9.0.315\Roslyn\bincore\csc.dll' /noconfig "@$response"
if ($LASTEXITCODE -ne 0) { throw 'Transport lifecycle tests did not compile' }
& python (Join-Path $PSScriptRoot 'Run-GameMono.py') $GameRoot $assembly
if ($LASTEXITCODE -ne 0) { throw 'Transport lifecycle tests failed' }
