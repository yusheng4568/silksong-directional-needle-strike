param(
    [Parameter(Mandatory=$true)][string]$GameDirectory,
    [Parameter(Mandatory=$true)][string]$InputDll,
    [Parameter(Mandatory=$true)][string]$OutputDll
)
$ErrorActionPreference = 'Stop'
$game = $GameDirectory
$cecilPath = Join-Path $game 'BepInEx\core\Mono.Cecil.dll'
$unityCorePath = Join-Path $game 'Hollow Knight Silksong_Data\Managed\UnityEngine.CoreModule.dll'
$unityGuiPath = Join-Path $game 'Hollow Knight Silksong_Data\Managed\UnityEngine.IMGUIModule.dll'
$unityInputPath = Join-Path $game 'Hollow Knight Silksong_Data\Managed\UnityEngine.InputLegacyModule.dll'
$bepPath = Join-Path $game 'BepInEx\core\BepInEx.dll'

Add-Type -Path $cecilPath
$asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($inputDll)
$module = $asm.MainModule
$plugin = @($module.Types | Where-Object { $_.FullName -eq 'DirectionalNeedleStrike.DirectionalNeedleStrikePlugin' })[0]
if ($null -eq $plugin) { throw 'Plugin type not found.' }
$onGui = @($plugin.Methods | Where-Object { $_.Name -eq 'OnGUI' })[0]
$update = @($plugin.Methods | Where-Object { $_.Name -eq 'Update' })[0]
$onDestroy = @($plugin.Methods | Where-Object { $_.Name -eq 'OnDestroy' })[0]
if ($null -eq $onGui -or $null -eq $update -or $null -eq $onDestroy) { throw 'Missing expected Unity lifecycle method.' }
if ($plugin.Methods | Where-Object Name -eq 'LateUpdate') { throw 'Unexpected existing LateUpdate.' }
if (@($plugin.Fields | Where-Object { $_.Name -eq '_showConfig' }).Count -gt 0) { throw 'Patch appears to have already been applied.' }

$unityCore = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($unityCorePath)
$unityGui = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($unityGuiPath)
$unityInput = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($unityInputPath)
$bepAsm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($bepPath)
function Find-Type($assembly, $fullName) {
    foreach ($t in $assembly.MainModule.Types) { if ($t.FullName -eq $fullName) { return $t } }
    throw "Type not found: $fullName"
}
function Find-Method($type, $name, [string]$signature = '') {
    foreach ($m in $type.Methods) {
        if ($m.Name -eq $name -and (($m.Parameters | ForEach-Object { $_.ParameterType.FullName }) -join ',') -ceq $signature) { return $module.ImportReference($m) }
    }
    throw "Method not found: $($type.FullName).$name($signature)"
}
$rectType = Find-Type $unityCore 'UnityEngine.Rect'
$guiType = Find-Type $unityGui 'UnityEngine.GUI'
$inputType = Find-Type $unityInput 'UnityEngine.Input'
$cursorType = Find-Type $unityCore 'UnityEngine.Cursor'
$rectCtor = Find-Method $rectType '.ctor' 'System.Single,System.Single,System.Single,System.Single'
$guiToggle = Find-Method $guiType 'Toggle' 'UnityEngine.Rect,System.Boolean,System.String'
$guiButton = Find-Method $guiType 'Button' 'UnityEngine.Rect,System.String'
$guiBox = Find-Method $guiType 'Box' 'UnityEngine.Rect,System.String'
$guiLabel = Find-Method $guiType 'Label' 'UnityEngine.Rect,System.String'
$getKeyDown = Find-Method $inputType 'GetKeyDown' 'UnityEngine.KeyCode'
$getVisible = Find-Method $cursorType 'get_visible'
$setVisible = Find-Method $cursorType 'set_visible' 'System.Boolean'
$getLock = Find-Method $cursorType 'get_lockState'
$setLock = Find-Method $cursorType 'set_lockState' 'UnityEngine.CursorLockMode'
$boolType = $module.TypeSystem.Boolean
$voidType = $module.TypeSystem.Void

