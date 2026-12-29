# The story in a crew

What happens when players whose careers stand at different points of the story work together. **[All four parts](#steps-to-build) are written, but no run has proved them yet.** Written on 27 December 2026 without a run in the game, so everything here was read from the game's own scenes, conditions and code, and from ours on `claude/next` (`1d3cf3d`). [What the runs have to show](#not-proven-yet) is at the end.

## In short

- **The host's story counts for everybody.** A guest's own scenes wait, and hold nobody up.
- **What a crew finishes is noted for each guest,** in a file of ours. Alone, their own career offers to skip it.
- **Two faults of today turned up on the way:** a guest's career misses steps for good that it passes in rank, and the host's Industrial Action leaves its goals in a guest's save. [Part 1](#steps-to-build) mends both without a message.
- **All four parts go into the next version** (the owner, 27 December 2026).

## The owner's decision

The owner's words, after a guest was held in an evening scene of their own while the host waited in the ship:

> "Host's story for everyone, but, what I'd like is for a completed mission to still count for both players in co-op, tracked as independent "completion" for progress. We'd like it to behave like Borderlands 4, where, on your own save, you still have to play through whatever you missed, but when you catch up to what you've completed with a friend, it allows you to skip to the next mission."

What stands from before: nothing of the host's is written into a guest's save, and pay, XP and rank count for everybody as they do now.

## What the story runs on

- **Counters.** Everything that happens is a counter in the career (`PlayerProfile.PlayerActionTrackerHistory`). Two kinds decide nearly all of the story: `RankNN_Reached`, and `RankNN_ShiftTracker`, which is how many shifts were started at that rank.
- **Conditions.** A `PATConditionAsset` is a list of counters that must be there, or must not. There are 230. Everything asks through one method, `AreConditionsMet`.
- **Lists.** Each place has a list of conditions, the latest step first, and **only the first one that is met plays**:

| Place | Asked when | What it starts |
|---|---|---|
| Evening (`On Awake/NIGHT`) | the Hab has loaded, also after starting the game | a scene (`HabAfterShiftAsset`). At first only a voice says that there is a message: the scene begins with the button at the intercom (`TryStartAfterShiftSequence`). START SHIFT and the terminals are off until it is over, then the game saves and goes on to the morning |
| Morning (`On Awake/DAY`, `Trigger VO`) | the "good morning" screen closes | a talk. Some switch START SHIFT off until it is over |
| Bay (`OnShiftStart/PATCon Trigger - Scenes`) | a shift starts | a call at work, or a message |
| Job board | it opens | a training that is due hides all other ships. The story's ship gets its card |

- **A shift is counted by the job board's question box,** just before it starts the shift (`m_ClaimShipPopup`, `m_ContinueShipPopup` and the others). `HabScreenController.StartShift` itself counts nothing.
- **The story's ship starts by a talk.** The yes in its box plays 62 seconds on the job board, with all keys off. At second 60 it counts `PAT_CMP_A3_SC06_IndustrialActionIntroVO_Complete`, without which nothing of Industrial Action comes, and 3 seconds after its end it starts the shift itself. In a crew the countdown comes before it (`sStarting` in `HabCrew.cs`), so nothing can start the shift in between.
- **A rank comes at the end screen,** one at most for each shift (`PostMissionScreen.ContinueAndClosePostMission`).

## All steps

In the order in which a career meets them. "First shift" means the first one that is counted at that rank. **Guest today** says what becomes of the step in a guest's own career when they pass that rank in somebody else's ship:

- **lost:** it can never play again
- **waits:** it still comes
- **repeats:** it plays every time until a shift is counted

| Rank | Step | Where | Comes | Over when | What it leaves | Guest today |
|---|---|---|---|---|---|---|
| 1 | The first training | its own ship | a new career, unless skipped | done | `TutorialCompleted` | can't join before it |
| 2 | 02_01 First evening and morning | evening, morning | at once. START SHIFT is off until the message about the certificate is read | rank 3 | | lost |
| 2 | 02_04 Weaver, on the way to rank 3 | bay | first shift | second shift | | lost |
| 3 | 03_00 Choosing a ship | morning | at once | a ship was chosen, or rank 4 | | lost |
| 3 | 03_01 Weaver's welcome, only if the training was skipped | morning, bay | before and in the first shift | second shift | [10 LYNX tokens](#what-the-rank-does) | lost |
| 4 | **Training: tethers** (04_00 to 04_07) | morning, shop, own ship | at once. START SHIFT is off until tethers are bought | done | training done | waits |
| 4 | 04_02 Meet the crew (04_01 if the training was skipped) | bay | second shift (first) | next shift, or rank 5 | | lost |
| 4 | 04_01 Lou's hopes | evening | after the second shift | third shift | seen, a sticker | lost |
| 4 | 04_02 Weaver looks in | morning | after the second shift | third shift, or rank 5 | | lost |
| 5 | **Training: reactor** (05_00 to 05_02) | morning, own ship | at once | done | training done | waits |
| 5 | 05_01 Lou and the union | bay, evening | first shift, and the evening after it | second shift | seen, two messages | lost |
| 6 | **Training: pressure** (06_00 to 06_05) | morning, own ship | at once | done | training done | waits |
| 6 | 06_01 The union's newsletter | bay | first shift | second shift, or rank 7 | two messages | lost |
| 7 | 07_01 Back to normal | bay | first shift | second shift, or rank 8 | | lost |
| 8 | 08_00 Weaver on the truck | morning | at once | first shift, or rank 9 | | repeats |
| 8 | 08_01 Kaito on edge | bay | first shift | second shift, or rank 9 | a message | lost |
| 8 | **08_01 Lou and the truck** | morning | after the first shift. START SHIFT is off until it is over | second shift | **opens the ship doctor,** where the truck is repaired | lost |
| 9 | 09_01 Lou is annoyed | bay | first shift | second shift, or rank 10 | | lost |
| 10 | **Training: the larger reactor** (10_00, 10_01) | morning, own ship | before the first shift | done, or a shift is counted | training done | waits |
| 10 | 10_01 News of the union's leaders | bay | first shift | second shift, or rank 11 | a message | lost |
| 11 | 11_00 Rhodes on demo charges | morning | before the first shift | heard, first shift, or rank 12 | heard | plays in the guest's morning |
| 11 | 11_01 The crew among themselves | evening | after the first shift | second shift | seen | lost |
| 12 | **Training: power generator** (12_00, 12_01) | morning, own ship | before the first shift | done, or a shift is counted | training done | waits |
| 13 | 13_01 The crew commiserates | evening | after the first shift | second shift | seen | lost |
| 14 | 14_00 Rhodes on radiation | morning | before the first shift | heard, first shift, or rank 15 | heard | plays in the guest's morning |
| 14 | 14_01 News of the crackdown | bay | first shift | second shift, or rank 15 | a message | lost |
| 15 | 15_00 Rhodes and the cutter | evening | on reaching the rank | first shift, or rank 16 | seen | plays in the guest's evening |
| 16 | 16_00 Weaver and the cutter | morning | before the first shift | first shift, or rank 17 | | repeats |
| 16 | 16_01 Lou's resolve is waning | evening | after the first shift | second shift, or 17_01 heard | seen | lost |
| 17 | **17_01 Kaito is warned** | bay | from the first shift on | heard | heard | **lost, and all that follows with it** |
| 17 | 17_02 Kaito is pulled aside | bay | after 17_01 | heard | heard | |
| 17 | 17_02 Weaver is upset | morning | after that | heard | heard | |
| 17 | 17_03 Kaito is punished | bay | after that | heard | heard | |
| 17 | 17_03 Lou is upset | evening | after that | seen | seen | |
| 17 | 17_X1 Lou recruits the crew | morning | after that | heard | heard | |
| 17 | 17_X2 Lynx clamps down on the union | bay | after that | heard | a message, Weaver goes silent | |
| Act 3 | SC01 The crew in disarray | bay | after 17_X2 | heard | heard, Weaver speaks again | goes on by itself |
| Act 3 | SC02 Kaito confesses | evening | after that | seen | seen | the same |
| Act 3 | SC03 Despair | bay | after that | heard | heard | the same |
| Act 3 | SC04 Lou's message | bay, terminal | five shifts later. From the fourth reminder on START SHIFT is off until it is read | read | read, a message | the same |
| Act 3 | SC05 The crew unites | evening | after it was read | seen | seen | the same |
| Act 3 | SC06 The story's ship | job board | after that | its talk is over | a card, a scene of over a minute | only on their own board |
| Act 3 | **SC07 Industrial Action** | that ship | its shift starts | its last goal | five goals, won or failed | plays only for the host |
| Act 3 | SC08 The evening after, one of three by the goals that failed | evening | after SC07 | seen | seen | |
| Act 3 | SC09 The arbitration | a film | after SC08 | over | seen | |
| Act 3 | SC11 The way out, in four pieces | Hab: window, terminal, contract | the next morning. START SHIFT is off until the last | done | done | |
| Act 3 | SC12 The new normal | bay | after that | heard | heard | |
| Act 3 | SC13 Taking them out | Hab: card, bunny, keys, suit | its trigger at the terminal | all collected | the career's end | |

**In between** play small talks from ten lists by lot: one evening scene each for ranks 5 to 8, 9 to 12 and 13 to 16, and chatter at work for ranks 5, 9, 13 and 16 on and four phases of act 3. They give nothing, and count as no step here.

**Messages that come with a rank** (the handbook, new kinds of ships) aren't in the table: they come at the end screen, for guests too.

**The game itself has no list of how to skip a rank.** `CertificationLevelSettings` has places for it (`SkippedPATsToSet` and others), but only rank 3 uses them, for careers that skip the training. So the last-but-one column is our own list.

## What a guest's save takes in today

| What | Today | Right? |
|---|---|---|
| XP, rank, pay | as in their own ship | yes |
| The shift, at their rank | **Not counted.** When the host starts, `Campaign.cs` calls `hab.StartShift()` for the guest, past the box that counts. Only somebody who presses start themselves while the host is already at work is counted | the reason for "lost" above |
| Their own evening scene | set off by their own counters. It holds them until it is over | what happened on 26 December |
| Their own calls at work | play over the host's, and again in every shift, as the count stands still | no |
| The host's scenes and calls | nothing of them | not yet |
| **The goals of the host's Industrial Action** | **Written into the guest's career.** The ship itself carries the counters (`Properties_IndustrialAction`), and each PC posts them as its bars pass a mark | no, see below |
| A training | nothing. Their own stays due | yes |

**1. Steps are lost.** A guest's rank goes up, but no shift is counted at it. Most steps need exactly the first one, and are over with the next rank. Two of them carry more than talk:

- **Rank 8:** without Lou's visit the ship doctor never opens, so that career can never repair its truck.
- **Rank 17:** without a counted shift 17_01 can't come, and with it no third act, no Industrial Action and no ending.

**Rarely START SHIFT stays off for good.** From the first counted shift at rank 8 on it is off until Lou was heard. But the talks of ranks 11, 14 and 16 stand above Lou's in the morning's list, and that of rank 16 comes every morning until a shift is counted there. So a career with exactly one shift of its own at rank 8 that then rises to 16 as a guest hears Weaver every morning, never Lou, and can't start any more. With 1,500 careers drawn by lot and played through the game's own lists, 7 ended there.

It can be given back. From rank 4 on, a rank that was passed without one counted shift can only have been passed in somebody else's ship: in the game alone every shift there is counted, or a training that is counted comes first. Ranks 2 and 3 say nothing. There the game itself leaves out a shift on a ship that is already in the bay (`ShiftTracker_Rank_03_ContinueOnly`), and careers without the training begin past rank 2. **The owner's own career shows it:** no shift at rank 2 or 3, then two at 4, one at 5 and two at 6 (read from a copy). So it has lost nothing.

**2. The goals stay behind.** The five goals of the story's ship each play their scene when the count of finished goals is exactly 1, 2, 3, 4 or 5. A guest who has played the host's brings a count of up to 5 into their own later. Then none of the five is met, so the scenes don't play, and the one that ends the shift is the last of them. The way home is blocked until then. Failed goals of the host's also choose the wrong evening after it.

## What the rank does

A guest earns the XP of the host's ships, so their rank runs ahead of their story by as many ranks as they rise in the crew. That is wanted. But the story asks for the rank, and closes a step once the next rank is there.

So **the story gets a rank of its own:** the first one from rank 4 to 17 that has no counted shift although the next one is reached. When there is none, it is the real rank. It is worked out from the save itself, so it needs no file. The story's conditions are answered as if the career stood there: a higher rank isn't reached yet, and has no shifts. Ships, prices, tools and pay go on using the real one.

- **Only the story's own conditions are answered like that,** 177 of the 230. What belongs to the player keeps the game's answer: the shop, the ship doctor, the truck outside the window, the hints about tools, and what is said about a purchase.
- **It is worked out when a Hab loads, and holds until the next one.** Otherwise the shift that has just been counted would move the story on before that shift's calls are asked for.

- Each shift of their own counts at the story's rank, and brings that rank's calls.
- With the next Hab the story's rank goes to the next one that was passed over, or to the real one, as a rank does in the game. The scenes of the evening and the morning after ask for the count and not for the next rank, so they still come. 05_01 is the exception, as it also asks that rank 6 has no shifts yet. So it never sees the shifts of ranks above 5.
- **At rank 8 it waits for Lou,** as long as a talk of a higher rank would play in the morning instead. Without that START SHIFT would be off for a morning, or for good: see [above](#what-a-guests-save-takes-in-today). In the same drawn careers it was off on some morning in 99 of 1,800 without this wait, and in none with it.
- **Rank 4 is the exception.** Its second shift brings Lou's hopes and Weaver's look in, and whoever catches up has only one there. The game loses these two in the same way when somebody rises after one shift. The same goes for what ranks 2 and 3 say. All of that is talk, but for 10 LYNX tokens.
- **Those 10 tokens come with Weaver's welcome at rank 3** (03_01), for a career that skipped the training. The Hab pays them each time it loads, until a shift is counted at rank 3 or 4. In the host's Hab they wait now, as the rest of the guest's own story does: earlier runs of 64 paid them at every return (21, 31, 41), and now it stays at 11. The game doesn't ask for the rank there. So by its files, not seen in a run yet, a guest who passes rank 3 in the crew still gets them in their next own Hab. Whoever passes rank 4 like that too gets them every time it loads, with the welcome on mornings that have nothing else. That ends when they take the missed steps back and a shift counts at rank 4.
- With rank 17 it has caught up: from there the steps wait for each other and not for the rank.
- Trainings that are due come one at a time, each at its rank, and not all at once.

## What changes the rules of a shift

| What | The host | A guest behind, today | A guest ahead, today | In this design |
|---|---|---|---|---|
| **A training ship** | lessons, blocked tools and doors, no harm from air or cold | the ship without the lesson. Their own stays due | the same | as today. Noted as done with a friend |
| **Tethers at rank 4** | can't start before they are bought | started with the host all the same | | as today |
| **[Industrial Action](#industrial-action)** | the shift timer stops, the way home is closed, at the third to fifth goal suits go dead and furnace and processors close and open, then the shift ends | an ordinary shift. Their tools and suits go on while the host's are dead. The end comes with the host's | the same | the same rules for all (part 4) |
| **Weaver silent** (17_X2 to SC01) | no hints from Weaver | hears them | by their own story | as the host |
| **Ship doctor, truck** | open after 08_01 | their own | their own | their own |
| **Demo charges, tools, upgrades** | bought, by their own rank | their own | their own | their own |
| **How dangerous a ship is** | by the host's rank | the host's ship with their own tools | the same | as today |

## The rules

1. **In a crew the host's story plays, for everybody.** Evening scenes, morning talks, calls and Industrial Action come on each PC at the moment when its own would have come.
2. **A guest's own steps wait.** None is set off while they are in the host's ship or its Hab, and their count stands still. That holds to the end of the shift when the connection ends in the middle of it: the ship is still the host's. They come the next time that career's Hab loads without a host. [In the Hab of their own career](#ready-from-a-guests-own-hab) a guest is still alone.
3. **Nobody waits for a guest's scene.** When the host starts, everybody starts, as now.
4. **A step is done when it is over on the host's PC.** Then it is noted for every guest who is in the crew at that moment, in the ship or the Hab. Who left before or came after has it not.
5. **The host's own career goes on as always.** Their steps are done in it, so they need no note.
6. **Alone, or as a host, a career goes on where its story stands,** by its own rank for the story.
7. **When the next step is noted, the game's question box offers to skip it,** and all noted ones right behind it. It comes on the job board, before a shift can start.
8. **Skipping leaves what playing would have left:** the messages in the inbox, the counters, the ship doctor. Only the scene is left out. It happens on the player's own PC, by their own choice.

## READY from a guest's own Hab

A guest who is connected stays in the Hab of their own career until they press READY on the job board ([how](native-crew.md#a-guest-in-the-hab-wherever-the-host-is)). When the host's shift is on, their game loads the host's ship, also in the middle of that shift. Run 237 is for that. For part 1 it means:

- **In their own Hab a guest is alone.** Their own evening and morning play there, by their own rank for the story. That holds up nobody else: the host can start without them, and READY takes them into the running shift. During an evening scene they can't press READY, as the job board is off.
- **The border is the loading of the host's ship, not the connection.** `Coop.Visit` has its number just before that ship is loaded (`ShipFlow.OnShip`), so before its Hab asks for a scene. `Campaign.Following` is the wrong question here: it already says yes in the guest's own Hab once the host has a ship.
- **A Hab loads twice in one evening:** the guest's own, and then the one of the host's ship, if the host claimed it in the Hab (`HabStart`). Without part 1 the second one asks for a scene again. One that was seen to its end doesn't come again, but the next one that is due does, and so do the talks without a mark (04_02, 08_00, 16_00). It would hold the guest once more, as on 26 December. With part 1 the second Hab is silent.
- **READY counts no shift.** Our code stops the game's question box before it counts (`HabCrew.BeforeConfirm`). START in the host's Hab while the shift is on counts none either: our code closes the box and starts the shift itself (`Campaign.GoAlong`). **One way is left:** when the ready-up is off after an error, the box counts first, at the guest's own rank, and the start is refused after it. Part 1 keeps that count out.
- **READY uses up no scene.** A morning talk that is cut off by the loading isn't marked, and comes again. That holds for Lou and the truck too, as the count stands still.
- **After the shift** the guest is in the host's Hab. Their own steps wait until they load their career without the host.

## Careers that have a gap already

A gap is a rank from 4 to 17 that was passed without one counted shift. Part 1 finds it by itself, and says in the log where the story stands and which ranks were passed over. That only reads.

**The player is asked first** (the owner, 27 December 2026). It happens once, on the job board of their own career, in the game's own question box (`StoryAsk.cs`):

> **BRING BACK YOUR STORY?**
> This career passed ranks 7 and 8 in other players' ships, and missed that part of the story: Lou's visit, which opens the ship doctor, and the crew going back to normal.
> It can come back, from the next time you return to the Hab. That takes about 2 shifts of your own. Your rank and money stay.
> You can change this later in the co-op menu (F8), under Settings.

- **YES:** from the next Hab on the story stands at the first gap. Not in the same one, as the job board has already asked for a training by the rank that held until then.
- **NO:** everything stays as the game has it, and the box doesn't come again. The switch `Bring back missed story` in the co-op menu is there as long as something is missing. It also takes a yes back.
- **Nobody is asked about a career that has missed nothing,** such as the owner's. A test holds their numbers. A gap at rank 12 alone doesn't count either, as its training waits.
- **A guest isn't asked while they are connected,** and nobody during the crew's countdown. After a yes, later gaps of that career come back without another question.
- **A few careers can't get to the job board** because [START SHIFT stays off](#what-a-guests-save-takes-in-today). They have the switch.
- The answer is in `Ship Co-op story.txt`, beside the file with the kept pay, under the career's name. A new career with the name of a deleted one is asked for itself: below rank 5 none can have a gap, so an answer that is there already is forgotten.

**The repair is part 1 itself. It writes nothing into the save.** It only answers the story's conditions as if the career stood at that rank. The save changes when the player plays on, by what the game itself writes for each step:

| When | What changes in the save |
|---|---|
| The career is loaded, the player is in the Hab | nothing |
| A shift of their own starts | `RankNN_ShiftTracker` of the first gap goes from none to 1, and the count of all shifts goes up by 1, as with any shift |
| A step has played | its mark, and its messages in the inbox. After Lou and the truck also `NONSEQ_ShipDoctorUnlocked` |
| Never | rank, XP, debt, money, tools, ships, and steps that were done before. Nothing is taken away or set back |

- **How long it takes:** one shift for each rank in the gap. A training that is still due is one of them.
- **Without the mod in between:** what was played stays, and the rest is lost again until the mod is back. Once the gap is closed, the mod isn't needed for it any more.
- **What doesn't come back:** the talk of ranks 2 and 3, and that of the second shift at rank 4.

**The other way would write into the save, once:** a 1 for each missing count, 14 numbers at most. Then even the bare game brings 08_01, 11_01, 13_01, 16_01 and 17_01, so the ship doctor and the third act too. But the latest one comes first, so the story runs backwards. The calls, the evening 05_01 and the messages of ranks 5, 6, 8, 10 and 14 stay lost, and an open training of rank 10 or 12 is closed for good. It would only be for somebody who wants to go on without the mod. *My pick: don't build it.*

The runs use careers of their own, never a player's.

## The host's scenes for everybody

**Each guest's own game starts the scene.** The host's PC tells what its career has counted of the story: marks, ranks, and shifts at each rank (`Story`, about 200 bytes). When a guest's game asks whether a step's conditions are met, it gets the host's numbers instead of its own. So both games go through the same list with the same numbers, and start the same scene, with the game's own camera, sound and subtitles. A guest keeps those numbers in memory only.

**The two PCs aren't there at the same moment:**

- **The guest is first:** the host's numbers were there before, so the scene begins. Nobody has to say beforehand which one it will be.
- **The host is first,** and the scene is over there when the guest's Hab or ship has loaded: for 90 seconds it still counts as due for this guest.
- **Whoever joins later** doesn't get what is over. A call at the start of a shift doesn't begin any more when that shift has been on for 90 seconds.
- **A step that the host is being asked about** plays for nobody, and one that the host has skipped neither.

**What a guest doesn't get:**

| What | Why |
|---|---|
| The talk before a training | They get the training ship without its lesson, as before |
| Lou's visit at rank 8 (08_01) | After its first words it waits until the player opens the truck's screen at the terminal, and keeps the way to the door shut until then. A guest whose own career hasn't had that visit doesn't have the screen. It is noted all the same (seen in run 296) |
| Lou's message in the third act (SC04) | It holds the player until they have read the message, and a guest doesn't have it. It is noted all the same |
| The ending (SC11 to SC13) | Its talk holds the player until they have done the next thing by hand |
| Small talk that is drawn by lot | Each PC would draw another one |
| Messages in the inbox | They are the host's. They come when the guest plays that step, or skips it |
| The talk on the job board before the story's ship is chosen (SC06) | It starts with the host's click on that ship's card |

**Nothing of a scene gets into the guest's career:** not its mark, not what else it counts, not its messages. But the game reacts to a mark. It starts the speech or the sound that belongs to it, and whatever waits for it in the scene. So a guest's PC counts these marks in memory, until the next loading, and lets the game react to them there (`src/Core/StoryHeard.cs`).

**Weaver is silent for everybody** while the host's third act has it so. During Industrial Action all of the usual words stay out for everybody, about air, tethers or a death. The game has a counter for that, and it is the talk on the job board that sets it. Only the host hears that talk, so a guest's PC answers for the counter by itself. These two are the only counters of the host's that also answer what isn't the story.

## Industrial Action

It isn't a scene but a whole shift. Its talks throw switches: for the shift timer, the way home, the suits, furnace and processors, and the doors in front of them. Each goal of the ship, won or failed, starts the next talk, and the last talk ends the shift.

**Here too each guest's own game plays it.** Every switch is a counter of the game's (`PAT_CMP_A3_SC07_…`), thrown by the talk itself. A guest's PC counts them in memory like the marks of any scene of the host's, and answers the conditions of this shift from there. So their suits go off with their own talk, at about the same moment as the host's. It needed no message of its own.

**What a guest's game can't know** (`src/Core/Strike.cs`):

- **The goals are the host's.** Both PCs see the same bars pass the same marks, so what a guest's own bars post isn't counted. The host's count comes with `Story`, at once when it changes. It rings here one by one, two seconds apart, as the game looks a second after each goal how many there are.
- **The end is the host's.** What the last talk throws at its end isn't counted here. The shift ends as always with the host's.
- **Whoever comes in the middle** hears neither the first talk nor the one that is running. Ten seconds after they get to work the way home is closed for them and the timer stops, and after the third goal their suits go off and on. The next goal's talk plays for them too.
- **When the host is gone** in the middle of it, by leaving the ship or by a lost connection, all that is off goes on again: suits, furnace and processors, the way home, the rail gate. The talk that is running goes on to its end but switches nothing any more. The timer stays off. When the host is back, it goes on as for somebody who comes in the middle.

**Different on each PC:** at which second a suit goes off between the third goal and the fifth, and the crew's short remarks about what is salvaged. The game draws both by lot.

**Not in a guest's career:** its goals and switches, the rail gate, which the game closes through the career, and the two awards for three goals won or failed. They get those in a strike of their own.

## Steps that were played with a friend

**What is noted.** The host's PC says when a step is over there: with its mark, or as it starts when it has none, and Industrial Action with its fifth goal. Each guest who is in the host's ship or its Hab then notes it for their own career, unless that career has had the step. The first time counts. The note is a line in `Ship Co-op story.txt`: career, step, date, with whom, and how many goals failed. Not noted are ranks 2 and 3, which are over after a shift or two, and the ending.

**When it is asked.** As a Hab loads, the mod looks which noted steps come next in this career, without one between them that nobody has seen. Those wait in the Hab, and the box comes on the job board:

> **SKIP THIS PART OF THE STORY?**
> You've played the next part of this career's story with Bob: Weaver on the truck, Kaito on edge and Lou's visit.
> SKIP: it counts as played, with its messages and all that it opens.
> PLAY: it comes as usual. You're asked again when the next part comes that you know.

- **More is said when it matters:** that a training is among them, and how Industrial Action went.
- **PLAY** takes back the note of the first step only. The others are asked about when it is their turn.
- **Without an answer** it is asked again, in every Hab. It isn't asked while the player is connected as a guest, nor during the crew's countdown. A call at work that is still waiting then plays, as it is too late for the question.
- **The question about missed steps comes first,** in a Hab of its own. It leaves out what was played with a friend: that isn't missed. When all of a gap was, only the question whether to skip comes. PLAY then brings the gap back, and the box says so.
- **Not every noted step can be offered.** Skipping sets the count of shifts on, and that ends other steps of the same rank. When one of those was never seen, the noted one plays. So 08_00 alone isn't offered: 08_01 would be lost.
- **The Hab loads once more** after SKIP, and after PLAY of an evening or a morning. The game only goes through its lists of scenes as a Hab loads. Before that it saves the career by itself, as on the way to the main menu (`SceneLoader.PreTearDown`), so nothing that was bought in this Hab is lost.
- **A host with a crew is asked too, and then everybody in the Hab goes through the same loading** (the owner, 27 December 2026: "Host's story for everyone"). After a shift the game puts the Hab over the bay that is there. This loading is another one: the whole career, as with Continue on the main menu. (Read in `SceneLoader`, `ShipFlow` and `HabCrew`. Runs 296 and 299 play it.)
  - *First a word.* The host's PC says so (`HabAgain`), and the others read: "Alex goes on with the story, so the Hab loads again for everyone. Press READY again after that." After SKIP it is "has skipped a part of the story". Without it a loading screen out of nowhere and a READY that is gone would look like a fault. It is a notice, not a box to answer: they may be anywhere in the Hab, and it waits for nobody.
  - *With a half-finished ship in the bay* the host shares it anew, under a new number. Whoever sits in the Hab gets the loading screen as well and lands in the Hab again. Whoever is still on the end screen follows once they have left it.
  - *With an empty bay* there is no ship to follow. So 5 seconds after the word each guest's PC loads [its own Hab alone](#the-hab-over-an-empty-bay) once more. Whoever is still in the evening before may see it to its end first, for a minute at most. Then it is cut short, as [by a shift](native-crew.md#a-guest-in-the-hab-wherever-the-host-is). Whoever is on the end screen needs nothing: their Hab comes with the evening in it.
  - *In both cases* their lists of scenes are gone through anew, by where the host's story stands now. So the evening or the morning plays on each PC. And it is a new stay in the Hab for the countdown: READY is taken back, and votes go. Nothing takes it for another career, as the game keeps the one it has open. Pay isn't touched: no shift was worked in between.

### What SKIP writes

This is the one place where the mod writes the story into a save. It happens on the player's own PC and by their own choice.

1. Our usual copy of the saves is made. Without it nothing is skipped.
2. The counters of all skipped steps go into the career at once, straight into its list: their marks, what else those steps count, and as many shifts at their ranks as the steps need, at least one for a rank that was passed over. Never fewer than before, but for one case: goals that a career still has from a try of its own at Industrial Action, and that went differently with the friend. Not through the game's own event, as that one can also start speech.
3. The career is saved. When that fails, the counters are as before, and the player is told.
4. The messages go through the game's own event, which adds none twice, and the career is saved again.

When a counter or a message that is needed isn't loaded in the Hab, nothing is skipped, the log says which, and the player is told. Rank, XP, debt, money, tools and ships stay.

## What each case looks like

| Case | The host | The guest | Later, in the guest's own career |
|---|---|---|---|
| The guest is behind: rank 5, the host at 13 | after the shift, 13_01 | sees 13_01 too | the story stands at rank 5. They play 5 to 12. At 13 the box asks |
| The guest is ahead: act 3, the host at rank 5 | the training, 05_01 | the host's 05_01. Their own reminders from Lou are quiet, and START SHIFT isn't blocked by them | goes on in act 3. Notes for steps they have had change nothing |
| Both at the same step | plays it | sees it | the box offers to skip it |
| They always play together, one always hosts | an ordinary career | the whole story, as the guest | the first time alone: one question for everything they have seen |
| The other one hosts the next evening | their own story, from where it stands. Noted steps are offered to them first | sees what the new host plays | |
| The guest is connected, in the Hab of their own career | starts when they like | their own story, as alone. READY takes them to the host, also during the shift | what they saw there is done, as always |
| The guest joins during a shift | | the call that is playing isn't started again. The next one comes | noted if they were there at its end |
| The guest is late in the Hab | already in the scene | sees it from its start, unless the host starts the shift meanwhile | noted |
| The host leaves during a scene | comes again in their career | it stops | not noted |
| Industrial Action | their ship, chosen in the crew's countdown as now | the same rules, goals and talk | up to it they play their own. Then the box asks. It counts as won or failed as it was with the host |
| The end (SC11 to SC13) | plays it in the Hab, by hand | [nothing of it](#the-hosts-scenes-for-everybody) | always plays their own. [The ending can't be skipped](#what-was-chosen) |
| A career that has lost steps already | | | is asked. After a yes it goes on at the first rank from 4 up without a counted shift |

## How it is built

All of it is written.

- **`src/Core/StoryBook.cs`:** the table above as data, each step with its rank, its place, the name of its condition and what it leaves. Also which conditions and counters are the story's, and its rank, worked out from numbers alone. No game code, so the offline tests can use it.
- **`src/Story.cs`, a `Feature`:** one patch before `PATConditionAsset.AreConditionsMet` answers for the story's conditions.
  - Alone or as the host, after a yes: the game's own check, but `VerifyPATCounter` says no to `RankNN_Reached` and to counted shifts above the story's rank.
  - In a ship that came from a host, or its Hab (`Ship.Own` is false): no, except for a step that [plays for everybody](#the-hosts-scenes-for-everybody). For that one `VerifyPATCounter` answers with the host's numbers. `src/Core/SharedStory.cs` has the rules about who is first, without the game, so the offline tests go through each order of events.
- **What the story counts doesn't reach a guest's save while they are there:** every count of shifts, and all that a step leaves (`StoryBook.StaysOut`). `PlayerActionTrackerService.OnPlayerActionTrackerEvent` is stopped for them. So is `PATTriggerListener`, which would look into the save for a number that isn't there. For the mark of a scene that plays for everybody it starts what waits for the first time. All others are written as today: `RankNN_Reached`, a bought tether, which START SHIFT waits for at rank 4, and data drives.
- **The way out:** `StoryInCrew = false` under `[Game]` in `BepInEx\config\local.shipcoop.cfg`, and a new start of the game. Then none of this part's patches is there, and that player's own story plays in the host's ship, as in 0.53. Nothing in a career has to be put right for it: what SKIP wrote is what playing leaves, the steps that came back were counted by the game itself, and the notes lie in a file of their own.
- **The answer** whether missed steps come back is a line in `Ship Co-op story.txt` (`src/Core/StoryNotes.cs`). A line that it doesn't know stays in the file, so an older version loses nothing.
- **The question** is the game's own box over the job board (`src/BoardBox.cs`), as `CrewAsk` has it. `src/StoryAsk.cs` is a `Feature` of its own: when the box breaks, a guest's story still waits. The words are in `src/Core/StoryWords.cs`.
- **The note** of part 2 goes into the same file. Without the file there is only nothing to skip.
- **The host's side of it** looks at the same two places of the game. A condition that says yes has started its step, and a counter that reaches its number has ended one. Then `Step` goes out.
- **The question to skip** uses the same box, with SKIP and PLAY. Which steps are offered (`Career.Run`) and what is counted after SKIP (`Career.After`) is worked out in `StoryBook.cs`, so the offline tests go through every rank.

### The Hab over an empty bay

For a guest the whole career can't load as it does for the host: it would be their own, with their own bay. So only the Hab goes and comes (`src/HabReload.cs`). The game has no such loading, but it has both halves: one adds a Hab after a shift, and one takes it away at the start of the next. The second goes into the first, in the place of a step that mustn't come again.

**What that does to a guest's career** (read, and run 296 looks):

- It is saved once, as it is, like at every return to the Hab. The host's ship stays out of that, by the same guard as after a shift (`Campaign.BeforeShipSave`).
- Its own job offers stay. The step that was left out would make each of them a shift older.
- No shift is counted, and rent and interest aren't charged twice: the game charges them once for each shift that ended.
- The host's evening leaves nothing in it, as [always](#the-hosts-scenes-for-everybody).

**Nobody has to press a key.** The loading screen comes as after every shift, and then waits for one. In run 296 it was black at that moment on 28 December, cause unknown, and not again on 29 December. So the mod presses on by itself, a second after the Hab is there (`HabReload.PressOn`).

## Messages

All from the host to all, reliable.

| Message | When | What is in it |
|---|---|---|
| `Step` = 160 | the step is over on the host's PC | step by its place in the table, failed goals (only for Industrial Action) |
| `Story` = 161 | what the host's career has counted of the story has changed, and to whoever joins. Looked at once a second | whether the shift is on, at which rank the host's story stands when missed steps come back, the steps that the host is being asked about, and the counters of `StoryBook.Told` by their place in that list |
| `HabAgain` = 162 | after SKIP, and after PLAY of an evening or a morning, right before the host's Hab loads again. A `Story` goes out before it | whether the step was skipped or plays now |

Industrial Action goes with `Story`. A message for each of its switches was planned, but the talks throw them on every PC by themselves.

What a guest gets is checked as always: a place outside the table or the list, a count below 0, a step that can't be skipped, or a `HabAgain` that says neither is refused.

## Steps to build

| Part | What players get | Needs | Proof |
|---|---|---|---|
| **1. A guest's own story waits** | No scene of their own holds a guest up. From rank 5 on no step gets lost any more, and careers that have lost some can get them back. The host's goals stay out of a guest's save | no message. The feature, the table, the story's rank and the question | offline: the story's rank for careers that were alone, a guest, or both, and for the owner's numbers, where it has to be the real rank. In the game, [runs 290 and 291](../game-tests.md) with careers of the test's own: a guest with an evening of their own due, who also presses START in the host's Hab, and a career that rose from rank 7 to 9, is asked, and gets 07_01, 08_01 and the ship doctor alone. Still to be written, once READY from the own Hab is merged: one who comes from there while a scene of theirs is due |
| **2. Done with a friend** | the note, and the question to skip | part 1, `Step` | offline: the file, which steps are offered, and that every rank is over after skipping, with nothing asked twice. In the game, [runs 292 to 294](../game-tests.md): 13_01 with a crew, then alone up to the question, SKIP on one copy and PLAY on another. Afterwards both saves have the same counters. Then rank 8 and Industrial Action skipped |
| **3. The host's scenes for everybody** | evening, morning and calls on every PC | part 2, `Story` | offline: the message, how a condition is answered, and every order in which the two PCs can get to a list. In the game, [run 296](../game-tests.md): Lou's visit, which stays with the host, a call with a message, an evening that the host's start may cut off, and one with an empty bay after PLAY, for a guest whose own career has another step due |
| **4. Industrial Action for everybody** | the same talks, dead suits and closed furnaces, and the same end | part 3 | offline: the goals, a second try, somebody who comes in the middle, and a host who goes. In the game, [runs 295, 297 and 298](../game-tests.md): all five goals as the host, which nobody has played in co-op yet, the same shift on a guest's PC, and one who comes after the third goal and whose host goes in the fourth |

`Campaign.cs` and `HabCrew.cs` don't change at all. So the parts can be built beside other work there.

**Part 1 sends nothing, and takes nothing away that part 2 needs.** Until part 3 a guest sees no story while in a crew, neither their own nor the host's.

**What not to do instead:** simply counting a guest's shifts. That uses up the trainings of ranks 10 and 12, which only come before the first counted shift, and any scene that the host's start has cut off, as Lou's visit at rank 8.

## What was chosen

1. **Careers that have lost steps: ask first** (the owner). [How it is asked](#careers-that-have-a-gap-already).
2. **One question for all noted steps in a row.** PLAY then goes on step by step, and asks again at the next noted one.
3. **Both stand at the very same step: it is noted like the others.** One rule for all, though it costs a question. This and the second are our own picks: the owner wasn't asked about them.
4. **A training may be skipped** (the owner). The box says that it is a training, and PLAY gives the lesson.
5. **The ending may not** (the owner). It is a few minutes in the Hab, done by hand, and the credits. Everybody plays their own.

## Not proven yet

| To be seen | Run |
|---|---|
| A guest's count stands still, also when START is pressed in the host's Hab | 290, and over three shifts 296 |
| An evening scene that was held back plays when the career is loaded alone. Its list is asked whenever the Hab loads | 290 |
| The goals of Industrial Action stay out of a guest's save, and what a count of 5 does to their own. The timelines that were read never set it back | 290 |
| The question comes up on the job board and fits its box, a no isn't asked again, and the board takes its keys after it | 291 |
| The steps of a gap come back one after the other, up to Lou and the ship doctor, and START SHIFT is on again after that | 291 |
| Every name in `StoryBook.cs` is there in the game | 291 |
| What starts 05_04, 07_00 and 09_00: these timelines are there, but nothing in the Hab, the bay or the HUD was found that plays 07_00 and 09_00. The run writes down every timeline that runs at ranks 7 to 9 | 291 |
| The host's PC tells of a step when it is over, and not before | 292 |
| A guest has it noted, and later the box asks. SKIP and PLAY leave the same counters | 293 |
| The counters and messages that SKIP writes are loaded in the Hab. Nobody has looked | 294 |
| The Hab loads again after an answer, and START SHIFT is on after it | 293, 294 |
| The Hab loads again after SKIP with [a crew in it](#steps-that-were-played-with-a-friend), who get the same ship again | 299 |
| Before that the crew is told that the Hab loads again, after PLAY with an empty bay and after SKIP with a ship | 299 |
| A guest's Hab loads again over an empty bay, in time for the host's evening. Their job offers and their count of shifts stay, and the job board opens after it | 296 |
| Somebody whose line broke for a moment is told again where the host's story stands | 299 |
| A scene that begins by the host's numbers ends on the guest's PC, and gives the camera back | 296, with an evening |
| A guest's own evening plays and counts in their own Hab while they are connected, and is silent in the host's Hab after READY | none yet. 237 has the way there and 290 the silence, each for itself |
| How long a guest's Hab takes longer than the host's. 90 seconds are a guess | with two PCs |
| Whether a scene of the host's leaves START SHIFT switched on for a guest when the host starts in the middle of it | 296 |
| What the game does in Industrial Action with somebody in the crew, and that its counters come in the order that was read from its timelines | 295 |
| A guest's talks start with the host's goals, and suits, furnace and way home follow | 297 |
| Somebody who comes in the middle is under the same rules, and a guest whose host is gone gets out | 298 |
| Whether the music of Industrial Action stops for a guest after the shift. For the host nothing was found that switches it off either | 297, by ear |

The lists were read with a reader of our own from the game's data (`scenes-gameplay`, `player-base`, `blueprints`, `core`, `vfx`). None of that data is in the repository.
