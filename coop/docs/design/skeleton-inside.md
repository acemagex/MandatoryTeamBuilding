# A real skeleton inside a cut body

A proposal of 2026-12-25, for the version after 0.53.0. The owner: "I'd like the interior, if possible, to actually represent the internal skeletal structure of a human."
**The owner said yes to the sheets on 26 December, with bones and organs.** Steps 1 to 4 are done, so the mod does it, on top of 0.53.0. Nobody has seen it in the game yet. All times are from the bench, on 26 December and without the game. They vary by about a third from run to run.

## In short

- **Every cut shows the true section** through a human at that place and angle: rings of bone with marrow, two bones in the forearm and shin, ribs around the chest, the skull around the brain.
- **No picture is made for a cut.** The end of a cut is divided into fields of bone, marrow, muscle and so on. Each field takes its look from the one picture that all cuts already share.
- **Organs painted in the same way cost next to nothing,** and the chest and the head need some anyway: real ones aren't hollow.
- **The cost lies on the second thread, and there it is higher than I first wrote.** A limb takes 7 to 19 ms more, a trunk 60 to 320, so a cut through the chest would show later than today. The game's own thread gets one mesh that is larger than today, up to a fifth of the largest one.

## How

1. **The skeleton** (`src/Core/Body/Anatomy.cs`, new) is a list of simple shapes of our own: tubes that get thicker towards their ends, ellipsoids, thin plates. Each hangs on one bone of the rig, placed from that bone's joint, so it bends with the pose. 717 shapes, as every rib and every finger takes several: skull, jaw, spine, 12 pairs of ribs, breastbone, collarbones, shoulder blades, pelvis, arms, legs, hands, feet. The left side mirrors the right one.
2. **The section** (`src/Core/Body/Section.cs`, new) asks for each point of a cut's end: what is here? It asks only the shapes within 2 cm. Where the answer changes, the triangles are divided, down to 3.5 mm, and split along the line. Then every point that no edge needs is taken out again, and no edge moves by more than 0.3 mm for that. The other half of the cut has the same end, so it takes over the result.
3. **The picture** (`src/Core/Body/Tissues.cs`, new) is a set of materials side by side: hard bone, marrow, muscle, fat and skin, brain, lung, gut, the suit's lining. It is painted once when the mod starts, as today.
4. **Where the body ends, the suit begins.** The flesh gets a shape of its own too, and what lies outside of it is lining or empty.

**Cut again:** each corner keeps its place in the picture, so an end that is cut a second time stays right. A picture for each cut would have needed that worked out anew.

**Torn off** instead of sawn: the tear goes through a joint, so the bone isn't cut there. The ball of the upper arm stands out of the loose arm, and the shoulder has the socket. That is a second step, see "What the plan has wrong".

**Holes** can use the same rule later: a stinger's hole through a thigh would show the bone half way in.

## What it costs

| | Today | With this |
|---|---|---|
| Every frame | the end of a cut has 60 to 2,499 points | 862 to 4,212 for a limb, 3,499 to 8,188 for trunk, neck and head, on a figure with 93,000. No more objects, materials or draw calls |
| The moment of the cut, game's thread | one mesh per frame, the largest 37,289 points | the same number of meshes. The one with the ends grows to at most 8,188 points |
| The same, second thread | 28 to 45 ms in the game, 19 to 64 in the bench | for both halves, straight and at 45°: limbs 7 to 19 ms more, head 33 to 36, neck 38 and 119, waist 58 and 147, chest 141 and 320 |
| When the mod starts | 35 ms on a second thread | about 150 ms there for the picture, as it is four times as large. The skeleton takes about 40 ms, once, with the first cut |
| Graphics memory | 2 MB | 8 MB, once for all bodies |
| Organs | none | about a dozen of the 717 shapes. In a frame they add only the points along their edges. Not timed apart from the rest |

**The time goes by how long the cut is, and since 30 December 2026 no longer by nearly the square of that.** In run 133 the inside came 875 to 1152 ms after a cut along both thighs, where a cut straight across the hips takes 200 to 280. Two faults were in `Section.cs`. The table of sides that are divided already had keys that nearly all fell into the same few places. And a cut lengthwise has up to 18 ends that don't hang together, but only the last 8 were kept for the other half, so that one was worked out anew.

| Both halves, on the real suit, in the game's own Mono without the game | Before | Now |
|---|---|---|
| The waist | 145 ms | 109 ms |
| Level by the hips, knees drawn up | 336 ms | 197 ms |
| Along both thighs | 640 ms | 310 ms |
| Slanted by 70° through the pelvis | 902 ms | 435 ms |
| Lengthwise | 1977 ms | 430 ms |

