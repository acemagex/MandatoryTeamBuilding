# Refactor audit (0.18.0, protocol 31)

What is wrong, weak or slow in the code of 0.18.0, and what is fine. The plan that follows from it is [refactor-plan.md](refactor-plan.md).

Written 2026-12-22 against commit `1369bf4`. No code was changed. Line numbers are from that commit.

## How to read this

- **Severity.** High: breaks a session for a player, or their trust in it. Medium: something stops working or gets worse until a restart, or it stands in the way of the coming work. Low: small, rare or cosmetic.
- **Confidence.** Proven: it follows from our code and the game's own compiled code. Suspected: likely from the code, but it needs a test or a measurement.
- **For netcode** marks what the netcode design should settle, not the refactor.

## In short

1. The code is careful where it matters most: messages are checked when read, saves are protected, native memory is freed, and the average cost per frame is small. This is not a rescue job.
2. The structure is the real problem. Almost everything meets in `Coop` (`src/Plugin.cs`) and `Sharing`. A new message touches about 9 places, a new host rule about 13, and gore, ragdolls and new networking need many of both.
3. One error switches a whole feature off until the game is restarted, and the other players are not told. If it happens to the host's sharing, guests keep cutting a ship that no longer answers.
4. Leaving a session while a career ship loads leaves a black screen, by reading the code.
5. Nothing checks the 60-odd patches against the game before a player starts it, and the parts most likely to break in a refactor (`Coop`, `Sharing`, `Campaign`) have no offline tests.

## Numbers

| | Shipped code | In-game test code in the same DLL |
|---|---|---|
| Lines | 14,163 | 4,810 (25%) |
| `catch` blocks | 154, of which 11 empty | 18 |
| Lines that look up private members by name | 185 | 50 |
| `harmony.Patch` calls | 62 | 10 |
| Scene-wide searches | 25 | 38 |

The 11 empty catches are in clean-up and best-effort code (stopping a rumble, deleting an old file) and are fine. Of the 25 scene searches none runs every frame: they run once per ship, once per subtitle, or once a second only until the thing is found. `Health` runs five of them every 30 seconds, spread out, and logs their cost: 1 ms at most.

---

## Correctness

### C1. Leaving while a ship loads leaves a black screen
**High. Proven by reading, not reproduced.** `src/Plugin.cs:549`, `915`, `768-774`, `800-807`, `210-222`

The mod switches off the game's "press a key" screen before it loads the host's ship, and presses that key itself afterwards (`Game.Uncover`), then switches the screen back on. Both happen in the same routine. `Disconnect()` drops that routine (`mLoading = null`), so if a guest leaves, joins someone else, or gets a bad message in the middle of a load, the second half never runs.

- In a career ship the game then waits for a key with nothing on screen. The comment at line 204 describes this as "the black screen guests saw in 0.17.0".
- In any ship, the game's own "press a key" screen stays off until the game is restarted. The setting is a plain field on `SceneLoader`, made true only in its constructor (checked in the game's code).

The same happens when anything throws inside `Update` during a load (line 915).

A connection that merely drops is handled: the session object stays, and the routine finishes.

### C2. One error turns a feature off until the game restarts
**High for sharing on the host, medium for the rest. Proven.** `src/Plugin.cs:676-682` and the places below

Every feature follows the same rule: on the first exception, off for good.

| What | Where | Who is told |
|---|---|---|
| Cuts and moved parts | `Plugin.cs:676` | only this player |
| Pay | `Plugin.cs:928` | only this player |
| Grappling and tethering players | `Plugin.cs:629` | log only |
| Alerts and dialog | `Plugin.cs:652` | log only |
| Bumping | `Plugin.cs:665` | log only |
| Pushing loose parts | `Sharing.cs:1449`, by setting a **test** switch | log only |
| Beams, ropes, tools and jets, tool sounds, looking around, level me, cut preview, head-up display, stickers, menu | `sBroken`, `mBroken` or `sFailed` in `Beams.cs:54`, `RopeLines.cs:68`, `Gear.cs:365`, `ToolSounds.cs`, `LookSound.cs:28`, `LevelMe.cs`, `CutPreview.cs:62`, `HudSpace.cs`, `Stickers.cs:47`, `CoopMenu.cs` | log only |

Switching off is the right first reaction. What is missing: a second try at the next ship, and telling the others. When sharing fails on the host, guests stay connected, their cuts are sent and never answered, and nothing says why.

