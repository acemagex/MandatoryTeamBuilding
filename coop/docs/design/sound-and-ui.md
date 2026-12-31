# Sound and interface: what co-op needs to feel like the game's own

A study of 2026-12-23, for R17, B6 and the sounds after them ([build order](../build-order.md)). It says how the game shows and sounds things, what each moment of a co-op session needs, and in which order to build it. The missing sounds, with links and licences, are on [their own page](sound-and-ui-sounds.md).

**How it is known.** *Read* means: read in the game's files or code. *Proposal* is ours. Nothing on this page was tried in the game, as the PC was busy. A second reader checked the names, the licences and the "Today" columns against their sources. What has to be tried first is listed at [the end](#to-try-in-the-game-first). The owner's [answers](#choices-for-the-owner) of the same day are worked in.

## In short

- **Most of it is there already.** The game has markers for things in the world, warning boxes, a radio box with a face, progress bars for team-mates, key pictures for keyboard and gamepads, and about 995 sound events. Our code can load all of them without Unity Editor.
- **The biggest gain is to use the game's own marker system** for names and pings. It follows a thing, stops at the edge of the screen and shows the distance.
- **What is ours on the helmet display is in the display's font,** PrintChar21, and in its colours ([our boxes](#our-own-boxes-on-the-display)). The F8 menu has the menus' font, Rajdhani.
- **Three things are missing in the game:** sounds of flesh, bone and blood; a sign of who a team-mate is and how they are; and words for co-op.
- **Sound in vacuum mostly follows the bus it is on.** On the right bus our own sounds go quiet without air, as the game's do.

## Part 1: how the game does it

### Loading

| What | How | Known |
|---|---|---|
| Screens and boxes | Addressables, with the key `Prefabs/UI/...`, without `Assets/Content/` in front. They lie in the bundle `ui-base` | read |
| Fonts | By name: `PrintChar21 SDF`, `Rajdhani-Bold SDF`, `Electrolize-Regular SDF`. Bundle `ui-fonts` | read; our code does this for Rajdhani |
| Pictures of keys | `ControlSpriteAsset/MKB/F8_ControlSpriteAsset.asset`, and the same for the gamepads. 517 in all | read |
| Sounds | By name, through Wwise | in use |
| Events of the interface | `Main.EventSystem.Post(...)`, as the mod does for other events | in use |

Copy a box out of a prefab without its controller script. Most controllers listen to the game's events and would answer to them twice. For the same reason, look at everything that listens to an event of the game before posting it.

### Fonts

| Where | Font and size |
|---|---|
| Helmet display | PrintChar21, 11 to 18, capitals, warnings bold |
| Salvage bars | Electrolize, 15 |
| Menu buttons | Rajdhani Bold, 27 |
| Rows with options | Rajdhani SemiBold, 23.5 |
| Radio box | Noto Sans CJK, 12 to 14 |

### Colours

| Colour | For |
|---|---|
| Amber `#E7BA29` | Everything normal: text, bars, frames |
| Dark amber `#A67D00`, `#866B14` | Thin lines and frames |
| Dark text `#181818` | On a filled amber box or a button under the mouse |
| Red `#FF6C6C` | Danger, always with white text |
| Teal `#28DBAF` | Help and tutorials |
| Green `#89FF8A`, blue `#6CDFFF`, red `#FF6C6C` | Barge, processor, furnace |
| Black at 53 to 75% | Behind text and bars |

The setting for colour blindness changes the whole picture, so it works on ours too (read). Never tell two things apart by colour alone: a suit colour always comes with the name, a warning with an icon.

### Shapes and movement

- **Boxes are square.** Thin frame of one line, no rounded corners, no shadow. Frames: `SquareStroke_3@24px`, `frame_bracket_sliced`.
- **Warnings:** red, 220 × 50, with `icon_hazard_warning` and white text. They fade in and out every 0.3 s (`PRF_Critical_Event_Warning`).
- **Notices:** a filled amber box with dark text at the left, 480 wide, the first one 184 from the top. It comes after 1 s, stays 4 s and fades for 3 s (`PRF_Notification_Stack`).
- **Radio:** a picture that flickers, a black box, and text that appears letter by letter (`PRF_Subtitle_Entry`).
- **Large messages:** 800 × 600, nearly black, thin dark amber frame, one amber button (`PRF_UI_Message_Popup`).
- **Anything that can't be undone is held, not clicked:** `PRF_UI_Prompt_Default_PressAndHold`.
- **The display goes off and on again** when the suit restarts (`HUDRebootEvent`). Markers go along with it. Our boxes should too.

### Where things are on the helmet display

It is drawn for 1920 × 1080, with 25 pixels free at each edge.

| Place | What is there |
|---|---|
| Top centre | Salvage bars, clock. A bracket for team-mates' bars under one's own, off in normal play |
| Top left | Notices about salvage, one under the other |
| Middle left | Work order, 470 wide |
| Middle right | The box "RADIO MALFUNCTION", 159 from the top |
| Bottom left | Prompts for scanner and lamp |
| Bottom centre | Suit, oxygen, health and fuel. Warnings left and right above them |
| Bottom right | Tool, heat, wear, tethers |
| Around the aim | Distance, mass, what you look at |

Free for us: below the notices, below that box, and the space between the aim and the bars (`HudSpace.cs` finds that).

### Our own boxes on the display

The owner said yes to them on a sheet with pictures (2026-12-27). `Hud.cs` draws them, `App\Boxes.cs` says what stands there, and `Core\BoxPlaces.cs` where names and arrows go.

| Box | Where | What it shows |
|---|---|---|
| Messages | At the left, under the game's own notices. In the menus at the top centre | Amber with dark text, red when somebody died |
| Names | Above the helmet | In the colour of the suit, with the distance. Outside the picture an arrow with the name beside it |
| Sign at a name | Above it | `! NO SIGNAL`: nothing came from them for 3 s, or their connection is lost. `! O2 LEAK`: a hole in their suit is open. `! WEAK SIGNAL`: a ping above 250 ms for 2 s |
| Pings | At the part, or at the place | A diamond and corners in the colour of the suit, then who, what and how far. An arrow outside the picture |
| Level me | Between the aim and the bars | The keys as pictures, and a bar that fills |
| Grappled or tethered | At the same place, lower | The game's warning tape, who holds you, the key as a picture, and a bar |
| The connection | Middle right, below "RADIO MALFUNCTION" | `CO-OP LINK LOST` with "RETRYING", or for a host "WAITING FOR SAM" for up to a minute. `WEAK CO-OP LINK` with the ping |
| Report (F9) | In the middle | The box in which the game asks something |
| Typing in the chat | Between the aim and both of the crew's lines | "TO THE CREW", the keys as pictures, and the field of the report. It stays there while the crew begin and end. It goes higher for the warning at a grapple, for the clock of somebody who is dying while the crew speak, and for lines of the crew that reach higher than usual |

- **A name never lies on a visor.** The helmet counts as a ball around the head's place on the screen, so it makes no difference how far away its player is, or which way up. Without room above it, the name stands beside it at the top of the screen. Somebody who fills the picture has none. The name of a player further away goes above the helmets in front of it too.
- **They come and go with the game's display:** not in the pause menu, on the screen after a shift, from a death in a career until the clone is there (the game's report comes up in that time and fills the screen), or while a suit starts anew. The messages wait for a suit that starts anew. Names and pings also go while this player is at the shop or a message window, as the game's own markers do at its shop.
- **The line about the connection** isn't among them any more. It is [in the pause menu](co-op-menu.md#the-crews-line-in-the-pause-menu), in the game's look, and F8 has a longer one (`Coop.Summary()`). In the main menu the page behind CO-OP says it.
- **The game's prefabs aren't copied.** They come with controllers that listen to the game's events, and a frame, a bar and a line of text are quickly drawn. Its font and its pictures of keys are used from memory.
- **Nothing is made anew in a frame.** What is said goes into a list, and the canvas only touches what has changed. Without the game's font, as before it has loaded, `OnGUI` paints the same list with Unity's plain one.
- **Still Unity's plain font:** "SUIT BURNING" at the edge of a hot suit, and the test list (F7).

