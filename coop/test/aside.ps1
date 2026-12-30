# For a run that opens the game without our mod, or without BepInEx, test\run-local.ps1 takes one file out of its place: it stays
# beside it as <name>.off. So it can always come back, whatever was killed in between. test\game-run.ps1 does that too, for a
# run-local.ps1 that was killed. The first of these loads BepInEx: Windows takes it for its own library of that name.
# The last one is a mod that the player may have beside ours. It is away for every run that isn't about it, so that a run says the same with
# and without it.
$canBeOff = @{ BepInEx = 'winhttp.dll'; ShipCoop = 'BepInEx\plugins\ShipCoop.dll'; ShipBuilder = 'BepInEx\plugins\ShipBuilder.dll' }
function Set-Aside([string]$game, [string]$what) { $file = Join-Path $game $canBeOff[$what]; Move-Item -LiteralPath $file "$file.off" }
# What it says goes to the screen and not back to who calls it: test\game-run.ps1 takes everything that comes back for something that went wrong.
function Restore-Aside([string]$game) {
    foreach ($what in $canBeOff.Keys) {
        $file = Join-Path $game $canBeOff[$what]
        if (-not (Test-Path -LiteralPath "$file.off")) { continue }
        if (-not (Test-Path -LiteralPath $file)) { Move-Item -LiteralPath "$file.off" $file; continue }
        # Somebody has put one there since, such as tools\deploy.ps1 restore: that one stays.
        if ($what -ne 'ShipBuilder' -or (Get-FileHash -LiteralPath $file).Hash -eq (Get-FileHash -LiteralPath "$file.off").Hash) { Remove-Item -LiteralPath "$file.off"; continue }
        # The ship builder is the player's, so the one from before isn't ours to throw away. BepInEx loads only what ends with .dll.
        $kept = "$file.before-$(Get-Date -Format 'yyyyMMdd-HHmmss')"; Move-Item -LiteralPath "$file.off" $kept
        Write-Host "Somebody has put another $(Split-Path $file -Leaf) in the game since a run took the player's out. That one stays, and the one from before is kept as $kept"
    }
}
