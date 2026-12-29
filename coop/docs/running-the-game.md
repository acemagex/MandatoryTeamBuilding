# Tests that start the game

They play the real game by themselves, with a stand-in as the other player. They take over the screen and the mouse for some minutes, close the game again, and compare your saves before and after. Ask the person at the PC first, unless they have told you otherwise. What each run proves stands in [Tests in the game](game-tests.md).

## On any PC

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

`test\game-run.ps1 E,L` makes several runs in a row. It installs and restores by itself, keeps what each run said in `local\game-run\`, and stops when somebody opens another game. `-List` says what there is.

**So far it only works on the owner's PC.** It asks a list there which other programs of theirs are busy, and starts nothing without an answer. Until that is mended, use the way above.

## Always

- One game at a time. Leave the PC alone until the game has closed itself.
- **A game window that somebody closes by hand means "stop".** `game-run.ps1` says `STOPPED BY THE OWNER`, puts everything back and ends with 6, and no further run starts. Go on only when the person at the PC has said so.
- `own saves are unchanged: True` has to be in every run.
- Sound is off, except with `-Sound`.
- The ship builder may stay in the game of whoever plays on this PC. For each run that isn't about it, its DLL is renamed to `ShipBuilder.dll.off`, so BepInEx doesn't load it, and afterwards it is back, or after a run that was killed with the next run, `-PutBack` or `tools\deploy.ps1 restore`. If another one has been put in since, both stay: the one from before as `ShipBuilder.dll.before-<time>`. Its folder isn't touched.
- After a crash of the PC the test's build can still be in the game. `tools\deploy.ps1 restore` puts the old one back, and the ship builder too, if the run had taken that out.