### Words

Short, dry and official. The company is worried about its equipment, not about you.

- **On the display:** capitals, two or three words: "RADIO MALFUNCTION", "O2 LEAK", "CANCEL TETHERS".
- **In a message:** "Warning: ..." or "Caution: ...", then a fact. No exclamation marks.
- **People** are cutters. A clone is a "Spare", as in "Spare Replacement Notice".
- **Use the game's own text by its number** where one fits. It is then in the player's language: 1238 "Radio Malfunction", 2493 "Cancel Tethers", 9621 "No Connection", 9628 "Retry Connection". Our own texts are English only.

### Sounds of the interface

All flat, so for the player's own ears.

| For | Event |
|---|---|
| Mouse over a button, press, back, go on, slider | `sfx_ui_hud_btn_over`, `sfx_ui_hud_btn_select`, `sfx_ui_hud_btn_back`, `sfx_ui_hud_btn_continue`, `sfx_ui_hud_btn_slider` |
| Something opens | `sfx_ui_hud_pop_up` |
| It isn't allowed | `sfx_HAB_interaction_blocked` (0.14 s), `sfx_HAB_terminal_locked` (0.58 s) |
| Something is done | `sfx_hud_interaction_complete`, `sfx_hud_pop_up_confirmation` |
| Danger close by, until stopped | `sfx_hud_alert_hazard_close` |
| Leaving the work area, until stopped | `sfx_hud_alert_boundary_warning`, `sfx_hud_alert_boundary_danger`, ended by `sfx_hud_alert_boundary_stop` |
| Shift | `sfx_hud_alert_1_min_left`, `sfx_hud_alert_shift_countdown`, `sfx_hud_alert_shift_end` |
| Radio: knock, open line, end of a sentence, line cut off | `sfx_helmet_radio_knock` (0.32 s), `speFX_weaver_startTalking` (until stopped), `speFX_weaver_stopTalking` (0.1 s), `speFX_callDisconnect` (0.48 s) |
| Suit on | `sfx_player_suit_startup` (6 s) |