In the game it takes about one and a half times as long, beside everything else.

**So that a cut through the trunk doesn't show late,** the pieces show at once with a plain end, as today, and its inside follows when it is ready: see [How it gets into the mod](#how-it-gets-into-the-mod). A thread for each end (trunk, left arm, right arm) would be the other way. The game's own numbers decide whether that is needed too.

So the owner's worry about organs holds for organs as objects that move and fall out. It doesn't for painted ones.

## How it gets into the mod

1. **The cut is as today.** The end shows a plain picture with one round bone. It is a tile of the shared picture, so there is one material for both.
2. **The end remembers its cut** (`CutPlane`): the plane, and how the bones stood. Both halves have the same one, so the second takes over the first one's work.
3. **When no cut is at work, the inside is made** (`src/Players/CutInsides.cs`, new), on a second thread. Then the same part of the same figure gets the new mesh, one mesh in a frame. No cut ever waits for this.
4. **When the body is cut again before that,** the end goes along with its part of the suit and gets its inside after the second cut. Only an end that the second cut goes through stays plain.
5. **One's own arm** gets its inside together with the cut, as an arm takes only some milliseconds. It asks only for that arm's own bones, as the game's arms have no body around them.

Where the inside can't be made, the plain end stays, and the log says why. That goes for one's own arm too: it isn't hidden for that.

## What the plan has wrong

1. **The chest isn't hollow.** Lungs and heart fill it. Leaving them out shows an empty barrel, or plain meat between the ribs. The sheet shows both ways, and I recommend the organs.
2. **The head is missing in the list.** A skull needs a brain in it. And today's end of a cut fills the whole helmet with flesh, 43 cm wide, as there is no head in the suit. The same happens to the pouch on the thigh. Point 4 above mends both. [Damage and death](damage-and-death.md#with-gore-on-full-reduced-and-off) already asks for "our simple head, cut too". This gives its inside, not the face that one sees in an open helmet.
3. **True bones would look like sticks.** The suit's sleeves are far thicker than a human: about 10 cm from the bone to the cloth at the upper arm and 12 at the thigh, where a human has 5 to 6 and 8 to 9. So I let the flesh fill the sleeve up to a lining of 1 to 2 cm, and draw the limbs' bones about 1.3 times as thick as real ones.
4. **Bones that stand out need a mesh of their own.** Reduced, Off and a patched stump show the same mesh in another material, so a bone standing out would show through as a bump in the cloth. The own mesh is simply not drawn then. That is one more mesh for each torn end, and a few lines in `PlayerBody.cs`.
5. **The 19 ms are old.** They come from my prototype, which made all meshes in one frame and their tangents with them. The mod has done both better since B9. The limit now is 4 ms for one mesh, and this one stays far below it. I found no newer measurement of that.
6. **`Flesh.cs` and `Slicer.cs` aren't enough.** `Wound.cs` has to hand over how the bones stood, which a cut in two works out and throws away, and `BodyCuts.cs` the size of the picture. Both were rig-code's in that round, and they agreed to the lines before I added them.

## The sheet

From the bench, without the game, in the picture's real colours under one lamp: waist, chest, neck, head, upper arm, forearm, thigh and shin, each straight and at 45°. Beside them today's end for comparison, and waist, chest and head once more without organs.

**The owner's answer,** 26 December: it looks right, and the organs stay.

**One change since,** by the planning session's wish: the gut looked like pebbles, as every loop had the same size and a dark outline. Two long loops now wind through it, the others differ in size, and their outline is softer.

**Two things the sheet has shown:**

- A cut above the eyes takes nothing off, today too: `Wound.InTwo` gives a half without any bone back as a graze, and the head counts by its eyes. So the sheet's head is cut just below them.
- Where the suit is wider than a human (helmet, collar, chest box, the pouch on the thigh), the end now shows an empty suit and no flesh.

## Order

| | Step | Needs |
|---|---|---|
| 1 | The skeleton, the section, the picture and their tests, as new files | done |
| 2 | The sheet | done, `prototypes\player-body\build.ps1 -Bench -Shapes local\proto -Inside` draws it again |
| 3 | The owner's yes | done |
| 4 | Into `Wound.cs` and `BodyCuts.cs` | done, on top of 0.53.0. Seen in run 133 on 27 December 2026, and the owner finds it right. With nothing beside the game, the inside of a waist came 247 ms after its cut, and after a body's third cut the last one 424 ms. (1658 ms for a waist came from an earlier run, beside a full check.) Until then the end is plain, and behind a splitsaw it glows white for longer than that |
| 5 | Joints that stand out where a limb is torn off | step 4 |