It also swallows one error that was meant to do something else. A guest that misses a numbered change throws `InvalidDataException("Missed a change to the ship")` (`Changes.cs:749`). Everywhere else that means "disconnect and load again". Here it happens inside `Share.Update`, whose own catch (`Plugin.cs:907`) treats it as a broken feature. *What to do instead is for netcode; that it must not mean "off until restart" is not.*

### C3. A query that is never freed
**Medium. Proven.** `src/Harm.cs:41-45`

`Me()` makes an ECS query on every call and never disposes it. The game's ECS version keeps the query's data once, but allocates a small `EntityQueryImpl` for every call and registers it until `Dispose` (checked in `Unity.Entities.dll`).

- `Checklist.Update` calls it 5 times a second in every career shift with others in the ship (`Checklist.cs:186`), about 18,000 an hour. The checklist does this to tick a box that says "you were hurt".
- With a beam visible it is called two more times per frame per player. The first of the two (`Harm.cs:89`) only feeds counters for tests.

Small in bytes, but it only grows, and it is a one-line fix. Every other query in the shipped code is disposed or kept once per world (`Campaign.cs:275` is the pattern to follow).

### C4. Messages pile up for a guest who isn't in the ship
**Medium. Proven.** `src/Plugin.cs:985-987`, `569`

While a guest is connected but not in the host's ship, every ship message is kept, including movement at 10 a second, and all of it is replayed at once when they arrive. For the seconds of a normal load this is needed and works. A guest who stays in the main menu, in the Hab, or in a ship of their own collects for as long as they stay. The list is only emptied by a new ship or a lost host.

Movement messages in that list are worthless by then, as only the newest place of a part counts.

### C5. Two guests with the same name share one pay
**Medium. Proven.** `src/Campaign.cs:43`, `341-343`, `361`

Who is working is kept by player *name*. On a home network everyone's default name is "Cutter" (`Plugin.cs:45`), and Steam names can be equal too. Two guests with one name count as one worker, and one of them gets no share. The ledger itself (`Ledger.cs`) copes with equal names.

Coming back under the same name has to keep working (there is an offline test for it), so the key needs to be the player number while they are connected, and the name only to recognise someone who returns. A better identity (the Steam id) is **for netcode**.

### C6. Moving parts drift after a long frame
**Medium. Suspected. For netcode.** `src/Sharing.cs:32-43`, `76`, `297`, `1213`, `1517`

Movement is stamped with the sender's `Time.time`, which Unity holds back in long frames. After one, the sender's clock is permanently behind by what was cut off. The receiver compares with the quickest message so far and lets that estimate rise by 0.00002 s per message, or starts afresh above 1.5 s. Anything in between makes every later message look late, so parts are pushed ahead of where they are (up to 0.8 s of travel, line 1268) for minutes (10 to 20 messages a second). The logs show long frames of 0.15 to 1.2 s in normal play.

Player positions use the session's own stopwatch and don't have this problem.

### C7. A rise in ping starves the smoothing for minutes
**Medium. Suspected. For netcode.** `src/Protocol.cs:416`, `435`

`PoseBuffer` shows players 0.1 s in the past, measured from the fastest delivery so far. That estimate also only rises 0.00002 s per position. If the ping goes up by 100 ms and stays there, the buffer is empty at first and takes 5,000 positions, four to five minutes, to fill again, and players move in steps meanwhile. In the last recorded session 42 of 260 half-minute periods had a gap of over 100 ms between positions, 6 over 200 ms.

### C8. Breaking free ignores the player's own keys
**Medium. Proven.** `src/Catching.cs:303`

A caught player breaks free by tapping Space, read straight from the keyboard. Whoever plays with a gamepad, or has moved "thrust up" to another key, can't.

The obvious fix doesn't work: while a player is held the mod blocks "thrust up" (line 311), and the game does that by disabling the action, so it never reports a press. The key bindings themselves can still be read (`InControl.BindingSource.GetState` is public), which works for keyboard and gamepad alike.

### C9. A failed first patch would stop the mod half-way
**Low now, high after a game update. Proven.** `src/Plugin.cs:85`

Every group of patches is wrapped in a try, except the one that tells the mod a ship is loading. It comes after `Coop.Instance` is set, so if the game renames that method, `Awake` ends there: the mod is visible, F8 works, players can connect, and nothing else exists. See R1.

### C10. Exceptions in the frame loop
**Low. Proven.** `src/Plugin.cs:857-925`

