{written for 0.56.0}
# Mandatory Team Building: what changed from 0.55.0 to {version}

For whoever works on the mod, people and coding agents: what is new, where its code is, and which page describes it. Players find the short list in `START HERE.txt`. The source is at https://github.com/acemagex/MandatoryTeamBuilding, and the paths here count from its folder `coop/`. The number at the end of a row is its pull request there, which says how it was checked, what went wrong, and what to look at first. How to work there is in `CONTRIBUTING.md` and `AGENTS.md`. What changed from 0.54.0 to 0.55.0 is in the zip of 0.55.0.

| | 0.55.0 | {version} (this one) |
|---|---|---|
| Build | `db1c9f3e` | `{build}` |
| Protocol | 119 | 119 |

## What is new, and where it is

| Area | What | Code | Page | Nr. |
|---|---|---|---|---|
| Story | Whoever joins in the middle of Industrial Action gets their suit back after it goes off. In 0.55.0 it stayed off halfway, and they could neither thrust nor turn until the next ship | `src/Story.cs` | `docs/design/crew-story.md` | 56 |
| Dialog | N also ends the scenes that play in the box of a message in the Hab. In 0.55.0 it stopped only the voice, and CONTINUE stayed grey until the scene was over, up to nearly five minutes | `src/BoxScene.cs` | `docs/design/sound-and-ui.md` | 57 |
| Moves | Whoever is hit in the front of the belly folds up, presses both hands on it, lets go with one after the other and straightens up, in one move of 4 s. In 0.55.0 one hand lay beside the hole and all of it took nearly 8 s. A hole anywhere else is as it was | `src/Core/Body/StomachHit.cs` | `docs/design/player-body.md` | 67 |
| Moves | Whoever leans against a wall that slants towards their feet has their pack out of it, and so has whoever flies into the hull back first. In 0.55.0 it was up to 8 cm in there, for the others to see | `src/Core/Body/BodyMotion.cs`, `src/Players/BodySenses.cs` | `docs/design/player-body.md` | 70 |
| Moves | Whoever flies into the hull bends at its surface, at any frame rate. In 0.55.0 the place lay up to 10 cm in the hull at 83 frames a second, and deeper on a slower PC | `src/Damage/Debris.cs` | `docs/design/player-body.md` | 70 |

## For whoever builds and tests

- `docs/game-tests.md` says which runs have passed, with which version, and which log to judge a run by (55).
- `docs/design/cascadeur-updates.md` has what every version of Cascadeur since 2019 brought (54).
