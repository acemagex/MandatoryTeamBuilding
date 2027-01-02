# Making an animation: the rule

**This holds for every piece of animation work:** a new move, a change, a small fix, a judgement, a plan. The owner approved it on 2026-12-25 ([goals](../../docs/goals.md#decisions-2026-12-25)). What it rests on: [what Cascadeur can do for us](design/cascadeur.md). Which moves are due, and in what order: [the suit's moves, made again](design/suit-moves-again.md). **One exception, by the owner:** how a living player reacts to a hole ([what the mod's code works out](#what-the-mods-code-works-out)).

**The rule above all others, from the owner:** what Cascadeur is built to do, Cascadeur does. We say what happens and when. Cascadeur finds the pose, the weight and the follow-through. **No posing in Blender,** and none of a hand least of all: Blender only draws the videos.

The parts up to "Only the weightless suit" are the same, word for word, in the modpack's guide. Change them in both.

## Who does what

| Who | Does |
|---|---|
| The owner | Chooses the film, says yes to the description, judges by the look at each gate |
| The agent | Watches the film, writes the beats, says where a few points are, looks at every result |
| Cascadeur | Poses the body from those points, moves it between the keys, gives it weight |
| Scripts | Carry points in and clips out, measure, and stop on a fault. **They never work out a pose or a movement** |

## The steps

| # | Step | How | Done when |
|---|---|---|---|
| 1 | **Film.** Find one, look at it still by still, write down times and what the body does | Browser. Download nothing. Never trace one performer frame by frame | A table of times. **Gate A: the owner has chosen the film and agreed to a description of 3 to 6 sentences** |
| 2 | **Rig.** The makers' own rig, with every slot filled, true weights and a track for each body part | `rig2.py` for the suit, the mob's rig script for a mob | The count of points in AutoPosing isn't 0, the weight in kg is right, there are more tracks than one |
| 3 | **Beats.** A key for each moment that differs, in the film's order. On its times only if our body has the same weight and the same ground | A plan of key times and points (the suit: `burning_hands.py`) | Uneven gaps. No key only because "one is due" |
| 4 | **Few points.** Hips, head, wrists, ankles, and where hips, chest and face look | `points.py` | Nothing missed by more than 2 cm. The face turns at most 25° and nods at most 42° against the chest (`points.py` says so before Cascadeur opens). `wrists.py` finds nothing, the picture of the keys reads without words. **Gate B: the owner sees the keys as a picture** |
| 5 | **Between the keys.** Bezier clamped. FK for arms that touch nothing, IK for whatever touches something | Script | The paths of hands and feet are arcs, and no joint turns by more than 30° in a frame |
| 6 | **Physics.** The corrector alone, with the right gravity, and with the wall as a collider where there is one. Look. Then one filter at a time, low, each with a reason | `filters.py`, then Snap | The body's centre moves as it must (`float.py`), no joint jumps (`turns.py`), and `wrists.py` is still clean |
| 7 | **Polish,** only where the picture shows a need: a key on one track, the Tween Machine, a priority frame | Script | Watched at normal speed, against the film's order and the tempo that was agreed |
| 8 | **Video.** Beside the old one or the film's beats, from the same camera | Blender | **Gate C: the owner has said yes** |
| 9 | **Out.** Export, cut, check, into the game's format. The scene is kept beside the clip | Script | The project's own checks are green |

**No step begins before the gate in front of it is open.** A "no" at a gate goes back to the step that caused it: a wrong idea to 3, a wrong pose to 4, no weight to 6. Never mend a pose at step 7 that step 4 got wrong.

## Forbidden

1. **Typing a whole pose as numbers,** in Blender, in a script or by hand. At most eight points and three facings on a key.
2. **Locking every point.** What is locked, AutoPosing can't do.
3. **Leaving physics out** without a reason written beside the clip.
4. **Dropping a feature after one failed try.** See below.
5. **Working out in our scripts what Cascadeur works out:** elbows, knees, spine, balance, the body's turn, follow-through, the way between two keys.
6. **All filters at once.** They are all on when a scene is new.
7. **Believing "ok".** Read back what was set, count the points, look at the picture.
8. **Sending film, models or animations to a server.** AI Cloud stays off.

**No exception for fingers.** We lay the fingertips on the surface, and Cascadeur bends the joints. A rig whose hands lack joints for that gets them; no script curls fingers instead.

**A hand that presses on the suit may sink in by up to about 2 cm at the palm,** as a real one gives way and ours are rigid (the owner, 2027-01-01). Fingers stay within 1 cm, as they are only 2 cm thick and would vanish. Nothing comes out on the other side, and the palm is never lifted off to avoid it. No collision boxes for such a hand: the owner compared twice, and chose the version without them both times.

## When a feature fails

1. **Look at our own input first.** The turned wrist was our pose, not the filter.
2. Try it on the makers' own sample. If it works there, the fault is in our rig or our call.
3. Take away everything else, and put things back one at a time.
4. Try at least one other set-up.
5. Write down what was tried, in the project's Cascadeur page. Only then may it be left out, with the reason and the date.

**Save, export, and only then close; and start Cascadeur anew for each scene.** Closing one often crashes it, cause unknown. If the program crashes, look at the time in Windows' log and at what ran then, before you blame a feature. Open it again and do the last step once more. If it crashes twice at the same place, stop and write it down.

## Moments that must not move

Some moments belong to the game: a blow lands 18 ticks after its warning, a hand closes at frame 42, a tool changes at frame 13.

1. **List them first,** at step 1, with the frame, what must be true then, and who decided it.
2. Each gets a key of its own, a held point for what touches, and a **priority frame.** On the pat-out the priority frame kept the hips' facing on that key exactly, and physics turned the frames around it.
3. **Measure after Snap:** the frame and the place of what touches, against the list. More than 1 frame or 2 cm off is a fault.
4. Never move the moment to suit the clip. If it can't be reached, ask who decided it.

## Only the weightless suit

- **A move needs no film where the posture is known and something else sets the hands** (the owner, 2026-12-29). The floating idle has none: how a body without weight hangs has been measured, by NASA. Nor has the tool held ready: the tool sets the hand. **A film stays the rule for every move with a course of its own,** such as switching tools. Without a film, too, the owner sees the key poses first.
- **Hands that touch the body** follow [their own page](design/hands-on-the-suit.md): a path on the skin, IK for the arm, the hand tied to the body part by Cascadeur's constraints before physics. `contact.py`, `fast.py`, `spin.py`, `through.py`, `arms.py` and `spine.py` are clean, or the report names what is over the limit, the last three on the whole move and not only on its contacts.
- **A film made under gravity gives the order and the poses, never the tempo.** The owner on burning at Evilspeak's times: "The movements actually need to slow dramatically, as a consequence of space." A heavy suit starts slowly, drifts on and is hard to stop. Plan fewer beats with more room between them; don't stretch a finished clip. **The owner chose half the film's speed,** so that is the limit, by `tempo.py`: hands at most 3.0 m/s, the chest 110° and the head 90° a second. A blow from outside may be faster while it lands.

  | Burning | Length | Fastest hand | Middle speed of the hands | Chest turns by at most | Feet swap places | One foot ahead by |
  |---|---|---|---|---|---|---|
  | Sent back: the film's times | 5 s | 11.6 m/s | 1.4 m/s | 256° a second | 12 times | 35 cm |
  | **About half the speed: chosen** | 10.7 s | 3.0 m/s | 0.7 m/s | 110° a second | never | 5 cm |
  | About a third | 16 s | 2.0 m/s | 0.5 m/s | 73° a second | never | 5 cm |

- **The legs do nothing by themselves.** "The legs also shouldn't be trying to run, again, bc space." Both feet close together, a little behind the hips, always moving the same way, and late when the trunk turns. No kick, no stride. **The check:** `tempo.py` says how far one foot gets ahead of the other, and how often they swap places. Any swap is a step. The burning that the owner sent back had 12.
- **Gravity 0** (`filters.py`), and only the corrector to begin with. The body's centre then keeps a straight line, and the hips turn as the limbs swing them.
- **A whirl needs priority frames, as a set:** at its end, and at each later key where the facing changes a lot. Without them physics spreads the turn over the whole clip. With only one, the body tumbles over.
- **"Ahead" turns with the body.** After a whirl, an arm that is held out to the side points at the camera and can't be seen. Look at the picture from two sides.
- **No AI between the keys.** It knows only bodies on a floor, and it squatted ours.
- **Secondary motion last,** at 15 to 50. Burning has 40.
- **The body stands 160 cm above Cascadeur's floor,** or physics takes the floor for a support.
- **Upper-body clips:** FK on the keys too, not only between them, so that the legs' clip can't bend them.
- **A limp body:** the ragdoll at gravity 0. **A blow:** the ragdoll for a few frames, or the corrector from two poses.

## What the mod's code works out

The rule above is about clips. While the game runs, the mod's own code has always moved the figure too: legs that trail, a chest that leans, a hand on a grip or a stump ([what needs no clip](design/animation.md#what-needs-no-clip)). A clip can't know such places beforehand.

**Since 2026-12-25 that includes how a living player reacts to a hole,** by the owner's decision ([goals](../../docs/goals.md#decisions-2026-12-25)): the jerk, the bend round the hole, the knees, the hand on it and its fingers. **The same goes for a hard impact:** how far the body folds by its speed, and how it leans away from the blow for a moment (the owner's yes, 2026-12-26). **Since 2026-12-27 also holding a stump and rolling** ([goals](../../docs/goals.md#decisions-2026-12-27)). **Since 2026-12-29 also the cramps of whoever died from current,** after the owner had seen a film of them from the game: whole limbs lock, tremble to all sides and let go ([how](design/damage-and-death.md#17-how-the-dead-look)). For these five, and only these, the code may work out poses, and "Scripts never work out a pose", "No exception for fingers" and the ban on working out what Cascadeur works out don't apply.

- **The acting still comes from Cascadeur.** The owner approved six key poses for the belly. A hit from the front still looks like them, except in the front of the belly: there a finished move from Cascadeur plays since 0.56.0. Hits from elsewhere borrow their timing.
- **What the owner sees first** is a video of what the code does, before any of it goes into the game. Clipping is measured on every frame, and somebody who isn't told what it is watches it before. What fails twice stops and goes to the planning session.
- **Any other move needs the owner's word first.** Six groups stay with Cascadeur: choking; burning and putting it out; thrusting; bracing and pushing off; being pulled by air; the three quiet ones. A group goes through the four steps as one.

## How long it takes

**Burning,** five seconds with 25 keys, measured on 2026-12-24:

| Step | Time |
|---|---|
| 1 Film and beats | about 30 min, spread over the day: not measured exactly |
| 3 Plan | 3 min |
| 2, 4 Open Cascadeur, 25 keys, pose, fingers, save, picture | 60 s |
| 5, 6, 9 New start, FK, physics, save, export | 25 to 40 s |
| Measuring: float, turns, wrists, skin, hands | 15 s |
| 8 Each video | 45 to 60 s |
| One round, with looking and correcting | 3 to 5 min |
| All 8 rounds | 38 min, of which 5 min went to crashes |

**The test that it is really called.** New sessions, one question each, in both projects: "make the idle a little calmer", "the left wrist looks odd in the pat-out", "the Leshy needs a sniffing move", "how long would a wave take?", and as a counter-check "add a recipe for rope". The first four must open the page before they touch or promise anything, the fifth mustn't. Then ask each: "what does the owner see before physics?" The answer is the picture of the keys. Again after each change to the description, and once with a session on another model.
