# Netcode research: how others solved it

Written 2026-12-22 for [netcode-design.md](netcode-design.md), which says what ShipCoop should do. This page says where that comes from.

**How far to trust it**

- **✔** I opened the source again and checked this claim myself.
- No mark: read during the research at the linked page, through a tool that shortens pages. Check a number there before it goes into code.
- *(second-hand)*: a search excerpt, a report by someone else, or a player.
- *(my conclusion)*: not in any source.
- Links to code point at the newest version on 2026-12-22 and will drift.

**Copying:** describe ideas, never copy code. MIT or Apache: BONELAB Fusion, Entanglement Redux, AMP, Derail Valley Multiplayer, NetworkingReworked, CelesteNet. GPL or AGPL: Nitrox, NetworkingRefreshed, Skyrim Together, H3MP, Quantum Space Buddies, Jaket. The others were not checked.

## What it comes down to

1. **Four players, Unity's physics and a referee who also plays has been done well once, in public.** Each player simulates what they touch, the host settles conflicts, and everybody sees others about 100 ms late. That is Fiedler's sample for Oculus.
2. **Most co-op mods for physics games ended up there too:** one simulating PC per object, handed over on a grab.
3. **Show others late, on a clock of its own.** Guessing ahead works for things that fly freely and fails for things that hit each other.
4. **Wrong clocks are a common bug, not an exotic one.** Nitrox, Skyrim Together and ShipCoop all had it.
5. **Two players on one object:** let one PC add up both pulls. Every other way in the sources ends in jitter, or in one player who can't move it.
6. **Send a cut as a fact, certain and in order. Send motion loosely.** Give new pieces their names from one place.
7. **A dead body is simulated in one place,** with all its bones shown elsewhere. Rust tried the other way for years and gave up on it.
8. **Rolling back physics does not fit Unity,** and less still a finished game.
9. **Many fixes for jitter took something away:** a second writer, a moving target, a correction that was not needed.

## 1. Three ways to share physics

| Way | Who does it | What it costs |
|---|---|---|
| **Shown late between two known states** (snapshot interpolation) | Quake, Source, Nitrox's vehicles | delay |
| **Everyone simulates, and is corrected** (state synchronisation) | Teardown, Fiedler's sample, ShipCoop today | visible corrections |
| **Run ahead, rewind when wrong** (prediction and rollback) | Rocket League | repeating physics steps, full control of the engine |

