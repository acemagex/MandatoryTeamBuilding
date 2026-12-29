# R6: one contract for all features

Step 6 of the [refactor plan](../refactor-plan.md). Designed 2026-12-23, built 2026-12-24 on top of [R5](R5-message-table.md) with the first author's content in it. What stood here as a draft is in the code now: [`Core/Features.cs`](../../../src/Core/Features.cs) (the rule, without game code), [`App/Feature.cs`](../../../src/App/Feature.cs), [`App/FeatureList.cs`](../../../src/App/FeatureList.cs), and a class at the end of each feature's own file. The tests are in [`FeatureTests.cs`](../../../test/FeatureTests.cs).

**The result:** fourteen features with the same shape. One list runs them, and one place decides what happens when one breaks: off for this ship, the player is told, and it tries again at the next ship. After a second error it stays off until the game restarts ([goals](../../../../docs/goals.md)). Nine small parts that only draw or play something follow the same rule with a `Fuse`.

**Built in two branches.** The first (`claude/r6-features`) changes nothing that travels, protocol 100. In it only the PC where something broke knows it, and guests of a host whose sharing or pay broke in the middle of a ship are as stuck as before R6, but only for that ship. The second (`claude/r6-telling`, protocol 101) has [the others told](#the-others-are-told), so that nobody waits for that PC, and [a test in the game](#the-test-in-the-game) that breaks each feature on purpose.

**Nothing of it has run in the game yet** ([the runs](#runs)).

## What the design had wrong

Between the design and the code, five features of the first author's came in, and a third part of the hazards. Some of it was wrong before that.

| The design said | It is | Why |
|---|---|---|
| Eleven features | Fourteen: also ready-up, the team's end screen and skipping dialog | Each had a flag of its own that turned it off until a restart |
| | `Choosing`, `Keeping` and `Barge` stay plain `Hook`s | They are only patches. There is nothing to begin or end |
| Pay looks after the kept pay | Kept pay has its own turn in the frame, before the look at the ship's save | It was looked after in `Campaign.Update`. After an error there, a second shift on the same ship was settled as if it were the first one again, and the guest lost what the first one had brought. **This fault was there before R6** |
| `Campaign.LetGo` empties everything | It leaves `sCosts` alone, and also clears what came in since: `sTeam`, `sTookOver`, `sTaking`, `sBlocked` | Costs that were split with the pay stay split |
| When sharing is off on this PC, `Alone` runs | Only the clock is given back (`FreeClock`) | `Alone` also says something about kept pay, which isn't true then |
| `Stop` gives back what `Fires` holds | And what `Cold` holds | Leaks didn't run dry, and fire and radiation didn't wear parts, until the next ship |
| `SharingFeature` sends the story from `Joined` | It sends it from `Tell(player)`, called from the same place as before | The order of what a new player hears must not change |
| Harm asks its rule in `Wanted` | In `Harm.On`, and it is always on | Who pays for a clone also counts for a throw |
| A new player's number is forgotten when they had another name | `Joined(player, another)` says so to every feature | Sharing and harm both need it, and only `Coop` knows the names |
| `Paper.Take(scale)` | `Paper.Take(scale, label)` | The drawings need the style too |
| Messages say "for this ship" | "until the next ship" | In the menu and in the Hab there is no ship |

## Changes to the plan

| The plan says | Better | Why |
|---|---|---|
| `Feature` has `Patch(PatchSet)` and lies in `Core` | `Feature` is a `partial` class: the policy's half in `Core\Features.cs`, `Patch` and the drawing in `App\Feature.cs` | `PatchSet` needs Harmony. The offline tests build `Core` without it |
| `Begin(Ship)` | `Begin(int visit)` | `Ship` comes in R7. Nothing here needs more than the number |
| `Wanted` says whether it runs | `Wanted` for settings and rules, and `Runs` for the time: `Always`, `InShip`, `Together`, `Told` | Seven places worked this out, each a little differently. `Told` is for sharing: the ship's loading begins and ends it |
| `Left(int player)` | `Left(int player, bool onPurpose)`, and `Joined(int player)` | Pay splits differently after a lost connection. Stickers are sent again for someone new |
| `Update()` | `Update()` and `Late()` | Cutter hits and the chat run after the other players were moved. That order stays |
| "The only place with a try around a feature" | True for a **feature**. A `try` around one part, one line or one key press stays | One odd line of dialog costs that line. It must not cost all dialog for the ship |
| "Bad data from the host isn't a broken feature" | The same, and also while a message is worked off later | A guest makes changes in turn, seconds after they came in. Bad data there turned sharing off until a restart |
| Looking around and level me are features like the others | They are, with `Always` | They run without a session and in every ship |
| `CanShare` and four others, eleven flags | Also nine small parts that only draw or play something: they get a `Fuse`, the rule without the rest | They have nothing to begin or end |
| An error turns a feature off | One odd **message** only costs that message, as before. Five in a row, over at least two seconds, count as broken | Otherwise one odd cut of one guest would turn sharing off for everybody. See [One odd message](#one-odd-message) |
| "Tell the others" is a text | A text, **and** the guests act on it | Without that they are stuck: see [When it breaks on the host](#when-it-breaks-on-the-host) |

## What runs when

The order in this table is the order of the list in `MakeFeatures`. It keeps the order of before in every column.

| Feature | Runs | Wanted | Update | Late | FixedUpdate | Draws |
|---|---|---|---|---|---|---|
| Alerts | Together | | yes | | | |
| Pings | InShip, also alone | | yes | | | over the picture |
| Bumping | Together | `Level.Bump` | yes | | first | |
| Grappling, tethering | Together | | yes | | second | first |
| Stickers | Always | | yes | | | |
| Look sound | Always | `Volume > 0` | yes | | | |
| Skipping dialog | Always | | yes | | | |
| Level me | Always | `HoldSeconds > 0` | by its own patch | | | second |
| Ready-up | Always | | yes | | | |
| Pay | Always | | yes | | | |
| Sharing | Told | | yes | | third | |
| The team's end screen | Always | | | first, closes when pay is off | | |
| Harm | Always | | | second | | |
| Chat | Always | | | third | | |

- **InShip:** `Visit != 0`, `ShipReady`, not loading, not in the Hab. **Together:** also connected, with someone else there. **Told:** the loading of a ship begins and ends it.
- **Ready-up before pay:** it starts the shift that pay counts. **Pay before sharing:** in the frame in which the host ends the shift, `Campaign.Follow` looks at `Sharing.CaughtUp` first.
- **Alone or not, a feature decides by itself:** `Pings` also marks things for a player alone, and `Campaign` counts from before anyone joined.

## When it breaks on the host

The bug hunt found the first two as C1 and P3. What is marked with * came with [telling the others](#the-others-are-told).

| Off on | Before R6 | Now |
|---|---|---|
| Host: sharing, from the start of a ship or for good | No list of parts, so nobody follows | The same: the list only goes out while `Share` is there, also to someone who joins later |
| Host: sharing, in the middle of a ship | Guests stay `Follows`. Their cuts only ask, nobody answers, and their shift can't end (`MayEnd`). For good | The same, but the next ship is shared again. * They hear it and do what they do when the host has gone: `Sharing.Decide()`. Everyone goes on in their own copy, and pay counts from the last news |
| Host: pay | No news of the shift comes. `MayEnd` still refuses to end a guest's | The same, but only for this ship. * They hear it: `HostCounts` is false, so they can end their shift, and are paid by the last news plus what was salvaged since |
| Guest: sharing | Off until a restart | `Share` is gone for this ship, and they play on alone in it. Their own clock ends the shift again. The next ship is shared again. * The others hear it |
| Guest: pay | `Campaign.Update` stops, but `Following` stays true: this guest can't end the shift | `Following` is false when pay is off, so they can |
| Anyone: grappling | Off until a restart, and only their own PC knows | Off for this ship, and the controls come back. * The others read it |

## The small parts

`static readonly Fuse sFuse = new Fuse(FeatureId.X)`, `if (sFuse.Blown) return`, and in the `catch`: `Coop.Instance.Blew(sFuse, e)`. It logs, and tells the player.

- **One fuse for all players,** also where there was a flag for each (`Beams`, `RopeView`). That makes one notice and not three. So when one player's beams break, those that show for the others are taken away too.
- **`ToolSounds` stays `if (sFuse.Blown) { Silence(); return; }`:** a plain `return` leaves sounds playing.
- **These keep their own flag:** `HudSpace.sFailed` (boxes then sit at their usual place, nobody notices), `Fires.mFailed` and `TeamCount.sFailed` (only "logged once"), `HabCrew.sNoMarks` (only the diamonds), `View.mOff`, `mHealth` and `Record` (measuring), `Warmup.mDone` (once for each start, on purpose), `Models.Failed` (plain figures instead of suits, R12), the menu and the test list (R10, R11).

## Small faults mended with it

| Fault | Mended |
|---|---|
| A tether of a player who left held for seven more seconds | `Tethers.Gone(player)`, from grappling's `Left` |
| Someone who joins on a number that was just free got the credit for parts, or the bill for a clone, of the player before them | `Joined` with `another`: sharing and harm forget that number. Whoever comes back after a break keeps what they did. In `Joined` and not in `Left`, as what a lost player did just before still counts for them (`Campaign.Gone`). **Two players with the same name still can't be told apart** (N7) |
| When a player's own ship couldn't be copied and the file itself moved, the log said so only afterwards | It says so first ([own ship](../own-ship.md)) |

## The others are told

The second branch, protocol 101: `TurnedOff`, number 100 in `Msg`. The words and who waits for whom are in [`Core/TurnedOff.cs`](../../../src/Core/TurnedOff.cs), the rest at the end of [`App/FeatureList.cs`](../../../src/App/FeatureList.cs). What travels is on [the page about the messages](../../network-messages.md#when-something-breaks-on-one-pc).

**What a player reads** is one sentence: what doesn't work now, and when it is tried again. "Because of an error on Ann's PC, the pay isn't split until the next ship, and everyone starts and ends their own shift." For good, it ends with "until Ann restarts the game". Each feature has its own sentence, for the host's PC and for a guest's, and a test asks for one when a new feature comes. What only that player notices themselves (skipping dialog, hearing the others' tools) isn't said to anybody else.

**Nobody is left waiting:**

| Off on the host's PC | A guest |
|---|---|
| Sharing, in the middle of a ship | Stops asking (`Obey`, `Sharing.Decide`): their own cuts count in their own copy, and so do their shift and its clock |
| Sharing, before they have loaded the ship or before they come | Never begins to follow: there is no list of parts. If it was already on the way, `StartSharing` ends with `Obey` |
| Pay | Still shares the ship. They start and end their own shift, at once if they are waiting in the Hab, and are paid by the host's last news and what was counted since |
| Ready-up | The panel goes, and nobody waits for a countdown |
| Anything else | Loses only that |

**The Hab without the host's shift:** when the host's countdown ends and this player isn't taken along, they read "The host has started their shift. Start yours when you're ready." Before, nothing said so.

What is different from the design:

| The design said | It is | Why |
|---|---|---|
| "On Ann's PC, off for this ship: ..." with the feature's name | A sentence for each feature | The name of a feature doesn't say what is different for somebody else |
| A feature number that nobody knows is bad data | It is only written to the log | One more feature on one PC is no reason to end a connection |
| Two collections in `Coop`, made for each question | `OthersOff` in `Core`, an array by number | `HostIsWithout` is asked in every frame, and the tests can check it |
| For someone who joins, only what is off for good while there is no ship | Everything | `Off` in the menu also has what waits for the next ship, and saying it does no harm |
| | A second error in something that is off already is written to the log, as a repeated error is | It left no line at all (found in the review) |
| | The panel in the Hab and the team screen are built anew when an error stopped them halfway | The half-made one was taken for a whole one, so the second try failed too (found in the review) |

### Without the host's pay, after the review

Three cases that the first version missed. In all of them the guests' shifts don't end with the host's any more.

| Case | What went wrong | Now |
|---|---|---|
| The host's shift ends, a guest works on | At home the game stops time on the host's PC. What the guest moved went back, and what they salvaged wasn't counted by anybody | The host's sharing rests for that ship (`RestAtHome`, `Features.Rest`), and everybody goes on in their own copy. It is no error, so it doesn't count as the first of two |
| The host takes the next ship | The guest was taken along in the middle of their own shift, and got nothing for it if it was a later one | They are told, and follow when they end their shift |
| The guest disconnects and joins again | They had a ledger of their own by then, which counted nothing while they followed, and was paid again in the next shift | It is dropped, and the host's last news from before the break is there again (`GiveBack`). The game's own count goes on, so nothing in between is lost |

**When the same ship is loaded again, the game counts from nothing,** as the host's history has no salvage in it: `Msg.Salvage` only goes to whoever is there. So in the first frame after a load `sCounted` drops to what the game counts then. Before that, a guest who came back without the host's pay would have worked for nothing until their game had counted as much as before. No run in the game shows this yet: in run 118 the guest changes nothing while alone, so their ship isn't loaded again.

**Kept pay after an error has an offline test now.** Which shift a player is in was kept in `Keeping.cs`, which needs the game. It is `ShiftNow` in [`Core/KeptPay.cs`](../../../src/Core/KeptPay.cs), and the test plays both orders: with the look at where the player is, and without it, as before R6. A second test has the same for sharing that breaks: the shift goes on being noted, and the next one is not mixed up with it. What only the source can show is read from there.

### A guest's own cuts, lost at a reconnect (a known gap)

Whoever has cut something on their own and then finds the host again gets the host's ship loaded once more ("The ship changed while you were on your own"). What they cut is gone.

| When | Belongs in | Repair |
|---|---|---|
| The host shares nothing, because its sharing broke | Done | They keep their ship: `HostsShip` asks `HostIsWithout` first, and `TurnedOff` comes before the ship |
| An ordinary break in the connection, while the host goes on sharing. As before | **N5** | N5 lets a guest ask for the changes since their last number, which is half of it. The other half: their `ShipLog` has their own cuts since `Decide()`. After catching up they ask the host for them (`Cut`, `Joints`), and the host makes those whose part it still has. Until then the text says what happens |

## The test in the game

Piece X of [the runs](../../game-tests.md#the-runs), `-Fails` in `test\run-local.ps1`. It breaks features on purpose with `Features.TestFail`, which throws in that feature's turn, so all that follows is what a real error does.

- **116, a host** ([`FailTest.cs`](../../../test/game/FailTest.cs)): each feature in turn, then a second ship. *Is everything back?* counts most. The stand-in answers in the chat with the numbers of all it was told about, so the test sees by itself what reached the other PC. Chat had failed too, so this also shows that it is back. At the end the pay breaks once more and the shift ends: the sharing has to rest.
- **117, a guest:** the stand-in's sharing breaks after 20 seconds, and it answers nothing that is about the ship. The guest then cuts, pulls, melts and throws alone. The stand-in also sends `Rules` and `Problem` there, which no other run has in the middle of a ship.
- **118, a guest in a career** (`KeepTest`, `-Kept hostpay`): the stand-in's pay breaks, and its salvage goes on. The guest disconnects and joins again, ends the shift, is paid once, and starts the next one from the Hab, which must not pay the first one again.

## Traps

### Off for this ship: which ship

- **Two places ask about the next ship while `Visit` is still that of the last one:** `OnShip` packs the career of a new ship, and `FollowHost` decides whether to load the host's. If they asked "is pay on?", then after one error the next career ship would never be shared. That is why there are `MayNext(id)` and `May(id, visit)`.
- **The same for early news.** `Change` keeps what the host says about a ship that isn't loaded yet. `May(Sharing, Level.Visit)` is about that ship.
- **An error in the menu, in the training or in a guest's own ship** has no number: `Visit` is 0 in all of them. `Fuse.Ships` tells them apart, so it is over at the next ship of any kind.
- **Coming back to the same ship** after a break in the connection has the same number, so what is off stays off.
- **`Level` can be null while a host shares nothing.** `Visit` is then 0, and `OnShip` hasn't set anything yet.

### One odd message

- Before R6, `Coop.Update` caught an error in one message, logged it and went on ("the next ones may be fine"). Only alerts and grappling went off at once. On the host that `catch` held the work itself: `Cut`, `Joints`, `Burn`, `Use` and `Held` are made in `Share.Receive`.
- So `Features.Deliver` drops the message, for every feature. **It counts as broken after five in a row over at least two seconds, without one between them that went well.** The two seconds are for a long frame: then many come at one moment, and all can fail for one reason that is over in the next.
- A guest's own `Update` works changes off later. An error there still ends sharing at once, as before: a change that wasn't made leaves the ship different.
- Bad data isn't counted. It drops the sender, or ends the guest's connection.

### Order

- `MakeFeatures` comes before the first `Hook`, as `Hook(FeatureId)` asks the list. `Receivers()` comes after `MakeFeatures`: its last line says who receives nothing.
- **The order of the patches isn't the order of the list.** Three methods of the game are patched by two of our classes: `HandleAxisRotation` (`LevelMe`, `View`), `OnRemoveHierarchyJoints` (`Sharing`, `Timing`), `HandleQueuedSplits` (`Cutting`, `Timing`). So the `Hook` lines in `Awake` stay where they are, each with its feature's number.
- **The save protection comes first and stays.** `Campaign.Patch` applies `TrySavePlayerProfileShip` on its own before the rest. `patches.Of(...)` shares the lists of places with the first `PatchSet`, so that still works. No `End` may ever take a patch away.
- **Pay before sharing, bumping before grappling.** See [the table](#what-runs-when).
- `LastMe` is set in `RunFeatures` before `Features.Update`. Pay reads it in the same frame.
- **Stickers came after the test list**, look sound before the messages. Both only read input and send or play something, so the place in the frame doesn't show.

### What stays on when it breaks

`End` has to give back whatever the feature holds. Found by reading each one:

| Feature | Holds | Without its `End` |
|---|---|---|
| Grappling | The game's controls (`Block`), the shock on the screen, the hook that can't be put away (`CanBeUnequipped`), the pull's sound, ropes and tethers | The player can't move any more, or ropes stay in the scene |
| Chat | The controls while typing | The same. `Begin` is called by the menu too, so it asks `Able` |
| Pay | The shift's clock (`sHeldClock`), and a player waiting in the Hab | Their clock never ends the shift, or they have nothing to press |
| Harm | A leak in the suit for 5 s | It never stops: `EndLeak` is called by `Update` |
| Look sound | A sound that plays until told to stop | It plays on. Before R6 also when `Volume` is set to 0 while it plays |
| Level me | Its hint (`mStopped` over a limit) | The box stays on the screen |
| Sharing | `Cutting.OnlyOurs`, `Cutting.Done`, `CutPreview` | The game's own cuts do nothing any more. That happened when the constructor threw: `Share` was never set then, so nobody called `Stop`. Now it calls `Stop` itself |
| | On a guest's PC: parts kept from burning down and from leaving (`Fires`), and leaks, fire and radiation that wait for the host (`Cold`) | They burn for ever and never drift away, and leaks never run dry. So it was |
| | On a guest's PC: the shift's clock (`sHeldClock`) | It never ends their shift. So it was. The clock is only held while following now |

### Things that must not be cleared

- `Campaign.Fresh()` empties the list of what was counted. Called in the middle of a ship, `Take` would tell everybody about all salvage once more. So `LetGo` doesn't call it.
- `Harm.Excused`, `Owed`, `ChargedDeaths` decide who pays for a clone at the end of the shift. They stay when harm goes off.
- `AfterSalvage` goes on when pay is off on the host: guests count nothing by themselves (`BeforeMark`).

### Paid too much rather than too little

With pay off on the host and sharing on, a guest is paid the last split plus everything counted since, and that is everyone's salvage. The host is paid the whole ship by their own game. That is on purpose: nobody loses anything by our error, and working out a fair split is what just broke. The same with **sharing** off: `Final` is null then (`Campaign.Final`), so that player is paid what their own game counted.

### Errors in odd places

- **`OnGUI` runs several times in a frame.** An error in a drawing ends the feature there, which is fine: `End` draws nothing. None of our drawings calls `GUIUtility.ExitGUI`, which works by an exception. One that did would be taken for broken.
- **A physics step can come between two `Update`s**, after a disconnect from the menu. Whoever uses `Session` in `FixedUpdate` asks `Connected` first.
- **`Broke` from a patch** can come when the feature is already off. `Fuse.Blow` then says no, and the player isn't told twice.
- **Test hooks:** `coop.Bump = null` from `PlayTest` stands for "begin again". `Update` makes a new one, as before.

### What the check of the names needs

`NameCheck` follows `Hook(feature.Patch, ...)` to nobody, as `Features[id]` is only known when it runs. It reads each `Patch` by itself instead: for `patches.Of(typeof(Sharing))` it knows the class. So a feature never calls `patches.Add` itself. **Check with `NameCheck.exe -list` after each commit: 0 lines of difference.** One that is missing means a patch that isn't looked at any more.

## What has to stay the same, and how it is shown

| What | How |
|---|---|
| Everything, while nothing breaks | [The runs](#runs) against the baseline |
| Patches, and their order | `NameCheck.exe -list`: 391 lines, and none differs from R5. The `Hook` lines in `Awake` kept their order |
| Messages | Group `ways`. One new one, `TurnedOff`, in the second branch. All others are the same to the byte |
| Memory in each frame | No new lambda that uses something from outside in `Update`, `Late`, `FixedUpdate`, `DrawHud`, `Draw`. In the runs: `game-results.ps1` compares the frame times. **"mod: moving parts" can't be compared with the baseline:** it now holds bumping too, and frames without sharing |

**What changes on purpose**, for the release notes:

| Before | After |
|---|---|
| Most errors: off until a restart, or for ever tried again in each frame | Off until the next ship, then once more, then off until a restart. The player is told |
| One error in an alert or a grappling message turned that off | Only that message is left out, as with all others |
| An error while sharing starts: only "Error in everything per frame", and the guests never got the list of parts | Sharing is off for that ship, and the list stays here: guests play on in their own copy, as before |
| The test list and the warming up ran before pay and sharing | After them. Nothing in them depends on it |
| "You missed a change to the ship": sharing off until a restart | The connection ends with a message. Joining again gives the whole story once more |
| Without its patch, harm was only called off in the log | It is off |
| An error in one part of the frame cost all that came after it | Only that part |
| After an error in pay or in sharing, a second shift on the same ship cost a guest the kept pay of the first | It is kept |
| After an error on a guest, leaks didn't run dry, and fire and radiation didn't wear parts | They do |
| The small faults [above](#small-faults-mended-with-it) | |

### Runs

| Shows | Runs | Minutes |
|---|---|---|
| Pings, bumping, alerts, stickers | 14, 18, 19 | 9 |
| Level me, tethers, leaving and coming back, explosions, chat and pay | 57, then 13, 16, 34, 51, 58 | 17 |
| Sharing, coming back, a lost connection, `-Cuts` with `Without` | 12, 14, 16, 43, 56, 24 | 12 |
| What a feature gives back when it breaks, and that nobody is stuck | 116, 117, 118 | 8 |
| Everything, `Killed` with 46 and 49 | all of G2's pieces but J 44 and 45 | 140 |

**Values:** as in R5, and in the log no line `Off until`, `Couldn't end cleanly` or `Error in`, but for 116 to 118. `COMPARE` of 16 as in the baseline. Pay in 6, 50, 51 to the credit.

**To undo one feature:** `git revert` of its commit. Each only touches its feature and its lines in `Plugin.cs`, `Receivers.cs` and `FeatureList.cs`.

## What later steps can rely on

- **R7** gets `Features.Begin(FeatureId.Sharing, visit)` and `End`: the ship's flow decides when, and no longer how. `CanShare` and `CanCareer` are gone. `Turn("following the host", ...)` still ends the load after an error: R7 takes that away.
- **R9** (settings): a setting that turns something off is `Wanted`. It counts at once, and nothing else has to be done.
- **R10** (the menu): `Features.Off` lists what is off, and `FeatureNames.Of` says it in words.
- **R12** (`OtherPlayer`): `Joined` and `Left` are the two places where somebody comes and goes.
- **R13, R14** (tools, lines): their views have fuses. When they become features, the fuse goes.
- **R15** (sharing in parts): `SharingFeature` stays as it is, whatever is inside.
- **The netcode, N5:** "missed a change" is one `InvalidDataException`, at one place. The end of the connection there becomes a question for the missing ones.
- **Everybody:** no `Update` of its own in `Coop`, no `sBroken`, no `CanX`.
