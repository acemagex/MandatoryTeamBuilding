# Prints a ShipCoop.dll's build number, as the game's main menu shows it: the first 8 digits of its module id.
# In a process of its own, as one process can only look at one file with this name:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\build-id.ps1 ShipCoop.dll
param([Parameter(Mandatory = $true)][string]$Dll)
$ErrorActionPreference = 'Stop'
try { [Reflection.Assembly]::ReflectionOnlyLoad([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Dll).Path)).ManifestModule.ModuleVersionId.ToString('N').Substring(0, 8) }
catch { 'unknown'; exit 1 }
