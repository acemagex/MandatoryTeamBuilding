# The player's body: the code, and how it goes into the mod

The code for the build steps B1 to B4 of the [player rig](player-rig.md), and the cutting for B9 and B10. It lies in `src/Core/Body/` and `src/Players/` since 2026-12-25; what is left in [`prototypes/player-body/`](../../prototypes/player-body) tries it on the game's extracted shapes. The reasons and measurements are in the rig's report; this page says what each file does, where the mod calls it, and what still has to be seen.

> **State, 2026-12-25: B1 to B4 are wired into the mod,** with the placeholder clips. It has been tried on the game's own suit outside the game: [what came out](#tried-on-the-games-suit-without-the-game), also [with the real clips](#the-real-clips-on-the-real-suit). **Nothing of it has been seen in the game yet:** that is what the runs [Body 130 and 131](../game-tests.md) are for, and [this list](#what-a-run-in-the-game-has-to-show-in-this-order). The cutting of B9 and B10 is in the mod too, but nothing calls it.

## In short

| Step | What | State |
|---|---|---|
| B1 | The suit on 55 bones, with hands of its own, weights worked out on a second thread. Cloth under pads is pushed in and left out, straps don't follow the arm, the armpit is spread softer | In the mod for the other players, not yet seen in the game |
| B2 | Hips that stay behind the view, legs that trail, hands on tools and parts, a chest that leans | The same |
| B3 | The own body: no sleeves, helmet or plate, with its shadow, 60% of the turn in the spine | In the mod, not yet seen in the game. `OwnBody = false` in the settings file turns it off |
| B4 | Clips with fading, layers and events; `glb2clip.py` with a test | The 53 placeholders from `assets/clips/` play in the mod, not yet seen in the game |
| B4, second part | Any move with start, hold and stop; blows on top; braking as a thrust; a hand on a stump | Thrusts, braking, rolls, the tool change, holding it, burning, choking, bracing and being pulled play. Blows and stumps wait for the damage lane, or for a message |
| B7 | Limp bodies: eleven limbs with stiff joints, coming to rest, the last eight stay, the dead player's view on the limp head | In the mod for whoever plays alone, seen in runs 132 and 133 (2026-12-25). The others get them with N6 |
| B9, B10 | Holes, cuts and torn limbs, all numbers on a second thread, one mesh per frame. Every piece is there also when cutting fails. The gore setting | In the mod, seen in run 133, and on the living in runs 170 and 171 (2026-12-25). Your own cutter cuts the dead and, by a claim to the host, the living |
| B10b | A limb off someone who lives on, at any place, also in the own arms | The same: `Wounds.Limb` is there, and only a test calls it |

## The files

`src/Core/Body/` knows nothing of the game or of Unity, so the offline tests cover it. `src/Players/` is what puts it into the scene.

