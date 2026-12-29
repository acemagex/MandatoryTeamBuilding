# Co-op: rules for agents and contributors

The co-op mod, for up to four players. [The rules for the whole repository](../AGENTS.md) hold here too. Paths on these pages and in the code count from this folder, `coop\`, except `docs\goals.md` and `docs\lessons.md`, which both mods share: they are in the `docs\` at the top.

**Read first:** [Goals and decisions](../docs/goals.md), always. [How the mod draws players](docs/drawing-players.md) for looks and movement. [Network messages](docs/network-messages.md) before touching a message. [Build order](docs/build-order.md) for how the steps hang together, and [how much is tested](docs/build-order.md#how-much-is-tested). [Tests that start the game](docs/running-the-game.md) before starting it.

**Any animation work,** also a small fix, a judgement or a plan: open [the rule for animations](docs/animation-pipeline.md) first and follow its gates. Cascadeur poses, no script and no Blender does. The one exception is how a player reacts to a hole or a hard impact: [the mod's code works that out](docs/animation-pipeline.md#what-the-mods-code-works-out), and it goes into the game only after the owner has said yes to a video.

## Commands

Run them in PowerShell from this folder, as `powershell -NoProfile -ExecutionPolicy Bypass -File <script>`.

| Command | What it does |
|---|---|
| `build.ps1` | Compiles, looks whether every name in the game's code that we patch or read exists, runs every offline test, makes `ShipCoop.dll` and `ShipCoop.Tests.dll` (the tests that run in the game; players don't get it) |
| `build.ps1 -Test gaps,hits` | Only these test groups; `-Test` alone runs them all. Needs no game |
| `build.ps1 -NoTests` | Only compiles and checks the names |
| `..\tools\check.ps1` | The full check for a pull request |
| `tools\test-tools.ps1` | Proves that the checks and tools fail when they should. Run it after changing `build.ps1`, `tools\`, `test\*.ps1`, the hook or `..\tools\check.ps1`. All of it takes about 26 minutes. `-Only check` and the like: one part. `-Named`: only the cases that can notice your change |
| `tools\deploy.ps1 install`, `restore`, `status` | Puts your build in the game, and the previous DLL back |
| `test\game-run.ps1`, `test\run-local.ps1` | [Tests that start the game](docs/running-the-game.md). What each one proves: [the list](docs/game-tests.md) |
| `tools\game-results.ps1` | What those runs had to say, also compared with earlier ones |
| `tools\release.ps1` | Makes the zip for players in `dist\`, only from `main` as it stands on GitHub |
| `tools\compare-recordings.ps1` | How smoothly each PC showed what the other one moved ([measuring movement](docs/measuring-movement.md)) |
| `tools\sounds.ps1` | Makes [our own sounds](docs/sounds.md) in `sounds\` from the downloads, by the list in `tools\sounds\Cuts.cs` |
| `tools\game-index.ps1` | Lists the game's classes and methods in `reference\game-index\` |

## Protocol numbers

- **A change to a message takes the next free number,** in `src\Core\Protocol.cs`, in the history of [Network messages](docs/network-messages.md) and in `reference\versions.csv`. Two branches that both take it merge without a conflict, and then two different mods claim to match. So look through the open pull requests first and name the number in yours. The check stops a number that is there twice: whoever merges second takes the next one.
- **A version change** also touches `src\Plugin.cs`, `README.md`, the title of the messages page and the texts in `tools\release\`. The check says which one you forgot.

## Code

- **New code may use C# 9,** and nothing newer: `$"text"`, `?.`, `nameof`, `=>` members, pattern matching. Don't rewrite old code just for that. The build uses the .NET 10 SDK ([what doesn't work in the game's Mono, and why](docs/compiler.md)). Any warning stops the build, and so do the analyzers' rules in `.editorconfig`.
- **No NuGet packages** and no other downloads for the build without the owner's yes.
- Every `.cs` file under `src\` is in the mod by itself, and every one under `test\game\` in the tests' DLL. The files in `src\Core\` know nothing of the game, so that the offline tests can use them: keep it that way. A new one that needs no game goes there. A part of the mod that can be on or off is a `Feature` with a line in `MakeFeatures` (`src\App\FeatureList.cs`). It has no `try` of its own around everything, and its `End` gives back all that it holds.
- A test goes in a method marked `[Group("name")]` in `test\`, and one that needs the game in `test\game\`; each group is a process of its own. Don't write a test that passes only on a quiet PC.
- Check that a game class or method exists before you use it (`tools\game-index.ps1`). `tools\NameCheck.cs` stops the build when one that is looked up by its name doesn't, or when it can't tell which name that is.
- Patch through a `PatchSet`, in a `static void Patch(PatchSet patches)` that `Plugin.Awake` gives to `Hook`: a feature gets all of its patches or none, and the log says which places are gone. Read a private field of the game through `Private<>`. Keep a feature's in a nested class and name that in `patches.Needs` (or `Has`, when the feature works without them), so that a missing one shows at the start.
- If something of ours can't be loaded, show the player without it. An error in the looks never stops the game.
- No new objects, meshes or materials in every frame.
- Shapes on other players carry no colliders and no game scripts. Never put the game's `StickerSlot` on another player's tool.
- Never call `Shader.WarmupAllShaders()`: it reset the graphics driver.
- `ShipCoop.Coop.Instance` and its `PanelOpen` keep their names: the ship builder asks for them.

## Files

- Our own assets are listed in [`reference/assets.csv`](reference/assets.csv): who made each, and why we may use it. Extracted copies of the game's files for work on this PC go in `local\`, which git ignores.
- Designs and research are in `docs\design\`. They say what was planned and tried, also where it turned out differently.