- A message whose handling throws anything but `InvalidDataException` is lost, and the rest of that frame's work is skipped (line 915). If the cause stays, it is logged every frame.
- `ShowOthers`, `Harm.Update` and `UpdateMenu` (919-922) are outside the try.
- `FixedUpdate` calls `mHealth.FixedUpdate` and `View.FixedUpdate` (662-663) without one. Both only measure.

### Smaller ones

| What | Where | Confidence |
|---|---|---|
| Hosting: leaving waits 0.1 s and up to 1 s more on the main thread. **For netcode** | `Session.cs:156-173` | Proven |
| Steam connections are read by a loop that sleeps 2 ms between looks. **For netcode** | `Steam.cs:78` | Proven |
| Positions wait behind everything reliable that is queued. **For netcode** | `Session.cs:558-565` | Proven |
| Positions are sent every 50 ms *rounded up to a frame*, so 15 to 20 a second, unevenly. **For netcode** | `Plugin.cs:1277` | Proven |
| If loading the host's ship again fails, sharing stays off with only a line in the panel | `Plugin.cs:1081`, `828` | Suspected |
| Chat lines stay in the menu after joining someone else | `Talk.cs:21` | Proven |
| Chat switches all controls off and on with an event the game also uses, and the game doesn't count who asked (`LynxControls.HandleActionBlockerAnyAndAllInputEvent` just sets on or off). The last to speak wins. The mod's own chat and menu can't collide | `Talk.cs:76`, `CoopMenu.cs:68` | Suspected |
| Every ship loaded from a host is remembered until the game closes | `Campaign.cs:92` | Proven |
| Accepting two Steam invites quickly may leave the first lobby joined | `Steam.cs` | Suspected |

### Threads

I looked for races between the network threads and the main thread and found none. Messages cross in a `ConcurrentQueue`, the player list is only touched under `mGate`, single values are `volatile`, positions are swapped with `Interlocked`.

### What the host believes

Every message is length-checked and range-checked when read, and a bad one gets the sender disconnected. After that the host does what a guest in the same ship asks: cut any part from any distance, burn it, hold it. Among friends who were invited that is acceptable. It is a decision for the netcode design, not a bug.

---

## Structure

### S1. `Coop` is eleven things
**High. Proven.** `src/Plugin.cs` (1,690 lines), `src/CoopMenu.cs`

One class holds the settings, connecting, Steam lobbies, loading and following ships, handling every message, starting and stopping features, problem reports, measuring, the F8 panel, sending positions and showing players. The class for one shown player, `Avatar`, sits at the end of the same file (1535-1689), and everything the player rig, ragdolls and gore need hangs from it.

26 lines elsewhere reach back through `Coop.Instance`, most of them only for the log. `Campaign`, `Harm` and `Talk` keep a static `Coop` of their own.

This is also what makes parallel work hard: nearly every change touches this file.

### S2. A new message touches about nine places
**High. Proven.**

1. The `Msg` list and `Wire.Protocol` (`Protocol.cs:11`, `30`).
2. A class with `ToBytes` and `From`.
3. The host's list of what guests may send (`Session.cs:501`).
4. A chain of `else if` that checks it before passing it on (`502-503`).
5. The guest's list of what may be passed on (`Session.cs:534`).
6. The guest's list of what a host may send (`539`).
7. `Coop.Handle` (`Plugin.cs:954-1109`).
8. For ship messages, `Sharing.Receive` on the host (`Sharing.cs:248`) and `Sharing.Work` on the guest (`306`).
9. `reference/versions.csv`, `docs/network-messages.md`, `FakePeer`, the tests.

Leaving out 3 to 6 compiles, and shows up as a disconnect in play.

Which direction a message goes, whether others get it too, whether it may get lost, and whether it belongs to a ship are four facts about each message, today spread over four switches.

### S3. A new host rule touches about thirteen places
**High for gore. Proven.**

Setting text (`Plugin.cs:55-61`), field (340-345), `RulesChanged` (587-594), `OnShip` (725-729), what the guest is told (1030-1046); `LevelInfo` field, write, read, and `Rules` field, `Of`, `To`, write, read (`Protocol.cs:242-331`); menu state and menu (`CoopMenu.cs:92-93`, `159-183`).

Gore alone brings at least three: the splitsaw's instant kill in Free Play, holes from the stinger, and probably one for bodies.

### S4. Where a feature's life begins and ends differs per feature
**High. Proven.**

Features are switched by flags set by hand in `Awake` (`CanShare`, `CanCareer`, `CanCatch`, `CanHear`, `CanBump`), started by four routines with four slightly different conditions (`StartSharing`, `Play`, `Listen`, `Campaign.Update`), and stopped in as many ways.

