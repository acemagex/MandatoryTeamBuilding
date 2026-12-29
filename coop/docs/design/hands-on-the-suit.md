# Hands on the suit

A hand that wipes, bats, holds or presses must lie on the suit and go along with it. This page says how such a hand is directed, who works out the arm, and how it is measured. It belongs to [the rule for animations](../animation-pipeline.md).

**Where it comes from,** the owner on the slow burning of 2026-12-24: "the hands aren't even actually trying to wipe or bat the fire off, which would be the reaction someone would have. The hands don't reliably run along the surface of the suit or bend to match it. I would imagine this is an inverse kinematics solution, where you arrange the hand motion and the solver does the work for the arms."

## The rule

1. **We direct the palm, the solver does the arm.** For each contact there is a path on the suit's skin: where the palm lands, along what it slides, where it leaves. Elbow and shoulder come from Cascadeur.
2. **The path belongs to the body part,** never to the room. When the trunk turns, the hand comes along.
3. **Contact has the last word.** Cascadeur's own constraints hold the hand to the body part before physics runs, so that physics bends the body and leaves the hand on its path.
4. **Every frame of a contact is measured** against the skin.

## A path

`TOUCH` in a plan, beside its `KEYS`:

```python
dict(hand='right', on='left forearm', keys={27: (.12, 20, 90, 0), 48: (.88, 20, 90, 0)})
```

| Number | Means |
|---|---|
| along | 0 to 1 down the part: elbow to wrist, shoulder to elbow, hips to neck, hip to knee |
| around | degrees round it. Arms: 0 is the back of the arm, 90 the thumb's side. Trunk and thighs: 0 is the front, 90 the suit's left |
| across | degrees between the fingers and the way down the part |
| lift | cm between palm and skin. 0 is contact. A wipe comes down softly; a bat still has 5 cm to go three frames before it lands |

The palm rests on the mean of the skin that lies under it, so it doesn't follow each strap and buckle. It faces the skin.

**Fingers:** we say where each fingertip lies, and Cascadeur's AutoPosing for fingers bends the joints. It works on the suit since its hands have three real joints in every finger, the thumb's root included (2026-12-24): on the chest, round a forearm, round a rod of 6 cm and as a fist, on both hands, with every tip within 0.6 cm of its place.

- **A finger slopes down to the skin and only its tip touches.** The knuckles stand 3 to 4 cm above it. Tips that were laid along the skin from the knuckle on used up the finger's length and made a claw.
- **Each finger stays in its own plane.** Otherwise they cross on a narrow forearm.
- In the air the hand is loose, and between 6 and 1 cm above the skin it goes over into the touching shape.

## The steps

| # | Step | With |
|---|---|---|
| 1 | **Can the arm get there at all?** Reach over 53 cm, or a wrist bent by more than 55°, means another place or another posture of the trunk. **And does a hand go through anything on its way?** The rehearsal finds that on every second frame, to within about 6 frames | `rehearse.py --through`: 30 s, without Cascadeur |
| 2 | **Pose.** The hand's three points, wrist and both outer knuckles, are held on the path, AutoPosing does the rest. The forearm that is wiped moves as well, so it goes round a few times until both agree. Where a box or buckle stands out, the palm is raised over it | `points.py`, step `pose` |
| 3 | **Fingertips** on the skin or in the air, AutoPosing bends the fingers | `points.py`, step `tips`, then `tips.py` |
| 4 | **Hold:** Constrain Points ties the hand's three points to the body part for as long as the path runs | `points.py`, step `hold` |
| 5 | Physics, then Snap | as in the pipeline |
| 6 | **Measure,** before and after physics | `contact.py` |
| 7 | **Speed and ways:** no wrist over 3 m/s, no hand turning more than 25° in a frame or bent over 100°, no glove and no forearm more than 2.5 cm inside anything, no back that snaps from one bend into the other, on the whole move | `fast.py`, `spin.py`, `through.py`, and by hand `arms.py`, `spine.py` |
| 8 | **Look from close by,** from two sides | `closeup.py` |

Steps 2 to 7 are one command, but for `arms.py` and `spine.py`: `held` in `prototypes/cascadeur-trials/soft.sh`.

## When a contact counts as good

`contact.py` looks at every frame between landing and leaving, and names the first bad one.

| Measure | Limit | Why |
|---|---|---|
| Palm off the skin | 2 cm | more shows as a gap from close by |
| Palm in the skin | 1 cm | the suit is soft cloth, a hand presses in a little |
| Palm turned away from the skin | 20° | more and only the edge of the hand touches |
| A wipe's way along the skin | at least 10 cm | less is a hand that rests |
| Standing still during a wipe | at most 4 frames | |

**The proof keeps them** (`hands_proof.py`, 4 seconds, the trunk turning meanwhile): the wipe along the forearm is at most 1.5 cm off and 0.8 cm in, turned away by 2° and travels 11.4 cm; the slap on the chest is 0.7 cm off and 0.7 cm in. The numbers are the same before and after physics. The burning at half speed fails them, as it should.

**The whole burning keeps them, but for hundredths** (`burning_loop.py`, `bl4`, 11.5 seconds, after physics and measured again on the cut clips, on the suit with the mended shoulders):

| Contact | Frames | Off, cm | In, cm | Turned away | Way, cm |
|---|---|---|---|---|---|
| Right hand wipes the left forearm, twice | 50 to 71, 200 to 221 | 1.8 | 1.0 | 3° | 11.2 |
| Left hand slaps the chest twice | 96 to 108 | 0.8 | 0.8 | 0° | 10.6 |
| Right hand wipes the left upper arm | 123 to 132 | 1.8 | 0.9 | 3° | 11.4 |
| Left hand wipes the left thigh | 143 to 156 | 0.8 | 0.7 | 1° | 10.2 |
| Right hand wipes across the chest | 150 to 163 | 0.9 | 1.0 | 2° | 15.1 |
| Left hand wipes the right forearm | 252 to 268 | 1.3 | 0.8 | 3° | 10.4 |

