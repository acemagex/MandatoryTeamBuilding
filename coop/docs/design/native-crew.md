# The crew in the game's own screens

What the Crew panel in the Hab said and did is on the screens that the game has there (the owner, 2026-12-26: "I was hoping to actually redo the native ui screens to incorporate that info, so that everything was native feeling, rather than a window overlayed on top."). Drawn first, on real screenshots, in eight views. The owner said "Yes, build it" to them on 26 December 2026, with one change: UNREADY instead of "NOT READY AFTER ALL". **It is for 0.53.0.** The pictures hold the game's art, so they aren't in here: the planning session has them.

**All of it is built, and all of it has run in the game** (runs 63, 64, 66, 67, 210 and 227, 26 December 2026). It looks as drawn, [the story truck's list](#whether-it-fits) too since it was mended. Our own green line on the board was first seen in run 227: readable, clear of the yellow bar, and its key starts and stops the countdown. In the runs before it the game's line stood there, [by the test's fault](#what-the-green-line-says). When it breaks, the panel is there again.

The rules stay: who may start, what a vote is, 10 s or 3 s, when a countdown stops ([ready](host-board.md#ready)). No message changes. `src/Core/ReadyUp.cs` only got `Hold`: [what the host chose](#how-it-is-built).

## Where each thing goes

| In the panel | On the game's screens | Made from |
|---|---|---|
| Each player: suit colour, READY, NOT READY, END SCREEN, IN A CALL, and AT WORK or NO SHIP YET while the host isn't in the Hab | A strip "CREW" and a card for each player in the right column of the job board, above the chevrons. The border is amber when ready and grey when not, and the diamond at the corner has the suit's colour, as with the votes | The strip "CURRENT SHIP" and the frame, name, dashed line and second line of a ship's card (`ShipCardController`) |
| "Would like Filsinger III" | Goes. The diamonds on the cards say it, and the ship's page names them in a line of its own: "Votes: SAM, ALEX" | The line "Last owner" on that page |
| The ship it will be | The host's choice has a tab at its card: "NEXT SHIFT" | The card's own tab, on which the game writes "NEW SHIP" |
| The button Ready / Not ready | The big button at the bottom right, with its key: READY, then UNREADY. The small text under the ship's card says the same. For the host too | `m_ContinueShipButton` |
| "SHIFT STARTS IN 8", and stopping it | The green line at the top, on the job board and in every view of the room | `PRF_Button_Hold_HAB_GlobalStartShift` |
| How many are ready | The same line before that: "START SHIFT, 1 OF 2 READY" | The same |
| "START ANYWAY?" with the names | The game's question box, with START and WAIT | `PRF_UI_Prompt_Default_Large`, sent by a `PromptPopupSender` |
| The hints in small print | Go. The buttons say what they do, and the game's own prompts lead to the board | |
| The list for a guest in the main menu | A fourth card in the row with the profile: who is in, and who is ready. It only shows | `MainMenu_ProfileCard` |

**The board is where a crew gets ready.** The room only has the green line: how many are ready, and the seconds. Names aren't there, as the game has nothing in the room that holds a list, and its views are pictures with one or two prompts.

## The host's two buttons

The host had two different things: **Ready** in the panel (once everybody is, it starts in 3 s), and **CONTINUE SHIP** on the board (a countdown of 10 s, whoever is ready). Both are still there, at other places (the owner, 2026-12-26):

- **The big button is READY,** as for everybody. No question comes first, as it can be taken back.
- **START SHIFT, held, is the start** for the host while the board is open: 10 s, or 3 s when everybody is ready. If somebody is still on the end screen or [in a call](#in-a-scene-of-the-story), the question comes. During a countdown the same key stops it.
- **In the room START SHIFT leads to the board,** as the game has it. It doesn't start anything from there.
- **Another ship:** SELECT SHIP and the game's question whether to claim it. YES means "this one next, and I'm ready". Before, it also began the 10 s. On that ship's page the button is UNREADY then. The ship stays chosen for as long as the host is ready, also when somebody else stops the countdown, and nothing is sold or claimed before a countdown is over.
- **A story's ship and the training** keep their own buttons and questions. A YES there makes the host ready in the same way. On the story's ship the button is UNREADY then. The training's button stays the game's, as nobody can come along there anyway.
- **While nobody else is connected,** the board and the line are the game's own, untouched.

For a guest, START SHIFT stands without a key on the board, as they can't start: "1 OF 2 READY". On other cards their big button is VOTE FOR SHIP or TAKE VOTE BACK, and on the host's current ship it is READY.

## Keys and gamepad

| Part | Reached by |
|---|---|
| The big button | The game's own action for it: Space, A on a gamepad (Cross on a PlayStation's), or the mouse. Nothing to build |
| The green line | The game's own held action: T. On a gamepad X (Square). `PressAndHoldButton` reads it and shows the right picture by itself. On the job board nothing else uses that button. On the terminal's sticker page and in its sound player something does, so there the countdown stands without a key |
| The question box | The game's own confirm and decline: Space and Tab, or A and B |
| The crew's cards | Nothing to press, so nobody has to get to them |
| The main menu's card | Nothing to press |

The panel could only be clicked, so a gamepad gains all of this.

## Whether it fits

- **The right column** of an ordinary ship's page is 420 wide, with 392 for what is in it, and 735 of its height are free. The strip and four cards need 450. As many of the chevrons as fit stay below them, at their size.
- **Names** have up to 24 letters. A card has 351 px for one, and `XX_VOIDWALKER_SUPREME_XX` takes 300 in the game's font. So only very wide ones (24 times W) are cut, with the game's own "...".
- **The green line** on the board has 59 px above the title bar and the line needs 40 to 50. Its longest text is about 340 wide.
- **The question box** holds six lines of its largest letters and makes them smaller by itself when there are more. Three names need five.
- **The story's truck:** once it is there, its parts and what is in the ship fill the right column. Then each player gets one line of 36 px instead of a card: diamond, name, state. Four of those and the strip need 200. The truck's list is 760 high and is drawn smaller until it fits below them: by the numbers at 0.83 of its size with two players, 0.78 with three and 0.73 with four. For the layout it asks for no height at all (`CrewCards.AskNothing`). In its first run the layout still counted all 760, and the whole board grew over its own header: by 110 px with four players, and about 65 with two. Since then runs 63 and 64 measure it, with two players and with four: the list is at 0.83 and 0.72 of its size, and the ship's name doesn't move.
- **Pages without that column:** the story's ship has one of its own, of the same width. The empty bay and the training are black pages with 500 and 350 px free on the right. The cards are there too, 392 and 340 wide. On the empty bay's page no button shows: a guest gets READY there, and the host none, as there is no ship to start.

## What the green line says

| When | Host, on the board | Guest, on the board | In the room |
|---|---|---|---|
| Not all are ready | [T] START SHIFT, 1 OF 2 READY | 1 OF 2 READY | [T] START SHIFT, 1 OF 2 READY |
| It counts | SHIFT STARTS IN 8, [T] STOP | SHIFT STARTS IN 8 | The same as on the board |
| The host is still at work | – | THE HOST IS STILL AT WORK | [T] START SHIFT |
| The same, for a guest in a career of their own who isn't ready | – | READY TAKES YOU TO THE HOST | [T] START SHIFT |
| The host has no ship yet, as in the main menu | – | THE HOST HAS NO SHIP YET | [T] START SHIFT |

- **The game has it in ten views of the room:** bed, workstation, messages, living space, kitchen and suit, some of them twice. **Not** in the view of waking up, at the window, at the three posters and at the door, and not on the terminal's screens. For the board, which is one of those, we make a copy at the same place. The views without it get a copy only while it counts, so nobody misses that.
- **In the pictures of runs 63 to 67 the line on the board is the game's,** and so are the signs around it (EQUIPMENT ROOM, TURN AROUND). The game's button also puts the view of the room away when it is held, and those runs only sent its message. Since then the tests hold the key itself (`BoardTest.Hold`). In play the place on the board is empty, and our copy stands there: run 227 shows it, with none of those signs. LOOK AROUND stays, as that is the game's own hint until the player has looked around.
- **Our copy looks at where it is in every frame.** Whenever a line goes off, the game's button puts itself back to where it was when it first came on. For a copy first seen in the room, during a countdown, that was 18 px too low on the board, and a little too large.
- **Its key counts only when it is pressed anew.** The key that led from the room to the board can still be down when our copy comes on there. One second more would have started the countdown.
- **Without the line** nobody is stuck: READY and UNREADY are on the big button, and the shift starts by itself once everybody is ready. Only the early start is missing then, as the key belongs to the line.
- **The sentences at the top** ("Your shift starts in 8 seconds. Not ready: Sam", "The host hasn't started the shift yet") are gone with it. Only what went wrong is said there, such as a ship that isn't on the board any more.
- **Waking up:** as long as a player lies in bed, their button isn't there. Their card says NOT READY. The game shows its own WAKE UP.

## The question box

The game's job board asks all of its questions with one box, and we can send it our own words: a text that isn't in its table is shown as it is, with one warning in the log.

- **It doesn't stop time.** Whether time stops is a setting of each question (`m_PauseForPopup`), and all of the job board's have it off. [Sound and interface](sound-and-ui.md#hosting-inviting-lobby) says that `LynxPopup` stops time: that holds for the ones of the pause menu and at work, and there it still shouldn't be used.
- **It is closed by code** (`Hide`), when the one who was missing comes home. At the countdown's end `Game.ClearHab` closes it with all others, as now.
- **It only shows on the job board,** as its place is on that screen. The host can only start from there. Should a start ever come from elsewhere in the Hab, the sentence at the top asks instead, as before.
- **Only one at a time** with the same title. The game keeps that by itself.
- "START ANYWAY?", then who isn't in the Hab yet, then "They'll be brought along." WAIT is the game's NO, START its YES.

## A guest in the main menu

**They see who is ready, and can't get ready or vote there any more** (the owner, 2026-12-26). Being ready there did nothing for them: when the host starts, a guest who has no career open can't come along. The card says so: "Choose or start a career to join them." Nothing in our messages says that a player is in the main menu, so the others see NOT READY, as before.

**What it costs:** a guest in the main menu could say that they are ready, and then it started by itself after 3 s. Now the host holds START SHIFT and waits the 10 s, for as long as somebody stays in the main menu.

The row with the profile's card is laid out by the game and has room for one more of the same size. It holds four players in the card's own small letters.

## A guest in the Hab, wherever the host is

**Everybody who is connected sees the crew on the job board, whoever's career they are in and wherever the host is** (the owner, 2026-12-27: "The crew menu with readying in ship selection doesn't appear for clients, which it should"). In 0.53.0 it was missing for two kinds of guests: those whose host was at work, and those in a career of their own who hadn't loaded the host's ship since they joined. Which guest finds what is in `src/Core/HabGuest.cs`, and the offline tests (`following`) go through every case.

| The guest is in | The host is | The big button | What READY does |
|---|---|---|---|
| the host's career ship | in the Hab | READY | Their shift starts with the host's |
| the same | at work | The game's CONTINUE SHIP | They go in at once |
| a career of their own | in the Hab | READY | The same as with the host's ship. Until the host's shift begins they stay where they are, and UNREADY takes it back |
| the same | at work | READY | They go into the host's ship at once |
| the same | without a ship | READY | It counts for the first one that the host starts |
| the same, and their career doesn't go together with the host's | anywhere | The game's own | They are told why they can't come along |

- **Nobody is taken out of their own career without their yes.** READY is that yes. It ends when they go anywhere else, disconnect, or when the host's ship can't be loaded. Then they are told so.
- **When they go** is decided in `Following.Decide`: when the host has left the Hab and says that the shift is on. A host who takes another ship is out of the Hab a moment before anybody hears of that ship, so leaving the Hab isn't enough. After a break in the connection the shift can be over, so they wait until the host has said it again (`ShiftHeard`). That takes a second.
- **On joining they are told where to go:** "The host is in a ship. Get ready on the job board to go along." The host's ship is told at once and the crew only every 2 s, so they are told nothing before the crew is heard. When it doesn't come within 5 s, that PC does without it, and the way leads over the main menu.
- **Somebody who has been in the host's ship and left it** can go back in the same way. Their PC then asks the host for the whole ship once more ([`Again` with -1](../network-messages.md#when-a-change-is-missing)). Before, they had to disconnect and join again.
- **Their own ship stays theirs.** It is in the bay again when they come back, as with somebody who joins from the main menu. While they are connected, the board's button is READY and doesn't go on with their own ship. To do that they disconnect first.
- **To Free Play** the way leads over the main menu, so READY takes them there first. The game saves their career on that way, as when they quit from its own pause menu (`SceneLoader.PreTearDown`; read in the game's code).
- **While the host is at work, their PC says nothing about who is ready.** So the others' cards say AT WORK for whoever is in the ship, and NOT READY for the rest.
- **When the host starts and they don't go along,** they are told what they can do from where they are (`HabGuest.Started`): get ready on the job board in their own career, start their own shift where the two don't go together.
- **No shift is counted in their career for one of the host's.** The game counts a shift when its own prompt on the job board is confirmed. The host's news starts a guest without that prompt. A guest who presses the game's CONTINUE SHIP while the host is at work comes to the prompt, so its YES starts them in the same way as the news does (`HabCrew.BeforeConfirm`, `Campaign.GoAlong`).
- **The log says what a guest has before them,** and why, each time that it changes: "Crew in this guest's Hab: on the game's screens. The host: in the Hab, stay 5. This Hab: their own career's, visit 0. Their shift is their own until they are ready". So a report tells by itself why somebody saw no cards.

## In a scene of the story

After some shifts somebody calls in the evening, or comes to talk. **From the moment such a scene is due until the next morning the game has START SHIFT switched off and opens no screen,** the job board neither. So a guest in one sees nothing of the crew and can't get ready. That is most likely what held up a guest twice in the Hab of the host's ship: more than half a minute without a menu and without START SHIFT, with a line of dialog skipped in each. The log doesn't prove it, as nothing in it named the scene.

In a crew everybody still has their own evening, so one player can be in a scene while the others get ready:

- **Their card says IN A CALL,** on every PC. The host can be in one too.
- **It counts like the end screen:** the shift doesn't begin by itself, and a host who starts anyway is asked first. The question names them: "Sam is still in a call. They can still come along."
- **A guest in the Hab of the host's ship is taken along out of the scene.** They hear 10 s before that the shift starts. The scene is cut short (`HabScene.Cut`): voices, music and the film behind it stop, and the pause key works again, which the game blocks between a scene and the bed. It isn't counted as seen, so it comes again on another evening. One kind of scene counts by the end of its line, and a line that is stopped has ended too. That comes in any case, as the loading stops every voice in the same moment (`SceneLoader.PreTearDown`), so such a call may not come again, and nobody is told that it does. Nor does one that is [the host's](crew-story.md#the-hosts-scenes-for-everybody), which is every scene in there: the host's story goes on without it, and in the guest's own career it still comes. The Hab stays for a moment while the shift loads. The scene is taken out of it by then (`HabScene.Gone`). Otherwise its end could still save the career, block the pause key and send to bed. All of that is read in the game's code, and hasn't been seen in the game yet.
- **A guest in their own career stays,** as they couldn't say READY. They are told to do so on the job board when the call is over.
- **Their way out** is the key that skips dialog.

## Where the game has nothing fitting

- **A list of people in the Hab.** There is none, so the crew's cards are made from the ship's card.
- **The room:** no place for names. Only the green line.
- **A number that counts down in the Hab.** The clock at work is part of the helmet's display. So it is a text in the green line.
- **"In the main menu" as a state** of a player. It would need a new message.
- **A button that says "not ready".** The game never takes a choice back, so the words are ours.

## How it is built

- **All of it hangs in the game's own canvases,** not in one of ours. So it gets their scan lines, glow and movement, and goes when they go. Our parts are copies of the game's own (`src/Game/GameCopy.cs`), made once and filled again only when something has changed. Nothing of the game runs on them, and nobody can click them.
- **What it says** is worked out in `src/Core/CrewWords.cs`, from what this PC knows (`CrewSeen`). It knows nothing of the game, so the offline tests (`words`) ask it for every case in the tables above. The panel takes its words from there too.
- **What a press does** is in `HabCrew.Do`, for the button, the line and the question alike. `HabCrew` keeps the rules' side, and the panel.
- **The places:** `src/CrewBoard.cs` (the button), `src/CrewCards.cs` (the players), `src/CrewVotes.cs` (the line with the votes, and the tab), `src/CrewLine.cs` (the green line and its copy), `src/CrewAsk.cs` (the question box) and `src/CrewMenu.cs` (the main menu's card). Each is a `CrewPlace` (`src/CrewScreens.cs`): it finds all of the game's parts that it needs, or says which one is gone. It writes only what has changed, and gives back all that it holds.
- **The game writes its own words again** whenever one of its labels comes on. So ours are compared in every frame (`src/Game/GameLabels.cs`), and written when they differ.
- **When a part breaks,** or one of the game's is gone, or one of these screens isn't there after 20 s: the feature `CrewScreens` goes off like any other, until the next ship and after a second error until the game restarts. In the next frame the panel is there and the game's button asks and starts as before. Both ask `HabCrew.Native` whose turn it is, so it is never both.
- **A guest whose shift doesn't start with the host's,** as the pay is off on one of the two PCs, keeps the panel. There the game's button starts their own shift, so it can't be READY.
- **While the host is at work,** what a guest's button does depends on [where they are](#a-guest-in-the-hab-wherever-the-host-is).
- **A ship that was chosen goes together with the host being ready** (`ReadyUp.Hold`), as it can take minutes now until the shift starts. It stays when a guest stops the countdown, and when the host closes the board and walks about. Both go when the host isn't ready any more, when the last guest leaves, and when the ship is taken off the board. This is the one place where a mistake could claim or sell a wrong ship:
  - What is kept is the ship, not its card. The game fills its cards anew each time the board opens, and one that it hides still has a ship from before.
  - At the countdown's end the ship's card is looked up and selected. When nothing shows that ship, nothing starts, and the host is told to choose another one.
  - A claim with no ship selected is refused, and what was chosen before stays.

## What the tests ask

| Where | Before | Now |
|---|---|---|
| `CrewTest`, host (63) | CONTINUE SHIP and the box's YES, then a countdown | START SHIFT held on the board, then a countdown. Held again, it stops |
| The same | A claim with the confirm key, and it counts | A claim while the costs are due: nothing counts, the ship stays chosen, and the button and the tab say so. UNREADY on its page drops it |
| The same | – | READY on the page of the ship in the bay: no question. At the end the screens break on purpose, and the shift starts with the panel |
| `CrewTest`, guest (64) | CONTINUE SHIP, the box's YES, then ready | READY and UNREADY, with no question. The game's own box once more, as without our screens |
| `CrewTest`, both | – | The line in the room, a countdown there, all of the game's parts are there, the cards, four players with long names, the empty bay. The truck's list below two players and below four: nothing of the game's own moves for it |
| The same | – | The ship that was chosen is taken off the board: the host isn't ready any more, and is told |
| `AwayTest`, host (223) | A claim, and it counts | A claim, the board is closed and opened again, then START SHIFT. The ship in the bay is the claimed one |
| `SlowTest`, host (66) | Asked by the sentence at the top, answered by pressing Start | On the board, by the box: WAIT, START, and gone when they come home. The third time from elsewhere in the Hab, by the sentence. The stand-in comes home after 75 s instead of 40, as the host walks to the board first |
| `UiTest.Kept`, the main menu (210) | – | The card with four players, its hint clear of the last name, and gone afterwards. The version at the bottom right ends before the edge of the screen |
| `BoardTest`, host (227) | – | The line's key held on from the room, which does nothing on the board. Held anew, it counts, and held again, it stops. The line off and on again, and back at its place |
| `FromHabTest`, guest (237) | – | They join from the Hab of their own career. The crew is on the board while the host is at work and at home. READY, UNREADY and READY, and they are in the host's shift when it begins. Then back over the main menu, and READY takes them in again. Their own ship is in the bay every time. Then they join from the main menu while the host is at home, and land in the Hab of the host's ship: the crew is there too. A scene of the story begins, the host sees IN A CALL and starts anyway, and they are taken along out of it |

Offline, `ReadyTests.Holding` asks for every way in which a chosen ship stays or goes. `CareerTest.StartShift` calls the game's own start, and that way is still there. 67 and 224, the guests, ask what they did before.

**The pictures,** in the order of the drawn ones. `shot-` and `.png` around each number:

| View | Run | Picture |
|---|---|---|
| 1. The host, one not ready | 63 | 29 |
| 2. A guest, ready | 64 | 45 |
| 3. A guest, a ship with votes | 64 | 21 |
| 4. A countdown in the room | 63, 64 | 41, and 40 before it |
| 5. A countdown on the board | 63 | 21 |
| 6. Four players with long names | 63, 64 | 42 |
| 7. START ANYWAY? | 66 | 32 |
| 8. A guest in the main menu | 210 | `crew-in-the-menu` |
| The truck's list below the cards | 63, 64 | 46 with two players, 43 with four |
| The board without a ship | 63, 64 | 44 |
| The panel, after the screens broke | 63 | 45 |
| Our own line on the board | 227 | `board-line`, `board-holding`, `board-counting`, `board-stopped`, `board-again` |

**In the game, once each:** 210 first, then P 63 and 64, Q 66 and 67, and 223 and 224. After a change to the green line alone, 227 is enough.

## What else of ours lies on top of the game

In the order in which I would do them. Most is in [Sound and interface](sound-and-ui.md#part-2-a-co-op-session-moment-by-moment) already.

| Ours | What of the game's it could be |
|---|---|
| **Notices** at the top (joined, left, what a press didn't do) | The amber notice, `PRF_Notification_Stack` |
| **Chat,** its lines and the box for typing | The lines are in the radio's box already. For typing: the field in which a new profile gets its name (`RequiredInputField`). [Built](sound-and-ui.md#our-own-boxes-on-the-display), not yet seen by the owner |
| **F8,** the co-op menu | "CO-OP" in the main menu and the pause menu, and the rows of the options screen: [its own page](co-op-menu.md) |
| **F9's box** for a report | The question box with that same field. [Built](sound-and-ui.md#our-own-boxes-on-the-display), and the owner said yes to its picture |
| **Names above the others** | The game's marker with a text of ours |
| **Pings** | `PRF_Marker_LookHere` |
| **"WARNING: GRAPPLED", "SUIT BURNING", "Hold to level"** | The striped bar `PRF_Scrolling_Warning_Bar_Small`, and the held prompt `PRF_UI_Prompt_Default_PressAndHold` |
| **The screen of dying** | Nothing: the game has none. It stays ours |
| **Status line and test list (F7)** | They stay as long as we test ([decided](../../../docs/goals.md#decisions-2026-12-22)), in the display's font and amber |
| **Diamonds of the votes, the rows of the breakdown** | They are in the game's screens already |

## Decided

By the owner, on 26 December 2026, with the pictures in front of them:

1. **A guest in the main menu only sees who is ready,** and can't vote or get ready there.
2. **The host's YES on another ship makes them ready** and doesn't start the 10 s. START SHIFT, held on the board, starts early.
3. **UNREADY** on the button once somebody is ready.
4. **No names in the room.** Only the green line.
5. **The line about the connection** isn't on the screen in the Hab or in a shift any more. It is for the pause menu.