What lasts for one ship, one shift or one session is often static, and each class has its own way of forgetting:

| Static state | Forgotten by |
|---|---|
| `Sharing.sNow` and 15 more | `Stop()` |
| `Cutting` (18 fields, all static) | `Cutting.Forget()`, called by `Sharing` |
| `Campaign` (23) | `Fresh()`, when it notices another ship number |
| `Harm.Excused`, `Owed`, last to blame | a patch on `GameSession.Initialize` |
| `Harm` beams per player | `Gone()`, every frame that a player isn't shown |
| `Switches.sNow`, `Fires.sNow`, `Catching.sNow`, `Tethering.sNow`, `Listening.sNow` | each its own `Stop()` |
| `Talk`, `LevelMe`, `View`, `CutPreview`, `HudSpace` | partly, or never |

I found no state left over that breaks anything today, apart from what C2 and C5 list. The cost is that nobody can tell without reading everything, and the new features double the number of these.

Harmony patches have to be static, so one static way in is needed. One is enough.

### S5. `Sharing` is six things
**Medium. Proven.** `src/Sharing.cs` (1,600 lines)

Following cuts; joints and burning; explosions; groups of parts and how they move; who holds what; salvage. Movement (about 450 lines: `FindGroups`, `SendMoves`, `Steer`, `Held`, `Then`) is what the netcode work will replace, and it is woven through the rest.

### S6. Test code ships to players
**Medium. Proven.**

A quarter of the DLL is in-game tests. They start when `BepInEx\ShipCoop\autotest.txt` exists (`Plugin.cs:80`, `119`). The shipped classes carry switches and counters for them (`TestOld`, `TestStuck`, `TestHold`, `TestNoNudge`, `TestTap`, `TestThrow`, `TestTether`, `TestRecall`, `TestTyping`, `TestSay`, `TestPing`, `TestMark`, `TestOff`, `Melt`, `Freeze`, `BlowUp`, and "for tests" counters in most files). One of them doubles as the off-switch of a real feature (`Sharing.cs:1449`).

### S7. The same thing written more than once
**Medium. Proven.**

| What | Where |
|---|---|
| Finding the player the tool points at | `Catching.Aim` 114, `Tethering.Aim` 154, line for line but for the range |
| Pulling a player along a line | `Catching.Drag` 315, `Tethering.Drag` 302 |
| Nearest points of two line pieces | `Bumping.Between` 100, `Reach.Between` (`Hits.cs:30`) |
| Estimating another PC's clock | `PoseBuffer.Add` (`Protocol.cs:435`), `Sharing.Then` (32), with different clocks. **For netcode** |
| Finding the player's own tool | `OwnCutter.Find`, `OwnRopes.Find`, `Doing.Find`, `Sharing.Holding`, `Sharing.Tethered`, `Harm.FindMe` |
| `Vec` to `Vector3` and back; `NameOf` a part | `Sharing`, `Cutting`, `Harm`, `Beams`, `RopeLines`, `Pings`, `Fires` |

`Private<TOwner, T>` (`LevelMe.cs:14-24`) is the opposite: a good, checked way to reach the game's private fields, hidden in the file for turning level, and only a little over half of the private fields are reached through it (53 against 37).

### S8. Three systems draw on the screen
**Medium. Proven.** See U2.

---

## Robustness

### R1. A game update can leave a feature half patched
**Medium. Proven.** All `Patch` methods

`harmony.Patch` throws when the target is missing. The group ends there, the patches before it stay on, and the feature is marked off. Some patches act on their own even then: the first in `Campaign.Patch` protects the save, which is right, but the ones in `Sharing.Patch` would keep running code that expects a feature that is off (they do check `sNow`, so this is untidy rather than dangerous).

`Fires.Before` (`Fires.cs:299`) and `Campaign.Guard` (`Campaign.cs:80`) do it well: they look first, name what is missing, and go on. `View` and `OwnCutter` check too. The other nine of the thirteen groups don't.

**Today nothing is missing.** I compared all 153 lookups by name of the game's own classes (patches, methods, fields, properties) with the installed game: every one exists, and none is ambiguous. That comparison took a second and could be part of the build.

### R2. Everything must be the same build
**Fine as it is.** Players need the same protocol, version, *and* build id, and are told which differs. Strict, and right while the messages change often.

