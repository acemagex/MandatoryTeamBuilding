# Our own sounds

Bones, flesh, blood and torn suits have no sound in the game. We have 162 short recordings for them, in `sounds\`, and the mod gives them to the game's own sound engine (Wwise). So they follow the player's volume settings, fade with distance, and go silent without air, like the game's own.

**[Wounds and blood](blood.md) play the first of them:** cuts, stabs, tears, bones, spurts and drops. [The heart](dying.md) is heard close to death. Blows, the press, fire and blood without air come with the deaths by cause (B8). Cries of pain are the game's own recordings, [played by a bank of their own](dying.md#why-we-play-the-games-recordings-ourselves).

## Playing one

```csharp
OurSounds.Own(Heard.Break);                         // on this player's own body
OurSounds.At(place, air, Heard.Cut, Heard.Spurt);   // somebody else's. air: whether there is some at that place
OurSounds.Own(Heard.Heart, loud);                   // one's own, and not as loud as the rest
OurSounds.Keep(who, Heard.Burning, place, air);     // in every frame for as long as it goes on. KeepOwn: one's own, and how loud
```

- **What belongs to one thing that happens goes into one call.** At a lower gore level two of them can turn into the same sound, which then plays once.
- **Call it from anywhere, at any gore level.** `Core\SoundList.cs` chooses what is left of it for this player. While the feature is off, or in the menu, nothing happens.
- **One that goes on ends 0.2 s after the last call.** There is nothing to stop, and nothing to forget.
- **A suit that leaks** has the game's own hiss: `OurSounds.KeepHiss(who, place, own, strong)`, in every frame. `strong` goes from 0 to 1 and may change on the way. Six at once: a louder one takes the place of the softest. One's own is clear, others' are as quiet as their bodies without air. It hangs on a value of the game's that is 0 except at an airlock, so we turn that up for our source only (`SoundList.HissValue`).
- **Where a splitsaw has cut somebody** it sizzles for as long as the ends glow, and gets softer with them. Nobody has to call that: `OurSounds.Sizzle` goes by [`SawMarks.Ends`](blood.md#where-a-splitsaw-cuts-somebody). It is the sizzle of a suit that a stinger heats, so it plays at every gore level, also from the dead. **One cut is one sound, though it has two ends:** there is one recording, and two of it in step would be 6 dB louder. It comes from the stump. For the one who is hit it is as clear as at the stinger, and all their cuts are one sound. The dial "Sizzle of a splitsaw's cut" says how loud it is. Its usual 50% is 6 dB softer than the recording: the owner found the sound right and too loud (27 December 2026).
- **The press and the heart are single sounds.** Whoever plays them sets the pace: how, is in [the cut list](design/sound-cuts.md#2-a-body-is-crushed).

## What is heard when

| | With air | Without |
|---|---|---|
| One's own body | clear | dull and 10 dB softer: it comes through the bones |
| One's own suit, heart, boiling blood | clear | clear |
| Somebody else's | clear: bodies up to 40 m, blood 20 m, suits 15 m | the dull copy, 10 dB softer, up to 15 m |

"Without" is where the listener or the other one has no air. A sound without a dull copy can't be heard there: a hook on somebody else, and a burst of flame (`Burst`), on one's own body too. So play `Stab` or `Cut` together with `Burst`.

| Gore | Plays |
|---|---|
| Full | everything |
| Reduced | a dry crack for bones, torn cloth for flesh, burning. No blood |
| Off | only torn suits, the hook, one's own heart, and the sizzle of a suit that is heated |

**At most 12 single sounds from others at once,** and 6 that go on. When all are busy, blood isn't heard, and anything else takes the place of blood first, then of whatever would end first.

## Changing them

1. Change the list in `tools\sounds\Cuts.cs`: which stretch of which download, how much lower, what lies under it. [Why each was chosen](design/sound-cuts.md).
2. Run `tools\sounds.ps1`. It needs the downloads in `local\sounds\` of the main folder ([which](design/sound-and-ui-sounds.md)), and Blender for the two that are MP3 and OGG. The same list always gives the same files.
3. Commit `sounds\` and `reference\assets.csv`. The script writes the line for each take: who made it, and why we may use it.

The takes are in git because they are part of the DLL, and so of its [build number](network-messages.md): everybody has to build the same. They add 7.9 MB.

## How it works

- **A bank is Wwise's file format.** `Core\SoundBank.cs` writes one from plain samples (version 135), without any tool of Wwise. The mod makes it in memory beside the main thread when the first ship has loaded, so no bank is ever in git or on disk.
- **Each recording is in it once,** with an event for each way to play it: `shipcoop_break_01` in the world, `shipcoop_break_01_own` for one's own body.
- **The buses decide about volume and air.** One's own go on the game's bus for the player's body (`4083419649`), which is always heard. Others' go on the bus for collisions (`2644828554`), which the game turns off without air. Their dull copy goes on the first one, or it would be silent too.
- **How loud others are and how far they reach are dials** (`src\Core\Dials.Sounds.cs`). The usual reach is written into the bank as a curve; for another one the engine stretches that curve for the one source.
- **The state `In_Pressurised_Area` says whether the listener has air.** The mod reads the same state that the bus goes by, so the two always agree. The change takes 2 seconds.
- **All takes are equally loud:** -24 dB in their loudest 50 ms, and never above -1 dB. How that is next to the game's own sounds can only be judged in the game.

## Tests

- **`test\SoundTests.cs`,** group `sounds`: which sound plays for whom, and what is in the bank.
- **`test\BankTest.cs`** loads the bank into the `AkSoundEngine.dll` of the installed game, without the game and without a speaker, and measures what comes out: volume settings, left and right, distance, air. `build.ps1` runs it. With a folder and the name of an event it also keeps the recording, to listen to:
  `test\obj\BankTest.exe "<game>\Shipbreaker_Data" test\obj\ShipCoop.dll <folder> shipcoop_break_01_own`
- **In the game:** [run Senses 150](game-tests.md).

**Not known yet:** whether "Audio Resynth" brings others' sounds back without air. In the engine alone none of its settings did. Then the dull copy is all that is heard, also with the upgrade.
