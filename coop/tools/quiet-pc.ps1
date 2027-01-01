# Is the PC quiet enough for the game, or for a build? Dot-source it: tools\deploy.ps1 free, test\game-run.ps1, build.ps1 and
# tools\test-tools.ps1 ask here. The rules are in
# docs\running-the-game.md. What reads the modpack's slot list takes text, so tools\test-tools.ps1 can try it with made-up lists.
#
# A PC that several projects share can have a list of who uses it. Where it is, this clone's own git settings say, for all its worktrees:
#   git config mtb.slotList "<full path of the program that says the list>"
# Without that setting there is no list, and these scripts go by what they see themselves: an open game, the memory, a busy processor.
# With it the list has to answer, or the PC counts as busy. In here, an empty $SlotTool means that there is no list.
#
# The list ("node <that program> slots", on the owner's PC the modpack's headless-test.js) has lines like these:
#   "  pack-1  free"
#   "  bare    run by pid 12 since 05:34 UTC (what it is)"
#   "  bare-2  series by pid 15 since 05:40 UTC (what it is), until 06:10 UTC, now: run --bare ..."   many short servers in a row
#   "  waiting for a build slot: pid 12 (what); pid 13 (what)"
#   "  waiting for the whole computer: pid 14 (what)"
# One or two small test games can also have the PC together. They measure nothing, but nothing else may start beside them:
#   "  pack-1  client by pid 16 since 05:45 UTC (what it is (up to 12 min), 3.0 GB)"
#   "  waiting as a test client: pid 17 (what, 3.0 GB), gives up 07:00 UTC, in 60 min"
# To keep the PC free for us, the modpack's side takes all its own slots at once, under a name with $GapWords in it:
#   "  pack-1  whole by pid 14 since 10:30 UTC (a quiet gap for the ShipCoop run (delegating session) (up to 20 min))"
# While it still waits for the last slots, the ones it has look the same. Only its place in the queue tells.
# For a run that doesn't measure anything it can also keep one place beside its servers and builds, and lets no Minecraft
# client start meanwhile:
#   "  pack-3  place by pid 14 since 10:30 UTC (a place beside others for the ShipCoop run), until 11:00 UTC"
# A place with other words is somebody else's program, which shares the PC as well: beside our place it may stay.
$GapWords = 'quiet gap for the ShipCoop run'
$BesideWords = 'a place beside others for the ShipCoop run'
$GapMinutes = 20   # where the list doesn't say "up to"
$ReservesGB = 8    # what Windows still has to be able to give out beside others

