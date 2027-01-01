# Mandatory Team Building 0.56.0

Co-op was called "Comp. HSSB Co-Op" or "ShipCoop" before. The file is still ShipCoop.dll, so settings and installs carry over.

A co-op mod for up to four players of Hardspace: Shipbreaker. This is an early test version.

**It does:** connect up to four players through Steam or a home network, load the host's career or Free Play ship for
everyone, and show the other players in the game's own shipbreaker suits, with the tool they're holding and
gas jets from their thruster packs when they move, brake, roll, look around or level. Cuts, broken joints,
burned and moved parts are shared, also with someone who joins later. You see the other players' cutters as a splitsaw
or a stinger, with their beams, and
parts glow while they melt them. The stickers they have put on their cutter and grapple show too, on the left side of the tool. Their grapple lines and tethers show too. Doors, airlocks, air regulators and
engine switches work for everyone, whoever presses them. Fires, live parts, melting reactors and the air in every room are the same for
everyone too, and fire and electricity hurt whoever gets too close.
Frozen parts, leaks and radiation clouds are the same for everyone as well, and coolant leaks and radiation hurt anyone who is in them.

**How sharing works:** the host's game decides. When another player cuts, burns, pulls loose or carries
something, their game asks the host's, so it happens a moment later. Their own cuts show at once: the pieces you see are only a picture until the host's answer arrives, and if the host doesn't make the cut, the part looks whole again. Melting runs on their own PC at the normal speed, and the host confirms it. Whoever takes hold of something first steers it; a second player can hang on, and gets it once the first lets go. If two players cut the same part at the same moment, both cuts are made. A part on someone's tether can still be grabbed by another player.

**Career together:** everyone plays in their own career, with their own debt, rank, upgrades and story, on the host's ship.

- **Pay:** ships keep their normal value. Whatever is salvaged is split evenly between the players working at that moment, whoever did it. Someone whose connection drops still gets a share for 2 minutes.
- **Costs:** rental and interest are divided by the number of players. Cloning isn't: whoever dies pays for their own clone, unless another player caused the death: with a cutter, a throw or a push, or with a ship part they were moving or had just let go of. Then that player pays, if both are still there when the shift ends.
- **Ranks:** everyone gets the full rank points (MP), LYNX tokens and repair kits for the salvage goals the team reaches, once for each goal of a ship.
- **The team in the shift breakdown:** when the shift ends, the game's own breakdown begins with the players: kills, deaths and pay, and under it what each one salvaged and destroyed, their accidents (deaths no player caused) and what their clones and those of players they killed cost them. Then the same for the team. The most valuable and the least profitable employee follow, by what they salvaged, less what they destroyed and the clones they pay for. Salvage counts for whoever last held, cut, melted or pulled on a part. If nobody did, it says "Unclear who".
- **The shift:** the host chooses the ship and starts and ends the shift, and everyone has the host's clock. The others use their own Hab in between (shop, upgrades, messages); when the host starts the shift, everyone's starts with it, whether or not they pressed Start. The job board in the Hab shows who is ready, each player on a card with a diamond in the colour of their suit. Its big button says READY, and UNREADY to take that back. The shift starts 3 seconds after everyone is ready. The host can hold START SHIFT on the job board before that, and then the others have 10 seconds, or 3 once all are ready; everyone sees and hears the countdown, and the host stops it with the same key. A host who picks another ship is ready with that. If someone is still on the end screen of the last shift, the host is told who and asked whether to start anyway; then they are brought along into the new shift, with their pay. Everyone's job board shows the host's ships. Pick one there to vote for it, and pick it again to take that back; everyone sees each vote as a diamond on the ship. The host decides, so you can't claim a ship yourself while you are connected. Your own ships are back when you leave. Join before the end of the shift to be paid. If you quit, crash or lose the connection before the end, you keep the salvage pay you had earned: it goes toward your debt the next time you open that career in the Hab, and a message says how much. Finish the same shift after all, and you get only the rest. Rank points and goal rewards still need the end of the shift. The host has to finish the shift to be paid.
- **Your own ship:** the host's ship is never saved over the one in your own career. Yours is waiting when you play alone: go to the main menu and continue your career. If you claim another ship instead, that one takes its place, and the mod keeps a copy of yours first.
- A half-finished ship from an earlier shift can be shared too. If the host leaves, you can finish the shift in your own copy and are still paid.

**Alerts and dialog:** station announcements, calls from your crew and audio logs are heard by everyone, whoever sets them off, with the same recording. Your own suit's warnings, the shop and messages about your own career stay private. Music isn't shared: every game plays its own.

