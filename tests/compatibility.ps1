#requires -Version 7.2
# Run in a fresh process after build.ps1. No Steam or Unity session is needed.
param([string]$Managed = $env:ONI_MANAGED)
$ErrorActionPreference = 'Stop'
if (!$Managed) { throw 'Provide -Managed or set ONI_MANAGED.' }
$game = [Reflection.Assembly]::LoadFrom((Resolve-Path "$Managed/Assembly-CSharp.dll").Path)
$mod = [Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot/../dist/HydroBalance/HydroBalance.dll").Path)
$guard = $mod.GetType('HydroBalance.Compatibility', $true)
$flags = [Reflection.BindingFlags]'NonPublic,Static'
$guard.GetMethod('Validate', $flags).Invoke($null, @())
'PASS - installed game interface'

function Test-Rejection([string]$Label, [string]$Check, [object[]]$Arguments) {
    $method = $guard.GetMethod($Check, $flags)
    try { $method.Invoke($null, $Arguments) }
    catch {
        $cause = $_.Exception.GetBaseException()
        if ($cause -isnot [InvalidOperationException] -or !$cause.Message.StartsWith('Unexpected signature or layout')) { throw }
        "PASS - rejected $Label"
        return
    }
    throw "Failed to reject $Label"
}
$frame = $game.GetType('Sim+GameDataUpdate', $true)
$chunk = $game.GetType('Sim+ElementChunkInfo', $true)
$pe = $game.GetType('PrimaryElement', $true)
Test-Rejection 'missing hook' Method @($pe,'MissingSetMass',$false,[void],[type[]]@([float]))
Test-Rejection 'changed parameter' Method @($pe,'SetMass',$false,[void],[type[]]@([double]))
Test-Rejection 'changed return type' Method @($pe,'SetMass',$false,[int],[type[]]@([float]))
Test-Rejection 'changed static flag' Method @($pe,'SetMass',$true,[void],[type[]]@([float]))
Test-Rejection 'changed pointer offset' Field @($frame,'elementChunkInfos',$chunk.MakePointerType(),324)
Test-Rejection 'changed heat type' Field @($chunk,'deltaKJ',[double],4)
Test-Rejection 'changed array stride' Layout @($chunk,16)
Test-Rejection 'changed temperature property' Property @($pe,'Temperature',[double],$true,$false)
Test-Rejection 'changed message ID' Constant @($game.GetType('SimMessageHashes'),'PrepareGameData',0)
'Compatibility tests passed'
