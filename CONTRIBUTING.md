# Contributing

Everybody is welcome, with or without a coding agent. [AGENTS.md](AGENTS.md) has the rules, and they are the same for people.

## Set up

You need Windows and:

- [Git](https://git-scm.com/) and [the GitHub command line](https://cli.github.com/)
- Microsoft's .NET 10 SDK: `winget install Microsoft.DotNet.SDK.10`
- to build the mods: Hardspace: Shipbreaker from Steam, with [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) for Windows x64 (the version is in [versions.csv](coop/reference/versions.csv)) unpacked into the game's folder. Start the game once, so that BepInEx makes its folders.

Then, in PowerShell:

```powershell
git clone https://github.com/acemagex/MandatoryTeamBuilding.git
```

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File MandatoryTeamBuilding\tools\setup.ps1
```

It says what is missing. If your game isn't in Steam's usual folder, add `-Game "<your game folder>"`, there and for the builds. **Without the game** you can still change what is in `coop\src\Core\`, which knows nothing of the game, and run the offline tests: `coop\build.ps1 -Test`.

## Find something to do

- `tools\waiting.ps1` lists issues that are free to take, and so does the [Issues](https://github.com/acemagex/MandatoryTeamBuilding/issues) tab.
- `good first issue` is a small one to begin with. `agent-ready` says all that a coding agent needs. `needs-decision` waits for the owner: talk about it there before writing code.
- Write a comment that you take it, so that nobody does it twice.

**Something broken?** Press F9 in the game: that writes a report into `BepInEx\ShipCoop\reports` in the host's game folder. Then open an issue with the form for bugs. The report holds the players' names and what they typed, and an issue is public: replace them first.

## Send it in

1. Make a fork and a branch in it: `gh repo fork --remote`, run in your clone. One subject for each branch.
2. Commit. The hook looks for wrong links, personal paths, game files and secrets.
3. Push, open a pull request and fill in its form.
4. One of the two authors reads it and merges it. They also run the check that needs the game, if you can't.

## With a coding agent

Welcome, by the same measure as everything else:

- Let it read [AGENTS.md](AGENTS.md) and the issue first.
- Say in the form which one helped.
- You answer for what you send in: read the change yourself, and be able to say why it works.

## Your work and the licences

What you send in comes under the licence of its kind: code under [MIT](LICENSE), animations and art under [LICENSE-ASSETS](LICENSE-ASSETS), sounds as CC0. Send only what you made or may give away, and write where it comes from in the mod's `reference\assets.csv`. Nothing from the game, and nothing copied from other mods.