**Skipping dialog:** press **N** to stop what is being said, with its subtitle. If two speak at once, it stops both. The comms box shows the key beside the speaker's name while it works, unless you have the game's subtitles off. It stops for you only: the others hear it to the end. Lines still waiting come next, so press again to skip those. In a story scene in the evening, one press ends the whole scene and you go to bed. If the scene is only announced, the press starts it. Your suit's own warnings can't be skipped. To use another key, change `SkipDialogKey` in `BepInEx\config\local.shipcoop.cfg` (`None` turns it off).

**Pings:** aim at a part or a place and press **B**. Everyone sees it in your suit color, with your name and the distance, and corners around the part. An arrow at the edge of the screen shows the way when it is out of view. A ping moves with its part, fades after 10 seconds, and goes when the part is cut up, melted or salvaged. Press again on your own ping to take it back. It also works when nobody is connected, to mark something for yourself. To use another key, change `PingKey` in `BepInEx\config\local.shipcoop.cfg`. The game uses the middle mouse button itself.

**Your reticle turns red on another player,** and four wedges close in around it: a living player is there, within reach of the tool in your hand. With the grapple and with tethers it moves to the spot on them that would be caught, and follows them. It says so with friendly fire off too, and the other player isn't told.

**Grappling each other:** fire the grapple at another player and hold the button to keep them on the line. It works as with a part: the button that reels in (the right mouse button) pulls them to you, and without it the line keeps its length. They tap their own **thrust up** (the space bar, unless they changed it or play with a gamepad; the warning names it) to break free, which takes 2 to 6 seconds: the faster, the sooner. While you hold someone, the grapple's **push** (**F**) throws them where you look. The push with nothing held also shoves players in front of you, as it does parts. A fully charged push sends them at the speed the host has set (10 m/s to begin with), and one that isn't charged at half of it; charging a push takes the game's own upgrade. If someone dies within 10 seconds of being thrown or pushed (into the ship, say), whoever did it pays for their clone. Both of you see how far along they are, and the beam shakes and turns red before it snaps. If they do, you get a shock and can't use tools or thrusters for 3 seconds, and nobody can grapple them for 3 seconds. Letting go yourself shocks nobody, and nothing here does damage. The host can change the times or turn it off under `[Grappling players]` in the same file.

**Holding on to each other by hand:** your hands (**Z** and **X** to begin with) take hold of other players as they do of the ship, within the same reach. The spot you grabbed stays in your hand, and the two of you drift as one: pull each other along, push off, or throw them with the game's own throw. Nobody's view is turned. Whoever is held keeps their tools and their thrusters, except for **thrust up**, which they tap to break free, as from a grapple. You get the same shock as with a grapple if they do, and nobody can take hold of them for 3 seconds. Letting go yourself shocks nobody. The rule **Grapple players** counts for hands too, and so does the one for throwing. The bodies of the dead can be held as well.

**Test list:** press **F7** for the list of things to try in Free Play. Boxes tick themselves when this PC sees something done with someone else in the ship. The colored boxes beside yours show how far the others are. Press **Esc** for the pause menu and the mouse: the list stays open, and you can tick boxes by hand or mark a problem, which also sends a report. **F7** closes the list. Every report says what is done, what isn't, and what was marked.

**Freeze at the first cut:** the mod shows the cutter's effects as tiny specks a few seconds after the first ship has loaded. If the game goes down twice in a row meanwhile, this turns itself off. `PrepareCutterEffects` under `[Game]` in the config file turns it off or on.

**Pushing parts with your body:** floating into a loose part or leaning on it moves it for everyone, whoever does it. On a joining PC this leaves out anything over 10 tonnes, such as the hull, which only the host can shift that way.

**Bumping into each other:** players bounce off each other softly instead of passing through. It is off when a ship loads, as everyone may start in the same spot, and turns on between two players once they are clear of each other. If there is no room, they pass through each other after 1.5 seconds. It does no damage and doesn't push ship parts. The host can turn it off under `[Bumping into players]` in the same file.

**Cutters hurt other players:** a splitsaw takes off a hand, arm, foot or leg, or cuts a player in two: through the trunk, the head, a shoulder or a hip that kills. A stinger heats the spot it is on for a second, which glows and warns whoever wears that suit, and then burns a hole there; one in the head kills. A hole or a lost limb lets the air out of the suit: for 15 seconds it shoots out, pushes and can still be breathed, and **a patch kit in that time keeps the rest.** After that it takes **first a patch kit, then air.** Without them a hole kills in about 45 seconds, a lost limb in about 20 and two in 12. Whoever has lost their right arm has no tools until their next life. Whoever kills another player pays for that player's clone at the end of the shift. In Free Play only the splitsaw, the stinger in the head and a lost limb kill, for a few seconds and for free. The host can turn both off in the F8 menu ("Friendly fire", "Cutters kill in Free Play").

