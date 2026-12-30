# A replacement limb from the kiosk

The design of 2026-12-26, with the owner's answers of 2026-12-27, for the version after 0.53.0. The owner asked for it on 2026-12-25: a limb to buy at the kiosk, for a high price. It goes with [Limb off](damage-and-death.md#d20-limb-off).

What it says about the game was read in its code and settings (version 1.3.0). **A number with a star (\*) is ours** and is a dial of the host.

## In short

- **One more line in the kiosk,** which is there only for a player who misses a limb. It names the one they get: "NEW TOOL ARM", "NEW ARM", "NEW LEG".
- **$100,000\* for each limb.** That is twice the dearest thing in the kiosk, and still less than a new spare.
- **It goes on at once,** with its sleeve. It closes the wounds of that limb and no others.
- **Everybody buys for themselves,** and nobody for somebody else.
- **The kiosk works without hands.** So the loss of the second hand isn't deadly any more for somebody who gets there in time.
- **Whoever cut the limb off pays for it,** as with a spare. After an accident it is the one who lost it.
- **The host decides each sale, once.** The limb and the bill come in the same message, so nobody pays for nothing.

## The owner's answers

| | Question | Answer (2026-12-27) |
|---|---|---|
| 1 | What does a limb cost? | **$100,000** |
| 2 | Who pays when a team-mate cut it off? | **Whoever cut it off,** as with a spare. After an accident the one who lost it |
| 3 | May a team-mate buy one for you? | **No.** Nobody buys a limb for somebody else |
| 4 | And without hands? | **The kiosk still works,** so that they can buy one in the time they have left. Only the kiosk: everything else that needs a hand stays blocked |

## The price

| | |
|---|---|
| Repair kit, fuel can | 9,000, 10,000 |
| Patch kit, med kit, air | 15,000, 15,000, 16,000 |
| Tethers, charges | 18,000, 50,000 |
| **A limb** | **100,000\*** |
| A new spare | 150,000. With "Limited Revival" 75,000 and one of 30 lives. With "No Revival" there is none |

- **The spare is the limit.** Dying brings all limbs back for 150,000. A limb with a patch kit and air is 131,000, so one limb is a little cheaper than dying, and two are dearer. With limited lives a limb saves the life, which counts for more than the money.
- **It is never too dear to buy.** The game lets the credits go below zero, so a kit or a limb can always be had, on debt.

## Who pays

| The limb came off by | The bill goes to |
|---|---|
| a team-mate's splitsaw | **that team-mate** |
| a blast, or anything else that nobody aimed | whoever lost it, who is the one who buys |
| a team-mate who has left, or isn't in the ship right now | whoever lost it. A clone goes back on one's own bill in the same way |
| somebody of whom the host doesn't know: the buyer has come back under another number, or another player hosts since then | whoever lost it |

The money goes at once, and not on the bill at the end of the shift. **Otherwise nobody would buy one:** whoever bleeds to death from a team-mate's cut pays nothing, as the team-mate pays for that spare.

## Without hands

**The kiosk opens at one press.** Nothing has to be held down, and the game moves no hand for it (its button has no place for one). So a player without hands floats up to it, presses the key and gets the same window as everybody. **The key works for them only while they look at the kiosk.** Buttons, levers, kits, canisters and tools stay blocked.

**Mouse, keyboard and gamepad all work in it.** While the window is open the game listens to other keys than in the ship: its own for up, down, confirm and out. A lost hand blocks only keys of the ship, and none of those.

**Everything in the kiosk can be bought like that,** also kits and air. All of it works at once, on the one who buys it. And when the last hand goes while the window is open, it stays open.

**The time is enough, so no number changes.** A new limb ends the bleeding of its own stump only. Health is 100, a stump bleeds 4\* a second, and choking takes 2.5 once the 15 s\* of air are gone. With 2 s for each purchase:

| Open | They have | "Arm, patch kit, air" saves them if they start by | "Patch kit, air, arm" |
|---|---|---|---|
| **One stump,** outside | 21 s | 19 s | 20 s |
| **One stump,** in a room with pressure | 25 s | 24 s | 24 s |
| **Both arms at once,** anywhere | 12.5 s | 11 s | 12 s |

- **Whoever stands beside the kiosk makes it in each case,** in either order: opening it and the first purchase take 3 or 4 s.
- **With one stump the arm alone is enough** for as long as there is air in the suit: its sleeve closes the last hole, and what is left of the air stays in.
- **The patch kit first is the safer way.** It ends all bleeding at once, and then there is time for everything else. The arm doesn't run away.
- **Whoever lost both arms long ago and patched them** has no clock running at all. They can float to the kiosk and buy new ones.
- **It is still a short way.** In 12.5 s a basic suit gets about 25 m far, in 21 s 53 m.

## Which limb

**One line, so one limb at a time,** in this order: tool arm, other arm, then the legs. A leg changes only the looks, as the game steers by thrust and hands. After the sale the line shows the next one, and it goes when nothing is missing.

**Not in Free Play.** A lost limb kills there after 15 s\* whatever one buys. The line isn't shown.

## How the kiosk takes a new item

**The game's way.** The kiosk has one page, "ITEMS", with a fixed list of seven things. When a ship loads, it makes a line for each of them (`VendingMachineUIController.PopulateTabs`, `AddItem`). An item is only data: name, text, price, currency, picture and what happens on buying.

**Ours goes in the same way,** right after the game's seven, but only once somebody at this PC misses a limb. Until then the kiosk is the game's alone.

1. The item is a copy of the med kit's, made on the spot, with our name, text and price. Nothing of the game is stored with the mod.
2. `AddItem` makes the line, so it looks and sounds like the others and works with mouse, keys and gamepad. It is the last line, and the list doesn't go round, so keys and gamepad go down to it. A key that is held goes on by itself.
3. The line is hidden while nothing is missing. When that changes, the kiosk reads its list of lines again (`Initialize`).

**There is room for exactly one more.** The list is 716 units high. Seven lines take 624 and eight take 712. These are the game's own settings, for the kiosk in the shift bay as well. A ninth line wouldn't fit.

**A press on our line is ours alone** (`VendingMachineItemUI.OnClick`), and the game's own part is left out there. **The reason: the game keeps statistics for its maker.** While they are on, each sale is reported online with the name of the item, and the shift's list of sales once more at its end. An item of a mod must not turn up there. So the mod plays the kiosk's sounds and takes the money by itself, in the way that the game does it.

**The text.** The game looks a name up in its translations and warns in the log when it doesn't find it. So the item keeps the med kit's, and we write ours on the line.

**The picture** that turns beside the list is first the med kit's. Later the arm of our own figure (rig-code).

## What happens on buying

| Step | Where |
|---|---|
| The press asks the host: this limb, in this life. The line waits for the answer, for at most 2 s\* | buyer |
| Do they live, in that life? Then the limb is given, once. A second press gets a no and costs nothing | host |
| **"The limb is back"** goes to all: whose, which limb, up to which wound, who pays, how much | host |
| The hand works again: tools, grabbing, buttons. That stump bleeds no more | the buyer's PC |
| The money goes, with a line on the screen. Whoever pays for their own limb pays only when they got it | the payer's PC |
| The figure is whole there. All other wounds stay | every PC |

