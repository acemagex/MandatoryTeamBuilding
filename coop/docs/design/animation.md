# Animating the suit

> **Not how moves are made any more.** Since 2026-12-25 [the rule for animations](../animation-pipeline.md) holds: Cascadeur poses, no script does, and Blender only draws. So "Making a move" below, `moves.py`, `solve.py` and `suitpose.weightless` are history. The style, the set of moves, their lengths and what the code needs still hold, except where the rule says otherwise: moves in space are slow, and the legs do nothing by themselves.

How the first clips were made: posed as numbers, solved in Cascadeur, checked, and drawn for the owner. The reasons for this way, and what the clip format is, stand in [the player rig](player-rig.md).

> **State on 2026-12-24:** the whole way works, and the first four moves went through it. The owner has judged them: switching tools stays, the other three were made again as they picked, and the clips in `clips/` are that second round. It waits for the owner's word. [The whole set](#the-whole-set) is planned. All four rounds of it are made and wait for the owner too. Nothing here has played in the game yet: that needs the clip player (B4 in the [build order](../build-order.md)).

## The style

A trained worker in a heavy, pressurised suit.

1. **Nothing pushes, so nothing drifts.** Unless a thruster, a hand on a wall or a blow pushes, the centre of mass stays put and the body gains no spin. Arms and legs that move one way turn the hips the other way. `suitpose.weightless` works that turn out; don't pose it by hand.
2. **Weight shows in the start and the stop.** A limb gets going over 4 to 8 frames and settles over 8 to 20. A move ends a little later in the legs than in the hands.
3. **No swimming.** The idle's hands travel 5 cm from the chest, no more than that for any move without a purpose. No paddling, no kicking.
4. **No floppy limbs.** The suit holds its shape: hips and knees rest a little bent, elbows too, fingers half closed. Limbs trail, they don't dangle.
5. **Speed limits, checked by `balance.py`:** no joint turns more than 25° in a frame, or changes its speed by more than 14° a frame. At 30 frames a second anything faster looks like a glitch.
6. **Hands touch, they don't sink in.** A glove that lies on the suit presses 2 to 4 cm; `touch.py` measures it on the real skin.
7. **Leave room for the code.** Code later puts hands on the tool, turns the head to where the player looks and trails the legs. The head stays within about 30° of the chest (16° in the idle), so that a look fits on top, and no move but the pat-out needs a hand at an exact spot.

**What the owner picked** on 2026-12-23, from options, after seeing the first round. It holds for the moves still to make:

| Move | Picked | So |
|---|---|---|
| Floating idle | "Calmer pose" | At rest the body is almost upright, and the hands are well clear of the belly (12 to 16 cm) |
| Thrusting forward | "Heavier" | Whatever pushes the body: a start of about 1.2 s, and a stop that swings well past, back again, and settles over 2.7 s |
| Patting out a fire | "More panic" | In danger the moves are fast and hard, and head, chest and legs jerk along |
| Switching tools | "Keep" | Work with the hands is quick and tidy, and the eyes follow it. 1.5 s is right. **Since 29 December 2026 it takes 2.5 s:** the tool is there sooner, after 0.43 s, and the hand settles slowly |

## The files

In `prototypes/suit-moves/`. All of it is ours; the suit itself stays in `local/cascadeur/`, which git ignores.

