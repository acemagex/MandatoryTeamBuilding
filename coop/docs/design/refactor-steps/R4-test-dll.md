# R4: the tests in a DLL of their own

Step 4 of the [refactor plan](../refactor-plan.md). Written 2026-12-23, corrected 2026-12-24 against `main` at `ad53911`, which has the first author's content and the mends in it. **Places are named by the words that stand there,** and not by their line.

**The result:** players get a `ShipCoop.dll` without the 32 test files (6,930 lines). It is then 0.66 MB instead of 1.21. The tests are `ShipCoop.Tests.dll`, made by the same build, and are only in the game while a test runs.

**Tried on 2026-12-24,** in throwaway copies of `45e3406`, a little before that:

- Commits 1 to 3 with the drafts exactly as they stand below: each builds.
- Commit 4 for `src\`, the project files and `build.ps1`: it builds, all offline tests pass, and the patches and names of both DLLs together are the same 469 as before.
- **Not tried:** `Door` in `test\GameTest.cs`, what changes in `test\*.ps1` and `tools\test-tools.ps1`, and anything in the game.

**Start when** [the runs to compare with](#the-runs-before-the-first-commit) are made with the last build before R4. **Alone:** nobody else in `src\Plugin.cs`, the 32 files, `build.ps1`, `test\*.ps1` or `tools\test-tools.ps1`.

## Two changes to the plan

| The plan says | Better | Why |
|---|---|---|
| A second plugin that depends on the first | `Plugin.Awake` loads the tests itself, when there is a plan for a test | A second plugin starts *after* `Plugin.Awake`. Five things in there depend on whether this is a test ([start-up order](#start-up-order)), one of them can write to the player's settings file, and one says where pay is kept that the player hasn't got yet |
| `tools\deploy.ps1` puts two DLLs in the game | It stays as it is. The tests' DLL goes in `BepInEx\ShipCoop\`, and `run-local.ps1` puts it there and takes it away | `game-run.ps1` already removes everything from that folder that wasn't there before, also after a run that was killed. In `plugins\` it would need a second kept copy, a second hash and a second restore |

## Places that change

Five commits. Each builds, passes `tools\check.ps1` and could be played.

### The runs before the first commit

With the last build before R4, and again after commit 4. The content and the repaired tests change what the runs say, so those of 24 December can't be compared with it.

```powershell
test\game-run.ps1 N,A,F,H,P,R -Only 59,60,61,62,7,22,35,63,69 -Continue
```

| Run | Shows | About |
|---|---|---|
| N 59 to 62 | Hosting, joining, leaving during a load, a career | 15 min |
| A 7, F 22, H 35 | The remaining ways a test starts: `steam`, `solo`, `looks` | 5 min |
| P 63, then R 69 | A guest's kept pay goes to the test's own folder, and not to the owner's. 63 records what 69 plays | 7 min |

`-Continue` skips what that build has made already, such as 63 and 69 in the content's own runs. Keep the folder of these runs apart: `-Continue` and `made.csv` go by the build.

### The names before the first commit

Write down what the check of the names finds now, to compare later. `local\` is ignored by git. Build first, set `$game` to the game's folder, and make `local\` if it isn't there. Only the lines with a patch or a name: the last one counts them, and with two DLLs there are two of those.

```powershell
test\obj\NameCheck.exe ShipCoop.dll "$game\Shipbreaker_Data\Managed" "$game\BepInEx\core" -list | Where-Object { $_ -match '^(patch|name) ' } | Sort-Object -Unique | Out-File local\r4-names-before.txt
```

### Commit 1: one way in for a test

The test files stay where they are. `Plugin.Awake` names no test class any more.

| File | Place | What becomes of it |
|---|---|---|
| `src\TestRun.cs` | new | [Draft](#srctestruncs). In this commit `Find` looks in its own DLL |
| `src\TestEntry.cs` | new | [Draft](#testgametestentrycs). Moves in commit 4 |
| `src\Plugin.cs`, `Awake` | `var plan = ...` and the `if` below it with `CareerTest.Protect` | `TestRun.Find` and `Protect`, at the same place: after `new Harmony`, before the first `Hook` |
| | `Keeping.Folder = CareerTest.Folder ?? ...` | `test?.Saves ?? ...`. **[Easy to get wrong, and the build doesn't notice](#kept-pay)** |
| | `var test = ...`, `var testing = ...` | Gone. `folder` and `test` from above |
| | `Warmup.On = ...` | Asks `test.Prepares` instead of reading the plan again |
| | `Warmup.WentDown(test)`, `new Checklist(coop, test)` | The same folder, now called `folder` |
| | `Checklist.Testing = testing` | `= test != null` |
| | `AddComponent<AutoTest>()` | `test.Begin(coop, Logger)` |
| `tools\NameCheck.cs` | `Patch(...)`, `a.Any(v => v.FromCaller)` in its first line | `a.Skip(1).Any(...)`. **Without it this commit doesn't build** |
| `src\AutoTest.cs` | nothing | `Begin(coop, log, folder)` stays, and `TestEntry` calls it |

Why `NameCheck`: `CareerTest.Protect` patches methods whose names are only known in the game, and is excused for that. `TestEntry.Protect` hands it the `Harmony` that it got as an argument. The check took that for a name that only the caller knows, found nobody who gives one, and stopped the build. Who patches says nothing about what is patched, and `a[0]` is who. The check gets stricter by it, not looser.

### Commit 2: what the mod and its tests are built with, in one file

| File | What becomes of it |
|---|---|
| `Game.props` | new, [draft](#gameprops). The properties and references of `ShipCoop.csproj`, moved |
| `ShipCoop.csproj` | Imports it. Keeps only its `Compile` line in an `<ItemGroup>`, as the case "a build that wants a package fails" in `tools\test-tools.ps1` plants one in the first `  <ItemGroup>` |

**Proof:** `tools\build-id.ps1 ShipCoop.dll` gives the same number before and after. The compiler makes it from what is in the DLL. In the trial it was the same.

### Commit 3: the check of the names reads more than one DLL

| File | Place | What becomes of it |
|---|---|---|
| `tools\NameCheck.cs` | the constructor | Also looks in the folder of the DLL it reads. Or `ShipCoop.Tests.dll` can't find `ShipCoop.dll`, and the check ends with an error of its own |
| | `Run`, an excuse that isn't needed | Only complains when the excused class is in this DLL. Or `ShipCoop.dll` fails as soon as `CareerTest` has left it: tried, and it does |
| `build.ps1` | `& "$obj\NameCheck.exe"` and the `throw` below it | A loop over the DLLs. In this commit still one |

```csharp
// constructor, after the two AddSearchDirectory
resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));   // the tests are built on ShipCoop.dll, which is beside them