On the whole move: the centre of mass stays within 0.8 cm of a straight line, no leg swaps, no glove deeper than 1.2 cm in anything. **Slightly over our marks:** the right hand at 3.1 m/s for one frame (3.0), the same hand turning by 29° in one frame (25), the chest at 115° a second (110). The forearms sit 2.8 and 3.0 cm in the chest for one and three frames (2.5).

**Arms go into the suit as well, and no check looked.** In the version the owner saw, every glove was clean and the right forearm sat up to 5.4 cm in the chest during the wipe on the upper arm: that arm hung beside the body, and the other one had to reach round the chest plate. Now the arm that is wiped is held out in front. `arms.py` measures the forearms. Upper arms have no useful number, since they lie in the trunk's cloth at rest: look at them.

**A single strap can be deeper than the numbers say,** as a path lies on the mean of the skin under the palm: on the thigh strap the glove is up to 1.5 cm in.

**Our videos show more cloth on pads and straps than players would see,** says the rig's session: `suit.glb` is written before `Tuck`, which pushes the cloth under pads in by up to 1.5 cm in the game and leaves out what lies deep. How much is left there hasn't been measured. So no move is changed because of cloth at a pad.

**The way between two contacts counts as well.** In the first whole burning all six contacts were good, and still the right hand went through the helmet and the left one twice through the right arm. A hand that is free sets out from the end of its last path. Where the other arm is in the way it needs a posed key in between: in an arc past it, or later.

**A free hand also needs its turning led** when the next path begins within 12 frames. On a key that belonged to the other hand alone, the right hand took a turn of its own and spun right round within 8 frames, with the wrist bent by 130°. The script now turns it evenly from the one path to the next.

**Start a wipe a third of the way down the forearm.** Nearer to the elbow the upper arm is in the way, and the glove's edge sank 2.9 cm into it.

## What Cascadeur has for this

| Means | What it does | State |
|---|---|---|
| **Three calls for the pose, with a pause after each** | Turning the figure, locking the points and solving. In one call the late keys of a long move stayed where they were, with an "ok" | **Needed** from about 150 frames on: `posed` in `soft.sh` |
| **Constrain Points (alpha)** | Holds a hand's points in the space of another body part, for chosen frames. Physics sees it | **Used.** After physics the palm was at most 0.5 cm from its path. Make the constraints in one edit and switch them on in a second: in one go it says "Failed to create frame transform" |
| Physics first, then the hand put back (`restore`) | AutoPosing finds the elbow again on every frame | Works, 1.2 cm from the path, a minute longer, and the wrist had been up to 3.8 cm away. Kept for a clip that has no constraints |
| A helper object as child of the forearm, moved along the skin | The makers' own advice for a hand that slides along a hilt | Not tried, as the constraints do it |
| AutoPosing, "hands and feet adjust to the environment" (2026.2) | The release note has this one sentence, and the AutoPosing page doesn't mention it. Environment sounds like floor and walls, not the own body | Not tried |
| Collision Penetration Cleaning | Only pushes apart what is inside each other. It never pulls a hand onto a surface | For the last centimetre at most |

## The fire lasts five seconds

- `burning_loop.py` is 11.5 seconds long and cut in three: **start** 0 to 57 (1.9 s), **loop** 57 to 207 (5 s), **end** 207 to 346 (4.6 s).
- Start and loop are 6.9 seconds. A fire of 5 seconds therefore ends at frame 150, in the first round: the forearm, both slaps on the chest, the upper arm and the thigh have been seen, and only the stroke across the chest is cut short. The end clip must be able to follow from anywhere in the loop.
- **The cut lies in the middle of a wipe, on purpose.** The first wipe on the forearm comes round again 150 frames later, so both sides of the cut have the same pose and the same movement. What physics leaves as a difference (2.8 cm of drift, 2° in the neck) `cut_glb.py --loop` spreads over the loop, and `--meet` lets start and end join it: 0.0 cm and at most 0.07 m/s at all three seams.
- **The end isn't back at the first pose.** It leaves the hips turned by about 39° (28° of it to the side), so the game has to blend into the idle.
- If a whole round must be seen, the loop has to get shorter by 1.9 seconds, or the flinch becomes its first beat. That is a choice for the owner.

## Could the game keep the palms on the suit?

Yes, with code that is mostly there. Nothing of this has been built.

**What exists:** the rig's code (`Lay` in `BodyMotion.cs`, branch `claude/rig-code-886728`) already leads a hand to a stump. It takes a bone, a place and a direction as that bone sees them, puts the palm there, finds the elbow, and eases in and out. It runs in every frame after the clip.

**What it would take:**

1. **The skin as a small table:** for each body part, place and direction of the surface by "along" and "around". The code can't ask the mesh in every frame.
2. **A place that moves:** `Lay` holds one spot, a wipe needs one that travels. Either the clip carries its paths, or a rule makes one from where the fire sits.
3. **Each glove's own thickness,** as the two sit differently on their bones.
4. **The fingers:** from the clip, or one closed hand per body part.
5. **A rule for a hand that is busy:** one that holds a tool or a wall stays there.

**What it is good for:** small corrections, such as a body bent by something else, or a fire on the other thigh. **What it isn't:** a replacement for the clip. The trunk's flinch and the weight behind a slap come from the clip, and a hand led across the body without them looks like a robot's.
