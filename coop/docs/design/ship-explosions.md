# Why the same ship explodes differently each time

An investigation of 2026-12-23, from the logs and recordings of earlier runs and from the game's code and data. The game was not started for it.

Each statement says how it is known: **code** (read in the game's code or ours), **data** (read in the game's asset files), **log** (seen in a run's log, recording or change file) or **guess**.

## In short

- **All the runs exploded, not just one.** The three runs of ship 873261597 had 6, 6 and 13 blasts. The first five are the same in all three. In one run the chain then reached the reactor, and that made the wreck. (log)
- **Our own test lights the fuse, every time.** Its cut 19 goes through the reactor's housing, and its cut 25 through a large fuel tank. In this game, cutting an explosive sets it off. (code, log)
- **How far it then goes is the game's own chance.** The ship's seed fixes which parts there are and where. It doesn't fix how they fly once the air rushes out, how long the pause between two blasts is, or how a part shatters. In one run a loose cabinet, itself an explosive, drifted up to the bare reactor. (code, data, log)
- **It isn't a fault in what our mod sends,** and nothing that players get needs fixing. The guest's copy matched the host's in every replay. (log)
- **Host and guest can't see different explosions because of this.** The host decides every blast and the guest only shows it. (code, log)
- **For N2:** let the test leave explosives alone, and never compare two runs part by part: compare each guest with its own host. No game run is needed before N2 starts.

How sure: that the test's cut starts it and that chance decides the rest, very. What exactly set off the decisive cabinet in the big run: likely, not proven ([below](#the-one-open-point)).

## The runs

| Name here | Run | Blasts | Loose groups after cuts, pulls, burns | At the end |
|---|---|---|---|---|
| **Calm 1** | piece A, run 1 | 6 | 34, 243, 158 | 801 parts, 155 groups |
| **Calm 2** | piece D, run 10 (old movement) | 6 | 34, 232, 151 | 799 parts, 150 groups |
| **Big** | piece D, run 8 | 13 | 33, 252, 657 | 851 parts, 441 groups |

All three: ship 873261597, `-Role host -Share a -Record`. The 655 and 149 in the old lesson are Big and Calm 2, counted a moment later. A fourth run, of ship 245757639, had 17 blasts, the first at 4.4 s, long before the test burned anything. What set that one off wasn't traced. (log)

Times below are seconds after the stand-in player logged "recorded ship".

## Event by event

| Time | What | Same in all three? |
|---|---|---|
| 0 to 2.3 | Three loose things drift | Yes, to within 6 cm |
| 2.3 to 2.6 | **Cut 1.** Eleven things or more come loose within 0.1 s, as the air rushes out (guess) | The same cut. 0.05 s before it, all bodies are still within 5 cm of each other |
| **0.2 s after it** | Loose things fly through the ship | **No. This is the first real difference:** typically 0.3 to 0.6 m apart, and over 1 m after about a second |
| 5.9 to 6.5 | First fire, near (-9, 3, 15) | The same three parts in both calm runs. Not on record for Big |
| **6.2 to 6.5** | **Cut 19** goes through the reactor's housing. Its shell is lost, and the core is live from then on | Yes. For Big only the loss of the shell is on record |
| **7.3 to 7.5** | **Cut 25** hits the fuel tank `f877fccb...`. It isn't cut, but counts as destroyed at that moment | **Yes** |
| 7.7 to 7.9 | **Blast 1,** 0.1 m from where that tank was | Yes |
| 8.0 to 9.9 | Blasts 2 to 5 | Same kinds, same order, up to 2 m and 0.4 s apart |
| 9.3 to 12.5 | The test burns parts | **No.** Two in Calm 1, four in Calm 2, two in Big, and not the same ones |
| 11.7 | A hydroponics cabinet's fuse starts, and it blows up at 11.9 | **Only in Big** |
| 12.0 | The fuses of the oxygen can, two more cabinets and the reactor core start | **Only in Big** |
| 12.1 to 14.2 | The reactor's blast, then six more | **Only in Big** |
| 14.5 and 15.9 | A coolant tank bursts, and the fires are out | Calm 2 and Calm 1 |

All from the logs. **The old lesson was wrong: burning a part didn't start the explosions.** The first three blasts come before the test's first burn in every run.

**How the tank was found:** the test takes 25 parts at even steps from the list of cuttable parts, sorted by name (code). With 802 parts, its 25th is number 776 of the list, counted from 0, and that is `f877fccb...`. The other cuts that can be seen in the change files fit the same formula exactly. This one never shows as a cut, and the blast follows 0.3 to 0.4 s later, at its place (log). In the code, a cut on an explosive is refused and starts the fuse instead.

### What blew up

The `Blast` message carries the push and reach for players, and in the game's data each kind of explosive has its own pair. That names them (data and log):

| Push, reach | Kind | Calm 1 and 2 | Big |
|---|---|---|---|
| 5, 10 m | Large fire, such as a big fuel tank | 3 | 4 |
| 0.5, 0.5 m | Very small, such as an oxygen can | 2 | 3 |
| 1.25, 15 m | Coolant tank | 1 | 1 |
| 1, 1 m | Small, **such as a hydroponics cabinet** | 0 | 4 |
| 7, 20 m | **Reactor** | 0 | 1 |

The ship has four cabinets, all four were destroyed in Big, and Big has four blasts of that kind. In the calm runs all four survived. That a cabinet explodes is easy to miss: about fifty kinds of part do.

## Causes, one by one

| Possible cause | Verdict | Evidence |
|---|---|---|
| **Our test's cuts** | **Yes, they start it, in every run** | Cuts 19 and 25, above. `Act` in `ShareTest.cs` doesn't leave explosives out, while `ClashTest` and `DriftTest` do (code, log) |
| **Physics after the first cut** | **Yes, the first and biggest difference** | The bodies agree to 5 cm just before the cut and are 0.3 to 0.6 m apart 0.2 s later, before any fire or blast (log). Why so fast is a guess: the cut falls at another moment between two physics steps, and collisions in the rush of air multiply that |
| **Random numbers in the game** | **Yes** | See [the dice](#the-games-dice). Nothing in the game seeds Unity's generator (code) |
| **Frame rate** | **Yes, small** | Fuses count down by frame time, then wait three frames. One blast per frame at most (code). Every run had frames of 130 to 210 ms (log) |
| **Fire and current** | **They carry the chain** | A live or burning part heats what is within reach, and an explosive that catches fire starts its fuse. So does one that is worn out by damage (code). So centimetres decide |
| **Pressure** | **Only as the rush of air** | The room messages change 0.3 to 0.4 s after the first cut (log). A fuse is started by heat, damage, melting, a cut or a demolition charge, and by nothing else (code) |
| **Our test's choice of what to burn** | **Yes, it adds to the difference** | `Spread` takes every n-th of a list. After the pulls that list has about 190 to 200 parts, and never the same ones, so the pick moves on by a few (code, log). The burns differ in all three runs (log) |
| **The test melting an explosive** | **It can, but didn't here** | Melting an explosive sets it off (code). A pick lands within 1% of the decisive cabinet's place in the list. But Big's burn messages, 19 in all, belong to two other parts (log) |
| **The stand-in player** | **Yes, small** | At about 6 s it grabs the first group it is told about, another one in each run, and carries it 3 m (code, log) |
| **Order of parts in our lists** | **No** | They are sorted by name (code) |
| **Our messages, the guest, the new movement** | **No** | The host needs nothing from them to decide. Calm 1 (new way) and Calm 2 (old way) went alike, Calm 1 and Big (both new) didn't (log). The versions differ a little (827d8c57 and 267ebe25) |

### I tried to break the favourite

- **"It was the test's burn."** This was the favourite for a while: the cabinet lies where the second pick lands. Two things speak against it. The stand-in counts burn messages, and Big's 19 are used up by a nacelle plug and a filter, which fit the third and fourth pick by place and vanished 3.1 s after their burns, as every melted part does. And the test works up the list, so the cabinet's burn would have come before those two, two seconds or more before it went.
- **"The clocks are off, not the ships."** Lined up on the first cut instead of the clock, the runs still split just as fast.
- **"The fire at 6 s started it."** This was the next favourite, as the fire comes first. But the first blast is at the tank that cut 25 hit, 4.5 m from the fire, one fuse after that cut, in all three runs.
- **"It is one unlucky run."** The other ship exploded 17 times. A ship with fuel tanks and a reactor can always go this way (guess).

### The game's dice

Each part gets its own numbers when the ship is made, from `UnityEngine.Random` and not from the ship's seed (code). No DLL of the game's sets that generator's seed; one third-party wireframe library does, while it builds a mesh. The ranges (data):

| What | Range |
|---|---|
| Time until a part near something live is live itself | 2.5 to 5 s; lights 0.5 to 1 s; junction boxes 5 to 15 s |
| How long it stays live | 5 to 30 s |
| Time until a junction box catches fire | 6 to 8 s |
| Time until a part burns up | 60 to 120 s; fabric 50 to 60 s |
| **Pause between two blasts** | **0.125 to 0.5 s, drawn anew after each** |
| Fuse of a coolant tank or reactor | 0.1 to 0.2 s |

The other fuses are fixed: 0.25 s for fuel tanks and cabinets, 0.05 s for power cells. Most parts catch fire after a fixed 0.25 or 0.5 s of heat. How a blast shatters a part is random as well: the first blast broke the same part into two pieces in Calm 1 and four in Calm 2 (code, log).

### The one open point

What set off the cabinet in Big? Its fuse started at 11.7 s.

- **Likely: the bare reactor core.** In both calm runs it was live from cut 19 on (log), so it was in Big too (guess). It arcs, and its field has a reach of 0.5 m (data), probably counted from its shell (guess). The cabinet had drifted to 1.44 m from the core's middle by then, measured along the core's axes. In Calm 1 it never came closer than 2.2 m, in Calm 2 never closer than 3.1 m (log). It catches fire after 0.5 s of heat, and current heats it too (code, data).
- **What speaks against it:** the cabinet had been within 1.75 m since about 9 s and at 1.49 m by 10.8 s, so the edge of the field would have to lie just there. The recordings have a gap from 9.3 to 10.7 s. A loose junction box was 1 m away as well, and whether it was live isn't on record. Damage from a knock is possible too.

The answer changes nothing in what follows. Big's change file, which would have settled it, was overwritten by run 10.

## Host and guest

**A guest sees the host's explosions, whatever its own dice say.**

- On a guest, nothing of the ship catches fire or goes live unless the host said so, and explosives never do (`BeforeCatches`, `BeforeCharged` in `Fires.cs`). Should one still go off, `Defuse` in `Sharing.cs` takes the blast away. (code)
- Cuts, losses, joints and the flash come from the host as messages. (code)
- **The replay of Big:** 851 parts, every group the same, at most 0.11 m apart, 13 blasts shown, none that the guest had to stop. The replay of Calm 2: 799 parts, the same fingerprint, at most 0.06 m apart. (log)

The guest's own dice, for fuses and ignition, are different from the host's. That is harmless as long as the host decides. (code)

## What follows for N2 to N5

- **N2, the shared timeline.** Two host runs never have the same parts in the same places after the first cut, blasts or not. So:
  - Score each guest against **its own host**, as `compare-recordings.ps1` does, and compare only those scores.
  - Use a calm ship (below), and check that both runs had about as many groups moving. With recordings from before that, use only the stretch from the first cut to the first blast, about five seconds.
  - For one and the same movement twice, replay one change file twice. It keeps the format it was recorded in, so this can't set the old way against the new.
- **N3, beams and cuts on it.** A guest can't work out a chain by itself, so blasts and all they do have to come from the host. A blast, its cuts, its losses and its broken joints belong to one moment and must be shown at one moment. Big is the hard test: 355 shared changes in about 5 s, 246 cuts in the whole run.
- **N4, who owns what.** Two things to decide:
  - The host judges heat and current by where *it* has a part. A guest who carries a tank past a live reactor may see it blow up a few centimetres early or late. That is acceptable. (guess)
  - **A blast has to push the parts a guest owns.** `Blast` carries only the push for players, not the one for parts, and the host's push has no effect on a part that it only follows. Either the owner gets the push in the message, or the host takes the part back at the blast. (code for the message, guess for the rest, as N4 isn't built)
- **N5, a guest that missed a change.** A chain is the worst moment to miss one. Test it on a recorded chain, not on a calm ship: today's test makes one every time, so keep a recording of it before changing the test.

## The fix, for the tests

Nothing needs fixing in what players get. These are for the tests, in the order of their worth. **None of the code has been compiled or run.** It is C# 5.

### 1. A calm ship: `run-local.ps1 -Calm`

Takes the explosives out before the first cut, so that no cut, burn or fire sets one off, whoever makes it: the stand-in player asks for ten cuts of its own and can't tell which parts explode. Fire, current and air stay as they are, so parts still fly differently, but there is no wreck.

```csharp
// ShareTest.cs, on the host, before Act. For tests that compare runs: a reactor makes two runs of one ship into two ships.
public static int Calm()
{
    var calmed = 0;
    foreach (var part in Cutting.All().Select(p => p.Value).ToArray())
    {
        if (!Explodes(part)) continue;
        part.EntityManager.RemoveComponent<ExplosiveComponent>(part.Entity);
        calmed++;
    }
    return calmed;
}

public static bool Explodes(StructurePart part) { return part != null && EntityBlueprintComponent.IsValid(part.EntityBlueprintComponent) && part.EntityManager.HasComponent<ExplosiveComponent>(part.Entity); }
```

`run-local.ps1` writes `calm=1` into the plan, and `AutoTest.cs` calls it and says how many it took. `Explodes` then replaces the two copies in `ClashTest.cs` and `DriftTest.cs`. To check in its first run: that `Calm` finds explosives, and that no blast follows.

### 2. The same parts in every run

Without `-Calm`, the least that helps is one condition in `Act`: `Parts(p => p.CuttingTargetable.IsCuttable && !Explodes(p))`. For the burns, pulls and throws, pick by name from the uncut ship instead of by place in a list that changes. `PartNames.Piece` serves as a mixer.

```csharp
// The uncut ship's parts in an order that depends only on their names. Taken before the first cut.
static ulong[] Order(int seed) { return Cutting.All().Where(p => !Explodes(p.Value)).Select(p => p.Key).OrderBy(n => PartNames.Piece(n, seed)).ToArray(); }

// In Act, in place of the Spread for burning: the first six in that order that can be burned now.
foreach (var name in order.Where(n => coop.Share.SafeToMelt(n)).Take(6).ToArray())

// Sharing.cs. Melting takes the whole group, so none of it may explode.
public bool SafeToMelt(ulong part)
{
    var group = GroupOf(part);
    return group != null && group.Parts.Count <= 5 && !group.Parts.Any(n => ShareTest.Explodes(Cutting.Find(n)));
}
```

The same order serves the pulls and the throws. The picks can still differ when one run has lost a part that another has, but one loss no longer moves all the others.

### 3. Say what blew up, and why

Every fuse, whatever starts it, goes through the game's `ElementalUtils.MarkGroupAsExploding` (code). So one patch there names the part and, by the method that called it, the cause: a cut, heat, damage or melting.

```csharp
// Sharing.cs, a prefix on ElementalUtils.MarkGroupAsExploding, on the host and only in test runs.
static int sFuses;
static void BeforeFuse(Entity entity)   // to check: the name and place of the game's own argument
{
    if (sNow == null || sNow.Follows || sFuses++ >= 40) return;
    var name = NameOf(World.DefaultGameObjectInjectionWorld.EntityManager, entity); var part = Cutting.Find(name);
    if (part != null) sNow.mLog.LogInfo("Fuse: " + name.ToString("x") + " " + part.name + " at " + part.transform.position.ToString("F1") + ", by " + new System.Diagnostics.StackTrace(1).ToString().Trim().Split('\n').Take(3).Aggregate((a, b) => a.Trim() + " < " + b.Trim()));
}
```

For heat, `OnEntityBurned` gets what lit the part as its second argument. `BeforeCatches` in `Fires.cs` sits on that method already and can log it as "Lit: ... by ...". `Act` also says the name of each part it burns.

### 4. Keep what a run recorded

- `game-run.ps1` copies `test\obj\ships` into `local\game-run\...\run-N\ship` after every host run, about 3.5 MB each.
- `FakePeer.cs` prints 40 blasts instead of 5 while recording, as it does while replaying.
- A switch for the stand-in player to carry nothing, for runs that are compared.

**Not worth it: seeding Unity's generator.** Parts load in the background and share it with everything else, so the draws wouldn't come in the same order, and the rush of air would still split the runs. (guess)

## If a game run is wanted

**None is needed before N2.** With points 1 to 3 built (point 2 behind a switch), one gap of about 12 minutes would confirm the fix and close the open point. A host run takes about two minutes.

| Runs | What it logs | If so | If not |
|---|---|---|---|
| Two of ship 873261597 with `-Calm` | Blasts, loose groups, burned parts | No blasts, group counts within about a tenth, the same six burned: **use `-Calm` for N2** | Blasts left: something explodes without that component. Counts far apart: compare short stretches only |
| Three of the same without `-Calm`, and with explosives still among the cuts | `Fuse:` and `Lit:` lines | A cabinet lit by the reactor's core: the open point is closed | Lit by something else: correct this page. No big chain in three runs: leave it open |

## Proposed for the build order

In place of the line "Before N2":

> - **Exploding ships are explained** (2026-12-23, report: `design/ship-explosions.md`, to be made a link there): our test cuts through a fuel tank, and the game's own chance decides how far that goes. The mod isn't at fault, and host and guest see the same. Two runs are never the same ship after the first cut. So N2 starts with a calm ship and fixed parts for the tests (`-Calm`), and scores each guest against its own host.
> - **N4 has to decide** how a blast pushes the parts that a guest owns.

## How this was read

- **Runs:** `local\game-run\` of the worktree `first-fixes-9d223d`: `1223-014904-A`, `1223-060441-D`, `1223-053049-D`, and the change files in `ship`, `ship-d`, `ship-old`. Big has no change file, only its text log, recording and replay.
- **Code:** `BBI.Unity.Game.dll`, read with the Mono.Cecil that comes with BepInEx. `VaporizationSystem`, `ExplodingSystem`, `ExplosionSystem`, `FlammableProximityHandlerSystem`, `FlammableProximityResolverSystem`, `HierarchyProcessor.DoesElementalStatePreventCut`, `StructurePart.OnVitalityDepleted`, `ElementalUtils`, `ExplosiveAsset`, `FlammableAsset`, `ElectrifiableAsset`, `ShatterableComponent`.
- **Data:** the bundles `blueprints` and `core`. They carry their own type descriptions, so a short script reads them without another tool. Only the numbers above were taken.