// Run
foreach (var excuse in sExcused.Keys.Where(k => !mUsed.Contains(k) && mOurs.GetType("ShipCoop." + k.Split('.')[0]) != null)) mProblems.Add(...);
```

`Private<>` and `PatchSet` are recognised by their name and not by their DLL (`IsOurLookup`), so the uses of `Private<>` in six test files are still checked. After commit 4 the check finds 123 patches and 267 names in the mod, 16 and 98 in the tests.

### Commit 4: the move

| File | Place | What becomes of it |
|---|---|---|
| `src\` to `test\game\` | 33 files, `git mv`, not one byte changed | Every `src\*Test.cs`, `Gallery.cs`, `ShipSize.cs` and `TestEntry.cs`. [Go by that rule](#which-files), as more tests may have come in |
| `test\game\ShipCoop.Tests.csproj` | new | [Draft](#testgameshipcooptestscsproj) |
| `ShipCoop.slnx` | list | `<Project Path="test/game/ShipCoop.Tests.csproj" />` |
| `test\Tests.csproj` | `Exclude` | `obj\**;game\**;FakePeer.cs;PatchTest.cs;GameTest.cs`. Without `game\**` the offline tests try to compile the game's |
| `src\TestRun.cs` | `Find` | Loads the DLL from the mod's folder |
| `test\GameTest.cs` | `Main`, and `Door` is new | [Draft](#testgametestcs): the way in, tried on the two finished DLLs in every build |
| `build.ps1` | the comment on `src\`, `$dll = ...`, `Remove-Item $dll`, the last `Copy-Item` | `$tests = ShipCoop.Tests.dll` beside `$dll`: deleted at the start, names checked, copied at the end |
| `.gitignore` | `/ShipCoop.dll` | `/ShipCoop.Tests.dll` below it. Or `check.ps1` says that not everything is committed |
| `test\run-local.ps1` | `Copy-Item "$PSScriptRoot\..\ShipCoop.dll"` | Also copies `ShipCoop.Tests.dll`, to `$folder`. **Not for `-Role close`:** it writes no plan, and is the only run with exactly what a player gets |
| | `Remove-Item (Join-Path $folder 'autotest.txt')`, near the end | Also deletes the DLL there, after the game has closed: Windows doesn't delete a DLL in use |
| | the comments on its parameters | `src\` becomes `test\game\` for CrewTest (twice), SlowTest, ChoosingTest, TrainingTest, KeepTest, HazardTest, ShipSize and UiTest |
| `test\run-lobby.ps1` | `Copy-Item`, and `-Finish` | The same two. Where it says `THE GAME HUNG` it closes the game without waiting for it: wait first, as `run-local.ps1` does (`[void]$_.WaitForExit(20000)`), and delete after the result is printed. A `Remove-Item` that fails ends the script |
| `test\FakePeer.cs` | the comments `src/CrewTest.cs`, `src/SlowTest.cs` | `test/game/` |
| `test\game-run.ps1` | `$mine` | [What "this build" means](#this-build-is-now-two-files) |
| | `$missing = ...`, and `ShipCoop.dll in this folder is not the one from the start any more` | The tests' DLL has to be there, and may not change during the runs |
| `tools\test-tools.ps1` | `foreach ($f in ... 'test\obj\FakePeer.exe', 'ShipCoop.dll') { Copy-Item $stand ...` | The rehearsals copy the stand-in also to `ShipCoop.Tests.dll` |
| | the stand-in, `if (!File.Exists(Path.Combine(folder, "autotest.txt"))) { AsPlayer(...)` | `\|\| !File.Exists(Path.Combine(folder, "ShipCoop.Tests.dll"))`. With a plan and without that DLL it plays on, as the game does, so each rehearsal of a test that ends with DONE proves that the DLL was there. Those of piece Y have no plan, and prove nothing about it |
| | the two made-up lines for `made.csv` with `(Get-FileHash ShipCoop.dll).Hash` | Both hashes, as in `$both`. The third, with `another`, stays |
| | `run-local.ps1 left a test behind` | The same for `ShipCoop.Tests.dll`, only in `local\game-run\*\run-*\`. `game-run.ps1` takes away whatever is new, so without this nobody would notice that `run-local.ps1` had forgotten it. After a run that was killed it is rightly in `left\` |
| | new rehearsals | [Below](#new-rehearsals) |

`tools\deploy.ps1`, `tools\release.ps1`, `tools\game-results.ps1`, `tools\check.ps1`, `test\NoGame.props`, and the projects of `FakePeer`, `PatchTest` and `GameTest` don't change. `release.ps1` puts exactly one DLL in the zip, by name. `prototypes\player-rig\build.ps1`, which has a `Gallery.cs` of its own, is retired and says so.

#### Which files

```powershell
$files = @(Get-ChildItem src -File | Where-Object Name -match 'Test\.cs$|^(Gallery|ShipSize|TestEntry)\.cs$')   # 33 at ad53911
```

AirTest, AutoTest, BargeTest, BeamTest, CareerTest, ChoosingTest, ClashTest, ColdTest, CrewTest, CutTest, CutoffTest, DriftTest, EarlyTest, FeatureTest, HazardTest, KeepTest, LevelTest, MendTest, OwnShipTest, PlayTest, ReactorTest, ShareTest, SkipTest, SlowTest, SoundTest, TeamTest, TrainingTest, UiTest, UseTest, ViewTest, and Gallery, ShipSize, TestEntry. One that is forgotten stops the build, as soon as it uses another test or another test uses it.

### Commit 5: the docs

| File | Where | What |
|---|---|---|
| `AGENTS.md` | "makes `ShipCoop.dll`", "Every `.cs` file under `src\`", "Build output" | Two DLLs. Files in `test\game\` are in the tests' one |
| | "A test goes in a method marked `[Group("name")]`" | Not those in `test\game\` |
| `docs\compiler.md` | The table of project files | `Game.props`, `ShipCoop.Tests.csproj`, and what `GameTest` does now |
| `docs\game-tests.md` | "What each letter does is in `src\AutoTest.cs`" | `test\game\AutoTest.cs` |
| | "Needs two PCs or two people" | `run-lobby.ps1`: the other PC needs `ShipCoop.Tests.dll` in its `BepInEx\ShipCoop\` too |
| `docs\lessons.md` | "`Limit` in `src\AutoTest.cs`", "`src\PlayTest.cs` began with a ball" | `test\game\` |
| | "All files in `test\` are one class" | Not those in `test\game\` |
| The page on test runs | "A run is \"made\" for `-Continue`", "a recording is only played by the build that made it" | This build **and** these tests |
| | "The test scripts replace the installed DLL" | A sentence more: a test needs the second DLL, and `run-local.ps1` brings it and takes it away |
| `START HERE.md` | The table, "`src\Gallery.cs` is that photo session", "A new `.cs` file is in the build by itself" | The second DLL and `test\game\` |
| `docs\design\refactor-plan.md` | Step 4 | Done, and how it differs |

Then look for any that came in since: `git grep -nE "src.[A-Za-z]*Test\.cs|src.(Gallery|ShipSize)\.cs"`. In `docs\design\` old plans may keep their old names.

## Drafts

### `src\TestRun.cs`

```csharp
// The way in for the tests that run in the real game. They are in test\game\, and in a DLL of their own that players don't have.
// Nothing here happens without a plan, BepInEx\ShipCoop\autotest.txt. And a plan does nothing without the DLL beside it.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;

[assembly: InternalsVisibleTo("ShipCoop.Tests")]

namespace ShipCoop
{
    public abstract class TestRun
    {
        public const string Dll = "ShipCoop.Tests.dll", PlanFile = "autotest.txt";

        protected string Folder { get; private set; }
        protected string[] Plan { get; private set; }

        // Before the mod patches anything, and before the game reads or writes a save. An error in here: no test, and the game closes.
        public abstract void Protect(Harmony harmony);
        public abstract string Saves { get; }                         // after Protect: where this test's saves and kept pay go. Null: to the player's own
        public abstract bool Prepares { get; }                        // the cutter's effects, which tests leave alone unless asked
        public abstract void Begin(Coop coop, ManualLogSource log);   // the last thing at the start. It deletes the plan

        // The test that the plan asks for, or null.
        public static TestRun Find(string folder, Journal log)
        {
            var plan = Path.Combine(folder, PlanFile);
            if (!File.Exists(plan)) return null;
            var file = Path.Combine(folder, Dll);
            if (!File.Exists(file)) { log.LogWarning("There is a plan for a test, but no " + Dll + ", so it is left alone"); return null; }
            var type = Types(Assembly.LoadFile(file)).SingleOrDefault(t => t.IsSubclassOf(typeof(TestRun)));   // LoadFile: as BepInEx loads a plugin
            if (type == null) throw new TypeLoadException(Dll + " has no test for this ShipCoop.dll");         // or it found a second copy of the mod
            var run = (TestRun)Activator.CreateInstance(type);
            run.Folder = folder;
            run.Plan = File.ReadAllLines(plan);
            return run;
        }

        // All of them now, so that a DLL that doesn't fit this one says so here, and not in the middle of a test.
        static Type[] Types(Assembly tests)
        {
            try { return tests.GetTypes(); }
            catch (ReflectionTypeLoadException e) { throw new TypeLoadException(Dll + " doesn't fit this ShipCoop.dll: " + string.Join("; ", e.LoaderExceptions.Select(x => x.Message).Distinct().ToArray())); }
        }
    }
}
```

In commit 1 the two lines about `file` go, and the types are `Types(typeof(TestRun).Assembly)`.

### `Plugin.Awake`

```csharp
            Coop.Instance = coop;
            mHarmony = new Harmony("local.shipcoop");
            var folder = Path.Combine(Path.Combine(Path.GetDirectoryName(Application.dataPath), "BepInEx"), "ShipCoop");
            TestRun test;
            try { test = TestRun.Find(folder, coop.Log); test?.Protect(mHarmony); }
            catch (Exception e) { coop.Log.LogError("No test, as it can't be loaded or the saves can't be protected: " + e); File.Delete(Path.Combine(folder, TestRun.PlanFile)); Application.Quit(); return; }
            // ... the Hook lines, unchanged, and between them:
            Keeping.Folder = test?.Saves ?? Application.persistentDataPath;   // beside the game's Saves folder, or in the test's own
            // ... the rest of the Hook lines, and "Patched n of m places" ...
            Warmup.On = coop.Prepare.Value && (test == null || test.Prepares);   // tests leave it off unless asked
            try
            {
                if (Warmup.WentDown(folder) && Warmup.On)   // the rest as it is
                ...
            }
            catch (Exception e) { ... }
            Checklist.Testing = test != null;
            coop.List = new Checklist(coop, folder);
            test?.Begin(coop, Logger);
        }
```

`test` is no Unity object, so `?.` is right for it.

### `test\game\TestEntry.cs`

```csharp
// What ShipCoop.dll starts when there is a plan for a test (src\TestRun.cs).
using System;
using BepInEx.Logging;
using HarmonyLib;

namespace ShipCoop
{
    public sealed class TestEntry : TestRun
    {
        bool Asks(string line) => Array.IndexOf(Plan, line) >= 0;

        public override void Protect(Harmony harmony) { if (Asks("career=1")) CareerTest.Protect(harmony, Folder); }
        public override string Saves => CareerTest.Folder;
        public override bool Prepares => Asks("prepare=1");
        public override void Begin(Coop coop, ManualLogSource log) => coop.gameObject.AddComponent<AutoTest>().Begin(coop, log, Folder);
    }
}
```

`coop.gameObject` is the `holder` that `Awake` makes.

### `Game.props`

```xml
<!-- For what is built against the game: the mod, and the tests that run in it. -->
<Project>
  <PropertyGroup>
    <Optimize>true</Optimize>
    <!-- The game's own framework files, not the ones in Windows: what they lack is an error here, and not in the game. -->
    <FrameworkPathOverride>$(Managed)</FrameworkPathOverride>
    <AssemblySearchPaths>{HintPathFromItem}</AssemblySearchPaths>
    <NoStdLib>true</NoStdLib>
  </PropertyGroup>
  <ItemGroup>
    <!-- the five FromGame lines and the two Reference lines of ShipCoop.csproj, as they are -->
  </ItemGroup>
</Project>
```

`ShipCoop.csproj` is then:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <Import Project="Game.props" />
  <ItemGroup>
    <Compile Include="src\**\*.cs" />
  </ItemGroup>
</Project>
```

### `test\game\ShipCoop.Tests.csproj`

```xml
<!-- The tests that run in the real game. ShipCoop.dll loads this when BepInEx\ShipCoop\autotest.txt is there. Players don't get it. -->
<Project Sdk="Microsoft.NET.Sdk">
  <Import Project="..\..\Game.props" />
  <ItemGroup>
    <Compile Include="**\*.cs" />
    <ProjectReference Include="..\..\ShipCoop.csproj" Private="false" />
  </ItemGroup>
</Project>
```

The name of the project is the name of the DLL, and `InternalsVisibleTo` has to say exactly that. `Private="false"`: both already go to `test\obj\`, so nothing is copied. The build makes `ShipCoop.dll` first by itself, because of the `ProjectReference`.

### `test\GameTest.cs`

`Main` tells the program that its `ShipCoop` is the one it has loaded, and calls `Door` first:

```csharp
        // The mod as the file that it is, and not from its bytes: it lies beside this program, where Windows looks first when the tests ask for it. They would get a second copy.
        try { sMod = loaded["ShipCoop"] = Assembly.LoadFrom(a[2]); Door(Path.GetDirectoryName(Path.GetFullPath(a[2]))); Canister(); } catch (Exception e) { sWrong++; Console.WriteLine("  FAIL " + e); }
```

```csharp
    // The one way in for the tests that run in the real game (src\TestRun.cs). A plan that was left behind must never take over a player's start.
    static void Door(string built)
    {
        var said = new List<string>(); var source = new ManualLogSource("GameTest"); source.LogEvent += (s, e) => said.Add("" + e.Data);
        var log = Activator.CreateInstance(sMod.GetType("ShipCoop.Journal", true), source); var find = sMod.GetType("ShipCoop.TestRun", true).GetMethod("Find");
        Func<string, string> look = folder => { said.Clear(); try { return "" + (find.Invoke(null, new[] { folder, log }) ?? "no test"); } catch (TargetInvocationException e) { return e.InnerException.Message; } };
        var alone = Path.Combine(Path.GetTempPath(), "shipcoop-door-" + Guid.NewGuid().ToString("N")); string plan = Path.Combine(alone, "autotest.txt"), beside = Path.Combine(built, "autotest.txt");
        Directory.CreateDirectory(alone);
        try
        {
            Same("without a plan", look(alone) + ", " + said.Count + " lines", "no test, 0 lines");
            File.WriteAllText(plan, "role=host");
            Same("a plan without the tests' DLL", look(alone) + ", " + said.Count + " lines", "no test, 1 lines");
            Same("that plan stays where it is", File.Exists(plan), true);
            File.WriteAllText(beside, "role=host");   // where the build puts both DLLs
            Same("a plan with the tests' DLL", look(built), "ShipCoop.TestEntry");
        }
        finally { Directory.Delete(alone, true); File.Delete(beside); }
    }
```

### `build.ps1`

```powershell
$dll, $tests = 'ShipCoop.dll', 'ShipCoop.Tests.dll' | ForEach-Object { Join-Path $PSScriptRoot $_ }
...
if (-not $Test) { $dll, $tests | Where-Object { Test-Path $_ } | Remove-Item }   # before Wait-ForTurn, as now
...
foreach ($one in 'ShipCoop.dll', 'ShipCoop.Tests.dll') {
    & "$obj\NameCheck.exe" "$obj\$one" $managed $core | Out-Host
    if ($LASTEXITCODE) { throw "$one names something in the game that is not there, or the check of the names failed" }
}
...
Copy-Item "$obj\ShipCoop.Tests.dll" $tests; Copy-Item "$obj\ShipCoop.dll" $dll   # the mod last: when it is there, both are
```

`tools\test-tools.ps1` looks for the text of some `throw`s, but not for this one.

### "This build" is now two files

`game-run.ps1` uses the hash of `ShipCoop.dll` (`$mine`) for two things: which DLL is in the game, and what this build has made already. The second also has to change when only a test changes. Or `-Continue` skips the very run that the test was mended for.

```powershell
$mine = Get-Hash "$root\ShipCoop.dll"
$both = "$mine $(Get-Hash "$root\ShipCoop.Tests.dll")"   # what was made with the mod and the tests as they are now
```

**Not `$made`: that name is taken.** It counts the runs, so the hashes would be gone before the first run, and `-Continue` would make everything again.

| Place | Uses | Why |
|---|---|---|
| `Get-Tries`, and `Build = ...` where it writes `$madeFile` | `$both` | A repaired test runs again |
| `Test-Kept`, and `WriteAllText("$keeps\$($run.Keep).txt", ...)` | `$both` | The tests make the cuts that a recording holds |
| all others | `$mine` | Which DLL is in the game |

`-Role close` doesn't bring the tests, but its runs count for `$both` like the others. That only makes piece Y run again when a test has changed.

### New rehearsals

In `tools\test-tools.ps1`:

| Name | How | Expects |
|---|---|---|
| a wrong name in a test for the game fails the build | `Edit-File 'test\game\ViewTest.cs' '"mAxisVelocityX"' '"mAxisVelocityXx"'` | exit 1, `ShipCoop\.Tests\.dll(?s:.*)mAxisVelocityXx`, neither DLL. Tried by hand |
| a mistake in a test for the game leaves no DLL | `Add-Text 'test\game\New.cs' 'namespace ShipCoop { class New { int x = "no"; } }'`, with an old one of both DLLs there | exit 1, neither DLL. Tried by hand |
| players' DLL has no test in it | after a build, the types of `ShipCoop.dll` through `Mono.Cecil` from `BepInEx\core`, loaded from its bytes as `NameCheck` does. **Not with `ReflectionOnlyLoad`:** it can't find Unity, and leaves out `AutoTest` even when it is there | none of the types that the files in `test\game\` declare. **Read those from the files, no list:** a list goes out of date with the next test. Tried by hand: 0 of 34, and 21 in a DLL from before |
| a plan without the tests' DLL that takes over the start | take the `if (!File.Exists(file))` out of `Find` | exit 1, `FAIL a plan without the tests' DLL` from `GameTest` |
| a run that is killed leaves no tests' DLL | the existing rehearsals with `-PutBack`: `after.ps1` compares the list of all files, so they show it by themselves | `AS BEFORE` |

## Traps

### Start-up order

Five places in `Awake` depend on the plan, each before the next thing depends on it:

| Where | What | Who reads it | If the tests came later, as a second plugin |
|---|---|---|---|
| before the first patch | `CareerTest.Protect` puts the saves in another folder and blocks the cloud, statistics and achievements | the game, from the main menu on | Still in time: BepInEx starts all plugins in one go. But the check that it worked would come after all patches |
| between the `Hook` lines | `Keeping.Folder` | `Keeping.Patch` in the next line, which reads the file at once | The owner's kept pay would be read, and paid or changed by a test |
| after the patches | `Warmup.On` | `Warmup.WentDown`, right below. That can write `PrepareCutterEffects = false` **to the player's settings file** | A test after a crash could change the player's setting for good. Today that needs `prepare=1` in the plan |
| | `Checklist.Testing` | `Checklist.Load`, from the constructor in the next line, and `Save` | The player's own list would be loaded and then written with a test's ticks |
| the last line | `AutoTest.Begin` deletes the plan | `run-local.ps1` puts the player's settings back as soon as the plan is gone | Unchanged |

So the plan has to be known before the first patch, and `SkipIntro`, further up, has to be read before the plan goes. Both hold with `TestRun`.

### Kept pay

`Keeping.Folder` says where the pay from unfinished shifts is kept. A career test keeps its own beside its own saves.

- **The build doesn't catch a wrong mend.** Whoever only takes `CareerTest.Folder` out has a mod that builds, and career tests that write into the owner's own `Ship Co-op kept pay.txt`. That is money the owner hasn't got yet.
- That is why `Saves` is `abstract`: a `TestEntry` without it doesn't compile.
- It is null until `Protect` has run. So the line has to stay after that, and before `Hook(Keeping.Patch, ...)`.
- **Run 69 shows it:** `KeepTest` looks for the pay in the test's own folder, and `game-run.ps1` compares every `Ship Co-op*` file of the owner's before and after, also when one is new.

### Where the DLL is found, and by whom

- BepInEx 5.4.23.6 loads plugins with `Assembly.LoadFile` (`Chainloader.Start`), and looks for them only under `plugins\`. A DLL in `BepInEx\ShipCoop\` is not touched by it.
- `ShipCoop.Tests.dll` asks for `ShipCoop`. BepInEx answers that through `PreloaderRunner.LocalResolve`, which looks among the DLLs that are **already loaded** first. So the tests get the running mod and no second copy. If that ever failed, `Find` finds no `TestRun` in it, and says so at once.
- Both facts were read from the DLLs in `BepInEx\core`, not tried in the game. `GameTest` tries `Find` with both finished DLLs, but on Windows' own .NET, which looks for `ShipCoop.dll` in the program's own folder first. **There a second copy did come in** as long as `GameTest` loaded the mod from its bytes, and `Find` said "has no test for this ShipCoop.dll". In the game no `ShipCoop.dll` lies beside the program.

### Internals

- What is `internal`, or has no word before it, is visible to the tests through `InternalsVisibleTo`. In the mod that is `Choosing`, `HabCrew`, `Harm`, `TeamCount`, `TeamScreen`, `UpKey`, both `Private<>` and `Pings.Shape`. 14 test files use them. Without the attribute the build fails, not the game.
- `private` never was: all of them are classes of their own, and none is a part of `Coop` (the only `partial` classes are in `Plugin.cs` and `CoopMenu.cs`). So nothing that compiles today can fail for that reason.
- Mono honours `InternalsVisibleTo`. If the game's version didn't, the first call would throw `MethodAccessException`: the first run shows it within seconds.

### A plan without the tests

- Today every `ShipCoop.dll` obeys an `autotest.txt`, also a friend's. Afterwards it writes one line in the log and starts as always. The plan stays where it is.
- So a leftover plan can't close the owner's game or take over their start. That happened once (`docs\lessons.md`, "Whatever starts the game").
- **`GameTest` proves both in every build,** so no run in the game is needed for it.
- `run-local.ps1` can't rely on the game to complain. It copies the DLL with `Copy-Item` under `$ErrorActionPreference = 'Stop'`, so a missing one ends the script before the plan is written. **Keep that order: first both DLLs, then the plan.**

### Test hooks that stay in the mod

More than 80 lines in shipped code say "for tests": counters, and switches that are off unless a test sets them. They stay in R4, as each belongs to code that a later step moves. **What a test sets, a later step can't rename or make private without mending the test.** The build says so, as it makes both DLLs:

| Set by | What | Matters for |
|---|---|---|
| AutoTest | `mCoop.CanShare`, `StickerShare.Pretend`, `Wardrobe.SuitKey` | R6 |
| PlayTest | `coop.Bump`, `Catching.TestTap` (HazardTest too) | R6 |
| BargeTest | `Barge.On` | R6 |
| CareerTest, KeepTest, OwnShipTest | `Harm.TestOff` | R6 |
| HazardTest | `Harm.TestBeams`, `Beams`, `Closest`, `NotHurtable`; `Tethering.TestRecall` | R6 |
| ChoosingTest, CrewTest | `Choosing.TestOld`, `HabCrew.TestOld` | R6 |
| KeepTest, OwnShipTest, TeamTest | `Keeping.LastPaid`, `Campaign.LastPay`, `TeamScreen.Pressed`, `TeamScreen.TestNews` | R6 |
| FeatureTest, SkipTest, TrainingTest | `Listening.TestNameless`, `SkipTalk.TestPress`, `Training.TestGap` | R6 |
| SoundTest, LevelTest, UiTest | `ToolSounds.Volume`, `LookSound.Volume`, `Talk.TestTyping` | R6 |
| PlayTest | `coop.TestMark`, `coop.TestPing` | R5, R6 |
| AutoTest | `mCoop.Level` (to null, and back), `mCoop.StayOut` | R7 |
| AutoTest, HazardTest, UiTest | The host's rules: `coop.BumpPlayers`, `HarmPlayers`, `LaunchPlayers`, `Level.LaunchSpeed`, `Level.TetherStrength`, `coop.RulesChanged()` | R8 |
| AutoTest | `mCoop.Code.ConfigFile.SaveOnConfigSet`, and the values of `Port`, `Code`, `Address`, `BadConnection`, `Record`, `OldMovement` | R9 |
| TrainingTest | `coop.Note` | R9 |
| UiTest, AutoTest, PlayTest, SkipTest, TrainingTest | `PanelOpen`, `MenuTab`, `List.Open`; `Ui.TestDown`, `TestHeld`, `TestMouse` | R10, R11 |
| CutTest, DriftTest, FeatureTest, PlayTest, AutoTest | `Cutting.Done`, `OnlyOurs`, `Problem`; `Sharing.TestHold`, `TestOld`, `TestNoNudge`, `TestStuck`; `Share.Asks`, `LastFelt` | R15, R16 |

Called: `TestTether` and `TestThrow` (HazardTest), `HudSpace.TestSay` (PlayTest), `Share.Melt` and `Share.Freeze` (AutoTest, ClashTest, DriftTest, PlayTest, ShareTest).

Only read: `mCoop.KeptEarly` and `mCoop.Covered` (AutoTest), and the counters.

### Smaller ones

- `test\obj\` then has two DLLs. `Tests.exe` and `FakePeer.exe` there don't look for DLLs, and `GameTest.exe` is told where they are.
- A two-PC test (`run-lobby.ps1`): the other PC joins with a plan of its own and needs `ShipCoop.Tests.dll` in its `BepInEx\ShipCoop\` as well. Friends who only play don't.
- `build.ps1` doesn't replace the DLL while runs take it from there. It stops before both, so nothing to do.

## What has to stay the same, and how it is shown

| What | How |
|---|---|
| The mod, after commits 2 and 3 | The same build number as after commit 1 |
| Every patch and every name | `-list` of both DLLs after commit 4, filtered as before, put together and sorted without doubles, against `local\r4-names-before.txt`: no difference |
| The code of the 33 files | `git show --summary -M commit4`: 33 renames, each 100% |
| What the offline tests say | Same groups, same number of tests. `GameTest` has four checks more |
| In the game: patches | `tools\game-results.ps1 -Against <folder of the runs before> -Patches`: the same, except the tests' own, which are the same too |
| In the game: verdicts | The same without `-Patches`. **Score each guest against its own host, and never part by part:** which part is cut or thrown differs from run to run |
| How the game itself ended | Also in each run's file. [The fault at closing](../../game-tests.md#the-game-ends-with-a-fault) is there before R4 already |
| The player's saves | `own saves are unchanged: True` in run 62, and `Career CoopTest made`. **This is the one that matters most** |
| The player's kept pay | Run 69 as before R4, and `game-run.ps1` has nothing to say about the owner's own files |
| Start-up | In the log of run 59: `Patched n of m places` with the numbers from before R4, and all lines before it in the same order |

**First, before the night's first run:** `game-run.ps1 -KeepSaves <new folder>`. Without a copy from the last 12 hours nothing is started.

**Runs:** [the same nine as before the first commit](#the-runs-before-the-first-commit), about 27 minutes.

No new offline test comes first: what moves are the tests themselves. `Door` in `GameTest` and the rehearsals take that part.

## Time, risk, and where to stop

Times are for a Claude session, from the trial and the known times of the scripts (build 24 s, check 30 s, all rehearsals 8 minutes). Waiting for a gap in the game is not in them.

| Commit | Time | Risk | If it goes wrong |
|---|---|---|---|
| 1 one way in | 3 min | Low. The order in `Awake` is all that counts | Seen in the first run |
| 2 `Game.props` | 2 min | None: the build number proves it | |
| 3 NameCheck | 2 min | Low | The rehearsals |
| 4 the move | 30 min | Medium: the scripts. The code, the projects and the build are tried | The build and the rehearsals fail, not the game |
| 5 docs | 5 min | None | |
| Runs | 27 min in the game, before and after | | |

**Stop after any commit.** After 1 to 3 everything works as today, with the tests still inside. Commit 4 can't be halved.

**Undo:** `git revert` of commit 4 alone brings the tests back into the mod.

## What later steps can rely on

- `src\` has only what players get. A search for who uses something no longer finds tests, and lines moved in R5 to R7 don't touch test files unless a name changes.
- **A changed name in the mod can break the tests' DLL, and the same build says so.** That is why both are always built.
- `TestRun` is the only door. R7 can hand the tests something better than the fields in the table above.
- `Game.props` is there for any further DLL that is built against the game.
