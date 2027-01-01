# Pieces of the test runs in the real game (docs\running-the-game.md). On a PC with a list of who uses it ("git config mtb.slotList" names it)
# they run inside a gap that is kept free for us there, or in a place beside others. On any other PC there is no gap: they start when no other
# game is open, the memory is enough and the processor is quiet, and end when somebody opens a game.
#
#   test\game-run.ps1 -KeepSaves <new folder>        first, once a night: a copy of the player's saves and settings, which every start
#                                                    and every run are compared with. In local\ of the main folder, not of a worktree
#   test\game-run.ps1 A                              one of the pieces
#   test\game-run.ps1 E,L                            several, one after the other. All of it has to fit in the gap
#   test\game-run.ps1 E,L,G -Continue                as much of it as fits, without the runs that this build has made already.
#                                                    The same again in the next gap goes on from there
#   test\game-run.ps1 A -Only 2,7                    only these runs of it
#   test\game-run.ps1 A -OnlyCheck                   would it start now? Starts nothing, also with -Play and -Place
#   test\game-run.ps1 A -List                        what it does, and how long it takes. Without a piece: all of them
#   test\game-run.ps1 A -Until '2026-12-23 08:00'    closed by then, however long the gap is
#   test\game-run.ps1 E,F -Only 12,24 -Place         without a gap: asks for a place beside the modpack's servers and builds, waits in
#                                                    its line for that, and gives it back afterwards. Never from inside another slot.
#                                                    It starts when nobody has used mouse or keyboard for 10 minutes, or watched
#                                                    something in full screen, and makes room
#   test\game-run.ps1 E -Only 12 -Values <file>     with values that aren't as usual, for these runs only: a set that F8 has saved, or what
#                                                    its "Copy" gives
#   test\game-run.ps1 Builder -OtherMod <folder>    with another mod in the game beside ours, from its unpacked zip. It stays there for all runs of
#                                                    this start, and then it is taken out again, with all that it has made: local\game-run\<run>\with.
#                                                    -OtherMod <that folder> goes on with it, for the runs that are left
#   test\game-run.ps1 Y -NeedGB 6.5                 with less memory free than the usual 8 GB: only for runs that open the menu and no ship
#   test\game-run.ps1 Senses -Only 150 -Sound       to listen to: every other run is silent, as test\silent.ps1 mutes the game
#   test\game-run.ps1 Dying -Hidden                 on a desktop that nobody sees, with the mouse left alone: test\hidden.ps1. Whoever is at the PC can go on
#                                                    using it, and only a game of theirs ends the run. Only from a session in the Claude app, and not for
#                                                    runs that open the game as a player does (-Role close)
#   test\game-run.ps1 -End                          ends the run that is under way, and nothing more of it starts. The same with a double-click:
#                                                    "End the test run.cmd". For a hidden one, as it has no window that could be closed
#   test\game-run.ps1 -Play alone                    the version to test, for a person who plays it by hand: this folder's build, with copies of
#                                                    their saves. Nothing ends their game, and when they close it everything is put back
#   test\game-run.ps1 -Play crew                     the same with a stand-in player, who can be hurt, comes back, and hurts them when they say so
#   test\game-run.ps1 -PutBack                       after a run that was killed: the DLL, the mod's folder and settings from before.
#                                                    The next run does that by itself
#
# What each piece is for, and what its runs have to show: docs\game-tests.md. "Result: DONE" only says that the steps came to an end.
#
# It starts only with enough of the gap left, and closes the game before the gap ends, when the gap closes early, or when someone
# opens Minecraft or another game on Steam. Whatever happens, the DLL that was in the game comes back, and so do the mod's folder
# and settings. When the player's own saves or settings differ from the copy, nothing starts any more, and nothing is put back:
# somebody has to look. What the runs made is in local\game-run\. Exit code: 0 every run was made and none
# failed, 5 every run was made and one failed (beside others: twice), 2 nothing was started, 3 cut short or something is left to do, also
# when one failed, 1 something isn't as it was before, 4 (beside others, without -Place) somebody uses the PC, 6 somebody closed our
# game's window by hand, or ended the run with -End: a stop, and whatever called this starts nothing more either.
param([Parameter(Position = 0)][string[]]$Piece = @(), [string[]]$Only = @(), [switch]$Continue, [switch]$PutBack, [datetime]$Until = [datetime]::MaxValue, [switch]$OnlyCheck, [switch]$List, [string]$KeepSaves = '', [switch]$Place, [switch]$Sound, [string]$Values = '', [string]$OtherMod = '', [ValidateSet('', 'alone', 'crew')][string]$Play = '',
      [switch]$Hidden, [switch]$End,
      [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Hardspace Shipbreaker',
      # The rest is for tools\test-tools.ps1, which rehearses this without the game. -Scale 0.1: a tenth of the time for every run.
      [string]$GameProcess = 'Shipbreaker', [string]$Launcher = '', [int]$Port = 27199, [double]$Scale = 1,
      [string]$SlotTool = '', [string[]]$HeavyNames = @('java', 'javaw'), [double]$HeavyGB = 2, [double]$NeedGB = 8, [double]$MaxBusy = 0.25,
      [string]$SteamApps = 'HKCU:\Software\Valve\Steam\Apps', [string]$PlayerFolder = "$HOME\AppData\LocalLow\Blackbird Interactive\Hardspace_ Shipbreaker", [string]$UsedFile = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. "$root\tools\quiet-pc.ps1"
if (-not $SlotTool) { $SlotTool = $SlotToolHere }   # still empty: this PC has no list of who uses it
. "$PSScriptRoot\aside.ps1"

# Minutes: Least is what a run needs to be worth starting, Most is when it has gone wrong. Keep is the name under which a run's
# recording is kept in local\game-run\, and Ship the one that a run plays: later host runs delete the ones in test\obj\ships. Or: what it
# plays when that isn't there, so that the short round needs no run only for its recording. D has a ship of its own, so that it can be
# measured again without A's. Beside: it may also run beside servers and
# builds, as nothing in it measures. One that fails there is played once more, and only that time counts, as a busy PC can be the
# reason. Known: lines with FAIL in them that are known and no reason to play it again. Miscounts: nor is a guest's count that is a little short. Every other run needs the whole PC.
$calm = 873261597   # always the same ship, or two runs can't be compared. X, Y, Z and W take one by themselves
$all = (0..12 | ForEach-Object { "$_ $calm" }) -join ','
# A guest's own count may be a little short, by the recording and not by the build (docs\lessons.md). Their pay goes by the host's. The most that was missing from 24 to 26 December 2026 is 4 pieces of a kind and 0.11% of
# the value. More than that is a fault, and so is anything too many. Not when the host counted none, as then nothing was compared.
function Test-Miscount([string]$line) {
    if ($line -match 'Joined pieces counted here (\d+) and (\d+), by the host ([1-9]\d*) and (\d+)') {
        $short = ([int]$matches[3] - [int]$matches[1]), ([int]$matches[4] - [int]$matches[2])
        return -not ($short | Where-Object { $_ -lt 0 -or $_ -gt 4 })
    }
    if ($line -match 'Value counted here ([\d,.]+), by the host ([\d,.]+) FAIL') {
        $theirs = [double]($matches[2] -replace '\D'); $short = $theirs - [double]($matches[1] -replace '\D')
        return $short -ge 0 -and $short -le 0.002 * $theirs
    }
    $false
}
# An error of ours in the game's log, which a run can have although all its lines passed: 38 of them did while a click with the mouse threw (28 December 2026). Only what the mod itself logs as one. An error of the
# game's can have our code in its stack and be harmless (runs 64 and 67). Not what a test breaks on purpose, as 63 and 116 do.
$modName = [regex]::Escape([regex]::Match([IO.File]::ReadAllText("$(Split-Path $PSScriptRoot -Parent)\src\Core\ModName.cs"), 'Name = "([^"]+)"').Groups[1].Value)
function Test-OurError([string]$line) { $line -cmatch "^\[(Error|Fatal) *: *$modName\]" -and $line -notmatch 'a test asked for this' }
$noPieces = 'Joined pieces counted here 0 and 0, by the host 0 and 0 FAIL: the host had none'   # 223 salvages only single parts, so its guest never has any to compare
# What piece U found on 2026-12-24. Ship 12 with seed 3 leaks coolant and has three radioactive filters; with seed 2 no ship has anything
# radioactive. Ship 4 with seed 1 is a Mistral, whose engines have two fuel cutoffs of the new kind.
$cold = '12 -Ship 3'; $cutoffs = 4
$without = '', ' -Without ShipCoop', ' -Without BepInEx'   # what Y and Z take by turns
$pieces = @{
    A = @(@{ Run = 1; Least = 3; Most = 5; Args = "-Role host -Share a -Record -Ship $calm"; Keep = 'ship' },
          @{ Run = 2; Least = 3; Most = 5; Args = '-Role join -Share c -Record -Seconds 45'; Ship = 'ship' },
          @{ Run = 7; Least = 2; Most = 4; Args = '-Role steam' })
    B = @(@{ Run = 4; Least = 3; Most = 5; Args = '-Role join -LeaveLoad'; Ship = 'ship' },
          @{ Run = 5; Least = 5; Most = 7; Args = '-Role join -StayOut 150'; Ship = 'ship' })
    C = @(, @{ Run = 6; Least = 9; Most = 17; Args = '-Role host -Career -Players 2 -SameName' })
    D = @(@{ Run = 8; Least = 3; Most = 5; Args = "-Role host -Share a -Record -Ship $calm"; Keep = 'ship-measured' },
          @{ Run = 9; Least = 3; Most = 5; Args = '-Role join -Share c -Record -Seconds 45'; Ship = 'ship-measured' })
    # What a guest does, on a ship that the host has cut.
    E = @(@{ Run = 12; Least = 1.6; Most = 4; Args = "-SkipIntro -Role host -Share a -Record -Ship $calm"; Keep = 'ship-cut'; Beside = $true },
          @{ Run = 13; Least = 2.9; Most = 6; Args = '-SkipIntro -Role join -Share JThvmzt -Seconds 5'; Ship = 'ship-cut' },
          @{ Run = 14; Least = 3; Most = 6; Args = '-SkipIntro -Role join -Share ilB -Seconds 5'; Ship = 'ship-cut'; Beside = $true },
          @{ Run = 15; Least = 3.2; Most = 7; Args = '-SkipIntro -Role join -Share CgsL -Seconds 5'; Ship = 'ship-cut'; Beside = $true },
          @{ Run = 16; Least = 2.6; Most = 5; Args = '-SkipIntro -Role join -Share rrc -Rejoin -Seconds 45'; Ship = 'ship-cut'; Beside = $true },
          @{ Run = 17; Least = 1.6; Most = 4; Args = '-SkipIntro -Role join -Share jc -Seconds 75'; Ship = 'ship-cut' })
    # What a host does, someone alone, and leaving. The last four play what E recorded.
    F = @(@{ Run = 18; Least = 2.7; Most = 5; Args = "-SkipIntro -Role host -Share JTuahmztp -Seconds 5 -Ship $calm" },
          @{ Run = 19; Least = 3.5; Most = 7; Args = "-SkipIntro -Role host -Share ailB -Seconds 5 -Ship $calm" },
          @{ Run = 22; Least = 1.2; Most = 3; Args = '-SkipIntro -Role solo'; Beside = $true },
          @{ Run = 23; Least = 1.4; Most = 3; Args = '-SkipIntro -Role join -Rejoin'; Ship = 'ship-cut'; Beside = $true },
          @{ Run = 24; Least = 0.9; Most = 3; Args = '-SkipIntro -Role join -HostLeaves 90'; Ship = 'ship-cut'; Beside = $true },   # the test says when, as soon as the ship loads: from 8 seconds after connecting on one PC, from 11 on another. 90 only if it never does
          @{ Run = 119; Least = 1.6; Most = 5; Args = '-SkipIntro -Role join -ToMenu -AllAtOnce'; Ship = 'ship-cut'; Beside = $true },
          @{ Run = 120; Least = 1.3; Most = 4; Args = '-SkipIntro -Role join -Rejoin -ToMenu -AllAtOnce'; Ship = 'ship-cut'; Beside = $true })
    # Two at the same part, everyone's tools, and the reactor.
    G = @(@{ Run = 25; Least = 3; Most = 6; Args = "-SkipIntro -Role host -Share k -Clash -Seconds 5 -Ship $calm"; Keep = 'ship-clash'; Beside = $true },
          @{ Run = 26; Least = 3.5; Most = 7; Args = '-SkipIntro -Role join -Share k -Seconds 5'; Ship = 'ship-clash' },
          @{ Run = 27; Least = 3.5; Most = 6; Args = "-SkipIntro -Role host -Share agsLb -Cutter -Prepare -Ship $calm" },
          @{ Run = 29; Least = 1.3; Most = 4; Args = "-SkipIntro -Role host -Share R -Seconds 5 -Ship $calm"; Keep = 'ship-reactor' },
          @{ Run = 30; Least = 1.3; Most = 3; Args = '-SkipIntro -Role join -Share R -AllAtOnce -Seconds 5'; Ship = 'ship-reactor' },
          @{ Run = 280; Least = 1.6; Most = 4; Args = '-SkipIntro -Role join -Share R -Seconds 5'; Ship = 'ship-reactor' })
    # Parts that are somewhere else on each PC, explosions, and how the others look.
    H = @(@{ Run = 31; Least = 4.1; Most = 7; Args = "-SkipIntro -Role host -Share d -Drift -Seconds 5 -Ship $calm"; Keep = 'ship-drift' },
          @{ Run = 32; Least = 4.2; Most = 8; Args = '-SkipIntro -Role join -Share d -Drift -Seconds 5'; Ship = 'ship-drift' },
          @{ Run = 33; Least = 1.1; Most = 3; Args = "-SkipIntro -Role host -Share x -Seconds 10 -Ship $calm"; Keep = 'ship-blown-up' },
          @{ Run = 34; Least = 1.4; Most = 4; Args = '-SkipIntro -Role join -Share xy -Seconds 5'; Ship = 'ship-blown-up' },
          @{ Run = 35; Least = 1.3; Most = 3; Args = '-SkipIntro -Role looks'; Beside = $true },
          @{ Run = 36; Least = 1.3; Most = 3; Args = "-SkipIntro -Role host -BreakSuits -Ship $calm"; Beside = $true })
    # Switches, doors and rooms, and a connection that is gone for a while.
    I = @(@{ Run = 37; Least = 3.2; Most = 7; Args = "-SkipIntro -Role host -Share e -Seconds 5 -Ship $calm" },
          @{ Run = 38; Least = 1; Most = 3; Args = '-SkipIntro -Role host -Share X'; Keep = 'ship-whole' },
          @{ Run = 39; Least = 3; Most = 7; Args = '-SkipIntro -Role join -Share e -Seconds 5'; Ship = 'ship-whole' },
          @{ Run = 40; Least = 1.5; Most = 4; Args = '-SkipIntro -Role join -Share X -Refuse'; Ship = 'ship-whole' },
          @{ Run = 41; Least = 1.4; Most = 4; Args = '-SkipIntro -Role host -Share Y -Refuse'; Keep = 'ship-doors' },
          @{ Run = 42; Least = 1.6; Most = 4; Args = '-SkipIntro -Role join -Share Y -AllAtOnce'; Ship = 'ship-doors' },
          @{ Run = 43; Least = 1.5; Most = 4; Args = '-SkipIntro -Role join -Share G -Rough Far -Rejoin -Seconds 5'; Ship = 'ship-whole'; Or = 'ship-cut'; Beside = $true })
    # Every kind of ship, and what hurts a player who hosts.
    J = @(@{ Run = 44; Least = 2.6; Most = 6; Args = "-SkipIntro -Role host -Ships `"$all`""; Keep = 'ship-all'; Beside = $true },
          @{ Run = 45; Least = 2.5; Most = 6; Args = '-SkipIntro -Role join -Checks 13'; Ship = 'ship-all'; Beside = $true },
          @{ Run = 46; Least = 8.4; Most = 15; Args = '-Role host -Career -Hazards'; Keep = 'career-hazards'; Beside = $true })
    # Air and fires, and what hurts a guest. Its last run plays what J recorded.
    K = @(@{ Run = 47; Least = 3; Most = 7; Args = '-SkipIntro -Role host -Share Z -Seconds 5'; Keep = 'ship-burnt' },
          @{ Run = 48; Least = 4.2; Most = 8.5; Args = '-SkipIntro -Role join -Share Z -Seconds 5'; Ship = 'ship-burnt' },
          @{ Run = 49; Least = 8.4; Most = 15; Args = '-Role join -Career -Hazards'; Ship = 'career-hazards'; Beside = $true; Miscounts = $true })
    # The career together, with the menu and the chat, and going on with a saved ship.
    L = @(@{ Run = 50; Least = 4.5; Most = 9; Args = '-Role host -Career -UiShots'; Keep = 'career'; Beside = $true },
          @{ Run = 51; Least = 4.8; Most = 9; Args = '-Role join -Career -UiShots'; Ship = 'career'; Beside = $true; Miscounts = $true },
          @{ Run = 52; Least = 3.8; Most = 8; Args = '-Role host -Career -Resume'; Ship = 'career' })
    # What the barge costs, turning level, and hosting from inside a ship.
    M = @(@{ Run = 54; Least = 1.6; Most = 4; Args = '-SkipIntro -Role host -Share W'; Keep = 'ship-barge' },
          @{ Run = 55; Least = 3.1; Most = 6; Args = '-SkipIntro -Role join -Share W'; Ship = 'ship-barge' },
          @{ Run = 57; Least = 2.9; Most = 5; Args = "-SkipIntro -Role host -LevelMe -Ship $calm" },
          @{ Run = 58; Least = 1.5; Most = 4; Args = "-SkipIntro -Role host -Late -Players 3 -Leave 10 -Ship $calm"; Beside = $true })
    # One of each kind, after a change that touches every feature: hosting, joining, leaving during a load, and the career.
    N = @(@{ Run = 59; Least = 1.6; Most = 4; Args = "-SkipIntro -Role host -Share a -Record -Ship $calm"; Keep = 'ship-short' },
          @{ Run = 60; Least = 3; Most = 6; Args = '-SkipIntro -Role join -Share ilB -Seconds 5'; Ship = 'ship-short' },
          @{ Run = 61; Least = 2.2; Most = 5; Args = '-SkipIntro -Role join -LeaveLoad'; Ship = 'ship-short'; Or = 'ship-cut'; Beside = $true },
          @{ Run = 62; Least = 9; Most = 17; Args = '-Role host -Career -Players 2 -SameName' })
    # Not in "everything": each is for a change to what it tests. Pushing parts about, the tools' sounds, the barge alone, and whether
    # the same cuts give the same pieces.
    O = @(@{ Run = 20; Least = 1.9; Most = 4; Args = "-SkipIntro -Role host -Share aPf -Seconds 5 -Ship $calm"; Keep = 'ship-pushed' },
          @{ Run = 21; Least = 2.4; Most = 5; Args = '-SkipIntro -Role join -Share P -Seconds 5'; Ship = 'ship-pushed' },
          @{ Run = 28; Least = 2.9; Most = 5; Args = '-SkipIntro -Role solo -Share S'; Beside = $true },
          @{ Run = 53; Least = 1.6; Most = 4; Args = '-SkipIntro -Role solo -Share W' },
          @{ Run = 56; Least = 1.6; Most = 4; Args = "-SkipIntro -Role host -Cuts -Ship $calm" })
    # What a wound sounds and looks like, alone in a ship: our own sounds, blood, where a stinger heats a suit, what somebody who is dying sees and utters, and what blood costs.
    Senses = @(@{ Run = 150; Least = 1.7; Most = 4; Args = '-SkipIntro -Role solo -Share 1'; Beside = $true },
               @{ Run = 151; Least = 1.5; Most = 4; Args = '-SkipIntro -Role solo -Share 2'; Beside = $true },
               @{ Run = 152; Least = 1.2; Most = 4; Args = '-SkipIntro -Role solo -Share 3'; Beside = $true },
               @{ Run = 153; Least = 2.6; Most = 5; Args = '-SkipIntro -Role solo -Share 4'; Beside = $true },
               @{ Run = 154; Least = 3; Most = 6; Args = '-SkipIntro -Role solo -Share 5' })
    # A guest who misses a change to the ship, on E 12's ship.
    Misses = @(@{ Run = 190; Least = 1.6; Most = 5; Args = '-SkipIntro -Role join -Share c -Misses 1 -Seconds 20'; Ship = 'ship-cut'; Beside = $true },
               @{ Run = 191; Least = 2.4; Most = 6; Args = '-SkipIntro -Role join -Share c -Misses 2 -Seconds 20'; Ship = 'ship-cut'; Beside = $true })
    # From here on: what came in with 0.50.0. Ready-up in the Hab, the team in the shift breakdown, and no hosting in the training.
    P = @(@{ Run = 63; Least = 5.5; Most = 12; Args = '-Role host -Career -Crew'; Keep = 'career-crew'; Beside = $true },
          @{ Run = 64; Least = 5.5; Most = 12; Args = '-Role join -Career -Crew'; Ship = 'career-crew'; Beside = $true; Miscounts = $true },
          @{ Run = 65; Least = 2.5; Most = 7; Args = '-Role host -Career -Training' })
    # Someone who is still on the end screen when the host goes on.
    Q = @(@{ Run = 66; Least = 6; Most = 12; Args = '-Role host -Career -Slow'; Keep = 'career-slow'; Beside = $true },
          @{ Run = 67; Least = 6; Most = 12; Args = '-Role join -Career -Slow'; Ship = 'career-slow'; Beside = $true; Miscounts = $true })
    # The green line as a player uses it: from the bed to the job board with its key, and there an early start and its stop. The shortest one that goes to the board.
    Board = @(@{ Run = 227; Least = 3; Most = 7; Args = '-Role host -Career -Board'; Beside = $true })
    # The way out of a shift with others there: the host is asked first, at the door in the bay and at ABANDON SHIFT, and a guest finds the door grey. The second plays what P recorded.
    Leaving = @(@{ Run = 240; Least = 1.5; Most = 5; Args = '-Role host -Career -Leaving'; Beside = $true },
                @{ Run = 241; Least = 1.5; Most = 5; Args = '-Role join -Career -Leaving'; Ship = 'career-crew'; Beside = $true })
    # The story's scenes in the evening, each ended by one press of the key, to bed and on to the next morning: one of each kind alone, then as a guest who is at
    # home after the host's first shift, and goes to work with the host after it. The second plays what P recorded.
    Evening = @(@{ Run = 234; Least = 1.8; Most = 6; Args = '-Role solo -Career -Evening'; Beside = $true },
                @{ Run = 235; Least = 3.6; Most = 8; Args = '-Role join -Career -Evening'; Ship = 'career-crew'; Beside = $true; Miscounts = $true })
    # A guest who was paid for a salvage goal goes to the main menu and joins the same ship again: only a new goal pays its rewards then. It plays what P recorded.
    Goals = @(@{ Run = 228; Least = 3; Most = 8; Args = '-Role join -Career -Kept goals -Rejoin'; Ship = 'career-crew'; Beside = $true })
    # A guest who joins from the Hab of their own career sees the crew there, gets ready and comes along. Also on what P recorded: its career has a ship of its own.
    FromHab = @(@{ Run = 237; Least = 8; Most = 18; Args = '-Role join -Career -Resume -Kept fromhab'; Ship = 'career-crew'; Beside = $true })
    # The air of a torn suit in a career: breathing ends with it, a kit in time keeps the rest, and the report of two deaths.
    Torn = @(@{ Run = 238; Least = 3; Most = 8; Args = '-Role host -Career -Torn'; Beside = $true })
    # A guest's own story waits in the host's ship, and goes on alone. It plays what P recorded.
    Story = @(@{ Run = 290; Least = 6; Most = 14; Args = '-Role join -Career -Crew -Story guest'; Ship = 'career-crew'; Beside = $true })
    # A career that has passed two ranks as a guest is asked, and gets their steps back. By itself, as both don't fit into one gap.
    StoryBack = @(@{ Run = 291; Least = 11; Most = 19; Args = '-Role solo -Career -Story gap'; Beside = $true })
    # A step of the host's story ends, and a guest who was there skips it later in a career of their own, or plays it. 293 plays what P recorded.
    StoryDone = @(@{ Run = 292; Least = 4; Most = 9; Args = '-Role host -Career -Story told'; Beside = $true },
                  @{ Run = 293; Least = 10; Most = 18; Args = '-Role join -Career -Crew -Story known'; Ship = 'career-crew'; Beside = $true })
    # What skipping leaves in a career: messages, the ship doctor, and Industrial Action as it went.
    StorySkip = @(@{ Run = 294; Least = 11; Most = 19; Args = '-Role solo -Career -Story skip'; Beside = $true })
    # The same for a host with a crew: they are told that the Hab loads again, with an empty bay and with a ship, which they get again. In between somebody's line breaks for a moment.
    CrewSkip = @(@{ Run = 299; Least = 8; Most = 15; Args = '-Role host -Career -Story crewskip'; Beside = $true })
    # The host's scenes on a guest's PC. It plays what P recorded, and says itself where the host's story stands.
    StoryShared = @(@{ Run = 296; Least = 13; Most = 19; Args = '-Role join -Career -Crew -Story shared'; Ship = 'career-crew'; Beside = $true })
    # Industrial Action with somebody in the crew, which nobody has played: what the game switches and when. It records it for StrikeGuest.
    Strike = @(@{ Run = 295; Least = 16; Most = 19; Args = '-Role host -Career -Crew -Story strike'; Keep = 'career-strike'; Beside = $true })
    # The same shift on a guest's PC. It plays what Strike recorded.
    StrikeGuest = @(@{ Run = 297; Least = 14; Most = 19; Args = '-Role join -Career -Crew -Story strikeguest'; Ship = 'career-strike'; Beside = $true })
    # A guest who comes in the middle of it, and whose host goes. It plays what P recorded, and says itself how many goals are over.
    StrikeLate = @(@{ Run = 298; Least = 5; Most = 10; Args = '-Role join -Career -Crew -Story strikelate'; Ship = 'career-crew'; Beside = $true })
    # The pay of a guest who doesn't finish the shift: they quit, or their game stops. R and S play what P recorded.
    R = @(@{ Run = 68; Least = 4; Most = 9; Args = '-Role join -Career -Kept quit -Rejoin'; Ship = 'career-crew' },
          @{ Run = 69; Least = 1.2; Most = 4; Args = '-Role join -Career -Kept crash'; Ship = 'career-crew'; Keep = 'career-crash' },
          @{ Run = 70; Least = 3; Most = 8; Args = '-Role join -Career -Resume -Kept after'; Ship = 'career-crash' },
          @{ Run = 71; Least = 1.5; Most = 4; Args = '-Role join -Career -Kept crashend'; Ship = 'career-crew'; Keep = 'career-crashend'; Beside = $true },
          @{ Run = 72; Least = 3; Most = 8; Args = '-Role join -Career -Resume -Kept after'; Ship = 'career-crashend'; Beside = $true })
    # The same when the host goes, or after Disconnect, and what happens to a ship of the guest's own.
    S = @(@{ Run = 73; Least = 2.6; Most = 7; Args = '-Role join -Career -Kept alone -HostLeaves 20'; Ship = 'career-crew' },
          @{ Run = 74; Least = 2.6; Most = 7; Args = '-Role join -Career -Kept disconnect'; Ship = 'career-crew' },
          @{ Run = 75; Least = 2.8; Most = 7; Args = '-Role join -Career -Resume -Kept disconnectend'; Ship = 'career-crew' },
          @{ Run = 76; Least = 3.2; Most = 8; Args = '-Role join -Career -Resume -Kept own -HostLeaves 20'; Ship = 'career-crew'; Or = 'career'; Beside = $true },
          @{ Run = 77; Least = 3.2; Most = 8; Args = '-Role join -Career -Resume -Kept ownblocked -HostLeaves 20'; Ship = 'career-crew' })
    # Cold and radiation, and fuel cutoffs. A guest needs a ship on which nobody has pulled them yet. Piece U comes before this one.
    T = @(@{ Run = 78; Least = 3.5; Most = 8; Args = "-SkipIntro -Role host -Share F -Level $cold -Seconds 5"; Keep = 'ship-cold' },
          @{ Run = 79; Least = 3; Most = 7; Args = '-SkipIntro -Role join -Share F -Seconds 5'; Ship = 'ship-cold' },
          @{ Run = 80; Least = 2.2; Most = 6; Args = "-SkipIntro -Role host -Share N -Level $cutoffs -Ship 1 -Seconds 5" },
          @{ Run = 81; Least = 1.3; Most = 3; Args = "-SkipIntro -Role host -Share D -Level $cutoffs -Ship 1 -Seconds 5"; Keep = 'ship-cutoffs' },
          @{ Run = 82; Least = 2.2; Most = 6; Args = '-SkipIntro -Role join -Share N -Seconds 5'; Ship = 'ship-cutoffs' })
    # Alone, looking for the ships that T needs: with fuel cutoffs, with something that leaks or freezes, with something radioactive.
    U = @(@{ Run = 83; Least = 1.8; Most = 5; Args = '-SkipIntro -Role solo -Share E'; Beside = $true },
          @{ Run = 84; Least = 3; Most = 7; Args = '-SkipIntro -Role solo -Share V'; Beside = $true },
          @{ Run = 85; Least = 5; Most = 9; Args = '-SkipIntro -Role solo -Share Q'; Beside = $true })
    # The key that skips dialog, the words of what others set off, and a host who ends the session. The guests play what E recorded.
    # 96 is the F8 menu alone, with pictures: its sliders, the Values tab, and pages that are too long for the screen. 210 stays at the
    # main menu: a start with every value at its highest and then at its lowest.
    V = @(@{ Run = 86; Least = 1.8; Most = 6; Args = "-SkipIntro -Role host -Share M -Ship $calm" },
          @{ Run = 87; Least = 1.8; Most = 5; Args = '-SkipIntro -Role join -Share U -Seconds 5'; Ship = 'ship-cut' },
          @{ Run = 88; Least = 2.4; Most = 5; Args = '-SkipIntro -Role join -HostLeaves 60 -HostEnds'; Ship = 'ship-cut' },
          @{ Run = 96; Least = 1.6; Most = 5; Args = "-SkipIntro -Role host -UiShots -Ship $calm"; Beside = $true },
          @{ Run = 210; Least = 1; Most = 3; Args = '-SkipIntro -Role values'; Beside = $true })
    # What was mended without a run: the host's rules, coming back while the host cuts, and a guest's push and knocks. Run 94 is a
    # host's, to compare, and 95 has a canister that is destroyed after it was scrapped. Three more mends are in S.
    W = @(@{ Run = 89; Least = 1.6; Most = 4; Args = "-SkipIntro -Role host -Share a -Record -Ship $calm"; Keep = 'ship-mends'; Beside = $true },
          @{ Run = 90; Least = 1.5; Most = 4; Args = "-SkipIntro -Role host -Late -NewRules -Ship $calm"; Beside = $true },
          @{ Run = 91; Least = 1.4; Most = 4; Args = '-SkipIntro -Role join -Rejoin -NewRules'; Ship = 'ship-mends'; Beside = $true },
          @{ Run = 92; Least = 3; Most = 6; Args = '-SkipIntro -Role join -Share Gc -Rough Far -Rejoin -GoesOn -Seconds 45'; Ship = 'ship-mends' },
          @{ Run = 93; Least = 2; Most = 5; Args = '-SkipIntro -Role join -Share AI -Seconds 5'; Ship = 'ship-mends' },
          @{ Run = 94; Least = 2.2; Most = 5; Args = "-SkipIntro -Role host -Share aAI -Seconds 5 -Ship $calm" },
          @{ Run = 95; Least = 1.2; Most = 3; Args = '-SkipIntro -Role host -Share H -Seconds 5' })
    # Something of the mod breaks on purpose: every feature of a host's, and it is back in a second ship. Then the sharing on the host's
    # PC, and their pay in a career, while a guest is there. The guests play what E and P recorded.
    X = @(@{ Run = 116; Least = 2.4; Most = 6; Args = "-SkipIntro -Role host -Fails -Ship $calm" },
          @{ Run = 117; Least = 1.8; Most = 5; Args = '-SkipIntro -Role join -Fails'; Ship = 'ship-cut'; Beside = $true },
          @{ Run = 118; Least = 4.4; Most = 9; Args = '-Role join -Career -Kept hostpay -Fails -Rejoin'; Ship = 'career-crew' })
    # The players' bodies: suits that bend, with frame times, tools, held parts and clips. Then the same figures as H 35 when the game's
    # skeleton can't be loaded: all four have to be there in stiff suits. Those pictures are what H 35's are compared with.
    Body = @(@{ Run = 130; Least = 3.2; Most = 7; Args = '-SkipIntro -Role bodies'; Beside = $true },
             @{ Run = 131; Least = 1.3; Most = 3; Args = '-SkipIntro -Role looks -BreakBodies'; Beside = $true })
    # Bodies that go limp: the player's own death, seen from its head, then eight at once, a blast, the grapple, and which one goes for the ninth.
    Limp = @(@{ Run = 132; Least = 2; Most = 5; Args = '-SkipIntro -Role limp'; Beside = $true })
    # Holes, cuts, limbs that come off and the three gore levels: on four figures, on the player, and on the dead with the player's own cutter.
    Wounds = @(@{ Run = 133; Least = 1.5; Most = 5; Args = '-SkipIntro -Role wounds'; Beside = $true })
    # What the others see on somebody who burns, is live, freezes, leaks or chokes: on four figures, with pictures.
    Suffering = @(@{ Run = 260; Least = 3.1; Most = 6; Args = '-SkipIntro -Role suffering'; Beside = $true })
    # Only its part in which three of them die: whether the burnt one smokes.
    Smoke = @(@{ Run = 300; Least = 1.2; Most = 4; Args = '-SkipIntro -Role smoke'; Beside = $true })
    # The dead with somebody else in the ship, hosting and as a guest: who moves them, and that they are in the same pieces.
    Dead = @(@{ Run = 134; Least = 1.5; Most = 5; Args = "-SkipIntro -Role host -Share 4 -Seconds 3 -Ship $calm"; Beside = $true },
             @{ Run = 135; Least = 1.5; Most = 5; Args = '-SkipIntro -Role join -Share 4 -Rejoin -Seconds 3'; Ship = 'ship-cut'; Beside = $true })
    # Wounds of the living, by real claims, hosting and joining, with a stand-in that can be hurt: its legs off and a kit, a hole, cut in two;
    # then this player's tool arm, the short death of Free Play, and cut in two themselves.
    Living = @(@{ Run = 170; Least = 2.7; Most = 6; Args = "-SkipIntro -Role host -Share 3 -Hurts -Ship $calm"; Keep = 'ship-living'; Beside = $true },
               @{ Run = 171; Least = 2.7; Most = 6; Args = '-SkipIntro -Role join -Share 3 -Hurts'; Ship = 'ship-living'; Or = 'ship-cut'; Beside = $true })
    # Somebody drifts past, at three speeds, and the stinger is kept on them: whether a second on one spot can be had.
    Past = @(@{ Run = 173; Least = 2.2; Most = 6; Args = "-SkipIntro -Role host -Share 5 -Hurts -Ship $calm"; Beside = $true })
    # The same stand-in drifts past, and the reticle turns red on it: with the grapple, the tether, the stinger and the splitsaw.
    Reticle = @(@{ Run = 180; Least = 1.6; Most = 5; Args = "-SkipIntro -Role host -Share 6 -Hurts -Ship $calm"; Beside = $true })
    # A player on the grapple, by itself: the right mouse button places tethers with nobody on it and reels in with somebody, and F throws. Then this player hangs on the stand-in's line. The same lines are in E 14.
    Reel = @(@{ Run = 236; Least = 1.9; Most = 5; Args = "-SkipIntro -Role host -Share l -Seconds 5 -Ship $calm"; Beside = $true })
    # Players in each other's hands: the game's hand takes hold of the stand-in, throws it, is held by it and breaks free, and holds its dead body.
    Grasp = @(@{ Run = 225; Least = 2.2; Most = 5; Args = "-SkipIntro -Role host -Share 8 -Hurts -Ship $calm"; Beside = $true })
    # The ship runs on for everyone: a player in the menu, in the shop or in another window is thrown and killed, and their PC hangs for 1, 3 and 10 s, hosting and as a guest.
    # Then the host changes the ship meanwhile, four times. That run plays what J 44 recorded.
    Away = @(@{ Run = 220; Least = 4; Most = 10; Args = "-SkipIntro -Role host -Share 7 -Hurts -Ship $calm"; Beside = $true },
             @{ Run = 221; Least = 4; Most = 10; Args = '-SkipIntro -Role join -Share 7 -Hurts'; Ship = 'ship-cut'; Beside = $true },
             @{ Run = 222; Least = 2; Most = 6; Args = '-SkipIntro -Role join -Checks 5 -Away'; Ship = 'ship-all'; Beside = $true })
    # And five shifts end while they are there, the last one while they are on the death screen: by the clock when they host, and by the host when they don't.
    AwayShift = @(@{ Run = 223; Least = 8; Most = 17; Args = '-Role host -Career -Away'; Keep = 'career-away'; Beside = $true },
                  @{ Run = 224; Least = 8; Most = 17; Args = '-Role join -Career -Away'; Ship = 'career-away'; Beside = $true; Known = $noPieces; Miscounts = $true })
    # Bodies against the ship's real hull: another player's figure flies into it with its back and its chest and leans on it, and how deep it is in there is measured. Then this player's own knock.
    Hull = @(@{ Run = 226; Least = 1.5; Most = 6; Args = "-SkipIntro -Role solo -Share 9 -Ship $calm"; Beside = $true })
    # The version to test as a person starts it with -Play, tried once before they do.
    Hand = @(@{ Run = 211; Least = 1.5; Most = 4; Args = '-SkipIntro -Role solo -ByHand'; Beside = $true },
             @{ Run = 212; Least = 2; Most = 5; Args = '-SkipIntro -Role host -ByHand -Hurts'; Beside = $true },
             # And what they see when it was left in their game, and they start that from Steam.
             @{ Run = 213; Least = 0.7; Most = 3; Args = '-Role close -Seconds 5 -Warned'; Beside = $true })
    # The version for friends, as they get it. It needs this build's zip in dist\.
    Zip = @(@{ Run = 214; Least = 0.8; Most = 3; Args = '-Role close -Seconds 8 -FromZip'; Beside = $true })
    # The first author's ship builder beside our mod, with -OtherMod: its first start, which takes pictures and ends by itself. Then a ship that it saves
    # while we host it, our main menu with its list, and that ship hosted from its list, and joined. First: no other run can come before it (Get-OtherReason).
    Builder = @(@{ Run = 229; Least = 3; Most = 12; Args = '-Role close -Seconds 900 -Builder first'; Beside = $true; OtherMod = $true; First = $true },
                @{ Run = 230; Least = 1.2; Most = 4; Args = "-SkipIntro -Role host -Share D -Seconds 5 -Ship $calm -Builder save"; Beside = $true; OtherMod = $true },
                @{ Run = 231; Least = 1.3; Most = 4; Args = '-SkipIntro -Role values -Builder menu'; Beside = $true; OtherMod = $true },
                @{ Run = 232; Least = 1.6; Most = 5; Args = '-SkipIntro -Role host -Share a -Record -Builder play'; Keep = 'ship-built'; Beside = $true; OtherMod = $true },
                @{ Run = 233; Least = 1.6; Most = 5; Args = '-SkipIntro -Role join -Share jc -Seconds 20 -Builder there'; Ship = 'ship-built'; Beside = $true; OtherMod = $true })
    # Whose fault it is that the game ends with a fault: only opened and closed, with our mod, without it, and without BepInEx. By
    # turns, so that whatever else changes meanwhile meets all three. Y has three rounds, and Z two more. Open for 1.6 minutes, with
    # the game's videos: in shorter runs, and in those without the videos, the fault came less often.
    Y = @(101..109 | ForEach-Object { @{ Run = $_; Least = 1.6; Most = 4; Args = "-Role close -Seconds 50$($without[($_ - 101) % 3])"; Beside = $true } })
    Z = @(110..115 | ForEach-Object { @{ Run = $_; Least = 1.6; Most = 4; Args = "-Role close -Seconds 50$($without[($_ - 101) % 3])"; Beside = $true } })
}
$spare = 1.5 * $Scale   # minutes at the end of the gap, to close the game and put everything back
$PlaceGB = 4; $longest = 120   # what a place keeps for us: the game uses 2.4 GB at most, the players of a test little. And the most minutes that the modpack's tool gives
$pause = 10 * $Scale   # seconds between two runs: Steam needs a moment to see that the game has closed
$recordedBy = @{}
foreach ($p in $pieces.Keys) { foreach ($r in $pieces[$p]) { $r.Piece = $p; if ($r.Keep) { $recordedBy[$r.Keep] = "run $($r.Run) of piece $p" } } }

function Get-Hash([string]$file) { if (Test-Path -LiteralPath $file) { (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash } else { '' } }

# What a run recorded, and what the runs that play it need besides in the mod's folder.
$keeps = "$root\local\game-run"
$besides = 'ship-host.txt', 'career', 'career-counted.txt', 'career-pay.txt'
$mine = Get-Hash "$root\ShipCoop.dll"                           # which DLL is in the game
$both = "$mine $(Get-Hash "$root\ShipCoop.Tests.dll")"   # what a run was made with: a test that was mended has to run again
# With -Continue only a recording of this very build, with these tests: <name>.txt says which made it.
function Test-Kept([string]$name) { (Test-Path "$keeps\$name\*.level") -and (-not $Continue -or ((Test-Path "$keeps\$name.txt") -and (Get-Content "$keeps\$name.txt") -eq $both)) }
# Whether this build can still read it: a message may have changed since. The stand-in player knows, and says what it can't read.
function Get-Unreadable([string]$name) {
    $not = & "$root\test\obj\FakePeer.exe" reads "$keeps\$name" | ForEach-Object { $_ }   # without the pipe, a program that has no console isn't waited for, and the exit code is the one from before
    if ($LASTEXITCODE) { if ($not) { "$not" } else { "the stand-in player ended with $LASTEXITCODE" } }
}
function Get-Ship($run) { if ($run.Or -and -not (Test-Kept $run.Ship) -and (Test-Kept $run.Or)) { $run.Or } else { $run.Ship } }
$ships = "$root\test\obj\ships"
$mods = "$Game\BepInEx\ShipCoop"
$dll = "$Game\BepInEx\plugins\ShipCoop.dll"
$places = @($mods, "$Game\BepInEx\config")
$beside = @()   # another mod that is in the game for these runs: from where, and to where
function Get-Theirs { if ($there = @($beside | Where-Object { Test-Path -LiteralPath $_.To } | ForEach-Object { $_.To })) { "the game has this already, and it is the player's: $($there -join ', ')" } }
$patience = 30   # seconds for a slot list that can't be read. The gap doesn't get longer by that: every run has to end within it
$tool = @{ Patience = $patience; GameProcess = $GameProcess; SlotTool = $SlotTool; HeavyNames = $HeavyNames; HeavyGB = $HeavyGB; NeedGB = $NeedGB; MaxCores = 1; MaxBusy = $MaxBusy; SteamApps = $SteamApps; InGap = [bool]$SlotTool }
# Without a list only -Until ends it.
function Get-Left([string]$slots) { $byHour = ($Until - (Get-Date)).TotalMinutes; if ($SlotTool) { [Math]::Min([double](Get-GapLeft $slots), $byHour) } else { $byHour } }
$nobody = 10 * $Scale   # minutes that nobody has used mouse or keyboard, before a run starts beside others
$inUse = '^somebody used the PC'
function Get-Trouble([double]$minutes) {
    if ($withOthers -and -not $Hidden -and ($last = Get-LastUse $UsedFile).AddMinutes($nobody) -gt (Get-Date)) { "somebody used the PC at $($last.ToString('HH:mm:ss'))$(Get-FilmWords $UsedFile), and a run beside others needs $nobody minutes without that" }
    if (($Until - (Get-Date)).TotalMinutes -lt $minutes) { "the game has to be closed by $($Until.ToString('HH:mm')), and this needs $([Math]::Ceiling($minutes)) minutes" }
    if (-not $Launcher -and -not (Get-Process steam -ErrorAction SilentlyContinue)) { 'Steam is not open' }
    elseif ($Hidden -and -not $Launcher -and -not (Test-SignedIn)) { 'nobody is signed in to Steam, and a hidden game can''t ask for it' }
    if ($Hidden -and [HiddenWatch]::IsHeld()) { 'a program holds the mouse just now, so a hidden run couldn''t tell whether our game does' }
    Get-PcTrouble @tool -Beside:$withOthers -NeedMinutes $minutes
}
# When nothing but the memory is short, somebody's build has it for a moment, and it comes back. What waits here for long only holds a place that others want.
# The same for the processor, which a PC without a list looks at: a game that has just closed can keep it busy for a moment.
$short = 'GB of memory is free, the game needs|^Windows can give out |^the processor is busy: '; $forMemory = 120 * $Scale
function Wait-ForMemory([double]$minutes, [string]$who) {
    $since = Get-Date; $told = $false
    while (((Get-Date) - $since).TotalSeconds -lt $forMemory) {
        $trouble = @(Get-Trouble $minutes); if (-not $trouble -or $trouble -notmatch $short) { return }   # what comes next says what else is in the way
        if (-not $told) { $told = $true; Say "$who waits up to $forMemory seconds for $(if ($trouble -match '^the processor') { 'a quieter processor' } else { 'memory' }): $($trouble -join '; ')" }
        Start-Sleep -Seconds 3
    }
}
function Invoke-Deploy([string]$command) {
    $ErrorActionPreference = 'Continue'   # what it says about an error must not end this script
    $said = & powershell -NoProfile -ExecutionPolicy Bypass -File "$root\tools\deploy.ps1" $command -Game $Game -GameProcess $GameProcess 2>&1 | ForEach-Object { "$_" }
    [pscustomobject]@{ Ok = $LASTEXITCODE -eq 0; Said = ($said -join "`n") }
}
# Never a game that was open already: that one is the player's.
function Close-OurGame { Get-Process $GameProcess -ErrorAction SilentlyContinue | Where-Object { $_.StartTime -ge $began -and (-not $watch -or $_.Id -eq $watch.Ours) } | ForEach-Object { Stop-Process -Id $_.Id -Force; [void]$_.WaitForExit(20000) } }
# Waits for their end: they have the run's text open as long as they are there, as they got it from run-local.ps1.
function Stop-Peers([string]$of = $root) { Get-Process FakePeer -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq "$of\test\obj\FakePeer.exe" } | ForEach-Object { Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue; [void]$_.WaitForExit(20000) } }
# Asked for by hand, which ends everything, or by what the watch over a hidden run has seen.
function Stop-Asked {
    if (Test-Path -LiteralPath $stop) { return }
    if (Test-Path -LiteralPath "$out\ended-by-hand") { $script:byHand = $true; Say "STOPPED BY THE OWNER: somebody ended run $n with -End or `"End the test run.cmd`", so nothing more starts"; New-Item $stop | Out-Null }
    elseif ($watch -and $watch.Shown) { Say 'A window of the game showed up on the desktop of whoever uses the PC, so it was closed at once, and nothing more starts'; New-Item $stop | Out-Null }
    elseif ($watch -and $watch.Held) { Say 'The mouse was held, by our game or by another program, so our game was closed at once, and nothing more starts'; New-Item $stop | Out-Null }
    elseif ($watch -and $watch.TheyPlay) { $script:theirs = $true; Say "Someone wants to play, so our game closes: $GameProcess is open a second time, and that one stays open"; New-Item $stop | Out-Null }
}
# What the game itself ended with. That a run said DONE, or what run-local.ps1 ended with, says nothing about that.
function Get-Ending($process) {
    if (-not $process) { return 'in a way that isn''t known, as nobody saw it open' }
    if (-not $process.WaitForExit(20000)) { return 'in a way that isn''t known, as it is still open' }
    $code = $process.ExitCode
    if ($code -eq 0) { 'as it should, 0' } elseif ($code -eq -1) { 'when it was stopped from outside' } elseif ($code -lt 0) { 'WITH A FAULT, 0x{0:X8}' -f $code } else { "with $code" }
}
# Somebody closed our game's window, or ended it in the Task Manager: they need the PC, so nothing more may start. On 28 December the next
# game opened each time, three times within a minute. A test writes DONE or FAILED before it closes its game, and when we close one, there is
# the stop file or run-local.ps1 says so. A crash is a fault, without the ordinary end in the game's log.
function Test-ClosedByHand([string]$text, $process) {
    if ($text -notmatch 'Result: none' -or $text -match 'THE GAME (HUNG|DID NOT START)' -or (Test-Path -LiteralPath $stop)) { return $false }
    $log = Get-Item "$PlayerFolder\Player.log" -ErrorAction SilentlyContinue | Where-Object LastWriteTime -ge $began
    $said = if ($log) { [string](Use-Held { Get-Content -LiteralPath $log.FullName -Raw }) } else { '' }
    if ($said -match 'No test, as it can''t be loaded') { return $false }   # then the mod closes the game itself
    # 1: the Task Manager. A hidden game has no window to close, but Steam shows it as running, with a button to stop it: then whatever isn't a fault is that.
    $said -match 'Shutting down Wwise|Main\.OnApplicationQuit' -or ($process -and $process.HasExited -and ($process.ExitCode -in 1, -1 -or ($Hidden -and $process.ExitCode -gt 0)))
}
$out = ''
function Say([string]$text) { $line = "$(Get-Date -Format 'HH:mm:ss')  $text"; if ($out) { Add-Content "$out\log.txt" $line -Encoding UTF8 }; $line }
function Get-Files { $places | Where-Object { Test-Path -LiteralPath $_ } | ForEach-Object { Get-ChildItem -LiteralPath $_ -Recurse -File } | ForEach-Object { $_.FullName } }
# What a run says goes to a file. Another program can hold that for a moment after the run's end, and that mustn't end the whole piece.
function Use-Held([scriptblock]$do) { for ($i = 0; ; $i++) { try { return & $do } catch { if ($i -ge 20) { throw }; Start-Sleep -Milliseconds 500 } } }
function Copy-To([string]$file, [string]$folder) {
    $to = Join-Path $folder $file.Substring("$Game\BepInEx\".Length)
    New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
    Copy-Item -LiteralPath $file $to -Force
}

# Out of the game, with its place in there: -OtherMod can put it back as it was.
function Move-Other([string]$path, [string]$folder) {
    $to = Join-Path $folder (Split-Path $path.Substring("$Game\".Length))
    New-Item -ItemType Directory -Force $to | Out-Null
    Copy-Item -LiteralPath $path $to -Recurse -Force; Remove-Item -LiteralPath $path -Recurse -Force
}

# Makes the game as it was before the runs, from the copies and the list in $from\before, and says what didn't work, one line
# each. While that has to be done, $open in the game's folder names the script that has to do it, and its folder. So a run that
# was killed is noticed by the next one, whichever worktree that is in. The third line: for how many minutes from now a game of
# ours may still write in the mod's folder. The fourth: the process of that game. The fifth is for the mod (src\Core\Leftover.cs): when the
# game is started without a plan as long as that line is there, it is the player who starts it, and with our build. Then the mod shows this
# way back, and closes the game. So the line isn't there while a run of ours opens the game as a player does.
$open = "$Game\BepInEx\ShipCoop-open.txt"
$plain = $false
function Set-Open([string]$folder, [int]$minutes, [int]$process = 0) {
    $back = "powershell -NoProfile -ExecutionPolicy Bypass -File `"$(Split-Path (Split-Path (Split-Path $folder)))\test\game-run.ps1`" -PutBack"
    [IO.File]::WriteAllLines($open, [string[]](@("$PID", $folder, "$minutes", "$process") + @(if (-not $plain) { "put back: $back" })))
}
function Test-ByHand([string]$folder) { $folder -match '-play-\w+$' }   # is it the version to test, which a person plays?

# The player's own saves, and beside them the game's settings and the files of our mod, such as Ship Co-op kept pay.txt, which is
# money that a guest still gets. Often there is none, so one that a run makes counts as well. They are only read here: whatever
# differs, nothing of it is put back. The list says how they were at the start of the night. It is in the game's folder, so that
# every worktree compares with the same one, and a later gap doesn't take what an earlier one changed for the player's.
# steam_autocloud.vdf is Steam's own.
$savesBefore = "$Game\BepInEx\ShipCoop-saves-before.csv"
$savesChanged = "$Game\BepInEx\ShipCoop-saves-changed.txt"   # while it is there, nothing starts
function Get-Beside([string]$at) { Get-Item -LiteralPath "$at\user_config.ini" -ErrorAction Stop; Get-ChildItem -LiteralPath $at -File -Force -Filter 'Ship Co-op*' -ErrorAction Stop }
function Get-Own([string]$of) {
    $at = (Get-Item -LiteralPath $of -ErrorAction Stop).FullName; $own = @{}
    foreach ($file in @(Get-ChildItem -LiteralPath "$at\Saves" -Recurse -File -Force -ErrorAction Stop | Where-Object Name -ne 'steam_autocloud.vdf') + @(Get-Beside $at)) {
        $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256 -ErrorAction Stop).Hash   # it doesn't know this script's $ErrorActionPreference
        if (-not $hash) { throw "$($file.FullName) can't be read" }
        $own[$file.FullName.Substring($at.Length + 1)] = $hash
    }
    $own
}
function Compare-Own($was, $now) {
    foreach ($file in @($was.Keys) + @($now.Keys) | Sort-Object -Unique) {
        if (-not $now[$file]) { "$file is gone" }
        elseif ($was[$file] -ne $now[$file]) { "$file is $(if ($was[$file]) { 'different' } else { 'new' }), written at $((Get-Item -LiteralPath "$PlayerFolder\$file" -ErrorAction SilentlyContinue).LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss'))" }
    }
}
function Get-Kept { $before = @{}; Import-Csv -LiteralPath $savesBefore -ErrorAction Stop | ForEach-Object { $before[$_.Path] = $_.Hash }; if (-not $before.Count) { throw "$savesBefore is empty" }; $before }
# What isn't as it was, one line each. That it can't be told is such a line too. A few tries, as Steam can have a file open.
function Get-OwnChanges {
    for ($i = 0; $i -lt 3; $i++) { try { return Compare-Own (Get-Kept) (Get-Own $PlayerFolder) } catch { $no = "$_"; Start-Sleep -Seconds 2 } }
    "they can't be compared: $no"
}
# The game's own options (volume, mouse, subtitles) aren't a copy in the version to test. What the player sets there while they play it is
# theirs like anything else that they set, so it stays, and the list has it from now on, with a copy beside the one from before. If anything
# else differs, all of it counts, and the list stays as it is.
$optionsFile = 'user_config.ini'; $script:optionsKept = $false
function Skip-Options([string[]]$changes) {
    if ($changes.Count -ne 1 -or $changes[0] -notlike "$optionsFile is different*") { return $changes }
    try {
        $list = @(Import-Csv -LiteralPath $savesBefore); $row = $list | Where-Object Path -eq $optionsFile
        $kept = "$($row.Copy)\changed-while-testing-$(Get-Date -Format 'HHmmss')-$optionsFile"
        Copy-Item -LiteralPath "$PlayerFolder\$optionsFile" $kept
        $row.Hash = Get-Hash $kept
        $list | Export-Csv $savesBefore -NoTypeInformation -Encoding UTF8
        $script:optionsKept = $true
    } catch { return @($changes) + "the list of how it was can't take that: $_" }
    Get-OwnChanges
}
# From then on nothing starts, from any worktree. The first one stays in the file, as what follows can come from that.
function Stop-ForSaves([string]$who, [string[]]$what, [string]$where) {
    $before = try { Import-Csv -LiteralPath $savesBefore | Select-Object -First 1 } catch { }   # without the file it stops the script, whatever -ErrorAction says
    $text = "${who}: the player's own saves or settings count as changed. $($what -join '; ')$(if ($before) { ". The copy from before, of $($before.When): $($before.Copy)" })"
    if (-not (Test-Path -LiteralPath $savesChanged)) { [IO.File]::WriteAllText($savesChanged, "$text. $(if ($where) { "See $where. " })No run starts until somebody has looked at that and deleted $savesChanged") }
    $text
}
function Test-Before([string]$from) { (Get-Hash $dll) -eq (Import-Csv "$from\before.csv" | Where-Object Kind -eq 'dll').Hash }
function Get-End([string]$from) { if (Test-Before $from) { 'The DLL from before is back, and so are the mod''s folder and settings' } else { 'Somebody put another DLL in the game since, so that one stays. Back are the mod''s folder and settings' } }
function Restore-Before([string]$from) {
    $bad = @(); $was = @(Import-Csv "$from\before.csv"); $files = @{}
    try { Restore-Aside $Game } catch { $bad += "what a run had taken out of the game's folder: $_" }
    $was | Where-Object Kind -eq 'file' | ForEach-Object { $files[$_.Path] = $_.Hash }
    $folders = @($was | Where-Object Kind -eq 'folder' | ForEach-Object { $_.Path })
    # Each step on its own, so that one that fails doesn't keep the DLL from coming back.
    for ($i = 0; $i -lt 5; $i++) { $restored = Invoke-Deploy 'restore'; if ($restored.Ok -or $restored.Said -match 'Nothing to restore') { break }; Start-Sleep -Seconds 3 }
    if (-not $restored.Ok -and $restored.Said -notmatch 'Nothing to restore') { $bad += "tools\deploy.ps1 restore: $($restored.Said)" }
    if (Get-Process $GameProcess -ErrorAction SilentlyContinue) { $bad += "a game that isn't ours, or that a killed run left, is open, so the mod's folder and settings stay as they are. As they were before: $from\before. When it has closed: test\game-run.ps1 -PutBack" }
    else { try {
        foreach ($file in Get-Files) { if (-not $files.ContainsKey($file)) { Copy-To $file "$from\left"; Remove-Item -LiteralPath $file } }
        foreach ($file in @($files.Keys)) { if ((Get-Hash $file) -ne $files[$file]) { if (Test-Path -LiteralPath $file) { Copy-To $file "$from\changed" }; New-Item -ItemType Directory -Force (Split-Path $file) | Out-Null; Copy-Item -LiteralPath (Join-Path "$from\before" $file.Substring("$Game\BepInEx\".Length)) $file -Force } }
        # Deepest first, and only empty ones: folders that the runs made.
        Get-ChildItem -LiteralPath $places -Recurse -Directory | Where-Object { $folders -notcontains $_.FullName } | Sort-Object { $_.FullName.Length } -Descending | Where-Object { -not (Get-ChildItem -LiteralPath $_.FullName) } | Remove-Item
    } catch { $bad += "the mod's folder and settings: $_" } }
    # Another mod that was in the game for these runs, with what it has made. The list has only what wasn't there before.
    foreach ($o in $was | Where-Object Kind -eq 'with') {
        if (-not (Test-Path -LiteralPath $o.Path)) { continue }
        if (Get-Process $GameProcess -ErrorAction SilentlyContinue) { $bad += "$($o.Path) is still in the game"; continue }
        try { Move-Other $o.Path "$from\with" } catch { $bad += "taking $($o.Path) out of the game: $_" }
    }
    # Restored by hand after a kill, and then somebody's own DLL: that one stays.
    if (-not (Test-Before $from) -and ($restored.Said -notmatch 'Nothing to restore' -or (Get-Hash $dll) -eq ($was | Where-Object Kind -eq 'ours').Hash)) { $bad += 'the DLL in the game is not the one from before' }
    $loads = $was | Where-Object Kind -eq 'loader'
    if ($loads -and (Get-Hash $loads.Path) -ne $loads.Hash) { $bad += "$($loads.Path), which loads BepInEx, is not the one from before" }
    if (-not $bad) { Remove-Item -LiteralPath $open }
    $bad
}
# What somebody changed after a run was killed, or while they played and nothing could be put back.
function Get-Since([string]$from) {
    $was = @(Import-Csv "$from\before.csv" | Where-Object Kind -in 'dll', 'ours'); $until = (Get-Item -LiteralPath $open).LastWriteTime.AddMinutes([int]@(Get-Content -LiteralPath $open)[2])
    if ((Get-Hash $dll) -notin $was.Hash) { $dll }
    $others = Import-Csv "$from\before.csv" | Where-Object { $_.Kind -eq 'with' -and (Test-Path -LiteralPath $_.Path) } | ForEach-Object { Get-ChildItem -LiteralPath $_.Path -Recurse -File } | ForEach-Object { $_.FullName }   # with another mod that is still there they can have made something too
    @(Get-Files) + @($others) | Where-Object { $_ } | Where-Object { $f = Get-Item -LiteralPath $_; $f.LastWriteTime -gt $until -or $f.CreationTime -gt $until }
}
# The game-run.ps1 that is under way in another window, or nothing.
function Get-OtherRun {
    if (-not (Test-Path -LiteralPath $open)) { return }
    $who = @(Get-Content -LiteralPath $open)[0]; $last = (Get-Item -LiteralPath $open).LastWriteTime
    if ($who) { Get-Process -Id $who -ErrorAction SilentlyContinue | Where-Object { $_.Id -ne $PID -and $_.Name -in 'powershell', 'pwsh' -and $_.StartTime -le $last } }   # $PID: the same window ran it before
}
function Restore-Killed {
    if (-not (Test-Path -LiteralPath $open)) { if ($PutBack) { 'There is nothing to put back' }; return }
    $who, $where, $null, $left = @(Get-Content -LiteralPath $open)[0..3]; $last = (Get-Item -LiteralPath $open).LastWriteTime
    if (Get-OtherRun) { "NOT STARTED: another game-run.ps1 is under way, process $who, in $where"; exit 2 }
    # Its window was closed, and they play on.
    if ((Test-ByHand $where) -and (Get-Process $GameProcess -ErrorAction SilentlyContinue)) { 'NOT STARTED: the version to test is still open in the game, and its window is gone. Close the game, and then start this again'; exit 2 }
    if ($OnlyCheck) { "An earlier run ended before it could put everything back, see $where. The next start does that first, or: -PutBack"; return }
    if (-not (Test-Path -LiteralPath "$where\before.csv")) { "NOT STARTED: a run ended before it could put everything back, and its folder $where is gone. tools\deploy.ps1 restore brings back the DLL. Look at BepInEx\config and BepInEx\ShipCoop in the game yourself, then delete $open"; exit 1 }
    # Its run-local.ps1 can still be there, and closes its game when asked. If only the game is left, that is closed from here.
    New-Item "$where\stop" -Force | Out-Null
    for ($i = 0; $i -lt 30 -and (Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" | Where-Object { "$($_.CommandLine)".Contains("$where\stop") }); $i++) { Start-Sleep -Seconds 2 }
    if ([int]$left) { Get-Process -Id $left -ErrorAction SilentlyContinue | Where-Object { $_.Name -eq $GameProcess -and $_.StartTime -le $last } | ForEach-Object { Stop-Process -Id $_.Id -Force; [void]$_.WaitForExit(20000) } }
    Stop-Peers (Split-Path (Split-Path (Split-Path $where)))
    $changes = @(Get-OwnChanges); if (Test-ByHand $where) { $changes = @(Skip-Options $changes) }
    if ($changes) { "LOOK AT THIS FIRST: $(Stop-ForSaves 'A run that was killed' $changes $where)" }
    Restore-Aside $Game
    $since = @(Get-Since $where)
    if ($since -and -not $PutBack) { "NOT STARTED: a run ended before it could put everything back ($where\before), and somebody changed this since: $($since -join ', '). Look at it, then: -PutBack, which keeps a copy of what is there now"; exit 2 }
    Say "An earlier run ended before it could put everything back, so that comes first: $where"
    $wrong = @(Restore-Before $where)
    if ($wrong) { Set-Open $where 0; 'NOT AS IT WAS BEFORE, look at this first:'; $wrong | ForEach-Object { "  $_" }; exit 1 }
    Say "$(Get-End $where). What was there instead: $where\left and \changed$(if (Test-Path -LiteralPath "$where\with") { ', the other mod in \with' })$(if ($dll -in $since) { ', and a DLL in the game''s BepInEx\ShipCoop-deploy' })"
    if (-not (Test-ByHand $where)) { Say "If the game has no sound now, that run had muted it: lift that in Windows' volume mixer, or let one of our runs come to its end" }
}

if ($End) {
    $who, $where = @(Get-Content -LiteralPath $open -ErrorAction SilentlyContinue)[0..1]
    if (-not $where -or -not (Get-OtherRun)) { 'No test run of ours is under way, so there is nothing to end'; exit 2 }
    if (Test-ByHand $where) { 'What is open is the version to test. Close the game itself, and everything is put back'; exit 2 }
    New-Item "$where\ended-by-hand" -Force | Out-Null
    'The test run ends now, and nothing more of it starts. Everything is put back, which takes up to a minute...'
    for ($i = 0; $i -lt 180 -and (Test-Path -LiteralPath $open); $i++) { Start-Sleep -Milliseconds 500 }
    if (Test-Path -LiteralPath $open) { "It hasn't ended after a minute and a half. Its folder: $where"; exit 1 }
    'It has ended'; exit 0
}
if ($KeepSaves) {
    if (Test-Path -LiteralPath $savesChanged) { "NOT COPIED: $(Get-Content -LiteralPath $savesChanged)"; exit 1 }
    if (Test-Path -LiteralPath $open) { 'NOT COPIED: a run is under way, or was killed. In that case first: -PutBack'; exit 2 }
    if (Get-Process $GameProcess -ErrorAction SilentlyContinue) { 'NOT COPIED: the game is open'; exit 2 }
    $to = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($KeepSaves)
    if (Test-Path -LiteralPath $to) { "NOT COPIED: $to is there already. Each copy goes in a new folder"; exit 2 }
    $own = Get-Own $PlayerFolder
    $since = if (Test-Path -LiteralPath $savesBefore) { "Since the copy of $((Get-Item -LiteralPath $savesBefore).LastWriteTime.ToString('yyyy-MM-dd HH:mm')): $(@(Compare-Own (Get-Kept) $own; 'nothing else changed') -join '; ')" }
    New-Item -ItemType Directory $to | Out-Null
    Copy-Item -LiteralPath (@("$PlayerFolder\Saves") + @(Get-Beside $PlayerFolder | ForEach-Object { $_.FullName })) $to -Recurse
    # Also the player's own once more, or something was written in the middle of it.
    $bad = @(Compare-Own $own (Get-Own $to)) + @(Compare-Own $own (Get-Own $PlayerFolder))
    if ($bad) { "NOT COPIED: $($bad -join '; '). What there is of it: $to"; exit 1 }
    $own.Keys | Sort-Object | ForEach-Object { [pscustomobject]@{ Path = $_; Hash = $own[$_]; When = (Get-Date -Format 'yyyy-MM-dd HH:mm'); Copy = $to } } | Export-Csv $savesBefore -NoTypeInformation -Encoding UTF8
    "Copied the player's saves and settings, $($own.Count) files, and the copy has the same hashes: $to"
    $own.Keys | Sort-Object | ForEach-Object { "  $($own[$_].Substring(0, 16))  $_" }
    $since
    exit 0
}

# Keeps the mod's folder and settings, to put back as they are now, and puts this build in the game. Restore-Before is its other half. Each start
# of the game with a new build adds to the settings.
function Enter-Game([string]$name) {
    $script:out = "$keeps\$(Get-Date -Format 'MMdd-HHmmss')-$name"; $script:kept = @{}
    New-Item -ItemType Directory -Force "$out\before", $mods, $places[1] | Out-Null
    foreach ($file in Get-Files) { $kept[$file] = Get-Hash $file; Copy-To $file "$out\before" }
    $was = @([pscustomobject]@{ Kind = 'dll'; Path = $dll; Hash = Get-Hash $dll }; [pscustomobject]@{ Kind = 'ours'; Path = "$root\ShipCoop.dll"; Hash = $mine }; [pscustomobject]@{ Kind = 'loader'; Path = "$Game\$($canBeOff.BepInEx)"; Hash = Get-Hash "$Game\$($canBeOff.BepInEx)" })
    $was += @($kept.Keys | ForEach-Object { [pscustomobject]@{ Kind = 'file'; Path = $_; Hash = $kept[$_] } })
    $was += @(Get-ChildItem -LiteralPath $places -Recurse -Directory | ForEach-Object { [pscustomobject]@{ Kind = 'folder'; Path = $_.FullName; Hash = '' } })
    if ($there = @(Get-Theirs)) { "NOT STARTED: $there"; Remove-Item -LiteralPath $out -Recurse; exit 2 }   # once more, as it may have waited since the first time
    $was += @($beside | ForEach-Object { [pscustomobject]@{ Kind = 'with'; Path = $_.To; Hash = '' } })   # before it is there, so that a killed run's -PutBack knows of it
    $was | Export-Csv "$out\before.csv" -NoTypeInformation -Encoding UTF8
    try { [IO.File]::Open($open, 'CreateNew').Close() } catch { 'NOT STARTED: another game-run.ps1 has just started'; Remove-Item -LiteralPath $out -Recurse; exit 2 }
    Set-Open $out 5
    $script:installed = Invoke-Deploy 'install'
    if (-not $installed.Ok) { "NOT STARTED: $($installed.Said)"; Remove-Item -LiteralPath $open; Remove-Item -LiteralPath $out -Recurse; exit 2 }
}

# ---- The version to test, which a person plays by hand (docs\running-the-game.md). Nothing in here ends their game: not the mouse, not a film, not the
# time and not the slot list. What they do in it is written into copies of their saves (test\game\HandPlay.cs).

if ($Play) {
    if ($Hidden) { 'NOT STARTED: nobody can play what nobody sees, so not -Play and -Hidden together'; exit 2 }
    if (Test-Path -LiteralPath $savesChanged) { "NOT STARTED: $(Get-Content -LiteralPath $savesChanged)"; exit 1 }
    $missing = @(@("$root\ShipCoop.dll", "$root\ShipCoop.Tests.dll") + @(if ($Play -eq 'crew') { "$root\test\obj\FakePeer.exe" }) | Where-Object { -not (Test-Path -LiteralPath $_) })
    if ($missing) { "NOT STARTED: run build.ps1 first, no $($missing -join ' and no ')"; exit 2 }
    # A run of ours beside others closes by itself as soon as somebody uses the PC, and then puts everything back.
    $giveUp = (Get-Date).AddMinutes(3 * $Scale); $told = $false
    if ($OnlyCheck -and (Get-OtherRun)) { 'It would wait: a test run of ours is under way in the game, and closes by itself when somebody uses the PC'; exit 2 }
    while (Get-OtherRun) {
        if ((Get-Date) -ge $giveUp) { 'NOT STARTED: a test run of ours is still under way in the game. Try again when it has closed'; exit 2 }
        if (-not $told) { $told = $true; 'A test run of ours is under way in the game. It closes by itself when you use the PC, so this waits for it' }
        Start-Sleep -Seconds 1
    }
    if (Get-Process $GameProcess -ErrorAction SilentlyContinue) { 'NOT STARTED: the game is open already. Close it, and then start this again'; exit 2 }
    Restore-Killed
    if ($OnlyCheck) { "It would start: the version to test, SHA-256 $($mine.Substring(0, 12)), with copies of your saves$(if ($Play -eq 'crew') { ' and a stand-in player' })"; exit 0 }
    'Copying your saves and settings'
    $main = Split-Path (git -C $root rev-parse --path-format=absolute --git-common-dir)
    $copy = "$main\local\owner-saves-$(Get-Date -Format 'yyyy-MM-dd-HHmmss')"
    $said = @(& powershell -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -KeepSaves $copy -Game $Game -GameProcess $GameProcess -PlayerFolder $PlayerFolder)
    if ($LASTEXITCODE) { 'NOT STARTED, as your saves could not be copied:'; $said; exit 1 }
    $said | Where-Object { $_ -match '^(Copied|Since)' }
    Enter-Game "play-$Play"
    $wrong = @(); $notes = @(); $itself = $null; $mineToo = 'ShipCoop\values.txt', 'config\local.shipcoop.cfg'   # what they set in F8 is there again the next time
    try {
        New-Item -ItemType Directory -Force "$mods\career" | Out-Null
        Get-ChildItem -LiteralPath "$copy\Saves" | Where-Object Name -ne 'steam_autocloud.vdf' | Copy-Item -Destination "$mods\career" -Recurse -Force
        foreach ($file in $mineToo) { if (Test-Path -LiteralPath "$keeps\play\$file") { Copy-Item -LiteralPath "$keeps\play\$file" "$Game\BepInEx\$file" -Force } }
        # First the DLL and then the plan, as in run-local.ps1: a plan without it does nothing.
        Copy-Item "$root\ShipCoop.Tests.dll" $mods -Force
        [IO.File]::WriteAllLines("$mods\autotest.txt", [string[]]@('role=play', "with=$Play", "port=$Port", 'code=LOCALTEST'))
        # The stand-in has to be of the same game and the same mod as this one.
        $id = { param($file) powershell -NoProfile -Command "[Reflection.Assembly]::ReflectionOnlyLoad([IO.File]::ReadAllBytes('$file')).ManifestModule.ModuleVersionId.ToString('N')" }
        $peer = $null; $next = Get-Date; $came = 0; $told = $false
        if ($Play -eq 'crew') {
            $as = @('join', $Port, 'LOCALTEST', (& $id "$Game\Shipbreaker_Data\Managed\BBI.Unity.Game.dll"), [regex]::Match([IO.File]::ReadAllText("$root\src\Plugin.cs"), 'Version = "([^"]+)"').Groups[1].Value, (& $id "$root\ShipCoop.dll"), 'Test-Dummy', '-', 0)
            $env:SHIPCOOP_HURTS = '1'; $env:SHIPCOOP_CREW = '1'   # and it is ready for the next shift when they are
        }
        if (-not $Launcher) { $Launcher = (Get-ItemProperty 'HKCU:\Software\Valve\Steam').SteamExe }
        $began = Get-Date
        & "$root\..\tools\own-temp.ps1" -Outside { & $Launcher -applaunch 1161580 }   # why: test\run-local.ps1, where it does the same
        Say "Starting the game with $(($installed.Said -split "`n")[0] -replace '^Installed ', ''). Leave this window open: it puts everything back when you close the game"
        while (-not $itself -and ((Get-Date) - $began).TotalMinutes -lt 5 * $Scale) { Start-Sleep -Milliseconds 500; $itself = Get-Process $GameProcess -ErrorAction SilentlyContinue | Where-Object { $_.StartTime -ge $began } | Select-Object -First 1 }
        if (-not $itself) { $wrong += 'the game did not start. Is Steam open?' }
        else {
            [void]$itself.Handle   # or Windows forgets what it ended with
            Set-Open $out 720      # and not whose process it is, as whoever finds that closes it
            # It joins when they are at the main menu, and has gone when that session ends. Then another one waits for the next.
            while (-not $itself.WaitForExit(1000)) {
                if ($Play -ne 'crew' -or ($peer -and -not $peer.HasExited) -or (Get-Date) -lt $next) { continue }
                $next = (Get-Date).AddSeconds(5); $came++
                # An error in here would end the watching, and with it the way back, while they play.
                try { $peer = Start-Process "$root\test\obj\FakePeer.exe" -ArgumentList $as -WorkingDirectory "$root\test\obj" -RedirectStandardOutput "$out\stand-in-$came.txt" -WindowStyle Hidden -PassThru }
                catch { if (-not $told) { $told = $true; Say "The stand-in couldn't start, and this tries again every 5 s: $_" } }
            }
            Say "The game has closed, and ended $(Get-Ending $itself)"
        }
    }
    catch { $wrong += "this script failed: $_" }
    finally {
        # Whatever goes wrong with one of these, the player's own build has to come back. Nothing is said in here: after Ctrl+C that would end it.
        if ($Play -eq 'crew') { try { Stop-Peers } catch { $notes += "The stand-in could not be closed: $_" } }
        foreach ($file in $mineToo) { try { if ($itself -and (Test-Path -LiteralPath "$Game\BepInEx\$file")) { New-Item -ItemType Directory -Force (Split-Path "$keeps\play\$file") | Out-Null; Copy-Item -LiteralPath "$Game\BepInEx\$file" "$keeps\play\$file" -Force } } catch { $notes += "What you set in F8 isn't there again the next time ($file): $_" } }
        Remove-Item "$mods\autotest.txt", "$mods\ShipCoop.Tests.dll" -ErrorAction SilentlyContinue   # a plan that is left behind changes the next start
        foreach ($log in "$PlayerFolder\Player.log", "$Game\BepInEx\LogOutput.log") { try { Get-Item -LiteralPath $log -ErrorAction SilentlyContinue | Where-Object LastWriteTime -ge $began | Copy-Item -Destination $out } catch { $notes += "Not copied: $_" } }
        try { $changes = @(Skip-Options @(Get-OwnChanges)); if ($changes) { $wrong += Stop-ForSaves 'The version to test' $changes $out } } catch { $wrong += "looking at your saves: $_" }
        try { $wrong += @(Restore-Before $out) } catch { $wrong += "putting everything back: $_" }
        if (Test-Path -LiteralPath $open) { Set-Open $out $(if (Get-Process $GameProcess -ErrorAction SilentlyContinue) { 720 } else { 0 }) }   # still open after Ctrl+C: it goes on writing
    }
    $notes | ForEach-Object { Say $_ }
    if ($optionsKept) { Say "What you changed in the game's own options stays, as those are your own" }
    if ($wrong) { Say 'NOT AS IT SHOULD BE:'; $wrong | ForEach-Object { "  $_" }; exit 1 }
    Say 'Everything is back as it was, and your own saves are untouched'
    "The game's log and what else it left: $out"
    exit 0
}

# ---- Which runs

# Not a parameter that has to be there: PowerShell would ask for it, and wait for an answer that never comes.
$names = @($Piece | ForEach-Object { $_ -split ',' } | Where-Object { $_ } | ForEach-Object { $_.Trim().ToUpper() } | Select-Object -Unique)   # with powershell -File, E,L arrives as one text
$known = @($pieces.Keys | Sort-Object)
if (-not $names -and $List) { $names = $known }
if (-not $names -and $PutBack) { Restore-Killed; exit $(if (Test-Path -LiteralPath $savesChanged) { 1 } else { 0 }) }
if (-not $names) { "NOT STARTED: which piece? They are $($known -join ', '), and -List says what each does"; exit 2 }
$unknown = @($names | Where-Object { $_ -notin $known })
if ($unknown) { "NOT STARTED: there is no piece $($unknown -join ' or '). They are $($known -join ', ')"; exit 2 }
$runs = @($names | ForEach-Object { $pieces[$_] })
$wanted = @($Only | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$unknown = @($wanted | Where-Object { $_ -notin @($runs | ForEach-Object { "$($_.Run)" }) })
if ($unknown) { "NOT STARTED: piece $($names -join ', ') has no run $($unknown -join ' or '). It has $(($runs | ForEach-Object { $_.Run }) -join ', ')"; exit 2 }
if ($wanted) { $runs = @($runs | Where-Object { "$($_.Run)" -in $wanted }) }

if (-not $List) { Restore-Killed }
if ($PutBack) { exit $(if (Test-Path -LiteralPath $savesChanged) { 1 } else { 0 }) }
if (-not $List -and (Test-Path -LiteralPath $savesChanged)) { "NOT STARTED: $(Get-Content -LiteralPath $savesChanged)"; exit 1 }

# Only a plugin and a folder of its own, and nothing that the game has already: that would be the player's.
if ($OtherMod) {
    $from = "$OtherMod\BepInEx"; $inside = @(Get-ChildItem -LiteralPath $from -ErrorAction SilentlyContinue)
    $beside = @(@(Get-ChildItem -LiteralPath "$from\plugins" -ErrorAction SilentlyContinue) | ForEach-Object { [pscustomobject]@{ From = $_.FullName; To = "$Game\BepInEx\plugins\$($_.Name)" } }) + @($inside | Where-Object Name -ne 'plugins' | ForEach-Object { [pscustomobject]@{ From = $_.FullName; To = "$Game\BepInEx\$($_.Name)" } })
    if (-not ($beside.To -match '\\plugins\\[^\\]+\.dll$')) { "NOT STARTED: there is no BepInEx\plugins\<a mod>.dll in $OtherMod"; exit 2 }
    if ($there = @(Get-Theirs)) { "NOT STARTED: $there"; exit 2 }
}

# Other values, on purpose. They come from a copy with its content in its name, so that -Continue tells such a run from one without them, and
# from one with others.
if ($Values) {
    if (-not (Test-Path -LiteralPath $Values -PathType Leaf) -or "$(Get-Content -LiteralPath $Values -TotalCount 1)" -notmatch '^ShipCoop values') { "NOT STARTED: there are no values in $Values"; exit 2 }
    $with = "$keeps\values-$((Get-FileHash -LiteralPath $Values).Hash.Substring(0, 8)).txt"
    New-Item -ItemType Directory -Force $keeps | Out-Null; Copy-Item -LiteralPath $Values $with
    $runs = @($runs | ForEach-Object { $its = $_.Clone(); $its.Args = "$($its.Args) -Values `"$with`""; $its })
}

# The runs that weren't cut short, one line for each time. For -Continue a run is made when it came to its end with this build and these tests,
# whatever it found, and what it records is there. One without that after two tries is left alone.
$madeFile = "$keeps\made.csv"
function Get-AllTries { if (Test-Path -LiteralPath $madeFile) { Import-Csv $madeFile } }   # there is none before the first one
function Get-Tries($run) { Get-AllTries | Where-Object { $_.Run -eq "$($run.Run)" -and $_.Build -eq $both -and $_.Args -eq $run.Args } }
function Test-Made($run) { [bool](Get-Tries $run | Where-Object { $_.Result -eq 'DONE' }) -and (-not $run.Keep -or (Test-Kept $run.Keep)) }
if ($Continue) {
    $all = $runs.Count
    $runs = @($runs | Where-Object { -not (Test-Made $_) })
    $hopeless = @($runs | Where-Object { @(Get-Tries $_).Count -ge 2 })
    if ($hopeless) { "Left alone, as this build tried it twice and has no whole result: run $(($hopeless | ForEach-Object { $_.Run }) -join ', '). Again: -Only" }
    $runs = @($runs | Where-Object { $_ -notin $hopeless })
    if (-not $runs) { "Nothing is left to do: this build has made $($all - $hopeless.Count) of these $all runs"; exit 0 }
}
function Get-Need($some) { [Math]::Round(($some | ForEach-Object { $_.Least + $pause / 60 / $Scale } | Measure-Object -Sum).Sum * $Scale + $spare, 1) }
if ($List) {
    foreach ($p in $names) {
        $some = @($runs | Where-Object { $_.Piece -eq $p }); if (-not $some) { continue }
        $some | ForEach-Object { "$p  run $($_.Run)  $($_.Least) to $($_.Most) minutes  run-local.ps1 $($_.Args)$(if ($_.Ship) { "  plays $($_.Ship)$(if ($_.Or) { " or $($_.Or)" })" })$(if ($_.Keep) { "  keeps $($_.Keep)" })$(if ($_.Beside) { '  also beside others' })" }
        "$p  starts with at least $(Get-Need $some) minutes of the gap"
    }
    if ($names.Count -gt 1) { "All of it, in one gap: $(Get-Need $runs) minutes" }
    exit 0
}

# ---- Before anything is touched

$missing = @("$root\ShipCoop.dll", "$root\ShipCoop.Tests.dll", "$root\test\obj\FakePeer.exe") | Where-Object { -not (Test-Path -LiteralPath $_) }
if ($missing) { "NOT STARTED: run build.ps1 first, no $($missing -join ' and no ')"; exit 2 }
if (-not $Continue -and $runs[0].Ship -and -not (Test-Kept (Get-Ship $runs[0]))) { "NOT STARTED: run $($runs[0].Run) plays the ship that $($recordedBy[$runs[0].Ship]) records, and there is none in $keeps\$($runs[0].Ship)"; exit 2 }
if (-not $Continue -and $runs[0].Ship -and ($not = Get-Unreadable (Get-Ship $runs[0]))) { "NOT STARTED: run $($runs[0].Run) plays what $($recordedBy[(Get-Ship $runs[0])]) recorded, and this build can't read that any more: $not. So that one comes first"; exit 2 }

# Another mod's first start does what its plan.txt says, deletes that as it begins, and closes the game when it is done, whatever run that is. So the
# run for it comes before all others, and none of them starts while there is a plan.
function Get-OtherReason($run) {
    if (-not $OtherMod) { if ($run.OtherMod) { 'it needs another mod: -OtherMod <folder of its unpacked zip>' }; return }
    $plan = [bool]($beside | Where-Object { Test-Path -LiteralPath "$(if ($out -and -not $run.First) { $_.To } else { $_.From })\plan.txt" })
    if ($run.First) { if (-not $plan) { "the other mod in $OtherMod has had its first start, as there is no plan.txt any more" } }
    elseif ($plan -and ($out -or -not ($runs | Where-Object { $_.First }))) { "the other mod's first start comes before it. When a run has made that: -OtherMod <that run's folder>\with" }
}
$cant = @($runs | Where-Object { Get-OtherReason $_ })
if ($cant -and (-not $Continue -or $cant.Count -eq $runs.Count)) { 'NOT STARTED:'; $cant | ForEach-Object { "  run $($_.Run): $(Get-OtherReason $_)" }; exit 2 }

# Why a run can't be made now, though the PC is ours. Nothing: it can. $waits: the recordings that a run of this list still has to make.
$waits = @{}
function Get-NotHidden($run) { if ($Hidden -and $run.Args -match '-Role close') { 'it opens the game as a player does, and then the game holds the mouse. So it can''t be hidden' } }
function Get-Reason($run) {
    $needs = $run.Least * $Scale + $spare
    if ($other = Get-OtherReason $run) { $other }
    elseif ($why = Get-NotHidden $run) { $why }
    elseif ($withOthers -and -not $run.Beside) { 'it needs the whole PC, and this is a place beside others' }
    elseif ($Continue -and $left -lt $needs) { "it needs $([Math]::Ceiling($needs)) minutes, and $([Math]::Floor([Math]::Max(0, $left))) are left" }
    elseif ($run.Ship -and $waits[(Get-Ship $run)]) { "$($recordedBy[$run.Ship]) comes first" }
    elseif ($run.Ship -and -not (Test-Kept (Get-Ship $run))) { "$($recordedBy[$run.Ship]) left no ship" }
    elseif ($run.Ship -and ($not = Get-Unreadable (Get-Ship $run))) { "$($recordedBy[(Get-Ship $run)]) left no ship that this build can read: $not" }
}
$before = Get-Item -LiteralPath $savesBefore -ErrorAction SilentlyContinue
$noCopy = if (-not $before -or $before.LastWriteTime -lt (Get-Date).AddHours(-12)) { "there is no copy of the player's saves from the last 12 hours to compare with. First: test\game-run.ps1 -KeepSaves <new folder in local\ of the main folder>" }

# From here on something is written only for the moment. What comes before, -End and -PutBack too, works without it.
$ownTemp = & "$root\..\tools\own-temp.ps1"
try {

# This script once more, inside a place in the modpack's line. Its tool keeps that place until a file is there or the minutes are over, and
# takes it back by itself when it is killed. It doesn't give one while a Minecraft client is open.
# As long as somebody uses the PC it asks for none, or others would wait for a place in which nothing happens. When they come back
# later, the script inside ends, with everything put back, and this waits again and asks for another place, for the runs that are left.
if ($Place) {
    $some = @($runs | Where-Object { $_.Beside }); $alone = @($runs | Where-Object { -not $_.Beside } | ForEach-Object { $_.Run })
    $trouble = @(if (-not $SlotTool) { 'this PC has no list of who uses it that could keep a place for us (git config mtb.slotList). Leave -Place out' }; if ($noCopy) { $noCopy }; if ($alone -and (-not $Continue -or -not $some)) { "run $($alone -join ', ') needs the whole PC, and a place is beside others" })
    # Beside others everything takes longer, and one of them may have to be played again. A minute more, as the line gives the end of a place in whole minutes: a place of 6 was over 58 s early, and 225 got no second try for want of 3 s (26 December 2026).
    $minutes = if ($some) { [int][Math]::Ceiling((Get-Need $some) + 0.5 * $Scale * ($some | ForEach-Object { $_.Least } | Measure-Object -Sum).Sum + $Scale * ($some | ForEach-Object { $_.Least } | Measure-Object -Maximum).Maximum + $Scale) } else { 0 }
    if ($minutes -gt $longest) { if ($Continue) { $minutes = $longest } else { $trouble += "it needs a place of $minutes minutes, and the longest is $longest. With -Continue it makes what fits" } }
    $wait = [Math]::Min(240.0, ($Until - (Get-Date)).TotalMinutes - (Get-Need $some[0]))
    if ($wait -lt 0) { $trouble += "the game has to be closed by $($Until.ToString('HH:mm')), and this needs longer" }
    if ($trouble) { 'NOT STARTED:'; $trouble | ForEach-Object { "  $_" }; exit 2 }
    $what = "$BesideWords, run $(($some | ForEach-Object { $_.Run }) -join ', ')"
    $lastStart = (Get-Date).AddMinutes($wait); $code = 2; $had = @(Get-AllTries).Count; $asked = Get-Date
    if ($OnlyCheck) {
        # What the script inside the place will say about each run. A recording that a run of this list makes first will be there by then.
        $left = $minutes; $comes = @{}
        $not = @(foreach ($run in $some) {
            $reason = if (-not $run.Ship -or -not $comes[(Get-Ship $run)]) { Get-Reason $run }
            if ($reason) { "  run $($run.Run): $reason" }
            if ($run.Keep) { if ($reason) { $waits[$run.Keep] = $true } else { $comes[$run.Keep] = $true } }
        })
        if ($not.Count -eq $some.Count) { 'NOT STARTED:'; $not; exit 2 }
        "It would ask for a place of $minutes minutes and $PlaceGB GB: $what"; if ($not) { 'But not all of them could be made:'; $not }
        exit 0
    }
    # One session at a time. Windows gives it back when a script is killed, and then says so to the next one, who has it all the same.
    $turn = New-Object Threading.Mutex $false, "ShipCoop-place-$GameProcess"
    function Wait-ForOurTurn([double]$seconds) { try { $turn.WaitOne([int](1000 * $seconds)) } catch [Threading.AbandonedMutexException] { $true } }
    if (-not (Wait-ForOurTurn 0)) {
        "$(Get-Date -Format 'HH:mm:ss')  Another session makes its runs beside others, so this waits for its end"
        if (-not (Wait-ForOurTurn ([Math]::Max(0, ($lastStart - (Get-Date)).TotalSeconds)))) { 'NOT STARTED: another session was making its runs all that time'; exit 2 }
    }
    try { do {
    $told = $false
    while (-not $Hidden -and ($free = (Get-LastUse $UsedFile).AddMinutes($nobody)) -gt (Get-Date) -and $free -le $lastStart) {
        if (-not $told) { $told = $true; "$(Get-Date -Format 'HH:mm:ss')  Somebody uses the PC$(Get-FilmWords $UsedFile), so this waits until nobody has for $nobody minutes" }
        Start-Sleep -Milliseconds ([int][Math]::Min(10000, [Math]::Max(100, ($free - (Get-Date)).TotalMilliseconds)))
    }
    if ($free -gt $lastStart) { "$(if ($code -eq 2) { 'NOT STARTED' } else { 'ENDED' }): somebody uses the PC, and it gets too late to wait for them"; break }
    $said = "$env:TEMP\place-$PID"; $wait = [int][Math]::Floor([Math]::Max(0, ($lastStart - (Get-Date)).TotalMinutes))
    $holder = Start-Process node "`"$SlotTool`" place --what `"$what`" --minutes $minutes --memory $PlaceGB --wait $wait" -RedirectStandardOutput "$said.txt" -RedirectStandardError "$said-errors.txt" -WindowStyle Hidden -PassThru
    [void]$holder.Handle; $file = ''
    try {
        "$(Get-Date -Format 'HH:mm:ss')  Asked for a place of $minutes minutes and $PlaceGB GB beside others, and waits for it in the line for at most $wait minutes"
        while (-not $file -and -not $holder.WaitForExit(1000)) { $file = [regex]::Match("$(Get-Content "$said.txt" -Raw -ErrorAction SilentlyContinue)", 'PLACE HELD (?s:.*)create ([^\r\n]+)\)').Groups[1].Value }
        if ($file) {
            "$(Get-Date -Format 'HH:mm:ss')  The place is ours"
            $given = @{}; foreach ($name in $PSBoundParameters.Keys | Where-Object { $_ -ne 'Place' }) { $given[$name] = $PSBoundParameters[$name] }
            if (-not $Continue) { $given.Only = @($some | ForEach-Object { $_.Run }) }
            if ($OtherMod) { $given.OtherMod = $OtherMod }
            $rest = foreach ($name in $given.Keys) {
                $value = $given[$name]
                if ($value -is [switch]) { if ($value) { "-$name" }; continue }
                "-$name"
                if ($value -is [datetime]) { $value.ToString('yyyy-MM-dd HH:mm:ss') } elseif ($value -is [array]) { $value -join ',' } else { [string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0}', $value) }
            }
            & powershell -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath @rest
            $code = $LASTEXITCODE
        }
        else { "$(if ($code -eq 2) { 'NOT STARTED' } else { 'ENDED' }): there was no place for it"; Get-Content "$said.txt", "$said-errors.txt" -ErrorAction SilentlyContinue | Select-Object -Last 5 | ForEach-Object { "  $_" } }
    }
    finally {
        # Its own way first, as it then also says so. Without the file it still waits in the line, and nothing is lost by ending it.
        if ($file) { [IO.File]::WriteAllText($file, '') }
        if (-not $holder.WaitForExit($(if ($file) { 15000 } else { 0 }))) { Stop-Process -Id $holder.Id -Force -ErrorAction SilentlyContinue; [void]$holder.WaitForExit(5000) }
        Remove-Item "$said.txt", "$said-errors.txt" -ErrorAction SilentlyContinue
        if ($file) { "$(Get-Date -Format 'HH:mm:ss')  The place is given back" }
    }
    if ($code -eq 4) {
        $done = @(Get-AllTries | Select-Object -Skip $had | ForEach-Object { $_.Run })
        $some = @($some | Where-Object { "$($_.Run)" -notin $done }); $what = "$BesideWords, run $(($some | ForEach-Object { $_.Run }) -join ', ')"
        if (-not $some) { $code = if ($alone) { 3 } else { 0 } }
        # Another mod goes on as it was, with what it has made. Only its first start begins anew.
        elseif ($OtherMod -and -not $some[0].First -and ($its = Get-Item "$keeps\*\with" | Where-Object LastWriteTime -ge $asked | Sort-Object LastWriteTime | Select-Object -Last 1)) { $OtherMod = $its.FullName }
    }
    } while ($code -eq 4 -and $file) }
    finally { $turn.ReleaseMutex() }
    if ($code -eq 0 -and (Get-ChildItem "$keeps\*\failed.txt" | Where-Object LastWriteTime -ge $asked)) { $code = 5 }   # in a place before the last one
    exit $(if ($code -eq 4) { 3 } else { $code })
}

if ($Hidden) { . "$PSScriptRoot\hidden.ps1" }
$slots = Get-Slots $SlotTool -Seconds $patience
if ($SlotTool -and -not $slots) { "NOT STARTED: can't tell whether the PC is free, as the modpack's slot list couldn't be read for $patience seconds: $SlotTool"; exit 2 }
$withOthers = Test-Beside $slots
if ($withOthers -and -not $PSBoundParameters.ContainsKey('NeedGB')) { $NeedGB = $tool.NeedGB = 6 }   # its place already keeps memory for it, and this looks once more
# One of the modpack's hidden Minecraft clients wants the graphics card for itself, and is over by itself. So a run waits for it as long as it still fits.
function Wait-ForClients([double]$minutes) {
    $told = $false
    while ($withOthers) {
        $clients = @(Get-HiddenClients $HeavyNames)
        if (-not $clients) { if ($told) { Say 'It is gone, going on' }; return }
        if ((Get-Left (Get-Slots $SlotTool -Seconds $patience)) -lt $minutes + 0.5) { return }   # what comes next says why it doesn't start
        if (-not $told) { $told = $true; Say "Waiting for the end of $($clients -join '; ')" }
        Start-Sleep -Seconds 5
    }
}
$left = Get-Left $slots
$ends = $SlotTool -or $Until -lt [datetime]::MaxValue   # or nothing does, and there are no minutes to speak of
$need = if ($Continue) { 0 } else { Get-Need $runs }
if ($withOthers -and -not $OnlyCheck) { Wait-ForClients ([Math]::Max($need, $runs[0].Least * $Scale + $spare)); $left = Get-Left (Get-Slots $SlotTool -Seconds $patience) }
$trouble = @(Get-Trouble $need)
if (-not $Continue) { $trouble += @($runs | Where-Object { $withOthers -and -not $_.Beside } | ForEach-Object { "run $($_.Run): $(Get-Reason $_)" }) }
elseif (-not $trouble) {
    $can = $false; $why = @()
    foreach ($run in $runs) { $reason = Get-Reason $run; if (-not $reason) { $can = $true; break }; $why += "run $($run.Run): $reason"; if ($run.Keep) { $waits[$run.Keep] = $true } }
    if (-not $can) { $trouble = $why }
    $waits.Clear()
}
if (-not $Continue) { $trouble += @($runs | ForEach-Object { if ($why = Get-NotHidden $_) { "run $($_.Run): $why" } }) }
if ($Hidden -and -not (Test-OwnRegistry)) { $trouble += $notOwnRegistry }
if ($noCopy) { $trouble += $noCopy }
if ($trouble) { 'NOT STARTED:'; $trouble | ForEach-Object { "  $_" }; exit $(if ($trouble -match $inUse) { 4 } else { 2 }) }
$changes = @(Get-OwnChanges)
if ($changes) { "NOT STARTED: $(if ($OnlyCheck) { "the player's own saves or settings changed: $($changes -join '; ')" } else { Stop-ForSaves 'Before the first run' $changes })"; exit 1 }
if ($OnlyCheck) { "It would start: $(if ($ends) { "$([Math]::Floor($left)) minutes are left, and " })$(if ($Continue) { "all $($runs.Count) runs need" } else { 'it needs' }) $([Math]::Ceiling((Get-Need $runs)))"; exit 0 }

if (-not $Sound) { . "$PSScriptRoot\silent.ps1" }   # only here, as it is compiled each time
Enter-Game ($names -join '')

$made = 0; $last = $null; $again = $false; $better = @(); $worse = @(); $failed = @(); $silence = $null; $wrong = @(); $playing = $false; $away = $false; $byHand = $false; $looked = $true; $watch = $null; $theirs = $false   # is a run of ours under way, and were the player's saves looked at after it?
try {
    foreach ($o in $beside) { Copy-Item -LiteralPath $o.From $o.To -Recurse }
    # Harmony then writes each patch in the game's log, whatever the mod says itself. So two builds can be compared.
    $loader = "$Game\BepInEx\config\BepInEx.cfg"
    if (Test-Path -LiteralPath $loader) { [IO.File]::WriteAllText($loader, ([IO.File]::ReadAllText($loader) -replace '(?m)^LogChannels = [^\r\n]*', 'LogChannels = Warn, Error, Info')) }
    Say "$(if ($names.Count -eq 1) { 'Piece' } else { 'Pieces' }) $($names -join ', ') $(if (-not $ends) { 'starts' } else { "$(if ($Continue) { 'with' } else { 'starts with' }) $([Math]::Floor($left)) minutes left" })$(if ($withOthers) { ', beside others' })$(if ($Continue) { ", $($runs.Count) of $all runs to make" }). $(($installed.Said -split "`n")[0])"
    foreach ($run in $runs | ForEach-Object { $_, $_ }) {   # each stands there twice, and the second time is only for one that failed beside others
        $n = $run.Run
        $second = [object]::ReferenceEquals($run, $last); $last = $run
        if ($second -and -not $again) { continue }
        $again = $false
        $reason = Get-Reason $run
        if ($reason) { if ($second -or -not $Continue -or $reason -match 'left no ship') { Say "Run $n skipped: $reason" }; if ($run.Keep) { $waits[$run.Keep] = $true }; continue }
        if ($began) { Start-Sleep -Milliseconds ([int](1000 * $pause)) }
        # From the run before. What the player had is kept, and comes back at the end.
        foreach ($b in $besides) { if (Test-Path "$mods\$b") { Remove-Item "$mods\$b" -Recurse } }
        if ($run.Ship) {
            New-Item -ItemType Directory -Force $ships | Out-Null
            Get-ChildItem $ships -File | Remove-Item
            $plays = Get-Ship $run
            Copy-Item "$keeps\$plays\*" $ships -Exclude $besides
            foreach ($b in $besides) { if (Test-Path "$keeps\$plays\$b") { Copy-Item "$keeps\$plays\$b" $mods -Recurse } }
        }
        Wait-ForClients ($run.Least * $Scale + $spare)
        Wait-ForMemory ($run.Least * $Scale + $spare) "Run $n"
        $trouble = @(Get-Trouble ($run.Least * $Scale + $spare))
        if ((Get-Hash "$root\ShipCoop.dll") -ne $mine) { $trouble += 'ShipCoop.dll in this folder is not the one from the start any more' }
        elseif ("$mine $(Get-Hash "$root\ShipCoop.Tests.dll")" -ne $both) { $trouble += 'ShipCoop.Tests.dll in this folder is not the one from the start any more' }
        if ($trouble) { $away = [bool]($trouble -match $inUse); Say "Run $n and what follows skipped: $($trouble -join '; ')"; break }
        if ($run.Keep) { foreach ($f in $run.Keep, "$($run.Keep).txt") { if (Test-Path "$keeps\$f") { Remove-Item "$keeps\$f" -Recurse } } }   # or a run that fails would leave the ship from before to the next one
        $minutes = [Math]::Round([Math]::Min($run.Most * $Scale, (Get-Left (Get-Slots $SlotTool -Seconds $patience)) - $spare), 2)
        if ($minutes -lt $run.Least * $Scale * 0.9) { Say "Run $n and what follows skipped: the gap has just closed"; break }
        if ($second -and $run.First) { foreach ($o in $beside) { if (Test-Path -LiteralPath $o.To) { Move-Other $o.To "$out\first-$n\with" }; Copy-Item -LiteralPath $o.From $o.To -Recurse } }   # it had one, so it gets another
        $began = Get-Date
        $plain = $run.Args -match '-Role close' -and $run.Args -notmatch '-Warned'
        $writes = if ($run.Args -match '-Ships|-Check') { 60 } else { 30 }; $ourGame = 0   # AutoTest gives up after 50 minutes with those, half a minute before we do in a run of the story, and after 15 at most with the rest
        Set-Open $out $writes
        $stop = "$out\stop"; Remove-Item -LiteralPath "$stop-ours" -ErrorAction SilentlyContinue
        # In a process of its own: with its errors redirected in here, one harmless line from Steam would end this script.
        $line = "-NoProfile -ExecutionPolicy Bypass -File `"$PSScriptRoot\run-local.ps1`" $($run.Args) -Minutes $($minutes.ToString([Globalization.CultureInfo]::InvariantCulture)) -Port $Port -PlayerFolder `"$PlayerFolder`" -StopFile `"$stop`" -Game `"$Game`" -GameProcess $GameProcess"
        if ($Launcher) { $line += " -Launcher `"$Launcher`"" }
        if ($Hidden) { $line += ' -Hidden' }
        Say "Run ${n}$(if ($second) { ' once more' }): $($run.Args)$(if ($run.Or -and $plays -eq $run.Or) { ", on $plays" }), at most $minutes minutes"
        $playing = $true; $looked = $false; $used = [long]0; $reserved = [long]0
        if (-not $Sound) { $silence = New-Object Silence $GameProcess, $began }
        if ($Hidden) { $watch = New-Object HiddenWatch $GameProcess, $began, "$stop-ours" }
        $child = Start-Process powershell $line -RedirectStandardOutput "$out\run-$n.txt" -RedirectStandardError "$out\run-$n-errors.txt" -WindowStyle Hidden -PassThru
        [void]$child.Handle   # or its exit code is lost
        $asked = Get-Date; $closed = 0; $silent = $null; $itself = $null
        while (-not $child.WaitForExit(1000)) {
            Stop-Asked
            if (-not $itself) {
                $itself = Get-Process $GameProcess -ErrorAction SilentlyContinue | Where-Object { $_.StartTime -ge $began -and (-not $watch -or $_.Id -eq $watch.Ours) } | Select-Object -First 1
                if ($itself) { [void]$itself.Handle }   # opened while it runs, or Windows forgets what it ended with
            }
            if (((Get-Date) - $began).TotalMinutes -gt $minutes + 1 + $spare) { Say "Run $n hangs, so it is stopped from here"; Stop-Process -Id $child.Id; $child.WaitForExit(); Close-OurGame; Stop-Peers; break }
            # Beside others nobody keeps the PC free for us, so whoever comes back to it has it at once. A hidden run isn't in their way: only their game ends it (the owner, 2026-12-29).
            if ($withOthers -and -not $Hidden -and -not $away -and (Get-LastUse $UsedFile) -gt $began) { $away = $true; if (-not (Test-Path -LiteralPath $stop)) { Say "Somebody uses the PC$(Get-FilmWords $UsedFile), so our game closes"; New-Item $stop | Out-Null } }
            if (((Get-Date) - $asked).TotalSeconds -lt 10) { continue }
            $asked = Get-Date
            Get-Process $GameProcess -ErrorAction SilentlyContinue | ForEach-Object { if ($_.StartTime -ge $began -and (-not $watch -or $_.Id -eq $watch.Ours)) { $ourGame = $_.Id }; $used = [Math]::Max($used, $_.PeakWorkingSet64); $reserved = [Math]::Max($reserved, $_.PeakPagedMemorySize64) }
            try { Set-Open $out $writes $ourGame } catch { }   # still here. It can fail once, while somebody reads it
            # Somebody else in a slot counts at once. That only our gap is gone has to be there twice in a row: when the modpack's
            # tool gets an empty list of processes, it calls every slot free. And a list that can't be read has $patience seconds.
            $slots = Get-Slots $SlotTool
            $trouble = @(if (-not $SlotTool) { } elseif ($withOthers) { Get-BesideTrouble $slots } else { Get-SlotTrouble $slots -InGap })
            if (-not $SlotTool) { }   # nobody keeps a gap that could close
            elseif ($slots) { $silent = $null; $closed = if ($trouble -match '^(modpack server or build: (?!waiting (?:for|as) )|not beside this: )') { 2 } elseif ($trouble) { $closed + 1 } else { 0 } }
            elseif (-not $silent) { $silent = $asked }
            $others = @(Get-OtherGames $HeavyNames $HeavyGB $SteamApps -Beside:$withOthers)
            if (Test-Path -LiteralPath $stop) { continue }
            if ($others) { Say "Someone wants to play, so our game closes: $($others -join '; ')"; New-Item $stop | Out-Null }
            elseif ($silent -and ((Get-Date) - $silent).TotalSeconds -ge $patience) { Say "The slot list couldn't be read for $patience seconds, so the game closes"; New-Item $stop | Out-Null }
            elseif ($closed -ge 2) { Say "The gap closed, so the game closes too: $($trouble -join '; ')"; New-Item $stop | Out-Null }
        }
        $text = [string](Use-Held { Get-Content "$out\run-$n.txt" -Raw })
        # Its word about the saves comes at its end. Without it, its game and its players can still be there, and could still write.
        $whole = $text -match 'own saves are unchanged: (True|False)'
        if (-not $whole) { Close-OurGame; Stop-Peers }
        $ending = Get-Ending $itself
        $seen = if ($watch) { $watch.End() }; Stop-Asked; $watch = $null   # in this order, as the watch looks once more at its end
        if ($seen) { $text += "`r`n$seen"; Say "Run ${n}, $seen" }
        if ($byHand) { } elseif ($byHand = Test-ClosedByHand $text $itself) { Say "STOPPED BY THE OWNER: somebody closed the game's window in run $n, so nothing more starts" }
        $heard = if ($silence) { $silence.End(); $silence = $null } else { 'left on' }
        if ($heard -cmatch 'MUTED') { Say "Run ${n}, the game's sound: $heard" }
        try { Use-Held { Add-Content -LiteralPath "$out\run-$n.txt" "How the game itself ended: $ending$(if ($byHand) { ', stopped by the owner: somebody closed its window or ended the run' })", "The game's sound: $heard"; if ($seen) { Add-Content -LiteralPath "$out\run-$n.txt" $seen } } } catch { Say "run-$n.txt can't be written to, so how the game ended is only here: $_" }
        $playing = $plain = $false   # its game is closed, so from here on an open one is somebody else's
        Set-Open $out 5
        $changes = @(if ($text -match 'own saves are unchanged: False') { 'run-local.ps1 says that they changed' }) + @(Get-OwnChanges)
        if ($changes) { $wrong += Stop-ForSaves "Run $n" $changes $out }; $looked = $true
        if (-not $whole) { Say "Run ${n}: run-local.ps1 ended without a word about the player's saves, so this run counts as not made$(if (-not $changes) { '. They are as they were at the start of the night' })" }
        $result = if ($whole) { [regex]::Match($text, 'Result: (\w+)').Groups[1].Value }
        Say "Run $n ended after $([Math]::Round(((Get-Date) - $began).TotalMinutes, 1)) minutes$(if ($child.ExitCode) { ", run-local.ps1 with exit code $($child.ExitCode)" }). Result: $result. The game itself ended $ending$(if ($used) { ". The game took $([Math]::Round($used / 1GB, 1)) GB of memory at most, and reserved $([Math]::Round($reserved / 1GB, 1))" })"
        # How fast it was drawn, and beside a hidden one what the last one of the same number was that somebody could see.
        if ($text -match '(FRAMES: [^\r\n]*)') {
            Say "Run ${n}, $($Matches[1])"
            if ($Hidden) {
                $was = Get-ChildItem "$keeps\*\run-$n.txt" | Sort-Object LastWriteTime -Descending | ForEach-Object { $f = $_; [IO.File]::ReadAllText($f.FullName) } | Where-Object { $_ -match 'FRAMES: [^\r\n]*The run is seen' } | Select-Object -First 1
                Say "  $(if ($was -match '(FRAMES: [^\r\n]*)') { "The last one that was seen, $(Split-Path (Split-Path $f.FullName) -Leaf): $($Matches[1])" } else { "Run $n has never written that down while it was seen, so there is nothing to compare it with" })"
            }
        }
        # One that was cut short, or that Steam didn't even start, says nothing about the run. Twice its usual time is enough for one.
        $dead = $text -match 'THE GAME DID NOT START'
        $ours = (Get-Hash $dll) -eq $mine   # or a build changed the DLL just before it was copied
        $counts = $ours -and -not $byHand -and ($result -in 'DONE', 'FAILED' -or -not ($dead -or -not $result -or (Test-Path -LiteralPath $stop) -or $minutes -lt [Math]::Round([Math]::Min($run.Most, 2 * $run.Least) * $Scale, 2)))
        $bad = @(if ($result -ne 'DONE') { "Result: $result" }; $text -split '\r?\n' | Where-Object { (Test-OurError $_) -or ($_ -cmatch '\bFAIL\b' -and -not ($run.Known -and $_ -match $run.Known) -and -not ($run.Miscounts -and (Test-Miscount $_))) } | ForEach-Object { ($_ -replace '^\[[^\]]*\] ', '').Trim() })
        if ($errors = @($text -split '\r?\n' | Where-Object { Test-OurError $_ })) { Say "Run ${n}: $($errors.Count) error(s) of ours in the game's log, so it has failed, whatever its lines say. The first: $($errors[0])" }
        $again = $counts -and $withOthers -and -not $second -and -not $changes -and $bad.Count -gt 0
        if ($again) { $counts = $false; Say "Run $n failed beside others, so it is played once more, and only that time counts. Now it said: $(($bad | Select-Object -First 3) -join ' | ')" }
        elseif ($counts -and $second) { if ($bad) { $worse += $n; Say "Run $n failed the second time too, so that counts: $(($bad | Select-Object -First 3) -join ' | ')" } else { $better += $n } }
        if ($result -in 'DONE', 'FAILED' -and -not $again) { $made++; if ($bad) { $failed += $n; Add-Content "$out\failed.txt" $n -Encoding UTF8 } }
        if ($counts) {
            [pscustomobject]@{ Run = $n; Piece = $run.Piece; Result = $result; Build = $both; Args = $run.Args; When = $began.ToString('yyyy-MM-dd HH:mm'); Folder = Split-Path $out -Leaf } | Export-Csv $madeFile -Append -NoTypeInformation -Encoding UTF8
        }
        # Only a whole one, of a run that came to its end. What it is compared with is written last; -Ships has nothing like that.
        $with = @($besides | Where-Object { Test-Path "$mods\$_" })
        if ($run.Keep -and $ours -and -not $again -and $result -eq 'DONE' -and (Test-Path "$ships\*.level") -and ($with -or $run.Args -match '-Ships ')) {
            New-Item -ItemType Directory -Force "$keeps\$($run.Keep)" | Out-Null
            Copy-Item "$ships\*" "$keeps\$($run.Keep)"
            foreach ($b in $with) { Copy-Item "$mods\$b" "$keeps\$($run.Keep)" -Recurse }
            [IO.File]::WriteAllText("$keeps\$($run.Keep).txt", $both)
        }
        # The next host run deletes this one's ship, and not every run has a name to keep it under.
        $recorded = @(Get-ChildItem $ships -File -ErrorAction SilentlyContinue | Where-Object LastWriteTime -ge $began)
        if ($recorded -and $run.Args -match '-Role host') { New-Item -ItemType Directory -Force "$out\run-$n\ships" | Out-Null; $recorded | Copy-Item -Destination "$out\run-$n\ships" }
        # The next run deletes pictures and results, and overwrites the log.
        Get-Files | Where-Object { -not $kept.ContainsKey($_) } | ForEach-Object { Copy-To $_ "$out\run-$n"; Remove-Item -LiteralPath $_ }
        New-Item -ItemType Directory -Force "$out\run-$n" | Out-Null
        Get-ChildItem "$root\test\obj\recordings" -File -ErrorAction SilentlyContinue | Where-Object LastWriteTime -ge $began | Move-Item -Destination "$out\run-$n"
        Get-Item "$PlayerFolder\Player.log" -ErrorAction SilentlyContinue | Where-Object LastWriteTime -ge $began | Copy-Item -Destination "$out\run-$n"
        # A name that tools\game-results.ps1 doesn't take for a result.
        if ($again) { Get-ChildItem -LiteralPath $out | Where-Object { $_.Name -match "^run-$n(\.txt|-errors\.txt)?$" } | ForEach-Object { $f = $_; Use-Held { Rename-Item -LiteralPath $f.FullName ($f.Name -replace '^run-', 'first-') -ErrorAction Stop } } }
        if ($changes -or $byHand -or (Test-Path -LiteralPath $stop)) { break }
        if ($dead) { Say "Steam doesn't start the game, so what follows is skipped"; break }
        $slots = Get-Slots $SlotTool -Seconds $patience
        if ($SlotTool -and -not $slots) { Say "The slot list couldn't be read for $patience seconds, so what follows is skipped"; break }
        $left = (Get-Left $slots) - $pause / 60
    }
}
catch { $wrong += "this script failed: $_" }
finally {
    try {
        Stop-Peers
        if ($playing) { Close-OurGame }
    } catch { $wrong += "closing the game: $_" }
    if ($watch) { Say $watch.End(); $watch = $null }
    if ($silence) { $heard = $silence.End(); if ($heard -cmatch 'MUTED') { Say "The game's sound: $heard" } }
    if (-not $looked) { try { $changes = @(Get-OwnChanges); if ($changes) { $wrong += Stop-ForSaves "Run $n" $changes $out } } catch { $wrong += "looking at the player's saves: $_" } }
    # Beside a hidden run they have opened the game themselves, with this build still in it. The mod says so there, and closes it before its menu (src\Core\Leftover.cs).
    # So everything goes back as soon as it has closed, and their next start is theirs.
    if ($theirs -and (Get-Process $GameProcess -ErrorAction SilentlyContinue)) {
        Set-Open $out 0; $giveUp = (Get-Date).AddMinutes(10 * $Scale); Say "Theirs is open, with the build of this run in it. Everything is put back when it has closed, and this waits for it until $($giveUp.ToString('HH:mm'))"
        while ((Get-Date) -lt $giveUp -and (Get-Process $GameProcess -ErrorAction SilentlyContinue)) { Start-Sleep -Seconds 1 }
    }
    $wrong += @(Restore-Before $out)
    if (-not $Sound -and ($mute = [Silence]::Stays(10))) { $wrong += "the game is still muted in Windows' volume mixer, on $mute outputs, and the player's own would be too. Lift it there while the game is open, or play one more of our runs" }
    $plain = $false
    if (Test-Path -LiteralPath $open) { Set-Open $out 0 }   # what changes from now on is somebody else's
}
if ($wrong) { Say 'NOT AS IT WAS BEFORE, look at this first:'; $wrong | ForEach-Object { "  $_" } } else { Say "The game is closed. $(Get-End $out)" }
$rest = @($runs | Where-Object { -not (Test-Made $_) } | ForEach-Object { $_.Run })
if ($rest) { Say "Still to make: run $($rest -join ', '). The same with -Continue makes only what is left" }
if ($better) { Say "Only the second time without a FAIL: run $($better -join ', '). What was wrong the first time, beside others: first-<n>.txt" }
if ($worse) { Say "Failed twice: run $($worse -join ', ')" }
if ($once = @($failed | Where-Object { $_ -notin $worse })) { Say "Failed: run $($once -join ', ')" }
"$made of $($runs.Count) runs were made. Everything is in $out"
if ($wrong) { exit 1 }
if ($byHand) { exit 6 }
if ($away) { exit 4 }
if ($Continue -and $rest) { exit 3 }
if ($made -lt $runs.Count -or (Test-Path "$out\stop")) { exit 3 }
if ($failed) { exit 5 }
exit 0
}
finally { & "$root\..\tools\own-temp.ps1" -Back $ownTemp }
