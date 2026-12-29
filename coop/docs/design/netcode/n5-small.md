# N5: small and tough

The build-ready version of step 5 of the [netcode design](../netcode-design.md#bandwidth-with-four-players). Written 2026-12-23 against `cbe5249` of the refactor branch. It needs [N2](n2-timeline.md) to [N4](n4-owners.md), and the refactor's message table (R5).

**Where it stands (2026-12-25):** the tough half is in `src\`: [a missing change](#a-missing-change) and the writer in pieces. Of the small half, the [short record](#what-was-built-of-the-small-half) is in `src\`, inside today's `Moves`. The new messages (`Motion`, `Tags`) are still drafts: what needs no game compiles, and its offline tests pass. `Ship/Short.cs` is only pieces, which can't be compiled. **Not proven:** nothing has run in the game, or between two PCs. An independent reviewer went through the first version: 17 points, all settled here. What it costs is worked out from numbers measured in play, but the new code itself hasn't been measured.

## In short

- A moving group takes 26 bytes and not 85. One packet of at most 1.2 KB, 25 times a second, takes the place of up to four.
- When not everything fits, each guest hears first about what *they* would see most of. Far things may be a little off, by less than one step on the screen.
- On a home network, movement no longer waits behind a lost packet.
- A long message doesn't hold up movement, and a slow line isn't taken for a dead one.
- A guest that missed a change to the ship asks for it. If that doesn't help, it loads the ship again. Never "sharing is off until you restart".
- Leaving no longer freezes the picture for a tenth of a second.

| Draft | What it is |
|---|---|
| [`src/Core/Brief.cs`](../../../src/Core/Brief.cs) | Built: the short record |
| [`Core/Packing.cs`](../../../prototypes/netcode/Core/Packing.cs) | `Motion`, `Tags`, a player in a packet, what the numbers stand for |
| [`Core/Speaker.cs`](../../../prototypes/netcode/Core/Speaker.cs) | What one other PC has to be told, and what goes first |
| [`src/Core/Row.cs`](../../../src/Core/Row.cs) | Built: changes to the ship in their order, and asking for a missing one |
| [`src/Core/Pieces.cs`](../../../src/Core/Pieces.cs) | Built: how long messages go out |
| [`src/Core/Steering.cs`](../../../src/Core/Steering.cs) | N2's file: `Telling` now knows how far away the other player is, and how much a piece of news matters |
| [`App/HomeStream.cs`](../../../prototypes/netcode/App/HomeStream.cs) | UDP next to the stream on a home network |
| [`App/Writing.cs`](../../../prototypes/netcode/App/Writing.cs) | Pieces: what is left of the reader, leaving, and old news that is skipped |
| [`Ship/Short.cs`](../../../prototypes/netcode/Ship/Short.cs) | Pieces: what changes in N2's `Follow` |
| [`test/PackingTests.cs`](../../../prototypes/netcode/test/PackingTests.cs) | Offline tests |

## Differences from the design

| The design says | Here | Why |
|---|---|---|
| The record holds a short number, the shape and the turn, 28 bytes | Only the number, 26 bytes. A group gets **another number** when its parts or its owner change | Then an old record can't be taken for the new shape: nobody knows its number any more. And nothing has to be checked for each record |
| What is important is what is near, looked at, just knocked, just handled | How far off they have it, against what can be seen from there, times how long it has waited | A knock and a hand both show in it by themselves. Where somebody looks changes faster than the news gets there |
| The host refuses speeds over 100 m/s and places outside the bay | It refuses nothing about places and speeds | Measured after big explosions: parts at 496 m/s and 4.3 km away. A guest who wanted to do harm could always throw things about |
| `Rest`, a message of its own | The same `Tags` message, with a state that stands still | One message less |

## Messages

All numbers are little-endian. *Loose*: may get lost, is never sent again.

### `Motion`: loose, 25 a second, from each PC

It takes the place of `Pose`, `Relayed` around it, and N2's `Moves`. The host sends each guest a packet of its own, and passes on those of the other guests, unchanged but for the sender's number, straight from the network's thread.

| Field | Bytes | |
|---|---|---|
| Flags, sender, place | 1 | bit 0: a player is in it; bit 1: whole, so silence about a group means "still on its way as before"; 2 bits sender; 4 bits its place among the packets about this moment (always 0 now) |
| Visit | 1 | the number of the ship, 1 to 255 and round again. 0: this player isn't in a ship |
| When | 4 | session time in 0.1 ms, 119 hours |
| Number | 2 | counts up for each receiver |
| Length of the player | 1 | |
| Sets of bends | 1 | how many bodies' bends come behind the player ([N6](n6-bodies.md#in-motion)). 0 until then |
| The player | 31 to 97 | below. Players without a ship send this part only |
| Bends | 43 for a whole body | N6 |
| Groups | 26 each | up to the end, at most 1,180 bytes in all |

**A group's record**

| Field | Bytes | Step and reach |
|---|---|---|
| Number | 2 | what `Tags` said it stands for |
| Middle | 8 | 3 × 21 bits: 2 mm up to 2 km from the bay's middle. With the last bit set: 16 mm, up to 16 km |
| Turn | 6 | the three smaller of its four numbers, 15 bits each, and which one is missing: under 0.012°. The last bit: it coasts |
| Speed | 5 | 3 × 12 bits, and 2 bits for the size of the step: 4 mm/s up to 8 m/s, 16 mm/s up to 32, 64 up to 131, 256 up to 524 |
| Spin | 5 | the same: 1 mrad/s up to 2 rad/s, and four times as much each time, up to 131 |

The reach is what was measured: parts up to 4.3 km away and 496 m/s fast after a big explosion.

**A player**

| Field | Bytes | |
|---|---|---|
| Middle, turn, speed, spin of the eyes | 24 | as above |
| Jets | 2 | |
| Tool, beam, rope, splitsaw or stinger | 1 | 3 + 2 + 2 + 1 bits |
| Whom the grapple holds, strain, last throw taken | 3 | N4's *took* |
| Spare | 1 | bit 0: knocked out (N6). The rest is for the damage work: burning and so on. That needs 10 bits, so a second byte comes with it |
| With the splitsaw on: its turn | 2 | |
| With a beam: its end, and where on which part | 32 | N3's `On` and `OnAt` |
| With a rope out: its end | 32 | as today |

The guest's own part goes to the host with 0 m distance: it is passed on to everybody.

### `Tags`: certain, when something changes

Head: visit 4, when 8, whose groups 1, how many 1 (at most 200). Then for each group, 59 bytes:

| Field | Bytes | |
|---|---|---|
| Number | 2 | never 0. Counted by each PC for itself, and by the host for each guest |
| Name | 8 | the part it is named after |
| Parts, shape, turn | 12 | how many parts (0: it is gone), the last change to the ship that is in it, N4's turn. On a guest's `Tags` the host writes its own turn before it passes them on |
| Middle | 12 | seen from the part it is named after |
| Flags | 1 | bit 0: this guest gives it back to the host. Bits 1 and 2: for bodies (N6) |
| State | 24 | as in the record, without the number |

It is sent when a group is new, has other parts, a middle more than 1 mm elsewhere, another owner or turn; when it is given back; and once when it has come to rest. On a guest's PC the shape is the last change by which *this* group got other parts, or every cut by anybody would rename what they hold.

**Who joins gets one for every group:** as soon as their own packets say that they are in the host's ship. The same holds for whoever loads the ship again. Until then they get the players only. Who asks with `Where` about a group that isn't there gets a tag with 0 parts.

### `Again`: certain, from a guest

Visit 4, and from which change on 4. −1: the whole ship, as this guest loads it again. The host answers with the changes themselves, marked as past like those for a joiner.

### Around it

| Way | In front of `Motion` |
|---|---|
| Steam | 10 bytes, today's frame with a number for counting losses |
| Home network, UDP | those and 9: an 8-byte key, and one that says "I hear you" |
| Home network, stream | those 10 |

1,180 + 10 + 9 = 1,199 bytes, which goes through every network in one piece.

## Who is told what

For each guest the host has a *speaker*. Every second physics step it looks at all groups that the host moves:

1. **Is it news?** The guest has it further off than 5 mm or 0.1°, or than a **thousandth of its distance** to that guest's eyes. A thousandth is about one step of a 1080p picture. What flies fast may be off by 2 mm for each m/s, as the speed is rounded more there. N2's rules for repeating stay: twice more after news, and once a second without any.
2. **How much?** Waiting time × weight. The weight is how many times too far off it is, from 1 to 20. Saying something once more counts half, the word once a second 1.
3. **The packet is filled from the top.** What doesn't fit waits, and gains.
4. **While not everything fits,** the packet isn't *whole*, and silence proves nothing. What coasts is carried on for 2.5 s. What is pushed all the time, such as something in a hand, would be stopped after 0.25 s. So if it is near, it gets a word every 0.16 s, before almost everything else.
5. **A knock isn't a push.** Something that got another speed between two looks counts as coasting. Only when it happens in two looks in a row is it told as pushed. Otherwise every freshly knocked piece would stop in the air while its next word waits.

There are no acknowledgements. They would save the two repeats, but need a memory of every packet for every guest, and a lost packet would be noticed one round trip later. The word once a second mends what three losses in a row leave behind.

The sender goes on from what it **sent, rounded**, never from what it meant. So the rounding can't add up.

## When a number is unknown

`Tags` and `Motion` go different ways, so a record can be there first. It is kept (128 at most, the oldest goes) and used when the number gets its meaning. The tag has a state itself, so nothing is missing if it was thrown away. The host passes on a guest's `Tags` only for groups that it accepts. So the others never learn numbers for anything else, and ignore them.

## Home network

- One UDP socket at the port of the stream. The host has one for everybody, a guest one of their own.
- **The key** comes from the login: both sides work it out from the room code and the two random numbers. A stranger's packet is dropped. As with the stream, somebody who can listen in on the network can read along: no change.
- **Both ways are tried by themselves.** Until the other side says that it hears us, five empty packets a second go by UDP, and the real ones through the stream. After that, by UDP. After 2 s without that, back to the stream. Each side says "I hear you" only if it heard something in the last half second.
- If a firewall blocks UDP, everything is as today. One line in the log says which way is used.
- On Steam nothing changes: it sends loose messages that way already.

## The writer, the reader, leaving

- **A guest's packet is read whole before it is passed on,** the player in it too. Or one bad number would end the connection of those who get it, not of the one who sent it.
- **The ping** goes out only between two messages, never between two pieces.
- **Two queues, in turns.** Between two pieces of 16 KB of a long certain message the loose ones go out. On a home network without UDP they can't, as there is one stream only: they are dropped until the message is through.
- **Never more than 64 KB ahead.** The writer asks Steam how much the other side doesn't have yet, and waits. So a burst of cuts waits in our queue and not in Steam's, where movement would have to wait for its room.
- **Of `Cold` and `Hazards` only the newest waits.** Both tell everything there is, each time something changes, twice a second at most. When the turn comes of an older one, it is skipped. The newest keeps its place behind the cuts whose pieces it names. One goes out every 2 s in any case. `Rooms` isn't skipped: it tells only what changed.
- **A line is dead** when nothing at all gets out for 10 s, not when one message takes longer than that. (Today `SteamStream.Write` gives a whole message 10 s, however large.)
- **The reader** takes 32 messages at a time and sleeps 1 ms, not 2. Steam's library in the game has no signal to wait for. Arrival times are Steam's own already, so this makes news usable 1 ms earlier and nothing else.
- **Leaving** (made, `Session.Leave`): the goodbye goes into the queue, and the game goes on. A thread of its own waits until the others have hung up, 0.5 s at most, and then closes. Only when the game quits does it wait for that, 1.1 s at most: the game shuts Steam down next, and nothing may call it then. Whoever hosts or joins right after leaving begins when the old session is gone. On Steam the host's listener stays open until then, as closing it breaks off every connection that came in by it.

## A missing change

Changes have numbers and are made in order. Today a gap throws an error, and sharing is off until the game is restarted.

1. **It can't happen by joining any more.** Nobody is sent a change to the ship before `Level`, the parts and the history went out to them, in one go. ([Bug 3](../bug-hunt.md#3-coming-back-can-cost-a-guest-the-sharing-until-a-restart) of the bug hunt, read, not seen: a guest who comes back into the same ship can hear of change 57 while they have 40.)
   A guest who comes back begins where their own log ends. So the log has to count the changes that it keeps, now that `Row` decides.
2. **If it happens all the same,** the guest asks once with `Again`, and once more after 5 s in which nothing came.
3. **If that doesn't help,** it loads the ship again, as when the host starts a new one, with the line "Your ship got out of step with the host's. Loading it again." All numbers begin anew then
   - **What they held is given back** by the host at once, as if they had left: their new copy doesn't know of it, so it would never say that it is over, and nobody would move the part. The same when a guest's sharing ends by an error and they stay in the ship.
   - **In a career ship that begins in the Hab** their shift starts once more by itself, though by its number it is the one they were in (`Campaign.SameShip`). Their share of the pay goes on, as they never left.
   - Neither shows in runs 190 and 191: those are Free Play, with nothing held. Not covered: the host ends the shift while the guest loads.
4. After two of those in an hour sharing is off, as today: then something is wrong that loading doesn't mend.

A bad loose packet is dropped and counted. More than 20 in ten seconds end the connection. Places and speeds out of bounds can't be written down any more, so those checks go.

## The numbers, and why

| | Value | Why |
|---|---|---|
| Room | 1,180 bytes | With everything around it under 1,200, which is Steam's limit for one piece |
| Place | 2 mm | The rule for news is 5 mm. Its worst rounding is 1.7 mm |
| Speed | 4 mm/s | After the second until the next word that is 3.3 mm at worst, with drag. With the place's 1.7 that is just the 5. What turns and is long may get a word more than it needs |
| Swift | 2 mm for each m/s | Above 8 m/s the step is four times as large: up to 13 mm in that second. Nobody sees that on something so fast |
| Sight | 0.001 | One step of a picture 1,080 high is 0.0011 to 0.0013, with a view of 60 to 70° from top to bottom (which the game has, wasn't looked up) |
| Weight, 20 at most | | Something far off can't push out everything else for good |
| Often | 0.16 s | Less than the 0.25 after which a held thing is stopped, with room for one lost packet's delay |
| Wait for a tag | 128 records | Three packets |
| Ask again | 5 s | A thousand changes, a third of them cuts of 700 to 920 bytes, are 300 KB: 1.2 s at 256 KB/s |

## When something goes wrong

| What | What happens |
|---|---|
| `Motion` is lost | News was in three packets, and once a second there is a word anyway |
| It overtakes `Tags` | Kept until the number is known |
| A record with an old number | Unknown, dropped |
| `Tags` waits behind a big message | At most 64 KB: a quarter of a second at 256 KB/s |
| The host has a long frame | Guests' packets go on all the same. The host's own things coast. New *tags* of guests wait for the frame to end, as the host has to agree: what a guest took hold of just then is seen that much later |
| Somebody joins | A tag for each group: 59 KB for 1,000 |
| UDP stops working, in one direction or both | Up to 2.5 s of coasting, then the stream |
| `Cold` is large | It goes in pieces of 16 KB, and movement in between. An older one that still waits is skipped |
| Garbage arrives | Any 24 bytes are a valid place and speed. Other lengths are refused |

### Attacks on this page

- **800 parts at once.** 41 to 44 records fit, so 1,025 to 1,100 a second. Each of 800 gets its turn every 0.7 s, those nearby at once. In the tests: 620 groups with 1.1 knocks a second each, where half of what there is to say doesn't fit.
- **A cut makes 800 new groups.** It can't: the most in one second of a recorded explosion was 19 cuts, some 40 new groups, 2.4 KB. A joiner's 1,000 groups are 59 KB, and movement goes out in between.
- **A guest gets close to something that was far.** What was 4 cm off at 40 m is news as soon as they are nearer: the next look finds it. It is corrected over 0.12 s, as every difference.
- **A guest with a scope, or a wide screen.** The game has no zoom. On a 4K screen one step is half as large, so far things may be two steps off. Nobody sees two steps on something that drifts.
- **The numbers go round.** After 65,535 new numbers for one guest. Numbers in use are left out. In the tests, with 70,000.
- **A guest whose clock jumps.** N2's `Source` looks at the packet's time, before anything in it is used.
- **The owner changes while packets are under way.** The old one's number stands for the old turn, which N4 refuses. The new one's tag brings the new turn.
- **Both ends of the home network think differently.** Each side only decides about what it sends, and only by what the other says it hears.
- **Two players behind the same address,** or a PC with two network cards. Packets are told apart by their key, not by where they come from. The answer goes to where the last one came from.
- **A gap while the answer to a gap is on its way.** The answer has everything from the gap on, in order, and later changes come behind it in the same queue.
- **A thousand changes are asked for, and the guest takes longer than 5 s.** Every change that comes in starts the wait again.
- **A long message through the stream, and movement dropped for so long.** On a home network 8 MB take under a second. Only without UDP.

## What it costs

**Network, the host to each guest,** with what is around it:

| | Groups moving | KB/s |
|---|---|---|
| Nothing but the four players | 0 | 3.8 |
| Calm flight after some cuts | 130 | 7.2. Measured today: 80 to 121 |
| The second after a large cut | 336 | 30, then 12.5 |
| Worst seconds of a big explosion on the largest ship | 900 to 1,050 | 29.8 for the packets, 2.6 for the other two players, up to 5 for what they hold: **38** |

How: 25 packets × 51 bytes for each of three players; 26 bytes for each group once a second; three more for each knock (measured: 0.86 a second for each group right after a cut, 1.12 at most in an explosion). Cuts and joints come on top, 25 KB in the worst second on record. For three guests that is 0.9 Mbit/s at the worst, as the design wants. A guest sends 1.3 KB/s, and 0.65 for each group they hold.

**`Cold`** (what is frozen, weak, leaking or radioactive; new in the first author's 0.19.0) has 12 bytes, and 8 for each frozen part, 12 for each weak one, 33 for each leak, 122 for each cloud. With 100 weak parts, 30 frozen, 20 leaks and 5 clouds that is 2.7 KB, so 5.4 KB/s to each guest while it changes all the time. Those counts are a guess: a run with a big explosion has to say. Its limits allow 118 KB, which would be 236 KB/s, about all that Steam's line takes. **If the run shows more than 5 KB for one message,** it should tell only what changed, as `Rooms` does.

**What one guest may have passed on:** since 0.19.0 200 messages a second, 3,000 at once, and large ones count more. `Motion` goes past that count, as `Pose` does today, and so does `Pulled`. `Gripped` and `Knock` count, as the others hear what comes of them. A `Knock` goes out once for each pair in 0.1 s, so ten pairs at once are 100 a second. With the 125 that a game sends when all peaks together that is more than 200, and the 3,000 last two minutes.

**Processor** (estimated from N2's measured parts): the host's look 1.3 µs for each moving group, and 0.5 for each guest. With 336 groups 0.9 ms, 25 times a second; with 1,050 it is 2.9 ms, plus 0.3 ms for each guest to sort. What rests isn't looked at once every guest knows it (`Speaker.Quiet`). If the game shows more than 2 ms, look at every second group each time, which doubles the delay of far ones only.
A guest reads 1,100 records a second at about 1 µs: nothing.

**Garbage:** one packet of 1.2 KB in memory is used again and again by the host's writer. On the way in one array for each packet stays, 30 KB/s at most. Today it is up to 121 KB/s, three times over.

## Offline tests

`packing` 6, `speaker` 4, `lane` 2 tests. The row and the pieces have theirs in `test\ChangeTests.cs`. `lane` uses this PC's own network without leaving it, takes about 2 s, and waits up to 20 s on a busy PC. N2's judge has to send `Tags` and `Motion` in place of `Travel`, with the same limits; how is at the end of `PackingTests.cs`. Its `TellMany` goes. Three stand-ins for a stream need the new `SendLoose`: `RoughStream`, `Mute`, `LateLook`.

What `speaker` demands: in the worst explosion 95% of near groups are off by under 2% of their distance, no group goes without a word for longer than it is carried on (2.5 s), nothing near that is taken for pushed waits longer than 0.3 s, 20 drifting things make no more than 1.6 records a second each, nothing is said about what rests, and after 10% loss everything is right again.

## Runs in the game

Tonight's baseline is `refactor-frame-1-tonight.md` in the shared notes, read with `tools\game-results.ps1`.

| Run | Length | Passes when |
|---|---|---|
| The calm cuts of tonight's movement runs, 10 minutes | 10 min | To each guest under 10 KB/s on average, 40 in the worst second. Sharpness as after N2, within 10% |
| The big explosion on the largest ship, `-Calm` if it exists | 5 min | The same limits. Within 10 m worst 1% under 10 cm off, further away under 2% of the distance |
| A home network with one packet in fifty lost: `Rough` in front of both ways ([what has to change in it](../../../prototypes/netcode/App/HomeStream.cs)) | 3 min | Never standing still for want of news. Today: 0.2 to 0.3 s for each lost packet |
| The same with UDP blocked in Windows' firewall | 1 min | It plays as today, and the log says so |
| The stand-in leaves out one change on purpose, in the middle of the recorded chain of explosions | 1 min | `Again`, and the ship is right after under a second |
| It leaves out the answer too | 2 min | The ship loads again, and sharing goes on |
| The stand-in leaves and comes back 20 times into the same ship while the host cuts | 5 min | No gap at all |
| Leaving the session, 5 times | 1 min | No frame over 30 ms |

In the log, every half minute: `Motion: 41 groups, 212 records, 0 left out, 9 KB/s, 1 lost, 0 unknown, by UDP`.

## Not known yet

- **How much Steam takes at once.** By Valve's published code the limit is 256 KB/s for each connection unless a program changes it; not checked in the game's version. Whether the game does was not found in its code. Look at the largest value of `m_nSendRateBytesPerSecond` in the first run.
- **Whether a home network's Wi-Fi really loses packets** often enough for UDP to matter. The recordings are all from Steam. **Settled on 2026-12-23:** UDP at home is built last, and only if such losses are measured.
- **How much of the processor time is real:** the 0.5 µs is an estimate.

## What goes

`Msg.Pose`, `Msg.Moves`, `Msg.Relayed` around positions, `Peer.Poses`, N2's `Core/Travel.cs`, `Posed.ToBytes` and `From`, `Follow.Story`, `ShipLog.Take`, `SharingFailed` for a missing change. The sleep in `Session.Dispose`.

## Order of work

1. `Packing.cs`, `Speaker.cs`, `Row.cs` with tests. 2. `Motion` and `Tags` in the place of `Pose` and `Moves`: needs a protocol number. 3. `Again`, and joining in one go. 4. The writer and leaving. 5. UDP at home.

Steps 3 and 4 don't need N2 to N4. They cure bugs that are in the game today, so they went first.

## What was built of the small half

`Moves` keeps its form, and each group in it takes 55 bytes and not 85: its state is the 24 bytes of [the record](#motion-loose-25-a-second-from-each-pc), and the rest is as before. 21 groups fit in a packet and not 13, so two packets do more than three did: at most 59 KB/s for each guest, and 85 before.

**What lies still stays where it is.** Three rules see to that, and the group `packing` in the tests tries each:

- The sender compares with the rounded numbers, so nothing adds up. Rounding what is rounded changes nothing: 40 PCs can hand a part on, and it lies where the first one put it. For that a turn is rounded twice: when two of its four numbers are nearly the same, the first time can change which of them is left out.
- "Off by more than 5 mm" is never finer than the rounding itself (`Brief.Blur`). On a long hull a turn of 0.01° is 1 to 2 cm at the far end, and 2 km out a step is 16 mm. Without this rule, 46 of 100 such hulls would have been told about 25 times a second for ever.
- While it lies there it is told in the same words, so trembling can't send it to and fro between two steps.

**Left out, on purpose (the planning session, 2026-12-25: "Optimal can come later"):**

| What | What it would bring |
|---|---|
| `Tags` and `Motion` in place of `Moves` and `Pose` | 26 bytes for a group and not 55. The player in the same packet, so one packet a look and not two |
| `Speaker`: each guest is told by what they see | Far away it may be further off. That near and fast pieces go first is [in without it](#near-and-fast-first) |
| The bends of a body in these two | [N6](n6-bodies.md#for-now-moves-and-bends) sends a small message of its own |

**Looked at again on 2026-12-27, for the next version: still left out.** Two evenings on two PCs and 47 rounds of test runs say:

- **Nothing waits in normal work.** On the evening with 0.53.0 at most 10 groups moved at once, and none of the 22,252 messages got lost.
- **After a big explosion there is a queue.** When a reactor went up on the evening with 0.52.0, the log counted 8,051 that had to wait. By the rules of `Teller` that is about 390 pieces that start at one moment: half of them are told within 0.2 s and the last one after 0.3 s. For 1,050 groups, the worst on the largest ship, it would be 0.5 and 1 s. That is worked out, not measured.
- **More players don't make the queue longer,** as all get the same packets. They cost upload: 59 KB/s for each guest at the worst, 1.4 Mbit/s for three.

So what a player could notice was that some pieces of a very large explosion set off up to a second late. The cheap cure needs no new message, and it is in: [near and fast first](#near-and-fast-first). Four real PCs on the largest ship have still never been tried.

They are less upload and nothing else, for new messages in the stand-in, the recordings and some 60 places of the tests. **What brings them back is one measurement: four players on the largest ship (1,211 parts), in a big explosion.** If the log says `had to wait` for more than a moment there (the line `Movement:`), or a player's upload can't take 59 KB/s for each of three guests, they are worth it. The drafts and their tests stay in `prototypes\netcode\`.

### Near and fast first

An explosion sets everything off in one moment, and then nothing has waited longer than anything else. So the order was that of a list, and the piece in front of somebody's visor could be the last. Now `Teller` gives each piece a start on the others, by how fast it goes wrong on the screen of the nearest other player: how much its speed has changed since the others were told, divided by its distance. That is one number for near and for fast, and also for what has just stopped. A large piece is as near as its end, and what begins to turn counts by how fast its end goes. Whoever the explosion killed still looks on, out of their body.

- **Half a second at most** (`Teller.Start`), half of that at one radian a second. So nothing far away waits for ever: what becomes news half a second later never passes it.
- **The number of packets stays the same,** and the last piece is told as late as before. It is only one that hardly anybody can see move.
- **By a sum for 1,050 pieces at one moment** and a player beside the ship: the worst one looks some 17° wrong until there is word of it. Without this rule a piece beside them has flown past by then. The test "near and fast ones first" in the group `telling` does the same sum with the real `Teller`.
- With nobody else in sight, only the waiting counts, as before.

## What was left out of the tough half, and why

- **"Nobody is sent a change before the ship":** the guest throws away what came before `Level` since R5, which cures the same bug. If one is missing all the same, `Row` asks for it.
- **Leaving without the hitch of 0.1 s, reading 1 ms earlier, and skipping old `Cold` and `Hazards`:** they make it smoother, not right. They come when somebody notices, or a measurement says so.
- **UDP at home:** last, and only if losses are measured (settled on 2026-12-23).

## What it leans on

- **`ship-explosions`**: only for `-Calm`, without which two runs of the big explosion can't be compared.
- **N6** puts bodies into the same packet: each piece is a group like any other, and how its limbs are bent comes behind the player.
- **N7** of the design (who is who after a reconnect, by Steam's id or a stored number) is in none of these pages. It wasn't asked for, and nothing here needs it.
