# Spike, not shipped: one run of the rig checks in the real game, in a gap that the modpack's side keeps free for us (docs\running-the-game.md).
#
#   run.ps1 -OnlyCheck    would it start now? Starts nothing
#   run.ps1 -Most 4       the run, closed after 4 minutes whatever it is doing. The short checks need under two
#
# It takes this folder's ShipCoop.dll as it is. The game closes early when the gap does, or when someone opens Minecraft or another
# game on Steam. Then the DLL, the mod's folder and its settings are as before. Like test\game-run.ps1, for a build of this spike, and
# with measurements of the game from outside. Exit code: 0 done, 2 nothing was started, 3 closed early, 1 something isn't as before.
param([double]$Most = 4, [switch]$OnlyCheck, [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Hardspace Shipbreaker',
      # The rest is for run-test.ps1, which puts stand-ins here.
      [string]$GameProcess = 'Shipbreaker', [string]$Launcher = '', [string]$SteamApps = 'HKCU:\Software\Valve\Steam\Apps',
      [string]$SlotTool = "$env:APPDATA\PrismLauncher\instances\Faetouched\tools\headless-test.js", [string[]]$HeavyNames = @('java', 'javaw'), [double]$HeavyGB = 2, [double]$NeedGB = 8)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
. "$root\tools\quiet-pc.ps1"
$spare = 1.5   # minutes at the end of the gap, to close the game and put everything back
$mod = "$Game\BepInEx"; $dll = "$mod\plugins\ShipCoop.dll"
function Say([string]$text) { "$(Get-Date -Format 'HH:mm:ss')  $text" }
function Get-Hash([string]$file) { if (Test-Path -LiteralPath $file) { (Get-FileHash -LiteralPath $file).Hash } else { '' } }
function Get-Files { "$mod\ShipCoop", "$mod\config" | Where-Object { Test-Path -LiteralPath $_ } | ForEach-Object { Get-ChildItem -LiteralPath $_ -Recurse -File } | ForEach-Object { $_.FullName } }
function Copy-To([string]$file, [string]$folder) { $to = Join-Path $folder $file.Substring("$mod\".Length); New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null; Copy-Item -LiteralPath $file $to -Force }
function Invoke-Deploy([string]$command) {
    $ErrorActionPreference = 'Continue'   # what it says about an error must not end this script
    $said = & powershell -NoProfile -ExecutionPolicy Bypass -File "$root\tools\deploy.ps1" $command -Game $Game -GameProcess $GameProcess 2>&1 | ForEach-Object { "$_" }
    [pscustomobject]@{ Ok = $LASTEXITCODE -eq 0; Said = ($said -join "`n") }
}
function Get-Trouble {
    if (-not (Test-Path "$root\ShipCoop.dll")) { 'run build.ps1 of this folder first' }
    if (-not $Launcher -and -not (Get-Process steam -ErrorAction SilentlyContinue)) { 'Steam is not open' }
    Get-PcTrouble -GameProcess $GameProcess -SlotTool $SlotTool -HeavyNames $HeavyNames -HeavyGB $HeavyGB -NeedGB $NeedGB -MaxCores 1 -SteamApps $SteamApps -InGap -NeedMinutes ($Most + $spare)
}

$trouble = @(Get-Trouble)
if ($trouble) { 'NOT STARTED:'; $trouble | ForEach-Object { "  $_" }; exit 2 }
if ($OnlyCheck) { "It would start: $([Math]::Floor((Get-GapLeft (Get-Slots $SlotTool)))) minutes of the gap are left"; exit 0 }

$out = "$root\local\run-$(Get-Date -Format 'MMdd-HHmmss')"; New-Item -ItemType Directory -Force "$out\before" | Out-Null
$before = Get-Hash $dll; Copy-Item $dll "$out\before"
$kept = @{}; foreach ($file in Get-Files) { $kept[$file] = Get-Hash $file; Copy-To $file "$out\before" }
$sampler = Start-Job -ArgumentList "$out\measured.csv", $GameProcess -ScriptBlock {
    param($file, $name)
    'time,uptime,workingSetMB,privateMB,cpuPercentOfPC,gpuDedicatedMB,gpu3dPercent,cardUsedMB,bigJava,wholePcCpuPercent' | Out-File $file -Encoding utf8
    $last = $null; $cores = [Environment]::ProcessorCount
    while ($true) {
        $p = Get-Process $name -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($p) {
            $now = Get-Date; $cpu = 0; if ($last) { $cpu = ($p.TotalProcessorTime - $last[1]).TotalSeconds / ($now - $last[0]).TotalSeconds / $cores * 100 }; $last = $now, $p.TotalProcessorTime
            $gpu = 0; $busy = 0; $whole = 0
            try { $c = (Get-Counter "\GPU Process Memory(pid_$($p.Id)_*)\Dedicated Usage", "\GPU Engine(pid_$($p.Id)_*engtype_3D)\Utilization Percentage", '\Processor(_Total)\% Processor Time' -ErrorAction Stop).CounterSamples
                $gpu = ($c | Where-Object Path -match 'dedicated' | Measure-Object CookedValue -Sum).Sum / 1MB; $busy = ($c | Where-Object Path -match 'utilization' | Measure-Object CookedValue -Sum).Sum; $whole = ($c | Where-Object Path -match '% processor time').CookedValue } catch { }
            $card = (& nvidia-smi --query-gpu=memory.used --format=csv,noheader,nounits 2>$null | Select-Object -First 1)
            $java = @(Get-Process java, javaw -ErrorAction SilentlyContinue | Where-Object PrivateMemorySize64 -gt 2GB).Count
            [string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0:HH:mm:ss},{1:F0},{2:F0},{3:F0},{4:F1},{5:F0},{6:F0},{7},{8},{9:F0}', $now, ($now - $p.StartTime).TotalSeconds, $p.WorkingSet64 / 1MB, $p.PrivateMemorySize64 / 1MB, $cpu, $gpu, $busy, $card, $java, $whole) | Out-File $file -Append -Encoding utf8
        }
        Start-Sleep -Milliseconds 1200
    }
}
$wrong = @(); $stop = "$out\stop"; $playing = $false; $began = Get-Date
$installed = Invoke-Deploy 'install'
if (-not $installed.Ok) { Stop-Job $sampler; Remove-Job $sampler -Force; "NOT STARTED: $($installed.Said)"; Remove-Item $out -Recurse; exit 2 }
try {
    # In a process of its own: with its errors redirected in here, one harmless line from Steam would end this script.
    $line = "-NoProfile -ExecutionPolicy Bypass -File `"$root\test\run-local.ps1`" -Role looks -Minutes $($Most.ToString([Globalization.CultureInfo]::InvariantCulture)) -StopFile `"$stop`" -Game `"$Game`" -GameProcess $GameProcess"
    if ($Launcher) { $line += " -Launcher `"$Launcher`"" }
    Say "The run starts, at most $Most minutes. $(($installed.Said -split "`n")[0])"
    $playing = $true
    $child = Start-Process powershell $line -RedirectStandardOutput "$out\run.txt" -RedirectStandardError "$out\run-errors.txt" -WindowStyle Hidden -PassThru
    [void]$child.Handle   # or its exit code is lost
    $asked = Get-Date; $closed = 0
    while (-not $child.WaitForExit(1000)) {
        if (((Get-Date) - $began).TotalMinutes -gt $Most + 1) { Say 'The run hangs, so it is stopped from here'; Stop-Process -Id $child.Id; $child.WaitForExit(); break }
        if (Test-Path -LiteralPath $stop) { continue }
        if ($others = @(Get-OtherGames $HeavyNames $HeavyGB $SteamApps)) { Say "Someone wants to play, so our game closes: $($others -join '; ')"; New-Item $stop | Out-Null; continue }
        if (((Get-Date) - $asked).TotalSeconds -lt 8) { continue }
        # Twice in a row, as the list can fail to answer once.
        $asked = Get-Date; $trouble = @(Get-SlotTrouble (Get-Slots $SlotTool) -InGap); $closed = if ($trouble) { $closed + 1 } else { 0 }
        if ($closed -ge 2) { Say "The gap closed, so the game closes too: $($trouble -join '; ')"; New-Item $stop | Out-Null }
    }
    if ($child.ExitCode -eq 0) { $playing = $false }   # run-local.ps1 has closed its game, so from here on an open one is somebody else's
    Say "The run ended with code $($child.ExitCode)"
}
catch { $wrong += "this script failed: $_" }
finally {
    # Each step on its own, so that one that fails doesn't keep the DLL from coming back.
    if ($playing) { try { Get-Process $GameProcess -ErrorAction SilentlyContinue | Where-Object { $_.StartTime -ge $began } | ForEach-Object { Stop-Process -Id $_.Id -Force; [void]$_.WaitForExit(20000) } } catch { $wrong += "closing the game: $_" } }
    for ($i = 0; $i -lt 5; $i++) { $restored = Invoke-Deploy 'restore'; if ($restored.Ok) { break }; Start-Sleep -Seconds 3 }
    if (-not $restored.Ok) { $wrong += "tools\deploy.ps1 restore: $($restored.Said)" }
    if ((Get-Hash $dll) -ne $before) { $wrong += "the DLL in the game is not the one from before. That one is in $out\before" } else { Say "The game is closed, and the DLL from before is back: $before" }
    try { Stop-Job $sampler; Remove-Job $sampler -Force; Copy-Item "$HOME\AppData\LocalLow\Blackbird Interactive\Hardspace_ Shipbreaker\Player.log" $out -ErrorAction SilentlyContinue } catch { $wrong += "the measurements: $_" }
    if (Get-Process $GameProcess -ErrorAction SilentlyContinue) { $wrong += "a game that isn't ours is open, so the mod's folder and settings stay as they are. As they were before: $out\before" }
    else { try {
        foreach ($file in Get-Files) { if (-not $kept.ContainsKey($file)) { Move-Item -LiteralPath $file $out -Force } }   # what this run made: pictures, results
        foreach ($file in @($kept.Keys)) { if ((Get-Hash $file) -ne $kept[$file]) { if (Test-Path -LiteralPath $file) { Copy-To $file "$out\changed" }; Copy-Item -LiteralPath (Join-Path "$out\before" $file.Substring("$mod\".Length)) $file -Force } }
    } catch { $wrong += "the mod's folder and settings: $_" } }
}
if ($wrong) { Say 'NOT AS IT WAS BEFORE, look at this first:'; $wrong | ForEach-Object { "  $_" } } else { Say 'The mod''s folder and settings are as before' }
"Everything from this run is in $out"
if ($wrong) { exit 1 }
if (Test-Path -LiteralPath $stop) { exit 3 }
exit 0
