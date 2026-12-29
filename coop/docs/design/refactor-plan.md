# Refactor plan

Where the code should go, and the steps that take it there. The findings behind it (C1, S2, P1 and so on) are in [refactor-audit.md](refactor-audit.md).

Written 2026-12-22 against `1369bf4` (0.18.0). It assumes the foundation branch is merged first: its `build.ps1` takes every `.cs` file in `src\` and its folders, so new files and folders need no list, and its `tools\check.ps1` is the check at the end of every step.

## The idea

- **Move, don't rewrite.** The behaviour is good and full of details that were found the hard way. Most steps move code and give it an owner. Code that only moves goes in its own commit, apart from code that changes.
- **Every step leaves a mod that builds, passes the tests and can be played.** Any step can be the last one for a while.
- **Logic goes where the offline tests reach it.** They take seconds. The in-game tests need the owner's PC and permission.
- **First what everything else trips over.** Nearly every change today lands in `Plugin.cs`. Until messages and features have moved out of it (steps 5 and 6), only one session at a time can work there. After that, three can.
- **Nothing that the netcode design will replace gets polished.** It gets put in one place, so that it can be replaced.

---

## Target

### Folders

```
src/
  Core/         No game, no Unity. Also built into Tests.exe and FakePeer.exe
                Wire, Messages, Session, Rough, Clock, ShipLog and changes, HostRules, Features (the on/off policy),
                Following (what a guest should do next), Ledger, Hits, Reports, Backups
  Game/         The only place that names the game's private parts
                Private<>, PatchSet, Tools (the player's own cutter, grapple, hands), Controls, Loading
  App/          Plugin (start-up only), Coop (small: owns the parts below and runs them), Connection, ShipFlow
  Ship/         Cuts, Joints, Explosions, Salvage, Groups, Movement, Switches, Air, Fires, Barge
  Players/      OtherPlayer, PlayerView, Wardrobe, Gear, Beams, RopeLines, ToolSounds, Stickers,
                Catching, Tethering, Bumping, Damage        <- the rig, ragdolls and gore go here
  Career/       Campaign
  Ui/           Sheet, Menu, Hud (messages, labels, warnings), Talk, Pings
  Diagnostics/  Timing, Watcher, Health, View, reports, the test list
test/
  offline tests, FakePeer
  game/         the in-game tests, as a DLL of their own
```

`Core` replaces the list in `test\NoGame.props`: whatever is in that folder is game-free, and the compiler proves it.

### Who owns what

Every piece of state belongs to one of these, and dies with it. Nothing else holds state.

| Lasts for | Owner | Begins | Ends |
|---|---|---|---|
| The game running | `Plugin`: settings, patches, features | start | exit |
| A session | `Connection` | host or join | leaving, losing the host for good |
| A ship | `Ship` (visit, level, rules, change log, parts) | the ship is chosen | another ship, the menu |
| A shift | `Campaign`'s ledger | the shift starts | the pay screen |
| A player | `OtherPlayer` (name, number, positions, figure, stickers) | joins | leaves |

Harmony patches are static and need one static way in. That is `Ship.Now`, which is null when no ship is shared. It replaces the separate `sNow` of six classes.

### Messages: one table

One line per message, in `Core`. `Session` uses it to check, pass on and refuse; the stand-in player and the tests use the same one.

```csharp
[Flags] public enum Way { ToHost = 1, FromHost = 2, PassedOn = 4 }   // PassedOn: the host sends a guest's to the others

static readonly Message[] sAll =
{
    //       which      which way                       about    checked by
    Message(Msg.Cut,   Way.ToHost,                      Of.Ship, b => CutRequest.From(b)),
    Message(Msg.Joints,Way.ToHost | Way.FromHost,       Of.Ship, b => JointsBroken.From(b)),
    Message(Msg.Flash, Way.FromHost | Way.PassedOn,     Of.Ship, b => CutFlash.From(b)),
    Message(Msg.Chat,  Way.FromHost | Way.PassedOn,     Of.Session, b => Chat.From(b)),
};
```

- An `Of.Ship` message names the ship it is about (its visit). The table's code compares that and drops, keeps or delivers the message, in one place. Today each case does that by hand, and each a little differently.
- A feature says what it handles: `on.Receive(Msg.Flash, (from, flash) => ...)`.
- A message in `Msg` without a line in the table, or a line without anyone handling it, fails an offline test.
- How a message travels (surely, or possibly lost, or only the newest) will be one more column. **The netcode design fills that in.** The table is worth having whatever it decides.

After this, a new message is: one line in the table, its class, its handler.

### Features: one contract

```csharp
public abstract class Feature
{
    public abstract string Name { get; }             // as a player would say it: "Cuts and moved parts"
    public virtual void Patch(PatchSet patches) { }  // once. A needed target is missing: this feature is off, the rest isn't
    public virtual bool Wanted { get { return true; } }   // the player's setting and the host's rule
    public virtual void Begin(Ship ship) { }         // in the ship, with others
    public virtual void End() { }                    // always comes after Begin, also after an error
    public virtual void Left(int player) { }
    public virtual void Update() { }
    public virtual void FixedUpdate() { }
}
```

`Features` runs them, and is the only place with a try around a feature:

1. An error is logged once, with the feature's name.
2. `End()` is called. The feature is off **for this ship**.
3. The player is told, in words. For something shared, so are the others.
4. At the next ship it starts again. If it fails there too, it stays off until a restart.
5. Bad data from the host isn't a broken feature. It ends the connection with a clear message, until the netcode design brings something better.

The policy itself has no game code in it, so the offline tests can check it. It replaces `CanShare`, `CanCareer`, `CanCatch`, `CanHear`, `CanBump` and eleven flags like `sBroken`.

### Patches: found first, then applied

`PatchSet` collects a feature's targets, looks all of them up, and only then patches. Each is needed or optional.

- A needed one is missing: nothing of this feature is patched, and the log names every missing target.
- An optional one is missing: a warning, as `Campaign.Guard` does today.
- At start one line in the log says how many of how many were found.

The same list can be read without starting the game: a small tool compares it with the game's DLLs (as `tools/game-index.ps1` reads them) as part of `tools\check.ps1`. A game update then shows up as a failed check with names, not as a player's report.

### Host rules: one table

```csharp
Rule.Switch("Cutters hurt players", "Allowed", true, "Cutters hurt players", "Host only: ..."),
Rule.Number("Grappling players", "StunSeconds", 3, 0, 10, "Shock after breaking free", "Host only: ..."),
```

The settings file, the menu, what is sent, and "The host changed the rules: ..." all come from this. The names in the settings file stay, so nobody loses theirs. A new rule is one line and the code that asks for it.

### The player figure

One class, `PlayerView`, is how the rest of the mod sees another player:

- In: where they are, what they do (tool, jets, beam, rope), what they wear.
- Out: named points (eyes, chest, head, feet, both hands, front of the tool), and whether they are shown.

Grapples, tethers, bumps, ropes, beams, sounds and hits ask for those points instead of reckoning "0.45 m below the eyes". Then the rigged model can replace today's fixed one behind it, a ragdoll can take over the same points, and a body can be grappled like a player. *How the figure works inside is for the rig session.*

### Damage

`Damage` is one event: who, by whom or by what, cause, part of the body, place, direction, strength. The game's own deaths go through it too. Losing health, the death message, blood and dismemberment each listen to it. Gore settings are then a matter of who listens, on each player's own PC.

---

## Steps

Every step ends with `tools\check.ps1` green, which builds and runs all offline tests; "Check" names what comes on top of that. **Size** is in changed lines: S under 150, M up to 600, L more, mostly moved. **In-game check** names the letters for `test/run-local.ps1 -Share`; see "Runs in the game" below for when.

### Before the frame

**0. A baseline in the game.** The full set of in-game tests on untouched 0.18.0, results kept. Without it, a test that fails after a step says nothing.
Files: none. Needs the owner.

**1. Fixes around `Coop`.** C1: a dropped load still puts the loading screen right (undo in one place, called from `Disconnect` and from the catch). C4: don't keep movement that may get lost, for a guest who isn't in the ship; whatever comes to rest is told again for certain. C5: pay by player number. C9: the first patch in a try. C10: the last four calls in one too.
Files: `Plugin.cs`, `Campaign.cs`, `Ledger.cs` (who is working moves there, where it can be tested). Risk: low. Size: S. Check: new offline test for C5; in game `-Career`, and a guest leaving during a load (new). *Alone.*

**2. Fixes elsewhere.** C3: one query per world, and the counters for tests out of `Stinger`. C8: breaking free with the player's own "thrust up", read from its bindings, and the prompt names that key or button. P2: stages by number.
Files: `Harm.cs`, `Catching.cs`, `Timing.cs`. Risk: low; C8 needs a try with a gamepad. Size: S. Check: `l`, `P`, `-Hazards`. *Can run beside step 1.*

**3. Names checked, patches that clean up.** `PatchSet`; `Private<>` in a file of its own and used for the remaining 37 fields; the check during the build. Then every `Patch` method, one commit each.
Files: new `Game/PatchSet.cs`, `Game/Private.cs`, a tool; a few lines in 15 files, and `Plugin.Awake`. Risk: low, wide. Size: M. Check: the check itself, first against a list with a wrong name in it; in game: any run, the log must show the same patches as before. *Alone: it touches every feature. Agree with the foundation session where the tool goes.*

**4. Test code in a DLL of its own.** The 21 test files move to `test/game/` and become `ShipCoop.Tests.dll`, a second plugin that depends on the first and sees its internals. Players get the first only. It has to be a second DLL and not a switch at build time: the login compares build ids, so what is tested should be, to the byte, what players get.
Files: `build.ps1`, `tools\deploy.ps1` (it puts one DLL in the game), `run-*.ps1`, the test files, `Plugin.cs:80-84` and `119-134`. Risk: medium. Shipped code names only two of the test classes, `AutoTest` and `CareerTest`, both in `Plugin.Awake`. `CareerTest.Protect` guards the real saves and must still run before anything can save: check that first, by itself. Size: M, moves. Check: one run of each kind (`-Share a`, `-Career`, `-Role looks`), and that the player's DLL no longer reacts to `autotest.txt`. *Alone, after foundation is merged.*
**Done on 2026-12-24,** in two things differently ([why](refactor-steps/R4-test-dll.md#two-changes-to-the-plan)): it isn't a second plugin, but a DLL that the mod loads itself when there is a plan for a test, and `deploy.ps1` stayed as it was. By then there were 32 test files.

### The frame

**5. The message table.** What travels stays the same, to the byte: protocol 31. The four switches in `Session` and the ship check in `Handle` read the table. The FakePeer and `docs/network-messages.md` follow.
Files: new `Core/Messages.cs`, `Protocol.cs`, `Session.cs`, `Plugin.cs` (`Handle`), `FakePeer.cs`, tests. Risk: medium. Size: M. Check: offline: before the change, a test that writes down for all messages who may send them to whom; the same test after it. In game: `a`, `k`, `i`, `l`. *Alone.*
**Built on 2026-12-24,** and in a few things differently ([why](refactor-steps/R5-message-table.md#changes-to-the-plan)): the FakePeer didn't have to follow, as it goes through `Session`, and `src\Core\` came with it. The lines above under [Messages](#messages-one-table) are the idea; the real ones are in `src/Core/Messages.cs`.

**6. The feature contract.** `Core/Features.cs` with its policy and offline tests. Then the features one by one, easy ones first: alerts and dialog, pings, bumping, stickers, looking around, level me; then grappling and tethering, chat, harm, pay; last, all of `Sharing` as a single feature.
Files: new `Core/Features.cs`, `Plugin.cs`, and each feature's own file. Risk: medium. Size: M, in about 12 commits. Check: offline: fails once, fails twice, `End` after an error, others are told. In game after each group: the letters of those features, then everything. *Alone in `Plugin.cs`.* "Tell the others" is a new message, so the protocol number goes up.
**Built on 2026-12-24,** but for telling the others, which comes on a branch of its own. Fourteen features and nine small parts ([what is different, and why](refactor-steps/R6-features.md#what-the-design-had-wrong)). The lines above under "Features" are the idea; the real ones are in `src/Core/Features.cs`.

**7. Following and loading a ship.** `ShipFlow` takes `OnShip`, `WatchShip`, `FollowHost`, `LoadShared`, `LoadCareer`, `CompareShips`, `Disconnect`'s share of it, and `Ship` with `Ship.Now`. What a guest should do next (wait, load, go to the menu, load again, give up) becomes a function without game code, from facts to an action, with tests for every line of `FollowHost`. A load that ends early for any reason cleans up after itself; step 1's repair goes away.
Files: new `App/ShipFlow.cs`, `App/Ship.cs`, `Core/Following.cs`, `Plugin.cs`. Risk: **high**: this is joining. Size: L. Check: offline first, against today's behaviour. In game: `-Rejoin`, `-Late`, `-HostLeaves`, `-TwoShips`, `-Career`, `r`, `C`. *Alone.*
**Built on 2026-12-24,** in two branches ([what is different, and why](refactor-steps/R7-following.md#what-the-design-had-wrong)). `Ship.Now` comes with step 16, and step 1's repair stays, as `src/App/Cover.cs`: the game goes on loading when our part of it has ended.

### After the frame: three lanes

From here three sessions can work side by side, one per lane. Inside a lane the steps follow each other.

| Lane A: the app (`App/`, `Ui/`, `Diagnostics/`) | Lane B: players (`Players/`) | Lane C: the ship (`Ship/`, `Career/`) |
|---|---|---|
| 8 Host rules | 12 Player figure | 15 `Sharing` in parts |
| 9 Connecting | 13 Aiming and pulling | 16 State per ship |
| 10 Drawing | 14 Damage | 18 Work that isn't needed |
| 11 Measuring | | |
| 17 The game's look | | |

**8. Host rules as a table.** Before gore, as gore brings rules. A wire change: protocol goes up.
Files: new `Core/HostRules.cs`, `Protocol.cs` (`Rules`, `LevelInfo`), `Plugin.cs` (settings), `CoopMenu.cs`. Risk: low. Size: M. Check: offline: every rule goes setting, wire, guest, message to the player; an old settings file still counts. In game: `-UiShots`.

**9. Connecting.** Hosting, joining, Steam, invites, reconnecting, the notices about it.
Files: new `App/Connection.cs`, `Plugin.cs`, `Steam.cs` as it is. Risk: medium. Size: M, moves. Check: offline login tests; in game `-Role steam`, `G`; one lobby run with a friend.

**10. Drawing.** Messages, labels and the status line to `Ui/Hud.cs`; the menu a class of its own; the plain copy of the F8 menu goes (U8). Text is built when something changes, not per event (P3).
Files: `Plugin.cs`, `CoopMenu.cs`, `Ui.cs`. Risk: low. Size: M. Check: `-UiShots`, screenshots before and after.

**11. Measuring and reports.** `Timing`, `Watcher`, `Health`, `View` and the test list behind one setting. F9 and its report always work.
Files: `Plugin.cs`, those files. Risk: low. Size: S. Check: `p`, `J`; with the setting off, no marker in the frame. **Owner's decision 1.**

**12. The player figure.** `Avatar` out of `Plugin.cs` into `Players/PlayerView.cs`, with the named points; what is known of another player into `OtherPlayer`; `ShowOthers` gets short. Beams, ropes, sounds, hits ask for points. *Talk to the rig session before starting: it is the first user.*
Files: new `Players/*`, `Plugin.cs` (`ShowOthers`, `Other`, `Avatar`), `Models.cs`, `Gear.cs`, `Beams.cs`, `RopeLines.cs`, `ToolSounds.cs`. Risk: medium. Size: L, moves. Check: `-Role looks` pictures before and after, `s`, `g`, `b`, `m`, `T`.

**13. One way to aim at and pull a player.** `Aim`, the pull along a line and the distances once, for grapple, tether, bumps and hits; what can be aimed at is a list, so that bodies can join it. `Visible()` once per frame.
Files: `Catching.cs`, `Tethering.cs`, `Bumping.cs`, `Hits.cs`. Risk: medium: feel. Size: M. Check: offline tests for the geometry; `l`, `t`, `P`, `B`, `v`.

**14. Damage as one event.** `Harm` split into finding out who was hit, and what follows. The `Killed` message gets cause, part of the body, place and direction. The game's own deaths go through it. No blood yet.
Files: `Harm.cs`, `Hits.cs`, `Campaign.cs` (who pays). Risk: medium: pay depends on it. Size: M. Check: `HitTests`, `LedgerTests`; `-Career -Hazards`. *Who decides a hit is for the netcode design; the event is the same either way.*

**15. `Sharing` in parts.** Only moving: cuts and joints, explosions, salvage, groups, and **movement alone in one file** with a narrow way in ("here is news of a group", "what should be told", "a physics step"). No behaviour changes, so that the netcode work gets one file to replace.
Files: `Sharing.cs` into `Ship/*`. Risk: medium. Size: L, moves. Check: all share letters: `a c k K d e R v z t y h`. *Before the netcode work starts on parts.*

> **Built on 2026-12-25** ([what is where](refactor-steps/R15-sharing.md)). One `partial` class in ten files, and movement a class of its own.

**16. State per ship.** `Cutting`, `Campaign`, `CutPreview` and the last static `sNow`s become objects that `Ship` owns.
Files: those. Risk: medium. Size: M. Check: `-Career`, `-Resume`, `-TwoShips`, `a`, `Z X Y`, `W`.

**17. The game's look.** With the frame in place: name labels, messages, warnings, the pay summary, pings and the status line in the game's own style and place; keys shown as the game shows them; menu and chat with a gamepad. Best done after looking at how the game does each. **Owner's decisions 4 and 5.**
Files: `Ui/*`, `Pings.cs`, `Catching.cs` (drawing), `Campaign.cs` (drawing), `LevelMe.cs`. Risk: low. Size: L. Check: screenshots, and the owner's eye.

**18. Work that isn't needed.** P1: parts that have arrived and hear nothing new are skipped. P4 where the code is open anyway.
Files: `Ship/Movement.cs`, `Fires.cs`, `Switches.cs`, `Pings.cs`. Risk: low to medium. Size: S. Check: `d` (drift), `h`; frame times of a shattered ship before and after (`y`, then `-Measure`). **Skip P1 if the netcode design replaces steering.**

### Waits for the netcode design

These are listed so that nobody starts on them. What to do is that session's choice.

| | What | Finding |
|---|---|---|
| N1 | One clock for everything that is stamped | C6, S7 |
| N2 | Positions: how often, how sent, how smoothed | C7, `SendPose`, `PoseBuffer` |
| N3 | How parts move on a guest, who may move them, what is told how often | C6, P1, `SendMoves`, `Held`, `Steer` |
| N4 | The write loop, reading Steam without sleeping, leaving without waiting | `Session.cs:544`, `156`, `Steam.cs:78` |
| N5 | A guest that missed something: ask again, or load again | C2 |
| N6 | Who decides a hit, a push, a grapple. What the host believes | "What the host believes" |
| N7 | Who a player is, beyond a name and a number | C5 |

It can count on: the table (5), one file for movement (15), `Ship` and `OtherPlayer` as the places for state (7, 12), and tests that already run in seconds. If it needs one of those earlier, that step moves up. 15 is the likeliest.

---

## Order

```
foundation merged
  0 baseline
  1 (with 2 beside it)
  3 -> 4 -> 5 -> 6 -> 7
  then, side by side:   A:  8 ->  9 -> 10 -> 11 -> 17
                        B: 12 -> 13 -> 14
                        C: 15 -> 16 -> 18
```

- **Before gore:** 8, 12, 14.
- **Before the rigged player:** 12.
- **Before new part physics:** 15.
- **Before new networking:** 5. Better also 7.
- 9, 10, 11, 16, 17 and 18 can wait or run beside those.
- **A newer compiler,** if the owner says yes to it (see the foundation session's assessment): after 3 and before 5. This plan doesn't need it, but it can't be undone once new syntax is in, and its checks help most while code moves. The baseline (0) comes before it, so that it can be compared.

If time is short: 1, 2, 3, 5, 6, then 12 and 15.

## Quick wins

Steps 1 and 2, all of it. In the order of what a player notices: leaving during a load (C1), breaking free with a gamepad (C8), equal names and pay (C5), the first patch in a try (C9), piling up messages (C4), the query (C3), the cost of measuring (P2).

## Runs in the game

Each run takes over the owner's PC, so they are bundled:

| Run | After | What |
|---|---|---|
| G0 | step 0 | everything, as the baseline |
| G1 | step 3 | a short one: `a`, `l`, `-Career`, and the new "guest leaves during a load" |
| G2 | step 7 | **Dropped on 2026-12-25.** The short round takes its place ([how much is tested](../build-order.md#how-much-is-tested)) |
| G3 | the lanes | what each step names, bundled per lane |
| Lobby | after 7 and after 9 | a real session with a second person |

New in-game tests, best written in step 1: a guest who leaves during a load; two guests with one name; ten minutes in the menu, then joining. In step 6: a feature made to fail on the host.

## Working side by side

- One session in `Plugin.cs` at a time. Steps 1 to 7 are one after the other for that reason; only 2 can run beside 1.
- In the lanes, `Plugin.cs` still has parts of each lane until 9, 10 and 12 are done. Lane B takes `ShowOthers`, `Other` and `Avatar` out *first*, before lane A starts on 9.
- Files that two lanes want: `Campaign.cs` (14 and 16, so 14 first), and the drawing in `Catching.cs` and `Campaign.cs` (17, so after 13, 14 and 16).
- Protocol numbers come from the planning session. Steps 6, 8 and 14 change what travels, and two branches that both take "32" merge without a conflict and then don't understand each other.
- Moves and changes in separate commits. A branch that moves files merges the same day it is ready.

## Decisions for the owner

| | Question | Suggestion |
|---|---|---|
| 1 | Should players see the test list (F7), and should the mod keep measuring in their games? | Both off, behind one "Diagnostics" setting. F9 reports stay, with less in them |
| 2 | When something breaks: off until a restart, as now, or try again at the next ship? | Try again, tell everyone in plain words, give up after the second time |
| 3 | A baseline run (G0) on the untouched version, and the runs above. May they take over the PC, and when? | Yes, one long run at a time that suits the owner |
| 4 | The status line at the top left: always, or only when there is something to say? | Only when the menu is open or something is wrong |
| 5 | Breaking free: the player's own "thrust up" key? | Yes. It is Space by default, so nothing changes for most |

## Leave alone

The list at the end of the audit. In short: login, the reading of messages, names of parts and the change log, the cutting queue and preview, the ledger, saves, hits, air and fires, reports, warm-up, sound without doubles. They move folder; their insides stay.
