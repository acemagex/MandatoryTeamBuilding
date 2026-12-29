# RETIRED since 2026-12-24: docs\design\player-rig.md says why. The body is in the mod itself now.
# Spike, not shipped: builds ShipCoop.dll with this folder's checks in place of src\Gallery.cs. Then: test\run-local.ps1 -Role looks
param([string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Hardspace Shipbreaker', [Parameter(Mandatory)][string]$Clip, [Parameter(Mandatory)][string]$Truth, [switch]$Short)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot\..\.."; $managed = "$Game\Shipbreaker_Data\Managed"; $core = "$Game\BepInEx\core"
$text = Get-Content "$root\build.ps1" -Raw
$names = [regex]::Matches([regex]::Match($text, "(?s)\`$names = (.*?)\`$refs").Groups[1].Value, "'([^']+)'") | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique
if (-not $names) { throw "Retired: the mod's build.ps1 has no list of the game's files any more. The last version with it is d86b270; for the body, use prototypes\player-body\build.ps1" }
$names += 'UnityEngine.AnimationModule', 'Unity.RenderPipelines.HighDefinition.Runtime', 'Unity.RenderPipelines.Core.Runtime', 'BBI.Unity.Core'
$sources = Get-ChildItem "$root\src\*.cs" | Where-Object Name -ne 'Gallery.cs' | ForEach-Object FullName
$ours = 'SkinFit', 'Glb', 'Slicer', 'OurBank', 'Clip', 'Body', 'Gallery' | ForEach-Object { "$PSScriptRoot\$_.cs" }
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /noconfig /nostdlib+ /target:library /optimize+ $(if ($Short) { '/define:SHORT' }) ($names | ForEach-Object { "/r:$managed\$_.dll" }) "/r:$core\BepInEx.dll" "/r:$core\0Harmony.dll" "/resource:$(Resolve-Path $Clip),test.clip" "/resource:$(Resolve-Path $Truth),test-truth.txt" "/out:$root\ShipCoop.dll" $sources $ours
if ($LASTEXITCODE) { throw 'Build failed' }
"Built $root\ShipCoop.dll with $(if ($Short) { 'the checks to repeat' } else { 'the rig checks' })"
