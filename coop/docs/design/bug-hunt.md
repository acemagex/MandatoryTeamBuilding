# Bug hunt (0.19.0, protocol 32)

What can go wrong for players in the code as it is, worst first. Written 2026-12-23. No code was changed and nothing was run: the game's side was read in its compiled code.

- **Line numbers** are those of `cbe5249` (our 0.19.0). **"Newest"** says what `318063c` does, the first author's content merged into ours.
- **Proven** means: it follows from our code and the game's. It never means "seen in the game". **Likely** means that one link is outside both, such as Steam's behaviour.
- Every finding here was attacked by a reader who hadn't found it. What didn't survive is under [Thrown out](#thrown-out).
- **Old names** (cuts C3, pay P1 and so on) are those of the first notes, which the pages for R4 to R7 use.
- The fixes are drafts in C# 5. None was compiled.

## In short

| | Proven | Likely |
|---|---|---|
| Stands in the newest code, worth a fix | 13 | 1 |
| Stands, small or rare | 14 | 1 |
| Was in `cbe5249`, already mended in the newest code | 10 | |
| Only a run or the game's files can tell | | 7 |

**The first six shouldn't wait for the planned steps.** Each fix is small. 1 and 2 can cost somebody a ship or a career.

**1 to 6 have been mended since,** each in a commit of its own, after another look at our code and the game's. All six were as described. All passed in the game on 24 December 2026 ([what a run has to show](../game-tests.md#mended-by-reading-then-seen-in-the-game)). The descriptions and drafts below are as they were. Where the mend differs from the draft:

- **1:** only the ship's file is copied, into a folder that is never cleaned up. The draft made a copy of all saves, but `Backups.Make` also says nothing when it didn't copy, and only 15 are kept. If no copy can be made, the old file itself moves out of the way. Only if that fails too, the new ship isn't saved, and the player is told. Moving makes no room, so on a full disk the game's own save of the new ship fails after that, and the game tells nobody. So the mod looks at how it ended: only then it says which ship is saved, and after a failure the old one goes back to its place. The new one is lost then if the player leaves without making room.
- **2:** hosting takes the host's settings anew, for each way in which they were old.
- **5:** the XP is taken over apart from the pay. With one number for both, whoever hosts the ship on would have lost the team's part of the XP. **Still there:** a guest whose sharing stopped through an error (as in 3, 7 and 8) is paid the whole team's money, because then nothing of the ship is left to ask.

| | Bug | How bad | How likely | Planned step |
|---|---|---|---|---|
| [1](#1-a-guests-own-half-finished-ship-is-overwritten) | A guest's own half-finished ship is overwritten | A ship lost | Ordinary: playing on alone from the Hab after the host has gone | none |
| [2](#2-friendly-fire-stays-on-though-the-host-turned-it-off) | Friendly fire stays on though the host turned it off | Can end a career with limited lives | Ordinary: changing a rule before hosting | R5 and R7, commit 6 |
| [3](#3-coming-back-can-cost-a-guest-the-sharing-until-a-restart) | Coming back can cost a guest the sharing, until a restart | The evening's co-op, for one player | Under 1 in 100 returns, but likely during a fire or explosions | R5, commit 6 |
| [4](#4-a-guests-grapple-push-does-nothing-to-parts) | A guest's grapple push does nothing to parts | A basic tool doesn't work | Always | none (N4 may replace it) |
| [5](#5-a-guest-who-presses-disconnect-is-paid-the-whole-teams-money) | A guest who presses Disconnect is paid the whole team's money | 2 to 4 times too much | Whenever someone does it | none |
| [6](#6-knocks-wear-things-down-on-a-guests-pc-only) | Knocks wear down things made of several parts on a guest's PC only | A part gone for one player | Unknown, a run can tell | N4 |
| [7](#7-when-something-breaks-on-the-host-the-guests-are-stuck) | When sharing or pay breaks on the host, the guests are stuck | Shift can't be ended, pay lost | Needs an error; none found | R6, commit 14 |
| [8](#8-one-error-switches-a-feature-off-until-a-restart) | One error switches a feature off until a restart | Against the decision in goals.md | Needs an error | R6 |
| [9](#9-a-guest-who-goes-to-the-main-menu-cant-get-back) | A guest who goes to the main menu can't get back | Out until the next ship | Ordinary | R7, commit 6 |
| [10](#10-coming-back-over-steam-after-a-longer-break-is-refused) | Coming back over Steam after a longer break is refused | Join by hand; or the host hosts again | Likely, when Steam itself drops out | R9 |
| [11](#11-the-splitsaws-suit-leak-does-nothing) | The splitsaw's suit leak does nothing | A promised effect is missing | Always | The damage design replaces it |
| [12](#12-the-hosts-next-ship-is-loaded-over-a-guest-who-is-finishing-alone) | The host's next ship is loaded over a guest who is finishing alone | XP and goals of one shift | Now and then | none |
| [13](#13-a-part-that-was-joined-again-goes-back-to-an-old-place) | A part that was joined again goes back to an old place | One part wrong for one player | Very rare: 0 in 1,230 log lines | N2 replaces the code |
| [14](#14-a-tether-comes-back-after-breaking-free) | A tether comes back for about 4 seconds after breaking free | Annoying | About 1 in 20 at 100 ms | none |

## Can anybody lose a save?

- **The career file, money and XP already earned:** the mod never writes or deletes them. No way found by which our code damages one.
- **A half-finished ship: yes, by bug 1 (mended since).** No other way through the mod. The game never touches a guest's file because the *host's* ship is finished, sold or gone.
- **A whole career: only on the last life.** In a career with limited lives the game deletes the career and its ship at the last death, at once. A team-mate can cause that death. The owner decided that this counts ([goals](../../../docs/goals.md) on the newest branch), so it isn't a bug. It makes bug 2 serious, and a copy just before would cost nothing (see 1).
- **One shift's pay or XP: yes,** by 7 and 12. In the newest code also the XP of a guest who is still loading when the shift ends; the money is kept there.
- **Test runs in Free Play: no.** The game saves nothing during play, at the end of a level or on closing, and the mod never asks it to.
- **Killing the game** is the weak spot, with or without the mod: a half-finished ship is written straight over the old file. The career file has a complete `.tmp` beside it.

**Getting a ship back:** the mod copies the saves at each start of the game when something changed, and keeps 15 copies, ship files too. With the game closed, take the newest copy from before the loss in `Ship Co-op save copies` (beside `Saves`), and copy only its `Profiles\vglpp3_<number>.ship` over the one in `Saves\Profiles`. Whether Steam's cloud puts its own copy back is not known.

---

## The bugs

### 1. A guest's own half-finished ship is overwritten

**Proven, read by three. Newest: the same.** New: the audit calls the saves fine (its R3).

The game keeps one half-finished ship per career, in one file, and writes whatever is in the bay to it after each shift. The mod keeps the host's ship out of that file (`Campaign.BeforeShipSave`, 98). It doesn't look at the ship that comes after the host's.

- **Start:** a guest with a half-finished ship in their own career.
- **Steps:** 1. They work a shift on the host's ship. 2. The host quits, or the guest presses Disconnect. The guest is in their own Hab. 3. Their job board shows the host's ship as the current one. They claim another. The game's question is about the ship in the bay, the host's. If the bay is empty, it doesn't ask at all. 4. They finish one shift, and on the way to the Hab the game writes the new ship over the file.
- **Result:** their own ship is gone, and nothing named it. The README promises "Yours is waiting when you play alone".
- **Safe:** going to the main menu and continuing the career there brings the own ship back.

**Fix:** copy first, and say it. Don't refuse the claim: the game's prompt claims the ship *and* starts the shift, so stopping only the claim would send the guest off in the wrong ship.

```csharp
// Campaign.cs
static bool sOwnWaits;   // a host's ship was loaded here, so the file may still hold the one this player left behind
public static void Theirs(ShipPreview ship) { sHosts.Add(ship); sOwnWaits = true; }

static bool BeforeShipSave(PlayerProfile __0, ShipPreview __1, ref Task<bool> __result)
{
    if (__1 == null) return true;
    if (!sHosts.Contains(__1)) { if (sOwnWaits) { sOwnWaits = false; KeepOwn(__0); } return true; }
    // ... the rest as it is
}

static void KeepOwn(PlayerProfile profile)
{
    try
    {
        if (profile == null || !File.Exists(profile.ShipInProgressFileName())) return;
        var copy = Backups.Make(SaveFile.SaveFolder, Path.Combine(Path.GetDirectoryName(SaveFile.SaveFolder), "Ship Co-op save copies"), DateTime.Now);
        Log.LogInfo("This player's own ship is being replaced. " + (copy == null ? "The newest save copy already has it" : "Copied the saves first"));
    }
    catch (Exception e) { Warn("couldn't copy this player's own ship before it is replaced", e); }
}

// Before JobBoardScreenController.ClaimNewShipButtonClicked. It only tells, and never stops the claim.
static void BeforeAsk()
{
    var bay = ModuleService.Instance == null ? null : ModuleService.Instance.CurrentShipPreview;
    if (!sOwnWaits || Following || !InCareer || (bay != null && !sHosts.Contains(bay))) return;
    if (!File.Exists(PlayerProfileService.Instance.Profile.ShipInProgressFileName())) return;
    Coop.Tell("Your own ship from before is still saved, and the ship you claim now replaces it. To go on with yours, go to the main menu and continue your career.", 20);
}
```

**Also worth it:** the same copy before `PlayerProfileSaveLoadManager.TryDeletePlayerProfile` while a session is open (the last life), and a message when a copy fails: today only the log says so (`Plugin.cs:82`).

**Test:** in the game, with the test career: an own half-finished ship, a shift on the host's, the host leaves, claim, one shift: a new save copy holds the old `.ship`, byte for byte.

### 2. Friendly fire stays on though the host turned it off

**Proven. Newest: the same.** Old name: flow F2. **Planned:** R7 commit 6 (ways A and C), R5 commit 6 (way B).

A ship carries the rules of the moment it was loaded. `RulesChanged` (604) does nothing without a session.

- **Way A:** 1. The host-to-be is alone in a ship. 2. They turn friendly fire off. 3. They host. Everyone gets the ship with the old rules, and cutters hurt. The host's own menu shows "off".
- **Way B:** the host changes a rule while a guest is away. The guest comes back, and the ship they already have is dropped whole (1177), the new rules with it.
- **Way C:** a guest goes on in the host's ship and hosts it: the former host's rules stay.
- **Why it ranks this high:** friendly fire is on by default, and a team-mate's kill costs a life. Turning it off is the advised protection for a career with limited lives, and that is what doesn't work here. It lasts until the next ship.

**Fix**, two lines in `Plugin.cs`:

```csharp
// Begin, after Session is made:
if (settings.Host && Level != null) RulesChanged();

// Msg.Level, inside "if (Level != null && Level.Visit == level.Visit)", before the break:
Rules.Of(level).To(Level);
```

**Test:** in the game: change a rule alone, host, compare the guest's rules. Offline once R8 has the rules in a table.

### 3. Coming back can cost a guest the sharing until a restart

**Proven, read by three. Newest: the same.** Old names: cuts C3, net N4. **Planned:** R5 commit 6. Netcode N5 makes it harmless.

The connection's thread adds a returning guest at once (`Session.AddPeer`, 240). The ship and its history go out only when the host's game gets to it, in its next frame (`Plugin.cs:1066`). A change in between reaches the guest first and is kept. For a ship the guest already has, the code leaves (1177) before it empties what was kept (1182). That change is then played first, its number doesn't fit (`ShipLog.Take`), and sharing goes off for good.

- **Way A:** the guest was in the ship, changed nothing alone, and the host went on working.
- **Way B:** the guest dropped out while still loading the ship. Then any earlier change is enough.
- **Result:** "Cuts and moved parts are no longer shared", until that guest restarts the game. If they end their shift like that, they are paid the whole team's money, as in 5.
- **How likely:** the gap is about one frame. With the 300 to 640 changes per shift in the logs that is under 1 in 100 returns. While something burns or explodes, nearly every frame has a change.

**Fix:** `mEarly.Clear();` as the first line inside the same `if` (1175). It is safe: the whole history always follows.

**Test:** offline: keep change 5, clear as for a known ship, keep changes 1 to 5, take them all: no exception. In the game: `BadConnection` while the host cuts without a pause.

### 4. A guest's grapple push does nothing to parts

**Proven, read by two. Newest: the same.** New (it began as patches S1). **Planned:** no step names it. N4 may replace the code.

The mod wants to give pushed parts to whoever pushes them (`Sharing.AfterPush`, 1488). It looks at the game's list of pushed parts right after `GrapplingHook.DoPush`. With nothing on the rope, that method only starts the search for targets. The pushing comes later, and the game empties the list at the end of it. So the mod always sees an empty list.

- **Steps:** a guest pushes a loose part that isn't on their rope.
- **Result:** the part twitches and stays: at the next physics step the host's place for it counts again. The host sees nothing. It does work for the host, for parts on the rope, for joints that break, and for pushing players.

**Fix:** hang on the method that the game calls after the pushing and just before it empties the list (`Sharing.cs:1733`, 1488):

```csharp
patches.Add(typeof(GrapplingHook), "PostPushImpactAudio", before: "BeforePushSound");

static void BeforePushSound(GrapplingHook __instance)
{
    if (sNow == null || !sNow.Follows) return;
    try { foreach (var body in Its.Pushed.Of(__instance).ToArray()) sNow.Mine(body, false); }
    catch (Exception e) { sNow.mLog.LogWarning("A pushed part stays with the host: " + e.Message); }   // otherwise the game would never empty its list
}
```

**Test:** in the game, as a guest: push a light loose part; after 1 s it is more than 0.5 m away on both PCs. Today's test only looks whether the push was made.

### 5. A guest who presses Disconnect is paid the whole team's money

**Proven. Newest: the same.** Old name: pay P1. **Planned:** none ("small mends of their own").

Without a session the guest counts as working alone (`Campaign.Lead`, 327). With one player `Final` (510) gives nothing, and the game's own total stays: everything that anybody salvaged in this copy.

- **Steps:** 1. Two to four players work. 2. A guest presses Disconnect. 3. They end the shift.
- **Result:** 2 to 4 times their share. In the newest code the way over the main menu pays the right share, so two ways out give two amounts.

**Fix**, together with the small bug pay P2 below, or the XP drops to the share as well:

```csharp
static bool sTookOver;   // the ship came from a host, and this player went on alone
// Lead: when first && mine != null: sTookOver = true;  Fresh, and Lead for a later shift: sTookOver = false;
// Final: return mine.Players.Length > 1 || sTookOver ? mine : null;
```

**Test:** in the game: two players salvage 100 each, the guest disconnects and ends the shift: 100.

### 6. Knocks wear things down on a guest's PC only

**Proven in the code, read by two. How often it shows: only a run can tell. Newest: the same.** New. **Planned:** the netcode design has "impacts count once", with the owners (N4). It says that no patch of ours touches impacts. One does, and it has this hole.

The host decides about wear, and a guest's game is told to leave parts whole (`Fires.BeforeWorn`, 192). For something made of several parts the game hands over the *group*. The mod looks up a part's name, finds none, takes it for "not a ship part" and lets the damage through.

- **Result:** after enough knocks the thing dissolves or breaks for that guest. It is still there for everybody else, and nothing brings it back. Pay stays right.
- **Sign:** the guest's half-minute line "followed parts damaged by an impact" must be 0. The players' reports don't have that line yet.

**Fix**, in `BeforeWorn`:

```csharp
var names = Campaign.Names(Manager, __0);   // knows groups
if (names.Count == 0) return true;
// and below: names[0] instead of name, in the log line
```

**Test:** as a guest, call the game's `TryModifyObjectIntegrity` with the entity of a group: it must be refused.

### 7. When something breaks on the host, the guests are stuck

**Proven for what follows an error. No ordinary cause found. Newest: the same, but the pay heard so far is kept.** Old names: cuts C1, pay P3, move S4. The audit has it (its C2). **Planned:** R6 commit 14.

`SharingFailed` (714) and `NoCampaign` (1024) tell only the host. The guests go on following: their cuts heal, `MayEnd` (446) refuses to end the shift ("Only the host can end the shift"), and no pay comes. At every later ship of that host, Start in the Hab waits for ever.

**Fix, if it shouldn't wait for R6:** let the guests go with the message that exists for it. They then carry on in their own copies, with their clock, their end of the shift, and pay that counts on from the last news. No new protocol number.

```csharp
// Plugin.cs, called last in SharingFailed and NoCampaign:
void LetGo() { if (Session != null && Session.IsHost && Level != null) { Level = null; Session.Send(Msg.LeftBay, null); } }
// OnShip: offer a career ship only when CanShare is true too (now only CanCareer)
```

**Test:** an error put into the host's `Share.Update` in a run: can the guest end the shift? R6 plans it as `FailTest`.

### 8. One error switches a feature off until a restart

**Proven. Newest: the same.** Old names: cuts C2, perf L1. The audit has it (its C2). **Planned:** R6.

[Goals](../../../docs/goals.md) says: off for this ship, tried again at the next one, off for good after the second error. Today `CanShare` is set once (`Plugin.cs:91`), and some fifteen more flags work the same way. One case is worse than it looks: a guest who gets one bad change should lose the connection and load again, but ends up with "sharing is off" (984).

### 9. A guest who goes to the main menu can't get back

**Proven. Newest: the same.** Old name: flow F1. **Planned:** R7 commit 6.

The mod remembers that it has tried this ship (`mTried`, 1409) and never tries again (1396). Its own message (755) tells players to go to the main menu to follow the host, and that doesn't work. Disconnect and Join does.

**Fix:** not just trying again, as the changes from before are gone by then. Say it, in `LeaveBay` and at 755: "You left the host's ship. To go back in, press F8, Disconnect, then join again."

### 10. Coming back over Steam after a longer break is refused

**Likely.** The mod's side is proven. That Steam drops somebody from the lobby when their Steam loses its connection is not: its library has a field for it, and I found no page of Steam's that says when. **Newest:** `Steam.cs` is the same. Old names: net N1, N2. **Planned:** R9.

The host lets in only who is in the Steam lobby (`Steam.cs:363`), and reconnecting never enters the lobby again (`Session.cs:328`).

- **A guest's Steam drops out:** coming back ends in "Only Steam friends of the host who are in the session can join". Joining by hand works.
- **The host's Steam drops out:** nobody can come back until the host stops and hosts again.

**Fix:** the host remembers whom it let in. Only friends can still join, and the login still needs this lobby's code.

```csharp
readonly HashSet<CSteamID> mLetIn = new HashSet<CSteamID>();   // cleared in Leave()
// OnStatus: if (!IsFriend(who) || !(IsMember(who) || mLetIn.Contains(who))) ...
// after AcceptConnection said OK: mLetIn.Add(who);
```

**Test:** a lobby run in which one PC's Steam goes offline for a minute.

### 11. The splitsaw's suit leak does nothing

**Proven, read by two. Newest: the same.** New. **Planned:** the new damage replaces it.

`Harm` puts the game's `OxygenLeak` on a hit player for 5 s (195). Two things are wrong:

- **It lasts one pass.** In every pass the game works out from the suit itself whether it leaks, and takes the leak off a suit that is whole.
- **Its sign is the wrong way round.** The rate is added to the air. The game's own rates are negative (its strongest is -10). Ours is `+6` (`Hits.cs:21`), so for that moment the player *gains* air.

The damage and the fire do work. The test only looks whether the leak was there for a moment.

**Fix:** `LeakRate = -6f`, and put the leak on again in every frame until the time is over, in `Harm.EndLeak`.

**The damage design** no longer builds on this leak ([damage and death](damage-and-death.md), what a hole costs). A hole empties the suit with the air that shoots out, the game's own broken helmet does the rest, and we have no leak of our own any more. So this fix only counts until then.

**Test:** after a splitsaw hit, the air is at least 20 lower after 5 s than normal use explains.

### 12. The host's next ship is loaded over a guest who is finishing alone

**Proven. Newest: the money is kept, XP and goals aren't.** Old name: flow S9. **Planned:** none.

The host goes to the menu; a guest finishes the shift alone, as the README offers. The host starts another ship, and `FollowHost` (1398) loads it over the guest in the middle of their work. A message does announce it.

**Fix:** in `FollowHost`, before the load: when a guest is at work alone in a career and has changed something, only say "The host has started another ship. You'll follow once you've ended this shift."

### 13. A part that was joined again goes back to an old place

**Proven in our code, very rare. Newest: the same.** Old name: move M1. **Planned:** N2 replaces the code.

When a part is loose on a guest's PC only, the host sends a place for it by name. After the guest has joined it again, that place is never taken back (`Sharing.cs:1259`). `SetGoal` (1180) prefers the place with the most parts. So once the group loses a part, the old place wins, and the whole group goes back there for good.

**Fix:** when the 3 s of asking are over, the host says once that the name is gone:

```csharp
if (Time.time > mWanted[name] || group == null || part == null)
{
    if (group != null && part != null && group.Name != name) { var over = Read(group); over.Part = name; over.Parts = 0; news.Add(new KeyValuePair<float, Move>(200, over)); }
    mWanted.Remove(name); mWantedSent.Remove(name); continue;
}
```

**Test:** offline if the choice of place moves out of the game code. In the game: `LoosenHere`, wait until it is joined again, cut a piece off on the host, compare.

### 14. A tether comes back after breaking free

**Proven. Newest: the same.** Old name: move M2. **Planned:** none.

A "still on" that the owner sent just before hearing "broke free" arrives after it, and `Tethering.Receive` (222) makes the line anew. From the end of the safe time (3 s) until 7 s the player is pulled and can't thrust up.

**Fix,** in `Receive`, before a line is made that isn't known yet:

```csharp
if (mCatch.SafeNow(leash.Victim) || (leash.OtherPlayer != Leash.NoPlayer && mCatch.SafeNow(leash.OtherPlayer))) return;
```

**Test:** in the game with `BadConnection=ping=400`: tether, break free, and no line for 8 s.

---

## Small or rare, and standing

Fifteen stood when this was written. None does any more. The first seven went with other work, the rest one by one after 0.53.0. Those are proven by reading and by offline tests where that works, and not seen in the game yet.

| Old name | What it was | Mended by |
|---|---|---|
| pay P2 | Whoever took over a ship and hosted it got XP for their own share only | `Ledger.TakeOver` |
| flow F4 | A load that threw left "Loading the host's ship..." for good | `ShipFlow.RunLoad` gives up and says why |
| own A6 | A ship that couldn't be loaded wasn't tried again, and Start said "You'll follow in a moment" for ever | `ShipFlow.Stuck` is said instead |
| move S1 | A tether pulled on for up to 7 s after its owner had left | `Tethering.Gone` takes it at once |
| move S9, cuts S5 | Someone who joined on a number just freed got credit or blame of the player before | Features hear whether it is `another` player (`Joined`) |
| hazards S9 | When the suit started to leak by itself during our leak, the warning could go off too soon | That leak of ours is gone since wounds bleed (`OurWounds.cs`) |
| new | After Disconnect, the end of the shift's time no longer ended the shift | `Campaign.Lead` gives the clock back first |
| flow F3 | "Say something" outside a ship opened the chat minutes later, by itself | It is only offered in a ship |
| flow F5 | A crash at the wrong moment turned "prepare the cutter" off | Only the second one in a row does (`Attempt.cs`) |
| cuts S9 | A cut that came to nothing on a guest's PC held up all later changes for 2 s | `Cutting.AllMade` |
| cuts C4 | Losing the connection in the frame of a cut loaded the ship again | What the host has said already is finished first (`mFinishing`) |
| hazards S6 | Late joiners weren't told about fuel and engine switches | `EarlierPresses.cs` |
| hazards S8 | Whoever joined during a meltdown saw a full reactor | `Fires.May`, `Fires.Light` |
| flow S6 | Every host's ship stayed in memory until the game closed | `WeakSet.cs` |
| flow S8 | Cancelling "Host for Steam friends" and hosting again at once left an empty lobby behind | `LobbyAsk.cs` |

## Already mended in the newest code

They were in `cbe5249`. Nothing to do but keep their tests.

| Old name | What it was |
|---|---|
| flow S2 | A slow guest still at "press any key" got stuck when the host started the next shift |
| pay P7 | Clones caused by others were charged again after each later shift on the same ship |
| pay P5 | A second shift alone on the same ship paid the first one's share again |
| pay P10 | A guest still loading when the shift ended wasn't paid. The money is kept now, the XP isn't |
| new | A guest who claimed a ship while following lost their copy of the host's |
| new | A guest who came back just as the shift ended could be paid 0 |
| hazards H1 | The second of two switch steps in one frame was lost |
| new | A leak could melt a part on one PC only |
| pay P4 | The team summary went to zeros while a guest read it |
| pay P9 | An out-of-date message about waiting for the host |

## Only a run or the game's files can tell

| Old name | Question | What settles it |
|---|---|---|
| hazards S5, cuts S3 | Can an explosion be so strong that guests refuse the message and disconnect? The limits are in `Changes.cs:230` | The host's "Explosives:" line, with push and its reach added. Cheap anyway: let the host cap the numbers |
| new | A fully charged push can make a part vanish. If any part has that, it vanishes for the guest only | Count the parts with `VaporizeOnGrapplePush` in a few ships |
| new | Is any shared line a set of several recordings? Then listeners hear the first one twice and miss the last | List the sets that play in sequence |
| new | Is a ship ever sold at the vending machine? A guest's start would drop it after they paid | The game's items |
| cuts S4 | Does anything burn with a strength over a million? | The same run as S5 |
| flow S3 | Is "Ship ready" ever missed? Very likely not | The line in the logs so far |
| pay P12 | Can a guest's own work order miss a step? | A career run with a work order |

## Thrown out

Suspected by a finder and refuted. Not worth looking at again without something new.

- **Cuts:** a cut with impossible numbers that everyone refuses (the game never makes one); a neighbour that is being destroyed; many cuts in one frame (the game makes at most 15).
- **Movement:** our leak taking the game's own away; our unblocking undoing the game's block.
- **Connection:** a ship too big to send (real ones are 1 to 155 KB); lost requests (the part heals, nothing drifts); the limit on waiting messages; in a message, numbers that aren't numbers or players that don't exist.
- **Pay:** XP and rewards for 0 credits; counting twice at the results; costs shown twice; part values; a shift that ends itself because of a popup, a pause or a death; achievements and statistics counted twice.
- **Dangers:** a part burning up on one PC only; explosions hurting twice or never; being thrown out because of a switch; a guest who floats away; a reactor made safe for good; events that come late (the game delivers them at once).
- **Cost:** no steady cost found. In the players' logs, looking for lost parts takes 1.7 ms at most and finding groups 18 ms at most. The long frames are the first moments of a ship, as the audit says.
- **The two errors in the players' logs** (`Player.OnDestroy`, `ArgumentOutOfRangeException`) carry none of our code. The first is the game closing.

**No cause found, but not refuted:** an error while the history for a newcomer is put together. They would get none of it, and their next change would end as in 3.

## Looked at and found clean

- **Stories followed from start to end:** hosting, joining during a shift, two players on one part, cutting, fire and explosions, dying and coming back, the end of a shift and pay, saving, leaving, the host closing, a lost connection, the next ship. For each: a message late, twice, never, or from someone who has just left.
- **Whole files:** login and `Wire`, `ShipLog`, `Early`, `Ledger`, `Reports`, `Stickers`, `Pings`, `CutPreview`, `Barge`, `Sound`, the threads in `Session`. `Backups` too, with one limit: if one unfinished folder can't be deleted, no copies are made while that lasts.
- **Patches:** the game's methods behave as assumed, but for the ones in 4 and 6. Not compared: the crash reporter's, and the one that only measures the stinger.
- **Real sessions:** in twelve reports from them (0.17.2) no cut came out different, none was without its part, and the split pay added up on both PCs.

## Compared with the audit and the netcode design

Both were opened only when this list was finished.

- **They have it too:** 7 and 8 (the audit's C2), 6 in part (impacts counting on every PC), the list of host ships that only grows, and leaving that waits up to 1.1 s.
- **The pages for R5 to R7** already took in the first notes: 2, 3, 7, 8, 9 and four of the small ones have their commit there.
- **New to all of them:** 1, 4, 11, and the hole in our own patch behind 6.
- **To correct there:** the audit's "saves: fine" (see 1), and the netcode design's "no patch in ours" for impacts (see 6). The damage design's leak has been corrected since (see 11).

## How this was done

Nine finders with different angles, then three readers who tried to disprove what others had found, and the session itself for the rest and the worst ones. One finder was the session itself for `Plugin`, `Sharing`, `Campaign` and `Session`.
