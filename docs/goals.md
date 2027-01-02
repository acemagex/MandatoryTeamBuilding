# Goals and decisions

What this project is for, and what the owner has decided. Every session reads this first. Only the owner changes a decision here; the planning session writes it down.

**Who is who:** "the owner" is [acemagex](https://github.com/acemagex), who leads the co-op mod now. "The first author" is [drag0nothutch-glitch](https://github.com/drag0nothutch-glitch), who began it and makes the ship builder. Both work by the same [rules](../AGENTS.md). "The planning session" is the owner's coding agent that hands out the work and keeps this page.

## Where the project comes from

ShipCoop ("Comp. HSSB Co-Op") is a BepInEx co-op mod for Hardspace: Shipbreaker, for up to four players. The first author began it, and its owner leads it now. Network messages can change without asking the owner.

## The aim

"By the end of this project, multiplayer should feel like something the game was built for from the start."

Sounds, animations, visuals, indicators, UI and effects all follow the base game's own conventions.

## The work

1. **Refactor.** Fix architectural problems, add the obvious optimizations, and build tooling that makes the project robust and polished.
2. **Networking and physics.** It feels a little jerky today. A guest should feel as much like the host as possible, within what syncing allows. A proper re-implementation is on the table; research how others solved it first.
3. **Animation.** A full set for the space suit, authored in Cascadeur: all movement, inverse kinematics so the body responds to its surroundings, and transitions such as switching tools and putting out a fire on oneself.
4. **Gore and dismemberment.** As many death and damage cases as can be covered.

## Decisions (2026-12-22)

- **Splitsaw:** cutting a player splits them in two along the cut and kills them instantly. This also applies in Free Play, as a host setting. Cutting off only an arm or a leg is [another case](#decisions-2026-12-23).
- **Stinger:** it punches a hole through whatever part of the player it hits.
  - Head: instant death.
  - Anywhere else: the player leaks air and blood and slowly loses health as they suffocate. As with a cracked helmet, they live if they get back and use a patch kit. How long they have, and that they also need air, was [decided later](#decisions-2026-12-23).
- **Impacts:** a player blasted into a wall throws off debris and blood.
- **Gore setting:** Full, Reduced or Off, for each player on their own PC. Full is the default.
- **Ragdolls:** with good joint limits and resistance, so bodies are not floppy the way many games' are.
- **Bodies** stay in the bay and can be grappled. The last eight stay; the oldest goes first, and never one that somebody holds.
- **Inside a helmet** that is cut open is a simple head of our own.
- **Own body:** players see their own body when they look down. The base game shows only hands; the owner wants this one difference.
- **Sounds of flesh, bone and blood:** free ones (CC0) first, with their origin in `reference/assets.csv`. Each download needs the owner's yes.
- **Unity Editor:** not installed. Look at it again only if blood from particles and decals isn't good enough.
- **Blood** floats as globules, and boils or freezes in vacuum.
- **Different deaths** for the furnace, the processor, crushing, decompression, explosions and cryo, among others.
- **Death message** naming the cause and the killer.
- **Smoothness:** everything other players do (their bodies, the parts they move, beams, cuts) is shown on one shared timeline, about 0.1 s behind. What a player does is instant for them.
- **Hits between players:** the shooter's PC decides whether a beam hit.
- **Two players pulling one part:** both pulls add up.
- **A feature that fails** is off for that ship, everyone is told in plain words, and it tries again at the next ship. After a second failure it stays off until a restart.
- **The test list (F7) and the measuring** stay for now. The status line at the top left is only in the pause menu since [2026-12-27](#decisions-2026-12-27).
- **Compiler:** move to the .NET 10 SDK before the big refactor. The unchanged mod must first be shown to run in the game when built with it.
- **GitHub:** this public repository, since the move that was [decided on 2026-12-27](#decisions-2026-12-27).
- **The first author's 0.19.0** (2026-12-23) is brought over into this version. This one stays the base: what conflicts with its plans stays out. With [the shared repository](#decisions-2026-12-27) there is one version for all.
- **Merging:** the planning session merges a branch and pushes `main` without asking once `tools\check.ps1` is green, a risky change has had an independent review, and what players would notice has passed its game run. It tells the owner after each merge.
- **Animation** in Cascadeur starts after the rig's second game run has passed and its report is merged. It begins with a few test moves for the owner to judge.

## Decisions (2026-12-23)

The owner's answers to the choices in [Damage and death](../coop/docs/design/damage-and-death.md#14-choices-for-the-owner) and [Sound and interface](../coop/docs/design/sound-and-ui.md#choices-for-the-owner).

**Damage and death**

- **Limited lives:** a death caused by a team-mate costs a life like any other. On the last life it ends the career.
- **Who pays:** whoever caused the death, also indirectly, as by cutting a fuel tank.
- **Rescue:** a team-mate can't patch you. They can only tow you to a kit.
- **Dying in Free Play:** back after 3 seconds, without the report.
- **A stinger hole** is like a broken helmet: about half a minute to live, and it takes a patch kit and air. This makes the stinger's decision of 2026-12-22 stricter.
- **The stinger in Free Play:** a hit in the head kills. Other holes are only looks.
- **Gore Off:** a body that is cut in two stays whole on that PC. Replaced on 2026-12-24: the pieces are there on every PC.
- **Losing a limb,** in the owner's words: "You die quickly with no limb, and can't use tools if it's your tool arm. Anything past the shoulder or hip kills." So a splitsaw that takes off only an arm or a leg doesn't kill at once any more. A cut at the shoulder, at the hip or further in does. A patch kit and air, both within that short time, save somebody who lost a limb. They go on without it until they die or the shift ends. In Free Play, where kits do nothing, death follows after 15 seconds.
- **Fire and current** pass from player to player by touch, with friendly fire on.
- **Bodies** are still there when the same ship goes on in the next shift.

**Sound and interface**

- **Names of team-mates** are always shown, as now.
- **How a team-mate is** shows only when something is wrong.
- **Others' bodies in vacuum** sound dull and quiet, up to 15 m.
- **No warning** when somebody aims at you.
- **Cries of team-mates** come over the radio, when hurt and when dying.
- **Team-mates' salvage bars** are always shown.
- **Our messages** are dry and official, like the game's.
- **Sounds:** the owner approved downloading the 12 first picks of [the missing sounds](../coop/docs/design/sound-and-ui-sounds.md).

## Decisions (2026-12-24)

- **Throw speed:** 10 m/s by default, as in the first author's version, "for now".
- **A dev menu for all tuneable values,** in the owner's words: "Make this a setting that can be changed live in game with a dev menu. I'd prefer that for all tuneable variables." The host changes a value and everyone gets it at once; guests can only look.
- **Back to the host's ship:** a guest who left for the main menu gets a button for it in the F8 menu.
- **No warning for the one who aims either:** the aim doesn't turn red when a team-mate is in line. (Taken back on 2026-12-25: it does.)
- **The suit's moves:** the style of moves 1 to 13 and 17 to 22 is approved.
- **Air pulls while somebody braces:** the pull shows, not the bracing.
- **Left arm lost:** the right hand keeps its tool instead of holding the stump. **Tool in hand while thrusting:** only the legs show the thrust.
- **A version to play:** once the first author's content and our mends are merged, the planning session prepares one for the owner and the first author. The owner installs and sends it.
- **The dev menu** is always there in the F8 menu, for everyone; only the host can change. Changed values **stay** after the game is closed, until they are reset. The others get one notice as they join and see a small line, such as "3 changed values", in the pause menu with the status line. Allowed in a career with limited lives, with a warning. They count when somebody plays alone, too. "Reset all" leaves the crew rules alone, such as friendly fire. The game's own numbers come later, one at a time.
- **Gore levels change only the looks.** Every body and every piece that is cut off is there on every PC and can be touched, as they are physics objects. Each player chooses: blood and flesh, plain dark ends, or closed pieces of suit without blood.
- **The sounds, judged by ear:** 3 is flesh, 6 spurts, 8 fits under the thud, 9 is blood and 12 is heard clearly, all as cut. The cracks of 2 sounded like celery: they play 8 half-tones lower, with a deep knock of 1 underneath, and then sound like bone. 1 by itself is bone too.
- **Burning (move 14) is redone** after real footage: the owner finds it bad as it was, and asked for video reference. They said nothing against 15, 16 and the redrawn 1.
- **All of the suit's moves are made again,** with Cascadeur's own tools doing what they are built for, once the owner has agreed to the new pipeline. This replaces the approval of the moves' style. In their words: "Redo only the suit", so the modpack's creatures stay as they are. The three quiet moves (floating idle, tool held ready, switching tools) are made again too, last. The pipeline was agreed on 2026-12-25.
- **Movements in space are slow, and the legs don't run.** On the first burning made the new way: "The movements actually need to slow dramatically, as a consequence consequence of space. The legs also shouldn't be trying to run, again, bc space." Of two slower versions they chose half the speed (10.7 s instead of 5).
- **Hands touch the suit for real.** On the slow burning: "the hands aren't even actually trying to wipe or bat the fire off, which would be the reaction someone would have. The hands don't reliably run along the surface of the suit or bend to match it. I would imagine this is an inverse kinematics solution, where you arrange the hand motion and the solver does the work for the arms." So burning is made again with batting and wiping.
- **When the pay breaks on somebody's PC** in the middle of a shift, that player gets everything their game counted for that shift, even if that is more than their share. The others get their normal shares.

- **The suit has full finger bones,** three joints in every finger, so that Cascadeur poses the hands itself. The owner's order: "Bite the bullet and re-rig the suit to have the appropriate finger bones for Cascadeur's automatic finger posing."

## Decisions (2026-12-25)

- **Burning stays,** once the arms no longer clip into the suit: "The arm clipping is an issue, but it is fine for now otherwise." Tempo, contacts and mood are kept.
- **The pipeline for animations is approved:** [the rule](../coop/docs/animation-pipeline.md) holds for all animation work. Of the moves that are made again, the owner first sees two or three: "Yes, show me 2-3 first". The rest wait for that.
- **What the owner thought of those:** thrusting forward is fine. Choking "just looks like Michael Jackson choreo move" and is made again. The hit in the belly is "mostly fine sans mild clipping". Burning is "great sans the clipping which is still there".
- **Four steps for every move from now on,** one move at a time, each with the owner's yes before the next: film, key poses beside the film, rough video of only those poses, finished move. A step that fails twice stops the work. Order: choking, the hit, burning's clipping.
- **References:** films by default, up to three to pick from. Where none fits, the owner or their friend acts the move out on a phone.
- **Choking follows "Dead Space Remake",** the [death without oxygen in mid-air](https://www.youtube.com/watch?v=qMbKWMsuHI4), 0:13 to 0:19: its order and feeling, with our own poses. "The dead space reference is great."
- **Work side by side:** "Don't get held up on waiting for disparate steps. If something can reasonably be done without waiting for something else, it should be. Parallelize development where reasonable." So the lanes start before the refactor's last game runs ([build order](../coop/docs/build-order.md#side-by-side-since-2026-12-25)). Gore comes in its normal order, without a test dummy to play with first.
- **Test that it works, not that it is perfect:** "How much is necessary to ensure things function, as oppose to ensuring they are optimal? Optimal can come later." ([what runs when](../coop/docs/build-order.md#how-much-is-tested))
- **The target for 2026-12-25:** "I want the dismemberment system ready to test by end of day." It decides the order of work, and who gets the PC. In three stages: cutting the dead alone, cutting the living with a stand-in, then bodies in co-op.
- **A killer who has left:** the killer pays for the clone only if both are still in the session when the shift ends. Otherwise the one who died pays. So an unfinished shift still costs no clones.
- **How a living player reacts to a hole is worked out by code,** from where it is and which way the beam went, not played from one clip per case. The owner: "for a lot of these animations, would we not be well suited by having the posing be more procedural? What if I punch a hole in from the side?" They chose hits first (trunk, arms, legs), with a video before anything goes into the game. Other moves are decided after that video, so choking and burning stay as they are. [What the rule for animations says about it](../coop/docs/animation-pipeline.md#what-the-mods-code-works-out).
- **The six key poses of the hit in the belly are approved:** "I think it looks like he folds plenty fine." They are the measure for a hit from the front, with the legs floating in front afterwards, "like the wind was knocked out but in space". The hit itself is weak: "It's punching a hole in someone, so it's closer to a gunshot in impact."
- **After the first play of 0.52.0** the owner asked for these. They make up 0.53.0:
  - Right click throws a player whom the grapple holds, as F does. Taken back on [2026-12-27](#decisions-2026-12-27).
  - "Agony sounds from the player when they are injured, and visual indicators of their impending death on their screen."
  - A hole that isn't in the visor leaves the visor whole: "just cause the gust of wind and suffocation visuals/audio".
  - "A punctured/sliced suit should release air that pushes in the vector the air is releasing." So the jet works like a small thruster, on the living and on fresh corpses.
  - Impacts are part of what the code works out: "high-speed impacts cave the body more and produce proportionally more debris".
  - Votes for a ship, and kills, belong in the game's own screens for choosing a ship and for the shift breakdown. So every PC shows the host's ships: "our ship selection options should also be forcibly synced".
  - Once everybody is ready, a countdown with more than 3 s left drops to 3 s.
  - F9 also opens a text box, already selected, to add words to the report.
  - The furnace takes bodies: "When a player's body (let's say, more than 50% of it) is put into a furnace, it should provide a meaningless like $5 value." Furnace and processor also pull bodies in, as they do salvage.
  - "The targeting reticle should turn red and latch to a player when they are moused over." The one aimed at still isn't told.
  - The stinger's beam, its glow and its hole sit exactly on the model of whoever it hits.
  - Whoever is killed in the shop's menu dies at once on their own screen too, and leaves one body.
  - **What happens in the game never depends on somebody's window:** "I'd rather have a more robust system that doesn't rely on my screen settings to determine game state." Not on a menu, the shop, the focus, the full screen setting or a frame that takes a second.
  - A med kit gives health and stops a stump from bleeding. Only the patch kit closes the suit.
  - A patched hole has a grey patch over it on both ends. A lost limb stays off until the next clone, and a message says so. Later one can buy a replacement at the kiosk for a high price.
  - All of this comes as one version, with nothing smaller before it. It may be installed on the owner's PC once it has passed.
  - Z and X, the hands, take hold of players as well as of surfaces.
  - The inside of a cut body: "I'd like the interior, if possible, to actually represent the internal skeletal structure of a human." Organs maybe later. Pictures first, and not held to 0.53.0.
- **The owner's answers on 2026-12-26,** to videos, pictures and sounds they were shown:
  - Impacts go into 0.53.0 as in the video, at full strength from 20 m/s. The body also leans away from the blow for a moment, after a video of that.
  - [The rule for animations](../coop/docs/animation-pipeline.md#what-the-mods-code-works-out) has its one exception for holes and for hard impacts. Both need the owner's yes to a video before they go into the game.
  - The cries and the dying screen stay as they are, and so do the rows of the shift summary, with the scroll bar.
  - Cut bodies show bones and organs, in the version after 0.53.0.
  - "I'd also like the blood splats and droplets to be better looking than the simple orbs." After 0.53.0, with references and pictures for their yes first.
  - **Blood without air freezes soon:** it has a crust after 0.39 s and is in pieces after 0.54 s. The other choice was blood that stays liquid for longer.
  - All game audio is muted for runs and tests until they say otherwise.
  - **No window of ours over the game's screens:** "I was hoping to actually redo the native ui screens to incorporate that info, so that everything was native feeling, rather than a window overlayed on top." First the Crew panel with names, Ready and countdown, and 0.53.0 waits for that. Then, step by step, the co-op menu (a button in the main and pause menus), notices and chat. F8's test values stay. Pictures for their yes come first. The ready-up has it: the crew as cards on the job board, READY and UNREADY on the big button, the count in the green line at the top. Holding START SHIFT on the board starts early, and choosing another ship makes the host ready.
  - The lean away from a hard blow goes into 0.53.0 as in the video. The new blood is the painted one: thick ropes and clots that tear into uneven drops.
  - A hand that holds a player grips: the fingers close round an arm or the edge of the chest box. After 0.53.0. A hand that lies flat on the suit comes before it: it failed its own tests and isn't in 0.53.0 either.

## Decisions (2026-12-27)

**A public repository for both mods,** in the owner's words: "We should migrate this project to a github repo, just like we did with Faetouched when we made a public version, so that we can collaborate more easily", and "It should be done with agent collaboration in mind". This repository is what came of it.

- **Public,** with the licence below.
- **One version:** both authors and all agents work on it by the same rules, and everything new comes in as a pull request.
- **The ship builder,** a second mod by the first author, lives in the same repository, in its own folder and with its own DLL.
- **How work gets into `main`:** "everyone works on their own branch, the other side's Claude looks it over, then it goes into main. Only main gets built for play tests." This replaces the merging without a second side of 2026-12-22 once the shared repository stands. Zips for playing come from `main` alone from now on. Since [2026-12-30](#decisions-2026-12-30) nobody waits for the other side any more.
- **`docs/goals.md` and `docs/lessons.md`** are part of the public repository.
- **Licence** as in Faetouched: MIT for the code, our animations and art reserved.
- **The new name is "Mandatory Team Building",** as it is "probably the biggest mod ever published for HSSB, and encompasses more than just basic co-op functionality". The owner: "Mandatory Team Building is perfect".
- **The next version first,** then the move. **And it holds everything that is left:** "I want the next version to have EVERYTHING that is left to build and fix, top-to-bottom." So where a decision below or above says "after the move" or "a version after", it is this version now.
- **The co-op menu in the game's own screens** comes with the next version. It was to be the first job after the move: "CO-OP" in the main and pause menus, in place of the F8 window. Its pictures are drawn before that, for the owner's yes.
- **The ship builder 0.4.0** is tested beside 0.53.0, and then installed on the owner's PC.

**From the play with 0.53.0:**

- **The host's story counts for the whole crew,** in a version after the move. "What I'd like is for a completed mission to still count for both players in co-op, tracked as independent "completion" for progress. We'd like it to behave like Borderlands 4, where, on your own save, you still have to play through whatever you missed, but when you catch up to what you've completed with a friend, it allows you to skip to the next mission."
- **Skipping an evening scene ends it and goes to sleep.** In 0.53.0 one press of N ended all of the talk, and the game then stuck. For the next version.
- **A hint that N skips** comes whenever dialog does, in the game's own style. For the next version.
- **Guests see the crew and READY on the job board too,** also those in the Hab of their own career. In 0.53.0 they saw nothing there. For the next version.
- **Right click never throws a player.** "We were mistaken: Right click should not launch. Right click indeed should just be for either tether or reeling, depending on mode." So with somebody on the grapple it does what it does with a part: it reels in, or brakes with the game's auto-retract on. With nobody there it places tethers. F throws. For the next version.
- **The crew's radio should sound like one:** "The sound coming through co-op radio needs to be more filtered, to sound more like a radio." For the next version.
- **The splitsaw looks on a player as it does on a ship,** with fewer sparks: "a reduced version of the spark effect that occurs when you use them on ship". It should "also leave the ends of the cut glowing for the normal length of time, like it does for the other parts in game". The time comes from the game itself (`ScorchGlowAsset`). For the next version, with the bones.
- **The air out of a torn suit lasts longer, and both its time and its push can be tuned:** "Gas runs out when you are perforated too quickly. Make that a tunable setting in game, along with the velocity it incurs." F8 has both already (`wounds.airLasts`, `wounds.airHole`, `wounds.airStump`, `wounds.airMost`). What is missing are wider limits, and the game's own brake has to leave the push alone. For the next version, if it is finished in time.
- **A sizzle and a scream when the splitsaw goes through somebody:** "I'd like a sizzle and a scream when someone is splitsawed." The scream also at a cut that kills, where it breaks off. The dead only sizzle. For the next version.
- **None of the game's processor screams** (`death_processor`): the owner listened to all 46 and every one sounds robotic. What replaces them is the owner's choice by ear, from the longest loud cries of the other kinds.
- **Breathing lasts as long as the air blows out:** "both breathing and gas discharge should be linked". Choking begins when the suit is empty, and no longer at the hole.
- **The hint for skipping dialogue** is "[N] SKIP" beside the speaker's name in the game's own comms box, with the key from the settings. The owner said yes to the picture.
- **More lines for the report of a death:** "I love the death text that pops up when you are given your death summary, please add more tonally appropriate variations for each of our custom death states." Each has several reasons and tips to pick from by chance, as the game's own have. For the next version.

**Answers to three questions about the plan:**

- **The suit's moves: six groups in Cascadeur, the mod's code does the rest.** The groups are choking; burning and putting it out; thrusting, as one style in six directions; bracing and pushing off; being pulled by air; and the three quiet ones. Each group goes through the four steps as one, not move by move. The code does the hits, holding a stump and rolling ([the rule](../coop/docs/animation-pipeline.md#what-the-mods-code-works-out)). This replaces making all 25 again in Cascadeur.
- **A career that lost steps of the story is asked first** before the story goes back to where it stopped. The question says what comes back, and without a yes everything stays as it is.
- **Alone, a player may skip whatever they have finished with a crew, trainings too, but not the ending.** Everybody plays their own ending.

**Our boxes in the game's own look: yes,** as drawn on a sheet of six (messages, names and pings, a held key, grappled or tethered, connection lost, F9), with two changes:

- **A name stays above the helmet** at every distance, never on the visor.
- **The plain line at the top left** (players, ping, F8, F7) goes off the screen during a shift. It is shown in the pause menu only.

**Fifteen answers,** each to a picture, a video or a sound:

- **The splitsaw's glowing ends: a quarter of the brightness they had,** about as bright as the ship's own cuts. The time stays the game's 10 seconds.
- **The insides of a cut** (bones, muscle, organs): yes, as in the picture.
- **The hand that grips:** use it as it is. Straps, the belt and the pack's handles don't get a grip of their own.
- **The backpack slides** with the back in every move.
- **A new limb costs $100,000.** Whoever cut it off pays, as with a clone. For accidents it is whoever lost it. The owner first chose that whoever lost it always pays, and changed it when they heard that bleeding to death would then be cheaper than living.
- **Nobody buys a limb for somebody else.** Instead the kiosk still works for a player without hands, so that they can buy one themselves in the time they have left.
- **The field for typing to the crew:** yes, as in the picture.
- **The crew's radio: the strongest of the three filters,** part four of the sound file.
- **The splitsaw's sizzle** is the right sound, but too loud.
- **The screams, by voice** (numbers of the tab "New screams?"): voice 1 takes 1 to 5, voice 2 all six, voice 3 only 2, voice 4 all but 2. What is left out sounds like electrocution or fake. "By the way, a lot of these feel like multiple scream files appended together, and should be separated."
- **The hint for skipping dialogue:** yes, as in the second picture, from the Hab.
- **The co-op menu:** yes, all of it as drawn, with the seven choices as proposed.

## Decisions (2026-12-28)

- **The crew's radio, heard again without the echo** that the first sample had by mistake: number four, the strongest filter, dry as the game plays it.
- **The others' cries over the radio** stay as loud as they are, about 11 dB below one's own. The owner may change that after a play test.
- **All 26 single screams** go into the mod, the owner said, also the ten that were new. It became 24: all four new ones of voice 1 held two cries each, and of their eight short halves only the two longest are in (about half a second). The owner was told, and can take others on the page.
- **Burning takes the new arm pose:** both arms about 15 to 25 cm higher and further out, so that they come clear of the chest while they pat. The patting hand has to lie flat on the sleeve. A rough video comes before the finished move.
- **The thrust backwards may be finished** as its rough video shows it, with arms that lag behind more loosely.
- **The next version is cut down to what works:** "I want this to be playable and up on github as soon as reasonable. Commit whatever is unrefined and move on. If the technical tests have passed, and everything functions, get it done. The rest can wait." The story in a crew gets "only the most important proving tests. Verify we EXPECT it to function well, and move on"; the painted blood goes in the same way; the hips that stay crooked after a roll wait. What waits is in the [issues](https://github.com/acemagex/MandatoryTeamBuilding/issues).
- **The new moves are finished in one pass and go straight into the game,** without another round of videos. They wait for the version after, as the PC wasn't free for them: "Everything else is good to finalize and put in game." Burning is made in two versions, patting both arms and beating thighs, chest and belly: "I kinda like both A and B for the fire. For now, have it randomly play one of the two of them and I'll feel em out in game." The rule of four steps stays for moves that the owner hasn't seen.
- **How the dead look, for the version after** (the owner saw the pictures and videos):
  - **Beside a reactor:** nobody just vanishes, as that looks silly. "I think it should just be a burnt corpse."
  - **By current:** "The electrocution twitching is good, but the actual motion is all vertical jerks, nothing horizontal, no joints locking up as the body tenses."
  - **Burnt:** "looks good". **Frozen:** "is good, but needs to totally look the body so no ragdoll" (to lock it).
  - **Broken:** "Broken body parts need to be procedural, not animated as a single state."
  - **Crushed:** no stretching or flattening, as the suit wouldn't stay pressed together. "I think crushing leaves visual indicators of the suit being actually broken, but doesn't need to squish the body in this deterministic way."

## Decisions (2026-12-29)

- **The three quiet moves** (floating idle, tool held ready, switching tools) are finished from the key poses that the owner has seen: "Yes, finish all three". Only switching tools goes by a film.
- **The light on the visor** of whoever writes or pings stays as its picture shows it: the rim in the suit's color, for 1.2 seconds. The picture was calculated, so the game has to come out like it.
- **How the dead look, seen in the game:**
  - **Broken:** good as they are now, with joints that break where and how the blow hit.
  - **By current:** the new cramps, with jerks to the side and joints that lock, are used.
  - **Crushed:** the drawn cracks go. "Those don't look like cracks at all. You're gonna need a better method to make that looks convincing." Hard plates may be pushed in, procedurally: "Overlaying a texture didn't work, and just squashing the model didn't work, because that's not how it would look in reality. That is the reasoning for those decisions." So the plate's own shape breaks where the blow hit, and the body and the cloth keep theirs. The owner sees a picture beside real references before it goes into the game.

## Decisions (2026-12-30)

- **The three quiet moves** are right as finished: "Yes, all three".
- **The light on the visor** stays as the game shows it, a little paler than its picture. Its strength is in the dev menu.
- **Moves by code:** rolling, a hand on a hole and a hand on a stump go into the game as in their three films.
- **Crushed, from scratch:** "They still just look like debris has punched into them, not like they were crushed. In the game, it is basically always going to be a full face of the plates that is crushed." So no hole and no cracks around one spot: every hard part on that side goes in over its whole face. The owner sees a picture before it goes into the game, and 0.55.0 waits for it.
- **Crushed, approved:** "I like all strengths. I would like the strengths of crushing to scale proportionally to the damage." The game has no damage number for it, so the strength grows with the push of the two things. A crushed helmet gets its own broken visor, bent in along with the helmet, and that one is approved as drawn, with its cracks: "Yes, as it is."
- **Nobody waits for a review:** "Because rolling back is possible, neither me nor my friend need to wait on each other for reviews, as long as changes are documented." GitHub doesn't ask for one any more. Pull requests with a full form, both checks, and zips from `main` alone stay ([how](../AGENTS.md#how-work-gets-into-main)).

## Decisions (2026-12-31)

- **The new stomach hit** is approved: "It is refined enough for now", the owner says. It plays for a hole in the front of the belly, from 0.56.0 on ([how](../coop/docs/design/player-body.md#a-hole-in-the-front-of-the-belly)).

## Decisions (2027-01-01)

- **Whether strangers may find each other in a list of open crews isn't decided yet** ([issue 65](https://github.com/acemagex/MandatoryTeamBuilding/issues/65)). Until it is, online play is friends only.
- **Team R.A.C.E. becomes a goal, for later** ([issue 64](https://github.com/acemagex/MandatoryTeamBuilding/issues/64)): a crew cuts up one ship against the clock. It comes after the moves and the safety between players. Its scoreboards are worldwide from the start: "We'll be able to manage it so if we notice cheating we'll solve that." The crew at the start decides the category, and nobody joins after that. Changed values in the dev menu keep a run off the scoreboard, friendly fire doesn't.
- **A hand that presses on the suit may sink in a little.** "I think that the clipping is expected. Our hands are rigid, but in reality the flesh on the palms would deform when pushed against a surface, and that amount of clipping feels proportionally right." They said it about a glove that goes up to about 2 cm in.
- **The pages become a website later,** once the mod is shared more widely ([issue 19](https://github.com/acemagex/MandatoryTeamBuilding/issues/19)). **A board on GitHub shows the open work** ([issue 20](https://github.com/acemagex/MandatoryTeamBuilding/issues/20)).
- **The stomach hit:** its two hands lie a little further apart, so that all fingers lie flat on the suit, with empty hands too. The rest of the move is as approved. The owner saw old beside new the same day and took it as it is, with the tip of the left thumb 1.6 cm in the suit.

## Limits

- Never commit the game's own files, or models, textures, sounds or animations taken from it. The mod loads those from each player's own copy. Extracted copies for local work go in `local/`, which git ignores.
- Use only assets and code we made or may use, and record where they came from. Copy nothing from other Shipbreaker mods.
- The game must keep running when something of ours fails to load.
- `test/run-local.ps1` and `test/run-lobby.ps1` take over the PC and replace the installed `ShipCoop.dll`. Runs go through `test/game-run.ps1`: it looks whether the PC is free, and puts the previous DLL back.
