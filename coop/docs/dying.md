# What dying looks and sounds like

The one who is hurt cries out, groans for as long as it is bad, and sees on their screen that death is coming. The others hear them over the radio. All of it goes by [how near death is](design/damage-and-death.md#how-near-death-is) (`Dying.Now`), and none of it has blood in it, so it is there at every gore level.

**State on 26 December 2026: built, and its tests pass, also those in the game's sound engine. Not run in the game yet.** What that has to show is in run Senses 153 ([game tests](game-tests.md)).

| File | What is in it |
|---|---|
| `src\Core\Throat.cs` | Who utters what, when and how loudly, and what goes over the radio (`CryNews`). No game code; tests: `build.ps1 -Test cries` |
| `src\Core\Voices.cs`, `src\Core\GameTakes.cs` | Which of the game's recordings each cry is made of, and how they are found in the installed game. The same tests |
| `src\Core\CryCuts.cs` | [Where the single cries are](#one-hit-is-one-cry) in the recordings, and which of them are the screams. The same tests, and `test\BankTest.cs` |
| `src\Core\RadioFilter.cs` | [What the radio does to a cry](#how-the-radio-sounds). The same tests, and `test\BankTest.cs` |
| `src\Cries.cs` | Plays and sends them. The feature "cries of pain" |
| `src\Core\DyingLook.cs` | How strongly the screen shows it, the heart, the time that is left, and the three painted textures. The same tests |
| `src\DyingScreen.cs` | Draws it. The feature "the screen that shows that you are dying" |
| `test\game\DyingScreenTest.cs` | Run Senses 153 |

## Cries

| What happens | What is uttered | The game calls it |
|---|---|---|
| A limb comes off, or they are crushed | a scream, 0.6 to 1.2 s | [chosen by the owner](#the-screams), from any kind |
| A stinger burns a hole, or they burn | a cry | `grunt_flame_major` |
| A blow, a blast | a short, hard cry | `grunt_gen_major`, `grunt_impact_major` |
| Current | a cry | `grunt_elec_major` |
| Cold | a cry | `grunt_cryo_major` |
| It is bad: a wound is open, or a lot of health went at once | groans every 2 to 8 s, then moans | `grunt_flame_medium`, `grunt_gen_medium`, then the `minor` ones |
| An open stump that a med kit has stopped from bleeding | moans, as with a hole | the `minor` ones |
| Over 80% of the way to death | only a weak breath out, rarer and at half the loudness | `breath_heavy_out` |
| No air | gasping, in and out | `breath_panic_in`, `breath_panic_out` |
| Dead | silence at once. Over the radio the line goes dead. After a sudden death that is in the middle of a last cry: a blow, a blast, shot through the head, or in a machine |
| Cut in two by a splitsaw, or through the head, a shoulder or a hip | for the others a scream, cut off after a second\*, or 0.1 s before a shorter one would end by itself; then the line goes dead. Both beams through one body are one scream. The dead don't scream | the same screams, `speFX_callDisconnect` |

- **One mouth.** A stronger cry cuts off a weaker one, never the other way round. The same recording never comes twice in a row from the same player, also when it is both a scream and a burn.
- **The one who is hurt** hears our cries at wounds, and the groans. For everything else that costs health the game has cries of its own, and those stay. While a scream of ours is going on, the game's grunt is held back: a wound costs health as well, so it would come a moment later. In a career the game plays the panicked breath itself, so there ours only goes to the others.
- **The others** hear them in the voice that the player has chosen, from up to 100 m\* away, at most every 4 s. A wound and a death wait for nothing. They come when the wound is seen (`Shown.InTime`).
- **Dials** (`src\Core\Dials.Cries.cs`): how loud one's own and the others' are, how much they sound like a radio, its clicks and hiss, how long the scream at the splitsaw is, how far they carry, and how long it is between two groans.

### The screams

`CryCuts.Screams` has them, by the game's own number and from any kind. The owner chose 17 recordings on 27 December 2026, and of those we play the single cries of 0.6 s and longer: 16 of them, from 10 recordings. Six have only shorter ones, which are yelps and no screams, and one has the same scream as another. On 28 December they took six more for voice 3, each from a recording of its own, and two for voice 1, which makes 24. One of them can go on serving its own kind too, as a burn for example.

- **Voice 1 has four, and two of them take only half a second.** Its recordings are made of short cries: alone, of 0.6 s and longer, are just two. Four more, of 0.8 to 1.2 s, turned out to be two cries in a row each, with a breath or a pause between them. The two longest halves are in, from two recordings, and the other six, of 0.27 to 0.46 s, are not. By the measurements they are cries and no coughs: they have a pitch for as much of their time as the others, and start and fade as softly.
- **They are all as loud,** with a value of its own for each (`CryCut.Own`, `CryCut.Radio`): one recording is 20 dB softer than the others. In `BankTest.exe` each is at -10 dB to oneself and at -21 dB over the radio, within 0.5 dB.
- **A voice that has none there** screams with the single cries of `grunt_flame_major` that take 0.6 s or longer.
- **The screams for the game's processor** (`death_processor`) take 2.6 to 4 s, and stay loud longer than nearly all others. They sound like a machine, so our bank doesn't have them.
- **None of them is one of the electric ones** (`grunt_elec_major`): the owner heard them as electrocution, and that is what they are for.

### One hit is one cry

Many of the recordings are several cries with breaths between them: "a lot of these feel like multiple scream files appended together, and should be separated" (the owner, 27 December 2026). That is what they are: 967661446 has five yelps, and four of them are recordings of their own as well, the very same sound. So a wound, a blow, a shock, the cold and a groan play one of the single cries in a recording, at random.

- **Somebody who goes on burning or freezing** cries again and again. Then the others hear whole recordings, from the second time on.
- **The sound engine does the cutting:** the event of a single cry plays the recording, goes to where the cry begins, and ends it with a fade of 50 ms. Our own frames wouldn't be exact enough.
- **`CryCuts.cs` has only numbers:** the game's own for each recording, and from where to where each cry goes. If the game has another recording under that number, a shorter one, it is played whole.
- **`BankTest.exe` finds the cries:** two peaks are two cries when it gets 12 dB softer between them. It takes the three longest of 0.3 s and more from each recording and prints the table for `CryCuts.Single`. On 27 December 2026, 182 of 293 recordings had more than one cry, and 358 of those are used. It takes 8 minutes:

```powershell
test\obj\BankTest.exe "<game>\Shipbreaker_Data" test\obj\ShipCoop.dll local\cries cuts
```

With `singles` in the place of `cuts` it keeps every scream as it is played, and says how loud each is. After it, if you like, others to listen to: `"1050645407 22-105 118-215;"`.

### How the radio sounds

One's own cries are clean: they are in one's own helmet. The others' go through the radio (the owner, 27 December 2026: "more filtered, to sound more like a radio").

**How the game does it** (read in `Speech.bnk`): each voice of its crew has three of the sound engine's own effects on it, a compressor, a distortion and an equaliser, and loses a little at the top and at the bottom. The bus behind it, which our cries shared, only presses them and makes them a little rough. So ours came through without a filter. The crew's recordings also sound like a radio to begin with, and the cries don't.

**Filters 2 and 3 go round that bus,** to the one above it (`2383602519`), so that a cry is pressed once and not twice. Nothing else is lost (read in `Init.bnk`): the crew's bus takes off 3 dB and has four effects, and that is all. It turns nothing else down, nothing turns it down, and no state or value of the game's acts on it.

**What is on the buses above** stays there for our cries as well:

- **For a broken helmet** each voice also goes to a bus with a flanger, a reverb and an echo (`Helmet_Shattered`). The game keeps it silent while the helmet is whole: the state `Player_Helmet_Smashed_Unpressurized` says so from the main menu on.
- **Near radiation** other pitches are mixed in, and with a damaged suit bits of the voice repeat. At other times both can hardly be heard.
- **The player's volume for speech.** And while somebody speaks, one's own sounds are 4 dB softer, until a second after that.

**No filter made the screams sound like a robot: the recordings do.** The owner marked all 46 of `death_processor`, in all four voices (27 December 2026), and [none of them is used any more](#the-screams). Before that a tremolo at 1465 Hz on that bus was suspected. Its beat is in none of the nine recordings over the radio from run 153: there it would be 7% of the loudness, and there is 0.3 to 2.9% of chance.

**So our bank has effects of its own,** of the same kinds and with settings of ours. The dial "Radio filter" chooses:

| | What it does |
|---|---|
| 0 | nothing, as before, and no clicks |
| 1 | the same as the game does with its crew |
| 2 | only 450 to 3000 Hz are left, pressed and a little rough, with a bit more at 1800 Hz: the small loudspeaker in a helmet |
| 3, the usual one | 700 to 2300 Hz, rough: a bad line. The owner chose it from a sample with all four (27 December 2026). That one still had [the echo of a broken helmet](#what-banktestexe-hears) on it |

**The line opens with a click, hisses softly, and closes with another click,** as at a call of Weaver's: `speFX_weaver_startTalking`, `speFX_weaver_stopTalking`. The voice comes 0.12 s after the click. The game chooses between two of each, by where the player is: in a ship they play in the helmet.

An effect is an object of its own in the bank (kind 16), which every sound that has it names. A sound can have four. They work on the recording itself, before its loudness, so a softer cry is just as rough.

**How loud each way is** stands in `RadioFilter.sLouder`, so that a scream is about as loud through each as a clear one. **A filter lifts what is recorded softly,** as it presses a cry before its loudness is set. So each kind is turned down again by `Utter.Lifted`, or a faint breath would be nearly as loud as a scream. Measured for way 3, with three recordings in each of the four voices (27 December 2026), it lifts burns by nothing, blows, shocks and groans by 3 to 4 dB, the cold by 6, moans by 7, choking by 7 and faint breaths by 17. With that taken off, every kind is as loud through it as clear, within 1.3 dB. Recordings of one kind stay up to 20 dB apart. These numbers are for way 3: through way 2 blows, the cold, moans and faint breaths are 3 to 5 dB too soft. Before another way becomes the usual one, measure it, which takes about 3 minutes:

```powershell
test\obj\BankTest.exe "<game>\Shipbreaker_Data" test\obj\ShipCoop.dll local\cries levels 3
```

It says how loud three recordings of every cry are in all four voices, clear and through that way. **Don't reckon it:** ways 2 and 3 were 7 dB too soft at first, as the crew's bus was thought to take that much off. What was 10 to 13 dB softer in the game than in the test was [the test's own mistake](#what-banktestexe-hears).

### Why we play the game's recordings ourselves

- **The game lets one grunt be heard at a time, everywhere.** The newest cuts off the one before. So somebody else's groan would cut off one's own scream.
- **Its events use the listener's voice,** not that of the one who is hurt.
- **Each also restarts the music's effects** (`mix_music_sendToHelmet_andRestartTimeline`).

So at the first ship the mod reads the game's own list of sounds (`SoundbanksInfo.xml`) and the first bytes of two of its banks, beside the main thread, and makes a small bank of its own. That one has no recording in it, only the numbers of the game's. Nothing is copied, and there is no list of them in our source. If the game is another one than we know, the feature is off, and the game's plain grunt is heard at a wound, as before.

### To listen to them

`BankTest.exe` plays them in the game's sound engine, without the game, and keeps two of each for all four voices, to oneself and over the radio:

```powershell
test\obj\BankTest.exe "<game>\Shipbreaker_Data" test\obj\ShipCoop.dll local\cries cries
```

With `radio` in the place of the last `cries` it keeps the same scream through each way of the radio, and somebody who is cut in two.

With `each <voice> <own, or 0 to 3>` in the place of the last `cries` it keeps every recording by itself, named by the game's number. The owner listens to those, and what sounds like a machine goes into `VoiceTakes.Never`. What they choose as a scream goes into `CryCuts.Screams`. The test refuses that list when a voice has fewer than two recordings left for a cry.

**90 of the 621 numbers are doubles:** the same recording under a second number, all of them breaths. `GameTakes.Recordings` puts the two together by the recording's description, the first part of its file. So each is in our bank once, never comes twice in a row under another number, and is ruled out by either of its numbers.

These are the game's recordings, so they stay in `local\`. With `compare` in the place of the last `cries` it says how loud each is beside the game's own grunts, and how much of it is cut off flat. How loud each kind is stands in `Utter.Softer`: the recordings are nearly as loud as a sample can be, and the game turns them down where our bank can't ask for it.

#### What `BankTest.exe` hears

**The radio as the game plays it,** since 27 December 2026. Before that every cry over the radio came out 10 dB too loud, and up to 4 dB louder or softer from one time to the next. The test had never said that the helmet is whole, so the echo of a broken one was on everything, and its flanger never stands still. That is why cries were 10 to 13 dB softer in the game (run 153) than in the test.

- **The others' cries are 11 dB softer than one's own,** in the game as in the test. The numbers in `Utter.Softer` are from before, and were left as they are.
- **Whether the game also presses them together** isn't measured again: in run 153 a cry that went in 10 dB louder came out about 3 dB louder, and in the test it comes out 10 dB louder. If so, the dial "Cries over the radio" does less than it says.
- **One's own cries** don't go that way. The two agree within about 5 dB, and to compare them exactly, wait a second after the last voice.

## The screen

| | Without air | Bleeding |
|---|---|---|
| The picture | gets dark and cold | loses its colours |
| The edges | dark blue, nearly black, and ice grows on the visor | dark red, and move a little with the heart |
| The words | `NO AIR` | `BLOOD LOSS` |

- **Both have a trace of the heart** above the bars for health and fuel, with the time that is left. It turns from the orange of the display to red.
- **It is there from the first moment, at a fifth of its strength,** and grows with how much of the life is gone.
- **It is gone in the very frame** in which nothing takes the life any more. It has no memory of its own. A death ends it as well, as then one sees one's own body.
- **Aim and warnings stay readable:** it lies under the game's display, and the middle of the view stays clear. The colours are taken from the picture only, so the display keeps its own.
- **Nothing flashes.** The heart beats 1.5 times a second at first and 0.7 at the end, and moves the edges only a little.
- **The heart is heard** from 60% of the way to death, and is as loud as it gets at 80%.
- **A hole in Free Play shows nothing,** as it doesn't kill there. Low health alone shows nothing either: the game has its own sign for that.
- **Dials** (`src\Core\Dials.DyingScreen.cs`): how strong the edges, the ice and the colours are, and how loud the heart is.

**How it is drawn:** a canvas below all of the game's (`Order` in `DyingScreen.cs`), and two HDRP volumes on the layer of the game's own blur for somebody without oxygen. The textures are painted once, beside the main thread.