# What this clone's own git settings say, one or more. Never the user's (--global): the rehearsals make throwaway clones, and these must not
# find the real list. A clone whose settings can't be read must not look like one without them.
function Get-Setting([string]$Name) {
    $ErrorActionPreference = 'Continue'
    if (-not (Test-Path -LiteralPath "$PSScriptRoot\..\..\.git") -or -not (Get-Command git -ErrorAction SilentlyContinue)) { return }   # unpacked from a zip
    $said = @(& git -C $PSScriptRoot config --local --get-all $Name 2>$null); $code = $LASTEXITCODE
    $global:LASTEXITCODE = 0   # 1 only means that there is none, and whoever loads this file goes by the exit code of something else
    if ($code -gt 1) { throw "git can't read the settings of this clone (exit code $code), so nobody knows whether this PC has a list of who uses it. Try: git -C `"$PSScriptRoot`" config --local --list" }
    $said
}

# Minutes until the gap or our place beside others ends, counted from the first slot that was taken for it. Nothing if there is none.
function Get-GapLeft([string]$Slots, [datetime]$UtcNow = [datetime]::UtcNow) {
    $left = foreach ($line in $Slots -split "`r?`n") {
        if (($line.Contains($GapWords) -or $line.Contains($BesideWords)) -and $line -match '^\s+(?!waiting (?:for|as) )\S+\s.*?\bsince (\d\d):(\d\d) UTC') {
            $age = ($UtcNow.TimeOfDay - (New-Object TimeSpan ([int]$Matches[1]), ([int]$Matches[2]), 0)).TotalMinutes
            if ($age -lt -1) { $age += 1440 }   # it began before midnight
            # A place names its end. Only "whole" always says "up to", so without an end that counts.
            if ($line -match ', until (\d\d):(\d\d) UTC(\s*$| \(above the cap)') {
                $to = ((New-Object TimeSpan ([int]$Matches[1]), ([int]$Matches[2]), 0) - $UtcNow.TimeOfDay).TotalMinutes
                $(if ($to -lt -720) { $to + 1440 } elseif ($to -gt 720) { $to - 1440 } else { $to }); continue
            }
            $(if ($line -match '\(up to (\d+) min\)') { [int]$Matches[1] } else { $GapMinutes }) - $age
        }
    }
    if ($null -ne $left) { ($left | Measure-Object -Minimum).Minimum }
}

# What in the slot list is in the way, one line each. -InGap: the gap has to be there, as a PC that is only free by chance
# doesn't stay so. -NeedMinutes: that much of the gap has to be left.
function Get-SlotTrouble([string]$Slots, [switch]$InGap, [double]$NeedMinutes = 0, [datetime]$UtcNow = [datetime]::UtcNow) {
    $lines = @($Slots -split "`r?`n" | Where-Object { $_ -match '^\s+\S' })
    $slot = @($lines | Where-Object { $_ -notmatch '^\s+waiting (?:for|as) ' })
    if (-not $slot) { return "can't tell: the modpack's slot list gave no slots" }   # a failed command must not look like a free PC
    # Whatever isn't free or ours is in the way, also a kind of holder that nobody has thought of here.
    $slot | Where-Object { $_ -notmatch '^\s+\S+\s+free\s*$' -and -not $_.Contains($GapWords) } | ForEach-Object { "modpack server or build: $($_.Trim())" }
    # Those who wait can't start while all slots of their kind are ours.
    $ours = { param($kind) $all = @($slot | Where-Object { $_ -match "^\s+$kind(-\d+)?\s" }); $all.Count -gt 0 -and -not ($all | Where-Object { -not $_.Contains($GapWords) }) }
    $waiting = @($lines | Where-Object { $_ -match '^\s+waiting (?:for|as) ' })
    $holders = @($slot | Where-Object { $_.Contains($GapWords) -and $_ -match '\bby pid (\d+)' } | ForEach-Object { [regex]::Match($_, '\bby pid (\d+)').Groups[1].Value })
    $taking = @($waiting | ForEach-Object { [regex]::Matches($_, '[:;] pid (\d+) \(') } | Where-Object { $holders -contains $_.Groups[1].Value })
    $open = (& $ours 'pack') -and (& $ours 'bare') -and (& $ours 'build') -and -not $taking
    foreach ($line in $waiting) {
        $harmless = if ($line -match '^\s+waiting (?:for the whole computer|as a test client):') { $open } elseif ($line -match '^\s+waiting for an? (\w+) slot') { & $ours $Matches[1] } else { $false }
        if (-not $harmless) { "modpack server or build: $($line.Trim())" }
    }
    $left = Get-GapLeft $Slots $UtcNow
    if ($InGap -and -not $open) { "the gap for us isn't open$(if ($taking) { ' yet: it still waits for the last slots' })" }
    if ($null -ne $left -and $left -lt $NeedMinutes) { "only $([Math]::Floor([Math]::Max(0, $left))) minutes of the gap are left, this needs $([Math]::Ceiling($NeedMinutes))" }
}

function Test-Beside([string]$Slots) { [bool]($Slots -split "`r?`n" | Where-Object { $_ -match '^\s+(?!waiting (?:for|as) )\S' -and $_.Contains($BesideWords) }) }

# The same as Get-SlotTrouble, for our place beside others: servers and builds may run there, but nobody may play or measure.
function Get-BesideTrouble([string]$Slots, [double]$NeedMinutes = 0, [datetime]$UtcNow = [datetime]::UtcNow) {
    $lines = @($Slots -split "`r?`n" | Where-Object { $_ -match '^\s+\S' })
    $slot = @($lines | Where-Object { $_ -notmatch '^\s+waiting (?:for|as) ' })
    if (-not $slot) { return "can't tell: the modpack's slot list gave no slots" }
    if (-not (Test-Beside $Slots)) { 'there is no place for us beside the others' }
    # Who takes the slots for the whole PC or a test client and still waits for the last ones, waits for ours too, and does nothing until then.
    $taking = @($lines | Where-Object { $_ -match '^\s+waiting (?:for the whole computer|as a test client):' } | ForEach-Object { [regex]::Matches($_, '[:;] pid (\d+)') } | ForEach-Object { $_.Groups[1].Value })
    foreach ($line in $slot) {
        if ($line -match '^\s+\S+\s+(free\s*$|(run|series|build|place) by pid \d)' -or $line -match '^\s+other NeoForge server pid \d' -or $line.Contains($BesideWords)) { continue }
        if ($line -match '^\s+\S+\s+(?:whole|client) by pid (\d+)' -and $taking -contains $Matches[1]) { continue }
        "not beside this: $($line.Trim())"
    }
    $left = Get-GapLeft $Slots $UtcNow
    if ($null -ne $left -and $left -lt $NeedMinutes) { "only $([Math]::Floor([Math]::Max(0, $left))) minutes of our place are left, this needs $([Math]::Ceiling($NeedMinutes))" }
}

# Nothing when it can't be read. -Seconds: for how long to ask again before that, as an answer can fail. Whatever can be read
# comes back at once, also that someone has the whole PC.
function Get-Slots([string]$SlotTool, [double]$Seconds = 0) {
    if (-not $SlotTool -or -not (Test-Path -LiteralPath $SlotTool)) { return '' }
    $end = (Get-Date).AddSeconds($Seconds)
    while ($true) {
        $said = & node $SlotTool slots | Out-String
        if (-not $LASTEXITCODE -and $said -match '(?m)^\s+(pack|bare|build)(-\d+)?\s') { return $said }
        if ((Get-Date) -ge $end) { return '' }
        Start-Sleep -Seconds 2
    }
}

# Builds and tests wait here while a session has the whole PC: it measures something, and half a minute of compiling spoils
# it. They wait for a test client too, as no build may run beside one. Twice a session of ours didn't look at the list by itself,
# so the scripts do. A gap that is kept for us only counts while a run is under way in it: the game is open, or a build is in it
# that has to come out again.
# They also wait while a game is open, and $AfterGame minutes longer, in case it is started again. For Minecraft the list says
# both, and it knows the player's own from a hidden one that a session tests with. One that starts after another game has
# closed can't know about that game.
# On a PC without a list there is nothing to wait for. Nor with "none", for a build inside a slot of ours.
$SlotToolHere = "$(@(Get-Setting mtb.slotList) | Select-Object -Last 1)"
function Get-Whole([string]$Slots, [bool]$OurRun) { $Slots -split "`r?`n" | Where-Object { $_ -match '^\s+\S+\s+(?:whole|client)\b' -and ($OurRun -or -not $_.Contains($GapWords)) } }
function Wait-ForTurn([string]$SlotTool = $SlotToolHere, [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Hardspace Shipbreaker', [int]$Seconds = 10,
                      [string]$SteamApps = $SteamGames, [double]$AfterGame = 5) {
    if (-not $SlotTool -or $SlotTool -eq 'none') { return }
    if (-not (Test-Path -LiteralPath $SlotTool)) { throw "Can't tell whether someone has the whole PC: the list isn't at $SlotTool. If it has moved: git config mtb.slotList `"<its new place>`". To go on without it: -SlotTool none" }
    $told = ''; $failed = 0; $played = $null
    while ($true) {
        $slots = Get-Slots $SlotTool
        $whole = @(Get-Whole $slots ((Test-Path -LiteralPath "$Game\BepInEx\ShipCoop-deploy\state.json") -or [bool](Get-Process Shipbreaker -ErrorAction SilentlyContinue)))
        if ($slots -match '(?m)^\s+(pack|bare|build)(-\d+)?\s') { $failed = 0 } else { $failed++ }   # a failed command must not look like a free PC
        if ($failed -ge 3) { throw "Can't tell whether someone has the whole PC: the modpack's slot list gave no slots. To go on without it: -SlotTool none" }
        $still = @($slots -split "`r?`n" | Where-Object { $_ -match '^EVERYTHING STANDS STILL' })
        $open = @(Get-Games $SteamApps -Shipbreaker)
        if ($open) { $played = Get-Date }
        $kind, $why = if ($whole) { 'whole', "someone has the whole PC: $(($whole[0] -replace '^\s+\S+\s+', '').Trim())" }
            elseif ($still) { 'still', "the modpack's list says: $($still[0].Trim())" }
            elseif ($open) { 'open', ($open -join '; ') }
            elseif ($played -and ((Get-Date) - $played).TotalMinutes -lt $AfterGame) { 'closed', "a game closed less than $AfterGame minutes ago, and may be started again" }
        if (-not $why -and -not $failed) { if ($told) { "$(Get-Date -Format HH:mm:ss) Going on" | Out-Host }; return }
        if ($why -and $kind -ne $told) { $told = $kind; "$(Get-Date -Format HH:mm:ss) Waiting, as $why" | Out-Host }
        Start-Sleep -Seconds $Seconds
    }
}

# Processor cores that these programs use together. Builds outside the modpack's queue show here and nowhere else.
function Get-Cores([string[]]$Names, [double]$Seconds = 3) {
    $before = @{}
    Get-Process $Names -ErrorAction SilentlyContinue | ForEach-Object { $before[$_.Id] = $_.TotalProcessorTime.TotalSeconds }
    if (-not $before.Count) { return 0.0 }
    $clock = [Diagnostics.Stopwatch]::StartNew(); Start-Sleep -Milliseconds ([int]($Seconds * 1000)); $used = 0.0
    Get-Process $Names -ErrorAction SilentlyContinue | ForEach-Object { $used += $_.TotalProcessorTime.TotalSeconds - [double]$before[$_.Id] }   # one that just started counts in full
    $used / $clock.Elapsed.TotalSeconds
}

# Games that Steam doesn't mark: by the names in this clone's settings, wherever they are from (git config --add mtb.gameName "<the program's
# name>*"), and big programs in the folders that games are installed in. Not Shipbreaker, which each script looks at by itself, and not
# what is always open: launchers and Wallpaper Engine.
$GameFolders = '\\(steamapps\\common|Epic Games|GOG Galaxy\\Games|GOG Games|XboxGames|Riot Games|Grinding Gear Games|EA Games|Ubisoft Game Launcher\\games)\\'
$NoGames = '\\(Hardspace Shipbreaker|wallpaper_engine|Epic Games\\Launcher|Riot Games\\Riot Client)\\'
$GameNames = @(Get-Setting mtb.gameName)
function Get-GamesOutside([string[]]$Names = $GameNames, [double]$BigGB = 0.5) {
    Get-Process | Where-Object { $name = $_.Name; @($Names | Where-Object { $_ -and $name -like $_ }).Count -or ($_.PrivateMemorySize64 -gt $BigGB * 1GB -and $_.Path -match $GameFolders -and $_.Path -notmatch $NoGames) } |
        ForEach-Object { "another game is open: $($_.Name) (process $($_.Id))" }
}

# All open games but Minecraft, one line each. Steam marks its own. With a made-up list in the place of Steam's, a test sees only
# what is in there, and not what is really open. -Shipbreaker: that one too.
$SteamGames = 'HKCU:\Software\Valve\Steam\Apps'
function Get-Games([string]$SteamApps = $SteamGames, [switch]$Shipbreaker) {
    Get-ChildItem $SteamApps -ErrorAction SilentlyContinue | Where-Object { $_.PSChildName -notin '1161580', '431960' -and $_.GetValue('Running') -eq 1 } |   # Shipbreaker, Wallpaper Engine
        ForEach-Object { "another game is open on Steam: $($_.GetValue('Name')) ($($_.PSChildName))" }
    if ($SteamApps -ne $SteamGames) { return }
    Get-GamesOutside
    if ($Shipbreaker -and (Get-Process Shipbreaker -ErrorAction SilentlyContinue)) { 'Shipbreaker is open' }
}

# What someone plays on this PC, one line each: Minecraft clients, which the slot list doesn't show, and the games above.
# -Beside: servers and builds may run, so only what looks like a client counts, or what doesn't show how it was started.
$ClientLine = 'forgeclient|--assetIndex|fml\.startup\.client|NewLaunch\.jar|org\.prismlauncher\.'   # the modpack's own words for it (headless-slots.js)
$OwnersLine = 'NewLaunch\.jar|org\.prismlauncher\.'   # Prism starts the owner's game, as javaw. The modpack's test clients are hidden, and java
function Get-StartLines([object[]]$Programs) {
    $lines = @{}   # one that isn't in here has ended since
    if ($Programs) { Get-CimInstance Win32_Process -Filter (($Programs | ForEach-Object { "ProcessId=$($_.Id)" }) -join ' or ') | ForEach-Object { $lines[[int]$_.ProcessId] = "$($_.CommandLine)" } }
    $lines
}
# Which programs fill a whole screen, one name each: a film moves no mouse. A maximized window doesn't count, nor does the desktop, the lock
# screen, a screen saver, our own game, or what lies over everything and lets the mouse through, such as a graphics driver's overlay.
# Nor does dwm: Windows puts a window of its own over one that hasn't answered for 5 seconds, and runs 220 and 221 let the game hang for 10.
# $File: for the rehearsals. "$File.film" beside it stands for a film.
function Get-FullScreen([string]$File = '') {
    if ($File) { if (Test-Path -LiteralPath "$File.film") { 'a film' }; return }
    if (-not ('ShipCoop.Screens' -as [type])) {
        Add-Type -Namespace ShipCoop -Name Screens -MemberDefinition @'
delegate bool Each(IntPtr window, IntPtr nothing);
[StructLayout(LayoutKind.Sequential)] struct Box { public int Left, Top, Right, Bottom; }
[StructLayout(LayoutKind.Sequential)] struct Screen { public int Size; public Box All, Work; public int Flags; }
[DllImport("user32.dll")] static extern bool EnumWindows(Each each, IntPtr nothing);
[DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
[DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
[DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Box box);
[DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window, int nearest);
[DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor, ref Screen screen);
[DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window, int which);
[DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr window, out int program);
[DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int which, out int value, int size);
// The programs whose windows fill the screen that they are on.
public static int[] Filled() {
    var found = new System.Collections.Generic.List<int>();
    EnumWindows(delegate (IntPtr w, IntPtr nothing) {
        Box b; var s = new Screen { Size = 40 }; int hidden, program;
        if (!IsWindowVisible(w) || IsIconic(w) || !GetWindowRect(w, out b) || !GetMonitorInfo(MonitorFromWindow(w, 2), ref s)) return true;
        if (b.Left > s.All.Left + 2 || b.Top > s.All.Top + 2 || b.Right < s.All.Right - 2 || b.Bottom < s.All.Bottom - 2) return true;
        if (DwmGetWindowAttribute(w, 14, out hidden, 4) == 0 && hidden != 0) return true;   // Windows keeps some of its own that way
        if ((GetWindowLong(w, -20) & 0x080000A0) != 0) return true;                         // lets the mouse through, a tool's window, or never in front
        if ((GetWindowLong(w, -16) & 0x01C00000) == 0x01C00000) return true;                // maximized, with a title: the taskbar hides itself
        GetWindowThreadProcessId(w, out program); found.Add(program); return true;
    }, IntPtr.Zero);
    return found.ToArray();
}
'@
    }
    [ShipCoop.Screens]::Filled() | ForEach-Object { (Get-Process -Id $_ -ErrorAction SilentlyContinue).Name } |
        Where-Object { $_ -and $_ -notin 'explorer', 'LockApp', 'wallpaper32', 'wallpaper64', 'Shipbreaker', 'dwm' -and $_ -notlike '*.scr' } | Select-Object -Unique
}

# When somebody last used the mouse or the keyboard, or had a program in full screen. A gamepad doesn't count for Windows. $File: for the
# rehearsals, one whose time stands for that. When Windows doesn't say, it is now.
$LastFullScreen = @{ Names = ''; At = [datetime]::MinValue }
function Get-LastUse([string]$File = '') {
    $names = @(Get-FullScreen $File)
    if ($names) { $LastFullScreen.Names = $names -join ' and '; $LastFullScreen.At = Get-Date }
    $used = Get-LastInput $File
    if ($LastFullScreen.At -gt $used) { $LastFullScreen.At } else { $used }
}
# What to say with it: nothing for the mouse and the keyboard.
function Get-FilmWords([string]$File = '') { if ((Get-LastUse $File) -eq $LastFullScreen.At) { " ($($LastFullScreen.Names) in full screen)" } }
function Get-LastInput([string]$File = '') {
    if ($File) { return (Get-Item -LiteralPath $File).LastWriteTime }
    if (-not ('ShipCoop.LastUse' -as [type])) {
        Add-Type -Namespace ShipCoop -Name LastUse -MemberDefinition @'
[StructLayout(LayoutKind.Sequential)] struct Info { public uint Size, Time; }
[DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Info info);
public static double Seconds() { var i = new Info { Size = 8 }; return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.Time) / 1000.0 : 0; }
'@
    }
    (Get-Date).AddSeconds(-[ShipCoop.LastUse]::Seconds())
}

# A test client of the modpack needs the graphics card as our game does, and is over by itself. One that is just starting is small.
function Get-HiddenClients([string[]]$HeavyNames) {
    $java = @(Get-Process $HeavyNames -ErrorAction SilentlyContinue | Where-Object Name -ne 'javaw'); $lines = Get-StartLines $java
    $java | Where-Object { $lines[$_.Id] -match $ClientLine -and $lines[$_.Id] -notmatch $OwnersLine } | ForEach-Object { "$($_.Name) (process $($_.Id)): a hidden Minecraft client" }
}
function Get-OtherGames([string[]]$HeavyNames, [double]$HeavyGB, [string]$SteamApps = $SteamGames, [switch]$Beside) {
    $java = @(Get-Process $HeavyNames -ErrorAction SilentlyContinue)
    $big = @($java | Where-Object { $_.PrivateMemorySize64 -gt $HeavyGB * 1GB })
    if ($java -and $Beside) {
        $lines = Get-StartLines $java   # a client counts from its start, when it is still small
        $big = @($java | Where-Object { $lines[$_.Id] -match $ClientLine }) + @($big | Where-Object { $lines.ContainsKey($_.Id) -and $lines[$_.Id] -eq '' })
    }
    $big |
        ForEach-Object { "$($_.Name) (process $($_.Id)) uses $([Math]::Round($_.PrivateMemorySize64 / 1GB, 1)) GB: a Minecraft client or server" }
    Get-Games $SteamApps
}

# Everything that is in the way of the game, one line each. Nothing: go ahead. -Beside: in our place beside others. -Patience: the
# seconds for a slot list that can't be read. -MaxBusy: without a list, the share of the whole processor that all programs together may
# use, as only a list knows which of them would spoil a run.
function Get-PcTrouble([string]$GameProcess, [string]$SlotTool, [string[]]$HeavyNames, [double]$HeavyGB, [double]$NeedGB, [double]$MaxCores, [string]$SteamApps = $SteamGames, [switch]$InGap, [switch]$Beside, [double]$NeedMinutes = 0, [double]$Patience = 5, [double]$MaxBusy = 0.25) {
    if (Get-Process $GameProcess -ErrorAction SilentlyContinue) { 'Shipbreaker is running' }
    Get-OtherGames $HeavyNames $HeavyGB $SteamApps -Beside:$Beside
    if (-not $SlotTool) {
        $cores = Get-Cores '*'; $all = [Environment]::ProcessorCount
        if ($cores -gt $MaxBusy * $all) { "the processor is busy: all programs together use $([Math]::Round($cores, 1)) of its $all cores" }
    }
    else {
        $cores = if ($Beside) { 0 } else { Get-Cores $HeavyNames }
        if ($cores -gt $MaxCores) { "$($HeavyNames -join ' and ') programs use $([Math]::Round($cores, 1)) processor cores: a build or a server" }
    }
    $memory = Get-CimInstance Win32_OperatingSystem; $free = $memory.FreePhysicalMemory / 1MB; $open = $memory.FreeVirtualMemory / 1MB
    if ($free -lt $NeedGB) { "$([Math]::Round($free, 1)) GB of memory is free, the game needs $NeedGB" }
    # The game reserves up to 6.4 GB and uses 2.4. Servers do the same, and when Windows has nothing left to give, any program can end.
    if ($Beside -and $NeedGB -and $open -lt $ReservesGB) { "Windows can give out $([Math]::Round($open, 1)) GB more, and beside others the game needs $ReservesGB of that" }
    # Last, as close to the start as can be.
    if (-not $SlotTool) { if ($InGap) { 'nobody keeps this PC free for us, as it has no list of who uses it (git config mtb.slotList)' } }
    elseif (-not (Test-Path -LiteralPath $SlotTool)) { "can't tell: the modpack's slot list isn't at $SlotTool. If it has moved: git config mtb.slotList" }
    elseif ($Beside) { Get-BesideTrouble (Get-Slots $SlotTool -Seconds $Patience) -NeedMinutes $NeedMinutes }
    else { Get-SlotTrouble (Get-Slots $SlotTool -Seconds $Patience) -InGap:$InGap -NeedMinutes $NeedMinutes }
}
