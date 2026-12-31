# What the PCs tell each other (0.56.0, protocol 119)

## Who decides

The host's game is the authority: guests ask, the host decides and tells everyone. Up to four players, the host being number 0. A message a sender isn't allowed to send is refused: `src/Core/Messages.cs` has a line for each, with who may send it, what it is about, how it may travel and how it is read.

**Whoever gets the list of parts (`ShipParts`) follows the host:** their cuts only ask, and their shift is the host's. So the host sends it only while it shares the ship.

## Frames

- 4 bytes of length, 1 byte of type, then the body; at most 8 MB, or 1024 bytes before login.
- `Msg` 1-10 are the session's own, from 20 up the game's, and from 100 up what this version of the mod added; 200 and above are local and never sent.

## Reliable and loose

- Everything is reliable and in order, except `Msg.Loose`. That wraps positions (`Pose`) and what moves (`Moves`), from the host and from guests, each numbered so losses can be counted, and what a guest pulls (`Pulled`).
- Loose messages go unreliably over Steam, and inside the stream over TCP.
- **A long message goes out in pieces** of 16 KB over Steam, with loose ones in between, and never more than 64 KB ahead of what has arrived (`Pieces.cs`). Over TCP it goes whole, as nothing may get into the middle of it. A line is dead when nothing at all gets out for 10 s, not when one message takes longer.
- Anything that must arrive stays reliable: how somebody grips a part (`Gripped`) and who moves it (`Owners`), coming to rest, a group that is no longer one, joins and splits.
- Pings go loosely too, five times a second each way. One a second is reliable: a connection on which nothing reliable arrives for 10 s counts as lost.

## What a bad or flooding sender can do

- **A text longer than what is left of its message** is refused before any room is made for it (`Wire.Parse`). The game's own reader would reserve the claimed length first, up to gigabytes, even for a hello before the code is checked. Windows' .NET no longer does, so the offline tests show only that it is refused.
- **A message that is cut short** counts as a bad one, so the host drops its sender.
- **What a guest sends that others hear of too,** passed on or answered by the host's game (`Peer.CountPassed`: `Cut`, `Joints`, `Burn`, `Together`, `Use`, `Moves`, `Gripped`, `Shove`, `Knock` and what is `Relayed`), is limited to 200 messages a second and 3000 at once, large ones counting for more. Over that the host drops the sender. Without a limit, a flood filled the queues to the others, and a slow guest was dropped instead. Read from the code, a real game stays under about 125 a second, and one who throws 40 groups about at once comes to 175. "busiest" in the host's status line shows how near each guest came.
- **The host answers `Together`** only to the one who asked (`Sharing.Answer`).
- **A message from a guest** is at most 64 KB, except a report.
- **Dropping goes by the connection** a message came over (`Session.Kick` takes the message), not by player number, which someone else may have by then.
- **What the host's game hasn't taken in yet,** as while it loads, is counted for each player: over 5000 drops that player only.
- **Not limited:** positions (over 500 waiting, new ones are left out, also of what moves), and how many reports of up to 8 MB wait. The counts start again when a dropped player comes back. A normal game waits 2 s before that, but the host doesn't enforce it.

## The host's values

Everything that can be tuned while playing is a dial (`src/Core/Dials*.cs`), and the crew's rules are the first nine. The host's count for everyone. `Rules` carries them:

- **Always the whole set:** all that isn't as usual, each with its place in the list and its value. The guest sets everything to usual and then takes the set. So nobody can miss a step.
- **It begins with a number made from all keys, limits and usual values.** With another number the set is refused: the values would land on the wrong dials. Two players always have the same list, as the login compares the builds.
- **Refused as a whole,** before anything has changed: a place that isn't there, one twice, a value outside its limits, values that don't go together.
- **When:** to each player as they come in, before the ship and also without one, and to everyone after a change, at most ten times a second. The last change always goes out.
- **A guest's own values stay** beside the host's, and count again in a ship of their own or when they host. In the host's ship the host's go on counting, also after the host has gone.
- **Checks of other messages use a dial's limits, never its value.** A throw that was on its way while the host turned the speed down is late, not broken.

## Ending a session with a reason

`Session.End` sends `Reject` during the session, with the reason. The guests show it and don't try again (`Session.Ended`). The host waits up to 1.5 s for them to have read it, and gives the same reason to anyone still logging in. Only a host may do this. The mod uses it when the host loads a career that is still in its training.

## Session time

Session time is the host's stopwatch, and every message that says when something was so says it in session time. The game's own time can't be used: it stands still for whatever a frame takes beyond 0.1 s, and never catches up.

