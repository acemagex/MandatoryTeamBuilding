# Blood and debris

What flies off a body: blood as globules, stains and mist, bits of suit and glass, and soot. Why it looks as it does: [damage and death](design/damage-and-death.md). Every PC makes its own from the seed of what happened. Nothing of it is sent, and nothing of it can be touched.

| File | What is in it |
|---|---|
| `src\Core\Blood.cs` | How much, where to, how long, the limits, and what each gore level shows. No game code; tests: `build.ps1 -Test blood` |
| `src\OurBlood.cs` | Draws it, finds the walls, plays the drop when a globule lands. The feature "blood and debris" |
| `src\Core\Spurts.cs`, `src\Core\Liquid.cs` | [The shapes of fresh blood](#what-it-looks-like): how the drops of a wound hang together, and the surface around that. Tests: `build.ps1 -Test bloodlook` |
| `src\Core\BloodShapes.cs` | The shapes of single drops and of frozen lumps, and the reds |
| `src\Core\Splats.cs`, `src\Core\StainSheet.cs` | The picture of all stains, and how one lies on what it is on |
| `src\BloodLook.cs` | Has the spurts and the stains' picture made on a second thread, and gives them to the graphics card |
| `src\Core\Bleeding.cs` | Which wounds are open and for how long, and what is seen and heard of each. Tests: `build.ps1 -Test bleeding` |
| `src\OurWounds.cs` | Listens to the wounds that the players' part of the mod makes. The feature "seeing and hearing wounds" |
| `test\game\OurBloodTest.cs`, `BloodCostTest.cs` | Runs Senses 151 and 154 in the game ([game tests](game-tests.md)) |
| `src\Core\Body\SpotMap.cs` | Finds the triangles of the suit around a place, without going through all 125,000. The same tests |
| `src\Core\Body\SpotShape.cs` | Which part of the suit glows where a stinger heats it, and in what colour. Tests: `build.ps1 -Test glow` |
| `src\Core\HeatSign.cs`, `src\HeatWarning.cs` | Warn the one who is being heated. The same tests, and the same feature as `HotSpots.cs` |
| `src\HotSpots.cs` | [Draws that glow](#where-a-stinger-heats-a-suit). Its feature has the name "the glow and the warning where a stinger burns somebody" |
| `test\game\HotSpotTest.cs` | Run Senses 152 |
| `src\SawMarks.cs`, `src\Core\Body\CutHeat.cs` | [Sparks and glowing ends where a splitsaw cuts somebody](#where-a-splitsaw-cuts-somebody). Tests: `build.ps1 -Test sawmarks`, and run Wounds 133 |

## How another part of the mod uses it

One call when something happens, at every gore level: the call itself decides what this player sees.

```csharp
OurBlood.Make(Spill.Limb, place, way, 1, air, seed, moving);                 // blood, as it happens
OurBlood.Make(Spill.Glass, place, way, 1, air, seed, moving);                // bits; Shreds also takes whose suit it is
OurBlood.Bleed(Spill.Stump, seed, wound, place, way, air, moving, openFor, own);   // in every frame while a stump (or Spill.Hole) is open
OurBlood.Hit(place, off, speed, health, pushed, air, seed, moving, suit, down);   // a body met something hard
```

- **`way`** points out of the body. For `Crushed` it is the direction in which the two parts press: the blood goes to all sides of it.
- **`air`** is whether there is air at that place: `AirAt.Is(place)`, which searches the game's rooms. It is asked once, and what flies keeps it.
- **`seed`** has to be the same on every PC, or they see different blood. The number of the injury will do.
- **`wound`** is another number for each wound on this PC, as only 8 stains stay from one. A number that starts anew in each life won't do.
- **`moving`** is how fast the body itself goes, or the blood stays behind.
- **`down`** goes from the place that was struck to the feet. A blow throws bits off all along that side of the body, and blood off its upper half. Without it everything comes from one point.
- **How much a blow throws off** goes by its speed, by the same strength as [how far the body bends](design/player-body.md#a-blow): 6, 16, 26 and 36 bits at 5, 10, 15 and 20 m/s. No more than 60 bits fly at one time, as before.
- **`openFor`** is in seconds since the wound, and grows by `Time.deltaTime` in each frame: by another clock a drop would come twice or not at all. How much has come out follows from that alone, so nothing has to be remembered or sent.

## Wounds bleed by themselves

Whoever makes a wound through `Wounds` or `Bodies` ([the figure](design/player-body.md)) needs none of the above. Those tell of each one at that moment (`Wounds.Told`, `Wounds.Closed`), and `OurWounds.cs` does the rest:

| Wound | At once | Then | Heard |
|---|---|---|---|
| Hole | 20, in the head 40 | drops: two a second, after 20 s one every two seconds | stab, burst, tear, and a bone in the head |
| Arm or leg off | 25 | 6 with each beat of the heart, once a second, with the sound of it | soft cut, burst, bone, tear, spurt |
| Body cut in two | 60, out of the gap to all sides | drops | cut, burst, bone, tear |
| Torn off | 25 for each | drops | rip and a long tear |

- **The first blood and the scraps come with the hole or the piece,** not before: cutting takes 0.1 to 0.4 s on a second thread, and longer on a slow PC. When a cut makes no piece they come as soon as that is known, and after 3 s in any case. What is heard comes at once, with the beam.
- **A med kit** stops the blood of the stumps there are (`Hitting.Stopped`), and the air goes on.
- **It ends** with a patch kit, in the next life, when the player leaves, and when the body goes.
- **The air shoots out of the suit** at every gore level. `src\Damage\Gusts.cs` draws it and says how loud the game's own hiss is. This part only tells it in every frame where each open wound is, and whose suit it is in (`Bleeding.Suit`).
- **While a player is hidden,** in the Hab or while they load, nothing bleeds. It goes on when they are back.
- **Without a heart there are no beats.** Out of the dead it only drips, until 20 s after the wound. So does an older wound on a limb that comes off: it goes along with the limb (`Wounds.Where`).
- **Bits of the suit fly from each,** and the suit is heard to tear, at every gore level.
- **What happens to one body within 0.15 s is heard once,** as both legs in one cut.

## Where a stinger heats a suit

The stinger heats a spot before it burns through. That spot glows on every PC and at every gore level, as it is heat and no gore:

```csharp
HotSpots.Show(id, body, own, bone, at, outward, heat);   // in every frame for as long as it is hot
```

- **`id`** stays the same as long as the spot does. **`at`** and **`outward`** are in the space of the bone, as in `FreshWound`, and **`heat`** goes from 0 to 1. Below 0.04 nothing is made yet, so a beam that only passes by costs nothing.
- **What glows is a copy of the surface that is drawn there,** a few hundred points, 1.2 mm above the suit. It has the same paint and hangs on the same bones, so it bends with the limb and has no edge of its own. On this player's own arms it is a copy of the game's arms.
- **It lies on the layer that the beam met:** `at` is on the suit itself ([what is under the crosshair](design/player-body.md#what-is-under-the-crosshair)), and what is within 1 cm of that has the glow, whatever lies over it. Where nothing is, `at` comes from the simpler shapes and lies in the body. Then it is the outermost layer of that limb, up to 18 cm out: on the chest the cloth is 3 cm further out than `at`, and the plate 5 to 9 cm in front of that.
- **A copy has to be quick to make,** as all of it happens in one frame. So the glow never reads the meshes of a suit: what others see is in arrays already (`BodyLook.Shape`). Only the game's arms, and what a player sees of themselves, are read from meshes, once. Another thread makes the map that is searched. That takes some frames the first time and after each cut, and until then the last copy stays.
- **The spot may creep** by a few cm, as `at` is the middle of where the beam has been. The light on the copy moves along in every frame, so it stays where the hole will be. The copy is 2 cm wider than the spot, and a new one is made only when the spot leaves it, at most every 0.15 s.
- **When the hole is there** the spot ends and `Wounds.Told` says so. The edge of the hole then glows on for 3 s and cools. It goes along with the limb when that comes off.
- **The light is a round picture** (`_EmissiveColorMap`) on the second set of coordinates. The game only has the kinds of a shader that its own materials use. The suit's helmet has the one with such a picture, and all copies take that kind.
- **Four dials** say how wide it is, how bright, how long the edge glows, and how strong the warning is (`src\Core\Dials.HotSpots.cs`).

**Whoever is heated is warned,** as they have about a second to get away. `HeatWarning.Feel(heat, lit, to)` takes each of their own spots in every frame, and the hottest one counts:

- **A sizzle that rises** (`Heard.Sizzle`), low at first and at its loudest when it burns through. It is the recording of flesh that burns, but here it is the suit, so it plays at every gore level.
- **The edges of the view glow** and come closer, the most on the side that the beam comes from. Above the crosshair a sign with "SUIT BURNING" grows.
- **Once the beam is off them,** both get much weaker within 0.15 s, though the spot is still hot. So they can tell that they got away.
- **It starts with the beam on their suit.** Nobody is warned when somebody only aims at them (the owner, 23 and 25 December 2026).

## Where a splitsaw cuts somebody

The game's saw makes sparks and glowing ends only on parts of the ship: its beams look for nothing else. `SawMarks.cs` adds both for players, living and dead, on every PC and at every gore level, as they are heat and no gore. Nothing of it is sent.

- **The sparks are the game's own effect,** `CuttingBeamImpactFX` of the saw, from the same store that its cuts take theirs from. For as long as a swing lasts, it stands where each beam first touches somebody: on the whole thickness of the body's shapes, so a graze that cuts nothing off has sparks too. Whoever has their own body switched off sees none on themselves.
- **There are fewer than on a ship,** 40% to begin with. The effect has no number for that. So it is switched on and off from frame to frame, and is on for that share of the time. Its light is dimmed by the same share (`lightDimmer`, as the game sets the strength itself in every frame), and is put back before the effect goes back to the store.
- **The ends glow as a cut part of the ship does.** The time and the curve come from the game's `ScorchGlowAsset` as a ship begins (10 s in game version 1.3), and the colour from the `_CutGlow` of its cut faces. On a cut face, the game's shader multiplies the two and nothing else. We do the same and take 25% of that, as a whole cut face is so much larger than the thin line on a ship. When the game has neither, nothing glows, and the log says so.
- **When it was cut is kept with the end itself** (`ShapePart.Since`), as the number of its wound is. So it goes along with the piece, through later cuts, and its bones and organs come out from under the glow. Holes, torn limbs and blasts are cold, and a kit ends the glow. Whoever joins later sees cold ends.
- **One place says how hot an end still is:** `SawMarks.Left(since)`, from 1 to 0. `SawMarks.Ends` has all ends that are hot in this frame, both of each cut: a number, the place, whether it is on this player's own living body, and what is left of the heat. It is made anew in every frame and doesn't depend on the dials. With the feature off it is empty, and without an own body the player's own ends aren't in it.
- **Two dials in the menu for tuning:** how many sparks, 40% to begin with, and how bright the ends are, 25% to begin with, as the owner chose on 27 December 2026 (`src\Core\Dials.SawMarks.cs`). Both count at once.
- **How bright the ends look, in numbers** (worked out on 27 December 2026 from the pictures of run 133, with the game's own bloom and tonemapping, and since then seen in the game: close to a waist, the view around it is up to a tenth darker there than worked out):

| Brightness | From a few metres | A cut waist from 0.6 m, in the dark |
|---|---|---|
| 100% | A white face with a wide yellow light around it. It stays white for about 7 of the 10 s | The face is white, and its light lies over the whole view: 85 of 255 brighter on average |
| 25% | About as bright as the glowing line on the ship beside it. Measured there: 24% of the light by its brightest points, 38% by the light around it | The face is white, the view 41 of 255 brighter |
| 10% | A pale yellow face, nearly no light around it | The face is pale yellow, the view 23 of 255 brighter, and everything beside it can be read |

  The time stays the game's 10 s, but the last part of it gets too dark to see: with 25% the bones come out about 1 s earlier, with 10% about 2 s.
- **The glowing line that one sees on a ship isn't a cut face of metal:** in run 133 its light was more orange than the `_CutGlow` of metal, which the suit has. It is the glass there, which has a colour of its own (32, 6, 3 and not 111, 56, 14), or the game's effect along a cut. Which one isn't known.

## What each kind does

| Kind | Blood or bits | Cloud |
|---|---|---|
| `Saw` | 60 in six fans, each from a place on the suit 18 cm from the middle, and away from it: along the body they would stay inside it | strong |
| `Crushed` | 60 | strong |
| `Head` | 40 | strong |
| `Limb`, `Stump` | 25 | weak |
| `Hole` | 20 | weak |
| `Impact` | 3 to 45, by how hard | |
| `Drip`, `Beat` | 1 and 6, from `Bleed` | |
| `Shreds`, `Glass` | 6 to 12, and 12 | |
| `Torn` | 1 to 36, by how hard a blow was | |
| `Embers`, for whoever dies beside a reactor while the dial "A reactor leaves nothing within" isn't 0, as it usually is | 6, glowing for 6 s | grey soot, 7 s, which stays near the place. The reactor's own light is white for about 2.7 s. Whoever dies there gets no soot, as they look out of the middle of it |
| `Processed`, `Vanish` | | red for 2 s, and a grey puff |

**Globules** are from 5 mm to 4.7 cm, most of them under 1.5. Each leaves as a short thread along its way and pulls itself together within 1.5 s, but never to a perfect ball.

**In air** a globule slows down, drifts and leaves a stain where it lands. **Without air** it swells by a third for half a second, freezes to a dull lump and bounces off, and there is much more mist. What a body is pressed against gets a stain either way.

**A blow** throws off bits from 6 m/s on or when it costs health, and blood from 10 m/s or 12 health on. After a blast, or thrown or pushed by somebody: bits from 3 m/s, blood from 5 m/s. The game works out what a knock costs only some frames after it, and by then the blow has mostly been told. So a knock against the hull goes by its speed alone.

**The gore level:** globules, stains and red mist only at Full. Bits, glass, soot and the grey puff at every level. Turned down, the blood that is there goes at once.

## What it looks like

The owner chose it from pictures on 26 December 2026: painted, with a few reds and a clear step between them.

**Fresh blood is one liquid:** ragged clots with thick ropes, thin threads and films between them. A fifth of the drops are loose from the first moment, a quarter hang on a thread, and the others on a rope, with fine spray all around. Each strand tears at one place, the first ones after about 0.15 s, and both ends draw back to a point. After 0.8 s each drop flies by itself, and what is left of the strands pulls together into small beads.

**Without air it freezes on the way:** from 0.39 s on there is a crust with wet places in it, then all of it is dull, and at 0.54 s it is in lumps that take the mass of the strand, each tumbling away by itself. Few of them are splinters, and a film leaves flakes. What came of strands and films shrinks away within two and a half seconds. The owner chose these times from pictures, over a version that stayed liquid twice as long.

- **The surface takes too long to make while somebody is hit,** so it is made ahead of time: ten plans of how the drops of a wound fly (four for a jet, three for a fan, three for a beat of the heart), each at six moments. A large wound has several of them, six for a body that is cut in two. An `Impact` and a `Drip` have none, as nothing hangs together there.
- **The seed picks the plan and turns it round,** so that one wound after another gets another plan. Plans come from fixed numbers and not from anything that a PC has done before, so all PCs have the same ones. The drops fly by the plan whether or not its shapes are there yet.
- **Each drop pulls along what hangs on it,** like a bone in a body. So a strand between two drops that part gets longer, not thicker, and a drop that lands takes its part of the shape with it. The wound's end goes on with the body, at the speed that it had. The rules of how a drop flies know nothing of any of this.
- **A second thread makes them while the first ship loads,** once per game, and only for a player whose gore level is Full. Until a plan is ready its drops fly as single ones, and nothing waits.
- **They take 33 MB,** and the graphics card holds a copy of that: 60 shapes with 462,000 points, the largest with 15,000. With half of the plans (two for each kind) it would be 18 MB. The stains' picture is another 5 MB. All of it was made in 4 s outside of the game (26 December 2026). In the game it takes longer, and the log says how long.
- **Clots, ropes and films come from a grid, and what is thinner than 7 mm across is a thread of its own** (`Liquid.Thread`): a tube with four sides that ends in points. A grid shows nothing thinner than half its step, so threads on it are lost or as thick as ropes. A tube also takes far fewer points.
- **The crust is no shape of its own:** one of the shapes has its faces in two parts, by which of them freeze first, and each part gets the wet or the dull material.
- **A speck of spray lies between the wound and two drops,** at the same share of each in all shapes. So it flies on without a jump when the next shape takes over, and costs nothing in a frame.
- **Neighbours on the surface have to hang on nearly the same drops.** Where two strands have melted together the pull goes over from one to the other within about a centimetre. A plan also has to fly about as its wounds do, which is why a fan is flat: the further the drops are from where the plan had them, the more the shape is stretched. A test measures it.
- **At most 12 spurts** are drawn as one at a time. The drops of the oldest go on by themselves. Of what is left of strands and films there are 360 pieces at most.

**A stain** gets one of 17 pictures by how the drop came in: straight on a pool with tongues and spray, at a slant a long one with a tail and spots ahead of it, along the wall longer still. Above 16 cm it is many drops in one. It is mirrored by its drop's own number, which comes from the seed, and one that came in straight is turned as well. So a stain looks the same on all PCs. It dries in six steps within a minute and a half: darker, browner, dull.

**It ends where the thing ends that it is on.** Its picture is about three times as wide as the drop's own mark, so up to 5 x 5 points are laid on the surface with rays, one stain in each frame. A point with nothing below it goes back to the edge.

**The material of the stains is that of one of the game's crates:** the game only has the kinds of a shader that its own materials use, and that one is cut out by its picture. All else is a copy of the suit's.

## Limits

240 globules (20 s each), 40 stains, 8 of them from one injury, 6 clouds, 60 bits (30 s). The oldest makes room; a seventh cloud isn't made, but soot and the grey puff take the place of the oldest red one. When an injury has its 8 stains, the nearest one grows instead, up to half a metre. All of them are dials, in `src\Core\Dials.Blood.cs`, for the [dev menu](design/dev-menu.md).

**What the most of it costs** (run Senses 154 on one PC, 31 December 2026): 0.52 ms a frame with old drops, 0.55 with frozen ones, and 0.62 with a body cut in two and an arm that comes off again and again, on top of 5.59 ms without any. A limb that comes off makes no longer frame than there was before it. The new look may take at most 0.3 ms more than the one of 0.53.0 (the owner's limit, 26 December 2026). Whether it does isn't known, as the old look was never measured. If blood has to cost less one day, look at the large frozen lumps first: they have 240 to 360 points, about every third drop is one, and the particles are put together anew in every frame. Fine ones only from 2.5 cm on would halve them. Then coarser shapes, and in the end strands without films. Fewer plans save memory, but nothing in a frame.

Stains are thin sheets of our own, as the game has decals switched off. They aren't hung on the ship's part but follow it: a part is cut, saved and compared, and must not have anything of ours in it. When the part is gone, so are they.
