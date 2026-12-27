param([string]$Version,[string]$OutputPath,[string]$GameRoot='D:\Game\Hollow Knight Silksong')
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$dll=Join-Path $root 'build/Silksong.CoopAssist.dll'
$ssmpDir=Join-Path $root 'upstream-release/silksong-coop-mod-0.5.38.1/SSMP'
if(-not (Test-Path -LiteralPath (Join-Path $ssmpDir 'SSMP.dll'))){$ssmpDir=Join-Path $GameRoot 'BepInEx/plugins/SSMP'}
$debugRoot=Join-Path $root 'debug-release/DebugMod'
if(-not (Test-Path -LiteralPath (Join-Path $debugRoot 'DebugMod.dll'))){$debugRoot=Join-Path $GameRoot 'BepInEx/plugins/DebugMod'}
$cecil=Join-Path $root 'upstream-release/silksong-coop-mod-0.5.38.1/BepInEx_win_x64_5.4.23.4/BepInEx/core/Mono.Cecil.dll'
if(-not (Test-Path -LiteralPath $cecil)){$cecil=Join-Path $GameRoot 'BepInEx/core/Mono.Cecil.dll'}
Add-Type -Path $cecil
    $built=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($dll)
    $expectedSsmp=$null
try{
    $release=$built.MainModule.GetType('Silksong.CoopAssist.ReleaseInfo')
    $actualVersion=($release.Fields|Where-Object Name -EQ Version).Constant
    $revision=($release.Fields|Where-Object Name -EQ Revision).Constant
    if($Version -and $Version -cne $actualVersion){throw 'Update version differs from the built plugin'}
    $Version=$actualVersion
    $resource=$built.MainModule.Resources|Where-Object Name -EQ 'Silksong.CoopAssist.ProgressSyncCatalog.json'
    $sha=[Security.Cryptography.SHA256]::Create()
    try{$catalogHash=[BitConverter]::ToString($sha.ComputeHash($resource.GetResourceData())).Replace('-','')}finally{$sha.Dispose()}
    if($catalogHash -ne (Get-FileHash -LiteralPath (Join-Path $root 'assets/ProgressSyncCatalog.json')).Hash){throw 'Rebuild: embedded progress catalog differs from source'}
    $expectedSsmp=($built.MainModule.GetType('Silksong.CoopAssist.CoopAssistPlugin').Fields|
        Where-Object {$_.Name -eq 'ExpectedSsmp' -and $_.HasConstant}|ForEach-Object {[string]$_.Constant})
}finally{$built.Dispose()}
$package="Silksong-Coop-$Version-update"
if(-not $OutputPath){$OutputPath=Join-Path $root "dist/$package.zip"}
if(Test-Path -LiteralPath $OutputPath){throw 'Output already exists; archive the previous revision first'}
$stage=Join-Path $root "build/update-$Version-$revision"
if(Test-Path -LiteralPath $stage){throw 'Update staging directory already exists; choose a new revision'}
$files=@{
    'BepInEx/plugins/SSMP/Silksong.CoopAssist.dll'=$dll
    'BepInEx/plugins/SSMP/SSMP.dll'=Join-Path $ssmpDir 'SSMP.dll'
    'BepInEx/plugins/SSMP/BouncyCastle.Cryptography.dll'=Join-Path $ssmpDir 'BouncyCastle.Cryptography.dll'
    'BepInEx/plugins/SSMP/Fonts/AaXuanYuanTi-2.ttf'=Join-Path $root 'build/Fonts/AaXuanYuanTi-2.ttf'
    'Install.md'=Join-Path $root 'hotreload-docs/Install.md'
    'THIRD-PARTY.md'=Join-Path $root 'THIRD-PARTY.md'
}
$debugPrefix=(Resolve-Path -LiteralPath $debugRoot).Path.TrimEnd('\')+'\'
foreach($file in Get-ChildItem -LiteralPath $debugRoot -Recurse -File){
    $relative=$file.FullName.Substring($debugPrefix.Length).Replace('\','/')
    $files['BepInEx/plugins/DebugMod/'+$relative]=$file.FullName
}
$validation="Validation-$Version.md"
$validationPath=Join-Path $root "hotreload-docs/$validation"
if(Test-Path -LiteralPath $validationPath -PathType Leaf){
    $files[$validation]=$validationPath
}
$previewRollback=Join-Path $root 'build/CoopAssist-0.2.9-grand-gate-maps.zip'
if(Test-Path -LiteralPath $previewRollback -PathType Leaf){
    $files['Rollback/CoopAssist-0.2.9-grand-gate-maps.zip']=$previewRollback
}
$priorUpdate=Join-Path $root 'dist/Silksong-Coop-0.3.0-preview-update.zip'
if($Version -like '*-standard' -and (Test-Path -LiteralPath $priorUpdate -PathType Leaf)){
    $files['Rollback/Silksong-Coop-0.3.0-preview-update.zip']=$priorUpdate
}
# The DLL of the revision this one replaces, so a bad build can be stepped back from in one unzip.
$priorRevision=Get-ChildItem -LiteralPath (Join-Path $root 'build') -Filter 'CoopAssist-*-standard-*.zip' -File -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
if($Version -like '*-standard' -and $priorRevision){
    $files['Rollback/'+$priorRevision.Name]=$priorRevision.FullName
}
foreach($source in $files.Values){
    if(-not (Test-Path -LiteralPath $source -PathType Leaf)){throw "Required update file missing: $source"}
}
if((Get-FileHash -LiteralPath $files['BepInEx/plugins/SSMP/SSMP.dll'] -Algorithm SHA256).Hash -ne $expectedSsmp){
    throw 'Update SSMP.dll does not match the Coop Assist ExpectedSsmp pin'
}
$debugVersion=[Diagnostics.FileVersionInfo]::GetVersionInfo($files['BepInEx/plugins/DebugMod/DebugMod.dll']).ProductVersion
if($debugVersion -notlike '1.2.4*'){throw "Update DebugMod must be 1.2.4, got $debugVersion"}
$rows=@(foreach($pair in $files.GetEnumerator()){
    $target=Join-Path $stage $pair.Key
    New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force|Out-Null
    Copy-Item -LiteralPath $pair.Value -Destination $target
    [pscustomobject]@{Path=$pair.Key;Bytes=(Get-Item -LiteralPath $target).Length;Sha256=(Get-FileHash -LiteralPath $target).Hash}
})
$manifest=[ordered]@{
    Package=$package;CoopAssist=$Version;Revision=$revision;SSMP='0.5.38.1';DebugMod='1.2.4';GameVersion='1.1.33502'
    GameTested=$false;MultiplayerTested=$false;CoopAssistSha256=(Get-FileHash -LiteralPath $dll).Hash
    ProgressCatalogSha256=$catalogHash;Files=$rows
}
$manifest|ConvertTo-Json -Depth 8|Set-Content -LiteralPath (Join-Path $stage 'Manifest.json') -Encoding utf8
New-Item -ItemType Directory -Path (Split-Path -Parent $OutputPath) -Force|Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($stage,$OutputPath,[IO.Compression.CompressionLevel]::Optimal,$false)
Get-Item -LiteralPath $OutputPath|Select-Object FullName,Length
