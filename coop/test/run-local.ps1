# Starts the real game as one player and FakePeer as the others, on this PC only (127.0.0.1).
# The game loads a ship, waits to see the other players, takes pictures and closes itself.
# -Role steam only tests the Steam connection code inside one game: no lobby, no invites, no ship.
# -Role values starts with every number of F8's Values tab at its highest, read from a file as at a player's start, and stays at the main menu.
# -Role looks photographs the game's models for the players. -Role bodies: the ones that bend, with pictures, numbers and frame times (test\game\BodyTest.cs). -Role limp: bodies that go limp (test\game\LimpTest.cs). -Role wounds: holes, cuts and the gore setting (test\game\WoundTest.cs). -Role suffering: what shows on somebody who burns, freezes or chokes (test\game\SufferingTest.cs). -Role smoke: only its part about the smoke of a burnt body.
# -Role close is no test inside the game: it opens the game as a player does, waits for the main menu, stays there for -Seconds and closes its window. What the
# game's process then ends with is what test\game-run.ps1 writes down.
param([ValidateSet('host', 'join', 'steam', 'looks', 'bodies', 'limp', 'wounds', 'suffering', 'smoke', 'values', 'solo', 'close')][string]$Role = 'host', [int]$Level = 3, [int]$Seconds = 20, [int]$Port = 27199,
      [string]$Ships = '', [int]$Checks = 0, [int]$Shuffle = 1, [double]$Minutes = 8,
      [ValidateRange(1, 3)][int]$Players = 1, [int]$Leave = 0, [switch]$BreakSuits, [switch]$BreakBodies, [switch]$LevelMe, [switch]$Late, [switch]$Rejoin, [switch]$Cuts, [string]$Share = '0', [switch]$AllAtOnce, [switch]$Cutter, [switch]$Clash, [switch]$Drift, [double]$Lag = 0, [double]$Line = 0,   # -Line: seconds that everything takes each way, as over the internet
       [switch]$Career, [switch]$Resume,   # -Career: a career shift, with saves of its own. -Resume: go on from the ship saved by the last one
       [switch]$Crew,   # -Crew: with -Career, ready-up before the second shift, with pictures (test\game\CrewTest.cs)
       [switch]$Slow,   # -Slow: with -Career, a guest who is still on the end screen when the host starts the next shift (test\game\SlowTest.cs)
       [switch]$Board,   # -Board: with -Career, as host: from the bed to the job board with the key of the green line, and there the countdown with the same key (test\game\BoardTest.cs)
       [switch]$Leaving,   # -Leaving: with -Career and -Role host or join, the questions before the host ends the shift or leaves, and the grey way home of a guest (test\game\LeavingTest.cs)
       [switch]$Evening,   # -Evening: with -Career and -Role solo or join, the story's scenes in the evening, ended with the key (test\game\EveningTest.cs)
       [switch]$Away,   # -Away: this player is in the menu, in the shop or in another window as the shift ends and the next one starts (with -Career), or as the host changes the ship (with -Role join -Checks 5) (test\game\AwayTest.cs)
       [switch]$ChooseOld,   # -ChooseOld: with -Career, B-024's protections off: joining, claim a ship as a guest (test\game\ChoosingTest.cs); hosting with -Crew, stop a countdown (test\game\CrewTest.cs)
       [switch]$Training,   # -Training: with -Career, as host: a career still in its training (test\game\TrainingTest.cs)
       [ValidateSet('', 'quit', 'crash', 'crashend', 'after', 'alone', 'disconnect', 'disconnectend', 'own', 'ownblocked', 'hostpay', 'goals', 'fromhab')][string]$Kept = '',   # -Kept: with -Career -Role join, a shift that isn't finished, and with goals one that is finished twice (test\game\KeepTest.cs). quit and goals also need -Rejoin, after -Resume, alone -HostLeaves. own and ownblocked: this player has a ship of their own (test\game\OwnShipTest.cs), with -Resume -HostLeaves. fromhab: they join from the Hab of their own career (test\game\FromHabTest.cs), with -Resume
       [ValidateSet('', 'guest', 'gap', 'told', 'known', 'skip', 'strike', 'shared', 'strikeguest', 'strikelate', 'crewskip')][string]$Story = '',   # -Story: with -Career, what becomes of this player's own story (test\game\StoryTest.cs). guest: with -Role join -Crew, in the host's ship. gap: with -Role solo, a career that has passed ranks there. told: hosting, a step ends. known: with -Role join -Crew, and is skipped or played later. skip: with -Role solo, more of them. crewskip: hosting, with somebody in the crew. strike: with -Role host -Crew, Industrial Action from the job board to the evening after it. shared: with -Role join -Crew, the host's scenes play here. strikeguest: with -Role join -Crew, Industrial Action as strike recorded it. strikelate: the same, from its middle on, and then the host goes
       [switch]$NewRules,   # -NewRules: with -Late, the rules change before hosting. With -Role join -Rejoin, the stand-in host has changed two of them when the player comes back
       [switch]$Fails,   # -Fails: something of the mod breaks (test\game\FailTest.cs). Hosting, every feature here in turn, and then a second ship. Joining, the stand-in host's sharing after 20 s, or with -Career -Kept hostpay its pay, in the middle of the salvage
       [switch]$GoesOn,   # -GoesOn: with -Role join -Share G -Rough Far -Rejoin, the stand-in host goes on cutting while the player is gone, and right while they come back
       [ValidateRange(0, 2)][int]$Misses = 0,   # -Misses: joining, with -Share, the stand-in host leaves out a change to the ship. 1: it answers when asked for it. 2: only when the ship is loaded again (test\game\MissTest.cs)
       [switch]$Hazards,   # -Hazards: with -Career, also what hurts the player (test\game\HazardTest.cs)
       [switch]$Torn,   # -Torn: with -Career, only what a torn suit costs, and what the report says of two deaths (test\game\HazardTest.cs)
[switch]$UiShots, [switch]$Measure, [int]$MeasureLevel = -1, [switch]$TwoShips,   # -Measure: sizes of all Free Play ships, frame times on the biggest (test\game\ShipSize.cs)
   # -UiShots: with -Career, the menu and chat, with screenshots (test\game\UiTest.cs). Without it, only the F8 menu, on a Free Play ship
       [string]$Rough = '',   # -Rough: the game's own imitation of a bad connection, see src\Core\Rough.cs
       [switch]$Prepare,   # -Prepare: with the fix for the freeze at the first cut
       [switch]$LeaveLoad,   # -LeaveLoad: joining, disconnect while the host's ship is loading
       [switch]$ToMenu,   # -ToMenu: joining, go to the main menu from the host's ship, and with -Rejoin not back again (test\game\MenuTest.cs)
       [int]$StayOut = 0,   # -StayOut: joining, stay in the menu for this many seconds while the host's ship goes on changing
       [switch]$SkipIntro,   # -SkipIntro: without the game's videos, which saves half a minute. -Career always does that
       [switch]$Hurts,   # -Hurts: the others can be hurt, die, come back and hurt the player when told to, in the chat or by orders 15 to 18 and 24 (test\Dummy.cs)
       [switch]$ByHand,   # -ByHand: the version to test as test\game-run.ps1 -Play starts it, with copies of the player's saves (test\game\HandTest.cs)
       [switch]$SameName,   # -SameName: all the others have the same name. With -Career -Players 2, whether both are paid
       [switch]$Record,   # -Record: write down where everything moving is, here and on the other side. Compare with tools\compare-recordings.ps1
       [string]$Values = '',   # -Values: a file with values that aren't as usual, for this run only: one that F8 has saved, or what its "Copy" gives. The stand-in has them too when it hosts
       [int]$Ship = 0,   # -Ship: hosting, the seed of the ship. Without it every run has another one, and two runs can't be compared
       [ValidateSet('', 'ShipCoop', 'BepInEx')][string]$Without = '',   # -Without: with -Role close, without our mod, or without BepInEx and so without any mod
       [switch]$Warned,   # -Warned: with -Role close, when test\game-run.ps1 says in the game's folder that a test's build is still there (src\Core\Leftover.cs)
       [switch]$FromZip,   # -FromZip: with -Role close, the mod out of this build's zip for friends, unpacked and copied as they do it (tools\release.ps1)
       [ValidateSet('', 'first', 'save', 'menu', 'play', 'there')][string]$Builder = '',   # -Builder: the ship builder, another mod, is in the game too (test\game-run.ps1 -OtherMod). first: with -Role close, its first start, which ends by itself. save: hosting, it saves the ship. menu: with -Role values. play: hosting, a ship that it has saved (test\game\BuilderTest.cs)
       [switch]$Refuse, [string]$Name = 'Test', [int]$Seed = 1, [int]$HostLeaves = 0, [switch]$HostEnds,   # how many others; the last one leaves after this many seconds. -HostLeaves counts from when the player has loaded the ship with -HostEnds or -Kept. Without them the test has the host leave while it loads, and this is only the latest, from sharing it
      [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Hardspace Shipbreaker',
      [string]$PlayerFolder = "$HOME\AppData\LocalLow\Blackbird Interactive\Hardspace_ Shipbreaker",   # where the game keeps the player's saves and its log
      [string]$StopFile = '',   # test\game-run.ps1 makes this file when the game has to close at once
      [switch]$Hidden,   # -Hidden: on a desktop that nobody sees, with the mouse left alone (test\hidden.ps1). Through test\game-run.ps1 -Hidden, which also watches it
      [string]$GameProcess = 'Shipbreaker', [string]$Launcher = '')   # for tools\test-tools.ps1, which starts a stand-in instead of the game
$ErrorActionPreference = 'Stop'
if ($Warned -and $Role -ne 'close') { throw '-Warned is for -Role close: there is no plan when the mod warns' }
if ($FromZip -and ($Role -ne 'close' -or $Warned -or $Without)) { throw '-FromZip is for -Role close alone: friends get no tests' }
if ($Builder -and $Role -notin @{ first = @('close'); save = @('host'); play = @('host'); menu = @('values'); there = @('host', 'join') }[$Builder]) { throw "-Builder $Builder is not for -Role $Role" }
if ($Without -and $Role -ne 'close') { throw '-Without is for -Role close: every other test is done by our mod' }
if ($Hidden -and $Role -eq 'close') { throw '-Hidden is not for -Role close: only a test keeps the game from holding the mouse' }
if (Get-Process $GameProcess -ErrorAction SilentlyContinue) { throw 'The game is already running.' }
$ownTemp = & "$PSScriptRoot\..\..\tools\own-temp.ps1"
try {
if ($Hidden) { . "$PSScriptRoot\hidden.ps1"; if (-not (Test-OwnRegistry)) { throw $notOwnRegistry } }
. "$PSScriptRoot\aside.ps1"
Restore-Aside $Game   # left by one that was killed
if (-not $Launcher) { $Launcher = (Get-ItemProperty 'HKCU:\Software\Valve\Steam').SteamExe }
if ($Training -and -not ($Career -and $Role -eq 'host')) { throw '-Training needs -Role host -Career.' }
if ($Board -and -not ($Career -and $Role -eq 'host')) { throw '-Board needs -Role host -Career.' }
if ($Torn -and -not $Career) { throw '-Torn needs -Career.' }
if ($Leaving -and -not ($Career -and $Role -in 'host', 'join')) { throw '-Leaving needs -Career, and -Role host or join.' }
if ($Evening -and -not ($Career -and $Role -in 'solo', 'join')) { throw '-Evening needs -Career, and -Role solo or join.' }
if ($Away -and -not ($Career -or ($Role -eq 'join' -and $Checks))) { throw '-Away needs -Career, or -Role join -Checks 5.' }
if ($HostEnds -and -not ($HostLeaves -gt 0 -and $Role -eq 'join')) { throw '-HostEnds needs -Role join -HostLeaves <seconds>.' }   # the host says why instead of just leaving
if ($NewRules -and -not (($Late -and $Role -eq 'host') -or ($Rejoin -and $Role -eq 'join'))) { throw '-NewRules needs -Role host -Late, or -Role join -Rejoin.' }
if ($ToMenu -and $Role -ne 'join') { throw '-ToMenu needs -Role join.' }
if ($GoesOn -and -not ($Rejoin -and $Role -eq 'join')) { throw '-GoesOn needs -Role join -Rejoin.' }
if ($Fails -and ($Role -notin 'host', 'join' -or $Career -ne ($Kept -eq 'hostpay'))) { throw '-Fails needs -Role host, -Role join, or -Role join -Career -Kept hostpay.' }
if ($Misses -and ($Role -ne 'join' -or $Share -eq '0')) { throw '-Misses needs -Role join -Share <letters>.' }
if ($Kept -eq 'hostpay' -and -not ($Fails -and $Role -eq 'join')) { throw '-Kept hostpay needs -Role join -Career -Fails.' }
if ($Story -and -not ($Career -and $(if ($Story -in 'gap', 'skip') { $Role -eq 'solo' } elseif ($Story -in 'told', 'crewskip') { $Role -eq 'host' } else { $Role -eq $(if ($Story -eq 'strike') { 'host' } else { 'join' }) -and $Crew }))) { throw '-Story guest, known, shared, strikeguest and strikelate need -Role join -Career -Crew, gap and skip need -Role solo -Career, told and crewskip need -Role host -Career, strike needs -Role host -Career -Crew.' }   # without -Crew the stand-in never gets ready, and a ship claimed on the job board waits for that
if ($Kept -eq 'goals' -and -not ($Rejoin -and $Career -and $Role -eq 'join')) { throw '-Kept goals needs -Role join -Career -Rejoin.' }
if ($Kept -eq 'fromhab' -and -not ($Resume -and $Career -and $Role -eq 'join')) { throw '-Kept fromhab needs -Role join -Career -Resume.' }
if ($Kept -in 'alone', 'own', 'ownblocked' -and -not $HostLeaves) { throw "-Kept $Kept needs -HostLeaves <seconds>." }
if ($Values) {
    if ($Role -in 'close', 'values') { throw "-Values is not for -Role $Role." }
    $Values = (Resolve-Path -LiteralPath $Values).Path; $set = @([IO.File]::ReadAllLines($Values) | Where-Object { $_.Trim() })
    if (-not $set -or $set[0] -notmatch '^ShipCoop values' -or $set -match '\|') { throw "There are no values in $Values" }
}
$folder = Join-Path $Game 'BepInEx\ShipCoop'
New-Item -ItemType Directory -Force $folder | Out-Null
if (($Career -and -not $Resume) -or $ByHand) { Get-ChildItem $folder -Directory -Filter career | Remove-Item -Recurse -Confirm:$false }
if ($ByHand) { New-Item -ItemType Directory "$folder\career" | Out-Null; Get-ChildItem -LiteralPath "$PlayerFolder\Saves" | Where-Object Name -ne 'steam_autocloud.vdf' | Copy-Item -Destination "$folder\career" -Recurse }
# Without steam_autocloud.vdf: that one is Steam's own, and changes by itself.
$realSaves = { Get-ChildItem "$PlayerFolder\Saves" -Recurse -File | Where-Object Name -ne 'steam_autocloud.vdf' | ForEach-Object { $_.Name + (Get-FileHash $_.FullName).Hash } }
$savesBefore = (& $realSaves) -join '|'
Get-ChildItem $folder -File | Where-Object Name -match '^(beam-\w+-\d\.png|shot-\w+\.png|(model|clip|level)-\d+\.png|suits-\w+\.png|(bodies|away|board|evening|coop|menus|leaving|dying|skip|builder)-[\w-]+\.png|models\.txt|autotest.*\.txt)$' | Remove-Item -Confirm:$false
Copy-Item "$PSScriptRoot\..\ShipCoop.dll" (Join-Path $Game 'BepInEx\plugins\ShipCoop.dll') -Force
$plan = Join-Path $folder 'autotest.txt'
$tests = Join-Path $folder 'ShipCoop.Tests.dll'

# In a separate process, as one process can only inspect the file once.
$getId = { param($file) powershell -NoProfile -Command "[Reflection.Assembly]::ReflectionOnlyLoad([IO.File]::ReadAllBytes('$file')).ManifestModule.ModuleVersionId.ToString('N')" }
$gameId = & $getId "$Game\Shipbreaker_Data\Managed\BBI.Unity.Game.dll"
$build = & $getId (Resolve-Path "$PSScriptRoot\..\ShipCoop.dll").Path
$version = [regex]::Match([IO.File]::ReadAllText("$PSScriptRoot\..\src\Plugin.cs"), 'Version = "([^"]+)"').Groups[1].Value
$code = 'LOCALTEST'
if ($FromZip) {
    $zip = "$PSScriptRoot\..\dist\MandatoryTeamBuilding-$version-$($build.Substring(0, 8))-for-friends.zip"
    if (-not (Test-Path -LiteralPath $zip)) { throw "There is no $zip. tools\release.ps1 makes it" }
    Remove-Item -LiteralPath "$Game\BepInEx\plugins\ShipCoop.dll" -Confirm:$false   # or a zip without the mod would pass, with the one that is there
    $unpacked = "$env:TEMP\zip-$PID"
    try {
        Expand-Archive -LiteralPath $zip -DestinationPath $unpacked
        $inside = @(Get-ChildItem -LiteralPath "$unpacked\BepInEx" -Recurse -File | ForEach-Object { $_.FullName.Substring((Resolve-Path -LiteralPath $unpacked).Path.Length + 1) })
        # Only the DLL is put back after a run. Anything else would stay in the player's game.
        if ("$inside" -eq 'BepInEx\plugins\ShipCoop.dll') { Copy-Item -LiteralPath "$unpacked\BepInEx" $Game -Recurse -Force } else { "NOT COPIED, as the zip has more or less than the mod: $inside" }
    }
    finally { Remove-Item -LiteralPath $unpacked -Recurse -Force -Confirm:$false -ErrorAction SilentlyContinue }
}
$steps = @("role=$(if ($Role -eq 'solo') { 'host' } else { $Role })", "solo=$([int]($Role -eq 'solo'))", "byhand=$([int][bool]$ByHand)", "with=$(if ($Hurts) { 'crew' } else { 'alone' })", "port=$Port", "code=$code", "level=$Level", "seconds=$Seconds", "players=$Players", "leave=$Leave", "breaksuits=$([int][bool]$BreakSuits)", "breakbodies=$([int][bool]$BreakBodies)", "levelme=$([int][bool]$LevelMe)", "hostleaves=$HostLeaves", "hostends=$([int][bool]$HostEnds)", "late=$([int][bool]$Late)", "rejoin=$([int][bool]$Rejoin)", "tomenu=$([int][bool]$ToMenu)", "newrules=$([int][bool]$NewRules)", "goeson=$([int][bool]$GoesOn)", "fails=$([int][bool]$Fails)", "misses=$Misses", "cuts=$([int][bool]$Cuts)", "share=$Share", "prepare=$([int][bool]$Prepare)", "seed=$Seed", "ship=$Ship", "career=$([int][bool]$Career)", "resume=$([int][bool]$Resume)", "hazards=$([int][bool]$Hazards)", "torn=$([int][bool]$Torn)", "slow=$([int][bool]$Slow)", "away=$([int][bool]$Away)", "board=$([int][bool]$Board)", "leaving=$([int][bool]$Leaving)", "evening=$([int][bool]$Evening)", "training=$([int][bool]$Training)", "chooseold=$([int][bool]$ChooseOld)", "crew=$([int][bool]$Crew)", "ui=$([int][bool]$UiShots)", "leaveload=$([int][bool]$LeaveLoad)", "stayout=$StayOut", "record=$([int][bool]$Record)", "twoships=$([int][bool]$TwoShips)", "measure=$(if ($Measure) { if ($MeasureLevel -ge 0) { $MeasureLevel + 2 } else { 1 } } else { 0 })") + $(if ($Kept) { "kept=$Kept" }) + $(if ($Rough) { "rough=$Rough" }) + $(if ($Ships) { "ships=$Ships" }) + $(if ($Checks) { "checks=$Checks" })

if ($Hidden) { $steps += 'hidden=1' }
if ($Builder) { $steps += "builder=$Builder" }
if ($Story) { $steps += "story=$Story", "limit=$([int]($Minutes * 60 - 30))" }
if ($Values) { $steps += "values=$($set -join '|')" }   # a plan has one line for each thing
$env:SHIPCOOP_VALUES = $Values

$other = if ($Role -eq 'host') { 'join' } else { 'host' }
$recordings = "$PSScriptRoot\obj\ships"
New-Item -ItemType Directory -Force $recordings | Out-Null
if ($Role -eq 'host') { Get-ChildItem $recordings -File | Remove-Item -Confirm:$false }
$env:SHIPCOOP_ENDS = if ($HostEnds) { '1' } else { '' }
$env:SHIPCOOP_STAY = if ($Rejoin -or $ToMenu -or $Kept -eq 'fromhab') { '1' } else { '' }
$env:SHIPCOOP_FROMSHIP = if ($Kept) { '1' } else { '' }
$env:SHIPCOOP_FROMHAB = if ($Kept -eq 'fromhab') { '1' } else { '' }
$env:SHIPCOOP_NEWRULES = if ($NewRules) { '1' } else { '' }
$env:SHIPCOOP_GOESON = if ($GoesOn) { '1' } else { '' }
$env:SHIPCOOP_FAILS = if (-not $Fails) { '' } elseif ($Kept -eq 'hostpay') { 'Pay' } else { 'Sharing' }
$env:SHIPCOOP_MISSES = if ($Misses) { "$Misses" } else { '' }
$env:SHIPCOOP_CUTTER = if ($Cutter) { '1' } else { '' }
$env:SHIPCOOP_CLASH = if ($Clash) { '1' } else { '' }
$env:SHIPCOOP_DRIFT = if ($Drift) { '1' } else { '' }
$env:SHIPCOOP_GENTLE = if ($Story -eq 'strike') { '1' } else { '' }   # its goals are the test's own
$env:SHIPCOOP_ATONCE = if ($AllAtOnce) { '1' } else { '' }
$env:SHIPCOOP_SHIP = Join-Path $folder 'ship-host.txt'
$env:SHIPCOOP_LAG = $Lag.ToString([Globalization.CultureInfo]::InvariantCulture)
$env:SHIPCOOP_LINE = $Line.ToString([Globalization.CultureInfo]::InvariantCulture)
$env:SHIPCOOP_CREW = if ($Crew -or ($ByHand -and $Hurts)) { '1' } else { '' }
$env:SHIPCOOP_HURTS = if ($Hurts) { '1' } else { '' }
$env:SHIPCOOP_SLOW = if ($Slow) { '1' } else { '' }
$env:SHIPCOOP_AWAY = if ($Away) { '1' } else { '' }
$env:SHIPCOOP_REFUSE = if ($Refuse) { '1' } else { '' }
$env:SHIPCOOP_BUSY = if ($StayOut) { '1' } else { '' }
# "{me}" becomes its player number.
$env:SHIPCOOP_RECORD = if ($Record) { Join-Path $PSScriptRoot "obj\recordings\$(Get-Date -Format 'yyyyMMdd-HHmmss')-player{me}-stand-in.csv" } else { '' }
$peers = @()
if ($Role -in 'host', 'join') {
    foreach ($n in 1..$Players) {
        $first = $n -eq 1
        $list = @($(if ($first) { $other } else { 'join' }), $Port, $code, $gameId, $version, $build, $(if ($SameName) { "$Name-1" } else { "$Name-$n" }), $(if ($first) { 'ships' } else { '-' }),
                  $(if ($first -and $other -eq 'host') { $Shuffle } elseif ($n -eq $Players -and $n -gt 1) { $Leave } else { 0 })) + $(if ($first -and $other -eq 'host' -and $HostLeaves) { $HostLeaves })
        $peers += Start-Process "$PSScriptRoot\obj\FakePeer.exe" -ArgumentList $list -WorkingDirectory "$PSScriptRoot\obj" -RedirectStandardOutput "$PSScriptRoot\obj\peer-$n.txt" -WindowStyle Hidden -PassThru
    }
}
# A career run begins without saves, like a first start. After its videos the game then asks about collecting data, and waits for an
# answer that nobody gives. Without the videos that page doesn't come, and the player's own answer stays as it is. The mod reads this
# setting once, right before it deletes the plan, so the file goes back as soon as the plan is gone.
$skips = $Career -or $SkipIntro
$settings = Join-Path $Game 'BepInEx\config\local.shipcoop.cfg'
$keptSettings = $null
# What the player has set in the mod: a test reads neither and changes neither.
$ownSettings = { foreach ($file in $settings, "$folder\values.txt") { if (Test-Path -LiteralPath $file) { (Get-FileHash -LiteralPath $file).Hash } else { 'none' } } }
$settingsBefore = (& $ownSettings) -join '|'
if ($skips -and (Test-Path -LiteralPath $settings)) { $keptSettings = [IO.File]::ReadAllBytes($settings) }
# The game's own log, which it also writes without BepInEx, has this line when the main menu is there.
$atMenu = { [bool](Get-Item "$Game\Logs\*\*.log" -ErrorAction SilentlyContinue | Where-Object CreationTime -ge $began | Select-String -SimpleMatch '[FrontEndAutoNavigator] Creating' -Quiet) }
# The mod's warning, among the windows of the game.
if ($Warned) {
    $title = [regex]::Match([IO.File]::ReadAllText("$PSScriptRoot\..\src\Core\Leftover.cs"), 'Title = "([^"]+)"').Groups[1].Value
    Add-Type -Namespace Win -Name Box -MemberDefinition '[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string kind, string title); [DllImport("user32.dll")] public static extern int GetWindowThreadProcessId(IntPtr window, out int process); [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, uint what, IntPtr a, IntPtr b);'
}
$theBox = {
    $games = @(Get-Process $GameProcess -ErrorAction SilentlyContinue | ForEach-Object { $_.Id }); $of = 0; $box = [IntPtr]::Zero
    while (($box = [Win.Box]::FindWindowEx([IntPtr]::Zero, $box, [NullString]::Value, $title)) -ne [IntPtr]::Zero) { [void][Win.Box]::GetWindowThreadProcessId($box, [ref]$of); if ($games -contains $of) { return $box } }
}
$giveBack = { if ($keptSettings) { [IO.File]::WriteAllBytes($settings, $keptSettings) } elseif ($skips) { Remove-Item -LiteralPath $settings -ErrorAction SilentlyContinue } }
try {
    if ($skips) {
        $text = if ($keptSettings) { [IO.File]::ReadAllText($settings) } else { '' }
        $skip = [regex]'(?m)^SkipIntro = \w+'
        New-Item -ItemType Directory -Force (Split-Path $settings) | Out-Null
        [IO.File]::WriteAllText($settings, $(if ($skip.IsMatch($text)) { $skip.Replace($text, 'SkipIntro = true') } else { "$text`r`n[Game]`r`nSkipIntro = true`r`n" }))
    }
    if ($Without) { Set-Aside $Game $Without }
    if (-not $Builder -and (Test-Path -LiteralPath (Join-Path $Game $canBeOff.ShipBuilder))) { Set-Aside $Game ShipBuilder }
    # The tests are in a DLL of their own, which players don't have and the mod only loads when there is a plan (src\TestRun.cs). So it has to be
    # there before the plan is. -Role close has no plan, and is the one run with exactly what a player gets.
    # Both come last, and in here: a plan that is left behind makes a test of the player's next start, so nothing may break off in between.
    # Somebody can have opened the game themselves since the look at the start. Then nothing of ours may start, and no plan may be there for theirs to take.
    $tellOurs = { param([int]$process) if ($StopFile) { [IO.File]::WriteAllText("$StopFile-ours", "$process;") } }   # for the watch in game-run.ps1: only this one is ever closed
    if ($Hidden -and (Get-Process $GameProcess -ErrorAction SilentlyContinue)) { & $tellOurs -1; throw "Somebody has opened $GameProcess meanwhile, so ours doesn't start" }
    if ($Role -ne 'close') { Copy-Item "$PSScriptRoot\..\ShipCoop.Tests.dll" $tests -Force; [IO.File]::WriteAllLines($plan, $steps) }
    $began = Get-Date
    # Hidden, ours is the one that this starts. Otherwise Steam starts it, and there was none before. When Steam isn't open yet, this opens it, and it
    # and every game from it keep the temp folder that it is given then. So that isn't ours, which is gone after the run.
    if ($Hidden) { $id = [HiddenDesk]::Start("$Game\$GameProcess.exe", '1161580'); & $tellOurs $id } else { & "$PSScriptRoot\..\..\tools\own-temp.ps1" -Outside { & $Launcher -applaunch 1161580 } }
    $ourGames = { Get-Process $GameProcess -ErrorAction SilentlyContinue | Where-Object { -not $Hidden -or $_.Id -eq $id } }
    $end = $began.AddMinutes($Minutes)
    $started = $false; $gaveBack = $false; $menu = $null; $asked = $false; $said = $false; $byItself = $false
    while ((Get-Date) -lt $end -and -not ($StopFile -and (Test-Path -LiteralPath $StopFile))) {
        Start-Sleep -Seconds 2
        $running = [bool](& $ourGames)
        if ($running) { $started = $true }
        if ($started -and -not $gaveBack -and -not (Test-Path $plan)) { & $giveBack; $gaveBack = $true }
        if ($started -and -not $running) { $byItself = -not $asked; break }
        if ($Role -ne 'close' -or $asked) { continue }
        if ($Warned -and ($box = & $theBox)) { Start-Sleep -Seconds 3; $said = $asked = [Win.Box]::PostMessage($box, 0x10, [IntPtr]::Zero, [IntPtr]::Zero); continue }   # WM_CLOSE, which is its OK. The 3 seconds: until the game's log is written
        if (-not $menu) { if (& $atMenu) { $menu = Get-Date } }
        elseif (((Get-Date) - $menu).TotalSeconds -ge $Seconds) { $asked = [bool](Get-Process $GameProcess -ErrorAction SilentlyContinue | Where-Object { $_.CloseMainWindow() }) }
    }
    # This script started the game, so it closes it. Steam can be slow: a game that only opens now would stay open for good.
    if (-not $started) {
        'THE GAME DID NOT START in time'
        for ($i = 0; $i -lt 10 -and -not (& $ourGames); $i++) { Start-Sleep -Seconds 2 }
    }
    & $ourGames | ForEach-Object { $asked = $false; "THE GAME HUNG or took too long, closing it"; Stop-Process -Id $_.Id -Force -Confirm:$false; [void]$_.WaitForExit(20000) }
}
finally {
    # Neither is the player's. Also after an error or Ctrl+C, and first the plan: without it, the DLL does nothing. The game deletes the plan
    # when it starts, and has the DLL open until it closes, so after Ctrl+C that one can stay until the next run.
    Remove-Item $plan, $tests -ErrorAction SilentlyContinue
    & $giveBack
    Restore-Aside $Game
    $peers | Where-Object { -not $_.HasExited } | ForEach-Object { Stop-Process -Id $_.Id -Confirm:$false; [void]$_.WaitForExit(20000) }   # until then they hold what this script says
}
$result = Join-Path $folder 'autotest-result.txt'
"Result: $(if (Test-Path $result) { Get-Content $result } elseif ($asked -or ($Builder -eq 'first' -and $byItself)) { 'DONE' } else { 'none' }). Still running: $([bool](Get-Process $GameProcess -ErrorAction SilentlyContinue))"
if ($Role -ne 'close') { "The player's settings of the mod are as before: RESULT $(if (((& $ownSettings) -join '|') -eq $settingsBefore) { 'PASS' } else { 'FAIL' })" }
if ($Warned) { "The mod says that a test's build is still in the game, and closes it before its menu: RESULT $(if ($said -and -not (& $atMenu)) { 'PASS' } else { 'FAIL' })" }
if ($Builder -eq 'first') {
    $at = "$Game\BepInEx\ShipBuilder"; $done = @(Get-Content -LiteralPath "$at\result.txt" -ErrorAction SilentlyContinue) | Select-Object -Last 1
    $pictures = @(Get-ChildItem -LiteralPath "$at\pictures" -Recurse -File -ErrorAction SilentlyContinue).Count
    "The ship builder's first start: closed by itself $byItself, $pictures pictures, its last word is `"$done`": RESULT $(if ($byItself -and $pictures -and $done -match 'PLAN DONE') { 'PASS' } else { 'FAIL' })"
}
if ($FromZip) {
    $said = @(Get-Item "$Game\BepInEx\LogOutput.log" -ErrorAction SilentlyContinue | Where-Object LastWriteTime -ge $began | Get-Content)
    $patched = [regex]::Match(($said -join "`n"), 'Patched (\d+) of (\d+) places')
    $good = $menu -and ($said -match "Version $([regex]::Escape($version)), build $($build.Substring(0, 8))$") -and $patched.Success -and $patched.Groups[1].Value -eq $patched.Groups[2].Value -and -not (Test-Path -LiteralPath $tests)
    "The zip for friends, unpacked into the game: version $version, build $($build.Substring(0, 8)), at the main menu, $(if ($patched.Success) { $patched.Value } else { 'nothing patched' }): RESULT $(if ($good) { 'PASS' } else { 'FAIL' })"
}
"The player's own saves are unchanged: $(((& $realSaves) -join '|') -eq $savesBefore)"
foreach ($n in 1..$Players) { if ($peers) { "== test player $n"; Get-Content "$PSScriptRoot\obj\peer-$n.txt" } }
if ($Torn) {   # the moment of each death, as the one who died says it, against the clock of the other player
    $told = @(Select-String -Path "$PSScriptRoot\obj\peer-1.txt" -Pattern 'died, life (\d+) .* (-?\d+)[.,](\d+) s before this was heard' | ForEach-Object { $g = $_.Matches[0].Groups; [pscustomobject]@{ Life = $g[1].Value; Ago = [double]"$($g[2].Value).$($g[3].Value)" } } | Group-Object Life | ForEach-Object { $_.Group[0].Ago })   # the first news of each life
    "The other player heard of $($told.Count) deaths, $($told -join ' and ') s after they happened, by their own clock. RESULT $(if ($told.Count -ge 2 -and -not ($told | Where-Object { $_ -lt -0.2 -or $_ -gt 1 })) { 'PASS' } else { 'FAIL' })"
}
if ($Training) { "The other player was told why hosting ended. RESULT $(if (Select-String -Path "$PSScriptRoot\obj\peer-1.txt" -SimpleMatch 'ended: The host has started a training') { 'PASS' } else { 'FAIL' })" }
'== game'; Get-Item "$PlayerFolder\Player.log" -ErrorAction SilentlyContinue | Where-Object LastWriteTime -ge $began |   # not the one of an earlier start
    Select-String -Pattern 'Mandatory Team Building|ShipCoop|Exception' | ForEach-Object Line
}
finally { & "$PSScriptRoot\..\..\tools\own-temp.ps1" -Back $ownTemp }
