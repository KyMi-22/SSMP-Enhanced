param(
    [string]$SourceRoot = (Join-Path (Split-Path -Parent $PSScriptRoot) 'upstream-source\Candy-649-SSMP-0.5.38'),
    [string]$GameRoot = 'D:\Game\Hollow Knight Silksong',
    [switch]$Install
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $SourceRoot 'SSMP\SSMP.csproj'
$extension = Join-Path $SourceRoot 'SSMP\Networking\Packet\Data\CoopAssistPacketData.cs'
if (-not (Test-Path -LiteralPath $project) -or -not (Test-Path -LiteralPath $extension)) {
    throw 'Apply patches/ssmp-0.5.38.1-coopassist.patch to the official 0.5.38 source first (see patches/README.md)'
}
if (-not (Test-Path -LiteralPath (Join-Path $SourceRoot 'SSMP\LocalBuildProperties.props'))) {
    # The bundled build references the official Silksong.GameLibs NuGet package. A local
    # props file is only for machines that build against a custom game folder instead.
}
& dotnet build $project -c Release --nologo -v:minimal
if ($LASTEXITCODE -ne 0) { throw 'SSMP build failed' }
$built = Join-Path $SourceRoot 'bin\Release\netstandard2.1\SSMP.dll'
if (-not (Test-Path -LiteralPath $built)) { throw "SSMP build output missing: $built" }
$stage = Join-Path $root 'upstream-release\silksong-coop-mod-0.5.38.1\SSMP'
New-Item -ItemType Directory -Path $stage -Force | Out-Null
Copy-Item -LiteralPath $built -Destination (Join-Path $stage 'SSMP.dll') -Force
$deps = Join-Path $root 'upstream-release\silksong-coop-mod-0.5.38\SSMP\BouncyCastle.Cryptography.dll'
if (Test-Path -LiteralPath $deps) { Copy-Item -LiteralPath $deps -Destination (Join-Path $stage 'BouncyCastle.Cryptography.dll') -Force }
if ($Install) {
    $plugins = Join-Path $GameRoot 'BepInEx\plugins\SSMP'
    if (-not (Test-Path -LiteralPath (Join-Path $plugins 'SSMP.dll'))) { throw "Game SSMP plugin directory missing: $plugins" }
    Copy-Item -LiteralPath $built -Destination (Join-Path $plugins 'SSMP.dll') -Force
    if (Test-Path -LiteralPath (Join-Path $stage 'BouncyCastle.Cryptography.dll')) {
        Copy-Item -LiteralPath (Join-Path $stage 'BouncyCastle.Cryptography.dll') -Destination (Join-Path $plugins 'BouncyCastle.Cryptography.dll') -Force
    }
}
$hash = (Get-FileHash -LiteralPath $built -Algorithm SHA256).Hash
"Built patched SSMP 0.5.38.1: $hash"
"ExpectedSsmp must match this value; tools/Audit.ps1 checks the pin against the installed/staged DLL."
