# Ship builder: rules for agents and contributors

[The rules for the whole repository](../AGENTS.md) hold here too. The mod's first author brings its source in by a pull request, and writes down here what holds for this mod alone: how to build it, how to test it, what to read first.

What it should keep to, so that both mods work side by side:

- Its files stay in this folder, and it builds a DLL of its own. `tools\check.ps1` at the top gets a line that builds and tests it.
- The files that know nothing of the game have offline tests, and those run on GitHub too.
- It asks the co-op mod for `ShipCoop.Coop.Instance` and `PanelOpen`, so those two keep their names.
- Both mods hook into how the game loads a ship (`TearDownAndLoadLevelWithShipPreviewAsync_Internal`). A change there is tried with both.
- Nothing of the game goes into git. Lists of the game's pieces are better made on each player's own PC.
