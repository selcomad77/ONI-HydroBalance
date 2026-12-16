$ErrorActionPreference='Stop'
$code=(Get-Content "$PSScriptRoot/../src/HydroBalance/Balance.cs" -Raw).Replace('internal static class Balance','internal static partial class Balance').Replace('static void Message(','internal static void Message(')
Add-Type -TypeDefinition ($code+(Get-Content "$PSScriptRoot/replay/Mocks.cs" -Raw)) -CompilerOptions '/unsafe'
$files = @(Get-ChildItem "$PSScriptRoot/replay/*.txt")
if ($files.Count -ne 8) {throw "Run python tests/fixtures.py first"}
foreach($file in $files){
    [HydroBalance.Replay]::Run($file.FullName,$false)
    [HydroBalance.Replay]::Run($file.FullName,$true)
}
