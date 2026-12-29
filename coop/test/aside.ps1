# For a run that opens the game without our mod, or without BepInEx, test\run-local.ps1 takes one file out of its place: it stays
# beside it as <name>.off. So it can always come back, whatever was killed in between. test\game-run.ps1 does that too, for a
# run-local.ps1 that was killed. The first of these loads BepInEx: Windows takes it for its own library of that name.
$canBeOff = @{ BepInEx = 'winhttp.dll'; ShipCoop = 'BepInEx\plugins\ShipCoop.dll' }
function Set-Aside([string]$game, [string]$what) { $file = Join-Path $game $canBeOff[$what]; Move-Item -LiteralPath $file "$file.off" }
function Restore-Aside([string]$game) {
    foreach ($file in $canBeOff.Values | ForEach-Object { Join-Path $game $_ }) {
        if (-not (Test-Path -LiteralPath "$file.off")) { continue }
        # Somebody has put one there since, such as tools\deploy.ps1 restore: that one stays.
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath "$file.off" } else { Move-Item -LiteralPath "$file.off" $file }
    }
}
