# R5: one table for all messages

Step 5 of the [refactor plan](../refactor-plan.md). Designed 2026-12-23, built 2026-12-24 on top of R4 with the first author's content in it. What stood here as a draft is in the code now: [`Messages.cs`](../../../src/Core/Messages.cs), [`Session.cs`](../../../src/Core/Session.cs), [`Inbox.cs`](../../../src/Core/Inbox.cs), [`Receivers.cs`](../../../src/App/Receivers.cs) and [`MessageTests.cs`](../../../test/MessageTests.cs).

**The result:** one line for each message says who may send it, what it is about and how it may travel. `Session` checks, passes on, counts and refuses by that list. The ship check is in one place. `Coop.Handle` went from 160 lines to about 10. What travels stays the same to the byte: protocol 100.

## What the design had wrong

Between the design and the code, three messages of our own, limits on what a guest sends and the Hab came in.

| The design said | It is | Why |
|---|---|---|
| `Shift` is about one ship, and is dropped for a player in another one | `About.Session` | `Campaign.Receive` has to hear about another ship too: that news takes a guest from the end screen, or from the Hab's loading screen, along to the next shift. With the design's line nobody would have been brought along |
| Three kinds of way are enough | A fourth flag, `Answered` | `Session` counts what makes the host send to the others (`Peer.CountPassed`). That is what it passes on, and also five messages that the host's *game* answers for everyone |
| 37 messages, 12 files for `src\Core\` | 40, with `Cold`, `Ready` and `Crew`, and 17 files | |
| A sixth commit mends two faults in the case for `Level` | It isn't needed | Both were mended before |
| A body that is too short is only a line in the log | It counts as a bad one | `Wire.Parse` |

## Changes to the plan

| The plan says | Better | Why |
|---|---|---|
| `on.Receive(Msg.Flash, (from, flash) => ...)` | `on.Receive(Messages.Flash, (frame, flash) => ...)` | A number like `Msg.Flash` doesn't tell the compiler what `flash` is. A typed line does. And `frame` instead of `from`, as a position also needs the time at which it came in |
| `Of.Ship`, `Of.Session` | `About.Session`, `About.Ship`, `About.Changes` | Changes to the ship are a third kind: made in turn, and kept for a player who is still loading |
| The delivery column comes later | It comes now, with the three values the netcode design asks for | The loose way already has rules in `Session`. Without the column they stay a switch |
| The table drops, keeps or delivers | It drops and delivers. Keeping stays in `Coop` | Whether to keep depends on `CanShare` and on who follows whom. That is for R6 and R7 |
| The FakePeer follows | It doesn't change | It goes through `Session`, and so through the table. Its own switches are about what it plays |
| Protocol 31 | Protocol 100 | It has gone up since |
| | The folder `src\Core\` comes here, with all 17 files that know nothing of the game | The table is the first new one of them. Later the move would be in the way of three lanes |

## What the switches said

All 40 messages of the game, and only four patterns. This is the content of the table.

| Pattern | Messages |
|---|---|
| **To the host** (7) | `ShipResult`, `Cut`, `Held`, `Where`, `Report`, `Died`, `Ready` |
| **From the host** (17) | `Level`, `ShipParts`, `LeftBay`, `Cuts`, `Gone`, `Moves`, `Switched`, `Problem`, `Blast`, `Salvage`, `Shift`, `Safe`, `Rules`, `Hazards`, `Rooms`, `Cold`, `Crew` |
| **Both ways, not passed on** (4) | `Joints`, `Burn`, `Together`, `Use` |
| **To all** (12): from a guest, from the host, and the host passes a guest's on | `Pose`, `Flash`, `Ropes`, `Sound`, `Mark`, `Freed`, `Checks`, `Killed`, `Launch`, `Chat`, `Leash`, `Stickers` |

- Loosely may travel: `Pose` (only the newest counts), `Held` to the host, `Moves` from the host.
- The host reads the 12 before it passes them on. The other 11 that it takes from a guest are read later, by the game's side.
- The host counts what others hear of too: the 12 but for `Pose`, and `Cut`, `Joints`, `Burn`, `Together` and `Use`.
- The session's own (1 to 10, `Loose`) and the local ones (200 and up) aren't in the table. `Session` handles them itself.

## The commits

Each builds, passes `tools\check.ps1` and could be played.

1. **Who may send what,** written down as a test with real connections, so it says the same whatever decides it. It passed on the old code first.
2. **The folder `src\Core\`.** 17 renames without a changed byte. `test\NoGame.props` takes the folder instead of a list. The build number changes, as the compiler gets the files in another order.
3. **The table, and `Session` reads it.**
4. **`Inbox` and `Receivers`.** Every `case` of `Handle`, with its ship check and its `IsHost` check taken out: the session has refused what goes the wrong way before it gets there.
5. **The docs.**

What each receiver checks for itself stays until R6 opens its file: `Harm.Receive`, `Tethers.Receive`, `Listening.Receive`, `TeamCount.Receive`, `Sharing.Show`. They then check twice, which costs nothing and is easy to take back.

## Traps

### Names that hide each other

- In `Messages` there is a field `Moves` and a class `Moves`. `Moves.From` finds the field, and doesn't compile. So the lines say `ShipCoop.Moves.From`. `Coop` does the same today for `ShipCoop.Stickers`.
- `Coop` has a private class `Message` of its own, for the texts on the screen. Inside `Coop`, `Message` means that one. `Receivers.cs` never writes the name: `foreach (var change in ...)`.
- `PoseBuffer` has a private `Way`, and `Launch` a field `Way`. Both stay inside their class.

### Order

- **`sByType` has to be the first field.** Static fields get their values from top to bottom, and each line writes into it.
- **The first one who asks for the table may be a connection's thread.** .NET fills it once, under a lock. If a line threw there, every connection would end with a `TypeInitializationException`. `TableIsWhole` finds that offline.
- `Receivers()` runs before the first patch. An `Add` that throws there would stop the whole mod: `EveryoneIsHeard` finds two receivers offline.
- The order in which messages are handled doesn't change: one loop, one `Handle` for each.

### Where a message is read, and what a broken one does

This differs from message to message, and R5 kept it. **"Broken" is bad values, extra bytes or a body that is cut short:** an `InvalidDataException`.

| Read | Which | A broken one |
|---|---|---|
| On the connection's thread, before passing on, and again in `Handle` | the 12 "to all", from a guest | Its sender is dropped by the host's `Session` |
| Only in `Handle` | the same 12, when the host itself sends them | The guest's `Disconnect` |
| In `Handle` | most others | A guest is kicked, a host's ends in `Disconnect` |
| In `Handle`, but only sometimes | `Blast` (only when following), `Shift` (only with `CanCareer`), `Report` (after its own checks) | The same, when it is read. That is why these three take the raw frame |
| Later, in `Sharing.Work` | the changes, for a guest | `SharingFailed`: off until a restart, instead of a disconnect. R6 mends that |
| In `Handle` all the same | `Moves`, and `Moves` and `Burn` while the guest isn't in the ship (`Early.cs`) | `Disconnect` |

**One small difference:** `Blast` about another ship was read before the ship was looked at, and now it isn't. A broken one of those goes unnoticed.

**Don't read everything on the connection's thread now.** It is the better place in the end, but it changes the time and the reason of every refusal.

### The ship check: where the old ones differed

Each of the 12 with `About.Ship` was compared with what the old `Handle` and its receiver did. The rule is `visit == Visit && Visit != 0`.

| Message | Before | Can the difference show? |
|---|---|---|
| `Pose`, `Ropes`, `Flash` | The same rule | No |
| `Mark`, `Launch`, `Freed`, `ShipResult` | Without `Visit != 0` | No: `Marks` and `Catch` only exist in a ship, and nobody sends any of them about ship 0 |
| `Mark` for a test | `TestMark` comes before the check | Kept: it is in front of the inbox |
| `Leash`, `Killed`, `Sound`, `Died`, `Blast` | Checked by the receiver, without `Visit != 0` | No: the same reason. The receiver's check stays |

`Shift` isn't checked here, [on purpose](#what-the-design-had-wrong), and neither are the changes. `Sharing` counts those for another ship and prints them in its summary, and `Early` keeps them for a ship that isn't loaded yet.

### Known senders

Most cases ask `other != null`. `Sound`, `Problem`, `Rules`, `Shift`, `Died`, `Blast`, `Level`, `LeftBay`, `ShipParts` and the changes don't, and `Chat` lets the host through. Each stayed as it was. A general rule can come with R12, where `OtherPlayer` gets its own class.

### What nobody may do with the numbers

`FakePeer.cs` asks `f.Type >= Msg.Cut && f.Type <= Msg.Held`. The recordings of the runs hold the numbers too. So `Msg` keeps its order and its numbers, and a new message goes at the end.

## What has to stay the same, and how it is shown

| What | How |
|---|---|
| Who may send what to whom, loosely too, what is counted, with the same reasons | `Ways`, `LooseWays`, `BrokenWays` and `CountedWays`, on the code before and after |
| The bytes | No `ToBytes` or `From` is touched: `git diff` of `Changes.cs`, `Ledger.cs`, `Hits.cs`, `Reports.cs` is empty after commit 2, and `Protocol.cs` too |
| All other offline tests | The same groups and numbers, and `ways` more |
| Patches and names | `NameCheck.exe -list`: no difference |
| In the game | `tools\game-results.ps1 -Against <baseline>` for the runs below, without and with `-Patches` |

**Runs, about an hour.** A receiver only runs when the real game *gets* the message, so that is what the table lists. What it sends proves nothing here. `Pose`, `Flash` and `Ropes` come in every run.

| Run | The game gets |
|---|---|
| E 12, 14, 16 | the ship, changes, `Mark`, `Freed`, coming back |
| F 18 | `Stickers`, `Checks`, `Sound`, `Use`, `Report` |
| G 25 | `Held`, and `Burn` when two pull at one part |
| H 33, 34 | `Blast` (34) |
| K 47, 48 | `Hazards`, `Rooms` (48. 47 makes its recording) |
| L 50, 51 | `Chat` (50), `Shift`, `Salvage`, `Safe` (51, with what 50 recorded) |
| P 63, 64 | `Ready` and `Died` (63), `Crew` (64) |
| T 79 | `Cold` |
| V 88 | `LeftBay` |

**What these runs don't show:**

- `Launch`, `Leash` and `Killed` only come with `-Hazards` (J 46, K 49). G2 has both.
- **`Rules`, `Problem` and `ShipResult` come in no run at all:** the stand-in never sends them. So whoever reviews commit 4 compares these three with the old cases line by line. R6 makes new runs with the stand-in (its commit 16), and there it can send them too.

**Values to compare:** `COMPARE` of 16 (0.077 m for 95% in the baseline), `Shared changes:` in the log (steps, cuts made, 0 without a part), "for another ship" absent or as in the baseline, `frames with each tool` of 27 if it is run, and no line `Nobody receives`, `Error in a message` or `sent something unexpected`.

## Risk, and where to stop

| Commit | Risk | What shows a mistake |
|---|---|---|
| 1 test, 2 `Core`, 5 docs | None to low | The build and the check |
| 3 table and `Session` | Low | The test, which covers all of it |
| 4 `Handle` | Medium: 40 cases moved by hand. A lost condition only shows in the game | The review and the runs |

**Stop after any commit.** After 3, the session already works by the table and the game's side as before.

**A trap for the review:** commit 4 is best read next to the old `Handle`, case by case. The receivers stand in the order of the table, which isn't that of the old cases.

## What later steps can rely on

- **A new message** is a number in `Msg`, a line in `Messages`, a class, and `on.Receive`. A change to the ship has a `case` in `Sharing.Receive` (from guests), in `Sharing.Work` (from the host) or in both, instead of `on.Receive`, and a place in `Early.Whole` if only the last one counts.
- **In `MessageTests.cs`** it needs its name in one of the four lists (and in `Answered`, if the host's game tells the others what came of it), a sample in `Good`, and for one that travels loosely a word in `TableAgrees` and `LooseWays`. The tests name whatever is missing, but for `Early.Whole`.
- **R6:** a feature gets `Receive(Inbox on)` and takes its lines out of `Receivers.cs`. The three `try` with `NoCatching` and `NoSounds` go into the one place for errors.
- **R7** takes the first block of `Receivers.cs`.
- **R8** (host rules) changes `Rules` and `LevelInfo`, and nothing about how they travel.
- **R12:** `Who(frame)` is the only way from a message to a player.
- **Core:** whatever is in `src\Core\` is free of the game, and every build proves it.
- **The netcode** gets the three ways to travel. What it still has to add: `Newest` for more than one kind needs a place for each kind *and* each player in `Session.Peer`, where today there is one for each player (`TableIsWhole` stops whoever forgets). `Motion` is a line with `Way.ToAll`, `Travels.Loose`: then passing on has to send loosely too, which today only `Newest` does.