**The length says what an event is,** in `SoundbanksInfo.xml`. 0 seconds: it makes no sound and only sets or stops something, like `CommsDish_Interference_State_01`. Endless: it needs its stop. Some also do more than sound. `sfx_player_suit_shutdown` and `sfx_player_cloned` never end by themselves and start panicked breathing, so they aren't for us.

### Key prompts

`ContextualButtonPrompt` shows a key as a picture and changes by itself between keyboard and gamepad (read). It only knows the game's own actions. Our keys (F8, F7, B, Enter, N) have no action, so we put their pictures next to the text ourselves. The game has a picture for nearly every key, in `Main.Instance.MainSettings.ControlSpriteListAsset.MKB_ControlSprites`, by names that differ a little from Unity's (`Core\KeyNames.cs`). The comms box takes the one for skipping from there (`SkipHint.cs`).

### The comms box

Each speaker's part is a `SubtitleEntry`. Its upper row (`SubtitleHeaderContainer`) lines up what is in it by itself: the name in white, then the place in yellow brackets. Another part put into that row finds its place, and nothing moves as long as it says that it is no taller than the letters. With the game's subtitles off there is no box at all.

### The story's scenes in the evening

After some shifts the Hab holds the player until a scene is over: START SHIFT and every screen are off (`Hab3DController`, `HabAfterShiftAsset`). All of this is read in the game's code and data. There are 16 scenes of three kinds:

| Kind | How many | What ends it |
|---|---|---|
| One line (`Speech`), up to 89 seconds | 4 | The clock: 3 seconds after the length of its recording |
| A timeline of lines and music (`PlayableDirector`), up to 75 seconds | 9 | The clock: 3 seconds after its length |
| One line (`UnityEvent`) | 3 | The end of that line, which the game also reports when the voice is stopped |

Then the game saves the career, puts the player to bed, and counts the scene as seen. The clock doesn't hear of a voice that is stopped. Whoever skipped the longest line (`LouHopes`) sat there in silence for a minute and a half, and when they left, the scene came back at the next visit, as it had never been counted. That is how a guest got stuck.

**One press ends the whole scene** (the owner, 27 December 2026; `Evening.cs`). It puts the clock past its end, and all that follows is the game's own: the career saved, the sleep, the scene counted, the next morning. A timeline is stopped as well. They hold nothing but lines and music, so nothing else is left out. Five of the nine never stop their music themselves, so the skip sends the game's own `mus_narr_underscore_stop`.

Three more ways to get stuck, and what gets the player out:

- **The scene is only announced** ("you have a message"), and that was skipped: START SHIFT is off already, and the scene waits for the button at the terminal. The key starts it, as that button does. So two presses get through, and nobody loses a scene that they haven't heard.
- **Nothing reports the end of the third kind's line:** we do, 0.7 seconds after the press.
- **The way to bed gets lost.** It is an event that only one place in the Hab's menus listens to (`GoToFinishAfterShift`). When the scene is over and no morning has come after 4 seconds, we send it again, also without a press. Not while a ship loads: a guest who is taken along to the shift before the morning would get it in the loading screen.