| File | Does |
|---|---|
| `src/Core/Body/Space.cs` | Points and turns (`P3`, `Q4`) |
| `src/Core/Body/Bones.cs` | The bone numbers, the skeleton, a pose, and where a pose puts each joint. Reaching with two bones |
| `src/Core/Dials.Body.cs` | **Every number that can be tuned:** how a body moves, how limp ones feel and how many stay, when a cut or a hole counts. [How dials work](dev-menu.md) |
| `src/Core/Body/BodyFeel.cs` | Those that decide how a living body moves, as they stand now: what each step is given |
| `src/Core/Body/BodyMotion.cs` | Hips, legs, leaning, hands, head: one step per frame |
| `src/Core/Body/SkinFit.cs`, `SuitFit.cs` | Weights for any cloth; which part of the suit takes them from where; the arms in their sleeves; cloth under pads |
| `src/Core/Body/Glove.cs` | **The suit's own hand:** where its fingers' joints are, and which of them each point of a glove follows |
| `src/Core/Body/BodyShape.cs` | The whole suit as plain arrays, and the parts to make meshes of. Tangents |
| `src/Core/Body/OwnView.cs` | What of the suit its own player sees, and what only casts a shadow |
| `src/Core/Body/DeadView.cs` | Where a dead player looks |
| `src/Core/Body/Clip.cs`, `ClipPlayer.cs` | The clip format; fading, layers, events; which move plays when |
| `src/Core/Body/Trunk.cs` | Simple shapes for body and thighs, so that a blow doesn't push a hand into them |
| `src/Core/Body/Flinch.cs` | **How a living player reacts to a hole:** the jerk, the bend round it, the legs, the head. [How](#a-hole-alive) |
| `src/Core/Body/Crush.cs`, `Flat.cs`, `Pane.cs` | **A suit that two things have crushed:** where each of them stopped, the plates, pack and helmet that went in, and the visor in its frame |
| `src/Core/Might.cs` | How hard they did that, from 0 to 1 |
| `src/Core/Body/StomachHit.cs` | [The whole move](#a-hole-in-the-front-of-the-belly) for a hole in the front of the belly: which holes get it, and where its clip has trunk, head and hands |
| `src/Core/Body/Press.cs` | Where the hands go then: one search when the hit lands. The same search for a hand on another player |
| `src/Core/Body/WoundHold.cs` | **What a body does about its wounds in the game:** what starts, changes and ends both, and the search beside the game. [How](#what-starts-it-and-what-ends-it) |
| `src/Core/Body/Clasp.cs` | **A hand that holds another player:** when that search is made, and that the hand stays there. [How](#a-hand-on-another-player) |
| `src/Core/Body/Thud.cs` | **How a player gives way to a blow:** the hull, a loose part, somebody's push. [How](#a-blow) |
| `src/Core/Body/Girth.cs` | How far out the suit goes, as a table: how deep a point is in it, and where its outermost layer is. Trunk, arms, legs and helmet |
| `src/Core/Body/BodyPiece.cs` | Which bones a piece of a body has, how much of each, and where it ends, from the message alone. How to show it when cutting fails |
| `src/Core/Body/Limbs.cs` | **A limp body in numbers:** its limbs, weights, joint limits and shapes to touch, for a whole one and for any piece; the pose it lies in; when it rests; which one goes for the ninth |
| `src/Core/Body/Struck.cs` | What a cutter's beam goes through, by the shapes of the limp body: a straight one and a swing |
| `src/Core/Body/SuitAim.cs`, `src/UnderAim.cs` | [What is under the crosshair](#what-is-under-the-crosshair): which spot of the suit, as it stands on this screen. Tests: `build.ps1 -Test onsuit` |
| `src/Core/Body/Gore.cs` | What a cut's end looks like at each gore level |
| `src/Core/Body/Stumps.cs` | Which limbs are gone, which stumps are still open, and which hand holds one |
| `src/Core/Body/StumpHold.cs` | [How he holds a stump](#a-stump-held-by-the-code-alone): where the limb goes and where the hand lies. With `Flinch.cs` |
| `src/Core/Body/Rolls.cs` | [How the body goes along with a roll](#a-roll) |
| `src/Core/Body/Slicer.cs`, `Wound.cs` | Cutting triangles; holes, halves and torn limbs of a suit that still bends |
| `src/Core/Body/Anatomy.cs`, `Section.cs` | **What lies inside a cut:** our own skeleton and organs, and which of them a plane goes through. [The page](skeleton-inside.md) |
| `src/Core/Body/Tissues.cs`, `Flesh.cs` | The painted picture for all of it: a tile for each tissue, and one for the plain end that shows first |
| `src/Players/BodyKit.cs` | Prepares the suit once per start of the game |
| `src/Players/BodyMeshes.cs` | From plain arrays to meshes, one per frame; who still uses which mesh |
| `src/Players/PlayerBody.cs` | One body in the scene |
| `src/Players/BodySenses.cs` | A wall near the feet; where the hands are on a held part or a held player |
| `src/Players/Avatar.cs`, `Others.cs` | Another player: the body, or the stiff suit without it; who asks for which part, wall and clip in every frame |
| `src/Players/OwnBody.cs` | The player's own body, in place of the game's |
| `src/Players/Myself.cs` | Whether it is shown, in whose colours, and what its player does |
| `src/Players/LimpBody.cs`, `Bodies.cs` | One limp body in the scene; all of them in this ship, the view of a dead player, explosions |
| `src/Players/Coats.cs`, `src/Core/Body/FrostPaint.cs` | Soot or frost on a whole suit; the picture of the frost |
| `src/Players/Wounds.cs` | **What a message calls when somebody is wounded,** the gore setting, and this player's own cutter on the dead |
| `src/Players/BodyCuts.cs` | Holes, cuts, torn limbs and limbs lost alive, one after the other |
| `src/Players/CutInsides.cs` | Puts the bones and organs into the ends, a moment after each cut |
| `src/Players/OwnArms.cs` | The game's own arms, cut like the suit, for whoever loses one |
| `test/*.cs` | Groups `suit`, `joints`, `hips`, `moving`, `clips`, `cuts`, `limp`, `become`, `struck`, `holes`, `stumps`, `wounded`, `rolls`, `thuds`, `clasps`, `fates`, `crush` |
| `test/game/BodyTest.cs`, `LimpTest.cs`, `WoundTest.cs` | The runs in the game: numbers and pictures |
| `tools/glb2clip.py`, `test_glb2clip.py` | The converter, same command line as before, and its test, which `tools/test-tools.ps1` runs |
| `prototypes/player-body/` | The bench: tries it all on the extracted shapes |

## How it works

### The suit (B1)

`BodyKit` loads the game's body, reads it and the suit on the game's thread (spread over about ten frames), and does the rest on a second one. If anything throws, `Failed` is true, one line is in the log, and **every player keeps today's stiff suit**.

| Fault in the report | What is done about it |
|---|---|
| Cloth comes through leg guards and straps, as the layers slide by up to 28 mm | Cloth under a pad is pushed in by up to 15 mm, less towards the pad's edge and where the pad lies high anyway. Where the edge is more than 35 mm away it isn't drawn at all, and more under a pad that lies high, as one can look in there. On the own body only where that pad is drawn; it is pushed in there too, also under the plate |
| The straps fold at the shoulder | Straps take their weights from the trunk alone, as if the arm didn't exist. The shoulder pads still follow the arm |
| Cloth comes through the shoulder pad when an arm reaches far across the chest | The cloth under a shoulder pad takes its weights **from the pad**, and up to 5 cm beside it less and less. See [the shoulders](#the-shoulders) |
| The straps and shoulder pads turn with the head | They follow neither head nor neck, and above the belt not the pelvis |
| A thigh strap sinks into its leg when the other one goes up, and the band on the belly comes off the belt | Small pieces that lie on the cloth take their weights **from the cloth**. See [what lies on the cloth](#what-lies-on-the-cloth) |
| Smeared picture below the armpit | The change from arm to chest is spread over 18 cm. It softens the smear, it can't remove it: that needs more cloth than the suit has |

Bones have fixed numbers, 0 to 52, and two more for the skin of the forearms, which only our code turns. A tool hangs on the right hand in the place where it lies in the stiff suit's glove; that place is worked out from the numbers with which `Gear` bends the stiff arm. **If those numbers in `Gear.Bend` change, `BodyMotion` needs them too.**

#### The shoulders

Three things were wrong there, all in the weights:

- **Pad and cloth each looked up their own.** At the top of the shoulder, where chest turns into arm within 10 cm, they came out 12 to 20% apart, with 1.3 cm of air between them. An arm across the chest turns by about 100°, so they slid through each other.
- **Straps and pads followed the head,** in places by all of their weight. The game's body wears a helmet and no straps: its skin beside the neck belongs to the head.
- **Four bones weren't enough.** A strap on the chest followed five: pelvis, three of the spine, collarbone. Here one of them was dropped and there another, so two points 1 mm apart moved up to 5 cm apart.

What `SuitFit` does now: pads and straps get a source of their own, without head and neck, and with the pelvis's share given to the lowest bone of the spine above 1.05 m. They are evened out over 7 rounds instead of 3. When every part is weighed, `Follow` gives the cloth under a shoulder pad the pad's weights.

**Only under shoulder pads.** Under every strap and buckle it was tried too, and is worse: the cloth then hangs on small stiff pieces, and tears by up to 38 cm. The other way round, pads and long straps that take the cloth's weights, pulls the straps into the sleeve. For seven small pieces further down that is right, though: [what lies on the cloth](#what-lies-on-the-cloth). Evening out the pad over 15 more rounds without the cloth following shows more cloth, not less.

Measured in 59 poses: each arm in 12 directions (hanging, out, up, ahead, across, back and between), 12 frames of the burning move `bo6-end.clip`, and 23 of the finished clips. "Cloth seen" is cloth that a shoulder pad covers when standing, seen from outside, as the mean from 8 sides. It isn't 0 when standing (9 to 10 cm²), as one looks in under the pad's edge. "Edges" are the sides of the mesh's triangles that get more than 3 cm longer, added up over all poses.

| | Before | After |
|---|---|---|
| Cloth seen: right arm across and up | 23.0 cm² | 10.2 cm² |
| Cloth seen: burning, frame 129 (4.3 s) | 22.9 cm² | 17.1 cm² |
| Cloth seen, mean: arm's reach, burning, other moves | 10.2, 17.0, 14.6 cm² | 8.6, 14.7, 12.6 cm² |
| Straps: longest stretch, edges | 7.1 cm, 646 | 2.8 cm, none |
| Shoulder pads: longest stretch, edges | 11.2 cm, 2830 | 9.5 cm, 1211 |
| Cloth: longest stretch, edges | 9.0 cm, 2458 | 9.0 cm, 1991 |
| Weights for the whole suit | 201 to 217 ms | 201 to 253 ms |

**What looks different:** between helmet and pack one now sees the cloth of the collar in some poses. The straps used to cover it, as they followed the head.

**The code audit measured it again,** with a measure of its own, in 208 poses of one arm and 183 frames of clips. Cloth seen fell from 9.7 to 3.8 cm² as a mean over the arm's poses, and from 5.2 to 1.3 in the clips. With an arm up, the pad used to move off cloth that isn't drawn, and left 63 cm² open; now it is 4.

**What got worse:**

| | Before | After | Why |
|---|---|---|---|
| Cloth at the collar, head turned aside by 35° and 70°: longest stretch | 1.7, 3.2 cm | 4.1, 7.8 cm | The cloth under the pad stays with the chest, and 5 cm further it follows the head. In play the neck turns aside by about 18° |
| The same, head bent back by 45° | 3.2 cm | 6.0 cm | The same |
| Cloth, right hand behind the back with the elbow bent: longest stretch | 2.8 cm | 5.5 cm | Unknown. The left side hardly has it |
| Cloth seen: right arm 110° across and 30° up | 7.3 cm² | 15.1 cm² | Unknown. The left side got better there (23.3 to 6.6), and an arm hardly gets there without going into the chin |
| Body cut upright, 3 cm inside the left shoulder, both arms up: inside seen on one piece | 0.5% of a view | 4.5% | Trunk, leg and arm share one lid there, before and after. The changed line of the cloth only tips over what was shaky already. The right side is as before |

In the 59 poses the longest stretch grew by up to 1.0 cm for the cloth (burning, frame 60) and 0.8 cm for the pad (left arm across).

**After a cut** a point gives the share of each bone it has lost to that bone's heir, the nearest bone that its piece still has. Up to 2026-12-25 such a share was dropped whenever anything else was left. Then the two upper discs on the belly, which had 3 and 10% of the right thigh at that time, would have hung on that thigh alone once the spine was gone.

#### What lies on the cloth

Seven pieces lie directly on the cloth, and not on a strap: the two straps around the thighs, the band down the belly, and the four round discs beside it. They were stiff, each with the mean of weights that it had looked up by itself:

- **The thigh straps** had 4 and 7% of the other leg's hip, and the cloth below them had 8 and 11%. With the other leg up, half a strap sank into the thigh. That was so before the shoulders were mended.
- **The band and two of the discs** lost the pelvis with everything else above 1.05 m that is worn, while the cloth below them still follows it by about 40%. The band came off the belt when the body bent. That is from the repair of the shoulders, which was only looked at around the shoulders. But band and belt came apart by up to 6.8 cm before it too.

Now `Lie` gives them the cloth's weights: the straps and the band, which are longer than 25 cm, point by point, so they bend; a disc takes the mean and stays stiff. "Lies on the cloth" means: at most 45 cm large, below the armpits, and at least 15 points of cloth under it. These seven have 24 to 255, all other small pieces at most 9. The cloth itself doesn't change.

Measured in 56 poses: legs up, out and back, 12 frames of the burning move, and frames of the finished clips. "Through" is cloth that lies outside the piece that covers it, as the game shows it.

| | Before the shoulders | With the shoulders alone | Now |
|---|---|---|---|
| Thigh straps: cloth through them, mean and most | 0.23, 1.6 cm² | 0.22, 1.6 cm² | 0.00, 0.0 cm² |
| The same in `suit.glb` | 8.2, 20 cm² | 8.2, 20 cm² | 0.4, 2.4 cm² |
| Band: cloth through it, mean and most | 2.5, 10.5 cm² | 2.6, 10.5 cm² | 0.0, 0.4 cm² |
| Cloth seen over all straps, by the code audit: burning (mean), knees up | 9.0, 10 cm² | 13.5, 20 cm² | 4.2, 9.9 cm² |
| Band and belt come apart by at most | 6.8 cm | 8.1 cm | 1.2 cm |
| Band and chest plate come apart by at most | 12.3 cm | 10.5 cm | 2.7 cm |
| Discs: cloth through them, mean and most | 1.9, 12.9 cm² | 2.2, 18.6 cm² | 2.3, 13.6 cm² |
| Longest change of an edge in these pieces | 0.8 cm | 0.8 cm | 6.9 cm |
| Weights for the whole suit | not measured beside these | 230 ms | 257 ms |

The price: the band bends and stretches with the belly now. At rest it is 29 cm long, bent back furthest in the burning move 38 cm, and curled up 10 cm. Stiff, it stood up over the chest there like a board. The thigh straps change by up to 2.3 cm, and by up to 3.2 cm in the audit's poses, with the knees up. Loading takes about 30 ms more, on the second thread (medians of 12 each, in turns). The discs aren't better on the whole: a stiff disc on cloth that bends under it always has an edge in it.

**Tried and left out:** letting the cloth and the straps on each thigh follow only their own leg. It mends the thigh straps in the game as well, but not in `suit.glb`, and it changes the cloth. For the cloth alone or the straps alone it is worse than nothing. Evening the weights out over 3 or 6 more rounds lets the band come off the belt again, by 2.1 and 2.3 cm.

**What is left** of the shoulders: with an arm across, the sleeve still goes into the chest plate: that is the pose, not the weights. In the crease on top of the shoulder a few small points of cloth are left when an arm is across and up.

#### The suit's own hand

Up to 2026-12-24 the gloves bent on the game's own finger joints and took their weights from the nearest skin of the game's hand. That hand is wider than the glove, with a shorter thumb and longer fingers. So most fingers of the glove followed the bones of the finger beside them, the little finger's bones moved almost nothing, and the thumb had two joints, not three. The left hand was worse: the suit's left arm hangs differently from its right one, by 2° at the upper arm, 6° at the forearm and 11° at the hand, and the code had taken it for a mirror image. Its hand joint was 3.2 cm away from where the glove wants it.

Now the gloves have joints of their own, all in one place, `src/Core/Body/Glove.cs`:

- **Bones:** hand, then three for each finger: `index1` to `3`, `middle1` to `3`, `pinky1` to `3`, `ring1` to `3`, and `thumb0` to `thumb2`. **`thumb0` is new:** the thumb's root in the ball of the hand. All others keep their names, so older clips still find them.
- **Places:** on the middle line of each finger of the glove. The joints and the tip of a finger lie in one plane, bent a little towards the palm at rest. One table, for the right hand; the left one is its mirror image, as the two gloves are. Each finger's tip is in the table too, but isn't a bone.
- **Weights:** a point of the glove is looked at from 1.2 cm under its skin (or above it, on a folded rim that faces inwards), and goes to the finger whose bones are nearest from there. Between two fingers it is shared only where the one is less than 1.5 cm further away than the other, and then evened out along the skin, so that the web between them belongs to both. Along a finger the skin goes over from bone to bone within 1 to 2 cm of each joint. The plate on the back of the hand stays with the hand. What a point has of the forearm it keeps exactly, also where the hand's smallest shares find no room among the four bones of a point.
- **The arms:** six fixed turns lower the game's arms into the sleeves (`SuitFit.Lower`), the left arm with its own three.

**Who else has to do with it**

| | What happens there |
|---|---|
| The game's skeleton and its first-person arms | Stay as they are: `thumb0` has no place in them, so whatever asks for it gets the hand (`Bones.InGame`) |
| From the own arms to the suit | No jump at the thumb to see: one's own body is drawn without sleeves and gloves, as the arms in view are always the game's. Others only see the suit |
| **Older clips,** with 51 bones | Play as before; `thumb0` rests. The thumb then bends at its middle and last joint only, as it did. The hand's joint is where it was; the left glove now sits right on it |
| The game's own humanoid clips | Know no third joint either. If one is put on this suit, the thumb looks as with an older clip: the ball of the hand stays still. Nothing here plays them yet |
| Cuts, stumps, torn limbs | A thumb comes off with its root. Fingers still count as the hand |
| The network | Only bone numbers in wounds and cuts. They have moved, and nothing with the old ones was ever released. A cut's list is for the 53 bones; the code adds the skin of the forearms itself |
| A cut through the hand, on one's own arms | The suit's hand points 7.4° away from the game's. A cut may lean by 45°, and the own arm refuses one from 53.1°, so 0.7° are left. **Whoever changes `Steepest` or `middle1` has to look at that again,** or the whole own arm vanishes at such a cut |

**Measured on the game's suit,** without the game:

| | Before | Now |
|---|---|---|
| Working out all weights, once while loading, on the second thread | 229 to 279 ms | 205 to 302 ms: the same, give or take |
| Putting one pose on all bones | | under 1 µs for 53 bones |
| One finger bent alone: how far the tips of the others go along | | 0.0 cm |
| The same: the longest stretch of the skin in the web | 7 cm while the web belonged to one finger alone | 1.4 to 1.6 cm |
| A fist: the longest stretch | 4.6 cm in the same way | 2.1 cm |
| The finished clips, 43 scenes | 42 within the limits | the same 42 |

`pictures\hands.png` shows both hands from above and from the palm: flat, half closed, fist, around a handle, thumb folded in, one finger bent.

**For Cascadeur** the bench writes `local\player-body\suit.glb` with the code that the game uses, so what is animated moves as players see it: 53 joints, the T-pose, centimetres, no turn on any joint. Beside it `suit-hands.json` has the tips, which Cascadeur's finger posing needs. Both hold the game's shapes and stay in `local\`. **It shows more cloth over pads than the game would:** it is written before the cloth under pads is pushed in and left out (`SuitFit.Tuck`). And as it stands in the T-pose, other weights move its points there too, by up to 4 cm at the shoulders on 25 December, though the suit itself stayed as it was.

### Moving (B2)

Each PC works out every body from what is sent today: the view, the thrusters, the tool, beam and rope. **No new message, no protocol number.**

1. **Clip:** the pose of the moves that play, or arms down and knees a little bent.
2. **Hips:** stay when the view turns, up to a limit; come back under it when the body is used. After a roll they go on until the view has stopped too: the game's roll runs out by itself, and they used to stay up to 14° behind it (`RollsOn`). **Air that pulls** tilts them from there, so that head to boots lies along the pull with the boots first: up to 80° with the boots ahead of the player, 60° to the side or behind, 35° while a tool is aimed. In one's own view the legs come up in front when the hole is ahead. A hand that holds on stays where it is. While a clip has the head too (choking, burning), the body stays under the view.
3. **Legs:** two damped springs that come after changes of speed and turns. In front of a wall each leg is drawn up as far as its boot needs to fit between hips and wall, and no further, whatever the clip does with it. Only somebody who thrusts ahead with the hips closer than 0.7 m to a floor still has the toes in it, by up to 20 cm: tilted forwards and with stretched toes the leg doesn't fit there. While a clip plays that already lets the legs trail, code only does the wall.
4. **Spine and head:** 60% of the turn in the spine, the rest in the neck. The head looks exactly where the player does.
5. **Leaning:** for a grip further away than an arm's 55 cm, the spine bends, then the chest turns that shoulder forward, then the whole body moves by up to 25 cm. With both hands on something the chest goes between the two. It turns less for what is behind, or right above or below: there either way round is as good, and it would swing from one to the other. In the last 20° before shoulder, hips and grip lie in one line, bending brings the shoulder hardly any nearer, so the spine stops short of that and the body moves by the last centimetre (`Enough`). Without that, chest and arm jerked by up to 33° in 1/30 s when a pull of air swung the body to a hold or away. One hand gets about 1.0 m away from the eyes; the game lets a player hold what is 1.25 m away, so there the hand stays a little short. Not on the own body, where the eyes can't move.
6. **Hands:** on the tool, on the held part or [on the held player](#a-hand-on-another-player), eased in over a quarter of a second. From one grip to the next a hand moves at 3 m/s at most and turns by at most 400° a second: 0.15 s for what is near, 0.4 s for 80 cm. It starts and ends gently. To a stump and back it takes 1.05 s, as long as the clip needs to bring the two together. A clip that keeps the hands has both of them until it ends. Only while the tool changes the left one goes on holding what it holds. A hand with nothing to do goes to [an open stump](#the-hand-on-a-stump).

### The own body (B3)

It steps by the same rules, late in the frame, when the camera has moved. The game's `geo_suit` and its pack get `forceRenderingOff`, which the game itself never touches, and only while the camera is within 1.5 m of the player and the player is alive. The game's arms, tools and helmet shadow stay. The collar is too near to the eyes to be drawn, but still throws its shadow. Any error puts the game's body back until the next ship, and so does a frame in which nobody asks for ours.

### Limp bodies (B7)

**A death makes the figure limp as it stands.** The body isn't a new one: the figure that was shown is taken off its player (`OwnBody.Give`, `Avatar.Release`) and gets a rigid body for each limb, so nothing jumps. The player gets a new figure for the next life.

- **The limbs** have the numbers of [N6](netcode/n6-bodies.md#the-limbs), and the weights and joints of the [rig's report](player-rig.md#5-limp-bodies). The trial in the game had the limits to the side and about the limb swapped: an arm went up sideways by 45° and turned by 80°. Here it is as the report's table says.
- **Each limb's bone hangs right under the figure,** not in the bone above it, so that a limb moves another one only through its joint. What belongs to a limb goes with it: a foot, the fingers, and a neck that stayed with a head.
- **Everything comes from the piece** (`BodyPiece`), never from the suit: which limbs there are, how heavy, and what can be touched. So a piece is the same on every PC, also half a forearm or half a chest.
- **It calms down** by N6's rule: 5 s after the last touch the drag goes from 0.1 to 1, and once no limb moves by more than 2 cm/s it is put to sleep. A push, a hand or a rope wakes it.
- **Eight stay.** For the ninth the oldest goes, as soon as nobody looks at it or after 5 s, but never one that somebody holds or whose player isn't back yet. Loose pieces over 100 aren't counted yet.
- **The view of the dead** sits where the head's eyes are and turns to the own body: to hands and shins, or to the other half after a cut in two (`src/Core/Body/DeadView.cs`). It turns by at most 90° a second, and at most 90° away from where the limp head looks. That looks straight ahead, past its own body: in the first pictures of run 132 there was no arm and no leg. While it turns it leans out by up to 45 cm ahead of the face, as far as nothing is in the way there. With 25 cm the own chest hid the other half: by the suit's mesh 7% of it is to be seen then, with 45 cm 43% at once and 87% half a metre further down. From the eyes themselves the collar hid everything, and without the collar one looked down the neck, through an empty suit to the floor. The living have their body behind the view for the same reason. The game's own figure isn't to be seen meanwhile, and the player's own shapes don't push the body. The 45° for players who have the game's Screen Shake off is missing: we haven't found where the game keeps that setting.
- **Explosions** push limb by limb: 4 m/s in the middle, to nothing at twice the reach of the game's own push. The 10 m/s of a demolition charge come with the damage lane, which knows what exploded.
- **After an error** there are no bodies until the next ship, and the game's own death is back.

**A cut goes through a limp body, too.** One piece goes on as the old body: the one a hand or a rope has, or else the one with the hips. So nobody loses hold of what they carry, and only the other pieces are made anew. They drift apart at 0.5 m/s, together as fast as before, and push each other only after a second, as they are in each other where they were cut. The dead player looks out of the piece with the head.

**The dead player sees their own arms,** which the living one doesn't: those are the game's, and gone by then. Only the helmet is left out (`SeenBy.Limp`).

**The game's hand lets go of a limb by itself,** as it takes everything without a `StructurePart` for a part that is gone, unless it is held in place like a wall. `Bodies.AfterLetsGo` tells it otherwise for our limbs. The grapple doesn't ask.

**A death** is a `Death`: who, what killed them, and how they stood and flew. `Wounds.Dies` makes one on each PC, and `Dead.Fall` makes the body and does the deadly cut to it. With others in the ship, the dying player's PC says it (`Dead.Fell`, with the pose), and the others make theirs from that with `Dead.Fall`: the same pose and the same plane give the same pieces. Then one PC moves each piece for all, and cuts into the dead go through the host (`Dead.Ask` and `Dead.Do`): [the dead](../network-messages.md#the-dead), in `src/Ship/SharedBodies.cs`. A blast throws only the pieces that this PC moves: the host knows it from its own game, a guest from the host's `Blast` (`Dead.Hears`). `Dead.Remove` is still each PC's own. `LimpBody.Limb`, `Joint` and `Hull` are what N6's draft wants of a figure. A limb's layer is on each of its shapes, which lie below `Hull`.

### What becomes of a body by the cause of death

`Fate` ([`src/Core/Body/Fate.cs`](../../src/Core/Body/Fate.cs)) says what a death leaves, and [the damage design](damage-and-death.md#5-what-can-happen-to-a-body) which death does what. **`Dead.Become(dead, piece, fate, pose)` shows it,** in its turn between the cuts. What comes off that piece while it waits gets the same, so both halves of somebody whom a splitsaw killed are charred. Each death calls it right after the body went limp (`Bodies.Ended`), and all kinds were seen in runs 133 and 260 on 27 December 2026. What a broken joint looks like can't be judged from those pictures: they are from the front and from behind. **It is kept, too:** whoever joins later, the next shift and the next start of the game get each piece with its `Fate` (`BodiesStay.cs`; not seen in the game yet). Nothing of it is worked out in every frame.

- **Charred** (`Coats.cs`): a few numbers of the suit's own materials are overridden on each part of the figure, once. Soot leaves 30% of the color, no shine and no lamps. The ends of cuts are left out, as they may glow.
- **Frosted** (`Coats.cs`) is the game's own frost. The game shows a frozen part by one number, `_FreezingIntensity`, which `FrozenMaterialDrawerSystem` sets on it: its shader then lays a grey picture of rime over the color, and leaves the shine, the metal and the relief as they are. Gloves, pads, pack and cloth of the suit have the same shader, so they get the same number, as much as a part that is frozen through (`ElementalSettings.FrozenMaterialRamp`). Nothing is left of the player's color where that is 1. Only the helmet has another shader: while it is frosted it wears a copy of its material with the shader of the rest, made once for each color. Glass and the grey over a wound get a picture of our own, which is painted on another thread when the mod starts.
- **Frozen:** each joint gets a second one that is locked as the body is bent then, and the first one holds nothing any more. The second one pulls a joint back once it is 1 degree off, and the physics goes over such a body three times as often. In run 133 of 29 December 2026 the first one still held the place, and a forearm that was pulled up and down with 600 N gave way by 11 degrees for a moment. In run 50 of the same day such a body moved by 17 cm in the next shift, probably for the same reason: where each limb lies is kept to 2 mm, the lock takes that as it is, and the first joint wanted to close the gaps. Whether both are gone now, the next runs say. The body's own shapes don't push each other. It stays like that for good, also in the next shift. A cut leaves both halves frozen, and `Twitch` leaves them alone.
- **A crushed suit** (`Crush`), in two steps:
  - **Where the two things stopped** (`Crush.Meets`), on the PC of whoever dies. Both are far larger than a body, so each is a flat face. The one comes along the line between the two, the other one against it, in the pose of the moment. Each of them stops where it has pressed in the outermost hard part on its side by its share, and what else reaches out that far is met as well: from the front that is the chest plate, and often the helmet's glass. Each face is askew by up to 3 degrees, by its direction and not by how hard it was, so that a harder one looks the same, only deeper. At most four places go out with the death, and one byte for how hard it was.
  - **The suit** (`Crush.Between`), on every PC, on the resting suit as with a hole, on another thread: in 140 to 240 ms from the front or above, and 570 to 770 ms from the sides, where both faces meet the pack (measured on a PC that did other work too). Every piece of a cut body gets all places, and does nothing about those that it has no part of. The dice are thrown by the places themselves, so it comes out the same everywhere, and once more when the body is made again for the next shift or for whoever joins later.
  - **How something hard gives way** (`Flat.cs`): everything above the face goes down to it, and what lies below bulges a little and folds. A few lines from edge to edge are the breaks: along them the pieces lie at a slant to each other and show a bare edge. Small parts that touch go in together and keep their shape, or the inside of the lamp would come out through its housing. What hangs far behind the front, like a hose, stays.
  - **The visor** (`Pane.cs`) is held by its frame at 60 places along the rim and gets looser towards its middle. Each piece lies at a slant of its own and mirrors something of its own: with one picture running on across all cracks, they look drawn on. Whoever looks in through a gap sees dark, also from the side.
  - **Behind each crack lies a dark copy of the front,** so that nobody looks into an empty pack. It has to lie behind the front wherever that goes, or it is a black patch on it. So it sinks once all that is hard is where it stays, until it lies behind that, and what has come out through another wall goes. The dark behind the visor sinks the same way when the helmet is pressed from the side. When the second face meets the same plate, what the first one left on it goes along: the bare edges, and the dark. `test/Darkness.cs` measures it, offline and in run 260.
  - **None of what we lay on a visor that still stands** (cracks, mist, the opening) belongs on such a one, as it would hang above the glass (`Crush.Glass`).
  - What broke has parts of its own (`SuitPart.Broken`), with `ShapePart.Torn` for the dark behind it, `Edge` for bare edges, `Crease` for folded glass and `Hollow` for the dark in a helmet.
- **Broken joints** are bent to where the blow pushed them (`Fate.Gives`): a strong spring takes them there for 0.2 s, fades until 0.6 s (`Snap`), its brake later than its pull, and then a weak one holds them loosely around it. In run 260 of 29 December 2026 the strong one ended all at once, and arms that were still on their way ended up to 49° from there, as the weak one can't catch them. The fading hasn't been seen in the game yet. `Limbs.Bent` is how a joint is bent, in degrees about its three lines, and `Bend.Around` gives a joint the room for it. Where nobody knows the blow, they dangle: no spring, and half of their whole range more to each side. What slows them down stays.

Tests: `build.ps1 -Test become`. Run 133 has a picture of each, `bodies-wound-fate-*.png`, beside a body that only went limp. Run 260 has the pictures in the light, `bodies-suffering-lit-*.png`: charred beside unhurt, and frozen beside a part that the game has frozen.

### Clips (B4)

- **Which move plays** follows from its name, with the endings `_start`, `_hold` and `_stop`. Only the `_hold` has to be there. The tables are at the top of `BodyClips`. **A clip that isn't there is simply left out,** so moves can be added one at a time. A name that nothing plays, or a `_start` without its `_hold`, gets a warning in the log.

  | Plays | Moves | Who asks for it |
  |---|---|---|
  | While it lasts, before any push. The first that is true counts | `stump_arm_right`, `stump_arm_left`, `stump_leg_right`, `stump_leg_left`, `choke`, `burn` or `burn_b`, `air_pull`, `brace` | The stumps: `Lose` and `Patch`, and only when [the code can't do it](#a-stump-held-by-the-code-alone). The others: `body.Is` |
  | While a push lasts, longer than a tap | `thrust`, `thrust_back`, `thrust_up`, `thrust_down`, `thrust_left`, `thrust_right` | The thrusters, as they are sent today. [A roll](#a-roll) has no clip |
  | Over those, on the upper body | `switch_tool`, `tool_ready` | The tool in the hand |
  | Once, on top of everything | `hit_belly`, `hit_arm_left`, `hit_arm_right`, `hit_leg_left`, `hit_leg_right` | `body.Clips.Struck(bone)`. Nothing calls it: [the code does it](#a-hole-alive) |
  | Once | `push_off`, `fire_pat_out`, any other | `body.Clips.Act(name)` |
  | Else | `drift` | |

  **A fire has two moves,** `burn` and `burn_b`, until the owner has felt out which is better (28 December 2026). `FireMoves` (`src/Core/PlayerState.cs`) picks one for each fire, from the ship, the player and how many fires they had in it. So no message is needed, and everybody who saw the same fires sees the same move. `moves.fire` in the dev menu makes it always the first or always the second.

- **In its clip an arm's stump is held by the upper body,** so the thrusters still have the legs. All else that lasts takes the whole body. When it begins, it ends an act that plays; an act that comes later plays first.
- **`tool_ready`** plays while a tool is in the hand, also over a thrust, so then only the legs show the thrust. It gives way to what lasts on the whole body and to clips that need the hands.
- **A blow is a change, not a pose:** counted from the clip's own first frame and put on top, each bone about its own axes. A knee never bends the wrong way. A second blow fades in over the first, so two at once don't fold the body twice. The head has no such clip.
- **A fade takes longer where a joint has far to go:** 270° a second on average at most (`FadeTurn`). It also goes on the way round it began with, as two poses nearly half a turn apart have two ways that are equally short.
- **A blow doesn't push a hand into the body.** `Trunk` has three blocks for chest, belly and hips, and a round one for each thigh. What of a palm, wrist or forearm the blow would push in goes out again on the side where it was. What the clip itself has inside stays. Of the hand the fingertips count too, but only at the thighs. **A hand that a clip needs on a leg, or on its way there, goes along with that leg** (`Trunk.Along`), so that it needn't be pushed out at the moment it touches. While a clip needs the hands, at the collar or on the legs, the arms take only a quarter of a blow (`BusyArms`).
- **Braking has no clip.** `BodyMotion.Against` turns it into the thrust against the way the body goes, as the player sees it. On a diagonal it stays with the one it began with until another fits much better. Below 0.2 m/s it doesn't choose anew.
- **The file can say more,** in a tail behind the frames that older readers skip: whether it moves only the upper body, whether it keeps hands, head or legs to itself, whether it is a change, and events by frame.

  ```
  python tools\glb2clip.py switch_tool.glb switch_tool.clip --upper --hands --event swap=13 --event up=24
  python tools\glb2clip.py thrust_back_hold.glb thrust_back_hold.clip --legs
  python tools\glb2clip.py hit_belly.glb hit_belly.clip --added
  ```

- **`--head` gives the clip the whole body:** no trailing legs, no turn in the spine. A glove that pats a burning leg must find it where the clip has it.
- **`--legs`** is for clips in which the legs trail already: all thrusts, `air_pull`, `brace`, `push_off` and the leg's stump.
- **Clips made without that tail work too, as most of today's are:** `BodyClips.Known` knows by its name what each of the 26 moves keeps, and the events of `fire_pat_out` (slaps at 18, 28, 37, 55, 61, 67, 73, 79 and 86). It can go when the files say it themselves.
- **The tool in the hand is `Clips.Shown`,** not the one just chosen: it changes at the event `swap`.
- **Changing the tool again:** until the event `up` the hand is on its way down or still at the hip. Another key then only brings the newest tool, after the swap at once. From `up` on the move begins again.
- **Putting the tool away** ends the move at the event `swap`. The hand has nothing to come up with, so it goes from the hip to where the body has it.
- **Whoever uses the tool has it in front of them.** In the game a new tool works from the frame in which its key is pressed. So the stinger, the grapple or a cut of the splitsaw ends the move, and so does taking hold of something with that hand. The tool then changes at once, and the hand is there after a fade.
- **A tool is held in one place, by the clip and by the code** (`BodyMotion.ToolHand`): 12 cm right of the shoulder, 24 below it and 29 ahead, turned with the view. The code had its own place, 6 cm lower and 7 further back: the tool slid there after every change, and the grapple was 3.4 cm in the chest. A test compares the code's place with the clips.
- **The left hand holds on while the tool changes** (`LeftFree`), to a part, a player or a wound. With nothing to hold it moves as the clip has it.
- **Today's 53 clips are placeholders:** the owner wants all moves made again with Cascadeur's own tools. **An approved one takes the place of its file in `assets/clips/`,** under the same name, and nothing else has to change: the build puts every file there into the mod, and a test reads each. A new name also needs a line in `reference/assets.csv`, and something in `ClipPlayer.cs` that plays it. Playing, fading and all offline tests depend on no clip's length or frames. What does, and has to be looked at with the new ones:

  | Where | What | With the new clips |
  |---|---|---|
  | `BodyClips.Known` | The events by frame of `fire_pat_out` (and of a `switch_tool` that names none: 22), and what each move keeps, by name. Only for files that don't say it themselves | Write both into the files with `glb2clip.py`, then delete `Known`. **Until then a new clip without its events silently gets the old frames** |
  | `body.stumpEase`, `body.pullEase` in `Dials.Body.cs` | 1.05 s and 1.4 s: as long as `stump_*_start` and `air_pull_start` take | The second has the new length, the first waits for the new stumps |
  | `Trunk.Leg` | 16.5 cm from the thigh's middle to a glove that pats it, as the clips have it | Measure again |
  | The numbers [below](#the-real-clips-on-the-real-suit) | Fastest turns, and which blow comes when | Run the trial again, one command |
- Writing the skeleton file for Cascadeur stays with `prototypes/player-rig/`, as the file is already made.

### Cutting (B9, B10)

- **Nothing but handing over finished arrays happens on the game's thread:** cutting, weights, closing the cut and tangents are on the second one. Then one mesh per frame.
- **Until all are ready, the old skin stays.** Then everything changes in one frame. By the prototype's times that is about 0.1 s for a hole and 0.2 to 0.4 s for a cut, to be covered by the flash, the sound and the blood. A part that the cut didn't touch keeps its mesh.
- **A hole** is a line in the space of the bone it hit, made on the resting suit: the same on every PC and in every pose. It goes right through, but **only through the limb of that bone,** because in the resting suit the arms hang beside the trunk. A shot through arm and chest is two holes. At least 5 mm in radius.
- **A cut in two** needs the plane, in the body's own space, and the pose of that moment, both sent. Which bones go with the first half can be given, or it follows from the plane. A graze, where one side would get no bone, cuts nothing.
- **Torn limbs:** `Torn` takes any of ten joints (`Wound.Tears`) and gives all pieces at once, the one with the pelvis first. Each limb gets its own lid, also where two lie in one plane.
- **A limb off, of someone who lives on** (B10b): `Wound.Across` and `Wound.Off`, [below](#a-limb-off-alive-b10b).
- **Each result is a suit again,** so it can be cut once more, and a hole in one's own leg shows in the own view. `BodyLook.Lump` says for each bone whether this piece has it (-1: no) and which of its bones hang together.
- **The caller gives a function for the body,** as a new one may be there when the cut is ready. `ready` gets null when the message says that nothing comes apart, which is so on every PC, or when the body is gone. **When cutting fails, it gets pieces all the same** ([below](#when-cutting-fails-on-a-pc)).

**Where this differs from the design of damage and death** ([Damage and death](damage-and-death.md)), sections 5 and 13. Holes at rest and halves in the pose of the moment are the same. The rest is for whoever builds B9 and B10 to settle:

| | The design | This code | For the design | For this code |
|---|---|---|---|---|
| Torn | Cut once at the start, at planes from a table | Cut when it happens, for exactly the joints on the list | No wait at all, and no work in the worst moment | Ten joints have up to 1,024 combinations. Pieces that were all cut apart can't bend together at a joint that held. Holes stay in. The blast covers the wait. *Both fit together:* make "all ten" at the start for shattering, and the rest when it happens |
| Whom a hole goes through | "one part" | One limb: trunk, head, an arm or a leg | | It is the same, said more exactly |
| What a cut sends | Plane, pose, "list of bones", 11 bodies | Which of the 53 bones | Shorter | A cut through the wrist leaves a hand, for which there is none of the 11 bodies. If the list has the 11, turn it into bones with the plane: bones of a body that is cut itself go by their side |
| A half that is held together by skin only | not mentioned | An arm and a leg left over from a cut lengthways get the same `Lump` | | Such limbs are tied to each other, stiffly (`LimpPlan.Tied`), or the skin would stretch. This is the one thing that only the suit knows: where cutting has failed, `BodyLook.Lump` has them apart. So with N6 the PC that moves the body has to say which hang together |

**The gore setting** is in the F8 menu and in the settings file. Until it has been read, ends are closed with cloth, as with gore off, so that nobody sees flesh by accident.

**An end shows the bones and organs of a human** where it was cut: [the skeleton inside a cut](skeleton-inside.md). They come a moment after the cut. Until then the end is plain, with one round bone in the middle.

**Flesh is painted by our own code** when the mod starts (`src/Core/Body/Tissues.cs`, 1024 x 512, about 150 ms on a second thread), so there is no file for it. It has a tile for each tissue, and one for the plain end. A plain dark red came before it: almost black in the dock's shade, and pale brown under a lamp, as it shone too much (run 133, 2026-12-25). With the picture alone it was still pale and dry under a lamp, like ham: on an even face the lamp's white lies over everything. So there are two more pictures, for small bumps and for how wet each part is, and the light breaks into glints with dark red between them. For that the flesh starts from a material of the suit and not from one that we find by the shader's name: the game has `HDRP/Lit` twice, and the copy found by name may lack the kind with bumps and wetness, which Unity leaves out without a word. Run 133 writes which material it was. Without such a material the ends get the colour alone.

**The gore level changes only the looks** (the owner, 2026-12-24; [the whole table](damage-and-death.md)). Every PC makes every cut, with the same pieces.

| | Full | Reduced | Off |
|---|---|---|---|
| What a cut laid open, the lining included | flesh: bone, muscle, fat and a rim of blood | plain dark, like burnt cloth | plain cloth in the suit's colour; light grey for the pink suit |
| Patched: what was open, and [the patches over it](#what-a-patch-kit-leaves-on-the-suit) | grey | grey | grey: only stumps, as there are no holes |
| Holes | yes | yes | not made: `if (Ends.Holes(Ends.Level)) Cuts.Hole(...)` |

- **`Ends.Level`** holds the player's own setting. When it changes: `Repaint()` on every body and piece, and `Arms.Repaint()`. Holes that are there stay, as open tubes lined with cloth. One that wasn't made, as gore was off, comes only when that body is made anew.
- `Ends.Of` decides and has a test; `BodyCuts.End` makes the material. The colours of burnt cloth and of the grey are guesses, nobody has seen them in the game.

#### What a patch kit leaves on the suit

The owner, 2026-12-25: each hole gets a grey patch stuck over it on both ends, so that no opening is left to see, and a stump gets a clear grey cap. `SuitPatch.Make` ([`src/Core/Body/SuitPatch.cs`](../../src/Core/Body/SuitPatch.cs)) makes both on the resting suit, on the second thread, in turn with the cuts. So what is still to be cut when the kit is used is cut first. A wound that is only shown after its kit is closed right behind it.

- **It is a part of the suit like any other** (`SuitPart.Patch`, with `ShapePart.Grey` for its material). It follows the bones that the cloth under it follows. A later cut goes through it, a new hole at the same place too, and a dead body and its pieces keep it without being told.
- **Over a hole:** 24 lines around the hole's edge, along the beam, feel for the suit. The patch lies there 3 mm out, goes 1.2 cm further than the edge, and is stretched over the hole like a drum. The hole at the side of a limb is a notch, open along its whole way: there the two patches hang together. Where a plate or a pad covers the cloth, both get one, as one's own view leaves out the plates. The pack stands off the back, so a slanted beam can leave it below or beside: that opening gets a patch as well.
- **Over a stump:** a cup that goes 3 cm up the limb. The game's own arms get the same cup. They never show holes, so they need no patches.
- **What isn't there gets nothing:** a hole that wasn't made, as gore was off, and one that went with its limb. When a patch can't be made, the hole stays open with grey walls, and the log says so.

**Who calls it** ([`Wounds.cs`](../../src/Players/Wounds.cs)):

| | For | Until there is a message |
|---|---|---|
| `Hole`, `Limb` | somebody who lives on. `Limb` also cuts the own arms and makes a body of what came off | nothing calls them but the test. The numbers are those of `Wound.Seen` and `Wound.Across` |
| `Dies` | the figure goes limp, cut in two by a splitsaw or with a stinger's hole in the head. The others aren't shown again until `NewLife`, and this player looks out of the body until then. It says false when there can't be a body | the damage lane calls it. Without it the game's own death still leaves a body, uncut |
| `Patched`, `NewLife` | a patch kit; a new spare | `NewLife` is called for this player by the game itself, but not in Free Play |
| `Dead.Hole`, `Off`, `InTwo` | the dead | this player's own cutter, by [the damage design's rules](damage-and-death.md#a-dead-body-is-hit-again): at most 6 holes and 3 cuts for each body. Through trunk or head it goes along the whole plane, otherwise each arm and leg comes off across |

The game's own search for what a beam hits leaves bodies out, so `Struck.cs` looks for itself, with the shapes of the limp body: within 60% of a shape's radius counts as through. **What the player aims at is what is hit:** the beams come out of the tool, half a metre beside the eyes, so aimed at something far behind a body they went by beside it (run 133, 2026-12-25). Now the stinger's beam ends in whoever is in its way, dead or alive, and the part behind them isn't burnt. The splitsaw's beams swing over the whole line on the screen, at that body's distance, also when there is no part of the ship in reach (`OwnCutter` in `src/Beams.cs`). For that there is `LimpPlan.Lines`: the shapes, and lines through belly, neck, shoulders and hips. Those are covered by the thick shapes beside them when something touches them, but a beam would go through there without a trace. A figure that stands has the same lines, so the damage lane can use them for the living.

**One swing cuts each body once, and only bodies that lay there when it began** (`Swath` in `Struck.cs`). `Hitting.cs` follows the swing through the living and `Wounds.cs` through the dead. When it kills somebody, their body comes a moment later, while the beam may still be on its way across them, and the rest of the swing cut that body again. That was found by reading, after the owner had seen thin slices left over (2026-12-25). The same went for a limb that it had just taken off. It only happened with another body or a limb in the ship, as `Wounds.cs` doesn't follow a swing otherwise. A body in several pieces is cut at the piece that the beam gets to first. The log says how far into the swing a body came or was cut.

#### What is under the crosshair

`UnderAim.Stinger` says on whom this player's stinger is, living or dead, and on which spot; `UnderAim.First` says it for any other line. The beam, the heat, the hole and [the reticle](sound-and-ui.md#the-reticle-on-a-player) take it from there, so that none of them says something else than the others. The owner, 2026-12-25: the beam didn't seem to sit on the model of whom it hits. It ended at the middle line of a limp body's shape, up to 20 cm inside the chest.

- **What one sees being hit is hit.** The line from the eyes is tested against the triangles of the suit as it stands on this screen, and ends on the first one that is drawn. So the rim of an arm counts as much as its middle, and a beam goes through a hole. Only the splitsaw still goes by the shapes and their inner 60%.
- **The suit bends on the graphics card,** so nobody has its 125,000 triangles as they stand. They lie in runs of 512, in each of those are 8 of 64, and in those 8 of 8. Each run knows its bones, how much each of them moves it and how far it reaches. That gives a ball around it for any pose, and only where the line goes through all three balls are the 8 triangles bent here as well. The run that it ended on in the last frame goes first, so nothing behind that is looked at.
- **Once in a frame, late:** when the camera and everybody are where they will be seen. Whoever asks before that gets the answer of the last frame.
- **The spot is a place on the resting suit,** as its bone sees it. So it is the same on every PC, and `UnderAim.Place` says where it is on a body that stands in another way there. For the message it is a place on a bone like before, and the host has nothing new to check. The hole is made there too (`PlayerBody.Enters`): each PC looks for the surface along the claimed beam, on the resting suit. Where the beam comes out nobody says, so that end is still by the shapes.
- **When the suit isn't ready yet, or couldn't be cut,** it goes by the shapes, and the spot is on the shape's skin. Getting a suit ready takes some milliseconds on another thread, once for all whole suits and once for each wounded one. Until then a body that got a hole is met by the suit it had before, so the beam's end doesn't jump.
- **What isn't part of the suit isn't met:** the tool in their hand, the jets, stickers.
- **What it costs** is in the log's list of times as "what is under the crosshair", in every frame with the stinger in hand and somebody within 1.6 m of the line, and for each one who is there. Run 180 measured 0.2 to 0.5 ms for one player, usually 0.3, with about 800 triangles held against the line (26 December 2026). It had been 2.4 to 6.0 ms, usually 4.3, half a frame: only the runs of 64 were there then, and each counted as wide as its bones disagree, up to 10 cm at a bent hip. The offline test counts the triangles, as a time says little on a PC that does something else as well.

**Blood and sounds listen to `Wounds.Told` and `Wounds.Closed`.** They are told at the moment of the wound, at every gore level, also of a hole that isn't shown: what it is, on which bone, where in that bone's space, and which way is out. When a listener fails, the wounds and the other listeners go on without it.

**Where a wound is later, `Wounds.Where` says,** and whoever draws there asks it in every frame. A later cut can put the wound on another piece, and so can a hand: the piece that is held goes on as the old body. A bone goes with its middle and not with its joint, so looking at the joints gives the wrong half for a cut at a spine bone's lower end. When a cut in two goes through an arm or a leg, the other half has the shorter end of that limb without its bone. Its skin goes along with the next bone there, and a hole in it does the same (`BodyPiece.Keeps`): `Where` gives a `WoundPlace`, whose `Point` and `Way` turn the wound's place and direction into the world on whichever bone it is. On the player's own arm it gives the own body's bone, while they see the game's arm: the place can be a little beside the stump in view.

**A cut that only grazes a body doesn't count** as one of its three.

**A loose limb** isn't one of the eight. At most eight of them stay. When its owner dies in the same life it belongs to that body, and goes with it.

### When cutting fails on a PC

Every piece has to be there on every PC, as players hold and throw them. So what a piece is doesn't depend on the suit:

- **`BodyPiece`** works out from the message which bones each piece has, how much of an upper or lower arm or leg (`From`, `To`: 0 to 1 of its length), and where it ends. It gives the same bones to the same pieces as cutting does, in the same order. Of a limb that a cut in two goes through, the half without the bone knows how much of it is there, and which bone its skin goes along with: that is asked of the same code as in cutting (`Wound.Kin`). `BodyLook.Is` has it, for each piece, cut or not. **B7 can make the shapes to touch from it at once,** without waiting for a mesh.
- **If cutting the suit fails,** the piece shows the suit as it was, with everything it doesn't have drawn in to its end. An arm or a leg cut in the middle of a bone is pressed together to the right length. So it ends in the right place, closed, as a short point in the suit's own colours, at every gore level: there is no flesh to see. No mesh is made for that, only the list of bones differs.
- **Limbs that don't hang together** are shown one by one, each closed by itself. That costs one more suit to draw for each.
- **It counts as a failure too** when a cut suit has other bones than the message says.
- **Once a piece stands in, its next cuts do too.** A hole isn't shown on it: nobody can touch one.
- **The own arms** are hidden as before when they can't be cut.
- **To see it:** `Cuts.Fails = true` makes every cut fail.

### A limb off, alive (B10b)

[D20](damage-and-death.md#d20-limb-off) wants an arm or a leg of a living player off at any place. The older cuts couldn't do that: `Torn` knows only ten joints, and `InTwo` cuts the pose of the moment, through everything in its way, and gives each bone to one side.

**How it is cut**

- **On the resting suit, and only that limb.** So every PC gets the same stump, whatever pose it shows, and holes stay in.
- **The bone that is cut is in both pieces.** With a cut through the upper arm, the skin above and below goes on following the upper arm. Nothing changes its place in the picture, the loose arm still bends at the elbow, and the stump can be cut again further up. (For two halves of a dead body each bone still has one side.)
- **The plane goes across.** `Across` makes it from the saw's plane, once, on the shooter's PC. Up to 45° it stays as the saw went. Steeper or lengthways, it becomes 45° at the place nearest to the body. It gets straighter towards the shoulder and the hip, or it would run into the trunk or the other leg, and wherever else it would reach skin of the next bone: a slanted cut through the foot meets the shin. For that it looks once through the suit's points. The lowest 5 cm of the shin and the ankle take the whole foot, through fingers half the hand comes off.
- **Where cloth goes on from the arm to the ribs,** as above the armpit, it can't be parted in the plane. It is parted where it follows the arm and the trunk the same, and from those edges a wall of flesh goes straight to the lid, which lies in the saw's plane wherever the edges are. The suit has large triangles there, so the edge folds over itself and no flat lid fits it everywhere. That is why the cloth within 8 cm of it also has a lining of flesh on its inside: whoever looks in through a gap sees flesh. Torn limbs get the same. The lining is marked (`BodyShape.Inner`): a later cut closes nothing for it and drops the bits of it that it goes through, and the own view leaves it out.
- **Cloth under a pad is drawn again** where that pad went with the other piece, like the strap around the armpit that stays with the body.
- **Too near is deadly:** `Across` says no within 8 cm of the shoulder joint, 10 cm of the hip joint, and for trunk and head. Then it is D1. The two numbers are `Wound.AtShoulder` and `AtHip`.
- **`Off` refuses** what `Across` would never have made: a plane beside the bone or along it, a limb that is gone, a finger, numbers that aren't numbers. `Stump` asks the same, but not whether the limb is still there. So call it first, and a bad message does nothing.

**The calls**

```csharp
// The shooter's PC, for each limb that the sweep went through. bone: of the shape that was hit. at: the place nearest to the body that the beam got to; plane: the normal of its sweep. Both in the world, from the figure as shown here.
Wound.Seen(body.Motion, bone, at, plane, out var reached, out var normal);
if (!Wound.Across(kit.Body, kit.Look.Shape, ref bone, reached, ref normal, out var away)) { /* deadly: D1 */ } else { /* Claim hit, "limb": bone, normal, away */ }

// Every PC, when Wound comes in. number: the wound's own, counted up within a life.
if (!Wound.Stump(kit.Body, bone, normal, away, out var from)) return;         // no such cut. from: where air and blood come from, in the bone's space, along normal. From the loose limb: against it
BodyOf(victim).Lose(bone, from, normal, number);                              // at once: no grips and no tool on that side, and the other hand goes to the stump until Patch
Cuts.Off(() => BodyOf(victim), bone, normal, away, number, loose =>
{
    var now = BodyOf(victim);                                                 // asked again: it may have been made anew meanwhile
    if (loose != null && now != null) MakeLimb(loose, now.Pose(), now.Motion.Place, now.Motion.Turned).Patch(patched);   // patched: the victim's last number, or its older wounds are red again
});
if (victim == me) Arms.Off(grab, me, bone, normal, away, number);             // the game's own arms. Arms.Update() in every frame, Arms.End() with each new life and when the ship goes

// Patched
var closes = body.Opened(last); body.Patch(last);                             // grey at once, for holes too: give them their number as well. Opened comes first: after Patch nothing is open
if (closes.Count > 0) Cuts.Close(() => BodyOf(victim), closes, last);         // and then what goes over it
if (victim == me) Arms.Patch(last);
```

- **`MakeLimb`** is a `new PlayerBody(kit, loose, ...)`, shown once with `Show(joints, place, turned)` in the pose of that moment, then given its joints as in B7. **B7 has to know** that a piece can begin in the middle of a bone: `Lump` says which bones it has, and the shape of the cut bone only reaches from the plane outward. For the stump it reaches from the joint to the plane.
- **A body that is made anew has no wounds:** after `Own.End()`, for a joiner, for the dead body. Put the player's wounds into `Cuts` again in their order, and call `Lose` (with `from`, `normal` and `number`), and then `Opened`, `Patch` and `Cuts.Close`. A dead body made from the look (`body.Look`) has the wounds and the patches already and only needs `Patch`.
- **A blast that takes a limb:** the joint's own bone, `reached` nothing (the joint itself), `normal` along the bone. At shoulder and hip it answers no, as it should: deadly.
- **All of this runs at every gore level,** the hand on the stump as well. Nothing here asks for the level, only the material of the ends does ([above](#cutting-b9-b10)).
- **For oneself, when the own arms can't be cut,** all of that arm is hidden, by itself. `Arms.Hide(grab, bone)` does the same for an arm of which nobody knows where it was cut.
- **Clips** need nothing: a bone without skin moves unseen, and without the right arm no tool is switched or held ready. A push off a wall with a missing leg has to choose the other one itself.
- **Size of a message:** bone 1 byte, normal 6, away 2: 9 bytes for the plane.

#### The hand on a stump

This is for the stump clips, which only play when [the code](#a-stump-held-by-the-code-alone) can't do it. The rule is [the animation page's](animation.md#a-hand-on-a-stump). The clip brings the hurt limb within reach, code leads the other hand to it, in every frame anew.

- **Where:** the point that `Wound.Stump` gives, so a slanted cut is met in its middle. The palm lies flat on it, 3.6 cm off, facing back along the cut's normal. The fingers point away from the elbow's spot.
- **The elbow** heads for a spot in front of the chest, for a leg out to the side. Elsewhere it hangs down, and then the forearm would go through the belly.
- **Which hand:** the left one for the right arm and for both legs, the right one for the left arm.
- **Not** when that hand holds a part or a tool, when it is lost as well, or when the clip isn't there. **So with a tool in the right hand nobody holds the left arm's stump:** the clip plays, the hand stays on the tool.
- **It ends** with the patch kit: a wound with a number up to the one in `Patch` is closed.

**Compared with the animation session's:** this rule and `led()` in `stump.py`, both written out in Python, give the same wrist, fingers, palm, thumb and elbow in 2,000 random poses. Whether the arm reaches every cut on the real suit is known only from `stump.py`: all but the lowest 10 cm of the right shin, 1 to 6 cm short. Code leans for a leg, which should cover that. Not on the own body.

**What the design wants and isn't written** ([Damage and death](damage-and-death.md), for B7 and B10):

- **The shapes to touch.** `BodyPiece` has the bones and lengths for them, nothing makes the shapes yet. If even a stand-in can't be shown, those shapes are to be seen themselves, plain, in the suit's colour.

**What it still needs, outside this code:** the sweep's test on the shooter's PC (which limb, how near to the body: `at`); everything about tools and hands in D20; the loose limb's joints (B7); the finished clips for the stumps; the blood and air (B11).

**What isn't sure**

- **Near a joint the stump's edge can jump by a few cm** when the limb comes off, if that joint is bent. The skin there followed two bones, and now follows one. In the middle of a bone nothing moves. The flash should cover it.
- **The own arms.** Never tried: whether the game puts its own mesh back when it changes something about them, and whether the bones carry over exactly. If it fails, the log says so and the whole arm is hidden.
- **The pads.** A stiff pad across the cut is cut as well. One that hangs on the shoulder or the chest stays whole and may stand out over a short stump.
- **The thickness** that the slant near the top is reckoned with (7 cm for an arm, 10 for a leg) is a guess for this suit. In the bench's pictures the crotch and the trunk's side of the armpit stay whole, at 14 cm from the hip and 9 cm from the shoulder.
- **The loose arm's edge at the armpit is jagged,** with teeth of flesh up to about 10 cm long, when it was cut within 20 cm of the shoulder. Nothing stands open, and it looks torn more than sawn. Smoother would need more triangles in the cloth there.

#### A hand on another player

`Grasping.cs` knows who holds whom, and which spot of the suit. How the hand lies there is each PC's own matter: it is looks, and no message says it. At first the wrist stopped 9 cm before the spot and the hand hung on from there, so the fingers were in the chest box and came out at its side.

- **The palm lies flat on the suit,** at the spot or up to 6 cm beside it, wherever hand, wrist and elbow fit best. The search tries about 2,400 ways on the map of the suit and takes the best: nothing of the arm in either body, no wrist bent by much more than 60°, no elbow above the shoulder.
- **The heel of the hand may come up** by 14 or 28° from the knuckles, with the fingers bent back on the suit, as nobody's wrist bends by 90°. The thumb is lifted out of the suit.
- **The fingers grip where they can** (the owner, 2026-12-26): across an arm or a leg, or over the edge of the chest plate, up to 12 cm beside the spot. A sleeve is 9 cm thick from its middle, so no hand closes round it: the fingers curve along it. Such a place counts as 8 points better, but only while nothing of the hand is in the suit and the fingertips are free there, or the grip would pay for going in. The knuckle and the middle joint bend each for themselves, the last joint goes along with the middle one, and of all the ways that stay out of the suit a finger takes the one that lies on it best. The thumb closes from the other side.
- **Where there is nothing to grip the hand stays flat:** on the pack, the helmet, the belly and in the middle of the chest. A single bent finger on the trunk looks like a claw, so that one stays flat too. A finger that is clear nowhere stays at most half bent: a fist would only go in somewhere else.
- **No palm over nothing.** Air under the knuckles counts against a place, also when the suit is near at the side, as beside the edge of the chest plate.
- **A limb that has been cut off counts no more:** no hand lies on it or beyond the cut, and one that did looks for another place.
- **The holder leans towards what is far away,** and a lean turns the shoulder. `BodyMotion.Reaching` says how they will stand with the hand there, with the code that then does it, so the search fits what is seen.
- **It stays there while both move.** Every 0.7 s it looks whether it still fits. Only when it has become a lot worse, or is 3 cm deeper in one of the two, and there is something clearly better the hand goes over, at the pace of any other hand. A hold begins at arm's length and draws them together, so it looks once more when they have come to rest. A hand that found only a place beside the spot, as the arm was stretched out, goes over to the spot then if that is any better. In run 225 it had stayed on the side of the chest plate, 12 cm away. When the held one turns away the hand comes round to the near side, or lies on whatever is in between.
- **On a hand or a foot** it is the wrist or the ankle. **Two hands** lie beside each other.
- **Too far away for that** (about 1 m from the eyes to the spot, for a moment before the hold has drawn them to 0.8 m): the arm stretches out and the fingertips end at the spot. The same when the held one can't bend here, when the suit has no map, when a search went wrong (then for as long as that figure is there, with a line in the log), and until the search has an answer.
- **Time:** a search takes 4 to 22 ms on the bench, at the flank 57, and that is more than a frame. So it runs on another thread, on a copy of both bodies (`BodyMotion.Twin`), and the hand reaches for the spot meanwhile. When both hands come at once, the second one looks after the first, to lie beside it. The first search of all takes 74 ms and is made beforehand. What is left for the game's own thread is a line of run 225, which has not been played with it yet. Tests: `build.ps1 -Test clasps`.

How deep the hand is in the real suit, by the bench, and in brackets how deep the flat one was and the first one of all: chest 0.1 cm (0.3, 3.5), chest from close up 0 (0, 3.7), belly 0 (0, 0.9), flank 1.2 (2.1, 6.3), upper arm 0.1 (0.5, 2.1), forearm 1.1 (1.8, 6.4), thigh 0.2 (0, 7.3), shin 0.7 (1.0, 2.2), pack 1.0 (1.0, 8.1), helmet 0 (0, 3.1), and with the held one turned away 0.5 (0.5, 4.3). No forearm is deeper than 0.1. A single fingertip can be up to 1.9 deep: a thumb in the glove of the arm that is held.

#### Palms and fingertips that stay on the suit (not built)

A clip lays a hand on the chest while the body stands as in the clip. In the game legs, hips and spine are moved by code as well, and then the hand floats or sinks in. What a solver that puts it back would need, and what is there:

| It needs | State |
|---|---|
| **Which hand touches what, and from when to when.** Best said by the clip, as an event: hand, bone of the body, spot | The format has events with a name and a time, so `touch.left.chest` fits in. Nobody writes them yet |
| **The spot on the suit as it stands now.** The spot is a point on the resting suit with its four bones and weights; moved like the skin, it is right in every pose | `Bend` does this for the whole suit. For one spot it is four bones to add up |
| **The palm:** a point and the way it faces | In the hand's axes, right hand: 8.5 cm along the arm, 4.6 cm below, 2 cm ahead, facing down and 6° back. **The rule for a stump has 3.6 cm** (`Press`, and `PRESS` in `stump.py`), so there the hand sinks in by 1 cm. Both change when the stump clips are made again |
| **Each finger as a hinge:** joints and tip in one plane, already a little bent | In `Glove`. The thumb's root needs two directions, and the knuckles a little to the side |
| **How far a finger may bend,** and the pad under its tip | Missing: a few numbers for each finger |
| **The skin around the spot,** for the fingers to lie on | Missing. A patch of some 50 points around it, found once while loading, would do |

The order would be: arm (`Joints.Reach`, as for a stump), then the wrist until the palm lies flat, then each finger alone, bending in its plane until its pad meets the patch. Fingers never move the palm. No more bones are needed for it.

### A hole, alive

The owner, 2026-12-25: a hole can be anywhere, so the mod's code works out how the player reacts ([the rule](../animation-pipeline.md#what-the-mods-code-works-out)). The owner saw the films and said yes on 30 December 2026. `Wounds.Hole` tells the body of every new hole (`PlayerBody.Flinches`), and its numbers are in F8 > Values. The dead don't do it. Each PC works it out from the hole's own message, so there is nothing new to send.

- **A hole in the front of the belly has [a move of its own](#a-hole-in-the-front-of-the-belly).** What follows is for all the others.
- **The acting is the owner's six approved poses,** made for a hole in the belly before it had that move, in one file, `hit_belly_poses.clip`: 0.27, 0.93, 1.93, 3.33, 4.73 and 6.33 s after the hit. Between them the body goes on a curve that never stops, and after 7.7 s all of it is over. It goes over whatever plays.
- **From another side the same bend goes another way:** over the hole in front, 80% of it at the side, and half of it backwards for the back. High in the chest it is less, and further up in the spine. The legs swing to the side that he bends to. **Hit in the back he arches with his legs nearly straight,** and then they float forward, about half as far as from the front. With the shins folded back behind him two strangers saw somebody who kneels in the air. The chest also turns by 18° towards the hand that goes round to his ribs.
- **He is never quite still while he holds the wound:** he breathes, once in 2.4 s and no breath as deep as the last, with the chest opening by up to 5° and the shoulders rising with it. **The hands breathe along** (`Flinch.Eases`): the palm comes up by up to 4 mm, the elbow goes out a little, and each finger lets go by up to 5° and presses again in its own time. All of it only away from the suit, so nothing sinks in deeper. Before, a hand on the chest moved by 0.01 cm in three seconds, and in all ten films the strangers called the hands frozen. The legs drift by 3 to 5° to either side, each in its own time, the knee behind the hip and the foot behind the knee. A leg that was hit does a third of that, as a hand lies on it. Without it the hold looked frozen to somebody who hadn't been told what it was.
- **The jerk** is over in a third of a second. What was hit gives way with the beam by about 6°, and the shoulders stay behind.
- **A leg that was hit** is drawn up. For a shin he folds over further, looks down at it and pulls it higher, or the hand would only get as far as the knee: with the palm flat on top of it he seemed to rest there. **An arm that was hit** comes forward, with both shoulders: without them the other hand doesn't get round the chest plate, which stands out 25 cm. With a tool in the right hand none comes, so the shoulders stay back.
- **The head** hangs by up to 25° for 2.5 s, only on the others, and comes up as soon as the player looks around. Thrusters take back two thirds of what hips and legs do.
- **A second hole** takes over in 0.4 s from wherever the body is.

**The hands.** When the hit lands, `Presses.Find` tries some 4,000 ways to lay a palm on the outermost layer: up to 18 cm around the hole, in 16 directions of the fingers, with 11 ways to hold the elbow. What counts against one is a hand or forearm in the suit, also a forearm in its own upper arm, the way from the hole, a bent wrist, and an elbow that is up at the shoulder or behind the back. A forearm in the suit counts most: rather than that, the elbow goes outward. How thick the sleeve is on the whole, the suit's map says (`Girth.Sleeve`), and 1.2 cm in the cloth count for nothing. It stays 13 to 15 cm from a hole in the belly, high in the chest or in the thigh, as the folded body leaves no room for the sleeves, and 6 cm from one in the upper arm (from the hole to the middle of the palm). What is more than 2.5 cm in the suit counts for nothing, however near the hole it is. The best 120 are tried again, up to 1,500 while none fits, at nine moments that the hand stays for, now with the sleeve's true outline all the way round (`Girth.Sleeved`): at the elbow's pad and the cuff it is 2 cm thicker on one side. A hand that holds the other arm is judged without that, or its elbow goes up to the chin and the arms pass through each other on the way. That takes 30 to 340 ms on the bench, and 320 to 750 where nothing fits, so it belongs on another thread. Then the fingers close until they touch.

**A hole in the side is out of reach.** All 7,000 ways to lay the left hand on one there were tried, and none fits: the elbow would have to bend so far that the forearm is in the upper arm, in this suit. So the hand lies on the belly beside it, 24 cm from the hole. For a hole in the back it lies on the ribs below the arm.

- The nearer hand has the hole. The other one joins it only in front of the trunk and only where it looks natural, so not high in the chest.
- A hand with a tool in it, a lost one, and one that holds on to something don't come. Nobody reaches the middle of the own back, so there the hand goes round the side. Where neither hand gets to a hole in the side, as when the hand there has a tool in it, the free one lies flat on the belly, as near to the hole as it lies well (`Nearest`): bent to that side the arm would be 6 to 13 cm in the suit any further round. For a shin he pulls the knee up to his chest and holds the leg from the outside, right below the knee, 19 cm from a hole halfway down. The hand never gets to the hole itself. For a foot he holds the thigh or the knee, and for a hand the wrist.
- **On its way** a hand goes round trunk and thighs, and when it holds an arm, round that arm. While it lets go it still follows the hole, or the body would straighten up into it. Its arm begins and ends further forward than the clip has it, by up to 40° while he is bent (`Flinch.Clears`): hanging as in the clip, the forearm went through the belly on its way. That ends within 0.3 s when a clip takes the hand, for a tool or for a fire. For the same reason a hand on an arm leaves after 4.7 s already, before he straightens up. It turns as its forearm sees it, never the long way round, and all that pushes it aside comes and goes little by little. So a second hole can come at any moment without a jump: no joint turns faster than 25° in 1/30 s, or 32 for a hand that has to cross the whole chest.
- **A hole in the hand** is the weakest case: the hand that was hit sinks up to 4.8 cm into the arm that holds it.
- **The arm with a tool doesn't press on a hole in the right side.** It lies there already: pressing would bring it 2 cm nearer at most, tried for 16 holes. A right forearm that was hit with a tool in the hand gets no other hand, as none reaches it.

On the real suit, in every frame of the nine films: while the hands lie still, from 1.4 to 4.6 s after the hit, no hand is deeper in the suit than 2.6 cm (the thumb, films 4 and 5; next are 2.4 for the fingers of one hand on the other, film 1) and no forearm deeper than 0.5. On the way there and back it is 2.9 for a thumb (films 1 and 5) and 1.5 for a forearm (film 9). Those are the ways to the nearest triangle, which can be a strap. Straight outwards by the suit's map, and against how the clip has it, which is about half as much again, a hand is up to 5.3 cm in (film 4, flat on the belly) and otherwise 4.1 or less, and a forearm 3.9 (film 6). The arm with a tool touches nothing. An upper arm is up to 12.4 cm deeper in the side of the trunk than the clip has it at its start, and 14.1 when it reaches across the chest (film 7). It moves by 5.1 when nothing happens. A glove that lies on the suit may press 2 to 4 ([the animation page](animation.md)). In films 8 and 9 the elbow swings by 15 and 24.5° in 1/30 s as the hand reaches the leg, 0.6 and 0.9 s after the hit. To a shin the hand takes a quarter longer for that (`Press.Takes`), as the knee comes to meet it. (Measured on 30 December, with the floating idle of the day before. That holds the arms higher.)

### A hole in the front of the belly

The owner, 31 December 2026: the new stomach hit is in, "it is refined enough for now". It is one whole move of 4 s, `hit_stomach.clip`, drafted with Kimodo and finished in Cascadeur: he folds, both palms press on his stomach, he lets go with one hand after the other and straightens up. `StomachHit` reads it and `Flinch` plays it in the place of the six poses. Nothing is sent for it: each PC finds the same from the hole's own message.

- **Which holes get it:** one in the trunk that is no more than 12 cm from a hand, once he is folded (`StomachHit.Near`). It counts from the line of that hand, from the middle of the palm to the end of the middle finger. On the suit that is nearly all of the soft front of the belly, from the crease under the belt up to the lower edge of the chest plate: 94%, worked out from the joints. Further away it no longer looks as if he held it. A hand that doesn't come doesn't count, so with a tool in the right hand it has to be near the left one. That is 55% of the same front, worked out too, and in the middle up to 12 cm above the hips. Every other hole goes on as above.
- **Trunk, shoulders and head go as in the clip.** The head does so only for the others and until the player looks around, as with any hole. **The legs are left to whatever plays:** in the clip they are the idle's.
- **Each hand is where the clip's hips see it** (`Bones.Pelvis`). While they press, the palms move by 1 cm there and by 10 cm as the chest sees them. So they stay on the belly when he looks around or a thruster fires. There is no search.
- **Each follows the clip until it lets go of the belly,** the right one at 2.9 s and the left one at 3.1. From there it goes straight to where it floats, in 0.75 s. In the clip both go on to hang beside him, the left one nearly 3 cm into the pouch, and in the game they would have to come up from there.
- **All fingers lie flat, and each hand lies as it would alone** (the owner's wish, and their yes to these hands, 1 January 2027). So nothing changes for one hand when the other has a tool, or is gone. In the first version two fingers of the left one lay on the right one, and stood in the air without it.
- **They come in 0.35 s,** as the clip begins with both hands in front of him. Nothing is in their way then, so they come straight and aren't kept clear of trunk and thighs as on any other way (`Press.Straight`). One that is just at another hole takes 0.75 s, and one that comes from a leg 1.2 s, or its elbow would snap. A hand that comes from somewhere else goes straight to where it will lie, and not after the clip's hand: that one comes from well in front of him, and would push it aside on its way.
- **Known, and left as it is:** hit in the belly 2 s after a shot in the upper arm, the free hand crosses the shot arm's forearm, as that comes down to the belly too. The hand is up to 5 cm in it, for 0.1 s.
- **For a tool the right hand goes round the thigh.** The tool is behind the hip, and the legs stay where they are while he is folded over them. So with the arm as far forward as on the belly the hand went through the thigh, 9 cm deep and for half a second. With the arm as the tool change has it, it would do so a second later. Now the arm goes up to 35° further out while that clip plays, as far as he is folded (`Flinch.Passes`). On the suit, with a tool 1.2, 1.6 and 2.4 s after the hit, the hand is nowhere more than 1.6 cm in anything now. Without this it is 9 and 11 cm in the thigh after 1.2 and 1.6 s. It turns by 20.6° in 1/30 s at most, with this and without. In the six poses the thighs are out of the way, and the arm goes as the clip has it. The left hand stays on the belly.
- **The jerk stays:** it is over before he has folded, and marks the moment of the hit. **The breathing is left out.** It would lift the palms off the belly, and the clip has a life of its own.
- **Hit there again** while it plays, he goes on from where both hands lie on him, and doesn't straighten up in between. Any other hole, or a limb that comes off, takes over as always.
- **Without the clip** the six poses play, and a hand is looked for.
- **Measured on the suit,** in every frame, as the code plays it (2 January 2027). While the hands lie there, none is more than 11 mm deeper in the suit than in the clip. The fastest joint turns by 12.2° in 1/30 s, and that changes by 6.8° at most. Hit at another moment of the idle it is 12.5 and 6.9. The fingertips of the left hand are at most 5.8 cm apart, and of the right one 4.2.

  | Deepest in the suit, cm | First version | Hands apart, elbow close | As it is now | The clip itself |
  |---|---|---|---|---|
  | Right hand | 1.5 | 1.6 | 1.6 | 1.6 |
  | Left hand, with the glove's cuff | 2.6 | 3.4 | 3.6 | 3.6 |
  | Right forearm | 2.1 | 0.9 | 0.9 | 2.7, before the hit |
  | Left forearm | 3.4 | **6.2** | 3.8 | 3.6 |

- **The left forearm is deepest as he begins to let go,** 2.8 s after the hit. At eight moments before that it is 2.3 to 3.3 cm in, just above the wrist. The left hand is deepest at the glove's cuff behind the wrist, and not at the palm, as it was with the first version. Of its fingers the thumb is 2.2 cm in, and the others 1.3 or less.
- **Why the left elbow stands out:** with the hands further apart it had come 10 cm nearer to him and 10 cm further back. Since 2 January 2027 it is again within 4 cm of where the first version had it.
- **Why a hand from rest comes straight:** with the elbow close to him it came with a jerk. Its turn in 1/30 s changed by 24.1° from one moment to the next, 0.28 s after the hit, and our limit is 14. The clip is smooth there. The code kept the forearm clear of the trunk on its way and let it go again as the hand arrived, all within 0.1 s, which pushed the hand 5 cm aside. With the elbow out it would still be 17 to 22°, worked out from the joints. Measured without that, no joint changes by more than 6.9°.

### A stump, held by the code alone

The owner, 2026-12-27: the mod's code holds the stump of an arm or a leg, wherever the cut is ([the rule](../animation-pipeline.md#what-the-mods-code-works-out)). The owner saw the films and said yes on 30 December 2026. It takes the place of the clips `stump_arm_*` and `stump_leg_*` and of [the rule that lays the hand on it](#the-hand-on-a-stump). Those only play when the six poses or the suit's map (`Girth`) can't be had.

- **The body** does what it does for a hole in that limb, and bends further over it. It stays there: the clock of the reaction swings slowly between two of the approved poses, there and back in about 10 s, while he breathes and the legs drift. When a kit has closed the stump, the clock goes on, the hand leaves after about a second, and 4 s later it is all over. As for a hole, that arm begins and ends up to 40° further forward than the clip has it (`Flinch.Clears`), and what is left of an arm too, once it is let go. Without it the forearm went through the belly, as he is still bent then.
- **The limb comes to the hand.** An arm goes in front of the chest, near the other shoulder. A leg is drawn up and turned until its end is within reach. `Presses.Hold` tries some 40 ways for an arm and 100 for a leg, on the suit's map without what is gone (`Girth.Without`), and takes the best six to the second step.
- **The hand** lies flat on the end, with its fingers over the edge. Where no palm fits there, it holds the limb 5.5 cm above the cut. Nobody gets at the end of a shin in this suit without folding up, so there the hand holds the thigh above the knee, and for a thigh that is off near the hip, on the far side, it presses on the groin. Where an arm is off so near the shoulder that nothing of it can be held, the palm lies on the chest in front of that shoulder (`StumpHold.Beside`), so no cut leaves the free hand without a place. It is the same search as for a hole, and what is deeper than 2.5 cm in the suit counts for nothing. The hand is moved after the arm that it holds, or it would lie where that arm was a moment ago. On its way there and back it keeps some 10 cm away from the limb, so that the fingers don't go through what they were round.
- **Which hand:** as in the clips, the left one for the right arm and for both legs, the right one for the left arm. With a tool in the right hand it stays on the tool. Then the limb is held up all the same, and the body bends over it, but the shoulders stay back and it bends straight ahead: bent to that side, the arm with the tool would be 6 cm in the belly.
- **To the right leg the left hand has to cross over,** so the chest turns to it by 26°, which brings that shoulder forward. Without that, or turned by only 10°, the forearm would go through the belly, and no place is found.
- **The last limb that came off** is the one that he holds. A hole that comes meanwhile gives him its jolt, and the hand stays where it is.
- **A push** takes back most of what the hips and the other leg do. The leg that is held stays up.

On the real suit, in every frame of nine films and of 48 cuts all along both arms and legs, straight and slanted by 45°: each cut gets a hand, 11 of them on the end itself, the others on the limb above it or on the chest. Lying still a hand is 3.9 cm deep at the most (the fingers in the own knee, at one cut of the shin) and otherwise 3.3 or less. On the way there and back it is 4 cm. From the middle of the palm to the end it is 0 to 2.5 cm on the end, 12 to 21 for an upper arm, 9 to 19 for the right thigh, 13 to 24 for the left one, 13 to 27 for the right shin and 24 to 30 for the left one. With a tool in the right hand its forearm touches nothing while he bends over the other arm. Straight outwards by the suit's map, against how the clip has it, a forearm is 3.8 cm in at the most, and an upper arm is up to 14.4 deeper in the side of the trunk, where it moves by 5.1 when nothing happens. On the way there no joint turns faster than 25° in 1/30 s, and on the way back 26, once (the right shin, with a tool). For that the hand takes longer to a stump than to a hole: a quarter to an arm, 40% to a leg (`ArmTakes`, `LegTakes`), as they come to meet it. With the idle of 29 December, which holds the arms higher, the elbow would have snapped open by 33. The search takes 40 to 330 ms, so it belongs on another thread.

### What starts it, and what ends it

`WoundHold` looks at the wounds in every frame and goes by them, so nothing has to tell it when something ends:

- **The last stump that is still open is held,** and with none he lets go. So it is right after a patch kit, after a new limb from the kiosk, and for somebody who joins late, by one rule. With two stumps and a kit for the later one he goes over to the other without straightening up in between.
- **The jolt and the hanging head come only with a wound that is new.** On a figure that is made again, or was out of sight, the hand lies there without them. A hole that came while nobody saw him is left out.
- **The hand goes by what the others do.** A tool in the right hand keeps it: once it has been put away for half a second the hand comes to the left arm's stump, and when a tool is taken again it leaves. A tool that is only changed doesn't bring it. For a hole it is decided once, when the hole comes. A hand that holds a part or a player keeps that, and comes to the wound once it has let go (`BodyMotion.Wants`: a grip, then a tool, then a wound).
- **A clip that wants the hands,** as choking and burning do, doesn't get the one that holds a stump. On a leg that is the left one alone, and the right one does what the clip has. A hole gives way to such a clip.
- **The search runs on another thread** (`Task.Run`). The body reacts in the same frame, and the hand sets off when its place is found, some 0.1 to 0.3 s later, which the films had in them already. When another wound comes meanwhile, what the older search finds is thrown away. If one ever fails, that is in the log once, and from then on that player only bends. One search of each kind is made while the suit is loaded (`WoundHold.Prepare`), as the first one takes much longer.
- **The search works on the suit without what is gone** (`Stumps.Left`), so no hand rests on an arm that isn't there.

### A roll

The owner, 2026-12-27: the mod's code does it ([the rule](../animation-pipeline.md#what-the-mods-code-works-out)). They have seen the films and said yes on 30 December. `PlayerBody` starts it with every push that rolls, for the others and for the own body, and no clip plays for it any more. It comes right after the clips and before a [wound](#what-starts-it-and-what-ends-it), so a hand that lies on one stays there.

- **The turning is the game's.** Head and chest go ahead, and the hips follow within half a second. The legs swing by how fast the hips turn. All of that is there for every turn already.
- **The game rolls slowly at first,** and faster for as long as the key is held: 15° a second after one second, 33 after two, 58 after four, with 9, 36 and 139° turned by then. Let go, it is down to half after 0.35 s, and turns on by half of what it had: 33° after those four seconds. A tool makes no difference. (Run 133, 28 December, frames of 7.6 ms. The files are `roll-speed.csv` and `roll-speed-few.csv`.)
- **A PC with fewer frames rolls faster.** At 30 frames a second it was the same in the first second, 37° a second after two and 78 after four, a third more. So two players side by side who hold the key for the same time don't end up the same way round. That is the game's own doing, also without the mod, and nothing drifts apart by it: each PC turns its own player and tells the others where they are. One cause is in the game's code: a frame that takes longer than the ones before it counts only as long as those, and a short one isn't made up for. That is about half of the difference. The cause of the other half is unknown.
- **What `Rolls` adds:** he starts it himself, or he looks like a figure on a spit. The chest leans into the roll by 9° and the hips by 4°, and at first by 11° and 7°, when the view has hardly turned. The arm on the side that the head goes to keeps its direction until it catches up. Then it floats out by 26°, at first by 37°. The other one turns about itself by 24°, so that its forearm comes in front of the belly. The legs trail 8° further, with the knees bent a bit more.
- **While it lasts the arms drift:** a fifth to a third of all that comes and goes in about 5 s, and they swing ahead and back by 7° and bend by 5° in times of their own.
- **When it ends,** everything goes on past where it was, by about a fifth, and settles in two to three seconds.
- **With a tool in the hand** the view holds that arm. There the upper two joints of the spine turn its shoulder forward by 1.5° each, as its forearm would be in the belly. Leaning to the left swings the belly towards that arm, so there it goes out with the trunk (`ToolOut`). The tool points where it did, as the arm turns about that line.
- **It goes over whatever plays,** also over a thrust: the clips showed only one of the two. An arm that holds something or has a tool in it does that instead.
- **A clip that needs the hands keeps them:** while the tool changes they only go along with the chest (`kept`). Burning, choking and patting out a fire have all of the body, so there he doesn't lean at all.
- **No arm goes further into the suit** than the clip has it, where there is any other way. By the suit's map it does as much of its part as leaves it the most room, up to 1.4 times as much, and goes there within half a second. Doing nothing isn't always the way out: the chest leans in any case, and lowers the hand onto the pouch on the thigh. It looks at the legs as they were drawn last (`Motion.Joints`): they swing after the clip has been read, by 9 cm at a thigh.
- **The pack makes room for the helmet:** while the chest leans it goes 3.5 cm down the back (`Slides`), as after [a blow](#a-blow) and [wherever the head leans back](#the-pack-gives-way). Without that the helmet was up to 3.0 cm in it on the way to the right.
- **On the real suit,** in every frame, with the roll as the game has it, by the nearest way out: left, right, left then right, a tap of the key, and with a tool to either side have nothing in the suit, and the helmet touches nothing. Rolling left while thrusting ahead has the left fingers 2.3 cm in the pouch for 0.4 s as he swings back, and a forearm 2.1 in the side of the trunk. Without the roll it is 0.7 and 2.4, which comes from that clip. At the start the shoulders are 13 to 17° ahead of the head and the hips 5 to 6. While the roll gets faster the hips fall up to 10° behind, and at the end both are where they were, within 2°. No joint turns faster than 2.2° in 1/30 s. (Measured on 30 December, with the clips of that day.)
- Every PC works it out from the thrusters, which are sent anyway. Nothing new is sent.

### The pack gives way

Somebody who flies ahead leans that way with the chest and still looks there, so the back of the helmet comes down onto the pack. The pack goes down the back by how far the head leans back against the chest, whatever the reason is (`BodyMotion.Room`): nothing up to 21.5°, 6 cm at 36°, and evenly between. It follows within half a second, by 0.3 cm in a frame at most, and tapping a key doesn't move it. A pack with a hole, a cut or a patch stays in its place, and so does the own one, as nobody sees their own helmet.

Measured on 30 December, with the clips of that day (the bench's scene `packs`):

| The head leans back by | Where | The helmet in a pack that stays | It is free with the pack |
|---|---|---|---|
| 19 to 21° | the floating idle, taps of a key, a thrust down | free | where it is |
| 24° | a blow in front at 5 m/s | 2.8 cm | 2 cm down |
| 29° | looks up by 25° | 3.7 cm | 3 cm |
| 31° | looks up by 50°, a blow at 10 m/s | 4.3 cm | 4 cm |
| 35° | a thrust ahead | 5.2 cm | 5 cm |
| 36° | the same with a roll to the left | 5.6 cm | 6 cm |
| 40° | a thrust ahead with a tool in the hand | 6.4 cm | not quite: 1.4 cm are left at 6 |
| 41° | a blow at 20 m/s; a look up in a thrust ahead | 6.7 cm | not quite: 2.5 and 2.2 cm are left at 6 |

- **These depths are to the nearest corner of a triangle,** and the pack's are far apart. A helmet that only just touches it already has some 2.8 cm.
- **Its lower end** goes 3.0 to 3.9 cm into the seat and the straps in a thrust ahead, and 3.4 without any slide. For somebody who looks up by 50° it is 5.2 to 6.5, and 5.4 without; by 25°, 3.8 to 4.7 and 4.2. In a thrust with a tool and after a blow it is 1.6 at the most.
- The numbers for the slide were taken from that table. As the mod has it now it hasn't been measured once more.

### A blow

The owner, 2026-12-25, after playing 0.52.0: a hard impact should cave the body in more, and throw off more debris, the faster it is. They saw it in a video and said yes on 26 December 2026, with the full strength at 20 m/s.

**One strength for both,** `Thud.Much`: 0 up to 2 m/s, 1 from 20 m/s on, and a straight line between.

| Speed | Strength | Chest folds, struck in front | Bits of suit | Globules, at Full |
|---|---|---|---|---|
| 5 m/s | 0.17 | 8° | 6 | 10, only after a push or a blast |
| 10 | 0.44 | 20° | 16 | 22 |
| 15 | 0.72 | 28° | 26 | 33 |
| 20 and more | 1 | 39° | 36 | 45 |

- **What was struck stops, and the rest goes on.** Struck in front he folds forward, and arms, legs and head go on ahead. Struck in the flank he bends to that side. Struck in the back he arches, and the arms swing back. From above or below he curls up. Between these it is a mix, by the direction.
- **The whole body leans away from it,** about the eyes, which stay where they are: seat and boots go the furthest. By 25° at 20 m/s, 11 at 10 and 4 at 5, and it comes back with the legs. From above or below there is no such way. The head goes on looking where the player looks. As all of him hangs on the hips, a beam or a hand meets him where he is seen. "Blow, leans away" in F8 > Values, with 0 as off. The owner saw it in a video and said yes to it as shown, on 26 December 2026.
- **The helmet and the pack:** folded and leaning, the chest would stand up to 28° off the head, and the pack's upper end goes into the helmet from about 12 on. So the back gives a part of the fold up, a quarter of the lean at most: 6° of 45 at 20 m/s, and nearly nothing up to 10. The table has what is left; without the lean it is 33° at 15 m/s and 45° at 20. What is left, struck in front at 20 m/s, is up to 3.6 cm, and at 10 m/s nothing. For somebody who looks up or down meanwhile it is up to 7 cm; without leaning it would be 7 looking up and 3 looking down.
- **So the pack slides 4 cm down the back** (`Thud.Slides`), and the helmet is free. [A roll](#a-roll) does the same, and so does [any move in which the head leans back](#the-pack-gives-way). The farthest of the three counts. By the blow alone it goes only as far as the chest will stand off the head once he is folded: nothing at 5 m/s, next to nothing at 10, and all of it only for a blow in front at 20. Whoever looks elsewhere right after the blow takes the head back while the chest is still folded: then it is all of it from 10 m/s on. It goes down with the same spring as the back and comes back with it, at most 0.6 cm in a frame. Worked out from the fold of the moment it snapped down by 2.8 cm in one frame, as 9° decide all of it, and the back turns that far in a frame. For somebody who looks up or down meanwhile 6.4 and 5 cm are left at 20 m/s, and 3.6 looking up at 10. Looking aside, nothing is.
  - Its lower end goes no further into the straps and the belt than without the slide. Measured in every frame of a blow at 20 m/s against a hull: 4.0 cm while he stands, as the suit is made, and at most 1.4 more, with the slide and without. Into the cloth it is at most 0.3 more, and the chest plate it never touches.
  - It is drawn on a joint of its own (`PlayerBody.mPack`), with the jets on it. To wounds, messages and clips it is still a part of the upper back, so nothing is sent.
  - A pack with a hole, a cut or a patch stays in its place, as those go through it and the back alike. One that is hit while it is down is back in 0.3 s.
  - On a body that has died it goes back by itself, 6 cm a second.
  - A beam aims at the pack where it rests, so for that moment it can meet it up to 4 cm beside. So does the hand of somebody who holds him by the pack: it stays where the pack was.
  - The owner saw it in a video and said yes on 27 December 2026, for every move.
- **Which part of the body was struck, nobody knows.** The game takes a player for a ball of about 30 cm around the eyes: the five impacts in a player's log all lay 17 to 32 cm from them. So the place says only from which side it came. It is measured from where the player's body has the eyes, and not from the camera: that is drawn up to a step behind, 20 cm at 10 m/s, and then the wall would lie too deep. And the game puts the camera where the body is drawn only after every `Update`, so there it is held against where the body was drawn in the frame before (`Debris.See`). Until 1 January 2027 it was held against where the body is drawn now, and the eyes seemed to be as far behind as he flies in a frame: the slower the PC, the deeper the wall. The game's own place of contact isn't taken as it is either, as at 10 m/s it lay 7 to 9 cm in the hull (run 226): the place is where the line from the eyes to it meets the thing's surface (`Debris.Surface`).
- **It holds for 0.1 to 0.5 s and opens in 0.9 to 2.2 s,** the harder the longer. The legs come back last. At 20 m/s all of it is over after 4 s.
- **A push** (`Debris.Shoved`) does the same at once with 45% of the strength, round the side that it came from, before anything is hit. Then the hull takes over from there.
- **A blow on top of another** takes over from where the body is, unless it is much the weaker. So sliding along a wall doesn't shake him. Every joint is on a spring that can't swing past its goal, and none turns faster than about 700° a second, so nothing jumps.
- **Arms and legs stay on this side of the hull** (`BodyMotion.Stops`): a plane through the place that was struck. What was in it already comes out within a third of a second. The plane never comes nearer to the eyes than it was at the blow, and with a loose part it goes along with him: he flies on in front of it, or behind one that lay still. The other PCs tell the two apart by how fast he still moves towards it or away from it, as the hull leaves next to nothing of that. An arm with a tool, or one that holds on to something, stays where it is. When a second blow comes from another side, an arm can have to go right across: no plane turns it faster than 700° a second either, so for a moment it may be inside.
- **They are out of the hull when he gets there** (`BodySenses.Ahead`, `Soon`): hands and boots reach up to 15 cm further than the game's ball around the eyes. So each PC looks along the way that a body flies, for every body and in every frame, and in the last 0.08 s before the hull arms and legs make room. Sooner it would look as if he saw it coming. How far he folds stays the same. When no blow comes, they go back after a quarter of a second. What flies at somebody who hangs still isn't seen that way, so an arm can be in a loose part for the first third of a second.
- **The pack stops him** (`BodyMotion.Near`): the game stops the eyes 30 cm from the hull, and the pack reaches up to 48 cm behind them. So for the others the whole body stays where its pack touches, about 30 cm further out than the eyes while he floats (18 in the stiff pose of before 29 December), until these are far enough away again. Folded and leaning, as after a hard push into the hull behind him, it is up to 39 cm (measured), and never more than 50 (`Farthest`). It uses the same look ahead and needs no time beforehand, as it looks like the pack hitting the hull. A loose part that nobody saw coming pushes him out within a third of a second. The own body stays at its eyes. In the frame in which he gets there the look ahead leaves the hull out, as the ball round his eyes touches it, and sees what comes next: something behind it, or a rib beside him. What he would have to go further into the hull for doesn't count then (`Soon.Touches`, `Goes`). Without that his pack was 7 cm in the hull at 10 m/s, for one frame.
- **The same without a blow** (`BodyMotion.Rear`, `Rests`), for somebody who leans against a wall or touches it more slowly than 2 m/s: in every frame each PC looks from the others' eyes to the twelve corners of their pack, and the body goes away from the wall, level with his hips, by as much as the deepest one lacks, 50 cm at most. Floating, that is 29 cm at a straight wall, 43 at one that is 15 degrees nearer to his feet, and 14 when it is as much nearer to his head (worked out from the clip, and it fits the run). By the hips, as the chest leans 21 degrees ahead by itself: level with the chest it was 50 cm at those 15 degrees, with a limit of 35, and the pack stayed 8 cm in the hull. So somebody who turns round at a wall moves little by little. A loose part lighter than 100 kg is no wall, and the look goes on behind it. The wall is remembered as a place in the world, so while the eyes shake a little the body stays still, and one that is missed in some frames still counts for a quarter of a second.
- **Three limits of that,** left as they are (the planning session, 26 December 2026; the first is wider since 1 January 2027). Where a wall slants a lot under him, some of the pack stays in it: from about 23 degrees on, as his body goes at most 50 cm away from its eyes. One that slants by more than 30 degrees against his hips counts less and less, and from 58 on not at all: he would only be lifted. And in a gap narrower than about 65 cm (worked out for the stiff pose, and more where the wall slants), or about a metre right after the hardest blow in front, the pack coming out of the wall behind can push his chest into what is in front of him. And with his back in an inner corner only the deeper of the two walls counts: the pack stays in the other one, and where both are about as deep, a body whose eyes shake can go to and fro between them. Run [Hull 226](../game-tests.md) in the game measures the first of them.
- **He stays in control.** Thrusters take back two thirds of what hips and legs do, after the first half second. The head goes on only for the others, by up to 28°, and comes back as soon as the player looks around. The own eyes don't move.
- **What the player sees of it:** the own legs swing. Struck from behind at 20 m/s while looking down by 40° or more, the lean also brings the own chest into the lower part of the picture for a moment, without its plate, as always in the own view. It comes no nearer than 18.5 cm, so the camera cuts nothing open; without the lean it stays out of sight. Struck in front or in the flank, nothing of the body comes within 40 cm of the eyes. (The bench, `thuds-own.png`, without the game's own arms.)
- **A light part does less:** below 100 kg the speed counts by its weight, so 50 kg at 10 m/s are like the hull at 5. The same goes for the look ahead: scrap that floats about is no wall. What can't be moved, as a machine of the bay, counts like the hull.
- **A frame without time,** as when the shared clock is put back, leaves the bend as it is, and somebody who is shown again or somewhere else has forgotten the blow.
- **The log has a line `Blow:` for each,** with the speed, how far from the eyes it was, whether the thing goes along, and whether it was seen coming.
- **The dead don't do it:** they are limp.

## Where the mod calls it

| Where | What |
|---|---|
| `Plugin.Awake` | Makes `Kit`, `Moves` and `Own` |
| `Coop.ShowOthers` (`Others.cs`) | In every frame: `Kit.Update(Suits.Prefab)`, which does nothing once the kit is ready or has failed. Then for each player who is shown `Avatar.Dress`, the root's place, **`Avatar.Move`**, `Wear`, `Act`, and only then beams and lines, as the tool hangs on the hand |
| `Avatar.Dress` | The stiff suit as soon as the colours are ready, the body as soon as the kit is. Tool, stickers and jets are made again in their new places. If the body can't be made, the stiff suit stays, and it isn't tried again for that player |
| `Avatar.Move` | One step of the body. **If that throws, the player has a stiff suit from the next frame on,** and one line is in the log |
| `Avatar.Act` | The tool to show is `body.Clips.Shown`. **While a beam or a line is in use it is the pose's,** or a cutter's beam would come out of a grapple. Without a body everything is as before |
| `Avatar.Hide` | Forgets how the body moved, so that nobody swings in from where they were |
| `Coop.ShowMyself` (`Myself.cs`) | The own body, after the others and outside the part of the frame that a session's error can end |
| `Bodies` (`Coop.Dead`) | Hears of a death from `GameSession.OnPlayerDeath` and of the next life from `Player.OnRespawned`. `PlayableAreaUIController.TeleportPlayer` says that a player is put back at the start. `ShowMyself` calls its `Update` in every frame. Without a ship all bodies go |
| `Avatar.Chest`, `Spots` | Where a line to a player ends, and what one can aim at: on the body, from its bones |

What a step gets, beside the pose:

- **`body.Is`**, before `Step`: what lasts on this player, as flags of `BodyState`. `Suffering` sets those whose move the owner has said yes to (`Acted`). `Choking` and `Burning` from what the player's PC says about air and fire, `Pulled` while air rushes out, `Bracing` while a hand holds something that doesn't move. While both are true, the pull shows and the hands stay on the wall. **`now.Pull`** says which way the air goes, one metre long in the world, and the body turns [along it](#moving-b2). Without it the clip plays, but nothing shows where the hole is. **No message says that somebody holds on or pushes off:** `HoldsOn` tells it from the weight of what is in their hands (2 t and more counts as something that doesn't move), and from how they fly when they let go. The lost limbs it knows by itself.
- **`body.Flinches(bone, at, along)`** when a stinger has made a hole, and **`body.Lose(...)`** and **`body.Patch(number)`** for a limb: [all of it](#what-starts-it-and-what-ends-it). **`body.Clips.PushesOff()`** when a braced hand lets go with a push: it begins at the event `let_go`, as the others hear of it when the hands are off the wall already. Not while air pulls, or anything else lasts: air tears somebody off as fast as a push does. **When a fire goes out,** `burn_stop` plays by itself. `fire_pat_out` is for a fire that somebody pats out, with `Act`.
- **The held part** is `Share.HeldBy(id)`, asked every 0.1 s, as it goes through all groups. On a PC that joined, a part that was only thrown counts for a moment too. The body lets go by itself when it is more than 1.6 m from a shoulder.
- **Walls** are the layers that stop the cutter's beam (`OwnCutter.SawLooks`). Before this PC's own cutter is there it is 0, and the feet aren't pulled up.
- **The time between two steps** comes from the poses' own time, not from the frames: the shared clock is put right now and then, and the legs would swing for that.

**The own body** needs a call in every frame. A frame without one ends it, on purpose: nobody would move it.

- **It is there** when the setting is on and this PC is in a ship that can be shared (`InShipNow`), also when playing alone. The training, a ship that a guest chose for themselves, and a career that can't be shared have the game's own body.
- **It shows** while the game is played or paused and in its scenes. Once the player is dead it is the limp body, and the next one shows when they are back.
- **Its colours** are those of this player's number, and stay when the connection is lost in the middle of a ship. Playing alone, one wears yellow.
- **The suit is loaded** in the menu or behind the loading screen, since 2026-12-25 also without a session.
- **What its player does** is what `SendPose` tells the others, also that holding a player counts as a line, or they would see the hips somewhere else.
- **A held part** comes from the game's own hands (`GrabController`), without the grapple.
- **After an error** the game's own body is back until the next ship.

## The numbers

All in `src/Core/Dials.Body.cs`, with how far each may go. Once the dev menu is there (V3), the owner turns them while playing. `BodyFeel.Now` is made anew when one has changed, and a lower limit for the hips closes in at `LimitSpeed`, so nobody jumps. A limp body sets its joints, weight and drag again. **All players in a session need the same numbers,** or they see each other's legs elsewhere: the result goes into the code. The test "no dial at either end takes a body apart" tries each one at both of its limits.

| Number | Now | Try it by |
|---|---|---|
| `HipsDown`, `HipsUp`, `HipsSide` | 80°, 30°, 45° | looking down slowly: when do the legs come along? |
| `BusyLimit` | 35° | cutting something below you: is anything in the way? |
| `CatchUp` | 0.5 s | looking down, then thrusting: too sudden, too slow? |
| `SpineShare` | 60% | looking straight down: is the belly in the picture? |
| `PullAhead`, `PullAside`, `PullEase` | 80°, 60°, 1.4 s | a hole ahead of you, beside you and behind you: does the neck look broken? |
| `LegSpeed`, `LegDamping`, `SwingMost` | 7, 0.65, 32° | stopping hard: do the legs swing on, or do they dangle? |
| `TuckSoon` | 0.25 s | landing on a wall feet first: do the legs come up in time, or too early? |
| `HandFollow`, `HandSpeed`, `HandTurn` | 0.15 s, 3 m/s, 400° a second | letting go of one part and taking the next at once: do the hands jump? |
| `StumpEase` | 1.05 s | only for the stump clips, so nothing now |
| `HoleHand` | 0.75 s | a hole, or losing an arm: does the hand come too late? Shorter makes it jump |
| `HoleFold`, `HoleSpeed` | 100%, 100% | a hole in the belly: does it look like the approved poses, and is it over soon enough to play on? |
| `FadeTurn` | 270° a second | patting out a fire from hanging still: too slow? |
| `BusyArms` | 25% | being hit while choking: do the hands stay at the collar? |

## What it can't do

- **Someone who joins late** doesn't know which way the others' hips point. They see them under the view until the next turn or thrust.
- **Small differences between PCs** in how legs swing, as frames differ. The hips differ by up to 4 to 7° in 95% of the moments and by 16° at most, as a reviewer calculated.
- **Which way air pulls somebody isn't sent either.** Their own PC can know it: the game's `BreachForce` has a `Direction`, and `ApplyBreachForceSystem.UpdatePlayer` pushes the player. Reading it there hasn't been tried. Best sent with the flag that air pulls: three bytes are enough, as only the direction counts.
- **Holding on to a surface isn't sent,** only a held part is. So it doesn't pull the hips under the view, on either PC, and others can't see somebody brace on a wall.
- **Two directions at once** show only one of the thrusts, the first in the table. The animation page wants them blended by weight, and the body turned along the pull of the air. Neither is written.
- **No hole shows on the player's own arms,** as those are the game's. A stump does.
- **A cut in two goes through everything its plane crosses,** so also through an arm that hangs beside the hips.
- **A hand rests on the part's outside shape.** Where that is a mesh with a hollow, Unity knows no nearest point, and the hand goes to the box around it.
- **A pad near the eyes that a hole gives many more points** could show up in the own view: a piece near the eyes only throws a shadow, unless it has more than 4,000 points, as only the cloth itself has. Unlikely, and seen at once in line 12.
- **The report's 19 ms for new meshes** was with tangents on the game's thread. Without them, and one mesh per frame, the largest part (about 40,000 points) decides. If it takes more than 4 ms, it has to be split.

## Without the game

The mod's own `build.ps1` runs the tests: groups `suit`, `joints`, `hips`, `moving`, `clips` and `cuts`. The bench takes 20 s more:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File prototypes\player-body\build.ps1 -Bench -Shapes ..\player-rig-6e0167\local\proto
```

It says first how far the skeleton stands from where the skin was fitted (it has to be 0.0 mm and 0.00 degrees), then how many cm² of the pads have cloth in front of them in six poses, before and after, how long weights and cuts take, and makes seven pictures in `local\player-body\pictures`: figures, close-ups, the own view, cuts, limbs, holes, patches. `patches.png` shows nine holes and four stumps, open and with their patches, and the bench writes how much flesh is still to be seen from any side. `holes.png` looks at each cut limb from 14 sides, shows the side where one sees most of the inside, in pink, and the bench writes how much that is. It writes only there.

**The real clips on the real suit:**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File prototypes\player-body\build.ps1 -Bench -Shapes ..\player-rig-6e0167\local\proto -Clips assets\clips
```

It plays whole scenes: each push, let go early and pushed again; tools; choking, burning, bracing, air; limbs lost and patched; blows on top of six other moves. Each frame is judged by the animation page's own limits, at most 25° for a joint in 1/30 s and a change of at most 14°: once as the clips give it, once as it comes out with legs, hands and head by code. Then it lays a hand on 48 stumps, cut as in the game, and says how far off the palm is and how much of the arm is inside the suit. The pictures are `moves.png`, `worst.png`, `blows.png`, `stumps.png` and `pull.png`. The last one shows from the side how air pulls the body along, also with a hand on a hold, and beside it the same with `thrust_up` in place of `air_pull`. The others show only the pose, not how the body is turned in space. `-StandIns` is for clips that haven't been through Cascadeur: the animation session's `rehearse` makes them. For each blow it also says what the hand or forearm is in, by the nearest bone, and how deep. `-Scene choking` plays only the scenes with that word in their name (`blows` for the blows over other moves), and prints each frame with a jolt of 2 cm or a turn of 25°. A scene is marked `LOOK` when it is more than 5% over a limit, as `burn_hold` itself lies right at one.

**How a player reacts to a hole:** the same command with `-Scene holes`. It plays ten hits (the first one a second time, with twice the jolt), says where the hands went, how deep they are in the suit in any frame, for how long and how deep while they lie still, and how fast everything turns, and makes `holes-1.png` to `holes-4.png`. For `prototypes\suit-moves\film.py` it writes each as a clip into `pictures\scenes`, with the beam and the hole in a `.json` beside it, and there also where the eyes go in each frame: the air out of the hole pushes the player away, as in space. `-Scene "holes 7"` plays only that one, and `"holes a+b"` things that aren't in the video, such as a second hole.

**How a player holds a stump:** the same command with `-Scene losses`. It takes nine cuts that are also written as clips, and 48 all along the arms and legs, straight and at 45°. It says whether the hand lies on the end, how far the palm is from it at least and at most, and how deep hands and forearms are in the suit, which is cut as in the game. `-Scene "losses films"` plays only the nine, and `"losses shin"` those with that in their name. The pictures are `losses-1.png` and on. The `.json` beside each clip says when the limb comes off, when the stump is closed, and where the cut is.

**How the body goes along with a roll:** the same command with `-Scene rolls`. Seven of them, in `rolls.png` and as clips: left, right, with a tool to each side, left and right again, with a thrust, and a tap of the key. The bench turns the view as fast as the game does. `-Scene "rolls tool"` plays those with that in their name.

**A hand on another player:** the same command with `-Scene clasps`, or `"clasps chest"` for some of them. It needs `ThrusterPack.bin` among the shapes. Twelve holds from both sides, as it was at first and as it is now, in `clasps-1.png` to `clasps-4.png`, and how deep hand and forearm are in the suit.

### Tried on the game's suit, without the game

On 2026-12-24, on one core at low priority. All of it is work for the second thread. The times are from a core that had nothing else to do. On a busy one everything took about twice as long, up to three times: a limb 17 to 65 ms.

| | |
|---|---|
| The skeleton | stands 0.0 mm and 0.00° from where the skin was fitted |
| Weights for the whole suit | 0.2 to 0.3 s with the suit's own hands, and 0.03 s for the cloth under the pads |
| Cut in two, two holes, all ten limbs torn | 19 to 85 ms, 73 to 90 ms, 80 to 100 ms, and up to 14 ms more for the new meshes' numbers |
| One limb off, for the figure | 11 to 30 ms, and up to 6 ms more. The game's own arms: 1 to 7 ms |
| Looking into a cut limb, from the worst of 14 sides | At most 1.4% of the picture shows an inside: the back of the lid, where it stands out over a fold of the cloth. The game doesn't draw backs. The one larger number, 11% for the foot, is a view from inside the leg |
| The largest new mesh | 37,289 points |
| Pads with cloth in front of them | 16 to 35% less than in the prototype's game run, depending on the pose. The shoulders' own weights made it less in four of the six poses and more with both arms up (510 to 535 cm²), though less of that cloth can be seen from outside. The number also counts faces that look inwards, so only the comparison means something |

**When cutting fails,** tried with the same suit: waist, neck, thighs, lengthways, upper arm, forearm, shin, and torn at every joint. Each time the stand-ins have exactly the bones of the cut pieces, and `instead.png` shows them side by side. They end where the cut ones do, in short points instead of flat lids. The most to draw is a cut through both thighs and the hands beside them: 11 lumps, as each finger is one.

**In the pictures:** no tears in six poses, straps lie flat, no cloth on the leg guards, every cut is closed. **Two blemishes,** both with an arm far across the chest: the lower corner of the shoulder pad stands out as a point (its shape there, stretched by no more than 2.8 cm), and the sleeve goes into the chest plate. With both arms straight up the pads stand beside the helmet.

### The real clips on the real suit

On 2026-12-24, without the game: all 53 finished clips, 37 scenes, 6 moves with blows on top, 48 stumps. 42 of the 43 stay within the limits, give or take 5%. The numbers are the fastest turn of a joint in 1/30 s (at most 25°) and the hardest change of that (at most 14°). The first try found jumps, which are repaired.

| | First try | Now |
|---|---|---|
| Pushes, let go early, pushed again, one after another, braking, bracing, pulled by air, choking | up to 13° and 7° | the same |
| Rolling left and right | | 7° and 3° |
| Changing tools while thrusting | 25° and 19° | 17° and 12° |
| Patting out a fire, from the idle | **127° and 156°** | 24° and 14° |
| Burning | 20° and 14°, as in the clip | the same |
| To an arm's stump | 50° and 40° | 20 to 23° and 10 to 11° |
| To a leg's stump | 56° and 50° | 16 to 19° and 10 to 13° |
| Pulled by air with a hand on a hold | | 19° and 7° |
| How much of a hand or forearm a blow pushes into the suit, at worst: idle, thrust, tool, choking, burning | 20, 70, 60, 90, 80% | 20, 20, 40, 30, 50% |

- **Hand on a stump:** the palm lies on all 48, 0.0 cm and 0° off. Only of oneself, who can't lean, it is 3.8 cm short at the lowest cut through the right shin. In some places the hand or forearm is partly inside the suit, mostly 0 to 50%, once 80%: a slanted cut just below the left elbow.
- **The one scene over the limit,** blows while burning (30° and 16°): the clips themselves are that fast there. A blow in the belly used to push the fingers 8 cm into the thigh. Now the hand goes along with the leg, and nothing is inside it any more.
- **A jerk that only a comparison showed:** the pull with `thrust_up`, which the mod never plays, had 23° and 20°. It was a fault of the leaning, for some other holds and directions up to 33° and 28°. Repaired (see "Leaning" under [Moving](#moving-b2)): now 19° and 7°, and a test tries 4 holds in 26 directions.
- **The pull in pictures:** `pull.png` shows it from the side: free, with a hand on a hold, the same with `thrust_up`, and while thrusting. The boots go to the hole each time.
- **In the pictures** all moves look natural, and nothing tears.

## What a run in the game has to show, in this order

Each line needs the ones above it. The first four are B1, and with any of them failing the rest says nothing.

| | What | Passed when |
|---|---|---|
| 1 | The kit gets ready (Body 130) | The log says "The suits can bend", under 4 s, and no frame over 25 ms meanwhile. That is tight: if the line says `LOOK`, on a quiet PC, name the step of `BodyKit` that it was. The line also names what the suit's meshes have that ours leave out |
| 2 | Four players stand as before (H 35) | The same picture as with stiff suits: colours, tools, stickers, jets |
| 3 | It fails well: a wrong name for the model, on purpose (Body 131) | One warning, stiff suits, nothing else |
| 4 | Frame time with four bodies | At most 1 ms more than with stiff suits |
| 5 | Arms up, an arm across, knees up, from close by | No cloth over pads, straps lie flat |
| 6 | Holding each tool, with a picture from the side of the grip, and a part 0.9 m and 1.2 m away, also thrown | The glove is on the grip; the chest leans; the hand touches at 0.9 m and nearly at 1.2; it lets go of what flies away |
| 7 | Looking around, thrusting, stopping, near a wall | Hips stay and catch up, legs trail, feet come up. The two lines `HIPS` of Wounds 133 hold the roll key for 4 s: 4 s later the hips are within 2° of the view with the mend, and more than 5° off as they were before it |
| 8 | **The own body: does it tremble or lag against the camera?** | Not at 30 and not at 144 frames a second. By the code it should be safe: the game moves its camera before any `LateUpdate` runs |
| 9 | The own body at 0, 45, 65 and 85° down, aiming, and its shadow | Nothing in the way at work, no open edges, one shadow and not two |
| 10 | The own body when leaving a ship, dying (also from the pause menu), loading, losing the session in a ship, grappling a player, and alone. Whether `forceRenderingOff` really hides the game's body has never been tried | The game's body is back each time, with nobody in two bodies |
| 11 | The first real clips: `drift`, a thrust, `switch_tool`, `tool_ready`, braking, a blow | They fade in; the tool changes at frame 13, beside the leg and not in it (the lines `SWITCH` say how deep each tool goes into trunk, thigh and shin, and how far the hand would have to go for it not to; `bodies-tool-room.csv` has that for every place of the hand that was tried); braking looks like the thrust against the way one goes; the legs trail once, not twice; a blow shows over any of them |
| 12 | A hole, a cut and torn limbs on a standing figure, and a hole in the own chest, with the time of each frame | No frame more than 4 ms longer; no moment without a skin |
| 13 | With B10b: an arm at the elbow, one in the middle of the upper arm, a leg at the shin, on a figure and on oneself; then a kit; then the next life | The loose limb goes on from where it was; the own stump follows each of the game's movements for that arm, also after changing tools; grey caps after the kit that go around the ends, and a patch on both ends of each hole; whole again in the next life. With the clips for it, the other hand lies on the stump, its forearm not through the belly, and lets go at the kit. Look at the loose upper arm from the armpit's side too: that is where it was open longest |
| 14 | The owner plays with it for ten minutes, with the dev menu if it is there by then | The owner likes the feel |

**Limp 132** lets the player die and come back, then has eight bodies at once, a blast, the grapple on a body, a hand on one, and a ninth. To see in `bodies-limp-*.png`: the own legs drifting in the picture and no helmet from inside; bodies that bend like people in suits and not like rags; none with its skin drawn out between two limbs. **Wounds 133** has 12 and 13 by itself, on figures, on the player and on the dead. To see in `bodies-wound-*.png`: ends that are closed, at each of the three levels; a hand on every stump; the own stump with the tool gone; halves that lie apart and not in each other; and in `bodies-wound-inside-waist-*.png`, from above and from below, a vertebra, muscles and organs in the cut waist, taken once it has cooled (their lines `INTO` say whether something of the ship was before it); and in `bodies-wound-marks-*.png`, a part of the ship and a body beside it that one shot went through: fewer sparks on the body, then ends that glow, less so after half the time, and then not at all. The pieces are held still for these. `bodies-wound-marks-hot-100`, `-25` and `-10.png` and `bodies-wound-inside-waist-hot-` with the same three are one view each at three strengths of the glow, for the owner to choose from ([the numbers](../blood.md#where-a-splitsaw-cuts-somebody)). The lines `INTO` say whether the piece is in its picture at all. Its lines `INSIDE` say how long after each cut the bones came. In `bodies-wound-fate-*.png` the right one of two is charred, has a knee and an elbow bent the wrong way, is frozen with arms and legs drawn in, or only frosted; the left one always looks as usual. **The owner should pull and throw a body by hand,** as no test can say whether that feels right.

**Body 130** has 1, 4 to 9 and 11 by itself, with a `RESULT` in every line that a number can decide and `bodies-*.png` for the rest. 10 needs a run with a second ship, a death and a lost session. The owner should see the pictures of 8 and 9 too. 14 is the owner's.

## Choices for the owner

1. **When does one see one's own body?** a) Always, also when playing alone. b) Only in a session. *Pick: a, and so it is in the mod until the owner says otherwise.* It needs the suit loaded in single play too, a few seconds of work on a second thread.
2. **How long does the body keep out of the way with a cutter in hand?** a) As long as the cutter is out. b) Only while it cuts. *Pick: a.* With b, the legs swing in and out of the picture between two cuts.
3. **The numbers above,** by playing: line 14.

**Decided by the owner on 2026-12-24:**

4. **The left arm is gone and a tool is in the right hand:** a) The hand stays on the tool, and nobody holds the stump. b) It lets go of the tool and holds the stump. **Decided: a.** It follows from [D20](damage-and-death.md#d20-limb-off): without the left arm all tools still work.
5. **Thrusting with a tool in hand:** a) `tool_ready` keeps the arms and the chest, and only the legs show the thrust. b) The whole body shows it. **Decided: a.**
6. **Bracing on something while air pulls:** a) Bracing shows. b) The pull shows. **Decided: b.** The hands stay on what they hold.

**Chosen by us since, for the owner to change after seeing it:**

7. **Somebody whom the air pulls:** a) Boots first towards the hole, as if caught by the feet. The hands reach back for a hold, and whoever holds on hangs like a flag. b) Head first, with arms and legs behind. *Chosen: a.* For b it is the opposite `now.Pull`, but only for those who hold nothing.

**Not decided:** the animation session proposes a move of its own for holding on in the pull, `air_hold`, for each hand. It isn't made. It would need a rule of its own before `air_pull`; the turn along the pull is the same.
