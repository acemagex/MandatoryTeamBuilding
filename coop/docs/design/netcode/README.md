# The netcode, ready to build

The [netcode design](../netcode-design.md) worked out, one page for each step. Written 2026-12-23. **N2 is in `src\` since 2026-12-25; the others follow in their order.** Where the drafts of the others stand (2026-12-24): they compile, those that need the game too, and all 101 offline tests pass. Every name in the game's code that they patch or read exists. Six files are only pieces of files that the refactor makes, and can't be compiled. **Nothing has run in the game.** N2 to N6 were each attacked by a reviewer of their own, and what that found is in them.

| Step | Page | Waits for | What players notice |
|---|---|---|---|
| 0 | [The guesses](n0-guesses.md) | nothing. All but one are settled | – |
| N2 | [The shared timeline](n2-timeline.md) | R4, R5, R15 | Parts and players move smoothly, and at the same moment |
| N3 | [Beams and cuts on it](n3-events.md) | N2 | Beam and split come together |
| N4 | [Who owns what](n4-owners.md) | N2, better N3 too | What you grab follows your hand at once. Two can carry one part |
| N5 | [Small and tough](n5-small.md) | N2 for the packets. Asking for a missing change and the writer: only R5 | Four players on the largest ship, and bad Wi-Fi |
| N6 | [Limp bodies](n6-bodies.md) | N4, N5, B7 | The dead lie in the same place for everybody |

The drafts of what isn't built yet: [`prototypes/netcode/`](../../../prototypes/netcode/README.md).

## What can go out early

Four repairs don't need the timeline. Three of them are a few lines each and can be done before R4:

| Repair | When | What it touches | Protocol number |
|---|---|---|---|
| **The host alone judges impacts** ([why](n0-guesses.md#6-impacts)) | Done in 0.50.0, as [bug 6](../bug-hunt.md#6-knocks-wear-things-down-on-a-guests-pc-only) of the bug hunt. What is left after that is rare and comes with N2 | `Fires.BeforeWorn`, two lines. `AfterImpact` then counts nothing any more, which shows that it works | No |
| **Sending survives a slow 10 s** (N5) | Before R4, or at any time: none of R4 to R7 touches `Steam.cs` | `SteamStream.Write`, one line: the 10 s begin anew with each piece that Steam takes. Today they are for the whole message, however large. Never more than 64 KB ahead comes with N5 | No |
| **Leaving doesn't freeze the game** (N5) | Before R4, or only after R7. R5 and R6 have `Session.cs` to themselves, and R4 to R7 `Plugin.cs`, which has to say whether the game is quitting | `Session.Dispose` and its two callers | No |
| **A guest asks for a missed change** (N5) | **Only after R7** | A new message (R5's table), "off for this ship" (R6), and loading the ship again (R7's `ShipFlow`) | **Yes.** A host that doesn't know the message throws the guest out |

Each as a commit of its own, and never between the two runs with which a step of the refactor proves that nothing has changed: these do change something.

## How it fits the refactor

The pages were written before [those for R4 to R7](../refactor-steps/README.md). What those change here:

- **`src\Core\`** has everything without the game after R5. A file from `prototypes/netcode/Core` only has to be put there. Where a page speaks of a number in `test\NoGame.props`: that is gone then.
- **A new message** is a number in `Msg`, a line in `Messages`, its class, and a receiver. These are the lines:

```csharp
// N2, in the place of today's lines for Moves, Held and Pose
Moves   = Line(Msg.Moves,   Way.Both,     About.Changes, Travel.From,  Travels.Loose),    // the host passes on by itself what it accepts
Pose    = Line(Msg.Pose,    Way.ToAll,    About.Ship,    Posed.From,   Travels.Newest),   // Held goes
// N4
Gripped = Line(Msg.Gripped, Way.ToHost,   About.Changes, ShipCoop.Gripped.From),
Owners  = Line(Msg.Owners,  Way.FromHost, About.Changes, ShipCoop.Owners.From),           // kept for a player who is still loading: it is part of the story
Pulled  = Line(Msg.Pulled,  Way.ToHost,   About.Ship,    ShipCoop.Pulled.From, Travels.Loose),
Shove   = Line(Msg.Shove,   Way.Both,     About.Ship,    ShipCoop.Shove.From),
Knock   = Line(Msg.Knock,   Way.ToHost,   About.Ship,    ShipCoop.Knock.From),
// N5. Moves and Pose go
Tags    = Line(Msg.Tags,    Way.Both,     About.Ship,    ShipCoop.Tags.From),             // only told to who is in the ship, so nothing has to be kept
Again   = Line(Msg.Again,   Way.ToHost,   About.Ship,    ShipCoop.Again.Of),
Motion  = Line(Msg.Motion,  Way.ToAll,    About.Session, Travels.Loose),                  // see below
```

- **`Motion` needs two exceptions.** It begins with one byte for the ship and not with four, so it looks for itself whether it counts (`About.Session`). And the host doesn't put `Relayed` around it: the sender is in it. So `FromPlayer` calls `Motion.From(packet, peer)` for it and passes the same packet on. The table needs a line without a reader that still takes a way to travel.
- **When it happened** (N3) is no message of its own but 5 bytes in front of fourteen old ones: those with `Shown.InTime` in the table of messages. The test `moments` has the list.
- **Protocol numbers** are planned in the [build order](../../build-order.md#protocol-numbers), from 102 for N2 on. Each step asks the planning session for its final one when it lands, and so does asking for a missed change if it goes out earlier. **New entries in `Msg` count from 101.**

## What the other designs and the owner's answers ask of these steps

| From | What | Where it stands |
|---|---|---|
| [Why ships explode](../ship-explosions.md) | How a blast pushes the parts that a guest owns | Decided in [N4](n4-owners.md): the host sends `Shove` with the game's own numbers, and the guest's PC pushes. It has a number, so that a push during a change of owner counts once |
| | Two runs of a ship are never the same after the first cut | Every run on these pages compares a guest with its own host |
| | A chain of explosions as the hard test | N3 plays the recorded one back (13 blasts, 355 changes in about 5 s). N5 leaves out a change in the middle of it. **Keep that recording** before the test's cuts are changed: a calm ship can't show this |
| [Damage and death](../damage-and-death.md) | `Blast`: by whom, what kind, which element, how far, how strong: 8 bytes | Room for it: N3 only puts the moment in front |
| | A cut: by whom, 1 byte | In since N3: each `Cuts` has the moment of one shot in front, and whose it was (`Frame.When.By`) |
| | Who had a part last, for 10 s after they let go | Every PC gets it from N4's `Owners`, which is certain. It only has to remember it |
| | A player's state in every packet: burning, leaking, visor and so on, 10 bits | N5 has 7 bits to spare. One byte more, 0.08 KB/s to each guest. That page still counts 3 bytes: the one for "at whom my cutter points" is gone, as nobody is warned |
| | `Claim hit`, `Hurt`, `Wound`, `Patched`: with a moment | Four lines more in the table of messages, as those above. They wait in N3's `Agenda` like a cut |
| | Bodies, sections 3, 8 and 13 | [Differences, one by one](n6-bodies.md#where-this-page-and-the-damage-page-differ) |
| [The owner's answers](../../../../docs/goals.md#decisions-2026-12-23) | An arm or a leg can come off somebody who lives on for a while | [N6](n6-bodies.md#a-limb-off-somebody-who-lives): 3 bytes more in `Wound`. The limb is a body of its own |
| | Bodies are still there when the same ship goes on in the next shift | [N6](n6-bodies.md#bodies-in-the-next-shift): what the host keeps of each |

| The first author's 0.19.0, in before R4 | `Cold`: what is frozen, weak, leaks or radiates | [N3](n3-events.md#messages): it gets a moment, like `Hazards`. [N5](n5-small.md#the-writer-the-reader-leaving): only the newest waits, and [what it may cost](n5-small.md#what-it-costs) |
| | `Splash`: a blast freezes, burns or shocks players | Part of `Blast`, so it comes at the blast's moment. Its two fields are also in the damage page's list for `Blast`: use these |
| | Sliders for push speed and tether strength | [N4](n4-owners.md#players): nothing to change |
| | `Session.cs` changed: each player has a limit of their own for what waits and what is passed on | `App/Order.cs` and `App/Writing.cs` were written against the code before that. The places are the same |

## The host's work and lines, all steps together

Four players, the largest ship (1,211 parts), the worst seconds of a big explosion: about 1,000 groups in motion.

| | Today (0.19.0) | After N5 |
|---|---|---|
| To each guest, quiet flight | 80 to 121 KB/s (measured) | 7 KB/s |
| To each guest, the worst seconds | not measured with four | 38 KB/s, and up to 25 more in a second full of cuts |
| The host's upload, the worst | | 0.9 Mbit/s, 1.5 in that second |
| The host's work for sending | about 4 ms each time (measured) | 25 times a second: 0.4 ms in quiet flight (130 groups), 3.8 ms in the worst seconds. Spread over 130 frames a second that is 0.07 and 0.7 ms a frame. Estimated |
| A guest's work for moving parts | 2.1 µs for each group and step (measured) | about 3 µs: 0.15 ms a frame with 130 groups, 1.2 with 1,000. Estimated |

**One target is missed:** 0.5 ms a frame of our own work, in the worst seconds of a big explosion, on both sides.

How each number comes about is on the page of its step.
