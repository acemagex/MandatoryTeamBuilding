# The co-op menu in the game's own menus

"CO-OP" becomes a button in the main menu and in the pause menu, in place of the F8 window (the owner, 2026-12-27). It comes with the next version. **The owner said yes to all of it as drawn on 2026-12-27,** with [the seven choices](#what-the-owner-chose) as proposed. The button, the page and the question box are [built](#how-it-is-built). Run 227 passed with them on 27 December 2026. Its pictures showed that the pause menu shone through the page. That is mended, and 227 passed again that evening. [Ending the shift and leaving](#ending-the-shift-and-leaving) is in the game too, and the runs 240 and 241 show it. This page says where each thing of F8 goes. The pictures hold the game's art, so they aren't in here: the planning session has them, under `co-op-menu\`.

Set by the owner:

- No window of ours over the game's screens: the game's own pages, rows and question boxes.
- F8's test values stay where they are. Only what players need moves.
- The mod keeps its name until the move to the shared repository, and is called Mandatory Team Building then. The name stands in one place, `src/Core/ModName.cs`, for the page too.

## The way in

| Where | What | Made from |
|---|---|---|
| Main menu | CO-OP under FREE PLAY, and SHIP BUILDER under that when that mod is there | `Button - OPTIONS` in `View - MainMenu/Button Container` |
| Pause menu, at work and in the Hab | CO-OP above OPTIONS | `Options_Button` in `Pause Menu Button Container/MenuContainer` |

- **The main menu is the one after the choice of a career** (CAREER, FREE PLAY, …). The page with the careers, which the game shows first, stays as it is: a guest without a career can't go into the host's shift anyway. An invite that was accepted in Steam works from both pages, as today. Whoever accepts one before they chose a career comes out of the ship onto the page with the careers again (`PlayerProfileService.ValidProfileLoaded`). There is no CO-OP there, so what they read begins with the career.
- **Room for two more:** the column holds 8 buttons of 36 with gaps of 12. With 10 it would end below the screen, so the gaps become 6, and nothing else moves. Run 227 has photographed both menus with copies of the game's buttons in them, and they fit.

## The crew's line in the pause menu

"Co-op: 2 players: Sam 34 ms (F8)" stood at the top left of the screen until 28 December 2026, in plain letters. The owner wanted it in the pause menu only, in the game's look.

- **Under the player's money,** at the top right, where that menu is empty: the players and their pings, or that the connection is lost or the session has ended (`CoopWords.Line`), and "3 changed values" when there are any, as [decided](../../../docs/goals.md). That a player's ship is different stands on CO-OP's page. Without a session only the values are there. At the CO-OP button the scene and the subtitles would lie behind it.
- **"SITE REMAINS ACTIVE"** above it, as the game goes on for the others in this menu. It takes the place of our message "The game keeps running for everyone while you're in the menu.", which lay on the ship's hazard line and on the page's tabs. That one still comes, once, when the line isn't there 3 s after the menu has opened (`RunsOn.InMenu`): without CO-OP in the menu, for whatever reason.
- **What only the plain line said** is told once as a notice now: that the host is in a ship, and how to get there.
- **"Test list: F7" goes.** F7 itself stays.
- **In the main menu there is no line,** as [the owner decided](../../../docs/goals.md) for the pause menu only. Whether somebody is hosting or connected, and who is there, is on the page behind CO-OP, so after one press. What happens meanwhile is told as a message, as today: connected, somebody joined, somebody left.

## Ending the shift and leaving

In a shift the pause menu has CONTINUE, INVENTORY, OPTIONS and ABANDON SHIFT. The last one leads to the main menu. The end of a shift isn't in that menu: it is the way home in the bay, the door named "Habitation Unit" in the Master Jack, or the clock. In Free Play the same door leads to the main menu.

| Who | Does | What they see |
|---|---|---|
| Host | Ends the shift at the door in the bay | "END THE SHIFT? It ends for the whole crew: Sam and Alex." NO, or hold YES |
| Host | ABANDON SHIFT, or that door in Free Play | "LEAVE THE SITE? 2 cutters will lose contact. They go on alone, each in their own copy." NO, or hold LEAVE |
| Guest | Looks at the door in a career | What the game shows there is grey, with SITE LEAD ONLY. A press makes the game's "blocked" sound, and nothing else happens |
| Guest | ABANDON SHIFT | The game's own question, as now. The button isn't grey, as they may leave at any time. The notice in the main menu says how to get back: CO-OP, GO THERE |

- **Hold, not press,** for the host's two: a slip costs everybody the shift. The key that opened the question has to be let go first, as with a gamepad ABANDON SHIFT and YES are the same button.
- **Alone, nothing changes:** with nobody connected, the game's own questions come.
- **Who may end it stays as it is:** the rule in `Campaign.MayEnd` isn't touched. Only the looks change, and a guest who gets past the grey door is still stopped there.

**How it is made** (`src/Menu/SiteLead.cs`, the feature `SiteLead`, which is only on with others in the session; runs 240 and 241):

- **The questions are the game's own, with our words.** Both places have a script (`ShowPromptPopup`) with all that a question needs. We copy that, change the words and turn the holding on. So what comes after YES stays the game's, and time goes on, as neither of them stops it.
- **The box is the game's box for holding** (`PRF_UI_Prompt_Default_PressAndHold`), which it uses on the page for equipment. It is smaller than on our drawings, 644 by 250, and the filling is a round picture beside YES, and not a bar. It is the only one of the game's boxes with a picture that fills: in any other one, a YES that is held counts at once. If it can't be loaded, the question comes in the game's usual box, with a press.
- **Grey is the game's own state** for what can't be used (`InteractableObject.SetInteractable`), as on its consoles without power. The game draws it and takes no key. We only write the line under the name, and make the sound.
- **When a part of it breaks,** the game asks as it always did, and a guest who says YES reads that only the host can end the shift.
- **Not in it: SAVE & QUIT in the Hab's pause menu.** A host who chooses that also leaves the crew alone, and only the game's own question comes.

## The page

It is the options page of the game: the same frame beside the same buttons, with tabs at the top, rows of 50 and BACK at the bottom. In the pause menu it stands where OPTIONS opens too, and everything else but the buttons lies in the dark meanwhile: the game has a layer for that in the menu (`Black Overlay`), which it switches on for its own pages. Three tabs:

| Tab | What is on it |
|---|---|
| CREW | Host and join, or the crew, invite and disconnect. A report |
| CREW RULES | The ten rules that the host sets |
| YOUR GAME | The four settings that are only yours |

**The explanations:** in F8 each rule has one or two lines in small print under it. The game's rows have no room for that. So the page shows the explanation of the row that is selected, at the bottom left beside BACK. That works with a gamepad too.

## Where each thing goes

### Session

| In F8 today | Afterwards |
|---|---|
| "Host for Steam friends" | CREW, alone: the row HOST FOR STEAM FRIENDS with the button HOST. While Steam answers, the row says CREATING A SESSION and the button CANCEL |
| "Join SAM", for each friend who hosts | CREW, alone: a row for each, with the button JOIN. With none: NO FRIEND IS HOSTING RIGHT NOW |
| "To join, accept a friend's invite, or …" | The explanation at the bottom |
| The line with players, ms and "same ship when loaded, all 840 parts match" | Goes, except what a player can do something about: that their ship is different. The rest is in [the crew's line](#the-crews-line-in-the-pause-menu) |
| The crew: suit colour, ms, where they are | CREW: a row for each player, with the suit's colour, HOST or YOU, where they are, and the connection as a word: GOOD, SLOW, BAD. While the host is in the Hab: IN THE HAB for the host and for the player who reads it, and READY, NOT READY, ON THE END SCREEN or IN A CALL for the others, as nothing says whether a guest is in the Hab or in the main menu. While the host is at work: IN THE SHIP for the host, also for a guest who isn't in it. Such a guest's PC gets no positions, so nothing stands beside the other guests then. F8's list says the same |
| "Invite friends (opens Steam)" | CREW, host: the row INVITE FRIENDS with the button OPEN STEAM |
| "Invite SAM", for each friend in the game | CREW, host: a row for each, with the button INVITE, then INVITED |
| "The crew is full." | The same words in place of those rows |
| Disconnect | CREW, last: DISCONNECT, for the host END SESSION. Both ask first, in the game's question box |
| – | CREW, guest: YOU ARE NOT IN THE HOST'S SHIP with the button GO THERE, for whoever left it ([decided](../../../docs/goals.md#decisions-2026-12-24)). It does by itself what our notice asks for today: disconnect and join again. That brings the ship's whole history, so no message changes |
| Report (F9) | CREW: the row REPORT A PROBLEM. F9 stays |
| Test list (F7), Reports folder | Stay in F8. F7 stays |
| Home network: name, address, code, port | [Stays in F8](#what-the-owner-chose) |

### Settings

| In F8 today | Afterwards |
|---|---|
| Friendly fire, Cutters kill in Free Play, Grapple players, Throw and push players, Tether players, Bump into players | CREW RULES, rows with ENABLED and the box of the game |
| Shock after breaking free, Safe after breaking free, Push and throw speed, Tether strength | CREW RULES, rows with the game's slider |
| "Set by the host. Shown as the host has them now." | The first line of the tab. The rows are grey for a guest and can't be selected for a change |
| Level me, Text chat | YOUR GAME, ENABLED and the box |
| Gore; other players' cutters and grapples | YOUR GAME, the game's rows with ◄ and ► |

### Chat and Values

| In F8 today | Afterwards |
|---|---|
| The last 12 lines, "Say something (Enter)" | Stay in F8 until the chat gets its own place in the game's screens, two steps later. Enter works without F8, as today |
| Values, and "3 changed values · Show · Reset all" | Stay in F8 |

**What F8 is then:** a window for testing, with VALUES first, then TESTING (home network, test list, reports folder) and CHAT. None of our messages sends a player there any more, except those about changed values.

## When something goes wrong

| What | In the main menu | In the pause menu, at work |
|---|---|---|
| Steam isn't ready | The page says so in its first row, and HOST is grey | The same |
| Joining failed: another version, full, wrong code, the host has left | The game's question box opens by itself, says why and what to do, with CLOSE, and with TRY AGAIN where that can help: not with two versions of the mod. Today F8 opens by itself for this | A notice, as now. Nothing opens by itself while somebody works |
| The host is gone | The same box, only with CLOSE | A notice, as now. Until they are back, or this player leaves, CREW has the row CONNECTION LOST or THE SESSION HAS ENDED with the button LEAVE, and the line under the money says the same. The first while this PC tries to reach the host again. The second, with the host's reason, when it no longer does: in a shift of the host's career that session is kept, for the pay |
| Another invite is accepted while a question is open | The question closes: its Yes would leave the new session | The same |
| In the training | HOST is grey, and the page says why | The same |

**The question box is our copy of the game's,** as [on the job board](native-crew.md#how-it-is-built). The questions [before a shift ends](#ending-the-shift-and-leaving) are the game's own: they belong to its door and its button, and don't stop time.

**These sentences name F8 today and change:**

| Now | Then |
|---|---|
| "To let friends join you, press F8 and then Host." | "To let friends join you, open CO-OP in the menu and choose HOST." On the page with the careers: "To let friends join you, choose or start a career. Then open CO-OP in the menu and choose HOST." |
| "To go to the host's ship, press F8, Disconnect, then join again." | "To go back, open CO-OP in the menu and choose GO THERE." On the page with the careers: "To go back, choose or start a career. Then open CO-OP in the menu and choose GO THERE." |
| "Steam isn't ready yet. Go to the main menu." | "Steam isn't ready. Check that it is running and online, then start the game again." At work: "… Go to the main menu once." |
| "It's in the reports folder (F8)." | Stays |

## What the owner chose

On 2026-12-27, from the drawings and three pictures of run 227: the first answer of each. What stands behind "Or" was the other one.

1. **CO-OP in the main menu, after the career is chosen.** Or also on the page with the careers, which the game shows first.
2. **CO-OP and SHIP BUILDER both in the column,** with smaller gaps between the buttons. Or SHIP BUILDER stays in its own list at the top right.
3. **The home network stays in F8.** Friends play through Steam, and only our tests use it. The game has no field for typing on these pages. The one with which a new profile gets its name could be copied for the four texts, if it should move.
4. **The crew as rows,** like all else on this page. Or as cards, as on the job board: nicer, but four of them fill half of the page, and INVITE moves down.
5. **It asks before DISCONNECT and END SESSION.** Today it doesn't, and the host's press ends it for everybody.
6. **F8 stays, for testing only.** Or it opens only after a switch in the settings file, so that players never see it.
7. **In the main menu the connection is only on the page behind CO-OP.** Or the small line of the pause menu also stands at the CO-OP button there, only while hosting or connected: then somebody who comes back after ten minutes sees that they are still hosting. The pictures show both beside each other.

## How it is built

| File | What is in it |
|---|---|
| `src/Core/CoopRows.cs`, `CoopWords.cs` | What this PC knows (`CoopSeen`), the rows that come of it, all texts and questions, and which row is chosen. They know nothing of the game, so the offline tests (`coopmenu`) ask them for every case |
| `src/Core/CoopChoices.cs` | [The owner's seven choices](#what-the-owner-chose), each in one place |
| `src/Menu/CoopScreens.cs` | The feature `CoopMenu`: opening, closing, what each row does |
| `src/Menu/MenuPlace.cs` | The main menu and the pause menu: our button in them, and the crew's line |
| `src/Menu/MenuPage.cs` | The page, and the mouse on it |
| `src/Menu/MenuBox.cs` | The question box |
| `src/Menu/MenuKeys.cs` | The keys of keyboard and gamepad, and their pictures |
| `src/Menu/CoopNow.cs` | What the page needs of the session |
| `src/Menu/SiteLead.cs` | The feature `SiteLead`: the questions before the host ends the shift or leaves, and the grey door of a guest |

- **The page is a copy of the game's options without its scripts** (`src/Game/GameCopy.cs`), beside them in the same menu. The scripts write the player's own settings of the game, and the game shows its pages by their names in a graph (Doozy) that ours isn't in. So we open and close it, and read its keys and the mouse ourselves.
- **The button is a copy of OPTIONS with its scripts,** as they are its looks, sounds and keys. What a click on it does in the game is taken out of the copy.
- **While our page is open** the game's key for going back is off (`BackButtonService`), and so are the buttons under the page. The main menu's stay in sight beside the page, as they do beside the game's options, and the mouse can't reach them. The pause menu's rest (`DisableMainButtonNavigation`), and the pause menu can't close under the page.
- **Each of the game's menus has its own list of actions** (`FrontEndActions`, `PausedActions`, `NISActions`), and only one is on. We ask all three for the same six. So the keys are those that the player has set.
- **A row that is grey can be chosen,** so that a guest can read what a rule does. Its background is a dim yellow then. The pictures don't show that.
- **At work, JOIN and GO THERE close the pause menu too:** the ship that comes then can't load while the game waits in its menu. REPORT closes it for F9's box (`Coop.Report`).
- **The pause menu of the Hab is the ship's,** with other buttons. In both, OPTIONS is the button named `Options_Button`: the scripts that say what each button is (`PauseMenuButton`) are on none of them any more.
- **For 0.4 seconds a click and the key for Yes do nothing** when something else lies where the player has just pressed (`CoopScreens.Rest`): HOST has become CANCEL, a question has opened or closed, the F8 menu or F9's box over it has gone. Otherwise the second half of a double click would cancel the session that the first half began. The other keys work again after three frames.
- **While the game's options are open,** CO-OP does nothing. They stand beside the main menu, whose buttons stay in sight.
- **When one of the two menus isn't as we know it,** such as without OPTIONS, only that one does without CO-OP, until the player leaves it. The log says so once, our texts name F8 meanwhile, and the other menu keeps its button.
- **When a part of ours breaks,** the feature goes off like any other: button and page go, the game's menus are as they were, and all our texts name F8 again. So F8 keeps everything for hosting and joining.
- **The ship builder closes F8 while its window is open,** by the names `ShipCoop.Coop.Instance` and `PanelOpen`. For our page there is `CloseMenu()` in the same place, which it doesn't call yet.

## Measures

- **From run 227 at 1920 × 1080.** The page's frame: 406 to 1848 and 219 to 1001 in the main menu, 316 to 1880 and 218 to 1040 in the pause menu. Its tabs are 45 high, the rows 50 with gaps of 15. A row's words are Rajdhani Bold 24 in `#E7BA29`, and thinner in black on the chosen row, which is all yellow. In the pause menu the scene shows through the page, at about a fifth of its strength.
- **A guess in the pictures: the button in a row that isn't chosen,** such as JOIN, with a thin frame. The game has only one row with a button (BUTTON MAPPING), and run 227 shows it chosen, black with yellow words.
