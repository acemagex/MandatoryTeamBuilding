# The host's job board and the team's rows

How the ship board, the votes and the kills get into the game's own menus (the owner, 2026-12-25: "The ship voting and kills need to be integrated into the native menus", "our ship selection options should also be forcibly synced"). For 0.53.0. **Written on 25 December 2026: nothing of it was built, tested or tried in the game yet.**

## What players see

- **Job board:** every PC shows the host's ships as the game's own cards. A guest picks one as always, and that is their vote. The button says so. Picking the same one again takes the vote back.
- **Votes:** a diamond in the colour of each voter's suit on the card, on every PC. Until now only the host's cards had them. The names, who is ready and the countdown are [on the board too](native-crew.md) (the owner, 2026-12-26). Our Crew panel is only there when those screens break. It has a list of the ships for a guest without the host's cards.
- **The current ship's button** makes a guest ready, as it does now. A guest who has never been in that ship has its card without that button: there it says that it is the host's ship, and picking it makes them ready too. In a career of their own the button is READY too, and it is their yes to come along: the mod never pulls anybody out of their own career without it ([all cases](native-crew.md#a-guest-in-the-hab-wherever-the-host-is)).
- **Shift breakdown:** rows of ours at the top of the game's own list, in the game's look. The screen in front of it goes.

| Name | Amount | $ |
|---|---|---|
| Each player, the best first | 2 kills, 1 death | their pay |
| *under it, quieter:* Salvaged $5,823, destroyed $3,352, 1 accident | Clones: own $800, of kills $1,200 | -2,000.00 |
| *quieter:* Unclear who: Salvaged $5,408, destroyed $12 | | |
| EMPLOYEE REMAINS, SCRAP VALUE | X 2 | 10.00 |
| Team | 2 kills, 3 deaths | the team's pay |
| *under it, quieter:* the same sums for the team | | |
| Most valuable employee: who | Salvaged less losses and clones | what they were worth |
| Least profitable employee: who | Salvaged less losses and clones | what they were worth |

- **Every number of the old screen is still there** (the planning session, 2026-12-25). Accidents and clones are only named when there were any.
- **In Free Play** there is no pay, so the value in a player's first row is what they salvaged.
- **"Unclear who"** is there when nobody is known to have done something. **The remains** are for bodies in the furnace. That row gets its numbers when `claude/bodies-burn` is joined: one line, `TeamScreen.Lines`.
- **How many rows:** nine with two players, when both stand out and something is unclear, and thirteen with four. The window shows seven or eight (runs 63 and 64, 26 December 2026). So the last of ours and all of the game's own are below its edge, and the list has the game's scroll bar. The owner has the pictures: nothing is cut before they have answered.
- The `$` stands in the game's row already. It goes where there is no value.

## Which of the game's classes

| Class | What we use |
|---|---|
| `JobBoardScreenController` | `ShowJobBoard` fills the board. On a guest's PC we fill it instead, through the game's own `AddCard`. Claiming begins in `ClaimNewShipButtonClicked`, and there a guest's pick becomes a vote, before any question is asked. `SetupCurrentlySelectedShipForSpawn` is what takes a claimed ship and **sells the player's own**, for every card, also that of the ship in the bay: it is locked while the host's cards are there. Going on with the ship in the bay never comes by it. Without that lock the cards don't show. Both are stopped even without the cards (`Choosing.cs`, below) |
| `ShipCardController` | One card. The game goes through the hidden ones too, so none keeps a ship whose pictures we have let go of |
| `ShipPreview` | What a card and the details beside it read. The game reads one from the bytes that the host sent, as it does for the ship that is shared. It is only looked at: no ship is built from it |
| `PostMissionScreen` | `UpdateSalvageableEntries` makes the rows and then the list as high as they need. We add ours in the next frame, and the height of ours. On the screen the layout then makes the list as high as its rows really are: about 52 each with money, 39 without |
| `PostMissionSalvageableUIEntry` | One row |

## What a guest's PC gets

**A new message, `Board`, from the host to all.** It goes out when the list changes and when somebody joins, not every second (`src/Core/HostBoard.cs`). It says whether the host is in a career, whether there are ships to show, the host's rank, and at most 25 ships in the host's order. Each has:

- its key, the same as for votes
- whether it is an ordinary one, one of a new rank, one with less danger, or the one in the host's bay
- **the ship as the game itself keeps one that isn't built yet,** about 7 kB before it is zipped. The mod already sends the shared ship this way

The first plan was to send each word and number on the card by itself. The game's own bytes are better: everything on the card and beside it is there, each PC shows it in its own language, and a guest's PC reads it with the game's own code. The pictures come from each player's own game; none are sent.

What can't be right is refused as a whole, as with the other messages. `Crew` keeps the names of the ships, for the panel.

## What is never written

- **Nothing of the host's goes into a guest's profile.** The game saves the career from the profile's lists of ships, never from the cards. We only fill cards.
- **The guest's own list comes back** by letting the game fill its board again: after leaving, when the host is gone, when the part is switched off and when it breaks. Nothing has to be put back, as nothing was taken away. If the game can't fill it then, the host's ships that are still on it stay locked.
- **A guest can't claim a ship while they are connected and the host is in a career,** also not one of their own, and whatever is on their board. Whoever wants to play their own career leaves the session first.
  - The button says why: the host chooses, and their list is on its way, or can't come.
  - **As long as nothing is known, it is stopped too,** as right after joining. The host says in `Board` whether they are in a career, also while they are loading it and when their own part of this is off. Without that word, it is free only when the ship they share is one of Free Play.
  - A shift on the guest's own ship isn't a claim: the game starts it in another way. That works as before.
  - The rule is `Claims` in `src/Core/HostBoard.cs`, and `src/Choosing.cs` asks it. It is no part of the cards, so it holds when they break.
- **The rows only show numbers.** Pay, debt and XP are worked out before, as now, by code that this doesn't touch.

## When something changes

| What | Then |
|---|---|
| The host's list changes | An open board is filled again. What was selected stays selected if it is still there. A vote for a ship that is gone no longer counts |
| Somebody joins late | They get the newest `Board` at once. Until its ships are read, one after the other, they see their own board and can't claim anything on it |
| The host is at work | The last list stays. Who picks a ship is told that they can vote when the host is back |
| The host is in Free Play or in the main menu | There is no list of theirs, so each guest has their own board and can claim on it, as now |
| The guest has never been in the host's current ship | Its card is there without the bar of what is salvaged |
| The host has a training or a ship of the story | The guests see only the current ship. Those are the host's own, as now |
| One ship can't be read | The others are there, and one line goes into the log |
| A `Board` that can't be right | It ends the connection, as every bad message from a host does. So the guest is out of the session, and their board is their own |
| The host starts to host at work | The guests see their own board and can't claim. The ships come once the host is in the Hab |
| Numbers come in after the shift's end | The rows change in place, and the best one stays the first |
| **An error in any of it** | The game's own board or breakdown stays as it is, and one line goes into the log. Nothing can be claimed on that board. The host decides about the ship in any case |

## Ready

- Once everybody is ready, a countdown with more than 3 s left drops to 3 s. One that begins by itself takes 3 s, as it only begins when everybody is ready.
- The host's Start still takes 10 s while somebody isn't ready.
- If somebody is no longer ready, it stops as before: the one that began by itself stops, the one that the host started goes on. One that has dropped to 3 s goes on from there.
- When it is over, the shift starts, whatever a player still has open in the Hab. The pause menu and a question that the game asks, such as whether to claim a ship, are closed first, on every PC, and that question counts as not answered.
- The game's countdown sound lasts ten seconds. One of 3 s has a short tone for each second instead, as [planned](sound-and-ui.md#the-end-of-a-shift-pay). One that drops keeps the long sound until it is over.

## How it is tested

- **Offline:** the countdown (`ready`), `Board` there and back and bad ones refused (`ready` and the tests of the messages), when a guest may claim, in all 48 combinations (`ready`), and the words and order of the rows (`team`). That the stand-in host of P 64 waits with its first countdown until the guest's test is done is in `standin`.
- **In the game,** on copies of a career: P (63 and 64) and Q (66 and 67). P 63 records the host's `Board`, and the stand-in host of P 64 sends it: the guest's cards have the host's ships, a pick is a vote and is marked, picking again takes it back, claiming one all the same changes nothing, the career's own lists are the same before and after, and the own board comes back, on which a claim is stopped as well, also one with the card of the ship in the bay. At the end of each shift the rows must say what the news of that shift says, with room for all of them in the list. After the first shift of 63 and 64 the scroll bar is pulled down, and the last row has to be in sight.

## What others have to know

- The host's cards are a feature of their own, `ShipBoard`, with one line each in `Core\Protocol.cs` (140), `Core\Messages.cs`, `Core\Features.cs`, `Core\TurnedOff.cs`, `App\FeatureList.cs` and `Plugin.cs`. When it breaks, the ready-up goes on.
- **`P 64` needs a new recording from `P 63`.** An older one has no `Board`.
- A second reader goes over the board, the claim and the end of the shift.
