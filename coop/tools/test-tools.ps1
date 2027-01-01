# Proves that the tools fail when they should: copies this folder's files to throwaway repositories, breaks one thing in
# each, and looks for the right complaint. Changes nothing here or in the game. Run it after a change to build.ps1 or to
# anything in tools\ or .githooks\.
# Always as a process of its own (powershell -File): called from inside another script, part run stops at once, as its cases
# (GetNewClosure) only see what is at the very top. In such a case $PWD stays the folder where it was written, so take $(Get-Location).
#
#   tools\test-tools.ps1                 everything
#   tools\test-tools.ps1 -Only deploy    one part: check, build, deploy, release or run
#   tools\test-tools.ps1 -Only run -Named 'beside|place'    of the cases that need a folder of their own only those with that in their name:
#                                        enough after a small change that only they can notice
#   tools\test-tools.ps1 -AtOnce 2       fewer programs side by side than four, when others need the PC
#   tools\test-tools.ps1 -SlotTool none  inside a build slot of ours. Neither this nor what it starts looks at the slot list then. It
#                                        has to be so: somebody who takes the whole PC waits for our slot, and we would wait for them
param([ValidateSet('', 'check', 'build', 'deploy', 'release', 'run')][string]$Only = '', [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Hardspace Shipbreaker',
      [int]$AtOnce = 4, [string]$SlotTool = '', [string]$Named = '', [double]$CaseMinutes = 0)   # -CaseMinutes: a case that takes longer hangs. It is ended, and counts as wrong
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$repo = Split-Path $root -Parent
$ownTemp = & "$repo\tools\own-temp.ps1"
try {
$temp = "$env:TEMP\t$PID"   # short, as whole copies of the repository go in there, and Windows' limit for a path is 260 characters
$script:wrong = 0
$script:right = 0
function Assert([bool]$ok, [string]$name, [string]$said = '') {
    if ($ok) { $script:right++; "ok    $name" } else { $script:wrong++; "WRONG $name"; if ($said) { $said -split "`n" | Select-Object -Last 25 | ForEach-Object { "        | $_" } } }
}

# ---- Throwaway repositories, and commands that run in them at the same time

$script:cases = 0
$script:waiting = New-Object Collections.Generic.Queue[object]
$script:running = @()
function Invoke-Git { $ErrorActionPreference = 'Continue'; & git -c user.name=test -c user.email=test@example.com -c core.safecrlf=false @args 2>&1 | Out-Null; if ($LASTEXITCODE) { throw "git $args failed" } }
# $spoil runs in the copy. Afterwards everything is staged, and committed unless -Staged.
function Add-Case([string]$name, [scriptblock]$spoil, [string]$command, [int]$exit, [string]$says, [switch]$Staged, [switch]$Loose) {
    if ($Named -and $name -notmatch $Named) { return }
    $folder = Join-Path $temp ('c' + $script:cases++)
    Copy-Item -LiteralPath $copy $folder -Recurse
    Push-Location "$folder\coop"
    try {
        & $spoil
        if (-not $Loose) { Invoke-Git add -A -f; if (-not $Staged) { Invoke-Git commit -q --no-verify --allow-empty -m case } }
    } finally { Pop-Location }
    # Through a file and cmd, as only that catches everything a script prints.
    [IO.File]::WriteAllText("$folder.ps1", "$command`nexit `$LASTEXITCODE")
    $script:waiting.Enqueue([pscustomobject]@{ Name = $name; Folder = $folder; Exit = $exit; Says = $says; Process = $null })
    Step-Cases
}
. "$PSScriptRoot\quiet-pc.ps1"
if (-not $SlotTool) { $SlotTool = $SlotToolHere }
if (-not $CaseMinutes) { $CaseMinutes = if ($SlotTool -and $SlotTool -eq $SlotToolHere) { 1e6 } else { 10 } }   # with the list, a build in a case may wait for hours, and rightly
$script:looked = [DateTime]::MinValue
# Reports the cases that are done, and starts the next ones. Called often, so that they run while others are prepared.
# Four at once, as the PC has 8 cores and other sessions work on it too.
function Step-Cases {
    foreach ($case in @($script:running | Where-Object { -not $_.Process.HasExited -and ([DateTime]::Now - $_.Process.StartTime).TotalMinutes -gt $CaseMinutes })) {
        Assert $false $case.Name "still not done after $CaseMinutes minutes, so it was ended. It said:`n$(Get-Content "$($case.Folder).txt" -Raw -ErrorAction SilentlyContinue)"
        cmd /c "taskkill /pid $($case.Process.Id) /t /f >nul 2>&1"; [void]$case.Process.WaitForExit(10000)   # with all that it started
        $script:running = @($script:running | Where-Object { $_ -ne $case })
    }
    foreach ($case in @($script:running | Where-Object { $_.Process.HasExited })) {
        $said = [IO.File]::ReadAllText("$($case.Folder).txt")
        $code = $case.Process.ExitCode
        Assert (($code -eq $case.Exit) -and ($said -match $case.Says)) $case.Name "exit code $code instead of $($case.Exit), or doesn't say '$($case.Says)':`n$said"
        if ($case.Name -eq 'the deploy proofs' -and $code -eq 0) { $said -split '\r?\n' | Where-Object { $_ } | ForEach-Object { "      $_" } }
        $script:running = @($script:running | Where-Object { $_ -ne $case })
    }
    while ($script:waiting.Count -and $script:running.Count -lt $AtOnce) {
        if (([DateTime]::Now - $script:looked).TotalSeconds -gt 10) { Wait-ForTurn $SlotTool; $script:looked = [DateTime]::Now }   # what already runs goes on
        $case = $script:waiting.Dequeue()
        $start = New-Object Diagnostics.ProcessStartInfo('cmd.exe', "/c powershell -NoProfile -ExecutionPolicy Bypass -File `"$($case.Folder).ps1`" > `"$($case.Folder).txt`" 2>&1")
        $start.WorkingDirectory = "$($case.Folder)\coop"; $start.UseShellExecute = $false; $start.CreateNoWindow = $true
        $case.Process = [Diagnostics.Process]::Start($start)
        $script:running += $case
    }
}
function Edit-File([string]$file, [string]$old, [string]$new) {
    $path = Join-Path (Get-Location).Path $file
    $text = [IO.File]::ReadAllText($path)
    if (-not $text.Contains($old)) { throw "test-tools.ps1 is out of date: no '$old' in $file" }
    $at = $text.IndexOf($old)
    [IO.File]::WriteAllText($path, $text.Substring(0, $at) + $new + $text.Substring($at + $old.Length))
}
function Add-Text([string]$file, [string]$text) {
    $path = Join-Path (Get-Location).Path $file
    New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null
    [IO.File]::AppendAllText($path, $text)
}
function Remove-List { & git config --local --unset-all mtb.slotList; $global:LASTEXITCODE = 0 }   # the copy is then like a clone on any other PC. 5 means that it had none
function Get-Both { (Get-FileHash ShipCoop.dll, ShipCoop.Tests.dll | ForEach-Object { $_.Hash }) -join ' ' }   # as game-run.ps1 writes down what made a run
function Add-Bytes([string]$file, [byte[]]$bytes) { Add-Text $file ''; [IO.File]::WriteAllBytes((Join-Path (Get-Location).Path $file), $bytes) }

try {
    $copy = Join-Path $temp 'clean'; $clean = "$copy\coop"
    New-Item -ItemType Directory $copy | Out-Null
    foreach ($f in git -C $repo -c core.quotePath=false ls-files -co --exclude-standard) {
        $from = Join-Path $repo $f
        if (-not (Test-Path -LiteralPath $from)) { continue }   # deleted, not committed yet
        $to = Join-Path $copy $f
        New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
        Copy-Item -LiteralPath $from $to
    }
    Push-Location $clean
    try {
        Invoke-Git init -q -b main $copy
        # What a clone's own settings say about its PC. The copies have none by themselves, and the builds in the cases have to wait for others too.
        if ($SlotTool) { Invoke-Git config --local mtb.slotList $SlotTool }
        foreach ($n in $GameNames) { if ($n) { Invoke-Git config --local --add mtb.gameName $n } }
        Invoke-Git add -A; Invoke-Git commit -q -m clean } finally { Pop-Location }

    $quick = '..\tools\check.ps1 -Quick'
    # For what scripts write only for the moment. TEMP leads to a folder that isn't there, so a script that writes in it after all makes it, or stops.
    # A PowerShell that starts makes it too, before the first line of its script. So these call theirs without another one.
    $theirs = @'
$at = Split-Path $PWD; $tool = "$at\tools\own-temp.ps1"; $all = "$at\local\temp"; $env:MTB_TEMP = ''; $env:TEMP = $env:TMP = "$at\theirs"
function Get-Left { "theirs $(Test-Path "$at\theirs"), ours: $((Get-ChildItem $all -ErrorAction SilentlyContinue).Name -join ' ')." }

'@
    $version = [regex]::Match([IO.File]::ReadAllText("$root\src\Plugin.cs"), 'const string Version = "([^"]+)"').Groups[1].Value
    $protocol = [regex]::Match([IO.File]::ReadAllText("$root\src\Core\Protocol.cs"), 'const int Protocol = (\d+)').Groups[1].Value

    # The long ones first. The deploy proofs come one after another, so they run beside the others in a process of their own.
    if (-not $Only) { Add-Case 'the deploy proofs' { } "& '$PSCommandPath' -Only deploy -AtOnce 1 -SlotTool '$SlotTool'" 0 'proofs hold' }
    if ($Only -in '', 'release') {
        $packed = (@('BepInEx/plugins/ShipCoop.dll', 'README.md') + (Get-ChildItem -LiteralPath "$root\tools\release" -File).Name | Sort-Object) -join '|'
        $pushed = { Invoke-Git remote add origin (Split-Path (Get-Location).Path) }   # each copy is its own GitHub, so what is committed on main there is pushed as well
        Add-Case 'a release has the texts and the DLL, with version and build' $pushed (".\tools\release.ps1 -Game '$Game'; Add-Type -AssemblyName System.IO.Compression.FileSystem; `$f = Get-Item dist\*.zip; `$z = [IO.Compression.ZipFile]::OpenRead(`$f.FullName); (`$z.Entries.FullName | Sort-Object) -join '|'; " +
            "`$t = (New-Object IO.StreamReader(`$z.GetEntry('START HERE.txt').Open())).ReadToEnd(); `$b = & .\tools\build-id.ps1 ShipCoop.dll; if (`$f.Name -ne ('MandatoryTeamBuilding-$version-' + `$b + '-for-friends.zip') -or -not `$t.StartsWith('Mandatory Team Building $version (build ' + `$b + ')') -or `$t -match '[{}]') { exit 5 }; exit 0") 0 ([regex]::Escape($packed))
        Add-Case 'texts written for another version stop a release' { & $pushed; Edit-File 'tools\release\START HERE.txt' "{written for $version}" '{written for 0.1}' } '.\tools\release.ps1' 1 'START HERE\.txt is for another version'
        Add-Case 'a failed check stops a release' { & $pushed; Add-Text 'docs\new.md' '[a](gone.md)' } ".\tools\release.ps1 -Game C:\none; if (Test-Path dist) { exit 5 }" 1 'The check failed, so there is no release'
        $refused = ".\tools\release.ps1 -Game '$Game'; if (Test-Path dist, ShipCoop.dll) { exit 5 }"   # and nothing was built for it
        Add-Case 'a release of another branch is refused' { & $pushed; Invoke-Git checkout -q -b another } $refused 1 'This is [0-9a-f]{7}, and main on GitHub is [0-9a-f]{7}\. What people play is only made from main'
        Add-Case 'and so is one of main that isn''t pushed yet' { Invoke-Git remote add origin $copy } $refused 1 'This is [0-9a-f]{7}, and main on GitHub is [0-9a-f]{7}\. What people play is only made from main'
        Add-Case 'and any, when GitHub doesn''t answer' { Invoke-Git remote add origin "$PWD\nothing" } $refused 1 'GitHub didn''t say which commit main is, so there is no release'
    }

    if ($Only -in '', 'run') {
        # test\game-run.ps1 without the game: a made-up game folder, and one program that stands for the game, for Steam and for
        # the other player, by the name it has. Its names aren't the real ones, as other sessions look for those.
        $stand = Join-Path $temp 'Stand.exe'
        [IO.File]::WriteAllText("$temp\Stand.cs", @'
using System; using System.Diagnostics; using System.IO; using System.Linq; using System.Threading; using System.Windows.Forms;
// A window that can be closed from outside, like the game's, and that nobody sees.
class Window : Form {
    public Window() { StartPosition = FormStartPosition.Manual; Location = new System.Drawing.Point(-5000, -5000); }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000080; return p; } }
}
class P {
    static void Fault() { Environment.Exit(unchecked((int)0xC0000409)); }
    // Another mod's first start: it does what its plan says, and then closes the game, also in the middle of a test of ours.
    static bool OtherPlan(string here, string mod, string does) {
        var other = Path.Combine(mod, "ShipBuilder"); var todo = Path.Combine(other, "plan.txt");
        if (!File.Exists(Path.Combine(mod, "plugins\\ShipBuilder.dll")) || !File.Exists(todo)) return false;
        File.Delete(todo); File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(other, "pictures")).FullName, "a.png"), "a piece");
        var once = Path.Combine(here, "other-plan.txt"); var stuck = does == "its other mod doesn't finish" || (does == "its other mod doesn't finish at first" && !File.Exists(once)); File.WriteAllText(once, "");
        File.WriteAllText(Path.Combine(other, "result.txt"), stuck ? "pictures" : "pictures\r\nPLAN DONE\r\n"); Thread.Sleep(3000); return true;
    }
    // Opened as a player does it, with no test to make: until its window is closed.
    static void AsPlayer(string here, string mod, string folder, string does) {
        var loads = File.Exists(Path.Combine(here, "winhttp.dll"));
        File.WriteAllText(Path.Combine(folder, "played.txt"), (loads ? "with BepInEx" : "without BepInEx") + (File.Exists(Path.Combine(mod, "plugins\\ShipCoop.dll")) ? ", with our mod" : ", without our mod") + (File.Exists(Path.Combine(folder, "ShipCoop.Tests.dll")) ? " and its tests" : ""));
        var logs = Directory.CreateDirectory(Path.Combine(here, "Logs\\Log_" + DateTime.Now.Ticks)).FullName;
        var log = new StreamWriter(new FileStream(Path.Combine(logs, "output.log"), FileMode.Create, FileAccess.Write, FileShare.Read)) { AutoFlush = true };   // open as long as the game is, like the game's
        // A test's build that was left in the game, by the line that the mod looks for: it says so instead of going on.
        var open = Path.Combine(mod, "ShipCoop-open.txt");
        if (does != "says nothing of a test's build" && File.Exists(open) && File.ReadAllLines(open).Any(x => x.StartsWith("put back: "))) {
            var title = File.ReadAllText(Path.Combine(here, "..\\src\\Core\\Leftover.cs")).Split(new[] { "Title = \"" }, 2, StringSplitOptions.None)[1].Split('"')[0];
            Application.Run(new Window { Text = title }); return;
        }
        // What the mod says of itself, in BepInEx's log.
        try {
            var build = System.Reflection.Assembly.ReflectionOnlyLoad(File.ReadAllBytes(Path.Combine(mod, "plugins\\ShipCoop.dll"))).ManifestModule.ModuleVersionId.ToString("N").Substring(0, 8);
            var version = File.ReadAllText(Path.Combine(here, "..\\src\\Plugin.cs")).Split(new[] { "const string Version = \"" }, 2, StringSplitOptions.None)[1].Split('"')[0];
            File.WriteAllText(Path.Combine(mod, "LogOutput.log"), "17:26:01 Version " + version + ", build " + build + "\r\n17:26:02 Patched 5 of 5 places in the game's code\r\n");
        } catch (Exception) { }   // no mod, or the one from before, which is only a text here
        if (does != "never shows its menu") log.WriteLine("17:26:06.701 [Unity] [Info]: [FrontEndAutoNavigator] Creating singleton instance...");
        if (OtherPlan(here, mod, does)) return;
        Application.Run(new Window());
        if (loads && does == "ends with a fault when BepInEx is there") Fault();
    }
    [STAThread] static void Main(string[] a) {
        var file = Process.GetCurrentProcess().MainModule.FileName; var name = Path.GetFileNameWithoutExtension(file); var here = Path.GetDirectoryName(file);
        if (name == "FakePeer") {
            // Whether a recording can be read: one with these words can't.
            if (a[0] == "reads") { if (Directory.GetFiles(a[1], "*.changes").Any(x => File.ReadAllText(x) == "an old one")) { Console.WriteLine("156 of 156 Crew (Message has extra data)"); Environment.Exit(1); } return; }
            if (a[0] == "join" && a[7] != "-" && Directory.Exists(a[7])) foreach (var x in new[] { "level", "parts", "changes" }) File.WriteAllText(Path.Combine(a[7], "00." + x), "a ship");
            // For somebody who plays by hand: it goes when a session ends, and another one has to come.
            if (Environment.GetEnvironmentVariable("SHIPCOOP_HURTS") == "1") { File.AppendAllText("..\\..\\hurts.txt", a[0] + " as " + a[6] + " with " + a[2] + " and " + a.Length + ". "); Thread.Sleep(File.ReadAllText("..\\..\\hurts.txt").Length < 60 ? 2000 : 180000); return; }
            var breaks = Environment.GetEnvironmentVariable("SHIPCOOP_FAILS"); if (!string.IsNullOrEmpty(breaks)) File.AppendAllText("breaks.txt", "the " + a[0] + " got " + breaks + ". ");
            if (Environment.GetEnvironmentVariable("SHIPCOOP_STAY") == "1") File.AppendAllText("stays.txt", "the " + a[0] + " waits for them once. ");
            if (Environment.GetEnvironmentVariable("SHIPCOOP_FROMHAB") == "1") File.AppendAllText("stays.txt", "the " + a[0] + " comes home to its Hab first. ");
            if (a[0] == "host") File.WriteAllText("host-has.txt", Directory.GetFiles(a[7], "*.level").Length + " ship, compared with " + File.ReadAllText(Environment.GetEnvironmentVariable("SHIPCOOP_SHIP")));
            var to = Environment.GetEnvironmentVariable("SHIPCOOP_RECORD");
            if (!string.IsNullOrEmpty(to)) { Directory.CreateDirectory(Path.GetDirectoryName(to)); File.WriteAllText(to.Replace("{me}", "1"), "recorded"); }
            // What another player says when somebody dies, as run 238 reads it.
            var heard = File.Exists("..\\..\\game\\does.txt") && File.ReadAllText("..\\..\\game\\does.txt") == "the other player misses a death" ? 1 : 2;
            for (var life = 1; life <= heard; life++) Console.WriteLine("player 0 died, life " + life + " in shift 1, by nobody, of Air, 0.05 s before this was heard, by the clock here");
            Thread.Sleep(180000); return;
        }
        var does = File.ReadAllText(Path.Combine(here, "does.txt"));
        if (name == "Steam") {
            if (does == "never starts") return;
            if (does == "starts late") Thread.Sleep(14000);
            Process.Start(Directory.GetFiles(here, "ShipCoopTest*.exe")[0]);
            if (does != "somebody holds what the run says") return;
            // Until 3 seconds after its end. It reads there itself, so it knows when that is.
            var said = new DirectoryInfo(Path.Combine(here, "..\\local\\game-run")).GetFiles("run-1.txt", SearchOption.AllDirectories).Last().FullName;
            using (var held = new StreamReader(new FileStream(said, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))) {
                var text = ""; for (var i = 0; i < 1200 && !text.Contains("own saves are unchanged"); i++) { Thread.Sleep(50); text += held.ReadToEnd(); }
                Thread.Sleep(3000);
            }
            return;
        }
        if (does == "the player plays" || name.StartsWith("Client")) Thread.Sleep(a.Length > 2 ? int.Parse(a[2]) * 1000 : 60000);
        if (name.StartsWith("Client")) { if (does == "plays beside a client, and gets another mod") File.WriteAllText(Path.Combine(here, "BepInEx\\plugins\\ShipBuilder.dll"), "the player's"); return; }
        File.WriteAllText(Path.Combine(here, "temp.txt"), Path.GetTempPath());
        var mod = Path.Combine(here, "BepInEx"); var folder = Path.Combine(mod, "ShipCoop");
        // Like the mod: a plan does nothing without the tests' DLL. So every rehearsal of a test that ends with DONE shows that it was there.
        if (!File.Exists(Path.Combine(folder, "autotest.txt")) || !File.Exists(Path.Combine(folder, "ShipCoop.Tests.dll"))) { AsPlayer(here, mod, folder, does); return; }
        var plan = File.ReadAllLines(Path.Combine(folder, "autotest.txt"));
        if (OtherPlan(here, mod, does)) return;
        if (does == "starts late") Thread.Sleep(180000);
        File.Delete(Path.Combine(folder, "autotest.txt"));
        // The game has a window. Hidden, it is on another desktop, and beside every screen in any case. This one can also hold the mouse, in all but the last
        // column of the last screen, so that whoever is there doesn't feel it.
        if (plan.Contains("hidden=1")) {
            var shows = new Thread(() => Application.Run(new Window())); shows.SetApartmentState(ApartmentState.STA); shows.IsBackground = true; shows.Start();
            if (does == "holds the mouse") { var all = SystemInformation.VirtualScreen; for (var i = 0; i < 20; i++) { Cursor.Clip = new System.Drawing.Rectangle(all.X, all.Y, all.Width - 1, all.Height); Thread.Sleep(100); } Cursor.Clip = System.Drawing.Rectangle.Empty; }
            if (does == "is ended by hand") Thread.Sleep(180000);
        }
        var found = string.Join(" ", new[] { "career", "career-counted.txt", "ship-host.txt" }.Where(f => File.Exists(Path.Combine(folder, f)) || Directory.Exists(Path.Combine(folder, f))));
        found = "had " + (found == "" ? "nothing" : found) + (File.ReadAllText(Path.Combine(mod, "config\\BepInEx.cfg")).Contains("LogChannels = Warn, Error, Info") ? ", patches in the log" : "") + (File.ReadAllText(Path.Combine(mod, "config\\local.shipcoop.cfg")).Contains("SkipIntro = true") ? ", without videos" : ", with videos");
        if (does == "changes the player's settings") File.AppendAllText(Path.Combine(mod, "config\\local.shipcoop.cfg"), "a new setting");   // the mod doesn't, in a test
        File.WriteAllText(Path.Combine(folder, "checklist.txt"), "ticked by a test"); File.Delete(Path.Combine(folder, "reports\\old.txt"));
        // Like the game on a first start, when its videos aren't skipped: a page that waits for an answer.
        if (plan.Contains("career=1") && !File.ReadAllText(Path.Combine(mod, "config\\local.shipcoop.cfg")).Contains("SkipIntro = true")) Thread.Sleep(180000);
        if (does == "damages the kept DLL") File.WriteAllText(Path.Combine(mod, "ShipCoop-deploy\\previous.dll"), "damaged");
        var starts = Path.Combine(here, "starts.txt"); File.AppendAllText(starts, "x");
        if ((does == "somebody comes in the second run" && File.ReadAllText(starts) == "xx") || (does == "says FAIL twice, and then somebody comes" && File.ReadAllText(starts) == "xxx")) { Thread.Sleep(3000); File.SetLastWriteTime(Path.Combine(here, "..\\used.txt"), DateTime.Now); Thread.Sleep(180000); }
        if (does == "somebody starts a film") { Thread.Sleep(3000); File.WriteAllText(Path.Combine(here, "..\\used.txt.film"), ""); Thread.Sleep(180000); }
        if (does == "crashes") { Thread.Sleep(5000); Environment.Exit(unchecked((int)0xC0000005)); }   // later than run-local.ps1 looks for it
        // They need the PC: the window closed as anybody closes one, which the game writes down, and ended in the Task Manager.
        if (does == "somebody closes its window") { Thread.Sleep(5000); File.WriteAllText(Path.Combine(here, "..\\own\\Player.log"), "[Audio] [Info]: Shutting down Wwise.\r\n"); Fault(); }
        if (does == "somebody ends it in the Task Manager") { Thread.Sleep(5000); Environment.Exit(1); }
        // The player's own things, which nothing of ours may touch.
        var own = Path.Combine(here, "..\\own\\");
        if (does.Contains("changes the saves")) File.WriteAllText(own + "Saves\\Profiles\\me.lpw", "a shift more");
        if (does.Contains("changes the options")) File.WriteAllText(own + "user_config.ini", "louder");
        if (does.Contains("changes the kept pay")) File.WriteAllText(own + "Ship Co-op kept pay.txt", "paid");
        if (does.Contains("changes what Steam keeps")) File.WriteAllText(own + "Saves\\steam_autocloud.vdf", "synced again");
        if (does.Contains("loses the list")) File.Delete(Path.Combine(mod, "ShipCoop-saves-before.csv"));
        if (does == "builds meanwhile") File.AppendAllText(Path.Combine(here, "..\\ShipCoop.dll"), "another build");
        if (does == "builds the tests meanwhile") File.AppendAllText(Path.Combine(here, "..\\ShipCoop.Tests.dll"), "another build");
        if (does == "takes much memory") { System.Runtime.InteropServices.Marshal.AllocHGlobal(new IntPtr(2500L << 20)); Thread.Sleep(20000); }   // reserved, never used. Long enough to be looked at
        // A person plays: they use the mouse, watch a film meanwhile, and change something in F8. Longer than any time limit of a run here.
        if (plan.Contains("role=play")) {
            var career = Path.Combine(folder, "career\\Profiles\\me.lpw"); var values = Path.Combine(folder, "values.txt"); var config = Path.Combine(mod, "config\\local.shipcoop.cfg");
            File.AppendAllText(Path.Combine(here, "..\\seen.txt"), "The copy: " + File.ReadAllText(career) + "; values: " + (File.Exists(values) ? File.ReadAllText(values) : "none") + "; settings: " + File.ReadAllText(config) + "; " + (new FileInfo(Path.Combine(mod, "plugins\\ShipCoop.dll")).Length > 100 ? "the new build" : "the old build") + ". ");
            File.WriteAllText(career, "a shift more in the copy"); File.WriteAllText(values, "theirs"); File.WriteAllText(config, "their gore");
            File.WriteAllText(Path.Combine(here, "..\\used.txt.film"), ""); File.SetLastWriteTime(Path.Combine(here, "..\\used.txt"), DateTime.Now);
            Thread.Sleep(does.StartsWith("hangs") ? 180000 : 15000); return;
        }
        Thread.Sleep(does == "plays for a while" ? 45000 : does == "hangs as the host" ? (plan.Contains("role=host") ? 180000 : 5000) : does.StartsWith("hangs") ? 180000 : 5000);
        if (plan.Contains("role=host") && (plan.Contains("share=a") || plan.Contains("share=3") || plan.Contains("share=R"))) File.WriteAllText(Path.Combine(folder, "ship-host.txt"), "run 1");
        File.WriteAllText(Path.Combine(folder, "found.txt"), found);
        if (plan.Contains("career=1") && plan.Contains("role=host")) File.WriteAllText(Path.Combine(folder, "career-counted.txt"), "14 parts");
        if (plan.Contains("career=1")) { Directory.CreateDirectory(Path.Combine(folder, "career\\Ships")); File.WriteAllText(Path.Combine(folder, "career\\Ships\\x.ship"), "x"); File.WriteAllText(Path.Combine(folder, "settings.txt"), File.ReadAllText(Path.Combine(mod, "config\\local.shipcoop.cfg")) == "settings" ? "back while the game still ran" : "still changed"); }
        if (plan.Contains("record=1")) { Directory.CreateDirectory(Path.Combine(folder, "recordings")); File.WriteAllText(Path.Combine(folder, "recordings\\me.csv"), "recorded"); }
        if (plan.Contains("role=limp")) File.WriteAllText(Path.Combine(folder, "bodies-limp-death-3.png"), "one's own legs");
        if (plan.Contains("role=wounds")) File.WriteAllText(Path.Combine(folder, "bodies-wound-own-stump.png"), "an arm that ends");
        if (plan.Contains("role=suffering")) File.WriteAllText(Path.Combine(folder, "bodies-suffering-four-on-fire.png"), "four in flames");
        if (plan.Contains("role=smoke")) File.WriteAllText(Path.Combine(folder, "bodies-suffering-dead-smoke.png"), "grey smoke");
        if (plan.Contains("role=bodies")) File.WriteAllText(Path.Combine(folder, "bodies-pose-standing.png"), "four suits");
        if (plan.Contains("share=3")) File.WriteAllText(Path.Combine(folder, "bodies-living-legs.png"), "both legs off");
        if (plan.Contains("share=5")) File.WriteAllText(Path.Combine(folder, "bodies-living-past.png"), "the beam on them");
        if (plan.Contains("share=6")) File.WriteAllText(Path.Combine(folder, "bodies-reticle-grapple.png"), "red on them");
        if (plan.Contains("share=8")) File.WriteAllText(Path.Combine(folder, "bodies-hand-holds.png"), "a hand on them");
        if (plan.Contains("share=7")) File.WriteAllText(Path.Combine(folder, "away-window.png"), "still playing");
        if (plan.Contains("away=1")) File.WriteAllText(Path.Combine(folder, "away-end-menu.png"), "the end screen");
        if (plan.Contains("board=1")) File.WriteAllText(Path.Combine(folder, "board-line.png"), "the line on the board");
        if (plan.Contains("leaving=1")) File.WriteAllText(Path.Combine(folder, plan.Contains("role=join") ? "leaving-guest-door.png" : "leaving-end-question.png"), "the way out");
        // What another mod keeps has to be there in the next run too.
        if (plan.Any(l => l.StartsWith("builder="))) {
            var theirs = Path.Combine(mod, "ShipBuilder\\my ships"); Directory.CreateDirectory(theirs);
            File.WriteAllText(Path.Combine(folder, "builder.txt"), (File.Exists(Path.Combine(mod, "plugins\\ShipBuilder.dll")) ? "there" : "gone") + " with " + Directory.GetFiles(Path.Combine(mod, "ShipBuilder"), "*.png", SearchOption.AllDirectories).Length + " picture and " + Directory.GetFiles(theirs).Length + " ships");
            if (plan.Contains("builder=save")) File.WriteAllText(Path.Combine(theirs, "one.ship.txt"), "a ship");
        }
        if (plan.Contains("evening=1")) File.WriteAllText(Path.Combine(folder, plan.Contains("role=join") ? "evening-guest-key.png" : "evening-line-key.png"), "the key beside the name");
        if (plan.Contains("share=9")) File.WriteAllText(Path.Combine(folder, "bodies-hull-back-10.png"), "a back at the hull");
        if (plan.Contains("ui=1")) { Directory.CreateDirectory(Path.Combine(folder, "shots")); File.WriteAllText(Path.Combine(folder, "shots\\host-menu-settings.png"), "the sliders"); }
        File.WriteAllText(Path.Combine(folder, "shot-1.png"), "a picture"); File.WriteAllText(Path.Combine(folder, "autotest-result.txt"), does == "fails" ? "FAILED" : "DONE");
        // A line in the game's log, which run-local.ps1 shows. Outside the mod's folder, as what is in there goes away with each run.
        var before = Path.Combine(here, "played-before.txt");
        if (does == "says FAIL" || (does == "says FAIL twice, and then somebody comes" && File.ReadAllText(starts).Length < 3) || does == "says FAIL at first" && !File.Exists(before)) File.WriteAllText(own + "Player.log", "[Info   :Mandatory Team Building] [coop] 5s Something moved RESULT FAIL\r\n");
        else if (does == "passes with an error of ours") File.WriteAllText(own + "Player.log", "[Info   :Mandatory Team Building] [coop] 5s A click RESULT PASS\r\n[Error  :Mandatory Team Building] The page of CO-OP is off\r\n");
        else if (does == "passes with errors that are harmless") File.WriteAllText(own + "Player.log", "[Error  :Mandatory Team Building] Off until the next ship: pings: System.InvalidOperationException: a test asked for this\r\n[Error  : Unity Log] NullReferenceException: ShipCoop is only in its stack\r\n");
        else if (does == "says a FAIL that is known") File.WriteAllText(own + "Player.log", "[Info   :Mandatory Team Building] [coop] 5s Value counted here 1,473,508, by the host 1,475,051 FAIL\r\n[Info   :Mandatory Team Building] [coop] 5s Joined pieces counted here 5 and 3, by the host 6 and 7 FAIL\r\n");
        else if (does == "says that too much value is missing") File.WriteAllText(own + "Player.log", "[Info   :Mandatory Team Building] [coop] 5s Value counted here 1,470,000, by the host 1,475,051 FAIL\r\n");
        else if (does == "says that there is too much value") File.WriteAllText(own + "Player.log", "[Info   :Mandatory Team Building] [coop] 5s Value counted here 1,475,052, by the host 1,475,051 FAIL\r\n");
        else if (does == "says that too many pieces are missing") File.WriteAllText(own + "Player.log", "[Info   :Mandatory Team Building] [coop] 5s Joined pieces counted here 6 and 1, by the host 6 and 6 FAIL\r\n");
        else if (does == "says that nobody counted any") File.WriteAllText(own + "Player.log", "[Info   :Mandatory Team Building] [coop] 5s Joined pieces counted here 0 and 0, by the host 0 and 0 FAIL: the host had none\r\n");
        else if (does.StartsWith("says that the guest counted")) File.WriteAllText(own + "Player.log", "[Info   :Mandatory Team Building] [coop] 5s Joined pieces counted here 6 and 1, by the host " + (does.EndsWith("and the host none") ? "0 and 0 FAIL: the host had none" : "6 and 5 FAIL") + "\r\n");
        else if (does == "says how fast it was drawn") File.WriteAllText(own + "Player.log", "[Info   :Mandatory Team Building] [coop] 5s FRAMES: 100 a second. The run is " + (plan.Contains("hidden=1") ? "hidden" : "seen") + "\r\n");
        else File.Delete(own + "Player.log");
        File.WriteAllText(before, "once");
        File.WriteAllText(Path.Combine(folder, "played.txt"), (new FileInfo(Path.Combine(mod, "plugins\\ShipCoop.dll")).Length > 100 ? "with the new build" : "with the old build") + (plan.Contains("ship=873261597") ? ", that ship" : "") + (plan.Contains("fails=1") ? ", things that break" : "") + (plan.Contains("career=1") && plan.Contains("torn=1") ? ", only a torn suit" : "") + (plan.Contains("kept=hostpay") ? " with the host's pay" : "") + (plan.Contains("tomenu=1") ? ", over the main menu" : "") + (plan.Contains("rejoin=1") ? ", after joining again" : "") + (File.Exists(Path.Combine(mod, "plugins\\ShipBuilder.dll")) ? ", beside another mod" : "") + string.Concat(plan.Where(l => l.StartsWith("story=")).Select(l => ", the story of a " + l.Substring(6))) + string.Concat(plan.Where(l => l.StartsWith("values=")).Select(l => ", " + l.Substring(7))));
        if (does == "leaves no ship" && plan.Contains("role=host")) File.Delete(Path.Combine(folder, "ship-host.txt"));
        if (does == "ends with a fault") Fault();
    }
}
'@)
        & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$stand" "$temp\Stand.cs"
        if ($LASTEXITCODE) { throw 'the stand-in did not compile' }
        # The gap: how old it is in minutes when the script first asks (-1: none), and after how many seconds it closes.
        $slotList = @'
const fs = require('fs'), file = __dirname + '/gap.json', gap = JSON.parse(fs.readFileSync(file)), now = Date.now();
// Somebody asks for a place in the line. It gets one after two seconds, and keeps it until its file is there.
if (process.argv[2] == 'place') {
    const first = !fs.existsSync(__dirname + '/asked.txt');
    fs.appendFileSync(__dirname + '/asked.txt', (first ? '' : ' and ') + process.argv.slice(3).join(' '));
    if (gap.full) { console.error('no slot came free'); process.exit(2); }
    const stop = __dirname + '/place-1.stop', held = __dirname + '/held.txt';
    setTimeout(() => {
        if (gap.visitor && first) fs.utimesSync(__dirname + '/used.txt', new Date(), new Date());   // somebody comes back just now
        fs.writeFileSync(held, 'held'); console.log(`PLACE HELD since x, until y: ${process.argv[4]} (pack-2, 4 GB; to end it early, create ${stop})`);
        setInterval(() => { if (fs.existsSync(stop)) { fs.unlinkSync(stop); fs.unlinkSync(held); fs.appendFileSync(__dirname + '/asked.txt', ', given back'); process.exit(0); } }, 200);
    }, 2000);
    return;
}
gap.first = gap.first || now; gap.asked = (gap.asked || 0) + 1;
// From which time on it can't be read, and for how many seconds.
if (gap.asked >= gap.silentFrom) gap.silentSince = gap.silentSince || now;
const silent = now < gap.silentSince + gap.silentFor * 1000;
gap.unread = (gap.unread || 0) + (silent ? 1 : 0); fs.writeFileSync(file, JSON.stringify(gap));
if (silent) process.exit(1);
if (gap.flaky && gap.asked % 2) process.exit(1);
// The third time is the check right before the run, after it has looked for an open game.
const game = __dirname + '/game/', exe = fs.readdirSync(game).find(f => f.startsWith('ShipCoopTest'));
if (gap.asked == 3 && fs.readFileSync(game + 'does.txt', 'utf8') == 'the player plays') require('child_process').spawn(game + exe, { detached: true, stdio: 'ignore' }).unref();
// The fifth time is the first look during a run.
const client = fs.readdirSync(game).find(f => f.startsWith('Client'));
if (gap.asked == 5 && client && fs.readFileSync(game + 'does.txt', 'utf8') == 'hangs while someone opens Minecraft') require('child_process').spawn(game + client, gap.beside ? ['--assetIndex', '17'] : [], { detached: true, stdio: 'ignore' }).unref();
// Our place beside others looks like this, as long as nobody measures.
if (gap.beside) {
    console.log(`  pack-1  run by pid 5 since 05:34 UTC (a server)`);
    console.log(now < gap.first + gap.closes * 1000 && (!gap.lined || fs.existsSync(__dirname + '/held.txt')) ? `  pack-2  place by pid 500 since ${new Date(gap.first).toISOString().slice(11, 16)} UTC (a place beside others for the ShipCoop run), until ${new Date(gap.first + 2400000).toISOString().slice(11, 16)} UTC` : '  pack-2  free');
    console.log('  bare    free\n  build-1 build by pid 6 since 05:34 UTC (gradle build)\n  waiting for a pack slot: pid 7 (run)');
    process.exit(0);
}
const open = gap.age >= 0 && now < gap.first + gap.closes * 1000, since = new Date(gap.first - gap.age * 60000).toISOString().slice(11, 16);
for (const s of ['pack-1 ', 'pack-2 ', 'bare   ', 'bare-2 ', 'build-1', 'build-2']) console.log(`  ${s} ${gap.asked >= gap.takenFrom ? `whole by pid 600 since ${since} UTC (a timed run (up to 30 min))` : open ? `whole by pid 500 since ${since} UTC (a quiet gap for the ShipCoop run (delegating session) (up to 20 min))` : 'free'}`);
if (open) console.log('  waiting for the whole computer: pid 8 (a timed run (up to 30 min)); pid 9 (a quiet gap for the ShipCoop run (delegating session) (up to 20 min))');
if (open) for (const s of ['pack', 'bare', 'build']) console.log(`  waiting for a ${s} slot: pid 7 (run)`);
console.log('memory: 20 GB free of 31.1 GB');
'@
        # Looks at everything afterwards: the DLL, every file of the mod, and whether anything is still running.
        $after = @'
param($Process)
$mod = "$PWD\game\BepInEx"; $wrong = @()
if ([IO.File]::ReadAllText("$mod\plugins\ShipCoop.dll") -ne 'before') { $wrong += 'the DLL' }
if ([IO.File]::ReadAllText("$mod\config\local.shipcoop.cfg") -ne 'settings') { $wrong += 'the settings' }
if ([IO.File]::ReadAllText("$mod\ShipCoop\checklist.txt") -ne 'ticked by the player') { $wrong += 'the checklist' }
$files = (Get-ChildItem $mod -Recurse -File | ForEach-Object Name | Where-Object { $_ -notin 'ShipCoop-saves-before.csv', 'LogOutput.log' } | Sort-Object) -join ' '   # BepInEx writes that log anew at every start
if ($files -ne 'BepInEx.cfg checklist.txt local.shipcoop.cfg old.txt ShipCoop.dll') { $wrong += "the files: $files" }
if ([IO.File]::ReadAllText("$mod\config\BepInEx.cfg") -ne "[Harmony.Logger]`r`nLogChannels = Warn, Error`r`n") { $wrong += 'what BepInEx logs' }
if ([IO.File]::ReadAllText("$PWD\game\winhttp.dll") -ne 'loads BepInEx' -or (Test-Path game\*.off)) { $wrong += 'what loads BepInEx' }
$folders = (Get-ChildItem "$mod\ShipCoop" -Recurse -Directory | ForEach-Object Name) -join ' '
if ($folders -ne 'reports') { $wrong += "the folders: $folders" }
$open = Get-Process $Process -ErrorAction SilentlyContinue
if ($open) { $wrong += 'the game still runs'; $open | Stop-Process -Force }
Get-Process "Client$Process" -ErrorAction SilentlyContinue | Stop-Process -Force
if (Get-Process FakePeer -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$PWD\*" }) { $wrong += 'a stand-in player still runs' }
if (Get-ChildItem local\game-run -Recurse -Filter autotest.txt -ErrorAction SilentlyContinue) { $wrong += 'run-local.ps1 left a test behind' }   # game-run.ps1 found it and took it away
if (Test-Path local\game-run\*\run-*\ShipCoop.Tests.dll) { $wrong += 'run-local.ps1 left the tests'' DLL behind' }   # the same. Not in left\: there it is from a run that was killed
if ("$(Get-Content game\temp.txt -ErrorAction SilentlyContinue)" -like '*\local\temp\*') { $wrong += 'the game got our temp folder' }
if ($wrong) { "CHANGED: $($wrong -join ', ')" } else { 'AS BEFORE' }
"the player has $([IO.File]::ReadAllText("$PWD\own\Saves\Profiles\me.lpw")), $([IO.File]::ReadAllText("$PWD\own\user_config.ini"))"
Get-ChildItem local\game-run -Recurse -File -ErrorAction SilentlyContinue | Where-Object { $_.Name -in 'played.txt', 'found.txt', 'builder.txt', 'settings.txt', 'host-has.txt', 'me.csv', 'host-menu-settings.png' -or $_.Name -like 'bodies-*.png' -or $_.Name -like 'away-*.png' -or $_.Name -like 'board-*.png' -or $_.Name -like 'evening-*.png' -or $_.Name -like 'leaving-*.png' -or $_.Name -like '*stand-in.csv' } | ForEach-Object { "$([regex]::Match($_.FullName, 'run-\d+').Value)/$($_.Name -replace '^\d+-\d+-', ''): $([IO.File]::ReadAllText($_.FullName))" }
if (-not (Test-Path local\game-run\*\changed\config\local.shipcoop.cfg)) { 'run-local.ps1 had put the settings back' }
if (Test-Path test\obj\stays.txt) { "who waits: $([IO.File]::ReadAllText("$PWD\test\obj\stays.txt"))" }
if (Test-Path test\obj\breaks.txt) { "what breaks: $([IO.File]::ReadAllText("$PWD\test\obj\breaks.txt"))" }
if (Test-Path test\obj\host-has.txt) { "the host had $([IO.File]::ReadAllText("$PWD\test\obj\host-has.txt"))" }
foreach ($s in 'ship', 'ship-measured') { if (Test-Path local\game-run\$s) { "kept: $((Get-ChildItem local\game-run\$s | ForEach-Object Name) -join ' ') in $s, of $([IO.File]::ReadAllText("$PWD\local\game-run\$s\ship-host.txt"))" } }
Get-ChildItem local\game-run\*\run-*.txt -ErrorAction SilentlyContinue | ForEach-Object { "$($_.Name): $((Get-Content $_.FullName | Where-Object { $_ -match '^(THE GAME|Result|broken|The other player heard)' }) -join '. ')" }
'@
        $script:stands = 0
        function Test-Run([string]$name, [string]$piece, [int]$exit, [string]$says, [string]$does = 'plays', [double]$age = 0, [int]$closes = 3600, [double]$scale = 0.1, [string]$until = 'AddHours(1)', [scriptblock]$more = { }, [switch]$beside, [switch]$flaky, [switch]$noCopy, [switch]$noList, [string]$list = '', [string]$before = '', [string]$then = '') {
            $process = 'ShipCoopTest' + $script:stands++ + 'x' + $PID
            $spoil = {
                $here = (Get-Location).Path
                foreach ($d in 'game\BepInEx\plugins', 'game\BepInEx\config', 'game\BepInEx\ShipCoop\reports', 'game\Shipbreaker_Data\Managed', 'test\obj') { New-Item -ItemType Directory -Force "$here\$d" | Out-Null }
                [IO.File]::WriteAllText("$here\game\BepInEx\plugins\ShipCoop.dll", 'before'); [IO.File]::WriteAllText("$here\game\BepInEx\config\local.shipcoop.cfg", 'settings')
                [IO.File]::WriteAllText("$here\game\BepInEx\ShipCoop\checklist.txt", 'ticked by the player'); [IO.File]::WriteAllText("$here\game\BepInEx\ShipCoop\reports\old.txt", 'a report')
                [IO.File]::WriteAllText("$here\game\BepInEx\config\BepInEx.cfg", "[Harmony.Logger]`r`nLogChannels = Warn, Error`r`n")
                New-Item -ItemType Directory -Force "$here\own\Saves\Profiles" | Out-Null; [IO.File]::WriteAllText("$here\own\Saves\Profiles\me.lpw", 'a career'); [IO.File]::WriteAllText("$here\own\Saves\steam_autocloud.vdf", 'synced'); [IO.File]::WriteAllText("$here\own\user_config.ini", 'quiet')
                [IO.File]::WriteAllText("$here\game\does.txt", $does); [IO.File]::WriteAllText("$here\game\winhttp.dll", 'loads BepInEx')
                foreach ($f in "game\$process.exe", 'game\Steam.exe', 'game\Shipbreaker_Data\Managed\BBI.Unity.Game.dll', 'test\obj\FakePeer.exe', 'ShipCoop.dll', 'ShipCoop.Tests.dll') { Copy-Item $stand "$here\$f" }
                [IO.File]::WriteAllText("$here\slots.js", $slotList); [IO.File]::WriteAllText("$here\after.ps1", $after)
                [IO.File]::WriteAllText("$here\used.txt", ''); (Get-Item "$here\used.txt").LastWriteTime = (Get-Date).AddDays(-1)   # its time is when somebody last used the PC
                [IO.File]::WriteAllText("$here\gap.json", "{ `"age`": $($age.ToString([Globalization.CultureInfo]::InvariantCulture)), `"closes`": $closes$(if ($beside) { ', "beside": true' })$(if ($flaky) { ', "flaky": true' })$(if ($list) { ", $list" }) }")
                if ($does -in 'hangs while someone opens Minecraft', 'plays beside a client', 'plays beside a client, and gets another mod') { Copy-Item $stand "$here\game\Client$process.exe" }
                if ($noList) { Remove-List }
                & $more
            }.GetNewClosure()
            # $before and $then: what else to do, with {run} for the same call, {how} for all of it but the piece, and {game} for the name of the game's program.
            $how = "$(if ($until) { "-Until (Get-Date).$until" }) -Scale $($scale.ToString([Globalization.CultureInfo]::InvariantCulture)) -Game `"`$PWD\game`" -GameProcess $process -Launcher `"`$PWD\game\Steam.exe`" $(if ($noList) { '-MaxBusy 100' } else { '-SlotTool .\slots.js' }) -HeavyNames Client$process -HeavyGB 0 -NeedGB 0 -SteamApps HKCU:\Software\nothing-like-this -PlayerFolder `"`$PWD\own`" -UsedFile `"`$PWD\used.txt`""
            $call = ".\test\game-run.ps1 $piece $how"
            $before, $then = $before, $then | ForEach-Object { $_.Replace('{run}', $call).Replace('{how}', $how).Replace('{game}', $process) }
            if (-not $noCopy) { $before = ".\test\game-run.ps1 -KeepSaves copy $how`n$before" }
            Add-Case $name $spoil "$before`n$call`n$then`n`$code = `$LASTEXITCODE; & .\after.ps1 $process; cmd /c exit `$code" $exit $says -Loose
        }
        $aShip = { New-Item -ItemType Directory -Force local\game-run\ship | Out-Null; foreach ($f in '00.level', '00.parts', '00.changes') { [IO.File]::WriteAllText("$PWD\local\game-run\ship\$f", 'a ship') }; [IO.File]::WriteAllText("$PWD\local\game-run\ship\ship-host.txt", 'an earlier run 1') }
        Test-Run 'piece A makes its runs with the new build, keeps the ship, and puts everything back' A 0 '3 of 3 runs(?s:.*)AS BEFORE(?s:.*)run-1/player1-stand-in\.csv(?s:.*)run-1/played\.txt: with the new build(?s:.*)run-1/me\.csv(?s:.*)run-2/player1-stand-in\.csv(?s:.*)run-2/played\.txt: with the new build(?s:.*)run-2/me\.csv(?s:.*)run-7/played\.txt: with the new build(?s:.*)the host had 1 ship, compared with run 1(?s:.*)kept: 00\.changes 00\.level 00\.parts ship-host\.txt'
        Test-Run 'piece B plays the ship that A kept' B 0 '2 of 2 runs(?s:.*)AS BEFORE(?s:.*)the host had 1 ship, compared with an earlier run 1' -more $aShip
        Test-Run 'piece D measures movement on a ship of its own, and leaves A''s alone' D 0 '2 of 2 runs(?s:.*)AS BEFORE(?s:.*)run-8/player1-stand-in\.csv(?s:.*)run-8/played\.txt: with the new build, that ship(?s:.*)run-9/player1-stand-in\.csv(?s:.*)run-9/played\.txt: with the new build\s(?s:.*)the host had 1 ship, compared with run 1(?s:.*)ship-host\.txt in ship, of an earlier run 1(?s:.*)ship-host\.txt in ship-measured, of run 1' -more $aShip
        Test-Run 'in piece G two runs play the ship that run 29 leaves' 'G -Only 29,30,280' 0 '3 of 3 runs(?s:.*)AS BEFORE(?s:.*)run-280/played\.txt: with the new build\s(?s:.*)run-29/played\.txt: with the new build, that ship\s(?s:.*)run-30/played\.txt: with the new build\s'
        Test-Run 'piece D doesn''t play another ship when its host left none' D 3 'Run 9 skipped: run 8 of piece D left no ship(?s:.*)1 of 2 runs(?s:.*)AS BEFORE' -does 'leaves no ship' -more $aShip
        Test-Run 'piece C makes its run, and takes the test''s career and the ship with it' C 0 '1 of 1 runs(?s:.*)with run 6: 00\.changes 00\.level 00\.parts\s(?s:.*)AS BEFORE(?s:.*)run-6/settings\.txt: back while the game still ran(?s:.*)run-local\.ps1 had put the settings back(?s:.*)Result: DONE' -then '"with run 6: $((Get-ChildItem local\game-run\*\run-6\ships\* | ForEach-Object Name) -join " ")"'
        Test-Run 'piece B doesn''t start without a ship' B 2 'run 4 plays the ship that run 1 of piece A records(?s:.*)AS BEFORE'
        Test-Run 'piece L gives the career and what was counted to the runs that need them' L 0 '3 of 3 runs(?s:.*)AS BEFORE(?s:.*)run-50/found\.txt: had nothing, patches in the log, without videos(?s:.*)run-51/found\.txt: had career-counted\.txt, patches in the log(?s:.*)run-52/found\.txt: had career career-counted\.txt, patches in the log' -scale 0.05
        $aCareer = { New-Item -ItemType Directory -Force local\game-run\career-crew | Out-Null; foreach ($f in '00.level', '00.parts', '00.changes', 'career-counted.txt') { [IO.File]::WriteAllText("$PWD\local\game-run\career-crew\$f", 'a career') } }
        Test-Run 'a guest''s career goes on in the next run, after a stop in the middle' 'R -Only 69,70' 0 '2 of 2 runs(?s:.*)AS BEFORE(?s:.*)run-69/found\.txt: had career-counted\.txt(?s:.*)run-70/found\.txt: had career career-counted\.txt' -more $aCareer
        Test-Run 'a guest who comes back to the same ship after its shift' 'Goals' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-228/played\.txt: with the new build, after joining again' -more $aCareer
        $aHome = { & $aCareer; New-Item -ItemType Directory -Force local\game-run\career-crew\career | Out-Null; [IO.File]::WriteAllText("$(Get-Location)\local\game-run\career-crew\career\me.lpw", 'a career') }.GetNewClosure()
        Test-Run 'a guest who joins from the Hab of their own career, and a host who has one too' 'FromHab' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-237/found\.txt: had career career-counted\.txt(?s:.*)who waits: the host waits for them once\. the host comes home to its Hab first\. ' -more $aHome
        Test-Run 'a guest''s own story' 'Story' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-290/played\.txt: with the new build, the story of a guest\s' -more $aCareer
        Test-Run 'the story of a career with a gap' 'StoryBack' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-291/played\.txt: with the new build, the story of a gap\s'
        Test-Run 'a step that the host has played, and the guest who skips it later' 'StoryDone' 0 '2 of 2 runs(?s:.*)AS BEFORE(?s:.*)run-292/played\.txt: with the new build, the story of a told\s(?s:.*)run-293/played\.txt: with the new build, the story of a known\s' -more $aCareer
        Test-Run 'a host who skips a step with a crew' 'CrewSkip' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-299/played\.txt: with the new build, the story of a crewskip\s'
        Test-Run "the host's scenes on a guest's PC" 'StoryShared' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-296/played\.txt: with the new build, the story of a shared\s' -more $aCareer
        Test-Run 'Industrial Action as the host' 'Strike' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-295/played\.txt: with the new build, the story of a strike\s'
        $aStrike = { New-Item -ItemType Directory -Force local\game-run\career-strike | Out-Null; foreach ($f in '00.level', '00.parts', '00.changes', 'career-counted.txt') { [IO.File]::WriteAllText("$PWD\local\game-run\career-strike\$f", 'a career') } }
        Test-Run 'Industrial Action as a guest' 'StrikeGuest' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-297/played\.txt: with the new build, the story of a strikeguest\s' -more $aStrike
        Test-Run 'a guest who comes in the middle of Industrial Action' 'StrikeLate' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-298/played\.txt: with the new build, the story of a strikelate\s' -more $aCareer
        Test-Run 'what skipping leaves in a career' 'StorySkip' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-294/played\.txt: with the new build, the story of a skip\s'
        Test-Run 'but not when the game crashed before the test stopped it' 'R -Only 69,70' 3 'Run 69 ended(?s:.*)Result: none(?s:.*)Run 70 skipped: run 69 of piece R left no ship(?s:.*)0 of 2 runs(?s:.*)AS BEFORE' -does 'crashes' -more $aCareer
        $anOld = { & $aCareer; [IO.File]::WriteAllText("$(Get-Location)\local\game-run\career-crew\00.changes", 'an old one') }.GetNewClosure()   # $PWD would be the folder in which this is written
        Test-Run 'a recording from before a message changed isn''t played' 'R -Only 71' 2 'NOT STARTED: run 71 plays what run 63 of piece P recorded, and this build can''t read that any more: 156 of 156 Crew' -more $anOld
        Test-Run 'nor later on in a list' 'A,R -Only 7,71' 3 'Run 71 skipped: run 63 of piece P left no ship that this build can read: 156 of 156 Crew(?s:.*)1 of 2 runs(?s:.*)AS BEFORE' -more $anOld
        Test-Run 'and after the run that records it anew it is' 'P,R -Only 63,71' 0 '2 of 2 runs(?s:.*)AS BEFORE' -more $anOld
        $aCut = { New-Item -ItemType Directory -Force local\game-run\ship-cut | Out-Null; foreach ($f in '00.level', '00.parts', '00.changes') { [IO.File]::WriteAllText("$PWD\local\game-run\ship-cut\$f", 'a ship') } }
        Test-Run 'the host waits for a guest who goes over the main menu' 'F -Only 24,119,120' 0 '3 of 3 runs(?s:.*)AS BEFORE(?s:.*)run-119/played\.txt: with the new build, over the main menu\s(?s:.*)run-120/played\.txt: with the new build, over the main menu, after joining again\s(?s:.*)run-24/played\.txt: with the new build\s(?s:.*)who waits: the host waits for them once\. the host waits for them once\. \s' -more $aCut
        Test-Run 'both sides know what breaks in piece X' 'X -Only 116,118' 0 '2 of 2 runs(?s:.*)AS BEFORE(?s:.*)run-116/played\.txt: with the new build, that ship, things that break\s(?s:.*)run-118/played\.txt: with the new build, things that break with the host''s pay, after joining again\s(?s:.*)what breaks: the join got Sharing\. the host got Pay\. ' -more $aCareer
        Test-Run 'the memory of a game that takes more than 2 GB is written down' 'A -Only 7' 0 'Result: DONE\. The game itself ended as it should, 0\. The game took \S+ GB of memory at most, and reserved 2[.,][4-9]\d*(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -does 'takes much memory' -scale 0.5
        Test-Run 'only some runs of a piece, with the game''s videos' 'A -Only 7' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-7/found\.txt: had nothing, patches in the log, with videos'
        Test-Run 'a test that writes into the player''s settings of the mod says so, and they come back' 'A -Only 7' 5 '1 of 1 runs(?s:.*)settings of the mod are as before: RESULT FAIL(?s:.*)AS BEFORE' -does 'changes the player''s settings' -then '(Select-String -Path local\game-run\*\run-7.txt -Pattern "settings of the mod").Line'
        Test-Run 'without the game''s videos, and the settings come back' 'O -Only 53' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-53/found\.txt: had nothing, patches in the log, without videos'
        Test-Run 'the pictures of the menu are kept with their run, and their folder is gone from the game' 'V -Only 96' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-96/host-menu-settings\.png: the sliders'
        Test-Run 'the pictures of the bodies are kept, and the piece with a longer name is found' 'Body -Only 130' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-130/bodies-pose-standing\.png: four suits'
        Test-Run 'the pictures of the limp bodies are kept' 'Limp' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-132/bodies-limp-death-3\.png: one''s own legs'
        Test-Run 'and those of the wounds' 'Wounds' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-133/bodies-wound-own-stump\.png: an arm that ends'
        Test-Run 'and those of who burns' 'Suffering' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-260/bodies-suffering-four-on-fire\.png: four in flames'
        Test-Run 'only the smoke of a burnt body, with the picture of it' 'Smoke' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-300/bodies-suffering-dead-smoke\.png: grey smoke'
        Test-Run 'the living are hurt as host and as guest, and those pictures are kept' 'Living' 0 '2 of 2 runs(?s:.*)AS BEFORE(?s:.*)run-170/bodies-living-legs\.png: both legs off(?s:.*)run-171/bodies-living-legs\.png: both legs off'
        Test-Run 'somebody who drifts past, with the picture of it' 'Past' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-173/bodies-living-past\.png: the beam on them'
        Test-Run 'the reticle that turns red on somebody, with the picture of it' 'Reticle' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-180/bodies-reticle-grapple\.png: red on them'
        Test-Run 'a player on the grapple, by itself' 'Reel' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-236/found\.txt: had nothing, patches in the log, without videos'
        Test-Run 'players in each other''s hands, with the picture of it' 'Grasp' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-225/bodies-hand-holds\.png: a hand on them'
        Test-Run 'a player who isn''t looking, with the picture of it' 'Away -Only 220' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-220/away-window\.png: still playing'
        Test-Run 'and as the shift ends, hosting and then as a guest' 'AwayShift' 0 '2 of 2 runs(?s:.*)AS BEFORE(?s:.*)run-223/away-end-menu\.png: the end screen(?s:.*)run-224/away-end-menu\.png: the end screen'
        Test-Run 'the line on the job board, with the picture of it' 'Board' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-227/board-line\.png: the line on the board'
        Test-Run 'only what a torn suit costs, in a career' 'Torn' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-238/played\.txt: with the new build, only a torn suit(?s:.*)The other player heard of 2 deaths, 0\.05 and 0\.05 s after they happened, by their own clock\. RESULT PASS'
        Test-Run 'and when the other player never hears of the second death, the run fails' 'Torn' 5 '\sFailed: run 238\s(?s:.*)1 of 1 runs(?s:.*)AS BEFORE(?s:.*)The other player heard of 1 deaths(?s:.*)RESULT FAIL' -does 'the other player misses a death'
        Test-Run 'an evening alone in a career and then as a guest, with the pictures of it' 'Evening' 0 '2 of 2 runs(?s:.*)AS BEFORE(?s:.*)run-234/evening-line-key\.png: the key beside the name(?s:.*)run-235/evening-guest-key\.png: the key beside the name' -more $aCareer
        Test-Run 'the way out of a shift, as host and then as a guest, with the pictures of it' 'Leaving' 0 '2 of 2 runs(?s:.*)AS BEFORE(?s:.*)run-240/leaving-end-question\.png: the way out(?s:.*)run-241/leaving-guest-door\.png: the way out' -more $aCareer
        Test-Run 'bodies against the hull, alone in a ship, with the pictures of it' 'Hull' 0 '1 of 1 runs(?s:.*)AS BEFORE(?=(?s:.*)run-226/played\.txt: with the new build, that ship)(?s:.*)run-226/bodies-hull-back-10\.png: a back at the hull'
        $anotherMod = { foreach ($d in 'plugins', 'ShipBuilder') { New-Item -ItemType Directory -Force "other\BepInEx\$d" | Out-Null }; [IO.File]::WriteAllText("$PWD\other\BepInEx\plugins\ShipBuilder.dll", 'another mod'); [IO.File]::WriteAllText("$PWD\other\BepInEx\ShipBuilder\plan.txt", 'pictures') }
        $startedMod = { & $anotherMod; Remove-Item 'other\BepInEx\ShipBuilder\plan.txt' }.GetNewClosure()   # as a run leaves it that has made its first start
        $itsThings = '"kept of it: $((Get-Item local\game-run\*\with | Get-ChildItem -Recurse -File | ForEach-Object Name | Sort-Object) -join " ")"; Get-Content local\game-run\*\run-229.txt'
        Test-Run 'another mod stays in the game for all runs of one start, and then it is gone with all that it made' 'Builder -OtherMod other' 0 '5 of 5 runs(?s:.*)kept of it: a\.png one\.ship\.txt result\.txt ShipBuilder\.dll\s(?s:.*)closed by itself True, 1 pictures, its last word is "PLAN DONE": RESULT PASS(?s:.*)AS BEFORE(?=(?s:.*)run-230/builder\.txt: there with 1 picture and 0 ships)(?=(?s:.*)run-231/builder\.txt: there with 1 picture and 1 ships)(?=(?s:.*)run-232/builder\.txt: there with 1 picture and 1 ships)(?s:.*)run-233/builder\.txt: there with 1 picture and 1 ships' -more $anotherMod -then $itsThings
        Test-Run 'a first start of it that doesn''t get to its end is seen' 'Builder -Only 229 -OtherMod other' 5 'its last word is "pictures": RESULT FAIL(?s:.*)AS BEFORE' -does 'its other mod doesn''t finish' -more $anotherMod -then $itsThings
        Test-Run 'its runs need it' 'Builder -Only 229' 2 'run 229: it needs another mod: -OtherMod(?s:.*)AS BEFORE'
        Test-Run 'a first start of it that fails beside others gets the mod as it was' 'Builder -Only 229 -OtherMod other' 0 'Run 229 failed beside others, so it is played once more(?s:.*)Only the second time without a FAIL: run 229(?s:.*)1 of 1 runs(?s:.*)closed by itself True, 1 pictures, its last word is "PLAN DONE": RESULT PASS(?s:.*)the first time: pictures\s(?s:.*)AS BEFORE' -does 'its other mod doesn''t finish at first' -beside -more $anotherMod -then ($itsThings + '; "the first time: $(Get-Content local\game-run\*\first-229\with\BepInEx\ShipBuilder\result.txt)"')
        Test-Run 'no other run comes before its first start, as that would close the game' 'Builder -Only 230,231 -OtherMod other' 2 'NOT STARTED:\s+run 230: the other mod''s first start comes before it\. [^\r\n]*with\s+run 231: (?s:.*)AS BEFORE' -more $anotherMod
        Test-Run 'and it has only one' 'Builder -Only 229 -OtherMod other' 2 'NOT STARTED:\s+run 229: the other mod in other has had its first start(?s:.*)AS BEFORE' -more $startedMod
        Test-Run 'what is left of its runs goes on with what it has made' 'Builder -Continue -OtherMod (Get-Item local\game-run\*\with).FullName' 0 '2 of 2 runs(?s:.*)3 of 3 runs(?s:.*)AS BEFORE(?=(?s:.*)run-231/builder\.txt: there with 1 picture and 1 ships)(?=(?s:.*)run-232/builder\.txt: there with 1 picture and 1 ships)(?s:.*)run-233/builder\.txt: there with 1 picture and 1 ships' -more $anotherMod -before '.\test\game-run.ps1 Builder -Only 229,230 -OtherMod other {how}'
        Test-Run 'and so it does by itself in the next place, when somebody came back to the PC' 'Builder -Only 229,230,231 -OtherMod other -Place' 0 'Somebody uses the PC, so our game closes(?s:.*)2 of 3 runs(?s:.*)Run 231 ended .*DONE(?s:.*)1 of 1 runs(?s:.*)AS BEFORE(?s:.*)run-231/builder\.txt: there with 1 picture and 1 ships' -does 'somebody comes in the second run' -beside -until '' -list '"lined": true' -more $anotherMod
        Test-Run 'one that the player puts in while a run waits is theirs too' 'Builder -Only 229 -OtherMod other' 2 'Waiting for the end of Client(?s:.*)It is gone, going on(?s:.*)NOT STARTED: the game has this already, and it is the player''s: \S*ShipBuilder\.dll\s(?s:.*)CHANGED: the files: BepInEx\.cfg checklist\.txt local\.shipcoop\.cfg old\.txt ShipBuilder\.dll ShipCoop\.dll\s' -does 'plays beside a client, and gets another mod' -beside -more $anotherMod -before 'Start-Process game\Client{game}.exe "--assetIndex 17 25" -WindowStyle Hidden'
        $theirMod = { [IO.File]::WriteAllText("$(Get-Location)\game\BepInEx\plugins\ShipBuilder.dll", 'the player''s') }
        $theirsBack = 'CHANGED: the files: BepInEx\.cfg checklist\.txt local\.shipcoop\.cfg old\.txt ShipBuilder\.dll ShipCoop\.dll\s'   # one file more than without it, and nothing else
        Test-Run 'the player''s own other mod is away for a run that isn''t about it, and then it is back' 'A -Only 7' 0 "1 of 1 runs(?s:.*)$theirsBack(?s:.*)run-7/played\.txt: with the new build\s" -more $theirMod
        Test-Run 'one that the player has already is theirs, and stays' 'Builder -OtherMod other' 2 'NOT STARTED: the game has this already, and it is the player''s: \S*ShipBuilder\.dll\s(?s:.*)CHANGED: the files: BepInEx\.cfg checklist\.txt local\.shipcoop\.cfg old\.txt ShipBuilder\.dll ShipCoop\.dll\s' -more { & $anotherMod; [IO.File]::WriteAllText("$(Get-Location)\game\BepInEx\plugins\ShipBuilder.dll", 'the player''s') }.GetNewClosure()
        Test-Run 'a run whose recording another piece makes says so' 'K -Only 49' 2 'run 49 plays the ship that run 46 of piece J records'
        Test-Run 'several pieces in one gap, and a run that plays what another piece recorded' 'A,B -Only 1,4' 0 'Pieces A, B starts with(?s:.*)2 of 2 runs(?s:.*)AS BEFORE(?s:.*)the host had 1 ship, compared with run 1'
        $again = @'
{run}
if ($LASTEXITCODE -ne 3) { 'WRONG EXIT CODE'; exit 5 }
[IO.File]::WriteAllText("$PWD\game\does.txt", 'plays'); [IO.File]::WriteAllText("$PWD\gap.json", '{ "age": 0, "closes": 3600 }')
'@
        # The gap closes in the first run, which hangs, so that one doesn't count. In the next gap all three are left, and after that none.
        Test-Run '-Continue goes on where the last gap ended' 'A -Continue' 0 '3 of 3 runs to make(?s:.*)Still to make: run 1, 2, 7\. (?s:.*)0 of 3 runs(?s:.*)3 of 3 runs to make(?s:.*)3 of 3 runs were made(?s:.*)this build has made 3 of these 3 runs(?s:.*)AS BEFORE' -does 'hangs' -closes 15 -scale 0.5 -before $again -then '{run}'
        Test-Run '-Continue makes a short run when there is no time for a long one' 'C,M -Only 6,58 -Continue' 3 'Run 58: (?s:.*)Still to make: run 6\. (?s:.*)1 of 2 runs(?s:.*)AS BEFORE' -age 12 -scale 1
        Test-Run '-Continue leaves a run alone that never gets to its end' 'C -Continue' 0 'tried it twice and has no whole result: run 6\. Again: -Only\s+Nothing is left to do: this build has made 0 of these 1 runs(?s:.*)AS BEFORE' -more {
            $line = "`"6`",`"C`",`"none`",`"$(Get-Both)`",`"-Role host -Career -Players 2 -SameName`",`"`",`"`""
            Add-Text 'local\game-run\made.csv' "`"Run`",`"Piece`",`"Result`",`"Build`",`"Args`",`"When`",`"Folder`"`r`n$line`r`n$line`r`n" }
        Test-Run 'another build has to make its runs itself' 'A -Only 7 -Continue' 0 '1 of 1 runs to make(?s:.*)1 of 1 runs were made(?s:.*)AS BEFORE' -more { Add-Text 'local\game-run\made.csv' "`"Run`",`"Piece`",`"Result`",`"Build`",`"Args`",`"When`",`"Folder`"`r`n`"7`",`"A`",`"DONE`",`"another`",`"-Role steam`",`"`",`"`"`r`n" }
        Test-Run 'and so has the same build with another test' 'A -Only 7 -Continue' 0 '1 of 1 runs to make(?s:.*)1 of 1 runs were made(?s:.*)AS BEFORE' -more {
            Add-Text 'local\game-run\made.csv' "`"Run`",`"Piece`",`"Result`",`"Build`",`"Args`",`"When`",`"Folder`"`r`n`"7`",`"A`",`"DONE`",`"$((Get-FileHash ShipCoop.dll).Hash) another`",`"-Role steam`",`"`",`"`"`r`n" }
        # The run without them is made already. Once with them it is made too, and not made again.
        $aSet = { Add-Text 'set.txt' "ShipCoop values, 0.51.0 (6ef293eb), 2027-01-03 20:15`r`ngrapple.pull = 9 m/s, usual 6`r`n"; Add-Text 'local\game-run\made.csv' "`"Run`",`"Piece`",`"Result`",`"Build`",`"Args`",`"When`",`"Folder`"`r`n`"7`",`"A`",`"DONE`",`"$(Get-Both)`",`"-Role steam`",`"`",`"`"`r`n" }
        Test-Run 'values for these runs only reach the game, and -Continue tells such a run from one without them' 'A -Only 7 -Continue -Values set.txt' 0 '1 of 1 runs to make(?s:.*)1 of 1 runs were made(?s:.*)this build has made 1 of these 1 runs(?s:.*)AS BEFORE(?s:.*)run-7/played\.txt: with the new build, ShipCoop values, 0\.51\.0 \(6ef293eb\), 2027-01-03 20:15\|grapple\.pull = 9 m/s, usual 6\s' -more $aSet -then '{run}'
        Test-Run 'a file without values starts nothing' 'A -Only 7 -Values gap.json' 2 'NOT STARTED: there are no values in gap\.json(?s:.*)AS BEFORE'
        Test-Run 'nothing starts without the tests'' DLL' 'A -Only 7' 2 'NOT STARTED: run build\.ps1 first, no \S*ShipCoop\.Tests\.dll(?s:.*)AS BEFORE' -more { Remove-Item ShipCoop.Tests.dll }
        Test-Run 'beside servers and builds: only the runs that don''t measure' 'H -Only 33,35 -Continue' 3 'beside others, 2 of 2 runs(?s:.*)Run 35: (?s:.*)Still to make: run 33\. (?s:.*)1 of 2 runs(?s:.*)AS BEFORE' -beside
        Test-Run 'a run that measures doesn''t start beside servers and builds' 'H -Only 33,35' 2 'NOT STARTED:\s+run 33: it needs the whole PC(?s:.*)AS BEFORE' -beside
        Test-Run 'when our place beside others is gone, the game closes' 'H -Only 35' 3 'The gap closed, so the game closes too: there is no place for us(?s:.*)AS BEFORE(?s:.*)THE GAME HUNG' -does 'hangs' -closes 15 -scale 0.5 -beside
        Test-Run 'when a Minecraft client starts beside others, the game closes' 'H -Only 35' 3 'Someone wants to play, so our game closes: Client(?s:.*)0 of 1 runs(?s:.*)AS BEFORE' -does 'hangs while someone opens Minecraft' -scale 0.5 -beside
        # A hidden client that is there for 15 seconds more.
        Test-Run 'a start beside others waits for the end of a hidden Minecraft client' 'H -Only 35' 0 'Waiting for the end of Client\S+ \(process \d+\): a hidden Minecraft client\s(?s:.*)It is gone, going on(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -does 'plays beside a client' -beside -before 'Start-Process game\Client{game}.exe "--assetIndex 17 25" -WindowStyle Hidden'
        $twice = 'tools\game-results.ps1; "first: $((Select-String -Path local\game-run\*\first-35.txt -Pattern "FAIL").Line). made: $(@(Import-Csv local\game-run\made.csv).Count) time"'
        Test-Run 'a run that says FAIL beside others is played once more, and only that time counts' 'H -Only 35' 0 'Run 35 failed beside others, so it is played once more(?s:.*)Now it said: \[coop\] 5s Something moved RESULT FAIL\s(?s:.*)Run 35 once more: (?s:.*)Only the second time without a FAIL: run 35\.(?s:.*)1 of 1 runs(?s:.*)run 35 (?s:.*)first: .*RESULT FAIL\. made: 1 time(?s:.*)AS BEFORE' -does 'says FAIL at first' -beside -then $twice
        Test-Run 'and when it fails beside others again, that counts, and the exit code says so' 'H -Only 35' 5 'Run 35 failed beside others, so it is played once more(?s:.*)Run 35 failed the second time too, so that counts: Result: FAILED(?s:.*)Failed twice: run 35\s(?s:.*)1 of 1 runs(?s:.*)made: 1 time(?s:.*)AS BEFORE' -does 'fails' -beside -then ("`$ended = `$LASTEXITCODE`n$twice`ncmd /c exit `$ended")   # what looks at the results has an exit code of its own
        $aShift = { New-Item -ItemType Directory -Force local\game-run\career | Out-Null; foreach ($f in '00.level', '00.parts', '00.changes', 'career-counted.txt') { [IO.File]::WriteAllText("$PWD\local\game-run\career\$f", 'a career') } }
        # Windows remembers a mute for a program, so this needs a real one that plays something: silence. Always the same one in the same place,
        # or Windows' list would get a new line each time.
        Add-Case 'a run is silent, and the player''s game can be heard afterwards, also when ours crashed or was killed' { [IO.File]::WriteAllText("$PWD\Hum.cs", @'
using System; using System.IO; using System.Media; using System.Threading;
class Hum {
    static void Main(string[] a) {
        var data = new MemoryStream(); var w = new BinaryWriter(data); int bytes = 16000 * 60;
        w.Write("RIFF".ToCharArray()); w.Write(36 + bytes); w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(8000); w.Write(16000); w.Write((short)2); w.Write((short)16); w.Write("data".ToCharArray()); w.Write(bytes); w.Write(new byte[bytes]);
        data.Position = 0; new SoundPlayer(data).PlayLooping();
        Thread.Sleep(a[0] == "is killed" ? 60000 : 3000);
        if (a[0] == "crashes") Environment.Exit(unchecked((int)0xC0000409));
    }
}
'@) } @'
$ErrorActionPreference = 'Stop'
if ((Add-Type -PassThru -Name Outputs -MemberDefinition '[System.Runtime.InteropServices.DllImport("winmm.dll")] public static extern int waveOutGetNumDevs();')::waveOutGetNumDevs() -eq 0) { 'This PC has no sound output, so there is nothing to mute'; exit 0 }
. .\test\silent.ps1
# Windows keeps a mute for the path of a program. So this one is in the same place each time, beside the folders of the scripts, and one at a time makes it.
$folder = "$(Split-Path $env:TEMP)\hum"; $turn = New-Object Threading.Mutex $false, 'ShipCoopHum'; try { [void]$turn.WaitOne(120000) } catch { }   # an error: the one before was stopped, and it is our turn
New-Item -ItemType Directory -Force $folder | Out-Null; $exe = "$folder\ShipCoopHum.exe"
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$exe" Hum.cs
function Open-Hum([string]$how) { $p = Start-Process $exe "`"$how`"" -PassThru; [void]$p.Handle; $p }
function Get-Mute([bool]$wanted) { for ($i = 0; $i -lt 100; $i++) { $m = [Silence]::IsMuted('ShipCoopHum'); if ($m -eq $wanted) { break }; Start-Sleep -Milliseconds 100 }; "$m" }
foreach ($how in 'ends', 'crashes', 'is killed') {
    $silence = New-Object Silence 'ShipCoopHum', (Get-Date)
    $p = Open-Hum $how; $during = Get-Mute $true
    if ($how -eq 'is killed') { Stop-Process -Id $p.Id -Force }
    $p.WaitForExit(); for ($i = 0; $i -lt 60 -and -not ($kept = [Silence]::Stays(0)); $i++) { Start-Sleep -Milliseconds 100 }   # before it is lifted, Windows' list has to say so, or the look at it proves nothing
    $said = "$($silence.End()), kept on $kept then $([Silence]::Stays(10)) outputs"
    $p = Open-Hum 'ends'; for ($i = 0; $i -lt 50 -and $null -eq ($next = [Silence]::IsMuted('ShipCoopHum')); $i++) { Start-Sleep -Milliseconds 50 }; $p.WaitForExit()
    "${how}: muted $during, the next one muted $next. $said"
}
Remove-Item $folder -Recurse; $turn.ReleaseMutex()
'@ 0 'no sound output|(?:(?:ends|crashes|is killed): muted True, the next one muted False\. muted \d+\.\d s after the start, and made audible again, kept on [1-9]\d* then 0 outputs\s+){3}' -Loose
        Test-Run 'a run says what became of the sound' 'A -Only 7' 0 '1 of 1 runs(?s:.*)The game''s sound: the game opened none(?s:.*)AS BEFORE' -then 'Get-Content local\game-run\*\run-7.txt | Select-String "sound:"'
        Test-Run 'a run to listen to is left on' 'A -Only 7 -Sound' 0 '1 of 1 runs(?s:.*)The game''s sound: left on(?s:.*)AS BEFORE' -then 'Get-Content local\game-run\*\run-7.txt | Select-String "sound:"'
        Test-Run 'a guest''s count that is far too short is a fault' 'L -Only 51' 5 'Run 51 failed beside others, so it is played once more(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -does 'says that too much value is missing' -scale 0.05 -beside -more $aShift
        Test-Run 'and so is one that is too high' 'L -Only 51' 5 'Run 51 failed beside others, so it is played once more(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -does 'says that there is too much value' -scale 0.05 -beside -more $aShift
        Test-Run 'and so are five missing pieces' 'L -Only 51' 5 'Run 51 failed beside others, so it is played once more(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -does 'says that too many pieces are missing' -scale 0.05 -beside -more $aShift
        Test-Run 'a FAIL that is known is no reason to play a run beside others again' 'L -Only 51' 0 '^(?!(?s:.*)once more)(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -does 'says a FAIL that is known' -scale 0.05 -beside -more $aShift
        $hazards = { New-Item -ItemType Directory -Force local\game-run\career-hazards | Out-Null; foreach ($f in '00.level', '00.parts', '00.changes', 'career-counted.txt') { [IO.File]::WriteAllText("$PWD\local\game-run\career-hazards\$f", 'a career') } }
        Test-Run 'nor is a guest who counted fewer joined pieces' 'K -Only 49' 0 '^(?!(?s:.*)once more)(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -does 'says that the guest counted fewer' -scale 0.05 -beside -more $hazards
        Test-Run 'but it is one when the host counted none, as that compares nothing' 'K -Only 49' 5 'Run 49 failed beside others, so it is played once more(?s:.*)the host had none(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -does 'says that the guest counted some and the host none' -scale 0.05 -beside -more $hazards
        $away = { New-Item -ItemType Directory -Force local\game-run\career-away | Out-Null; foreach ($f in '00.level', '00.parts', '00.changes', 'career-counted.txt') { [IO.File]::WriteAllText("$PWD\local\game-run\career-away\$f", 'a career') } }
        Test-Run 'except on a recording that has only single parts, when the guest counted none either' 'AwayShift -Only 224' 0 '^(?!(?s:.*)once more)(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -does 'says that nobody counted any' -scale 0.05 -beside -more $away
        Test-Run 'a guest who counted some there has miscounted' 'AwayShift -Only 224' 5 'Run 224 failed beside others, so it is played once more(?s:.*)the host had none(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -does 'says that the guest counted some and the host none' -scale 0.05 -beside -more $away
        Test-Run 'a run in our gap that says FAIL is not played again, unlike beside others, but the exit code says so too' 'H -Only 35' 5 '^(?!(?s:.*)once more)(?s:.*)\sFailed: run 35\s(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -does 'says FAIL'
        Test-Run 'a run with an error of ours in the log has failed, also when all its lines passed' 'H -Only 35' 5 'Run 35: 1 error\(s\) of ours(?s:.*)The page of CO-OP is off(?s:.*)\sFailed: run 35\s(?s:.*)1 of 1 runs(?s:.*)\s{4}The page of CO-OP is off(?s:.*)AS BEFORE' -does 'passes with an error of ours' -then '$its = $LASTEXITCODE; tools\game-results.ps1; $global:LASTEXITCODE = $its'
        Test-Run 'but not with one that a test asked for, or one of the game''s' 'H -Only 35' 0 '^(?!(?s:.*)of ours)(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -does 'passes with errors that are harmless'
        Test-Run 'a run plays the other ship when its own isn''t there, also beside others' 'N -Only 61' 0 'Run 61: .*, on ship-cut, at most(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -beside -more $aCut
        $asked = '"asked: $(Get-Content asked.txt)"'
        Test-Run '-Place asks for a place in the line, plays in it, and gives it back' 'H -Only 35 -Place' 0 'Asked for a place of 1 minutes and 4 GB(?s:.*)The place is ours(?s:.*)beside others(?s:.*)Run 35 ended .*DONE(?s:.*)1 of 1 runs(?s:.*)The place is given back\s(?s:.*)asked: --what a place beside others for the ShipCoop run, run 35 --minutes 1 --memory 4 --wait \d+, given back\s(?s:.*)AS BEFORE' -beside -until '' -list '"lined": true' -then $asked
        Test-Run 'the place for one short run has room for its second try' 'Grasp -Place -OnlyCheck' 0 'It would ask for a place of 9 minutes and 4 GB(?s:.*)run 225(?s:.*)AS BEFORE' -beside -until '' -scale 1 -list '"lined": true'
        Test-Run 'and -OnlyCheck says before that a recording is missing, as the script in the place would' 'R -Only 71 -Continue -Place -OnlyCheck' 2 'NOT STARTED:\s+run 71: run 63 of piece P left no ship(?s:.*)AS BEFORE' -beside -until '' -scale 1 -list '"lined": true' -more $aCareer
        Test-Run 'but not when a run of the same list makes that recording first' 'P,R -Only 63,71 -Continue -Place -OnlyCheck' 0 'It would ask for a place of \d+ minutes and 4 GB: .*, run 63, 71\s(?!But)(?s:.*)AS BEFORE' -beside -until '' -scale 1 -list '"lined": true'
        Test-Run 'a place is given back also when nothing could be played in it' 'H -Only 35 -Place' 2 'The place is ours(?s:.*)NOT STARTED:\s(?s:.*)The place is given back\s(?s:.*)asked: .*, given back\s(?s:.*)AS BEFORE' -beside -closes 0 -list '"lined": true' -then $asked
        Test-Run 'without a place in the line nothing starts' 'H -Only 35 -Place' 2 'NOT STARTED: there was no place for it\s+no slot came free(?s:.*)AS BEFORE' -beside -list '"lined": true, "full": true'
        Test-Run 'a run that measures gets no place beside others' 'H -Only 33,35 -Place' 2 'NOT STARTED:\s+run 33 needs the whole PC(?s:.*)no question(?s:.*)AS BEFORE' -beside -list '"lined": true' -then 'if (-not (Test-Path asked.txt)) { "no question" }'
        Test-Run 'whoever uses the PC keeps it, and no place is asked for' 'H -Only 35 -Place' 2 'NOT STARTED: somebody uses the PC, and it gets too late to wait for them\s(?s:.*)no question(?s:.*)AS BEFORE' -beside -until 'AddMinutes(1)' -list '"lined": true' -before '(Get-Item used.txt).LastWriteTime = Get-Date' -then 'if (-not (Test-Path asked.txt)) { "no question" }'
        Test-Run 'when somebody is there as the place comes, it is given back and asked for again later' 'H -Only 35 -Place' 0 'The place is ours(?s:.*)NOT STARTED:\s+somebody used the PC at (?s:.*)The place is given back\s(?s:.*)Somebody uses the PC, so this waits until nobody has for 1 minutes(?s:.*)The place is ours(?s:.*)1 of 1 runs(?s:.*)asked: .*, given back and .*, given back\s(?s:.*)AS BEFORE' -beside -until '' -list '"lined": true, "visitor": true' -then $asked
        Test-Run 'somebody who comes back has the PC at once, and later only what is left is played' 'E,H -Only 12,35 -Place' 0 'Run 12 ended .*DONE(?s:.*)Somebody uses the PC, so our game closes(?s:.*)1 of 2 runs(?s:.*)The place is given back\s(?s:.*)Somebody uses the PC, so this waits(?s:.*)Run 35 ended .*DONE(?s:.*)1 of 1 runs(?s:.*)asked: .*, run 12, 35 .*, given back and .*, run 35 .*, given back\s(?s:.*)AS BEFORE' -does 'somebody comes in the second run' -beside -until '' -list '"lined": true' -then $asked
        Test-Run 'a run that failed before somebody came back still counts in the exit code' 'E,H -Only 12,35 -Place' 5 'Run 12 failed the second time too(?s:.*)Somebody uses the PC, so our game closes(?s:.*)Failed twice: run 12\s(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -does 'says FAIL twice, and then somebody comes' -beside -until '' -list '"lined": true'
        # The film goes on, so nothing is asked for again.
        Test-Run 'and so has somebody who starts a film' 'H -Only 35 -Place' 3 'Somebody uses the PC \(a film in full screen\), so our game closes(?s:.*)0 of 1 runs(?s:.*)The place is given back\s(?s:.*)ENDED: somebody uses the PC, and it gets too late(?s:.*)asked: --what [^\r\n]* and nothing else(?s:.*)AS BEFORE' -does 'somebody starts a film' -beside -until 'AddMinutes(2)' -list '"lined": true' -then '"asked: $((Get-Content asked.txt) -join " and ") and nothing else"'
        # Somebody's build takes the memory as run 12 ends, for so many looks at it. Less than nothing, as a rehearsal asks for 0 GB.
        $little = { param([int]$looks) { [IO.File]::WriteAllText("$PWD\little.txt", "$looks"); [IO.File]::AppendAllText("$PWD\tools\quiet-pc.ps1", @'

function Get-CimInstance([string]$ClassName) {
    $all = CimCmdlets\Get-CimInstance $ClassName; $looks = [int](Get-Content "$PSScriptRoot\..\little.txt")
    if ($ClassName -ne 'Win32_OperatingSystem' -or $looks -le 0 -or -not (Test-Path "$PSScriptRoot\..\local\game-run\*\run-12.txt")) { return $all }
    [IO.File]::WriteAllText("$PSScriptRoot\..\little.txt", "$($looks - 1)"); [pscustomobject]@{ FreePhysicalMemory = -2MB; FreeVirtualMemory = $all.FreeVirtualMemory }
}
'@) }.GetNewClosure() }
        Test-Run 'memory that is short for a moment between two runs is waited for' 'E,H -Only 12,35' 0 'Run 12 ended .*DONE(?s:.*)Run 35 waits up to \S+ seconds for memory: -2 GB of memory is free(?s:.*)Run 35 ended .*DONE(?s:.*)2 of 2 runs(?s:.*)AS BEFORE' -beside -more (& $little 2)
        Test-Run 'but not for long: then what follows is left for later' 'E,H -Only 12,35' 3 'Run 12 ended .*DONE(?s:.*)Run 35 waits up to \S+ seconds for memory(?s:.*)Run 35 and what follows skipped: -2 GB of memory is free(?s:.*)1 of 2 runs(?s:.*)AS BEFORE' -beside -more (& $little 1000)
        $aFilm = '[IO.File]::WriteAllText("$PWD\used.txt.film", ""); Start-Process powershell "-NoProfile -Command Start-Sleep 5; Remove-Item -LiteralPath ''$PWD\used.txt.film''" -WindowStyle Hidden'
        Test-Run 'a film keeps the PC to its end, and as long after it as a hand on the mouse' 'H -Only 35 -Place' 0 'Somebody uses the PC \(a film in full screen\), so this waits until nobody has for 1 minutes(?s:.*)The place is ours(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -beside -until '' -list '"lined": true' -before $aFilm
        # It dies with the turn in its hands.
        $holds = 'Start-Process powershell "-NoProfile -Command `$m = New-Object Threading.Mutex `$true, ''ShipCoop-place-{game}''; Start-Sleep 12" -WindowStyle Hidden; for (;;) { try { [Threading.Mutex]::OpenExisting("ShipCoop-place-{game}").Dispose(); break } catch { Start-Sleep -Milliseconds 200 } }'
        Test-Run 'one session at a time makes its runs beside others, and a killed one is in nobody''s way' 'H -Only 35 -Place' 0 'Another session makes its runs beside others, so this waits for its end(?s:.*)The place is ours(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -beside -until '' -list '"lined": true' -before $holds
        Test-Run 'what the game itself ended with is written down, also when the run is DONE' 'A -Only 7' 0 'Result: DONE\. The game itself ended WITH A FAULT, 0xC0000409(?s:.*)1 of 1 runs(?s:.*)run 7 .*DONE, own saves unchanged: True, the game itself ended WITH A FAULT, 0xC0000409(?s:.*)AS BEFORE' -does 'ends with a fault' -then '.\tools\game-results.ps1'
        $soon = { Edit-File 'test\game-run.ps1' '-Role close -Seconds 50' '-Role close -Seconds 3' }   # piece Y, or each run stays at its menu for 50 seconds
        Test-Run 'piece Y opens and closes the game with our mod, without it and without BepInEx' 'Y -Only 101,102,103' 0 'Run 101 ended .*DONE\..* WITH A FAULT, 0xC0000409(?s:.*)Run 102 ended .*DONE\..* WITH A FAULT, 0xC0000409(?s:.*)Run 103 ended .*DONE\..* as it should, 0(?s:.*)3 of 3 runs(?s:.*)AS BEFORE(?s:.*)run-101/played\.txt: with BepInEx, with our mod\s(?s:.*)run-102/played\.txt: with BepInEx, without our mod(?s:.*)run-103/played\.txt: without BepInEx, with our mod' -does 'ends with a fault when BepInEx is there' -scale 0.3 -more $soon
        Test-Run 'a game that never shows its menu is stopped, and that isn''t taken for its own ending' 'Y -Only 103' 3 'Result: none\. The game itself ended when it was stopped from outside(?s:.*)Still to make: run 103(?s:.*)AS BEFORE(?s:.*)THE GAME HUNG' -does 'never shows its menu'
        $dies = { & $soon; Edit-File 'test\run-local.ps1' 'if ($running) { $started = $true }' 'if ($running) { $started = $true; if ($Without) { Stop-Process -Id $PID -Force } }' }
        Test-Run 'when run-local.ps1 is killed in a run without BepInEx, the next run has it again' 'Y -Only 103,104' 3 'Run 103: run-local\.ps1 ended without a word(?s:.*)Run 104 ended .*DONE(?s:.*)1 of 2 runs(?s:.*)AS BEFORE(?s:.*)run-104/played\.txt: with BepInEx, with our mod' -scale 0.3 -more $dies
        Test-Run 'and when that was the last run, it comes back at the end' 'Y -Only 103' 3 'Run 103: run-local\.ps1 ended without a word(?s:.*)The DLL from before is back(?s:.*)AS BEFORE' -scale 0.3 -more $dies
        # Killed in the middle of a run, with everything that it had started.
        $kill = @'
$first = Start-Process powershell ('-NoProfile -ExecutionPolicy Bypass -Command ' + '.\test\game-run.ps1 A -Only 7 {how}'.Replace('"', '\"')) -PassThru -WindowStyle Hidden
for ($i = 0; $i -lt 900 -and -not (Get-Process {game} -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 100 }
.\test\game-run.ps1 A -Only 7 {how}
cmd /c "taskkill /T /F /PID $($first.Id) 2>&1" | Out-Null
Get-Process {game} | Stop-Process -Force
if (-not (Test-Path game\BepInEx\ShipCoop-open.txt)) { 'NOTHING TO PUT BACK'; exit 5 }
[IO.File]::WriteAllText("$PWD\game\does.txt", 'plays')
'@
        Test-Run 'after a run that was killed, the next one first puts everything back' 'A -Only 7' 0 'NOT STARTED: another game-run\.ps1 is under way(?s:.*)ended before it could put everything back, so that comes first(?s:.*)The DLL from before is back(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -does 'hangs' -scale 1 -before $kill
        foreach ($off in @{ Run = 102; What = 'our mod'; File = 'BepInEx\plugins\ShipCoop.dll' }, @{ Run = 103; What = 'BepInEx'; File = 'winhttp.dll' }) {
            Test-Run "after a run without $($off.What) that was killed, it comes back" 'A -Only 7' 0 'so that comes first(?s:.*)The DLL from before is back(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -does 'never shows its menu' -scale 1 -before ($kill.Replace('A -Only 7', "Y -Only $($off.Run)") + "`nif ((Test-Path game\$($off.File)) -or -not (Test-Path game\$($off.File).off)) { 'IT WAS NOT AWAY'; exit 5 }")
        }
        Test-Run 'after a run that was killed, the player''s own other mod comes back too' '-PutBack' 0 "The DLL from before is back(?s:.*)$theirsBack" -does 'hangs' -scale 1 -more $theirMod -before ($kill + "`nif ((Test-Path game\BepInEx\plugins\ShipBuilder.dll) -or -not (Test-Path game\BepInEx\plugins\ShipBuilder.dll.off)) { 'IT WAS NOT AWAY'; exit 5 }")
        Test-Run 'and when the player has put in another one since, that one stays, and theirs from before is kept' '-PutBack' 0 'That one stays, and the one from before is kept as(?s:.*)The DLL from before is back(?s:.*)the new one is there: True(?s:.*)CHANGED: the files: BepInEx\.cfg checklist\.txt local\.shipcoop\.cfg old\.txt ShipBuilder\.dll ShipBuilder\.dll\.before-[-\d]+ ShipCoop\.dll\s' -does 'hangs' -scale 1 -more $theirMod -before ($kill + "`n[IO.File]::WriteAllText(`"`$PWD\game\BepInEx\plugins\ShipBuilder.dll`", 'a newer one')") -then '"the new one is there: $([IO.File]::ReadAllText("$PWD\game\BepInEx\plugins\ShipBuilder.dll") -eq "a newer one")"'
        Test-Run 'after a run with another mod that was killed, that one is taken out too' '-PutBack' 0 'The DLL from before is back(?s:.*)AS BEFORE' -does 'hangs' -scale 1 -more $startedMod -before ($kill.Replace('A -Only 7', 'Builder -Only 230 -OtherMod other') + "`nif (-not (Test-Path game\BepInEx\plugins\ShipBuilder.dll)) { 'IT WAS NOT THERE'; exit 5 }")
        Test-Run 'and what the player has made with it since is theirs, until -PutBack, which keeps a copy' 'A -Only 7' 0 'somebody changed this since: [^\r\n]*mine\.ship\.txt\. Look at it(?s:.*)exit code 2, THEIR SHIP is still in the game: True(?s:.*)The DLL from before is back[^\r\n]*, the other mod in \\with\s(?s:.*)THE COPY of it: True(?s:.*)AS BEFORE' -does 'hangs' -scale 1 -more $startedMod -before ($kill.Replace('A -Only 7', 'Builder -Only 230 -OtherMod other') + "`nNew-Item -ItemType Directory -Force 'game\BepInEx\ShipBuilder\my ships' | Out-Null; `$m = ""`$PWD\game\BepInEx\ShipBuilder\my ships\mine.ship.txt""; [IO.File]::WriteAllText(`$m, 'built by the player'); (Get-Item `$m).CreationTime = (Get-Item `$m).LastWriteTime = (Get-Date).AddHours(1)") -then '"exit code $LASTEXITCODE, THEIR SHIP is still in the game: $(Test-Path ''game\BepInEx\ShipBuilder\my ships\mine.ship.txt'')"; .\test\game-run.ps1 -PutBack {how}; "THE COPY of it: $(Test-Path ''local\game-run\*\with\BepInEx\ShipBuilder\my ships\mine.ship.txt'')"'
        Test-Run 'only the script was killed: the next one closes the game that it left' 'A -Only 7' 0 'so that comes first(?s:.*)The DLL from before is back(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -does 'hangs' -scale 1 -before ($kill.Replace('taskkill /T', 'taskkill').Replace('Get-Process {game} | Stop-Process -Force', ''))
        Test-Run 'only the game was left: the next one closes it' 'A -Only 7' 0 'so that comes first(?s:.*)The DLL from before is back(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -does 'hangs' -scale 1 -before ($kill.Replace('cmd /c "taskkill', 'Start-Sleep 13; cmd /c "taskkill').Replace('Get-Process {game} | Stop-Process -Force', 'if (-not (Get-Process {game})) { exit 5 }'))
        Test-Run 'what the owner changed while playing after our runs isn''t undone' C 2 'a game that isn''t ours(?s:.*)somebody changed this since: \S+checklist\.txt\. Look' -does 'the player plays' -before '{run}
Get-Process {game} | Stop-Process -Force; Start-Sleep 1; [IO.File]::WriteAllText("$PWD\game\BepInEx\ShipCoop\checklist.txt", "ticked while playing")'
        Test-Run 'a DLL of the owner''s that came after a restore by hand stays' '-PutBack' 0 'Somebody put another DLL in the game since, so that one stays\. Back are the mod''s folder and settings(?s:.*)CHANGED: the DLL\s' -does 'hangs' -scale 1 -before "$kill`n.\tools\deploy.ps1 restore -Game .\game -GameProcess {game}; [IO.File]::WriteAllText(`"`$PWD\game\BepInEx\plugins\ShipCoop.dll`", 'a newer DLL')"
        Test-Run 'a killed run is also put back when nothing is left to do' 'A -Only 7 -Continue' 0 'so that comes first(?s:.*)The DLL from before is back(?s:.*)this build has made 1 of these 1 runs(?s:.*)AS BEFORE' -does 'hangs' -scale 1 -before $kill -more {
            Add-Text 'local\game-run\made.csv' "`"Run`",`"Piece`",`"Result`",`"Build`",`"Args`",`"When`",`"Folder`"`r`n`"7`",`"A`",`"DONE`",`"$(Get-Both)`",`"-Role steam`",`"`",`"`"`r`n" }
        Test-Run '-PutBack does only that, also from another worktree' '-PutBack' 0 'The DLL from before is back(?s:.*)There is nothing to put back(?s:.*)AS BEFORE' -does 'hangs' -scale 1 -before "$kill`nNew-Item -ItemType Directory other | Out-Null; Copy-Item test, tools, src other -Recurse; .\other\test\game-run.ps1 -PutBack {how}"
        Test-Run 'what somebody changed after a run was killed stays, until -PutBack' '-PutBack' 0 'somebody changed this since: (?=.*plugins\\ShipCoop\.dll)(?=.*new\.txt)(?s:.*)exit code 2, a newer DLL(?s:.*)The DLL from before is back[^\r\n]*, and a DLL in the game''s BepInEx\\ShipCoop-deploy\s(?s:.*)CHANGED: the files: BepInEx\.cfg checklist\.txt local\.shipcoop\.cfg old\.txt replaced-\w+\.dll ShipCoop\.dll\s' -does 'hangs' -scale 1 -before ($kill + @'

(Get-Item game\BepInEx\ShipCoop-open.txt).LastWriteTime = (Get-Date).AddHours(-2)
[IO.File]::WriteAllText("$PWD\game\BepInEx\plugins\ShipCoop.dll", 'a newer DLL'); [IO.File]::WriteAllText("$PWD\game\BepInEx\ShipCoop\reports\new.txt", 'new')
.\test\game-run.ps1 A -Only 7 {how}
"exit code $LASTEXITCODE, $([IO.File]::ReadAllText("$PWD\game\BepInEx\plugins\ShipCoop.dll"))"
'@)
        Test-Run 'a run that gave up keeps no recording, so nobody plays half of one' 'L -Continue' 3 'Result: FAILED(?s:.*)Run 51 skipped: run 50 of piece L left no ship(?s:.*)Run 52 skipped(?s:.*)1 of 3 runs(?s:.*)AS BEFORE' -does 'fails' -scale 0.05
        Test-Run '-Continue doesn''t play what another build recorded' 'B -Only 4 -Continue' 2 'NOT STARTED:\s+run 4: run 1 of piece A left no ship(?s:.*)AS BEFORE' -more $aShip
        Test-Run 'a slot list that fails to answer every other time doesn''t end the gap' A 0 '3 of 3 runs(?s:.*)AS BEFORE' -flaky
        $askedThen = '$g = Get-Content gap.json -Raw | ConvertFrom-Json; "asked: $($g.asked), unread: $($g.unread)."'
        Test-Run 'a slot list that can''t be read for 20 seconds doesn''t end a run' 'A -Only 7' 0 'Result: DONE(?s:.*)1 of 1 runs(?s:.*)unread: [23]\.(?s:.*)AS BEFORE' -does 'plays for a while' -scale 0.5 -list '"silentFrom": 6, "silentFor": 20' -then $askedThen
        Test-Run 'one that can''t be read for 30 seconds does' 'A -Only 7' 3 'The slot list couldn''t be read for 30 seconds, so the game closes(?s:.*)0 of 1 runs(?s:.*)unread: [4-9]\.(?s:.*)AS BEFORE' -does 'hangs' -scale 0.5 -list '"silentFrom": 6, "silentFor": 3600' -then $askedThen
        Test-Run 'when somebody else has the whole PC, the game closes at the first look' 'A -Only 7' 3 'The gap closed, so the game closes too: (?s:.*)whole by pid 600(?s:.*)0 of 1 runs(?s:.*)asked: 6, unread: 0\.(?s:.*)AS BEFORE' -does 'hangs' -scale 0.5 -list '"takenFrom": 6' -then $askedThen
        Test-Run 'a start waits 20 seconds for a list that can''t be read' 'A -Only 7' 0 '1 of 1 runs(?s:.*)unread: ([3-9]|1\d)\.(?s:.*)AS BEFORE' -list '"silentFrom": 1, "silentFor": 20' -then $askedThen
        Test-Run 'after 30 seconds nothing starts' 'A -Only 7' 2 'NOT STARTED: can''t tell whether the PC is free, as the modpack''s slot list couldn''t be read for 30 seconds(?s:.*)unread: ([4-9]|1\d)\.(?s:.*)AS BEFORE' -list '"silentFrom": 1, "silentFor": 3600' -then $askedThen
        Test-Run 'a start doesn''t wait when somebody else has the whole PC' 'A -Only 7' 2 'NOT STARTED:\s+modpack server or build: pack-1\s+whole by pid 600(?s:.*)asked: 2, unread: 0\.(?s:.*)AS BEFORE' -list '"takenFrom": 1' -then $askedThen
        Test-Run 'when the DLL of this folder changes, no further run starts' A 3 'Run 2 and what follows skipped: ShipCoop\.dll in this folder is not the one from the start any more(?s:.*)1 of 3 runs(?s:.*)AS BEFORE' -does 'builds meanwhile'
        Test-Run 'and when only its tests change neither' A 3 'Run 2 and what follows skipped: ShipCoop\.Tests\.dll in this folder is not the one from the start any more(?s:.*)1 of 3 runs(?s:.*)AS BEFORE' -does 'builds the tests meanwhile'
        Test-Run 'without a piece nothing starts, and nobody is asked' '' 2 'NOT STARTED: which piece\? They are A, (\w+, )*B, (\w+, )*Zip'
        Test-Run 'a run that isn''t in the piece is named' 'A -Only 2,9' 2 'piece A has no run 9\. It has 1, 2, 7'
        Test-Run 'a piece that doesn''t exist is named' 'A,XY' 2 'there is no piece XY\. They are A, (\w+, )*B, (\w+, )*Zip'
        # Every run of every piece, without playing it: run-local.ps1 knows its options, its ship is recorded before it, and the piece fits a gap.
        $knows = (Get-Command "$root\test\run-local.ps1").Parameters.Keys; $kept = @{}; $numbers = @{}; $odd = @()
        $list = @(powershell -NoProfile -ExecutionPolicy Bypass -File "$root\test\game-run.ps1" -List)
        $names = @($list | ForEach-Object { if ($_ -match '^(\w+)  run ') { $Matches[1] } } | Select-Object -Unique)
        foreach ($p in @($names | Where-Object { $_.Length -eq 1 }) + @($names | Where-Object { $_.Length -gt 1 })) {   # those with a longer name play what the others recorded
            $said = @($list | Where-Object { $_.StartsWith("$p  ") })
            foreach ($line in $said) {
                $m = [regex]::Match($line, '^\w+  run (\d+)  ([\d.]+) to ([\d.]+) minutes  run-local\.ps1 (.*?)(?:  plays (\S+)(?: or \S+)?)?(?:  keeps (\S+))?(?:  also beside others)?$')
                if (-not $m.Success) { if ($line -match '  run \d') { $odd += "not understood: $line" }; continue }
                $run, $least, $most, $options, $ship, $keep = 1..6 | ForEach-Object { $m.Groups[$_].Value }
                if ($numbers[$run]) { $odd += "run $run is there twice" }; $numbers[$run] = $true
                $call = [Management.Automation.Language.Parser]::ParseInput("x $options", [ref]$null, [ref]$null).Find({ $args[0] -is [Management.Automation.Language.CommandAst] }, $true)
                $call.CommandElements | Where-Object { $_ -is [Management.Automation.Language.CommandParameterAst] -and $knows -notcontains $_.ParameterName } | ForEach-Object { $odd += "run ${run}: run-local.ps1 has no -$($_.ParameterName)" }
                if ([double]$least -gt [double]$most) { $odd += "run ${run}: takes longer than it may" }
                if ($ship -and -not $kept[$ship]) { $odd += "run ${run}: nothing before it records $ship" }
                if (($options -match '-Role join') -ne [bool]($ship -and $options -notmatch '-Role host .*-Resume')) { $odd += "run ${run}: a guest needs a ship, and a host doesn't" }
                if ($keep) { $kept[$keep] = $true }
            }
            $need = [regex]::Match(($said -join "`n"), 'starts with at least ([\d.]+) minutes').Groups[1].Value
            if (-not $need -or [double]$need -gt 18) { $odd += "piece $p needs $need minutes of a gap of 20" }
        }
        Assert ($numbers.Count -gt 50 -and -not $odd) 'every run of every piece has options that exist, a ship that was recorded before, and a gap that is long enough' ("$($numbers.Count) runs`n" + ($odd -join "`n"))
        Test-Run 'a game that hangs is closed in time' C 3 'AS BEFORE(?s:.*)THE GAME HUNG(?s:.*)Result: none' -does 'hangs' -scale 0.02
        Test-Run 'somebody holds what a run says for a moment, and the piece goes on' 'A -Only 1,7' 0 '2 of 2 runs(?s:.*)Endings written down: 2(?s:.*)AS BEFORE' -does 'somebody holds what the run says' -then 'Get-Process Steam -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$PWD\*" } | Wait-Process; "Endings written down: $(@(Select-String local\game-run\*\run-?.txt -Pattern "How the game itself ended").Count)"'
        Test-Run 'a game that never starts leaves no test behind, and isn''t tried again' 'A -Only 1,7' 3 'Steam doesn''t start the game, so what follows is skipped(?s:.*)0 of 2 runs(?s:.*)AS BEFORE(?s:.*)THE GAME DID NOT START(?s:.*)Result: none' -does 'never starts' -scale 0.01
        # By hand, without game-run.ps1, which would clean up behind them: broken off as with Ctrl+C, at the start, and before it. The old DLL is put back here.
        $byHand = @'
function Look { "left: $((Get-ChildItem game\BepInEx\ShipCoop -File | ForEach-Object Name | Where-Object { $_ -match 'autotest|Tests' }) -join ' ')." }
$options = @{ Role = 'host'; Port = 1; Game = "$PWD\game"; GameProcess = '{game}'; PlayerFolder = "$PWD\own"; Launcher = "$PWD\game\Steam.exe" }
Remove-Item test\obj\FakePeer.exe
try { .\test\run-local.ps1 @options } catch { "No stand-in player, $(Look)" }
Copy-Item game\Steam.exe test\obj\FakePeer.exe
foreach ($p in 'bodies-old', 'coop-old', 'menus-old', 'leaving-old', 'dying-old', 'skip-old', 'builder-old', 'shot-1', 'shot-reactor') { [IO.File]::WriteAllText("$PWD\game\BepInEx\ShipCoop\$p.png", 'from an earlier run') }
$hand = [PowerShell]::Create().AddScript('param($at, $options) Set-Location $at; .\test\run-local.ps1 @options').AddArgument("$PWD").AddArgument($options)
$going = $hand.BeginInvoke()
for ($i = 0; $i -lt 600 -and -not (Test-Path game\BepInEx\ShipCoop\autotest.txt); $i++) { Start-Sleep -Milliseconds 100 }
Start-Sleep 3; "Under way, $(Look)"; $hand.Stop(); "Ctrl+C, $(Look)"
"Old pictures: $((Get-ChildItem game\BepInEx\ShipCoop -Filter *.png | ForEach-Object Name) -join ' ')."
$options.Launcher = "$PWD\game\Gone.exe"
try { .\test\run-local.ps1 @options } catch { "No Steam, $(Look)" }
[IO.File]::WriteAllText("$PWD\game\BepInEx\plugins\ShipCoop.dll", 'before')
'@
        Test-Run 'a run by hand that breaks off leaves no test behind, and no picture of an earlier run' '' 2 'No stand-in player, left: \.\s+Under way, left: autotest\.txt ShipCoop\.Tests\.dll\.\s+Ctrl\+C, left: \.\s+Old pictures: \.\s+No Steam, left: \.(?s:.*)AS BEFORE' -does 'never starts' -noCopy -before $byHand
        # run-lobby.ps1 takes no other Steam and no other game, so here they are put into it.
        $lobby = @'
$file = "$PWD\test\run-lobby.ps1"; $text = [IO.File]::ReadAllText($file); $was = "(Get-ItemProperty 'HKCU:\Software\Valve\Steam').SteamExe", 'Get-Process Shipbreaker', 'AddMinutes(3)'
if ($was | Where-Object { -not $text.Contains($_) }) { 'run-lobby.ps1 has changed'; exit 5 }
[IO.File]::WriteAllText($file, $text.Replace($was[0], '"$PWD\game\Steam.exe"').Replace($was[1], 'Get-Process {game}').Replace($was[2], 'AddSeconds(3)'))
.\test\run-lobby.ps1 -Start -Game "$PWD\game"
"left: $((Get-ChildItem game\BepInEx\ShipCoop -File | ForEach-Object Name | Where-Object { $_ -match 'autotest|Tests' }) -join ' ')."
[IO.File]::WriteAllText("$PWD\game\BepInEx\plugins\ShipCoop.dll", 'before')
'@
        Test-Run 'and so does a lobby that never comes' '' 2 'NO LOBBY\s+left: \.(?s:.*)AS BEFORE' -does 'never starts' -noCopy -before $lobby
        Test-Run 'a game that starts too late is closed' C 3 'AS BEFORE(?s:.*)THE GAME DID NOT START in time\. THE GAME HUNG' -does 'starts late' -scale 0.01
        $opened = '"opened: $((Get-Content game\starts.txt).Length) time"; Get-Content local\game-run\*\run-1.txt | Select-String "itself ended"'
        Test-Run 'somebody closes our game''s window: that is a stop, and nothing more opens' A 6 '(?s)^(?!.*Run 7:).*STOPPED BY THE OWNER: somebody closed the game''s window in run 1, so nothing more starts.*0 of 3 runs.*opened: 1 time.*0xC0000409, stopped by the owner.*AS BEFORE' -does 'somebody closes its window' -then $opened
        # A hidden run, on a desktop that nobody sees. What is wrong has to show: a window on the user's desktop, and a mouse that is held. Whether the registry is
        # kept apart depends on where this is started from, so here it is given. The PC has one mouse, also for the cases beside this one and for whoever sits there:
        # so only the case that is about it looks at it.
        $ownCopy = { Edit-File 'test\hidden.ps1' 'function Test-OwnRegistry {' 'function Test-OwnRegistry { return $true' }
        $apart = { Edit-File 'test\hidden.ps1' 'function Test-OwnRegistry {' 'function Test-OwnRegistry { return $true'; Edit-File 'test\hidden.ps1' 'static bool Holds(Rect r) {' 'static bool Holds(Rect r) { if (r.L > int.MinValue) return false;' }
        # The double-click, a moment after the game is there.
        $endsIt = @'
[IO.File]::WriteAllText("$PWD\ends.ps1", 'for ($i = 0; $i -lt 300 -and -not (Get-Process {game} -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 100 }; Start-Sleep 2; & ".\End the test run.cmd" -Game "$PWD\game" -GameProcess {game} *> ended.txt')
$ends = Start-Process powershell '-NoProfile -ExecutionPolicy Bypass -File ends.ps1' -PassThru -WindowStyle Hidden
'@
        $itSaid = '[void]$ends.WaitForExit(60000); Get-Content ended.txt'
        $never = 'A window of the game there: never\. On its own desktop: yes\. '
        Test-Run 'a hidden run is on its own desktop, and says how fast it was drawn beside one that was seen' 'A -Only 7 -Hidden' 0 "(?s)HIDDEN: \d+ looks.*$never.*Run 7, FRAMES: 100 a second.*The run is hidden.*The last one that was seen, 1201-seen: FRAMES: 90 a second.*1 of 1 runs.*AS BEFORE.*run-7/played\.txt: with the new build" -more { & $apart; New-Item -ItemType Directory -Force local\game-run\1201-seen | Out-Null; [IO.File]::WriteAllText("$(Get-Location)\local\game-run\1201-seen\run-7.txt", 'FRAMES: 90 a second. The run is seen') }.GetNewClosure() -does 'says how fast it was drawn'
        Test-Run 'a window of a hidden game on the user''s desktop closes it at once, and that counts as nobody''s stop' 'A -Hidden' 3 '(?s)^(?!.*(Run 7:|STOPPED BY)).*A window of the game showed up on the desktop of whoever uses the PC.*A window of the game there: YES, so it was closed.*RESULT FAIL.*0 of 3 runs.*AS BEFORE' -more { & $apart; Edit-File 'test\hidden.ps1' 'desktop = @"WinSta0\" + Name' 'desktop = @"WinSta0\Default"' }.GetNewClosure() -does 'is ended by hand'
        Test-Run 'a hidden run that holds the mouse is closed at once' 'A -Hidden' 3 '(?s)^(?!.*(Run 7:|STOPPED BY)).*The mouse was held.*The mouse held [1-9]\d* times, first at .*RESULT FAIL.*0 of 3 runs.*still held: False.*AS BEFORE' -more $ownCopy -does 'holds the mouse' -then 'Add-Type -AssemblyName System.Windows.Forms; "still held: $([Windows.Forms.Cursor]::Clip.Width -lt [Windows.Forms.SystemInformation]::VirtualScreen.Width)"'
        Test-Run 'a hidden run ends when somebody asks for it, and nothing more starts' 'A -Hidden' 6 '(?s)^(?!.*Run 7:).*STOPPED BY THE OWNER: somebody ended run 1 with -End.*0 of 3 runs.*The test run ends now.*It has ended.*AS BEFORE' -more $apart -does 'is ended by hand' -before $endsIt -then $itSaid
        # Whoever is at the PC doesn't see it, so they can start the game themselves. That one stays open: only the one that the run started is closed.
        # It is started here with -Outside, as a player's game has nothing of our temp folder.
        Test-Run 'the game that a player opens beside a hidden run stays open, ends the run, and everything is put back when they close it' 'A -Hidden' 3 '(?s)^(?!.*(Run 7:|STOPPED BY)).*Someone wants to play, so our game closes: \S+ is open a second time.*Theirs is open, with the build of this run in it.*0 of 3 runs.*open after ours had closed: True.*AS BEFORE' -more $apart -does 'is ended by hand' -before @'
[IO.File]::WriteAllText("$PWD\opens.ps1", 'for ($i = 0; $i -lt 300 -and -not (Get-Process {game} -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 100 }; Start-Sleep 3; $theirs = & ..\tools\own-temp.ps1 -Outside { Start-Process game\{game}.exe -PassThru }
for ($i = 0; $i -lt 300 -and @(Get-Process {game} -ErrorAction SilentlyContinue).Count -ne 1; $i++) { Start-Sleep -Milliseconds 100 }; Start-Sleep 3; "open after ours had closed: $(-not $theirs.HasExited)" > theirs.txt; Stop-Process -Id $theirs.Id')
Start-Process powershell '-NoProfile -ExecutionPolicy Bypass -File opens.ps1' -WindowStyle Hidden
'@ -then 'Get-Content theirs.txt'
        # The watch looks only at the start and at the end here, or the case would pass by luck: ours is over within a tenth of a second after it has said so.
        # Opened by run-local.ps1 itself here, right before it looks for the last time. Without a plan the stand-in is what a player opens, and shows the mod's box.
        $first = { & $apart; Edit-File 'test\hidden.ps1' 'over.WaitOne(100)' 'over.WaitOne(60000)'; Edit-File 'test\run-local.ps1' '    # Somebody can have opened the game themselves' '    [IO.File]::WriteAllText("$PSScriptRoot\theirs.txt", (& "$PSScriptRoot\..\..\tools\own-temp.ps1" -Outside { Start-Process "$Game\$GameProcess.exe" -PassThru }).Id); Start-Sleep 2 # Somebody can have opened the game themselves' }.GetNewClosure()
        Test-Run 'a game that a player opens just before the hidden one stays open, and ours never starts' 'A -Hidden' 3 '(?s)^(?!.*(Run 7:|STOPPED BY)).*Someone wants to play, so our game closes: \S+ is open a second time.*Theirs is open, with the build of this run in it.*0 of 3 runs.*open then: 1, and it is theirs True.*AS BEFORE' -does 'is ended by hand' -more $first -before @'
[IO.File]::WriteAllText("$PWD\opens.ps1", 'for ($i = 0; $i -lt 600 -and -not (Test-Path test\theirs.txt); $i++) { Start-Sleep -Milliseconds 100 }; Start-Sleep 8; $still = @(Get-Process {game} -ErrorAction SilentlyContinue)
"open then: $($still.Count), and it is theirs $("$($still[0].Id)" -eq (Get-Content test\theirs.txt))" > theirs.txt; $still | Stop-Process')
Start-Process powershell '-NoProfile -ExecutionPolicy Bypass -File opens.ps1' -WindowStyle Hidden
'@ -then 'Get-Content theirs.txt; Remove-Item test\theirs.txt'
        Test-Run 'somebody at the PC is no reason to end a hidden run, or to wait with it' 'Hull -Hidden' 0 '(?s)^(?!.*Somebody uses the PC).*beside others.*1 of 1 runs.*AS BEFORE' -beside -more $apart -then 'Stop-Process -Id $uses.Id' -before '$uses = Start-Process powershell -PassThru "-NoProfile -Command foreach (`$i in 1..90) { (Get-Item -LiteralPath ''$PWD\used.txt'').LastWriteTime = Get-Date; Start-Sleep 1 }" -WindowStyle Hidden; Start-Sleep 2'
        Test-Run 'nothing is hidden where the registry isn''t kept apart' 'A -Hidden' 2 '(?s)NOT STARTED:.*into the player''s own registry.*AS BEFORE' -more { Edit-File 'test\hidden.ps1' 'function Test-OwnRegistry {' 'function Test-OwnRegistry { return $false' }
        Test-Run 'a run that opens the game as a player does can''t be hidden' 'Hand -Only 213 -Hidden' 2 '(?s)NOT STARTED:.*run 213: it opens the game as a player does.*AS BEFORE' -more $apart
        Test-Run 'without a run there is nothing to end' '-End' 2 'No test run of ours is under way(?s:.*)AS BEFORE'
        Test-Run 'and so it is when they end it in the Task Manager, also with -Continue' 'A -Continue' 6 '(?s)^(?!.*Run 7:).*STOPPED BY THE OWNER.*opened: 1 time.*AS BEFORE' -does 'somebody ends it in the Task Manager' -then $opened
        Test-Run 'a game that crashes doesn''t stop the other runs' A 3 'Run 2 skipped: run 1 of piece A left no ship(?s:.*)Run 7 ended(?s:.*)0 of 3 runs(?s:.*)AS BEFORE' -does 'crashes'
        Test-Run 'a run that fails at once doesn''t keep the DLL from coming back' C 3 'Run 6: run-local\.ps1 ended without a word about the player''s saves, so this run counts as not made(?s:.*)exit code 1(?s:.*)Still to make: run 6(?s:.*)0 of 1 runs(?s:.*)AS BEFORE' -more { Edit-File 'test\run-local.ps1' "`$ErrorActionPreference = 'Stop'" "throw 'broken on purpose'" }
        Test-Run 'when the gap closes early, so does the game' A 3 'The gap closed, so the game closes too(?s:.*)0 of 3 runs(?s:.*)AS BEFORE(?s:.*)THE GAME HUNG' -does 'hangs' -closes 20 -scale 0.5
        Test-Run 'when someone opens Minecraft, our game makes room' A 3 'Someone wants to play, so our game closes: Client(?s:.*)0 of 3 runs(?s:.*)AS BEFORE(?s:.*)THE GAME HUNG' -does 'hangs while someone opens Minecraft' -scale 0.5
        # On any other PC: no list of who uses it, so no gap that could close, and no minutes to count.
        Add-Case 'without a list of who uses the PC, -List says what there is' { Remove-List } '.\test\game-run.ps1 -List' 0 '(?m)^A  run 1  ' -Loose
        Test-Run 'and a piece makes its runs' A 0 '(?s)Piece A starts\. .*3 of 3 runs.*AS BEFORE' -noList -until ''
        Test-Run 'and somebody who opens another game there has the PC' A 3 'Someone wants to play, so our game closes: Client(?s:.*)0 of 3 runs(?s:.*)AS BEFORE(?s:.*)THE GAME HUNG' -does 'hangs while someone opens Minecraft' -scale 0.5 -noList -until '' -before 'Start-Process powershell "-NoProfile -Command foreach (`$i in 1..900) { if (Get-Process {game} -ErrorAction SilentlyContinue) { Start-Process ''$PWD\game\Client{game}.exe''; break }; Start-Sleep -Milliseconds 200 }" -WindowStyle Hidden'
        Test-Run 'and nobody there can keep a place for us' 'H -Only 35 -Place' 2 'NOT STARTED:\s+this PC has no list of who uses it(?s:.*)AS BEFORE' -noList
        $busyFor3 = { [IO.File]::WriteAllText("$(Get-Location)\looks.txt", '3'); [IO.File]::AppendAllText("$(Get-Location)\tools\quiet-pc.ps1", @'

function Get-Cores([string[]]$Names) {
    $looks = [int](Get-Content "$PSScriptRoot\..\looks.txt")
    if ($looks -le 0 -or -not (Test-Path "$PSScriptRoot\..\local\game-run\*\run-12.txt")) { return 0 }
    [IO.File]::WriteAllText("$PSScriptRoot\..\looks.txt", "$($looks - 1)"); 100000
}
'@) }
        Test-Run 'and a processor that is busy for a moment between two runs is waited for' 'E,H -Only 12,35' 0 'Run 12 ended .*DONE(?s:.*)Run 35 waits up to \S+ seconds for a quieter processor: the processor is busy(?s:.*)Run 35 ended .*DONE(?s:.*)2 of 2 runs(?s:.*)AS BEFORE' -noList -until '' -more $busyFor3
        # The version to test, which a person plays. There is no gap and no place for it, and it doesn't ask for one.
        $seen = 'Get-Content seen.txt; "copies of the saves: $((Get-ChildItem ..\local\owner-saves-*\Saves\Profiles\me.lpw | ForEach-Object { [IO.File]::ReadAllText($_.FullName) }) -join ", ")"'
        Test-Run 'the version to test: they play with copies, nothing ends their game, everything comes back, and what they set is there the next time' '-Play alone' 0 'Copied the player''s saves(?s:.*)ended as it should, 0(?s:.*)your own saves are untouched(?s:.*)ended as it should, 0(?s:.*)your own saves are untouched(?s:.*)The copy: a career; values: none; settings: settings; the new build\. The copy: a career; values: theirs; settings: their gore; the new build\. \s+copies of the saves: a career, a career(?s:.*)AS BEFORE(?s:.*)the player has a career, quiet' -age -1 -scale 0.01 -noCopy -then "{run}`n$seen"
        Test-Run 'the version to test with a stand-in: it comes again after a session has ended, and goes with the game' '-Play crew' 0 'your own saves are untouched(?s:.*)join as Test-Dummy with LOCALTEST and 9\. join as Test-Dummy with LOCALTEST and 9\. \s(?s:.*)AS BEFORE' -noCopy -then "Get-Content hurts.txt; ''"
        Test-Run 'the version to test with a stand-in that can''t start: it says so once, the game goes on, and everything comes back' '-Play crew' 0 "The stand-in couldn't start(?!(?s:.*)The stand-in couldn't start)(?s:.*)ended as it should, 0(?s:.*)your own saves are untouched(?s:.*)AS BEFORE" -noCopy -more { [IO.File]::WriteAllText("$PWD\test\obj\FakePeer.exe", 'no program') }
        Test-Run 'the version to test, tried once by a run of ours: with copies of the saves, which are gone afterwards' 'Hand' 0 '3 of 3 runs(?s:.*)AS BEFORE(?s:.*)the player has a career, quiet(?s:.*)run-211/found\.txt: had career, patches in the log, without videos(?s:.*)run-212/found\.txt: had career, patches in the log, without videos'
        $played = '"played: $(Test-Path seen.txt), copies of the saves: $(@(Get-ChildItem ..\local\owner-saves-* -ErrorAction SilentlyContinue).Count), runs: $(@(Get-ChildItem local\game-run -Directory -ErrorAction SilentlyContinue).Count)"'
        $underWay = @'
$first = Start-Process powershell ('-NoProfile -ExecutionPolicy Bypass -Command ' + '.\test\game-run.ps1 A -Only 7 {how}'.Replace('"', '\"')) -PassThru -WindowStyle Hidden
for ($i = 0; $i -lt 900 -and -not (Get-Process {game} -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 100 }
'@
        Test-Run 'the version to test waits for a run of ours to close' '-Play alone' 0 'A test run of ours is under way(?s:.*)your own saves are untouched(?s:.*)The copy: a career(?s:.*)AS BEFORE(?s:.*)Result: DONE' -scale 1 -then $seen -before $underWay
        Test-Run 'with -OnlyCheck the version to test doesn''t wait for that run either' '-Play alone -OnlyCheck' 2 'It would wait: a test run of ours is under way(?s:.*)played: False, copies of the saves: 0, runs: 1\s(?s:.*)AS BEFORE(?s:.*)Result: DONE' -scale 1 -then "$played`n[void]`$first.WaitForExit(120000)" -before $underWay
        Test-Run 'the version to test with -OnlyCheck: no game, no copy, and nothing is put in' '-Play crew -OnlyCheck' 0 'It would start: the version to test, SHA-256 \w{12}, with copies of your saves and a stand-in player\s+played: False, copies of the saves: 0, runs: 0(?s:.*)AS BEFORE' -noCopy -then $played
        Test-Run 'and beside an open game it says that it can''t' '-Play alone -OnlyCheck' 2 'NOT STARTED: the game is open already(?s:.*)the game still runs' -does 'the player plays' -noCopy -before 'Start-Process game\{game}.exe -WindowStyle Hidden; Start-Sleep 2'
        Test-Run 'the version to test doesn''t start beside an open game, and leaves that alone' '-Play alone' 2 'NOT STARTED: the game is open already(?s:.*)the game still runs' -does 'the player plays' -noCopy -before 'Start-Process game\{game}.exe -WindowStyle Hidden; Start-Sleep 2'
        Test-Run 'the version to test leaves nothing behind when the game never starts' '-Play alone' 1 'the game did not start(?s:.*)AS BEFORE' -does 'never starts' -scale 0.02 -noCopy
        Test-Run 'the version to test says when their own saves differ afterwards' '-Play alone' 1 "NOT AS IT SHOULD BE(?s:.*)Saves\\Profiles\\me\.lpw is different(?s:.*)ShipCoop-saves-changed\.txt" -does 'changes the saves' -noCopy
        Test-Run 'the version to test lets them change the game''s own options, and neither the next start nor a run of ours stops at that' '-Play alone' 0 'What you changed in the game''s own options stays(?s:.*)your own saves are untouched(?s:.*)Since the copy of [^:]*:\d\d: nothing else changed(?s:.*)your own saves are untouched(?s:.*)1 of 1 runs(?s:.*)AS BEFORE(?s:.*)the player has a career, louder' -does 'changes the options' -noCopy -before '{run}' -then '.\test\game-run.ps1 A -Only 7 {how}'
        Test-Run 'the version to test still stops everything when a save changed together with the options' '-Play alone' 1 'NOT AS IT SHOULD BE(?s:.*)Saves\\Profiles\\me\.lpw is different(?s:.*)user_config\.ini is different(?s:.*)ShipCoop-saves-changed\.txt' -does 'changes the saves and changes the options' -noCopy
        # The PC goes off, or somebody closes the window: the script is gone in the middle, and with it whoever puts everything back.
        $handKill = @'
$first = Start-Process powershell ('-NoProfile -ExecutionPolicy Bypass -Command ' + '.\test\game-run.ps1 -Play alone {how}'.Replace('"', '\"')) -PassThru -WindowStyle Hidden
for ($i = 0; $i -lt 900 -and -not (Test-Path seen.txt); $i++) { Start-Sleep -Milliseconds 100 }
Start-Sleep 3; cmd /c "taskkill /F /PID $($first.Id) 2>&1" | Out-Null
"left in the game: $(@(Get-Content game\BepInEx\ShipCoop-open.txt)[4].Replace("$PWD", 'here')), $(if ((Get-FileHash ShipCoop.dll).Hash -eq (Get-FileHash game\BepInEx\plugins\ShipCoop.dll).Hash) { 'and it is the build of the test' })"
.\test\game-run.ps1 -PutBack {how}
"exit code $LASTEXITCODE"
Get-Process {game} | Stop-Process -Force; Start-Sleep 1
'@
        Test-Run 'the version to test, killed in the middle while they changed options: the way back is in the game, works once they have closed it, and a second time does nothing' '-PutBack' 0 'left in the game: put back: powershell -NoProfile -ExecutionPolicy Bypass -File "here\\test\\game-run\.ps1" -PutBack, and it is the build of the test(?s:.*)NOT STARTED: the version to test is still open(?s:.*)exit code 2(?s:.*)ended before it could put everything back(?s:.*)The DLL from before is back(?s:.*)There is nothing to put back(?s:.*)AS BEFORE(?s:.*)the player has a career, louder' -does 'hangs, and changes the options' -scale 1 -noCopy -before $handKill -then '{run}'
        Test-Run 'the version to test, killed after a save changed: everything comes back, and that stops the next start' '-PutBack' 1 'LOOK AT THIS FIRST: (?s:.*)me\.lpw is different(?s:.*)The DLL from before is back(?s:.*)ShipCoop-saves-changed\.txt' -does 'hangs, and changes the saves' -scale 1 -noCopy -before $handKill
        Test-Run 'the version to test, left in the game: the mod says so before the menu' 'Hand -Only 213' 0 '1 of 1 runs(?s:.*)closes it before its menu: RESULT PASS(?s:.*)AS BEFORE' -then 'Get-Content local\game-run\*\run-213.txt'
        Test-Run 'the version to test, left in the game: a mod that says nothing of it is seen' 'Hand -Only 213' 5 'closes it before its menu: RESULT FAIL(?s:.*)AS BEFORE' -does "says nothing of a test's build" -then 'Get-Content local\game-run\*\run-213.txt'
        # The zip for friends, as tools\release.ps1 names it, with one file in it.
        $aZip = "New-Item -ItemType Directory dist, z\BepInEx\plugins | Out-Null; Copy-Item {0} z\BepInEx\plugins; Compress-Archive z\BepInEx `"dist\MandatoryTeamBuilding-`$([regex]::Match([IO.File]::ReadAllText('src\Plugin.cs'), 'Version = `"([^`"]+)').Groups[1].Value)-`$(powershell -NoProfile -ExecutionPolicy Bypass -File tools\build-id.ps1 ShipCoop.dll)-for-friends.zip`""
        Test-Run 'the zip for friends is what the game starts with, and no test' 'Zip' 0 '1 of 1 runs(?s:.*)The zip for friends, unpacked into the game: version [\d.]+, build \w{8}, at the main menu, Patched 5 of 5 places: RESULT PASS(?s:.*)AS BEFORE(?s:.*)with BepInEx, with our mod' -before ($aZip -f 'ShipCoop.dll') -then 'Get-Content local\game-run\*\run-214.txt'
        Test-Run 'a zip for friends without the mod is seen, as the old mod isn''t left there, and nothing else gets into the game' 'Zip' 5 'NOT COPIED, as the zip has more or less than the mod: BepInEx\\plugins\\README\.md(?s:.*)nothing patched: RESULT FAIL(?s:.*)AS BEFORE(?s:.*)without our mod' -before ($aZip -f 'README.md') -then 'Get-Content local\game-run\*\run-214.txt'
        Test-Run 'a kept DLL that was damaged is reported, loudly' C 1 'NOT AS IT WAS BEFORE(?s:.*)missing or damaged(?s:.*)CHANGED: the DLL' -does 'damages the kept DLL'
        Test-Run 'a game that the player opens is left alone, and that is said' C 1 'NOT AS IT WAS BEFORE(?s:.*)a game that isn''t ours, or that a killed run left, is open(?s:.*)the game still runs' -does 'the player plays'
        # The player's own saves and settings, compared with the copy from before the first run. Nothing of them is ever put back.
        $blocked = 'CHANGED: the files: BepInEx\.cfg checklist\.txt local\.shipcoop\.cfg old\.txt ShipCoop\.dll ShipCoop-saves-changed\.txt\s+'
        Test-Run 'changed saves are reported, and no further run starts until somebody has looked' 'A -Only 1,7' 1 "NOT AS IT WAS BEFORE(?s:.*)Run 1: the player's own saves or settings count as changed\. run-local\.ps1 says that they changed; Saves\\Profiles\\me\.lpw is different, written at 2\S+ \S+\. The copy from before, of 2\S+ \S+: \S+\\copy\s(?s:.*)1 of 2 runs(?s:.*)NOT STARTED: Run 1: the player's own(?s:.*)$($blocked)the player has a shift more, quiet" -does 'changes the saves' -then '{run}'
        Test-Run 'a changed settings file is noticed too, though run-local.ps1 doesn''t look at it' 'A -Only 1,7' 1 "Run 1: the player's own saves or settings count as changed\. user_config\.ini is different, written(?s:.*)1 of 2 runs(?s:.*)$($blocked)the player has a career, louder(?s:.*)Result: DONE" -does 'changes the options'
        # What our mod still owes the player as a guest. run-local.ps1 doesn't look at it either.
        Test-Run 'kept pay that a run made is noticed, though the player had none' 'A -Only 1,7' 1 "Run 1: the player's own saves or settings count as changed\. Ship Co-op kept pay\.txt is new, written at 2\S+ \S+\. (?s:.*)1 of 2 runs(?s:.*)$($blocked)the player has a career, quiet(?s:.*)Result: DONE" -does 'changes the kept pay'
        Test-Run 'the player''s kept pay is copied with the saves, and a run that changed it is noticed' 'A -Only 1,7' 1 "Copied the player's saves and settings, 3 files, (?s:.*)Run 1: the player's own saves or settings count as changed\. Ship Co-op kept pay\.txt is different, written at 2\S+ \S+\. (?s:.*)1 of 2 runs(?s:.*)the copy has owed(?s:.*)$($blocked)the player has a career, quiet" -does 'changes the kept pay' -more { [IO.File]::WriteAllText("$((Get-Location).Path)\own\Ship Co-op kept pay.txt", 'owed') } -then '"the copy has $([IO.File]::ReadAllText("$PWD\copy\Ship Co-op kept pay.txt"))"'
        Test-Run 'changed saves are noticed when run-local.ps1 is killed before its last lines' 'A -Only 1,7' 1 "Run 1: the player's own saves or settings count as changed\. Saves\\Profiles\\me\.lpw is different(?s:.*)0 of 2 runs(?s:.*)$($blocked)the player has a shift more" -does 'changes the saves' -more { Edit-File 'test\run-local.ps1' '"Result: $(if' 'Stop-Process -Id $PID -Force; "Result: $(if' }
        Test-Run 'with unchanged saves the runs go on after that, and its open game is closed first' 'A -Only 1,7' 3 "Run 1: run-local\.ps1 ended without a word about the player's saves, so this run counts as not made\. They are as they were at the start of the night(?s:.*)Run 7 ended(?s:.*)Result: DONE(?s:.*)Still to make: run 1\.(?s:.*)1 of 2 runs(?s:.*)AS BEFORE(?s:.*)the player has a career, quiet(?s:.*)run-7/played\.txt" -does 'hangs as the host' -more { Edit-File 'test\run-local.ps1' 'if ($running) { $started = $true }' 'if ($running) { $started = $true; if ($Role -eq "host") { Stop-Process -Id $PID -Force } }' }
        Test-Run 'an error in the script itself doesn''t count as changed saves' 'A -Only 7' 1 'NOT AS IT WAS BEFORE(?s:.*)this script failed: made up(?s:.*)0 of 1 runs(?s:.*)AS BEFORE' -more { Edit-File 'test\game-run.ps1' '$text = [string](Use-Held { Get-Content "$out\run-$n.txt" -Raw })' 'throw "made up"' }
        Test-Run 'changed saves are noticed when the whole script was killed' 'A -Only 7' 1 "LOOK AT THIS FIRST: A run that was killed: the player's own saves or settings count as changed\. Saves\\Profiles\\me\.lpw is different(?s:.*)The DLL from before is back(?s:.*)NOT STARTED: A run that was killed(?s:.*)$($blocked)the player has a shift more" -does 'hangs, changes the saves' -scale 1 -before $kill
        Test-Run '-PutBack says so too' '-PutBack' 1 "LOOK AT THIS FIRST: A run that was killed: the player's own(?s:.*)The DLL from before is back(?s:.*)$($blocked)the player has a career, louder" -does 'hangs, changes the options' -scale 1 -before $kill
        Test-Run 'a later gap compares with the start of the night, not with the last run' 'A -Only 7' 1 "1 of 1 runs(?s:.*)NOT STARTED: Before the first run: the player's own saves or settings count as changed\. Saves\\Profiles\\me\.lpw is gone; Saves\\Profiles\\two\.lpw is new, written at(?s:.*)the first time: 1(?s:.*)NOT STARTED: Before the first run: (?s:.*)me\.lpw is gone(?s:.*)$blocked" -before '{run}
Rename-Item own\Saves\Profiles\me.lpw two.lpw
{run}
"the first time: $LASTEXITCODE"
Remove-Item game\BepInEx\ShipCoop-saves-changed.txt' -then 'Copy-Item own\Saves\Profiles\two.lpw own\Saves\Profiles\me.lpw'
        Test-Run 'when the list from before is gone, that counts as changed' 'A -Only 1,7' 1 "Run 1: the player's own saves or settings count as changed\. they can't be compared: (?s:.*)1 of 2 runs(?s:.*)$blocked" -does 'loses the list'
        Test-Run 'what Steam itself keeps with the saves may change' 'A -Only 7' 0 '1 of 1 runs(?s:.*)AS BEFORE(?s:.*)the player has a career, quiet' -does 'changes what Steam keeps'
        Test-Run 'nothing starts without a copy of the saves' 'A -Only 7' 2 'NOT STARTED:\s+there is no copy of the player''s saves from the last 12 hours(?s:.*)AS BEFORE' -noCopy
        Test-Run 'nothing starts with a copy from another day, and a new one says what changed since' 'A -Only 7' 0 'NOT STARTED:\s+there is no copy of the player''s saves from the last 12 hours(?s:.*)NOT COPIED: \S+\\copy is there already(?s:.*)Copied the player''s saves and settings, 2 files, and the copy has the same hashes: \S+\\copy2\s(?s:.*)Since the copy of 2\S+ \S+: Saves\\Profiles\\me\.lpw is different, written(?s:.*); nothing else changed(?s:.*)1 of 1 runs(?s:.*)AS BEFORE' -before '(Get-Item game\BepInEx\ShipCoop-saves-before.csv).LastWriteTime = (Get-Date).AddHours(-13); [IO.File]::WriteAllText("$PWD\own\Saves\Profiles\me.lpw", "played")
{run}
.\test\game-run.ps1 -KeepSaves copy {how}
.\test\game-run.ps1 -KeepSaves copy2 {how}
if ((Get-FileHash own\Saves\Profiles\me.lpw).Hash -ne (Get-FileHash copy2\Saves\Profiles\me.lpw).Hash -or -not (Test-Path copy2\user_config.ini)) { "NO COPY"; exit 5 }'
        Test-Run '-OnlyCheck names changed saves, and changes nothing' 'A -Only 7 -OnlyCheck' 1 'NOT STARTED: the player''s own saves or settings changed: user_config\.ini is different(?s:.*)AS BEFORE' -before '[IO.File]::WriteAllText("$PWD\own\user_config.ini", "loud")'
        Test-Run 'nothing starts without a gap' A 2 'NOT STARTED:\s+the gap for us isn''t open(?s:.*)AS BEFORE' -age -1
        Test-Run 'nothing starts when too little of the gap is left' A 2 'NOT STARTED:\s+only \d minutes of the gap are left, this needs 10(?s:.*)AS BEFORE' -age 12 -scale 1
        Test-Run 'nothing starts when the game has to be closed too soon' A 2 'NOT STARTED:\s+the game has to be closed by(?s:.*)AS BEFORE' -until 'AddMinutes(5)' -scale 1
        Test-Run 'nothing starts while another worktree has a build in the game' C 2 'NOT STARTED: (?s:.*)has a build in the game(?s:.*)CHANGED: the files: BepInEx\.cfg checklist\.txt local\.shipcoop\.cfg old\.txt ShipCoop\.dll state\.json' -more { New-Item -ItemType Directory game\BepInEx\ShipCoop-deploy | Out-Null; [IO.File]::WriteAllText("$PWD\game\BepInEx\ShipCoop-deploy\state.json", '{ "from": "C:\\other", "installed": "x", "previous": "" }') }
    }

    if ($Only -in '', 'build') {
        Add-Case 'the converter for clips passes its own test' { } 'python -I -B tools\test_glb2clip.py' 0 '(?m)^OK'
        # Every test group, broken one at a time, in its own source.
        $groups = @([regex]::Matches(((Get-ChildItem "$root\test" -Filter *.cs | ForEach-Object { [IO.File]::ReadAllText($_.FullName) }) -join "`n"), '(?m)^ +\[Group\("(\w+)"\)\]') | ForEach-Object { $_.Groups[1].Value })
        if ($groups.Count -lt 10) { throw "test-tools.ps1 found only $($groups.Count) test groups" }
        foreach ($g in $groups) {
            $spoil = {
                foreach ($f in Get-ChildItem test -Filter *.cs) {
                    $text = [IO.File]::ReadAllText($f.FullName)
                    [IO.File]::WriteAllText($f.FullName, ($text -replace "(\[Group\(`"$g`"\)\](?:[ \t]*//[^\r\n]*)?\s+static void \w+\(\)\s+\{)", '$1 Test("sabotage", () => { throw new System.Exception("broken on purpose"); });'))
                }
            }.GetNewClosure()
            Add-Case "a failure in the test group $g fails its run" $spoil ".\build.ps1 -Test $g" 1 "== $g FAILED(?s:.*)FAIL sabotage(?s:.*)The offline tests failed"
        }
        $build = ".\build.ps1 -Game '$Game'"
        Add-Case 'one failing test fails the whole build, and leaves no DLL' { Edit-File 'test\HitTests.cs' 'Test("a beam through' 'Test("sabotage", () => { throw new Exception("broken on purpose"); }); Test("a beam through'; Add-Text 'ShipCoop.dll' 'old'; Add-Text 'ShipCoop.Tests.dll' 'old' } "try { $build } catch { `"`$_`" }; if (Test-Path ShipCoop*.dll) { exit 5 }; exit 1" 1 'TEST GROUPS FAILED: hits(?s:.*)The offline tests failed'
        Add-Case 'a group without tests fails' { Add-Text 'test\Empty.cs' 'namespace ShipCoop { static partial class Tests { [Group("empty")] static void Empty() { } } }' } '.\build.ps1 -Test' 1 'TEST GROUPS FAILED: empty'
        Add-Case 'a group that doesn''t exist fails' { } '.\build.ps1 -Test gapz' 1 'No such test group: gapz'
        Add-Case 'a warning in the mod fails the build' { Add-Text 'src\New.cs' 'namespace ShipCoop { class New { void M() { int unused; } } }' } "$build -NoTests" 1 'src\\New\.cs\(1,\d+\): error CS0168(?s:.*)ShipCoop did not compile'
        Add-Case 'a new source file, in a new folder, is in the build' { Add-Text 'src\Body\New.cs' 'namespace ShipCoop { class New { int x = "no"; } }' } "$build -NoTests" 1 'New\.cs(?s:.*)ShipCoop did not compile'
        Add-Case 'C# newer than 9 fails the build' { Add-Text 'src\New.cs' 'namespace ShipCoop; class New { }' } "$build -NoTests" 1 'New\.cs(?s:.*)not available in C# 9\.0(?s:.*)ShipCoop did not compile'
        $planted = @'
using System; using System.IO; using System.Linq; using UnityEngine;
namespace ShipCoop
{
    class PlantedBase : IDisposable { public virtual void Dispose() { } }
    class Planted : PlantedBase
    {
        public Planted Next;
        [Flags] enum One { X = 1 }
        [Flags] enum Two { Y = 1 }
        static bool Same(int a, int b) { return ReferenceEquals(a, b); }
        static object Cast(int[] a) { return a.Cast<string>().ToArray(); }
        static void Read(Stream s, byte[] b) { s.Read(b, 0, b.Length); }
        static void Again() { try { Again(); } catch (Exception e) { Again(); throw e; } }
        public override void Dispose() { }
        static void Last() { try { Again(); } finally { throw new Exception("x"); } }
        static string Text(int a) { return string.Format("{0} {1}", a); }
        static bool Nan(float f) { return f == float.NaN; }
        void Both() { Next.Next = Next = null; }
        static bool Flag(One o) { return ((Enum)o).HasFlag(Two.Y); }
        static bool Never(Vector3 v) { return v == null; }
    }
}
'@
        $rules = @([regex]::Matches([IO.File]::ReadAllText("$root\.editorconfig"), '(?m)^dotnet_diagnostic\.(\w+)\.severity = error') | ForEach-Object { $_.Groups[1].Value }) + 'CS8073'
        if ($rules.Count -lt 11) { throw "test-tools.ps1 found only $($rules.Count) rules in .editorconfig" }
        Add-Case "each of the analyzers' rules stops the build" { Add-Text 'src\Planted.cs' $planted } "$build -NoTests" 1 (($rules | ForEach-Object { "(?=(?s:.*)Planted\.cs\(\d+,\d+\): error $_)" }) -join '')
        Add-Case 'a build that wants a package fails, and downloads nothing' { Edit-File 'ShipCoop.csproj' '  <ItemGroup>' '  <ItemGroup><PackageReference Include="Newtonsoft.Json" Version="13.0.3" />' } "$build -NoTests" 1 'NU1100(?s:.*)Newtonsoft\.Json(?s:.*)ShipCoop did not compile'
        Add-Case 'a file in Core that uses the game fails the build' { Add-Text 'src\Core\New.cs' 'namespace ShipCoop { class New { UnityEngine.Vector3 at; } }' } '.\build.ps1 -Test hits' 1 'Core\\New\.cs(?s:.*)Tests did not compile'
        # More folders than now, as looking through them side by side is what could change the order of the files.
        Add-Case 'the same source has the same build number in every folder' {
            foreach ($n in 1..12) { Add-Text "src\Part$n\Deep\New$n.cs" "namespace ShipCoop { class New$n { } }"; Add-Text "src\Part$n\Old$n.cs" "namespace ShipCoop { class Old$n { } }" }
            $files = Get-ChildItem -Force | Where-Object Name -ne '.git'
            foreach ($there in 'other\a b', 'other\deeper\still\c') { New-Item -ItemType Directory $there | Out-Null; $files | Copy-Item -Destination $there -Recurse; Copy-Item ..\tools (Split-Path $there) -Recurse }
        } "foreach (`$f in '.', 'other\a b', 'other\deeper\still\c') { & `"`$f\build.ps1`" -Game '$Game' -NoTests; `$ids += @(powershell -NoProfile -ExecutionPolicy Bypass -File tools\build-id.ps1 `"`$f\ShipCoop.dll`") }; `"numbers: `$ids`"; if (@(`$ids | Select-Object -Unique).Count -ne 1) { exit 1 }; exit 0" 0 'numbers: ([0-9a-f]{8}) \1 \1'
        # The third look at the list is the first one that finds the PC free.
        $wholeFirst = 'const fs = require("fs"), f = __dirname + "/asked.txt", n = fs.existsSync(f) ? +fs.readFileSync(f, "utf8") : 0; fs.writeFileSync(f, String(n + 1)); for (const s of ["pack-1 ", "bare   ", "build-1"]) console.log(`  ${s} ${n < 2 ? "whole by pid 5 since 05:34 UTC (a timed run (up to 30 min))" : "free"}`); console.log("  waiting for the whole computer: pid 9 (another)")'
        Add-Case 'a build waits while someone has the whole PC, and goes on after' { [IO.File]::WriteAllText("$PWD\slots.js", $wholeFirst) } '.\build.ps1 -Test hits -SlotTool .\slots.js; "asked $(Get-Content asked.txt)"' 0 'Waiting, as someone has the whole PC: whole by pid 5 since 05:34 UTC \(a timed run(?s:.*)Going on(?s:.*)== hits(?s:.*)passed(?s:.*)asked 3'
        # A list of Steam's, made up, in which a game is open. The second look at the slot list closes it.
        $played = "HKCU:\Software\ShipCoop-test-$PID-played"
        $closes = 'const fs = require("fs"), f = __dirname + "/asked.txt", n = fs.existsSync(f) ? +fs.readFileSync(f, "utf8") : 0; fs.writeFileSync(f, String(n + 1)); if (n == 1) require("child_process").execFileSync("reg", ["add", "HKCU\\Software\\{key}\\20", "/v", "Running", "/t", "REG_DWORD", "/d", "0", "/f"]); console.log("  pack-1  free\n  bare    free\n  build-1 free")'.Replace('{key}', (Split-Path $played -Leaf))
        Add-Case 'a build waits while a game is open, and a while longer' { [IO.File]::WriteAllText("$PWD\slots.js", $closes) } "New-Item '$played\20' -Force | Out-Null; Set-ItemProperty '$played\20' Running 1; Set-ItemProperty '$played\20' Name Open; try { .\build.ps1 -Test hits -SlotTool .\slots.js -SteamApps '$played' -AfterGame 0.4 } finally { Remove-Item '$played' -Recurse }; `"asked `$(Get-Content asked.txt)`"" 0 'Waiting, as another game is open on Steam: Open \(20\)(?s:.*)Waiting, as a game closed less than 0\.4 minutes ago(?s:.*)Going on(?s:.*)== hits(?s:.*)passed(?s:.*)asked [3-9]'
        $stillFirst = 'const fs = require("fs"), f = __dirname + "/asked.txt"; if (!fs.existsSync(f)) { fs.writeFileSync(f, "1"); console.log("EVERYTHING STANDS STILL: the author\u0027s game closed at 05:34: nothing starts before 05:39, in case it is started again"); } console.log("  pack-1  free\n  bare    free\n  build-1 free")'
        Add-Case 'a build waits while the modpack stands still for its player' { [IO.File]::WriteAllText("$PWD\slots.js", $stillFirst) } '.\build.ps1 -Test hits -SlotTool .\slots.js' 0 'Waiting, as the modpack''s list says: EVERYTHING STANDS STILL: the author''s game closed at 05:34(?s:.*)Going on(?s:.*)== hits(?s:.*)passed'
        Add-Case 'a build doesn''t take a broken slot list for a free PC' { [IO.File]::WriteAllText("$PWD\slots.js", 'process.exit(1)') } '.\build.ps1 -Test hits -SlotTool .\slots.js' 1 'Can''t tell whether someone has the whole PC'
        Add-Case 'nor a list that isn''t where the setting says' { Invoke-Git config --local mtb.slotList "$(Get-Location)\moved.js" } '.\build.ps1 -Test hits' 1 'Can''t tell whether someone has the whole PC: the list isn''t at\s'
        Add-Case 'without a list a build has nobody to wait for' { Remove-List } '.\build.ps1 -Test hits' 0 '(?s)^(?!.*Waiting).*== hits.*passed'
        Add-Case 'a build that is stopped while it waits leaves no old DLL' { [IO.File]::WriteAllText("$PWD\slots.js", 'process.exit(1)'); Add-Text 'ShipCoop.dll' 'old'; Add-Text 'ShipCoop.Tests.dll' 'old' } "try { $build -NoTests -SlotTool .\slots.js } catch { `"`$_`" }; if (Test-Path ShipCoop*.dll) { exit 5 }; exit 1" 1 'Can''t tell whether someone has the whole PC'
        Add-Case 'a build leaves the DLL alone while runs in the game take it from there' { Add-Text 'ShipCoop.dll' 'in use'; Add-Text 'game\BepInEx\ShipCoop-open.txt' "1`r`n$((Get-Location).Path)\local\game-run\x`r`n" } "try { .\build.ps1 -Game .\game } catch { `"`$_`" }; if (-not (Test-Path ShipCoop.dll)) { exit 5 }; exit 1" 1 'Runs in the game are under way with this folder''s DLL'
        # In a slot of ours. The list that these copies find says that somebody has the whole PC, for ever, and writes down that it was asked.
        $forEver = 'require("fs").writeFileSync(__dirname + "/asked.txt", "1"); for (const s of ["pack-1 ", "bare   ", "build-1"]) console.log(`  ${s} whole by pid 5 since 05:34 UTC (a timed run (up to 30 min))`)'
        $inSlot = { Add-Text 'theirs\list.js' $forEver; Invoke-Git config --local mtb.slotList "$(Get-Location)\theirs\list.js" }
        $inner = "$theirs
            .\tools\test-tools.ps1 -Only release -AtOnce 1 -Game '$Game' -SlotTool none {0}; `$code = `$LASTEXITCODE
            `"asked: `$(Test-Path theirs\asked.txt)`"; `"left over: `$(@(Get-CimInstance Win32_Process | Where-Object { `$_.ProcessId -ne `$PID -and `$_.CommandLine -match [regex]::Escape(`$all) }).Count)`"
            Get-Left; cmd /c exit `$code"
        Add-Case 'in a slot of ours, the rehearsals and their builds never look at the slot list' $inSlot $inner.Replace('{0}', '') 0 'All 6 proofs hold\s+asked: False\s+left over: 0\s+theirs False, ours: \.'
        Add-Case 'a case that hangs is ended, with all that it started' $inSlot $inner.Replace('{0}', '-CaseMinutes 0.05') 1 'WRONG a release has the texts(?s:.*)still not done after 0\.05 minutes(?s:.*)of 6 are WRONG(?s:.*)left over: 0\s+theirs False, ours: \.'
        Add-Case 'a build and its tests write for the moment only in their own clone, and leave nothing there' { } "$theirs`n.\build.ps1 -Test crew,kept,small; Get-Left" 0 'crew(?s:.*)theirs False, ours: \.'
        # The check of the names: each kind of mistake, and each way for a name to get there.
        Add-Case 'a patch on a method that the game doesn''t have fails the build, and leaves no DLL' { Edit-File 'src\Barge.cs' '"SalvageObject"' '"SalvageObjectt"'; Add-Text 'ShipCoop.dll' 'old' } "try { $build -NoTests } catch { `"`$_`" }; if (Test-Path ShipCoop.dll) { exit 5 }; exit 1" 1 'Barge\.Patch: the game has no method BargeSystem\.SalvageObjectt'
        # The tests that run in the game: checked as the mod is, and in a DLL of their own.
        $none = "try { $build -NoTests } catch { `"`$_`" }; if (Test-Path ShipCoop*.dll) { exit 5 }; exit 1"
        Add-Case 'a wrong name in a test for the game fails the build, and leaves no DLL' { Edit-File 'test\game\ViewTest.cs' '"mAxisVelocityX"' '"mAxisVelocityXx"'; Add-Text 'ShipCoop.dll' 'old'; Add-Text 'ShipCoop.Tests.dll' 'old' } $none 1 'has no field \w+\.mAxisVelocityXx(?s:.*)ShipCoop\.Tests\.dll names something'
        Add-Case 'a mistake in a test for the game leaves no DLL either' { Add-Text 'test\game\New.cs' 'namespace ShipCoop { class New { int x = "no"; } }'; Add-Text 'ShipCoop.dll' 'old'; Add-Text 'ShipCoop.Tests.dll' 'old' } $none 1 'game\\New\.cs(?s:.*)CS0029(?s:.*)ShipCoop did not compile'
        # What is declared in test\game\ is read from the files, so that the next test counts by itself. Not with ReflectionOnlyLoad: it can't find Unity, and leaves out what needs it.
        Add-Case 'players'' DLL has none of the tests in it, and the other one has them all' { } (("$build -NoTests; [void][Reflection.Assembly]::Load([IO.File]::ReadAllBytes('$Game\BepInEx\core\Mono.Cecil.dll'))" + @'

$tests = @(Get-ChildItem test\game -Filter *.cs | ForEach-Object { [regex]::Matches([IO.File]::ReadAllText($_.FullName), '(?m)^    (?:(?:public|internal|sealed|static|abstract|partial) )*(?:class|struct|enum|interface) (\w+)') } | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
$mod, $own = 'ShipCoop.dll', 'ShipCoop.Tests.dll' | ForEach-Object { , @([Mono.Cecil.ModuleDefinition]::ReadModule([IO.MemoryStream][IO.File]::ReadAllBytes("$PWD\$_")).Types | ForEach-Object { $_.Name }) }
"$($tests.Count) tests. In the mod: $(@($tests | Where-Object { $mod -ccontains $_ }) -join ' '). Not in their own DLL: $(@($tests | Where-Object { $own -cnotcontains $_ }) -join ' ')."
exit 0
'@)) 0 '[3-9]\d tests\. In the mod: \. Not in their own DLL: \.'
        Add-Case 'a plan that was left behind can''t take over a start without the tests' { Edit-File 'src\TestRun.cs' 'if (!Asked(folder))' 'if (file == null)' } $build 1 'FAIL a plan without the tests'' DLL(?s:.*)The offline tests failed'
        $wrongNames = @'
using System; using System.Collections; using System.Linq; using System.Reflection; using HarmonyLib; using BBI.Unity.Game;
namespace ShipCoop
{
    static class Wrong
    {
        internal static readonly FieldInfo Gone = AccessTools.Field(typeof(Player), "mGoneField");
        internal static readonly Private<Player, int> Kind = new Private<Player, int>("mSpawnedRotation"), GoneToo = new Private<Player, int>("mGonePrivate");
        static MethodInfo Xp(string name = "GainXPPostMission") { return AccessTools.Method(typeof(PlayerXPTracker), name); }
        static object Helped() { return Xp("GoneHelped"); }
        static void Loop(Harmony h) { foreach (var n in new[] { "GainXPPostMission", "GoneLoop" }) h.Patch(AccessTools.Method(typeof(PlayerXPTracker), n), new HarmonyMethod(typeof(Wrong), "Fine")); }
        static object Small() { return new[] { "mGoneSmall" }.Select(n => AccessTools.Field(typeof(Player), n)).ToArray(); }
        static IEnumerator Waits() { yield return null; AccessTools.Property(typeof(Player), "GoneWaits"); }
        static object Either(bool one) { return typeof(Player).GetMethod(one ? "GoneOne" : "GoneOther"); }
        static object Inner() { return AccessTools.Inner(typeof(ExplosionSystem), "GoneInner"); }
        static object ByName() { return AccessTools.TypeByName("BBI.Unity.Game.GoneType"); }
        static object Twice() { return AccessTools.Method(typeof(ExplosionSystem), "OnUpdate"); }
        static object Others() { return AccessTools.Method(typeof(PlayerXPTracker), "GainXPPostMission", new[] { typeof(string) }); }
        static object Unknown() { return AccessTools.Field(typeof(Player), Environment.UserName); }
        static object NobodyCalls(string name) { return AccessTools.Field(typeof(Player), name); }
        static void OursGone(Harmony h) { h.Patch(Xp(), new HarmonyMethod(typeof(Wrong), "GoneOurs")); }
        static void TooMany(Harmony h) { h.Patch(Xp(), new HarmonyMethod(typeof(Wrong), "Sixth")); }
        static void WrongKind(Harmony h) { h.Patch(Xp(), new HarmonyMethod(typeof(Wrong), "Text")); }
        static void WrongOwner(Harmony h) { h.Patch(Xp(), new HarmonyMethod(typeof(Wrong), "Owner")); }
        static void NotStatic(Harmony h) { h.Patch(Xp(), new HarmonyMethod(typeof(Loose), "Fine")); }
        static void Fine(PlayerXPTracker __instance, float __0) { }
        static void Sixth(float __5) { }
        static void Text(string __0) { }
        static void Owner(Player __instance) { }
    }
    class Loose { void Fine() { } }
}
'@
        $says = 'Wrong: the game has no field Player\.mGoneField', 'Wrong: the field Player\.mSpawnedRotation is a \S+, not a System\.Int32', 'Wrong: the game has no field Player\.mGonePrivate', 'no method PlayerXPTracker\.GoneHelped', 'Wrong\.Loop: the game has no method PlayerXPTracker\.GoneLoop',
            'no field Player\.mGoneSmall', 'Wrong\.Waits: the game has no property Player\.GoneWaits', 'no method Player\.GoneOne\s', 'no method Player\.GoneOther', 'no type ExplosionSystem\.GoneInner', 'no type BBI\.Unity\.Game\.GoneType', 'Wrong\.Twice: the game has 2 methods ExplosionSystem\.OnUpdate',
            'GainXPPostMission, but not with \(System\.String\)', 'Wrong\.Unknown: nobody can tell which name', 'Wrong\.NobodyCalls: looks up a name that it gets as an argument, and nobody gives it one', 'the patch Wrong\.GoneOurs on \S+ doesn''t exist',
            'Wrong\.Sixth doesn''t fit .*only 2 arguments', 'Wrong\.Text doesn''t fit .*not a System\.String', 'Wrong\.Owner doesn''t fit .*__instance is a', 'Loose\.Fine doesn''t fit .*it isn''t static'
        Add-Case 'every kind of wrong name is found, and a right one isn''t' { Add-Text 'src\Wrong.cs' $wrongNames } "$build -NoTests" 1 ('(?s)^' + (($says | ForEach-Object { "(?=.*(?-s:$_))" }) -join '') + '(?!.*Wrong\.Fine)')
        $wrongSets = @'
using System; using HarmonyLib; using BBI.Unity.Game;
namespace ShipCoop
{
    static class WrongSet
    {
        internal static readonly Private<object> Gone = new Private<object>(typeof(ExplosionSystem), "mGoneInner");
        internal static readonly Private<string> Kind = new Private<string>(typeof(ExplosionSystem), "mPendingExplosionFXs");
        internal static readonly Private<object> Right = new Private<object>(typeof(ExplosionSystem), "mPendingExplosionFXs");
        static void Start(Harmony h, Journal log) { var set = new PatchSet(h, log, typeof(WrongSet)); Names(set); Loose.Add(set); Loose.Add(set.Of(typeof(Loose))); set.Apply(); }
        static void Names(PatchSet set)
        {
            set.Add(typeof(PlayerXPTracker), "GoneAdded", before: "Fine");
            foreach (var n in new[] { "GainXPPostMission", "GoneInLoop" }) set.Add(typeof(PlayerXPTracker), n, before: "Fine");
            set.Add(typeof(ExplosionSystem), "OnUpdate", before: "None");
            set.Add(typeof(ExplosionSystem), "OnUpdate", before: "None", takes: new Type[0], outermost: true);
            set.Add(typeof(PlayerXPTracker), "GainXPPostMission", after: "GoneOurs");
            set.Add(typeof(PlayerXPTracker), "GainXPPostMission", before: "Text");
            set.Add(typeof(PlayerXPTracker), "GainXPPostMission");
            set.Add(typeof(PlayerXPTracker), Environment.UserName, before: "Fine");
            set.Add(typeof(TriggerablePATSender), "GetHashCode", before: "None", declared: true);
            set.Add(typeof(LynxGameUserOptions), "get_DisableInputOnFocusLost", after: "Early");
        }
        static void None() { }
        static void Early() { }
        static void Fine(PlayerXPTracker __instance, float __0) { }
        static void Text(string __0) { }
    }
    static class Loose { internal static void Add(PatchSet set) { set.Add(typeof(PlayerXPTracker), "GainXPPostMission", before: "Mine"); } static void Mine() { } }
}
'@
        $says = 'WrongSet: the game has no field ExplosionSystem\.mGoneInner', 'the field ExplosionSystem\.mPendingExplosionFXs is a \S+, not a System\.String', 'no method PlayerXPTracker\.GoneAdded', 'no method PlayerXPTracker\.GoneInLoop', 'the game has 2 methods ExplosionSystem\.OnUpdate',
            'the patch WrongSet\.GoneOurs on \S+ doesn''t exist', 'WrongSet\.Text doesn''t fit .*not a System\.String', 'adds PlayerXPTracker\.GainXPPostMission, but nothing to patch it with', 'WrongSet\.Names: nobody can tell what is patched here', 'no method TriggerablePATSender\.GetHashCode',
            'WrongSet\.Start: gives Loose\.Add a PatchSet that is for another class', 'WrongSet\.Early on LynxGameUserOptions\.\S+ would stop the game at its start: that runs LynxGameUserOptions''s static constructor, then LynxUserOptions\.get_ConfigStore'
        Add-Case 'the same for what is given to a PatchSet' { Add-Text 'src\Wrong.cs' $wrongSets } "$build -NoTests" 1 ('(?s)^' + (($says | ForEach-Object { "(?=.*(?-s:$_))" }) -join '') + '(?!.*(WrongSet\.Fine|WrongSet\.None|Loose\.Mine))')
        Add-Case 'a PatchSet that leaves half of its patches on fails the build' { Edit-File 'src\Game\PatchSet.cs' 'try { mHarmony.Unpatch(done[i].Key, done[i].Value); ' 'try { ' } $build 1 'FAIL the ones before it are off again(?s:.*)The offline tests failed'
        Add-Case 'a mend for the game''s own code that doesn''t help fails the build' { Edit-File 'src\Campaign.cs' 'out info) || info.Rewards != null' 'out info) || info.Rewards == null' } $build 1 'FAIL with the mod it goes on(?s:.*)The offline tests failed'
        Add-Case 'an excuse in the check of the names that isn''t needed is named' { Edit-File 'tools\NameCheck.cs' '"CareerTest.Protect"' '"CareerTest.Other"' } "$build -NoTests" 1 '(?s)(?=.*CareerTest\.Other is excused)(?=.*CareerTest\.Protect: )'
        Add-Case 'a check of the names that sees nothing fails' { } "$build -NoTests; test\obj\NameCheck.exe test\obj\NameCheck.exe '$Game\Shipbreaker_Data\Managed' '$Game\BepInEx\core'" 2 'found no patch and no name, so it doesn''t see what it should'
        Add-Case 'the full check fails when the build does' { Add-Text 'src\New.cs' 'namespace ShipCoop { class New { int x = "no"; } }' } "..\tools\check.ps1 -Game '$Game'" 1 'FAIL  build and offline tests'
    }

    if ($Only -in '', 'check') {
        # What the runs in the game had to say: two made-up ones before, and the same ones after a change.
        $results = {
            $nl = "`n"; $patch = '[Info   :HarmonyX] Patching void Game.Door::Open() with 1 prefixes, 0 postfixes, 0 transpilers, 0 finalizers'
            Add-Text 'local\was\run-1.txt' "[coop] 12:00:01 PINGS RESULT: PASS (3 of 3)${nl}Result: DONE${nl}own saves are unchanged: True"
            Add-Text 'local\was\run-1\Player.log' "$patch${nl}[Info   :   BepInEx] Patching [Unity] with [Loader]"
            Add-Text 'local\was\run-2.txt' "[coop] 12:00:01 y FAIL${nl}Result: DONE${nl}own saves are unchanged: True"
            Add-Text 'local\now\run-1.txt' "[coop] 14:30:09 PINGS RESULT: PASS (4 of 4)${nl}Result: DONE${nl}own saves are unchanged: True"
            Add-Text 'local\now\run-1\Player.log' $patch
            Add-Text 'local\now\run-2.txt' "[coop] 14:33:00 y FAIL${nl}Result: DONE${nl}own saves are unchanged: True"
            foreach ($f in 'was', 'now') { Add-Text "local\$f\run-2\Player.log" $patch }
        }
        $compare = '.\tools\game-results.ps1 -Folder local\now -Against local\was'
        Add-Case 'the results of a run are listed' $results '.\tools\game-results.ps1 -Folder local\was' 0 'run 1 .*DONE, own saves unchanged: True\s+PINGS RESULT: PASS \(3 of 3\)\s+run 2 .*\s+y FAIL' -Loose
        Add-Case 'two runs that say the same are the same' $results "$compare; if (`$LASTEXITCODE) { exit 5 }; $compare -Patches" 0 'run 1: the same\s+run 2: the same\s+now: build unknown\s+then: build unknown\s+run 1: the same, 1 patches' -Loose
        Add-Case 'runs of two builds are named' { & $results; Add-Text 'local\now\run-1\Player.log' "`nComp. HSSB Co-Op 0.19.0 (build 0000aaaa)"; Add-Text 'local\now\run-2\Player.log' "`nComp. HSSB Co-Op 0.19.0 (build 0000bbbb)" } $compare 0 'now: build 0000aaaa \(run 1\) and build 0000bbbb \(run 2\)'
        Add-Case 'the same build with other tests is named too' { & $results; foreach ($f in 'was', 'now') { foreach ($n in 1, 2) { Add-Text "local\$f\run-$n\Player.log" "`nComp. HSSB Co-Op 0.19.0 (build 0000aaaa)`nA test is asked for: ShipCoop.Tests.dll 0000$(if ($f -eq 'was') { 'cccc' } else { 'dddd' })" } } } $compare 0 'now: build 0000aaaa with tests 0000dddd\s+then: build 0000aaaa with tests 0000cccc\s' -Loose
        Add-Case 'a verdict that changed is named' { & $results; Add-Text 'local\now\run-1.txt' "`n[coop] 14:31:00 PINGS RESULT: FAIL (0 of 4)" } $compare 1 'PINGS RESULT   was: 1 PASS   now: 1 FAIL, 1 PASS' -Loose
        Add-Case 'a run with other values says so first' { & $results; Add-Text 'local\now\run-1.txt' "`n[coop] 5s Values on purpose: grapple.pull=9;grapple.slack=3. RESULT PASS" } "$compare; if (`$LASTEXITCODE -ne 1) { exit 5 }; .\tools\game-results.ps1 -Folder local\now" 0 'run 1:\s+NOT THE SAME VALUES, so the rest isn''t better or worse   was: all as usual   now: grapple\.pull=9;grapple\.slack=3\s(?s:.*)run 2: the same(?s:.*)run 1 [^\r\n]*with values of its own: grapple\.pull=9;grapple\.slack=3\s' -Loose
        Add-Case 'a run that wasn''t made again is named' { & $results; Remove-Item 'local\now\run-2*' -Recurse } $compare 1 'run 1: the same\s+not made this time: run 2' -Loose
        Add-Case 'a run is compared with another one that did the same' { & $results; Move-Item 'local\now\run-1.txt' 'local\now\run-59.txt' } "$compare -As 59=1; if (`$LASTEXITCODE) { exit 5 }; $compare -As 59=1,60=2" 1 'run 59: the same\s+(?=(?s:.*)run 60: not made this time)(?s:.*)run 59: the same' -Loose
        Add-Case 'a patch that is gone is named' { & $results; Edit-File 'local\now\run-1\Player.log' 'Door' 'Lock' } "$compare -Patches" 1 '(?s)(?=.*gone  void Game\.Door)(?=.*new   void Game\.Lock)(?=.*run 2: the same)' -Loose
        Add-Case 'without runs it says so' { } '.\tools\game-results.ps1' 2 'No runs in' -Loose
        Add-Case 'an unspoiled copy passes' { } $quick 0 'Quick checks passed'
        Add-Case 'the version is raised in Plugin.cs only' { Edit-File 'src\Plugin.cs' "Version = `"$version`"" 'Version = "9.9.9"' } $quick 1 'versions\.csv, row shipcoop: version(?s:.*)network-messages\.md, title: version(?s:.*)README\.md, title: version'
        Add-Case 'the protocol is raised in Protocol.cs only' { Edit-File 'src\Core\Protocol.cs' "Protocol = $protocol" 'Protocol = 999' } $quick 1 'row shipcoop-protocol: protocol(?s:.*)title: protocol(?s:.*)last row of the history: protocol'
        Add-Case 'the version is wrong in versions.csv only' { Edit-File 'reference\versions.csv' "`"shipcoop`",`"$version`"" '"shipcoop","1.0"' } $quick 1 "row shipcoop: version '1\.0'"
        Add-Case 'the protocol is wrong in the messages page only' { Edit-File 'docs\network-messages.md' "protocol $protocol)" 'protocol 1)' } $quick 1 "title: protocol '1'"
        Add-Case 'two branches took the same protocol number' { Edit-File 'docs\network-messages.md' "| $protocol |" "| $protocol | 0.18.0 | ``Other`` |`n| $protocol |" } $quick 1 "protocol $protocol is in the history 2 times"
        Add-Case 'two branches took the same number for a run in the game' { Edit-File 'test\game-run.ps1' 'Run = 12;' 'Run = 14;' } $quick 1 'run 14 is there 2 times'
        Add-Case 'the same number twice, with a higher one between them' { Edit-File 'docs\network-messages.md' "| $protocol |" "| $protocol | 0.18.0 | ``Other`` |`n| 999 | 0.18.0 | ``Other`` |`n| $protocol |" } $quick 1 "protocol $protocol is in the history 2 times"
        Add-Case 'an older number twice, with others between them' { Edit-File 'docs\network-messages.md' "| $protocol |" "| 999 | 0.18.0 | ``Other`` |`n| 998 | 0.18.0 | ``Other`` |`n| 999 | 0.18.0 | ``Other`` |`n| $protocol |" } $quick 1 'protocol 999 is in the history 2 times'
        Add-Case 'a protocol number that is lower than the one before it is fine' { Edit-File 'docs\network-messages.md' "| $protocol |" "| 999 | 0.18.0 | ``Other`` |`n| $protocol |" } $quick 0 'Quick checks passed'
        Add-Case 'the last row of the history has another number, and ours stands above it' { Edit-File 'docs\network-messages.md' "| $protocol |" "| $protocol | 0.18.0 | ``Other`` |`n| 999 |" } $quick 1 "last row of the history: protocol '999'"
        Add-Case 'a DLL is committed' { Add-Bytes 'reference\BBI.Unity.Game.dll' (77, 90, 0, 0) } $quick 1 'BBI\.Unity\.Game\.dll: a built or game file'
        Add-Case 'a game file is committed under another name' { Add-Bytes 'docs\notes.bin' ([Text.Encoding]::ASCII.GetBytes("UnityFS`0`0")) } $quick 1 'notes\.bin: a built or game file under another name'
        Add-Case 'an image without a known origin is committed' { Add-Bytes 'docs\suit.png' (137, 80, 78, 71, 0) } $quick 1 'suit\.png: a binary or asset of unknown origin'
        Add-Case 'an asset has no reason to be allowed' { Add-Bytes 'docs\suit.png' (137, 80, 78, 71, 0); Add-Text 'reference\assets.csv' "`"docs/suit.png`",`"someone`",`"`"`n" } $quick 1 "docs/suit\.png doesn't say who made it"
        Add-Case 'an asset with its origin is fine' { Add-Bytes 'docs\suit.png' (137, 80, 78, 71, 0); Add-Text 'reference\assets.csv' "`"docs/suit.png`",`"us`",`"we drew it`"`n" } $quick 0 'Quick checks passed'
        Add-Case 'an extracted file in local\ is forced in' { Add-Text 'local\suit.txt' 'x' } $quick 1 'local/suit\.txt: this folder is never committed'
        Add-Case 'the list of the game''s classes is forced in' { Add-Text 'reference\game-index\BBI.txt' 'x' } $quick 1 'game-index/BBI\.txt: this folder is never committed'
        Add-Case 'a user''s folder is named' { Add-Text 'docs\new.md' ("see C:\Us" + "ers\Somebody\Desktop\x.txt") } $quick 1 "new\.md:1: a user's folder"
        Add-Case 'a user''s folder is named the way Bash does' { Add-Text 'docs\new.md' ("x`n/c/Us" + "ers/Somebody/x") } $quick 1 "new\.md:2: a user's folder"
        Add-Case 'an e-mail address is named' { Add-Text 'docs\new.md' ('write to somebody' + '@' + 'gmail.com') } $quick 1 'new\.md:1: an e-mail address'
        Add-Case 'the project''s folder on this PC is named' { Add-Text 'docs\new.md' "in $((Get-Location).Path)\src" } $quick 1 "new\.md:1: this PC's project folder"
        Add-Case 'a merge was committed with a clash still in it' { Add-Text 'docs\new.md' ("one`n" + '<' * 7 + " HEAD`ntwo`n" + '=' * 7 + "`nthree`n" + '>' * 7 + ' claude/other') } $quick 1 'FAIL  merges finished\s+coop/docs/new\.md:2:(?s:.*)coop/docs/new\.md:6:'
        Add-Case 'a line of signs under a heading is no clash' { Add-Text 'docs\new.md' ("A heading`n" + '=' * 7 + "`ntext") } $quick 0 'ok    merges finished'
        Add-Case 'a link leads nowhere' { Add-Text 'docs\new.md' "text`n[a](gone.md)" } $quick 1 "new\.md:2: gone\.md doesn't exist"
        Add-Case 'a link differs in upper and lower case' { Add-Text 'docs\new.md' '[a](../../docs/Goals.md)' } $quick 1 "Goals\.md doesn't exist"
        Add-Case 'a link leads to a heading that is gone' { Add-Text 'docs\new.md' '[a](../../docs/goals.md#gone)' } $quick 1 'docs/goals\.md has no heading #gone'
        Add-Case 'links that work, and links in code, are fine' { Add-Text 'docs\new.md' "[a](../../docs/goals.md#the-aim) [b](../tools/release/START%20HERE.txt) [c](<../tools/release/START HERE.txt>) [d](https://x.example/y.md) ``[e](gone.md)```n``````text`n[f](gone.md)`n```````n[g](../src)" } $quick 0 'Quick checks passed'
        Add-Case 'a script that writes into the system''s temp folder is named' { Add-Text 'tools\new.ps1' '$x = [IO.Path]::GetTempFileName()'; Add-Text 'tools\ours.ps1' '$t = & "$PSScriptRoot\..\..\tools\own-temp.ps1"; $env:TEMP' } $quick 1 "FAIL  temporary files\s+coop/tools/new\.ps1: with 'GetTempFileName' (?!(?s:.*)ours\.ps1)"
        Add-Case 'the quick check writes for the moment only in its own clone, and leaves nothing there' { } ($theirs + '..\tools\check.ps1 -Quick; $code = $LASTEXITCODE; Get-Left; "as before: $($env:TEMP -eq "$at\theirs"), $env:MTB_TEMP."; exit $code') 0 'Quick checks passed\s+theirs False, ours: \.\s+as before: True, \.'
        Add-Case 'what a stopped script left in local\temp goes at the next start, and nothing else does' { } ($theirs + @'
foreach ($n in "$PID-01000000", 'keep-me', '12') { [void](New-Item -ItemType Directory "$all\$n\x"); [IO.File]::WriteAllText("$all\$n\x\f", 'x'); (Get-Item "$all\$n\x\f").IsReadOnly = $true }
function Get-Others { Get-ChildItem $all -Directory | Where-Object Name -match "^(?!$(Split-Path $own -Leaf))\d+-\d{8}$" | ForEach-Object Name }
$own = & $tool; "an old one with our number: $(@(Get-Others).Count) left"
$other = Start-Process powershell "-NoProfile -ExecutionPolicy Bypass -Command `"`$env:MTB_TEMP = ''; [void](& '$tool'); Start-Sleep 100`"" -PassThru -WindowStyle Hidden
for ($i = 0; $i -lt 300 -and -not (Get-Others); $i++) { Start-Sleep -Milliseconds 100 }
"beside each other: $(Test-Path $own), $((Get-Others) -like "$($other.Id)-*")"
Stop-Process $other -Force; $other.WaitForExit(); & $tool -Back $own; "stopped: $(@(Get-Others).Count) left"; $own = & $tool; "the next: $(@(Get-Others).Count) left"; & $tool -Back $own; Get-Left
'@) 0 'an old one with our number: 0 left\s+beside each other: True, True\s+stopped: 1 left\s+the next: 0 left\s+theirs False, ours: 12 keep-me\.'
        # A path that is too long for most programs, and a link out of the folder, whose other end has to stay.
        Add-Case 'a script''s temp folder is also for those that it starts, is no part of the repository, and goes as a whole' { } ($theirs + @'
$env:GIT_CEILING_DIRECTORIES = 'C:/before'; cmd /c exit 7; $own = & $tool; "code $LASTEXITCODE, set $($env:TEMP -eq $own -and $env:TMP -eq $own)"
powershell -NoProfile -ExecutionPolicy Bypass -Command "`$x = & '$tool'; 'in it ' + (`$null -eq `$x) + ' ' + (`$env:TEMP -eq '$own'); & '$tool' -Back `$x"
[void](New-Item -ItemType Directory "$own\copy", "$at\precious"); [IO.File]::WriteAllText("$at\precious\p", 'x')
"git: $(git -C "$own\copy" rev-parse --show-toplevel 2>&1), and here $((git rev-parse --show-toplevel) -eq $at.Replace('\', '/'))"
& $tool -Outside { "outside: $($env:TEMP -eq "$at\theirs"), $env:MTB_TEMP, $env:GIT_CEILING_DIRECTORIES." }; "again: $($env:TEMP -eq $own)"
$deep = $own + ('\' + 'd' * 60) * 4; cmd /c "mkdir `"\\?\$deep`" & mklink /J `"$own\link`" `"$at\precious`" >nul"
& $tool -Back $own; "the link's end: $(Test-Path "$at\precious\p"), as before: $($env:TEMP -eq "$at\theirs"), $env:MTB_TEMP."; Get-Left
'@) 0 'code 7, set True\s+in it True True\s+git: fatal: not a git repository.*, and here True\s+outside: True, , C:/before\.\s+again: True\s+the link''s end: True, as before: True, \.\s+theirs False, ours: \.'
        Add-Case 'a token is committed' { Add-Text 'docs\new.md' ('gh' + 'p_' + ('aB3dE6gH9j' * 4)) } $quick 1 'credential format' -Staged
        Add-Case 'the check reads what is staged, not a repaired file on disk' { Add-Text 'docs\new.md' '[a](gone.md)'; Invoke-Git add -A; [IO.File]::WriteAllText("$((Get-Location).Path)\docs\new.md", 'fine') } $quick 1 "gone\.md doesn't exist" -Loose
        Add-Case 'the full check finds uncommitted work' { Add-Text 'docs\new.md' 'x' } '..\tools\check.ps1 -Game C:\none' 1 'FAIL  everything is committed\s+\?\? coop/docs/new\.md(?s:.*)FAIL  build' -Loose
        # Without the game the full check stops soon, but after it has looked at the hook. Its exit code is 1 then.
        $full = '$said = ..\tools\check.ps1 -Game C:\none | Out-String; $said; if ($said -match "hook is off") { exit 7 }; exit $LASTEXITCODE'
        Add-Case 'the full check says that the hook is off' { } $full 7 'note  the pre-commit hook is off'
        Add-Case 'a hook that isn''t ours is as good as off' { New-Item -ItemType Directory '..\.git\theirs' | Out-Null; [IO.File]::WriteAllText("$((Get-Location).Path)\..\.git\theirs\pre-commit", 'exit 0'); Invoke-Git config core.hooksPath "$(Split-Path (Get-Location).Path)\.git\theirs" } $full 7 'note  the pre-commit hook is off'
        Add-Case 'the hook is on with a path from here' { Invoke-Git config core.hooksPath .githooks } $full 1 'FAIL  build'
        Add-Case 'the hook is on with a full path, as in the app''s worktrees' { Invoke-Git config core.hooksPath "$copy\.githooks" } $full 1 'FAIL  build'
        Add-Case 'the hook stops a bad commit' { Invoke-Git config core.hooksPath .githooks; Add-Text 'docs\new.md' '[a](gone.md)' } 'git -c user.name=t -c user.email=t@example.com commit -m bad; $code = $LASTEXITCODE; if (git log --oneline | Select-String bad) { exit 5 }; exit $code' 1 "gone\.md doesn't exist" -Staged
        Add-Case 'the hook lets a good commit through' { Invoke-Git config core.hooksPath .githooks; Add-Text 'docs\new.md' 'fine' } 'git -c user.name=t -c user.email=t@example.com commit -m good; if (-not (git log --oneline | Select-String good)) { exit 5 }; exit 0' 0 'Quick checks passed' -Staged
        $commit = 'git -c user.name=t -c user.email=t@example.com commit -m new; $code = $LASTEXITCODE; $there = [bool](git log --oneline | Select-String new); if ($there -eq [bool]$code) { exit 5 }; exit $code'
        Add-Case 'a commit that takes our check away is stopped' { Invoke-Git config core.hooksPath "$copy\.githooks"; Remove-Item '..\tools\check.ps1' } $commit 1 'Not committed: nothing could be checked, as tools/check\.ps1 doesn''t exist' -Staged
    }

    if ($Only -eq 'deploy') {
        $fake = Join-Path $temp 'game'
        $plugins = Join-Path $fake 'BepInEx\plugins'
        $inGame = Join-Path $plugins 'ShipCoop.dll'
        $deploy = Join-Path $clean 'tools\deploy.ps1'
        $other = Join-Path $temp 'other'
        Copy-Item -LiteralPath $copy $other -Recurse; $other = "$other\coop"
        # A program of our own that stands for the game. Not called Shipbreaker: other sessions look for that name.
        $stand = Join-Path $temp 'ShipCoopTestGame.exe'
        Set-Content -LiteralPath "$temp\Stand.cs" 'class P { static void Main() { System.Threading.Thread.Sleep(60000); } }'
        & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo "/out:$stand" "$temp\Stand.cs"
        function Invoke-Deploy([string]$script, [string[]]$more) {
            $ErrorActionPreference = 'Continue'
            $said = (powershell -NoProfile -ExecutionPolicy Bypass -File $script @more -Game $fake -GameProcess ShipCoopTestGame 2>&1 | Out-String)
            $code = $LASTEXITCODE
            Step-Cases | Out-Host
            [pscustomobject]@{ Code = $code; Said = $said }
        }
        function Set-Game([string]$text) { if (Test-Path $fake) { Remove-Item $fake -Recurse }; New-Item -ItemType Directory -Force $plugins | Out-Null; if ($text) { [IO.File]::WriteAllText($inGame, $text) } }
        function Get-Game { if (Test-Path $inGame) { [IO.File]::ReadAllText($inGame) } else { 'none' } }
        [IO.File]::WriteAllText("$clean\ShipCoop.dll", 'mine 1')
        [IO.File]::WriteAllText("$other\ShipCoop.dll", 'theirs')

        Set-Game 'before'
        $r = Invoke-Deploy $deploy 'restore'; Assert ($r.Code -ne 0 -and $r.Said -match 'Nothing to restore' -and (Get-Game) -eq 'before') 'restore without an install changes nothing' $r.Said
        $r = Invoke-Deploy $deploy 'install'; Assert ($r.Code -eq 0 -and (Get-Game) -eq 'mine 1') 'install puts the build in the game' $r.Said
        Assert (-not (Get-ChildItem $plugins -Recurse | Where-Object Name -ne 'ShipCoop.dll')) 'nothing else is left in the plugins folder'
        [IO.File]::WriteAllText("$clean\ShipCoop.dll", 'mine 2')
        $r = Invoke-Deploy $deploy 'install'; Assert ($r.Code -eq 0 -and (Get-Game) -eq 'mine 2') 'a second install replaces the first' $r.Said
        $r = Invoke-Deploy "$other\tools\deploy.ps1" 'install'; Assert ($r.Code -ne 0 -and $r.Said -match 'has a build in the game' -and (Get-Game) -eq 'mine 2') 'another worktree can''t install over it' $r.Said
        $r = Invoke-Deploy $deploy 'status'; Assert ($r.Code -eq 0 -and $r.Said -match 'Installed by' -and $r.Said -match 'To restore') 'status says who installed' $r.Said
        $standing = Start-Process $stand -PassThru -WindowStyle Hidden
        try {
            $r = Invoke-Deploy $deploy 'install'; Assert ($r.Code -ne 0 -and $r.Said -match 'game is running' -and (Get-Game) -eq 'mine 2') 'install refuses while the game runs' $r.Said
            $r = Invoke-Deploy $deploy 'restore'; Assert ($r.Code -ne 0 -and $r.Said -match 'game is running' -and (Get-Game) -eq 'mine 2') 'restore refuses while the game runs' $r.Said
            $r = Invoke-Deploy $deploy 'free'; Assert ($r.Code -eq 1 -and $r.Said -match 'Shipbreaker is running') 'the PC isn''t free while the game runs' $r.Said
        } finally { Stop-Process -Id $standing.Id; $standing.WaitForExit() }
        $r = Invoke-Deploy $deploy 'restore'; Assert ($r.Code -eq 0 -and (Get-Game) -eq 'before') 'restore puts back the DLL from before the first install' $r.Said
        $r = Invoke-Deploy "$other\tools\deploy.ps1" 'install'; Assert ($r.Code -eq 0 -and (Get-Game) -eq 'theirs') 'after that, another worktree may install' $r.Said
        [IO.File]::WriteAllText($inGame, 'a stranger')
        $r = Invoke-Deploy "$other\tools\deploy.ps1" 'restore'; Assert ($r.Code -eq 0 -and (Get-Game) -eq 'before' -and (Get-ChildItem "$fake\BepInEx\ShipCoop-deploy\replaced-*.dll" | ForEach-Object { [IO.File]::ReadAllText($_.FullName) }) -eq 'a stranger') 'a DLL that something else put there is kept, not lost' $r.Said
        [void](Invoke-Deploy $deploy 'install'); [IO.File]::WriteAllText("$fake\BepInEx\ShipCoop-deploy\previous.dll", 'damaged')
        $r = Invoke-Deploy $deploy 'restore'; Assert ($r.Code -ne 0 -and $r.Said -match 'missing or damaged' -and (Get-Game) -eq 'mine 2') 'a damaged kept DLL is not put back' $r.Said
        Set-Game ''
        [void](Invoke-Deploy $deploy 'install'); $r = Invoke-Deploy $deploy 'restore'; Assert ($r.Code -eq 0 -and (Get-Game) -eq 'none') 'restore removes the mod where there was none' $r.Said

        # The PC went down in the middle of a run: what that had taken out comes back with the DLL, as the page says to do.
        Set-Game 'before'; $theirs = "$plugins\ShipBuilder.dll"
        [void](Invoke-Deploy $deploy 'install'); [IO.File]::WriteAllText("$theirs.off", 'the player''s')
        $r = Invoke-Deploy $deploy 'restore'; Assert ($r.Code -eq 0 -and (Get-Game) -eq 'before' -and -not (Test-Path "$theirs.off") -and (Test-Path $theirs) -and [IO.File]::ReadAllText($theirs) -eq 'the player''s') 'restore brings back another mod that a run had taken out' $r.Said

        # The PC-free check, against slot lists of our own.
        $calm = "pack slots: 2 of 3`n  pack-1  free`n  bare    free`nmemory: 20 GB free of 31.1 GB"
        function Test-Free([string]$name, [int]$code, [string]$says, [string]$slots, [string]$names = 'nothing-like-this', [string]$need = '0', [string]$tool = 'slots.js', [string]$more = '-HeavyGB 0') {
            # {5} in a list becomes the time five minutes ago
            $spoil = { [IO.File]::WriteAllText("$((Get-Location).Path)\fails.js", "console.log($(ConvertTo-Json $calm)); process.exit(1)"); [IO.File]::WriteAllText("$((Get-Location).Path)\slots.js", "console.log($(ConvertTo-Json $slots).replace(/\{(\d+)\}/g, (all, m) => new Date(Date.now() - m * 60000).toISOString().slice(11, 16)))") }.GetNewClosure()
            Add-Case $name $spoil ".\tools\deploy.ps1 free -GameProcess nothing-like-this -SlotTool .\$tool -HeavyNames $names -NeedGB $need -SteamApps HKCU:\Software\nothing-like-this $more" $code $says -Loose
        }
        Test-Free 'a quiet PC is free' 0 'The PC is free' $calm
        Test-Free 'a slot in use is not free' 1 'modpack server or build: pack-1' ($calm -replace 'pack-1  free', 'pack-1  run, pid 123, 8 GB')
        Test-Free 'a queued run is not free' 1 'modpack server or build: waiting' ($calm -replace 'memory:', "  waiting for a pack slot: pid 5`nmemory:")
        Test-Free 'a slot list that says nothing is not free' 1 "can't tell" 'something new'
        Test-Free 'too little memory is not free' 1 'the game needs 100000' $calm -need 100000
        Test-Free 'a big Minecraft client is not free' 1 'a Minecraft client or server' $calm -names powershell
        Test-Free 'a missing slot list is not free' 1 "can't tell" $calm -tool none.js
        Test-Free 'a slot list that ends with an error is not free' 1 "can't tell" 'x' -tool fails.js
        # Without a list it goes by what it sees itself. Less than no share of the processor is always too much.
        $free = '.\tools\deploy.ps1 free -GameProcess nothing-like-this -HeavyNames nothing-like-this -NeedGB 0 -SteamApps HKCU:\Software\nothing-like-this'
        Add-Case 'without a list of who uses the PC, a quiet one is free' { Remove-List } "$free -MaxBusy 100" 0 'The PC is free, as far as it shows' -Loose
        Add-Case 'one with a busy processor isn''t' { Remove-List } "$free -MaxBusy -1" 1 'the processor is busy: all programs together use [\d.,]+ of its \d+ cores' -Loose
        Add-Case 'nor one whose list isn''t where the setting says' { Invoke-Git config --local mtb.slotList "$(Get-Location)\moved.js" } "$free -MaxBusy 100" 1 "can't tell: the modpack's slot list isn't at \S+moved\.js" -Loose
        Add-Case 'nor one whose settings can''t be read' { [IO.File]::WriteAllText("$(Get-Location)\..\.git\config", '[broken') } "$free -MaxBusy 100" 1 'git can''t read the settings of this clone' -Loose
        # A program that keeps two cores busy stands for a build outside the modpack's queue.
        $works = Join-Path $temp 'ShipCoopTestBuild.exe'
        Set-Content -LiteralPath "$temp\Works.cs" 'class P { static void Main() { var end = System.DateTime.Now.AddSeconds(90); System.Threading.ThreadStart f = () => { while (System.DateTime.Now < end) { } }; new System.Threading.Thread(f).Start(); f(); } }'
        & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo "/out:$works" "$temp\Works.cs"
        $working = Start-Process $works -PassThru -WindowStyle Hidden
        try {
            $list = Join-Path $temp 'calm.js'; [IO.File]::WriteAllText($list, "console.log($(ConvertTo-Json $calm))")
            $said = powershell -NoProfile -ExecutionPolicy Bypass -File $deploy free -GameProcess nothing-like-this -SlotTool $list -HeavyNames ShipCoopTestBuild -NeedGB 0 -MaxCores 0.2 | Out-String
            Assert ($LASTEXITCODE -eq 1 -and $said -match 'ShipCoopTestBuild programs use [\d.,]+ processor cores') 'a build that no slot shows is not free' $said
        } finally { Stop-Process -Id $working.Id; $working.WaitForExit() }

        # Steam's list of games, made up. The numbers are Shipbreaker's own and Wallpaper Engine's, which is always open.
        # None of the names is that of a real game: other sessions look for those, and close our game when they see one.
        Push-Location $clean
        try { Invoke-Git config --local --replace-all mtb.gameName 'ShipCoopTestNamed*'; Invoke-Git config --local --add mtb.gameName 'ShipCoopTestAlso*' } finally { Pop-Location }
        . "$clean\tools\quiet-pc.ps1"
        $apps = "HKCU:\Software\ShipCoop-test-$PID"
        try {
            foreach ($app in @('1161580', 1, 'Shipbreaker'), @('431960', 1, 'Wallpaper Engine'), @('10', 0, 'Closed'), @('20', 1, 'Open')) {
                New-Item "$apps\$($app[0])" -Force | Out-Null
                Set-ItemProperty "$apps\$($app[0])" Running $app[1]; Set-ItemProperty "$apps\$($app[0])" Name $app[2]
            }
            $said = @(Get-OtherGames nothing-like-this 0 $apps) -join '; '
            Assert ($said -eq 'another game is open on Steam: Open (20)') 'another game on Steam is in the way, Shipbreaker itself and Wallpaper Engine aren''t' $said
            $said = @(Get-OtherGames nothing-like-this 0 $apps -Beside) -join '; '
            Assert ($said -eq 'another game is open on Steam: Open (20)') 'beside others too' $said
        } finally { Remove-Item $apps -Recurse -Force }
        # Games that Steam doesn't mark: by the names in the clone's settings, and big programs in the folders of games. A launcher is in there too, and no game.
        $played = @(foreach ($there in "$temp\ShipCoopTestNamed1.exe", "$temp\Epic Games\One\ShipCoopTestEpic.exe", "$temp\Epic Games\Launcher\ShipCoopTestLauncher.exe", "$temp\Elsewhere\ShipCoopTestTool.exe", "$temp\ShipCoopTestAlso1.exe") {
            New-Item -ItemType Directory -Force (Split-Path $there) | Out-Null; Copy-Item $stand $there; Start-Process $there -PassThru -WindowStyle Hidden })
        try {
            $said = @(Get-GamesOutside -BigGB 0) -join '; '
            Assert ($said -match "ShipCoopTestNamed1 \(process $($played[0].Id)\)" -and $said -match "ShipCoopTestEpic \(process $($played[1].Id)\)" -and $said -match "ShipCoopTestAlso1 \(process $($played[4].Id)\)" -and $said -notmatch 'ShipCoopTest(Launcher|Tool)') 'games outside Steam are in the way, a launcher or another program isn''t' $said
            $said = @(Get-GamesOutside) -join '; '
            Assert ($said -match 'ShipCoopTestNamed1' -and $said -notmatch 'ShipCoopTestEpic') 'a small program in the folder of a game isn''t a game' $said
            $said = @(Get-OtherGames nothing-like-this 0) -join '; '
            Assert ($said -match 'ShipCoopTestNamed1') 'a run in the game looks for them too' $said
        } finally { $played | ForEach-Object { Stop-Process -Id $_.Id; $_.WaitForExit() } }

        # The gap that the modpack's side keeps for us, in its own words from 2026-12-23.
        $ours = 'hold by pid 3736 since {3} UTC (a quiet gap for the ShipCoop run (delegating session))'
        $gap = "pack slots: 3 of 3`n" + (('pack-1 ', 'pack-2 ', 'bare   ', 'bare-2 ', 'build-1', 'build-2' | ForEach-Object { "  $_ $ours" }) -join "`n") + "`n  waiting for a pack slot: pid 7 (run --tier full)`n  waiting for a bare slot: pid 8 (run --bare x.jar); pid 9 (run)`n  waiting for a build slot: pid 6 (gradle build)`nmemory: 14.5 GB free of 31.1 GB"
        Test-Free 'our gap is free, whoever waits behind it' 0 'kept free for us for another 1[67] minutes' $gap -more '-InGap -NeedMinutes 10'
        Test-Free 'someone else''s build beside our gap is not free' 1 'modpack server or build: build-2 build by pid 6' ($gap -replace 'build-2 hold.*', 'build-2 build by pid 6 since {1} UTC (gradle build)')
        Test-Free 'someone else''s hold is not free' 1 'modpack server or build: pack-1 +hold by pid 5' ($calm -replace 'pack-1  free', 'pack-1  hold by pid 5 since {1} UTC (a client)')
        Test-Free 'a build that waits while not all build slots are ours is not free' 1 'NOT free(?s:(?!waiting for a pack).)*waiting for a build slot(?s:(?!waiting for a pack).)*$' ($gap -replace 'build-2 hold.*', 'build-2 free')
        Test-Free 'a quiet PC without the gap is refused when it has to be there' 1 'the gap for us isn''t open' $calm -more '-InGap'
        Test-Free 'a gap that is nearly over is not enough' 1 'only [45] minutes of the gap are left, this needs 8' ($gap -replace '\{3\}', '{15}') -more '-InGap -NeedMinutes 8'
        # Its words since 03:00 on that day: all slots are taken at once, and there is a queue for that.
        $whole = $gap -replace 'hold by pid 3736 since \{3\} UTC \((.*)\)', 'whole by pid 3736 since {3} UTC ($1 (up to 20 min))'
        $queue = "`n  waiting for the whole computer: pid "
        $next = $whole -replace "`n  waiting for a pack", ($queue + "5 (a timed run (up to 30 min)); pid 6 (a quiet gap for the ShipCoop run (delegating session) (up to 20 min))`n  waiting for a pack")
        Test-Free 'our gap in the new words is free, whoever waits for the whole computer behind it' 0 'kept free for us for another 1[67] minutes' $next -more '-InGap -NeedMinutes 10'
        Test-Free 'a gap that only waits is not open' 1 'waiting for the whole computer: pid 3736(?s:.*)the gap for us isn''t open' ($calm + $queue + '3736 (a quiet gap for the ShipCoop run (delegating session) (up to 20 min))') -more '-InGap'
        Test-Free 'without a gap, a wait for the whole computer is not free' 1 'NOT free(?s:.*)waiting for the whole computer: pid 5' ($calm + $queue + '5 (a timed run (up to 30 min))')
        Test-Free 'a gap that still waits for the last slots is not open, though it looks taken' 1 'isn''t open yet: it still waits' ($whole + $queue + '3736 (a quiet gap for the ShipCoop run (delegating session) (up to 20 min))') -more '-InGap'
        # Its words since January 2027: one or two small test games have the PC together.
        $clients = "`n  waiting as a test client: pid 11 (a small client (up to 12 min), 3.0 GB), gives up 11:30 UTC, in 90 min; pid 12 (another (up to 9 min), 3.0 GB), gives up 11:40 UTC, in 100 min"
        Test-Free 'our gap is free, whoever waits as a test client behind it' 0 'kept free for us for another 1[67] minutes' ($next + $clients) -more '-InGap -NeedMinutes 10'
        Test-Free 'without a gap, a test client that waits is not free' 1 'NOT free(?s:.*)waiting as a test client: pid 11' ($calm + $clients)
        Test-Free 'a test client that has the PC is not free' 1 'modpack server or build: pack-1 +client by pid 11' ($calm -replace 'pack-1  free', 'pack-1  client by pid 11 since {1} UTC (a small client (up to 12 min), 3.0 GB)')
        # What the hold of 2026-12-24 05:54 was called. The run in it was refused, and its words had to be changed first.
        $second = 'the second quiet gap for the ShipCoop run (delegating session) (up to 70 min)'
        $named = $whole -replace 'a quiet gap for the ShipCoop run \(delegating session\) \(up to 20 min\)', $second
        Test-Free 'a gap with other words in front is ours, too' 0 'kept free for us for another 6[67] minutes' $named -more '-InGap -NeedMinutes 10'
        Test-Free 'and while it waits for the last slots it isn''t open either' 1 'isn''t open yet: it still waits' ($named + $queue + "3736 ($second)") -more '-InGap'
        Test-Free 'a gap for something else is not ours' 1 'modpack server or build: pack-1 +whole by pid 3736' ($whole -replace 'for the ShipCoop run', 'for the pack''s run') -more '-InGap'
        Test-Free 'a gap without all the bare slots is not open' 1 'the gap for us isn''t open' ($whole -replace 'bare-2  whole.*', 'bare-2  free') -more '-InGap'
        Test-Free 'a Minecraft client that the list names is not free' 1 'a Minecraft client runs outside the slots: pid 77' ($whole + "`n  a Minecraft client runs outside the slots: pid 77 (no whole turn starts beside it)") -more '-InGap'
        Assert ((Get-GapLeft ($whole -replace '\{3\}', '10:00' -replace 'up to 20 min', 'up to 12 min') ([datetime]'2026-12-23 10:05')) -eq 7) 'the gap is as long as the list says'
        $late = $gap -replace '\{3\}', '23:58'
        Assert ((Get-GapLeft $late ([datetime]'2026-12-23 00:04')) -eq 14 -and (Get-GapLeft $late ([datetime]'2026-12-22 23:57:30')) -eq 20.5 -and $null -eq (Get-GapLeft $calm)) 'the gap''s end is right across midnight'
        # Our place beside others.
        $place = "pack slots: 3 of 3`n  pack-1  run by pid 5 since {3} UTC (run --tier full)`n  pack-2  place by pid 3736 since {3} UTC (a place beside others for the ShipCoop run), until 10:40 UTC`n  bare    free`n  build-1 build by pid 6 since {1} UTC (gradle build)`n  other NeoForge server pid 9, counted at 8.0 GB (an older copy of the tool, or started by hand)`n  waiting for a pack slot: pid 7 (run)`nmemory: 14.5 GB free of 31.1 GB" -replace '\{3\}', '10:00' -replace '\{1\}', '10:02'
        $at = [datetime]'2026-12-23 10:05'
        function Test-Place([string]$name, [string]$says, [string]$slots, [double]$need = 30) { $said = @(Get-BesideTrouble $slots $need $at) -join '; '; Assert ($(if ($says) { $said -match $says } else { $said -eq '' })) $name $said }
        Test-Place 'servers and builds may run beside our place' '' $place
        Test-Place 'a row of short servers may run beside our place, and its end isn''t ours' 'only 35 minutes of our place are left, this needs 36$' ($place + "`n  bare-2  series by pid 4 since 10:01 UTC (62 planted faults), until 10:31 UTC, now: run --bare some-mod.jar --commands world.json, 1 GB, from C:\some\folder") 36
        Test-Free 'a row of short servers is in the way of a full gap' 1 'modpack server or build: bare-2  series by pid 4' ($whole + "`n  bare-2  series by pid 4 since 10:01 UTC (62 planted faults), until 10:31 UTC") -more '-InGap'
        Test-Place 'our place ends, too' 'only 35 minutes of our place are left, this needs 36' $place 36
        Test-Place 'our place ends when it says, also with "up to" in its words' 'only 35 minutes of our place are left, this needs 36' ($place -replace 'ShipCoop run\)', 'ShipCoop run (up to 60 min))') 36
        Test-Place 'our place ends in time without an end, too' 'only 35 minutes of our place are left, this needs 36' ($place -replace 'ShipCoop run\), until 10:40 UTC', 'ShipCoop run (up to 40 min))') 36
        $late = '  pack-2  place by pid 3736 since 23:50 UTC (a place beside others for the ShipCoop run), until 00:20 UTC'
        Assert ((Get-GapLeft $late ([datetime]'2026-12-23 23:55')) -eq 25 -and (Get-GapLeft $late ([datetime]'2026-12-24 00:05')) -eq 15 -and (Get-GapLeft $late ([datetime]'2026-12-24 00:21')) -eq -1 -and (Get-GapLeft "$late (above the cap: it finishes, no new run takes it)" ([datetime]'2026-12-24 00:05')) -eq 15) 'our place''s end is right across midnight, and above the cap'
        $theirs = "`n  pack-3  place by pid 4 since 10:03 UTC (a program of somebody else), until 10:10 UTC"
        Test-Place 'somebody else''s place may stay beside ours, and its end isn''t ours' 'only 35 minutes of our place are left, this needs 36$' ($place + $theirs) 36
        Test-Place 'somebody else''s place is none for us' 'there is no place for us' (($place -replace 'pack-2  place.*', 'pack-2  free') + $theirs)
        Test-Free 'somebody else''s place is in the way of a full gap' 1 'modpack server or build: pack-3  place by pid 4' ($whole + $theirs) -more '-InGap'
        Test-Place 'who waits for the whole PC doesn''t stop a run in our place' '' ($place + "`n  waiting for the whole computer: pid 8 (a timed run (up to 30 min)); pid 9 (a quiet gap for the ShipCoop run (delegating session) (up to 40 min))")
        Assert (-not (Get-Whole ($place + $theirs) $false)) 'builds don''t wait for a place'
        Test-Place 'without our place nothing goes beside the others' 'there is no place for us' ($place -replace 'pack-2  place.*', 'pack-2  free')
        Test-Place 'a place that is only waited for is none' 'there is no place for us' (($place -replace 'pack-2  place.*', 'pack-2  free') + "`n  waiting for a pack slot: pid 3736 (a place beside others for the ShipCoop run (up to 40 min))")
        Test-Place 'nothing goes beside someone who measures' 'not beside this: pack-3  whole by pid 4' ($place + "`n  pack-3  whole by pid 4 since 10:03 UTC (a timed run (up to 30 min))")
        Test-Place 'who still waits for the whole PC doesn''t measure yet' '' ($place + "`n  pack-3  whole by pid 4 since 10:03 UTC (a timed run (up to 30 min))`n  waiting for the whole computer: pid 8 (another); pid 4 (a timed run (up to 30 min))")
        $client = "`n  pack-3  client by pid 11 since 10:03 UTC (a small client (up to 12 min), 3.0 GB)"
        Test-Place 'nothing goes beside a test client that has the PC' 'not beside this: pack-3  client by pid 11' ($place + $client)
        Test-Place 'a test client that still waits for the last slots doesn''t play yet' '' ($place + $client + $clients)
        Assert (@(Get-Whole ($place + $client) $false).Count -eq 1 -and -not (Get-Whole ($place + $clients) $false)) 'builds wait for a test client that has the PC, and not for one that waits'
        Test-Place 'nothing goes beside a server that someone plays on' 'not beside this: pack-3  hold by pid 4' ($place + "`n  pack-3  hold by pid 4 since 10:03 UTC (hold)")
        Test-Place 'nothing goes beside a Minecraft client that the list names' 'not beside this: a Minecraft client runs' ($place + "`n  a Minecraft client runs outside the slots: pid 77 (no whole turn starts beside it)")
        Test-Place 'a list that says nothing is no place' "can't tell" 'something new'
        Assert (-not (Test-Beside $whole) -and @(Get-SlotTrouble $place -InGap -UtcNow $at) -match 'the gap for us isn''t open') 'a place beside others is no gap, and a gap is no such place'
        $standing = @(Start-Process $stand -PassThru -WindowStyle Hidden; Start-Process $stand '--launchTarget neoforgeclient' -PassThru -WindowStyle Hidden; Start-Process $stand 'org.prismlauncher.EntryPoint' -PassThru -WindowStyle Hidden)
        try {
            $said = @(Get-OtherGames ShipCoopTestGame 0 HKCU:\Software\nothing-like-this -Beside) -join '; '
            Assert ($said -match "process $($standing[1].Id)" -and $said -notmatch "process $($standing[0].Id)") 'beside others a server may run, a client may not' $said
            $said = @(Get-OtherGames ShipCoopTestGame 100 HKCU:\Software\nothing-like-this -Beside) -join '; '
            Assert ($said -match "process $($standing[1].Id)" -and $said -match "process $($standing[2].Id)" -and $said -notmatch "process $($standing[0].Id)") 'beside others a client that is still small counts too' $said
            $said = @(Get-HiddenClients ShipCoopTestGame) -join '; '
            Assert ($said -match "process $($standing[1].Id)" -and $said -notmatch "process ($($standing[0].Id)|$($standing[2].Id))\b") 'a run waits for a hidden client, and not for the owner''s game' $said
            $said = @(Get-OtherGames ShipCoopTestGame 0 HKCU:\Software\nothing-like-this) -join '; '
            Assert ($said -match "process $($standing[1].Id)" -and $said -match "process $($standing[0].Id)") 'in our gap neither may' $said
        } finally { $standing | ForEach-Object { Stop-Process -Id $_.Id; $_.WaitForExit() } }
        # A window that nobody sees: behind all others, without a colour, and never in front. It is there for as long as this looks.
        Add-Type -AssemblyName System.Windows.Forms
        Add-Type -WarningAction SilentlyContinue -ReferencedAssemblies System.Windows.Forms 'public class ShipCoopFilm : System.Windows.Forms.Form { protected override bool ShowWithoutActivation { get { return true; } } }'
        $all = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $seen = @{}; $me = (Get-Process -Id $PID).Name
        foreach ($how in 'fills', 'leaves the taskbar free') {
            $film = New-Object ShipCoopFilm -Property @{ FormBorderStyle = 'None'; StartPosition = 'Manual'; Opacity = 0; ShowInTaskbar = $false }
            try { $film.Bounds = New-Object Drawing.Rectangle $all.X, $all.Y, $all.Width, ($all.Height - $(if ($how -eq 'fills') { 0 } else { 40 })); $film.SendToBack(); $film.Show(); $film.SendToBack(); $seen[$how] = @(Get-FullScreen) -contains $me } finally { $film.Dispose() }
        }
        Assert ($seen['fills'] -and -not $seen['leaves the taskbar free'] -and @(Get-FullScreen) -notcontains $me) 'a program that fills a whole screen is seen, and one that leaves the taskbar free is not' ($seen | Out-String)
        $theirs = $whole -replace 'a quiet gap for the ShipCoop run', 'a timed run'
        Assert (@(Get-Whole $theirs $false).Count -eq 6 -and @(Get-Whole $whole $false).Count -eq 0 -and @(Get-Whole $whole $true).Count -eq 6) 'a build waits for our own gap only while a run is under way in it'
        Assert ((Get-GapLeft "  pack-1  free`n  waiting for a pack slot: pid 5 since 10:00 UTC ($GapWords)" ([datetime]'2026-12-23 10:05')) -eq $null) 'a gap that still waits for its slots hasn''t begun'
    }
    while ($script:waiting.Count -or $script:running) { Step-Cases; Start-Sleep -Milliseconds 100 }
}
catch { $script:wrong++; "WRONG test-tools.ps1 itself stopped: $_"; "        | $($_.InvocationInfo.PositionMessage)" }
finally {
    # After an error some cases still run, and hold on to their folders. Their own error would then hide the first one.
    foreach ($case in $script:running) { [void]$case.Process.WaitForExit(200000) }
    if (Test-Path $temp) { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction Continue }
}
if ($script:wrong) { "$($script:wrong) of $($script:wrong + $script:right) are WRONG"; exit 1 }
"All $($script:right) proofs hold"
exit 0
}
finally { & "$repo\tools\own-temp.ps1" -Back $ownTemp }
