# The suit's moves, made again

All 25 moves besides burning are made again by [the rule](../animation-pipeline.md), as the owner decided. Only the suit's: the modpack's clips stay.

> **State on 2026-12-25.** The owner approved the pipeline and wants to see two or three moves first. **Burning is mended and cut, and three samples are made: choking, the hit in the belly, thrusting forward.** All four wait for the owner's look. No fourth sample is started before that. They were made while nobody could be asked, so gates A and B weren't opened; for the rest the gates hold. None of them is in the game yet.

| Move | Plan | Cut | Fastest hand | Chest turns | Contacts | Over our marks |
|---|---|---|---|---|---|---|
| Burning | `burning_loop.py` | 57, 207, 346 | 3.1 m/s | 115°/s | [all six](hands-on-the-suit.md#when-a-contact-counts-as-good) | by hundredths, see there |
| Choking | `choking.py` | 72, 210, 336 | 2.1 | 115 | left hand on the chest 1.6 cm off, 1.2 in; right one on the helmet 1.0 off, 0.7 in | the left palm by 0.2 cm; the right forearm 3.4 cm in the chest, frames 156 to 168 (2.5) |
| Hit in the belly | `hit_belly.py` | none, 136 frames | 2.4 | 172, a blow | both hands on the belly, 1.3 off, 1.1 in | both palms by 0.1 cm |
| Thrusting forward | `thrust_forward.py` | 42, 102, 200 | 0.8 | 111 | none | the forearms 3.2 cm in the trunk's sides (2.5) |

None has a leg swap, and each centre of mass stays within 0.8 cm of a straight line.

**Why these three:** choking has both hands on the suit for a long time, and its old version ran with the legs. The hit is a blow from outside that goes through the whole body, once. The thrust is the slow drift, with a loop, and five other moves are its family.

Old videos: `local/cascadeur/show/`, numbered.

**How the times are reckoned:** a round takes about 4 minutes on the PC. A quiet move needs 2 or 3, a wild one 6 to 8, and a loop one more. Each move also needs about 5 minutes without the PC for its beats, wild ones up to 15 for the film. **They rest on one move,** so look at them again after the first round.

| Round | Moves | How many | PC | Why there |
|---|---|---|---|---|
| 1 | Burning: cut into start, loop and end. Putting out a fire | 1 (and burning) | 45 min | Pat-out has a wrist turned by about 150°, and its hands must close at frames 29, 35, 40 and 49: the first test of fixed moments |
| 2 | Choking. Pulled by air. Holding an arm's stump, right and left | 4 | 70 min | Fear and pain gain the most. Both arm moves have turned wrists |
| 3 | Holding a leg's stump, right and left. Hit in the belly, in each arm, in each leg | 7 | 55 min | Code leads the hand to the stump: that must keep working. A hit may come from the ragdoll |
| 4 | Thrust forward, back, left, right, up, down | 6 | 65 min | One plan with six facings, so that they stay a family |
| 5 | Bracing, pushing off, rolling left and right | 4 | 45 min | Hands on a wall need IK, and leave at frame 20. First try of physics against a wall |
| 6 | Floating idle, tool held ready, switching tools | 3 | 30 min | Quiet: they come last |
| | **All** | **25** | **about 5 h** | and about 2 h without the PC. Waiting for the owner isn't counted |

**Nothing stays:** the owner wants the three quiet ones of round 6 made again too, last.

**Which of them are too fast, and which need hands on the suit?** Measured with `tempo.py` against the burning at half speed, which the owner chose. A move is too fast when a hand, the chest or the head is faster than there, or a hand is sped up harder.

| Move | Fastest hand | Chest, head turn a second | Too fast | Legs | Hands on the suit |
|---|---|---|---|---|---|
| Hit in an arm | 3.3 m/s | 110°, 141° | **yes** | still | other hand on the arm |
| Switching tools | 2.7 | 87°, 176° | **yes** | still | no |
| Putting out a fire (the kept version) | 2.5 | 70°, 130° | **yes** | still | **yes, the whole move** |
| Pulled by air | 2.5 | 55°, 56° | **yes**, the jerk at the start | 53 cm apart, no step | no |
| Holding an arm's stump | 2.3 to 2.6 | 75°, 165° | **yes** | left: 1 swap | **yes,** led by the game's code as well |
| Holding a leg's stump | 1.0 to 1.9 | 157°, 252° | **yes** | right: 1 swap | **yes,** led by the game's code as well |
| Choking | 1.0 | 87°, 108° | **yes**, the head | **6 swaps, 52 cm: it runs** | **yes,** neck and helmet |
| Hit in the belly | 1.0 | 90°, 149° | **yes**, the head | still | hands on the belly |
| Hit in a leg | 0.9 | 79°, 124° | **yes**, the head | left: 2 swaps | hand on the thigh |
| Pushing off | 1.0 | 89°, 63° | no | still | no, a wall |
| Rolling left, right | 1.2 | 43°, 79° | no | still | no |
| Thrust forward, left, up, down; bracing | 1.0 to 1.6 | 68°, 50° | no | still | no; bracing: a wall |
| Thrust back, right | 0.8 | 70°, 37° | no | still | no |
| Floating idle, tool held ready | 0.0 | 3°, 11° | no | still | no |

**Read it with care.** A hit comes from outside and may be sudden: there only what follows should be slow. The measure joins start, loop and end, so a small jump between two of them counts too. And one move, burning, sets the limit for all.

**With the stumps, one number changes in two places at once:** how far the palm lies from the wrist's joint. `stump.py` and the rig's code both say 3.6 cm, the glove measures 4.6, so a hand sinks 1 cm into the stump. Neither is changed alone.

**What stays in any case:** the clip format, `glb2clip.py`, `film.py`, the checks, the names and lengths that the code knows, and the list of fixed moments.

**Slower moves touch what the code counts on.** A fire in the game lasts 5 seconds. At half the speed that is enough for the flinch, the flung arms, the turn and the two arms that lash out; the curling up would have to go into the end clip. Putting out a fire closes the hand at fixed frames, and those would move too. Both need the owner's or the planning session's word before round 1.

**Videos take longer as well:** a 16-second move from two sides takes about 2 minutes instead of 1. Reckon with 6 hours on the PC rather than 5.

**Not tried yet, so a risk:** a loop with nothing below it. Physics blends at both ends, so three rounds are laid out and the middle one is kept. With priority frames in it, that is the first thing to try in round 1. It could add an hour.

## What it replaces

| Page | What becomes of it |
|---|---|
| `docs/design/animation.md` (ShipCoop) | Steps, `moves.py`, `solve.py`, `suitpose.weightless` and "posed as numbers" go. Style, the set of moves and the clip format stay |
| `posing-physics-and-export.md` (modpack) | Goes: the typed foot formulas as *the* way to pose, `exact_elbow`, "lock every driven handle". Stays: strides, waiting for the solver, export, overlays, the existing clips' numbers |
| `setup-and-rigging.md` | Corrected: which plan allows what, tracks, weights. The three profiles stay for the existing clips |
| `audits-and-failure-modes.md` | Stays. Added: "look at our own input first", and the wrist's twist on the forearm |
