# Damage and death: every way a player gets hurt

The design of 2026-12-23 for steps R14, N6 and B7 to B11 of the [build order](../build-order.md). It builds on the owner's [decisions](../../../docs/goals.md), the [player rig's report](player-rig.md) and the [netcode design](netcode-design.md).

Everything about the game was read in its code and settings (version 1.3.0). Nothing of it was tried in the game for this page. **A number with a star (\*) is ours, a first value to be tuned in play.** It is a dial in the dev menu (`docs/design/dev-menu.md`): the host turns it while everyone plays, and it counts for all. Only what guards the network and the frame time stays fixed; that page lists it. A number without a star is the game's own, or measured by the rig session.

The owner's answers of 2026-12-23 and 24 are worked in. [Section 14](#14-choices-for-the-owner) lists them. No question is open.

## In short

- **Every hurt is one event with one judge.** The shooter's PC decides cutter hits, and the host only checks that the victim is still alive. The host says when something explodes. Everything else is worked out by the victim's own PC, with the game's own code.
- **The splitsaw has two outcomes.** Through the trunk, the head, a shoulder or a hip it kills at once. Through an arm or a leg further out it takes the limb off: then about 21 seconds are left for a patch kit **and** air. Who makes it goes on without the limb ([D20](#d20-limb-off)).
- **A stinger hole lets the air out:** it shoots out for 15 seconds\*, one can breathe for as long, and a patch kit in that time keeps the rest. Without one, about 45 seconds are left ([D3](#d3-stinger-anywhere-else)).
- **The game's own death stays.** Its sounds, its fade to black, its "spare" and its report run as always, also for our deaths. We add the killer's name, the body that stays behind, and what the others see.
- **Twelve things can happen to a body** ([section 5](#5-what-can-happen-to-a-body)). Every cause picks from them. That is how twenty causes look different without twenty systems.
- **Who died and who pays never depends on the looks.** If a cut, a clip or a sound fails, the death still counts, and the body is shown more simply.
- **The gore level changes only the looks, too.** Every body and every loose limb is there on every PC, and everyone can take hold of it ([section 5](#with-gore-on-full-reduced-and-off)).
- **Two things in the game change what one would expect:** patch kits can't be carried, and in a career with limited lives the last death deletes the career on the spot, also when a team-mate caused it.

## 1. All causes in one table

"Judge" is the PC that decides. "Kills" is for a player with full health and a basic suit.

| | Cause | Judge | Kills | What saves you | The body | Step |
|---|---|---|---|---|---|---|
| D1 | [Splitsaw](#d1-splitsaw): trunk, head, shoulder or hip | shooter | at once | nothing | cut in two | B10 |
| D2 | [Stinger, head](#d2-stinger-through-the-head) | shooter | at once | nothing | hole, limp at once | B9 |
| D3 | [Stinger, elsewhere](#d3-stinger-anywhere-else) | shooter | after about 45 s | patch kit, then air | hole, chokes, limp | B9 |
| D4 | [Fire](#d4-fire) | own PC | only if you keep catching fire | getting away | burns, limp, charred | B8 |
| D5 | [Electricity](#d5-electricity) | own PC | only if you stay near it | getting away | jerks, limp | B8 |
| D6 | [Cold](#d6-cold) | own PC | only if you stay near it | getting away, fire | frozen stiff, can shatter | B8, B10 |
| D7 | [Radiation](#d7-radiation) | own PC | after 50 s in the cloud | leaving the cloud | limp, fogged visor | B8 |
| D8 | [Out of air](#d8-out-of-air) | own PC | 40 s after the last air | air, a room with pressure | chokes, limp | B8 |
| D9 | [Broken helmet, leaking suit](#d9-broken-helmet-and-leaking-suit) | own PC | 20 to 40 s after it breaks | patch kit, then air | open helmet, chokes, limp | B8 |
| D10 | [Explosion](#d10-explosion) | host says when, own PC hurts | when health is low | distance | thrown, charred, limbs off | B8, B10 |
| D11 | [Reactor](#d11-reactor) | host says when, own PC hurts | at once within 10 m | distance | in pieces, or soot | B8, B10 |
| D12 | [Decompression](#d12-decompression) | own PC | by what you hit | letting the air out first | frozen stiff, open helmet | B8 |
| D13 | [Impact](#d13-impact) | own PC | not by itself in one hit, but see D9 | slowing down | limp, broken joints, debris | B8, B11 |
| D14 | [Crushed](#d14-crushed) | own PC | at once | moving away | limp, the suit broken | B8 |
| D15 | [Furnace](#d15-furnace) | own PC | at once | thrusting away | burns up, nothing left | B8 |
| D16 | [Processor](#d16-processor) | own PC | at once | a rope and a team-mate | taken apart, nothing left | B8, B10 |
| D17 | [Barge](#d17-barge) | – | never | – | a body lies there | B7 |
| D18 | [Out of bounds](#d18-out-of-bounds) | own PC | after 10 s outside | coming back | suit shut down, drifts off | B8 |
| D19 | [Own cutter overheats](#d19-own-cutter-overheats) | own PC | when health is low | letting it cool | as fire | B8 |
| D20 | [Limb off](#d20-limb-off) | shooter. After a blast own PC | after about 21 s | patch kit, then air | an arm or a leg less, limp | B10 |

**Other players as the cause:** D1 to D3 and D20 with their cutter. By throwing, pushing or pulling: D13, D15, D16, D18. By what they cut, set off, open or let go of: D10, D11, D12, D13, D14, D20. By touching you while they burn or are live: D4, D5. By opening a coolant leak beside you: D6.

The number of a case is also its number in the code and on the network. 0 is "unknown".

**Looked for and not found:** harm from vaporising parts, from the barge, from the haunted ship, from thrusters, from a cut that the player makes themselves, and from grabbing a hot or live part (only being near counts). Settings for some of these lie in the game, but nothing uses them.

## 2. What the game does today

Only what the design rests on.

**Health, suit, air**

| | Value |
|---|---|
| Health | 100. It never comes back by itself. The kiosk sells a med kit |
| Suit | 4 pips, with all upgrades 10. Only impacts and a broken helmet take pips |
| Air | 400, with all upgrades 1,250. Use: 1 per second |
| Suit at 1 pip | the game's own leak: 5 air per second instead of 1, except in a room with pressure. 400 last 80 s |
| Suit at 0 | "helmet shattered". Outside a room with pressure, **all air is gone at once** |
| No air and no pressure at all | 2.5 health per second: 40 s from full health |
| Upgrades against damage | fire, cold and shock at most 25% less. Nothing against impacts, crushing or radiation |

**Patch kits can't be carried.** One buys it at the kiosk (15,000) or takes one that lies in the ship: from close by, with the key that also presses buttons, and with a hand. Both work at once, on oneself only, and fill the suit's pips. **They give no air back.** That is a second purchase (16,000) or a canister, taken the same way.

**First the kit, then the air.** With the suit at 0 and no pressure around, the game empties the air again at once. Air that is bought before the kit is lost.

**The way to the kiosk.** It stands about 107 m from the place where ships appear. Thrust brings a basic suit to 2.5 m/s and one with all upgrades to 8.5, so in 45 s one gets at most 112 or 380 m far, in 21 s 53 or 180. Pulling oneself along with the grapple is faster than a basic suit's thrust (4 to 15 m/s).

**Hands and tools**

| | In the game |
|---|---|
| Right arm | **the tool arm, always.** Cutter, grapple with tethers, charges and scanner are all held on the right. There is no left-handed setting |
| Each hand | grabs by itself, with its own key. A tool is put away when a hand grabs |
| Buttons, levers, kiosk, kits, canisters | the right hand, or the left one while the right holds something |
| Placed charges | go off only while their tool is the chosen one |
| Legs | do nothing. Thrust steers, hands hold on |

**The dying itself**

| Seconds | What happens |
|---|---|
| 0 | Hands and grapple let go. The death sound starts. The screen begins to go black: half after about 1.6 s, all of it after 8 s. The world runs on |
| 3 | The suit's voice reports the loss |
| about 9 to 11 | The "spare" is made, then comes the report with cause, tip and stamp |
| 22 | The button works. After about 23 s the player is back where the shift began, whole, with full air |

- Placed tethers and charges stay. Tools wear by 5 of 100, in the furnace by 10.
- The game never says "clone" here. The words are **spare**, "Spare #" with eight digits, and **Spare Regeneration Fee**. Our texts use them too.
- The fee is paid after the shift: 150,000, in "Limited" 75,000, in "No Revival" nothing.
- **"Limited" has 30 lives for the whole campaign, "No Revival" has one. The last death deletes the career at that moment,** before any button is pressed.
- **Free Play makes the player invulnerable.** Whoever leaves the area fades to black for 0.35 s and is back at the start.

**Masks.** The game's cutters, blasts, decompression, furnace, processor and barge don't see a limp body ([rig report](player-rig.md#5-limp-bodies)). A living player collides with one (layers 13 and 20), but not with another player. The mod's own rule makes players bounce off each other, without harm.

## 3. One event for every hurt (R14)

### What it carries

| Field | |
|---|---|
| Who | the player who is hurt |
| By | another player, or nobody. Never the victim themselves |
| Cause | the number of the case, 1 to 20 |
| With | the ship part or tool, if there is one |
| Bone and place | bone number (0 to 52) and the point in that bone's space |
| Direction, strength | strength in the cause's own unit: m/s for impacts, health lost for the rest |
| Health lost, deadly | |
| Seed | for everything that is only looks |
| When | session time |

### Where it comes from

**One listener covers everything the game does to its own player:** it reads the player's `ModifyHealth` and `ModifySuit` buffers just before `VitalitySystem` works through them (kind, amount, what did it), and sees the game's count of deaths go up.

| File | |
|---|---|
| [`src/Core/Hurt.cs`](../../src/Core/Hurt.cs) | the event, the list of causes and their order, and `Hurts.Listen` for whoever wants to do something about it |
| [`src/Core/Past.cs`](../../src/Core/Past.cs) | what happened to the player lately: from it come the names below and the chains of [section 7](#several-causes-at-once). Tested without the game |
| [`src/Damage/Noticing.cs`](../../src/Damage/Noticing.cs) | the listener itself |

So far the log and the bill listen (R14a, R14b). In the log each hurt is a line that begins with `Hurt:` and says cause, strength, place and whose doing it was. A part that hits somebody names who holds it or let go of it within 10 s\*: the victim's PC looks four times a second what the others have in their hands. Not named yet: who cut a part, as a cut doesn't say whose it is, and whose blast it was (both N6a).

- Patching the game's single ways in is not enough: fire, suffocation and blasts write to the buffers directly.
- `DamageHistory` is no help. It keeps only the kind and what did it, one entry each for health and suit, and is emptied at every run. It is only what the game picks its text from.
- The system doesn't run in every frame. An entry counts once: when the system really worked. Then it gives back another job than the one it was given.
- In Free Play the player is invulnerable, and nothing is told.
- Choking takes a little in every frame. It is told once a second\*, with the sum.
- **Our listener sorts by itself** ([section 7](#several-causes-at-once)). The game takes the last entry, and pips come after health: a deadly blast in the same frame as a knock would be called an impact.

Four places add what the buffers don't say:

| Place in the game | Adds |
|---|---|
| `PlayerMotion.OnCollisionEnter` | where, how fast, against what |
| `PlayerMotion.SetCrushState` | the two things that crush |
| `BreachForce` on the player | that the air is pulling, for the name "decompression" |
| `ExplosionSystem.DamagePlayer` and `ApplyForceToPlayer` | that a blast reached the player, and whether it was a reactor. Whose doing it was comes with our own `Blast` (N6a) |

Our own hits (D1 to D3, D20) make the event first and hurt the player after it, through the game's `ModifyHealth` and `ModifySuit`. The listener knows those and doesn't count them twice.

**Who listens:** health (own PC only), the notice and the report, the bill, the body, sounds, blood. Each can fail without the others.

### Who decides

| What | Judge | Why |
|---|---|---|
| Another player's cutter, on people and on bodies | the shooter's PC | the owner's decision: what was on the shooter's screen counts |
| Explosion | the host says where, when and how strong. Each PC hurts its own player when its timeline gets there | netcode design |
| Everything else | the victim's own PC | the game's own code runs there, with the player's real position. So it also decides whether a blast takes a limb off |
| What else happens to a dead body | the PC that moves it notices it and tells the host. The host puts it in order and tells everyone | one order for halves and pieces |

**So it is built since N6a:**

| File | |
|---|---|
| [`src/Damage/Hitting.cs`](../../src/Damage/Hitting.cs) | looks in every frame what this player's stinger and splitsaw go through, on the figures as this screen shows them, and claims it. On the host it also judges |
| [`src/Core/Body/Heating.cs`](../../src/Core/Body/Heating.cs) | when a stinger burns through: the spots that are hot, and how hot. Tested without the game |
| [`src/Damage/Burns.cs`](../../src/Damage/Burns.cs) | uses that for the living and the dead, tells the others, and has the list of all hot spots for whoever shows them |
| [`src/Core/HitClaims.cs`](../../src/Core/HitClaims.cs) | the claim, what each tool can do, and the judge with its reasons to refuse. Tested without the game |
| [`src/Damage/Harm.cs`](../../src/Damage/Harm.cs) | what a hit costs the one who was hit |

**And since B9 and B10 a hit does what it says** (the first version of both, for the living):

| File | |
|---|---|
| [`src/Damage/OwnWounds.cs`](../../src/Damage/OwnWounds.cs) | what a hit costs this PC's own player: the health, the suit, the bleeding, and the kit that closes it. Also the short death of Free Play |
| [`src/Damage/LostArms.cs`](../../src/Damage/LostArms.cs) | no tools without the tool arm, and which hand presses |
| [`src/Core/OpenWounds.cs`](../../src/Core/OpenWounds.cs), [`src/Core/WoundBook.cs`](../../src/Core/WoundBook.cs) | which of one's own wounds are open, and what each PC shows of everybody. Tested without the game |
| [`src/Core/TornSuit.cs`](../../src/Core/TornSuit.cs) | how the player's own suit empties while a wound is open: its pips, its air and the jets end together. Tested without the game |
| [`src/Damage/OwnVisor.cs`](../../src/Damage/OwnVisor.cs), [`src/Core/Visor.cs`](../../src/Core/Visor.cs) | the player's own visor: as it was after a hole, broken by an impact or by a shot through the glass |
| [`src/Damage/Gusts.cs`](../../src/Damage/Gusts.cs), [`src/Core/Gust.cs`](../../src/Core/Gust.cs) | the air that shoots out of a hole, and its push |
| [`src/Damage/OwnDying.cs`](../../src/Damage/OwnDying.cs), [`src/Core/Dying.cs`](../../src/Core/Dying.cs) | [how near death is](#how-near-death-is) |
| [`src/Damage/Suffering.cs`](../../src/Damage/Suffering.cs), [`src/Core/PlayerState.cs`](../../src/Core/PlayerState.cs) | what lasts on somebody, and what the others see of it: flames, sparks, frost, a leak, the visor ([`VisorLook.cs`](../../src/Damage/VisorLook.cs)), also its light when they speak ([`RimLight.cs`](../../src/Core/RimLight.cs)) |
| [`src/Damage/PassOn.cs`](../../src/Damage/PassOn.cs), [`src/Core/Spreading.cs`](../../src/Core/Spreading.cs) | fire and current that pass from one player to the next |

A cut sends a claim for each limb that it goes through, when the beam gets there. When it reaches the trunk, that one is deadly and the last. It goes along the whole line on the shooter's screen, also with nothing behind the player. Only a figure that bends can be hit: where the suit can't be loaded, that player's cutter goes through the others.

**In the shop,** and while a message window of the game is open, a hit counts at once, as the game goes on there: its clock runs, the air runs out, and the shop and the windows close by themselves when somebody dies. In Free Play the mod closes them. Until 0.52.0 a hit waited there until the shop was closed, so a kit that was bought meanwhile came before the wound and closed nothing.

**No PC's window decides what happens in the game** (the owner, 2026-12-25). A hit counts at once in the pause menu, in the shop, at a message window and without the focus, as anywhere else, and what kills somebody there has its cause and its bill. The time runs on for them there ([`RunsOn`](../../src/RunsOn.cs)), and the game takes the health as always. It only keeps its death screen until they leave the pause menu. In Free Play they are back at the start after the usual 3 s, whether they looked or not.

**One death, one body.** The host decides once whether a deadly hit counts, and there is no time limit on it: a PC may hang for seconds and answers when it can. If it has lost the connection meanwhile and comes back in the same life, the host says the hit again. Only the PC of whoever was hit can say that it didn't kill them, as when the game keeps them safe. It names the number of that hit (`Alive`), so it doesn't matter which word comes first: they get up on every screen, with the wounds that they had, and the body is gone. Once it has told of the death, nothing takes that back. Until 0.52.0 a hit in a menu waited, and the others took the death back after 3 s but left the body: so there were two.

**A figure that is made anew,** or that somebody who has just joined sees for the first time, gets its old wounds without fresh blood, and no limb drifts off once more.

**Kits.** Each one that is bought or taken goes into the log ([`src/Damage/Kits.cs`](../../src/Damage/Kits.cs)): which one, the suit and the health before and after, and how many wounds were open. **A med kit also stops a stump from bleeding** (the owner, 2026-12-25), but closes nothing: the suit stays open, and the air stays away. The others see that the blood stops (`Patched` with `Stops`), and a later wound bleeds again. Whoever takes one with a wound open reads "BLEEDING STOPPED. SUIT STILL OPEN. PATCH KIT NEEDED", or only the end of it. A patch kit closes everything. A lost limb stays off until the next clone, and says so: "BLEEDING STOPPED. THE LIMB COMES BACK WITH YOUR NEXT CLONE".

**The kiosk works without hands too** ([a new limb from the kiosk](replacement-limb.md#without-hands)), and nothing else that needs one does. Each press of a tool's key without the tool arm brings "TOOL ARM LOST". A key that also does something the other hand still can isn't answered, nor is one that is pressed in our menu, in the chat or in a scene.

**The host refuses a claim only** if the victim is already dead or safe, the rule is off, the shooter died before the shot, or they had no cutter in their hand in the 2 s before it. A late claim counts. For all of that the host goes by the times in the claims and in the shooter's positions, and never by when it reads them: a PC that has hung reads everything of that time in one frame, before it draws anybody. **A rule that is switched off counts for new hits only:** an open wound goes on to its end ([more](#when-the-host-changes-something-meanwhile)). Nonsense is thrown away like any broken message ([section 8](#8-on-the-network-n6)).

**What the shooter sees at once,** without waiting for the host: the beam, sparks, the jet of air, the glowing edge, the blood, and the hole, the loose limb or the halves as soon as they are cut. That is what the mod does with ship parts, too. In the rare case of a refusal the figure is whole again a moment later.

**A shot fired before one's own death counts.** Two players can kill each other.

**A limb lost to a blast** is claimed by the victim's PC about its own player. The host asks neither for friendly fire nor for a tool there: only whether the player is alive and the limb still on.

**Safe** is a player who is loading, in the Hab, dead, or back for less than 5 s\*.

### Who is named

One rule for the name and the bill: **the player who is named pays.** The name belongs to the cause. So first comes whoever brought about the thing that killed:

| What killed | Named | For how long |
|---|---|---|
| Cutter hit: a death, a hole or a lost limb | the shooter | until the wound is patched **and** the victim has air again |
| Limb torn off by a blast | as for the explosion | the same |
| A loose part hit or crushed them | who last held, grappled, tethered or threw that part | 10 s\* after they let go |
| Explosion | who cut, threw or placed what exploded | 10 s\* before the blast |
| Decompression | who made the hole | 10 s\* after the hole |
| Fire, cold or current from a ship part | who cut that part | 10 s\* after the cut |
| Fire or current from another player | that player | fire: until it is out. Current: 10 s |
| Fire or current caught from a player | that player | until it is out |

**The name belongs to the wound and not to a clock.** Today's rule forgets the shooter after 10 s, and somebody with a hole dies after 30.

**A broken helmet is a wound too:** whoever is named for the knock that broke it stays named until the suit is mended and there is air again.

If that gives nobody, it is the last player who hit, threw, pushed, pulled or held the victim within 10 s, as today. After a throw out of bounds that lasts until the victim is back inside.

**The name may come a little late.** Nothing needs it in the frame of the death, not even on a last life. The notice needs it with `Killed`, the report about 9 s after the death, the bill after the shift. The simplest way is still the one without a question: three things that everybody gets anyway carry the name, namely who holds a part (`Owner` in the netcode design), a cut, and `Blast`. Each PC keeps for every part who had it last and who cut it, and the victim's PC writes the name into `Killed`. Should it turn out wrong, a second `Killed` for the same life corrects it.

If the named player has left the session, the victim pays.

Indirect causes cost money as well: that is the owner's answer 2.

## 4. How every death runs

The cases below only say what is different.

### The one who dies

1. **The game's own death,** with the game's sound for that cause. For our own causes: health to 0 through the game's own damage, with the kind named in the case.
2. **The view rides on the limp head,** at every gore level the same: after a cut on the piece that has the head. The game would let the view tumble freely, away from the body. Ours turns at most 90° per second\* (45°\* with the game's Screen Shake off). So a player sees their own legs drift off. What is to be seen has to happen in the first two seconds: after that it is mostly black.
3. The player's own collider is off until they are back. It would collide with the body.
4. The controls are the game's: nothing works but looking at the report.
5. **The report** is the game's, and always follows our cause. Where the game would have picked another text, or has none, we put the right one in ([section 11](#11-texts)). If somebody is named, it gets two lines more.
6. Back at the start with a new suit: no holes, no soot.

### The others

| | |
|---|---|
| The figure | becomes the body at the moment of the event: same pose, same speed, same turn. No gap in between |
| Close by | sound and effects of the case, placed at the body. **In vacuum the game mutes nearly all placed sounds.** The owner chose dull and quiet ones there, up to 15 m ([Sound and interface](sound-and-ui.md#sound-without-air)). The cases name the sounds for a place with air |
| Farther than the sound carries (10 to 40 m) | the notice, the red marker for 10 s, and their cry over the radio, which then cuts off |
| The notice | one amber notice at the top centre, in the form that [Sound and interface](sound-and-ui.md) sets: "SAM: DIVIDED BY EQUIPMENT", below it "OPERATOR: ALEX" |
| The bill | one notice more for the player who pays. The victim reads it in the report |
| The name label | stays on the body for 5 s\*. Later, only by aiming at the body: name and spare number |
| Name, pings and lists | show "SPARE REQUESTED" until they are back |

### Handing the body over

The victim's PC sends pose, speed and cause in `Killed`. The host gives the body a number and moves it from then on, like any loose group. If somebody had the victim on their grapple, the body is theirs at once.

**When the host dies,** nothing changes for the others. The shift clock stands still for everyone until the host presses the button of the report, because the game stops it for a dead player and everyone has the host's clock.

### In Free Play

**Only cutters can kill there,** by the crew rule **"Cutters kill in Free Play"** (host, on at first): the splitsaw, and the stinger in the head. Any other stinger hole is only looks. After a lost limb the short death comes as well, 15 s\* later ([D20](#d20-limb-off)).

- **It is short.** The body stays, the view rides on it for 3 s\*, then the game's own way back from out of bounds: black for 0.35 s, back at the start.
- **Our code runs it,** as the game's own death doesn't happen: it posts the game's `ForceReleaseEvent` for hands and grapple, holds the controls as a stun does, and gives them back at the start. The game's invulnerability stays on throughout.
- The others see the same as in the career, notice included. No bill, no report, no counter.
- **Everything else can't hurt:** fire, blasts, furnace and so on do nothing to a living player, as in the game. Hard impacts still throw off debris and blood: that goes by speed, not by health.
- Bodies burn, break and fly there as anywhere. The furnace and the processor don't pull players in Free Play. That is the game's rule.

### Joining later

A joiner gets the bodies and loose limbs with their wounds in order and their resting pose, without effects. They also get the holes and stumps of the living, open or patched, as the host sends each `Wound` once more, marked as old. Where somebody is bleeding, only the looks are sent: the health is the business of that player's own PC. They see who burns, freezes or leaks from the next position packet. They don't get globules, stains or debris. A player who is dead at that moment is in the list as "SPARE REQUESTED".

### Leaving

Whoever leaves the session or ends the shift doesn't die, not even with an open wound. That saves a life and somebody else's bill, as leaving does today for anybody who is choking. Their figure disappears as today. Bodies and limbs they left before stay, and count. Whoever comes back in the same shift is whole again. That is a way around a lost arm, and a harmless one.

### The next shift on the same ship

**The bodies are still there,** in the same places and with the same wounds: that is the owner's answer 10. Blood, stains and debris are gone, frozen bodies are still frozen, and nothing burns or smokes any more. The living are whole. Somebody can meet their own arm of the day before.

| How the ship goes on | What the game does | What we do |
|---|---|---|
| From the Hab into the next shift | the bay stays loaded meanwhile | nothing: the bodies simply aren't cleared. Guests keep theirs the same way. The host sends `Bodies` once at the start, so that all agree |
| The host quits, and goes on another day | it writes the ship to a file at the end of each shift, on the way to the Hab, and again when the career is left from the Hab. Later it reads it | the same with the bodies, in a file of our own |
| The host quits in the middle of a shift, or from the end screen straight to the menu | it writes nothing: the ship is as it was at the last time | nothing either: so are the bodies |
| The ship is finished, or another one is chosen | a new ship | a clean bay |

**The file**

- It lies beside the game's `Saves` folder, where the first author's 0.19.0 keeps the pay of unfinished shifts, too. **Never in the player's own save:** that one stays readable without the mod.
- One for each career. It holds what `Bodies` carries: for each body and limb whose it was (the name, as player numbers change), look, spare number, cause, wounds in order with the width of each hole, resting pose. At most about 850 bytes for a body with all its wounds and 100 for a limb, so 10 KB at most.
- **It is written at the moment the ship is,** as our code already stands at that place (`TrySavePlayerProfileShip`). The game doesn't wait for that writing to end, so the last thing in our file, a checksum of the ship's file, is made only when the game's task has finished. If the two don't match at loading, as after an older save was put back, the bay is clean.
- It is written beside the old one first and then swapped, so that a crash leaves one of the two. It goes away with its career.
- Only the host has one. On a guest's PC the host's ship never touches the career, and neither do its bodies.

**A new guest** gets what every joiner gets ([above](#joining-later)): the bodies with wounds, looks and places, also of people they never met. **A guest who goes on alone** after the host is gone keeps the bodies until they leave the ship.

After loading, bodies start at rest. Cuts and holes are made again one after the other, while the loading screen is still up if there is time. The file says nothing about gore: each PC shows the same pieces at its own level.

In Free Play no ship goes on, so its bay is always clean.

## 5. What can happen to a body

| | What | How it is built | Travels as |
|---|---|---|---|
| **Limp** | 11 bodies with stiff joints | rig report, section 5 | bones |
| **Acting** | a clip plays while the whole figure drifts as one piece, then limp | the clip moves the bones, the hips fly on. At the change each limb takes the speed the clip gave it | cause and time |
| **Stiff** | frozen in the pose of that moment | a second joint beside each one, locked in that pose, for good. The first one has no spring and no limits: it would pull the body straight, or work against the second one without end where the pose lies outside its limits. Frost on the suit | state, pose |
| **Broken joint** | one joint has lost its spring and bends further than a joint can, to where the blow pushed it | no new mesh: the numbers of that joint | list of joints, and three angles for each |
| **Hole** | a tube through one limb, the trunk or the head, 5 cm\* wide. A shot through arm and chest makes two | cut on the body at rest, the same on every PC | line in the bone's space, width |
| **Cut** | two halves along the saw's plane | cut on the pose of that moment | plane, pose, which bones go to which half |
| **Limb off** | one limb of a living or dead figure, at any place | cut when it happens, on the body at rest, and only that limb. Holes stay in | plane in the bone's space |
| **Torn** | limbs off at up to ten fixed places: neck, shoulders, elbows, hips, knees, waist | one to six: one after the other, as "limb off", but the ends stay cold, as no saw did it. **All ten, for shattering: made when a body freezes,** from its suit as it is then, as they have to be there at once | list of joints |
| **Charred** | dark suit, smoke for 20 s\* | the suit's own materials, drawn darker and without shine, so each player keeps a little of their colour. The jets' smoke | state |
| **Open helmet** | broken glass, dark inside | a dark hole with shards around it, drawn over the glass, as on somebody alive. The shards from `FX_ShatteredGlass_Helmet_01` fly. The helmet is one part of the suit, and there is no head in it to show | state |
| **Gone** | furnace, processor, reactor from close by | effects and burning bits of suit, no body | cause |

**Stiff, broken joints, charred and frosted are one small class** ([`Fate.cs`](../../src/Core/Body/Fate.cs)): the damage code says which of them a death leaves, and the limp body only has to show it. The PC of whoever died works it out and says it with the death. It never changes, and the halves of a cut share it. The limp body can show all four ([how](player-body.md#what-becomes-of-a-body-by-the-cause-of-death)), and every death asks for its own: [`BodyFates.cs`](../../src/Damage/BodyFates.cs) works it out in the moment in which the game lets this player die, from the cause, what was on them, and how fast and where the last knock hit them. Without a pose, as that PC can't make a body, only the coat goes along. **Nobody has seen it in the game yet.** Still missing: limbs torn off, and shattering.

They can add up: a burning player who is cut leaves two charred halves that smoke. Pieces don't burn on, as the flames need a surface made for each mesh.

**A hole stays as wide as it was made,** also after the host has turned the dial, for a joiner, and in the next shift. So its width travels with the wound and lies in the file: after a restart all dials are back to usual.

Tearing costs no physics: a body has 11 parts whether they hang together or not. Only a loose limb of somebody who is still alive adds one or two. Until B10 brings the simple head, an open helmet is dark inside.

A body is always frozen before it shatters, so there is time to make the pieces from its own suit, and holes and missing limbs come out right. If the suit has changed since, or it shatters within that tenth of a second, it is cut when it happens.

**This follows the code that was written for the rig meanwhile** (`docs/design/player-body.md`, on its own branch, not yet compiled). It tears limbs when it happens, sends which of the 53 bones belong to a piece, and gives a suit back that can be cut again.

**"Limb off" is new work there.** The code can tear at ten fixed joints, and cut along a plane through everything in its way, in the pose of the moment. Taking one limb off at any place, on the body at rest, lies between the two: the plane of a cut, kept to one limb as a hole is.

**Fire, shock and frost on somebody with a hole or without a limb:** the surface that carries them is made once, for the whole suit. It is used for them as well. A hole doesn't show in it. For a lost limb its bones beyond the stump are drawn in to the stump, in a second set of bones for the surface only, so that nothing burns where no arm is.

### With gore on Full, Reduced and Off

**The level changes only the looks** (the owner, 2026-12-24). Every body, every half and every loose limb is there on every PC, in the same place, with the same shape to touch, and everyone can take hold of it. They are things that one bumps into, carries and throws. If one were missing on somebody's PC, they would see a team-mate hold nothing, or be pushed by something they can't see.

Each player chooses for their own PC what an open end looks like, and whether there is blood.

| | Full | Reduced | Off |
|---|---|---|---|
| **Bodies, halves, loose limbs: to see, touch and hold** | **all** | **all** | **all** |
| Cut, torn | flesh, bone and a rim of blood | the ends plain and dark like burnt cloth | the ends closed with plain cloth in the suit's colour |
| Cut through the helmet | our simple head, cut too | plain and dark, no head | closed with the same cloth, no head |
| Limb off, still alive | stump and limb as above, blood in beats, a jet of air | stump and limb with dark ends, only the jet of air | stump and limb closed with cloth, only the jet of air. That jet and the state at the name are the sign |
| Patched stump | grey cap that goes around its end | the same | the same |
| Hole | red tube, blood, white jet of air | dark burnt tube, only the jet of air | no hole, only the jet of air |
| Patched hole | a grey patch over each end, on the suit | the same | nothing |
| Head in an open helmet | our simple head | the helmet is dark inside | visor stays shut and dark |
| Shattered ice | in pieces, red inside | in pieces, white inside | in pieces, closed with frosted cloth |
| Globules, stains, red mist | yes | no | no |
| Suit debris, glass, sparks, smoke, frost | yes | yes | yes |
| Sounds of flesh, bone and blood | yes | a dry cut or crack instead | none of them ([sounds](#sounds)) |
| Broken joints, charred, stiff | yes | yes | yes |

The pink suit gets light grey cloth at its ends: pink would look like flesh.

**What never asks for the level:**

- **What is cut, into how many pieces, and which bones each has.** That follows from the host's messages alone. No message carries a level, and no PC needs to know another's.
- **The shapes to touch and their weight.** They are worked out from the bones and the plane in the message, never from the mesh. So a hole, or a mesh that is ready later, makes no difference.
- **How a figure stands and moves,** the hand on a stump included. The shooter's PC judges its hits by the figure that it shows. At different poses two PCs would judge differently.
- **What is counted, billed and kept in the file.**

**What may differ, nobody can touch:** drops, stains, mist, splinters, glass and bits of suit. Each PC makes its own. They have no shape and can't be held, at any level.

**How it is built.** A cut makes the same meshes at every level. What it lays open, the lining inside the cloth included, is a part of the mesh with a material of its own, and the level only picks that material. So one way of cutting serves all three, and the pieces for shattering are the same at every level.

**Changing the level** counts at once for every end that is there, and blood that is there goes. **For holes it counts for new ones only.** One that was there before Off stays, a tube lined with cloth, and one that was made at Off isn't there on Full. It is gone, or there, as soon as that body is made anew: for a joiner, in the next life, in the next shift. A hole can't be held, so nobody else notices. Until the setting has been read it counts as Off, so that nobody sees flesh by accident.

## 6. The cases

### D1. Splitsaw

| | |
|---|---|
| **When** | Game: never, its saw doesn't look for players. Mod today: 15 damage, fire, and a leak that [does nothing](#how-the-air-is-made-to-go). **New:** the beam's sweep (0.8 s, reach 10 m at the first stage) passes through trunk or head, or through an arm or a leg at the shoulder, at the hip or further in. Nothing solid may be before it. Further out it is [a limb off](#d20-limb-off). Today's fire, damage and leak go |
| **What counts as "through"** | The shooter's PC tests the sweep against the 11 shapes of each figure it shows. The beam's line must come within 60%\* of a shape's radius to its middle. Less is a graze and makes sparks only |
| **At the shoulder, at the hip** | The upper arm within 8 cm\* of the shoulder joint, the thigh within 10 cm\* of the hip joint. Pelvis, chest and head always count |
| **Network** | `Claim hit` with "deadly" and the plane of the sweep **in the space of the bone it hit first,** and its time. Host: `Killed` with that plane, its own pose, and which bones go to which half |
| **You** | The view stays with the half that has the head, at every gore level. The saw's flash, a jolt, the sound of the cut, then your own other half drifts away. Nothing can be done |
| **Others** | Close by: the beam, a glowing edge on the suit for 1 s\*, then the halves part with 0.5 m/s\*, air rushes out for 2 s\*. Far away: the notice |
| **Body** | Limp at once, no clip. The joint nearest to the plane goes. A cut lengthways goes through the helmet, and the head inside is cut too |
| **In vacuum and in air** | The same movement. In vacuum the spray turns to mist and frozen beads, in air it stays liquid and sticks ([blood](#blood)) |
| **Survivable** | No |
| **Career, Free Play** | Career: the shooter pays, and a limited life is gone. Free Play: by the crew rule, short |
| **The game's damage kind** | `Impact_DamageTypeAsset`, health to 0. Its sound fits. Its text speaks of a collision, so it is only the way out if ours fails |
| **From the game** | `sfx_mech_splitsaw_cut` as today, `@FX_Cut_Sparks_01`, `sfx_player_suit_sprayed` (10 m) for 2 s, `sfx_hazard_vaporize_bonesaw_small` (25 m) as the cut's own noise, `sfx_player_death_impact` for the victim |
| **Missing** | Sounds 3, 5, 6, 7 and 10. Material for flesh and bone. The simple head |

### D2. Stinger through the head

| | |
|---|---|
| **When** | Another player's stinger (reach 5 m) has heated one spot of the head for 1 s\*. **It heats first and then burns through,** as in [D3](#the-stinger-heats-a-spot-and-then-burns-through). A sweep across the helmet does nothing |
| **Network** | `Claim hit` with bone and line. Host: `Killed`, case 2 |
| **You** | While it heats: the warning of [D3](#the-stinger-heats-a-spot-and-then-burns-through). Then the game's own glass breaks before your eyes, if the beam went in or out through the visor, and it goes dark. From there on nothing can be done. In the next life it is whole |
| **Others** | The stinger's beam, the spot that glows, a jet of air from both holes, shards if one of them is in the visor. The body goes slack like a puppet: that is what tells it apart from everything else |
| **Body** | Hole through helmet and head, limp at once. **Built:** a small push along the beam, where it goes in, of 10 Ns\*. That is a little more than a rifle's bullet, and gives the whole body less than 0.1 m/s. The limb that is hit starts no faster than 1 m/s\*, so the head gets a little less than the 10. The same for each hole in somebody who is dead already. Only the PC that moves the body pushes it, and the others see what comes of it |
| **Survivable** | No |
| **The game's damage kind** | `HelmetShattered`, health to 0. The game's own text for it ("the helmet broke") is true even if ours fails |
| **From the game** | `sfx_player_death_HelmetShattered` for the victim, `sfx_hazard_vaporize_glass_medium` (25 m) and `sfx_hazard_vaporize_scalpel_small` (25 m) for the others |
| **Missing** | Sounds 1, 3, 5 and 10 |

### D3. Stinger anywhere else

The owner's answer 5: every hole is like a broken helmet. **Since 27 December 2026 it isn't one at once:** "both breathing and gas discharge should be linked" (the owner), so the suit empties with the air that shoots out.

| | |
|---|---|
| **When** | As D2, on any other part. Each spot has to be heated through by itself, and within 15 cm\* of an open hole nothing heats. So a beam that stays makes one hole and no more |
| **What a hole costs** | 25 health\* at once. And **the suit and its air run down to 0 together with the air that shoots out,** in 15 s\*. From there on it is the game's broken helmet: 2.5 health per second. No fire any more, and no leak of our own ([how the air is made to go](#how-the-air-is-made-to-go)) |
| **How long you have** | From full health: **one hole 45 s, two 35 s, three 25 s. The fourth kills at once.** 15 s\* of that is the air. A further hole takes 10 s off, and empties the same suit no faster. Upgrades for suit or air don't help |
| **In a room with pressure** | Only the health is lost, and one pip, so that a kit can be put on. No air shoots out there, so the suit doesn't empty. That begins on leaving, and waits again when one comes back. A career that uses no air is no exception: there, too, the game takes the air when the suit is at 0 |
| **What saves you** | **A patch kit.** It closes all holes at once, with a grey patch on both ends, and fills the suit. **In time it keeps what is left of the air.** Once the suit is empty: **first the kit, then air** from the kiosk or a canister, as air first is lost ([why](#2-what-the-game-does-today)). Before that, bought air counts, and goes with the rest. A med kit gives up to 40 s more. **A room with pressure only stops the clock:** it fills up the air only with the upgrade for that, and only once the suit is patched. Who leaves without air chokes on |
| **A team-mate** | can only tow you: to the kiosk, to a kit that lies in the ship, into a room with pressure |
| **Can it be done?** | Alone with a basic suit only if a kit, a closed room or the kiosk is within about 110 m, and the air pushes as well. With all upgrades nearly always. Hence the tow |
| **Network** | `Claim hit` with "hole", then `Wound` with its number. Later `Patched` |
| **You** | A cry, and a small push along the beam: 0.1 m/s\* for each hole, also in Free Play. **The hit feels weak, closer to a gunshot than to a blow** (the owner, 2026-12-25), and the view doesn't shake. In a career also a red flash, and the game's own bars for suit and air run down, with its voice and warnings, and with its own leak at the last pip. **Gasping, choking and the dark of the dying screen begin when they are empty, not with the hole.** The hiss is ours. The hole is there in your own arm or leg when you look (not with gore Off). You can still use your hands and shoot back, but only while you hold the keys: whoever has no air has their hands taken to the neck by the game, tool away |
| **Your visor** | The game shows cracks to anybody whose suit isn't full, and broken glass at 0. **A hole that isn't in the visor leaves it whole** (the owner, 2026-12-25). So after a hole or a lost limb we hold the glass back, with its sounds and the suit's voice about it, until the suit is as full again as it was before (`PlayerDamageFXController` picks what is shown. Of the 22 entries in the player's list, three are the glass: `SuitIntegrityHigh`, `SuitIntegrityLow` and `HelmetShatter`. For 0.3 s after a hit of ours the knocks on the helmet are out too, `ImpactDamageAudio_`, as the 25 health are an impact for the game). Whatever else takes from the suit meanwhile, an impact above all, breaks it at once. Glass that was broken before stays broken. If holding back fails, it shows: harmless. The others see on your helmet what you see: whole after a hole, cracked or open after a knock |
| **The air** | **White air shoots out of the hole, for you as for the others,** also in Free Play and at every gore level: strong at first, weaker all the time, and gone after 15 s\* (5 s in 0.53.0, which the owner found too short). It can be set up to 120 s, but a hole in Free Play closes after 30 s\*, and a dead body blows no longer than it bleeds, 20 s\*. In a room with air there is none, and it begins on leaving. **A suit has one air for all its wounds:** another hole gets what is left, and they end together. A dead body has what its player had, and nobody fills it up again: whoever cuts an empty one much later sees no air. Where the beam came out there is a jet too, with 40%\* of the strength. "Air that leaves through a hole" in "Values" says how thick it is |
| **The air pushes** | **Like a small thruster, the other way than it blows** (the owner, 2026-12-25). Of a hole that is away from whoever shot, 0.7 m/s²\* at first and 4.5 m/s in all. It goes by where the hole points at that moment, as the air does that one sees: an arm that was hit, unless it holds a tool, is held in front of the chest for about 6 s ([player-body](player-body.md)) and turns by some 80 degrees for that (calculated), so meanwhile the push goes another way than the beam. A stump gives 1.2 m/s²\*, along the limb and into the body, 7.7 m/s in all. In all it is always the push times the seconds times 3/7. **The game's own brake waits meanwhile,** as the owner wants the speed to be tunable too (2026-12-26): it slows down whoever hasn't used their thrusters for 3 s, by 1 m/s² until they do 1 m/s, and that is more than a hole pushes. So until 0.53.0 the living ended at 1 m/s, however long it blew. Now the air counts as thrusters, and those 3 s begin when it is gone. Several wounds add up, but never to more than 1.6\*, and one alone is never held back: a suit's thrust is 1.75, so as usual one can always steer against it. The values go up to 10, and from 1.75 on one can't at first, until it has got weaker. Two limits are the game's: nobody goes faster than 20 m/s, and from 8.5 m/s on a knock takes health. A dead body isn't pushed beyond 20 m/s either. It is there for exactly as long as the jets are, and a kit ends both. The living only drift, and nothing turns their view. **A fresh corpse is pushed at the wound,** so it tumbles. Only the PC that moves a body or a player pushes them |
| **Others** | The same air at the hole. Blood in drops, first two per second, after 20 s one every two seconds\*. Hands at the neck as in D8. The figure bends round the hole, and a free hand goes there ([how](player-body.md#a-hole-alive)) |
| **If you die of it** | Case 3, by the shooter. **Also after the kit, as long as there was no air yet.** The end of D8: hands at the neck, then limp. If a hole itself takes the last health: limp at once, the same case |
| **Free Play** | By the crew rule, looks and the push of the air only. Once the air is gone the breath gets short there too, which costs nothing. The hole closes after 30 s\*, and its air ends with it |
| **The game's damage kind** | `Impact_DamageTypeAsset` for the 25 health |
| **From the game** | `sfx_player_suit_sprayed` (10 m) and `sfx_player_suit_sprayed_2D`, `vo_player_grunt_gen_major`, `sfx_hazard_vaporize_scalpel_small` (25 m), `sfx_repair_kit_vending_collect`, `sfx_suit_patch_kit_collect` |
| **Missing** | Sounds 3, 5, 7 and 10. An approved clip "hit by something" for the figure. Until then none plays |

#### The stinger heats a spot and then burns through

The owner, on 25 December 2026: "The stinger is not gonna behave quite as expected, because it's a constant beam. Either it has to be able to cut through the entire body like a blade, or have a heating up phase before punching through, like it does for joints in game. I think the latter is more appropriate both technically and thematically."

**The game does it like this with a joint** (`ScalpelController`, `VaporizationSystem`): each frame with the beam on it adds that frame's time, up to a melting time that depends on the part's mass. Once the beam is off, the time drains away as fast as it came. The glow follows it, from 5% on, and at 100% the part dissolves.

**A player is heated in the same way,** alive or dead:

- **Heat belongs to a spot on a limb,** not to the player. It grows while the beam is within 15 cm\* of the spot and drains as fast when it isn't. A short slip costs twice its length, and a new spot begins cold. A beam that slides along faster than about 0.3 m/s never burns through.
- **After 1 s\* it burns through, once.** The hole, the cry, the damage, the push and a death by the head all come in that moment. That is the "gunshot" for the animation.
- **The spot glows on every PC,** at every gore level, and cools visibly. The shooter's PC times it and says with its beam where the spot is and how hot ([the messages](../network-messages.md)). It also decides the hole, as before.
- **Under the shooter's sight, "OUT OF RANGE" stays away** while their stinger works on somebody, and after a cut with the splitsaw that goes through somebody. The game writes it whenever its own search finds nothing of the ship. Where the cutter does nothing to a player, as with friendly fire off, it still comes. **It also comes when the beam stays and goes right through the hole that it has made, and that is meant:** the beam is on nobody any more, and nothing more happens to them. The sight keeps the game's colour for "nothing to cut".
- **Two shooters don't add up:** each heats a spot of their own.
- **Nothing heats on somebody who can't be hurt:** just back in the game, or with friendly fire off.
- **What is under the crosshair is what gets hot,** on the suit as the shooter sees it, and the beam ends right there ([how](player-body.md#what-is-under-the-crosshair)). The rim of an arm counts as much as its middle.
- **Aimed right through a hole, the beam goes on** to whatever is behind, where the shooter's gore setting shows holes. Without them it stops in the body. The game aims from the eyes and draws the beam from the tool, half a metre to the side, so it is seen beside the hole and not in it. It needs a beam that bends there: not yet.

**How fast one can kill on purpose,** with full health and a victim who holds still:

| | Before | Now |
|---|---|---|
| The head | 0.3 s | **1 s\*** |
| Four holes elsewhere, the fourth kills | 3.3 s | **4 s\*,** and three times the way to a new spot 15 cm further |
| Kept on one spot that isn't the head | 3.3 s, if it wandered | one hole, so [about 45 s](#d3-stinger-anywhere-else) to find a kit and air |

**The one who is hit is warned,** as the owner decided on 25 December 2026: a sizzle that rises, a glow at the edge of the view on the side the beam comes from, and a sign that grows ([how](../blood.md#where-a-stinger-heats-a-suit)). It begins 0.1 to 0.2 s after the beam does, so about 0.8 s are left to get away by moving, turning or putting something in between.

**Measured in the game** on 25 December 2026 (runs 170 and 171, one PC, both players still): half through after 0.53 to 0.54 s, the hole after 1.02 s, and 2.5 s more on the same spot make no second one. The victim's PC warned them 1.00 to 1.01 s before the hole; the network between two real PCs takes its 0.1 to 0.2 s off that. The push gave the living player 10 cm/s, and all of it was left a second later, as they didn't brake: about 10 cm of drift.

**How steady a hand has to be** (this table is worked out with a simple model; what was played stands below it): the shooter follows somebody's trunk for 3 s\*, and the aim wanders around its middle, somewhere else every few tenths of a second\*. How far it wanders for somebody who drifts past, only playing can tell. At 5 m, 10 cm are about 1°. So often it burns through:

| Aim off by about, each way | 5 cm | 8 cm | 10 cm | 12 cm | 15 cm |
|---|---|---|---|---|---|
| **As it was until 0.52.0:** 15 cm is the same spot, and the beam counts within 60% of a limb's thickness | 100% | 69% | 26% | 5% | 0% |
| 25 cm, and 60% | 100% | 93% | 74% | 34% | 5% |
| 25 cm, and 100%: any touch counts | 100% | 100% | 96% | 85% | 53% |
| As it was, but burnt through in 0.5 s | 100% | 98% | 85% | 51% | 14% |

The last row costs the victim most of the time to get away. Since 0.53.0 any touch of the suit counts for the stinger, with 15 cm for the same spot. That isn't in the table. How it goes, the plays of 26 December say.

**Played with somebody who drifts past** (run 173, 25 December 2026, on one PC: 3.5 m away, a path of 5 m, the stinger kept on their chest by its trigger):

| Aim | 0.5 m/s | 1 m/s | 2 m/s |
|---|---|---|---|
| Right on them | 1.00 s | 1.01 s | 1.00 s |
| Off by about 5 cm each way, two tries | 1.00 and 1.00 s | 1.01 and 1.01 s | 1.84 and 1.00 s |
| Off by about 10 cm each way, two tries | 4.60 s, and none in 10 s | 1.14 and 3.13 s | none and none in 2.5 s |

The times are from the first touch to the hole. How fast somebody drifts hardly matters, how steady the aim is does. The one try of 10 s lost its beam after 8 s, probably as the cutter got too hot.

**Played again** on 26 December, with 0.53.0, where any touch of the suit counts (three tries of the same 15 passes):

| Aim | First try | Second try | Third try |
|---|---|---|---|
| Right on them, at 0.5, 1 and 2 m/s | 1.82, 1.93 and 1.63 s | 1.01, 1.01 and 1.00 s | 1.00, 1.01 and 1.00 s |
| Off by about 5 cm | 6 of 6, after 1.2 to 5.4 s | 6 of 6, after 1.0 to 2.1 s | 6 of 6, after 1.0 to 2.0 s |
| Off by about 10 cm | 2 of 6, after 3.6 and 5.8 s | 2 of 6, after 1.5 and 7.7 s | 4 of 6, after 1.9 to 4.8 s |

So no start value changes. An aim that is 10 cm off burnt through at 0.5 and 1 m/s in the third try, both times each, and never at 2 m/s, where the test stops after 2.5 s.

**An arm before the chest takes the beam, and that is meant.** In the first try their left arm hung right at the edge of the aim, so the beam went to and fro between it and the chest, 60 to 75 cm apart on the suit. Each was heated by itself, and the other one cooled meanwhile. Once the beam stayed on the chest, the hole came after 0.7 to 1.0 s.

**What stops an aim that is 10 cm off is the 15 cm that count as the same spot,** not the second and not the cooling. The six passes of 25 December, worked out again from where the beam was in each frame: with 20 cm all six burn through, after 1.1 to 3.1 s. With spots that cool half as fast or slower it gets no better, as old spots then stay warm and take the beam from each other. So if it proves too hard in play, first try 20 cm, and then 100% of the limb's thickness; 1 s can stay. Both are dials of the host.

### D4. Fire

| | |
|---|---|
| **When** | Within about 0.25 m of something burning for 0.1 s (inferred: about 0.2 s in practice). 8 health at once and then every 1.5 s, for 5 s: 32 in all. It kills only if you catch fire again and again, or are weak already |
| **Co-op adds** | A burning player sets others alight by touch (0.2 m), as the game has it for burning things and players. Each PC checks its own player against the others, only with friendly fire on. Whoever has burned can't catch it from a player again before nobody next to them has burned for 3 s\*, or two who hold on to each other would burn without end. The same goes for current. Whoever it came from is named. A burning guest also lights ship parts, which only a burning host does today: the host puts the same hazard on every burning figure. That has nothing to do with friendly fire. **The dead set nothing alight:** the game puts a player out at death (`ElementalPlayerDeathHandlerSystem`), and the hazard on the figure ends with it. Flames on a body are looks |
| **You** | The game's own: flames at hands and head, red flash, shake, cries. **No key puts it out.** It ends by itself, or after 2 to 3 s in coolant |
| **Others** | Flames all over the figure (`FX_Fire_01`), and it beats at them with its hands (a clip to be made, until then `fire`). It is looks only: beating doesn't put them out |
| **What saves you** | Getting away. A team-mate can pull you out with the grapple |
| **Body** | `fire_death` for 3 s\*, then limp and charred. It burns for 5 s\* more and smokes for 20 s\*. **Built, without the clip:** limp at once and charred, and the flames that were around the player go over to the body. After a cut in two only the halves smoke, as the flames are made for one whole body. Whoever looks out of that head has no flames and no smoke starting at their face |
| **From the game** | Others: `sfx_env_hazard_flame_idle` with `_stop` (30 m), `sfx_env_hazard_flame_plume` (20 m). Victim: `sfx_player_death_flame`, as in the game |
| **Missing** | Clip for beating out flames (start, loop, end) |

### D5. Electricity

| | |
|---|---|
| **When** | Within 0.5 to 1 m of a live part for 1 to 2 s: 8 health every 1.5 s until 1 to 3 s after leaving. An arc that hits: 5 and a push, from a reactor up to 12. A generator's breaker handled the wrong way: 50, once (`ElectricProximity_Breaker_DamageAsset`) |
| **Co-op adds** | A live player passes it on to whoever stays within 1 m for 1 to 2 s, the game's number for a live player. A rope or grapple doesn't conduct. Only with friendly fire on. The dead pass nothing on |
| **You** | The game's own: sparks at the hands, blue flash, shake |
| **Others** | Sparks over the whole figure (`FX_Electricity_01`), and it shakes (`electrical` clip) |
| **What saves you** | Getting away. With coolant it ends after 2 to 3 s. A team-mate can pull you out |
| **Body** | `electrical_death` for 2.5 s\*, then limp. For 4 s\* more it has cramps. **Built, without the clip:** forearms, shins or the head, three of them at once while the sparks still run, later two or one, and weaker each time. A cramp pulls a limb for 0.09 s and lets go, once or twice: for that long the joint has a strong spring towards another angle. That works inside the body, so it doesn't drift off by it. Only the PC that moves the body does it, and the others see it in the news of the body, about 12 times a second and so a little softer. The first version gave a limb one push that faded, and in run 260 it looked like somebody who shifts their weight. How it goes now: [how the dead look](#17-how-the-dead-look) |
| **From the game** | Others: `sfx_env_hazard_elec_idle` with `_stop` (30 m), `sfx_env_hazard_elec_arc` (20 m). Victim: `sfx_player_death_electricity` |
| **Missing** | Nothing |

### D6. Cold

| | |
|---|---|
| **When** | Within about 0.5 m of leaking coolant for 1 to 2 s: 8 health every 1.5 s until 5 s after leaving. Fire ends it after 3 to 5 s. An impact while frozen breaks the helmet (D9) instead of taking health |
| **You** | The game's own: frost on the glass, hands stiff for 12 s |
| **Others** | Frost and mist around the figure (`FX_Cryo_01`), arms drawn in (`cryo` clip) |
| **What saves you** | Getting away. Fire. A pull |
| **Body** | **Stiff in the pose of that moment, for good** (the owner, 28 December 2026), also in the next shift. Built, without the shattering that follows here. A blow of 5 m/s\* or more, a blast or a cutter shatters it: all joints torn at once, and `FX_Cryo_Shatter_01` |
| **A frozen body in tow** | is safe up to that speed. It comes apart when you hit something with it |
| **From the game** | Others: `sfx_env_hazard_cryo_idle` with `_stop` (20 m), shattering: `sfx_hazard_vaporize_cryo_large` (20 m). Victim: `sfx_player_death_cryo` |
| **Missing** | Nothing |

### D7. Radiation

| | |
|---|---|
| **When** | In a cloud from a damaged filter (1 m wide, growing to 4 m in 3 minutes, gone after 6): 2 health per second, 4 if the cloud burns. No suit upgrade helps |
| **You** | The game's own: white specks, clicks, the "irradiated" warning |
| **Others** | The game shows nothing on a person. We add a cough now and then (`generic_react`), and below 30 health\* a visor that fogs up from inside |
| **What saves you** | Leaving the cloud. Freezing the cloud. Nothing passes on to others |
| **Body** | The first 4 s\* of `death_asphyxiation`, then limp. Visor fogged. Full: blood on the inside of the glass |
| **From the game** | Victim: `sfx_player_death_radiation`. Others: nothing placed exists that fits |
| **Missing** | A cough, placed: not yet on the sound session's list |

### D8. Out of air

| | |
|---|---|
| **When** | Air at 0 and no pressure around: 2.5 health per second, 40 s from full. With an open hole or stump, or a broken helmet, it is their case and not this one |
| **You** | The game's own: blurred view, hands at the glass, panicked breathing |
| **Others** | Hands at the neck, legs kicking, from the moment the air is gone. This is the sign to help |
| **What saves you** | Air from the kiosk or a canister. A room with pressure stops it at once, but gives air back only with the upgrade for that |
| **A team-mate** | tows you there |
| **Body** | The end of `death_asphyxiation` for 4 s\*, then limp. Whole |
| **From the game** | Victim: `sfx_player_death_oxygen`. Others: `vo_player_exertion_breath_panic_os` is flat, so only over the radio |
| **Missing** | Clip for choking while alive (a loop). `death_asphyxiation` lasts 18 s and has a usable middle |

### D9. Broken helmet and leaking suit

| | |
|---|---|
| **When** | Impacts take pips. At 1: the game's leak. At 0: glass breaks, the air is gone, then D8. The hit costs health too, so less than 40 s are left: 28 s after one hit at 15 m/s, 22 s after one at 20, 34 s after two at 8.5. Also an impact while frozen: that one costs no health and leaves the full 40 s |
| **You** | The game's own cracks, warnings and voice |
| **Others** | The cracks are on the helmet: none, small (not full), large (1 pip), glass gone (0). A jet of vapour at the helmet while it leaks |
| **What saves you** | A patch kit, then air, in that order. As D3, and by the [same steps of the game](#how-the-air-is-made-to-go) |
| **Body** | As D8, with an open helmet. The head inside gets frost |
| **The report** | The game itself changes "out of air" to "helmet broken" when the suit is that low. We follow its choice: case 9 |
| **From the game** | Breaking: `sfx_hazard_vaporize_glass_medium` (25 m). Leak: `sfx_player_suit_sprayed` (10 m). Victim: `sfx_helmet_shatter`, `sfx_player_death_HelmetShattered` |
| **Missing** | Nothing |

### D10. Explosion

The damage is the same everywhere within the radius. Walls don't help. That is the game's rule.

| Kind (settings) | Health | within | Push | within | Also |
|---|---|---|---|---|---|
| Thrusters and their fuel lines (`FuelX_*`) | 50 | 4 m | 4 | 4 m | fire (the medium one) |
| Demolition charge (`DemoCharge_*`) | 60 | 4 to 0.25 m | **500** | 5 m | fire |
| Fuel tanks, gas (`Fire_*`) | 20 | 2 m | 0.5 to 15 | 0.5 to 20 m | fire |
| Coolant (`Coolant_*`) | 20 | 4 m | 1.25 | 15 m | cold |
| Electric (`Elec_*`) | 20 | 2 m | 0.5 to 10 | 0.5 to 50 m | current |

**Only the demolition charge throws anybody:** the push is an impulse on 50 kg, so 500 are at most 10 m/s, and all others less than 0.4.

| | |
|---|---|
| **When** | The host's `Blast`. You are hurt when you see it. Fire, cold or current go on as D4 to D6. Today a guest gets only the damage; in 0.19.0 `Blast` carries the rest too ([what comes from there](#from-the-first-authors-0190)) |
| **Co-op adds** | The name of who set it off. Whoever is thrown against a wall by it died of the explosion, not of the wall: our report says so, where the game would say "impact" |
| **You** | The game's own: flash, shake, cry |
| **Others** | The figure jerks (`generic_react`), bits of suit fly, and it goes where the push sends it. **Against a wall it throws off debris and blood,** as the owner decided. For that the limits are lower after a blast than in D13: debris from 3 m/s\*, blood from 5\* |
| **Body** | Charred, limp at once. **We push every limb by itself,** as the game's own pushes are too weak to be seen: 4 m/s\* at the middle, 10\* from a demolition charge, down to nothing at twice\* the radius. **Built.** The game lets somebody die a few frames after the blast, so our code remembers each one for 8 frames and throws the new body with the strongest. What the game's own push has given the player counts, so nobody is thrown twice. Each PC throws the pieces that it moves, and a guest hears of the blast from the host. **Not built:** the torn limbs that follow here. Within half\* the radius of a blast of 50\* or more: one to three\* limbs torn off, chosen by the seed, those nearest to the blast first |
| **Survivable** | Mostly. A demolition charge at arm's length can kill from full health: 60, then 32 from its fire, then the wall |
| **A survivor can lose a limb** | Within half\* the radius of a blast of 50\* or more, so at most 2 m from a thruster or a demolition charge: one chance in two\* for one limb, off at the elbow or knee nearest to the blast. Then it goes on as [D20](#d20-limb-off), but the death keeps the blast's name. With the blast's own damage and its fire that takes 3 to 4 s, so hardly anybody lives through it. Who gets away from the fire at once has 6 to 8 |
| **From the game** | The blast's own sound and effect as today. Victim: `sfx_player_death_explosion` |
| **Missing** | Sounds 4, 7, 8 and 10 |

### D11. Reactor

| | |
|---|---|
| **When** | 100 health within 10 m. Its push (within 20 m) is too weak to throw anybody |
| **Body** | **Since 28 December 2026 a burnt body, as after any other blast** (the owner). What was built before, and is off by its dial: within 5 m\* **gone.** A cloud of soot and at most six\* burning bits of suit, which are shown at every gore level. From 5 to 10 m: charred, four to six\* limbs torn off, pushed at 8 m/s\*. **Built, without the torn limbs:** the PC of whoever dies says with the death that nothing is left (`Fate.Gone`), and every PC takes the body away and shows the soot. The dead look on from where their eyes were. Only whoever dies of it is gone: a body that lay there is thrown |
| **Others** | See the flash of the reactor, and afterwards what is left |
| **The report** | On the host the game has its own text about the meltdown, without a sound: we add `sfx_player_death_explosion`. A guest's game doesn't know that it was a reactor and shows the ordinary explosion, with its sound: there we put our text |
| **Named** | Who cut or handled the reactor in the 10 s\* before it began to melt down. That is about 50 s before the blast, so the host has to note the name then |

Everything else as D10.

### D12. Decompression

| | |
|---|---|
| **When** | The air itself does no harm. It pulls: inside the room up to 40 m/s² towards the hole for about 6 s, outside up to 16 away from it. You die of what you hit |
| **Our name for it** | An impact within 3 s\* of being pulled counts as decompression, not as impact |
| **You** | Pulled off your feet. Holding on helps as far as the game lets it |
| **Others** | The figure flies to the hole, arms and legs trailing, in a cloud of white frost: the air freezes as it leaves. Then the hit |
| **Body** | **Frozen stiff in the pose of that moment,** as after [the cold](#d6-cold): frost and a loose joint don't go together (the owner, 28 December 2026). No joint breaks. The helmet is open. Bodies in the room are pulled along as people are: our code pushes them, in the physics step. The game pushes the player once per drawn frame, so its own pull is stronger on a fast PC |
| **Survivable** | Mostly: the hardest hit takes 46 health and a basic suit's last pip. Then D9 starts. The usual death here is "helmet broken", which is right |
| **From the game** | `sfx_decomp_stage_1`, `_2`, `_3` as today, the rest as D13 |
| **To try first** | Whether the air pulls a guest at all. The mod sets a guest's room to empty when the host says "hole", and an empty room doesn't pull |

### D13. Impact

| Speed, against more than 100 kg | Health | Pips |
|---|---|---|
| below 8.5 m/s | 0 | 0 |
| 8.5 | 7 | 2 |
| 10 | 12 | 2 |
| 15 | 30 | 4: a basic suit is empty |
| 20 and more | 46 | 5 |

Against 7.5 to 100 kg nothing happens below 10 m/s, and from there on the same. Against less than 7.5 kg nothing at all.

| | |
|---|---|
| **When** | As above. Flying into something and being hit by it count the same, and a scrape counts in full. No pause between two hits, and the game takes the full speed for each thing that one touches: a corner between two parts costs double. |
| **Co-op adds** | The name of who threw you, or threw the part. Players bounce off each other as today (`Bumping.cs`), which hurts nobody |
| **You** | The game's own, unchanged |
| **Others** | The owner's decision: **debris and blood.** From 6 m/s\* on bits of the suit, from 10 m/s\* or 12 health\* blood, and a stain where it hit. After a blast, a throw or a push both start earlier (D10). How much goes by the speed: up to 36 bits and 45 globules at 20 m/s, and [the body bends](player-body.md#a-blow) by the same strength. It goes by speed, so Free Play has it too. If a pip is lost, the cracks of D9. The victim's PC tells the others with `Hurt`, also when nobody dies |
| **Body** | Limp at once, one to three\* broken joints, those nearest to the hit: one from 8.5 m/s, two from 13, three from 18. The place is the one where they were touched, as their body saw it then, since they have moved on by the time the game lets them die. **Where to a joint bends comes from the blow** (`Fates.Gives`): one right at a joint takes the joint along, so a knee that is hit from the front bends the wrong way; one further out takes the limb along. 20° past what the joint can do at 8.5 m/s, 4° more for each m/s, at most 70° |
| **Survivable** | The hit itself always, from full health. Three hits at full speed kill. **But one at 15 m/s empties a basic suit,** and outside that is death by D9 in 28 s without help |
| **A body as the missile** | A thrown body hits once, however many of its limbs touch somebody: after one that hurt, the others don't count for half a second (`BodyMissile.cs`). Before that each limb was a hit of its own, as the game counts each thing one touches: in a guest's log one body took 88 health at 16.4 m/s instead of 34. **Each limb weighs what it weighs,** 4 to 30 kg, on every PC, as limbs are given a speed and aren't moved by hand. So a body hurts from 10 m/s, and never with an arm alone. **Open:** whether it should hit with all of its 112 kg, as this row wanted it at first. Then it would hurt from 8.5 m/s, and an arm as much as the chest. Seen in run 132 on 27 December: one body touched the player four times and was one hit, at 14.5 m/s with its head |
| **From the game** | Others: `sfx_dirtyAir_impact_s_body` and `_m_body`, `_s_visor` and `_m_visor`, `sfx_phys_obj_helmet_impact` (all 40 m). Victim: `sfx_player_death_impact` |
| **Missing** | Sounds 1, 7 and 8 |

**What the bug hunt found about impacts** ([its point 6](bug-hunt.md#6-knocks-wear-things-down-on-a-guests-pc-only)): on a guest's PC, knocks wear down things that are made of several parts, though the mod means to stop that. After enough of them such a thing is gone, on that PC only. For this case it means:

- **What a knock costs a player stays as in the table,** on every PC. It goes straight to health and pips. The mod's patch sits on the wear of *things*, and a player has none.
- **But what hits you has to be there.** Where it is gone, that guest flies through it unhurt, and the others see them do so. Nothing of it can crush them either (D14). So it has to be mended before step B8c. The repair is small and stands in the bug hunt.
- **"Impacts count once"** in the [netcode design](netcode-design.md#impacts-count-once) (N4) comes before that step too, and has the same rule as this page: what hurts a player is worked out on their own PC.
- **A reactor wears down the same way** on a guest's PC. Its blast stays the host's, so D11 doesn't change.
- **Loose parts have to stay parts that are moved by their speed,** as today and as the netcode design demands. The game counts anything moved by hand as 50 tonnes, and then a small box would hurt like a wall.

### D14. Crushed

| | |
|---|---|
| **When** | Two different things, each over 100 kg, both moving towards you, at least 90° apart, both within 1 m: dead at once. Each is judged alone and must be fast enough, against the world and not against you: 5 m/s at 100 kg, 0.75 m/s from 750 kg, and evenly less in between. What the game moves by itself counts as 750 kg, and any speed is enough. **A still wall never counts:** against one, it is an impact |
| **You** | The game's own warning from 3 m: sound, markers on both things, hands up |
| **Others** | See a limp body come out when the parts move apart |
| **Body** | **Limp, and in its own shape** (the owner, 28 December 2026). What is hard on the suit is pressed in [on both sides](#17-how-the-dead-look), and the limb that was met gives way as after a blow. Full: blood to the sides, stains on both parts |
| **How hard** | By the push between the two: `mA * mB / (mA + mB) * (vA + vB)`, of each speed only what goes towards you. 500 kg m/s, the least with which the game kills anybody, is light, and from there it grows evenly up to hard, at 20 times that (`deaths.crushHard`). Nothing is harder than hard |
| **Named** | Who last had one of the two |
| **Survivable** | No, but the warning gives time |
| **From the game** | Victim: `sfx_player_death_crushed`. Others: `sfx_dirtyAir_impact_m_body`, `sfx_hazard_vaporize_glass_medium` |
| **Missing** | Sounds 2 and 7 |

**What that is in play** (`Might.cs`, [test group `might`](../../test/MightTests.cs)). The game kills or doesn't, and has no number for how hard it was. It never looks at the two together, so the least push that kills isn't the same for all weights: 500 kg m/s at 100 kg, 1220 at 425 kg, 560 at 750 kg, and more and more above that.

| What crushes somebody | Push in kg m/s | How hard |
|---|---|---|
| Two parts that were each pushed once with the grapple, whatever they weigh | 1500 | 11% |
| A wall panel that is blown off at 8 m/s, against a drifting piece of 10 t | 3400 | 30% |
| Two parts of 1.2 t on one tether, 10 m apart | 4900 | 46% |
| Two parts of 2 t, the same | 5900 | 57% |
| Two pieces of 5 t, the same | 7100 | 70% |
| Two pieces of 5 t, 20 m apart, or any two of more than 14 t | 10 000 and more | 100% |

The weights are the game's own. The speeds on a tether are worked out with the game's formulas for its rope, and not measured. Small parts all lie in the lowest eighth: that is the price of an even scale. With 10 times instead of 20, nearly everything on a tether would be at the hardest, and with 30 only pieces of the hull.

### D15. Furnace

| | |
|---|---|
| **When** | Touching the kill box in front of the furnace: dead at once. It pulls gently: 1 m/s² from about 13 m away, only until one drifts at 0.6 m/s. A suit's thrust is 1.75, so one can get out up to the last moment. One dies there by speed, or by being thrown |
| **What saves you** | Thrust away, or a pull |
| **You** | The game's own death, and 10 wear on every tool instead of 5 |
| **Others** | The figure catches fire at the edge, flies on into the glow for 1.5 s\*, and burns up. A puff of ash |
| **Body** | **Gone.** It isn't one of the eight |
| **A body in there** | **It goes in like salvage, and burns up within 1.5 s\*,** sooner when it is thrown in: every limb and every loose piece, also after its owner is back. The game's pull and its kill box leave limp bodies out, so our code takes the places, ways and strengths of the game's volumes and pulls each limb by them. The game brings parts to 0.6 m/s too, the same as players. How much stronger bodies are pulled is a value\* |
| **Worth** | **$5\* for the whole team, once for each body** (the owner, 2026-12-25): when more than half of its weight is in there, in all pieces together, at any time in the shift. Whoever went in alive counts the same. Then the game's notice for salvage with its sound: "REMAINS OF SAM", 5. The shift breakdown has a line for them. Before that, and for a single limb, only the fire and the sound for scrap. Nothing more is paid once the last screen has worked out the pay, nor when the host's PC has no body of them: with `OwnBody` off there, or when more than eight lie around. The others then read the notice all the same |
| **Career, Free Play** | In Free Play no pull and no harm for the living. Bodies burn there too, and nothing is paid |
| **From the game** | `@FX_Vaporization_Furnace` at every limb, `sfx_vfx_salvage_processedBad`, and `…processedGood` when it pays (200 m). Victim: `sfx_player_death_furnace` |
| **Missing** | Nothing |

### D16. Processor

| | |
|---|---|
| **When** | As D15. Its pull is stronger than a suit's thrust from about 17 m on (3 m/s², then 6): alone one doesn't get out by thrust. But it only brings one to 0.6 m/s, so the way in takes about 25 s. **Time enough for a grapple, or for a team-mate's rope** |
| **You** | The game's own, with its purple flash |
| **Others** | **The figure is taken apart like salvage:** at the edge the limbs come off at the joints, one after another within 1 s\*, and each goes in with a small flash. Then the processor's own big flash. The notice gives the value as the game's report does: $8.14. The money isn't paid |
| **Body** | **Gone.** Full: red mist for 2 s\*. The limbs come off at every gore level. Until B10 brings the torn pieces, the figure goes in whole |
| **A body in there** | Pulled in and taken as by the furnace, within 1 s\*. **For now each piece goes whole,** in the same flash as in the furnace, with the processor's own sound, and its light as for a part that it takes well. (This page said green. We make the game's own three calls for that, and in the pictures of 26 December the light is blue. Which colour the game has set there isn't looked up.) More than half of somebody: the notice "REMAINS OF SAM: PROCESSED", 8.14. Nothing is paid. In Free Play no notice |
| **From the game** | `@FX_Processor_Flash_Bad`, `@FX_Processor_Electric`, `sfx_vfx_salvage_processedBad` (200 m). Victim: `sfx_player_death_processed` |
| **Missing** | Sounds 4 and 10, for the limbs |

### D17. Barge

It doesn't hurt, pull or count a person. Nor does it a body: that lies there, can be fetched again, and is still one of the eight. No salvage, no message. A living player on the barge is hurt only by what lands on them (D13, D14).

### D18. Out of bounds

| | |
|---|---|
| **When** | More than 55 m from the bay: a countdown of 10 s, then dead. The warning starts at 40 m |
| **You** | The game's own |
| **Others** | The suit is switched off: its lamp goes out, the figure goes limp |
| **Body** | Limp, whole, drifts away. After 30 s outside it is gone and off the list of eight: that is what the game does with parts out there. If it comes back before, or somebody fetches it, it stays |
| **What saves you** | Coming back inside within the 10 s. A team-mate's rope |
| **Free Play** | The game's own: black, back at the start |
| **From the game** | Victim: `sfx_player_death_OutOfBounds`. Not `sfx_player_suit_shutdown`: it never ends by itself |
| **Missing** | Nothing |

### D19. Own cutter overheats

| | |
|---|---|
| **When** | The tool overheats: 20 health at once, and you catch fire (32 more) |
| **Others** | A burst of sparks at the tool, then D4 |
| **Body** | As D4 |
| **The report** | The game has its own texts for this, without a sound. We add `sfx_player_death_flame` |
| **Named** | Nobody |
| **From the game** | `sfx_env_hazard_elec_emission` (20 m) for the others |

### D20. Limb off

The owner's answer 8: "You die quickly with no limb, and can't use tools if it's your tool arm. Anything past the shoulder or hip kills."

| | |
|---|---|
| **When** | The splitsaw's sweep goes through an arm or a leg farther out than the lines of [D1](#d1-splitsaw): 8 cm\* from the shoulder joint, 10 cm\* from the hip joint. That leaves 24 of the upper arm's 32 cm and 33 of the thigh's 43, and everything beyond. A hand or a foot counts as its limb. Or a blast tears it off ([D10](#d10-explosion)) |
| **One sweep, several limbs** | Each comes off when the beam has left it. Both legs in one sweep are two limbs. **If the beam then reaches the trunk, it is D1:** the arm goes first, and a moment later the player is dead |
| **Along the limb** | The arm of a living player isn't split lengthways. It is cut across, at the place nearest to the body that the beam reached, at most 45°\* slanted. A dead one is split as the beam went |
| **What it costs** | **The suit empties** as in [D3](#d3-stinger-anywhere-else), in 15 s\* ([how](#how-the-air-is-made-to-go)). **The stump bleeds 4 health per second\* from the first moment,** in a room with pressure as well. Once the air is gone the game's 2.5 come on top |
| **What saves you** | **A patch kit.** It ends the bleeding, closes all stumps and holes, and fills the suit. If the air was gone by then, the choking has to end as well: air from the kiosk or a canister. A room with pressure only stops it for as long as one stays, as with [D3](#d3-stinger-anywhere-else). A med kit buys time and stops the bleeding |
| **After that** | You go on without the limb, with the health that is left, **until you die or the shift ends.** A patched stump costs nothing more |
| **Network** | `Claim hit` with "limb" and the plane. The host sends `Wound` with it, and a number for the loose limb. Later `Patched` |
| **The game's damage kind** | For the bleeding the one of suffocation, a little in every run of the system as the game does it: no jolt and no cry each time. The report says case 20 |
| **From the game** | As D1, and `vo_player_grunt_gen_major` |
| **Missing** | Sounds 3, 4, 5, 6, 7 and 10 |

**How long you have,** from full health:

| | No pressure around | In a room with pressure |
|---|---|---|
| A stinger hole, to compare | 45 s | no end |
| **One limb** | **21 s** | **25 s** |
| One limb, and a stinger hole before it | 17 s | 19 s |
| Two limbs | 12.5 s | 12.5 s |
| Three limbs | 8 s | 8 s |

With 15 s\* of air. Two stumps kill before that is gone. In 21 s one gets at most 53 m far with a basic suit and 180 with all upgrades, and the kiosk is up to about 107 m away. So outside, alone and without a kit nearby, a lost limb is mostly the end. That is the "quickly". A team-mate with a grapple changes it.

**What you can still do**

| Lost | Gone | Still there |
|---|---|---|
| **Right arm** (the tool arm) | every tool and the scanner. What is in the hand is put away: the beam and the grapple's line end. Your placed charges can't be set off by you any more | tethers and charges stay where they are. The left hand holds on, grabs, throws and pushes. **It also presses the buttons, uses the kiosk and takes kits:** the game lets it do so only when the right hand is busy, so our code has to choose it |
| **Left arm** | grabbing with the left hand | all tools. The right hand grabs, and puts the tool away for it as always |
| **Both arms** | tools, grabbing, buttons, kits and canisters in the ship | thrust, **and the kiosk:** it opens without a hand, and everything in it can be bought. Whoever gets there in time lives. A kit that lies in the ship can't be taken |
| **One leg or both** | nothing. The game steers by thrust and hands | everything. Our own clips leave the missing leg out, and pushing off a wall uses the other one |

- **Blocking the tools** takes three things, as a tool that is put away is still the current one, and draws itself again when its key for firing, placing or setting off is pressed:
  1. The current tool is put away **and set to none.** That matters for the scanner most: while it is current, the game lets no hand grab, so the left hand would be dead too.
  2. `EquipmentController.EquipEquipment` and the tools' own ways to draw themselves are refused (`EquipCutter`, `EquipGun`, `EquipScanner`, `EquipDemoCharge`).
  3. The keys for choosing, firing, placing and setting off are blocked with the game's `ActionBlockerService`. It doesn't remember who blocked a key, and lets all go when a level is left. So our code looks now and then whether its blocks still stand, and lifts only its own. Whoever presses such a key reads "TOOL ARM LOST".
- **Blocking a hand:** each hand has its own key in `HandGrab.UpdateGrab`. The hand that is gone is refused there, left or right.
- **Pressing with the left hand:** `GrabController.StartInteractGrab` takes the left one only while the right one holds something. We change that choice: right arm gone means left hand. If the left hand holds something, it lets go of it first.
- **The kiosk stays open** when an arm is lost in front of it, and also when the last hand goes.
- **A second limb** is the same again: suit to 0, a new stump that bleeds. Further up on the same limb too. Each stump counts once.
- **A hole in the lost limb** goes with it.
- **Burning, live or frozen** when it happens: that goes on, and the limb takes the look along. A frozen one stays stiff.
- **The limb is back** with a new spare, and for everybody when the shift ends. Who wants the arm sooner buys [a new one from the kiosk](replacement-limb.md), for $100,000\*.

**What you see.** A jolt, a cry, a red flash, and the game's bars for suit and air running down. The arms one sees of oneself are the game's: one mesh on the same bones. They are cut with the same plane, so the stump is there whenever the game shows that arm. A lost leg is missing when you look down. **The limb is gone from your own view at every gore level.** With Reduced your stump is plain and dark, with Off it is closed with cloth.

**What the others see.** The beam, the glowing edge, the limb drifting off at 0.5 m/s\* and turning. A white jet of air for 15 s\*, which pushes them away from it ([D3](#d3-stinger-anywhere-else)). With gore on Full blood in beats, about one per second\*, each weaker than the last. The figure holds the stump with its other hand, at every level ([how](player-body.md#a-stump-held-by-the-code-alone)). After the kit a grey cap, and it works on with one arm.

**The loose limb**

- It is **not a body** and not one of the eight. It is a numbered piece like those of a body, and counts for the 100. It is there on every PC, whatever the gore level.
- At most 8\* limbs of the living are kept. Then the oldest goes, never one that somebody holds.
- **When its owner dies in the same life, it belongs to that body** and leaves with it. If there is no body (furnace), it stays by itself. So does a limb from an earlier life or an earlier shift: that body has both arms of its own.
- It can be held, grappled, thrown, burnt, frozen and cut like a piece of a body. Furnace and processor take it. It counts for the half of its owner's body that is worth something ([D15](#d15-furnace)), also when it went in while they were still alive, and by itself it is never enough.
- In the next shift it is still there, as [the bodies](#the-next-shift-on-the-same-ship) are.

**If you die of it.** Case 20 while a stump is open, or patched and without air since. Named and billed: who took the limb. The body simply lacks it.

**Free Play.** The owner's answer 11: the limb comes off, the tools are gone if it was the right arm, and after 15 s\* comes the short death. Kits do nothing there, as the player is invulnerable and the suit always full, so nobody can be saved. Our code counts the seconds, and a second limb doesn't start them again. All of it only with "Cutters kill in Free Play" on.

## 7. Rules between the cases

### Several causes at once

1. **All of them hurt.** What takes the last health names the death. Only choking and bleeding are named after the wound they come from (3).
2. **In the same frame** the order is: splitsaw, stinger in the head, then the game's own order: furnace, processor, explosion, crushed, helmet, impact, out of bounds, current, fire, cold, radiation, out of air.
3. **A chain is named after its first link.** A blast throws you against a wall: explosion (impact within 10 s\* of it). A blast opens the hull and the air pulls you into something: explosion too. Air pulled you, and you hit something within 3 s\*: decompression. A blast takes a limb off and the player bleeds to death: explosion.
   **Bleeding or out of air:** with a stump that is open, or that was patched and there was no air since, case 20. Otherwise the same with a stinger hole: case 3. Otherwise with a broken helmet: case 9. Otherwise case 8.
4. **The name goes with that cause,** by the table in [section 3](#who-is-named). Ana's hole empties Sam's suit, and Ben throws Sam just before the end: it stays Ana's hole.

   **With several wounds** the kind comes first and the age second: a stump before a hole, and of two alike the one that was open first. What went with a limb that was [replaced at the kiosk](replacement-limb.md) comes after everything else. Four examples:

   | What happened | Named |
   |---|---|
   | Ana's hole, then Ben takes an arm off. Sam bleeds to death | Ben: the stump |
   | Ana takes one arm off, Ben the other | Ana: the first stump |
   | The same, but the arm that Ana took is bought anew | Ben: only his stump is still open |
   | Three holes by Ana, then one by Ben that takes the last health at once | Ben: his hit killed, nobody had to choke (1) |

5. **Two deaths of one player at the same time,** as when the host announces a splitsaw's cut while the victim's PC has just died in the furnace. The body follows the host's first `Killed`. Bill, life and report follow what the victim's PC did first, and it tells the others. Every `Killed` carries the number of the player's life, so a second one for the same life corrects the bill and never adds to it.
6. **A cutter's hit on somebody who has just died** becomes a hit on the body. Somebody who bleeds or chokes is alive, and can be killed by anything else: then that names the death.
7. **Looks add up.** Frozen, holed and charred go along to every piece. A living player can only be one of burning, live and frozen: the game ends one when the next begins.

### How near death is

One value for the player's own screen and voice: `Dying.Now`, filled in every frame before anything is drawn or played. It only looks, and changes nothing.

| | In a career | In Free Play |
|---|---|---|
| `Near`, 0 to 1 | the health that is gone | the part of the 15 s\* since the first lost limb that is over. A hole alone: 0, as it doesn't kill there |
| `Of` | what takes the most right now: `Air` or `Blood`. `Health`: some is gone, but nothing takes more. Otherwise `Nothing` | `Blood` after a lost limb, otherwise `Nothing` |
| `Left`, seconds | the health that is left, by what goes each second, and with a stump also by the choking that comes once the suit is empty. Infinite when nothing goes | what is left of the 15 s |
| `Breathless`, 0 to 1 | the game's own panic, which also blurs the view | ours, at the same pace: 4 s until 1 with an open wound, an empty suit and no air around |
| `Dead` | from the death until the next life. Only then is `Near` 1 | the same, in the short death |

### How the air is made to go

For a hole ([D3](#d3-stinger-anywhere-else)) and a stump ([D20](#d20-limb-off)). Checked in the game's code after the [bug hunt](bug-hunt.md#11-the-splitsaws-suit-leak-does-nothing) had found that **the mod's leak of today does nothing.** That is true, for two reasons:

- **The game works out from the pips alone whether a suit leaks, in every run.** With 2 pips or more it takes any leak away. With fewer it writes its own rate over ours.
- **The rate is added to the air,** and ours is +6. The game's own are below zero, -5 at 1 pip. So for a moment the player even gains air.

**So we leave the leak alone and take the suit down ourselves,** and with it the air, as fast as it shoots out ([`src/Core/TornSuit.cs`](../../src/Core/TornSuit.cs), [`src/Damage/OwnWounds.cs`](../../src/Damage/OwnWounds.cs)):

| | Who | What |
|---|---|---|
| 1 | our code, on the victim's PC, in every frame with an open wound and no pressure around | works out how much of the 15 s\* is left, for the jets too, and sets the suit's pips and its air to that share of what was there. **One pip is gone at once,** as the kiosk sells a kit only to a suit that isn't full. The last one stays until the end |
| 2 | the game | shows both going down, with its warnings, and at the last pip its own leak |
| 3 | the game, once there are no pips | the suit counts as empty (`SuitEmpty`), and without pressure around the air **is set to 0** in every run, also what has been bought |
| 4 | the game | no air: 2.5 health per second, and the choking |

- **Straight into the game's numbers, and not as damage.** The game compares them with those of the last frame, so all its displays follow. As damage each pip would be a knock on the helmet, with its sound and the hand that goes up.
- **All wounds have one air.** A second hole empties the suit no faster.
- **The setting can change on the way:** then what is left goes at the new pace. A suit that is empty stays empty.
- **Nobody breathes longer for a hole.** With little air, or with a very long time in "A torn suit leaks air for", the air ends as it would without one, and before the jets.
- **Air that comes on the way** counts from then on, and goes with the rest.
- **The other PCs aren't told.** Each counts the jets of everybody it sees by the same rule and the host's setting.
- **A suit that was empty before the wound still blows air for the whole time.** The other PCs don't know that it was empty, and Free Play needs it like that. In a career it looks odd, but whoever has an empty suit is choking already.
- **In thin air** (a pressure below 0.5) the suit empties, but the game takes no health until the air around is really gone.
- **A career without loss of air** (the game's own setting) doesn't save anybody from a torn suit. The game alone does the same when there are no pips left.

**It lasts until something fills the suit.** Nothing gives pips back by itself. A kit does, bought or found, and so does a new life. Buying an upgrade for more pips fills the suit too, and counts as a kit. So the victim's PC sends `Patched` when the suit goes up while a wound is open.

In Free Play none of this runs: the game leaves out a player who is invulnerable. There our code counts the seconds itself.

### A dead body is hit again

It costs nobody anything and makes no notice. The body carries on collecting:

| What | Then |
|---|---|
| Splitsaw, by the shooter's PC as with the living | cut again, wherever it goes through, also at the hand. At most 3\* cuts per body, limbs lost in life not counted |
| Stinger, the same | another hole, at most 6\* with those from its lifetime |
| Fire within 0.3 m\* for 2 s\* | burns for 5 s\*, charred. It sets nothing alight |
| Live part | twitches while it is near |
| Coolant for 3 s\* | stiff for good |
| Blast | pushed limb by limb. Within half\* the radius of one of 50\* or more: limbs off |
| Decompression | pulled like a person |
| Blow while stiff | shatters |
| Two heavy things from both sides | nothing yet |
| Furnace, processor | gone |
| More than 55 m out for 30 s | gone |

After a limit is reached, hits leave sparks and a dark spot.

**Who looks:** for cutters the shooter's PC. For everything else the PC that moves the body:

- **Blows** come from the physics engine by themselves, so none is missed.
- **Kill boxes and crushing** are checked in every physics step, but only for bodies that move and are within 10 m\* of a machine or touch something heavy.
- **Fire, current, cold** are checked five times a second\*, only for bodies that move or have a hazard within 5 m\*.
- A body at rest in a quiet place costs nothing.

### When the host changes something meanwhile

The host can switch a crew rule or turn a dial while somebody bleeds, dies or lies there. The dev menu's page has the whole list. For wounds and bodies it means:

- **A rule that is switched off counts for new hits only.** With "Friendly fire" or "Cutters kill in Free Play" off, an open wound goes on to its end: bleeding, kit, name and bill, and in Free Play the 15 s. Otherwise somebody there would be left without an arm for good, as kits do nothing.
- **A clock keeps when it began,** and compares that with the dial. It never keeps an end that was worked out before. If the 15 s become 5 while somebody is at 8, they die at once.
- **What a hole costs** is taken when it is made. A change counts for the next one. How fast a stump bleeds changes at once.
- **How long a figure acts** is read when the host's `Killed` comes in, not when the death is shown. The host's messages come in order, so all PCs read the same.
- **A body's stiffness is worked out from the state of each joint,** never just written: broken none, moved by another PC off, frozen none, as a second joint holds it. Otherwise turning it mends every broken neck.
- **Who had a part last, and who cut it,** is remembered for as long as the dial can go (60 s), not only for the 10 s\* that count now.

### Held, grappled and tethered

- **The victim held something:** the game lets go. The part goes back to the host with its speed. Placed tethers stay.
- **The victim hung on somebody's grapple:** the hook stays. It moves to the piece that has the bone nearest to it.
- **A tether was fixed to the victim:** the same.
- **A body is cut while somebody holds it:** the hand keeps the piece with the bone it holds. If that bone itself is cut, the larger part of it.
- **Two players hold the two ends of a body:** once it is cut, each piece belongs to who holds it.
- **A living player loses the arm that somebody holds or has on a grapple:** hand or hook stays on the limb, and the player is free.
- **A living player loses the arm that holds a part:** that hand lets go. The other hand keeps its part.
- **A cut goes on.** Whatever stands behind the victim is cut too, as the game's saw cuts all it meets. The rope between two players isn't.

### The eight bodies

- **One death is one body,** however many pieces it is in. When the ninth comes, the oldest goes with all its pieces, unless somebody holds one of them **or its player isn't back yet:** the dead see through its head until their report. Then the next oldest.
- If none of the eight may go, there are nine for a while.
- **The host can set another number,** from 4 to 12. Not fewer than 4: all four can die together.
- **How it goes:** once nobody looks at it, or after 5 s\* at the latest, as a small puff of mist.
- **Pieces:** at most 100\* in all, which is more than eight shattered bodies have (11 each). Only bodies that are cut again and again get there. Then the smallest pieces of the oldest body go first, never one that is held, and never the piece with the chest.
- Furnace, processor, a reactor from close by and out of bounds take a body off the list.
- **Loose limbs of the living** aren't bodies: at most 8\*, by [their own rule](#d20-limb-off).
- **They stay for the next shift on the same ship** ([how](#the-next-shift-on-the-same-ship)), and still count there. They leave with the ship.

### Blood

Only with gore on Full. Each PC makes its own from the seed. Nothing of it is sent.

| | In air | In vacuum |
|---|---|---|
| **Globules** | stay round and dark, slow down, drift | swell within half a second, then freeze: smaller, dull, light |
| **When they touch something** | stick as a stain | bounce off as beads |
| **Mist** | faint | strong: what boils off |

In a leaking room they go with the air. Which of the two it is, is asked once per burst, from the room the wound is in.

### Limits

| | At most | Then |
|---|---|---|
| Globules alive | 240\* | the oldest go |
| Per event | splitsaw 60, head 40, torn limb 25, crushed 60, impact 3 to 45, hole 12 and then drops, open stump 25 and then 6 per beat\* | |
| Loose limbs of the living | 8\* | the oldest goes, never one that is held |
| Life of a globule | 20 s\* | shrinks away |
| Stains | 40\*, at most 8 per event | the oldest fades |
| Clouds of mist | 6\* | no new one |
| Debris and glass | 60 bits\* | the oldest go |
| `Hurt` | 4 per second and player\* | only the strongest of that quarter second. What stops somebody who was just pushed, and a blow much harder than the last one, don't wait |
| Bodies burning or smoking | 3\* | the oldest stops |

### Cost

The aim: at most 1.5 ms per frame more with eight bodies in view, and never one frame that is noticeably long.

| | Cost | From |
|---|---|---|
| Four living figures on bones | 0.5 ms | rig, in the game |
| A body that moves | 0.13 ms for one more figure on bones. Its 11 joints come on top | the same. The joints aren't measured |
| **A body at rest** | almost nothing: its skin is baked once into a plain mesh, and goes back to bones when it wakes | ours |
| A hole | about 40 ms on the second thread, weights included (two took 73 to 90). In one's own leg 16 ms more for the copy one sees of oneself, most of it on the second thread | rig. The 40 ms: outside the game |
| A cut in two | 28 to 45 ms on the second thread, by the cut also 19 to 85. 1.3 ms for the pose | rig, in the game. The second range: outside it |
| New meshes of a cut | 19 ms, spread over as many frames as there are meshes, at most 4 ms\* each. The halves appear together when all are ready | rig: 19 ms in one frame is a hitch |
| One limb off | 11 to 30 ms on the second thread, and up to 6 more for the new meshes' numbers. One's own arms 1 to 7 ms. The own leg as with a hole | [outside the game](player-body.md#tried-on-the-games-suit-without-the-game) |
| All ten limbs off | only showing the pieces that are ready. Making them at loading: 80 to 100 ms on the second thread, and up to 14 more | the same |
| Surface for fire, shock and frost | 14 to 22 ms, **once at loading**, as all whole suits share one mesh. Halves and pieces get none | rig: once per body |
| Looking for hits | 11 shapes for each player and body near the beam, only while a cutter is on | ours |

The times from outside the game are from a core with nothing else to do. On a busy one it took about twice as long, up to three times.

By the rig's times it takes about 0.1 s until a hole shows, and 0.2 to 0.4 s until a cut does. The sweep takes 0.8 s, and the flash and the spray start at once, so nobody waits for it. Two cuts at the same time queue up.

**A cut can come late.** On 26 December 2026, in one of seven tries of runs 170 and 171, a player cut in two was still whole a second later. The halves did come, and one frame around then took 351 ms, 327 of them in our code. Meanwhile the rules go on: the death counts at once, and a lost arm drops its tool at once. The cause isn't measured. Very likely all cores were busy just then, as a full check ran beside it. It can only have been for a moment, as another try beside a full check had its cut in time. The second thread has a lower priority than everything else (`BodyMeshes.Aside`), so that it takes no time from the game, and then it waits. The long frame would fit that too: in Mono's source a new thread takes on its low priority before it reports to the one who started it, and the game's main thread seems to wait for that report. **Not mended in 0.53.0,** as it is only looks. To try later: start the thread at normal priority and let it lower its own, or keep one thread for all cuts, and then look at the longest frame with all cores busy.

**What gore Off costs now.** Until 2026-12-24 nothing was cut there. Now bodies are cut as on Full:

| | Off before | Off now |
|---|---|---|
| A cut in two | nothing | all of it: 28 to 45 ms on the second thread, 1.3 ms for the pose, 19 ms of new meshes spread over frames |
| One limb off | nothing | the same as on Full: 11 to 30 ms, and one's own arms and leg |
| The pieces for shattering | not made | once for each body that freezes: about 0.1 s on the second thread |
| Two halves that move | one figure | up to 0.13 ms more, as for one more figure on bones. At rest almost nothing |
| **Still spared** | | holes (about 40 ms each, in one's own leg 16 ms more), the simple head, and all globules, stains and mist |

- **No frame gets longer than on Full,** as the meshes are spread in the same way.
- **There is less to cover the wait** of 0.2 to 0.4 s until a cut shows: the beam, the glowing edge, sparks and air, but no blood.
- **Off is no longer the level for a slow PC.** It now costs about as much as Reduced, which only cuts the holes as well. What blood costs a frame isn't measured yet (B11).

## 8. On the network (N6)

> **State:** N6a has built `Claim hit` (`HitClaim` in the code), `Wound`, `Patched` and `Hurt`, and one more: `Alive`, by which each PC says which life its player is in and since when. The host can't judge without it. [What each carries](../network-messages.md).
> - **`Wound` also tells of a deadly hit,** and every PC shows that death at once, with the cut or hole in it. `Killed` still comes from the victim's own PC, for the bill. Only that PC can take the death back, by the number of the hit in `Alive`.
> - **`Hurt` has its place and direction as seen from the player's eyes,** like `Killed`, and not by a bone: a player whose own body is switched off has no bones to name. It also says how fast they move. So far it goes out for what costs health.
> - **The states** go in `Pose` since B8a, as `Motion` isn't built ([`PlayerState.cs`](../../src/Core/PlayerState.cs)). [`Suffering.cs`](../../src/Damage/Suffering.cs) shows them. What is on the visor is worked out from the suit itself and lies a millimetre above its glass ([`VisorGlass.cs`](../../src/Core/Body/VisorGlass.cs)): cracks, a black hole with shards around it until B10 brings a head, and the mist as tiny drops. Nothing gets out at the collar while a wound is open, as the air shoots out there. **A cough shows nothing until there is a clip or a sound for it. Choking, beating at flames and being pulled by air come in with every position, but no figure acts them out yet:** those moves wait for the owner's yes, and `Suffering.Acted` has the ones that have it. Fire and current pass on by touch ([`Spreading.cs`](../../src/Core/Spreading.cs)). Still missing: a burning guest that lights ship parts. **The rest of `Killed`** comes with N6b, which first needs it.
> - **By whom, for blasts and cuts,** is the second part of N6a.

Sizes are for planning. The planning session gives the protocol number.

| Message | Way | From, to | Carries | Bytes |
|---|---|---|---|---|
| **State** in `Pose` | loose, in every packet | each PC | burning, live or frozen; irradiated, leaking, choking, dead; visor in four steps; fog on it. Lost limbs aren't in it: they come with `Wound` | 2 |
| **`Claim hit`** | certain | shooter to host | target: a player, or a body and its piece. Tool, **what it does** (deadly, hole or limb), bone, line or plane in that bone's space, when. After a blast the victim's PC sends it about itself | 41 |
| **`Hurt`** | certain | victim's PC to all, over the host | whom, by, cause, bone, point, direction, strength, seed, when. For every blast, every knock from 3 m/s on and every push by another player, deadly or not | 28 |
| **`Wound`** | certain | host to all, and to a joiner with the mark "old" | whom, by, number, **hole or limb,** cause, bone, line, **how wide,** open or patched, seed, when. For a limb: the plane instead of line and width, and the loose limb's number, place, speed and turn | 32, limb 75 |
| **`Patched`** | certain | victim's PC to all, over the host | whom, number of the life, and **the number of the last wound it closes.** A wound that was made while the kit was taken isn't closed by it, on no PC. With `Stops` it was a med kit: the stumps bleed no more, and nothing is closed | 11 |
| **`Killed`** | certain | victim's PC or host, to all | whom, by, cause, with, number of the life, bone, direction, strength, pose, speed, turn, seed, when, body number. A cut: the plane, and for each of the 53 bones which half it goes to. Torn: list of joints. **A hole in the head: how wide** | 90 to 111 |
| **`Body change`** | certain, in order | the PC that moves it to the host, as a proposal without a number. Host to all, with one | body and piece, or a loose limb. What, by, line, plane or joints, seed, when. A hole: how wide. For a cut also the pose | 26 to 90 |
| **`Bodies`** | certain | host to a joiner, and to all when the same ship goes on | for each body and each loose limb: whose, look, spare number, cause, changes in order with their widths, resting poses | up to about 850 for a body, 100 for a limb |
| **`Blast`** | certain | host to all | as in 0.19.0 (that already has the element and how far it reaches), and: by whom, what kind (so a guest can tell a reactor from a tank), seed | + 6 |
| **A cut in the ship** | as today | cutter to all | as today, and by whom | + 1 |

- **No message carries the gore level,** and none is left out because of it.
- `Claim` in the netcode design is about who moves a part. To keep them apart, this one is called `Claim hit`.
- **The shooter's PC says which it is: deadly, hole or limb.** Host and victim don't work it out again. They only refuse what can't be.
- **One sweep can bring several claims,** one for each limb and one for the trunk. They come in the order in which the beam left them.
- **Hole and limb:** the host's `Wound` tells the victim's PC, and that takes the health, empties the suit, counts the bleeding and blocks the tools.
- **"Leaking" isn't read from the game's own mark for it.** The game also sets that in a room with pressure and with no air left, where nothing escapes. The victim's PC says "leaking" at 1 pip, without pressure and with air left, as the game's own picture does. The jets of holes and stumps come with `Wound`.
- **A message from an earlier life does nothing:** `Wound` and `Patched` carry the number of the life as well, as `Killed` does.
- **For D1 and D2 the host makes `Killed`.** For everything else the victim's PC does, and the host passes it on with a body number. A player who dies because a `Killed` told them to doesn't send another one.
- **The bone's space is what makes a cut land where the shooter aimed,** even if host and shooter show an arm a little differently. A splitsaw's two beams lie on one line, so the shooter's PC adds the muzzle and sends the finished plane.
- **At the time it says.** The shooter sees their own hits at once, and the host acts at once. Everyone else, the victim too, when their timeline gets there. So everybody sees the beam and what it does together.
- **Refuse what can't be:** a bone that the figure doesn't have, a limb that is already gone, "limb" with a bone of the trunk or the head, more than 16 bodies in a list (the 12 that the host can allow, and those that may not go), a hole beyond the limits of its dial, a player or body that doesn't exist, a tool the sender doesn't have (except for a blast, about oneself), a plane more than 1 m from its bone, numbers that aren't numbers, more than 8 changes per second\* for one body.
- The movement of bodies is in the netcode design: 55 bytes per body, nothing at rest.

## 9. The bill

- The one who is named pays, everyone else pays their own. The event brings the name, once for each death, and [`src/Core/Clones.cs`](../../src/Core/Clones.cs) keeps the bill. Each death has its number, so a second `Killed` for it corrects the bill and doesn't add to it.
- **Both have to be there when the shift ends** (the owner, 2026-12-25). If the one who is named has left, or the victim has, everyone pays their own. Whoever joins again before that is told again, so a connection that was lost for a while changes nothing.
- **Who was there is the host's word,** the same for every PC: the host's end of the shift fixes who has left (`Left` in `Shift`), and each PC closes its bill with that. If each looked for itself who is connected, two could see different players, and a clone would be paid twice or by nobody. Whoever went to the main menu still counts for 2 minutes, as for the pay. Without a host each PC goes by who is connected.
- **A closed bill stays as it is** until the next shift, also when somebody new gets the number of one who left.
- **Whoever comes back only in the host's next shift** has missed the end. The others have settled without them, so everyone pays their own for the shift before.
- **At most 5 at once and one more every 15 s\*** from the same victim: more than that is a fault, and nobody pays for it.
- **No name, no change:** the victim pays, as in the game.
- **At the payer's own price,** as today: 150,000, in "Limited" 75,000, in "No Revival" nothing.
- The pay screen after the shift stays the game's. The line "Spare Regeneration Fee" counts what this player owes, their own and others'.
- **The team's end screen** of 0.19.0 counts deaths, kills and accidents. A death with a name is that player's kill, also an indirect one. One without is an accident. Free Play has no bill, but its short deaths count there too: our code adds them, as the game doesn't.

**The last life.** The owner's answer 1: a death costs a limited life, whoever caused it. On the last one the game deletes the career in the very frame of the death (`GameOverMessageController.SetPithyQuip`), and we leave that alone.

- The one who is named pays all the same, at their own price.
- 0.19.0 reads what a spare costs from the career (`TeamCount.Price`). After a last death there is none left to ask, so it remembers the last price it read.
- If it was the host's career, the others have what they always have when the host goes back to the menu: they can carry on in their own copy.
- **Friendly fire says so beforehand,** in the crew rules and to everyone with limited lives who joins ([texts](#crew-rules-and-settings)).

## 10. When something fails

By the owner's rule: off for this ship, everyone is told once, tried again at the next ship, after a second failure off until a restart.

| Fails | Then |
|---|---|
| Bones (B1) | the stiff suit of today. A dead one drifts as one rigid piece, can be held, and counts as a body |
| Going limp | the body stays in its last pose, rigid |
| A clip is missing | limp at once |
| Cutting, on one PC | **the pieces are there all the same,** with their shapes to touch: each is shown as the whole suit, with the bones it doesn't have drawn in to the cut. So its end is a point and not a flat lid. If that fails too, the shapes themselves are shown, plain, in the suit's colour. The splitsaw still kills |
| Cutting a limb off somebody alive | the bones of that limb shrink to nothing, so it is gone. The loose limb is shown in the same way, with all the other bones drawn in. Bleeding, kit and tools go by the rules all the same |
| Cutting the arms one sees of oneself | that arm isn't shown any more |
| Blocking the tools | the arm is gone, and the tools still work |
| Torn pieces weren't made | cut when it happens, so they show 0.2 to 0.4 s late. If that fails, as with cutting |
| A hole | a dark spot on the suit, with gore Off nothing. The suit is empty all the same |
| Emptying the suit for a hole or a stump | our code sets the air to 0, or takes the health itself ([in that order](#how-the-air-is-made-to-go)) |
| The file with the bodies | a clean bay. The ship itself isn't touched |
| Blood, stains, debris | none |
| An effect or sound of the game's is gone | without it. One line in the log |
| Our sound bank | the game's sounds from the case |
| Our text in the report | the game's text for the damage kind that was used. For D1 it speaks of a collision, for D3 of a broken helmet: not exact, but harmless |
| The view on the limp head | the game's tumble |
| The bodies' network | each PC shows its own limp body. They may lie in different places, and nobody can hold them |
| The list for a joiner | the joiner sees no old bodies |
| The host doesn't answer a claim within 2 s\* | for the shooter the figure is whole again |
| The whole event (R14) | friendly fire off. The game's own deaths run as without the mod |

**A failure in the looks never takes a piece away.** Otherwise one PC would lack what others hold, just as with the old Off.

## 11. Texts

In English, as everything in the mod. The style is the game's own: a company form that regrets nothing. The form of the notices is the one of [Sound and interface](sound-and-ui.md); this table is the full list of causes and takes the place of the short one there.

### The notice for the others

First line: who and what. Second line, only if somebody is named: **"OPERATOR: ALEX"**. No cause is longer than 22 letters, so that it fits beside a name of 24, the longest the mod allows, in about 48 letters.

| | Line | | Line |
|---|---|---|---|
| D1 | SAM: DIVIDED BY EQUIPMENT | D11 | SAM: TOO CLOSE TO REACTOR |
| D2 | SAM: HEAD PERFORATED | D12 | SAM: LEFT WITH THE AIR |
| D3 | SAM: SUIT PERFORATED | D13 | SAM: STOPPED BY SHIP |
| D4 | SAM: BURNED | D13, by a part | SAM: HIT BY SALVAGE |
| D5 | SAM: ELECTROCUTED | D14 | SAM: CRUSHED BY SALVAGE |
| D6 | SAM: FROZEN | D15 | SAM: INCINERATED |
| D7 | SAM: IRRADIATED | D16 | SAM: PROCESSED. $8.14 |
| D8 | SAM: OUT OF OXYGEN | D18 | SAM: ABANDONED WORK AREA |
| D9 | SAM: HELMET FAILURE | D19 | SAM: OVERHEATED CUTTER |
| D10 | SAM: EXPLODED ON DUTY | D20 | SAM: PARTS UNACCOUNTED FOR |
| unknown | SAM: SPARE REQUESTED | | |

To the one who pays, as a notice of its own: "SPARE BILLED TO YOU: SAM". When it turns out otherwise: "SPARE NOT BILLED TO YOU: SAM".

Built with R14c in [`src/Core/DeathTexts.cs`](../../src/Core/DeathTexts.cs). Until R10 the notices look like the mod's other messages. "By a part" means that the part moved faster than half of the speed of the impact\*: else the player flew into it.

### The report for the one who died

The game's own causes keep the game's reason and tip. If somebody is named, two lines are added: **"OPERATOR: ALEX"** and **"BILLED TO: ALEX"** ([`src/Damage/DeathReport.cs`](../../src/Damage/DeathReport.cs)).

Where the game has no words for it, the mod has its own, 5 or 6 reasons and 4 tips for each of these eight deaths: D1, D2, D3, D20, D10 against a wall, D11 on a guest, D12, and D13 when somebody threw the player. The lines are in [`src/Core/DeathTexts.cs`](../../src/Core/DeathTexts.cs), and only there.

- **A reason and a tip are picked separately and by chance,** as the game does with its own, and never the same one twice in a row. So each reason has to go with each tip of the same death.
- **A new line has to fit the page.** With the longest name in the two lines below it there is room for a reason of three lines, about 130 letters, and for a tip of three, about 150. The tests work it out with the width of each letter in the game's font.

### For the one who is hurt

On their own screen, in the game's warning style, while it is so:

| When | Line |
|---|---|
| A hole or a stump is open | SUIT OPEN. PATCH KIT NEEDED |
| The air of the suit is gone | PATCH KIT FIRST, THEN AIR |
| Patched, still no air | GET AIR |
| Right arm lost, and at each press of a tool's key | TOOL ARM LOST |
| Both arms lost | NO HANDS LEFT. THE KIOSK STILL WORKS |
| A stinger heats the suit, for as long as it does | SUIT BURNING |

### Crew rules and settings

| Where | Name | At first |
|---|---|---|
| Crew rules (host) | Friendly fire: cutters kill, wound and take limbs off. Fire and current pass on by touch. **"With limited lives this can end a career."** The same line once, as a notice, to each player with limited lives who joins | on, as today |
| Crew rules (host) | Cutters kill in Free Play. The menu's text for friendly fire says "not in Free Play" today and has to change | on |
| Your game | Gore: Full, Reduced, Off. Below it: "Changes only what you see and hear. Bodies are there for everyone." | Full |

The gore setting comes with B9 at the latest, as the rig report asks.

## 12. What is needed from other work

### Sounds

For the sound session: the choice is theirs. The numbers are those of its list of free sounds ([the missing sounds](sound-and-ui-sounds.md)). **The owner approved its 12 first picks** (2026-12-23). A cough and choking aren't among them: they still have to be found, and need a yes of their own. "Exists" are events of the game's that fit and are placed in the world, with how far they carry in air.

| For | Exists | From the list |
|---|---|---|
| D1 | `sfx_hazard_vaporize_bonesaw_small` 25 m, `sfx_player_suit_sprayed` 10 m | 3 flesh cut, 5 flesh burns, 6 blood spurts, 7 blood lands, 10 suit tears |
| D2, D3 | `sfx_hazard_vaporize_scalpel_small` 25 m, `sfx_hazard_vaporize_glass_medium` 25 m, `sfx_player_suit_sprayed` 10 m | 1 bone (D2), 3, 5, 7, 10 |
| D20 | as D1 | 3, 4 limb torn off, 5, 6, 7, 10 |
| D4 | `sfx_env_hazard_flame_idle` 30 m, `sfx_env_hazard_flame_plume` 20 m | 5 |
| D5 | `sfx_env_hazard_elec_idle` 30 m, `sfx_env_hazard_elec_arc` 20 m | – |
| D6 | `sfx_env_hazard_cryo_idle` 20 m, `sfx_hazard_vaporize_cryo_small` and `_large` 20 m | – |
| D7 | – | **a cough, placed: not on the list yet** |
| D8, D9 | `sfx_hazard_vaporize_glass_medium` 25 m, `sfx_player_suit_sprayed` 10 m | **choking, placed or over the radio: not on the list yet** |
| D10, D11 | the blasts themselves | 4, 7, 8, and 10 where a limb comes off |
| D12, D13 | `sfx_dirtyAir_impact_s_body`, `_m_body`, `_s_visor`, `_m_visor`, `sfx_phys_obj_helmet_impact`, all 40 m | 1, 7, 8 body hits a wall |
| D14 | as D13 | 2 crushed, 7 |
| D15, D16 | `sfx_vfx_salvage_processedBad` 200 m | 4 and 10 for the limbs in D16 |
| Blood in vacuum | – | 9 boils |

With gore Reduced, 1 to 4 are replaced by 10 or a dry crack. With Off none of 1 to 9 are played. **10, 11 and 12 play at every gore level:** they are cloth, metal and one's own heart ([Sounds](sound-and-ui-sounds.md#how-each-fits-the-silence-of-space)). So 10 plays once wherever a suit is cut, pierced or torn open, also at Reduced, where it stands in for flesh as well. With Off it is all that is left of our sounds for that, and in vacuum the game's own placed ones are nearly all silent.

### On the screen

All of it is described in [Sound and interface](sound-and-ui.md): the notice, the marker, the icon at the name of a team-mate who burns or leaks, "SPARE REQUESTED", the name on an old body. From here come the causes, the names and the states. An open hole and an open stump both count as "leaks" there. **Nobody is warned when a cutter points at them** (the owner's decision), so nothing about aiming is sent. Whoever is already being heated by a stinger [is warned](#the-stinger-heats-a-spot-and-then-burns-through).

### Clips

| Exists in the game | For |
|---|---|
| `fire`, `electrical`, `cryo`: start, loop, end | D4, D5, D6 while alive |
| `fire_death`, `electrical_death`, `death_asphyxiation` | D4, D5, D7, D8 |
| `generic_react` | D3, D7, D10 until there is better |

| To be made in Cascadeur | For |
|---|---|
| Beating out flames: start, loop, end | D4 |
| Choking, loop: hands at the neck, legs kicking | D3, D8, D9 |
| Hit by something: arm, leg, belly | D3, D13 |
| Holding a stump, loop: the left hand on the right arm, the right hand on the left arm, one hand on a leg | D20 |
| Being pulled by air, arms out | D12 |

### Models, all by code or from the game's own parts

Flesh and bone for the caps (a material), a plain dark one and a plain cloth in each suit's colour for the two other gore levels, the simple head, patches for holes, a grey cap for stumps, cracks on the visor, fog on the visor, bits of suit. Each new file goes into [`reference/assets.csv`](../../reference/assets.csv).

### From the first author's 0.19.0

Their own version 0.19.0 comes into ours before R4 ([build order](../build-order.md)). It was made without this page. What the design takes from it, and what changes:

| 0.19.0 has | We take | What changes |
|---|---|---|
| Coolant leaks, frozen and weak parts and radioactive clouds are the host's for everyone (`Msg.Cold`). The harm is worked out on each player's own PC | as it is. D6 and D7 then happen to guests as to the host, by the same judge as here | only the name is missing: who cut the part that leaks. We add it to the cut |
| `Blast` says whether it also burns, freezes or shocks, and how far (`Splash`) | as it is. It fills the gap named in D10 | ours adds by whom, what kind, and a seed. How strong it pushes is in it today already |
| The end screen counts deaths, kills and accidents (`Died`: `Times`, `Excused`, `Kills`) | as it is | "kill" now also means an indirect one, as in [section 9](#9-the-bill) |
| `Harm` counts `Excused`, `Owed` and `Late` (a death that wasn't billed before the last shift ended), and starts again with each shift, also on the same ship | as it is | the event gives them the name, once for each death. It is the only place that does |
| Dying within 10 s of another player's hit is their kill (`Reach.BlameSeconds`) | for everything without a wound | holes and stumps remember their maker themselves. Their own notes warn that a slow death would otherwise count as an accident |
| `Killed` with ship and killer | the same message, made longer | cause, place, body and the number of the life |
| The pay of an unfinished shift in a file beside `Saves` | the place and the way of writing | a second file for [the bodies](#the-next-shift-on-the-same-ship) |
| The host sets how fast a throw or push sends a player: 0 to 30 m/s, 10 at first | as it is | at 10, a throw into a wall costs 12 health and 2 pips. From 15 it empties a basic suit. So a high setting makes throwing deadly, and the rule's text should say so |

**Where our goals win.** Its notes ask to be asked before a splitsaw kills at once and before Free Play gets wounds. The owner has decided both. Its texts say "clone", the game and ours say "spare".

## 13. The order to build it in

Every step can be played by itself. R12, B1 and N1 to N5 come before all of it, as the build order has it. The host's rules as a table (R8) and the sound bank (B6) come before B9. "In the game" means a new piece in `test\game-run.ps1`, rehearsed in `tools\test-tools.ps1`. "The stand-in" is the second player of the tests.

**The last two columns are the most it could be,** not what each step has to pass: offline tests wherever they are quick, and in the game one to three of the shortest runs. Only pay and saves are checked in full ([how much is tested](../build-order.md#how-much-is-tested)).

| Step | What | Offline test | In the game |
|---|---|---|---|
| **R14a** | The event, its list of causes, the listener on the game's own damage. `Harm` split into finding and following. No change that anyone sees | every damage kind of the game gives the right cause. Two in one frame: the right one wins. Who is named, for each line of that table, also just before and after the time runs out | each hazard of `-Hazards` once: the log names cause, strength and place |
| **R14b** | The bill by the name | each death counts once: as a kill with a name, as an accident without. A name that lasts until a wound is closed, also after 40 s. A second `Killed` for one life corrects the bill. The bill adds up for four players, with one who left, and after a last life | the stand-in kills by throwing: kill and bill stand on the end screen. On a **copy** of a career with one life left: the career ends as the game has it, and the stand-in is billed. **Never on the owner's saves** |
| **R14c** | `Killed` gets cause, name, part of the body, place and direction, as step 14 of the refactor plan says (needs a protocol number). Notices and the lines in the report | every cause has a text, none longer than 22 letters. The message there and back | pictures of the notice and the report, for D13 thrown |
| **N6a** | `Claim hit`, `Hurt`, `Wound` with both kinds. The shooter decides. As a second part: by whom, in `Blast` and in cuts. The old damage of the cutters still applies | there and back for each message. Nonsense is refused. Each reason for the host to refuse. Two who shoot each other both die. Late and doubled messages change nothing. Two deaths for one life: one bill | the stand-in is hit at 0.1 s delay while moving sideways: the shooter's screen is right |
| **N6b and B7** | Bodies. Limp, handed over, held, eight at most, the view on the head, pushed by blasts and air, short death in Free Play | list of bodies: the ninth, one that is held, all held, pieces, one who leaves. Turned down to 4 while four are dead, and one old body is held: none that somebody looks out of goes. A joiner's list there and back. No body leaves its joints in 60 s of simulation | die by impact next to the stand-in. The body lies in the same place on both PCs after 10 s, within 5 cm. Both drag it. Eight deaths, then a ninth. A joiner sees them. The short death in Free Play: nothing kills there before B9, so the test puts a splitsaw's event in by hand |
| **B7b** | Bodies in the next shift on the same ship, and their file | the file there and back. Broken, half written, of another ship, another career, or with a checksum that doesn't match: a clean bay. The ninth body across two shifts | two bodies, end the shift, go on: both PCs show them where they were, within 5 cm. Quit to the menu and load again: the same. A new guest joins and sees them. The game's save is, byte for byte, what it is without them |
| **B8a** | What the others see on the living: fire, shock, frost, cracks, leak, choking, cough. Fire and current pass from one player to the next | each state bit switches its effect on and off, whatever the order | each hazard once, pictures from the stand-in's side: `Suffering` 260, and J 46 |
| **B8b** | Acting and then limp: D4 to D9, D19 | the moment of going limp: no limb faster than the clip moved it. | each death once, pictures at 0, 1, 3 and 6 s |
| **B8c** | D10 to D18 without torn limbs: gone, broken joints, charred, shut down | A broken joint stays broken when the stiffness is turned. Names of D12 at 2.9 and 3.1 s | each death once. A demolition charge 3 m from a wall: debris, and the report says explosion. A body thrown into furnace and processor. Before it all: the guest's log counts 0 followed parts damaged by an impact |
| **B9** | Gore setting. Holes, patches, D2 and D3. The stinger's old damage goes, and the splitsaw's leak | the same line gives the same hole, point by point, in three poses. One, two and three holes: 30, 20 and 10 s, the fourth kills. In pressure no end. Kit without air, air without kit, air before the kit, kit and then air: only the last one lives. The name after the kit and before the air. After a kit none are open. Friendly fire switched off with a hole open: it goes on to its end. A hole of 8 cm stays 8 for a joiner and from the file, with the dial back at 5. **At all three gore levels:** the same pose and the same shapes to touch, with a hole and without | the stand-in's stinger in arm, chest and head. The hole in one's own leg. No broken glass in the own view. With 4 pips and with 10: the air is 0 within a second and stays there, also after buying air. In pressure it stays as it was. The kiosk closes the hole, then air: the player lives. All three gore levels, pictures. From Full to Off with a hole open: its tube shows cloth at once, no red is left. A new hole then isn't made |
| **B10a** | Cut in two, D1. The splitsaw's old damage goes for trunk, head, shoulder and hip | a sweep across each of the 11 shapes: through, graze, miss, behind a wall. Upper arm at 7 and 9 cm from the shoulder, thigh at 9 and 11 from the hip: deadly, and not. Halves share no bone. Every bone is in one half. **At all three gore levels** the same number of pieces, with the same bones, shapes and weight. With the cutter made to fail: the same again | waist, shoulder, lengthways. Cut again. Cut while the stand-in holds one end. **One PC on Full, the other on Off:** both show two halves, in the same places within 5 cm, also in the next shift. The one on Off takes the smaller half and throws it, and the other sees it fly. Then the other way round. The dead player's view on Off rides on the half with the head, and the other half drifts away. No frame over 25 ms, on Off either |
| **B10b** | Limb off, D20, with the new cutting for it. The rest of the splitsaw's old damage goes | hand, forearm, upper arm, foot, shin, thigh: a limb each. Arm and then chest in one sweep: dead, once. Both legs: two limbs. One, two and three limbs: 21, 12.5 and 8 s outside, 25, 12.5 and 8 in a room. Kit without air, air without kit, both. A second limb after a patch. `Wound` twice, late, or from an earlier life: nothing. Which hand presses, for each pair of arms. `Patched` and a new `Wound` that cross each other: the new one stays open on both sides. A blast takes a limb with friendly fire off. The Free Play rule switched off in the 15 s: the short death comes all the same. The three examples of who is named. The ninth loose limb, one that is held, the owner dies in this life and in the next one. A joiner gets open and patched stumps. The figure's pose with a stump is the same at all three gore levels | the stand-in's saw takes the right arm, once with the cutter and once with the scanner in hand: no tool can be drawn by any key, firing included. The right hand's key grabs nothing. The left hand holds on, opens a door, buys the kit and then air, and the player lives. The left arm, a leg: tools work. In Free Play the short death after 15 s, also after a second limb. Stump and own leg in the own view, pictures at all three gore levels: the limb is gone at each. **One PC on Full, the other on Off:** the arm is gone on both, the one on Off picks it up, and the other sees it in their hand. From Full to Off: stump and loose limb show cloth at once. The stand-in holds the limb while its owner dies. The next life and the next shift have both arms |
| **B10c** | All torn limbs, shattering | ten joints, each piece closed and complete | a thruster blown up close by, the processor, a frozen body thrown against a wall, the reactor at 4 and 8 m. The frozen body once more with one PC on Off: eleven pieces on both |
| **B11** | Blood, stains, debris, limits | limits hold with ten events in a second. Vacuum and air pick the right behaviour. After a blast debris from 3 m/s, blood from 5 | four bodies and the most blood: 60 frames per second. With Reduced and with Off: no red point in the picture, on a blue suit |

The owner looks at each new clip before B8b, as step B5 asks. B8a can start before B7.

**B8a is written,** with 0.53.0's wounds, visor and air in it. **Still missing in it:** a burning guest that lights ship parts, and a cough that one hears or sees.

**First of all, one short run** answers what reading couldn't ([section 15](#15-to-try-first)).

## 14. Choices for the owner

All answered on 2026-12-23 and worked into this page. In bold: the answers that differ from the recommendation. The owner replaced the answer to 7 a day later.

| | Question | Answer |
|---|---|---|
| **1** | Does a death caused by a team-mate cost a limited life? | **Yes, like any other. On the last life the career ends** |
| 2 | Who pays for indirect deaths? | Whoever is named |
| **3** | Can a team-mate patch you? | **No, they can only tow you** |
| 4 | Dying in Free Play | Short, back after 3 s |
| **5** | A stinger hole | **Every hole is like a broken helmet: half a minute, and you need a kit and air** |
| 6 | The stinger in Free Play | A hit in the head kills. Other holes are only looks |
| **7** | Gore Off and a body cut in two | **Every piece is there on every PC and can be touched. The gore level changes only the looks** (2026-12-24). Before: it stays whole on that PC, and the smaller piece isn't there |
| **8** | Losing a limb and living on | **"You die quickly with no limb, and can't use tools if it's your tool arm. Anything past the shoulder or hip kills."** (the owner's words) |
| 9 | Do fire and current pass by touch? | Yes, with friendly fire on |
| **10** | Bodies at the end of a shift | **They are still there when the same ship goes on** |
| 11 | A limb that is cut off in Free Play | It comes off, the tools are gone if it was the right arm, and the short death follows after 15 seconds. Kits do nothing there, so nobody can be saved |

Added to 8 on the same day: a patch kit and air, both within the short time, save somebody who lost a limb. They go on without it until they die or the shift ends.

## 15. To try first

| Question | Why it matters |
|---|---|
| Does air pull a guest out of a room? | D12 doesn't exist for guests otherwise |
| Is a player's speed kept at death? | Body and view would part. Nothing in the code changes it, but it wasn't seen |
| How often does `VitalitySystem` run, and does our look at its buffers just before it see every hurt once? | R14 rests on it. The way out is one patch for each kind |
| Can the left hand press a button and take a kit when we choose it, although the right one is free? Do the tools stay away through a whole shift? | D20 with the right arm gone. The way out is to press for the player |
| Can the game's own arms be cut like the suit? | D20 in the own view. The way out: that arm isn't shown |
| How often does anybody reach a kit in 21 s, and in 45? | the two numbers that decide whether a wound is a chance or only a slow death. To be played, not measured |
| Do limp bodies stay where they are while the Hab is open, and after a ship is loaded from its file? Does one start inside a wall? | [the next shift](#the-next-shift-on-the-same-ship) |
| `FX_Fire_01` and `FX_Electricity_01` on our body | open since the rig's runs |
| How long is a player exposed before they catch fire? | the code suggests twice the setting |
| Does the suit go to 0 with the game's own damage while we hold the broken glass back, does the air stay at 0 until a kit, and does one kit put it right? | D3, D20. By the code yes. There are [two ways out](#how-the-air-is-made-to-go) |
| How do 88 sleeping bodies of eight shattered players weigh on a frame? | the limit of 100 pieces |

## 16. Problems met in this work

- **The IL listings leave out what kind of thing is meant** in general methods, and the first script for settings showed only a number for assets that have an address of their own. Both hid facts at first. Better versions were written on the side.
- **An independent reviewer went through the first version** against the owner's goals, the game's code and the other designs. It found 23 mistakes and 17 gaps. The heaviest: `DamageHistory` doesn't hold amounts or directions, the killer's name would have come too late on a last life, fuel tanks aren't the strong blasts, and debris after a blast was promised but no message carried it. All are worked in.
- **Not found:** thresholds of the voice warnings for low health, whether suit upgrades can be bought during a shift, whether the kiosk is there in each Free Play ship, whether a shift that is broken off saves the fee, and which version of the bay a career shift loads (in one of them the furnace pulls with 3 instead of 1).
- **A second independent reader** went through the version with the owner's answers and found 19 points, all worked in. The heaviest: the tools draw themselves again although they were put away, the game never chooses the left hand by itself when the right one is free, a career without air use chokes all the same with an empty suit, and the ship is also written at the end of each shift.
- **A mistake of the first version:** it said that kits and canisters work by touching them, and that a team-mate could throw one at you. They are taken with the key that presses buttons, by a hand. Found while working out what somebody without an arm can still do.
- **The first version built holes on the mod's leak, which never worked.** It said that the game takes the leak away "when the suit changes". It does so in every run. The version with the owner's answers already empties the suit instead, but didn't say why the leak can't be used. The bug hunt found the mistake, and the code was read again for it.
- **The check of the dev menu (2026-12-24) found gaps in this page:** what happens to a wound when its rule is switched off, who ends a thaw, whether a burning body sets things alight, and that a body could go while its player still looks out of it. A list of bodies was refused from 12 on, though 12 can be allowed. All are filled in.
- **Gore Off broke the physics, and nobody but the owner saw it.** As first written, a body stayed whole on that PC. But halves and limbs are things one holds, so a player on Off could have seen a team-mate carry nothing. Two reviewers and the dev menu's check had gone past it. The same mistake stood in [section 10](#10-when-something-fails), for a PC where cutting fails. Both are mended.
- **Found on the way:** the upgrades `SuitDurability` change nothing in the game's settings, and `SuitResynth` only a sound. Neither gives pips back.
- **Nothing here was seen in the game.** Numbers marked as inferred come from two facts put together.

## 17. How the dead look

The owner saw pictures and films of the dead on 28 December 2026, and [decided how they shall look](../../../docs/goals.md). Where this says something else than [section 6](#6-the-cases), this counts.

| | How it is | What is still to do |
|---|---|---|
| **Burnt** | Charred and limp, also beside a reactor, whose blast throws them. "A reactor leaves nothing within" is a rule of the host and 0, so nobody vanishes | Nothing. Torn limbs at 5 to 10 m from a reactor are a step of their own |
| **Frozen** | Every joint is locked, for good. Frost never comes without that: whoever dies of lost pressure is as stiff | Nothing |
| **By current** | Cramps for 4 s, by turns. **Tense:** the joints of whole limbs lock together for about 0.6 s, the first time all of them: the back arches or curls, arms are drawn in before the chest, one side is stronger than the other, and all of it trembles in every direction. **Loose:** everything lets go at once. In between single limbs jerk. Four rules of the host: how long, how long one holds, how much it trembles, how far it bends | Nothing: the owner said yes to a film of it on 2026-12-29, as [the rule for animations](../animation-pipeline.md#what-the-mods-code-works-out) asks |
| **Broken** | Worked out from the blow: the one to three joints nearest to it give way to where it pushed them, further with more speed. The physics drives them there hard for 0.2 s, lets go little by little until 0.6 s, and from then on they hang loosely around that. No pose is set anywhere, so no two of them look the same. Three rules of the host: how far for each m/s, how far at most, how strongly it holds | A yes from the owner to pictures of real deaths. A bone that breaks between two joints isn't in it |
| **Crushed** | Limp, in their own shape: neither the body nor the cloth is pressed or stretched. **What is hard on the suit has gone in as far as the two things did** (`Crush`): the chest plate, the pack and the helmet each end in one flat face on the side that was met, over their whole width, folded and cracked into a few large pieces with dark bare edges, and small parts on them go in with what they sit on. **How far depends on how hard it was** ([D14](#d14-crushed)): a plate by 30 to 55% of its thickness, the pack by 22 to 40%, the helmet by 16 to 30%. **The visor** goes in with the helmet's frame and stays in it: the same glass, cracked from edge to edge into a few big pieces that lie a little askew. A light crushing leaves it whole, a hard one takes a piece or two out at the rim, and it is dark behind them. Bits of glass fly off, 3 to 12 of them. Air shoots out on both sides for 6 s, weaker and weaker. It shows at every level of the gore setting, whatever the suit was like before; only the blood goes by that setting. Two rules of the host: how much push is the hardest, and how long the air lasts | Nothing: the owner has said yes to the plates at all strengths, and to the visor as drawn (2026-12-30). Torn hoses aren't in it |

- **What the owner judges comes from a real death in the game, or the picture says that a test has posed it.** Two of these pictures were posed: the broken body in one fixed pose, and a frosted one without its lock.
- The message about a death changes with it (`Fallen`): no flatness any more, where to each broken joint is bent, where the two things have stopped that crushed somebody, and how hard they did. [The messages](../network-messages.md) have the number.
