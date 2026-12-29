# R7: following the host, and loading a ship

Step 7 of the [refactor plan](../refactor-plan.md). Written 2026-12-23 against `cbe5249`, so the line numbers are from there; built 2026-12-24 on top of [R6](R6-features.md) with the first author's content in it.

**Built in two branches.** The first (`claude/r7-flow`) has commits 1 to 4: everything is where it belongs, and a player notices nothing. The second (`claude/r7-mends`) has 5 to 7: how a load ends, the faults, and two runs that show them. **Nothing of it has run in the game yet** ([the runs](#what-has-to-stay-the-same-and-how-it-is-shown)).

**The result:** everything about which ship this PC is in, and how it gets into the host's, is in one class, `ShipFlow`. What a guest does next is one function without game code, with tests for every line. A load that fails says so. A guest who left the ship reads how to come back.

**Alone** in `Plugin.cs` and `Receivers.cs`. After it comes G2, and then the three lanes.

## What the design had wrong

Most of it is what changed between the design and the code: R6, and the first author's content.

| The design said | It is | Why |
|---|---|---|
| A ship is ready when its parts are there: `Ready => Parts != null` | `Ready` is a field of its own, as before | If reading the parts ever failed, the other players would go too: positions are only sent and shown in a ready ship |
| `HostGone` and `Disconnected` make `Share` decide for itself | `Disconnected` does, through `Features`. `HostGone` only forgets the news that was kept | Since R6 `SharingFeature.Left` does it. An error in it has to turn sharing off, and nothing else |
| `Welcome` sends the list of parts as soon as there is one, then the story | The list only while this PC shares, and the story through the feature | Whoever gets the list follows this PC. Guests of a host without sharing would wait for ever (R6, found by its review) |
| `OnShip` as in the draft | It also ends hosting for the training, and lets go of a session that failed while another ship loaded | Both came with the first author's content |
| Nobody asks for `mOwnShip` and `mReload` | `Campaign` does: `Coop.OwnShip`, `Coop.Fetching` | Taking over a host's ship, and starting a shift while the host's ship is on its way |
| `mHosts` stays when the host's ship is told again | It is emptied first | Also from R6's review: with the list from before, a guest would follow a host who shares nothing |
| Seven faults | Six. "The host's rules can be others than their menu shows" is mended already | The first author's `Begin` does it, for the same reason |
| Runs 63 and 64 | 119 and 120 | Those numbers were given out meanwhile |
| "You left the ship." | "You're not in the host's ship any more." | It is also what somebody reads whose load had failed, and who then took a ship of their own |
| Whether somebody has left is worked out twice, in `OnShip` and `LeaveBay` | Once, in `Following.Left`, without game code | So it has tests |
| Reading the parts is tried again after a second | It isn't | With `Ready` on its own nothing hangs on it |
| Two runs in piece B, on the ship of run 1 | In F, on the ship of run 12 | F is about leaving, and every short round makes that ship first |
| `Early` is public, `SetRules()` | `TakeEarly()`, `KeptEarly` and `MyRules()`, as they were | No need for more |

## Changes to the plan

| The plan says | Better | Why |
|---|---|---|
| "A load that ends early for any reason cleans up after itself; step 1's repair goes away" | The repair stays, as a small class `Cover` | The game goes on loading when our part has ended: nothing can stop it. So whoever gives the player's setting back has to outlive our load. That is what step 1 built, and run 4 tests it |
| `Ship.Now` comes now and replaces six `sNow` | `Ship` comes now, `Ship.Now` in step 16 | After R6 each of the six is begun and ended with its feature, so none can outlive a ship. Changing them now means opening six files with patches, for no gain. R15 and R16 open the same files anyway |
| `Ship` owns the change log and the parts too | Not yet: `Share` stays with its feature | `Sharing` is one object with a beginning and an end since R6. R16 hangs it on `Ship` |
| Size L | M | R6 has already taken `StartSharing` apart |
| Runs `-TwoShips` | `-Ships` with 13 ships (44, 45) | `-TwoShips` only does something together with `-Measure`, and no run in `game-run.ps1` has it |

## What is there today

### Who writes what

All in `Plugin.cs`. Nobody else writes any of it, but for two tests: `AutoTest.cs:352, 358` take `Level` away and give it back (`-Late`), and 266, 294 set `StayOut`.

| State | Written at | Means |
|---|---|---|
| `Level` | 722, 772, 788, 1181, 1187. The rules inside it: 607, 1131 | The ship that the session is about: the host's, or one that this player could share |
| `Visit` | 722, 757, 777, 790 | The shared ship this PC is in. 0: none, or one of their own |
| `ShipReady` | 722, 749, 790, 893 | All its parts are there |
| `Result` | 565, 722, 749, 790, 905 | Joining: how it compares with the host's |
| `mMine` | 722, 749, 790, 895 | Its parts as they were at the start |
| `mHosts` | 565, 1194 | Joining: the same from the host. **Not cleared when the guest leaves the ship** |
| `mOwnShip` | 722, 756, 778 | This player chose it |
| `mSawSpawning`, `mSawLoading` | 749, 887, 891 | What `WatchShip` has seen of the load |
| `mOurShip` | 754, 846, 875 | The copy that is being loaded, so that `OnShip` knows it from one that the player chose |
| `mReload` | 573, 1178 | Our copy was changed while the connection was away. `StopSharing` clears it |
| `mTried` | 527, 844, 873, 1178, 1409 | The last ship that a load was started for |
| `mToldCareer` | 1407 | The last one for which "you can't join their career" was said |
| `mLoading` | 567, 992, 1395, 1412 | Our load |
| `mUncover`, `mKeyPress` | 803, 805, 820 | The loading screen and the player's setting for it |
| `mKnown` | 830 | The game's list of Free Play ships. Kept for the whole evening, on purpose |
| `mEarly` | Emptied at 569, 1076, 1182, taken out at 587, filled at 1083 | News about a ship that isn't loaded yet |
| `Share` | 573, 582, 718 | Sharing in this ship. After R6 only its feature writes it |
| `Note` | In this flow: 768, 769, 780, 827, 832, 839, 844, 849, 857, 871, 873, 879, 1189, 1399, 1407 | The line at the top left. Others write it too, so it stays in `Coop` |
| `mMenuSince` | 953, 1402, 1406 | Since when they are in the main menu, or -1 |
| `Checks` | 906 | For tests |

### In which states a PC can be

| | `Level` | `Visit` | `mOwnShip` | `Share` |
|---|---|---|---|---|
| Nothing loaded | none | 0 | | none |
| Alone or hosting, in a ship | A | A | yes | decides |
| Alone or hosting, in one that can't be shared, or in the Hab | none | 0 | | none |
| Guest in the menu, host in a ship | A | 0 | | none, news is kept |
| Guest in the host's ship | A | A | no | follows |
| Guest whose host has left the ship | none | A | no | decides. None when the host left during the load, from commit 6 on |
| Guest whose host is in the next one | B | A | no | decides when the host left the bay first, as from the Hab or the menu. Follows when they went straight there |
| Guest in a ship of their own | A | 0 | yes | none, news is kept |
| Disconnected, still in the ship | A | A | either | decides |

The last one is how somebody comes back without loading: `Disconnect` forgets the ship only when `Level` and `Visit` differ (566).

### `FollowHost` as a table

Read from 1393 to 1413, in this order. The first that fits counts.

| | When | Then |
|---|---|---|
| 1 | Our load is running | It goes on |
| 2 | No host's ship, not connected, the game loads, the loading screen is still looked after, or a test says so | Nothing |
| 3 | In the host's ship, and it needn't be loaded again | Nothing |
| 4 | This ship was tried already | Nothing. **Also when it failed, or when they have left it** |
| 5 | In a ship that isn't ready yet, or in the main menu for less than 3 s, or somewhere of their own | Wait. Not in the menu: "The host is in a ship. Go to the main menu to join." |
| 6 | On the screen with the pay | Wait |
| 6a | At work in a career shift of their own, and the host is in another ship. Their own: since the host's pay or sharing broke ([R6](R6-features.md)), or because their copy was never shared and they have salvaged something in it, for example when the host left while they were loading. Not when their own sharing broke in the middle of a shift: then their share is kept, and their game has counted the whole team's salvage. Not in 1393 to 1413 | "The host is in another ship. You'll follow when you end your shift." |
| 7 | Free Play, they are in a career or don't have the list of ships yet, and they aren't in the main menu | To the main menu, once |
| 8 | Career, and theirs doesn't fit | From a ship: to the main menu, as that brings their own career back. In the menu: say why, once for each ship |
| 9 | Otherwise | Load it |

## Places that change

Each commit builds and passes `tools\check.ps1`. No message changes, so no new protocol number.

### Commit 1: the decision, with its tests

| File | What |
|---|---|
| `src\Core\Following.cs` | new, nothing uses it yet |
| `test\FollowingTests.cs` | new |

### Commit 2: `FollowHost` asks it

| File | Place | What becomes of it |
|---|---|---|
| `src\Plugin.cs` | `FollowHost`, 1393-1413 | Collects the facts, asks, does it. Still in `Coop`: with `Covered` for `Cover.On`, `mReload` for `mAgain`, `LoadShared()` for `Load(level)`, and without `SayStuck` |

After this one, the runs 16, 24 and 6 already tell whether the function is right.

### Commit 3: the move

Only moving: every method goes as it is, with its fields.

| File | Place | What becomes of it |
|---|---|---|
| `src\App\ShipFlow.cs` | new | The class |
| `src\App\Cover.cs` | new | From `HideKeyPress`, `AfterLoad`, `Uncover`, `Covered`, `mUncover`, `mKeyPress`, 794-822 |
| `src\Plugin.cs` | 340-392 | The fields of [the table above](#who-writes-what) go. `Coop` keeps what others read |
| | `Begin`, 527-529 | `Flow.Begin(settings.Host)` |
| | `Disconnect`, 565-567, 569, 570 | `Flow.Disconnected()`. **R6's `mHostsOff.Clear()` and `mHeardOff.Clear()` stay in `Coop`,** just before this call |
| | 573-588, 722, 737-792, 824-914, 1393-1415 | Go to `ShipFlow` |
| | `ForgetPositions`, 724 | Stays, `internal`: it is about players |
| | `Update`: `mMenuSince` (953), `WatchShip` (966), `FollowHost` (970), `Uncover` (993). Since R6 most of them are `Turn(...)` lines | `Flow.Watch()`, `Flow.Follow()`, `Flow.Cover.Run()` |
| | `Turn`, the line `if (what == "following the host")` | Stays until commit 5, as `Flow.StopLoading()` |
| | `Awake`, `Hook(Coop.Patch, ...)` | `Hook(ShipFlow.Patch, ...)`, still the first |
| | after `AddComponent<Coop>()` | `coop.Flow = new ShipFlow(coop);` before anything else |
| `src\App\Receivers.cs` | `Level`, `LeftBay`, `ShipParts`, and their methods | `Flow.Receive(on)`. `ShipResult` and `Rules` stay: one is about a player, the other becomes R8 |
| | `Joined` on the host: ship, parts, story | `Flow.Welcome(player)`. **R6's `TellWhatIsOff(player)` stays in front of it,** also when there is no ship, and on guests |
| | `Left`, for player 0: `mEarly.Clear`, `Share.Decide` | `Flow.HostGone()`. `mHostsOff.Clear()` stays, just before it, and for every player what `mHeardOff` forgets |
| | `Change` | To `ShipFlow` |
| `src\Sharing.cs` | `SharingFeature`: `TakeEarly`, `Change` | `mCoop.Flow.Early.Take()`, `mCoop.Flow.Change` |
| `src\App\FeatureList.cs` | `mSharing` | Goes: `Features.Add(new SharingFeature(this));`. `StartSharing` was the only one to read it |

In this commit `Coop.Result` still reads `Flow.Result`, as `Here` comes with the next. `Fuse.Ships++` (R6) stays the first line of `OnShip`. `Flow.StopLoading()` is `{ mLoad = null; }` and goes in commit 5.

`NameCheck.exe -list` shows one line of difference: `ShipFlow.BeforeShip` instead of `Coop.BeforeShip`.

### Commit 4: one object for the ship

| File | Place | What becomes of it |
|---|---|---|
| `src\App\Ship.cs` | new | The ship and what is known of it |
| `src\App\ShipFlow.cs` | `mVisit`, `mReady`, `mResult`, `mMine`, `mOwnShip`, `mSawSpawning`, `mSawLoading` | One field `Here`. The three places that cleared six of them become `Here = null` |

### Commit 5: how a load ends

| File | Place | What becomes of it |
|---|---|---|
| `src\App\ShipFlow.cs` | `Follow` | Runs the load in a `try` of its own. Whatever goes wrong: the player reads it, and what to do |
| | `LoadShared`, `LoadCareer` | One method. The six ends that are the same in both are there once |
| `src\Plugin.cs` | `Turn`, that line | Goes |

**What the player sees differently after it:**

| | Before | After |
|---|---|---|
| A load that failed | One line, gone at the next one | The line stays, and says how to come back |
| The host moved on while this PC was reading their ship | "Loading the host's ship..." stays | It goes |
| "The host left the bay." came during the load | Wiped out when the load ends | Stays: a load only takes away its own line |

### Commit 6: six faults on the way

Three commits, by subject. They change what happens, so they come after the runs that show that nothing changed.

| Fault | Proof | Mend |
|---|---|---|
| **A guest who goes to the main menu is never followed again.** The mod's own message told them to go there | `mTried` stays (1409), `FollowHost` leaves at 1396. The message is at 755 | `NextStep.SayStuck`: "You're not in the host's ship any more. To go to the host's ship, press F8, Disconnect, then join again." The message at 755 says the same when it is about this ship. Not simply trying again: the changes from before they left are gone here |
| **One who had joined again before that is loaded into the ship without its history.** The host's next change is then "missed a change", which today turns sharing off | `Begin` sets `mTried = 0` (527), and the same ship leaves at 1177, so it stays 0. `mHosts` is still there, so the comparison fits (904) and a new log begins at step 0 | Whoever leaves the host's ship has tried it: `mTried = Level.Visit` in `LeaveBay` and `OnShip`. Not while `mAgain` is set: then the whole history has just come |
| **After a lost connection they could follow, and don't.** Then the whole story comes again | `Session.cs:310-338` connects again by itself, 1062-1067 sends all, 1177 leaves | `HostsShip`: not in that ship and no load running: `mTried = 0` |
| **The host's next ship can get the wrong number here.** Then it is never loaded, and "Your ship is different" comes up | 757 takes the number of `Level` at that moment. The host may have moved on since the load began (847, 877) | `mOursVisit`, set together with `mOurs` |
| **The host leaves while a guest is still loading, and the guest then follows somebody who isn't there.** Their cuts only ask, and nobody answers | 904 doesn't ask `Level`, and `mHosts` is still there (written only at 565 and 1194). Today when `LeftBay` comes after `OnShip` | `Compare` leaves when `Level` isn't this ship. The guest has no `Share` then, and their game cuts by itself. What they salvage is paid at the end of their own shift, so the host's next ship waits for that (row 6a) |
| **A ship that can't be packed is taken for the last one.** When `WriteLayout` throws, `Level` and `Visit` are still those of the ship before | `OnShip` sets both only at its end (772, 777), `BeforeShip` only logs (743) | `Here = null` first. In the `catch`: `LeaveBay()`, and the player reads that this ship isn't shared |

And one text: in the Hab, a guest whose load has failed reads "You'll follow in a moment" at every press of Start (`Campaign.cs:491`). It says `Flow.Stuck` when that isn't empty.

And one gap, rare: when the host goes straight from one ship to the next, a guest still follows in the old one. News about the new ship then goes to the old one's `Sharing`, which drops it, instead of being kept. `Change` therefore hands on only what is about this ship.

### Commit 7: a run for it, and the docs

| File | What |
|---|---|
| `test\game\MenuTest.cs`, `AutoTest.cs`, `test\run-local.ps1` | `-ToMenu` |
| `test\run-local.ps1` | The parameter, `tomenu=` in the plan (44), and `SHIPCOOP_STAY` for `-ToMenu` too (50) |
| `test\game-run.ps1`, `tools\test-tools.ps1` | Two runs more in piece F, 119 and 120, with their rehearsal |
| `docs\game-tests.md` | Two rows for F |
| `START HERE.md`, `docs\design\refactor-plan.md` | Where loading is. Steps 7 and 16: done, and what moved |

## Where the code is

[`Core/Following.cs`](../../../src/Core/Following.cs) (the decision), [`App/ShipFlow.cs`](../../../src/App/ShipFlow.cs), [`App/Ship.cs`](../../../src/App/Ship.cs), [`App/Cover.cs`](../../../src/App/Cover.cs), [`FollowingTests.cs`](../../../test/FollowingTests.cs), and [`MenuTest.cs`](../../../test/game/MenuTest.cs) for the game.

## Traps

### Order

- **`Here = null` before anything in `OnShip` can throw.** Today the old numbers stay.
- **`StopSharing` clears `mAgain`.** `OnShip` calls it first, so the ship that is loaded again counts as fresh. `LeaveBay` and `Forget` do too. `Compare` leaves while `mAgain` is set: the parts that the host sends again are for the ship that comes, not for the one that is still there.
- **`HostsShip` sets `mAgain` and `mTried = 0` in the same frame, and `Follow` runs later in it.** Between the two there is only `Watch`.
- **`mMenuSince` counts all the time, also alone.** That is why it is in `Watch` and not in `Follow`: someone who has been in the menu for minutes and joins is loaded at once.
- **`Disconnected()` comes after `Session = null`,** as now. `Forget` looks at `Level`, and `Decide` must not send anything any more.
- **`Begin(host)` comes before `new Session`** at 539. `SetRules` only writes into `Level`. Nobody is connected yet, so nothing has to be sent.
- **`Cover.Run()` stays outside of everything that can end early,** in its own line in `Update`, also without a session. Run 4 breaks when it doesn't.

### What looks accidental and isn't

| What | Who relies on it |
|---|---|
| `Disconnect` keeps `Level` and `Visit` when they are the same | Coming back, and hosting the ship that one was a guest in. Runs 16, 23 |
| `mHosts` stays when a guest leaves for the menu | Nobody, and **it does harm:** it makes the comparison fit without a history. So `mTried` has to be set whenever they leave the host's ship (commit 6) |
| A guest's own ship has number 0, but there is one | `Begin` asks `Own`. That is why `Here` isn't null then. In the menu `Watch` takes it away |
| `ReferenceEquals(ship, mOurs)` | The game hands the very same object through. Never copy it |
| The career file `<number>.ship` stays after the load | The game reads it again while the ship is built. It is deleted before the next one |
| A failed load isn't tried again | A load that throws halfway would do so for ever, each time with a black screen |
| `mKnown` is kept for the evening | The game only shows its list in the main menu |

**`Load` uses `Session` without asking whether there is one.** That is safe as long as `Disconnected` ends the load and `Follow` only runs with a session.

### Tests that write

`-Late` sets `mCoop.Level = null` for a second and gives it back. With `Here` there it looks like "the host has left the bay" to everyone, as today. The setter exists for this one test.

### Not proven

- Whether the state `Spawning` can pass within one frame. Then `Ready` never comes (891), and nothing is shared. The baseline has 13 ships without it, so the condition stays.
- **Answered:** a guest's own Hab after a shift doesn't go through `BeforeShip`. In run 64 (`career-crew`, 24 December) a guest goes home three times, and "This ship is only yours" never comes. So `Visit` stays, and nobody is told that they left. It does come through there without a ship when the career has none in the bay; then the message leaves out how to come back, as the news that the host has left the bay may still be on its way.
- What the game does when its own load fails after it began. `Cover` ends then, and the guest is in no ship but counts as being in the host's.

## What has to stay the same, and how it is shown

| What | How |
|---|---|
| What a guest does next | Commit 1's tests are written from [the table](#followhost-as-a-table), not from the new function. Read both next to 1393-1413 |
| Messages, their order and bytes | Groups `ways` and `session`. `Welcome` sends ship, parts and story in that order |
| Patches and names | `NameCheck.exe -list`: one line, `BeforeShip` |
| Texts for the player up to commit 4 | `git diff` shows moved lines only: `git diff --color-moved=dimmed-zebra` |

**Runs after commit 4, about 45 minutes**, compared with the baseline:

| Run | Shows | Value |
|---|---|---|
| B 4 | Leaving during a load | `LEFT WHILE LOADING`: PASS |
| B 5 | Long in the menu | `STAYED OUT`: PASS, the number of kept messages |
| E 16, F 23 | Coming back, with the ship changed and without | "Loading the host's again", `COMPARE`; "without loading: True" |
| F 24 | The host is gone | Carries on, no error |
| I 43 | A lost connection | `Dropout: noticed after`, with PASS |
| J 44, 45 | 13 ships one after the other | In 45: `TOTAL 13 of 13 ships matched` from the stand-in, and 13 times "Ship check" with a match. ("Followed the host to" only comes in a career) |
| C 6 | Hosting a career for two | Pay to the credit |
| L 50, 51, 52 | A career together, and one with a half-finished ship | The file in "Ship Co-op host ship", pay |
| M 58 | Hosting from inside a ship | Three join, one leaves |

**After commit 6:** 4, 16, 43, 51 again, and the new 119 and 120. **Then G2**: everything, against the baseline, about 2 h 25 min. The lanes start after it.

## Time, risk, and where to stop

| Commit | Time | Risk | What could go wrong |
|---|---|---|---|
| 1 the decision | 15 min | None | |
| 2 `FollowHost` asks it | 5 min | Low | A fact that is collected wrongly |
| 3 the move | 25 min | Medium: many lines | A call that is left out. The compiler finds most, the table above the rest |
| 4 `Ship` | 15 min | Medium | Something that lived longer than a ship. The table of who writes what has all of them |
| 5 how a load ends | 15 min | Medium: joining | The two loads become one. Runs 45, 51, 52 |
| 6 six faults | 20 min | Low | |
| 7 runs and docs | 20 min | None | |
| Runs | 1 h 5 min, then G2 | | |

**Stop after any commit.** The best place is after 4: everything is where it belongs and nothing has changed for the player. Commits 5 and 6 can be a branch of their own.

**To undo:** `git revert` back to front. 5 and 6 don't depend on each other but for `Stuck`.

## What later steps can rely on

- **`Flow.Here`** is the ship, or null in the menu. Nothing of the last one is in it. A guest's own ship has the number 0. R16 gives it the change log, the ledger and `Cutting`'s names, and makes `Ship.Now` of it.
- **`Flow.Level`** is the host's ship. That the two are different is normal: the host is ahead.
- **R8** (host rules): `MyRules()` and `Rules.To(Level)` are the only two places where rules get into a ship.
- **R9** (connecting): what a connection has to tell the ship is `Begin(host)`, `Welcome(player)`, `HostGone()` and `Disconnected()`. Nothing else in `Connect`, `Disconnect` and `Begin` is about ships.
- **R10** (the menu): `Flow.Stuck` is the reason for not being in the ship, in words. A button "Back to the host's ship" could connect again, which is all it takes.
- **R12:** `ForgetPositions` is the one call from here to the players.
- **The netcode, N5** (asking for what was missed): `NextStep` gets one more answer, and `HostsShip` is where the story begins. A guest who comes from the menu could then follow again without a new connection.
- **`Following` with its tests** is the place for every new wish about joining, such as following from the Hab. First a line in the test, then in the function.
