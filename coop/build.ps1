# Builds ShipCoop.dll with the .NET SDK, and runs the offline tests.
# Only reads from the game folder; everything it writes stays next to this script, and for the moment in ..\local\temp. Downloads nothing (nuget.config).
#
#   build.ps1                    compile everything, run every test, then put ShipCoop.dll here
#   build.ps1 -Test              only the tests: all groups at the same time
#   build.ps1 -Test gaps,hits    only these test groups (test\obj\Tests.exe -list names them)
#   build.ps1 -NoTests           only compile, for a quick look in the game. Never for a merge or a release
#
# After compiling, tools\NameCheck.cs looks whether every name in the game's code that the mod patches or reads exists in
# the game that is installed here. A wrong one stops the build. test\PatchTest.cs tries PatchSet and Private<> with the
# game folder's own Harmony, and test\GameTest.cs the finished mod on code of the game itself. So each is a program of its
# own, and runs in a full build only.
#
# It waits while a session of the modpack has the whole PC, while a game is open, and for five minutes after that
# (docs\running-the-game.md). -SlotTool none doesn't look at any of it. -SteamApps and -AfterGame are for tools\test-tools.ps1.
#
# Every .cs file in src\ and its folders goes into the mod, every one in test\game\ into the tests that run in the game
# (ShipCoop.Tests.dll, which players don't get), and every other one in test\ into the offline tests. There is no list to
# keep. What is in src\Core\ knows nothing of the game, so the tests and the stand-in player are built from that
# (test\NoGame.props). What the projects have in common is in Directory.Build.props.
param([string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Hardspace Shipbreaker',
      [switch]$Test, [Parameter(Position = 0)][string[]]$Groups = @(), [switch]$NoTests, [string]$SlotTool, [string]$SteamApps, [double]$AfterGame = 5)
$ErrorActionPreference = 'Stop'
if ($Test -and $NoTests) { throw '-Test and -NoTests contradict each other' }
if ($Groups -and -not $Test) { throw "Unknown argument: $Groups. To run some test groups: build.ps1 -Test $($Groups -join ',')" }
$Groups = @($Groups | ForEach-Object { $_ -split ',' } | Where-Object { $_ })   # with powershell -File, a,b arrives as one text
$ownTemp = & "$PSScriptRoot\..\tools\own-temp.ps1"
try {
$managed = Join-Path $Game 'Shipbreaker_Data\Managed'
$core = Join-Path $Game 'BepInEx\core'
$obj = Join-Path $PSScriptRoot 'test\obj'
. "$PSScriptRoot\tools\quiet-pc.ps1"
if (-not $SlotTool) { $SlotTool = $SlotToolHere }
if (-not $SteamApps) { $SteamApps = $SteamGames }
$dll, $tests = 'ShipCoop.dll', 'ShipCoop.Tests.dll' | ForEach-Object { Join-Path $PSScriptRoot $_ }

# Any warning stops the build. Everything is compiled anew each time, so what comes out is always about the source as it is.
function Invoke-Compiler([string]$what, [string]$project) {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'The build needs the .NET 10 SDK: winget install Microsoft.DotNet.SDK.10' }
    # The SDK sends Microsoft how it is used, and looks for updates of its parts, unless it is told not to.
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = $env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = $env:DOTNET_NOLOGO = '1'
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = $env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
    $said = dotnet build (Join-Path $PSScriptRoot $project) --configuration Release --no-incremental -nodeReuse:false -verbosity:quiet "-property:Game=$Game"
    if ($LASTEXITCODE) {
        # Each mistake once, with the file as it is named here. Something else went wrong when there are none.
        $wrong = @($said -match '\berror\b' | ForEach-Object { ($_ -replace ' \[[^\]]+\]\s*$', '').Trim().Replace("$PSScriptRoot\", '') } | Select-Object -Unique)
        if ($wrong) { $wrong | Out-Host } else { $said | Out-Host }
        throw "$what did not compile"
    }
}

# Runs in the game take the DLL and the stand-in player from here, each run anew (test\game-run.ps1).
$inUse = Join-Path $Game 'BepInEx\ShipCoop-open.txt'
if ((Test-Path -LiteralPath $inUse) -and "$(@(Get-Content -LiteralPath $inUse)[1])".StartsWith("$PSScriptRoot\local\game-run\", 'OrdinalIgnoreCase')) { throw "Runs in the game are under way with this folder's DLL, so it stays as it is. If they were killed: test\game-run.ps1 -PutBack" }
# A build that fails leaves no DLL, so an old one can't be taken for the new one. Also not one that is stopped while it waits.
if (-not $Test) { $dll, $tests | Where-Object { Test-Path $_ } | Remove-Item }
Wait-ForTurn $SlotTool $Game -SteamApps $SteamApps -AfterGame $AfterGame
if ($Test) { Invoke-Compiler 'Tests' 'test\Tests.csproj' }
else {
    if (-not (Test-Path $managed)) { throw "The game isn't in $Game (pass -Game)" }
    Invoke-Compiler 'ShipCoop' 'ShipCoop.slnx'
    foreach ($one in 'ShipCoop.dll', 'ShipCoop.Tests.dll') {
        & "$obj\NameCheck.exe" "$obj\$one" $managed $core | Out-Host
        if ($LASTEXITCODE) { throw "$one names something in the game that is not there, or the check of the names failed" }
    }
}

if (-not $NoTests) {
    if (-not $Test) { Wait-ForTurn $SlotTool $Game -SteamApps $SteamApps -AfterGame $AfterGame }   # again, as someone may have got it since
    # The programs that need the game's files run beside the others.
    $beside = if (-not $Test) {
        foreach ($one in @{ File = 'PatchTest'; Args = "`"$core`"" }, @{ File = 'GameTest'; Args = "`"$managed`" `"$core`" `"$obj\ShipCoop.dll`"" }, @{ File = 'BankTest'; Args = "`"$Game\Shipbreaker_Data`" `"$obj\ShipCoop.dll`"" }) {
            $start = New-Object Diagnostics.ProcessStartInfo "$obj\$($one.File).exe", $one.Args
            $start.UseShellExecute = $false; $start.RedirectStandardOutput = $true
            [Diagnostics.Process]::Start($start)
        }
    }
    & "$obj\Tests.exe" $Groups | Out-Host
    $failed = $LASTEXITCODE
    foreach ($one in $beside) {
        $one.StandardOutput.ReadToEnd().TrimEnd() | Out-Host
        $one.WaitForExit()
        if ($one.ExitCode) { $failed = 1 }
    }
    if ($failed) { throw 'The offline tests failed' }
}
if ($Test) { return }
Copy-Item "$obj\ShipCoop.Tests.dll" $tests; Copy-Item "$obj\ShipCoop.dll" $dll   # the mod last: when it is there, both are
"Built $dll from $(@(Get-ChildItem (Join-Path $PSScriptRoot 'src') -Recurse -File -Filter *.cs).Count) files$(if ($NoTests) { ', NOT TESTED' })"
}
finally { & "$PSScriptRoot\..\tools\own-temp.ps1" -Back $ownTemp }
