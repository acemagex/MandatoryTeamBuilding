# The compiler

The build uses the C# compiler of the **.NET 10 SDK**, pinned to **C# 9**, since 2026-12-23. `build.ps1` calls it, and its switches are the same as with the old one (`csc.exe` 4.8 from Windows, C# 5).

**New code may use C# 9,** since the new compiler's DLL has passed [its runs in the game](#in-the-game). Don't rewrite old code just for that.

## What it needs

- `winget install Microsoft.DotNet.SDK.10`, from Microsoft, MIT license. `global.json` takes 10.0.405 or a later 10.0.4xx. Friends who only play need nothing.
- **Nothing is downloaded.** `nuget.config` has no sources, so a project that asks for a package fails. Microsoft's reference files for the .NET Framework are such a package: we compile against the ones in Windows, and the mod itself against the game's own DLLs.
- `build.ps1` switches off what the SDK sends to Microsoft about its use, and its look for updates. Whoever calls `dotnet` by hand has to do that as well: `DOTNET_CLI_TELEMETRY_OPTOUT=1` and `DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1`.

| File | What it is |
|---|---|
| `ShipCoop.csproj` | The mod: every file in `src\` |
| `test\game\ShipCoop.Tests.csproj` | The tests that run in the game: every file in `test\game\`, built on the mod. Players don't get this DLL |
| `Game.props` | What those two have in common: the game's DLLs that they may use, and nothing else |
| `test\Tests.csproj`, `FakePeer.csproj`, `PatchTest.csproj`, `GameTest.csproj`, `tools\NameCheck.csproj` | The programs around it. `GameTest` runs methods of the game itself without the game, with the finished mod's patches on them. That works for one that only reads lists and memory. It also tries how the mod finds its tests (`src\TestRun.cs`), with both finished DLLs |
| `test\BankTest.csproj` | Plays [our own sounds](sounds.md) in the sound engine of the installed game, without the game |
| `tools\sounds\MakeSounds.csproj` | Cuts those sounds out of the downloads: `tools\sounds.ps1` |
| `test\NoGame.props` | For the offline tests and the stand-in player: every file in `src\Core\`. Those know nothing of the game, or they don't compile here |
| `Directory.Build.props` | What they all have in common |
| `.editorconfig` | The analyzers' rules that stop the build |
| `ShipCoop.slnx` | All of them together. Open this one in an editor |

## The same source, the same build number

Our build number is the DLL's module id. The new compiler makes it from what is in the DLL, so the same commit gives the same number in every folder and worktree, and those builds can play together. `tools\test-tools.ps1` proves it with three folders. Another version of the SDK may give another number.

**So a number no longer says when a DLL was built, and two builds with the same number are the same file.** A change in a comment doesn't change it either.

## Which language, in the game's Mono

The compiler is newer, but the game's runtime stays as it is: Unity 2020.3's Mono, with its own `mscorlib` and `netstandard`. Syntax that the compiler turns into ordinary code works. What needs support from the runtime doesn't.

| | Examples |
|---|---|
| Works, as only the compiler is involved | Text interpolation, `?.`, pattern matching, switch expressions, local functions, nullable annotations |
| Needs a small type of our own, or one that may be missing | `init` and records (`IsExternalInit`), ranges such as `a[1..]` (`Index`, `Range`) |
| Doesn't work | Default interface methods (Unity's manual for 2020.2 says so) |

- Not newer than C# 9: later versions also change which overload is picked when `Span` types are around, which could change behaviour without a warning.
- A type that the game's framework lacks is an error in the build, not in the game.
- It is a one-way door: once new syntax is in, nobody can build without the SDK.

## Compared with the old compiler

The same source was built with both on 2026-12-23, and the two DLLs compared method by method.

- All 4032 types, fields and methods are there, with the same attributes and default values. Four methods of events got a mark that says that the compiler wrote them. The same 111 patches and 255 names of the game.
- Of 1971 methods, 1925 call, read, write and make the same things in the same order. In 17 only the order in the file differs. In 29 the compilers write the same thing in another way: a list of numbers as one block, `Array.Empty` instead of a new empty list, a `switch` on texts without a dictionary, `a += b` on a field through its address. The numbers of the unnamed types differ too.
- Texts are joined with `ToString()` first, and waiting loops use other numbers for their steps. That is in some 600 methods and changes nothing.
- **One word of the source had to change:** `keep.Add(ref entity)` in `Sharing.cs` is now `keep.Add(entity)`. C# 5 demanded `ref` where a method takes `in`, and C# 9 refuses it.

## In the game

Piece N played on 2026-12-24 with the new compiler's DLL (build `efc9dc29`), and was compared with the untouched 0.19.0 of [the baseline](game-baseline.md), which the old compiler had made.

- **Harmony patched the same places:** 81 for a host, 83 for a guest.
- Runs 59 (host), 61 (leaving during a load) and 62 (a career for three) said the same as the baseline's.
- Run 60 (a guest with a grapple, pings and bumping) was made three times. The first time two lines failed that pass in the baseline, `Grappled a player` and `Against a wall`. The next two times both passed, and every line was the same as the baseline's. The old compiler's DLL of the same source ran once and passed both as well. The likely reason is chance: both tests start in the middle of drifting wreckage, and a part was in the way. That wasn't seen, as the log doesn't name the part.

## Analyzers

`.editorconfig` has the rules that stop the build, with what each is for. They are the ones that find a mistake that is one for certain. Each was tried with a planted mistake, which `tools\test-tools.ps1` repeats, and none complains about today's source.

With every rule on, the SDK had 1508 remarks about `src\` and not one real mistake. So these stay off, and why:

| Rule | Remarks | Why not |
|---|---|---|
| CA1508, a check for null that is never true | 23 | **Wrong here.** Unity's objects equal null once they are destroyed, and that can happen during any wait. Following it would remove checks that we need |
| CA1305, CA1310, numbers and texts by the PC's language | 483 | Only texts for people. What we write to read back already says `InvariantCulture`. Worth another look if that ever goes wrong |
| CA1031, `catch` of everything | 149 | On purpose: an error of ours must not stop the game |
| CA2000, CA1001, CA2213, things that are never closed | 21 | Harmony, and things that live as long as the game |
| CA1806, a result that nobody uses | 4 | Finds real mistakes, such as a `Replace` whose result is lost, but the four are on purpose. A candidate for when those lines are touched |
| CA1051, CA1062, CA2211 and the rest | 831 | Style, or speed that doesn't matter here |

Not tried: nullable reference types. They need annotations in every file, so they are for code that is being rewritten anyway.

Sources: [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core), [Unity 2020.2 on its C# compiler](https://docs.unity3d.com/es/2020.2/Manual/CSharpCompiler.html), [the analyzers' rules](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/), and `winget show`.