- `Welcome` carries the host's time, so a guest has a first idea of it before anything moves.
- `Ping` carries when it left. `Pong` repeats that, and adds when the ping came in and when the answer left. The clock goes by the mean of the 8 that were quickest there and back, of the last 64, and the ping in the menu by the quickest of the last 16 (`SessionClock` in `src/Core/Timeline.cs`). The clock goes up to 1% faster or slower to follow, and jumps only beyond 0.25 s.
- What moves is stamped with the time of the physics step it comes from (`FrameClock`), players too.
- Steam says when a message came in, so the time it waited for us isn't taken for time on the way.
- If the way there takes longer than the way back, the clock is off by half of the difference. No ping can show that.

## What moves

Everyone tells the others what their PC moves: the host what floats about and what several pull at, a guest what only they have in their hands, on their ropes, or have thrown. The others show all of it at one earlier moment, about 0.1 s ago (`src/Core/Timeline.cs`). How and why: [the shared timeline](design/netcode/n2-timeline.md).

- **`Moves` goes out every second physics step,** 25 times a second, also when empty: at most two packets of 21 groups, 59 KB/s. Where a group is and how it moves is rounded to 24 bytes (`Brief.cs`: 2 mm, 0.012°, 4 mm/s, and coarser the further and faster), and the sender goes on from the rounded numbers, so that it can't add up. Only what the others wouldn't guess is in it. So silence says "it goes on like that", and an empty one says that for everything.
- **Loose ones have a `Number`** that counts up for each PC. What has to arrive has number 0: the first and the last word of whoever moves it, coming to rest.
- **`By` is the player whose PC moves it.** The host passes a guest's on to the others as it came, with the same time and number.
- **`Turn` says since which change of hands** this is told, for each group (below). News with an older one is dropped, a newer one is believed.
- **`Flags`:** 0x40 nothing pushes it, 0x10 from the host "only an answer to where this part is".
- **No parts (`Parts` 0)** says that no group has this name any more.

## Who moves what

Every PC only says how its player grips which part. The host works out who moves the group, and tells everyone. The rule is in `src/Core/Owners.cs`, so a guest knows what the host will say and begins at once ([why, and all the numbers](design/netcode/n4-owners.md)).

- **`Gripped`**, from a guest when something changes: parts by name, each with hands, grapple, tether, thrown, bumped or none. It names a part and not a group, so a cut needs no message: what is still joined to the part in someone's hand stays theirs.
- **`Owners`**, from the host when something changes: for each group whose PC moves it, everybody's grips, and the *turn*, which counts up each time that a group goes to somebody else.
- **Two or more who pull equally hard:** the host moves it. A guest then sends **`Pulled`** 25 times a second: where they want the part and how hard they pull. The host adds that up against where the part is by then. Nobody sends a force.
- **`Shove`**: one throw or blast against a group that another PC moves, with the numbers of the game's own call. That PC makes the call. The host gives each a number for the player it goes to. `Took`, in `Moves` and `Gripped`, says which one that player made last, so that none is lost when the group goes to somebody else meanwhile.
- **`Knock`**, from a guest: two groups hit each other, and one of them is theirs. The host's game works out what breaks.
- `Gripped` and `Owners` count as soon as they come in: nothing of them is seen.

## Players who are thrown or tied

- **`Launch` names the throw** (`Name`: two bits for who, six that count up), and the thrown player's next `Pose` says the last one that is in it (`Took`). So the thrower draws them flying off at once, and knows when their own flight has taken over.
- **`Reels` in `Pose`: whether a grapple pulls in the player it holds** (`Victim`), or only keeps its length. One byte, and only while it holds somebody. It is the state of the holder's key, as the game goes by it: the key reels in, or it stops a line that reels by itself. The held player's PC does the rest and remembers how long the line is (`HeldLine.cs`). It goes by the position that is shown, as for `Victim`, and after 1.5 s without news of the holder it reels no more (`Shown.cs`).
- **`Leash` has a `Number`:** its owner counts their tethers up. Once one is over, an "it is still on" about it or an older one ties nobody up again.
- **`HandHold`: who holds on to whom with their hands** (`Grasping.cs`). The holder says it at the start, when a hand joins in or lets go, and every 2 seconds; without it for 7 seconds the hold is over. `Spot` is the place on the suit as the eyes of the one held see it, and `Wanted` is where the hand wants it, as the holder's eyes see that. Each PC pulls its own player by half, and both reckon with these two points and with the eyes from `Pose`, never with how a body is drawn: that differs between PCs, and a difference that stays would push the pair along for ever. `Bone` and `At` are only for showing the hand. A hold can begin without a bone, when no line from the holder's eyes meets the suit within reach: at a knee or a foot that is a little over 1 m to 1.25 m away, or while the suit isn't ready to be looked at. The holder then looks for the suit before the joint that the hand went for, however far it is, and says the bone and the new `Spot` there. Breaking free is `Freed`, as from a grapple, and a push or throw by hand is a `Launch`.

