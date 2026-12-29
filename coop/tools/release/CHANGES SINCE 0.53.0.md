{written for 0.54.0}
# Mandatory Team Building: what changed from 0.53.0 to 0.54.0

For whoever works on the mod, people and coding agents: what is new, where its code is, and which page describes it. Players find the short list in `START HERE.txt`. The source is at https://github.com/acemagex/MandatoryTeamBuilding, and the paths here count from its folder `coop/`. How to work there is in its `CONTRIBUTING.md` and `AGENTS.md`.

| | 0.53.0 | 0.54.0 (this one) |
|---|---|---|
| Build | `42ae93ee` | `{build}` |
| Protocol | 117 | 118 |
| Game | Hardspace: Shipbreaker, Steam build 22302871 | the same |
| Loader | BepInEx 5.4.23.6, Harmony 2.9 | the same |

**The two can't play together.** Everybody needs the same version and the same build.

**How it was tested:** offline tests, a check of every name in the game's code that we patch or read, and runs in the game on one PC with a simulated second player. Not yet between real PCs. What the last runs didn't get to is in `START HERE.txt` under NOT SEEN IN THE GAME YET.

## What is new, and where it is

| Area | What | Code | Page |
|---|---|---|---|
| Menus | CO-OP is a page in the game's own main and pause menu, with the game's own question boxes. No window of ours is needed to host, join or leave | `src/Menu/` | `docs/design/co-op-menu.md` |
| Ending and leaving | The host is asked before a shift ends for all, or before they leave. A guest can't end it | `src/Menu/SiteLead.cs` | the same |
| Story | The host's story counts for the crew. Each guest's career notes what they finished together, in a file of ours, and offers to skip it. Nothing of the host's is written into a guest's save | `src/Story.cs`, `src/StoryAsk.cs`, `src/Core/HostStory.cs`, `SharedStory.cs`, `Story*.cs` | `docs/design/crew-story.md` |
| New limbs | The kiosk sells an arm or a leg. The host decides each sale once, and limb and bill come in one message | `src/Damage/LimbShop.cs`, `src/Core/NewLimbs.cs` | `docs/design/replacement-limb.md` |
| Death by cause | Whoever dies works out what the death leaves (charred, frosted, stiff, broken joints) and says it with the death. Two more are off by their dials: pressed flat, and nothing left beside a reactor | `src/Core/Body/Fate.cs`, `src/Damage/BodyFates.cs` | `docs/design/damage-and-death.md` |
| Suffering | Others are seen burning, live, freezing, leaking and choking | `src/Damage/` | the same |
| The dead | They are kept with the ship, for late joiners, the next shift and the next start of the game | `src/Players/Bodies.cs`, `src/Ship/SharedBodies.cs` | the same |
| Insides and blood | Bones and organs in a cut, a glowing cut, painted blood that is made on a second thread | `src/Core/Body/Section.cs`, `src/BloodLook.cs`, `src/Core/Liquid.cs` | `docs/blood.md` |
| Hands | A hand closes around the limb it holds | `src/Core/Body/Clasp.cs`, `Press.cs` | `docs/design/damage-and-death.md` |

## The network

`docs/network-messages.md` has every message with its bytes. The row of protocol 118 in its table of versions names all that is new or different since 117. A new message takes the next free number from 100 up, and any change to a message a new protocol number: `docs/network-messages.md` says how to get one.

## Two rules to keep

- **What is copied from the game's screens keeps no script of the game.** Keep places, pictures and texts of a copy, never its `Button`: that is destroyed, and the first click throws (`src/Game/GameCopy.cs`).
- **An error of ours in the game's log fails a test run,** also when every line of it passed (`test/game-run.ps1`).

## Known, and not solved

The lists in `START HERE.txt`, under NOT SEEN IN THE GAME YET and NOT FIXED OR NOT SHARED YET, are the whole of it.
