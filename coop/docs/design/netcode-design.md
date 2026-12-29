# Netcode design: why it feels jerky, and what to build

Written 2026-12-22 against ShipCoop 0.18.0 (protocol 31). Research and design only. Steps 0 and 1 of [part 4](#part-4-build-order) are built since, in 0.19.0; how that works is in [Network messages](../network-messages.md) and [Measuring movement](../measuring-movement.md).
The outside sources are in [netcode-research.md](netcode-research.md). The code audit of the same day (`refactor-audit.md`, on its own branch) found the clock bug and the slow recovery below independently of this one. What it leaves "for netcode" is answered [here](#what-the-refactor-plan-left-open).

## In short

**Why it is jerky.** The connection is not the cause. In the logged two-player session (ping 57 ms) at most 25 of about 134,000 loose messages were lost. The design is the cause, in five ways:

1. **Players and parts are shown at different moments.** Players are shown about 150 ms ago, parts about 40 ms ago, and cuts at once. A carried part therefore runs ahead of the player who carries it, by about 0.4 to 0.7 m in the model.
2. **Parts are guessed forward, then pulled back.** The host sends 10 updates a second. In between, a guest guesses, and each update overwrites the part's speed.
3. **A spinning part is guessed along a straight line.**
4. **A long frame on one PC puts the parts' clock wrong for the rest of the ship.** This is a bug. It heals by about 0.3 ms a second.
5. **A cut holds up all news about moving parts** until the guest's game has made it too.

**What to build.** Each PC simulates its own player and the parts that player handles. The host simulates everything else and decides every fact about the ship. Every PC shows everything it does *not* simulate on **one shared timeline**, a steady 0.1 s or so in the past: players, parts, beams, cuts and deaths alike.

**What it should do**, from a model run over the connection you played on:

| | Speed error, carried part | Off its path when knocked (worst 1%) | Part against its holder |
|---|---|---|---|
| Today | 0.39 m/s | 1.00 m | 0.41 m typical, 0.69 m worst 1% |
| Today, repaired (option A) | 0.22 m/s | 0.69 m | not solved |
| Shared timeline (option B, recommended) | 0.05 m/s | 0.04 m | about 1 cm |

**The price.** Parts others move are shown about 70 ms later than now. Players are shown about 35 ms *sooner* than now.

**The biggest risk** is contact between parts that two different PCs simulate. See [Risks](#risks).

## Part 1: diagnosis

Each cause is marked:

- **Proven**: follows from the code, or is in a log.
- **Modelled**: the mechanism is proven, its size comes from my model.
- **Guess**: with the measurement that would settle it.

### What was measured

Logs of an evening with 0.17.2, 2 hours and 21 minutes, two players over Steam. This PC was the guest for the first 1 hour 52 minutes and the host after that. The parts' clock code is the same in the installed 0.17.2 DLL as in the 0.18.0 source, which was checked in the compiled code.

| | Measured |
|---|---|
| Ping | median 57 to 58 ms, worst 98 |
| Loose messages lost | 0 to 25 per ship, out of up to about 134,000 |
| Frame rate | median 107 to 152 on one PC, 130 to 235 on the other |
| Longest gap between a player's positions, per 30 s | median 63 to 82 ms; over 100 ms in 0 to 28% of the half minutes, depending on the ship |
| Part updates to one guest | median 4 to 41 a second, most 994 (about 65 KB/s) |
| Parts "put in place" (teleported) | 0 to 107 per ship, 73 of them within one half minute |
| Parts given up while held | 0 to 7 per ship |
| Longest frame | about 1.6 s |

Physics runs at 50 steps a second and does at most 0.1 s of catching up per frame. Both come from the game's settings, and the logs agree.

### The numbers from the model

A small offline model runs today's rules (`PoseBuffer.Sample`, `Sharing.Then`, `Sharing.Steer`) and the proposed ones over the same made-up motion and connection. "Speed error" is how far the shown speed is from the true speed at that point of the path, after taking out the constant delay. That is what the eye sees as judder.

It knows no collisions, turning about one axis only, and one sender. Trust it for comparing methods, not for exact values.

On the connection as played (57 ms):

| Motion | Today: speed error average / worst 1% | A | B |
|---|---|---|---|
| Coasting at 5 m/s | 0.02 / 0.12 | 0.00 / 0.00 | 0.00 / 0.00 |
| Carried about, up to 6 m/s | 0.39 / 1.04 | 0.22 / 0.65 | 0.05 / 0.13 |
| Turning 1.5 rad/s, named part 5 m from the middle | 0.66 / 1.32 | 0.07 / 0.14 | 0.03 / 0.03 |
| Knocked every 3 s at 6 m/s | 2.47 / 12.06 | 2.05 / 12.00 | 0.29 / 1.07 |
| A player, moving as "carried about" | 0.09 / 0.24 | same | 0.05 / 0.13 |

So a drifting part is fine today. Parts that are carried, spin or bump are not.

### 1. Other players

**How it works now.** The camera's position is sent 20 times a second ([Plugin.cs:1270](../../src/Plugin.cs)), rounded up to the next frame. The receiver plays positions 100 ms behind the fastest delivery so far ([Protocol.cs:414](../../src/Core/Protocol.cs)), in straight lines, in `Update`. A position is 64 bytes, or 96 with a rope hooked.

| Cause | Status |
|---|---|
| Nothing is guessed when the next position is late: the player freezes, then jumps. Gaps over 100 ms happened in up to 28% of the half minutes | Proven (code and log) |
| The delay is fixed at 100 ms. It cannot grow on bad Wi-Fi or shrink on a good line. On the "Wifi" test setting players are frozen 3.7% of the time | Modelled |
| When the ping rises by 100 ms and stays there, the buffer runs dry and needs over 4 minutes to fill again: it only adjusts by 0.4 ms a second ([Protocol.cs:435](../../src/Core/Protocol.cs)) | Proven (code) |
| No speed is sent, so the path is a chain of straight lines | Proven; small at 20 a second |
| Playback follows a stopwatch read somewhere in the frame, not the frame's own time. Unity changed exactly this in 2020.2 because it makes even motion stutter | Guess. Log the difference between the stopwatch's step and `Time.deltaTime` for each frame |
| Avatars are placed in `Update`, on their own clock. Parts are placed by physics | Proven; this is cause 7 |

### 2. Loose parts

**How it works now.** The host sends up to 150 changed groups 10 times a second, 65 bytes each, 17 to a packet ([Movement.cs](../../src/Ship/Movement.cs)). The guest guesses each group forward to the host's present, and at every physics step sets its speed to the sent speed plus 10 times the distance still missing ([Movement.cs](../../src/Ship/Movement.cs)).

| Cause | Status |
|---|---|
| Each update corrects a guess of up to 100 ms by overwriting the speed | Proven; 0.39 m/s in the model |
| When a part hits something, the guest carries it on through the obstacle until the news arrives, then pulls it back | Proven; about 1 m at 6 m/s in the model |
| The sent speed is that of one named part. In a spinning group that part moves in a circle, but it is guessed in a straight line | Proven; 15 cm of wobble in the model |
| **The clock bug.** Messages carry `Time.time`, which stands still during a long frame beyond 0.1 s. The receiver compares it with a stopwatch, so every later message looks late ([Movement.cs](../../src/Ship/Movement.cs)) | Proven (code). See below |
| Half the last single ping is used as the delay ([Plugin.cs:568](../../src/Plugin.cs)). One odd ping shifts every part for a second | Proven; small on this connection |
| A cut stops the queue until the guest's game has made it, for up to 2 s. Part updates wait in the same queue ([Sharing.cs](../../src/Ship/Sharing.cs)) | Proven (code). Waits of 0.1 s for part updates are in the logs, and longer ones |
| A part blocked for 1.5 s is teleported | Proven (log) |
| A steered part does not feel what it hits: its speed is set again at every step, so it rams with no regard to weight | Proven (code); size a guess |
| **Impacts count on every PC, for things made of several parts.** The game works out impact damage from the speed at which two bodies meet. So such a thing can be worn down on one PC and not on another, only because its place was being *corrected*. A single part can't: `Fires.BeforeWorn` ([Fires.cs:193](../../src/Fires.cs)) leaves all wear to the host. But of a thing made of several parts the game hands over the group, which has no name, and the patch lets that through ([bug 6](bug-hunt.md#6-knocks-wear-things-down-on-a-guests-pc-only)) | Proven (game code and ours). Counted: 160 to 2,613 times on a guest's PC after one large cut ([how](netcode/n0-guesses.md#6-impacts)). *Corrected on 2026-12-23: this page said that no patch of ours touches impacts* |

**How bad the clock bug gets.** The offset is only reset above 1.5 s. Below that it heals by 0.02 ms per message.

- Up to 0.8 s off: parts are shown *ahead* of where they are. In the model, 0.3 s puts them 0.2 to 0.26 s ahead and quadruples the speed error.
- Above 1 s: every message counts as "stopped", so parts chase a staircase of 10 steps a second.
- Replaying the logged long frames: with the other player hosting, one ship spent 13 of 45 minutes more than 0.25 s off, and another 22 of 26 minutes more than 1 s off. Two ships were unaffected. This is an estimate: the game computes the lateness (`Sharing.Latest`) but never logs it.

### 3. Parts a guest holds or pulls

**How it works now.** The guest simulates them at once and sends them 20 times a second. The host's copy is steered to follow. That is a good design and stays.

| Cause | Status |
|---|---|
| A third player gets the part through two steering loops: guest to host at 20 a second, then host to third player at 10 | Proven (code) |
| The guest decides from the distance to the host's copy that it has lost the part (1 m plus half its speed), so a fast or freshly grabbed part can be taken from a player who holds it rightfully | Proven (code); given up 0 to 7 times per ship |
| The clock bug also applies to what the guest sends | Proven (code) |
| **Two holders:** the second player's pull is overwritten at every step, and their own body is yanked along | Proven (code; the log cause `HeldSteered`) |

### 4. Grapples and tethers

- The rope's end sticks to this PC's copy of the part, while the player who holds the rope is shown 110 ms further in the past. The rope stretches and shrinks with speed. **Proven.**
- A line on a player pulls towards where the other *was* ([Catching.cs:326](../../src/Catching.cs)). For a pair drifting together this acts like a brake. **Proven; size a guess.** Log the pull while two players drift tethered.
- Tether messages are sent at most every 0.1 s and reliably, so new tethers appear in steps. **Proven.**

### 5. Thrown players

- The victim's game adds the whole throw in one physics step: 25 m/s in the log. **Proven.** That is a real hit, not a network fault, but it needs a camera and body reaction.
- The thrower sees nothing until the victim's own positions come back: a round trip, up to 50 ms of send interval and 100 ms of playback, about 0.2 s. **Proven (code).**

### 6. The guest's own body when the host answers

The host never corrects a guest's body. Each PC is the authority over its own player, so there is no rubber-banding to fix. **Proven (code).** What jerks it is:

- a throw, blast or bump, added in one step
- a part it holds being steered or put in place by the host
- being touched by a corrected part

View jumps of 38 and 62 degrees are in the 0.17.2 logs with no cause. **Unknown.** 0.18.0 logs the cause, so the next play session should tell.

### 7. Nothing shares a timeline

| Thing | Shown at | Applied in |
|---|---|---|
| Other players, their tool, the stinger beam | about 150 ms ago | `Update` |
| Parts | about 40 ms ago, guessed forward | `FixedUpdate` |
| Splitsaw beam | when it arrives (about 30 ms ago) | `Update` |
| Cuts and burns | when they arrive, or when the queue lets them through | `Update` |

So a part can split before the stinger's beam reaches the spot, and a carried part leads its carrier. **Proven (code).**

### 8. The transport

- On a home network, loose messages travel inside the TCP stream, so one lost packet holds up everything behind it. **Proven (code).** Steam sends them loosely, as it should.
- Positions are written after everything certain that is waiting ([Session.cs:558](../../src/Core/Session.cs)), so a burst of cuts goes first. **Proven (code); size a guess.**
- The Steam reader looks for messages and then sleeps 2 ms ([Steam.cs:78](../../src/Steam.cs)). Windows may make that 15 ms. **Guess.** Compare the arrival time Steam puts in each message (`m_usecTimeReceived`, which the game's Steam library has) with ours.
- Each message makes several temporary arrays. **Proven; effect a guess.** Log memory cleanups with and without others moving parts.

## Part 2: three ways forward

| | A. Repair today's | **B. One shared timeline, everyone simulates their own** | C. Host simulates all, guests predict and roll back |
|---|---|---|---|
| Idea | One clock, 25 updates a second, the middle of the body, no queue. Parts still guessed to the host's present | Everything from others is shown at one moment, slightly in the past, between two known states | As Rocket League: guests run ahead and re-simulate when wrong |
| Carried part, speed error | 0.22 m/s | 0.05 m/s | not modelled |
| Knocks | still overshoots, 0.7 m | follows the true path, 4 cm | right, after a correction |
| Part and holder line up | no | yes | yes |
| Beam and split line up | no | yes | yes |
| Own actions | instant | instant | instant |
| Others' parts shown | 20 ms ago | 110 ms ago | now, sometimes corrected |
| Fits a closed game | yes | yes | **no** |

**C is out.** Unity can only step a whole physics scene. One correction at this ping would replay about 5 steps of a 700-part ship, and the game's own scripts would not run in those steps, so the result would be wrong as well as slow. Photon calls this the most expensive way in Unity.

**A is worth doing as the first step**, because it is small and removes the clock bug. It cannot fix knocks, or parts running ahead of players, since both come from guessing.

**B is the recommendation.** It is what the closest published example does: four players, Unity's physics, the host as referee, whoever handles an object simulates it. In zero gravity its weak side, moving many objects by several owners, is milder, since free parts simply drift.

## Part 3: the design

One rule explains all of it:

> **What is mine is now. What is yours is a moment ago. And everything a moment ago is the *same* moment.**

It holds for the host too. The host has no special smoothness, only the last word.

### Who simulates what

| Thing | Simulated by |
|---|---|
| A player's body | that player's PC, always |
| Joints, cuts, melting, fire, pressure, explosions, salvage | the host, always |
| A loose group nobody handles | the host |
| A group someone holds, grapples, throws or has tethered | that player's PC |
| A group a player bumps into: free, under 10 t, on no rope | that player's PC, for a moment |
| A group two players pull on | the host, adding up both pulls |
| Groups tied together by a rope | one PC for all of them |
| A dead body or a piece of one | as a loose group |

"Group" means parts joined together, which the game moves as one body. The owner of a group is the PC that simulates it.

### When it changes hands

Every group has an **owner** and a **turn**, a number the host raises with each change. State with an old turn is dropped. This replaces today's guess from distance.

| Event | What happens |
|---|---|
| A guest grabs a free group | The guest simulates at once, from where it *sees* the group, and sends `Claim`. The host answers all with `Owner`. Nothing moves on the guest's screen |
| Someone else was first | The host's `Owner` names them. The loser's copy glides to the timeline |
| Hands on something thrown or tethered | Hands win, as today |
| A second player pulls | The owner becomes the host. Both send `Pull`: which group, the point on it, where they want that point, how hard. The host applies both as springs, against where the group really is |
| One of the two lets go | After 0.5 s the other owns it again |
| An owned group touches a free one | The same player takes that one too: only free ones under 10 t and on no rope, at most 8, and nobody else can take them for 1 s |
| Let go or thrown | It stays with that player until it is slower than 0.5 m/s and untouched for 1 s, or for 10 s at most. Then `Return` with its last state |
| The owner leaves or falls silent for 2 s | Back to the host |
| A cut goes through an owned group | The piece that is held stays with the holder, the others go to the host |

Why these rules:

- **Not "return when at rest".** That is the published rule, but nothing comes to rest in zero gravity.
- **At least a second each.** A co-op mod for R.E.P.O. logged one piano switching back and forth 969 times. Cargo in its carts flickered at every stop, until each state was held for 1.5 s.
- **Two pulls go to the host.** The same mod had today's bug, the second player unable to move the item, and solved it this way.

**Hiding the hand-over.** The taker sees nothing. Everybody else's copy is off by about its speed times 0.2 s, so 1 m at 5 m/s. That difference fades with a time constant of 0.12 s, at 10 m/s at most.

### The clock

- **Session time** is the host's stopwatch. Nothing sent carries `Time.time` any more.
- Guests ping 5 times a second and keep the last 16. The one with the shortest round trip gives the offset. It is approached by at most 1%, and only jumped to when more than 250 ms off.
- **Arrival is when the packet came in, not when we got round to it.** Over Steam that is `m_usecTimeReceived`. Otherwise our own long frames look like a bad connection. Skyrim Together had this fault and its characters froze for seconds.
- Every state is stamped with the session time of **its physics step**: the frame's session time minus (`Time.time` - `Time.fixedTime`). A long frame then looks like what it is, a pause.

### The timeline

Each PC has one playback time for everything it does not simulate.

- **Delay** = how late the slowest 2% of messages were over the last 20 s, plus one send interval (40 ms), plus one physics step (20 ms), plus 5 ms. Between 60 and 300 ms. It rises at once, and falls only when it is over 10 ms too long. (*It said 8 s, and nothing about falling. Tried out on 2026-12-24: [why](netcode/n2-timeline.md#the-numbers-and-why).*)
- It is measured per sender, and the largest counts. A sender later than 200 ms is left out of this, so one bad connection does not slow down the rest.
- Playback runs 4% slower to grow the delay and 2% faster to shrink it. It never jumps, except when over 250 ms off.
- Playback advances by the frame's own time, not by reading a stopwatch.
- **A new owner starts a new path.** States of the old owner are never mixed with it.

| Connection (settings from `Rough`) | Delay | Shown behind | Players today |
|---|---|---|---|
| As played, 57 ms | 90 ms | 112 ms | 148 ms |
| Far | 166 ms | 188 ms | 224 ms |
| Wifi | 148 ms | 172 ms | 188 ms |

Between two guests, add the second leg through the host.

**Between two states** the path is a curve through both positions and both speeds. If the speeds do not fit the distance, there was a knock in between, and it is a straight line.

**When news is late:**

- A group marked *coasting* (nothing pushes it) is carried on for up to 1 s. In zero gravity that is almost exact.
- Anything else is carried on for 250 ms, slowing down over the last 100, and then waits.
- When news comes, the difference fades as in a hand-over.

### Moving a body along the timeline

Parts stay ordinary bodies, moved by their speed, as today. They must not be made kinematic (moved by hand, unstoppable): the game counts such a body as **50 tonnes** in every impact, and reads the flag as "part of the fixed structure".

At each physics step, for the middle of the body:

```
now  = path(playback)          next = path(playback + step)
speed = (next - now) / step  +  (now + fade - body) * 15 per second, at most 10 m/s
```

and the same for its turning. In free flight this follows the path exactly. In a collision it gives way and comes back.

- **After a hit:** when a collision has changed the speed we gave it by more than 1 m/s, change it by at most 0.5 m/s per step for the next 0.15 s. Without this a steered part has endless force. The R.E.P.O. mod in the sources broke doors off their hinges until it did this.
- **Next to this player** (1 m): at most 2 m/s of correction, and `maxDepenetrationVelocity` at 1 m/s on everything that follows. A correction must never hurt or throw anyone.
- **At rest:** when the path is still and the body within 3 mm and 0.2 degrees, leave it alone so that it can sleep, as today.
- **Stuck:** more than 0.2 m off and no closer for 0.5 s: its collisions go off until it is within 5 cm, 1 s at most. Teleport only beyond 5 m. This replaces "put in place".
- **No smoothing of only the picture for parts.** In this game a part's mesh and its collider are the same object, and in Unity 2020.3 moving that object by hand breaks its smoothing. The fade therefore goes into the *target*. Avatars and bodies of our own can have a separate picture.

### Impacts count once

Each impact is seen on up to four PCs. It counts on one:

- If one of the two parts belongs to a guest, that guest's PC counts it and tells the host (`Hit`). If both belong to guests, the one with the lower player number.
- Otherwise the host counts it.
- A PC that owns neither shows sparks and sound, and does no damage.
- The host applies the damage and tells everyone what broke, as today.
- What hurts a player is still worked out on that player's own PC.

### Messages

| Message | Way | How often | Carries | Size |
|---|---|---|---|---|
| `Motion` | loose | 25/s, every second physics step | one stamp, then: the sender's player (position, turn, speed, spin, tool, beam, rope) and every group it owns that needs news | 20 + about 28 to 45 for the player + 28 per group |
| `Claim`, `Return` | certain | on change | group, kind, turn; `Return` also its last state | 12 to 40 |
| `Owner` | certain | on change | group, player, turn, when | 14 |
| `Pull` | loose | 25/s while two pull | group, point, wanted point, strength | 36 |
| `Rest` | certain | 0.3 s after stopping | final state | 28 |
| `Cuts` | certain, in order | on cut | as today, plus **when** and the group's new shape number | as today + 6 |
| `Flash`, `Burn`, `Blast`, joints | certain | as today | as today, plus **when** | as today + 4 |
| `Killed`, `Wound` | certain | on hit | who, whom, cause, bone, cut plane or hole in that bone's space, seed, when | about 40 |
| `Hit` | certain | on impact | both parts, force, when | 28 |
| `Ping` | loose | 5/s | three times | 24 |

- **One packet holds the player and what they carry**, with one stamp. They cannot come apart. The host passes a guest's `Motion` on unchanged, as it does with poses today, so a third player no longer gets it through two loops.
- **A group's record (28 bytes):** a short number given by the host (2), shape and turn (2), middle of the body (8, 2 mm steps), turn as its three smallest parts with 15 bits each (6), speed (5), spin (5). Today: 65.
- **Only news is sent.** A record goes out when the receiver, carrying on from the last one, would be more than 5 mm or 0.1 degrees off. The state just before the change goes with it. Without that, the path would bend from the last old record.
- **Silence has one meaning.** A group that its owner's packet does not list is still on its last path, and the timeline moves on with it. It never waits for a record that will not come. If a packet had no room for everything, a flag says so.
- **A lost packet must not hide a change.** The start of a free flight goes out in three packets in a row, and every moving group at least once a second. Whatever is held or touching something changes all the time, so it is in every packet anyway.
- **Shape number:** raised whenever parts join or leave a group, so a state from before a cut never moves the piece that is left.
- **`Motion` never waits in the queue of ship changes.** News about a piece that does not exist here yet is kept until the cut is made.

### Cuts, beams and deaths line up

Every event carries the session time at which it happened **on the PC of the player who did it**. Everyone else plays it when their playback gets there. If it comes too late, it is played at once, in order.

| | The player who cuts | The host | Everyone else |
|---|---|---|---|
| Splitsaw beam | at once | at once on arrival | at its time on the timeline |
| Split | preview at once (as today), real one when the host confirms | at once on arrival | at the beam's time |
| Stinger beam and glow | at once | on the timeline | on the timeline |
| Pieces fly off | on the timeline, from the preview's place | now | on the timeline |

- **The time of a split** is the start of the shot plus that cut line's own delay, which the game has for its splitsaw patterns.
- **Why it fits.** A third player's delay already covers the way through the host plus one interval. The cut comes the same way plus about one frame of cutting.
- **The host does not wait**, because waiting would delay everyone. It draws the beam at once too, from where it shows the player, so beam and split still go together there.
- **Your own group is always now.** A cut through something you hold is made as soon as it arrives.
- **An explosion hits you when you see it.** `Blast` waits for the timeline as well.

**Who decides that a cut hit a player?** Today the victim's PC does, from beams it receives, erring towards a miss. For cutting players in two I recommend the **shooter's PC**: it knows what was on the screen. It sends the cut as a plane in the space of the bone it hit, so everybody's body splits at the same place whatever its pose. The host refuses it if that player is already dead or safe. The victim sees beam and split together.

### Grapples, tethers and throws between players

- Each player's PC keeps moving only its own body.
- It pulls towards where the other **is by now**: the shown position plus their speed times the delay, up to 0.15 s ahead. The rope is still *drawn* to where they are shown. This removes the false braking.
- **Throws:** the thrower's PC moves the victim's avatar at once, as an offset. It fades when the victim's own positions, which now name the last push they took, include the throw. At most 1.5 m.

### Ragdolls and body pieces

A body is a group with bones. It follows the same rules for owners, timeline and rest.

- **Knocked or stunned, alive:** the player's own PC simulates. It sends the pelvis as now plus a state. The limbs are simulated on each PC and only roughly match, which nobody notices for a few seconds.
- **Dead:** one PC simulates, first the host. All others move every bone along the timeline as kinematic bodies and simulate nothing. Do not mix: kinematic pelvis and head with loose bones between them is unstable. Rust replaced "body on the server, ragdoll on each client" with this, because the two came apart.
- **Grappled:** the puller owns it, exactly like a part. With two pullers, the host.
- **On other PCs a body does not collide with loose parts.** A kinematic body would shove them like a wall. The owner's PC works out those hits.
- **Size:** 11 bones is about 55 bytes. 25 times a second when held or fast, 10 when drifting, nothing at rest.
- **Rest:** bodies need drag, or they never stop. Start at 0.1 and raise it to 1 after 5 s untouched. After half a second of stillness, a certain `Rest` with the full pose. Only a certain message wakes it again. Barotrauma has an open bug from leaving this out: dragged bodies snap back.
- **Cut in two:** the plane in bone space, a list of which bones go to which half, and a number for the new half. The host decides the list once, so a borderline bone cannot land on different sides.
- **Blood, chunks, wound edges:** never sent. Each PC makes them from the seed, at its own gore setting.
- **Joining later:** the host keeps for each body its look, its cuts in order and its resting pose. A joiner applies them without effects.

### Bandwidth with four players

Upload of the host, without packet headers:

| To each guest | Quiet | Busy | Most |
|---|---|---|---|
| Three other players | 3.4 KB/s | 5 KB/s | 5 KB/s |
| Parts | 10 moving: 7 KB/s | 40 moving: 28 KB/s | 1 packet of 1,200 bytes per tick: 30 KB/s |
| Bodies | 0 | 3 moving: 4 KB/s | in the same packet |
| **Sum** | **10 KB/s** | **37 KB/s** | **about 40 KB/s** |
| **Host, three guests** | **0.25 Mbit/s** | **0.9 Mbit/s** | **about 1 Mbit/s** |

Headers add about 3 KB/s per guest. A guest sends 2 to 8 KB/s. Today one guest alone can get 65 KB/s of part updates.

When there is more news than fits in a packet, each group gathers priority until it is sent: what this guest is near or looking at, what just got a knock, what was just handled. This is the *priority accumulator* in the sources.

### What the refactor plan left open

| | Question | Answer |
|---|---|---|
| N1 | One clock | Session time, above. Stamped per physics step |
| N2 | Player positions | In `Motion`, 25/s, on the timeline |
| N3 | Parts on a guest | `Owners.cs` and `Follow.cs`, above. `Steer` goes, so skip its speed-up (P1) |
| N4 | The write loop | Two queues, certain and loose, taken in turns, so that a burst of cuts can't hold back `Motion`. The reader waits on a signal or for 1 ms at most, and reuses its memory. Leaving sends the goodbye and closes from the network thread, not the main one |
| N5 | A guest that missed a change | It asks for the changes from its last number on; the host keeps them all. If that fails once, it loads the ship again. Never "off until restart" |
| N6 | Who decides a hit, a push, a grapple | A hit by a player: the shooter. Impact damage: the owner. A push or throw: the victim's PC, as today. A grapple on a part: first come, decided by the host |
| N6 | What the host believes | Friends are trusted. It refuses only what breaks the game: numbers that are not finite, places outside the bay, speeds over 100 m/s, an old turn, a part that is gone. Refusals are logged, not punished |
| N7 | Who a player is | On Steam the Steam id. On a home network a random number kept in the settings file. The name is only for showing |

For its table of messages, "how it travels" needs three values: **certain** (arrives, in order), **loose** (may be lost, each one counts by itself) and **newest** (may be lost, only the last one counts). `Motion` is loose, because each packet carries other groups. `Ping` and `Pull` are newest.

### What a guest will still notice

- Others are about a tenth of a second behind, more on a bad line. So are the parts they move.
- **Pulling together** feels elastic: the group answers about 0.15 to 0.2 s after the pull. Neither player's own part of it lags.
- When two players grab the same thing within the same tenth of a second, one of them loses it again.
- A real cut comes about a tenth of a second after its preview, as today.
- A long frame on the host pauses the ship, but no longer the guest's own body or what they hold.
- Falling out of the connection for half a second shows, whatever the method.

And the host will notice the same about guests. That part is new, and fair.

## Part 4: build order

Every step can be played, and each needs a new protocol number from the planning session. The old way stays behind a test switch for one version, so that the two can be compared, and is then deleted.

| | Step | What players get | Size |
|---|---|---|---|
| **0** | **Measure.** Log how late messages are, both clocks, hand-overs, corrections and stuck parts. A recorder of shown positions. The offline judge (below) | nothing yet | small |
| **1** | **One clock, no queue.** Session time in all messages, physics stamps, better pings, `Motion` past the queue, the middle of the body, Steam's arrival times | parts stop running ahead, no more freezes at cuts | small |
| **2** | **The timeline.** 25 a second with speeds, one delay for players and parts, late news carried on, fading corrections, stuck parts without teleports | the big step: smooth | large |
| **3** | **Events on the timeline.** Beams, cuts, burns, blasts, joints | beam and split together | medium |
| **4** | **Owners.** `Claim`, `Owner`, `Return`, one packet for player and load, two pullers, touching, throws and ropes between players | carrying together works, nothing is snatched away | large |
| **5** | **Small and tough.** Short records, only news, priorities, loose messages by UDP on a home network | four players, bad Wi-Fi, busy ships | medium |
| **6** | **Bodies.** With the player rig: ragdolls, pieces, cutting players | what the gore work needs | large |

**To build from:** each step has a page with its messages, rules, numbers, costs, tests and runs, and draft code in `prototypes/netcode/`. Where such a page differs from this design, it says so in a table with the reason, and the page counts.

| Step | Page |
|---|---|
| 0 | [The guesses](netcode/n0-guesses.md) |
| 2 | [The shared timeline](netcode/n2-timeline.md) |
| 3 | [Beams and cuts on it](netcode/n3-events.md) |
| 4 | [Who owns what](netcode/n4-owners.md) |
| 5 | [Small and tough](netcode/n5-small.md) |
| 6 | [Limp bodies](netcode/n6-bodies.md) |

Step 1 is the best value: it fixes a real bug for little work. It changes a few dozen lines, so it can go in before the refactor. Step 2 should wait until the refactor has the message table (its step 5) and movement in one file (its step 15). Step 3 wants the feature contract (6), and step 6 the player figure and damage (12 to 14).

Steps 2 and 3 should follow each other quickly, since between them parts and cuts are out of step the other way round.

**New files.** `Timeline.cs` (clock, delay, paths) and `Owners.cs` (the rules above) contain no game code, so they can be tested offline and belong in `src\Core\`. `Follow.cs` moves the bodies. Together they replace what the refactor puts in `Ship/Movement.cs`.

## Part 5: what "smooth" means, and how to test it

### Targets

At the connection as played (57 ms) and at `Far`, unless noted.

| | Target | Now |
|---|---|---|
| Speed error of a carried or turning part | average under 0.1 m/s, worst 1% under 0.4 | 0.39 to 0.66, worst 1% up to 1.3 (model) |
| Off its path, carried or turning | worst 1% under 3 cm | 13 to 16 cm (model) |
| Part against its holder, seen by a third player | worst 1% under 2 cm | 69 cm (model) |
| Shown behind | one way + 100 ms at most | players 148 ms, parts 40 ms (model) |
| Standing still for want of news | never, outages aside | up to 28% of half minutes had a gap long enough (log) |
| Carried on for more than 0.1 s without news | under 0.1% of steps | nothing is carried on |
| Beam against split | 95% in the same physics step, never over 0.1 s | not measured |
| Teleported parts | 0 per ship | 0 to 107 (log) |
| Corrections over 10 cm that a player can see | under 1 in 10 minutes | not measured |
| Held parts lost without another player taking them | 0 | 0 to 7 per ship (log) |
| Own actions: grab, push, cut preview | same frame | same frame |
| Jumps of the own view caused by us | 0 | unknown |
| Host's upload, busy, per guest | under 40 KB/s | up to 65 (log) |
| Our work per frame, 700 parts | under 0.5 ms, no garbage per message | 0.6 to 1.3 ms with about 360 groups (code audit, version 0.13.1) |

The 0.4 m/s is the limit another project set for its avatars. No study found gives a proven limit, so the owner's eye has the last word.

### Offline

- **The judge.** `test/Tests.cs` feeds a known path (coasting, carried, turning, knocked) through two real `Session`s with `Rough` between them, asks `Timeline` for a position at made-up frame times, and compares. It fails when a target is missed. The model behind this document is the first draft of it.
- Let `Timeline` and the judge take their time from outside, so that a minute of play takes seconds.
- **`Rough` needs four more settings**: `hitch` (the sender stands still for a while, clock and all: this would have caught the clock bug), `drift` (clocks at different speeds), `burst` (several packets lost in a row), and different delays each way.
- **`Owners.cs`** gets tests with messages in every order: two claims at once, a claim against a cut, a return against a claim, an owner who leaves.
- **`FakePeer`** learns to own, claim and pull, so that one real game can be tested against it. It also gets a third-player role that records what the host passes on.

### In the game

Only counts when nothing else heavy runs on the PC.

- **Recorder:** each PC writes the shown and the true positions of players and moving groups with session time to a file. A script lines up both files and prints the table above.
- **A line in the log every 30 s:** delay, lateness, time without news, corrections and their size, hand-overs, stuck parts.
- **A fixed course** for two testers: carry a panel, spin a beam, throw it, cut what the other holds, pull together, drift tethered. Before and after each step.

### Guesses to settle first (step 0)

**Mostly settled** on 2026-12-23, by reading: [the answers](netcode/n0-guesses.md). None of them holds up the building.

| Guess | Measurement |
|---|---|
| How far off the clock was in play | log `Sharing.Latest` and the offset |
| Stopwatch playback makes players stutter | stopwatch step minus `Time.deltaTime`, each frame |
| The 2 ms sleep takes longer | Steam's arrival time against ours |
| Garbage causes long frames | memory cleanups while many parts move |
| What causes the view jumps | the causes 0.18.0 already logs |
| How often a followed part does impact damage | ~~count it~~ [counted](netcode/n0-guesses.md#6-impacts) |
| How a body shows in the frame after a teleport | a small test in the game; no source says |

## Risks

1. **Contact between two owners' parts (biggest).** Your part hits one the host simulates. On your screen that one moves only once the news has been to the host and back, about 0.2 s later. Taking over light free parts by touch hides most of it. Heavy ones and parts others hold stay visible, and rules for touching can go wrong in busy piles. *Do it last within step 4, behind its own switch.* If it disappoints, only held parts are owned, as today, and steps 1 to 3 keep their gain.
2. **The game regroups parts by itself.** If a guest's groups differ from the host's, the middle of the body differs too. The owner sends where the middle lies within the named part with each new shape number.
3. **Players squeezed between moved parts.** Speed is limited to 10 m/s of correction. It needs testing with a player between two heavy groups.
4. **More delay for parts.** 112 ms against 40. If catching drifting parts feels late, the delay's floor and the send rate are the two knobs: 50 a second would save about 20 ms.
5. **The model is simple.** No collisions, one sender. The recorder of step 0 must confirm it before step 2 is called done.

## Decisions for the owner

1. **Is a steady tenth of a second for everything others do right?** I recommend yes. The other choice, option A, shows parts sooner but keeps them ahead of the player who carries them, and keeps the overshoot in knocks.
2. **Two players pulling the same part:** I recommend that both pulls add up. The other choice is that the first one keeps it.
3. **A cut that hits a player counts when the *cutter* saw it hit.** I recommend yes. The victim may feel hit a tenth of a second after dodging.

The build can start with steps 0 and 1 without any of these.
