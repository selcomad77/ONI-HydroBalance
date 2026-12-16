#requires -Version 7.2
param([string]$Managed = $env:ONI_MANAGED)
$ErrorActionPreference = 'Stop'
if (!$Managed) { throw 'Pass -Managed pointing to OxygenNotIncluded_Data/Managed or set ONI_MANAGED.' }
$Managed = (Resolve-Path -LiteralPath $Managed).Path
$sdk = dotnet --version
if ($LASTEXITCODE) { throw 'Install a .NET SDK.' }
$line = dotnet --list-sdks | Where-Object { $_.StartsWith("$sdk [") } | Select-Object -First 1
if (!$line) { throw "Cannot locate SDK $sdk" }
$base = $line.Substring($line.IndexOf('[') + 1).TrimEnd(']')
$csc = Join-Path $base "$sdk/Roslyn/bincore/csc.dll"
$refs = 'mscorlib','netstandard','System','System.Core','UnityEngine','UnityEngine.CoreModule','Assembly-CSharp','Assembly-CSharp-firstpass','0Harmony' | ForEach-Object {
    $path = Join-Path $Managed "$_.dll"
    if (!(Test-Path -LiteralPath $path)) { throw "Missing reference $path" }
    "/reference:$path"
}
foreach ($name in 'HydroBalance','HydroTrace') {
    $src = Join-Path $PSScriptRoot "src/$name"
    $out = Join-Path $PSScriptRoot "dist/$name"
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    $files = @(Get-ChildItem -LiteralPath $src -Filter '*.cs' -File | Select-Object -ExpandProperty FullName)
    & "$PSScriptRoot/tests/check-targets.ps1" -Managed $Managed -Source $files[0]
    dotnet $csc /nologo /nostdlib /target:library /unsafe /optimize+ /deterministic "/out:$out/$name.dll" @refs @files
    if ($LASTEXITCODE) { throw "Failed to build $name" }
    Copy-Item -LiteralPath "$src/mod.yaml","$src/mod_info.yaml" -Destination $out
    Write-Host "Built $out"
}