## When a change is missing

The changes to the ship (`Cuts`, `Joints`, `Gone`) have numbers, and a guest makes them in that order. If one is missing (`Row.cs`):

1. The guest asks once with `Again` for all from that number on, and once more after 5 s in which nothing came. The host sends them as history, without a moment.
2. If that doesn't help, the guest loads the ship again: `Again` with -1, and the host tells it everything, as to somebody who joins. A guest who left the host's ship asks in the same way when they press READY to go back ([when](design/native-crew.md#a-guest-in-the-hab-wherever-the-host-is)).
3. After two of those in an hour, sharing ends on that PC: then something is wrong that loading doesn't mend.

## What happens at one moment

A beam, a cut, a blast or a sound has the moment at which it happened. The others see it when they get to that moment, so a third player sees the part come apart under the beam ([why and how](design/netcode/n3-events.md)).

- **Which messages:** those with `Shown.InTime` in `src/Core/Messages.cs`. All of them have to arrive.
- **On its way** each has 5 bytes in front: when, in steps of 0.1 ms of session time, and by whom. `Session` puts them there and takes them off (`Frame.When`), so the bodies described on this page are without them.
- **By** is the player whose moment it is. For a guest's message the host writes that guest's number into it. What the host's game makes of a guest's cut, pull, press or burn keeps that guest's moment. 255 means long ago: everything that somebody who joins hears about the time before.
- **Changes to the ship stay in the host's order** (`Agenda`): each is made at its own moment, or at that of a later one if that comes first. Everything else waits by itself (`Moments`). Nothing waits longer than 0.6 s.
- **A beam names the part that it is on,** and where that part was for whoever fired: `Flash` with `Part`, `PartAt` and `PartTurn`, the stinger with `On` and `OnAt` in `Pose`. Whoever shows it moves it along with the part.
- **A stinger that is on a player says so** (`Beam.Body`, living or dead): then `On` packs whose body it is, the bone and how hot the spot is there (`BodySpot`), and `OnAt` is the place as that bone sees it. So its beam ends on the same spot on every screen, and the spot glows as much. Between two poses the heat is mixed like the place, and what the beam has left cools on each PC by itself.

## The dead

They lie in the same place on every PC, in the same pieces (`src/Core/Body/DeadNews.cs`, `src/Ship/SharedBodies.cs`). A body is the dead player and a number that their PC gave it.

- **`Fallen`**, from whoever dies: what killed them and where it hit, what that has made of the body (`Fate`: charred, frosted, frozen stiff, which joints are broken, or that a reactor left nothing of it; 1 byte for nearly everybody, and with broken joints 3 and then 3 for each: where to the blow bends it, in steps of 1.5° about the joint's three lines; for one who was crushed two more, and 10 for each place, at most `Crush.Most`: where each of the two faces has stopped, as each bone that it met sees it, and which way it pressed. The last byte says how hard, from 0 for the least that kills to 255, [by weights and speeds](design/damage-and-death.md#d14-crushed)), their pose, place and speed, and whose PC moves the body, which is their own. Only their own PC knows what they hit, so no other one works that out. Every PC makes the body from that and does the killing cut itself. Without a pose, as their own PC can't make a body, the others take their figure as they see it. `Back` says that they live again, so that they are shown. If nothing comes within a second of the news that they died, every PC makes a body of its own. It takes that one back after 3 s without a word, and uses it when the word comes before that. Whoever is hit in the menu says it at once, and the game's own death (`Killed`) comes when they are back.
- **`BodyMoves`**, from whoever moves a piece, 12 times a second and at most 5 pieces at a time: the place, turn and speed of each of its limbs, 24 bytes a limb. The others steer their limbs there. It may get lost, but the one that says it has come to rest arrives, and then nothing more is sent.
- **A piece is named by its lowest bone and where along that one it begins.** Every PC works that out from the cuts alone, so no cut has to say what came of it.
- **Whoever takes hold of a piece moves it** from then on, and also whoever bumps into one at rest. They count its `Turn` up. The highest turn counts, and of two the lower player.
- **`BodyCut`** is a hole, a limb, a cut in two, limbs torn off, or that the furnace or the processor has taken the whole piece. A guest asks, and the host tells everyone, itself too, in one order for all. Nobody cuts a body before that. A machine's turn comes after the cuts before it are made, so it has the same piece on every PC.
- **The PC that moves a piece says when a machine has it** (`src/Damage/Machines.cs`). Every PC works out by itself how much of whom is gone, and shows it. Only the host books the money.
- **A limb that somebody lost and lives on** has no message of its own: `Wound` makes it on every PC. Its number is made from that of the wound.
- **`Bodies`**, from the host, is all the dead that lie in this ship, the oldest first (`src/Core/Body/KeptBody.cs`): for each how it stood when it went limp, everything that was done to it in order, and for each piece whose turn it is to move it, where it lies and what has become of it (`Fate`, as in `Fallen`: 1 byte, and more with broken joints). A guest asks for it with an empty one when they come into the ship, every 2 s until it is there. The host also sends it to everybody when it begins to share the bodies, as in each new shift. Every PC makes them again out of sight, with the same cuts as before, and so gets the same pieces.
- **The list is right for one moment:** the host waits until no cut is under way. So a guest drops the cuts that came before the list, as they are in it, and makes those that come after it once the body is there. What a guest remembers and the list doesn't have goes.
- **All bodies from before get a new number from the host** at the start of a shift, limbs too.
- **In the Hab nothing is sent.** The host keeps the bodies in a file when the game saves the ship (`src/Ship/KeepBodies.cs`), with a checksum of the ship's file, and reads them from there when the ship is loaded, also in the Hab after each shift. Nothing of the host's ship is in a guest's file. Who lay in a guest's own ship stays with it, also when they play or save it while they are connected.

## Movement and cuts

`Moves` doesn't wait in the queue of numbered changes to the ship, so it can be ahead of a cut. Each group in it has:

- **`Middle`**: its center of mass, seen from the named part. `Speed` is that of the middle, which goes on straight while the rest turns around it.
- **`Shape`**: from the host, the last numbered change since which the group has these parts. From a guest, the last change it has finished.

What to do with those:

- **A guest** follows news at once if it has finished the change in `Shape`. If not, it keeps the news about each part until then (`Course`), as a piece keeps the name of its first part: followed too early, the news would move the whole thing. A change is finished three frames after its pieces are out. Until there is news of a piece, it goes on as the whole did.
- **The host** says nothing about a group for three frames after announcing a change to it, while the game takes it apart. Another change meanwhile starts those frames again. A group that keeps changing could be left out every time: once it was left out and twelve frames have passed, it is in the next message, however often it still changes. The host doesn't take a guest's word about a group with an older `Shape` than it has, but only within a second of the change.
- **Never require the numbers to be equal.** Groups can differ between PCs for other reasons, and such a rule would freeze a part for good.

## Login

The protocol number, mod version, build id and game must all match. The build id is the first 8 hex digits of the DLL's MVID. The compiler makes that from what is in the DLL, so [the same source gives the same one](compiler.md#the-same-source-the-same-build-number).

## Joining late

The host sends the ship's history, then the switches (their doors), the air in every room (`Rooms`), what burns or is live (`Hazards`), and what is frozen, giving off cold, leaking or radioactive (`Cold`). A guest acts on those three only once caught up. `Msg.Safe` comes last: reactors not melting down, and parts on the barge. Guests stay quiet (no alarms or notices) until 3 s after catching up. A fuel line's valve and an engine's handle have no state that a message tells, so their presses (`Use`) are sent again, each between the changes to the ship where it belongs (`src/Core/EarlierPresses.cs`).

## The Hab and the end of a shift

- **`Ready`**, from a guest: ready or not, a vote for a ship, whether they are still on the end screen of the last shift (`Away`), and whether a scene of the story holds them in the Hab (`Call`). **`Crew`**, from the host: who is ready, who is away, who is in a call (`Calls`, also the host), the votes, the names of the ships on the host's job board, and the seconds until the shift starts. Both carry the number of the host's stay in the Hab (`Round`), so what was said about an earlier one doesn't count. The rules are in `src/Core/ReadyUp.cs`, the Hab's side in `src/HabCrew.cs`.
- **`Board`**, from the host when it changes and to whoever joins: the ships on the host's job board, each as the game keeps one that isn't built yet (about 7 kB, then zipped), the host's rank, and whether the host is in a career. The guests' games put the ships on their own cards ([how](design/host-board.md)). While the host is in a career, no guest can claim a ship, also before the ships are there. `src/Core/HostBoard.cs` and `src/ShipBoard.cs`.
- **`Step`**, from the host: a step of the story is over on their PC, by its place in the table in `src/Core/StoryBook.cs`, and for Industrial Action how many goals failed. Every guest who is in the host's ship or its Hab notes it for their own career, and can skip that step there later ([how](design/crew-story.md#steps-that-were-played-with-a-friend)). It says nothing about a ship, as an evening is played before there is one. Refused are a place outside the table, a step that nobody can skip, and failed goals of anything else. `src/Core/StepOver.cs` and `src/Story.cs`.
- **`Story`**, from the host when it changes and to whoever joins: what their career has counted of the story, by its place in `StoryBook.Told`, whether their shift is on, at which rank their story stands when missed steps come back, and which steps they are being asked about. Every guest's game answers its lists of scenes from it, and so starts the host's scene by itself ([how](design/crew-story.md#the-hosts-scenes-for-everybody)). It also carries the goals of [Industrial Action](design/crew-story.md#industrial-action), each of which starts a talk everywhere. Nothing of it gets into a guest's career. Refused are a place outside the list or the table, a counter that comes twice, and a count below 0. `src/Core/HostStory.cs`, `src/Core/SharedStory.cs`, `src/Core/Strike.cs` and `src/Story.cs`.
- **`HabAgain`**, from the host: a part of the story was skipped or plays now, so their Hab loads once more. Every guest in it reads why. With an empty bay their PC then loads its own Hab again, as no ship comes that would bring one along ([how](design/crew-story.md#the-hab-over-an-empty-bay)). It says only which of the two it was. `src/Core/HabAgain.cs`, `src/HabReload.cs` and `src/Story.cs`.
- **`Died`**, from a guest every 5 s at work: which shift, how many deaths, how many of those others caused, how many players this one killed, clones of an earlier shift that go on this bill, and the price of a clone. Odd numbers are made to fit instead of refused, as they aren't worth losing a player over. `Run` is a new number each time that game starts counting from nothing. The host only adds up; each player's own PC charges them.
- **`Killed`**, from everyone to everyone, for each death of their own: the shift, the number of that life, whose doing it was (or nobody's), the cause and what took the health in the end, the ship part and whether it came at them, the part of the body, place and direction as seen from their eyes, how hard, and when. Whoever is named pays for the clone.
  - **It may be said again:** when somebody comes into the ship, and when it turns out otherwise. The number of the life says that it is the same death, so it counts once and the last word holds.
  - **Both have to be there when the shift ends.** Whoever has left pays for nothing in this shift, so the one who died pays after all. Who was there is what the host's end says (`Left` in `Shift`), so that every PC has the same answer.
  - **More than 5 at once and one every 15 s from one player aren't counted,** as nobody can die that often. Nobody pays for those. The rules are in `src/Core/Clones.cs`.
- **`State` in `Pose`**, two bytes with every position: whether the sender's player burns, is live or frozen, is irradiated, leaks, chokes, is pulled by rushing air or is dead, and what is left of the helmet. While air pulls them, the direction follows, in 12 more. It says what is true now and not what changed, so a lost packet costs nothing. Looks and sounds follow from it, and that fire and current pass on by touch: whoever comes near decides that on their own PC.
- **`HitClaim`**, from a guest to the host: this player's cutter went through that player, as they stood on the sender's screen. It has a number of the sender's own, the tool, what it does (deadly, a hole, or a limb off), the bone, a line or a plane in that bone's space, and when. The host refuses only what can't be: the rule is off, somebody who is dead, away or back for less than 5 s, a shot after the shooter's own death, no cutter in the last 2 s, the same number twice, more than 8 in a second on one player. The host's own hits go through the same judge.
- **`Wound`**, from the host to all: a hit that counts, with a number of its own, the victim's life, by whom, the cause, bone, line or plane, how wide, a seed for the looks, and when. The victim takes the damage when their screen gets to that moment. Every PC shows the wound at that moment, and a deadly one as the death. They stay dead until their own PC says otherwise in `Alive`, however long it says nothing. When somebody comes into the ship, or back into it, the host says all wounds of these lives once more, marked as old, and also a deadly hit whose death it hasn't heard of yet. Whoever knows them does nothing.
- **`Alive`**, from everyone to everyone: the number of the sender's life, and since when. It goes out on coming into the ship, after each death, and when somebody comes in, each time by the clock of the host there is then. The host needs it to judge hits. `Not` is the number of a deadly hit that didn't kill them after all, up to which none did: their body goes and they are shown again, and if the hit comes only after that, it does nothing.
- **`Patched`**, from everyone to everyone: a patch kit has closed all wounds up to this number. A wound with a higher one that crosses it on the way stays open. With `Stops` it was a med kit: the stumps up to there bleed no more, and all of it is still open.
- **`LimbAsk`**, from a guest to the host: I buy this limb, in this life. Only for oneself. The answer is `LimbBack`, or nothing for a life that is over. When the host doesn't know that the limb is gone, as after a change of the buyer's number or of the host, the buyer gets it and pays. Whoever has bought it already gets the same answer again, at a price of 0. The buyer's kiosk waits 2 s\* for it.
- **`LimbBack`**, from the host to everyone: that player has the limb again, and this one pays so much. All wounds of the old limb up to that number are gone. It waits for its turn behind the wounds that came before it. When somebody comes into the ship, the host says all of them once more, at a price of 0, before the wounds: one for each limb that was bought in this life and is still on. Who knows it already does nothing.
- **`Hurt`**, from everyone to everyone, of each quarter of a second the worst (what stops somebody who was just pushed, and a blow much harder than the last one, don't wait for that): a blast that cost the sender health, a knock of 3 m/s or more, or another player's push, with place, direction, speed and seed. The body bends by it, and bits of suit and blood fly off, by each PC's own gore level. **A push has a speed and the place 0 0 0:** the body bends, and nothing flies.
- **`Cry`**, from everyone to everyone: what the sender utters in pain, in which of the game's four voices, and how loudly. At most every 4 s, except at a wound and a death. It also says that they have air again, or are dead, and then what is heard of them ends. [What dying looks and sounds like](dying.md).
- **`Shift`** carries all of that for each player, for the team's rows in the shift breakdown, and how many bodies went into the furnace (`Remains`) and what they were worth together (`RemainsPaid`). That money is in `OthersSalvaged` too, so it is shared like all the rest.
- **What was salvaged and destroyed of the whole ship** (`Salvaged` and `Destroyed` in `Shift`) is the host's to say. A guest whose numbers differ in three messages in a row takes the host's, and once more right before their shift ends, unless something that was salvaged still waits there. The bars on the HUD, in the pause menu and on the end screen are told as well, as a salvage tells them (`Campaign.TakeProgress`): the game pays a tier's reward when the HUD's bar passes its mark, not by the number. Known: when a guest's number for destroyed was too high and passed a mark that the host's never passed, that tier stays lost for them, as the game never takes that back. Not seen in a run.
- **A salvage goal pays a guest's career once,** however often they load the host's ship (`PaidGoals.cs`). Loaded again it passes all its marks once more, as the host's number for the whole ship counts from the first shift. So each PC remembers, in the file of the kept pay, which goals of which ship a career was saved with, and `Campaign.BeforeTiers` takes those off before the end screen pays. No message carries it.
  - **Paid is only what was saved.** When the game stops on the end screen, the rewards come with the next shift there. An older save of the career has met fewer goals by the game's own count, and gets them again. So does everyone whose file is missing or broken: rather twice than never. Not noticed: an older save that was played on without the mod, or on another PC, until it had met more goals than before. It doesn't get those rewards again.
  - **The same ship** goes by the number that the game gives it by its seed. It stays the same when the host goes back to an older save. The ships of the story have the same seed in every career, and the game can set one for a whole type of ship. Those are only the same for as long as the host stays on them.
  - **Whoever joins a ship late** gets all goals that the team has reached there, also those from before they came.
- **The end of the last shift is told once more** to everyone who joins while the host is in the Hab or in the next shift, before any other news, as `Shift` with the state `EndedBefore`. Whoever lost the connection before that end is still at work in that shift, and only the host's end ends it. Everyone else lets it pass, by the number of the shift that their pay is noted under (`LastEnd`): in a later one, in one of their own, on the end screen and in the Hab.
- **A shift that a guest began without the host is their own** (`ShiftNow.Own`): none of the host's numbers count for it. They end it themselves, also with the host back at home, and aren't taken along into another ship before that once they have salvaged something. The first news of the host at work in that ship that they hear while at work themselves makes it the host's.
- **A guest finds their own share** with `ShiftNews.Mine`: by number and name, then one without a number under their name, as someone's who dropped out. Never one under another number.
- **No two players have the same name** (`PlayerNames`), as pay and who comes back go by it. The host decides, and `Welcome` ends with the name that the guest has here: the second Cutter is "Cutter 2". It stays theirs for as long as the host's game runs, and nobody else gets it after they have left. The host knows a player again by the `Key` in `Hello`. It is worked out from `Number` under `Player` in the settings file, drawn by lot, and the PC's name, so it is the same each time they join, on Steam too.

## When something breaks on one PC

`TurnedOff`, from everyone to everyone, says that a feature is off on the sender's PC: which one, in which ship, and whether until they restart the game. It goes out when the feature breaks, and to whoever joins later. The words for the player, and what the host does without, are in `src/Core/TurnedOff.cs`.

- **The host tells a guest who joins before it sends the ship.** Otherwise a guest who went on in their own copy would load the host's once more, and lose what they did, only to follow a host who shares nothing.
- **Nobody waits for a host's PC that doesn't answer.** Its sharing is off: guests decide about their own copy of the ship, as when the host has gone. Its pay is off: they start and end their own shift, and are paid by the host's last news and what was salvaged since. That is also so for whoever disconnects and joins again.
- **A host without pay who goes home turns the sharing off too,** as soon as somebody else is in the ship. At home the game stops time, so that PC would answer nobody. And a guest who is at work then isn't taken along into the host's next ship before their own shift ends.
- **It isn't `About.Ship`,** although it begins with a ship's number: a guest who is still loading that ship has to hear it too.
- **A feature number that a PC doesn't know** is only written to its log. So a new feature needs no new protocol number, though its number has to go at the end of `FeatureId`.

## Adding a message

1. Add it to `Msg`, at the end of ours (from 100; up to 99 are those that the first author's versions had), and raise `Wire.Protocol` in `src/Core/Protocol.cs`, with the `shipcoop-protocol` row of `reference/versions.csv`. The planning session gives out the number.
2. Write its class in `src/Core/`, which refuses bad bodies when reading (`Wire.Parse`), with an offline round-trip test.
3. Give it a line in `src/Core/Messages.cs`. The session then checks, passes on, counts and refuses it by that.
   - `About.Ship`: its body begins with the ship's number, and a player in another ship never sees it.
   - `About.Changes`: something becomes of the ship. It is made in turn, and kept for a player who is still loading.
   - `About.Session`: everything else, also what has to be heard about a ship that isn't loaded yet, as `Shift`.
4. Say who receives it, with `on.Receive(Messages.…, …)` in the `Receive` of the feature it belongs to, or in `src/App/Receivers.cs` when it belongs to none. Not for `About.Changes`: those need a `case` in `src/Ship/Sharing.cs`, in `Receive` for what guests send and in `Work` for what the host sends, and a place in `Early.Whole` if only the last one counts.
5. In `test/MessageTests.cs`, add its name to one of the lists at the top, and one that is fine to `Good`. The tests there say what is missing, but for `Early.Whole`.

## History

The newest is the last row, also when its number is lower than the one before it: numbers are given out ahead of time.

| Protocol | Version | Added |
|---|---|---|
| 22 | 0.13.2 | `Safe`, `Loose` |
| 23 | 0.13.3 | `Blast` carries the damage to players |
| 24 | 0.14.0 | `Killed`, the rule for cutters |
| 25 | 0.15.0 | `Launch` |
| 26 | 0.16.0 | `Rules`, `Chat` |
| 27 | 0.17.0 | `Leash` |
| 28 | | Not used |
| 29 | 0.18.0 | `Salvage` names every part of a joined piece, in one message, each marked `Group`; before, only its first part |
| 30 | 0.18.0 | `Hazards`, `Rooms` |
| 31 | 0.18.0 | `Stickers` |
| 32 | 0.19.0 | Session time in `Welcome`, `Pong`, `Pose`, `Moves` and `Held`; loose pings; `Middle`, `Shape` and `Old` in `Moves` and `Held` |
| 33 to 99 | | Not used here: the first author's 0.19.0 has some of them, up to 37 |
| 100 | 0.50.0 | From the first author's 0.19.0: `Cold`, `Ready`, `Crew`; `Blast` also carries what an explosion does to players besides damage, and how far (`Splash`, `SplashReach`); `Died` and `Shift` carry deaths, kills and what clones cost; `Rules` and `Level` carry the speed of a push (0 to 30 m/s) and the strength of a tether (0 to 2); `Reject` can also end a session |
| 101 | 0.51.0 | `TurnedOff`: what doesn't work any more on one PC, so that nobody waits for it |
| 108 | 0.51.0 | `Killed` carries every death, also one that nobody caused, with its cause, the number of the life, place and direction |
| 109 | 0.51.0 | `Rules` has all of the host's values that aren't as usual, by their place in the list of dials, and comes before `Level`. `Level` has no rules any more. 102 to 107 were never used |
| 110 | 0.51.0 | The shared timeline: `Moves` comes from everyone who moves something, 25 times a second, and carries a number, whose PC moves it, and only what is news. `Held` is gone. `Pose` carries a number, speed and spin |
| 111 | 0.51.0 | What happens has its moment: 5 bytes in front of `Cut`, `Cuts`, `Gone`, `Joints`, `Burn`, `Use`, `Switched`, `Salvage`, `Rooms`, `Hazards`, `Cold`, `Flash`, `Blast` and `Sound`. `Flash` and `Pose` name the part that the beam is on |
| 112 | 0.51.0 | Who moves what: `Gripped`, `Owners`, `Pulled`, `Shove`, `Knock`. `Moves` carries each group's turn, and the last push that is in it. Nobody is refused a part any more. `Launch` says which throw it is and `Pose` which one it has in it, and `Leash` which tether |
| 113 | 0.51.0 | `Again`: a guest who misses a change to the ship asks for it, and else loads the ship again. A group in `Moves` takes 55 bytes and not 85 |
| 114 | 0.51.0 | `HitClaim`, `Wound`, `Patched`, `Alive`, `Hurt`: whoever shoots says whom they hit, and the host whether it counts |
| 115 | 0.51.0 | `Fallen`, `BodyCut`, `BodyMoves`: the dead lie in the same place for everybody, in the same pieces |
| 116 | 0.52.0 | `Pose`: a stinger that is on a player says on whom, where on them, and how hot the spot is (`Beam.Body`). No more bytes than before: `On` and `OnAt` mean something else then |
| 117 | 0.53.0 | `Problem` carries what the host typed about it. It also goes from a guest to the host, as they press F9 and before they have typed anything, so that the host keeps its side of that moment. New: `Board` (the ships on the host's job board, the host's rank and whether the host is in a career, so that every guest sees the same ships and claims none of their own), `Cry` (what somebody in pain is heard to utter) and `HandHold` (who holds on to which player with the hands, and at which spot of the body). `Alive.Not`: a deadly hit that didn't kill whom it was for, so that nobody waits for a death that doesn't come. `Patched.Stops`: a med kit stops a stump from bleeding, while the suit stays open. `BodyCut` has two more kinds, `Furnace` and `Processor`: a piece of a dead body went into one of them, and the host puts it in order with the cuts. `ShiftNews` has `Remains` and `RemainsPaid`: how many bodies went into the furnace, and what was paid for them. `Hurt` also tells of another player's push, with a speed and the place 0 0 0: the body bends, and nothing flies |
| 118 | 0.54.0 | One number for all that the next version changes, so this row grows. `Ready` says whether a scene of the story holds that player in the Hab (`Call`), and `Crew` who is held by one (`Calls`). `Again` with -1 also comes from a guest who left the host's ship and presses READY to go back. `Pose` says with `Reels` whether a grapple pulls in the player it holds or only keeps its length: one byte after `Victim`, in every position, and only while somebody is held. It ends with `State`, how the sender's player is (2 bytes), and `Pull` while air pulls them (12 more). `Bodies` is new: a guest asks for the dead that lie in this ship, and the host lists them all. `Cold` also lists the parts that give off cold (`Chills`, right after `Frozen`). `Welcome` ends with the name that the guest has in this session. `Shift` has a fourth state, `EndedBefore`: the end of an earlier shift, told once to whoever joins. `Fallen` says what the death has made of the body (`Fate`), and `BodyCut` also that a frozen piece thaws. New: `LimbAsk` and `LimbBack`, a new limb from the kiosk. `Step`, `Story` and `HabAgain` are new, all from the host: that a step of the story is over, where the story stands, and that the Hab loads once more |
| 119 | 0.55.0 | One number for all that this version changes, so this row grows. `Fallen` and whatever else carries a `Fate`: nobody is pressed flat any more, so bit 16 is refused, and the 13 bytes that came with it are gone. `BodyCut` has no `Thawed` any more: a frozen body stays frozen. Each broken joint has 3 bytes more in a `Fate`, for where to it is bent. Bit 64: whoever was crushed has the places where the two things have stopped, and one byte behind them for how hard it was. `Bodies` has a `Fate` behind each piece, so that charred, frozen and broken bodies are still so for whoever joins later and in the next shift |
