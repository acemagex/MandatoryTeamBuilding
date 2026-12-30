# The dev menu: every tuneable number, changed while playing

The owner's decision of 2026-12-24: tuneable values can be changed live in the game, in a dev menu. The host changes one and everyone gets it at once. Guests can only look.

Written 2026-12-24 against `main` at `1b33e1f` and `claude/mends-1` at `7c0856f`, which has the first author's content in it. Line numbers are those of `claude/mends-1`. **This page was written from reading. V1 to V3 are built (2026-12-25): [the class](#the-class) and [how the tab came out](#how-it-came-out) say how they are now.** On the same day the owner answered [the questions](#8-what-the-owner-decided), and the page follows the answers.

## In short

- **A number that can be tuned is a `Dial`:** a name, a usual value, limits, a unit, a sentence. It is declared in one line in `src/Core/Dials*.cs` and used like the constant it replaces. The menu, the message to the guests, the saved sets, the log and the report all come from that line.
- **It is step R8, made a little larger.** The plan already wants the host's rules in a table. The dev values go into the same table, so there is one list, one message and one way in.
- **The host always sends the whole set of what differs from usual.** Never only the last change. So a late joiner, somebody who comes back and a quick row of changes are all the same case.
- **A new dial needs no protocol number.** Two PCs only play together with the same build, so both have the same list.
- **The menu is a fourth tab in F8, "Values".** It is always there, for everybody. Only the host changes anything, or somebody who plays alone.
- **Changed values stay until somebody resets them,** also after the game is closed. So the game says at its start how many are changed, F8 shows it on every tab with "Reset all" beside it, and [a list of traps](#values-that-stay) comes with it.
- **Test runs always start from the usual values,** whatever the player has changed. That goes for the crew rules too, which a run takes from the player today.
- **The list at the end has 276 dials,** each with its limits and its kind. About 70 of them are in the code of today, the others come with the steps that bring them. After it stands [what must never change](#10-never-in-a-session) while people play, and why.

---

## 1. What is a dial and what isn't

**A dial** is a number that we chose, and where a person could see, hear or feel the difference.

| Kind | Means | Example |
|---|---|---|
| **Crew** | A rule that friends agree on. In F8 for everybody, kept in the host's settings file | Friendly fire, throw speed |
| **Rule** | Can change what is hit, hurt, moved or paid. Only in the dev menu | How hard a grapple pulls a player |
| **Look** | Changes only what is seen and heard | How many drops of blood |

**Looks travel too,** as the owner wants everyone to have the same. The difference counts when runs are compared: a changed look can't be the reason for another result.

**Not a dial:**

| | Why | Examples |
|---|---|---|
| Each player's own settings | They belong to the person | Volumes, keys, chat, level me on or off, [gore](#gore-stays-with-each-player) |
| What is written into messages, and checked there | Both sides have to read the same bytes | Sizes, rounding steps, the largest message |
| Facts | Measured from the game or the suit. Another number is simply wrong | Drag 0.1, a physics step of 0.02 s |
| Money and saves | A slider must not be able to harm a career | Copies of the saves, kept pay |
| The game's own numbers | Not ours, and in no table of ours. [Later, one at a time](#8-what-the-owner-decided) | 2.5 health per second without air |

The full list of these is in [section 10](#10-never-in-a-session).

### Gore stays with each player

It can, as it **changes only the looks:** blood and flesh, plain dark ends, or closed pieces of suit without blood. Every body and every piece that is cut off is there on every PC and can be touched (the owner, 2026-12-24). If a level took pieces away, two players would play in two different places, and it would have to be the host's.

- **So no gore level switches off a Rule.** `bodies.kept`, `bodies.limbsKept`, `bodies.pieces` and all of `deaths.tear...` count on every PC at every level.
- **Globules, stains and mist** show only with blood and flesh. On the other two levels their dials do nothing on that PC, and the tab says so in the bottom line: "Not shown at your gore level."
- What each level looks like is on the [damage page](damage-and-death.md).

---

## 2. One place to register a value

### How it looks

```csharp
// src/Core/Dials.Players.cs. No game code: the offline tests and the stand-in player use the same list.
public static partial class Dials
{
    public static class Grapple
    {
        public static readonly Dial
            Allowed = Dial.Switch("Grapple players", true, "Hold another player with the grapple.").Kept("Grappling players", "Allowed"),
            Slack   = Dial.Rule("Line goes slack at", 2.5f, 1, 10, "m", "Closer than this, the line doesn't pull."),
            Pull    = Dial.Rule("Pull", 6, 0, 30, "m/s²", "How hard the line pulls, at most."),
            Fastest = Dial.Rule("Fastest", 8, 1, 30, "m/s", "The line doesn't pull anybody faster than this.");
    }
}
```

The code that uses it stays as it is. `const float Slack = 2.5f` goes, and `using static ShipCoop.Dials.Grapple;` at the top of the file lets `far <= Slack` go on working.

- **The key comes from the place:** `Dials.Grapple.Slack` is `grapple.slack`. The compiler makes sure that there is no second one.
- **One file per lane:** `Dials.Players.cs`, `Dials.Ship.cs`, `Dials.Damage.cs`, `Dials.Body.cs`, `Dials.Looks.cs`. Three sessions can then add dials without meeting in one file.
- **In the source, not in a settings file.** The usual value is what the code says. A tuned number becomes the usual one by changing that line, in a commit, and is then the same for everybody.

### The class

Built with V1: [`Core/Dial.cs`](../../src/Core/Dial.cs) has the dial, [`Core/Dials.cs`](../../src/Core/Dials.cs) the list and the text, [`test/DialTests.cs`](../../test/DialTests.cs) the group `dials`.

| | |
|---|---|
| **`Dial`** | `Dial.Switch`, `Crew`, `Rule`, `Look` declare one. After that, where it needs them: `.Kept(section, name)` for the settings file, `.Was(old key)`, `.By(step)`, `.Next()`, `.NextShip()` |
| **Read it** | Like a number. `.On` for a switch, `.Whole` for a number of things, `.Now` when two dials are compared |
| **`Dials`** | Ours. Each part of the mod adds its own in a file beside it: `public static partial class Dials { public static class Grapple { ... } }` |
| **`Dials.Pairs`** | A `DialPair` for each two or more that only fit together: a sentence, what has to hold, and which dials it is about. It stands beside the dials, so that nobody meets in one method |
| **`DialList`** | What `Dials.List` is: all of them sorted by key, `Turn`, `Reset`, `Wrong`, `Text`, `Load`, and in `Left` the lines that don't count here, each with its reason. It is made from any class with dials in it, so the tests can have an older and a newer list at once |
| **`Dials.Number`** | Goes up with every change |

**Not in V1, as nothing would use it:** that a guest can't turn one (V2, with the message), the file on the disk (V3).

`Wrong()` holds what can't go together, one sentence each: "The pull has to end after it began to fade." The pairs are in [section 9](#what-can-only-be-changed-together).

### Traps

| Trap | So |
|---|---|
| **A static list in each class isn't complete.** C# runs a class's static part at its first use. The menu and the message would miss the dials of every class that hasn't been needed yet, and two PCs could have different lists | All dials stand inside `Dials`, and `Find` goes through it once at the start |
| **`Dials` must not collect them in its own static part.** Whoever touches `Dials.Grapple` first would start `Dials`, which looks into a `Grapple` that is only half there, and gets nothing | `Rule`, `Look` and `Switch` are methods of `Dial`, and `All` is worked out when it is asked for |
| **`var x = Slack;`** is the dial and not the number | Write `float x = Slack`, and compare two dials by their `Now` |
| **In a text, `"pull " + Pull`** asks the dial for its text and not for its number | `ToString` gives the number, with a point |
| **An array can't be as long as a dial says** | The compiler refuses. Such a number stays a constant, and the dial may only go up to it |
| **Something was made with the old value:** a joint, a voice, a joint's spring | It keeps `Dials.Number` from when it was made. When that has changed, it is set up again. No events: nobody can forget to unsubscribe |
| **The second thread:** cutting and weights run there, and a value may change halfway | The work takes the numbers it needs along when it starts |
| **A clock that keeps its end:** "free at 12:05" doesn't follow the dial | It keeps when it began, and compares with the dial. If `freePlay.limb` goes from 15 to 5 while somebody is at 8, they die at once. That is what one expects |
| **The usual value of a parameter** has to be a real constant in C# | A second method without that parameter. In the drafts: `Courses.cs:273`, `282`, `Limp.cs:116` |
| **An "at most" with an "at least" behind it:** two to four limbs, and somebody turns "at most" to 1. `Random.Next(2, 1)` throws | At least is the smaller of the two |
| **A PC that is set to Turkish** makes a small `ı` without a dot from `Impacts`. Its keys would be others than everybody's | The keys are made without the PC's language |
| **A dial that isn't in the list.** One in the class of a feature, or two classes deep, works, and is missing in the menu and in the message | A test counts them in the source |
| **Ten small steps:** ten times 0.1 is 1.0000001 | `Turn` rounds to four places. So no dial has more |
| **A comma as the decimal point:** on many PCs `9.5` is written `9,5` | Files, clipboard and log always use the point. What is typed in the menu may have either |

Reading a dial is reading a field. Even 400 moving groups with ten dials each are 4,000 reads in a physics step: some hundredths of a millisecond (an estimate).

### What replaces what in R8

| The plan's draft | Here |
|---|---|
| `Rule.Switch("Cutters hurt players", "Allowed", true, ...)` | `Dial.Switch(...).Kept("Cutters hurt players", "Allowed")` |
| `Rule.Number("Grappling players", "StunSeconds", 3, 0, 10, ...)` | `Dial.Crew(...).Kept("Grappling players", "StunSeconds")` |
| `Core/HostRules.cs` | `Core/Dial.cs`, `Core/Dials*.cs` |
| `Level.Stun`, `Level.Harm` and six more | `Dials.Grapple.Stun`, `Dials.Cutters.Allowed` and so on. `LevelInfo` loses the eight fields |
| `Launch.Fastest`, `Leash.Strongest`, `LevelInfo.UsualSpeed` | the limits and the usual value of the two dials |

`Kept` names the place in the settings file. **Those names stay, so nobody loses their settings.** That file is only for Crew dials. BepInEx writes every setting into it, also one that nobody has touched. A better usual value in the next version would then never reach a player. So Rule and Look have [a file of their own](#values-that-stay), with only what was changed.

---

## 3. How a change gets to the guests

### The message

`Msg.Rules` keeps its number and gets a new body. It goes from the host to everybody, for certain and in order, and is about the session and not about a ship.

| | Bytes |
|---|---|
| A number made from all keys and limits of the list | 4 |
| How many follow | 2 |
| For each dial that isn't at its usual value: its place in the list, the value | 2 + 4 |

- **Always the whole set.** The guest sets everything to usual and then applies the list. A guest can't miss a step, and nothing has to be merged.
- **The first number** says whether both have the same list. Two real players always do, as the login compares the build. The stand-in player doesn't: it is a program of its own and reports the build that it is told. An old one would put values on the wrong dials. So it is refused, with "Build the tests again".
- **Small:** three changed values are 24 bytes. All of the list at once would be under 2 KB.
- **At most ten times a second,** also while somebody turns a wheel. The last one always goes out.
- **At once means when it arrives.** Between two PCs that is half the ping. Until then they have different values, so:

> **What one PC decides, it sends as a result. Nobody works it out again from a dial.**

That is the design of damage and netcode anyway. The places where it matters:

| Place | What has to be so |
|---|---|
| A throw | The message has the speed. The one who is thrown cuts it off at their own value, as today |
| A stump | `Wound.Across` on the shooter's PC decides by `cutters.shoulder`. `Wound.Stump` on the others asks the same again. **It must ask by the dial's lowest limit,** or a change in between leaves the arm on for one player |
| **What lasts carries its number.** A hole that was made 5 cm wide would be 8 cm wide for somebody who joins after a change. And bodies outlive the session: they lie in a file for the next shift, when the dials may stand elsewhere | One byte for how wide a hole is, in `Wound`, and in `Killed` for a stinger in the head, which sends no `Wound`. Also in `Body change`, `Bodies` and the file, as the dead can be hit again |
| How long a dying figure acts, how long its arms stay stretched | **Read when the host's message comes in,** and not when the death is shown. `Rules` and `Killed` both come from the host in order, so everybody reads the same. By the time it is shown there may be newer values |
| How many limbs a blast tears off | `Killed` has the list of joints already |
| Blood, bits, smoke | Each PC makes its own. A difference of a moment is not seen |

### While something is already going on

Somebody turns a dial while another player bleeds, or while bodies lie about. Most can change at once, as one PC works them out for its own player or its own picture. These need care, and a test in the step that brings them:

| Dial | What has to be so |
|---|---|
| `cutters.allowed`, `cutters.freePlay` switched off | **For new hits only.** What has begun goes on: bleeding, kit, name, bill, and in Free Play the 15 s. Otherwise somebody there is left without an arm for good, as kits do nothing |
| `bodies.kept` turned down | **Never a body whose player isn't back yet.** The dead see through its head until the report, some 9 s |
| `bodies.stiff`, `bodies.damp` | Don't just write the spring. It is worked out from the state of that joint: broken none, stretched by the air none yet, frozen times `bodies.frozenStiff`, moved by another PC off. Otherwise one turn of the wheel mends every broken neck. The draft keeps the springs in `Drives` in `LimpBodies`: change those, and the joint itself only on the PC that moves the body |
| `blame.seconds` turned up | Each PC remembers for as long as the dial's limit, 60 s. Otherwise there is nothing to find |
| All of `delay` | The timeline works its delay out anew (`Known = false` for each player). It falls only when it is 10 ms too long, so a small change would do nothing |
| All of `carry` | What is being guessed at right now goes on from where it is shown, as after a skip (`mAgain = mShows` in `Course`). Otherwise it jerks |
| `body.hipsDown`, `hipsUp`, `hipsSide`, `hipsRoll` turned down | They count at once, without easing: from 80 to 40 while somebody looks down, the hips turn 40° in one frame. One step of the wheel is fine, a loaded set can show. So the hips go there at `body.limitSpeed`, as they do for `busyLimit` |
| `body.fade`, `fadeFast`, `fadeTurn`, `handSpeed`, `handTurn`, `handFollow` | "Next": a fade, or a hand on its way, ends as it began |
| `steer.pushedOut`, `bodies.weight` | Given to a body once, when it is made or first followed. Set it again |

**For the movement, half a ping of difference between two PCs does no harm:** one side decides what is told, the other how it is shown.

### Who has what when

| | |
|---|---|
| **Joining,** early or late | The host sends the set right after the login, before `Level`, also when there is no ship yet |
| **Coming back** after a lost connection | The same. The faults of the past ("keeps the old rules") can't come back, as there is only one way |
| **While loading** | It counts at once. It is a number, not a change to the ship |
| **The host is gone,** and the guest stays on the ship | The host's values go on counting, as the rules do today |
| **Hosting, or the next ship of one's own** | One's own values count again, also those of an earlier evening. A guest's own never went away: `Own` beside `Now` |
| **The host's game crashes** | Their values are in the file since the last change, and count again when they host again |
| **Somebody else hosts next time** | Then that player's values count. Who wants to keep the first host's: "Copy changes" while still there, "Paste" on the own PC |

### Against nonsense

- **The host** can't set a value outside the limits, nor two that don't go together. Neither with the mouse nor by a file.
- **A guest** refuses a set for another list, one with a place that isn't in the list, the same place twice, a value outside its limits or one that is no number. It refuses the whole set before anything has changed, and the connection ends with a clear sentence, as with every broken message.
- **A guest who sends one** is refused by the message table: `Way.FromHost`.
- **Checks of other messages use a dial's limits, never its value.** A throw at 25 m/s that was on its way while the host went down to 10 is late, not broken. Refused as broken, it would end the connection.
- **Beyond the limits nothing is promised.** The tests try every formula at both ends of each dial.

### The protocol number

**One, for R8: 109,** the next free one as it came in (107 was planned). The bodies of `Rules` and `LevelInfo` change there.

R8 lands before N2 to N6, whose drafts have 102 to 106. The mod doesn't mind: the login only asks whether two numbers are equal. `tools\check.ps1` did mind, as it took the highest number in the history of `docs\network-messages.md` for today's. Since this branch it takes the last row. **So a new number goes in as the last row, also when it is lower than the one before it.**

**None for a new dial, another limit or another usual value.** The login compares the build number, so two different lists never meet. When the first author adds a rule to their own `Rules`, it becomes one line here.

### Recordings and comparing

Without the values, a number from a run says nothing. So they are written wherever somebody compares:

| Where | What |
|---|---|
| **The log** | One line at the start of each ship and at each change: `Values: 2 aren't as usual: grapple.pull 9 (6), tether.strength 140 (100)`, or `Values: all as usual`. The crew rules are in it too |
| **The F9 report** | The same line at its top. So "press F9" is enough to get somebody's values |
| **A recording** | A line with three columns, at the start and at each change: `312.4,values,grapple.pull=9;tether.strength=140`. Today's reader leaves out every line that hasn't ten columns ([Score.cs](../../test/Score.cs)), so old and new files stay readable |
| **`compare-recordings.ps1`** | One table for each stretch between two changes, with its values above it, and without the first 10 s, in which a new delay settles. **So two values can be compared in one ship,** which is worth a lot: two runs never play the same ship after the first cut ([why](ship-explosions.md)) |
| **`game-results.ps1`** | A run whose log doesn't say `Values: all as usual`, and that wasn't started with `-Values`, counts as failed. With `-Against`: when the `Values:` lines differ, it says so first and doesn't call a result better or worse |
| **Runs of the tests** | [Always with the usual values](#runs-and-recordings), whatever the player has changed. `run-local.ps1 -Values <file>` plays one with a set. The stand-in reads the same file, as it sends the set when it hosts |
| **The offline judge** (with N2: until then nothing in the judge is a dial) | `Tests.exe -values <file> judge` scores a set for the [timeline](#movement-on-one-timeline) in seconds, without the game. The targets only have to hold with the usual values |

---

## 4. The menu

### Where

**A fourth tab in F8: Session, Settings, Chat, Values.** One menu, one key, the same way of freeing the mouse. F7 stays the test list. The crew rules stay under Settings, and are also in the tab. **Two of the nine come to Settings only with V2:** the shock and the safe time after breaking free are in the settings file alone today.

Its code is a class of its own, `Ui/DevMenu.cs`, from the first day. `CoopMenu.cs` only gets the tab. An error in it closes the tab for this start of the game, and the rest of F8 goes on.

### How it looks

```
MANDATORY TEAM BUILDING                                               0.51.0 · F8 TO CLOSE
 SESSION     SETTINGS     CHAT     VALUES
 3 VALUES ARE CHANGED, SINCE 3 JANUARY.                          [ SHOW ]   [ RESET ALL ]
 [ search ______________ ]   [ ONLY CHANGED ]         Changes reach the others at once.

 CREW           |   Line goes slack at             2.5 m      ---|--------------
 GRAPPLE    1   | > Pull                             9 m/s²   --------|---------   usual 6
 TETHER         |   Fastest                          8 m/s    -----|------------
 THROW          |   ...
 BUMP           |
 CUTTERS        |
 WOUNDS     2   |--------------------------------------------------------------------------
 BODIES         | PULL   How hard the line pulls, at most.
 ...            | 0 to 30 m/s², usual 6.   Rule.   Counts at once.   grapple.pull
                | [ RESET THIS ]   [ RESET GRAPPLE ]
                | [ COPY CHANGES ]   [ PASTE ]   [ SAVE ]   [ LOAD ]
```

- **The line at the top is on every tab of F8,** and only there while something is changed. "Show" opens the tab with "Only changed" on. For a guest it says "THE HOST HAS CHANGED 3 VALUES", without "Reset all".
- **The tab is about 1,000 wide,** where the others have 580. There are some 30 groups: as lines above the values they would take the place of five rows. As a column at the left, 28 high each, they all fit, with about 17 values beside them.
- **One line for each value,** 34 high, not the 100 of today's slider with its text. Longer groups have pages. Today's menu gets smaller when it is too long, and with 40 rows nobody could read it.
- **A click chooses a row,** and what it does stands at the bottom. The mouse over a row only shows its text for that moment. If the row under the mouse were the chosen one, "Reset this" would hit another: the mouse crosses other rows on its way to the button.
- **Search** looks in names, keys and explanations, over all groups. It follows while somebody types. Today's menu isn't built again as long as a field has the keyboard (`!mSheet.Typing`), so the tab needs a rule of its own: the list is built again, the field stays.
- **Changed values** have a mark in front *and* the usual value behind, so not only a colour. Each group shows how many it has.
- **Changing:** drag, or the wheel or the arrow keys for one step, or click the number and type. A drag counts when the mouse lets go, as today. **What is typed counts at Enter,** and Esc drops it. A field of today's `Sheet` sets its value at every key: on the way to 12 everybody would get 1.
- **A value that is refused** says why in the bottom line, and stays.
- **Reset all** puts all Rule and Look values back, for everybody at once, and first saves the set as `before the reset`. So it can be undone and needs no second question. **The crew rules stay:** they are a choice of the crew and not something being tried. They have "Reset crew", and don't count in "3 changed". Otherwise a crew without friendly fire would read "1 changed value" for ever.
- **What counts later** says so: "Counts for the next body."
- **For a guest** everything is there and grey, under "Set by the host. Shown as they are now." Search and copying work for them too. If they have changed values of their own, one line says: "Your own 2 changed values wait until you host."
- **The look** is that of [R17](sound-and-ui.md#in-which-order-to-build-it): the menu's font Rajdhani, amber `#E7BA29`, square boxes. Until R17a it is the look that F8 has today. The rows stay our own, also after R17d: the game's option rows are made for ten settings, not for 200. So this tab is for the mouse and not for a gamepad.
- **Sounds from V3 on,** as the tab draws its own rows: `sfx_ui_hud_btn_over`, `sfx_ui_hud_btn_select`, `sfx_ui_hud_btn_slider` for each step, and `sfx_HAB_interaction_blocked` for a value that is refused.
- **Built again only when something has changed.** Today's `MenuState` puts every value into a text in each frame. With this list that would be costly: `Dials.Number` says the same.

### How it came out

What V3 does otherwise than this page planned:

- **What the tab shows is in `Core/DialPage.cs`,** without the game: the groups, the search, the pages, the sentences. `Ui/DevMenu.cs` draws it. The file on the disk and the sets are in `Core/SavedValues.cs`, with the warning for limited lives.
- **The file is written half a second after the last change,** and when the game closes, not at each step of the wheel.
- **Save and load are one page, "Sets",** in the place of the rows. `COPY`, `PASTE` and `SETS` stand at the right of the two resets.
- **"Don't count any more" stands at the end of the groups,** only when there is something in it. "Forget these" empties it when nothing is changed, as "Reset all" doesn't show then.
- **The notice at the start waits for the main menu.** The game takes about 40 s to get there, and a notice stays 20 s.
- **A guest's notice** is an ordinary message in the middle of the screen. The one on the helmet display comes with R17.
- **Whether something is a test** decides `TestRun.Asked`. A test has no file at all: `Coop.Values` is null, unless the test gives it a folder of its own.

### Values that stay

The owner's answer 2: what is changed stays after the game is closed, until it is reset.

- **One file on each PC,** `BepInEx\ShipCoop\values.txt`, with only what isn't as usual. It is written after each change, beside the old one and then swapped, as the kept pay is (`KeptPay.cs:126`). When nothing is changed there is no file.
- **It counts when this PC hosts, and when its player is alone.** For a guest the host's count, and their own file isn't touched.
- **At the start of the game** a notice at the main menu, once: "3 values are changed, since 3 January. F8 shows them." That is `Tell`, which already works there. The line at the top of F8 stays for as long as it is so.

What comes with that:

| Trap | So |
|---|---|
| **An older version wrote the file, and a value is gone since** | It doesn't count. **Its line stays in the file as it is,** and the tab shows it under "Don't count any more". On this PC versions come and go, and an evening with another build must not cost the owner what they had found |
| **It has another name now** | The dial knows its old key: `.Was("grapple.loose")` |
| **It is measured in something else now.** 25 was centimetres and would now be metres | The unit stands in the line. With another one it doesn't count. A dial that gets another *meaning* gets another key |
| **The usual value has changed since,** from 6 to 8, and the owner has 9 | The 9 stays, as decided. The row says "Usual was 6, is now 8", and the notice at the start names it. If their 9 has become the usual one, it is no change any more and leaves the list by itself |
| **The limits have changed since,** and it is outside now | The usual one counts, and *not* the nearest limit: nobody chose that. The line stays and says why: "28 m/s² doesn't fit any more: 0 to 20" |
| **Two that no longer go together,** as the usual value of one has moved. Each alone is inside its limits | `Wrong()` is asked after everything is read. The changed ones of that pair go back to usual, and are named. All pairs hold with the usual values, so this always comes to an end |
| **The file can't be read** | All as usual. The file is renamed to `values-unreadable.txt`, and a notice says so. Never an error at the start |
| **A value freezes the game or ends it, and does so again at every start** | At the main menu there is no ship, no player and no body, so nothing there may ask a Rule or a Look. One can always start, press F8 and reset. V3 tries that with every value at its limit. Deleting the file does the same |
| **The tab itself has an error,** and one can't get at the values | The line with "Reset all" is in `CoopMenu.cs` and not in `DevMenu.cs`, and the plain F8 window has it too |
| **Somebody finds a fault that is only their value from last week** | The notice at the start, the line in F8, the log and the F9 report. The test list (F7) says it at its top, as its questions are about the usual values |
| **A career with limited lives** | [Its own warning](#limited-lives) |

"Don't count any more" is only a list. "Reset all" empties it, and so does changing that value.

### Runs and recordings

**A run always starts from the usual values.** Today it doesn't quite: `AutoTest.RunAll` sets the port, the code and the connection for itself (`AutoTest.cs:288-293`), but takes the nine crew rules as the player has them. With friendly fire off in the owner's settings, the part about cutters doesn't fail: it says SKIP (`HazardTest.cs:269`), as do tethering and throwing with theirs off (`346`, `400`). `game-results.ps1` lists that, but the run counts as made.

- **Whether it is a run is known before anything counts:** `autotest.txt` is there (`Plugin.cs:122`). Then `Own` is the usual value for every dial, the crew rules included. `values.txt` and the nine settings aren't read.
- **A run writes neither file,** also when it turns values itself. For the settings that is so today (`SaveOnConfigSet = false`).
- **Other values only on purpose:** `run-local.ps1 -Values <file>` puts the set into the plan of that one run. Never through `values.txt`, which a killed run would leave behind.
- **Runs without a plan** (`-Role close`: Y and Z) only open the main menu, where no value counts.
- **It proves it itself:** the log says `Values: all as usual` at each ship, and `game-results.ps1` fails a run that doesn't. `run-local.ps1` compares both files before and after, as it does the saves.
- **All of this comes with V2, before a value can stay.** V3 must not land without it.

**A recording that somebody makes by hand** (`RecordMovement`) takes the values as they are, as that may be just what is being tried. It says so as it begins, "Recording with 3 changed values", and has them in its first line. `compare-recordings.ps1` never puts two stretches with different values in one table. That line is in V2 too: a recording without it couldn't be told from one with the usual values.

### Limited lives

The owner's answer 6: allowed, with a warning. "Limited" has 30 lives for the whole career, "No Revival" one, and the last death deletes the career. As changed values stay, it isn't enough to warn while somebody turns one.

| When | What |
|---|---|
| **Such a career is opened** and a Rule value is still changed | In the Hab, before a shift can begin: "3 values are changed, since 3 January. With limited lives this can end your career. F8 resets them." Each time it is opened |
| **Somebody turns a Rule value** in such a career | The line "THIS CAN END A CAREER" in the tab, white on the game's red `#FF6C6C`, with `icon_hazard_warning` |
| **A guest with such a career** joins a host with changed values, or the host changes the first one while they are there | The same notice on the guest's PC, once: "The host has changed 3 values. With limited lives this can end your career." **It is the guest's own career that ends,** and the host doesn't know what kind it is |
| **Only Look values are changed** | No warning. They can't kill |

Each PC asks its own career: `PlayerProfile.DifficultyMode.LimitedLives`. Both names exist in the game (`TeamCount.cs:29` reads the first already). Whether it is also true for "No Revival" has to be looked up in V3, or else `NumLives` is asked. The damage page has a [warning of the same kind](damage-and-death.md#crew-rules-and-settings) for friendly fire: with both, one notice says both.

### Sets: save, load, copy

A set is the same text as `values.txt`, in a file with a name or on the clipboard:

```
ShipCoop values, 0.51.0 (6ef293eb), 2027-01-03 20:15
grapple.pull = 9 m/s², usual 6
bodies.stiff = 30 Nm, usual 20
```

- **Copy changes** puts it on the clipboard: the owner pastes it into the chat with us.
- **Paste** takes one the other way. We can send the owner a set to try.
- **Files** lie in `BepInEx\ShipCoop\values\<name>.txt`. The name is typed; signs that Windows doesn't allow are left out.
- **Loading** sets everything to usual and then what the set has, all at once. It is read just like `values.txt`, with the same traps, and what doesn't count is named. **It then stays like any other change.** What was changed before is saved as `before the reset` first.
- **A set from another version works,** with a line that says so.
- **No crew rules in a set.** A set of ours would otherwise change the owner's friendly fire. The log and the report name them.

### Who sees what

| | |
|---|---|
| **Everybody** | The tab, always. There is no switch for it in the settings file. While it is closed it costs nothing: the list is made once, at the start |
| **Nothing is changed** | No line, no notice, no file |
| **The host, or somebody alone, with changed values** | The notice at the start, the line at the top of F8, and "3 changed values" in the pause menu, [under the money](co-op-menu.md#the-crews-line-in-the-pause-menu) |
| **A guest** | One notice on joining, "3 SITE VALUES CHANGED", on the helmet display like our other notices: PrintChar21, dark on filled amber. And the pause menu says "3 changed values" for as long as that is so. Otherwise somebody reports a fault that is only a slider |
| **Crew rules** | Are announced one by one, as today. Dev values aren't: somebody who tunes would fill the screen |

### Pinned values, later

In a ship the open menu takes the mouse and the controls, so one changes, closes and tries. For the *feel* of something that is slow. So as an extra, up to five values can be pinned: a small list at the right edge of the helmet display, in the middle, where nothing else is, while playing, with one key to choose and two to turn. Which keys the game leaves free has to be looked up first.

---

## 5. The steps

The damage and netcode work starts in stage 3, after R7. So the list has to be there right after R7, and the class a little before.

| Step | What | Files | Size | Waits for |
|---|---|---|---|---|
| **V1**, built | `Dial`, `Dials`, the text there and back with [everything that can be wrong with an old one](#values-that-stay), `Wrong`. Nothing uses it yet | new `Core/Dial.cs`, `Core/Dials.cs`, `test/DialTests.cs` | S | R5's second commit, which makes `Core/`. Can run beside R5 to R7 |
| **V2 = R8**, built | The nine crew rules as dials, the new body of `Rules`, `LevelInfo` without them, settings file, F8's Settings from the list, notices. **[Runs start from the usual values](#runs-and-recordings),** and the `Values:` line stands in the log, the report and each recording | `Protocol.cs`, `Plugin.cs`, `CoopMenu.cs`, `App/ShipFlow.cs`, `Catching.cs`, `Tethering.cs`, `Harm.cs`, `AutoTest.cs`, `Recording.cs`, `FakePeer.cs`, `run-local.ps1`, `game-results.ps1` | M | R7 and its run G2. **Protocol 109** |
| **V3**, built | Two commits. **a:** the tab, status line, the guests' notice. Values are gone after a restart. **b:** `values.txt`, the line at the top of F8 with "Reset all", the notice at the start, the warning for limited lives, sets and clipboard. **From R8's review:** `Reset` and `Load` must not touch `Now` while a host's values count, and a guest who loads a ship of their own while still connected has to get their own values there | new `Ui/DevMenu.cs`, `Core/Saved.cs`; `Ui.cs` (a narrow row, pages, a column for the groups, a field that counts at Enter), a few lines in `CoopMenu.cs`, `Plugin.cs`, `Checklist.cs` | M, then S | V2 |
| **V4**, built | Comparing by values, `-Values` for the runs | `Score.cs`, `compare-recordings.ps1`, `run-local.ps1`, `game-run.ps1`, `game-results.ps1`, `FakePeer.cs` | S | V2 |
| **V5**, built | Today's numbers become dials: grapple, tether, throw, bump in one commit each. Then tool sounds, jets and gas, pings, strained lines, "level me" | the files in the list | S each | V2. Before R13, which moves this code |
| **V6** | Pinned values | `Ui/DevMenu.cs` | S | V3, and only if the owner misses it |

- **V2 to V5 come first in the lane "App and looks",** before R9. Meanwhile the ship lane does R15, which only moves code. N2 then finds everything ready: its delay and its steering can be tuned from its first run on.
- **Everything new brings its own dials,** in the branch that brings the code: N2 to N6 and R14 to B11 by the list below. There is no step "make the damage tuneable".
- **From V1 on, new code brings its numbers as dials,** also before V2: they stand at their usual value until there is a menu.
- **Not before R4.** The pages for R5 to R7 name today's `Rules`, `MyRules` and `Level.Stun`. Changing those now would make three checked pages wrong.
- **What today's movement has isn't worth a dial:** N2 takes that code out ([list](#todays-movement-goes-with-n2-to-n5)).

### What proves it

| Step | Offline | In the game |
|---|---|---|
| **V1** | Group `dials`. Every dial: a name, a sentence, the usual value inside the limits. All pairs hold as usual. Text there and back, also on a PC set to German. A refused value changes nothing. **A file of an older version, one test for each trap:** an unknown key, an old name, another unit, another usual value, a value outside the limits, a pair that no longer fits, half a file. What doesn't count is named, its line is still there after the next writing, and the rest counts |
| **V2** | Every setting of the old file still counts, by a list written down *before* the change. A set there and back. Each kind of nonsense is refused and leaves everything as it was. Two real sessions over `Rough`: the host turns dials a hundred times while somebody joins, leaves and comes back, and at the end both have the same. A guest can't turn one. After leaving, their own count again. Both ends of every limit through `PullAt`, `SpeedAt`, `Struggle`: always a number. Started as a run, everything is as usual, whatever both files say | With the stand-in as host: it changes the tether's strength from 100 to 200%, and the pull **as measured on the player** doubles within half a second. A guest who joins after the change has it from the first pull. **A run with friendly fire off in the settings and a `values.txt` in the folder:** its log says all as usual, nothing in it says SKIP that didn't before, and both files are the same afterwards, byte for byte |
| **V3** | Search. What the menu shows for a guest, for the host and for somebody alone, as far as it needs no game. When it warns: limited lives or not, Rule or Look, host or guest | The run for the F8 menu (`UiTest.cs`), with the new tab: pictures of a long group, a search, a changed value, a guest. Drag, type, reset. The stand-in gets the set and says how many. **Three starts,** which need a flag in the plan that lets this one run read a `values.txt` of its own: changed values are still there and the notice says how many. After "Reset all" they are gone and so is the file. With every value at its highest, then at its lowest, the main menu opens and F8 resets. A career with limited lives, with a changed value: the notice comes in the Hab |
| **V4** | Two made-up recordings with a change in the middle give two tables. An old recording can still be read | One recording with a change, compared. One run with `-Values` says so in its log |
| **V5** | The tests of each formula, unchanged | The run that covers it, before and after, with the usual values: the same figures |

As always here: break it on purpose and see the test fail. Five breaks to try: the host sends only the last change, the guest doesn't go back to usual first, `All` isn't sorted, a run reads `values.txt`, and a value outside its limits is moved to the nearest one.

---

## 6. What other pages have to say then

| Page | Change |
|---|---|
| [Refactor plan](refactor-plan.md#host-rules-one-table), "Host rules: one table" and step 8 | Points here |
| [Build order](../build-order.md) | V1 beside R5 to R7. V2 to V5 at the head of the lane "App and looks" |
| [R5](refactor-steps/R5-message-table.md) | Nothing to do there. The line for `Rules` is already about the session. V2 changes its body, and the line `"needs Level != null"` falls away |
| [R7](refactor-steps/R7-following.md) | `MyRules` and `SetRules` go with V2, as the page says |
| [Netcode pages](netcode/README.md) | In the drafts, `const` becomes a dial where the list below has one. The rest stays. What came of this page is in N4 and its draft (2026-12-24, commit `dc78a37`): two numbers in place of one `PullSum.Fresh`, and `Judge.Least`, which did nothing, is gone |
| [Player body](player-body.md) | **`BodyFeel` stays the object that a step is given,** and is filled from `Dials.Body` when `Dials.Number` has changed. Tests and the trial make their own with other numbers. The limits stand in the dial only. `HandSpeed`, `HandTurn` and `Follow` move there from `BodyMotion.cs` first, and the hips get their easing. The tests get each formula at both ends of its dials: two of the limits here would have been found by that |
| [Damage and death](damage-and-death.md) | "A number with a star is a dial." What came of this page is written in there (2026-12-24, commit `7a27f42`): [the bytes](#the-message), [what holds while something is going on](#while-something-is-already-going-on), up to 16 bodies in a list, two more stars. So are the gore levels that change only the looks (commit `52cb348`) |
| [Sound and interface](sound-and-ui.md) | The line in the pause menu says how many values are changed. R17d: this tab keeps its own rows |
| `AGENTS.md` | "A number that somebody could want to tune is a dial in `Dials`, not a constant." |
| [Runs in the game](../game-tests.md) | With V2: every run starts from the usual values, and what `-Values` does |
| `README.md`, `START HERE.txt` for friends | With V3: what the tab is, that changes stay until "Reset all", and that deleting `BepInEx\ShipCoop\values.txt` does the same |

Tests that set today's rules by hand have to follow in V2: `HazardTest` (`Level.LaunchSpeed`, `Level.TetherStrength`), `UiTest` (the two sliders), `AutoTest` (`BumpPlayers`, `HarmPlayers`).

---

## 7. Risks

| Risk | Answer |
|---|---|
| Somebody plays a career with a deadly value, maybe one from last week | Limits, the notice at the start, and [a warning when the career is opened](#limited-lives) |
| A fault is reported that is only a slider | The pause menu, F8, the log and the report say it. As values stay now, this will happen more often: whoever reads a report looks at its first line first |
| 200 values and nobody finds the right one | Groups in the words of a player, search, one sentence each |
| **A text that names a number:** the report after a lost limb said "within 15 seconds", which follows from the bleeding | A text takes the number from the dial, or has none. This one has none any more |
| Tuning takes the place of a decision. As values stay, the owner may play for weeks with numbers that nobody else has, and we test others | A good value goes into the source with the next version, and then leaves the owner's list by itself. **At each version we ask the owner for "Copy changes"** |
| The tuned set only fits one connection | Try it with `Rough` on Wifi and Far before it becomes usual |

**Looked at and not taken:** BepInEx has a well-known extra menu for settings. It would need another DLL from outside, shows only settings files, and knows neither guests nor limits between values.

---

## 8. What the owner decided

All on 2026-12-24. Answers 1 to 6 are also in [Goals and decisions](../../../docs/goals.md#decisions-2026-12-24). Answers 1 and 2 went against this page's suggestions. 7 and 8 were this page's own choices, and the owner confirmed them.

| | Question | Answer | Where |
|---|---|---|---|
| 1 | How is the dev menu switched on? | **It is always there,** in F8, for everybody. Only the host can change, guests look | [Who sees what](#who-sees-what) |
| 2 | Do changed values stay after the game is closed? | **Yes, until they are reset** | [Values that stay](#values-that-stay) |
| 3 | Do the others see that something is changed? | One notice as they join, and a small line, "3 changed values" | [Who sees what](#who-sees-what) |
| 4 | What stays each player's own? | Volumes, keys, gore, level me. Gore changes only the looks | [Gore](#gore-stays-with-each-player) |
| 5 | Numbers of the game itself? | Later, one at a time | – |
| 6 | In a career with limited lives? | Allowed, with a warning | [Limited lives](#limited-lives) |
| 7 | Do changed values also count when somebody plays alone, not only when they host? | Yes | [Values that stay](#values-that-stay) |
| 8 | Does "Reset all" reset the crew rules too? | No, they stay as they are. So they don't count in "3 changed values" either | [The menu](#4-the-menu) |

**One more was settled that day without the owner,** who wasn't asked: a value that no longer fits its limits goes back to usual, and not to the nearest limit ([why](#values-that-stay)). The planning session accepted it as designed.

---

## 9. The values

**R** rule, **L** look, **C** crew rule. "next" counts for the next one (body, wound, drop), everything else at once. **Limits are proposals.** A limit with **!** is a border of the code: beyond it something breaks, or was never tried.

Most of the numbers come from us guessing well. Where a page gives a reason for a number, the page named above the table has it.

### Crew rules

In F8 for everybody, kept in the settings file. `Plugin.cs:57-65`. `grapple.stun` and `grapple.safe` are only in the file until V2.

| Dial | Usual | Limits | | What |
|---|---|---|---|---|
| `grapple.allowed` | on | | C | Players can grapple each other |
| `grapple.stun` | 3 s | 0 to 10 | C | The shock after somebody breaks free |
| `grapple.safe` | 3 s | 0 to 10 | C | Nobody can grapple them again for this long. The code makes it 0.5 at least |
| `throw.allowed` | on | | C | Players can throw and push each other |
| `throw.speed` | 10 m/s | 0 to 30 ! | C | A fully charged push. Checked in `Launch.From` |
| `tether.allowed` | on | | C | Players can tether each other |
| `tether.strength` | 100% | 0 to 200 | C | How hard a tether pulls |
| `cutters.allowed` | on | | C | Friendly fire |
| `bump.allowed` | on | | C | Players bounce off each other |
| `cutters.freePlay` | on | | C | Cutters kill in Free Play. New with B9 |

### Grapple, tether, throw

V5. `Catching.cs`, `Tethering.cs`, `Changes.cs`. R13 joins the two pulls. Until then they are two sets.

| Dial | Usual | Limits | | What | Today |
|---|---|---|---|---|---|
| `grapple.slack` | 2.5 m | 1 to 9 ! | R | Closer than this, the line doesn't pull | `Catching.cs:19` |
| `grapple.pull` | 6 m/s² | 0 to 30 | R | How hard it pulls, at most | 19 |
| `grapple.fastest` | 8 m/s | 1 to 30 | R | It pulls nobody faster | 19 |
| `grapple.eager` | 1.5 | 0.2 to 5 | R | The speed it wants, in m/s for each metre too far | 313, bare |
| `grapple.aim` | 45 cm | 10 to 150 | R | How near the aim has to pass | 20 |
| `grapple.gap` | 4 s | 1 to 9 ! | R | A gap in the connection this long doesn't end a hold. The connection itself ends at 10 | 22 |
| `grapple.reach` | 125% | 100 to 300 | R | The line tears at this much of the tool's reach, as the game has no limit of its own | 239, bare |
| `grapple.tapsSlow` | 2 per s | 1 to 5 | R | Slower tapping doesn't free anybody | `Changes.cs:374` |
| `grapple.tapsFast` | 8 per s | 3 to 15 | R | Faster doesn't help more | 374 |
| `grapple.freeSlow` | 6 s | 1 to 30 | R | Free after this long at the slowest. In the code 1/6 per second | 375 |
| `grapple.freeFast` | 2 s | 0.5 to 20 | R | and at the fastest | 375 |
| `grapple.drain` | 5% per s | 0 to 50 | R | What is lost without tapping | 375 |
| `tether.slack` | 1.5 m | 0.5 to 10 | R | | 285 |
| `tether.pull` | 6 m/s² | 0 to 30 | R | Times the strength | 285 |
| `tether.fastest` | 8 m/s | 1 to 30 | R | Times the strength | 285 |
| `tether.eager` | 1.5 | 0.2 to 5 | R | | 291, bare |
| `tether.longest` | 80 m | 10 to 200 | R | Further apart, it lets go | `Tethering.cs:21` |
| `tether.aim` | 50 cm | 10 to 150 | R | | 22 |
| `throw.tap` | 50% | 0 to 100 | R | How fast a push goes that isn't charged | `Changes.cs:256` |
| `throw.cone` | 20° | 5 to 60 | R | How far off straight ahead a push still catches somebody. Before V5 the cosine 0.94, which is 19.95° | `Catching.cs:166` |
| `throw.loose` | 1 s | 0 to 5 | R | Lines don't pull somebody who was just thrown | 208, bare |
| `hands.aim` | 35 cm | 5 to 100 | R | How near the view has to pass a player for a hand to go to them. The reach is the game's own: 1 m from the eyes to the suit (`Default_GrabAsset`) | `Dials.Hands.cs` |
| `hands.arm` | 0.8 m | 0.5 to 1.5 | R | No nearer than this to the holder's eyes is the spot that is held | the same |
| `hands.stiff` | 16 per s² | 2 to 60 | R | How hard an arm pulls for each metre that the spot is away from the hand. Each of the two feels half | the same |
| `hands.play` | 8 cm | 0 to 30 | R | So far from the hand the spot can be before the arm pulls. It hides small differences between the PCs | the same |
| `hands.pull` | 10 m/s² | 1 to 30 | R | How hard it pulls at each of the two, at most | the same |
| `hands.slips` | 1 m | 0.2 to 5 | R | So much further away than the hand reaches, it lets go | the same |

Holding by hand has no rule of its own: `grapple.allowed`, `grapple.safe`, `grapple.gap` and the taps count for it too, and `throw.allowed` and `throw.speed` for a push or throw.

### Bumping

V5. `Bumping.cs:13-18`.

| Dial | Usual | Limits | | What |
|---|---|---|---|---|
| `bump.wide` | 30 cm | 10 to 60 | R | How thick a player is |
| `bump.tall` | 1.2 m | 0.5 to 2 | R | From the eyes down |
| `bump.clear` | 15 cm | 0 to 100 | R | So far apart first, before they can bump |
| `bump.share` | 60% | 0 to 100 | R | How much of the speed towards each other one gives up |
| `bump.hardest` | 6 m/s | 1 to 15 | R | and at most |
| `bump.stop` | 40 m/s² | 5 to 100 | R | How hard, at the hit |
| `bump.push` | 10 m/s² | 0 to 50 | R | How hard, for as long as they touch |
| `bump.part` | 1 m/s | 0 to 5 | R | How fast they move apart again |
| `bump.deep` | 20 cm | 5 to 50 | R | So deep into each other for `bump.patience`: let them through |
| `bump.patience` | 1.5 s | 0.2 to 10 | R | |

### Cutters on players, and wounds

`Hits.cs:15-22` today, and D1 to D3, D20 of [Damage and death](damage-and-death.md). With N6a, B9 and B10.

| Dial | Usual | Limits | | What |
|---|---|---|---|---|
| `cutters.radius` | 20 cm | 5 to 40 | R | How near a beam has to pass. Today only: goes with N6a |
| `cutters.sting` | 5 health | 0 to 50 | R | The stinger, each time. Today only: goes with B9 |
| `cutters.saw` | 15 health | 0 to 100 | R | The splitsaw. Today only: goes with B10 |
| `cutters.burn` | 1 s | 0.2 to 5 | R | So long on one spot until the stinger burns through. What the beam has left cools as fast. Much shorter, and a beam that sweeps across a helmet would kill |
| `cutters.near` | 15 cm | 2 to 50 | R | So far the beam may wander, and it is still the same spot. Two open holes are at least this far apart |
| `cutters.through` | 60% | 20 to 100 | R | How near to a limb's middle a sweep has to pass, of its radius. **More makes it easier:** at 100 any touch counts |
| `cutters.shoulder` | 8 cm | 8 ! to 20 | R | Nearer to the joint is deadly. Less than 8 would cut into the trunk |
| `cutters.hip` | 10 cm | 10 ! to 25 | R | The same |
| `cutters.slant` | 45° | 0 to 45 ! | R | How slanted a limb can be cut |
| `wounds.hole` | 5 cm | 1 ! to 8 | R, next | How wide a hole is. A forearm is about 11 cm thick. Tried: 5 and 6. Lasts, so it has its byte. The draft takes the radius, so half |
| `wounds.holeCost` | 25 health | 0 to 90 | R, next | What a hole costs at once. With the game's 2.5 per second, once the 15 s of air are gone, it decides how long one lives: 25 is 45 s, 0 is 55 s |
| `wounds.bleed` | 4 health per s | 1 to 30 | R | An open stump, from the first moment. With 15 s of air, 4 is 21 s. Not 0: without hands and with air a player could neither die nor press anything but the kiosk |
| `wounds.newLimb` | $100,000 | 0 to 1,000,000 | R | A new limb from the kiosk. Whoever cut the old one off pays, else the one who lost it. A clone is 150,000 |
| `wounds.sale` | 2 s | 1 to 10 | L | So long the kiosk's line waits for the host. Without an answer one can press it again |
| `wounds.nudge` | 0.1 m/s | 0 to 2 | R | What a hole gives a living player, along the beam. The hit is meant to feel weak |
| `wounds.push` | 10 Ns | 0 to 100 | R | What a hole gives a dead body, where the beam goes in. Also the one in the head that kills |
| `wounds.pushMost` | 1 m/s | 0 to 10 | R | The limb that is hit starts no faster. Without it a forearm would get 2.5 |
| `wounds.airHole` | 0.7 m/s² | 0 to 10 | R | What the air out of a hole gives a player or a corpse at first. It ends with the air: 4.5 m/s in all, which is this times the seconds times 3/7. The suit's own thrust is 1.75, so from there on one can't steer against it at first |
| `wounds.airStump` | 1.2 m/s² | 0 to 10 | R | The same for a stump, or a half: 7.7 m/s in all |
| `wounds.airMost` | 1.6 m/s² | 0 to 10 | R | All wounds together. One alone is never held back, or turning it up would change nothing |
| `wounds.airLasts` | 15 s | 0.5 to 120 | R | How long a torn suit blows, and pushes, and how long one can breathe. A hole in Free Play closes before (`wounds.holeCloses`), and a dead body blows only while it bleeds (`blood.dropsAfter`). Turned while a wound is open, it counts for what is left, and an empty suit stays empty |
| `wounds.holeCloses` | 30 s | 1 to 300 | L | In Free Play a hole costs nothing, and closes. Its air ends then |
| `wounds.edge` | 1 s | 0 to 10 | L, next | The glowing edge of a cut |
| `wounds.apart` | 0.5 m/s | 0 to 5 | R, next | How fast halves and limbs part |
| `wounds.claim` | 2 s | 1 to 10 | L | No answer from the host: the figure is whole again. Below 1 s that comes while the answer is on its way |
| `wounds.safe` | 5 s | 0 to 30 | R | Nobody can be hurt for this long after coming back |
| `freePlay.view` | 3 s | 1 to 10 | R | The short death (decided: 3) |
| `freePlay.limb` | 15 s | 1 to 60 | R | A lost limb in Free Play (decided: 15) |

### Who is named

R14. The design has 10 s in seven places. One dial does, until somebody wants two of them apart.

| Dial | Usual | Limits | | What |
|---|---|---|---|---|
| `blame.seconds` | 10 s | 1 to 60 | R | So long after a throw, a cut in the ship, a blast or letting go it is still their doing. Not for holes and stumps: there the name stays until the wound is patched and there is air again. Today `Hits.cs:22` |
| `blame.air` | 3 s | 0 to 20 | R | An impact so soon after being pulled counts as decompression |

### Blasts and the ways to die

R14, B8, B10. The case is in brackets.

| Dial | Usual | Limits | | What |
|---|---|---|---|---|
| `deaths.debrisFrom` | 3 m/s | 1 to 8.5 | L | After a blast or a throw, bits of suit fly from this speed on (D10). From 8.5 on a hit costs health, and then they do anyway |
| `deaths.bloodFrom` | 5 m/s | 1 to 20 | L | and blood. Above 10 it changes nothing, unless `deaths.bloodHealth` is raised |
| `deaths.bloodHealth` | 12 health | 0 to 100 | L | An ordinary impact shows blood from this much on (D13) |
| `deaths.blastPush` | 4 m/s | 0 to 20 | R, next | What a blast gives a body right beside it (D10) |
| `deaths.chargePush` | 10 m/s | 0 to 30 | R, next | The same from a demolition charge |
| `deaths.reactorPush` | 8 m/s | 0 to 30 | R, next | The same from the reactor (D11) |
| `deaths.pushReach` | 2 | 1 to 4 | R, next | So far, in radii of the blast, until the push is nothing |
| `deaths.tearBlast` | 50 health | 0 to 100 | R | A blast tears limbs off from this strength on, also of survivors and the dead (D10) |
| `deaths.tearWithin` | 50% | 0 to 100 | R | Limbs come off within this much of the radius (D10) |
| `deaths.tearMost` | 3 | 0 to 10 ! | R | at most, and at least one. There are ten joints |
| `deaths.survivorLoses` | 50% | 0 to 100 | R | The chance that somebody who lives through it loses one |
| `deaths.reactorGone` | 0 m | 0 to 10 | R | So near to the reactor nothing is left (D11). 0: a burnt body always is |
| `deaths.reactorBits` | 6 | 0 to 30 | L | burning bits of suit |
| `deaths.reactorTear` | 6 | 0 to 10 ! | R | From there to 10 m, limbs torn off at most. At least 4 in the design |
| `deaths.cramps` | 4 s | 0 to 15 | R | Whoever died from current cramps for so long ([how](damage-and-death.md#17-how-the-dead-look)). 0: limp at once |
| `deaths.tense` | 0.6 s | 0.1 to 2 | R, next | So long the joints lock before they let go |
| `deaths.trembles` | 5° | 0 to 20 | R | How much they tremble meanwhile, to all sides |
| `deaths.pulls` | 100% | 0 to 150 | R, next | How far a cramp bends arms, legs, back and neck |
| `deaths.joints` | 3 | 0 to 10 ! | R, next | Broken joints at most, and at least one (D13) |
| `deaths.breaks` | 4° per m/s | 0 to 15 | R, next | A blow bends a joint so far past what it can do, on top of 20° at 8.5 m/s |
| `deaths.breaksMost` | 70° | 0 to 120 | R, next | and at most so far |
| `deaths.breaksHold` | 40% | 0 to 100 | R, next | How strongly it stays there, next to the suit's own stiffness. 0: it dangles |
| `deaths.crushHard` | 20 times | 2 to 100 | R, next | So many times the least push that kills leaves the most of it on a suit, and the least of that the least. In between it grows evenly (D14) |
| `deaths.crushAir` | 6 s | 0 to 30 | R | So long air shoots out of it |
| `deaths.fire` | 3 s | 0 to 6 | R, next | How long it acts before it goes limp (D4) |
| `deaths.current` | 2.5 s | 0 to 6 | R, next | (D5) |
| `deaths.choke` | 4 s | 0 to 6 | R, next | (D7, D8) |
| `deaths.twitch` | 4 s | 0 to 30 | R, next | It twitches on (D5) |
| `deaths.shatter` | 5 m/s | 1 to 30 | R | A blow that breaks a frozen body |
| `deaths.fog` | 30 health | 0 to 100 | L | The visor fogs up below this (D7) |
| `deaths.drawn` | 100% | 0 to 1000 | R | How fast the furnace and the processor bring in a body, next to a part of the ship, which gets 0.6 m/s. At 0 nothing pulls it, and it still burns (D15) |
| `deaths.furnace` | 1.5 s | 0 to 5 | R | In the glow until it is gone (D15). At 0.6 m/s that is after 0.9 s, as speed counts too |
| `deaths.processor` | 1 s | 0 to 5 | R | The same there. Limb by limb comes later (D16) |
| `deaths.scrap` | $5 | 0 to 1000 | R | A body in the furnace, for the whole team. At 0 the notice still comes |
| `deaths.viewTurn` | 90° per s | 10 to 720 | L | How fast the view follows the limp head |
| `deaths.viewAside` | 90° | 0 to 120 | L | How far it may turn from where the limp head looks, to have one's own body or other half in the picture |
| `deaths.viewOut` | 0.45 m | 0 to 0.8 | L | How far the view leans out ahead of the face meanwhile. Under 0.4 m the chest hides the other half after a cut in two, and at 0 it looks down the neck into the empty suit |
| `deaths.viewTurnCalm` | 45° per s | 10 to 90 | L | with the game's Screen Shake off. Somebody may have it off because they get sick, so the host can't undo that |

### Bodies

N6b, B7, B8. The feel of a limp body is what the owner will want to try most. Joint limits aren't here: they are how far a person bends.

**Built,** in [`Core/Dials.Body.cs`](../../src/Core/Dials.Body.cs): `kept`, `limbsKept`, `pieces`, `leaves`, `stiff`, `damp`, `weight`, `dragLate`, `dragAfter`, `cuts` and `holes`. A body that lies there gets the new number at once. In the same file, as bodies use them already: `cutters.burn`, `near`, `through`, `shoulder`, `hip`, `slant`; `wounds.hole` and `apart`; `deaths.blastPush`, `pushReach` and `viewTurn`. `Cutters`, `Wounds` and `Deaths` are `partial`, so that the damage lane adds its own in its own file.

| Dial | Usual | Limits | | What |
|---|---|---|---|---|
| `bodies.kept` | 8 | 4 ! to 12 | R | How many stay (decided: 8). With fewer than four, the body that somebody still looks out of would go when all four die together. The network has room for 12. What eight cost in the game, nobody has seen yet |
| `bodies.limbsKept` | 8 | 0 to 20 | R | Loose limbs of the living |
| `bodies.pieces` | 100 | 40 to 200 | R | In all. Never the piece with the chest |
| `bodies.leaves` | 5 s | 0 to 60 | R | The oldest goes at the latest after this, seen or not. The host takes it away for everybody |
| `bodies.label` | 5 s | 0 to 60 | L | The name stays on it |
| `bodies.stiff` | 20 Nm | 2 to 100 ! | R | How strongly the suit goes back to its shape, for each radian. Tried: 8, 20, 45. Above that little changes: the drive gives 400 Nm at most |
| `bodies.damp` | 45% | 10 to 100 | R | of that, how soon it stops swinging |
| `bodies.frozenStiff` | 20 times | 2 to 50 ! | R | A frozen one. The 400 Nm are reached at the usual value already |
| `bodies.weight` | 100% | 25 to 300 | R | All limbs together: 112 kg |
| `bodies.dragLate` | 1 | 0.1 ! to 3 | R | How much it slows down once nobody has touched it for a while. 0.1 is what every part has |
| `bodies.dragAfter` | 5 s | 1 to 60 | R | and for how long |
| `bodies.cuts` | 3 | 1 to 5 | R | A body can be cut so often |
| `bodies.holes` | 6 | 1 to 10 | R | and holed |
| `bodies.catchFire` | 2 s | 0 to 20 | R | So long near fire until it burns |
| `bodies.fireNear` | 30 cm | 0 to 200 | R | What counts as near |
| `bodies.burn` | 5 s | 0 to 60 | L, next | It burns on for this long. The dead set nothing alight |
| `bodies.smoke` | 20 s | 0 to 120 | L, next | and smokes |
| `bodies.freeze` | 3 s | 0 to 20 | R | So long in coolant until it is stiff |

### Blood and debris

B11. All looks, made on each PC. Each is also a cost, so the limits are where a slow PC would suffer. Globules, stains and mist show only at the gore level with blood and flesh; `bits...` and `burning` at each.

| Dial | Usual | Limits | | What |
|---|---|---|---|---|
| `blood.most` | 240 | 0 to 600 | L | Globules at one time |
| `blood.much` | 100% | 0 to 300 | L, next | All the amounts for one event together: 60 for a splitsaw, 40 for a head, 25 for a limb, 60 crushed, 3 to 45 for an impact, 12 for a hole |
| `blood.life` | 20 s | 2 to 120 | L, next | How long a globule stays |
| `blood.drops` | 2 per s | 0 to 20 | L | From a hole at first |
| `blood.dropsLate` | 0.5 per s | 0 to 20 | L | and later |
| `blood.dropsAfter` | 20 s | 0 to 120 | L | which begins after this |
| `blood.beat` | 1 per s | 0.2 to 4 | L | Beats at an open stump |
| `blood.beatMuch` | 6 | 0 to 40 | L | Globules in each |
| `blood.stains` | 40 | 0 to 100 | L | In all |
| `blood.stainsEach` | 8 | 0 to 40 | L, next | from one event |
| `blood.clouds` | 6 | 0 to 20 | L | Clouds of mist |
| `blood.mist` | 2 s | 0 to 20 | L, next | at the processor |
| `blood.bits` | 60 | 0 to 200 | L | Bits of suit and glass in all |
| `blood.bitsEach` | 12 | 0 to 40 | L, next | from one wound or blast, at most. At least half of it |
| `blood.bitsBlow` | 36 | 0 to 60 | L, next | from [the hardest blow](player-body.md#a-blow). One half as hard throws off half as many |
| `blood.burning` | 3 | 0 to 8 | L | Bodies that burn or smoke at the same time |

### How a living body moves

B2 to B4. `src/Core/Body/BodyFeel.cs` and `BodyMotion.cs`. Looks at first. **From N6a on they are rules:** a hit is judged by the figure as it is shown.

- **The legs' swing** (`swing...`, `foldUp`, `leg...`) shows only while no move has the legs. All thrusts, bracing and the pull of air have them. So look at it when somebody is pulled, thrown or bumped.
- **The leaning** (`lean...`) shows only on others. One's own body never leans, as the eyes have to stay where the game has them. To try it takes a second player.

| Dial | Usual | Limits | What |
|---|---|---|---|
| `body.hipsDown`, `hipsUp`, `hipsSide`, `hipsRoll` | 80, 30, 45, 20° | 0 to 100 ! | How far the view turns before the hips follow. Higher, they whip round |
| `body.busyLimit` | 35° | 0 to 120 | The same while a cutter or a charge is out, a tool's beam or rope is in use, or a part is held |
| `body.busyAfter` | 1.5 s | 0.05 ! to 10 | and for so long afterwards. 0 would switch `busyLimit` off |
| `body.limitSpeed` | 140° per s | 10 to 720 | How fast the limit narrows |
| `body.catchUp` | 0.5 s | 0.05 to 3 | Back under the view |
| `body.spineShare` | 60% | 0 to 100 | Of the turn; the neck has the rest |
| `body.pullAhead` | 80° | 0 to 100 ! | How far air that pulls turns the body, with the boots ahead of the player |
| `body.pullAside` | 60° | 0 to 90 | and to the side or behind |
| `body.pullEase` | 1.4 s | 0.05 to 3 | The way there and back |
| `body.swingAhead`, `swingSide`, `foldUp` | 9, 6, 8° per m/s | 0 to 30 | How far the legs trail |
| `body.swingTurn` | 0.1 | 0 to 1 | The same when the hips turn: degrees for each degree a second |
| `body.swingMost` | 32° | 0 to 60 ! | at most. It adds up with `tuckThigh` and the clip's own bend, and a thigh has no stop in the code |
| `body.foldMost` | 40° | 0 to 80 | The same for the knees |
| `body.legSpeed` | 7 | 1 to 30 | How fast they swing |
| `body.legDamping` | 0.65 | 0.1 to 1 | 1: they don't swing back |
| `body.legMemory` | 0.45 s | 0.05 to 3 | How long a change of speed is felt |
| `body.tuckSoon` | 0.25 s | 0 to 1 | The feet come up so long before the boots would touch a wall. To switch it off, set the next two to 0 |
| `body.tuckThigh` | −110° | −110 to 0 ! | at most so far, and never past 115° from hanging straight down. Above 0 the feet would go into the wall |
| `body.tuckKnee` | 100° | 0 to 110 | The same |
| `body.leanMost`, `leanTwist` | 35, 25° | 0 to 60 | The chest leans for a grip |
| `body.leanShift` | 25 cm | 0 to 50 | and then the whole body moves |
| `body.armUse` | 96% | 80 to 98 ! | How straight an arm gets. In a nearly straight one the elbow jitters |
| `body.gripEase` | 0.25 s | 0.1 ! to 3 | A hand's way to a grip, and the right one's to its tool |
| `body.stumpEase` | 1.05 s | 0.05 to 3 | The way to a stump. It belongs to the length of those clips, 0.8 to 1 s: below 0.95 it jerks |
| `body.handSpeed` | 3 m/s | 0.5 to 20 | at most. Not for the first way to a grip |
| `body.handTurn` | 400° per s | 50 to 2,000 | at most |
| `body.handFollow` | 0.15 s | 0.02 to 1 | From one grip to the next, when near |
| `body.turnedAside` | 60° | 20 to 90 | The head turns so far, then the chest comes along |
| `body.fade`, `fadeFast` | 0.3, 0.12 s | 0.02 to 0.7 ! | From one move to the next. The shortest clip that begins a move takes 0.7 s, and only four can fade at a time |
| `body.fadeTurn` | 270° per s | 100 ! to 2,000 | A fade takes longer where a joint has far to go |
| `body.holeJerk` | 6° | 0 to 30 | [A hole in a living body](player-body.md#a-hole-alive): how far what was hit gives way, for a moment |
| `body.holeFold` | 100% | 0 to 130 | How far the body bends round the hole, or over [a stump](player-body.md#a-stump-held-by-the-code-alone). 100: as in the approved poses |
| `body.holeSide`, `holeBack` | 80, 50% | 0 to 130 | How much of that for a hole in the side, and in the back |
| `body.holeSpeed` | 100% | 40 to 200 | The tempo of it all. At 100 it is over after 7.7 s |
| `body.holeHand` | 0.75 s | 0.2 to 3 | A hand's way to the hole or the stump and back |
| `body.holeBow`, `holeBowFor` | 25°, 2.5 s | 0 to 40, 0.5 to 6 | How far the head hangs, and how long. Only on others |
| `body.blowFrom`, `blowFull` | 2, 20 m/s | 0 to 10, 12 to 40 | [A blow](player-body.md#a-blow): slower does nothing, and faster is no worse. Bits and blood go by the same |
| `body.blowBend` | 100% | 0 to 130 | How far the body closes round the place that was struck |
| `body.blowLean` | 25° | 0 to 60 | How far the whole body tips away from what struck it, about the head. 0: not at all |
| `body.blowPush` | 45% | 0 to 100 | How much of that a push does |
| `body.blowTempo` | 100% | 40 to 200 | How soon he opens again. At 100 a full blow lasts 3.7 s |
| `body.blowHead` | 28° | 0 to 40 | How far the head goes on, at most. Only on others |
| `body.busyArms` | 25% | 0 to 100 | How much of a blow the arms show while a clip needs the hands |
| `body.thrustAfter` | 0.15 s | 0 to 1 | A push must last so long to be shown, and is shown for so long after it ends |
| `moves.fire` | 0 | 0 to 2 | Which of burning's two moves plays. 0: by chance, once for each fire. 1: always the first. 2: always the second. From the next fire on |

**Built,** in [`Core/Dials.Body.cs`](../../src/Core/Dials.Body.cs), all of this table. `BodyFeel` takes them from there.

### Movement on one timeline

N2 to N6. The reasons are in "The numbers, and why" of [N2](netcode/n2-timeline.md#the-numbers-and-why), [N4](netcode/n4-owners.md#the-numbers-and-why), [N5](netcode/n5-small.md#the-numbers-and-why) and [N6](netcode/n6-bodies.md#the-numbers-and-why). All rules.

- **Try `delay`, `carry`, `fade`, `news` and `steer.pull` and `steer.fastest` with the offline judge first:** it scores a set in seconds. For the others it has at most tests that pass or fail, as nothing is in the way there and no packet is full.
- **After turning a `delay`, wait 10 seconds before judging.** What is shown gets there slowly: 100 ms longer takes 2.5 s, 100 ms shorter 5 s.
- **To try a shorter delay, lower `delay.longest` and `delay.first`.** `delay.least` does nothing below 65 ms: 40 between two packets, 20 for the step and 5 to spare are always in it.
- **Whoever needs more than `delay.longest`** and isn't over `delay.bad` is shown with guesses, so with jerks. That isn't refused, as it is what one wants to try.
- **`steer.*` is for limp bodies too,** and `steer.put` also for players.

| Dial | Usual | Limits | What | Draft |
|---|---|---|---|---|
| `delay.least`, `delay.longest` | 60, 300 ms | 40 to 300, 100 to 500 | How far behind others are shown | `Playback.cs:105` |
| `delay.worst` | 500 ms | 300 to 590 ! | The same for somebody with a bad line. A cut waits at most 600, and the bends of a body are kept for 600 | 105 |
| `delay.first` | 150 ms | 60 to 500 | Until there is enough to judge by. Counts for the next player who joins | 105 |
| `delay.share` | 98% | 90 to 99.9 | So many packets have to be in time | 106 |
| `delay.spare` | 5 ms | 0 to 50 | On top | 106 |
| `delay.calm` | 10 ms | 0 to 50 | It falls only when it is so much too long | 107 |
| `delay.good`, `delay.bad` | 200, 240 ms | 100 to 500, 150 to 500 | Who is so slow doesn't hold up the others. Lower, nearly everybody gets a delay of their own, and two players' things don't fit together | 108 |
| `delay.slower`, `delay.faster` | 4, 2% | 0.5 to 10 | How the timeline catches up | 82 |
| `delay.jump` | 250 ms | 100 to 500 | Further off, it jumps. Higher, a cut could come before its beam | 82 |
| `carry.coast` | 2.5 s | 0.5 to 10 | Carried on without news, when nothing pushes it | `Courses.cs:90` |
| `carry.sure` | 2.5 s | 0.5 to 10 | Carried on without a word about it, while other news from that PC keeps coming | 91 |
| `carry.guess` | 0.25 s | 0.1 to 1 | and otherwise | 90 |
| `carry.slows` | 0.1 s | 0.02 ! to 1 | How it stops then. At 0 the draft divides 0 by 0, and the part has no place any more | 90 |
| `fade.time` | 0.12 s | 0.02 to 1 | A correction is spread over this | 94 |
| `fade.fastest` | 10 m/s | 1 to 50 | | 94 |
| `fade.gently` | 1 m/s | 0.1 ! to 10 | At least, when a thrown thing changes hands. At 0, what lies still stays in the wrong place | 93 |
| `news.off` | 5 mm | 3 ! to 50 | Told when it is this far off. Places are rounded to 2 mm: at 1 the rounding itself is news | `Steering.cs:14` |
| `news.turned` | 0.1° | 0.05 to 2 | or this much turned | 14 |
| `news.edge` | 20 mm | 5 to 100 | or its far end | 14 |
| `news.again` | 1 s | 0.5 to 2 | and in any case so often. At 0.2, 800 parts would want four times what fits | 15 |
| `news.settles` | 0.3 s | 0.1 to 2 | Still for so long before "at rest" | 16 |
| `news.sight` | 1 mm per m | 0.5 ! to 10 | Far things may be off by more. Lower, the rounding of what is fast is news | 20 |
| `news.often` | 0.16 s | 0.04 to 1 | A near thing gets a word so often when there is too much | `Speaker.cs:28` |
| `steer.pull` | 15 per s | 2 to 40 ! | How fast a followed part makes up what is missing. From 50 on it goes too far in every step | `Steering.cs:83` |
| `steer.fastest` | 10 m/s | 1 to 30 | at most | 84 |
| `steer.beside` | 2 m/s | 0.2 to 10 | and right beside this player | 84 |
| `steer.besideFrom` | 1 m | 0 to 5 | which is so near | `Follow.cs:44`, `LimpBodies.cs:60` |
| `steer.pushedOut` | 1 m/s | 0.1 to 10 | Out of what it is stuck in. The game has 10 | 44 |
| `steer.hit` | 1 m/s | 0.1 to 10 | A hit: speed that we didn't give it | `Steering.cs:85` |
| `steer.softFor` | 0.15 s | 0 to 1 | After a hit it is steered softly | 85 |
| `steer.softSpeed`, `softSpin` | 0.5, 1 | 0.1 to 10 | with so much change in each step | 85 |
| `steer.stuck` | 20 cm | 5 to 200 | Stuck: so far off | 87 |
| `steer.patience` | 0.5 s | 0.1 to 5 | for so long. **In the menu since 2026-12-27,** with the next one | `Dials.Steer.cs` |
| `steer.atOnce` | 1 m | 0.3 to 50 | The further off it is, the shorter it waits, and from here on not at all. Only while its path is known, with no wrong guess that still fades, and something held it in three steps, as what was knocked away comes back by itself. With this player, what they move or a body near its way it always waits the whole time | `Dials.Steer.cs` |
| `steer.clear` | 5 cm | 1 to 50 | It goes through things until it is so near | 87 |
| `steer.through` | 1 s | 0.1 to 5 | at most so long | 87 |
| `steer.put` | 5 m | 2 to 50 | Further off, it is put there. At 1, what flies over 50 m/s would be put there in every step | 88 |
| `ropes.lead` | 0.15 s | 0 to 0.5 | A line pulls towards where somebody is by now | `Flung.cs:12` |
| `thrown.ahead` | 1.5 m | 0 to 5 | Somebody thrown is drawn at most so far ahead of where they are shown | 13 |
| `thrown.patience` | 1 s | 0.7 to 5 | If they didn't fly after this, it ends. A bad line needs up to 0.7 s for the answer | 13 |
| `thrown.back` | 0.3 s | 0.1 to 5 | and how softly it ends | 13 |
| `shown.quiet`, `shown.gone` | 1.5, 4 s | 0.5 to 9 ! | Without news: nothing runs, then they are gone | `Shown.cs:43` |
| `shown.sweep` | 3 m | 0.5 to 20 | A beam that jumps further doesn't sweep across | 44 |
| `owners.settle` | 0.5 s | 0 to 3 | The host goes on after two pulled and one let go | `Owners.cs:68` |
| `owners.throw` | 1 s | 0 to 5 | What a throw has before a tether | 70 |
| `owners.slow`, `quiet`, `longest` | 0.5 m/s, 1 s, 10 s | 0.05 to 5, 0.1 to 5, 1 to 60 | When a thrown thing goes back to the host | 177 |
| `owners.bumped` | 8 | 0 to 16 | Things that somebody takes along by touch | 178 |
| `owners.nudge`, `nudgeFades` | 2 cm/s, 2 s | 0.5 to 50, 0.5 to 10 | How much of a touch counts | `Impacts.cs:75` |
| `pulls.fresh` | 0.1 s | 0.04 to 0.12 ! | How old a guest's pull may be and still count in full, **while the host pulls at the part too.** Lower, and a guest pulls less hard than the host: at 0.06 and 75 ms to the host, 42%. Higher, and a part that the host and three guests pull at swings up. **Worked out, not seen in the game yet:** the first run with N4 has to show it | `Pulls.cs:138` on main |
| `pulls.guests` | 0.06 s | 0.02 to 0.1 ! | The same **when only guests pull.** Higher, and two far guests swing the part up. As little seen in the game | 138 on main, new |
| `pulls.old`, `gone` | 0.15, 0.3 s | 0.02 to 1 | From here on it ends, and then it is over | 138 on main |
| `pulls.calm` | 1.6 | 1.2 ! to 2 | 2: a shared part doesn't swing at all. Lower, it swings up | 139 on main |
| `pulls.strongest`, `strongestTurn` | 50 m/s², 100 rad/s² | 5 to 200, 10 to 400 | All pulls together | 140 on main |
| `limp.off` | 2° | 0.5 to 15 | A bend is told from here on | `Limp.cs:134` |
| `limp.often` | 0.5 s | 0.1 to 1.9 | and smaller ones so often. Everything is told every 2 s anyway | 134 |
| `limp.blend` | 0.08 s | 0.02 to 0.5 | From one bend to the next | 165 |

### Sounds, other players' looks, and what is told

V5 for what is there, otherwise with the step named. **Not in V5:** `join.quiet` and `hab.countdown`, which bring a change of what the code does with them. They come with the next work on those files. From today's code, [Sound and interface](sound-and-ui.md) and [the sounds](sound-and-ui-sounds.md). None of these pages marks its numbers with a star, nor do the netcode and body pages: which ones are tuneable is read from the text.

| Dial | Usual | Limits | | What | Today, or step |
|---|---|---|---|---|---|
| `sounds.stinger`, `stingerReach` | 50%, 35 m | 0 to 150, 5 to 100 | L | Others' tools, next to one's own | `ToolSounds.cs:20` |
| `sounds.saw`, `sawReach` | 60%, 50 m | the same | L | | 21 |
| `sounds.grapple`, `grappleReach` | 40%, 25 m | the same | L | | 22 |
| `sounds.full` | 3 m | 0.5 to 20 | L | Loudest within | 13 |
| `sounds.tail` | 1.5 s | 0 to 10 | L | Time to wind down | 14 |
| `sounds.jets`, `jetsReach` | 40%, 15 m | 0 to 150, 0 to 50 | L | The hiss of others' jets | R17c |
| `sounds.dullReach` | 15 m | 0 to 50 | L | Others' bodies without air (decided: 15) | B6 |
| `sounds.dullQuieter` | 10 dB | 0 to 40 | L | and how much quieter. The dullness itself is made with the bank | B6 |
| `sounds.body`, `bodyReach` | 100%, 40 m | 0 to 150, 5 to 100 | L | Bone and flesh. The reach is the one with air | B6 |
| `sounds.blood`, `bloodReach` | 100%, 20 m | the same | L | Blood and burning | B6 |
| `sounds.suit`, `suitReach` | 100%, 15 m | the same | L | Suit and lamp | B6 |
| `sounds.cry`, `cryReach` | 100%, 100 m | 0 to 150, 0 to 300 | L | Cries over the radio | R14 |
| `sounds.cryAgain` | 4 s | 0 to 60 | L | at most so often | R14 |
| `sounds.breath` | 1.5 m | 0 to 5 | L | Helmets together | extra |
| `sounds.heartBelow` | 20% health | 0 to 50 | L | One's own heart is heard | extra |
| `pings.lasts` | 10 s | 2 to 60 | L | | `Pings.cs:13` |
| `pings.fade` | 2 s | 0 to 10 | L | | 13 |
| `pings.reach` | 250 m | 20 to 1,000 | L | | 13 |
| `pings.inAir` | 25 m | 2 to 200 | L | A ping at nothing | 13 |
| `pings.sameSpot` | 3° | 0.5 to 20 | L | A second one there takes it away | 14 |
| `pings.danger` | 50 m | 0 to 250 | L | The alarm of a danger ping | R17b |
| `visorLight.lasts` | 1.2 s | 0.2 to 10 | L | The rim of a visor lights up for so long when its owner writes or pings | `RimLight.cs` |
| `visorLight.strength` | 100% | 0 to 500 | L | How bright it is. 0 is none | `VisorLook.cs` |
| `gas.much` | 55 per s | 5 to 110 ! | L | Puffs from each nozzle. A player's gas holds 160 (`Gear.cs:213`), and with four nozzles that is used up at 110 | `Gear.cs:191` |
| `gas.speed` | 3.2 m/s | 0.5 to 15 | L | | 191 |
| `ropes.redFrom`, `redAll` | 35, 75% | 0 to 95, 5 to 100 | L | The strain at which a line turns red | `RopeLines.cs:228` |
| `ropes.shake` | 7 cm | 0 to 50 | L | How far a strained line shakes | 242, bare |
| `reticle.size` | 100% | 50 to 250 | L | The four wedges around the reticle while it is on a player | `Dials.Reticle.cs` |
| `reticle.sticks` | 0.12 s | 0 to 1 | L | So long it stays on them after the aim has left them. At 0 it can flicker at the edge of a body | the same |
| `level.speed` | 100° per s | 10 to 360 | R | Level me: how fast at most | `LevelMe.cs:17` |
| `level.slowest`, `level.speedUp` | 6° per s, 250° per s² | 1 to 50, 20 to 2,000 | R | | 17 |
| `level.ease` | 3.5 | 0.5 to 10 | R | How softly it ends | 17 |
| `join.quiet` | 3 s | 0 to 30 | R | No alarms after catching up. While it lasts, a reactor that the host calls safe is cooled at once and not after 3 s | `Sharing.cs:694` |
| `hab.countdown` | 10 s | 10 ! to 60 ! | R, next | Until the shift starts. Its sound is one recording of 9.3 s: with this dial it starts when 10 s are left, and no longer at once (`HabCrew.cs:345`) | `ReadyUp.cs:94` |
| `told.endWarning` | 5 s | 0 to 30 | R, next | The host ends the shift | R17e |
| `told.weakAfter` | 2 s | 0.5 to 10 | L | "WEAK SIGNAL" after so long | R17c |
| `told.marker` | 10 s | 0 to 60 | L | The red marker where somebody died | R14 |

- **100%** for the new sounds is as loud as the bank is made. 40% for the jets is what the grapple has.
- **Others' tethers and charges** (R17c) use the grapple's loudness and reach.
- **Each player's own volume wins:** it is multiplied with the dial. Off stays off, also at 150%.
- **For B6:** the reach is written into the bank, and `AkSoundEngine.SetScalingFactor(GameObject, float)` stretches it for one source: dial / reach in the bank. The call is in the game's `Wwise.Unity.dll` and `AkSoundEngine.dll`. It would also let the game's own sounds carry further, which `LookSound.Loud` can't: that only makes them quieter. Nobody has tried it here, so it gets a line in B6's run.

### What can only be changed together

`Wrong()` refuses the change with a sentence. Loading a set asks once, at the end.

| Has to hold | Or else |
|---|---|
| `delay.least` ≤ `delay.first` ≤ `delay.longest` ≤ `delay.worst` | The delay has no room |
| `delay.good` < `delay.bad` | Somebody switches to and fro |
| `carry.slows` ≤ `carry.guess` ≤ `carry.coast` | A part jumps back when the news stops |
| `news.again` × 2 < `carry.coast` | A coasting part stops when two packets get lost |
| `news.again` × 2 ≤ `carry.sure` | What is held stops in the air when one packet gets lost |
| `news.often` + 0.04 s ≤ `carry.guess` | The same, whenever the packets are full |
| `pulls.guests` ≤ `pulls.fresh` < `pulls.old` < `pulls.gone` | A pull ends before it begins to fade. Or guests swing a part up by themselves |
| `steer.clear` < `steer.stuck` < `steer.put` | A stuck part never gets free |
| `steer.beside` ≤ `steer.fastest` | It would be put right faster next to a player than elsewhere |
| `shown.quiet` < `shown.gone` | |
| `grapple.tapsSlow` < `grapple.tapsFast`, `freeFast` ≤ `freeSlow` | Faster tapping takes longer |
| `tether.slack` < `tether.longest` | The tether lets go before it pulls. For the grapple the limit does it: a line tears at 10 m at the nearest |
| `ropes.redFrom` < `ropes.redAll` | |
| `sounds.full` < each reach that isn't 0 | The sound is gone, or it is divided by zero: `ToolSounds.cs:147` has (reach − away) / (reach − full). A reach of 0 means off |
| `deaths.debrisFrom` ≤ `deaths.bloodFrom` | Blood without a scratch on the suit |
| `deaths.viewTurnCalm` ≤ `deaths.viewTurn` | The calm one is the wild one |
| `blood.dropsLate` ≤ `blood.drops` | The hole bleeds more with time |
| `level.slowest` ≤ `level.speed` | |

---

## 10. Never in a session

| What | Where | Why |
|---|---|---|
| **What a message looks like:** sizes, headers, how places and speeds are rounded, groups in one packet | `Protocol.cs:33-34`, `Changes.cs:519`, `Sharing.cs:22`, `92`; drafts `Packing.cs`, `Travel.cs`, `Pulls.cs:16`, `Limp.cs:56`, `Agenda.cs:14-16`, `Owners.cs:18`, `Shown.cs:12` | Both sides have to read the same bytes |
| **Guards against broken and flooding senders:** the largest message, messages per second, lengths of texts and lists, `Hurt` per second, changes to one body per second | `Session.cs:56-61`, `Changes.cs:68`, `157`, `583-639`, `Ledger.cs:21`, `138` | Whoever could raise them could get past them |
| **The connection's own times:** login, silence, retry, ping | `Session.cs:56-57`, `Steam.cs:148`; draft `HomeStream.cs:23` | Changed while connected, they can end the connection that carries the change. For trying: `BadConnection` |
| **Asking for a missed change, pushes on their way, how much is sent ahead** | drafts `Row.cs:10-11`, `Owners.cs:320`, `Order.cs:57`, `Writing.cs:9` | The same |
| **How much fits:** pulls in a message, bends in a packet and kept, packets at a time | drafts `Pulls.cs:30`, `Speaker.cs:27`, `Limp.cs:166`, `Travel.cs:13`, `70` | Lengths of lists and packets |
| **The clock of the session** | `Timeline.cs:16-17`, `67` | Every stamp in every message rests on it |
| **How often movement is told:** 25 times a second, every second physics step | drafts `Playback.cs:14`, `Speaker.cs`, `Follow.cs` | The delay, the bends and `news.often` are worked out from it |
| **How long a change waits at most,** 0.6 s, and the step ahead | draft `Agenda.cs:47-48` | It has to stay over `delay.worst` |
| **What counts as still, as pushed, as calm** | drafts `Steering.cs:17-18`, `86`, `Limp.cs:227-228` (without `Untouched`, which is `bodies.dragAfter`) | Tied to how speeds are rounded in the packets |
| **What makes a cut the same everywhere:** how near a plane has to be, the grid for the lids, where an ankle counts as the foot | `Changes.cs:61`; drafts `Slicer.cs:31-36`, `Wound.cs:17-18`, `208-212` | Two PCs that cut differently have two ships, or two bodies, from then on |
| **Facts:** a part's drag 0.1, the step 0.02 s, 50,000 kg for what can't move, layers, the place of the jets, the palm in the glove, the platform's level, where the game's own display has its parts, how far a joint bends | `LevelMe.cs:19`, `Gear.cs:195-196`, `Models.cs:24`, `HudSpace.cs:13`; drafts `Courses.cs:37-38`, `Impacts.cs:23`, `Limp.cs:14-18`, `LimpBodies.cs:15` | Measured, not chosen |
| **The weights and joints of the limbs against each other** | draft `Limp.cs`, `Build` | Each PC works out the middle of a body from them, and nobody sends it. `bodies.weight` is fine, as it changes all of them alike |
| **The suit's preparation** | draft `SuitFit.cs:14-26` | Done once at the start of the game, for this one suit |
| **Heaviest thing that a bump takes along,** 10 t | `Sharing.cs:1514` | The hull has to stay the host's |
| **Saves and pay:** copies, kept pay, who counts as working, the longest bill | `Backups.cs:14`, `KeptPay.cs:39`, `Ledger.cs:139`, `166` | A slider must not be able to cost somebody their career's money |
| **How a jump is told from a movement** | `Bumping.cs:19-21`, `Protocol.cs:465`; drafts `Playback.cs:13-17`, `Courses.cs:92`, `95` | No feel in it: only wrong or right |
| **Four players, four suit colours** | `Session.cs:55`, `Plugin.cs:1766` | Everything is sized for it |
| **What only means "at once" or "never"** | `Fires.cs:19`, `230`, `Cold.cs:20` | Not quantities |
| **What the start needs:** the freeze at the first cut | `Warmup.cs:19-20` | Over before anybody can turn it |

### Constants that stay constants for now

Nobody can see whether these are 0.5 or 0.6. Each can become a dial in one line when somebody wants to try.

- **How often we look, and how long we wait before we correct something:** fire and current (0.5 s, 2 s), cold (0.5 s, 5 s), air (0.5 s, 1 s, 5 s, 15 s), switches (0.25 s, 1.5 s), the barge (1 s), sharing's groups and lost parts (0.5 s, 0.25 s), the reactor (3 s, 4 s, 30 s), notices and the pay's news.
- **For bodies:** machines looked for within 10 m, hazards five times a second within 5 m, a limb that is held back (`Limp.cs:251`), how fast a limb may turn (`LimpBodies.cs:61`).
- **For living bodies:** how the legs hang (`ThighRight`, `ThighLeft`, `KneeRight`, `KneeLeft`, `FootDown` in `BodyFeel`). Once the clips are loaded these do nothing, as every clip has the legs. Somebody would turn them and see no change. Also how an act or a second blow fades in (0.2 s, `ClipPlayer.cs`), from which speed on the legs trail no further (4 m/s, `BodyMotion.cs`), and how far away a held part still counts as in the hands (1.6 m, `BodySenses.cs`).
- **Knocks that a guest tells the host of,** from 0.5 m/s on (draft `Impacts.cs:20`). Not a dial, though it looks like one: higher, a guest's knocks do less damage than the host's. Lower, soft ones use up the 20 that may be told in a second.
- **What flies 1 m/s counts as 2 m further away** when it is told (draft `Speaker.cs:29`).
- **Work spread over frames:** the preview of a cut 8 ms, new meshes of a cut 4 ms.
- **The measuring:** `View.cs`, `Watcher.cs`, `Checklist.cs`, `Recording.cs`.
- **Places and sizes of our boxes on the screen, colours, and how long texts stay.** R17 makes them anew, by the game's own.
- **Texts of the chat:** 2.5 s and 0.06 for each letter.

### Today's movement goes with N2 to N5

Tuneable by nature, but not worth a dial: the code goes.

| Value | Usual | Where | Goes with |
|---|---|---|---|
| Others are shown behind by | 0.1 s | `Protocol.cs:464` | N2 |
| Their clock follows by, jumps at | 5%, 0.5 s, over 8 s | `Protocol.cs:466` | N2 |
| Parts are told every, held ones every | 0.1, 0.05 s | `Sharing.cs:21` | N2, N5 |
| Followed parts are pulled with | 10 per s | `Sharing.cs:1388` | N2 |
| Guessed ahead for | 0.8 s | `Timeline.cs:163` | N2 |
| Stopped without news after | 1 s | `Timeline.cs:164` | N2 |
| Put in place beyond, or when stuck by | 5 m, 0.2 m for 1.5 s | `Sharing.cs:23`, `Timeline.cs:215` | N2 |
| Kept after letting go, hold and grip run out after | 1, 0.4, 3 s | `Sharing.cs:23` | N4 |
| A line pulls ahead of what is shown | not at all | `Catching.cs`, `Tethering.cs` | N4 |

### Each player's own settings

Never the host's, and not in the tab. 17 today.

| Setting | Where one changes it | Counts |
|---|---|---|
| Level me on or off, chat, the volume of others' tools | F8, "Your game" | at once |
| Name, address, port, code | F8, Session | at the next connection. All see the name, and the login needs the code |
| Automatic connection, the preparation of the cutter, the intro, the volume of one's own jets, both keys, the seconds of level me | the file | **after a restart:** they are read once at the start |
| `RecordMovement` | the file | at once |

- **For testing, on one PC,** and no matter of taste: `BadConnection` slows the connection for both sides. `OldMovement` changes how parts are sent, so also what the others see. It goes with N2.
- **New:** [gore](#gore-stays-with-each-player) with B9, the switch for costly effects with R17. The dev menu has no setting.
- **"The volume of others' tools"** becomes "Other players' sounds" when there are more of them (R17c, B6): it then counts for their jets, bodies and cries too.

---

## 11. Problems met in this work

- **Only one page has stars.** The task speaks of starred numbers in four places. `damage-and-death.md` had 95 at `1b33e1f`, and all of them are here. The netcode, body and sound pages mark nothing, so their values were picked by reading the text and the constants in `prototypes/`.
- **All tables were checked** on 2026-12-24 by the sessions that wrote the damage, sound, netcode and body pages. They found limits at which a formula breaks, one value described the wrong way round, seven that aren't dials and fifteen that were missing. Nearly all of that is worked out or read, not seen in the game.
- **Two far guests at one part hardly stopped swinging** with the 0.08 s that `pulls.fresh` had in N4: 0.99 of a swing was left after a second. Found by the netcode session in a sum of its own, not in the game. One smaller number for all made a guest too weak against the host, and the owner wants both to pull alike. So there are two: `pulls.fresh` with the host, `pulls.guests` without. [N4](netcode/n4-owners.md#two-at-one-part-strong-or-calm) has both now, with the sums.
- **N4's run with two stand-ins sets `pulls.guests` to 0.1,** to see the part swing up. The limit here was 0.08, so the dial would have refused that. It is 0.1 now (the planning session, 2026-12-24): the part then only swings, and it is never above the usual `pulls.fresh`.
- **[N6](netcode/n6-bodies.md#the-numbers-and-why) said 8 bends for each limb,** the draft has 16. 16 is meant. Mended on that page together with this one.
- **An old comment:** `Changes.cs`, above `Struggle`, says that breaking free takes 10 and 5 seconds. The code and the comment beside its numbers say 6 and 2.
- **Runs start with the player's crew rules today** ([why](#runs-and-recordings)). With one of them off, the parts of a run that need it are skipped, and a changed number changes what is measured. Found by reading, while the owner's answers were worked in. V2 mends it. Until then the nine rules in the settings file have to be as usual while runs are made.
- **Not checked:** which keys the game leaves free, for the pinned values. How the narrow rows look. Whether a joint's spring can be changed while the body moves: Unity allows it, but nobody tried it here. Whether the game says `LimitedLives` for "No Revival" too. Whether really nothing at the main menu asks a Rule or a Look: with V3 a run tries it.
