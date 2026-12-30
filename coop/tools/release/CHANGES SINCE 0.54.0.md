{written for 0.55.0}
# Mandatory Team Building: what changed from 0.54.0 to {version}

For whoever works on the mod, people and coding agents: what is new, where its code is, and which page describes it. Players find the short list in `START HERE.txt`. The source is at https://github.com/acemagex/MandatoryTeamBuilding, and the paths here count from its folder `coop/`. The number at the end of a row is its pull request there, which says how it was checked, what went wrong, and what to look at first. How to work there is in `CONTRIBUTING.md` and `AGENTS.md`.

| | 0.54.0 | {version} (this one) |
|---|---|---|
| Build | `14e0fee0` | `{build}` |
| Protocol | 118 | 119 |

**The two can't play together.** Everybody needs the same version and the same build.

## What is new, and where it is

| Area | What | Code | Page | Nr. |
|---|---|---|---|---|
| Name | The mod says Mandatory Team Building everywhere. DLLs, settings and files beside the saves keep their names | `src/Core/ModName.cs` | `docs/design/co-op-menu.md` | 26 |
| Moves | Others are seen thrusting, burning, choking, pulled by air, bracing and pushing off, in 33 finished clips. Each fire gets one of two moves by chance | `src/Core/Body/ClipPlayer.cs`, `src/Players/Avatar.cs` | `docs/design/animation.md` | 24 |
| Quiet moves | Floating idle, a tool held ready, and switching tools. The new tool is there after 0.43 s, and every tool sits higher and further ahead of the chest | the same | the same | 41 |
| Holes and stumps | Somebody with a hole folds over it and a free hand goes there. A stump is held until it is closed. Worked out by the code, wherever the wound is | `src/Core/Body/WoundHold.cs`, `StumpHold.cs`, `Flinch.cs` | `docs/design/player-body.md` | 43 |
| Holes in a cut limb | A hole goes on bleeding and hissing when a cut in two goes through the same limb and leaves it on the shorter end | `src/Core/Body/BodyPiece.cs`, `src/Players/Wounds.cs` | the same | 47 |
| Rolling | The body goes along with a roll by code. The pack slides down up to 6 cm, so that the helmet stays clear of it | `src/Core/Body/Rolls.cs` | the same | 44 |
| Hips | After a long roll they come all the way back under the view | `src/Core/Body/BodyMotion.cs` | the same | 23 |
| Frozen | A frozen body stays locked for good. It doesn't thaw any more | `src/Core/Body/Fate.cs`, `src/Core/AfterDeath.cs` | `docs/design/damage-and-death.md` | 31 |
| Current | The dead cramp: whole limbs lock, the back arches, and then it lets go at once | `src/Core/AfterDeath.cs` | the same | 31 |
| Pressed flat | Gone, with its two rules | `src/Core/Body/Fate.cs` | the same | 31 |
| Broken joints | They give way as the blow hit them, one to three by its speed | `src/Core/Body/Fate.cs` | `docs/design/player-body.md` | 33 |
| Crushed | Chest plate, pack and helmet are pressed in flat on both sides, the deeper the harder the two things met. The visor cracks and goes in with its helmet, and air shoots out | `src/Core/Body/Crush.cs`, `Flat.cs`, `Pane.cs`, `src/Core/Might.cs` | the same | 33, 51 |
| The dead stay as they died | Charred, frozen and broken bodies are still so in the next shift, after a restart, and for whoever joins late | `src/Core/Body/KeptBody.cs`, `src/Ship/SharedBodies.cs` | `docs/design/damage-and-death.md` | 32 |
| Cut-off limbs | A limb of an earlier life is in the same place for everybody, and can be cut | `src/Ship/SharedBodies.cs` | `docs/design/netcode/n6-bodies.md` | 25 |
| Inside of a cut | Bones and organs come sooner after a long cut, as along a thigh: in half of the time, and lengthwise through the body in a quarter | `src/Core/Body/Section.cs` | `docs/design/skeleton-inside.md` | 48 |
| Visor | Its rim lights up when a team-mate writes or pings | `src/Core/RimLight.cs`, `src/Damage/VisorLook.cs` | `docs/design/sound-and-ui.md` | 37 |
| Kiosk | It sells a limb also after a change of number or host, and takes no money without one. Alone it says why it doesn't | `src/Damage/LimbShop.cs`, `src/Core/NewLimbs.cs` | `docs/design/replacement-limb.md` | 36 |
| Story | When the mod loads the Hab again, it presses on from the loading screen by itself | `src/HabReload.cs` | `docs/design/crew-story.md` | 22 |

## For whoever builds and tests

- **Nobody waits for a review any more:** whoever opened a pull request merges it once both checks are green, and what is wrong is taken back. `AGENTS.md`, "How work gets into `main`".
- **Test runs on a desktop that nobody sees:** `test/game-run.ps1 <piece> -Hidden` (35). They work on any PC (38), and leave the ship builder's DLL out (30).
- **Temporary files** of scripts and tests go into `local/temp` of the clone (42).
- Three tests over a real connection wait for what happens and not for the clock (28), and the proofs of the check work in the new folders (27).
- `tools/github.ps1` sets the protection of `main` from any console (21).
- When a move needs no film, and the owner's decisions of 29 and 30 December (39).

## The network

`docs/network-messages.md` has every message with its bytes. The row of protocol 119 in its table of versions names all that is new or different since 118. A new message takes the next free number from 100 up, and any change to a message a new protocol number: the page says how to get one.

## Saves

Nothing changes in the game's own saves. The mod's file with the dead beside them holds more now. Bodies that 0.54.0 kept there are gone once after the update.

## Known, and not solved

- After a long cut, as along both thighs, it can take about half a second until its inside is there. Behind a splitsaw nobody sees that, as the end still glows.
- What else is known is in `START HERE.txt`, under NOT SEEN IN THE GAME YET and NOT FIXED OR NOT SHARED YET.