### R3. Saves
**Fine.** Copies are made at start, a host's ship is kept out of the guest's own save, and that patch is applied first, so if it fails career joining is off.

### R4. The logs
Neither player's last report (0.17.2) contains an error from the mod. Two things in them have no known cause:

- Every spoken line logs two Unity errors, `INVALID CHARACTER in Default_TalkingHeadsSettings`, on both PCs (117 and 182 times). They may be the game's own. Cause unknown.
- `NullReferenceException at Player.OnDestroy` and an `ArgumentOutOfRangeException`, without any of our code in the trace.

---

## Performance

Measured in the last recorded session (0.17.2, two players, ships of 55 to 1,211 parts) and earlier ones. The other figures in the logs were made with older versions.

| | Joining PC | Hosting PC |
|---|---|---|
| Frames per second, median | 131 | 196 |
| Everything the mod does per frame, average | 0.07 ms | 0.04 ms |
| Memory clean-ups per minute, median | 4 | 6 |

**The average is fine.** At 130 frames a second a frame has 7.6 ms, and the mod takes 1% of it. What follows is about ships in many pieces, single slow frames, and work that the figures leave out.

### P1. Every loose part is steered in every physics step
**Medium. Proven.** `src/Sharing.cs:1564-1570`, `1260`

On a joining PC the cost grows with the number of loose groups, also for those lying still. In a session (0.9.0, two players, 783 parts blown into about 360 groups) this took 0.6 to 1.3 ms per frame on average, with the game at 34 to 60 frames a second, and up to 18 ms in one frame. When frames get longer there are more physics steps in each, so it costs most when there is least to spare.

*Corrected on 2026-12-23: this said 2026-12-17, 0.13.1 and three players. That is the newer half of the report; the figures are from its older half, "The time before".*

A group that has arrived and isn't told to move could be skipped until news comes. *How* parts follow is **for netcode**; this can be done before and is lost if the design replaces `Steer`.

### P2. The measuring probably costs more than the mod
**Medium. Suspected.** `src/Timing.cs:17`, `28-34`, `90-117`

`Timing` puts a marker between 119 stages of every frame, in every ship, also when playing alone. Each looks up a long text in a sorted list. A copy of that code outside the game takes about 0.085 ms per frame, against 0.006 ms when each stage remembers its own number. The game's older .NET is likely slower. None of this is in the figures above, because it measures everything but itself.

### P3. Text is built again for every drawing event
**Low. Proven.** `src/Plugin.cs:1384-1435`

While connected, the line at the top left ("Co-op: 2 players: ... 57 ms") and the name labels are put together with LINQ and string joins several times per frame. This makes garbage and isn't in the figures either.

### P4. Small lists made over and over
**Low. Proven.**

- `Visible()` (`Plugin.cs:598`) makes a new list on each call. Grappling, tethering and bumping call it per player and per physics step.
- `PingOf` (1241) locks, sorts and copies the player list for one number, also for every movement message (line 568).
- `SendMoves` (`Sharing.cs:1152`) runs 10 times a second with nested searches (1196), `FindGroups` twice a second, `Switches` and `TakeLost` four times.
- Fires and electricity on a guest make a query and an array per update (`Fires.cs:173-230`).
- Pings look for old ones with LINQ every frame, also when there are none (`Pings.cs:45`).

None shows up in the figures. Worth doing while the code is open anyway, not on its own.

### P5. Single slow frames
**Low. Proven.** Long frames of the mod itself are at the start of a ship (up to 79 ms on the host, 104 ms the first time a player appears, 74 ms on the guest), when suits and tools are copied. The freezes of about a second in the logs are in `PostLateUpdate.UpdateResolution`: the window changed, not the mod.

### Look-ups by name
Nearly all of the 185 are made once and kept. The exceptions run rarely: showing an explosion (`Sharing.cs:777-799`), placing a tether on a player (`Tethering.cs:187-195`), a chat line (`Talk.cs:249`).

---

## How it looks and feels to a player

The aim is that multiplayer feels built in. These don't, yet.

