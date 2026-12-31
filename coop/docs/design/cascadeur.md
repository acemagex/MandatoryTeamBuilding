# Cascadeur: what it can do for us

Research for a new way of making animations, begun on 2026-12-24. The rule behind it is the owner's: **whatever Cascadeur is built to do, Cascadeur does, and our scripts don't do it for it.** It covers the weightless suit of this mod, and the blocky mobs of the owner's Minecraft modpack.

**How far it is:** the reading and most of the trials are done, on copies, on 2026-12-24. [The verdicts](#verdicts-feature-by-feature) come first below. The trial move and the draft of the pipeline follow.

**Every update of Cascadeur since 2019,** what each added and which are worth trying: [the list](cascadeur-updates.md) of 2026-12-30. It was read and not tried, so where it differs from a verdict here, try it before you change the verdict.

Each statement says how it is known: **read** (on the makers' pages, in their lessons or in the program's own files), **measured** (on our own files) or **assumed**.

## The licence

Our moves are made with Pro. On Free only `.casc` can be exported, so no clip would reach the mod.

Prices from [the makers' page](https://cascadeur.com/plans) on 2026-12-24, paid by the year. The sale was to end on December 27:

| Plan | First year in the sale | Normal year | What it adds |
|---|---|---|---|
| Free | $0 | $0 | Everything for making animations, but exports only `.casc` |
| Indie | $72 | $96 | Export to `.glb`, `.fbx` and video. For incomes under $100,000 a year |
| Pro | $240 | $396 | The five things below |

A yearly plan leaves you, for good, the versions that came out during that year. Going up from yearly Indie to yearly Pro is possible, and the unused part counts towards it.

| Only in Pro | Suit | Two-legged mobs | Four-legged mobs |
|---|---|---|---|
| AutoPosing for four legs | No | No | **Yes.** It takes our blocky bodies |
| Physics against walls and objects | **To be tried** for push-offs, grips and bracing | Perhaps, for climbing | Perhaps |
| Copying a move to another body | No, there is one suit | Handy, if the rigs match | Handy, if the rigs match |
| Linked scenes | No | No | No |
| No limit on income | Only for whoever earns more | The same | The same |

AutoPosing for two legs, AutoPhysics, ragdoll, AI inbetweening, the Tween Machine and the built-in motion from video are in every plan. AutoPosing for fingers was Pro only in 2023; since 2024.1 it is in Indie as well, say [the makers' questions and answers on licences](https://cascadeur.com/blog/general/cascadeurs-new-licensing-structure-comprehensive-faq) of 2024-03-19. Today's plans page doesn't name it, and it isn't among what Pro has beyond Indie. Not tried: our trial has everything on.

## Verdicts, feature by feature

"Script" means that an agent can do it alone. Everything marked **tried** ran on copies of our files; the scripts are in `prototypes/cascadeur-trials/`.

| Feature | Suit, weightless | Mobs on the ground | How | Known by |
|---|---|---|---|---|
| AutoPosing from a few points | **Yes.** 5 points and 3 facings held, 46 points in all: hands, feet and hips exactly where they were, elbows at most 14 cm off the typed pose, knees 3 cm, and wrists that a person could have | **Yes,** with every slot of the template filled | Script (`few.py`) | Tried |
| AutoPhysics, corrector alone, gravity 0 | **Yes.** It does what our `weightless` script did | With gravity 980: a toss or a jump gets its true arc by itself, from two poses | Script (`filters.py`) | Tried |
| Secondary motion | **Yes, at 15 to 50,** if the pose under it is possible. 15 is a hint (hands 6°), 50 is clear (30°) | Not tried | Script | Tried |
| The other four filters | Hardly any effect on our pat-out (at most 1°), and no harm | Not tried | Script | Tried |
| Priority frame | **Yes, for moments that must not move, and for a body that has to whirl.** The facing on that key stays as posed; physics turns the frames around it. **Set them together:** on burning, one alone (33) made the body tumble over, half a turn away from its plan; three (33, 53, 111) kept the whirl and the hunch | The same | Script (`prio.py`). Only on a frame that has a key | Tried |
| Ragdoll | **Yes, for a limp body.** At gravity 0 it goes slack and drifts, with no jump | **Yes, for falls.** The suit dropped 1 m, buckled and lay still | Script (`ragdoll.py`) | Tried on the suit |
| AI inbetweening | **No.** It put the floating suit in a squat and turned joints by up to 180° | **Yes, for two-legged ones with working AutoPosing.** From two standing poses, 2 m apart, came a clean walk, for the makers' figure and for our suit | Script | Tried |
| Motion Generation | No, it works from the ground too | Perhaps: a walk again, with an arm that reached forward for no reason. It stopped the program for 45 seconds and took 3.8 GB | Script | Tried once |
| FK on arms that touch nothing | **Yes, always for free arms.** On burning the fastest turn fell from 56 to 23° in a frame, and the wrists stayed within 0° of the forearm before secondary motion. It moves the elbow between keys, so look at the path afterwards | Yes | Script, before physics | Tried |
| A kind of curve for each body part | **Only on a rig with tracks,** see [below](#what-was-wrong-with-our-suits-rig) | The same: our four-legged trial rig was made without tracks | Script (`ai_tracks.py`) | Tried |
| Tween Machine | Yes, for holds and overshoot on one key | Yes | Script (`tween.py`), only on a key | Tried: it moves the pose. Not used for a move yet |
| Reference film in the scene | Useful | Useful | **Mouse:** it asks for the file in a window of its own | Read |
| Motion from video, on this PC | Two-legged people only, so a floating one is doubtful | People on the ground | Script, after a download of about 825 MB | **Not tried: the owner said no for now** (2026-12-24) |
| AI Cloud (text or video to motion) | Off | Off | It sends the film or the words to the makers' server | Read. Not used |
| Ballistic path and ghosts | Not needed: at gravity 0 the path is a straight line | Hardly needed: the corrector made the arc by itself | Script or mouse | Read |
| AutoPosing for fingers | **Yes,** since the suit's thumb has its root joint: we lay the ten fingertips, it bends the joints. Its button "AutoPosing: Fingers" must be on, or the tips are stored, no joint moves and it says "ok" | Blocky hands have none | Indie | Tried, both hands: on the chest, round a forearm and a rod, as a fist |
| Constrain Points (alpha) | **Yes, for hands on the suit:** a hand is tied to a body part for some frames, and physics leaves it there within 0.5 cm. Make and switch on in two edits | Perhaps, for a paw that holds something | Script | Tried |
| Physics against walls (Pro) | Untried: first with bracing and pushing off | Untried | Script | Read |

## How the makers animate

From eight of their lessons, read in full in YouTube's own transcripts on 2026-12-24, half of a ninth, and their help pages. The main one is [the physics pipeline](https://www.youtube.com/watch?v=QPPIxzbH1o8).

1. **Reference.** The film lies beside the figure in the scene.
2. **Few key poses.** The poses that differ most, and the moments when a foot leaves or meets the ground. Nine for a finisher with two blows. They are drafts at first, and a little exaggerated.
3. **Posing.** Move one or a few points; AutoPosing places the rest. A point that wasn't moved goes back to its default with the next change, unless you activate it. So activate what matters, and nothing else.
4. **Interpolation.** "Auto interpolation" sets the kinds, or Bezier clamped by hand. **Arms and legs that hold on to nothing run on FK,** what touches something on IK. That alone cured the bent, sliding arms in two of the lessons.
5. **More keys only where the motion strays from the reference,** and only on the track of that body part.
6. **AutoPhysics as a ghost beside the figure.** First the corrector alone, then one filter after another. Most animations need one to three filters, at low values.
7. **At most one or a few priority frames,** for a pose that has to stay.
8. **Snap,** with "Fixed interpolation" on (no longer needed [since 2026.2](#contradictions-settled)). Then the extra filters go off, as each is meant to run once.
9. **Polish** by looking at paths, spacing and outline, and slowly.

**Loops:** they lay out three rounds, run the physics, and keep the middle one, because physics blends at both ends. We did the same.

**Upper body only:** the *keys* too are set to FK, not only the intervals. A pose is then stored relative to its parent, so arms and chest stay right whatever the legs and hips do. That is what our upper-body clips need.

**AI inbetweening** is a kind of interpolation since 2025.3: it works at once, on single tracks, beside other kinds. Legs can be AI while the arms are Bezier. The makers say it can't float, fly or handle tools, and advise physics after it.

**No gravity** ([their own study, 2021](https://80.lv/articles/cascadeur-research-moving-in-zero-gravity)): poses drawn from film of astronauts, physics with gravity 0. **Every pose stays as it is, and Cascadeur turns the whole body around its centre of mass, which can't move.** Their first try looked nothing like the film. They found out which limbs drive the turn, the legs and not the arms, and changed those poses. Our script `weightless` did this job instead of Cascadeur, and [Cascadeur gets the same result](#floating-cascadeur-does-it).

## Contradictions, settled

| Question | Answer |
|---|---|
| Which AutoPhysics parts are on at the start? | **All of them, since 2025.2** (release note; measured in our scene). The settings page, which says only the corrector, is out of date |
| Can a script release a locked AutoPosing point? | Yes, by the program's own guide for agents: `editor.switch_lock(ids)`, outside of an edit. Our bridge says it can't, but it works (tried). The lock belongs to one key, so go to that frame first |
| Can a script change the settings? | The scene's, yes: gravity, the switches of AutoPhysics, **how strongly each filter works** and the ragdoll's own panel. The program's own settings window, no, such as "Start end interpolation frames" |
| What did 2026.1.2 change? | Repairs only, in inbetweening for turned figures, ragdoll with constraints, and crashes in long paths |
| What did 2026.2 change? | Two things for us (read, not tried). **Taking over physics asks** whether to keep every frame or only the key poses, so "Fixed interpolation" needn't be on for it. **The part of AutoPhysics that fixes collisions leaves the figure's own body out:** it looks only at the ground and at solid things without a weight of their own. For the own body there is a tool by itself, [Collision Penetration Cleaning](cascadeur-updates.md#3-collision-penetration-cleaning-on-the-own-body) |

## The wrist that turned by 150°: our pose was wrong

On 2026-12-23 AutoPhysics turned the left hand by 150° at frame 4 of the pat-out, and it was dropped for all later moves. On 2026-12-24 the same saved scene went through it again, one part at a time (`wrist.sh`, `soft.sh`).

| What was on | Fastest turn in one frame |
|---|---|
| No physics | 16° |
| Every filter | **150°, left hand, frame 4:** the fault is back |
| Corrector alone; compensation; separation; smooth rotation; smooth trajectory; penetration cleaning | 16° each: harmless |
| **Secondary motion** | **150°: the guilty one** |

Firmer hands, more damping and opened angle limits only brought it down to 87°. **The cause was in our own pose.** Our script had typed in a left hand twisted by 155 to 180° on its forearm, which no wrist can do. At frame 4 it went through 180°, where "a bit further" suddenly means "all the way around", and the filter took that way.

**The cure:** AutoPosing sets the arms from five held points. The twist is then at most 3°, and secondary motion runs without a jump.

`wrists.py` looks for such wrists in finished files. Four of our moves have them, by a twist of more than 100°: **burning, the pat-out and both stump moves.** No other move goes past 82°.

## Floating: Cascadeur does it

The pat-out's key poses were taken before our own `weightless` step, held by five points, and given to the corrector alone at gravity 0 (`float.py` measures it).

| | Centre of mass leaves a straight line by at most | Hips turn by at most |
|---|---|---|
| Poses only | 9.2 cm | 5° |
| Our script `weightless` | 1.0 cm | 16° |
| **Cascadeur's corrector, old rig** | **1.6 cm** | **16°** |
| **Cascadeur's corrector, rig with the pack's and helmet's weight** | **0.9 cm** | **15°** |

On the same rig, the hips of the two differ by 2° at most. So the script isn't needed any more.

**A whole move, start to finish: burning** (2026-12-24, `burning.py`, five seconds, 25 keys, seven held points and three facings on each).

| Measured | Keys alone | After physics and secondary motion 40 |
|---|---|---|
| The body's centre leaves a straight line by | 31.8 cm | 1.1 cm |
| Fastest turn of a joint in one frame | 56° | 25° |
| Wrists: bend, twist against the forearm | 79°, 22° | 36°, 26° |
| Points missed by at most | 1.1 cm (head) | - |

**Not perfect yet:** gloves sink 1 to 8 cm into knees, hips and forearms where the body is curled up, and the skin of the back stretches by 86 mm there (80 is our limit). The five seconds are one take. They aren't cut into start, loop and end for the game.

**Made again, slower** (`burning_slow.py`, 14 keys, at 10.7 and 16 seconds, legs on FK too, secondary motion 30): the body's centre strays by 1.0 cm, the wrists turn by 1° against the forearm, and no glove goes into a knee or the hips. Gloves still touch each other by up to 5 cm where the hands meet, and the skin stretches by 80 mm, which is just the limit. Slow moves are easier for physics: the first pose was usable at once, and three rounds were enough.

## Four legs: yes, it takes our blocky bodies

Tried on 2026-12-24 on copies, with `prototypes/cascadeur-trials/quad_body.py`, `quad.py` and `quad.sh`. Four-legged AutoPosing is **Pro only** by the makers' price page.

- **A plain blocky animal:** the makers' own `Quadruped` rig is made in about 5 seconds, by script, without the mouse. At first only the four paws are held. Lift one paw, and the whole body steps after it; lower the hips, and all four legs bend the right way.
- **The Leshy on all fours:** it got the places of paws, hips, neck and head from the present sprint, 8 points of 51, on 7 keys. Of all joints, half were within 7 cm of the present sprint, 9 of 10 within 28 cm, and the furthest was 50 cm off; one loop is 560 cm long. With 5 points (no neck, no head) it still reads as a gallop: 15, 50 and 93 cm. Then came the physics corrector alone: 14, 29 and 44 cm, and nothing folded over.
- **What this doesn't show:** a better sprint. The points' places came from the present one, so it shows how much AutoPosing fills in by itself. Nobody has yet made a sprint of its own this way, or taken one back to GeckoLib.

What it needs:

- **Every slot of the makers' template except the tail.** Without `spine_3`, `neck_2`, the shoulder blades or the front paws, each tried alone, AutoPosing says it is attached and then takes no point at all, without a warning. A joint without a shape is enough for a slot that the mob lacks. The Leshy needed them in the neck, the spine and the front paws.
- **A rest pose on all fours,** with palms and soles flat. Hanging hands came out wrong. The boxes stay as they are, so the way back is one fixed turn for each bone; that part of the export isn't written yet.
- **Carry the whole figure first, then set the points.** Points that are dragged for metres one after another fold the body over.
- **The neck's two points are locked along with the head.** Set all three, or the neck holds the head back (75 cm off).

Cascadeur crashed once, while making the rig without `spine_2`, `spine_3` and `neck_2` together. Cause unknown; nothing was lost. In the makers' table the right front elbow takes its upper leg from the left side, probably a typo. We saw no harm from it.

## What was wrong with our suit's rig

| Fault | What it did | State |
|---|---|---|
| **The whole body sat on one track.** `rig.py` asked for tracks, but called a step around the function that makes them | No curve, key or AI for one body part alone; every such wish changed the whole body, and nothing said so | **Mended on a copy** (`rig2.py`): 13 tracks |
| **The pack and the helmet weighed nothing** | Physics turned the body around the wrong point | **Mended on a copy:** chest 9.5 to 23.5 kg, head 3.8 to 8.8 kg, 95 kg in all |
| **The thumb has two joints,** and AutoPosing for fingers wants three | Each finger was typed in | The owner, 2026-12-24: re-rig the suit. The joint that was missing is the thumb's root, in the ball of the hand. Built, and finger posing works with it. The mod's own code still has to take the new hand over |

**New moves start from a rig made by `rig2.py`.** The old scenes keep their old rig.

**For blocky mobs:** AutoPosing needs every slot filled, and a joint that moves no mesh fills one. For four legs those are often the shoulder blades. For animals the makers also make the front heavier, until the centre of mass lies near the shoulders.

**A program that says "done" may have done nothing.** The makers' blocky sample took AutoPosing without a complaint and had 0 points in it, and the AI then slid it over the floor. Count the points that are in AutoPosing before going on (`attach.py`).

## Working with the program

- **An unknown setting isn't refused.** It stays false or 0. Each part of the ragdoll is in the group "Ragdoll", the strengths are in "AutoPhysics" as "Secondary alpha" and so on. Read back what was set.
- **A script must let go of the scene.** Cascadeur crashes when a tab closes that a script still holds, or whose objects it asked for everything they have. Each script ends by deleting its names; ask only for what is needed.
- **Closing a scene can crash Cascadeur, so save first and start it anew for each scene.** From one moment on 2026-12-24 nearly every closing crashed it: 34 entries in Windows' log, always `presenter_lib.dll` at `0x1195d0`, also with Leshy scenes that no script of ours had touched. **Cause unknown:** its settings hadn't changed, and scenes closed well earlier that day, a few even after the first crash. Nothing was lost, as everything was saved and exported before the closing. When the next scene is opened in the program that has just died, the steps after it fail. So `from` in `soft.sh` waits until the program is gone and starts it again (about 10 seconds): 28 scenes in a row then went through.
- **A crash of unknown cause** hit the first try with eight held points. A set of seven ran later without one.
- **AutoPhysics blocks nothing, the AI does.** Motion Generation left the program without an answer for 45 seconds, and the bridge then says that it can't be reached. Wait before calling it a crash.
- **It asks something when it closes** after such a job, and then stays open.

## What must be out before December 30

Every scene of the suit now has a `.glb`. Five had none: the four with solved physics (drift, thrust, pat-out, tool switch) and the bare rig. They were exported from copies to `local/cascadeur/trials/export/`, as `.glb` and `.fbx`. `local/` isn't in git, so these files exist only on this PC.


## What isn't known yet

- Whether the AI walks a blocky mob on two legs. AutoPosing takes one: the modpack's `bbmodel-to-cascadeur-gltf.js` already fills the missing slots with joints of its own.
- The way from the four-legged rig back to GeckoLib.
- Whether physics against walls helps push-offs and grips.