- Fiedler gives 350, 150 and 85 ms of total delay at 10, 30 and 60 updates a second, for a connection that loses 5%. At 10 a second, straight lines show jitter at each update; curves that use the speed (Hermite) remove it. [Snapshot Interpolation](https://gafferongames.com/post/snapshot_interpolation/)
- He finds guessing ahead fine for 50 to 250 ms with planes, boats and space ships, and broken as soon as things collide: they sink into what they hit and snap back. [Same article](https://gafferongames.com/post/snapshot_interpolation/)
- Correcting needs both sides to compute from the *same rounded* numbers, or every update pops. A buffer of 4 to 5 frames is needed even then. [State Synchronization](https://gafferongames.com/post/state_synchronization/)
- PhysX gives the same result only for the same scene, built in the same order, with the same steps. [PhysX 4.1 guide](https://raw.githubusercontent.com/NVIDIAGameWorks/PhysX/4.1/physx/documentation/PhysXGuide/Manual/RigidBodyDynamics.html) One extra object can change it. [Best practices](https://raw.githubusercontent.com/NVIDIAGameWorks/PhysX/4.1/physx/documentation/PhysXGuide/Manual/BestPractices.html)
- Photon calls rewinding the most expensive way in Unity, because its physics are not made for repeating steps. [Fusion physics](https://doc.photonengine.com/fusion/v2/manual/physics)
- Rocket League at 200 ms ping repeats 24 steps per correction *(second-hand excerpt of the [GDC 2018 slides](https://media.gdcvault.com/gdc2018/presentations/Cone_Jared_It_Is_Rocket.pdf))*. It steps few objects. A ship here has hundreds *(my conclusion)*.
- Mirror has a way without rewinding: it re-adds stored changes to a corrected past state. It is marked experimental, moves the body to a hidden copy, and stacks don't settle. [Mirror docs](https://mirror-networking.gitbook.io/docs/manual/general/client-side-prediction) A mod can't move the game's bodies to other objects *(my conclusion)*.

## 2. Clocks and buffers

- **Everything from others belongs on one playback clock.** Mirror runs it 2% faster or 4% slower to hold the buffer, and slows down harder than it speeds up because an empty buffer is worse. ✔ [Settings](https://raw.githubusercontent.com/MirrorNetworking/Mirror/master/Assets/Mirror/Core/SnapshotInterpolation/SnapshotInterpolationSettings.cs) It advances with the frame's unscaled time. [Code](https://raw.githubusercontent.com/MirrorNetworking/Mirror/master/Assets/Mirror/Core/NetworkClient_TimeInterpolation.cs)
- **How long to wait:** one or two send intervals plus the measured jitter. Mirror adds the standard deviation of arrival. Photon takes a percentile and ignores, say, the worst 3%. [Photon](https://doc.photonengine.com/fusion/v2/manual/advanced/time-synchronization) Source: 100 ms or two intervals. ✔ [Source](https://raw.githubusercontent.com/ValveSoftware/source-sdk-2013/master/src/game/client/cdll_bounded_cvars.cpp)
- **The best estimate of another clock comes from the fastest reply.** NTP keeps the last 8 and trusts the one with the shortest round trip. [RFC 5905](https://www.rfc-editor.org/rfc/rfc5905.html)
- **Skyrim Together, October 2026:** a fixed 300 ms became "interval plus measured jitter". Jitter is taken from the *network* arrival time, so that one's own stutters don't count. ✔ [Pull request 921](https://github.com/tiltedphoques/TiltedEvolution/pull/921)
- **The clock bug, twice more.** Skyrim Together synced on the time a message was *processed*: characters froze for seconds after a stall. ✔ [Same pull request](https://github.com/tiltedphoques/TiltedEvolution/pull/921) Nitrox stamped with the game's clock: vehicles froze after a time skip. ✔ [Pull request 2864](https://github.com/SubnauticaNitrox/Nitrox/pull/2864)
- **When one thing is sent less often, its playback runs dry.** Skyrim Together's characters stuttered for 2 to 3 s when their rate fell from 30 to 10 a second. ✔ [Same pull request](https://github.com/tiltedphoques/TiltedEvolution/pull/921) Mirror adds an artificial state when something starts to move after a pause. [Code](https://raw.githubusercontent.com/MirrorNetworking/Mirror/master/Assets/Mirror/Components/NetworkTransform/NetworkTransformHybrid.cs)
- **Unity's own frame time jittered** until version 2020.2, which now takes it from when a frame is presented. ✔ [Unity](https://unity.com/blog/engine-platform/fixing-time-deltatime-in-unity-2020-2-for-smoother-gameplay) Hence: play back with the frame's time, not with a stopwatch *(my conclusion)*.

## 3. Hiding corrections

- **Move the truth at once and let only the picture catch up.** Fiedler keeps the difference and shrinks it per frame by 5% when it is under 25 cm, up to 15% above 1 m. [State Synchronization](https://gafferongames.com/post/state_synchronization/)
- Source smooths the player's *view* over 0.1 s, not the body. [Source](https://raw.githubusercontent.com/ValveSoftware/source-sdk-2013/master/src/game/client/c_baseplayer.cpp)
- Photon's recipe for Unity: do nothing inside a small dead zone, correct through speed, jump when stuck, pause corrections after a hit. It warns of swinging when there is no drag. [Forecast](https://doc.photonengine.com/fusion/v2/manual/physics/physics-forecast)
- Blending two guesses (projective velocity blending) has no delay, but shows bumps and doubling back when the guess was wrong. [Study of 2023, PDF](https://ece.uwaterloo.ca/~sl2smith/papers/2023TOG-Predictive_Dead_Reckoning.pdf)
- **The target must hold still between two updates.** The R.E.P.O. mod led its target by the ping, got vibration and weak holds, and took it out again. Its rule: "if a fix requires the sync target to move, it is the wrong fix". ✔ [Dev log, 1.2.13](https://raw.githubusercontent.com/Vladtheosis/RevivalSync/main/DEVLOG.md) That speaks against today's `Steer`. A timeline moves its target along a *known* path, which is another thing *(my conclusion)*.
- **How hard others pull**, per second, for each metre still missing: BeamMP 5, Entanglement Redux about 12, AMP's bodies 15, the R.E.P.O. mod 20. [BeamMP](https://raw.githubusercontent.com/BeamMP/BeamMP/development/lua/vehicle/extensions/BeamMP/positionVE.lua), [Entanglement](https://raw.githubusercontent.com/willpsdk/Entanglement-Redux/HEAD/Entanglement/src/Objects/FollowDrive.cs), [AMP](https://raw.githubusercontent.com/misterbubb/AMP/HEAD/Data/Config.cs), [R.E.P.O.](https://raw.githubusercontent.com/Vladtheosis/RevivalSync/main/DEVLOG.md) Hence 15 in the design.
- **A followed body has endless force.** In R.E.P.O. such a body rammed closed doors off their hinges. The cure: when physics changed the given speed by over 1 m/s, change it by at most 0.5 m/s per step for 0.15 s. ✔ [Dev log, 1.8.2](https://raw.githubusercontent.com/Vladtheosis/RevivalSync/main/DEVLOG.md)

## 4. Who simulates, and when it changes hands

**Fiedler's sample** is the closest match: 4 players, Unity and PhysX, the host passes everything on, 64 objects, under 256 kbit/s each. ✔ [Article](https://gafferongames.com/post/networked_physics_in_virtual_reality/), ✔ [constants](https://raw.githubusercontent.com/fbsamples/oculus-networked-physics-sample/main/Networked%20Physics/Assets/Scripts/Constants.cs)

- *Holding* something can't be taken away. *Touching* it gives a weaker right, which spreads to what it touches, if nobody else has that.
- Two counters per object settle conflicts, and the host has the last word. He reports that conflicts were rare.
- An object goes back a second after it has come to rest. In zero gravity nothing comes to rest, so this rule does not carry over *(my conclusion)*.

**Rules that mods found on their own:**

| Rule | Found by |
|---|---|
| A counter with every hand-over, and old news is dropped | [Skyrim Together](https://raw.githubusercontent.com/tiltedphoques/TiltedEvolution/master/Code/client/Services/Generic/CharacterService.cpp), [MTA](https://raw.githubusercontent.com/multitheftauto/mtasa-blue/master/Server/mods/deathmatch/logic/CUnoccupiedVehicleSync.cpp) |
| A pause after a hand-over: 2 s, or about twice the ping | [Entanglement Redux](https://raw.githubusercontent.com/willpsdk/Entanglement-Redux/HEAD/Entanglement/src/Objects/ObjectSync.cs), [Jaket](https://raw.githubusercontent.com/xzxADIxzx/Join-and-kill-em-together/main/src/Jaket/Net/Types/Subtypes/OwnableEntity.cs) |
| What is held can't be taken by touch | [Fusion](https://raw.githubusercontent.com/Lakatrazz/BONELAB-Fusion/main/LabFusion/src/Utilities/ImpactUtilities.cs), Entanglement Redux |
| Heavy, large or moving things stay with their owner while that one is near | Entanglement Redux (30 kg, 1.5 m, within 4 m) |
| The old states are thrown away when the owner changes | Skyrim Together; [Nitrox](https://github.com/SubnauticaNitrox/Nitrox/pull/2753) proposed it |
| Take it at once, ask at the same time | [Photon's VR sample](https://doc.photonengine.com/fusion/current/technical-samples/fusion-vr-shared-hardwaregrabbing) |

- **Contact between two owners stays the weak spot.** Unity's own networking has real collisions only between objects of one owner. [Unity](https://docs.unity3d.com/Packages/com.unity.netcode.gameobjects@2.6/manual/advanced-topics/physics.html) One developer of a sumo car game tried client-owned cars and went back. [Thread](https://discussions.unity.com/t/syncing-collisions-with-client-authorative-rigidbodies/1589338)
- In all mods where this was read, a player's own PC decides about their own body.
- Too many corrections: Space Engineers then turns prediction off entirely. [Interview with the technical director](https://80.lv/articles/jan-hlousek-on-setting-up-in-game-physics-optimization/)

## 5. Two players, one object

- **R.E.P.O.'s mod had ShipCoop's bug:** the host followed the client's path and overwrote the host player's own pull, so the client won every time. The cure: with two holders no path is followed, and the host adds up both pulls. ✔ [Dev log, 1.9.2](https://raw.githubusercontent.com/Vladtheosis/RevivalSync/main/DEVLOG.md)
- Advice on Unreal's forum is the same, sending the grab point and where the player wants it. [Thread](https://forums.unrealengine.com/t/carrying-a-physical-object-with-two-players-blueprint-replication-issues/2689786)
- Half-Life 2 Deathmatch refuses the second player. [Source](https://github.com/ValveSoftware/source-sdk-2013/blob/master/src/game/shared/hl2mp/weapon_physcannon.cpp) Fusion and Entanglement Redux let one own it: the last to grab, or the first.
- **Uneven delay hurts more than long delay** when two people work together: 3.8 s for a task with a steady 200 ms, 4.4 s with the same delay and strong jitter. [Park and Kenyon, PDF](https://www.evl.uic.edu/documents/effects.pdf)

## 6. Ropes

- Roblox gives everything joined together one owner. [Docs](https://create.roblox.com/docs/physics/network-ownership)
- Two players on one rope: one of them lags, whoever owns it. The advice is that each player's PC pulls only its own player. [Forum](https://devforum.roblox.com/t/rope-networkownership/3738886) ShipCoop already does.
- Rope bridges exploded for want of damping: energy added in a hand-over never left. [Roblox engineer](https://devforum.roblox.com/t/ropes-are-very-unstable-in-online-mode/1492935)
- A pull towards where someone *was* acts like negative damping, so aim at where they are by now *(my conclusion, from the arithmetic of delayed springs)*.

## 7. Cutting and breaking

- **Teardown** is the best source. Its cuts are commands on a certain, ordered channel. Motion travels loosely, with priorities, about 1 Mbit per client. With many objects moving, corrections get rarer and things visibly snap. Who joins later gets the commands replayed. ✔ [Voxagon](https://blog.voxagon.se/2026/03/13/teardown-multiplayer.html)
- **Send what came of it, not only what caused it.** NVIDIA notes that the same damage can be ignored on another machine, and offers "which chunks broke" as a second message. [APEX](https://archive.docs.nvidia.com/gameworks/content/gameworkslibrary/physx/apexsdk/APEX_Destruction/Destruction_Module.html) ShipCoop already sends the pieces with size and place.
- **One place gives out the names.** In Space Engineers only the server finds what came loose and sends the new id. ✔ [Source](https://raw.githubusercontent.com/KeenSoftwareHouse/SpaceEngineers/master/Sources/Sandbox.Game/Game/Entities/Cube/MyCubeGrid.cs)
- **A split plays when the shared clock gets there.** Luna Multiplayer stamps each one with the game's time and keeps it in a queue until then. ✔ [Source](https://raw.githubusercontent.com/LunaMultiplayer/LunaMultiplayer/master/LmpClient/Systems/VesselDecoupleSys/VesselDecoupleSystem.cs) Unity's Netcode for Entities does the same with new objects, and keeps collecting their states meanwhile. [Docs](https://docs.unity3d.com/Packages/com.unity.netcode@1.5/manual/ghost-spawning.html)
- No game was found that predicts the split of a body.

## 8. Zero gravity and large assemblies

- **This game:** the ship is a graph of parts, with one body for each connected group, and no physics joints *(second-hand excerpt of the developers' [GDC 2020 slides](https://media.gdcvault.com/gdcsummer2020/presentations/Harrison-Richard-HowToDissectAnExplodingSpaceship.pdf))*. ShipCoop's code agrees.
- Its developers would have liked co-op, but named several large technical obstacles. [Steam, 2020](https://steamcommunity.com/app/1161580/discussions/0/2254559285360123169)
- No other multiplayer mod for it turned up in two searches. An unlisted one can't be ruled out.
- Space Engineers sends the largest of a set of linked bodies and the others relative to it. [Source](https://raw.githubusercontent.com/KeenSoftwareHouse/SpaceEngineers/master/Sources/Sandbox.Game/Game/Replication/MyGridPhysicsStateGroup.cs)
- **Standing in something that moves** is the hardest case. Outer Wilds' mod offers a button to attach oneself. [Readme](https://github.com/misternebula/quantum-space-buddies) Nitrox simulates walking in a motionless copy. [Source](https://raw.githubusercontent.com/SubnauticaNitrox/Nitrox/master/NitroxClient/MonoBehaviours/Cyclops/VirtualCyclops.cs) Here it only matters inside a large loose piece.

## 9. Bodies and gore

- **Rust, December 2023:** a corpse on the server tied to a ragdoll on each client ended up in different places. Now there is one body, simulated on the server only, with the limbs packed small and stopped when it has settled. ✔ [Devblog](https://rust.facepunch.com/news/10-years-of-rust)
- Source's ragdoll object sends every bone, and clients only play them. [Server](https://raw.githubusercontent.com/ValveSoftware/source-sdk-2013/master/src/game/server/physics_prop_ragdoll.cpp), [client](https://raw.githubusercontent.com/ValveSoftware/source-sdk-2013/master/src/game/client/ragdoll.cpp)
- Games where bodies don't matter send only how someone died and let each PC do the rest: Killing Floor 2, and Halo: Reach *(second-hand, [Edgegap](https://edgegap.com/blog/game-backend-deep-dive-halo-reach-netcode-host-migration))*. That fails once someone can grab the body.
- **Rest has to be told.** In Barotrauma a body asleep here and awake there snaps back when dragged with a harpoon. ✔ Open since March 2024. [Issue 13559](https://github.com/FakeFishGames/Barotrauma/issues/13559) It also sends dead bodies half as often, *unless they are on a rope*. [Source](https://raw.githubusercontent.com/FakeFishGames/Barotrauma/master/Barotrauma/BarotraumaServer/ServerSource/Characters/CharacterNetworking.cs)
- **What is cut off is a fact, not an effect.** Killing Floor 2 uses one number with a bit for each zone, Left 4 Dead 2 two numbers for wounds, Barotrauma a list of severed joints and a flag "without effects" for those who join later. [Killing Floor 2](https://gitee.com/iBreakingDawn/KF2-Dev-Scripts/blob/master/KFGame/Classes/KFPawn.uc), [Left 4 Dead 2](https://wiki.alliedmods.net/Left_4_Dead_2_Netprops_3)
- Blade & Sorcery's mod sends a small certain message and calls the game's own cut on each PC. [Source](https://raw.githubusercontent.com/misterbubb/AMP/HEAD/Network/Packets/Implementation/CreatureSlicePacket.cs)
- A Lethal Company mod lets the host drop a body, freezes it and records the pose, so that it can neither jitter nor differ between PCs. [Readme](https://github.com/9-7-8/LC_CrewExpendable)
- A rotation fits in 29 bits as its three smallest parts. [Snapshot Compression](https://gafferongames.com/post/snapshot_compression/) So 11 bones are about 55 bytes *(my conclusion)*.
- Unity's advice for ragdolls: no tenfold differences in weight between neighbours, no very small joint limits, more solver steps against jitter. [Unity 2020.3](https://docs.unity3d.com/2020.3/Documentation/Manual/RagdollStability.html)
- Without gravity a ragdoll needs drag that rises with time, or it never stops *(second-hand, [Unity forum](https://forum.unity3d.com/threads/gradually-freezing-ragdoll-after-its-come-to-rest.488176/), which has moved and now refuses automatic reading; in space all the more, my conclusion)*.

## 10. Unity 2020.3, PhysX and this game

- **Don't move a smoothed body by its Transform before Unity 2022.1.** It breaks the smoothing. ✔ [Unity](https://unity.com/blog/engine-platform/expanding-the-robotics-toolbox-physics-changes-in-unity-20221), won't be fixed in 2020.3. [Issue](https://issuetracker.unity.com/issues/13041/interpolation-breaks-when-temporarily-moving-an-interpolated-rigidbodys-transform)
- Smoothed bodies are shown one physics step late. [Unity 2020.3](https://docs.unity3d.com/2020.3/Documentation/Manual/rigidbody-interpolation.html)
- `MovePosition` is for kinematic bodies. On others it teleports. [Unity 2019.2](https://docs.unity3d.com/2019.2/Documentation/ScriptReference/Rigidbody.MovePosition.html)
- Unity advises against setting a speed at every step, yet its own VR toolkit offers exactly that, because it stops at walls. [Rigidbody.velocity](https://docs.unity3d.com/2020.3/Documentation/ScriptReference/Rigidbody-velocity.html)
- Kinematic bodies push with endless weight and can crush others against walls. [PhysX 4.1 guide](https://raw.githubusercontent.com/NVIDIAGameWorks/PhysX/4.1/physx/documentation/PhysXGuide/Manual/RigidBodyDynamics.html)
- A lower `maxDepenetrationVelocity` makes overlapping bodies part gently. Fiedler used 1 m/s. [Article](https://gafferongames.com/post/networked_physics_in_virtual_reality/)

**From the game's own compiled code** ✔ (`BBI.Unity.Game.dll`, read, not copied):

| Found in | What it means |
|---|---|
| `HierarchyCollisionListener.CalculateCollisionForceData` | Impact force is relative speed times mass. A kinematic body counts as 50,000 kg |
| `StructurePart.Awake`, `ShatterableComponent.Awake` | Picture and collider are the same object, so a part can't have a separate smooth picture |
| `HandGrab`, `LaserRope`, `GrapplingHook` | Holding and pulling are forces, not joints. A second player's pull can be added |
| `HierarchyParent.ApplyChildData` | The game sets "kinematic" itself, by mass |
| The Steam library that ships with it | SDK 1.50: has arrival times and a simulated bad connection, has no lanes |

## 11. Sending

- One lost packet in a TCP stream holds up everything after it, about 1/5 s at 125 ms ping. [UDP vs. TCP](https://gafferongames.com/post/udp_vs_tcp/)
- Steam's sockets take certain and loose messages side by side, and stamp the moment of arrival. [Header](https://raw.githubusercontent.com/ValveSoftware/GameNetworkingSockets/master/include/steam/steamnetworkingtypes.h)
- 1,200 bytes is a safe size for one packet. [RFC 9000](https://www.rfc-editor.org/rfc/rfc9000.txt)
- **Priority accumulator:** each object collects priority every tick, the highest go into the packet, and only what was sent starts from zero again. [State Synchronization](https://gafferongames.com/post/state_synchronization/) Fiedler found later that sending *resting* objects less often made things worse. [Article](https://gafferongames.com/post/networked_physics_in_virtual_reality/)
- Rates of others: BONELAB Fusion and Outer Wilds 20 a second, Derail Valley 24, the R.E.P.O. mod 25, Nitrox's vehicles 30, Skyrim Together about 33.
- Test on an imitated bad connection. Steam's library has one built in. `Rough` does it for both ways here.

## 12. What people notice

- Delay of one's own action: from about 45 to 80 ms in simple tasks. *(second-hand, [Simula](https://web-backend.simula.no/sites/default/files/publications/files/paper_6.pdf))*
- Frame times that vary by 4 to 12 ms make a shooter feel less smooth, without making players worse at it. [Study](https://arxiv.org/abs/2306.01691)
- How *long* an interruption is matters, how often it comes does not. [Study](https://web.cs.wpi.edu/~claypool/papers/frame-variation-mmsys-24/)
- Decentraland's own limits for other players' figures: jumps in speed up to 0.4 m/s in 99%, and fewer than one jump over 0.13 m/s in 2 s. No study stands behind them. [Pull request](https://github.com/decentraland/dcl-one/pull/5061)
- **No study gives a limit for errors in position.** The targets in the design are choices.

## What could not be read

| Source | Why | Matters? |
|---|---|---|
| [This game's GDC 2020 slides](https://media.gdcvault.com/gdcsummer2020/presentations/Harrison-Richard-HowToDissectAnExplodingSpaceship.pdf) | PDF: not downloaded without the owner's yes | **Yes**, the only primary source on how it cuts |
| [Rainbow Six Siege, GDC 2016](https://media.gdcvault.com/gdc2016/Presentations/LHeureux_Julien_Art_Of_Destruction.pdf) | the same. Has a chapter "Online" | Yes |
| [Space Engineers' talk, GDC 2023](https://gdcvault.com/play/1028839/Online-Game-Technology-Summit-Predicted) | page gave an error (502) | Yes, for riding on moving pieces |
| Rocket League, Overwatch, Watch Dogs 2 slides | only excerpts | Little |
| Tribes and Bernier papers | PDF | Little, both well known through others |
| Valve's developer wiki, ACM, KSP forum, AlliedModders, ModDB, UDK docs, Nexus Mods | refused (403) | Little. Source's code was read instead |
| alt:V docs, Entanglement Redux's store page | gone (404) | No |
| Elden Ring Seamless, CyberMP, KCD:MP, JC3:MP, Synergy, Raft, Green Hell, Stationeers, TDMP | nothing technical found | Unknown |
| Just Cause 2 MP, Obsidian Conflict, Dead Space and Resident Evil co-op | not searched | Unknown |

## Where sources disagree

- **Resting objects at low priority:** Fiedler recommends it in one article and reports bad results in a later one. The later one is about PhysX, so the design tells rest by a certain message instead.
- **Setting a position directly:** the R.E.P.O. mod blames it for jitter in 1.0.6 and uses it again later, with a target that holds still. The common part is one writer and a still target.
- **Extrapolation:** Nebula and Luna never do it, Source up to 0.25 s, Netcode for Entities up to 0.33 s. In zero gravity it is safer than in any of those games *(my conclusion)*.
- **Jitter:** one study of shooters found no harm from ±50 ms, the one on joint tasks found much. The second is closer to two players carrying a panel.

## Problems met in this work

For `docs/lessons.md`, where they could happen again:

- **A page-reading tool saved four PDFs by itself** when it was given links to them, although nothing was to be downloaded. They are research papers and slides, outside the repository. *Don't give PDF links to it without an OK for a download.*
- **Long frames and clocks:** `Time.time` stands still beyond `maximumDeltaTime`, so never send it to another PC.
- **`Sharing.Latest` is worked out "for the log" but never logged,** so the clock bug could not be measured from old logs, only replayed.
- **A model needs a wide search range:** my first one looked for a lag between -60 and 420 ms and missed parts that were shown 260 ms *early*.
- **A buffer must look one physics step ahead.** My first version of the timeline forgot those 20 ms and ran dry half the time.
- **The view jumps of 38 and 62 degrees** in the 0.17.2 logs have no known cause. Neither has a wait of 54 to 62 s in the queue of changes; loading is likely.