$configFields = @{}
foreach ($name in @('Enabled','EnableUp','EnableDown','DownRequiresAir','VerboseLogging','ShowOnScreenText')) {
    $f = @($plugin.Fields | Where-Object { $_.Name -eq $name })[0]
    if ($null -eq $f) { throw "Config field not found: $name" }
    $configFields[$name] = $f
}
$getValue = ($onGui.Body.Instructions | Where-Object { $_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'get_Value' } | Select-Object -First 1).Operand
$setValue = [Mono.Cecil.MethodReference]::new('set_Value', $voidType, $getValue.DeclaringType)
$setValue.HasThis = $true
$setValue.Parameters.Add([Mono.Cecil.ParameterDefinition]::new($getValue.ReturnType))

$showField = New-Object Mono.Cecil.FieldDefinition '_showConfig', ([Mono.Cecil.FieldAttributes]::Private), $boolType
$plugin.Fields.Add($showField)
$savedVisible = [Mono.Cecil.FieldDefinition]::new('_configCursorWasVisible', [Mono.Cecil.FieldAttributes]::Private, $boolType)
$savedLock = [Mono.Cecil.FieldDefinition]::new('_configCursorLockMode', [Mono.Cecil.FieldAttributes]::Private, $getLock.ReturnType)
$plugin.Fields.Add($savedVisible)
$plugin.Fields.Add($savedLock)
function New-PrivateMethod([string]$name) {
    $m = [Mono.Cecil.MethodDefinition]::new($name, [Mono.Cecil.MethodAttributes]::Private, $voidType)
    $plugin.Methods.Add($m)
    return $m
}
function Emit($opcode, $operand) {
    if ($null -eq $operand) { $il.Append([Mono.Cecil.Cil.Instruction]::Create($opcode)) }
    else { $il.Append([Mono.Cecil.Cil.Instruction]::Create($opcode, $operand)) }
}
$op = [Mono.Cecil.Cil.OpCodes]
$close = New-PrivateMethod 'CloseConfigPanel'
$il = $close.Body.GetILProcessor()
$ret = [Mono.Cecil.Cil.Instruction]::Create($op::Ret)
Emit $op::Ldarg_0
Emit $op::Ldfld $showField
Emit $op::Brfalse $ret
Emit $op::Ldarg_0
Emit $op::Ldc_I4_0
Emit $op::Stfld $showField
Emit $op::Ldarg_0
Emit $op::Ldfld $savedLock
Emit $op::Call $setLock
Emit $op::Ldarg_0
Emit $op::Ldfld $savedVisible
Emit $op::Call $setVisible
$il.Append($ret)

# Run after the game's input Update, which may reset the cursor.
$lateUpdate = New-PrivateMethod 'LateUpdate'
$il = $lateUpdate.Body.GetILProcessor()
$ret = [Mono.Cecil.Cil.Instruction]::Create($op::Ret)
$checkVisible = [Mono.Cecil.Cil.Instruction]::Create($op::Call, $getVisible)
Emit $op::Ldarg_0
Emit $op::Ldfld $showField
Emit $op::Brfalse $ret
Emit $op::Call $getLock
Emit $op::Brfalse $checkVisible
Emit $op::Ldc_I4_0
Emit $op::Call $setLock
$il.Append($checkVisible)
Emit $op::Brtrue $ret
Emit $op::Ldc_I4_1
Emit $op::Call $setVisible
$il.Append($ret)

