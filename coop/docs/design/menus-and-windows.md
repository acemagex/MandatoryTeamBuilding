# Menus, other windows and long frames

What goes on while a player isn't looking. The owner, on 2026-12-25: "I'd rather have a more robust system that doesn't rely on my screen settings to determine game state."

**The rule:** what a PC owes the others never waits for a menu, the shop, a message window, another window in front, or a long frame. That is hits, deaths, kits, grips, votes, the countdown and every answer. Only what the player sees or steers may wait, and whoever comes back finds the state as it is, and not a pile of old news.

## What happens with others in the ship

| The player is | The game | The player |
|---|---|---|
| in the pause menu | goes on, and so does the shift's clock. ["SITE REMAINS ACTIVE"](co-op-menu.md#the-crews-line-in-the-pause-menu) says so there, or a message, once, if that line can't be made | can be dragged, thrown, hurt and killed |
| in the shop, or at a message window | goes on | can be hurt and killed. The game itself holds the body still there (it is kinematic), so nobody can drag, throw or push them |
| in another window | goes on, and doesn't pause. A sentence says so when they are back, once | steers nothing: every key counts as let go, a tether that was being placed is given up, a grapple lets go of a player. The mouse is free. They can be dragged, thrown, hurt and killed |
| in the menu when the time runs out | closes the menu first, then ends the shift | sees the end screen |
| a guest, and on the death screen as the host ends the shift | goes on | their next spare comes, and they see the end screen. Within the first second of it that waits until the screen is there |
| on the screen that says their last life is lost | goes on for the others, but nothing more is done for this player: no end of a shift, and no next ship of the host's | reads it, and its button leads to the main menu. The game has deleted their career by then, and the way home from an end screen would save it again |
| hosting, and on the death screen of a career | goes on, and so does the shift's clock (the owner, 2026-12-26). When the time runs out there, the death screen closes first, as with its own button | sees the end screen |
| in the Hab, with the menu or one of the game's questions open, when the next shift starts | closes both first, then starts the shift (`Game.ClearHab`) | is at work with the others. A question left open decides nothing |

Alone, the game does what it always does. When the last of the others leaves while this player is in another window, the game pauses then. When somebody joins a game that is paused for another window, it goes on. Steam's overlay counts as another window, as it does for the game.

## How

- `src\RunsOn.cs` has all of it: `Together` (others are in this ship, and it is shared), `Away` (another window is in front), `LeaveDeath` (closes the death screen before the shift ends) and `LastLife`. `src\Core\PauseHeld.cs` decides when a pause is kept back, left or made up for, and has the offline tests (group `window`).
- **The keys** go by the game's own option for that, which is off as it comes: while the player is away with others in the ship, it is on. The game asks for it in three places, and `RunsOn.AskUs` has them ask us instead; the option itself [must not be patched](../../../docs/lessons.md#the-game). The game then unloads all of its keys, and tells each tool in that one frame that its key was let go. Blocking the keys with `Controls.Off` would leave a key that is held down as it was, and the game lifts such a block at the next change of state.
- **`Doing.MyBody()`** (in `Gear.cs`) gives this player's body in `Gameplay`, `Paused` and `NIS`. What the player's hands do (tool, jets, brake) counts only in `Gameplay`.
- **Whoever posts a state or starts a load** for a player calls `Game.LeavePause` first ([why](../../../docs/lessons.md)).
- **Whoever closes the pause menu for a player** calls `PausePages.CloseMenu`, as `Game.LeavePause` does, and never the game's `HidePauseMenu` alone. The player may have OPTIONS or another of its pages open, and then the pause key would do nothing until another ship is loaded.
- A new part of the mod never asks for `Gameplay` alone when the question is whether something may happen to a player. It asks that only for what the player does with their hands.

## What still waits, on purpose or not

- The shift's clock stands still while the host reads that their last life is lost, as in the game (see above). The same when a work order failed, as the ship is loaded anew from there.
- A push or throw that was being charged with F goes off when the window changes, as it does in the game when the pause menu comes: at once, or two frames later. By then the grapple has let go of a player, so it is a push at whoever is in front, who may be the same one. Which of the two comes depends on whether the game's controls or its grapple have their turn first, and that can't be read in the code. Nothing stays charged in either case.
- With a PC that hangs, everything on it hangs. What happened to its player meanwhile counts as soon as it goes on, also when it is the host's. The others go on without it: its sounds stop after 1.5 s, its player is gone from the ship after 4 s, and its tethers after 7 s. The connection lives on threads of its own, and is given up after 10 s without a word.

## What shows it

The [runs](../game-tests.md#the-runs) Away 220 to 222 and AwayShift 223 and 224, the last two also for the start from the Hab. They tell the game's controls that the window lost the focus, just as Unity does, so everything after that is the game's own way, and nobody has to switch windows. A hang is the game's main thread held for 1, 3 and 10 s.

To try by hand, as no run has a hand for it: holding a tether's key or a part, and then alt-tabbing. (A charged push has been followed in the code: see above.)