| File | Does |
|---|---|
| `moves.py` | **The moves:** key poses in a worker's terms (centimetres from the shoulder, degrees of a knee). Also their clips and frames, the names of the videos, and the rounds |
| `suitpose.py` | Turns such a pose into the place and turn of the 51 bones the suit had until 2026-12-24; works out the weightless turn of the hips |
| `sketch.py`, `touch.py` | Quick pictures as capsules, and how deep the hands press. No Cascadeur, no renderer |
| `make.sh`, `casc.sh`, `pick.py` | The steps in Cascadeur, one word each, over the modpack's bridge; every answer is kept in `local/cascadeur/<step>.out` |
| `plan.py` | Tells the scripts what `moves.py` says, so that it stands there only once |
| `round.sh` | A whole round as one command, with the rules for sharing the PC built in |
| `rig.py`, `solve.py`, `probe_gravity.py`, `strip.py` | Run inside Cascadeur: build the rig, put the poses on it, switch gravity off, take the mesh out |
| `cut_glb.py`, `balance.py` | Cut one clip out of an export; check its physics, speed, loop seam and the meeting with the next clip |
| `stump.py` | Leads a hand to a stump, as the code will do it, for any cut; says how far it falls short and what goes through the suit |
| `film.py`, `stack.py` | The video and the sheets of key poses, in Blender |
| `stand_in.py` | Writes the file Cascadeur should give, without it. `rehearse` uses it ([how close it comes](#without-cascadeur)) |

`glb2clip.py` and `clip_check.py` are in `prototypes/player-rig/`.

`suit-rig.casc` is the rig without the suit's mesh, and `clips/` has the finished clips.

## Making a move

1. **Pose it** in `moves.py`, and look: `sketch.py`, `touch.py`, and `rehearse <moves>`, which makes and checks its clips without Cascadeur. This needs no program and settles most of the move. Its clips, its video's name and its round stand in `moves.py` too.
2. `source prototypes/suit-moves/make.sh`, and `place <time>` when the PC is yours only until then: no step starts later.
3. **The first time on a PC:** `deciding`. It opens Cascadeur, builds the rig (`suit.casc` and `rig-points.json`) and sends one tiny clip the whole way to a picture, in about 70 seconds. It stops when Cascadeur is open already, when the licence doesn't say `"export": true`, or at the first step that fails. Then `fresh`, `weightless`, `keep suit`, so that the rig has no gravity. Later times: only `open_suit`.
4. **Through Cascadeur:** `move <move> 1 plain`, or `3 plain` for a loop. It opens a clean rig, sets the keys, puts the poses on, turns the fingers, says how far each joint is off, saves and exports. Every answer is kept in `local/cascadeur/<step>.out`.
   **A whole round:** `START_BY=13:30 UNTIL=14:00 bash prototypes/suit-moves/round.sh 1`. It waits for 8 GB, runs the moves, closes Cascadeur, makes the videos, and stops by itself when memory gets short, the time is up or a game opens.
   `through <moves>` does its first half, from opening Cascadeur to closing it, and `show <moves>` makes the videos. Both say how much memory Cascadeur or Blender took at most (1.9 and 0.8 GB on 2026-12-24). `peek.ps1` takes frames out of a video without Blender, to look at it closely. Each move and each video is saved as it finishes: after a stop, the same line goes on where it was.
5. **Check:** `clips <move>` cuts, converts and checks balance and speed. `judge <clip>` runs `clip_check.py`. `touch.py` with the finished `.clip` looks at the hands: look at the frames *between* the keys, where a hand swings past the hip.
6. **Look:** `film` for a sheet or a video. Draw with 24 samples or more: with 6, noise in the shadows looks like cloth that pokes through.

**How long it takes:** 15 to 20 seconds in Cascadeur for a move with its clips, 45 more with physics, one to four minutes for its video, and under a minute for a changed pose from `moves.py` to a new sheet. Posing and looking is the work; Cascadeur isn't what one waits for.

A loop is laid out three times in a row and the middle one is cut out, so that nothing at the ends of the scene shows in the part we keep.

A weightless move with a loop inside, such as choking, names its parts: the hips turn freely into the loop, the loop ends exactly as it began, and the last part leads back to the idle.

Every clip that meets the idle begins or ends in its first pose, with the hips at zero. `balance.py x.clip --next y.clip` checks that two clips meet.

## What Cascadeur really does

Found by trying, with 2026.3. The report on the player rig couldn't know these.

- **It crashed four times in two days,** each time in its own `domain_scene.dll`. (Windows also lists two faults in `ntdll.dll`: those came after it had closed properly.) Moves that were saved stay, and `round.sh` now opens it again and goes on, as long as each opening makes a move more.
  - *December 23:* a tab was closed right after another had loaded. `fresh` now closes the old ones first and waits.
  - *December 24, three times:* the same place in the DLL each time, always while the second move after opening was being posed, 36 to 38 s after the start. The dumps show our own Python on the main thread, following a pointer to something that is gone.
  - *The likely cause:* `solve.py` left its handles to the scene behind in each step, since its functions and its names hold each other. Python clears such rings at some later moment, when that tab may be closed. It now lets go of them itself while the tab is open. The first run with that made eight moves in one opening without a crash. **That is no proof yet:** before it, three of six openings on December 24 got past the second move too.
- **The stock biped rig fits the suit** as it is. No warnings, 49 of 51 bones mapped; `rig_spine3` and `rig_neck2` follow, and two thumb joints are enough for the body. **Not for the fingers:** finger posing wants the thumb's root as well, so the suit has 53 bones since 2026-12-24 ([hands on the suit](hands-on-the-suit.md)). Every joint lands within 0.5 cm of the pose, most within 0.1. Thighs and shins end up turned by 5 to 16° about their own length, which doesn't show on the suit.
- **The hips, the chest and the head face three targets of their own,** `direction_controller_pelvis`, `_chest` and `_head`. They are in no list of the rig's points. Left alone they turned the hips by 34° and the head by 43° while every *place* was still right. So compare turns, not only places.
- **Fingers turn by their boxes,** `<bone>_Box`. `solve.py` turns them after the rest, knuckle by knuckle.
- **Gravity is a setting of the scene,** `Physics / Gravity`: 980 at first, and it can be 0. `probe_gravity.py` sets it, and it is saved in the `.casc`. Secondary motion doesn't fall and has no floor unless someone switches that on.
- **AutoPhysics runs with no gravity, but we leave it out.** It keeps the centre of mass still, and changed nothing in the idle, which was balanced already: a second opinion that `weightless` is right. In the pat-out it threw a wrist round by 150° in one frame at a slap, and in the tool switch it turned the legs by 18°, which that clip must not touch. Use it as a check on calm moves.
- **Without the mesh a rig can be posed but not exported:** the `.glb` then has no rest pose, and `glb2clip.py` needs one. `suit-rig.casc` is for looking and as a copy; `build_rig` makes a full one in 15 seconds. It was searched for left-over geometry, names and paths before it was committed.

## Known faults on the real suit

- **Holding the right leg's stump, the skin at that hip stretches by 99 mm,** more than the 80 that we look at. No fold shows in the pictures.

- **Behind the bent knee** the trouser leg shows in points over the edge of the boot, in the pat-out from about frame 50 to 90, and while thrust is held.
- **The straps under the seat** stand off the body when the thigh swings back, while thrusting.
- **The left glove brushes the bag on the hip** as it swings past, for three frames at the start and the stop of the thrust (up to 7% of the glove inside). The right glove lies against the harness while thrust is held (2 to 4%).
- **The skin stretches most** at the pack's shoulder in the pat-out (68 mm) and at the helmet's collar in the tool switch (62 mm). `clip_check.py` calls more than 80 a fault, and neither shows.

## The whole set

Planned on 2026-12-24 from what is decided: [the goals](../../../docs/goals.md), [the player rig](player-rig.md#the-games-clips-what-to-keep-what-to-make), [damage and death](damage-and-death.md#clips) and [sound and interface](sound-and-ui.md). 26 moves, 53 clips.

**Body** says which part a clip moves. *Whole*: everything. *Upper*: from the lowest spine bone up, over any other move. *Difference*: added on top of whatever plays, so that a hit shows in every pose.

### Moving and working

| Move | Clips | Plays when | Length | Body | Round |
|---|---|---|---|---|---|
| Floating idle | `drift` | nothing else does | loop, 10 s | whole | from Cascadeur, in |
| Thrusting forward | `thrust_start`, `_hold`, `_stop` | the forward jets fire | 1.4 s, loop 2 s, 3.3 s | whole | from Cascadeur, in |
| Switching tools | `switch_tool` | another tool is chosen; it changes at frame 13, at the hip, and the hand comes up from frame 24 on | 2.5 s | upper | from Cascadeur, in |
| Patting out a fire | `fire_pat_out` | burning ends. Follows the game's burning clip; hands land at frames 18, 28, 37, 55, 61, 67, 73, 79, 86 | 4.5 s | whole | done, waits for the owner |
| Thrusting back | `thrust_back_start`, `_hold`, `_stop` | those jets fire | as forward | whole | from Cascadeur, in |
| A tool held ready | `tool_ready` | a tool is in the hand. Begins and ends where `switch_tool` does | loop, 8 s | upper | from Cascadeur, in |
| Thrusting left, right | `thrust_left_…`, `thrust_right_…` | those jets fire | as forward | whole | from Cascadeur, in |
| Thrusting up, down | `thrust_up_…`, `thrust_down_…` | those jets fire | as forward | whole | from Cascadeur, in |
| Bracing on a wall | `brace_start`, `brace_hold` | a hand holds something that doesn't move | 3.8 s, loop 4 s | whole; code puts the hands on the spot | from Cascadeur, in |
| Pushing off | `push_off` | that hand lets go with a push. It begins as `brace_hold` does, and the hands leave at frame 20 | 4.9 s, back in the idle | whole; code keeps the hands on the wall until they leave | from Cascadeur, in |
| Rolling left, right | none | the roll jets fire | as long as the key is held, and 2 to 3 s | whole. [The code does it](player-body.md#a-roll), over whatever plays | in. The six clips `roll_…` that were made for it are gone |

**The three quiet moves, 29 December 2026:** `drift`, `tool_ready` and `switch_tool`, finished from the key poses that the owner has seen ("Yes, finish all three"). The idle hangs with the thighs further forward than before, by 36° and 27°, so there is more to fade between it and the other moves. `tool_ready` and `switch_tool` were made again the same evening: the thumb goes round the handle, and the hand is 3 cm further out and ahead, where no tool touches the trunk. The code holds a tool in the same place ([one place](player-body.md)). At the hip the fingers open by up to 31° in a frame.

**The new moves from Cascadeur, 28 December 2026:** all six thrusts, both moves for a fire, `burn` (A) and `burn_b` (B), `choke`, `air_pull`, and `brace` with `push_off` are in. **The owner hasn't seen `choke_stop` yet,** and judges it in the game. **Clipping that is known:** in `burn` the right upper arm goes into the helmet's lower edge at each pat on the shoulder, as deep as in the video that the owner saw. In `choke_stop` the helmet's rim goes about 5 cm into the chest plate during the long breath. What of these a body shows in the game says `Suffering.Acted`. Run 133 plays each of them once (`MOVES`).

### Hurt, and still alive

| Move | Clips | Plays when | Length | Body | Until then | Round |
|---|---|---|---|---|---|---|
| Choking: hands at the neck, legs kicking | `choke_start`, `_hold`, `_stop` | the air is gone ([D3](damage-and-death.md#d3-stinger-anywhere-else), [D8](damage-and-death.md#d8-out-of-air), [D9](damage-and-death.md#d9-broken-helmet-and-leaking-suit)). `_stop` when there is air again | 7.2 s, loop 12.5 s, 5.2 s | whole | the middle of the game's `death_asphyxiation` | from Cascadeur, seen by the owner on 28 December 2026 without its end, in |
| Beating out flames | `burn_start`, `_hold`, `_stop`, or the same three of `burn_b` | burning ([D4](damage-and-death.md#d4-fire)), 5 s and more. The files say when a hand lands. In the loop: frames 7, 39, 49, 63, 72, 85, 91, 98, 103 and 142, in `burn_b` 71 instead of 72 | 1.9 s, loop 5 s, 4.7 s | whole | the game's `fire`, then our `fire_pat_out` | from Cascadeur, seen by the owner on 28 December 2026, in |
| Pulled by air, arms out | `air_pull_start`, `_hold`, `_stop` | the air rushes out ([D12](damage-and-death.md#d12-decompression)). | 1.4 s, loop 3 s, 4.4 s | whole; code turns it along the pull | the thrust that fits | from Cascadeur, in |
| Hit in the belly, the whole move | `hit_stomach` | a hole in the front of the belly, on somebody who lives ([how](player-body.md#a-hole-in-the-front-of-the-belly)) | 4 s | trunk, head and arms. The legs go on as they play | the six poses | from Kimodo and Cascadeur, in |
| Hit in the belly | `hit_belly` | a hard knock, later ([D13](damage-and-death.md#d13-impact)). **Not played:** a hole there has the move above | 1.3 s | difference | nothing | 2: made, not needed |
| Hit in an arm or a leg | `hit_arm_left`, `_right`, `hit_leg_left`, `_right` | the same, there | 1.2 s each | difference | nothing | 3: made, not needed |
| Holding the stump of an arm | `stump_arm_right_start`, `_hold`, and left | from losing the arm to the patch kit ([D20](damage-and-death.md#d20-limb-off)) | 1 s, loop 3 s. No end: code fades | upper; **code leads the other hand to the stump** ([how](#a-hand-on-a-stump)) | `generic_react` once | 3: made. Plays only when [the code](player-body.md#a-stump-held-by-the-code-alone) can't |
| Holding the stump of a leg | `stump_leg_right_start`, `_hold`, and left | the same. Always the left hand, as the right one nearly always holds a tool | 0.8 s, loop 3 s | whole, without the right arm when it holds a tool; **code leads the left hand** | `generic_react` once | 4: made. Plays only when the code can't |

Holding a stump goes before choking, and choking before burning, when several are true at once. That order is ours, to be tried.

### A hand on a stump

A limb can come off at any place, from 8 cm below the shoulder joint (10 cm below the hip) to the wrist and the ankle ([how it is cut](damage-and-death.md#d20-limb-off)). **No clip can know that place, and a second clip wouldn't help. So code leads the hand, over the clip.** What the clip does is to bring the hurt limb to where the other hand gets at every cut.

- **The arm** is held up across the front. Held low, as one would first think, the other arm had to go through the chest plate.
- **The leg** is drawn up and the shin turned to the left hand: the right one across the lap, the left one out to the side. Else the end of the shin is under the seat, 10 to 39 cm out of reach. The thigh turns about its own length for that, so a stump above the knee stays where it is.

**What the code does,** once per frame, after the clip and before the grips. It is worked out in `led()` in `stump.py`, about ten lines, and then a `Grip` for that hand, as for a held part:

1. The end of the stump is what `Wound.Stump` of rig-code gives, from the bone, `normal` and `away` in the message about the limb. Don't go `away` along the bone: there it is measured along `normal`, so a slanted cut lies further out. (In `led()` it is along the bone, as its cuts go straight across.)
2. The palm goes flat on it, facing back along the bone. The fingers point away from the elbow's spot (below). The wrist is then 8.5 cm back from the end, and 3.6 cm off it.
3. **The elbow needs its own direction, unlike for other grips:** towards a spot in front of the chest, `ELBOW` for an arm and `ELBOW_LEG` for a leg. With the elbow down, the forearm goes through the belly.
4. The hand goes there over the first 0.7 s, while the clip brings the limb: `much` in `led()`. The 0.25 s of other grips would throw it there.
5. It ends with the patch, or when that hand has something else to do.

**Tried for eight cuts along each limb** (`stump.py suit.glb stumpar left:right_shoulder`, with `--sheet` for pictures), on the real suit with the limb taken off:

| | Reached | Goes through the suit |
|---|---|---|
| Either arm | every cut | Forearm of the hand that presses: nearly free for cuts below the middle of the upper arm. Nearer to the shoulder, a third to 70% of it is in the chest plate's edge and the collar; it looks tucked in under the helmet |
| Right leg | all but the lowest 10 cm of the shin: 1 to 6 cm short, which the code's leaning should cover (not tried) | Only for a cut close to the hip: half of the forearm in the belly |
| Left leg | every cut | Close to the hip, half of the hand is in the crotch |

The cut was straight across, as `led()` doesn't know the slant (up to 45°) yet: the palm should then face back along `normal`. The videos show the hand led in the same way, with two or three cuts one after another.

### What needs no clip

| What | Who does it |
|---|---|
| **Braking** | Code plays the thrust that points against the movement: braking *is* that push. The rig's report still lists it as a move; this replaces it |
| Two directions at once | Code blends two of the six holds |
| Looking around, turning | Code: the hips stay behind the view, the legs trail ([B2](player-rig.md#how-it-moves)) |
| Aiming, carrying, grabbing, a hand on a door | Code puts the hands there (IK), over `tool_ready` or the idle |
| Buttons, kiosk, patch kit, canister | The same: reach and let go |
| **How a living player reacts to a hole** | In the front of the belly a whole move, `hit_stomach`. Anywhere else code: bend, legs, hands and fingers, with the acting of six approved poses ([how](player-body.md#a-hole-alive)) |
| **Holding the stump of an arm or a leg** | Code, in the same way ([how](player-body.md#a-stump-held-by-the-code-alone)) |
| Pulled by a grapple, thrown | Code: the limbs trail. Nobody asked for more |
| Shock, cold, cough, a blast, thumbs-up | The game's own `electrical`, `cryo`, `generic_react`, `thumbsup` |
| Dying by fire, current or without air | The game's `fire_death`, `electrical_death`, `death_asphyxiation` for 2.5 to 4 s, then limp |
| All other deaths: limp, stiff, cut, torn, flat, stretched out by air, shut down | Physics, [section 5 there](damage-and-death.md#5-what-can-happen-to-a-body) |
| Working on without a limb | Every clip, with the bones of that limb left out |

**Not decided, so not planned:** struggling while somebody holds you with a grapple, a kick of the tool when it fires, a cough of our own.

### What can be made from one pose set

| Set | Moves | What it takes |
|---|---|---|
| **Pushed** | back, left, right, up, down, later the pull of air and rolling | One held pose for each. The way there and back is worked out: every part follows like a weight on a spring, the chest first, the legs last. "Heavier" is a few numbers at the top of `pushed`, for all of them at once. Forward was posed by hand, before that existed |
| **Tool** | held ready, switching | One pose, `READY` |
| **Fire** | patting out, beating out flames | The slaps are there already |
| **Two sides** | hits, stumps, rolling | One side, and mirrored. The bag on the left hip needs a look each time |
| **Wall** | bracing, pushing off | One pose, two ways out of it |
| **Neck** | choking | Its own. Both hands touch the helmet's collar, so it takes the most looking |

Posing and rehearsing can go on side by side, as they need no program. Cascadeur and Blender take one move after another, and never run together.

### The rounds

Most worth first: what everybody sees all the time, then the signs that somebody needs help, then what is seldom.

| Round | Moves, in this order | Clips | On the PC | By |
|---|---|---|---|---|
| 1 | back, tool held ready, left, right, up, down | 16 | made on December 24 in 5 minutes, and 2 more for a crash | done |
| 2 | choking, bracing, pushing off, beating out flames, pulled by air, hit in the belly | 13 | made on December 24 in 5 minutes; 3 of the 6 videos are still to be drawn | done |
| 3 | stump of the right arm, of the left, hit in the right arm, the left, the right leg, the left | 8 | made on December 24, all 8 new moves of rounds 3 and 4 in 3 minutes; 5 of the 6 videos are still to be drawn | done |
| 4 | stump of the right leg, of the left, rolling left, right | 10 | made on December 24; the 4 videos are still to be drawn | done |
| Changes | what the owner wants different | | 20 min | December 29, with the 30th to spare |

- **On the PC** is reckoned from the two runs of December 24: 17 s for a move in Cascadeur, 20 s to open and close it, and 40 to 45 s for a video. In the first run some videos took three times as long; why isn't known. Videos can also follow later.
- **The idle and the pat-out went through again with round two,** 3.5 cm from where they were, so that they meet the thrusts. Nothing else about them changed.
- **Before each round** come its poses, without the PC. Round one took a session about five minutes, as five of its moves share one way. Round two took about as long. Rounds three and four took half an hour, nearly all of it for the stumps.
- **The owner looks after every round.** What is changed in the idle or the thrust changes the others with it, as they are worked out from the same poses: a `round.sh` again, and nothing by hand.

### Without Cascadeur


**`rehearse` makes the same clips without Cascadeur,** from our own poses and scripts. The six finished clips were made both ways and compared, all 51 bones in every frame:

| Clip | Places apart, on average | At most | Turns apart, on average |
|---|---|---|---|
| `drift` | 0.06 cm | 0.2 cm | 0.7° |
| `thrust_start`, `_hold`, `_stop` | 0.1 to 0.4 cm | 2.0 cm | 0.5 to 1.1° |
| `fire_pat_out` | 0.4 cm | 4.1 cm, an elbow between two keys | 1.6° |
| `switch_tool` | 0.25 cm | 2.9 cm | 1.1° |

The largest turns apart, 7 to 16°, are a thigh about its own length, which doesn't show. So small changes and late moves can still be made. But don't mix the two where clips meet: that thigh would turn by 10° at once. A short fade hides it. Whether that is good enough is for the owner to say, who asked for a set made in Cascadeur.

### What the clip player has to do (B4)

- **Take a list of bones for each clip:** whole, upper, upper without one arm, whole without the tool arm.
- **Add a difference** on top of another clip, for the hits. `ClipLayer` in rig-code's `player-body` can't do that yet.
- **Play the three parts of any move,** `_start`, `_hold`, `_stop`, also of one that isn't a thrust: choking, burning, bracing, a stump. `Act` there plays one clip.
- **Brake with the thrust against the movement.** There the push `Brake` asks for a clip `brake`, which won't exist.
- **Take the frames of the slaps from here:** `fire_pat_out` has others since its second round than the ones in `BodyClips.Known`.
- **Lead a hand to a stump,** with an elbow direction of its own ([how](#a-hand-on-a-stump)).
- **Blend by weight** between the six thrusts, and fade when a push ends early.
- **Leave the legs alone while a thrust clip plays.** Code that lets them trail would trail them twice.
- **Leave out the bones of a lost limb.**
