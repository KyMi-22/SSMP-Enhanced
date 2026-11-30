param([string]$GameRoot = 'D:\Game\Hollow Knight Silksong')
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent $PSScriptRoot
$ssmpPath = Join-Path $taskRoot 'BepInEx\plugins\SSMP\SSMP.dll'
if (-not (Test-Path -LiteralPath $ssmpPath)) { $ssmpPath = Join-Path $GameRoot 'BepInEx\plugins\SSMP\SSMP.dll' }
if (-not (Test-Path -LiteralPath $ssmpPath)) { $ssmpPath = Join-Path $taskRoot 'upstream-release\silksong-coop-mod-0.4.142\SSMP\SSMP.dll' }
Add-Type -Path (Join-Path $GameRoot 'BepInEx\core\Mono.Cecil.dll')
$resolver = [Mono.Cecil.DefaultAssemblyResolver]::new()
$dirs = @((Join-Path $GameRoot 'Hollow Knight Silksong_Data\Managed'), (Join-Path $GameRoot 'BepInEx\core'),
    (Split-Path -Parent $ssmpPath), (Join-Path $taskRoot 'build'))
foreach ($dir in $dirs) { $resolver.AddSearchDirectory($dir) }
$parameters = [Mono.Cecil.ReaderParameters]::new()
$parameters.AssemblyResolver = $resolver
$missing = [Collections.Generic.List[string]]::new()
$checked = 0
foreach ($file in @($ssmpPath, (Join-Path $taskRoot 'build\Silksong.CoopAssist.dll'))) {
    $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($file, $parameters)
    foreach ($member in $assembly.MainModule.GetMemberReferences()) {
        $scope = $member.DeclaringType.Scope.Name
        if ($scope -notmatch '^(Assembly-CSharp|UnityEngine.*|PlayMaker|BepInEx|0Harmony|SSMP)$') { continue }
        $checked++
        try { if ($null -eq $member.Resolve()) { $missing.Add($member.FullName) } }
        catch { $missing.Add($member.FullName + ' : ' + $_.Exception.InnerException.Message) }
    }
    if ($file -like '*CoopAssist.dll') {
        # The DebugMod-specific pointer tweak was removed on purpose; keep it out.
        $debugStrings = @($assembly.MainModule.Types | ForEach-Object { $_.Methods } | Where-Object { $_.HasBody } |
            ForEach-Object { $_.Body.Instructions } |
            Where-Object { $_.OpCode.Name -eq 'ldstr' -and "$($_.Operand)" -like '*DebugMod*' })
        $checked++
        if ($debugStrings.Count) { $missing.Add('DebugMod integration must stay out of the plugin') }
    }
    $assembly.Dispose()
}
$ssmp = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($ssmpPath, $parameters)
$bindings = @{
    'SSMP.Game.Client.ClientManager' = @('_coopSave', '_modSettings')
    'SSMP.Game.Client.Save.CoopSave' = @('_rescue', '_checkedMembers', '_waitingMembers')
    # TransportLifecycleRepairs replaces the UDP/DTLS receive loops and owns teardown of these members.
    'SSMP.Networking.Client.DtlsClient' = @('MaxPacketSize', '_socket', '_clientDatagramTransport',
        '<DtlsTransport>k__BackingField', '_receiveTaskTokenSource', '_tlsClient', 'DataReceivedEvent')
}
foreach ($name in $bindings.Keys) {
    $type = $ssmp.MainModule.GetType($name)
    foreach ($field in $bindings[$name]) {
        $checked++
        if ($null -eq $type -or $field -notin $type.Fields.Name) { $missing.Add("Binding $name.$field") }
    }
}
$datagram = $ssmp.MainModule.GetType('SSMP.Networking.Client.ClientDatagramTransport')
$checked++
if ($null -eq $datagram -or $datagram.BaseType.FullName -ne 'SSMP.Networking.Transport.UDP.UdpDatagramTransport') {
    $missing.Add('ClientDatagramTransport base type')
}
$rescue = $ssmp.MainModule.GetType('SSMP.Game.Client.Save.CoopSave').NestedTypes | Where-Object Name -eq 'PendingRescue'
foreach ($prop in @('Outcome', 'ScreenBack')) {
    if ($prop -notin $rescue.Properties.Name) { $missing.Add("Rescue property $prop") }
}
$nativeHooks = @{
    'SSMP.Game.Client.ScenePath' = @('Get')
    'SSMP.Game.Client.BossRoomCoop' = @('IsInStoryTriggers','IsLocalHeroInStoryTrigger')
    'SSMP.Game.Client.Save.CoopSave' = @('OnInteractionSwitchState','AfterSharedPurchase','Refund')
    'SSMP.Networking.Client.DtlsClient' = @('SocketReceiveLoop','DtlsReceiveLoop','InternalDisconnect')
    'SSMP.Networking.Transport.UDP.UdpDatagramTransport' = @('TryEnqueueReceivedData','Receive','Close','Dispose')
}
foreach ($name in $nativeHooks.Keys) {
    $type = $ssmp.MainModule.GetType($name)
    foreach ($method in $nativeHooks[$name]) {
        $checked++
        if ($null -eq $type -or $method -notin $type.Methods.Name) { $missing.Add("Hook $name.$method") }
    }
}
$ssmp.Dispose()
$game = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $GameRoot 'Hollow Knight Silksong_Data\Managed\Assembly-CSharp.dll'), $parameters)
$gameBindings = @{
    'GameManager' = @('hasFinishedEnteringScene','profileID','LastSceneLoad')
    'HeroController' = @('cState','controlReqlinquished')
    'PlayerData' = @('atBench','health')
}
foreach ($name in $gameBindings.Keys) {
    $type = $game.MainModule.GetType($name)
    foreach ($member in $gameBindings[$name]) {
        if ($member -notin $type.Fields.Name -and $member -notin $type.Properties.Name) { $missing.Add("Game binding $name.$member") }
    }
}
# The waiting view stops drawing the hero's vignette plates; pin the members it reads.
$vignetteBindings = @{
    'HeroController' = @('vignette','heroLight')
    'HeroLight' = @('vignette')
}
foreach ($name in $vignetteBindings.Keys) {
    $type = $game.MainModule.GetType($name)
    foreach ($field in $vignetteBindings[$name]) {
        $checked++
        if ($null -eq $type -or $field -notin $type.Fields.Name) { $missing.Add("Vignette binding $name.$field") }
    }
}
# The borrow flow opens the game's own yes/no panel and resumes the interrupted purchase through these.
$borrowHooks = @{
    'DialogueYesNoBox' = @('Open')
    'ShopItem' = @('SetPurchased')
    'SimpleShopMenu' = @('GetCurrentSelectedItem','OnPaneStart','OnPaneEnd','ConfirmYes','ConfirmNo')
    'YesNoBox' = @('SelectYes','SelectNo')
    'InventoryPaneBase' = @('get_IsPaneActive')
}
foreach ($name in $borrowHooks.Keys) {
    $type = $game.MainModule.GetType($name)
    foreach ($method in $borrowHooks[$name]) {
        $checked++
        if ($null -eq $type -or $method -notin $type.Methods.Name) { $missing.Add("Borrow hook $name.$method") }
    }
}
$purchaseFields = @{ 'SimpleShopMenu' = @('pane','state'); 'YesNoBox' = @('pane','currentYes') }
foreach ($name in $purchaseFields.Keys) {
    $type = $game.MainModule.GetType($name)
    foreach ($field in $purchaseFields[$name]) {
        $checked++
        if ($null -eq $type -or $field -notin $type.Fields.Name) { $missing.Add("Purchase context $name.$field") }
    }
}
$saveWithCallback = @($game.MainModule.GetType('GameManager').Methods | Where-Object {
    $_.Name -eq 'SaveGame' -and ($_.Parameters.ParameterType.FullName -join '|') -eq
        'System.Int32|System.Action`1<System.Boolean>|System.Boolean|AutoSaveName'
})
$checked++
if ($saveWithCallback.Count -ne 1) { $missing.Add('GameManager.SaveGame overload with native completion callback') }
# The resume call passes a sub-item index, not the price: pin the parameter types so a wrong call is caught.
$setPurchased = $game.MainModule.GetType('ShopItem').Methods | Where-Object Name -EQ SetPurchased | Select-Object -First 1
$checked++
if ($null -eq $setPurchased -or ($setPurchased.Parameters.ParameterType.FullName -join '|') -ne 'System.Action|System.Int32') {
    $missing.Add('ShopItem.SetPurchased(Action,int) parameter types')
}
$hero = $game.MainModule.GetType('HeroController')
$cstate = ($hero.Fields | Where-Object Name -eq 'cState').FieldType.Resolve()
foreach ($member in @('dead','onGround')) { if ($member -notin $cstate.Fields.Name -and $member -notin $cstate.Properties.Name) { $missing.Add("Hero state $member") } }
$paymentCalls = @(
    @{ Type='ShopItem'; Method='SetPurchased'; Debit='TakeGeo' },
    @{ Type='SimpleShopMenu'; Method='ConfirmYes'; Debit='TakeCurrency' },
    @{ Type='HutongGames.PlayMaker.Actions.TakeCurrency'; Method='OnEnter'; Debit='TakeCurrency' }
)
foreach ($entry in $paymentCalls) {
    $checked++
    $method = $game.MainModule.GetType($entry.Type).Methods | Where-Object Name -eq $entry.Method
    $debits = @($method.Body.Instructions | Where-Object {
        $_.Operand -is [Mono.Cecil.MethodReference] -and
        $_.Operand.DeclaringType.Name -eq 'CurrencyManager' -and $_.Operand.Name -eq $entry.Debit
    })
    if ($debits.Count -ne 1) { $missing.Add("Expected one native charge in $($entry.Type).$($entry.Method)") }
}
$game.Dispose()
"Static references checked: $checked"
if ($missing.Count -gt 0) { $missing | Set-Content (Join-Path $taskRoot 'build\missing-references.txt'); $missing | Select-Object -First 25; throw "$($missing.Count) unresolved members" }
'Static reference and status-binding audit passed. This is not a runtime test.'
