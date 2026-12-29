# N6: limp bodies

The build-ready version of step 6 of the [netcode design](../netcode-design.md#ragdolls-and-body-pieces). Written 2026-12-23 against `cbe5249` of the refactor branch. It needs [N2](n2-timeline.md) to [N5](n5-small.md), and the figure that goes limp from the [rig report](../player-rig.md#5-limp-bodies) (B7).

**What was built instead (2026-12-25), and what isn't there yet.** The owner wanted the dead ready to try on that day, so the shortest version is in the mod: [the dead](../../network-messages.md#the-dead). It has messages of its own and doesn't go through N2 to N5:

- Whoever moves a piece sends each limb's place, turn and speed, 24 bytes a limb, 12 times a second. That is more than the bends below, about 3 KB/s for a whole body, but there is nothing to work out on the other side. A body at rest costs nothing here either.
- Whoever takes hold moves it at once, and the highest turn counts. Two who pull at one body don't add up: the last one has it.
- **Seen in the game** (runs 134 and 135, 2026-12-25, on one PC, so without any delay on the way): a body that somebody else carries is 0.7 to 0.8 cm off on average and 3.4 at most, lies exactly where they put it, and comes apart into the same pieces, for the host and for a guest.
- **The dead of the shift before, and for who joins later** (2026-12-27): one message, `Bodies`, with how each body stood and everything that was done to it. Every PC makes it again from that. They aren't left in the bay between two shifts. In a career the way from the shift to the Hab saves the ship and loads it again, so the bodies go through the file every time, and the guests get the host's list in the next shift. If the file can't be written, they are gone. So the Hab, a joiner and a restart of the game all go one way, and a mistake in it shows at once. The file is one for all careers, with an entry for each, and holds the player's number, not the name.
- **What has become of them** (`Fate`) goes the same way, piece by piece: charred, frozen and broken bodies stay as they are, for whoever joins later, in the next shift and after the game was closed. A piece gets it once its wounds are made and before it is put where it lies. Written on 29 December 2026 and not seen in the game yet. The file has another number since then (`SBD2`), so the bodies that an older version kept are left out once, and the log says so. The save isn't touched.
- **One can lie where a player begins** (run 50, 2026-12-27). There the two pushed each other: the body went 60 cm, and the player drifted off at 0.4 m/s. Now a body from before doesn't touch this player until they are out of it, as with two players in the same spot (`Bodies.Under`). Played on 27 December: 0.1 cm, and the player stood still. The same holds for whoever is back after a death, as the game puts them where they began, and their own body may lie there: in a career (`Bodies.Back`), after a short death in Free Play, and when the game puts back somebody who stayed outside too long (`BeforePutBack`, before `PlayableAreaUIController.TeleportPlayer`). That part isn't played yet. **Not covered:** somebody who dies while they are still inside a body from before. Their new body and that one push each other (seen in run 52, where the test did it).
- **Missing:** two pulling at one, throws that are given back, explosions that the host works out for all. A limb whose player has a new body can't be carried or cut together until the next shift.
- **Known, from its review (code-audit, 2026-12-25):**
  - A cut counts only if it hits something, which can differ between two PCs. So the last cut that a body takes may be made on one PC only. Counting every cut that the host orders would settle it.
  - When whoever moves a piece goes silent while it still moves, it hangs stiff in the air for the others until somebody takes hold of it.
  - A limb that the host grants at the moment in which its player dies stays on that body on their own PC only.
  - When the host goes without the bodies, a guest's cut into the dead is lost.

The rest of this page is the full version, for later.

**Where that one stands (2026-12-24):** it compiles, with the game's parts too, and all 15 offline tests pass, lost limbs included. **Not proven:** `Ship/WithBodies.cs` is only pieces, which can't be compiled. Nothing has run in the game, and no body has been moved over a network. Two independent reviewers went through the drafts, the second one after the repairs of the first. They found 17 and 8 points; what came of them is in here. How the physics takes eight followed bodies is the largest open question ([below](#not-known-yet)).

What happens *to* a body (wounds, what is cut off, blood, when it goes away) is not here: the damage work has [its own design](../damage-and-death.md). Where the two pages differ: [below](#where-this-page-and-the-damage-page-differ). This page is about where a body is, how it is bent and who may move it.

## In short

- **A piece of a body is a group like any other.** It has one path, one owner and one number. So everything from N2 to N5 holds for it: the same moment for everything others do, taking hold at once, two who pull at it, throws, giving it back.
- The only new thing is **how it is bent**: 4 bytes for each limb, and only when somebody would see it.
- The dead lie in the same place, in the same pose, on every PC.
- Everybody can grab, drag and throw a body, also one that another PC moves.
- A body never pushes a part of the ship on a PC that doesn't move it. So nothing gets shoved that isn't shoved for the others.
- A body at rest costs nothing on the network.

| Draft | What it is |
|---|---|
| [`Core/Limp.cs`](../../../prototypes/netcode/Core/Limp.cs) | The limbs, their names, which hang together, how a bend is packed, where every limb is, when to tell, when a body calms down, and how a followed one is steered (`LimpFollower`) |
| [`Core/Packing.cs`](../../../prototypes/netcode/Core/Packing.cs), [`Core/Speaker.cs`](../../../prototypes/netcode/Core/Speaker.cs), [`src/Core/Shown.cs`](../../../src/Core/Shown.cs) | N5's and N2's files: the bends in `Tags` and `Motion`, and one bit for "knocked out" |
| [`Players/LimpBodies.cs`](../../../prototypes/netcode/Players/LimpBodies.cs) | The bodies in the game: moved here, followed, taken over, cut, blown away. Layers and the game's ray masks |
| [`Ship/WithBodies.cs`](../../../prototypes/netcode/Ship/WithBodies.cs) | Pieces: what N2's `Follow`, N4's `Holding` and the damage work's messages do with them |
| [`test/LimpTests.cs`](../../../prototypes/netcode/test/LimpTests.cs) | Offline tests |

## Differences from the design

| The design says | Here | Why |
|---|---|---|
| Others move every bone as a kinematic body | Every limb stays an ordinary body and is **given a speed** in each physics step, as N2 does with parts | The game's hand doesn't take hold of what is kinematic (read: `HandGrab.StartGrab`), and a rope to it pulls only the player. Nobody could take a body from another PC |
| "Do not mix" | Kept: either all limbs of a piece are steered, or none | |
| 11 bones are 55 bytes, 25 or 10 times a second | 26 for where it is and 43 for how it is bent, each only when it is news | A drifting body bends for two or three seconds. After that only the 26 bytes go out, once a second |
| Place and turn of the pelvis | The **middle of the weight** of the piece, with the turn of its uppermost limb | While nothing touches a body, its middle flies straight, whatever arms and legs do. The pelvis doesn't, so it would be news all the time |
| `Rest`, a message of its own | N5's `Tags`, with the bends in it | It is certain, has the full pose, and comes once when it has come to rest |
| Only a certain message wakes a body again | Any newer record does | A record from before the rest is older, and N2 drops what is older. The snapping back that the design warns of came from old news winning |
| The host keeps the resting pose for a joiner | It says `Tags` to them, as for every group | One way less |

## The limbs

| Number | Limb | Hangs on | Kg | | Number | Limb | Hangs on | Kg |
|---|---|---|---|---|---|---|---|---|
| 0 | Pelvis | – | 16 | | 6 | Right forearm | 5 | 4 |
| 1 | Chest, with the pack | 0 | 30 | | 7 | Left thigh | 0 | 12 |
| 2 | Head | 1 | 8 | | 8 | Left shin | 7 | 9 |
| 3 | Left upper arm | 1 | 4 | | 9 | Right thigh | 0 | 12 |
| 4 | Left forearm | 3 | 4 | | 10 | Right shin | 9 | 9 |
| 5 | Right upper arm | 1 | 4 | | | | | |

- One further up always has the lower number.
- **A piece** is what hangs together. It is named after its uppermost limb. Joints never heal, so a piece keeps its name for good, and only what comes off gets a new one.
- **A name** is 8 bytes, like a part's: 48 fixed bits, 12 for the body's number, 4 for the limb. Grips, pulls and throws take it without knowing the difference.

## Messages

### For now: `Moves` and `Bends`

`Tags` and `Motion`, on which the next two parts of this page count, [aren't built](n5-small.md#what-was-built-of-the-small-half): they wait for a measurement. Until then a body travels like this, and everything else on this page stays as it is.

**Where a piece is: a record in `Moves`,** 55 bytes, like any group. `Part` is the piece's name, `Parts` a bit for each of its limbs (2 bytes are enough), `Shape` the body's cut, `Middle` 0. Bit `0x20` of the flags, which nothing else uses: it has calmed down, and its drag is 1. The turn, the holder, the rest and the certain word at the end are those of every group.

**How it is bent: `Bends`,** a new message:

| Field | Bytes |
|---|---|
| Visit, time, whose PC, how many pieces | 4 + 8 + 1 + 1 |
| For each piece: its name, the body's cut, a bit for each limb | 8 + 4 + 2 |
| And 4 for each limb but the uppermost, packed as [below](#in-tags) | up to 40 |

- One whole body: 68 bytes. At most 4 pieces in a packet, 230 bytes. Who waits longest goes first.
- **When:** as [in `Motion`](#in-motion). It goes loose (`Travels.Loose` in `Messages.cs`), as `Moves` does. Of each piece only the newest time counts, so it needs no number.
- **When a piece has come to rest,** its bends go once more in the same message, but certain. A joiner gets all bodies' bends that way, after `Moves` and before `Safe`.
- **Bends that come before their piece** wait under its name, the newest only. With another cut than the piece has here they wait too.
- `Bends` goes through `Early` like `Moves`: a joiner who is still loading keeps the newest certain one of each piece.

For one body that just died that is 3.1 KB/s and not 1.7, for 2 to 3 seconds; for eight at once about 17 and not 9.5. When `Tags` and `Motion` come, the bends move into them as described next, and `Bends` goes.

### Later: in N5's two

Two of N5's, with a little more in them. The damage work's own (`Killed`, `Body change`, `Bodies`) are only named here.

### In `Tags`

| Field | For a body |
|---|---|
| Name | The piece's uppermost limb |
| Parts | A bit for each of its limbs |
| Shape | The body's cut by which this piece got the limbs it has: 1, 2, 3; 0 when it died. Not the ship's. A piece that a cut doesn't touch keeps its number, so nobody hears anything new about it |
| Middle | 0: each PC works it out from the bends |
| Flags | bit 1: bends come behind it. bit 2: it has calmed down, its drag is 1 and not 0.1 |
| State | The middle of its weight; the turn and spin of its uppermost limb |
| **Bends** | 4 bytes for each limb but the uppermost: how it is turned against the one above it. 3 × 10 bits and which of the four numbers is missing: 0.28° off at worst |

A whole body takes 59 + 40 = 99 bytes.

### In `Motion`

Byte 9 of the head says how many sets of bends follow the player, before the groups. For each:

| Field | Bytes |
|---|---|
| The piece's number | 2 |
| How many limbs | 1 |
| Bends | 4 each |

43 bytes for a whole body. At most 4 sets in a packet; who waits longest goes first. So with eight bodies that all wobble, each gets its turn every 0.08 s.

**When:** a limb is more than 2° from what was told, and once more in the next packet. Smaller differences every half second. Everything every 2 s, until the body rests. A single limb has nothing to bend.

Bit 0 of the player's spare byte: this player is knocked out, but alive.

### What the damage work's messages need

| Message | What this page needs in it |
|---|---|
| `Wound` | When a limb came off: which one, and the number of the body that it becomes. 3 bytes, [below](#a-limb-off-somebody-who-lives) |
| `Killed` | The body's number. Which limbs it has: 2 bytes. When. Which joints hold. The bends, packed as above, 44 bytes. Place, turn, speed and spin of its middle, 24 bytes |
| `Body change` | The body's number. Its change's number: 1, 2, 3, from the host. A bit for each joint that is cut: 2 bytes |
| `Bodies` | For each body: which limbs it had and which joints held at the start, and the changes in order. No resting pose: `Tags` has that |

`Killed` may get larger than the 90 to 110 bytes in that design: 70 of them are these.

## Who moves it, and what the others do

| | The PC that moves it | The others |
|---|---|---|
| Physics | Free, with the suit's stiffness and the joints | Each limb gets the speed that brings it to its place one step later. The stiffness is off, the joints stay |
| Layer | 20, the game's "Barge_Salvaged" | 26, which has no name in the game |
| Touches | Parts, walls, the bay, players | This PC's player only |
| Drag | 0.1, then 1 | 0: it is in the path |

**Who?** N4's rules, unchanged:

- A new body is the host's. If somebody had that player on their grapple, it is theirs from the same frame on.
- Who takes hold of it has it at once. Two: the host, and both pulls add up. Each of the two mostly has another limb. The sum is made for each limb, and the joints share it out.
- What somebody throws is theirs until something else happens to it. What a player floats into is theirs for a moment.
- The one who leaves gives everything back to the host.

**Taking over** needs no jump: the limbs already have the speeds they were steered with. They go on by themselves from there.
**Giving away:** the last pose here becomes the start of the path. Whatever the next one has said already stays behind it. A guest who gives a body back to the host says once more, for certain, where it is right then.

### Where a limb is shown

1. The path gives the middle of the weight and the turn of the uppermost limb, at the moment that everything of others is shown at.
2. The bends at the same moment, half way between two of them if need be.
3. From the uppermost limb down: each joint sits on the limb above it. So a joint is closed, whatever got lost on the way.
4. The middle that comes out is put on the path's middle.

Step 4 is why no PC has to say where the pelvis is.

**When something is shown elsewhere than it should be,** as after a takeover, nothing is corrected at once. What is off is kept as one place, one turn and a bend for each limb, and fades with N2's numbers: most of it in 0.3 s, no joint faster than 10 rad/s. Along an arm that can add up, to 30 rad/s if four joints are far off about the same axis. The joints stay closed meanwhile. Next to this player it is gentler, and a body that this player holds up goes through them after half a second, as parts do.

### Coming to rest

| | |
|---|---|
| Nothing has touched it for 5 s | The drag goes up to 1. The number changes, once, as that is in the tag |
| No limb faster than 2 cm/s or 0.1 rad/s for 0.2 s, and nobody holds it | It is put to sleep |
| 0.3 s later | It is said for certain. From then on not a word more |
| On the others | It sleeps once the newest word about it, place and bends, has been *shown*, and not when it came in. A limb that something holds back (a joint at its limit) stays as it is after 1 s |

"Touched" is: held, or its middle is 0.1 m/s faster or slower than the drag alone makes it between two looks. Its own limbs can't do that. So a body that drifts at 5 m/s stops after about 10 s, in the middle of the bay if need be. The rig session measured 7 s until there was no energy left, with the rise after 3 s.

### A cut

1. The PC on which the cut happens proposes it, the host numbers it (`Body change`).
2. Every PC takes the same joints away, and so has the same pieces. There is nothing to choose: what hangs together is a sum of bits.
3. The part that keeps the uppermost limb keeps its name and its path. Its middle moves, but the path knows for each state which limbs it was about. The tests demand that the pelvis doesn't jump.
4. What comes off starts where it is shown, with the speed that the whole had at that place. Then its owner's first word comes.

Cut while two pull: each has their own half from then on (N4).

### A limb off somebody who lives

The owner's answer of 2026-12-23: somebody who loses an arm below the shoulder or a leg below the hip lives for a short time, and goes on without it when a kit and air come in that time.

**The limb is a body of its own,** with a number like the dead have, but with one or two limbs: a forearm, an arm, a shin, a leg. Everything on this page then holds for it without a case of its own: names, grips, blasts, calming down. Its owner stays a player, who lacks that limb.

1. The host takes the claim, or the word of the victim's PC after a blast. It picks the joint, gives the limb a body number and sends `Wound`. New in it are which limb comes off (1 byte, what hangs on it goes too) and that number (2 bytes). A plane takes the place of the hole's line.
2. Every PC makes it at the moment in the message, as with any wound. The limb disappears from the figure, and the body starts right where that limb was shown, with the player's speed there. No pose has to be sent.
3. The host moves it from then on, until somebody takes it.
4. **When they die later,** the body gets the limbs that are left. The host fills in which ones: it numbered the losses, and the victim's PC may not know of the last one yet.
5. **The next life** begins with all limbs.

What could go wrong:

- **The arm comes off while they die.** Both messages go through the host, so everybody gets them in one order. A loss that reaches the host after the death becomes a `Body change` of the dead body.
- **The forearm is gone, and now the arm goes.** The new body has only what was still there: the upper arm.
- **It was the tool arm.** The victim's PC lets go of what it holds (N4, grip "none") and puts the tool away. The host refuses what that tool did *after* the wound's moment. What it did before still counts, as with two who shoot each other.
- **A rope hangs on that arm.** It goes with the limb when that is what the hook sits on. The rope's owner says so, with the limb's name.
- **Somebody joins.** `Wound` with the mark "old" only takes the limb off the figure. The body comes with `Bodies`, like all others.
- **Many limbs.** Each is a body for the network, but shouldn't push one of the eight dead out of the list. The damage page also counts pieces, up to 100: count limbs there.

### Bodies in the next shift

The owner's answer: they are still there when the same ship goes on. Nothing of that goes over the network. The host keeps them with the ship, and whoever joins gets them as in the middle of a shift.

| What the host keeps for each body | Bytes |
|---|---|
| Which limbs it had, and which joints held after each cut | 2, and 2 for each cut |
| For each piece: place and turn of its uppermost limb | 28 |
| Bends | 4 for each limb but the uppermost |
| Whose it was, looks, cause, wounds | the damage work's |

So 70 for a whole one, without the damage work's. What still drifts at the end of the shift lies still at the beginning of the next.

**Loading:** the figures are made before anybody joins, and get new numbers from 1 on. The old ones mean nothing, as it is another visit. `Make`, then `Cut` for each cut, then `Lay` puts each piece in its place, asleep. In which file it is kept is for the damage work to say, and it has to go when the ship goes.

### Explosions

The game's blasts reach parts and the player, never a body (rig report). So the host pushes bodies right where it pushes parts, limb by limb. For a body that another player moves it sends N4's `Shove`, once for each piece, and their PC pushes the limbs.

**With speeds, not with the game's forces.** The game gives an impulse (read: `CombineExplosionForcesSystem`, `ForceMode` 1), the same to any weight. On 112 kg it can't be seen, and a loose forearm would fly off 28 times as fast. The damage page has the numbers: 4 m/s at the middle, 10 from a demolition charge, down to nothing at twice the radius.

**Cold, fire and shock** (`Splash`, and what `Cold` tells; new in the first author's 0.19.0) act on living players only, each on their own PC. A body isn't frozen and doesn't thaw. Somebody who freezes to death dies as by anything else: `Killed` with their own pose and speed, and no push.

**A tether or a push at a body:** the sliders for push speed and tether strength are for living players. A body is a part like any other, with the game's own forces.

### Knocked out, but alive

- Their own PC moves the player as always. The position goes out as always, with the bit.
- Everybody hangs limp limbs on the pelvis for themselves. They swing a little differently on each PC. That isn't sent.
- The pelvis is steered along their path. The limbs are free, so only one place is fixed. That isn't the mix that the design warns of, where the head is fixed too.
- The grapple holds the player as today, not a limb.

### Dying

1. The victim's PC sends `Killed`, and lets its own body go limp at once.
2. The host gives it a number and tells everybody.
3. Everybody, **the host too**, lets the figure go limp when they *see* it die: at `when`, on their timeline. There the figure is exactly where it was, so nothing jumps on any screen.
4. The host moves the body from then on. It is behind the victim by the tenth of a second that everything is shown late: 0.5 m at 5 m/s, 5 cm when drifting. That is N4's rule for whatever a guest gives back, and it fades in the same way.
5. For the victim it takes one round trip until the numbered body is there. Until then their own swings by itself.

A `Killed` that the host makes itself (cut in two, shot in the head) goes the same way. Only the victim also waits for its moment.

### Joining

`Bodies` has which joints hold, and no pose. So the new figures are there, but not drawn. The host's first tags say where each piece is and how it is bent. With that it is put there and drawn, and never steered there.

## The numbers, and why

| | Value | Why |
|---|---|---|
| Bend told | 2° | 2 cm at a boot, 4 mm at a hand |
| Often | 0.5 s | Slow settling is seen in steps of under 2° that are blended |
| Sets in a packet | 4 | 172 of 1,180 bytes. The parts keep 85% |
| Blend | 0.08 s | Two looks. A limb that rested until then doesn't start early |
| Sets kept, for each limb | 16 | 0.6 s: somebody with a bad connection is shown up to 0.5 s late, and a blend needs 0.08 more |
| Drag up after | 5 s | The design's. The rig session tried 3 s |
| Touched | 0.1 m/s in 0.04 s | 2.5 m/s². A hand or a rope makes more. What the drag takes is left out of it |
| Put, not steered | 5 m | As with parts |
| Fastest turn of a limb | 30 rad/s | Unity stops at 7. A limb that catches up needs its path's own spin and 10 more |
| Layer 26 | | Of the eight without a name (3, 6, 7, 19, 24, 25, 26, 29). Layer 28 also touches only the player, but the game's invisible walls are on it: hands would hold on to those |

## When something goes wrong

| What | What happens |
|---|---|
| A packet with bends is lost | They are in the next one too. Both lost: said again after 2 s at most, and with the certain tag when it comes to rest |
| Bends come before the number's tag | Dropped: the tag has them |
| A tag comes before `Killed` or before the cut | Its path and bends wait under its name. The piece is made with them |
| `Body change` comes late | The old limbs go on with the old piece. What the owner says about the new one waits |
| A change is missing | Can't be: they are certain and in order. One with a wrong number is left out, not made |
| The owner's clock jumps | N2: the path starts again from what is shown, and the bends with it. The same when a new owner's clock is behind the old one's |
| Somebody joins | `Bodies`, then a tag for each piece ([above](#joining)) |
| The owner leaves | N4: the host has it, from where it is shown there |
| A word about a body that is gone | Dropped. Numbers that are gone are remembered until they are used again |
| A joiner is still loading | They get no tags yet (N5) |
| The host is overloaded | Bends come first in the packet, but at most 4 sets. So a body moves less often, and never blocks the parts |

### Attacks on this page

- **A body at rest, and an old packet that says it moves.** Its time is older than the tag's. Dropped (`Course.Add`).
- **Both ends of a body are held by two players who fly apart.** Each limb gets its own sum. The joints hold until the rope gives: the game's rope lets go at its length. The rig session saw joints open by 19 mm at most, but not with two ropes at them. Measure it.
- **A body is thrown into a pile of parts by a guest.** Their PC moves the body. What it hits becomes theirs for a moment (N4's bump). On the other PCs the body touches nothing, and the parts follow their paths. Both show the same.
- **The host's parts hit a body that a guest moves.** On the guest's PC those parts are followed ones. They push the body there, a tenth of a second behind the host's, but the guest is the one who counts. On the host the part flies *through* the body and isn't slowed down by it. That is a difference of 112 kg against a part. For small parts one can see it.
- **A followed body and this player.** It touches them, and they it. The first bump makes it theirs.
- **An arm ends up inside a wall.** On the owner's PC it can't. On others the path is right to about a centimetre. Only for somebody who is knocked out may an arm go into a wall for a moment.
- **Limits of a joint and a bend that is 2° off.** The joint pushes back a little, 50 times a second, and steering wins. If one sees it tremble: set the joints free (`ConfigurableJointMotion.Free`) while a body is followed.
- **4,095 bodies in one ship.** The numbers begin at 1 again.
- **A part of the ship has a name that looks like a limb's.** 48 bits have to match: once in 200 billion ships.
- **A guest's message with nonsense.** Limbs that don't exist, a piece that is led by another limb, more bends than limbs: refused. Any 4 bytes are a turn.
- **All eight are blown up at once, in the worst explosion.** 4 sets and 8 records are 380 bytes of each packet. For 2 to 3 s the parts get two thirds of what they had.
- **Cut into eleven pieces.** One cut after the other: two tags for each, the rest and what came off, 20 in all. Together about 1.5 KB, and then eleven groups with nothing to bend.
- **A joint is cut, and physics runs before the frame ends.** Unity takes a joint away at the end of the frame only. So it is set free first.
- **A boot pushes a body aside that lies still.** Nobody has news about it, as it moves nowhere else. It goes back to its place. The second draft let it lie where it was pushed, until its owner spoke again.
- **Somebody dies in a blast.** The body exists only when the blast is seen. Whoever moves it gives it the push right then, also in the frame in which it is made.
- **Knocked while it sleeps.** Three packets in 0.08 s, then a second of silence. They are for a tenth of a second later than what is shown. The first draft fell asleep again before that, bodies and N2's parts alike. Now they wait for it, and a test for each says so.

## What it costs

**Network, from the host to each guest:**

| | KB/s |
|---|---|
| One body, just died, everything swings | 0.65 for where it is, 1.1 for the bends: 1.7, for 2 to 3 s |
| Drifting and calm | under 0.1 |
| At rest | 0 |
| Eight at once, all swinging | 4.3 for the bends (4 sets), 5.2 for where they are: 9.5 |

**Processor** (estimated, from N2's measured parts at about 1.3 µs for each body read):

| | |
|---|---|
| Looking at a body that this PC moves: 11 limbs | 15 µs. Eight: 0.12 ms, 25 times a second |
| Steering a body that another moves | about 30 µs. Eight: 0.24 ms, 50 times a second |
| Physics of eight limp bodies: 88 limbs, 80 joints | **not measured** with followed ones. The rig session saw four free ones in frames of at most 23 ms, pictures included |
| At rest | nothing: they sleep on every PC |

No garbage while they move. A new body makes about 6 KB once, and each piece that comes off 4.

## Offline tests

`limp`, 15 tests: names and pieces, also of a body with fewer limbs; a bend in 4 bytes; a piece stays where it was in the whole; the middle through a cut; bends with 5% loss and 50 ms late (under 0.25 rad off while it swings at 2 rad/s, 0.045 at rest, hardly anything said about what is still); changing hands; calming down; eight bodies next to 300 parts in one packet; the messages, and what is refused; steering. And with all limbs of a body, each going where it is told: swinging at 5 m/s and cut at the waist (every limb within 2 cm of where it really was a tenth of a second before); starting 30 cm and 1 rad off (no limb over 8 m/s, no joint open by 3 mm); knocked while asleep; pushed aside while asleep, and back in its place; put; and the upper half of a cut body, turned and bent, when news comes late or another player's delay counts (no limb moves by more than 1 mm at once).

`Limp.cs` goes to `src\Core`, where the tests find it.

## Runs in the game

There is no baseline: no version shows the same limp body on two PCs. So the limits are the design's.

| Run | Length | Passes when |
|---|---|---|
| **The stand-in dies next to the host,** three times: drifting, thrown, against a wall | 2 min | Once it rests, 15 s at most, both PCs log the place of all 11 limbs. Within 5 cm, and 3° |
| **The guest grabs the body, drags it 10 m, throws it, the host catches it** | 2 min | It moves in the same frame as the guest's hand. At the change no limb moves by more than 3 cm in a frame beyond its speed |
| **Two ropes at chest and boot,** pulling apart for 20 s | 1 min | No joint open by more than 5 cm, nothing trembles (no limb changes its direction more than 5 times a second at over 1 cm) |
| **Cut at the waist while two pull** | 1 min | Each has their half. The pieces are the same on both |
| **A blast among eight bodies** | 2 min | No frame over 33 ms. Our own work under 0.5 ms for each frame. Under 40 KB/s |
| **The guest joins with three bodies lying there,** one of them only an arm | 1 min | Same places, no movement at all in the first ten seconds |
| **The splitsaw takes a forearm off the stand-in,** who dies 20 s later | 1 min | The forearm starts within 5 cm of where the arm was shown, on both PCs. The body has ten limbs |
| **The host saves with two bodies and loads the ship again** | 2 min | Every limb within 1 cm and 1° of where it lay. Nothing moves in the first ten seconds |
| **Hands and grapple on a followed body** | 1 min | Both take it. Pushing off from it works too |

In the log, every half minute: `Bodies: 3, 14 pieces, 2 moved here, 1 follows, 12 at rest, bends 1.1 KB/s, furthest off 0.8 cm, joints at most 1.2 cm`.

## Not known yet

- **How steady a followed body is.** Physics gets a speed for each limb *and* solves the joints between them. The speeds agree with the joints, so there should be little to solve. Ten minutes with two figures and no network show it: one free, the other steered to follow it 0.1 s later. If it trembles, free the joints; if that isn't enough, make it kinematic and only free for the moment a hand reaches for it.
- **Whether layer 26 is really empty.** It has no name, and touches everything by default. No object on it was looked for. One line in the log at the start of a ship settles it: how many colliders are on it.
- **Whether pushing off works from a followed body.** The mask is widened by a patch on `PushOffBuffableData`; whether it has layer 20 at all isn't in the code but in the data.
  The name `get_PushLayer` comes from its interface; the build's check of names says whether the class has it.
- **How well a rope pulls a limp body.** Open in the rig report as well.
- **Whether a body in one's own hands bumps into oneself.** The hand puts what it holds on another layer, but only what is on the game's layer for things to grab (read: `HandGrab.StartGrab`, `EndGrab`). A limb on layer 20 stays there, and that layer touches the player. Look at it in the run with hands. If it pushes: `Physics.IgnoreCollision` between the holder and that piece.
- **Whether physics keeps the weight's place** when `centerOfMass` and `mass` are set on a limb, and how smooth limbs are drawn that hang in each other. The rig session did the second for its pictures. The ten-minute trial shows both.

## What goes

Nothing of today's: `Catching` stays for the living. The rig's own `GoLimp` is used as it is.

## Where this page and the damage page differ

[Damage and death](../damage-and-death.md), sections 3, 8 and 13. Settled on 2026-12-23 by the planning session: a body that is cut lengthways stays two halves (the owner is told, and can still change it), and "knocked out, but alive" keeps its bit and is built when something needs it. The other lines still need a yes when their step is built.

| | There | Here | My pick |
|---|---|---|---|
| Steps | N6a: hits and wounds. N6b with B7: bodies. Cuts in B10a, torn limbs in B10b | One step | Theirs. This page is **N6b**. `LimpBodies.Cut` waits for B10a. N6a needs nothing from here |
| What a cut in two sends | A plane, the pose, and which of the 11 limbs go to which half | The joints that are cut, 2 bytes. No pose, as everybody has the bends | Both: the plane for the looks, the joints for the bodies. The pose can go |
| Lengthways | Two halves, and "the joint nearest to the plane goes" | What no joint holds falls apart. With several joints cut, one half can be an arm and a leg that fly separately | Only the nearest joint goes for the physics, and the plane is only looks. **Settled so** |
| `Bodies` | With resting poses, up to 500 bytes each | Without: the tags that follow have them | Here |
| Bytes for movement | 55 for each body | 26, and 43 more when bends are news | Here |
| Which limb a grapple gets when somebody dies | The one nearest to the hook | At first the chest | Theirs. The draft says so now |
| A blast | Speeds: 4 or 10 m/s, limb by limb | At first the game's forces | Theirs. The draft does so now |
| Test: at rest | After 10 s | 15 s at most: one that drifts at 5 m/s needs 10.3 s | 15 s, or a body that doesn't drift |
| State of a player (burning, leaking and so on) | 3 bytes in every packet | N5 has 7 spare bits | One byte more: it is 10 bits now that nobody is warned when somebody aims at them. 0.08 KB/s to each guest |
| Knocked out, but alive | Not there | One bit, and a figure that hangs from the pelvis | Keep the bit. Build it only if a case needs it |
| Stiff (frozen), one joint broken | The springs change later | The springs are remembered once, when the body is made | Whoever changes them also tells `LimpBodies`: `Drives` |
| A dead body hit by the air rushing out | Pulled like a person | Nothing here does it | The damage work pushes the limbs on the PC that moves them. No message needed |

## Order of work

1. `Limp.cs` with tests, and the additions to N5's two files: with N5, as they change its messages.
2. The ten-minute trial above, with B7. It needs no network.
3. `LimpBodies.cs` with one body: moved, followed, taken over.
4. `Killed` with the pose, `Bodies`. Needs a protocol number. 5. Blasts. 6. Cuts, with B10a. 7. Knocked out, if it is wanted.

## What it leans on

- **B7** of the build order (going limp) and the damage work's list of bodies, its limit of eight and its messages.
- **`ship-explosions`:** that the host decides every blast. If each PC made its own, a body would be pushed twice.
- **N4** for owners, pulls and throws, and **N5** for the packet.
