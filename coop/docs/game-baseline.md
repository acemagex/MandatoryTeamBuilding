# Baseline: 0.19.0 in the game

What [every test in the game](game-tests.md) said about the mod before the refactor, to compare each later build with.

**The DLL:** version 0.19.0, protocol 32, build `267ebe25`, SHA-256 `020B853280C13AF21645F8532BE2A85F9D8A681719FC68267A5A736679365F8E`. It was built from `c2e8b31`, whose mod code is the same as that of main at `3222f76`. The DLL is in `local\baseline\` of the worktree that made them, and the raw results in `local\baseline\local\game-run\`, not in git.

To compare: `tools\game-results.ps1 -Folder <new runs> -Against <those>`, and with `-Patches` what Harmony patched. For piece N: `-As 59=12,60=14,61=4,62=6`.

## Results

Pieces A, B and C ran earlier on 2026-12-23, on build `827d8c57` (from `10a1527`). They still count: between that build and this one only the count of stuck parts, the moment those are put in place, and the tests themselves changed. What that could touch, a host's cuts and the same ship for the guest, ran again on this very build as runs 8 and 9 of piece D, on the ship that A plays now.

| Run | Result |
|---|---|
| 1, as run 8 | DONE. 25 cuts, 7 parts pulled loose, 5 burned, 11 of 655 loose groups thrown: the explosions had reached the reactor. The same ship in run 10, with the old movement: 12 of 149 |
| 2, as run 9 | The same ship: 851 parts and 441 groups on both, 95% within 0.077 m, worst 0.11 m |
| 4 | PASS |
| 5 | PASS: caught up after 5.0 s, longest frame 115 ms |
| 6 | PASS three times: 500,960, 17,012 and 1,068 for each of three players |
| 7 | DONE |

Pieces E to M ran on 2026-12-24, all on the DLL above. In every run the player's own saves stayed unchanged, no log has an `Error in a message` or a `Nobody receives`, and the game took 2.2 GB of memory at most (6.3 GB reserved).

| Run | Result |
|---|---|
| 12 | DONE. 25 cuts, 7 parts pulled loose, 5 burned, 12 of 162 loose groups thrown, 298 steps |
| 13 | PASS: view 8 of 8, stickers 8 of 8 and 11 of 11, the throw that flies on, pausing, both tethers. `m`: froze twice. `h`: all four lines played, two of them told to the other player |
| 14 | 15 PASS, **3 FAIL**: `Ping`, `Ping again on the same part`, `Grappled by a player, 8 taps a second`. The tests are at fault, not the mod: the ping hits whatever part is in front, and 8 taps free a player after 2.5 s, before the test expects it. The same three fail with every build |
| 16 | `Back again` twice. 812 parts and 163 groups on both, 95% within 0.003 m, worst 0.08 m |
| 18 | PASS: view 8 of 8, stickers 8 of 8 and 11 of 11, pausing, both tethers. `u`: 16 usable things, 1 door. `p`: the reports are there |
| 19 | 20 PASS, **1 FAIL**: `Grappled by a player, 8 taps a second`, as in 14. Here both pings on a part passed |
| 23 | `without loading: True`, after 0.1 s, all 802 parts match |
| 24 | **No result.** The host left 1 s after connecting, when the game wasn't in the main menu yet. So no ship was loading, and the test waited for one until it was closed. The load begins 7 s after connecting and ends 13 s after |
| 25 | DONE. The part goes to the other player in the moment one lets go; melted, it is gone after 3.0 s, salvaged at once. 12 cuts through the same parts, 3 requests refused, 10 second cuts, 4 of 4 melted |
| 33 | DONE. 22 explosive parts set off, 831 parts in 515 groups, 603 steps |
| 34 | PASS twice: 3 m away pushed at 0.12 m/s, 60 m away not at all. Of the 603 steps none different, none without a part; 58 parts lost here first, the host agreed on all 58 |
| 38 | DONE. 1174 parts in 649 groups, 598 steps |
| 43 | PASS: noticed after 10.1 s, the other player back 0.2 s after the end. 857 parts, 27 steps, none different |
| 44, 45 | `TOTAL 13 of 13 ships matched` |
| 46 | 28 PASS, **1 FAIL**: `Radiation on the HUD: none`. The test is at fault, not the mod: it can't pass. The game lights this one icon only for a cloud near the player (`PlayerElementalHistory`, which only `ProximityResolverBase` writes), and the test gives the player the dose without a cloud. Burning, frozen and electrified it reads from the player, so those pass. The first author's content (`claude/friend-content`) no longer judges this line, and looks at the icon in a real cloud, with `-Share F` |
| 47 | OK for the air (twice) and the fires (at most 9 burning, 8 live), PASS for what hurts the host (three times). **41 times `NullReferenceException at SalvageableSystem.DestroySalvageableRewards`,** at 47.8 s: the game's own flaw, found by reading its code. A broken canister of thruster fuel is destroyed a second time. 41 frames, 0.66 s. No pay or part lost, one coolant canister missing from "destroyed". Only by chance: 1 of the 52 logs that are kept has it. Mended after the baseline (`Campaign.BeforeLostValue`) |
| 48 | OK for the fires (at most 27 burning, 9 live, some missing in 9 of 266 looks) and the air (0 rooms unlike the host's at the end). PASS for what hurts the guest (twice). `Out` SKIP: no part was far out. The same 980 parts and 420 groups as the host |
| 50 | PASS seven times. Paid 791,517, then 10,354, then 42,501: half of the team's each time |
| 51 | PASS in all 19 lines. The same pay as the host in all three shifts, also when the guest's shift ended early |
| 52 | No FAIL. Went on in the Hab with the saved ship (434 parts). Paid 227,858, then 283, then 20,381 |
| 58 | 3 visible, then 2 |

**Not made yet:** 24 (see there), 49, 57, and 15, 17, 22, 26, 27, 29 to 32, 35 to 37, 39 to 42, 54 to 56. Until then a later build can't be compared in these. The same goes for 14, 19, 22 and 60: their tests of pings, grappling and bumping were repaired after this, so they need one more run of the build to compare with.