$checkHotkey = New-PrivateMethod 'CheckConfigHotkey'
$il = $checkHotkey.Body.GetILProcessor()
$ret = [Mono.Cecil.Cil.Instruction]::Create($op::Ret)
$open = [Mono.Cecil.Cil.Instruction]::Create($op::Ldarg_0)
Emit $op::Ldc_I4 ([int]289) # KeyCode.F8
Emit $op::Call $getKeyDown
Emit $op::Brfalse $ret
Emit $op::Ldarg_0
Emit $op::Ldfld $showField
Emit $op::Brfalse $open
Emit $op::Ldarg_0
Emit $op::Call $close
Emit $op::Ret
$il.Append($open)
Emit $op::Call $getVisible
Emit $op::Stfld $savedVisible
Emit $op::Ldarg_0
Emit $op::Call $getLock
Emit $op::Stfld $savedLock
Emit $op::Ldarg_0
Emit $op::Ldc_I4_1
Emit $op::Stfld $showField
$il.Append($ret)
$draw = New-Object Mono.Cecil.MethodDefinition 'DrawConfigPanel', ([Mono.Cecil.MethodAttributes]::Private), $voidType
$plugin.Methods.Add($draw)
$il = $draw.Body.GetILProcessor()
$done = [Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ret)
$il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldarg_0))
$il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldfld, $showField))
$il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Brfalse, $done))
function Emit-Float($v) { $il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldc_R4, [single]$v)) }
function Emit-Rect($x,$y,$w,$h) {
    Emit-Float $x; Emit-Float $y; Emit-Float $w; Emit-Float $h
    $il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Newobj, $rectCtor))
}
function Emit-String($s) { $il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldstr, $s)) }
$oldValue = [Mono.Cecil.Cil.VariableDefinition]::new($boolType)
$newValue = [Mono.Cecil.Cil.VariableDefinition]::new($boolType)
$draw.Body.Variables.Add($oldValue)
$draw.Body.Variables.Add($newValue)
function Emit-ConfigToggle($name,$label,$y) {
    Emit-Rect 55 $y 390 30
    $il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldsfld, $configFields[$name]))
    $il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Callvirt, $getValue))
    Emit $op::Dup
    Emit $op::Stloc $oldValue
    Emit-String $label
    Emit $op::Call $guiToggle
    Emit $op::Dup
    Emit $op::Stloc $newValue
    Emit $op::Ldloc $oldValue
    $skip = [Mono.Cecil.Cil.Instruction]::Create($op::Nop)
    Emit $op::Beq $skip
    Emit $op::Ldsfld $configFields[$name]
    Emit $op::Ldloc $newValue
    Emit $op::Callvirt $setValue
    $il.Append($skip)
}
Emit-Rect 35 25 450 337
Emit-String 'Directional Needle Strike - Settings'
$il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Call, $guiBox))
Emit-Rect 55 55 390 25
Emit-String 'F8: show/hide   Changes save automatically'
$il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Call, $guiLabel))
Emit-ConfigToggle 'Enabled' 'Enabled (master switch)' 90
Emit-ConfigToggle 'EnableUp' 'Enable upward charged slash' 125
Emit-ConfigToggle 'EnableDown' 'Enable downward charged slash' 160
Emit-ConfigToggle 'DownRequiresAir' 'Downward slash requires being airborne' 195
Emit-ConfigToggle 'VerboseLogging' 'Verbose logging' 230
Emit-ConfigToggle 'ShowOnScreenText' 'Show on-screen direction text' 265
Emit-Rect 305 310 160 34
Emit-String 'Close (F8)'
$il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Call, $guiButton))
Emit $op::Brfalse $done
Emit $op::Ldarg_0
Emit $op::Call $close
$il.Append($done)

function Prepend-Call($method, $helper) {
    $processor = $method.Body.GetILProcessor()
    $first = $method.Body.Instructions[0]
    $processor.InsertBefore($first, [Mono.Cecil.Cil.Instruction]::Create($op::Ldarg_0))
    $processor.InsertBefore($first, [Mono.Cecil.Cil.Instruction]::Create($op::Call, $helper))
}
Prepend-Call $update $checkHotkey
Prepend-Call $onGui $draw
Prepend-Call $onDestroy $close

$writer = New-Object Mono.Cecil.WriterParameters
$writer.WriteSymbols = $false
$asm.Write($outputDll, $writer)
Get-FileHash $inputDll -Algorithm SHA256
Get-FileHash $outputDll -Algorithm SHA256
Get-Item $outputDll | Select-Object FullName,Length