**The dead stay in the ship,** limp and in the same place for everyone, in the same pieces. They bleed, and anybody can carry, grapple, push and cut them. Eight stay, then the oldest goes. They are still there in the next shift on the same ship, for whoever joins later, and when the host goes on with that ship another day.

**Pausing:** while others are in the ship with you, the game keeps running when you open the menu. On your own it pauses as usual.

**It doesn't yet:**

- share the training at the start of a career (you can't host in it, and hosting ends when you load it; your friends are told why), or the weekly ship, which counts for the online leaderboards.
- show what others move at that very moment: you see it about a tenth of a second late. So a part that flies at 10 m/s is a metre further along for whoever threw it. If something is in its way on your PC only, it hangs there for about half a second and then goes through.
- play the sounds of other players' tethers, scanners and jets, or of a grapple pulling and pushing. You hear their stinger, their splitsaw, and their grapple from its launch until they let go.

## Install (every PC)

1. Every PC needs the same version of the game, and BepInEx 5.4.23.6 (Windows x64).
2. Copy the same `ShipCoop.dll` into `BepInEx\plugins` in the game folder.

## Play with a Steam friend

Everyone needs their own Steam account with the game, and must be a Steam friend of the host. The guests
don't need to be friends with each other.

1. **Host:** start the game from Steam. In the main menu, after choosing your career, open **CO-OP** and press **Host**.
2. **Host:** on the same page press **Invite** next to a friend who is already in the game, or **Open Steam** for all the others.
3. **Friend:** start the game, go to the main menu and accept the invite. You can also open
   **CO-OP** and press **Join** next to the host's name.
4. **Host:** continue your career, or start any Free Play ship. The friend's game loads the same ship by itself. If you were already
   in one when you pressed Host, they load that one, with everything you've already cut and moved.

For a career ship the friend needs a career of their own, past the training. If they have several, the one chosen on
the main menu is used. Other ships aren't shared, and a message says so.
A friend who joins from the Hab of their own career presses **READY** on the job board there to come along.

Messages at the left of the screen tell you when someone joins, leaves or has loaded the ship. Each player has
a name, a distance and their own suit color: the host is yellow, the others blue, green and pink. When two
have the same name, the second one gets a number, such as Cutter 2. A red sign at the name says
when their connection is bad or their suit leaks. **CO-OP** in the pause menu shows how the connection is, who is connected and who is in the ship. If the suits can't be loaded, plain colored figures appear instead.

If the host leaves, the session ends for everyone, but you can carry on in your own copy of the ship. If you
change it and then join the same host again, the host's ship is loaded again. Nobody
can join you until you open **CO-OP** and host yourself; a message reminds you, also when a friend tries. If
someone else leaves, the rest carry on.

The mod's version and build are at the bottom right of the main menu. They must be the same on every PC.

To skip the game's intro videos, set `SkipIntro` to `true` in `BepInEx\config\local.shipcoop.cfg`. If you had an
earlier version of the mod, your file may already say `true`; set it to `false` to see them again.

**Looking around** makes a quiet jet sound, at half the volume of your thrusters. Change `LookJetVolume` in the same file; 0 turns it off.

**Your own body:** look down and you see your suit in your colours, also when you play alone. The game itself has only hands. If you don't want it, set `OwnBody` to `false` in the same file.

**Gore:** what you see of wounds, on your PC only. Full shows flesh, Reduced dark, burnt ends, and Off closes them with cloth. The pieces themselves are there for everyone. It is under **CO-OP**, on the tab **Your game**.

**Other players' stinger, splitsaw and grapple** can be heard, quieter than your own and fading with distance. You can't hear which side they come from: the game's sounds have no direction. **CO-OP**, tab **Your game**, turns them down or off for you only.

## The CO-OP page

**CO-OP** is a button in the main menu and in the pause menu. Its page works like the game's options, with the mouse, the keyboard or a gamepad. What the chosen row does stands at the bottom. It has three tabs:

- **Crew:** hosting, joining and inviting, who is there, reporting a problem, and leaving. If you left the host's ship, **Go there** takes you back.
- **Crew rules:** what players can do to each other. The host sets them, and changes reach the others at once. A guest sees the host's, in grey.
- **Your game:** Level me, text chat, gore, and how loud the others' tools are. Nobody else's game changes.

## The F8 menu and settings

**F8** has the same things and more for testing, drawn in the game's own font and colours. The mouse is free and the game ignores your
controls while it is open. **F8** or **Esc** closes it (during a shift the F7 list stays open on Esc, and **F7** closes it). It has four tabs:

- **Session:** who is in the crew, inviting, hosting and joining, reports and the test list.
- **Settings:** the **crew rules** — grapple players, throw and push players, tether players, friendly fire (cutters), bump into
  players — with four sliders: how fast a push or throw sends a player (0 to 30 m/s), how hard a tether pulls one
  (0 to 200%), and after breaking free how long the shock lasts for whoever held them, and how long nobody can
  grapple them again (0 to 10 seconds each). The host sets them, and changes reach the others at once; a guest sees the host's choices. Under
  **your game**: Level me and text chat, for you only.
- **Chat:** the latest lines said.
- **Values:** every number of the mod that can be tuned, in groups and with a search. Drag, turn the wheel or use the arrow keys on
  the chosen row, or click the number, type and press Enter. Only the host changes them, or somebody who plays alone; guests see the host's.

**Changed values stay, also after the game was closed,** until you reset them. The main menu then says so at the start, and every tab of
F8 has a line at its top with **Reset all**. That leaves the crew rules as they are, and keeps what you had as the set `before the reset`.
**Sets** saves your changes under a name and loads them again; **Copy** and **Paste** exchange them with a friend as text. They lie in the
game's folder, in `BepInEx\ShipCoop\values.txt` and `BepInEx\ShipCoop\values\`: deleting `values.txt` while the game is closed resets
everything too. In a career with limited lives a changed value can cost you the career, so the mod warns you there.

## Tethering players

With the grapple in hand, place a tether as usual but start or end it on another player: press on them and let go
over a part, press on a part and let go over them, or go from one player to another. It uses up one of your tethers.
The player tethered is pulled toward the other end and sees **WARNING: TETHERED**; they break free by tapping
their own **thrust up** quickly (2 to 6 seconds), and nobody is shocked or stunned. Recall your tethers, or tether the same player
again, to let them go. While your grapple holds a player, the button places none. The host can turn it off under **Settings → Tether players**, and set how hard it pulls with
**Tether strength** below that.

## Text chat

Press **Enter**, type, then **Enter** to send; **Esc** closes it without sending. The field stands
above the crew's lines, and your controls are off meanwhile. Lines from everyone show in the comms box with the player's
name in their suit colour, and wait their turn behind the crew's lines. If subtitles are off in the game's settings,
lines show as a message at the top instead. Up to 200 letters. When you play through Steam, each line shows the
speaker's Steam picture where the crew's portraits go.

## Level me

While **standing still**, hold **Q and E** together for 2 seconds to turn level with the spawn platform. A bar shows the countdown.
Keep holding until it says **Level**, which takes up to 3 seconds more. You keep facing the same way. Let go
or look around to stop. It works in every ship, also without co-op, and uses your own roll buttons if you
changed them. It does nothing while you hold something.

The same buttons are the brake, so a press that starts while you're moving only brakes, however long you hold
it. Once you've stopped, let go and hold again to level. To change the time, or turn it off with 0, edit
`Seconds` under `[Level me]` in `BepInEx\config\local.shipcoop.cfg` and restart the game.

Only Steam friends who are in the host's session can connect. There is no public list.

## Play on a home network instead

1. **Host:** press **F8**, tick **Home network instead of Steam**, then **Host**. If Windows Firewall asks,
   allow the game on **private** networks only.
2. **Other PC:** tick the same box, enter the host's address and session code, then **Join**.

This accepts only home networks and private VPNs. The session code is never sent, but the rest of the
traffic isn't encrypted, so use it on a network you trust. Settings are in
`BepInEx\config\local.shipcoop.cfg`; `AutoConnect` there applies to the home network only.

## If it doesn't connect

- **Steam isn't ready yet:** go to the main menu, and check that Steam is online.
- **The invite window doesn't open:** turn on the Steam overlay, or use the **Invite** and **Join** buttons
  next to a friend's name under **CO-OP**.
- **Different versions** or **different builds:** copy the same `ShipCoop.dll` to every PC.
- **That session has ended because its host left:** to swap hosts, the new host presses **Host**
  first, then the others join.
- **The session is full:** four players is the limit, including the host.
- **Connection lost, retrying:** it keeps trying by itself. Press Disconnect to stop.
- **You left the host's ship:** in the Hab of your career, press **READY** on the job board. From the main menu or Free Play, open **CO-OP**
  and press **Go there**.

## If something goes wrong: press F9

**Friend:** press **F9** as soon as you see the problem. Nothing to look up or attach. A box opens to say in a few words what went wrong: type at once,
then **Enter**. **Esc** leaves it out. Your log goes straight to the host, with what you typed at the top.
The report is about the moment you pressed F9, however long you type. The game's controls are off meanwhile.

**Host:** the log is saved in `BepInEx\ShipCoop\reports` in the game folder, next to your own from the same moment. Press **F8**,
then **Open the reports folder**. What your friend typed also shows on your screen. If you press F9 yourself, the others see what you typed and are asked to press it too.

- **If your view jumps or you get shoved for no reason:** press F9 within ten seconds. The report starts with what moved you in that time.
- **After a crash, or if you couldn't connect:** start the game again, join the host and press F9. The report also covers the time
  you played before that. If you still can't connect, press F9 anyway: the report is saved in the same folder on your own PC, and you can send that file yourself.
- **What is in it:** what you typed, this mod's own log lines, including the players' names, and the game's error messages. Windows user names, network
  addresses, Steam numbers and mail addresses are taken out.
- **Who gets it:** only the host you're connected to, and only when you press F9 or **Report a problem** under **CO-OP**.

The newest 60 reports are kept.

- **If the game freezes for a moment:** press F9 once it runs again. The log then says which part of the game or graphics driver was busy.

## The dead of your ship

Who lies in your half-finished ship is kept in `Ship Co-op bodies.dat`, next to the game's own `Saves` folder (see below for where that is). Your save itself stays exactly as the game writes it, so it can be played without the mod.
The file only counts for the ship as it was saved with it: after you put back an older copy of your saves, nobody lies there. The same goes once after the update to 0.55.0, which also keeps who is charred or frozen: the bodies from before it are gone then. You can delete the file while the game is closed.

## Copies of your saves

When the game starts, the mod copies your saves if they changed since the last copy. The newest 15 copies are in `Ship Co-op save copies`,
next to the game's own `Saves` folder in `%USERPROFILE%\AppData\LocalLow\Blackbird Interactive\Hardspace_ Shipbreaker`.
To go back to one, close the game and copy its files into `Saves`.

A folder there called `Own ship`, with a date, holds a half-finished ship of yours that another one replaced after you had played on
a host's. These are never cleaned up. To get it back, close the game and copy the `.ship` file into `Saves\Profiles`. The ship that
is there now is lost then, so copy that one somewhere first. If the mod couldn't make a copy, it moved
the ship itself to beside that folder instead: `Own ship`, the date, and then the name the file has to have again in `Profiles`.

If the game couldn't save the new ship, for example because the disk was full, the mod puts your old one back, or says where it is kept.
Only the new ship isn't saved then. If you are back in the Hab, it is still in the bay: mend the cause, and go to the main menu, which
tries it again. Closing the game before that loses it. If it was on the way to the main menu that it couldn't be saved, it is gone.

## Planned

1. The sounds of other players' tethers, scanners and jets.

Online play is friends only, and that stays the default. A list of open crews may come later, once the mod is ready for playing with people you don't know ([issue 65](https://github.com/acemagex/MandatoryTeamBuilding/issues/65)).

## Remove

Delete `BepInEx\plugins\ShipCoop.dll`.

## For testing

`build.ps1` runs the offline tests and builds the mod. `test\run-local.ps1` starts the game on one PC
against up to three small stand-in players (`-Players 3`). It takes over the game until it closes itself.
`-Career` plays a career shift in a test career with a save folder of its own; nothing is sent to the game's servers.
`-Role steam` tests only the Steam connection code, without a lobby.

## Imitating a bad connection (for testing)

Set `BadConnection` under `[Experiments]` on one of the PCs, then connect again. It can be `Off`, `Far`, `Wifi`, `Terrible`, `Drops`, `Stutter`, or your own,
such as `ping=150 wobble=40 loss=3 speed=64 gap=2/30`: extra milliseconds there and back, up to this many more at random, percent lost,
KB per second, and nothing at all for 2 seconds every 30. The line about the connection in F8 starts with TEST while it is on.

Four more, mostly for tests: `burst=3` loses packets three at a time, `uneven=40` makes the way out 40 ms longer than the way back,
`hitch=0.5/10` makes this PC's game stand still for half a second every 10, and `drift=100` makes its clock run fast by 100 millionths.

## Measuring movement (for testing)

`RecordMovement` under `[Experiments]` writes down where players and moving parts are while you play together, to `BepInEx\ShipCoop\recordings`.
With the recordings of both PCs, `tools\compare-recordings.ps1` says how smoothly each showed what the other moved. It makes up to 100 MB per ship,
so turn it off again.
