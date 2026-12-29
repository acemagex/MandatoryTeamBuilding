# N4: who moves what, and two players at one part

Step 4 of the [netcode design](../netcode-design.md#who-simulates-what). Designed on 2026-12-23, built on 2026-12-25 on top of [N2](n2-timeline.md) and [N3](n3-events.md).

**Where it stands (2026-12-25):** it is in `src\`, and all offline tests pass. **Not proven:** nothing has run in the game. An independent reviewer went through the first draft: 13 mistakes, all settled here. The sums about swinging are worked out, for a part and up to four players in one line.

## In short

- Every PC says one thing only: *how this player grips which part*. The host works out from that who moves the group, and tells everyone.
- Nobody waits for the answer. The rule is the same everywhere, so your PC knows what the host will say, and begins at once. It can be wrong for one round trip: guests don't know the two waiting times below. Then the part moves here, is the host's for a moment, and is yours again.
- Two players pull at one part: the host moves it and adds both pulls up. When one lets go, the other has it back half a second later.
- What you hold or threw can bump into a loose part and take it along, without waiting for the host.
- What your part hits does damage as it hit on *your* screen.
- A player you throw flies off at once.

| File | What it is |
|---|---|
| [`Core/Owners.cs`](../../../src/Core/Owners.cs) | The rule, the host's judge, a guest's guess, what a player grips, the messages |
| [`Core/Pulls.cs`](../../../src/Core/Pulls.cs) | A pull in numbers, and the sum of several |
| [`Core/Flung.cs`](../../../src/Core/Flung.cs) | A thrown player on the thrower's screen |
| [`Ship/Holding.cs`](../../../src/Ship/Holding.cs) | The game's hands, ropes, throws and blasts |
| [`Ship/Held.cs`](../../../src/Ship/Held.cs) | What the ship's other files ask about it, and how a group is called on a guest's PC |
| [`Ship/Impacts.cs`](../../../src/Ship/Impacts.cs) | Where an impact counts, and taking loose parts along |
| [`App/Moments.cs`](../../../src/App/Moments.cs) | Throws and lines between players: `Throws`, `Thrown`, `ByNow` |
| [`test/OwnerTests.cs`](../../../test/OwnerTests.cs) | Offline tests |

**Nobody else in the ship:** then all of this is off. Every call goes through to the game as without the mod.

## Differences from the design

| The design says | Here | Why |
|---|---|---|
| A guest claims a *group*, the host answers | A guest names the *part* it grips, and how. The host looks up the group every time | Then a cut needs no case of its own: whatever is still joined to the part in your hand stays yours |
| `Claim`, `Owner`, `Return` | `Gripped`, `Owners`. Giving back is the grip "none" | One message for all of it |
| One packet for a player and their load | Left for N5 | N2 gives both the same moment, so they fit together already. N5 only saves the frame around it |
| Groups tied together by a rope belong to one PC | Each group has its own owner. A tether between a part in your hands and one in mine pulls at each on the PC that moves it, against the other end as it is shown there | It would tie together what two players carry, and a tether to the hull would tie half the ship. What it costs: such a tether gives way about 0.1 s late |
| What is touched can't be taken by others for 1 s | Not by bumping or throwing, for as long as it is theirs. Hands, ropes and tethers can take it at once | Somebody who reaches for a part should get it |

## The rule

| Grip | Strength | It ends |
|---|---|---|
| Hands, grapple | 3 | On letting go: becomes *thrown*, if this PC moves it |
| Tether | 2 | On recall: the same |
| Thrown, bumped | 1 | Slower than 0.5 m/s and untouched for 1 s; or after 10 s |

1. The strongest grip has it. Its PC moves the group.
2. **Two or more pull with the same strength** (3 or 2): the host moves it.
3. Two that are only loose (1): whoever has it keeps it, until that ends.
4. **After two pulled and one let go,** the host goes on for 0.5 s. They may take it again.
5. **A tether gets a thrown part back only after 1 s.** Or you couldn't throw anything that hangs on one.
6. Nobody: the host.

As in today's version hands beat a tether. New is only what happens between equals: today the first one keeps it and the second one pulls at nothing.

## Messages

Sizes without the frame, as in N2. All are certain and in order, except `Pulled`.

**`Gripped`**, guest to host, when something changes: visit 4, *took* 2 (see `Shove`), count 1; per part: name 8, grip 1. One part: 16 bytes.

**`Owners`**, host to everyone, when something changes: visit 4, count 1; per group: name 8, turn 4, player 1, everybody's grips 2 (four bits each). One group: 20 bytes. *Turn* counts up over all groups together, each time one goes to somebody else. Who joins gets every group that ever changed hands or is gripped.

**`Pulled`**, guest to host, **loose, 25 a second, only while the host moves something this guest pulls at**: visit 4, session time 8, count 1 (at most 8); per hand or rope:

| Field | Bytes | |
|---|---|---|
| Part, and the point it pulls at | 8 + 12 | The point as seen from the part |
| Where that point should be, and how fast that place moves | 12 + 12 | In the bay, m and m/s |
| Spring, damper | 4 + 4 | m/s² for each metre, and for each m/s. What the part weighs is in it |
| Flags | 1 | Pulls at the middle; turns it too |
| Hands only: how it should be turned, how fast that turns, spring, damper | 16 + 12 + 8 | |

One hand is 102 bytes, two are 191.

**`Shove`**, 48 bytes, guest to host or host to guest, [with a moment](n3-events.md#messages): one throw or blast against a group that another PC moves. It has the numbers of the game's own call. The one who moves the group makes that call. It has a number for each receiver.

**`Knock`**, 48 bytes, guest to host: two parts hit each other where it counts. Names 8 + 8, place and direction seen from the first part 24, speed 4, visit 4. At most 20 a second, one for each pair in 0.1 s, none under 0.5 m/s.

**Changed:**

| Message | Change |
|---|---|
| `Moves` | Each record has the group's *turn*: 85 bytes. The header has *took* (2 bytes): 20. So 13 groups in a packet ([N5](n5-small.md) makes it 55, and 21 groups). The holder byte keeps only its two flags |
| `Pose` | One more byte: the last throw this player made come true |
| `Launch` | One more byte: which throw it is |
| `Leash` | Two more bytes: which tether it is |

**Gone:** `TellTaken`. Nobody is refused any more: the strongest has it or it is shared.

It is protocol 112.

## Who does what

**Taking hold.** Your PC moves the group in the same frame, by the rule. `Gripped` goes out before the first `Moves` about it. So the host knows when that comes.

**Letting go.** The part stays yours as *thrown*. When it is slow: first its last state, certain, and then `Gripped` with "none". The host takes it over from exactly there. Your PC looks in every frame but sends states only 25 times a second, so the "none" waits for the next one.

`Gripped` and `Owners` count as soon as they come in, not at a moment of the timeline (N3): they are about who may move a part from now on, and nothing of them is seen.

**While another PC moves it,** your game's hands and ropes still work out their push in every physics step. That push is kept off the body: your PC only shows it.

- **The host moves it** (two pull): your pull goes to the host as numbers. In the game's code: `HandGrab.UpdateConstraints` has 4 calls of `AddForce` and 2 of `AddTorque`, `LaserRope.ApplyPositionForce` and `ApplyRotationForce` one each. (read) A transpiler puts ours in their place, and refuses if the number is another one. The calls that move the *player* go through as they were. So you are pulled along by the part you see.
- **Another guest moves it** (stronger grip): your rope pulls nothing, as today.

**The sum** (host, each physics step): each pull is worked out against where the part is *now*. Nobody sends a force. A force that was right 0.1 s ago makes a part swing.

- Only those pull who have the strongest grip. A tether doesn't pull at what somebody has in their hands.
- Late pulls are softer. A pull counts in full up to 0.1 s old if the host pulls at the part too, and up to 0.06 s if only guests do. After that the spring falls with the square of the age. From 0.15 s it fades, at 0.3 s it is over. "The host pulls" means in this physics step: a slack rope doesn't count.
- Damping is at least 1.6 times the root of the spring.
- At the end of a beam a push moves that end more than one at its middle: 4 times for a 6 m beam of 100 kg, up to 46 for something that has all its weight in the middle (worked out). The sum knows the lever. A rope's damping acts along the rope at that point, and across it on the middle: across at the point it would whip a beam's end about. When all pulls together would be too much for one physics step, all get weaker by the same share. And a rope brakes the spin that swings the end it pulls at, or the beam would go on turning about it.

**A throw or a blast** is a call the game makes on the body: `GrapplingHook.OnThrowPressed` and `OnRangedThrowPressed` (one `AddForceAtPosition` each), `ThrowController.GrabbedThrow` for the hands (two `AddForce`), `PushOff.PushInfo.ApplyPositionalForce` for pushing off from something (one `AddForceAtPosition`, in every physics step for as long as it takes), `CombineExplosionForcesSystem.MaybeApplyCombinedForces` (one `AddExplosionForce`). (read) `OnRangedThrowPressed` runs some time after the button, when the game has found what is in the way. Until 0.50.0 our code looked too early, so a guest's push did nothing to parts ([bug 4](../bug-hunt.md#4-a-guests-grapple-push-does-nothing-to-parts)). Now it is in the call itself. If nobody has the group, the thrower's PC takes it as *thrown* and pushes at once. If somebody has it, they get a `Shove`. If that is the thrower by then, they get their own back.

**An impact** counts on one PC: with the guest who moves one of the two groups (two guests: the lower number), otherwise at the host. The guest sends `Knock`. The host then calls the game's own `TryApplyImpactDamage` and `HandleECSCollisions` with the guest's numbers. So what breaks is still the host's decision, and it comes back like every other change.

- **`Fires.BeforeWorn` stays,** with [bug 6](../bug-hunt.md#6-knocks-wear-things-down-on-a-guests-pc-only) mended. On a guest it refuses all wear, also where nothing hit anything: a reactor that is cut off, joints that break, a part that loses weight. On the host it does nothing, so what a guest's `Knock` does there gets through.
- **A part without a name counts on its own PC,** whoever moves the other one: nobody else has it. That is a demolition charge, which sticks to what it hits by `HandleECSCollisions`. (read) No `Knock` is sent for it.

**Not carried over:** the pull of air through a hole (`ApplyBreachForceSystem` and the two systems that add up such forces) at a part that a guest moves. The host's push is steered away again there, and the guest's own game only pulls if its own room leaks. The small push of an electric arc (`ElementalArcSpawnerSystem.ApplyForceToTarget`): each PC makes its own arcs. And turning something with the grapple while somebody else pulls at it too: it doesn't turn. All are rare, and nothing goes wrong by them.

**Taking along.** Something you hold or threw touches a group that nobody has, under 10 t and not fixed: that is yours too, as *bumped*, at most 8 at a time. What you only bumped doesn't pass it on. Your own body does the same once a part has gained 0.02 m/s from you, as today.

## Players

- **Thrown:** the thrower draws them flying off at once, up to 1.5 m ahead of where they are shown. When their position says that the throw came true, the offset fades: over at least 0.3 s, and never so fast that they seem to fly backwards. If nothing comes within 1 s, they weren't thrown, and they glide back.
- **Lines** pull towards where the other player is *by now*, up to 0.15 s ahead of what is shown.
- **The host's sliders** (new in the first author's 0.19.0). *Push speed*, 0 to 30 m/s, 10 to begin with: the thrower draws the others with the speed that it sends, `Launch.SpeedAt`. At 0 nothing is sent and nothing drawn. If the host has just lowered it, the one thrown flies slower than drawn, and the offset fades as always. *Tether strength*, 0 to 2: it changes how hard and how fast a tether pulls at most (6 m/s² and 8 m/s, times the strength), not how it answers to each metre. So it swings up no sooner at 2 than at 1 (worked out).
- **Two bugs of the bug hunt end here.** Its [bug 14](../bug-hunt.md#14-a-tether-comes-back-after-breaking-free): an old "still on" can't tie you up again after you broke free, since each tether has a number. And, one of the small ones: a tether ends when its owner leaves.

## The numbers, and why

| Number | Value | Reason |
|---|---|---|
| Settle | 0.5 s | The design |
| Loose: slow, quiet, longest | 0.5 m/s, 1 s, 10 s | The design |
| A throw against a tether | 1 s | As today's `KeepAfterLetGo`: long enough to get out of its reach |
| Loose things change hands | only when the one who has it is done with it | Or two guests' parts would hand each other back and forth in every touch. This was a wait of 1 s as well (`Judge.Least`), but the rule never got that far, so it is gone |
| Pull: full until, when the host pulls too | 0.1 s (`pulls.fresh`) | A guest then pulls as hard as the host, up to 60 ms away. [Below](#two-at-one-part-strong-or-calm) |
| Pull: full until, when only guests pull | 0.06 s (`pulls.guests`) | With 0.08 two far guests swing up. [Below](#two-at-one-part-strong-or-calm) |
| Pull: fades, over | 0.15, 0.3 s | At 0.4 s of delay in all, a full pull would swing up |
| Strongest pull | 50 m/s², 100 rad/s² | No hand or rope of the game comes near |
| A guest's state counts from | 0.3 s before the host heard of the grip | They began earlier, by their way to the host |
| Silent | 2 s | The design. Then the host has what they hold, until they are back |
| Pushes that wait | 2 s | Longer than any round trip we measured |
| Knock | 0.5 m/s | Less does no damage (likely: it is under every range the game's assets show) |

### Two at one part: strong or calm

**Worked out, not seen in the game yet.** The first game run with N4 has to show both numbers. As dials they can then be tuned live.

Your PC shows the part some 0.2 s late, your body follows that, and your pull takes some 0.05 s to the host. If pulls that late count in full, a part can swing up. If they count for less, a guest is weaker than the host, and the owner wants both to pull alike. What decides it is whether the host pulls as well: they pull at where the part is now, and that calms it.

Worked out on 2026-12-24, step by step, in one line, for light to heavy parts and for ways of 0.05 to 0.2 s to the host. The worst case of each: what is left of a swing after each second. Over 1 it grows.

| Who pulls | 0.06 s | 0.08 s | 0.1 s | 0.12 s |
|---|---|---|---|---|
| The host and one guest | 0.77 | 0.66 | **0.55** | 0.44 |
| The host and two guests | 0.67 | 0.51 | **0.63** | 0.78 |
| The host and three guests | 0.55 | 0.69 | **0.85** | 0.99 |
| Two guests, up to 0.15 s away | **0.89** | 1.08 | 1.12 | 1.10 |

How hard a guest pulls against the host, on average between two packets:

| Way to the host | 0.06 s | 0.08 s | **0.1 s** |
|---|---|---|---|
| 35 ms (as played) | 92% | 100% | **100%** |
| 50 ms (as played) | 75% | 97% | **100%** |
| 75 ms | 42% | 73% | **95%** |
| 100 ms | 26% | 46% | **72%** |
| 150 ms | 11% | 20% | **31%** |

- **When somebody lets go or joins in,** the number changes at once. That adds no jerk: a player who lets go jolts the part by 20 to 30 m/s² anyway, with or without it. Changing it slowly doesn't help either. A host who grabs and lets go all the time doesn't swing it up, up to 0.15 s away.
- **Tried and dropped:** more damping (it swings up sooner, as the damping is late too), and measuring each guest by their own delay (two far guests then pull in full, and swing up: 1.11).

**What stays:**

- Two guests without the host pull softly. The nearer one is stronger: 75% at 50 ms against 26% at 100 ms.
- It still swings up without the host with two guests who are both 0.2 s away (1.11), and three who are all 0.15 s away (1.05). Three at 0.12 s hardly calm down (0.95).

Carrying the pull ahead by its speed, which the first draft did, makes it swing up. So a shared part trails behind both players by the way to the host: 0.15 m at 3 m/s.

## When something goes wrong

| What | What happens |
|---|---|
| A `Pulled` is lost or late | The last one counts, and gets weaker with its age |
| `Moves` overtakes `Owners` | It names its turn. A higher one is believed, a lower one is dropped |
| Two take hold at the same moment | Both begin. The host hears both, moves it itself, and says so. Both see it come to where the host has it: one round trip of movement apart, at most some 10 cm at walking pace |
| The host is slow | A single holder notices nothing. A shared part gets pulled more softly |
| A holder is silent for 2 s | The host has it. On their return, the first message gives it back |
| A holder leaves | The host has it, from where it shows it |
| Somebody joins | `Owners` for all that isn't as at the start, after the changes to the ship |
| The host leaves | `Holding.End()`: every call goes through to the game again |
| A grip that can't be | The message is refused, as every malformed one |

### Attacks on this page

- **A cut while two players pull.** The next look at the grips finds two groups. The one with only your grip is yours after 0.5 s, the one with a new name at once. No rule for it. In the tests.
- **A cut through what I hold, and my half gets a new name.** My PC goes on by the rule. The host agrees when it hears of the cut.
- **A guest carries a fuel tank past a live reactor.** The host judges heat and current by where *it* has the tank, a tenth of a second behind the guest's hand. So it may blow up a few centimetres early or late for the guest. That stays: the host decides every blast.
- **A guest carries something frozen, or something that leaks.** Both hang on the part and come along. Whether it thaws or shatters is the host's decision, from the guest's `Knock`.
- **A blast while the group changes hands.** The host sends the push to whom it takes for the owner, with a number. That player's next state says which number it includes. If the group goes to someone else first, the push is made by them. Two things can go wrong: it was made, but the state that shows it was refused (then the next one makes it on the host's older state: right), or it is made on a part that has just left the player's hand (right too: it is still theirs). In the tests.
- **A blast against something in my hands.** I get the push as well, and my hand pulls it back, as it does for the host.
- **A guest whose clock jumps.** Pulls count by when they came if their time is ahead, and end if it is behind. States of a part they have just taken are refused if their clock is more than 0.3 s behind: up to 1.5 s, until the clock is right.
- **A part falls asleep while two hold it.** Every push wakes it (Unity). Nobody pushes, and it lies still: right.
- **800 parts at once.** The judge only looks at what is gripped: some 30 parts. A held part that touches many takes 8.
- **I hold a part against the hull, and hammer it.** One `Knock` for each pair in 0.1 s. The game has a pause between two damages of a part, too.
- **I throw a part, it goes back to the host, and hits in that instant.** The host takes a `Knock` from whoever had it less than a second ago.
- **Two guests' parts hit each other.** Both PCs see it, at different moments. The lower number counts. The other one sees sparks and later the damage.
- **I throw what we both held, and you had just let go.** The host gave it to me while my throw was on its way. It sends the throw back to me, and I make it.
- **My tether is on a part that you hold.** Yours, and my tether doesn't slow you, as today. When you let go, it is *thrown* for a second. Then my tether has it.
- **A tether's group gets another name by a cut.** The old name stays gripped as *thrown* until it is slow. If a piece still has that name, it is mine for a second or more. Harmless.
- **Somebody on a slow line holds one end of a girder.** They pull softer with every 0.1 s. At 0.3 s the other one carries alone, and it is still shared: the host moves it.
- **Heat and current on something I carry.** The host judges by where it has the part, about 0.1 s behind me. Accepted: the damage is the host's in any case.

## What it costs

- **Network, a guest up:** 16 bytes for a grip. While two pull at one part: 2.8 KB/s with one hand, 5.0 with two. Impacts under 1.2 KB/s.
- **Network, the host down to each guest:** 20 bytes for a change. `Moves` gets 5% larger: at its limit of 3 packets that is 975 groups a second and not 1,050. On the largest ship in the worst seconds of a blast (N2: 620 to 1,050 moving) each group gets its turn every 0.65 to 1.1 s and not every 0.6 to 1. N5 makes the record short.
- **Processor** (estimated): the judge about 10 µs a frame, with 150 grips. The sum about 5 µs for each shared part and step. Which groups this player has a grip on is worked out once for each frame, some 10 µs for 40 grips, so that `Movement` can ask for every group. An impact costs a few lookups, about 1 µs: 1,400 impacts a second after a blast are 1.4 ms a second. No target is near.
- **Garbage:** about 1 KB for each `Pulled`, 25 a second, only while two pull.

## Offline tests

`owners`, 12 tests: the rule as a table, taking, sharing, throwing, letting go, cutting, leaving, late news, loose ends, pushes, messages. One plays four players who grab and let go at random for five minutes with 50 to 200 ms of delay: after every round of it all four PCs must name the same one, and the one that the rule names.

`pulls`, 10 tests: it settles in the middle, a weaker one gives way in proportion, old pulls end, the end of a beam across and along, turning, two players far away for 20 s, a guest pulls as hard as the host, it calms down whoever pulls (each pair of guests, the host with one to three, the host on and off; ways of 0.05 to 0.2 s, light and heavy parts), thrown players who never fly backwards, also when thrown twice.

## Runs in the game

| Run | Length | Passes when |
|---|---|---|
| **Two at one part** (G 25 to 27 today): the stand-in holds one end, the game's player the other, 2 m apart | 2 min | It comes to rest in the middle within 2 s, off by under 0.2 m. After that it moves under 5 cm. Tonight's baseline: the first one keeps it, and the second one's hand slides off |
| The same through 200 ms | 2 min | It rests within 5 s |
| **Two stand-ins at one part, the game hosts and doesn't pull.** Both 0.12 s to the host and shown 0.25 s behind. Pushed at 1 m/s | 2 min | After 10 s it moves under 0.2 m/s. Once more with `pulls.guests` at 0.1: it should swing up. This is what the 0.06 rests on |
| **The game's player and a stand-in 75 ms away** pull against each other, equally hard | 1 min | It rests within 0.1 m of the middle, and calms down within 5 s |
| The game is a guest and takes 20 loose parts | 2 min | From closing the hand to the part following: the same physics step in all 20. Parts put elsewhere: none |
| The game is a guest and rams a panel into the hull at 8 m/s, ten times; then the game hosts and does the same | 4 min | The same number of damages, give or take two |
| A blast next to a part that the stand-in holds | 1 min | The part gets faster by what the same blast gives a free one, within 20% |
| The game is a guest: three demolition charges thrown at a wall, and at a part that the stand-in holds | 1 min | All stick |
| Throwing the stand-in, 10 times | 1 min | They move on in the next frame, never backwards |

The stand-in (`FakePeer`) grips, pulls and, hosting, decides for the real player's parts. Thrown, it flies off a little way and glides back after three seconds. In the log, every half minute: `Owners: 14 changes, 2 shared, 3 pushes sent on, 0 made late, 6 knocks told (0 too many), 0 made for guests`.

**The shortest run that settles most** is the first one, with the two after the 200 ms run right behind it. It also shows whether the transpilers find their calls.

## Not known yet

1. **Whether the plugin's code runs before the game's hands** in a physics step. If not, a grab counts one step later, 0.02 s.
2. ~~How often a part that a guest shows does impact damage today~~ (the design's guess 6). [Settled](n0-guesses.md#6-impacts): hundreds of times after one large cut, on things made of several parts. After N4 each impact counts once.
3. **`BaseRangedThrow` against many parts:** each becomes *thrown* and is the guest's for a few seconds. More than about 40 at once would fill the guest's upload; the log's "left" shows it.

## How it is in the code

- **`Holding` is asked by `Movement`** through `Sharing` (`Held.cs`): whether this PC moves a group, whether a guest does, whether news about it counts.
- **In a frame:** the groups are found, then `Holding.Update` looks at hands and ropes and tells what is taken. In a frame in which `Movement.Tell` runs, `Holding.Over` comes right after it and tells what is over. After a cut, `Holding.Count` finds the grips under the groups' new names.
- **In a physics step:** `Holding.FixedUpdate` before `Movement.Step`.
- **A guest can call a group by another name for a moment,** as they make a cut later. The host keeps the name that they use (`mNamed`) and says that it is gone once the group is its own again.
- **What went:** the holds with their waiting times, `Claim`, `TellTaken` and the message that somebody already holds a part. The checklist asks for "you both pull at it" instead.

## What it leans on

- **`ship-explosions`**: the host decides every blast, and a blast has to push parts that a guest moves. That is `Shove`.
- **The damage work** (`Wound`) uses no message of this page. An impact on a *player* is worked out by `PlayerMotion` on their own PC, as today.
