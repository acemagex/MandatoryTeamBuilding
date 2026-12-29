# N2: one shared moment for everything others do

Step 2 of the [netcode design](../netcode-design.md#the-timeline). Designed on 2026-12-23, built on 2026-12-25 on top of [R15](../refactor-steps/R15-sharing.md).

**Where it stands (2026-12-25):** it is in `src\`, and all offline tests pass ([what they reached](#offline-tests)). **Not proven:** nothing has run in the game. Numbers marked *measured* come from logs and recordings, *worked out* from those, *read* from the game's code. Everything else is a choice.

## In short

- Every PC shows what others move at one and the same earlier moment, about 0.1 s ago. Players, what they carry and loose parts can't drift apart on the screen any more.
- A PC tells about something only when the others would guess wrong. Silence means: it goes on as before.
- What turns out wrong fades in a quarter of a second. Nothing is teleported, except after more than 5 m.
- What is held or just thrown is moved by the player who did it, until it is slow and untouched for a second.

| File | What it is |
|---|---|
| [`src/Core/Courses.cs`](../../../src/Core/Courses.cs) | A state, how it goes on by itself, and the path between states |
| [`src/Core/Playback.cs`](../../../src/Core/Playback.cs) | How late packets are, the delay, the moment that is shown |
| [`src/Core/Steering.cs`](../../../src/Core/Steering.cs) | What there is to tell, and how a body goes along a path |
| [`src/Core/Travel.cs`](../../../src/Core/Travel.cs) | The message, and filling packets |
| [`src/Core/Shown.cs`](../../../src/Core/Shown.cs) | A player's position with speeds, and another player as shown |
| [`src/Ship/Movement.cs`](../../../src/Ship/Movement.cs) | The game's bodies: steer them, read them, tell about them. The draft called it `Follow` |
| [`src/Players/OwnPose.cs`](../../../src/Players/OwnPose.cs) | Where this player is after a physics step |
| [`App/Order.cs`](../../../prototypes/netcode/App/Order.cs) | Pieces: the writer, which N5 builds. What it says of the order in a frame is in `src/App/Moments.cs` |
| [`test/PathTests.cs`](../../../test/PathTests.cs), [`test/JudgeTimelineTests.cs`](../../../test/JudgeTimelineTests.cs) | Offline tests |

The files in `Core` know nothing of the game. Nothing else has to name them.

**One change to a class that stays,** `SessionClock` in `Timeline.cs`:

- In 0.50.0 a guest's clock goes by the quickest of the last 16 pings. On bad Wi-Fi (40 ms of wobble) that one is itself up to 9 ms wrong, and changes every few seconds. Something carried at 5.6 m/s was 5 cm off its path because of it.
- From now on it goes by the mean of the 8 quickest of the last 64, leaving out any that took over 20 ms longer than the quickest. That is 4 ms at worst (worked out).
- A clock that really was put elsewhere is noticed as fast as today: when the last 16 pings say something more than 30 ms different, the older ones are dropped.

The names `Course`, `Stance` and `Travel` are for a path, a state and the message `Moves`: `Path`, `State` and `Movement` are taken, by .NET, by the career files and by a test.

## Five differences from the design

| The design says | Here | Why |
|---|---|---|
| "Only news" comes in N5 | It comes now | With speeds and 25 a second, 655 moving groups would be 1.3 MB/s for each guest (worked out). N5 keeps the short records, priorities and UDP |
| Thrown parts stay with the thrower from N4 on | From N2 on | Today they go back after 1 s. With a delay the copy would jump back 1 to 3 m at that moment |
| The old way stays behind a switch for a version | It goes at once | The messages change, so both would need their own. Tonight's runs of 0.19.0 are what we compare with |
| A coasting part goes on for 1 s without news | 2.5 s | It is told about once a second. When packets are full, a second passes with nothing wrong, and it would freeze in the air |
| The state before a knock is sent along | It isn't | Silence already tells it: the last packet that said nothing proves the old path held until then |

## Messages

Sizes are without the frame around them: 10 bytes of ours and about 50 of Steam's.

**`Moves`**: loose. Replaces the `Moves` and `Held` of 0.50.0.

| Field | Bytes | |
|---|---|---|
| Visit | 4 | The ship |
| Time | 8 | Session time at the end of the physics step, seconds |
| Number | 2 | Counts up for each PC, and starts again after 65,535. 0 in one that has to arrive |
| By | 1 | Whose PC moves these. The host passes a guest's packet on with its time and number unchanged |
| Nth | 1 | Its place among packets with the same time |
| Whole | 1 | The last of those, and nothing had to wait for room |
| Count | 1 | 0 to 14 |
| Per group | 81 | As before: name 8, number of parts 4, place 12, turn 16, speed 12, spin 12, middle 12, shape 4, holder 1 |

In `holder`, the low four bits are who has it (player + 1), and 0x80 says *on a rope or thrown*, as before. New are:

- **0x40:** nothing pushes it.
- **0x20,** from a guest: it is yours again.
- **0x10,** from the host: this is no group of its own here, only an answer to where that part is.

- **How often:** every second physics step, so 25 times a second, also when empty. Below 25 frames a second: every frame.
- **How many:** at most 14 groups in a packet (1,152 bytes) and 3 packets at a time, so 85 KB/s. The longest waiting goes first.
- **Certain instead of loose:** taking hold, letting go, and lying still for 0.3 s. Everything else may get lost.
- **The host passes a guest's packet on the way it came:** a certain one certain, a loose one loose. A certain one has number 0, and among the loose ones it would break the row.

**`Pose`**: loose. As before, plus number 2, speed 12 and spin 12: 90 bytes, 122 with a rope. A beam adds nothing, as there is always room for its end. 25 times a second, from the same physics step as `Moves`.

**Gone:** `Held`, the byte for the old movement, and the slot that kept only the newest position.

Protocol 110.

## Who changes what

**Telling**, one for each group that this PC moves:

| State | It tells | It ends when |
|---|---|---|
| Unknown | At once | It was told |
| News | In this packet and the next two | The guess fits again |
| As guessed | Once a second | Off by 5 mm or 0.1 degrees. For a part longer than 11 m: 2 cm at its end |
| Still | Loose at once, certain after 0.3 s, then nothing | It moves |
| Held or roped | As above, but still once a second when it lies still | It is let go |

**Following**, one for each group that another PC moves:

| State | The body | It ends when |
|---|---|---|
| Free | Goes its own way: nothing is known about this moment | The first state's moment has come |
| Steer | Gets the path's speed, plus 15 times a second what is missing, at most 10 m/s | |
| Rest | Is left alone within 3 mm and 0.2 degrees, so that it can sleep. Only once the newest state has been shown | News, or something here bumps it |
| Hit | Its speed changes by at most 0.5 m/s a step for 0.15 s, after a hit that changed it by over 1 m/s | Time |
| Stuck | Goes through things, after 0.5 s of being over 0.2 m off without getting closer. **Sooner the further off it is** (since 2026-12-27; from 1 m on at once), when its path is known and no wrong guess still fades, something held it in three steps, and no player here, nothing that they move and no body is near its way. What a guest pushes with a part in their hands gets less of that push at the host, as the part goes through it sooner there: the log line `Held up:` tells how often that is | Within 5 cm, or 1 s |
| Put | Is put there: over 5 m off | At once |

**Owner:** the host, except for what a guest holds, has on a rope or has thrown. A thrown group goes back when it was slower than 0.5 m/s and untouched for 1 s, or after 10 s. The guest says so in a message that arrives, so the host waits 3 s for a word instead of 1 s. The older rules of who gets a part stay until N4.

## In a frame

1. **Before the first physics step:** take in every `Moves` and `Pose`, by the time they arrived. Then move the playback.
2. **In each physics step:** steer every followed body for the end of that step.
3. **In `Update`:** the messages about changes. If two steps have passed: read the own bodies and the own player, both after the same step, and send.
4. **Last:** draw the other players at the playback's moment.

Why parts and players fit together: a body is steered to where the path is one step *after* the playback. Unity then draws bodies one step late. So both are drawn at exactly the playback's moment. (worked out; the offline test "a player and what they carry stay together" checks it)

**The player is read from their body, not from the camera.** The camera is drawn up to a step late, and a load at 5 m/s was 10 cm off its holder's hand because of it. The game turns the player with `Rigidbody.MoveRotation` once in a frame (read), so the turning speed is worked out from two steps.

## The numbers, and why

| Number | Value | Reason |
|---|---|---|
| Delay | slowest 2% over 20 s, + 40 ms, + 25 ms | The design, with 20 s in place of its 8. The 40 ms are the time between two packets, always the same: see below. The 25 ms are the step ahead and 5 ms to spare |
| The delay changes | up at once, down only when it is over 10 ms too long | Each millisecond of change shifts what is carried at 5 m/s by 5 mm. In the first 8 s with somebody it goes both ways |
| A clock was put right again | when the moments go on by 0.2 s more than the time between two packets | What was late by the wrong clock says nothing about the connection, so it is forgotten |
| Its limits | 60 to 300 ms | The design |
| Left out of it | over 240 ms late, back in under 200 | The design's 200 ms on the way, and 40 between packets. The gap stops switching to and fro. That player is shown with a delay of their own, up to 0.5 s |
| Playback | 4% slower, 2% faster, jumps over 0.25 s | The design. Nobody sees 4% |
| Carried on without news | 2.5 s when nothing pushes it, else 0.25 s; slows down over the last 0.1 s | See the differences. Drag takes 10% a second, and is in the sum |
| Drag | 0.1 a second, for speed and spin | Measured on 687 flights: 0.098 to 0.100 |
| News at | 5 mm, 0.1 degrees | The design: under what one sees at arm's length |
| Told again | after 1 s | Two may get lost before a coasting part stops |
| Repeats | 2 | Three in a row get lost once in 125,000 times at 2% loss |
| Fade | 0.12 s, at most 10 m/s; 2 m/s within 1 m of this player | The design |
| Fade when a coasting part goes to another PC | at most a quarter of its speed, and at least 1 m/s | Two PCs never agree to the centimetre. Nobody should see a thrown part brake because its owner changed |
| The moment shown jumps | by more than 0.05 s between two physics steps, or for a player between two pictures | It belongs to a player with a delay of their own from now on, 0.3 s longer for example. At 5 m/s that is 1.5 m. It goes on from where it is shown, and the rest fades as above. Without this rule it would fly back at 5 m/s (found with N6) |
| Put elsewhere | over 5 m more than its speed allows since the last state | Measured from its speed and not from where it was expected: after a pause that is anywhere |
| Pushed out of things | 1 m/s for what is followed | The design. The game has 10 |

**Why the 40 ms are fixed.** The first drafts took the time that really was between two packets. After a slow frame that is 60 ms, after a lost packet 80. If about one packet in fifty is like that, the "slowest 2%" are sometimes these and sometimes not, and the delay goes up and down by 20 ms. That moves a carried part by 11 cm. To carry it on by itself for those 20 ms is only 2 mm off. A model of ten connections with twelve seeds each said the same: at most 18 mm off in the worst 1%, and 27 on a PC where 3% of the frames are slow.

What it costs: after a bad while the delay can stay up to 10 ms longer than it has to be.

## When something goes wrong

| What | What happens |
|---|---|
| One packet lost | Nothing: the delay covers it, or the next one repeats it |
| A few in a row | Coasting parts go on right. Held ones slow down after 0.15 s. The difference fades |
| Packets overtake each other | Each group takes what is newer than what it has |
| A packet of a look is lost | The others don't count as "that was all", so silence proves nothing for that moment |
| One player's connection gets slow | Only that player and their parts are shown later |
| The host stands still for half a second | Coasting parts go on for that long and then glide back, at 5 m/s by 2 m. Everything did stop there, so there is no right answer. The other choice is to stop at once, which every hiccup would then show. **Settled on 2026-12-23:** they fly on. The owner is told, and can still change it |
| A guest's own game stands still | On return its playback is behind by less than it stood still, and speeds up or jumps |
| A clock is put back | What the sender says next counts at once, and the difference fades. What lies still stays |
| News about a piece that isn't made here yet | Kept, up to 64 states, and used when the cut is made. Until then the old piece stays on its old path |
| A cut | A new piece goes on as the whole did at that spot, turning included, until its first own state. The game itself would give it a wrong speed: it adds up the speeds of the new parts and divides by all of them (read) |
| Somebody joins late | The host sends every group once, certain (`Movement.Story`), after the changes. What is certain is kept while their ship loads (`Early`), as today |
| The host refuses a guest's record | It forgets what it told that guest about the group, so the guest hears the truth at the next look |
| The host leaves, or the sharing breaks | `Movement.Decide` or `Stop` gives all bodies back to the game. Damage by impacts counts again, as that only looks whether this PC follows a host |
| A guest leaves | Their parts are the host's, from where the host has them. For the other guests that differs by up to 0.2 s of movement, and fades |
| The host has more to tell than fits | The longest waiting goes first. With 620 moving groups each gets its turn every 0.6 s (worked out) |
| A body sleeps | One question to Unity for each step, nothing else |

### Attacks on this page

- **A cut while two players pull.** Nothing new yet: the first one keeps it, as today. N4 solves it.
- **An explosion during a hand-over.** The host moves the group from its next step on. What the guest still sends about it is refused, as its shape is old, and the guest hears so with the next record. Until then the guest pushes on for one round trip, about 0.1 s.
- **A guest whose clock jumps by 1.5 s.** Its packets seem 1.5 s late or early. Late: it gets a delay of its own, at most 0.5 s, and its parts are guessed at until its clock is right again, after about 3 s of pings. Nothing should move faster than its own speed + 10 m/s; the tests demand that for 0.2 and 1.5 s, both ways.
- **A part falls asleep on the guest but moves on the host.** The next record wakes it, and it stays awake until that record has been shown: that is a tenth of a second later, and the one after the next may take a second. (The first draft fell asleep again in between. Found with N6.) The other way round, news of standing still is certain, so it can't be missed.
- **800 parts at once.** The test's limits: half of them within 5 cm of the truth, 95% within 1 m, never over 90 KB/s. The blast that caused it hides that, and it is gone after about 5 s. N5 makes it better.
- **Two names for one group.** The bug hunt found that an old answer to "where is this part" can pull a group back for good ([bug 13](../bug-hunt.md#13-a-part-that-was-joined-again-goes-back-to-an-old-place)). Here a group only follows its own name's path, and a name that is gone takes its path with it. That bug can't happen any more.
- **Three packets lost in a row, with a knock in the first.** The part flies on by the old path for up to a second and then comes back. Accepted: once in hours at the loss we measured (0.015%).
- **The host's frames take 100 ms.** 10 packets a second. The delay stays as it is, and everything is carried on by itself for up to 60 ms. That is 1.4 cm off where somebody pulls hardest (8 m/s², worked out).

## Impacts count once, for now on the host

A guest's followed parts bump into things too. For single parts a patch of ours already leaves the wear to the host (`Fires.BeforeWorn`). Since 0.50.0 it does so for things made of several parts too ([bug 6](../bug-hunt.md#6-knocks-wear-things-down-on-a-guests-pc-only)). That patch stays, as it also covers wear that has nothing to do with impacts. This step takes care of what goes past it ([what that is](n0-guesses.md#6-impacts)), and of the work for nothing.

- `HierarchyCollisionListener.HandleCollision` looks at the relative speed, then calls `TryApplyImpactDamage` for both parts, then `HandleECSCollisions` (frozen parts shatter, openings fail), then makes sparks and sound. (read)
- On a guest, a prefix leaves out the first two. Sparks and sound stay.
- **Not for a part without a name.** That one exists only here: a demolition charge that this player threw. It is `HandleECSCollisions` that makes it stick to what it hits. (read) The first draft left the method out for everything, so no guest's charge would have stuck any more.
- So from N2 on a guest's own part does no damage on impact, but the host's copy, 0.1 s later, does. N4 gives it back to the one who holds it.

Good to know for later: impact damage doesn't depend on force. It needs a heavy enough *other* body and enough speed, and grows with speed only. There is a pause between two damages to the same part. A player's own body has no such pause. (read)

## With the first author's 0.19.0

Its content comes in before R4. For this step nothing changes in the messages:

- **Leaks** are told from the part itself, so they fly along with it. They don't push it: none of the game's systems for leaks calls a force (read).
- **Radioactive clouds** stay at their place in the bay, as in the host's game.
- **Strength.** The host now tells what is left of every damaged part that can spark or leak (`Cold`). So a guest's part that no longer takes damage by itself still sparks and smokes, up to half a second after the host's.
- **Pushes, throws and tethers** between players are worked out by the one who is pushed. A guest's own movement is still theirs alone.

## What it costs

Four players, the largest ship seen: 1,211 parts. Moving groups per second after a start are measured on ships of 802 to 1,002 parts, once calm and once with a big explosion.

**Upload of the host, for each guest** (worked out: moving × 81 bytes × (once a second + 3 for each knock), at most 85 KB/s):

| Moment | Moving | Knocks each a second | Parts | With three players' positions |
|---|---|---|---|---|
| Calm, 9 s after the start | 336 | 0.86 | 85 KB/s, full | 94 KB/s |
| 14 s | 138 | 0.30 | 21 | 30 |
| 35 s | 29 | 0.02 | 2.5 | 12 |
| Worst seconds of a big explosion | 620 | 1.1 | 85, full | 94 |
| The same on the largest ship | 900 to 1,050 | 1.1 | 85, full; each group about once a second | 94 |

For three guests that is 2.3 Mbit/s for some seconds, and about 0.3 Mbit/s after half a minute. Version 0.19.0 sends 80 to 121 KB/s to each guest for as long as 130 groups drift (measured). The design's target, under 40 KB/s, comes with N5.

A guest sends 2.5 to 5 KB/s.

**Processor**, on the PC the measurements come from:

| | 150 moving | 620 moving | How |
|---|---|---|---|
| Guest, steering | 0.17 ms a frame | 0.7 ms | 2.1 µs a group and step today (measured), about 3 with the path's two lookups (estimated), 50 steps a second at 130 frames |
| Host, looking for news | 0.06 ms a frame, in steps of 0.3 | 0.25, in steps of 1.2 | about 2 µs for each group, 25 times a second (estimated). Today a send takes about 4 ms (measured) |

The target of 0.5 ms holds, except for a guest in the worst seconds of a big explosion. No garbage for each group, but each full packet makes about 8 KB: a stream that grows by doubling, its array, the frame. With 75 packets a second that is 0.6 MB/s, for some seconds. Giving the stream its size from the start halves it; N5 packs into one buffer that stays.

## Offline tests

`paths` 13, `playback` 6, `telling` 6, `steering` 10, `shared` 7. All take their time from the test, so a minute lasts about a second, and a busy PC changes nothing.

What `shared` demands, over 60 s at the connection as played (57 ms), `Far`, a bad Wi-Fi and a home network:

| | Limit | Reached (2026-12-24) | 0.19.0 in the same judge |
|---|---|---|---|
| Speed wrong, average and worst 1% | 0.1 and 0.4 m/s | 0.07 and 0.20 | carried 0.40 and 1.03, knocked 2.59 and 12 |
| Off its path, worst 1% | 30 mm; knocked 125 mm | 14 mm as played, 22 Wi-Fi, 26 with somebody far away; knocked 6 | carried 138, knocked 1,026 |
| Load against its holder, worst 1% | 20 mm | 4 mm, 7 on Wi-Fi | not in the judge |
| Shown behind | 135 ms as played, 200 with somebody far away in the game (one delay for all), 180 Wi-Fi, 82 at home | 108, 156 to 196, 140, 76 | parts 24, players 128 |
| Standing still | under 1% of frames | 0.1% | 0.2% |
| 800 groups at once | half within 5 cm, 95% within 1 m, 90 KB/s | under 1 mm, 25 mm, 86 KB/s | |

A knock was given 125 mm, because between two packets nobody knows when in those 40 ms it came. The 6 mm say that its moment is found after all. Whoever builds N2 can lower that limit to the 30 of the others.

It also plays: the host standing still for half a second in every ten, a guest's clock that is wrong for five seconds, clocks that run differently, three packets lost at a time, a way that is 20 ms longer than the way back, and 800 groups that are all knocked about.

If a limit is missed later, it isn't to be moved without the planning session. None was moved to get here.

## Runs in the game

Three runs decide whether it works, 7 to 14 minutes in all (`test\game-run.ps1 E -Only 12,13,17`). **The ships recorded before can't be played any more,** as the messages are others: E 12 makes a new one first.

| Run | Passes when |
|---|---|
| E 12, the host with a stand-in | DONE, and the log's line "Movement:" says "0 put in place" and "0 had to wait" |
| E 17, a guest on that ship | `COMPARE` as before: all parts on both PCs, the middle and 95% within a few mm |
| E 13, a guest throws and ties | The throw and the tether say PASS |

Measuring comes later, with D 8 and 9: the speed wrong by less than 0.2 m/s on average and the path by less than 30 mm. Before this step it was 0.62 to 0.64 m/s and 58 to 63 mm. Compare each guest with *its own* host, never two runs with each other: the same ship goes differently after the first cut ([why](../ship-explosions.md)).

## Guesses that only the game can settle

The design's own seven are on [a page of their own](n0-guesses.md). The first two here fit into the one run that is left of them.

1. **How a body looks in the frame after it was put somewhere.** The draft sets the transform and the body. One run: put a part 6 m away every second for ten seconds, record what is drawn. Fits into the first run above.
2. **`detectCollisions = false`** also hides a body from raycasts, so a stuck part may not be grabbed for up to a second (likely). Same run: aim at one.
3. **`Rigidbody.MoveRotation` on the player's body** is applied at the next physics step (likely). If turning looks a step late, `OwnPose` has to read what was asked for instead.

## What went

`Motion`, `Overdue`, `OldClock`, `PoseBuffer`, the message `Held` and the setting `OldMovement`, with their tests and game runs 10 and 11. The judge of 0.19.0 (`JudgeTests.cs`) kept only what the new one uses.

## What it leans on

- **R15's narrow way in** ([built](../refactor-steps/R15-sharing.md#the-narrow-way-in)). `Movement.IShip` is what this step needs from the rest: who moves what, whether a group is being taken apart, the last change that is finished.
- **`ship-explosions`**: its answer is in. The host decides, host and guest see the same, so N2 needs nothing from it but calm ships for the runs.
