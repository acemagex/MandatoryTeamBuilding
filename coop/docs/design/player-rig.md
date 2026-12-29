# The player's body: rig, animation, ragdoll, gore and sound

A spike of 2026-12-22. It answers how the space suit gets bones, how animations made in Cascadeur reach it, and how it goes limp, is cut and is heard. The code behind it is in `prototypes/player-rig/`: it proves the parts, and is not the feature. Pictures and extracted files are in the ignored `local/` folder.

Each statement says how it is known: **read** (in the game's files or code), **offline** (our code ran on the game's real data outside the game) or **in the game**.

> **Two game runs were made on 2026-12-23,** of 121 and 97 seconds. They confirm the rig, clips, cuts, holes, limp bodies, halves, sound, cryo, glass and the own body. Still **not seen in the game:** flames and electricity on our body (the wrong effects were tried), stains (the game's renderer has no decals), and how a grappled body is pulled. Each has a corrected answer below, to be tried in its build step. The pictures are in `local/pictures/run/` and `run2/`.

> **The spike's build is retired since 2026-12-24.** Its game runs are done, and [the player's body](player-body.md) has taken its place, in `src/` since 2026-12-25. `build.ps1` read a list from the mod's `build.ps1` that the new compiler made superfluous. The last version with that list is `d86b270`; it should still build there, which hasn't been tried. **Still in use:** `glb2clip.py`, `clip_check.py` and `suit.qrigcasc`, for [new clips](animation.md).

## In short

The suit the mod shows today can be made to bend, with the game's own skeleton, without Unity Editor and without shipping any file of the game's. It works in the game: four players in their colours, with tools and stickers, bend, go limp, come apart and are heard, for about half a millisecond per frame more than today's stiff suits. How it feels with real movement and real players is still open.

| Question | Recommendation |
|---|---|
| Model | Keep the suit the mod shows now. The game's animated body is full, but much cruder |
| Rig | The game's skeleton under our suit, with bone weights worked out on each PC while loading |
| Animation | Cascadeur → `.glb` → a small file of our own → our own player for it. No Unity Editor |
| Reaching (IK) | Our own two-bone solver. `BBI.IKLimb` is unused, and Animation Rigging needs the Editor |
| Ragdoll | 11 bodies, stiff joints, on the layer "Salvaged", without any ship-part script |
| Cutting | Our own plane cut and hole, on a second thread. Bone weights survive it |
| Sound | A sound bank of our own, written by our code, played by the game's Wwise |
| Effects | The game's fire, electricity and cryo graphs on our body; blood from particles and thin meshes |
| Own body | Our suit without sleeves, helmet and chest plate, under the game's own arms. It stays behind when the view turns down |

## 1. The model

**Answer: only one model is a full body with bones, `unit_player.fbx`, and it looks worse than what we have.**

Everything is in the bundle `player-base` and loads by its catalog key (read).

| Asset | Bones | What it is |
|---|---|---|
| `Models/unit_player.fbx` | Yes | The game's own full body. Two skinned meshes: `geo_suit` (40,471 points, 29 bones, with helmet, without arms) and `geo_arms` (8,816 points, 50 bones, all fingers). Humanoid avatar `unit_playerAvatar` |
| `Core Systems/Player.prefab` | Yes | The player itself; the same two meshes, driven by `AnimCtl_UnitPlayer`. Both are switched on, under one's own camera: see section 9 |
| `Models/CharacterHands.fbx` | Yes | First-person hands and cuffs only, on an older skeleton |
| `Models/Character_V1_Full.FBX` | No | Loose pieces, no weights |
| `PRF_Shipbreaker_BodysuitMesh_HabVersion.prefab` | No | The suit from the Hab, which the mod shows. Six pieces, 92,883 points without its backpack, 2048 textures. All readable |

`geo_suit` has a flat body material without textures. Shown to other players it would be a step back from the Hab suit: see `local/pictures/suits-front.png`, which has both side by side.

**The clips.** 70 of them. The `anim_player_*` clips are humanoid ("muscle") clips for the whole body: idle, idle with the cutter, thumbs up, fire (start, loop, death), electricity, cryo, suffocation, generic deaths and reactions, 1.5 to 18 s long. The older ones (`Grab`, `Float`) move an older skeleton and are of no use. The limb masks belong to the controller's four layers.

**On our suit, from outside** (in the game): all ten tried play without a fault and look natural from the waist up, fingers too. The legs hang and hardly move, the same in every clip. So they do as first versions of fire, electricity, cryo and suffocation, with legs moved by our code.

## 2. The rig

**Recommendation: the game's skeleton and avatar, the Hab suit's meshes, and weights worked out by our code while loading.**

| | The game's body as it is | **Its bones, moved onto the Hab suit** | Bones and weights of our own |
|---|---|---|---|
| Looks | Flat, crude | As today, and it bends | As today, and it bends |
| The game's clips | Yes | Yes, the avatar fits | Only after making an avatar |
| Fingers | Yes | Yes | Much hand work |
| Colours, stickers, tools | Redo all | Keep working | Keep working |
| Effort | Small | Medium, mostly done here | Large |
| Main risk | Ugly | Creases at armpit and hip | Weights by hand, without an editor for them |

How it works (`SkinFit.cs`, `Body.cs`):

