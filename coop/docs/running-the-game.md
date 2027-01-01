# Tests that start the game

They play the real game by themselves, with a stand-in as the other player. They take over the screen and the mouse for some minutes, close the game again, and compare your saves before and after. Ask the person at the PC first, unless they have told you otherwise. What each run proves stands in [Tests in the game](game-tests.md).

## One run

Close the game first. Then, in `coop\`, one after the other:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\deploy.ps1 install
```

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File test\run-local.ps1 -Role host
```

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\deploy.ps1 restore
```

The first one keeps the DLL that was in the game, and the last one puts it back. In between, the second can be run as often as you like, also with other options: the list of runs names them.

## Whole rounds, with `game-run.ps1`

`test\game-run.ps1 E,L` makes several runs in a row. It installs and restores by itself, keeps what each run said in `local\game-run\`, and stops when somebody opens another game. `-List` says what there is. Steam has to be open.

1. In `coop\`, make a copy of the player's saves, which every start compares with. It is good for 12 hours:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File test\game-run.ps1 -KeepSaves local\saves-today
   ```

2. Start a piece, here the one with run 35:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File test\game-run.ps1 H -Only 35
   ```

It starts when no other game is open, 8 GB of memory are free, and all programs together use at most a quarter of the processor (`-MaxBusy 0.25`). Otherwise it says what is in the way. `-Until 22:00` keeps it from running longer than that.

### What a clone can say about its PC

These are settings of git in your clone. They hold for all its worktrees, and never get into the repository.

| Setting | What it is for |
|---|---|
| `git config --add mtb.gameName "<name of the program>*"` | A game to look out for that Steam doesn't know of. One line for each. Steam's games, and big programs in the usual folders of games, are found without it |
| `git config mtb.slotList "<full path>"` | A list of who uses this PC, for one that several projects share |

**With such a list,** `node <full path> slots` has to print it, in the form that `tools\quiet-pc.ps1` describes at its top. The scripts then go by that list and not by the processor. Builds wait while somebody has the whole PC or a small test game of theirs runs, and `game-run.ps1` starts only in a gap that the list keeps for it, or with `-Place` in a place beside others. When the list isn't there any more or doesn't answer, nothing starts, as nobody knows whether the PC is free. After moving it, set the path again. Without a list `-Place` is refused, as nobody could keep one.

## Hidden, with `-Hidden`

`test\game-run.ps1 Dying -Hidden` plays the same runs on a Windows desktop of its own that nobody sees (`test\hidden.ps1`). No window comes to the front, and nobody's typing goes to the game. The pictures and the results are those of a run that is seen.

- **It never touches the mouse.** Windows has one mouse for all its desktops, so the game's hold on it reached through to whoever used the PC. In a hidden run Windows' two calls for that do nothing in the game's own process, and it plays in a window of the same size instead of a full screen (`test\game\HiddenRun.cs`, only in the tests' DLL, so never in what players get). Runs with `-Role close` open the game exactly as a player does, so they can't be hidden.
- **It is watched** 10 times a second from the visible desktop. A window of the game that shows up there closes it at once, and so does a mouse that is held, whoever holds it. The line `HIDDEN: …` says how often that was looked at, and `RESULT PASS` only with a mouse held 0 times.
- **How fast it was drawn** is in the line `FRAMES: …` of every run, hidden or not. A hidden one shows it beside the last one of the same number that was seen. Measure frame times (piece D) in a run that is seen until the two have proved to be alike.
- **Only from a session in the Claude app.** The game writes its window's size and its count of starts into the registry. What such a session starts writes into a copy of its own, while from a plain terminal it would be the player's. `game-run.ps1` looks at that first, and doesn't start there.
- **Steam has to be open and signed in.** The game is started without Steam's own start button, and about 5 seconds later Steam counts it as running. So whoever wants to play then finds a button to stop it there. That ends the test run like a window closed by hand, and after about 10 seconds their own version is back.
- **Whoever is at the PC can go on using it** (the owner, 2026-12-29), so the mouse and the keyboard don't end a hidden run, also not beside others. A game of theirs does: the run doesn't start beside one, and it ends when they open one, which is looked at every 10 seconds. It only ever closes the game that it started itself, so when they open Shipbreaker past Steam meanwhile, or in the seconds before Steam knows of ours, theirs stays open. It still has the test's build then: the mod says so in a box and closes it, and the script puts everything back at once, so that their next start is their own version. That can't be spared them: the mod loads within 2 seconds of the game's start, and putting back its DLL, settings and folder takes 5.
- **To end it by hand: double-click `End the test run.cmd`,** in `coop\`, beside the folders `tools` and `test`. Or `test\game-run.ps1 -End`. That counts as a window closed by hand: everything is put back, and nothing starts again without a new word. It only ends a test run of ours, also one that is seen, and never a game of theirs.
- **What needs the real screen needs the person's word** as before: a stream, a change to another window, the real full screen.

## Always

- One game at a time. Leave the PC alone until the game has closed itself.
- **A game window that somebody closes by hand means "stop",** and so does `End the test run.cmd`. `game-run.ps1` says `STOPPED BY THE OWNER`, puts everything back and ends with 6, and no further run starts. Go on only when the person at the PC has said so.
- `own saves are unchanged: True` has to be in every run.
- Sound is off, except with `-Sound`.
- The ship builder may stay in the game of whoever plays on this PC. For each run that isn't about it, its DLL is renamed to `ShipBuilder.dll.off`, so BepInEx doesn't load it, and afterwards it is back, or after a run that was killed with the next run, `-PutBack` or `tools\deploy.ps1 restore`. If another one has been put in since, both stay: the one from before as `ShipBuilder.dll.before-<time>`. Its folder isn't touched.
- After a crash of the PC the test's build can still be in the game. `tools\deploy.ps1 restore` puts the old one back, and the ship builder too, if the run had taken that out.
