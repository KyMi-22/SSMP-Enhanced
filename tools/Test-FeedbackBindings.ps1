param([string]$GameRoot='D:\Game\Hollow Knight Silksong',[string]$ExpectedVersion='0.4.0-standard',[string]$ExpectedNetworkVersion='0.4.0-std4')
$ErrorActionPreference='Stop'
$taskRoot=Split-Path -Parent $PSScriptRoot
$nativePath=Join-Path $GameRoot 'BepInEx\plugins\SSMP\SSMP.dll'
$assistPath=Join-Path $taskRoot 'build\Silksong.CoopAssist.dll'
Add-Type -Path (Join-Path $GameRoot 'BepInEx\core\Mono.Cecil.dll')
$native=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($nativePath)
$assist=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($assistPath)
try {
    $release=$assist.MainModule.GetType('Silksong.CoopAssist.ReleaseInfo')
    $actualVersion=($release.Fields|Where-Object Name -EQ 'Version').Constant
    $revision=($release.Fields|Where-Object Name -EQ 'Revision').Constant
    $pluginVersion=($release.Fields|Where-Object Name -EQ 'PluginVersion').Constant
    if($actualVersion -cne $ExpectedVersion){throw "Unexpected release version: $actualVersion"}
    if($revision -cne '20261227-sea-of-sorrow'){throw "Unexpected revision: $revision"}
    if($pluginVersion -cne '0.4.0'){throw "Unexpected BepInEx plugin version: $pluginVersion"}

    $expectedSsmp=$null
    $plugin=$assist.MainModule.GetType('Silksong.CoopAssist.CoopAssistPlugin')
    foreach($field in $plugin.Fields){
        if($field.Name -eq 'ExpectedSsmp' -and $field.HasConstant){$expectedSsmp=[string]$field.Constant}
    }
    if(-not $expectedSsmp){throw 'ExpectedSsmp pin missing'}
    if((Get-FileHash -LiteralPath $nativePath -Algorithm SHA256).Hash -ne $expectedSsmp){throw 'Installed SSMP differs from the bundled Coop Assist build'}

    $nativeVersion=$native.Name.Version
    if($nativeVersion.ToString() -ne '0.5.38.1'){throw "Installed SSMP version is not 0.5.38.1: $nativeVersion"}
    $modVersion=$native.MainModule.GetType('SSMP.Util.ModVersion')
    if(-not $modVersion){throw 'SSMP ModVersion missing'}
    $short=$modVersion.Fields|Where-Object Name -EQ 'Short'
    if(-not $short){throw 'SSMP ModVersion.Short missing'}

    $metadata=$plugin.CustomAttributes|Where-Object {$_.AttributeType.FullName -eq 'BepInEx.BepInPlugin'}
    $numericVersion=[version]($ExpectedVersion -split '-',2)[0]
    if([version]$metadata.ConstructorArguments[2].Value -ne $numericVersion){throw 'Unexpected BepInEx plugin version metadata'}
    if($ExpectedVersion -like '*-standard' -and $metadata.ConstructorArguments[1].Value -cne 'Silksong Coop Assist (Standard)'){throw 'Unexpected BepInEx plugin name'}

    $legacy=@($assist.MainModule.GetTypeReferences()|Where-Object {$_.FullName -like 'SSMP.Api.*'})
    if($legacy.Count){throw ('Old SSMP addon API types are still referenced: '+(($legacy|ForEach-Object FullName|Select-Object -Unique)-join ', '))}
    if($assist.MainModule.GetType('Silksong.CoopAssist.AssistClient') -or $assist.MainModule.GetType('Silksong.CoopAssist.AssistServer')){throw 'Removed client/server addon loader types are still compiled'}
    foreach($name in @('RegisterCoopAssistHandlers','ReceiveClientPacket','ReceiveServerPacket')){
        if(@($plugin.Methods|Where-Object Name -EQ $name).Count -ne 1){throw "Coop wire entry missing: $name"}
    }
    $handlers=$plugin.Methods|Where-Object Name -EQ 'RegisterCoopAssistHandlers'
    $genericCalls=@($handlers.Body.Instructions|Where-Object {$_.Operand -is [Mono.Cecil.GenericInstanceMethod] -and $_.Operand.GenericArguments[0].FullName -eq 'SSMP.Networking.Packet.Data.CoopAssistPacketData'})
    if(@($genericCalls|Where-Object {$_.Operand.Name -eq 'RegisterClientUpdatePacketHandler'}).Count -ne 1 -or
       @($genericCalls|Where-Object {$_.Operand.Name -eq 'RegisterServerUpdatePacketHandler'}).Count -ne 1){throw 'Coop wire handlers are not registered once for each direction'}

    $timing=$assist.MainModule.GetType('Silksong.CoopAssist.RuntimeRepairs').Methods|Where-Object Name -EQ 'AfterTiming'
    $field=$native.MainModule.GetType('SSMP.Fsm.PredictiveInterpolation').Fields|Where-Object Name -EQ '_adaptedCorrectionTime'
    if($field.FieldType.FullName -ne 'System.Single' -or $timing.Parameters[1].Name -ne '____adaptedCorrectionTime' -or $timing.Parameters[1].ParameterType.FullName -ne 'System.Single&'){throw 'Direct RTT field binding invalid'}
    $motion=$assist.MainModule.GetType('Silksong.CoopAssist.PlayerMotionRepairs')
    if($motion.Methods.Name -contains 'BeforePosition' -or $motion.Methods.Name -contains 'BeforeUpdate'){throw 'Retired replacement filter is still present'}
    $update=$native.MainModule.GetType('SSMP.Game.Client.ClientManager').Methods|Where-Object Name -EQ 'OnHeroControllerUpdate'
    $watchReads=@($update.Body.Instructions|Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.FullName -eq 'System.Int64 System.Diagnostics.Stopwatch::get_ElapsedMilliseconds()'})
    if($watchReads.Count -ne 2){throw "Hero update no longer has two stopwatch reads: $($watchReads.Count)"}
    $sampling=$motion.Methods|Where-Object Name -EQ 'SamplingGate'
    if(-not $sampling){throw 'Position sampling transpiler missing'}

    $offline=$native.MainModule.GetType('SSMP.Game.Client.Save.CoopHostSync').Methods|Where-Object Name -EQ 'Merge'
    if($offline.Count -ne 1 -or $offline[0].Parameters.Count -ne 6 -or $offline[0].ReturnType.FullName -ne 'Newtonsoft.Json.Linq.JObject'){throw 'Native host merge signature changed'}
    $save=$native.MainModule.GetType('SSMP.Game.Client.Save.CoopSave')
    foreach($name in @('Hold','ReleaseHold','TryOpen','IsGroupComplete','HasAllMembers','FindMembers','HasUncheckedMember')){
        if(@($save.Methods|Where-Object Name -EQ $name).Count -ne 1){throw "Native session target missing: $name"}
    }
    if(($save.Methods|Where-Object Name -EQ 'ReleaseHold').Parameters.Count -ne 0){throw '0.5.38 ReleaseHold takes no hero argument'}

    "Passed SSMP 0.5.38.1 pin, release $actualVersion [$revision], extension-slot registration, native save/session bindings and native interpolation binding. Static only."
}finally{$native.Dispose();$assist.Dispose()}
