# Puts a build into the game, and puts back what was there before.
#
#   tools\deploy.ps1 free       is the PC free for the game? (docs\running-the-game.md) Changes nothing; exit code 0 means yes.
#                               It asks the list that "git config mtb.slotList" names, or looks for itself when there is none
#                               -InGap: only while the modpack's side keeps it free for us. -NeedMinutes 8: and that long
#   tools\deploy.ps1 status     what is installed, and what restore would put back
#   tools\deploy.ps1 install    puts this folder's ShipCoop.dll (or -Dll <file>) into the game, and keeps the one there
#   tools\deploy.ps1 restore    puts the kept one back, and what a run that was cut off had taken out of the game's folder
#
# Installing several times in a row keeps the first DLL, the one from before you began. Another worktree can't install
# until that has been put back. Nothing is changed while the game runs, and every copy is compared by its SHA-256.
# The kept DLL is in BepInEx\ShipCoop-deploy: not under plugins, where BepInEx would load it as well.
# To run the game, use test\game-run.ps1, which calls this: docs\running-the-game.md.
param([Parameter(Mandatory = $true, Position = 0)][ValidateSet('free', 'status', 'install', 'restore')][string]$Command,
      [string]$Dll, [switch]$InGap, [double]$NeedMinutes = 0, [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Hardspace Shipbreaker',
      # The rest is for tools\test-tools.ps1.
      [string]$GameProcess = 'Shipbreaker', [string]$SlotTool = '',
      [string[]]$HeavyNames = @('java', 'javaw'), [double]$HeavyGB = 2, [double]$NeedGB = 8, [double]$MaxCores = 1, [double]$MaxBusy = 0.25,
      [string]$SteamApps = 'HKCU:\Software\Valve\Steam\Apps')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
function Test-GameRuns { [bool](Get-Process $GameProcess -ErrorAction SilentlyContinue) }

if ($Command -eq 'free') {
    . "$PSScriptRoot\quiet-pc.ps1"
    if (-not $SlotTool) { $SlotTool = $SlotToolHere }
    $busy = @(Get-PcTrouble -GameProcess $GameProcess -SlotTool $SlotTool -HeavyNames $HeavyNames -HeavyGB $HeavyGB -NeedGB $NeedGB -MaxCores $MaxCores -MaxBusy $MaxBusy -SteamApps $SteamApps -InGap:$InGap -NeedMinutes $NeedMinutes)
    if ($busy) { 'The PC is NOT free. Wait, and stop nothing that you did not start:'; $busy | ForEach-Object { "  $_" }; exit 1 }
    if (-not $SlotTool) { 'The PC is free, as far as it shows: no other game, enough memory, and a quiet processor'; exit 0 }
    $left = Get-GapLeft (Get-Slots $SlotTool)
    "The PC is free: no modpack server, build or client$(if ($null -ne $left) { ". It is kept free for us for another $([Math]::Floor($left)) minutes" })"
    exit 0
}

$plugins = Join-Path $Game 'BepInEx\plugins'
if (-not (Test-Path -LiteralPath $plugins)) { throw "No BepInEx\plugins in $Game (pass -Game)" }
$installed = Join-Path $plugins 'ShipCoop.dll'
$keep = Join-Path $Game 'BepInEx\ShipCoop-deploy'
$kept = Join-Path $keep 'previous.dll'
$stateFile = Join-Path $keep 'state.json'

function Get-Hash([string]$file) { if (Test-Path -LiteralPath $file) { (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash } else { '' } }
function Get-Name([string]$file) {
    if (-not (Test-Path -LiteralPath $file)) { return 'none' }
    "build $(powershell -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\build-id.ps1" $file), SHA-256 $((Get-Hash $file).Substring(0, 12))"
}
# Copied beside its target first, so that the DLL in the game is always a whole one.
function Copy-Checked([string]$from, [string]$to, [string]$hash) {
    $part = "$to.part"
    Copy-Item -LiteralPath $from $part -Force
    if ((Get-Hash $part) -ne $hash) { Remove-Item -LiteralPath $part; throw "The copy of $from is not the same as the original; nothing was replaced" }
    Move-Item -LiteralPath $part $to -Force
    if ((Get-Hash $to) -ne $hash) { throw "$to is not what was copied there" }
}
function Assert-GameClosed { if (Test-GameRuns) { throw 'The game is running. Close it first; nothing was changed' } }

# One at a time on this PC. The stand-ins of tools\test-tools.ps1 have folders of their own, and wait only for themselves.
$mutex = New-Object Threading.Mutex($false, "ShipCoop-deploy$(if ($GameProcess -ne 'Shipbreaker') { "-$GameProcess" })")
try { $mine = $mutex.WaitOne(10000) } catch [Threading.AbandonedMutexException] { $mine = $true }
if (-not $mine) { throw 'Another session is installing or restoring right now' }
try {
    $state = if (Test-Path -LiteralPath $stateFile) { Get-Content -LiteralPath $stateFile -Raw -Encoding UTF8 | ConvertFrom-Json }
    if ($Command -eq 'status') {
        "In the game: $(Get-Name $installed)"
        if (-not $state) { 'Nothing to restore: no session has installed a build' }
        else {
            "Installed by: $($state.from), commit $($state.commit), at $($state.at)"
            if ((Get-Hash $installed) -ne $state.installed) { 'But that is not the DLL in the game now: something else replaced it' }
            "To restore: $(if ($state.previous) { Get-Name $kept } else { 'no mod at all, as before' })"
        }
    }
    if ($Command -eq 'install') {
        Assert-GameClosed
        if (-not $Dll) { $Dll = Join-Path $root 'ShipCoop.dll' }
        if (-not (Test-Path -LiteralPath $Dll)) { throw "No $Dll. Run build.ps1 first" }
        $Dll = (Resolve-Path -LiteralPath $Dll).Path
        if ($state -and $state.from -ne $root) { throw "$($state.from) has a build in the game. When that session is done: tools\deploy.ps1 restore" }
        $new = Get-Hash $Dll
        New-Item -ItemType Directory -Force $keep | Out-Null
        if (-not $state) {
            $previous = Get-Hash $installed
            if ($previous) { Copy-Checked $installed $kept $previous }
        }
        else { $previous = $state.previous }
        # Written before the DLL is replaced: if this stops halfway, restore still knows what was there.
        [pscustomobject]@{ previous = $previous; installed = $new; from = $root; commit = "$(git -C $root rev-parse --short HEAD)$(if (git -C $root status --porcelain) { ' with changes' })"; at = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss') } |
            ConvertTo-Json | Out-File -LiteralPath $stateFile -Encoding utf8
        Copy-Checked $Dll $installed $new
        "Installed $(Get-Name $installed)"
        "Kept for restore: $(if ($previous) { Get-Name $kept } else { 'no mod at all, as before' })"
    }
    if ($Command -eq 'restore') {
        Assert-GameClosed
        . "$root\test\aside.ps1"; Restore-Aside $Game   # what a run had taken out when the PC went down
        if (-not $state) { throw 'Nothing to restore: no session has installed a build' }
        if ($state.previous -and (Get-Hash $kept) -ne $state.previous) { throw "$kept is missing or damaged, so nothing was changed. The mod's last release is in play\" }
        $now = Get-Hash $installed
        if ($now -and $now -ne $state.installed -and $now -ne $state.previous) {
            # Somebody else's build, such as one from test\run-local.ps1. Not ours to lose.
            $aside = Join-Path $keep "replaced-$($now.Substring(0, 12)).dll"
            Copy-Checked $installed $aside $now
            "The DLL in the game wasn't the one installed here. It is kept as $aside"
        }
        if ($state.previous) { Copy-Checked $kept $installed $state.previous; Remove-Item -LiteralPath $kept }
        elseif ($now) { Remove-Item -LiteralPath $installed }
        Remove-Item -LiteralPath $stateFile
        "Restored: $(Get-Name $installed)"
    }
}
finally { $mutex.ReleaseMutex() }