**The scenes in the box of a message** ([which ones](crew-story.md#what-the-story-runs-on)) hold the player just as firmly: CONTINUE is grey until the scene is over, up to 280 seconds. One press ends those too (`BoxScene.cs`). CONTINUE comes back with a counter that the scene adds near its end. So the skip adds the counters that the scene still has ahead of it, moves it behind the last one, and stops its music. The last seconds still play, as they lead back to the message. The game takes CONTINUE away up to a second after the scene began. A press before that waits for it, else the button would stay grey for good.

Other scenes of the day and in the bay that are on a timeline also stay silent after a skipped line, until the next one's time. Those are left as they are. For a gamepad our actions first need buttons: the menu and the chat (planned in the [refactor plan](refactor-plan.md), step 17), and the ping.

### Sounds that act on the whole game

Read in the sound banks. An event can do more than play its sound, and some of that counts for everything and not only for the source that it is posted on. So these are never posted for another player:

| Event | What else it does |
|---|---|
| `sfx_mech_thruster_stop` | Ends a part of the player's own jets. End another player's by the number that `PostEvent` gave |
| `sfx_mech_tether_first`, `sfx_mech_tether_second`, `sfx_mech_tether_stop` | End a part of the player's own tether |
| `sfx_mech_scanner_enter`, `sfx_mech_scanner_exit` | Turn everything else down or up, as if the player had the scanner on. `sfx_mech_scanner_toggle` is only a click |
| `sfx_mech_tether_launch`, and those of stinger, splitsaw and grapple | Say that the player's right hand is busy. `ToolSounds.cs` puts that back at once |

`Player_Fuel` counts for the jets too: without a value of their own for the source, another player's jets go silent when one's own tank is empty.

### Sound without air

Mostly the game turns whole buses down when there is no air around the player (read in the sound banks, state `In_Pressurised_Area`). A few dozen single sounds also get quieter or duller. The buses that matter to us:

| Bus | Without air |
|---|---|
| Collisions (`2644828554`) | silent (-96 dB) |
| Explosions, glass, things that melt (`1521114464`) | nearly silent (-40 dB) |
| Hazards (`586071234`) | nearly silent (-56 dB) |
| The player's own body (`4083419649`) | unchanged, always heard |

Upgrades bring part of it back. "Audio Resynth I" lets the suit make up the sound of hazards nearby, and II and III add explosions, collisions and range. The player also hears through what their hands touch.

**For our bank** ([built since 2026-12-25](../sounds.md)):

- One's own body goes on the player's bus.
- What comes from others goes on the bus for collisions. It then follows the game by itself, and without air only the dull copy is left. One bank is enough for both.
- Some of the game's sounds that we play for others may not go quiet by themselves: nothing was found that turns down `sfx_player_suit_sprayed` and `sfx_dirtyAir_impact_m_body`. Our code then turns them down itself, as `LookSound.Loud` already does for one source at a time. We can't make the game's own sounds dull, only quiet.
- **Others' bodies are dull and quiet without air, up to 15 m** (decided). The game would leave them silent until "Audio Resynth". So our code makes a dull copy of each sound and plays that on the player's bus. `Air.cs` knows the air of each room. It still needs a way to ask for the room that a player is in.

## Part 2: a co-op session, moment by moment

**Needed:** it feels unfinished without it. **Good:** clearly better with it. **Extra:** eye candy. The words in quotes are proposals.

### Hosting, inviting, lobby

| What | Today | Should be | From the game | |
|---|---|---|---|---|
| Way in | [A button "CO-OP"](co-op-menu.md) in the main menu and the pause menu, and F8 | As it is | `Button - OPTIONS` of each menu | needed |
| The co-op menu | [A page like the game's options](co-op-menu.md). F8 has our own boxes, no sound, mouse only | Rows and buttons of the options screen, with their sounds, and usable with a gamepad | `PRF_OptionEntry_Bool`, `PRF_OptionEntry_List`, `PRF_OptionEntry_Slider`, `PRF_OptionEntry_Button` | needed |
| Crew list | Text with ping and state | A card for each player: Steam picture, name, suit colour, state. Ping as a word: good, slow, bad | `MainMenu_ProfileCard` as the model | good |
| Somebody joins | A notice: "SAM JOINED" | Amber notice at the top, "CUTTER ON SHIFT: SAM", and a radio knock | `PRF_Notification_Stack`, `sfx_helmet_radio_knock` | needed |
| Invitation or join fails | A sentence | The same, with what to do next and "Retry Connection" | text 9628, `PRF_UI_Message_Popup` | good |
| Changing a rule as host | The guests get a sentence with the rule | The same as a notice, for the host too: "SITE RULE CHANGED: FRIENDLY FIRE OFF" | `PRF_Notification_Stack` | good |

Don't use the game's own popup class (`LynxPopup`) at work or in the pause menu: its questions there stop time, and in co-op time goes on. Copy how the box looks. Each question has a switch for that, and the job board's in the Hab have it off ([more](native-crew.md#the-question-box)).

### Joining during a shift, loading

| What | Today | Should be | From the game | |
|---|---|---|---|---|
| Waiting for the host's ship | "Loading the host's ship..." | On the loading screen: who is in already, and a striped bar that moves | `LoadScreenCanvas`, `PRF_Scrolling_Warning_Bar_Small` | needed |
| The host is doing something else | A sentence, once | It stays on screen until it is over: "STAND BY. AWAITING SITE LEAD" | the same bar | good |
| The first look | The suit simply is there | The helmet display starts up, as after a restart | `HUDRebootEvent`, `sfx_player_suit_startup` | good |
| Others see somebody arrive | The body appears | The body comes out of the Hab's door, or fades in with a short flicker | none | extra |
| Not the same ship | A sentence | A large message, with a button that joins again | `PRF_UI_Message_Popup` | good |

### Working side by side

| What | Today | Should be | From the game | |
|---|---|---|---|---|
| Name | [Built](#our-own-boxes-on-the-display) | Always on, as now (decided), above the head, in the display's font and the suit's colour, with the distance. Outside the picture it stops at the edge, with an arrow | `HUDMarkerEvent.Create`, model: `HUD Marker - Hazard - Danger - Distance` | needed |
| How a team-mate is | A red sign at the name: "NO SIGNAL", "WEAK SIGNAL", "O2 LEAK" ([built](#our-own-boxes-on-the-display)) | An icon with a word at the name, only when something is wrong: "O2 LEAK", "ON FIRE", "SHOCKED", "NO SIGNAL", "SPARE REQUESTED" (decided) | icons of the hazard markers, `PulsingUI` | needed |
| Ping | [Built](#our-own-boxes-on-the-display) as a marker of our own, in the suit's colour, with the thing's name | The game's marker in the suit's colour, with the thing's name when the scanner knows it: "SAM: FUEL TANK 14 m" | `PRF_Marker_LookHere`, `sfx_mech_scanner_highlight` | needed |
| Ping for danger | None | Hold the key: the red marker with "WARNING", and a short alarm for everyone within 50 m | `HUD Marker - Hazard - Danger - Distance`, `sfx_hud_alert_hazard_close` for 1 s | good |
| Chat | In the radio box, silent. Its field is [built](#our-own-boxes-on-the-display) | The same with a knock at the start and the click at the end | `sfx_helmet_radio_knock`, `speFX_weaver_stopTalking` | needed |
| Others' tools | Stinger, splitsaw, grapple, tethers, scanner (`src\ToolSounds.cs`) | Also charges, at the same volumes | `sfx_phys_obj_demo_charge_impact` | good |
| Team-mates' salvage | Only at the end | A thin bar with the name for each, under your own, always shown (decided) | `PRF_NPCSalvageIndicator`, made for the team-mates in the story, and switched off by default | needed |
| Gesture | None | A key for thumbs-up. Others see it and hear the glove | `anim_player_thumbsup`, `sfx_player_thumbs_up` | extra |
| Lamp of others | Not shown: a team-mate in a dark ship is dark | A lit lamp on the helmet, and light in front of it for the nearest one. On and off as they have it. Needs one bit in a message | the game's own lamp | good |
| Jets of others | The gas is seen, and its hiss is heard up to 15 m, softer when they only turn | As it is | `sfx_mech_thruster_start` ([its stop isn't safe](#sounds-that-act-on-the-whole-game)) | built |

The game's marker shows no name, only a picture and a distance. We make a copy of the prefab for each player at the start, add a text of our own for the name, and hand that copy to `HUDMarkerEvent.Create`. The game's marker controller then moves it. Don't use the text that is there: the marker writes the distance into it in every frame. `HUDMarkerEvent.Update` changes the colour of the marker's own parts, not of our text. The game fades its markers in some cases: ours has to stay visible at every distance and behind walls, as the names do now.

**The bars** go where the game has its own for team-mates: a bracket under one's own bar, 780 wide and 80 tall. It holds two of 360, so with three team-mates each gets about 240, and long names are cut off. We copy the box without `SalvageIndicatorController`, which listens for the story's people by name. Nothing new has to be sent: the host already tells everybody once a second what each player has salvaged and destroyed (`ShiftNews`). The game's notices come in below the bars, so ours do too.

### Cutters and other players

Only with friendly fire on. **Nobody is warned when somebody aims at them** (decided). So nothing about aiming has to be sent. Whoever aims does see it: [the reticle turns red](#the-reticle-on-a-player), also with friendly fire off. Whoever is already being heated by a stinger is warned (the owner, 2026-12-25).

| What | Today | Should be | From the game | |
|---|---|---|---|---|
| Hit by a beam | "X's stinger hit you." | The red flash of the helmet, the sound of the wound, your own cry. The sentence only when you live | helmet overlay, `vo_player_grunt_gen_medium`, [sounds 3 and 5](sound-and-ui-sounds.md) | needed |
| A stinger heats your suit | – | For about a second before it burns through: a sizzle that rises, a glow at the edges of the view on the side it comes from, and a sign that grows, "SUIT BURNING" ([how](../blood.md#where-a-stinger-heats-a-suit)) | [sound 5](sound-and-ui-sounds.md) | built |
| You point at somebody | Nothing | The reticle turns red and latches to them ([how](#the-reticle-on-a-player)). The owner, 2026-12-25, instead of "nothing" the day before | the game's own reticle | built |

#### The reticle on a player

`src\RedAim.cs`, and `src\Core\Latch.cs` for how it moves. The game's reticle goes to a part that the grapple can reach, and is in the middle of the view otherwise. On a player it does the same, in the game's red for danger, `#FF6C6C`. **It never shows something else than what the tool does:**

| Tool | Where it is | Whom it is on |
|---|---|---|
| Grapple | On the place on them that would be caught | Whom a press would catch (`Catching.Aims`) |
| Tether | The same, also while one is being placed | Whom it would take (`Tethering.Aims`) |
| Stinger | In the middle, as always: the beam meets them there | In whom [the beam ends](player-body.md#what-is-under-the-crosshair) (`UnderAim.Stinger`) |
| Splitsaw | Its line stays where the cut goes, and turns red | Whom the cut would go through (`Hitting.Through`) |

- **Red says that a living player is there and in reach,** not that the tool can harm them now: also with friendly fire off, and right after they broke free. Never for the dead, and never through a wall.
- **Not by colour alone:** four wedges close in around it. They are ours, on the game's display, so they bend and dim with it.
- **The distance** under it is the one to that player.
- **While somebody or a part is on the line,** or when nobody may be grappled or tethered, the reticle isn't moved. It only turns red when a player is in the middle of the view: that is where a throw goes. The same while the right hand holds on to something, as the game takes no press of the grapple then; a tether still catches players, so the reticle goes to them for that one.
- **It lets go softly:** it stays for 0.12 s more, and then the game takes it back in its own way. [Two dials](dev-menu.md#sounds-other-players-looks-and-what-is-told).
- **No tool aims by itself,** the view isn't turned, and nothing is sent.
- **Not for demo charges:** they can't be put on a player.

### Holding a part together, grapple, tethers

| What | Today | Should be | From the game | |
|---|---|---|---|---|
| Somebody has your part | "X is already holding that." | Until both can pull (N4): the same box at the part, and the "blocked" sound. After that: a thin line in their colour, so both see who pulls where | `sfx_HAB_interaction_blocked` | good |
| Together it moves | Nothing | The mass display shows both: "2 CUTTERS" | `PRF_HUD_MassMeter` | extra |
| Somebody grapples you | [Built](#our-own-boxes-on-the-display) | Keep it: it fits. Red of the game, PrintChar21, and the key as a picture with a bar | `PRF_Scrolling_Warning_Bar_Small`, `ContextualButtonPrompt` for the jump key | needed |
| A hook gets hold of your suit | The rope's sound | Also a short metal click on the suit | [sound 11](sound-and-ui-sounds.md) | extra |
| Tethered | The box is [built](#our-own-boxes-on-the-display). The sentence for the one who did it is a notice | The box as above. The sentence becomes a notice | `sfx_mech_tether_second` | needed |
| Thrown, pushed, broke free | "X threw you!" | No sentence. You see and hear it: a hand on the suit, a breath | `sfx_player_fol_suit_pat`, `vo_player_exertion_medium` | good |

### Trouble with the connection

| What | Today | Should be | From the game | |
|---|---|---|---|---|
| It is slow | [Built](#our-own-boxes-on-the-display), at the middle right | After 2 s of bad values, a small amber "WEAK SIGNAL" at the bottom right. No sound | place of the box below | good |
| It is lost | The box is [built](#our-own-boxes-on-the-display), without a sound and without "RECONNECTED" | A copy of the box "RADIO MALFUNCTION" blinks just above the game's own place for it. The line cuts off, then a soft crackle until it is back. Under it: "RETRYING", then "RECONNECTED" | `PRF_Radio_Malfunction_Controller`, `speFX_callDisconnect`, `sfx_player_suit_interference_loop_SMALL` with `sfx_player_suit_interference_loop_stop` | needed |
| A team-mate's connection is lost | "NO SIGNAL" at their name after 3 s, and it stays where they were last. The body is still gone after 4 s | "NO SIGNAL" at their name from the first second, and the body stays, still, until they are back or have left | the state icon above | needed |
| The host is gone | Two sentences | A large message: the ship stays, but nobody else sees it any more. Buttons "Stay" and "Main menu" | `PRF_UI_Message_Popup` | good |

The box is in the helmet display already, and `ToggleHelmetMalfunctionUIEvent` switches it on and off. We copy it all the same: that event also distorts the whole view, when switching off too, and the game sends it for a scene of its own (read).

### Damage and death

The rules are in [Damage and death](damage-and-death.md), and so is the full list of notices ([section 11](damage-and-death.md#11-texts)). This is only what is seen and heard.

| What | Today | Should be | From the game | |
|---|---|---|---|---|
| Own damage | The game's own | Unchanged | | |
| A team-mate is hurt | Nothing | Their cry over your radio, up to 100 m, at most every 4 s, and the icon at their name (decided) | `vo_player_grunt_flame_major`, `vo_player_grunt_electric_medium`, `vo_player_grunt_cryo_medium`, `vo_player_grunt_gen_major` | needed |
| Their suit leaks | Nothing | The hiss, placed at the hole | `sfx_player_suit_sprayed` (10 m, until stopped) | needed |
| Flesh, bone, blood | Nothing | At the place, with the wound | [sounds 1 to 9](sound-and-ui-sounds.md) | needed |
| A helmet breaks | Nothing | Glass at the place | `sfx_hazard_vaporize_glass_medium` (25 m) | needed |
| A team-mate dies | Nothing. Only the two concerned get a sentence, when a player did it | A last cry over your radio (decided), cut off in the middle. The marker turns red and stays 10 s where they died, and one line at the top | `vo_player_death_exertion`, `speFX_callDisconnect`, `HUD Marker - Hazard - Danger - Distance` | needed |
| You nearly die | The game's red edge | Your heart, slow and dull, under 20% health | [sound 12](sound-and-ui-sounds.md) | extra |

**Death messages.** An amber notice for everybody else, in the tone of a form: name and cause, and below it who did it. "SAM: DIVIDED BY EQUIPMENT", "OPERATOR: ALEX". The line for each cause, the report for the one who died and the notice for the one who pays are all in [Damage and death, section 11](damage-and-death.md#11-texts).

### Coming back

| What | Today | Should be | From the game | |
|---|---|---|---|---|
| Waiting for the new body | The game's screens | Unchanged, and without the report in Free Play: there it takes 3 s (decided). Meanwhile the view of a team-mate, if that is easy | | extra |
| A Spare arrives | Nothing | "SPARE ON SITE: SAM" for the others with a radio knock, and the icon at the name goes away | `PRF_Notification_Stack`, `sfx_helmet_radio_knock` | needed |
| Your own old body | There are no bodies yet. They will stay (decided) | When you look at it: "YOU. PREVIOUS ISSUE" | box for what you look at | extra |

### The end of a shift, pay

| What | Today | Should be | From the game | |
|---|---|---|---|---|
| The host starts the shift | A sentence | A countdown of 3 s with a short tone for each, and a notice | `PRF_Button_Hold_HAB_GlobalStartShift`, `sfx_hud_pop_up_confirmation` | good |
| A guest presses "End shift" | "Only the host can end the shift." | The button is grey, with "SITE LEAD ONLY". On a press: the "blocked" sound | `sfx_HAB_interaction_blocked` | needed |
| The host ends it | A sentence | A held button for the host, and 5 s of warning for all | `PRF_UI_Prompt_Default_PressAndHold`, `sfx_hud_alert_shift_end` | needed |
| Pay | A box of our own beside the result | A table in the result's own look: salvaged, destroyed, Spares, pay. The best in each row in amber | fonts and lines of the result screen | needed |
| Small awards | None | One dry line for each player: "MOST SPARES USED: SAM" | | extra |

### Leaving

| What | Today | Should be | From the game | |
|---|---|---|---|---|
| A guest leaves | "X left" | "CUTTER OFF SHIFT: SAM", and the radio's end click. The body fades | `PRF_Notification_Stack`, `speFX_weaver_stopTalking` | needed |
| The host leaves | The guests go on alone, each in their own copy. A sentence tells them | The host is asked first: "3 cutters will lose contact." Hold to confirm. The guests get the large message from [above](#trouble-with-the-connection) | `PRF_UI_Prompt_Default_PressAndHold` | needed |
| [The game goes on in the menu](menus-and-windows.md) | A small line in the pause menu, "SITE REMAINS ACTIVE". A sentence, once, only where that can't be made | The same | pause menu's own text | good |

### What stays for now

The test list (F7) stays visible ([decided](../../../docs/goals.md#decisions-2026-12-22)). When a feature fails, that message stays in plain words, as decided, unlike all the others, which are dry and official (decided).

### Voices

- **No voice chat.** Steam and Discord have one, and ours would need a microphone, echo control and a lot of traffic.
- **Cries over the radio** are in the table for damage. The game's voices are flat, which is right for a radio: they come out of your own helmet. Each suit keeps one volume, so they don't all scream at once.
- **Breathing of others** can be heard with helmets together, within 1.5 m: `vo_player_exertion_breath_large_os`, very soft. Extra.

### More eye candy

All extra, and behind the setting for effects where they cost time.

- The rim of a team-mate's visor lights up in the colour of their suit when they write or ping, so one sees who is speaking (`src/Core/RimLight.cs`, `src/Damage/VisorLook.cs`). **Built,** for 1.2 s. The face and the cracks stay free. Not on the dead, and not where the glass is gone. How long and how bright are in the dev menu.
- A flash on the visor of others from a cut close by.
- Sparks where a splitsaw hits a suit, before the blood.
- A burn mark on suits after fire, frost after cold, both fading in a minute. Thin meshes, as for [stains](player-rig.md#8-effects).
- A lamp that flickers when its owner's connection is bad.
- Dust in the light of the lamps, and a glow of the jets on walls close by.
- Hands: two players at a door or a part let their gloves rest on it, once IK is in (B2).
- The picture in the radio box flickers more when the sender's connection is bad (`PortraitDistortionController`).

## In which order to build it

It fits into the steps that are there. Each row can be tried on its own.

| Step | What | Waits for |
|---|---|---|
| R8 | The rules get names that a notice can show | nothing new |
| R9 | One place that knows how the connection is: good, slow, lost, back | nothing new |
| R10 | `Ui/Hud.cs` draws everything. Every sentence of ours gets a kind: notice, warning, radio, large message | R9 |
| R17a | The look: PrintChar21 on the helmet display, the game's colours, square boxes, the four kinds, their sounds | R10 |
| R17b | Markers of the game for names and pings, with the arrow at the edge. Team-mates' salvage bars | R17a, tried in the game first |
| R17c | "RADIO MALFUNCTION", "NO SIGNAL", grapple and tether boxes. Others' jets, tethers and charges can be heard | R17b |
| With R12 | The lamp on others' helmets | the player figure in one place |
| R17d | The co-op menu from the game's own rows, the button in both menus, gamepad. Not for the tab "Values": [that one](dev-menu.md#4-the-menu) keeps our own rows and is for the mouse | R17a |
| R17e | Pay, end of the shift, loading | R17a |
| B6 | [Our bank](../sounds.md): own body, and world. The dull copy for vacuum | built, not yet tried in the game |
| With R14 | State at the name, death lines with cause, cries over the radio | R14, R17b |
| With B8 to B11 | Each death's and wound's sound, together with its picture | B6 |
| Last | Everything marked extra | |

R17 is too large for one branch. R17a and R17b bring the most for the least work.

## To try in the game first

1. Does `HUDMarkerEvent.Create` take a marker that we changed, does it survive a restart of the display, and does a name stay visible far away and behind walls?
2. Does a copy of the box "RADIO MALFUNCTION" blink without its controller?
3. Do our sounds on the bus for collisions come back with "Audio Resynth"? That they go silent without air is proved in the game's sound engine alone, and there no setting of the upgrade brought them back.
4. How loud are cries over the radio next to the game's music?
5. Do the option rows work without the screen they were made for?

All five fit into one run of about five minutes.

## Choices for the owner

All answered on 2026-12-23 ([goals](../../../docs/goals.md#decisions-2026-12-23)), and worked in above.

| | Question | Answer |
|---|---|---|
| 1 | Names of team-mates | Always on, as before |
| 2 | How a team-mate is | Shown only when something is wrong |
| 3 | Others' bodies without air | Dull and quiet, up to 15 m |
| 4 | Warning when somebody aims at you | None |
| 5 | Cries of team-mates over the radio | When hurt and when dying |
| 6 | Team-mates' salvage bars | Always shown |
| 7 | Tone of our messages | Dry and official |