| | What | Where | Severity |
|---|---|---|---|
| U1 | Breaking free: C8. The prompt says "Tap SPACE" to everyone | `Catching.cs:534` | Medium |
| U2 | Messages, name labels, the warning when caught, the pay summary, the test list and the pings are drawn with Unity's debug interface (IMGUI), in its default look. The F8 menu has the game's font, and chat uses the game's comms box | `Plugin.cs:1384`, `Checklist.cs`, `Pings.cs`, `Catching.cs`, `Campaign.cs` | Medium |
| U3 | A status line stands at the top left for the whole session | `Plugin.cs:1411` | Medium |
| U4 | Players see a test list: "Checklist: ... done, 14 of 32. F7 shows the list" | `Checklist.cs` | Medium |
| U5 | Menu and chat need a mouse and keyboard | `Ui.cs`, `Talk.cs` | Low |
| U6 | Keys are named in texts whatever the player set: "(Q and E)", "B" | `CoopMenu.cs:178` | Low |
| U7 | Ping key, volume of looking around and skipping the intro only change after a restart | `Plugin.cs:50-66` | Low |
| U8 | There are two F8 menus: the real one, and a plain copy in case the first fails, which has to be kept up to date by hand | `Plugin.cs:1468-1531` | Low |

`LevelMe` reads the game's own actions and is the example to follow.

---

## The player figure, for the rig, ragdolls and gore

- The game's suit has no bones (`Gear.cs:110`). The figure is made of fixed meshes, and arms are "bent" by moving points in a copy. A figure that moves has to be a new model; nothing in `Models.cs` can be extended into it.
- A figure's root is at the player's *eyes*. Grappling, bumping, the ropes' ends and hits (`Hits.cs`) all reckon from there with fixed distances (0.45 m down to the chest, 1.5 m to the feet).
- Beams, ropes, sounds, jets, tools and stickers each hang from `Avatar.Root` or ask for `Muzzle`. If those two and a handful of named points (head, chest, hands, tool) come from one place, the rig can replace the figure without touching the rest.
- What kills a player is decided in `Harm.cs` on the victim's own PC, and the message about it (`Killed`, `Hits.cs:75`) holds the killer's number and nothing else. Gore and the death message need the cause, the part of the body, the place and the direction, and also for the deaths the game causes by itself.

---

## Tests

| | Covered | Not covered |
|---|---|---|
| **Offline** (`build.ps1`, all pass) | Connecting, login, 4 players, losses, reconnecting; reading and writing every message; pay; saves; reports; hits; the smoothing | `Coop`: message handling, following the host, loading, leaving. `Sharing`, `Cutting`, `Campaign`, `Catching`. A rule's way from the setting to a guest. Features switching off. Whether patches have a target |
| **In the game** (`test/run-local.ps1`, with a stand-in for the other player; `run-lobby.ps1`) | Taking a ship apart and comparing, clashes, drift, switches, reactor, explosions, tethers, grapples, bumps, pushing, pings, sounds, stickers, view, fires, air, barge, pay, hazards, leaving and coming back, late joining, the host leaving during a load, dropouts, frame times | A *guest* leaving during a load (C1). Two guests with one name (C5). A long time outside the ship, then joining (C4). A feature failing on the host (C2). A missing patch target. A gamepad |

The in-game tests are strong and are the main safety net for the refactor. They need the owner's permission for each run, take over the PC, and are started one combination at a time. So the refactor should move logic into game-free code where it can, where the offline tests reach it in seconds.

---

## Leave alone

These work, are well thought out, or have hard-won details in them. Move them if needed; don't rewrite them.

- Login and its checks, `Wire`, and the reading of every message.
- `PartNames` and the numbered `ShipLog`: how both PCs agree on what is what.
- How cuts are queued and matched (`Cutting`), and shown ahead of the host's answer (`CutPreview`).
- `Ledger`, `Backups`, `Campaign.BeforeShipSave`.
- `Hits` (`Reach`, `Blame`) and `Struggle`: game-free and tested.
- `Air` and `Fires`: native memory is freed on every path.
- `Rough`, the imitation of a bad connection. The netcode work will want it.
- `Reports` and their removal of personal details.
- `Warmup` (the freeze at the first cut, with its crash marker), `Barge`, `Stickers`.
- `Listening`: how the same alert isn't played twice.
- `Wardrobe` and `Gear` loading a piece per frame.
- The Steam lobby's checks that only friends in the lobby can connect.

---

## How this was checked, and what went wrong on the way

- All of `src/` was read, and `test/` in outline. The game's side was checked with `tools/game-index.ps1` and by reading the game's compiled code. Reports and logs were read, not changed. The game was not started, so "proven" never means "seen in the game".
- `build.ps1`: all tests pass, the DLL builds, 57 s.
- Two listings and one dump of game code were too long and were cut off. They were read again in parts. This matters only as a habit: check that a dump is complete before concluding from it.
- The figure in P2 comes from a copy of the code run on Windows' own .NET, not in the game.
