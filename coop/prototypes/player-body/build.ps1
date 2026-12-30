# Tries the suit on the game's extracted shapes, without the game. The body's code itself is in src\, and its tests are among the mod's own.
# It writes only to local\player-body, which git ignores.
#
#   build.ps1 -Bench -Shapes x              how long things take, how much cloth comes through, and pictures. -Shapes: where the extracted shapes are
#   build.ps1 -Bench -Shapes x -Inside      only what cuts lay open: a sheet of the trunk and one of the limbs, today's look beside the new one, and how long that takes
#   build.ps1 -Bench -Shapes x -Clips y     the clips in that folder instead, played in whole scenes on that suit. -StandIns: a folder with some for clips that aren't made yet.
#                                           -Scene burn: only the scenes with that in their name, and every hasty moment in them. "blows" does the blows over other moves,
#                                           "holes" the hits by a stinger, and "thuds" pushes, the hull and a loose part at 5, 10 and 20 m/s, each with a .json for the film. "clasps" a hand that holds another player, without a clip. "thuds" and "clasps" also need ThrusterPack.bin among the shapes
#                                           Each of them is also written as a clip, to local\player-body\pictures\scenes, for prototypes\suit-moves\film.py to draw
#
# -Mod: another worktree whose code to try. It is only read.
# It waits while a session of the modpack has the whole PC, as the mod's own build does.
param([string]$Mod, [switch]$Bench, [string]$Shapes, [switch]$Inside, [string]$Clips, [string]$StandIns, [string]$Scene, [string]$SlotTool,
      [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Hardspace Shipbreaker')
$ErrorActionPreference = 'Stop'
$here = (Resolve-Path "$PSScriptRoot\..\..").Path
$Mod = if ($Mod) { (Resolve-Path $Mod).Path.TrimEnd('\') } else { $here }
if (-not (Test-Path "$Mod\src\Core\Body")) { throw "$Mod has no src\Core\Body, so the body isn't in that version of the mod" }
if (-not $Bench) { "Nothing to do without -Bench: the body is in the mod now, and build.ps1 of the mod runs its tests"; return }
if ($Inside -and ($Clips -or $StandIns -or $Scene)) { throw '-Inside is a run of its own, without clips' }
if (-not $Shapes) { throw 'Say with -Shapes where the extracted shapes are: the rig session has them in local\proto of its worktree' }
$out = "$here\local\player-body"
$ownTemp = & "$here\..\tools\own-temp.ps1"
try {
. "$Mod\tools\quiet-pc.ps1"
Wait-ForTurn $(if ($SlotTool) { $SlotTool } else { $SlotToolHere }) $Game

$env:DOTNET_CLI_TELEMETRY_OPTOUT = $env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = $env:DOTNET_NOLOGO = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = $env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
# What is set here counts more than what the project says. The slashes at the end have to be there, and doubled, or they would escape the quote.
$said = dotnet build "$PSScriptRoot\bench\Bench.csproj" --configuration Release --no-incremental -nodeReuse:false -verbosity:quiet "-property:Game=$Game" "-property:Mod=$Mod" `
    "-property:BaseIntermediateOutputPath=$out\obj\Bench\\" "-property:OutputPath=$out\Bench\\" "-property:RestoreConfigFile=$Mod\nuget.config"
if ($LASTEXITCODE) {
    $wrong = @(@($said) -match '\berror\b' | ForEach-Object { ($_ -replace ' \[[^\]]+\]\s*$', '').Trim().Replace("$PSScriptRoot\", '').Replace("$Mod\", '') } | Select-Object -Unique)
    if ($wrong) { $wrong | Out-Host } else { $said | Out-Host }
    throw 'The bench did not compile'
}
if ($Scene -and -not $StandIns) { $StandIns = $Clips }   # the bench goes by the order; the clips themselves count more than a stand-in
$with = @((Resolve-Path $Shapes).Path, "$out\pictures"); foreach ($folder in $Clips, $StandIns) { if ($folder) { $with += (Resolve-Path $folder).Path } }; if ($Scene) { $with += $Scene }; if ($Inside) { $with += 'inside' }
& "$out\Bench\Bench.exe" $with | Out-Host
if ($LASTEXITCODE) { throw 'The bench failed' }
}
finally { & "$here\..\tools\own-temp.ps1" -Back $ownTemp }
