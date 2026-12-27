param([string]$GameRoot='D:\Game\Hollow Knight Silksong')
$ErrorActionPreference='Stop'
$taskRoot=Split-Path -Parent $PSScriptRoot
Add-Type -Path (Join-Path $GameRoot 'BepInEx\core\Mono.Cecil.dll')
$native=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $GameRoot 'BepInEx\plugins\SSMP\SSMP.dll'))
$assist=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $taskRoot 'build\Silksong.CoopAssist.dll'))
try {
    $interpolation=$native.MainModule.GetType('SSMP.Fsm.PredictiveInterpolation')
    $hooks=$assist.MainModule.GetType('Silksong.CoopAssist.PlayerMotionRepairs')
    if($hooks.Methods.Name -contains 'BeforePosition' -or $hooks.Methods.Name -contains 'BeforeUpdate' -or $hooks.Methods.Name -contains 'AfterEnable'){
        throw 'Retired player-only prediction replacement is still compiled'
    }
    $install=$hooks.Methods|Where-Object Name -EQ 'Install'
    $strings=@($install.Body.Instructions|Where-Object {$_.OpCode.Name -eq 'ldstr'}|ForEach-Object Operand)
    if('OnHeroControllerUpdate' -notin $strings -or 'SamplingGate' -notin $strings){throw 'Sampling transpiler is not installed on the native hero update'}
    $sampling=$hooks.Methods|Where-Object Name -EQ 'SamplingGate'
    if(-not $sampling){throw 'SamplingGate missing'}
    $method=$native.MainModule.GetType('SSMP.Game.Client.ClientManager').Methods|Where-Object Name -EQ 'OnHeroControllerUpdate'
    if(-not $method){throw 'Native hero update target missing'}
    $reads=@($method.Body.Instructions|Where-Object {$_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.FullName -eq 'System.Int64 System.Diagnostics.Stopwatch::get_ElapsedMilliseconds()'})
    if($reads.Count -ne 2){throw "Sampling gate has $($reads.Count) reads"}
    $constants=@($method.Body.Instructions|Where-Object {$_.OpCode.Name -eq 'ldc.i4.s'}|ForEach-Object {[int]$_.Operand})
    if(16 -notin $constants){throw 'Expected native 16 ms comparison missing'}
    $allConstants=@($method.Body.Instructions|Where-Object {$_.OpCode.Name -eq 'ldc.i4'}|ForEach-Object {[int]$_.Operand})
    if(250 -notin $allConstants){throw 'Expected native stationary comparison missing'}
    $manager=$native.MainModule.GetType('SSMP.Game.Client.PlayerManager')
    $name=$manager.Fields|Where-Object Name -EQ 'PlayerContainerName'
    if($name.Constant -ne 'Player Container'){throw 'Player-only object identity changed'}
    $timing=$assist.MainModule.GetType('Silksong.CoopAssist.RuntimeRepairs').Methods|Where-Object Name -EQ 'AfterTiming'
    $field=$interpolation.Fields|Where-Object Name -EQ '_adaptedCorrectionTime'
    if($field.FieldType.FullName -ne 'System.Single' -or $timing.Parameters[1].Name -ne '____adaptedCorrectionTime' -or $timing.Parameters[1].ParameterType.FullName -ne 'System.Single&'){
        throw 'Direct adaptive correction-time field binding invalid'
    }
    $player=@($interpolation.Methods|Where-Object Name -EQ 'SetNewPosition')
    if($player.Count -ne 1 -or $player[0].Parameters.Count -ne 3){throw 'Native SetNewPosition signature changed'}
    "Passed native sampling targets (60 Hz moving, 250 ms stationary), retired replacement filter, player-only identity and adaptive correction-time field binding. Static check only."
} finally {$native.Dispose();$assist.Dispose()}
