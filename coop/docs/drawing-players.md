# How the mod draws players

For whoever changes how the other players look and move. How to build and test stands in [AGENTS.md](../../AGENTS.md), what the mod does in the [README](../README.md), and what the PCs tell each other in [Network messages](network-messages.md).

## See your changes quickly, without other players

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File test\run-local.ps1 -Role looks
```

This starts the game, lines up all four suits in a real bay, takes pictures and closes the game again. The pictures
land in `BepInEx\ShipCoop` in the game folder:

| Picture | Shows |
|---|---|
| `suits-plain.png` | The plain stand-in figures, used until the suits have loaded |
| `suits-front`, `-side`, `-back`, `-close` | The suits holding the splitsaw, the stinger and the grapple |
| `suits-stickers*` | Stickers on the tools |
| `suits-jets1` to `3` | Gas for every way of moving, rolling and looking |
| `suits-smoke1` to `3` | Other smoke materials to choose from |

`test\game\Gallery.cs` is that photo session. Add your own poses there.

To see a player who moves, against a stand-in player on your own PC:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File test\run-local.ps1 -Role host
```

Close the game before either one, and leave the PC alone until the game has closed itself. **Both put your build
into the game,** so put the one that everybody has back before a real session. They compare your saves before and after,
and say whether they are unchanged.

## How another player is drawn

About every frame, `ShowOthers` in `src\Players\Others.cs` does this for each other player:

1. **Position:** `PoseBuffer` (`src\Core\Protocol.cs`) shows them 0.1 seconds in the past, so there are always two known
   poses to glide between.
2. **Suit:** `Avatar` (`src\Players\Avatar.cs`) puts the suit there. Its root is at the player's eyes, looking
   along +Z. The suit itself comes from `Wardrobe` (`src\Models.cs`), which also paints it in the player's color.
   `BodyKit` makes one of it that bends, and `Avatar.Move` poses that in every frame.
3. **Tool and gas:** `Avatar.Act` passes on what they do to `Gear` and `Jets` (`src\Gear.cs`).
4. **Beams and lines:** `src\Beams.cs` draws the cutter's beams, `src\RopeLines.cs` the grapple and tethers.

What you know about another player at any moment is `struct Pose` in `src\Core\Protocol.cs`: position and rotation, which
way they push (`Push`), the tool in hand (`Tool`), the cutter's beam and where it ends, the splitsaw's rail, the
grapple line and who it holds, and how close they are to breaking free (`Strain`). Much can be animated from that
alone, without sending anything new.

## Where animation stands today

**The suit bends since 25 December 2026,** and nobody has seen it in the game yet. [The player's body](design/player-body.md) says how.

- **Code moves most of it:** hips that stay behind the view, legs that trail, hands on tools, held parts and held players. Every number of
  that is in `src\Core\Body\BodyFeel.cs`.
- **Clips add the rest,** from `assets\clips\`. All 53 are placeholders: new ones are made by
  [the rule for animations](animation-pipeline.md).
- **The stiff suit is still there,** for whoever's body can't be made or breaks: `Gear.Bend` bends its right arm once, while
  loading, and `Avatar.Hold` swaps the straight arm for it.
- **Tools don't move in the hand.** They sit at a fixed place (`Place`, `Turn` and `Size` in `Gear.cs`). Only the
  splitsaw's rail turns.
- **The scanner isn't shown.** The cutter, the grapple and the charge detonator are.

## Ideas to start with

These are suggestions, easiest first. Pick what you like, or something else.

1. **How the body feels:** the numbers in `BodyFeel.cs`.
2. **Tool kick and sway:** recoil on a splitsaw cut, shaking while the stinger melts, a pull when the grapple holds
   something.
3. **Better gas, beams and impacts:** `Jets` in `Gear.cs`, and `Beams.cs`.
4. **The scanner in the hand.** Its model would have to be found in the game's files first.

## Which ship, and how a guest gets into it

`src\App\ShipFlow.cs` knows which ship this PC is in (`Here`) and which one the host is in (`Level`), and loads the host's. What a guest's
PC does next is decided in `src\Core\Following.cs`, which knows nothing of the game. A new wish about joining begins with a line in
`test\FollowingTests.cs`.

## Adding something new

A part of the mod that can be on or off is a `Feature`: a class with a beginning and an end, at the bottom of its own file. `PingsFeature` in
`src\Pings.cs` is a short one to copy. It gets a number and a name in `src\Core\Features.cs` and a line in `MakeFeatures` in
`src\App\FeatureList.cs`. When it breaks, the mod turns it off until the next ship and tells the player, so it needs no `try` of its own
around everything. Something small that only draws or plays a sound gets a `Fuse`, as in `src\ToolSounds.cs`.

## Things we learned the hard way

- **Never call `Shader.WarmupAllShaders()`.** It reset the graphics driver.
- **C# 9 and nothing newer:** the game's own runtime is older than our compiler
  ([what doesn't work in it](compiler.md)). Any compiler warning stops the build.
- **A new `.cs` file is in the build by itself,** also in a folder under `src\` or `test\game\`.
- **Keep shapes free of colliders and game scripts.** With them, a suit could be cut, grappled or counted as part of
  the ship. The photo session says if anything else got in.
- **Never put the game's `StickerSlot` on another player's tool.** The game would fill it with your own stickers.
- **If something can't be loaded, show the player without it.** An error in the looks must never stop the game.
  See how `Dress` and `Beams.Update` do it.
- **Don't make new objects, meshes or materials in every frame.** Up to three other players are drawn at once.
- **Bounce lighting (SSGI) isn't worth trying again:** it hardly changed the picture and cost 2 to 5 ms a frame.
- **Check a game class or method before you use it.** `tools\game-index.ps1` writes them all to
  `reference\game-index`. Patches to the game must check that their target exists and log a warning if it doesn't.
