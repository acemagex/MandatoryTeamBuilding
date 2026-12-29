# Hosts an automatic test for another real PC, through a friends-only Steam lobby.
# First call with -Start: launches the game and prints the lobby number. Then with -Finish: waits for the end and prints the results.
param([switch]$Start, [switch]$Finish, [string]$Share = 'a', [int]$Seed = 3, [int]$Seconds = 15, [int]$Level = 3, [string]$Rough = '', [int]$Gap = 15, [int]$Minutes = 30,
      [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Hardspace Shipbreaker')
$ErrorActionPreference = 'Stop'
$folder = Join-Path $Game 'BepInEx\ShipCoop'
$log = "$HOME\AppData\LocalLow\Blackbird Interactive\Hardspace_ Shipbreaker\Player.log"
$mark = "$PSScriptRoot\obj\lobby-game.txt"   # the game this script started
$plan = Join-Path $folder 'autotest.txt'
$tests = Join-Path $folder 'ShipCoop.Tests.dll'   # the other PC needs it in the same place, or its plan does nothing
if ($Start) {
    if (Get-Process Shipbreaker -ErrorAction SilentlyContinue) { throw 'The game is already running.' }
    Get-ChildItem $folder -File | Where-Object Name -match '^(shot-\d\.png|autotest.*\.txt|ship-(host|join)\.txt)$' | Remove-Item -Confirm:$false
    Copy-Item "$PSScriptRoot\..\ShipCoop.dll" (Join-Path $Game 'BepInEx\plugins\ShipCoop.dll') -Force
    $line = $null
    try {
        Copy-Item "$PSScriptRoot\..\ShipCoop.Tests.dll" $tests -Force   # before the plan, as in run-local.ps1
        [IO.File]::WriteAllLines($plan, @('role=host', 'lobby=1', 'players=1', "level=$Level", "share=$Share", "seed=$Seed", "seconds=$Seconds", "gap=$Gap") + $(if ($Rough) { "rough=$Rough" }))
        $from = Get-Date
        & (Get-ItemProperty 'HKCU:\Software\Valve\Steam').SteamExe -applaunch 1161580
        $end = $from.AddMinutes(3)
        while ((Get-Date) -lt $end) {
            Start-Sleep -Seconds 2
            $running = Get-Process Shipbreaker -ErrorAction SilentlyContinue
            if ($running) { [IO.File]::WriteAllText($mark, "$($running.Id)") }
            if ($running -and (Get-Item $log).LastWriteTime -gt $from) {
                $line = Select-String -Path $log -Pattern 'LOBBY \d+' | Select-Object -Last 1
                if ($line) { $line.Line; return }
            }
        }
        'NO LOBBY'
    }
    # No lobby: the game may not even be open, and then the plan would make a test of the player's next start.
    finally { if (-not $line) { Remove-Item $plan, $tests -ErrorAction SilentlyContinue } }
}
if ($Finish) {
    $id = [int][IO.File]::ReadAllText($mark)
    $end = (Get-Date).AddMinutes($Minutes)
    while ((Get-Date) -lt $end -and (Get-Process -Id $id -ErrorAction SilentlyContinue | Where-Object ProcessName -eq 'Shipbreaker')) { Start-Sleep -Seconds 2 }
    Get-Process -Id $id -ErrorAction SilentlyContinue | Where-Object ProcessName -eq 'Shipbreaker' | ForEach-Object { 'THE GAME HUNG or took too long, closing it'; Stop-Process -Id $_.Id -Force -Confirm:$false; [void]$_.WaitForExit(20000) }   # this script started it
    $result = Join-Path $folder 'autotest-result.txt'
    "Result: $(if (Test-Path $result) { Get-Content $result } else { 'none' })"
    Select-String -Path $log -Pattern 'Mandatory Team Building|ShipCoop|Exception' | ForEach-Object Line
    Remove-Item $plan, $tests -ErrorAction SilentlyContinue
}
