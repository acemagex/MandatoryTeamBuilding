# R15: `Sharing` in parts

Step 15 of the [refactor plan](../refactor-plan.md), built on 2026-12-25 on `claude/next` (R4 to R7). It only moves code: a player notices nothing, and the messages are the same.

**The result:** `src/Sharing.cs` had 1,835 lines. Now each subject has its file in `src/Ship/`, and movement is a class of its own behind a narrow way in, so that netcode step [N2](../netcode/n2-timeline.md) has one file to replace.

## What is where

| File | What | Lines |
|---|---|---|
| `Ship/Sharing.cs` | The beginning and the end, the messages, what is done in each frame, the patches, and the feature | 460 |
| `Ship/Cuts.cs` | Cuts, broken joints, lost parts | 160 |
| `Ship/Groups.cs` | Which parts move together, and mending it when two PCs differ | 290 |
| **`Ship/Movement.cs`** | What is told about moving parts, and how those that others move are steered. **A class of its own** | 380 |
| `Ship/Holding.cs` | Who holds what: hands, grapple, tethers, throws. [N4](../netcode/n4-owners.md) replaces most of it | 230 |
| `Ship/Nudges.cs` | Pushing parts with the body | 60 |
| `Ship/Burning.cs` | What burns up, and melting with the stinger | 170 |
| `Ship/Explosions.cs` | Explosions: the host's only, shown to the others | 170 |
| `Ship/Reactors.cs` | Reactors, and no alarms while catching up | 110 |
| `Ship/Salvage.cs` | Who gets the credit for a part | 50 |
| `Game/Vectors.cs` | `V`, `Q`, `R`: between the game's vectors and ours | 13 |

All but `Movement` are one class still, `Sharing`, as a `partial` one.

## The narrow way in

`Movement` gets what it needs through `Movement.IShip`, and `Sharing` fills that in at the end of its file: which groups there are, who has one, whether it is being taken apart, the last change that is finished, and how to send. The rest calls these:

| Call | When |
|---|---|
| `Hear`, `HearGuest` | News of groups has come |
| `SendMoves`, `SendMoving`, `SendCertain`, `Story`, `Want` | Something is to be told |
| `Step`, `Steer` | A physics step |
| `Start`, `Follow`, `Decide`, `CatchUp` | The ship is there, this PC follows a host, it decides for itself, a change is finished |
| `About`, `SetGoal`, `Now`, `Read` | Where another PC has something, and where it is here |

N2's `Follow.IShip` is the same idea with fewer calls.

## Changes to the plan

| The plan says | It is | Why |
|---|---|---|
| `Sharing.cs` into `Ship/*` | One `partial` class, but for `Movement` | 45 of its members are used elsewhere, most of them by the tests in the game. Ten classes would have changed all of those lines while three other lanes work, and [R16](../refactor-plan.md) opens the state anyway |
| Cuts and joints apart | One file | They share the queue of what is expected, and 160 lines are no trouble |
| `Switches`, `Air`, `Fires`, `Barge` to `Ship/` too | They stay in `src/` | Nobody is waiting for it, and the damage lane works in them |

Names that changed: `Sharing.OldWay` and `TestOld` are `Movement`'s, `Share.Movement()` is `Share.Moving.Report()`, and `Record`, `MovesIn`, `HandOvers` are `Share.Moving`'s as well.

## How it is shown that nothing changed

- **The first two commits are a pure move.** The DLLs before and after were compared, instruction by instruction: 6,901 fields and methods in both, and no difference.
- **The third one** changes calls and names: 25 methods differ besides what is new. That list was read. Each goes through `Moving` or `IShip` now to do the same in the same order, or has handed a part of itself to a method of `Movement`.
- **The second and third commit don't compile on their own:** `Nudges.cs` used `Exception` without naming `System`. The commit after them mends that, and they were compared with that one line added.
- All offline tests pass, and so do the checks of every patch, private field and name in the game's code.
- In the game: run 12, as for every step that only moves code ([how much is tested](../../build-order.md#how-much-is-tested)). **Not made yet.**