1. The game's arms are in an A-pose. They are turned until their fingertips lie in the Hab suit's gloves. The turns are fixed numbers, found once by fitting; the fingertips land within 1 cm (offline). **That was measured to the nearest skin of any finger, and most were in the wrong one.** The gloves have [joints of their own](player-body.md#the-suits-own-hand) since.
2. Each point of the suit takes its weights from the six nearest points of the game's body that face the same way.
3. The sleeves and the chest nearly touch. A sleeve may only take weights from the arm and the chest only from the chest: the code tells them apart by which piece of cloth a point is connected to below the armpit. Without this rule cloth tore at the armpits.
4. Stiff parts stay stiff: the helmet follows the head, the chest plate and the pouches follow the ribs, the thruster pack hangs on the upper back.

It takes 1.3 seconds, once, on a second thread, plus 0.13 seconds for the meshes, spread over five frames (in the game). Nothing of the game's is stored or sent: each PC works it out from its own files.

**Test poses** (offline): arms up, a tuck, a reach. They look right from the front and the back: `local/pictures/poses-front.png` and `poses-back.png`. In the game's light the standing suit looks the same as today's. All parts take the players' colours, and tools and stickers sit exactly in the hand.

**Cost** (in the game, two rounds of two seconds each; no modpack server or build ran, but other programs used 10 to 40% of the processor; the graphics card was the limit):

| Four figures | Average per frame |
|---|---|
| Nobody shown | 10.0 and 10.4 ms |
| Stiff suits, as today | 10.3 and 10.3 ms |
| On bones, standing still | 10.8 and 10.8 ms |
| On bones, our clip | 10.8 and 10.8 ms, of which our code 0.2 ms |
| On bones, a clip of the game | 10.8 and 11.3 ms |

**Hard poses from close by** (offline and in the game: both arms straight up, an arm across the chest, knees drawn up to the hips). Nothing tears and no limb gets thin. From a few metres away nothing looks wrong. Three faults show from close by:

- **Cloth pokes through what lies on it.** A jagged edge at the top of the leg guards with the knee bent, and patches on the straps at the chest and thighs. Each layer looks up its weights for itself, so they slide past each other by up to 28 mm.
- **The straps fold at the shoulder** when the arm goes straight up.
- **The cloth's picture is smeared below the armpit** when the arm is up or across, because the skin there stretches most.

Giving pads and straps the weights of the cloth below them was tried, and is worse: the straps are pulled into the sleeve. B1 leaves out the cloth that lies deep under a pad, and gives the cloth under the shoulder pads the pad's weights ([what is done about each fault](player-body.md#the-shoulders)). A third of a raised arm's turn in the collarbone makes no visible difference to the skin.

**What stays as it is.** Colours: the same materials on the same meshes, so `Wardrobe`'s painted copies fit. Tools and their stickers: `Gear.Make` hangs the tool on the suit; it hangs on the hand bone instead, and the stickers hang on the tool. The game's twist bone in the forearm must be turned by half of the hand's roll, or the wrist wrings (`Body.Twist`).

**For the refactor's step 12 (named points).** Points the rig gives: eyes, head, chest (`rig_spine2`), pelvis, both hands, both feet, front of the tool. Everything else should ask for these.

**For the netcode.** A cut is sent as a plane in a bone's space, so bones need fixed numbers. Use the numbers in the bone list below, never the order in which Unity lists them.

## 3. From Cascadeur into the game

**Recommendation: `.glb` → `glb2clip.py` → a compact file → `Clip.cs` puts it on the bones. No Unity Editor.**

Why not Unity's own clips: a game that is already built cannot make them. `AnimationClip.SetCurve` works at run time only for "legacy" clips, which do not work with an Animator.

What was proved (offline): Blender stood in for Cascadeur and wrote a `.glb` with 51 bones moving. After our converter and our player, 3,111 joint positions were compared with Blender's. The furthest was 0.27 mm off. Two seconds of 51 bones take 20 KB, before compression.

In the game the furthest is 0.28 mm off. The first run had 10.4 mm at a fingertip: the skin's pose has the fingers up to 9 mm elsewhere than the T-pose, so the player has to put the bones in place and not only turn them.

**The format.** Name, frames per second, looping or not, bone names. Per frame: how far the pelvis moved (0.2 mm steps) and each bone's turn since the T-pose (6 bytes). Turns count from the T-pose in the body's own space. Bone axes therefore do not matter: only the names, the joint positions and the shared T-pose must agree. This is the property that makes the route robust, as every tool turns bone axes its own way.

**What Unity Editor 2020.3.35 would add.** Asset bundles, so: real clips and Animator Controllers with blending, our own shaders, our own Visual Effect graphs, and prefabs laid out by eye. Not needed for the rig, clips, ragdoll or cuts. It would help most with effects (section 8). Nothing here depends on it.

## Animating in Cascadeur: everything in one place

For the session that makes the clips. **It has been done since: [Animating the suit](animation.md) has the steps that work and what turned out different.** For this spike no scene was opened in Cascadeur. The file formats were checked against a real export of Cascadeur 2026.3 from the modpack.

### The files

| File | What | Where it comes from |
|---|---|---|
| `suit.glb` | The Hab suit on its bones, in the T-pose | **The one to use has 53 bones and corrected hands,** and [the bench of the player's body writes it](player-body.md#the-suits-own-hand). `clip_check.py` and the tools in `prototypes/suit-moves/` take either: a joint that a pose or clip doesn't name, such as `thumb0`, turns with the one it hangs on. **An export made on the 51 bones doesn't pass `clip_check.py` with this suit:** its finger joints were up to 4 cm elsewhere, and the check says so. The first one, with 51, was made on 2026-12-23 by the game run (`build.ps1 -Short`, then `run.ps1`), with the thruster pack. `GlbTest.cs` makes one without the pack from extracted shapes; its joints are the same. It holds the game's meshes: it stays in `local/cascadeur/` and is never committed |
| `prototypes/player-rig/suit.qrigcasc` | Which of our bones is which in Cascadeur's own biped rig | Ours, committed. Names only |
| `glb2clip.py` | Turns an exported `.glb` into our clip | Ours. Plain Python |
| `clip_check.py` | Checks a clip and draws it on the suit, without the game | Ours. Needs numpy, which Blender's Python has |

### Scale, axes and rest pose

- **Scale: centimetres.** Cascadeur takes the numbers in a `.glb` as centimetres and writes them back the same way. It converts nothing. So `suit.glb` is 100 times larger than the game's metres, and AutoPhysics sees a person of 1.8 m. `glb2clip.py` recognises both and says which it found.
- **Axes:** Y up. The body faces +Z, its **left** hand is at +X. The game has right at +X, so the converter mirrors X: a turn (x, y, z, w) becomes (x, −y, −z, w).
- **Rest pose:** T-pose. No bone has a turn of its own there, so every bone's axes are the scene's axes.
- **Frames:** 30 per second. The game blends between them.
- **Clips turn bones and move the pelvis.** Nothing else survives: no stretched limbs, no scale. `glb2clip.py` warns when a bone moved away from its parent.
- **Left out:** the twist and helper bones (`*_twist*`, `*_stretchtracker`, `*_track`, `*_base`, `*_tip`). Our code drives them.

Main joints in the T-pose, in metres as the game counts (left mirrors right). The numbers are those of `Bones.cs`; files only have the names:

| Number | Bone | On | x, y, z |
|---|---|---|---|
| 0 | `rig_pelvis` | – | 0.00, 0.92, −0.02 |
| 9, 10, 11 | `rig_spine1` to `3` | pelvis | height 1.08, 1.30, 1.48 |
| 31, 32, 33 | `rig_neck1`, `rig_neck2`, `rig_head` | `rig_spine3` | height 1.56, 1.64, 1.71 |
| 34 | `rig_right_collarbone` | `rig_spine3` | 0.05, 1.43, 0.01 |
| 35 | `rig_right_shoulder` | collarbone | 0.21, 1.47, −0.08 |
| 36 | `rig_right_elbow` | shoulder | 0.52, 1.46, −0.16 |
| 37 | `rig_right_hand` | elbow | 0.73, 1.48, −0.08 |
| 38 to 52 | `rig_right_hand_index1` to `3`, `middle1` to `3`, `pinky1` to `3`, `ring1` to `3`, `thumb0` to `2` | hand | [the suit's own](player-body.md#the-suits-own-hand) |
| 5, 6, 7, 8 | `rig_right_hip`, `_knee`, `_foot`, `_toe` | pelvis | height 0.88, 0.45, 0.11, 0.03 |
| 1 to 4 | the left leg | pelvis | |
| 12 to 30 | the left arm, in the same order as the right | `rig_spine3` | |

### Building the rig

1. List the open tabs first.
2. Ask `scene.info`. It must say `"export": true`, or there is no way to get a clip out. Never work around the licence.
3. New tab, import `suit.glb` with `enter_rig_mode=true`.
4. Build Cascadeur's stock `Biped` from `suit.qrigcasc`. The modpack's `tools/cascadeur-minecraft-rig.py` shows the calls. **Take the calls, not its settings:** stock physics table, plain `BipedSettings()`, no arms-down fix. Its clamps are for stiff blocky mobs.
5. Save as `local/cascadeur/suit.casc`, and branch every clip from it.

`rig_spine3` and `rig_neck2` have no part in the biped rig. They follow the chest and the neck, as in Cascadeur's own mapping for Unreal's figure. The thumb had two joints here; since 2026-12-24 it has the three that Cascadeur wants.

### Zero gravity

AutoPhysics assumes 980 cm/s² and a floor at height 0, and corrects towards a body that stands or falls. For drifting, turning and reaching, that correction must be off. Key those by hand, with AutoPosing and secondary motion only. Turning in place must come from arms and legs moving the other way, as a real astronaut does. Cascadeur can show the centre of mass: it has to stay put unless a hand or foot touches something. Gravity can be set to 0 after all, which this report first denied, but we still leave AutoPhysics out: [why](animation.md#what-cascadeur-really-does).

### Exporting and checking a clip

1. Export with `import_export.export(objects="all", frames="all")` to `local/cascadeur/<clip>.glb`. The suit has to be in the export: the T-pose is read from it.
2. Convert it. `--loop` leaves out the last frame, which must be the same pose as the first:

   ```powershell
   python prototypes\player-rig\glb2clip.py local\cascadeur\drift.glb local\cascadeur\drift.clip --loop
   ```

3. Check it and look at it, without the game. This takes one to two minutes:

   ```powershell
   & "C:\Program Files\Blender Foundation\Blender 5.1\5.1\python\bin\python.exe" prototypes\player-rig\clip_check.py local\cascadeur\suit.glb local\cascadeur\drift.clip local\cascadeur\drift.glb --sheet local\cascadeur\drift.png
   ```

   It says whether the rest pose is ours, how far any joint is from where Cascadeur had it (more than 5 mm is wrong), how far a loop jumps at its seam, and where skin stretches. The picture shows eight moments from the front and the side.
4. Keep the `.casc` file and the `.clip` in the repo: both are our work. The `.casc` has the suit's mesh in it, so **commit it only without the mesh**. Until that is solved, it stays in `local/` with a copy that the owner keeps.

Tried with a stand-in for an export (51 bones, 61 frames, in centimetres): every joint within 0.3 mm.

### The game's clips: what to keep, what to make

They play only in the game, and Cascadeur can't open them. All ten tried look good above the waist. In all of them the legs just hang.

| The game's clip | Length | Verdict |
|---|---|---|
| `fire` start, loop, end | 1.5, 4.2, 1.0 s | **Keep.** Arms shield the helmet. Our code moves the legs |
| `electrical` start, loop, stop | 0.1, 0.4, 2.4 s | **Keep.** Cramped arms, right for a shock |
| `cryo` start, loop, stop | 10.6, 0.7, 6.3 s | **Keep** for now. The start is long for others to watch |
| `death_asphyxiation` | 18 s | **Keep.** Hands at the helmet, slowly going limp |
| `fire_death`, `electrical_death` | 8, 6 s | **Keep** as a first version, then the body goes limp |
| `generic_react` | 6 s | **Keep** for any other pain: both hands grab the helmet |
| `thumbsup` | 2 s | **Keep** as a gesture |
| `died_generic`, `died_fast_generic` | 1 to 8 s | **Not needed.** A limp body does this better |
| `idle`, `idle_cutter` | 4 s | **Replace.** Made for one's own eyes: from outside the arms float in front of the chest without a reason |
| `grab`, `air_grab`, `tools`, `dc_*`, `det_*`, `pushbutton`, `turnkey`, `airlock`, `fix_radio` | – | **Not tried.** Reaching by code covers most of them |
| `Floating`, `PushOff`, `Stow`, `Throw`, `Grab` and other old ones | – | **No use.** They move an older skeleton |

**To make in Cascadeur:** drifting; thrusting forward, back, sideways, up and down; braking; turning and rolling; bracing on a wall and pushing off; switching tools; putting out a fire on oneself.

**First test moves for the owner** (a suggestion): a drifting loop of 4 s, thrusting forward (start, hold, stop), and switching tools with the upper body only. Together they try a loop, a sequence and a layer.

### What the modpack's Cascadeur guides give us

| Carries over | Does not |
|---|---|
| The bridge (`tools/cascadeur.js`) and its rules: one heavy scene at a time | The Blockbench and GeckoLib steps at both ends |
| Never `rigging.quick_rig`, `pose.set(autoposing=true)` or `rig_mode.on.*` | Footfalls, strides, ground speed, foot-slide checks |
| Wait for "Autophysics core finished" before `physics.snap()` | The arms-down rig fix: ours rests in a T-pose |
| Its quaternions are (w, x, y, z) | Stiff blocky clamps. This body has collarbones, two neck bones and fingers |
| Extra glTF data is lost on export, so nothing may depend on it | |

## 4. Hands, feet and head (IK)

**Recommendation: our own, about 15 lines: `Body.Reach` and `Body.Look`.**

| | Verdict |
|---|---|
| `BBI.IKLimb` | Ships, but nothing in the game uses it (read). An unknown script with no upkeep |
| The humanoid IK of the Animator (`OnAnimatorIK`), used by the game's own `IKHandler` | Works only with an Animator Controller running. We cannot build one without the Editor |
| `Unity.Animation.Rigging.dll` | Ships unused. Meant to be laid out in the Editor and needs a playing Animator graph |
| **Our own two-bone solver** | An arm or leg is two bones and a goal: exact, no search, works after our clips and on every limb |

Order each frame: clip, blend, reach, look, twist. Hands take goals from what the netcode knows: the grip on a part, the tool, the wall under `Catching`. A leg takes one when pushing off. The head turns to where the player looks, spread over two neck bones and the head, at most about 60° off the chest; past that the chest follows.

In the game the solver hit every point within reach exactly (0.0 mm). In three of the four poses a point lay out of reach, and the hand stopped 8 to 14 cm short, stretched towards it.

**The arm is short: 55 cm from shoulder to wrist.** The game lets a player hold things further away than that: in the check, the hand held a body whose chest was 1.25 m from the eyes. So for other players the chest has to lean and turn towards a held part before the arm reaches for it.

## 5. Limp bodies

> In the mod since 2026-12-25: [how it is built](player-body.md#limp-bodies-b7).

**Recommendation: 11 bodies with stiff, damped joints, on the layer "Salvaged" (20), with nothing of the game's ship-part scripts.**

| Body | Mass, kg | Joint to | Bends (°) |
|---|---|---|---|
| Pelvis | 16 | – | |
| Chest, with the pack | 30 | pelvis | −15 to 45, sideways 20, twist 25 |
| Head | 8 | chest | −25 to 30, sideways 20, twist 45 |
| Upper arm, twice | 4 | chest | −140 to 40, sideways 80, twist 45 |
| Forearm and hand, twice | 4 | upper arm | 0 to 120, almost nothing else |
| Thigh, twice | 12 | pelvis | −95 to 20, sideways 30, twist 20 |
| Shin and boot, twice | 9 | thigh | 0 to 110, almost nothing else |

**Why it is not floppy.** Floppy ragdolls have limits and nothing else. These joints also have a drive that pulls them slowly to the suit's rest shape, as a pressurised suit does, and damping of almost half the drive. A blow bends the body, and it comes back over a second or two.

The masses add up to 112 kg, a person in a suit. If that is more than a starting grapple pulls well, scale all of them down together.

**In the game,** four bodies side by side, each after another blow, for seven seconds:

| Stiffness (Nm per radian) | Drag | Energy after 0.3, 2 and 7 s | Joints apart at most |
|---|---|---|---|
| 8 | 0.02 | 40, 22, 18 J: goes on tumbling | 19 mm |
| **20** | 0.1 | 9, 2.3, 0.5 J | 19 mm |
| 45 | 0.1 | 7, 2.2, 0.5 J | 18 mm |
| **20** | **0.1, after 3 s 1** | 19, 12, 0.0 J: at rest | 2 mm |

**Use 20 with a drag that rises.** The bodies bend like people in suits, not like rags. The slowest frame took 23 ms, pictures included.

**Kept apart from ship parts** (read, all in the game's code):

| The game's | Why it ignores a body |
|---|---|
| Cutter and stinger | Their layer masks leave out "Salvaged". The code also wants a `StructurePart` |
| Scanner | It sees the layer, but skips anything without a `StructurePart` above it |
| Processor, furnace, barge | `SalvageAcceptorVolumeBase.OnTriggerEnter` returns at once without a valid `EntityBlueprintComponent`. A body flies through unharmed: our own check has to give the furnace death |
| Crushing | Its mask leaves the layer out |
| Tethers | Their mask leaves the layer out. For tethered bodies, use layer "Grabbed" while a tether is aimed |

**Our own code has to push it.** The game's main blast code (`ExplosionSystem`) looks only for the layers "Default" and "Surface_NoAttach". Decompression and the barge's pull act only on entities. A body feels none of them, so a blast that throws players must also throw bodies, limb by limb. The barge's slow pull towards the processors is missing too, which suits "bodies stay in the bay".

**Kept open:** hands and grapple. Both masks include the layer, and `GrapplingHook.IsValidHookable` asks only for a collider, a mass in range and a distance.

**In the game:** the left hand takes hold of the chest and keeps it, with no joint coming apart. The grapple aims at the body and accepts it, and the cutter refuses it. It then holds on to the chest, with its beam, until the button is released. Whether it **pulls** the body well is not shown: the check turned the camera, but the game turns the player itself in every frame, so the view never moved, and the body stayed at 6.09 m. B7 has to try that with a player at the controls.

**With the netcode.** One PC simulates; the others move every bone and simulate nothing. The netcode design found that the game counts a moved ("kinematic") body as 50,000 kg in impacts, so on those PCs the body's colliders must not touch loose parts. Drag has to rise with time, or a body never comes to rest: the run compares 0.02, 0.1, and 0.1 that rises to 1.

## 6. Cutting and holes

**Recommendation: our own cutter on the posed mesh, on a second thread (`Slicer.cs`).**

- **A plane cut:** every triangle goes to one side or is split. The open edge becomes outlines, each outline is filled. A cut at the waist and one through both thighs both give the right number of caps.
- **A hole:** the same split, by the distance to a line instead of a plane, plus a red tube between the entry and exit. It follows sloped skin, and looks like a hole through the limb instead of a decal. In the game it goes on moving with the leg. The tube shows. At a shallow angle one mostly looks through the hole, so it needs a rim of blood to be seen from afar.
- **Bones survive.** Each new point remembers which two old points it lies between, and so gets its weights. The caps take theirs from the nearest edge.
- **Meshes:** all of the suit's meshes are readable, which slicing needs.

Speed (offline, 117,718 triangles): 6 to 13 ms for a cut, 5 to 10 ms for a hole.

Giving both halves their weights takes 32 to 59 ms more (offline). All of it can run on a second thread, so a frame only pays for reading the pose and making the new meshes.

In the game: 9 to 18 ms for the cut and 19 to 26 ms for the weights, on the second thread. The main thread pays 1.3 ms for the pose (3.7 the first time) and **19 ms for the new meshes. That is a visible hitch.** In the second run other programs kept the processor full, and these steps took up to three times as long. The feature has to work out the tangents on the thread too, and make one mesh per frame.

**A hole and a cut in two need different handling:**

| | A hole (stinger) | Cut in two (splitsaw) |
|---|---|---|
| Hits | One bone | Many bones |
| Cut on | The body at rest, with the line moved into that bone's space | The body in its pose at that moment |
| Why | It comes out the same on every PC, whatever pose each one shows. Nothing has to be read back | The plane crosses the body as it is |
| Afterwards | An ordinary body, which goes on moving with the hole in it | Two pieces. The pose of that moment becomes the one the skin counts from, so nothing jumps |

**Halves must forget the other half's bones.** Skin near a cut follows bones on both sides. Left alone, it would stretch between the pieces like gum. So each half keeps only its own bones, and where nothing is left, the nearest own bone takes over. Checked for cuts at the waist, a thigh and the neck: no point follows a lost bone (offline, `WoundTest.cs`). In the game a limp body sawn in two drifted apart cleanly: no bone shared, skin stretched by 27 mm at most, no joint apart.

**The splitsaw** already sends its sweep as four points (`CutFlash`): from A to B at the start and at the end. Those give the plane. `Harm.cs` finds the moment the sweep reaches the player. The ragdoll joint nearest to the plane is removed, and the bones on each side of it go with that half. The host decides this once and sends the list, as the netcode design asks. Two PCs may show slightly different poses at that moment, so the host's pose (about 55 bytes) has to travel with the cut, or the halves would differ.

**Left open:** a cut along the whole body also opens the helmet, which is an empty shell. Either a head goes inside, or helmets are never cut lengthways. See the decisions.

## 7. Sound

**Recommendation: our own Wwise bank, written by our code from plain samples (`OurBank.cs`).**

| Way | Verdict |
|---|---|
| Unity audio | Switched off in the game's build (read). `AudioSource` stays silent |
| **A bank of our own** | Works. No Wwise tool needed: our code writes the file format (version 135) |
| External sources | Only one speech event accepts them, and it is on the speech bus. Not worth it |

Proved with the game's own sound engine outside the game (offline): the bank loads, its events play, and they follow the game's settings. At half the effects volume the sound is exactly half as loud, and at zero it is silent; the master volume silences it as well. A placed sound pans left and right and fades with distance. This works because our sounds go into the same bus as the game's `sfx_helmet_shatter`.

In the game the bank loads next to the game's own (`AK_Success`), and a flat and a placed sound both play for their full half second. Nobody listened to them.

**Events that exist already.** Most player sounds are flat, made for one's own ears. For other players use the placed ones, or our own.

| For | Placed in the world | Flat, for the player themselves |
|---|---|---|
| Death | | `sfx_player_death_` + `HelmetShattered`, `crushed`, `cryo`, `electricity`, `explosion`, `flame`, `furnace`, `impact`, `oxygen`, `processed`, `radiation`, `OutOfBounds`; `vo_player_death_exertion` |
| Impact | `sfx_phys_obj_helmet_impact` (40 m), `sfx_dirtyAir_impact_s_body`, `_m_body`, `_s_visor`, `_m_visor` (40 m) | `sfx_player_impact_generic_small`, `_medium`, `_large`, `sfx_player_squishy_collide`, `vo_player_grunt_impact_minor`, `_medium`, `_major` |
| Fire | `sfx_env_hazard_flame_*` | `sfx_player_damage_flame_loop` and `_stop`, `sfx_player_fire_dmg_hand_shake`, `vo_player_grunt_flame_*` |
| Electricity | `sfx_env_hazard_elec_arc` (20 m) | `sfx_player_damage_electricity_loop` and `_stop`, `sfx_player_elemental_dmg_hand_seize`, `vo_player_grunt_electric_*` |
| Suit leak | `sfx_player_suit_sprayed` (10 m, until stopped) | `sfx_player_suit_sprayed_2D`, `sfx_patch_kit_repairing`, `sfx_player_suit_shutdown` |
| Glass | `sfx_hazard_vaporize_glass_medium` (25 m) | `sfx_helmet_shatter`, `sfx_player_impact_glass_helmet` |
| Cryo | `sfx_hazard_vaporize_cryo_small`, `_large` | `sfx_player_damage_cryo_loop` and `_stop` |

Nothing fits flesh, bone or blood. Those have to be recorded or made, with their origin noted.

## 8. Effects

All of these are in the bundle `vfx` (read).

| Effect | Use for us |
|---|---|
| `FX_Fire_01`, `FX_Electricity_01` | **Yes.** The game puts them on burning and live ship parts. They start their flames and sparks on a surface (`PositionMap`), and the game has a helper that makes one from any mesh: `PointCacheUtilities.SetVFXPointCacheFromMesh`. Read, not yet seen on our body |
| `FX_Cryo_01` | **Yes,** the same way: frost and mist around the whole body (in the game). Making the surface takes 14 to 22 ms, once per body |
| `FX_Cryo_Shatter_01` | **Yes,** as it is: lit shards that drift apart (in the game) |
| `FX_Player_Fire_*`, `FX_Player_Electric_*` | **No.** They are a ring around the player's own view. They offer the same `PositionMap`, but nothing in them reads it. In the game: a small red ring at the feet, and no sparks to be seen |
| `FX_ShatteredGlass_Helmet_01` | **The mesh only.** A cracked pane with a hole in it, 902 points, and it looks good (in the game). We move it, or use its pieces as particles |
| `FX_VisorCrack*` | **No.** Flat pictures in front of one's own eyes. Other players need a crack on the helmet itself: a thin mesh over the visor |

**Two kinds of addresses.** Fire, electricity and cryo for parts load as `Assets/Content/Prefabs/Core Systems/Elemental/FX_Fire_01.prefab`. The glass loads as `Prefabs/Approved/FX_ShatteredGlass_Helmet_01.prefab`, without `Assets/Content/Art/FX/` in front, although its file lies there.

Take only the graph out of these prefabs. Their scripts (`FXElement`, `FXDespawnTimerEvent`) belong to the game's own systems.

**Blood without Unity Editor.** The game has no blood or liquid of any kind (read). What it does have is enough:

- **Globules:** Unity's particle system, drawing small spheres with a dark red, very smooth copy of a material we already load. They need no gravity, slow down, and stick where they hit. In a leaking atmosphere they drift; in vacuum they boil (grow, then turn to mist) and freeze (turn dull and light). Both are only changes of size and colour over time.
- **Stains: thin meshes, not decals.** The game's renderer has decals switched off in all four of its quality settings (`supportDecals` is 0 in `LynxHDRP_PC_Low`, `Medium`, `Default_Editor_High` and `Ultra`; read). A `DecalProjector` starts without an error and draws nothing, on a wall and on a suit (in the game). The game's own artists put scratches on thin meshes with a cut-out picture (`M_Bay_Scratches_Decal`, an ordinary `HDRP/Lit`, can be loaded). So do we, with a copy of that material and a splash drawn by code:
  - **On a wall:** a small patch, a millimetre above the surface, hung on the wall's part so that it leaves with it.
  - **On a suit:** the triangles around the wound, taken from the suit with their weights and moved out by a millimetre. The patch bends with the body. `Slicer.cs` already finds these triangles for a hole.
- **Mist:** the smoke material the jets already use, tinted red.

**In the game:** globules leave the neck, slow down and hang in space, without any error. They look good for a first try, but are too even in size. The mist is faint.

**Limits to set from the start:** how many globules and stains live at once, oldest first, and all of it behind the gore setting. "Reduced" can keep the bodies and drop globules, stains and flesh.

## 9. The own body

The owner decided that players see their own body when they look down.

**Answer: the game already has a body under the camera. What is missing is that the view can turn away from it.** Our suit takes its place, and stays behind when the view turns down.

### What the game does (in the game)

- **One camera draws everything,** with a near plane at 0.06 m and a view of 72° from top to bottom. (The prefab says 0.15 m and 50°, but `CameraInitSystem` sets other values at the start.) The first-person arms and tools have no camera of their own: they are in the same picture and the same depth as the ship.
- **The player's prefab has a whole body in it,** switched on: `geo_suit` in plain grey and the thruster pack, both casting shadows. Its helmet has an invisible material, and a second helmet casts only a shadow. The arms (`geo_arms`) hang on the same skeleton.
- **Nobody sees it, because looking down doesn't exist.** `OrientationController` turns the whole player with the mouse. The body turns along and always stays below the picture.

All of this is on while playing: `geo_suit`, the pack and the arms, each with shadows.

### Which body is shown

| | Verdict |
|---|---|
| The game's grey body, made to stay behind | It shares its skeleton with the arms, so the arms would swing away too. Not in the player's colours |
| **Our suit on a skeleton of its own, with the game's arms** | Every first-person animation stays: tools, switches, grabbing, patch kit |
| Our suit with our arms as well | All first-person animations would have to be made again |

- **Doubled arms:** our own-view copy has no sleeves and gloves. Every triangle that follows an arm bone by more than half is left out. The game's arms begin at the shoulder, 25 cm below and 8 cm behind the eyes in the rest pose, and turn with them, so that end stays out of view.
- **The arms' colour:** the game's arms keep their own look, next to a suit in the player's colours. Painting them is a small extra step, not needed at first.
- **The head** is left out: no helmet, and no piece that comes within 20 cm of the eyes.
- **If ours can't be made,** the game's body is simply left on, as today.

### The near plane

Worked out from the real suit with the real camera, with bent legs (offline; pictures in `local/pictures/own-view.png`). "Down" is how far the view is turned down from the hips.

| | 40° | 60° | 75° | 90° |
|---|---|---|---|---|
| **Only the neck bends, everything but sleeves:** share of the picture | 20% | 54% | 56% | 47% |
| triangles cut open by the near plane | 5 | 50 | 30 | 104 |
| **The spine takes 40%, everything but sleeves:** share of the picture | 3% | 17% | 30% | 48% |
| triangles cut open | 0 | 0 | 36 | 45 |
| **The same, without whole pieces that come within 20 cm:** share of the picture | 3% | 17% | 30% | 48% |
| triangles cut open | 0 | 0 | 0 | 0 |

**The last rule holds:** no open edge at any angle. The suit consists of 88 pieces. The collar's pieces go as a whole; only the cloth itself, one piece from collar to boots, is cut by distance.

In the game, a first version (everything within 30 cm gone) sat rightly below the game's arms and tool at 0°, 65° and 85°, and nothing of it showed at 0°. But of the chest plate only the lower edge was left, hanging in space. Hence the rule of whole pieces.

### The chest plate

At 65° its top edge is a hard, wide shelf across the picture. It is one solid piece of 32 × 37 cm, about 23 cm from the eyes, so it can only stay or go as a whole. **Leave it out, and let the spine take 60% of the turn.** Share of the picture that the body covers (offline, picture in `local/work/own-variants.png`); the near plane cuts nothing in any of them:

| View turned down by | 30° | 45° | 65° | 85° |
|---|---|---|---|---|
| With the plate, as above | 0% | 5.2% | 21.5% | 41.4% |
| Without the plate | 0% | 0.4% | 8.5% | 23.5% |
| **Without the plate, the spine takes 60%** | 0% | 0.1% | 6.7% | 16.6% |
| With the plate, the body 10 cm further back | 0% | 0% | 5.4% | 15.8% |

In the game (`local/pictures/run2/suits-rigOwn*.png`):

- **Without the plate, 60%:** at 45° nothing shows. At 65° one sees thighs and knees, at 85° also the belt and the hose. It reads at once as one's own body, and nothing stands in the way of the work.
- **Without the plate, 40%:** the same at 65°. At 85° the yellow belly bulges into the picture.
- **With the plate, 10 cm further back:** nearly as good at 65°. At 85° the plate is a grey hump along the lower edge.

The plate still has to cast its shadow.

### Shadows and the lamp

- The game's grey body and its pack are switched off, or there would be two shadows.
- Our visible part casts its own. Pack and collar come back as a second mesh that casts only a shadow. The game's arms and its shadow helmet stay.
- The helmet's lamp sits beside and above the eyes and casts shadows. Looking down, it lights the body and throws the shadow of chest and knees on what is in front. That is right, but may be too much: look at it in play.

### How it moves

A person who turns their head doesn't turn their body, and in zero gravity nothing turns it back. So:

1. **The hips stay** when the view turns, up to 80° down, 30° up and 45° to each side. Past that the view drags them along. The spine takes 60% of the turn, the neck the rest, and the eyes stay exactly where the game has them.
2. **They catch up, in about half a second, as soon as the body is used:** thrust, brake, roll, the key that levels the view, or a grip on something.
3. **While a tool is aimed or a part is held, the limit is 35°.** Nothing is in view then. Without this rule the player's own chest would cover up to a third of the picture just when they cut something below them.
4. **Legs** hang bent and trail behind the movement: the same code as for other players.

The body's edge appears at about 45° down, and at 65° it fills a fifteenth of the picture.

**Others must see the same.** The rule needs only the view and the thrusters, and both are sent already. Every PC runs it for every player, on the shared timeline. So no new message, and a beam that hits a leg hits it where everyone sees it.

**It is only for the eyes.** The game's player is a ball of 0.32 m, so legs go through walls. Pulling the feet up in front of a wall belongs to "moving by code", for all players alike.

### Wounds and death

- A hole is cut into the whole suit first, and the own-view copy is made from that. So players see a hole in their own leg.
- At death the full suit takes over at once, with helmet, sleeves and pack, and becomes one of the eight bodies that stay. The own-view copy goes to the new body.

### Cost

One more figure on bones, about as much for the processor as one other player. It draws about 57,000 triangles in place of the game's 34,000. In the game: about 0.13 ms per frame, a quarter of what four figures cost. Making the copy takes 16 ms, once per ship and per wound; most of that can move to the second thread.

### Checks

**For a run with a player at the controls:** whether the lag feels right, the lamp's shadow, and whether fast turning is unpleasant.

## Build order

Each step works on its own and can be played before the next. **B** is a step here, **R** one of the refactor plan, **N** one of the netcode design.

| | Step | Needs | Done when |
|---|---|---|---|
| **B1** | **Rig.** `SkinFit` and `BodyKit` in the mod. Every figure gets bones and stands as today. Falls back to the stiff suit if anything fails | R12, named points | Four players look as before, in their colours, with tools and stickers, at no more than 1 ms per frame |
| **B2** | **Moving by code.** Reach, look, twist: hands on the tool and on held parts, hips that stay behind the view, legs that trail behind the movement | B1 | Nobody looks like a statue, without one clip |
| **B3** | **The own body.** The copy without sleeves and helmet, its shadow, and the rules for staying behind and catching up | B2 | The owner looks down and sees their suit; nothing is in the way while working |
| **B4** | **Clip route.** The mod writes the skeleton and suit to `local/` for Cascadeur. `glb2clip.py` becomes a tool with a test. A player for clips with fading and layers (upper body, whole body) | B1 | One clip from Cascadeur itself plays in the game |
| **B5** | **The movement set,** in Cascadeur: drifting, thrusting each way, turning, bracing, switching tools, putting out a fire | B4 | The owner approves each clip |
| **B6** | **Our sound bank,** with a tool that builds it from the wave files in the repo | – | A sound of ours follows the volume settings |
| **B7** | **Limp bodies.** Local first, then over the network. The last eight stay, hands and grapple take hold, blasts push | B1, N6 | Two players drag one body without it jerking |
| **B8** | **Deaths by cause.** The game's effects on our body, our clips or the game's, then limp | B5, B7, R14 | Each cause in the goals looks different |
| **B9** | **Holes.** Stinger wounds, leak of air and blood, patch kit | B1, B6 | The same hole on every PC, also in one's own leg |
| **B10** | **Cut in two.** Splitsaw, halves as limp bodies, the head inside the helmet | B7, B9 | The same halves on every PC, and in a joiner's view |
| **B11** | **Blood.** Globules, stains, mist, debris on impact, and the three gore settings | B9 | 60 frames per second with four bodies in view |

B1 and B2 come first in any case. **B3 comes right after them** for a practical reason too: from then on, a player alone sees every later movement on themselves, without a second PC. B4 to B6 can run beside it. The gore setting itself goes in with B9, so that nothing gory ever ships without it.

## Risks

- **Skin at armpits, hips and between suit and pouches** (the biggest). The weights are worked out, not painted. They hold in the poses tried so far, with small faults from close by, but clips will reach poses nobody has looked at. Answer: a check that plays every clip and flags stretched skin, and a small table of corrections by area in `SkinFit`.
- **The own body in the way.** It must be there when wanted and never when working. The rules in section 9 are a first guess that only play can judge. If they fail, the body can be shown only while no tool is out.
- **Clips made without gravity.** Cascadeur's strength is weight on the ground. Drifting must be keyed mostly by hand, which takes longer than its demos suggest.
- **A limp body against the game's own physics.** Ships are heavy and move slowly. A body jammed between two parts may shake. Limits on how fast it is pushed out are set; only play will show whether they are enough.
- **Costs add up:** four skinned bodies with 93,000 points each, plus globules and stains. The first part is measured and small. A cut costs the main thread 20 ms until its meshes are made in steps.
- **The game's names.** Everything here finds assets by key and code by name. After a game update, one missing name must cost only that feature.

## Decisions

Decided by the owner on 2026-12-22, and kept in [the goals](../../../docs/goals.md):

| Question | Decision | Where it lands |
|---|---|---|
| What is inside a helmet that is cut open? | A simple head of our own | B10 |
| How many bodies stay? | The last eight, the oldest goes first, never one that somebody holds | B7 |
| Where do the sounds of flesh, bone and blood come from? | Free ones (CC0) first. Each download needs the owner's yes | B6 |
| Unity Editor 2020.3.35? | Not now. Again only if blood from particles isn't good enough | – |
| Do players see their own body? | Yes | B3 |

Nothing is open right now. B3 will need the owner's eye for the three numbers in "How it moves".

## Problems met in this work

The ones that concern the whole mod are also in [the lessons](../../../docs/lessons.md):

- **Cloth tore at the armpits** when each point simply took the nearest point's weights: the sleeve and the chest nearly touch. The nearest point must also belong to the same limb.
- **`csc.exe` looks for a source file in the wrong folder** when its path has forward slashes ("could not be opened"). Run it from the folder of the source, or use backslashes. Cause unknown.
- **A hand test without a pressed button lets go in the next frame** and would look like "can't be grabbed". `HandGrab.ForceGrab` holds for a set time. But it also switches off the game's question whether to let go (`HandGrab.ShouldRelease`), and that one says yes to everything that is no ship part. So a test with `ForceGrab` proves nothing about a real hand: run 132 presses the button.
- **A search through all of the game's DLLs in a Bash loop** took over two minutes. A small Python script over saved listings takes seconds.
- **A check for a quiet PC must treat the unknown as busy.** The first one looked for `run by pid` in the modpack's slot list. It would have missed a client (`client by pid`), a build, and a list that failed to print. Now a slot has to say `free`, or be the gap reserved for us. `tools\quiet-pc.ps1` does this now. Builds started outside the queue aren't in the list at all; the processor time of all Java programs over five seconds shows them, and idle Gradle daemons use none.
- **Rehearse a script that gets one chance.** The run script had two faults that only reading it again showed: a switch could start the game with too little memory, and `*>&1` with `$ErrorActionPreference = 'Stop'` lets Windows PowerShell 5.1 end a script at the first harmless error line of a program. The switch is gone, the launcher runs in a process of its own, and `run-test.ps1` rehearses everything with a made-up game folder.
- **Cascadeur doesn't convert units.** This report first said that it turns metres into centimetres. A real export shows that the numbers pass through unchanged. In metres the body would have been 1.8 cm tall for its physics.
- **An address in the game's catalogue can differ from the asset's path.** One wrong address cost the whole effects check. A small script now compares every address in the prototypes with the catalogue, without the game (`addresses.py`; worth having for `src/` too).
- **The prefab's camera is not the game's camera.** View and near plane are set at the start by other code. Values that matter have to be read while the game runs.
- **`AddComponent` runs `OnEnable` at once.** A component that needs a material or a setting before that has to go on an object that is switched off, be set up, and then be switched on.
- **That a class exists doesn't mean the game can use it.** `DecalProjector` is in the game's DLLs and its shader in the files, but the renderer has decals switched off. Look at the settings of the render pipeline first.
- **That an effect offers a setting doesn't mean it uses it.** `FX_PlayerDamage_Fire_Loop` has a `PositionMap` that nothing in it reads. The graph's own list of what each stage reads shows it.
- **A camera's parent can't be turned for a test:** the game sets the player's turn again in every frame. The check has to feed the game's own input.
- **The game lets go of a grapple in every frame without a pressed button,** the same trap as with the hand. For tests, `GrapplingHook.OnGrappleReleased` has to be held back.
- **Offline pictures that draw both sides of a triangle hide wrongly turned ones.** The game draws one side. `SliceBench.cs` now checks which way the lining faces.
- **An error at every closing of the game** (`Player.OnDestroy`, NullReferenceException) is the game's own and older than this work.
- **Explosions, decompression and the barge ignore a body** without ship-part scripts. Nothing warns about it.

## The prototypes

| File in `prototypes/player-rig/` | What it proves |
|---|---|
| `SkinFit.cs`, `Bench.cs` | Weights for the suit |
| `Slicer.cs`, `SliceBench.cs`, `WoundTest.cs` | Cuts, holes, and halves free of each other's bones |
| `glb2clip.py`, `Clip.cs`, `ClipTest.cs`, `test_glb.py` | From `.glb` to moving bones |
| `Glb.cs`, `GlbTest.cs`, `suit.qrigcasc`, `clip_check.py` | The suit for Cascadeur, and a clip checked and drawn without the game |
| `OurBank.cs`, `SoundTest.cs` | A sound bank of our own in the game's sound engine |
| `Body.cs` | All of it on a body in the game: bones, clips, reach, limp, wounds, the own view |
| `addresses.py` | That every address in the prototypes is in the game's catalogue |
| `Gallery.cs`, `build.ps1`, `run.ps1`, `run-test.ps1` | **Retired.** The checks for a game run; `build.ps1 -Short` makes the shorter one of the second run. `run.ps1` starts only in the gap reserved for us, and closes the game after `-Most` minutes, when the gap closes, or when someone opens Minecraft or another game on Steam. It uses `tools\quiet-pc.ps1` and `tools\deploy.ps1`; `run-test.ps1` rehearses it without the game |

None of it is in the mod. The offline tests read shapes that were extracted to `local/`, so they run only where those exist.
