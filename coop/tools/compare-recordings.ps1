# How smoothly each PC showed what the other one moved, as numbers: the same ones that the offline judge gives.
#
#   tools\compare-recordings.ps1                 the newest recording of the game, and the newest of the stand-in player
#   tools\compare-recordings.ps1 one.csv two.csv two recordings: yours, and the one the other player sends you
#
# When somebody changed values (F8, "Values") in the middle, there is a table for each stretch with the same ones, without the first 10
# seconds after the change. So two values can be compared in one ship: two runs never play the same one after the first cut.
#
# A PC records while RecordMovement is on in BepInEx\config\local.shipcoop.cfg (run-local.ps1 -Record turns it on for one run),
# to BepInEx\ShipCoop\recordings. Both PCs need it on in the same ship. It only reads.
param([Parameter(Position = 0)][string]$One = '', [Parameter(Position = 1)][string]$Two = '',
      [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Hardspace Shipbreaker')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$tests = Join-Path $root 'test\obj\Tests.exe'
if (-not (Test-Path $tests)) { throw 'Run build.ps1 -NoTests first: the comparing is in the test program' }
if ([bool]$One -ne [bool]$Two) { throw 'Give two recordings, or none for the newest two' }

function Find-Newest([string]$folder) {
    $file = Get-ChildItem $folder -File -Filter *.csv -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -Last 1
    if (-not $file) { throw "No recordings in $folder" }
    $file.FullName
}

if (-not $One) { $One = Find-Newest (Join-Path $Game 'BepInEx\ShipCoop\recordings'); $Two = Find-Newest (Join-Path $root 'test\obj\recordings') }
foreach ($file in $One, $Two) { if (-not (Test-Path -LiteralPath $file)) { throw "No such recording: $file" } }
"A is $(Split-Path $One -Leaf), B is $(Split-Path $Two -Leaf)"
& $tests -compare (Resolve-Path -LiteralPath $One).Path (Resolve-Path -LiteralPath $Two).Path
exit $LASTEXITCODE
