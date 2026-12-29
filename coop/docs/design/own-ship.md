# A player's own ship, when another one takes its place

The game keeps one half-finished ship for each career, in one file, and writes whatever is in the bay over it. After a host's ship,
nobody asks about the one in that file. So the mod keeps it elsewhere first (`OwnShip` in `src\Core\Backups.cs`), watches how the game's
writing ends, and says so (`BeforeShipSave` to `SaveEnded` in `src\Campaign.cs`).

This page has every state that can be in, and every way on. **Change the table first, and the code after it.** Three rounds of mends
without it each left a hole in another corner.

**A** is the player's own ship from before, **B** the one that is saved now, **C** yet another. None of it happens before this player
has followed a host, and a host's ship is never written.

## The states

| | In the career's file | Kept aside | Remembered |
|---|---|---|---|
| **1 Settled** | a whole ship, or nothing | older ones, for good | the ship that was written last, or none |
| **2 Being written** | A, half of B, or nothing | A | B, the file, and where A is kept |
| **3 Not put back** | half of B, nothing, or A itself | A | the same as in 2 |

2 and 3 remember the same, as the question is the same: did another ship take A's place? In 3 the last answer was no, and A couldn't go
back. What is in the file then is never worth keeping: it is what a failed save left, or A, which is kept already.

## The ways on

| From | What happens | Then | The player hears |
|---|---|---|---|
| 1 | The ship that was written last is saved again, or one that was loaded from this file, or the file isn't there | 1. Not watched: nothing of theirs hangs on it | nothing |
| 1 | Another ship is saved, and A can be copied, or moved. Before a move, the log says where it goes | 2 | nothing yet |
| 1 | Another ship is saved, and A can be neither copied nor moved | 1. The game may not write | it isn't saved, when it is tried again, A is in its place |
| 2 | Written | 1, with B in the file | B took A's place, and where A is |
| 2 | Failed, and A never left the file, as the game couldn't open it | 1, with none remembered. The copy goes | it couldn't be saved, when it is tried again, A is in its place |
| 2 | Failed, and A can go back | the same | the same |
| 2 | Failed, and A can't go back, as another program holds the file | 3 | it couldn't be saved, when it is tried again, where A is |
| 2 | The game saves again before it has answered | 2. Nothing is copied, and its first answer counts: it holds the file alone while it writes, so the second save can't get at it | what 2 says then |
| 3 | B is saved again, or C that was claimed meanwhile | 2, with that ship. Nothing is copied | what 2 says then |
| 3 | The career is continued from its file, so A was still in it | 1, with that ship. A's copy stays | nothing |
| 3 | Another career's ship is saved | as from 1, with that career's file. A stays where it is kept | what 1 says |
| 3 | Someone took the kept A away, to put it back by hand | as from 1, so what is in the file now is kept | what 1 says |
| any | A host's ship, or there is no career | the same as before. Not watched | nothing |

"When it is tried again" comes before anything about where A is, and only if there is a next time: on the way to the main menu there is none.

## What was tried

- The table as a small model outside the game: every order of five events (10 ways for a save to end, claiming, following a host, the main
  menu, another career, a kept ship put back by hand), and 300,000 random orders of 14. A or its copy was always there, and no message was
  untrue. The code before this mend failed after two events (2026-12-24).
- Offline tests, for each way on from 3 and most of the others: the group `backups`.
- In the game, on 24 December 2026: S 75 to 77 passed ([the runs](../game-tests.md#mended-by-reading-then-seen-in-the-game)).

## Left as it is

- When B was saved well once, and a later save of it fails, half a ship is in the file and nobody says so. That is the game's own flaw, the same
  without the mod.
- Once a player has followed a host, each later ship of their own is copied until the game is closed, also when the game has asked about the
  old one. That costs a little room on the disk and loses nothing. Stopping it sooner would be one more state in the table.
- `Follow` doesn't forget which ship was written last. The game may save the ship in the bay once more before the host's comes, and it would
  be kept as if another one took its place. A test holds this.
- After a crash while the game writes, nobody tells the player at the next start that A is kept. The log and the README do.
