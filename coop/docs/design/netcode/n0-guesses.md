# Step 0: the guesses

The [netcode design](../netcode-design.md#guesses-to-settle-first-step-0) names seven guesses to settle before anything is built. This page settles what can be settled by reading. Written 2026-12-23.

**Read for it:** the code of the refactor branch (`cbe5249`), the game's own code and settings, 14 test runs (0.19.0, one PC, stand-in players), and the logs of both PCs from a session of two players (0.17.2, over Steam, 2 hours and 10 minutes). No game was started for it.

## In short

**None of the seven holds up the building.** Four are settled, two don't matter any more after N2 and N5, and one needs a run of a minute.

| Guess | Answer | What is left |
|---|---|---|
| 1. How far off the clock was in play | **Settled.** Up to 66 ms | Nothing |
| 2. Stopwatch playback makes players stutter | **Settled: it does,** by about as much as our target allows in all | Nothing. N2 plays by the frame's time |
| 3. The 2 ms sleep takes longer | **Hardly** (likely) | One number in the log of the next session over Steam |
| 4. Garbage causes long frames | **No,** not those over 80 ms. A few ms at most in the others | One line in the log |
| 5. What causes the view jumps | **The game itself,** at its shop and its message windows (likely) | One line in the log of the next session with somebody else |
| 6. How often a followed part does impact damage | **Settled: hundreds of times after one large cut,** all of them on things made of several parts | Nothing. The repair of [bug 6](../bug-hunt.md#6-knocks-wear-things-down-on-a-guests-pc-only) stops nearly all of it, N2 the rest |
| 7. How a body shows in the frame after a teleport | Open | A run of one minute, below |

## 1. The clock

The old clock took the shortest way a message ever had as "no delay", and gave that up only when a message was more than 1.5 s late. Every long frame puts the sender's game time behind for good. So from then on each message seemed late by that much, and parts were guessed that far ahead (read: `OldClock` in `Timeline.cs`).

In the two runs in which the game was a guest and still used it, it was off by up to 63 and 66 ms, and by 27 and 20 ms in the half minute after that. At 5 m/s that is 10 to 33 cm.

0.19.0 has the new clock. Its offset to the host's needs no measurement for N2: a constant mistake in it only makes the delay a little longer or shorter, and the delay is measured.

## 2. The stopwatch

The log has it for every half minute: how far a frame by the stopwatch differs from what the game says it took.

| | Half of all frames under | 98% under | Worst |
|---|---|---|---|
| Quiet flight | 0 to 1 ms | 0 to 1 ms | 1 ms |
| Right after loading or a large cut | 1 ms | 1 to 5 ms | 55 to 672 ms, in one frame |

(The log rounds to whole ms.) One ms sounds like little. But somebody who passes at 3 m/s is then drawn 3 mm too far or not far enough, in one frame of 7 to 17 ms. That is a speed wrong by 0.2 to 0.4 m/s, and the target is 0.1 on average.

N2 takes the frame's own time, and so do the bodies of N6. **Nobody may read a stopwatch for something that is drawn.** That is a rule for the review of N2.

## 3. The sleep

- `Thread.Sleep(2)` takes as long as Windows' timer allows: up to 15.6 ms with the usual one, about 2 with a fine one.
- Unity's own library asks Windows for a fine timer: `timeBeginPeriod` is among the functions that it imports (read). When it does so wasn't looked at.
- The mod already measures it, by Steam's own arrival time. But over Steam only 0.17.2 was played, which didn't write it down yet. Last night's runs went over the home network, where nothing sleeps: 0 to 1 ms.

**Even 15 ms would do little harm now.** Arrival times are Steam's, so the clock isn't fooled. It would only take 15 ms off the 100 that N2 has in hand.

*What is left:* look at the next session over Steam: `messages lay unread for 1/3/4 ms`. The second number should stay under 5.

## 4. Garbage

The game collects its garbage in small slices of 3 ms at most (`gc-max-time-slice=3` in its `boot.config`). So a long stop for it isn't to be expected, and there is none:

- **The session of two players:** 25 frames over 80 ms in the ship on the two PCs. In none of them did a cleanup end.
- **Last night's runs:** 41 such frames. One had a cleanup, at 88 ms.
- **Shorter frames:** at 196 frames a second, half minutes with three or four cleanups had a slowest frame of 13 ms, typically. A usual one takes 5. So a cleanup costs 8 ms at the very most.

How often: 2 in half a minute of quiet flight, 13 or 14 while 350 to 680 groups flew about.

So the packets of N5 are worth it for the network, and hardly for the frames. What makes the long frames is the cut itself (up to 61 ms), sending (41 to 51 ms, gone with N5), and one frame in which the mod does much at once.

*What is left:* one line in the log in N5: the slowest frames with a cleanup in them, next to those without.

## 5. The view

Two jumps in the session of two players, on different PCs.

| Turned by | In that frame | What was going on |
|---|---|---|
| 38° | 105 physics steps | **Somebody had just come back into the ship.** The game had stood still for about two seconds, and caught up all of it in one go, as it always does. Two seconds of turning in one frame: 18° a second is an ordinary slow turn. Explained (likely) |
| 62° | 1 physics step, 24 ms long | In the same second the log says "Clear of the other player, bumping is on". Both had been in the same place, and could touch each other again from then on. Nothing proves that it was that |

Since 0.18.0 the mod logs what happened just before a jump. In the 14 test runs there was none, but nobody turned or flew there.

**A guest's log has three more** (20°, 126° and 39°), each within one frame, and none of them names a bump or any other cause of ours. One came 3 s after the guest had bought a kit in the shop, one as the second shift began. That is the game itself. At its shop and its message windows (`GameState.NIS`) it hangs the player onto the thing, sets them level within 0.75 s and moves them in front of it within 1.5 s (`NISOrientationCorrectionController`, `NISPlayerMotionController`). It doesn't ask for the player's own turning meanwhile, which is where `View.cs` looks, so all of it showed as one jump afterwards.

For the first of the three no line in the log proves a shop or a window. But nothing else was found, in the game or in the mod, that turns a living player all at once and moves them half a metre with it. The 62° above can have been the same.

*What is left:* `View.cs` now tells this on its own, as "back from 4.2 s at the game's shop or a message window". A jump with "none known" after that would be something else.

**Found on the way:** after a stop of two seconds the game makes up to 109 physics steps in one frame. N2 is ready for that: each step asks for its own moment.

## 6. Impacts

Counted by 0.19.0 on a guest's PC: how often an impact *here* wore down something that another PC moves.

| Groups in motion | Damaged within about 40 s |
|---|---|
| 356 | 160 and 189 |
| 347 | 256 |
| 681 | 267 |
| 624, with the old way of moving parts | **2,613** |
| 32, after some pushes | 261 |

After that, not one more. So it isn't rare: every large cut makes two PCs disagree about the damage, hundreds of times over. Whether something breaks because of that depends on its strength. The logs don't say.

**What these numbers are** (corrected on 2026-12-23, after the bug hunt): not all impacts, but those that get past a patch of ours. `Fires.BeforeWorn` ([Fires.cs:193](../../../src/Fires.cs)) refuses all wear on a guest's PC, and the counter only sees what it lets through. For a thing made of several parts the game hands over its group. That has no name, so the patch takes it for something that isn't of the ship ([bug 6](../bug-hunt.md#6-knocks-wear-things-down-on-a-guests-pc-only)). For single parts the patch works: each of the six logs names the first five that it kept whole after an impact.

So the bug hunt's open question, how often this shows, is answered by the table. Bug 6 is mended since 0.50.0, so from there on the count has to be 0.

**What is left after that** (read), all in `HandleECSCollisions`, which goes past both patches:

- An opening in a *frozen* part gives way at once if the pressure on its two sides differs.
- The sound of a frozen part that shatters can be heard, though the part stays whole until the host says otherwise.

Both are rare. So N2's patch isn't urgent any more, and can come with N2.

## 7. After a teleport

Unity's documents say that writing a body's position shows at the next physics step, and that writing the transform's shows at once. They don't say what the smoothing between two steps does then: whether the part is drawn once on the way. N2's draft writes both.

**The run,** by itself and without a second player:

1. Load the smallest ship. Take one loose part, or cut one.
2. For 10 s each: every second, put it 6 m to the side in a physics step. First with the body's position only, then the transform's only, then both. Once with 30 frames a second (`Application.targetFrameRate`), once with 144: with 30 there are frames with two steps, with 144 frames without one.
3. In the four frames after it, log where it is drawn (`transform.position` in `LateUpdate`).
4. During the last 10 s its collisions are off. Send a ray at it: does the ray find it? (N2's second question.)

One minute, and three with loading. **Passes when** with both the first frame after the step draws it in the new place, and no frame anywhere between. If one does: switch the smoothing off for that step (`interpolation = None`), and on again after the next one.

## The shortest way through all open questions

What the pages of N2 to N6 leave open can be answered in four runs. Together about 25 minutes of the PC, and none needs a second person.

| Run | Minutes | Answers | Needs |
|---|---|---|---|
| **A. One part, alone** | 3 | Guess 7. Whether a ray finds a part whose collisions are off (N2). Whether a turn of the player's body shows one step late (N2) | 40 lines in `AutoTest.cs`. Can run before anything is built |
| **B. Two figures, alone** | 5 | How steady a limp body is that follows another, and what eight cost (N6). How many colliders are on layer 26 | The figure of B7 |
| **C. Two at one part** | 8 | Whether the patches find their calls, and whether our code runs before the game's hands (N4) | N4 built |
| **D. A guest that watches** | 8 | Whether cuts come at the moment of their beam, and whether the game's list of planes stays the same (N3) | N3 built |

And without any run, from the log of the next session of two players: guess 3, guess 5, how much Steam takes at once (N5).