- **No PC's window plays a part.** Whoever pays can be in a menu or without the focus.
- **All wounds of that limb go with the old one,** also a hole further up, as the new one begins at the shoulder or the hip. Wounds with a higher number count: the same arm can come off again.
- **The old limb stays where it is,** as scrap. It no longer belongs to a body, like a limb from an earlier life.
- **With two limbs gone and one bought,** two small flaws stay, and rig-code would leave them. The figure is made whole and then cut again, so the limb that is still missing is there for up to half a second. And that one, wherever it drifts, counts as scrap as well: it isn't joined with the body when its player dies.
- **Who joins later** sees the player whole, as the host no longer has those wounds in its list.
- **Who is named for a later death:** first whatever is still open. Somebody whose arm was replaced is named only when nothing else is open and the suit that they emptied has no air yet. So nobody pays for the limb and then for the clone as well while somebody else's wound kills.
- **Whose connection breaks in that moment** hears of it as soon as they are back: the host says all sales again to whoever comes into the ship, and to a buyer who asks for a limb that they have already. That costs nothing. It does so only while that limb is still on, or an old sale would give a new loss back for nothing.
- **When the one who missed it is the one who pays,** nobody pays. The host doesn't know who heard of the bill, and twice would be worse.
- **Whose connection breaks shortly before, or who has just gone to the Hab,** can still be named as the one who pays, for up to 4.5 s, as the host takes them for present that long. Then nobody pays, and the buyer still reads "BILLED TO: SAM". Known, and left so (planning, 28 December).
- **When the buyer dies in the same moment,** a team-mate can have paid for nothing, when the host says yes before it hears of the death. That is a tenth of a second, and nothing is done about it. Buyers who pay themselves keep their money.
- **The kiosk goes by what is missing on the buyer's own PC, and the host believes it.** The host forgets what it knew of a player who comes back under another number, and a new host knows nothing of anybody. Until 0.54.0 it said no then, at every press until the next life.
- **When another player becomes the host in the same ship,** their PC counts the wounds on from the last one that it has heard of. Every PC listens for that. If its connection was gone when that limb came off, it can count from too low a number. Then the limb isn't given, and the buyer doesn't pay.
- **Alone, without a session,** the line stays and says what to do, as nobody is there to decide the sale. Whoever hosts gets the limb at the next press, also with nobody else there.

**Texts**

| When | Who | |
|---|---|---|
| The last hand goes | they | NO HANDS LEFT. THE KIOSK STILL WORKS |
| A patch kit, and a limb is missing | they | BLEEDING STOPPED. NEW LIMBS ARE AT THE KIOSK |
| Bought, and one pays oneself | buyer | NEW TOOL ARM: $100,000 |
| Bought, and a team-mate pays | buyer | NEW TOOL ARM. BILLED TO: SAM |
| | the one who pays, in red | LIMB BILLED TO YOU: ANN. $100,000 |
| The host says no, or nothing | buyer | NO LIMB DELIVERED. TRY AGAIN |
| A press without a session | they | NO LIMBS WITHOUT CO-OP. HOST OR JOIN, THEN TRY AGAIN |

## What has to be built

| | Part | Whose |
|---|---|---|
| 1 | The rules without the game, with tests: `HitJudge` forgets a lost limb and its wounds, `WoundBook` and `OpenWounds` too, and a late word about the old limb takes nothing off again. Which limb is next, and who pays | damage-design |
| 2 | Two messages: the question to the host, and "the limb is back" to all | damage-design |
| 3 | The figure whole again but for the other wounds: `Heal`, and then all wounds that are left once more, without fresh blood, as when a figure is made anew. The same for one's own arms. The blood and the mark at the name forget exactly the wounds of the old limb | damage-design, with a yes from rig-code and sound-and-ui |
| 4 | The line in the kiosk, the money, the texts. A `Feature` of its own: when a place in the game's code is missing, the kiosk stays as it is | damage-design |
| 5 | The kiosk without hands: its key works while one looks at it, and the window stays open | damage-design |
| 6 | Dials: the price, and how long the line waits for the host | damage-design |
| 7 | The turning picture of an arm | rig-code, later |

**Tests.** Without the game: one limb back of two, the same arm lost again, a late wound, two presses, a payer who has left, somebody else who has their number. In the game, in the run that already takes off the last hand at the kiosk ([J 46](../game-tests.md)): the window stays open, the eighth line is there (picture), both arms are back and the stand-in pays, a leg lost to a blast costs this player 100,000, and the arm can be cut off again.

**Only the game can tell:** how the full list looks on the kiosk, and whether keys and a gamepad reach the line. Run 46 presses them one step below the game, as if they came from the keyboard.
