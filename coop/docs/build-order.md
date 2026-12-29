# Build order

What gets built, in which order, and what waits for what. It joins the [refactor plan](design/refactor-plan.md) (R0 to R18 here) and the [netcode design](design/netcode-design.md) (N0 to N6 here; the refactor plan uses N1 to N7 for its open questions, which are other things) and the [player rig's report](design/player-rig.md) (B1 to B11 here). The planning session keeps this page.

**What is open now stands in the repository's issues.** This page has the order of the first weeks, and how much is tested.

| Stage | What | Waits for |
|---|---|---|
| **1. First fixes** | R1, R2, N0, N1: small bug fixes, measuring how late messages are, one clock, movement no longer held up by cuts | nothing |
| **2. The frame** | R3, the new compiler, R4, R5, R6, R7. One session at a time, as all of it touches `Plugin.cs` | stage 1; a baseline run in the game (R0) before R3 |
| **3. Three lanes** | see below | R4 to R7 written and through the full check. **Not their game runs** ([side by side](#side-by-side-since-2026-12-25)) |

| Lane in stage 3 | Order |
|---|---|
| **Ship** | R15 (movement in one file), N2 (the shared timeline), N3 (beams and cuts on it), N4 (who owns what, two players pulling), N5, then R16 |
| **Players** | R12 (the player figure), B1 (rig), B2 (moving by code), B3 (the own body), B4 (clips in the game), R13, R14 (damage as one event), N6 with B7 (limp bodies), B7b (bodies in the next shift), B8 (deaths by cause), B9 (holes), B10 (cut in two, limbs off), B11 (blood) |
| **App and looks** | R8 (host rules), R9, R10, R11, then R17 (the game's own look), B6 (our sound bank) and sounds |

- **R4 to R7 are written down, commit by commit** ([pages](design/refactor-steps/README.md); only R4's drafts were ever compiled). R6 comes in two branches: all features, then telling the others and a test that breaks each one ([why](design/refactor-steps/R6-features.md)). `Ship.Now` moves from R7 to R16.
- **After G2, R15 comes first,** as N2 waits for it. Small mends go in before R4 or after R7, not in between.
- **Animation can start early.** Authoring in Cascadeur (B5) needs only the final bone list, and the rig's report has it. It starts with a few test moves for the owner to judge. They play in the game once B4 is in; until then `clip_check.py` draws them.
- **Skipped:** P1 of the audit, as N2 replaces that code.
- **R11 is smaller than planned:** the test list, the measuring and the status line stay visible for now ([decision](../../docs/goals.md#decisions-2026-12-22)).
- **N2 and N3 follow each other quickly.** Between them, parts and cuts are out of step.

## Side by side, since 2026-12-25

The owner: "Don't get held up on waiting for disparate steps. If something can reasonably be done without waiting for something else, it should be. Parallelize development where reasonable."

- **The lanes start before G2.** They build on `claude/next`: main plus R4 to R7. One session merges into it, step by step. Only what has passed its game runs and its review goes on into main.
- **Lanes at work:** the frame and the app (V1, R8, V3 to V5), the ship (R15, N2 to N5), players (R12, B1 to B4, then limp bodies, holes and cuts on one PC), damage (R14a to c, N6a, B8), sound and blood (B6, B11's parts that need no figure), animation.
- **First in each lane is what others wait for:** R12's move out of `Plugin.cs`, R14a's cut of `Harm.cs`, R15.
- **What truly waits:** bodies over the network (N6) for N4 and N5. Until then limp bodies and cuts are built and tried on one PC.
- **Game runs are bundled** over all lanes, and there are far fewer of them ([how much is tested](#how-much-is-tested)). G2, everything against the baseline, is dropped.

## How much is tested

The owner, 2026-12-25: "How much is necessary to ensure things function, as oppose to ensuring they are optimal? Optimal can come later." No test is thrown away. They run when they can tell something new.

| When | What runs |
|---|---|
| Every commit | The offline checks, under 2 minutes |
| A step that only moves code | One game run: start, host, cut (12) |
| A step that changes something | Its own one to three game runs, the shortest that show it works |
| Before main gets a set of steps | **The short round,** about 30 minutes: 12, 16, 24, 119, 61, 58, 43, 50, 51, 76. Joining, leaving, coming back, a lost connection, four players, a career shift with pay, and the player's own saved ship |
| Before a version for others to play | The rest that touches pay, saves and sessions, once |
| When somebody works on it | Frame times, smoothness, comparing with the baseline, faults made on purpose, all 13 ships, long waits in the menu |

- **A run that passed isn't repeated** unless the code that it shows has changed since.
- **A test that fails by its own fault** gets one mend. If it fails so again, it waits until its feature is worked on.
- **The rehearsals of the test scripts** (11 minutes) run only when those scripts change, and only the ones that belong to the change.
- **Reviews:** one round, then a look at the mends. A second full round only for pay, saves and what travels.

## Where it stands

- **Stage 1 is done** (0.19.0, protocol 32), and ran in the game on 2026-12-23. A guest's cut and thrown parts still move roughly: N2 is for that.
- **Exploding ships are explained** (2026-12-23, [report](design/ship-explosions.md)): our test cuts through a fuel tank, and the game's own chance decides how far that goes. The mod isn't at fault, and host and guest see the same. Two runs are never the same ship after the first cut. So N2 starts with a calm ship and fixed parts for the tests (`-Calm`), and scores each guest against its own host.
- **N4 has to decide** how a blast pushes the parts that a guest owns.
- **Damage, death, sound and interface are designed** (2026-12-23): [Damage and death](design/damage-and-death.md), [Sound and interface](design/sound-and-ui.md) and [the missing sounds](design/sound-and-ui-sounds.md). Nothing of them was tried in the game. The owner answered all choices on 2026-12-23 ([goals](../../docs/goals.md#decisions-2026-12-23)). The pages follow them.
- **They split some steps:** R14 into a to c, N6 into a and b, B8 and B10 into a to c ([order](design/damage-and-death.md#13-the-order-to-build-it-in)), and R17 into a to e ([order](design/sound-and-ui.md#in-which-order-to-build-it)).
- **Friendly fire can end a friend's career** with "No Revival" or limited lives. That is no longer a fault: the owner wants a team-mate's kill to cost a life (2026-12-23). Leave friendly fire off in such a career if nobody wants to risk it.
- **The first author's 0.19.0** came in on 2026-12-23, after R3 and the compiler and before R4: ready-up in the Hab, a team end screen, pay kept for guests who drop out, cold and radiation for everyone, and more. It is a different version from the 0.19.0 here, with the same number, so this one went on with 0.50.0.
- **Stage 2 has started** (2026-12-23): the baseline in the game, R3 and the new compiler, in one session. R4 to R7 follow, one at a time. Beside it: the first test animations.
- **Taking a limb off a living player** at any place (B10b) needs a new kind of cut in the rig code.
- **The rig's report is accepted** (2026-12-23, after two game runs). Not seen in the game yet, so each is tried in its own step: flames and electricity on our body (B8), stains as thin meshes (B11), and how well the grapple pulls a body (B7). B1 also has to hide the cloth that pokes through the leg guards and straps.

## Left over from the review of 2026-12-24

Found by reading in what 0.50.0 brings and in the mends after it. None of it is urgent. Each goes with the step that changes the place anyway.

| What | Where | Step |
|---|---|---|
| A clone goes on the killer's bill only if both are still in the session when the shift ends. Otherwise the one who died pays (the owner, 2026-12-25). Before, nobody paid when the killer had left, or when the link dropped as `Killed` was sent | `src/Core/Clones.cs` | Mended with R14b |
| What `Cold` costs isn't measured | `src/Cold.cs` | The runs for 0.50.0 |
| Is N, the key that skips dialog, also one of the game's own? | The game's data | The runs for 0.50.0 |

## Protocol numbers

| Number | For |
|---|---|
| 31 | 0.18.0 |
| 32 | N1 |
| 33 to 99 | not used here: the first author's 0.19.0 has some of them, up to 37 |
| 100 | 0.50.0: that content in our version |
| 101 | R6, telling the others (`TurnedOff`) |
| 102 to 107 | never used. They were planned for N2 to N6 and R8, and the final number is the next free one when a step comes in: 110 and up for N2 to N6 |
| 108 | R14b, every death with its cause (`Killed`) |
| 109 | R8, the host's values as dials (`Rules`, `Level`) |

Planned numbers can still move. Each step asks the planning session for its final one when it lands. **Our own new entries in `Msg` count from 100** (`TurnedOff = 100`). Those that came with the first author's 0.19.0 keep the numbers they had there, from 58 on. 200 and up are never sent.
