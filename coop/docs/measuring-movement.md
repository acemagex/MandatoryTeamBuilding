# Measuring movement

Three ways to put a number on how smooth movement is. All score the same way (`test/Score.cs`): where was a thing shown, against where it was on the PC that moved it.

- **Behind**: how late it is shown, in ms. Below zero, it runs ahead.
- **Off its path**: how far it is from where it was at that earlier moment, in mm: average and worst 1%.
- **Speed wrong by**: what the eye sees as shaking, in m/s: average and worst 1%. The aim is under 0.1 and 0.4 ([targets](design/netcode-design.md#targets)).
- **Still, back**: the share of frames in which a moving thing stood still, or went backwards.

## Offline: the judge

`build.ps1 -Test judge,shared` lets up to four PCs move things along known paths and show each other's, over imitated connections. It prints how well each kind of movement is shown, and fails when a target is missed.

The clocks, messages, connection and movement maths are the mod's own. The PCs around them are imitated in one thread at made-up times: two real sessions need real seconds, and their numbers change with whatever else the PC does. So it can't see mistakes in `Movement.cs` itself, such as a stamp taken at the wrong moment. The recordings can.

## In the game: recordings

1. Turn `RecordMovement` on under `[Experiments]` in `BepInEx\config\local.shipcoop.cfg`, on both PCs, and play. With a stand-in player on one PC: `test\run-local.ps1 -Record`.
2. Get the other player's file from their `BepInEx\ShipCoop\recordings`.
3. `tools\compare-recordings.ps1 mine.csv theirs.csv`. Without names it takes the newest of the game and of the stand-in player.

**To compare two values,** such as two strengths of a pull: record, play for a while, change the value in F8, and go on in the same ship. There is a table for each stretch with the same values on both PCs, without the first 10 seconds after a change. Two runs can't be compared so well, as they never play the same ship after the first cut.

A line of a recording is: session time, what (`P1` is player 1, `G1a2b` the group named after that part), whether this PC decides about it (1) or shows it (0), place, rotation. A line with `values` says which ones aren't as usual from there on. Parts of the own PC are read at a physics step, 50 times a second at most.

Piece D of `test\game-run.ps1` records with a stand-in player: run 8 as the host, run 9 as the guest on the ship of run 8. Compare a guest with its own host only, as the same ship goes differently each time ([lesson](../../docs/lessons.md#the-game)).

**Before the shared timeline, measured on 2026-12-23,** one calm ship, 61 groups that all three runs had, twice the way of 0.19.0 and once that of 0.18.0: the speed was wrong by 0.62 and 0.64 m/s on average, against 0.85, and the path by 58 and 63 mm, against 85. The parts were a little faster in the last one. Set against each part's own speed, that of 0.19.0 is wrong by about a fifth less (likely between nothing and a third). That is less than the judge gives for turning parts, as most of what is left comes from parts that are knocked or thrown, where it gives almost no gain.

## In every log

Every half minute, below the status line, starting with "Movement:". Three numbers in a row are the typical one, the worst 2% and the worst.

| It says | Look for |
|---|---|
| shown ... ms late | the delay that everybody is shown with. "but player 2 later than that": their connection is so bad that they have one of their own |
| on their way for | about half the ping. More, or a wide spread: a bad connection |
| lost, overtaken | packets that never came, and those that came too late to count |
| steps steered, at rest | how much is followed here, and how much of that sleeps |
| mm off | how far followed bodies were from their path before a physics step: typical, worst 5% and worst 1% |
| knocked, went through something | what hit a followed body here, and what had to be let through as it was stuck |
| `Held up:`, a line of its own | a part that was stuck here and flew on where it is moved: how far off, how fast it is here and there, how many parts it has here and there (more here: something still holds it), what is in its way and who has it. At most three in half a minute, one of them only for what is over 1 m off |
| put in place so far | parts that were over 5 m off, so they were teleported. Should stay 0 |
| told before their cut was made | movement that was ahead of a cut |
| behind a cut | a guest's word about a group that had changed meanwhile |
| `Owners:` changes, shared | how often a group went to somebody else, and how often two began to pull at one part, at the host |
| pushes sent on, made late | throws and blasts against what another PC moves, and those that the group's next owner made |
| knocks told, too many, made for guests | what a guest's parts hit; more than 20 a second; what the host's game worked out from them |
| groups moving, told, had to wait | how much there was to say, and what didn't fit into the two packets of one look. That should stay 0, except after a big explosion: then [near and fast pieces go first](design/netcode/n5-small.md#near-and-fast-first) |
| the game's own time stood still for | what the old clock was off by |
| messages lay unread for | how long our own frames held messages up |
