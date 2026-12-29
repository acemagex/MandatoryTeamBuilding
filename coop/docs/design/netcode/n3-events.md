# N3: beams, cuts and blasts at their moment

Step 3 of the [netcode design](../netcode-design.md#cuts-beams-and-deaths-line-up). Designed on 2026-12-23, built on 2026-12-25 on top of [N2](n2-timeline.md).

**Where it stands (2026-12-25):** it is in `src\`, and all offline tests pass. **Not proven:** nothing has run in the game. *Read* means read from the game's code, *worked out* from what was measured.

## In short

- Everything that happens carries the moment at which it happened on the PC of the player who did it. The others play it when they get to that moment.
- So a third player sees the beam leave the cutter, and the part comes apart under it. An explosion pushes you when you see it.
- Your own cut never waits. Neither does any change to the ship at the host.
- Changes to the ship still happen in the host's order.

| File | What it is |
|---|---|
| [`src/Core/Agenda.cs`](../../../src/Core/Agenda.cs) | The moment on its way, and the two waiting lists |
| [`src/Core/Session.cs`](../../../src/Core/Session.cs) | Puts the moment in front of a message and takes it off (`InTime`, `TakeMoment`) |
| [`src/App/Moments.cs`](../../../src/App/Moments.cs) | The moment of this frame; beams, blasts and sounds wait here |
| [`src/Ship/Sharing.cs`](../../../src/Ship/Sharing.cs) | Changes to the ship wait here (`Wait`, `Work`), and what a guest asks for keeps its moment (`At`) |
| [`src/Cutting.cs`](../../../src/Cutting.cs) | Hosting: whose cut it is (`Is`, `Of`) |
| [`test/AgendaTests.cs`](../../../test/AgendaTests.cs) | Offline tests |

## Messages

Every message in the first row gets five bytes in front: **when**, 4 bytes in steps of 0.1 ms of session time (enough for 119 hours), and **by**, 1 byte, whose moment it is. By 255 means *long ago*, for the history that somebody who joins gets. For a guest's message the host writes that guest's number into it, whatever it says.

| | Messages |
|---|---|
| With a moment | `Cut`, `Cuts`, `Gone`, `Joints`, `Burn`, `Use`, `Switched`, `Salvage`, `Rooms`, `Hazards`, `Cold`, `Flash`, `Blast`, `Sound` |
| At once, as now | `Safe`, `Together`, `Where`, `Mark`, `Chat`, `Launch`, `Freed`, `Leash`, `Ropes`, `Killed` and the rest |

All of them stay certain and in order. The table of messages (R5) gets one more column, so that nobody can forget it for a new message.

**`Killed` says who pays for a clone.** It has no moment: if whoever was killed left in that 0.1 s, it would be dropped with their beams, and nobody would pay. All that shows is a line of text, 0.1 s early.

**`Flash` (the splitsaw's beam)** also names the part it is on, and where that part was for the player who fired: 8 bytes and 28, so 92 in all. **`Pose.Hit` (the stinger's end)** gets the part's name and place, 20 bytes, only while it burns. The points stay places in the bay. Whoever shows the beam moves them along with the part. Without that, a part that drifts at 5 m/s is 0.5 m further on the other's screen, and the beam misses it. When the part is gone, the points are used as they are.

Protocol 111.

## Whose moment

| What | By | When |
|---|---|---|
| A guest's cut | The guest | The frame in which the game asked for the split. The delay of each line of a pattern is in that already, and so is the game's own fixed delay (read) |
| What a cut carries on into | As the cut | As the cut |
| The host's cut, a joint that gives way, a blast, what is lost or salvaged, fire, cold, pressure | The host | The host's frame |
| A switch somebody uses, a part somebody melts | That player | Their frame |

One `Cuts` message has one moment. When cuts of two players fall into one frame of the host, it sends two messages.

## Who waits

| | The one who did it | The host | Everyone else |
|---|---|---|---|
| Splitsaw beam | At once | At once | At its moment |
| Preview of the cut | At once | None | None |
| The cut | When the host's answer is here | At once | At its moment |
| Stinger: beam | At once | At its moment | At its moment |
| Stinger: glow | At once | At once. The host checks it and passes it on | At its moment |
| Stinger: the part goes | When the host says so | At once | At its moment |
| Blast, its push and its damage | | At once | At its moment |

**A cut through something you hold is made as soon as it is here,** whoever made it.

**The order rule.** Changes build on each other, so they are made in the host's order. But their moments belong to different players and may be the other way round. So: *a change is made when its own moment has come, or that of a later one.* What another player's moment rushes is early by the difference of the two: 30 to 80 ms, one player's way to the host. What your own cut rushes is early by as long as it would still have waited: about 80 ms as played, 140 at `Far` (worked out). The other choice, making later ones wait, would make your own cut wait for a blast.

One thing shows then: a part that a blast destroyed can vanish up to 80 ms before you see the blast, if you cut something in that instant. Accepted.

**What comes back to you as your own** (a part you melt, a switch you used) is dropped, as your game has done it already. It would rush everybody else's changes twenty times a second. Only the end of a melted part is kept: that is the host's yes.

**An answer without a moment** (`Together`, `Safe`) waits for its turn, but rushes nobody.

**A physics step early:** a change is started 20 ms before its moment. The game splits the mesh in the next physics step. New bodies come with the first step of a later frame, about two frames after the request. (read)

**Nothing waits longer than 0.6 s,** whatever its moment says.

## The pieces fly off once, not twice

The game throws the pieces apart when it cuts. A guest's game did that too, and then the host's news about the same throw came on top.

- **Rule:** only the host's cut has a force. Everybody else's pieces, also those that a guest holds, go on as the whole did at that spot: with its speed and its turning, by N2's `Stance.Piece`.
- The host made the cut later than its moment: by the guest's way to the host and about two frames, 60 to 110 ms. Its first news about a new piece comes when the piece has settled, three host frames and at most 40 ms later. So a new piece goes on by itself for about 0.1 to 0.17 s, and then flies off as it does on the host.
- What has to fade then is only what the host's game did differently in that time: a few centimetres.

**Why the game's own speeds can't be used.** (read) When a group splits, the side with more parts keeps its body. The other side gets a new one, and its speed is the sum over the new parts divided by *all* its parts. A loose group of ten with one freshly cut part in it goes on with a tenth of the old speed, and one without any stands still. That happens on the host, and it is the truth there. A guest would get it wrong in its own way, as its parts are cut at another moment.

A part can also have a push of its own when it is cut (`ForceOverTimeAsset`). That one stays everywhere. A followed part is steered over it. (read)

## When something goes wrong

| What | What happens |
|---|---|
| A cut arrives after its moment | Made at once, in order. The beam was in time, so the cut trails by that much. The log counts it |
| The packet with the cut is lost | As above, by one round trip + 30 ms: 90 ms as played, where it happens to one cut in 2,500. At `Far` 180 ms, one in a hundred. Lost twice at `Far`: 0.36 s, one in 14,000 ([why that may stay](#the-few-cuts-that-come-late)) |
| Many changes at once | The game needs a few frames for each cut, about 30 cuts a second. They queue up, in order, and catch up |
| The host's frames are slow | Each frame of the host delays a cut, not the beam. At 45 frames a second it still arrives in time (worked out; a test demands it) |
| A player leaves | Their beams and sounds that still wait are dropped. Changes to the ship aren't: the host made them |
| A player's clock was wrong | Nothing waits longer than 0.6 s |
| Somebody joins | History has no moment and is made as fast as the game can |
| The host leaves | What still waits is made at once, in order, before the guest's own game decides. The host had done it already |
| A guest missed a change | As today, until N5 |

### The few cuts that come late

A cut that lost its packet trails its beam, and no buffer of 0.1 s can hide that: noticing the loss and sending again takes a whole round trip. How often, with the losses of the imitated connections (`Far` tried with two million cuts, the other worked out):

| Connection | Lost once: 0.09 s late, 0.18 at `Far` | More than 0.25 s late |
|---|---|---|
| As played | 1 in 2,500 | Practically never: even two losses are only 0.17 s |
| `Far` (150 ms, 1 packet in 200 lost) | 1 in 100 | 1 in 14,000 |

- **Who sees it:** those who watch somebody else cut. For whoever cuts, the part comes apart one round trip after the beam in any case, and a loss comes on top, as today.
- **What they see:** the beam at the right moment and in the right place, and the part comes apart a moment later. Nothing jumps, and nothing has to be put right.
- **The 0.18 s can be noticed** by who looks for it, one cut in a hundred with a player on another continent. Today every cut of the others comes apart from its beam.
- **The 0.36 s would be noticed.** It isn't mended because it is so rare: at a cut every five seconds all through a shift of 15 minutes, once in 80 shifts, and only at `Far`.
- **If it ever bothers anyone:** send each cut a second time, loosely, one frame later. Whoever has it already drops it by its number, which comes with N5. Then a cut is late only when both are lost, 1 in 20,000, and by 0.18 s. That costs the bytes of the cuts once more: at most 24 KB in the worst second on record. Not built now.

### Attacks on this page

- **A blast while a cut waits.** The host's cut 7 (moment 10.03) and a guest's cut 8 (moment 10.00): 7 is made 30 ms early. Hard to see: the pieces of 7 hang together until news about them comes.
- **I cut what a blast has just destroyed.** My preview shows. The host has no such part and says nothing. The preview goes after its time, as today.
- **A cut through a part that is flying apart for me already.** Cuts are seen from the part, so they fit wherever it is.
- **Someone melts a part all the time.** Then something always waits. So everything that asks today whether the list is empty asks whether something is *overdue* (`Behind`), or whether a cut waits (`Any`). Otherwise the preview of your own cut would never go, and groups would never be put right.
- **The part that the beam is on gets cut while the beam runs.** The beam stays where the part last was. It runs for `CutTravelDuration`, a fraction of a second.
- **355 changes in five seconds,** as on record: in the offline tests. They demand half of them within 50 ms and the last within 0.4 s.
- **News about a piece comes before the cut is made.** N2 keeps it. At a delay of 0.3 s and with 0.4 s of queue that is 18 states of the 64 there is room for.
- **Two cuts through one part in one frame, by two players.** As today: the second one waits on the host until the first is made, then goes through the pieces. Both keep their own moment.
- **The guest's cut is refused.** Only the preview was there.
- **Being hit by a blast that you moved away from.** It counts where you are when you see it. That is the owner's rule of "what I see is what happens", and it is the same for the host, who sees it at once.

- **A tank that looks frozen but isn't any more.** Frozen tanks can be cut, thawed ones blow up. The host looks every 0.5 s and tells it then. The timeline adds 0.1 s to that. Accepted: whoever cuts in that half second takes the risk today too.
- **`Cold` names a part that a waiting cut has yet to make.** It comes after that cut in the row. And the guest looks again every 0.5 s for what it didn't find.

**`Splash`** (a blast also freezes, burns or shocks players nearby; new in the first author's 0.19.0) is part of `Blast` and needs nothing of its own. Each player's PC works it out when it makes the blast, so at its moment: who sees themselves outside its reach isn't hit.

**Who decides that a cut hit a player** is the shooter's PC (owner's decision). That message, `Wound`, belongs to the damage work. What N3 gives it: a moment, so that the victim sees the beam and the wound together.

## What it costs

- **Network:** 5 bytes for each event, 41 for a beam. The worst second on record had 19 cuts and 90 joints, 24 KB: that becomes 25.3 KB.
- **Processor:** nothing waits: one test in a frame. In a chain, one look through at most a few dozen entries. No measurable cost.
- **Memory:** each beam or sound that waits makes one small object (about 100 bytes).

## Offline tests

`moments`, 2 tests: a moment on its way over real connections (whatever a guest says, it is theirs; the host's for another player; long ago for who joins), and which messages have one.

`agenda`, 10 tests: waiting, the order rule both ways, own cuts, answers without a moment, a wrong clock, the chain of 355, beams, packing, and a beam that goes along with its part. The longest one plays 1,000 s of shots, 1,100 cuts, through two imitated connections and a host that needs two frames for each cut. It demands that 95% of the cuts come within 45 ms of their beam, at the connection as played with the host at 130 and at 45 frames, and at `Far`. And it demands of **every single cut** that it comes within 45 ms, plus only the time that its own packets were held up on the way. So a late cut can't hide a mistake of ours behind the connection. Reached: 95% within 9 ms (20 with the host at 45 frames, 42 on bad Wi-Fi), and without what was held up the last one after 9 ms (31). At `Far` 27 of 1,107 were held up, and one of them came 0.33 s late, as it was lost twice. The design's 95% in the same physics step is the aim in the game; its viewer's own frames are in the 45 ms.

## Runs in the game

A new piece of `game-run.ps1`: **the game is a guest that watches.** The stand-in hosts and plays a recorded ship back, and a second stand-in is the player who fires. It needs `FakePeer` to give moments to what it plays back, and to fire.

| Run | Length | Passes when |
|---|---|---|
| 40 shots at a calm ship | 2 min | In the log: at least 38 cuts in the same physics step as their beam or the one after it, none over 0.1 s |
| The recorded chain (13 blasts) | 2 min | Same parts and groups at the end as on record. Half of the changes within 50 ms |
| The player's own cuts (E, 12 to 17) | as tonight | The time from shot to cut is no longer than tonight's |

New in the log every half minute, after the line about movement: `Changes: 41 in time, 3 early, 2 too late (at most 35 ms)`.

The shortest run that settles most is the first one. It also shows whether a stand-in's beam ends on the part.

## Not known yet

1. **Whether the frame's moment is right for a cut that the game makes in `Update`.** The FX start inside the shot's own call, and the split is asked for later, in a physics step (read). Each takes its own frame's time, so the distance between them is right to a frame.
2. **Whether the list of planes stays the same object on its way through the game.** `HandleQueuedSplits` puts the parts that a cut carries on into in its queue with the same `SplitInfo` (read), at most 15 parts a frame. `Cutting` tells by that whose cut it is. If it doesn't work, those parts count as the host's own and come about 0.1 s later. The log shows it as `Cuts` messages with two moments.

## What went

`Sharing`'s plain queue, and the force in the cuts that a guest's game makes. Nothing else.

It should follow N2 at once: between them, cuts come 0.1 s before the beam.

## What it leans on

- **`ship-explosions`:** a guest can't work out a chain by itself, so every blast and all it does come from the host. That is what this page takes for granted. Its recorded chain is the hard test above.
