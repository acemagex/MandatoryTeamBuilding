# Steps R4 to R7, ready to carry out

One page for each step of the [refactor plan](../refactor-plan.md), written 2026-12-23 against branch `claude/refactor-frame-1-3e24cb` at `cbe5249`, where R3 and the new compiler are done (`src\` is the same at `a161ec3`). Each has every place that changes, commit by commit, the new code as a draft, the traps, and how to see that nothing broke.

| Step | Page | Commits | Time of a session | In the game | Risk |
|---|---|---|---|---|---|
| R4 | [The tests in a DLL of their own](R4-test-dll.md) | 5 | 45 min | 27 min, before and after | Low |
| R5 | [One table for all messages](R5-message-table.md) | 5 | 1 h | 1 h | Medium: three messages come in no run |
| R6 | [One contract for all features](R6-features.md) | 21, then 6 more | 4 h | 3 h, with everything once | Medium, high for pay and sharing |
| R7 | [Following the host, loading a ship](R7-following.md) | 5, then 6 more | 2 h | 1 h 5 min, then G2 with 2 h 25 min | High: this is joining |

Step 15, built later: [`Sharing` in parts](R15-sharing.md).

**Reviewed:** a reviewer for each page went from the code to the page, and what they found is worked in. R6 and R7 changed the most, so another one checked those corrections. All four are built, and their pages say what was different.

## How to use a page

1. Rebase onto the merged step before. Search by the text and not by the line number.
2. One commit after the other. Each builds and passes the tests, so any of them is a place to stop.
3. The offline tests that a page puts first go in first, on the old code.
4. A list of places that turns out wrong gets corrected in the page, in the same branch.

## Where the plan should change

| Change | Why |
|---|---|
| **The order R4, R5, R6, R7 stays** | Each takes lines away that the next one would have to carry along. R5's inbox is what lets a feature bring its own messages, and R6 takes sharing's beginning and end out of the loading before R7 moves it |
| **R6 in two branches:** all features and small parts, then telling the others with a test in the game | The first doesn't change what travels. The second has protocol 101. In between, everything works, but only the PC where something broke knows it |
| **`Ship.Now` moves from R7 to R16** | After R6 none of the six `sNow` can outlive its ship. The files are opened in R15 and R16 anyway |
| **Mending faults is a commit of its own, after the run that shows that nothing changed** | Otherwise nobody can tell a fault mended from a fault made. R6 and R7 each end with one |
| **After G2, R15 first** | Netcode step N2 waits for it, and most of what the players notice waits for N2. The other two lanes have nobody waiting outside of them |
| **Small mends from the bug hunt go in before R4, or after R7** | In between they touch lines that are moving. What belongs to a step is in the table below |

**What can run beside R4 to R7,** as it touches none of the same files: `Core` files of the netcode with their tests (after R5's commit 2), the rig's own new files, animations, sounds, and everything in `docs\`.

## What the later steps and the netcode can rely on

| For | What is there after R7 |
|---|---|
| Everybody | `src\Core\` is free of the game, and every build proves it. A file for `Core` only has to lie there: **`test\NoGame.props` counts nothing any more after R5**, so the netcode pages' "its number changes too" is out of date |
| Everybody | A new message is a number, a line in the table, a class, and a receiver, or a `case` in `Sharing` when it changes the ship. The tests name what is missing |
| Everybody | A new feature is a class with a beginning and an end, and a line in the list. What happens when it breaks is decided already: off for the ship, everyone is told, and one odd message only costs that message |
| R8 host rules | `MyRules()` and `Rules.To(Level)` are the only two ways for a rule into a ship |
| R9 connecting | Four calls connect it to the ship: `Begin`, `Welcome`, `HostGone`, `Disconnected` |
| R10 menu, R17 looks | `Features.Off` and `Flow.Stuck` say in words what is off, and why somebody isn't in the ship. Each feature draws in `DrawHud` or `Draw` |
| R11 measuring | The one `Turn(...)` around each part of the frame is where time can be taken. "mod: moving parts" holds bumping too from R6 on, so it can't be compared with older numbers |
| R12 player figure | `Who(frame)` leads from a message to a player, `Joined` and `Left` are where one comes and goes, `ForgetPositions` is the only call from the ship |
| R13, R14 | Grappling and harm are features. Hits are judged after all players were moved, and in one place |
| R15 `Sharing` in parts | `SharingFeature` is all that the rest sees. Its inside can be cut up without touching `Coop` |
| R16 state per ship | `Flow.Here` is made anew for each ship |
| N2 timeline | Ways to travel are a column of the table. `Newest` for a second kind needs a place for each kind and player in `Session.Peer`, and what travels loosely isn't passed on loosely yet, but for `Pose` |
| N3 events | One more column in the table is one more argument in `Line(...)`, and `MessageTests` can ask for it |
| N5 catching up | "Missed a change" is an `InvalidDataException` at one place and ends the connection. `NextStep` in `Following.cs` gets one more answer: ask again. **N5 also gets a known gap:** what a guest cut on their own while the connection was away is lost when they come back ([proposed repair](R6-features.md#a-guests-own-cuts-lost-at-a-reconnect-a-known-gap)) |

**What isn't there after R7:** `Plugin.cs` still has connecting, drawing, measuring and the player figure (R9 to R12). `Sharing`, `Campaign` and `Cutting` are as they were inside. Nothing is faster yet, but for a few objects less in each frame.

## Which finding of the bug hunt belongs where

The hunt of 2026-12-23 numbers its findings for each area. Those that a step mends by the way:

| Step | Findings |
|---|---|
| R5: mended before it was built | cuts C3 and net N4 (a guest who comes back loses the sharing), flow F2 B (keeps old rules) |
| R6 | cuts C1, C2, pay P3, move S4 (sharing or pay breaks: for good, and the guests are stuck). perf L1 (looks off until a restart). perf L4 (errors in drawing and chat). move S1 (tethers of someone who left). move S3 (nobody can pull you without sharing). cuts S5, move S9 (numbers given out again) |
| Mended with the first author's content | flow F2 A and C (rules other than in the menu) |
| R7, commit 6 | flow F1 (never followed again after the menu), F4 (a failed load says nothing). Found by the review: a guest who had joined again before going to the menu is loaded in without the history, and one whose host leaves during the load follows nobody |
| R9 | net N1, N2, N5, N7, N8. flow F3 (the chat opens minutes later) goes with R10 |
| None: small mends of their own | hazards H1, move M1, M2, pay P1, P2, net N3, flow F5 |

## Open questions

| For | Question | Suggestion |
|---|---|---|
| The planning session | A protocol number for R6, telling the others (`TurnedOff`) | Given: 101, and `Msg` 100 ([numbers](../../build-order.md#protocol-numbers)) |
| The planning session | The netcode's N2 and N3 each need a number too, and new entries in `Msg` | In the order of merging. `Msg` numbers only at the end of the list |
| Decided 2026-12-24 | A guest left the host's ship for the main menu. R7 tells them how to come back. Should there be a button "Back to the host's ship" in the F8 menu? | Yes, with R10. It only has to connect again |
