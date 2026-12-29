# Which stretches to cut from the sounds

A proposal of 2026-12-24, for B6. **Built on 2026-12-25:** the list that counts is now `tools\sounds\Cuts.cs`, and [Our own sounds](../sounds.md) says how it is used. This page is why each stretch was chosen. The sounds themselves, with maker and licence, are in [The missing sounds](sound-and-ui-sounds.md), and the numbers here are the same.

**How it is known.** Everything was measured by reading the files. Numbers say where a sound begins, how loud it is and how much deep sound is in it. They don't say whether it sounds like flesh. For that the owner listened to seven of them on 2026-12-24: [what was decided](#what-was-decided).

## In short

- **The owner's nine files are whole.** All match their checksums, none is cut off at full level, and each says "CC0 / WTFPL / Public domain" in its own description. Together the cuts are 31 s.
- **Sound 2 isn't one long crunch.** It is 27 single cracks with about a second of silence between them. A press that closes needs them laid close together by our code. **They sound like celery as they are, and like bone 8 half-tones lower** with [a deep knock of sound 1 under each](#2-a-body-is-crushed).
- **Sound 8 has no hit in it.** It is a crunch that swells. The hit has to come from the game's thud.
- **The dull copy for vacuum doesn't work as planned.** Most of these sounds have almost nothing below 700 Hz: cut there, they lose 15 to 30 dB, and with 10 dB less on top nobody hears them. [What to do instead](#the-dull-copy).
- **Sound 1 carries the weight.** The bone breaks are the only ones of flesh and bone with real depth, and the owner hears bone. They belong under 2, 3 and 8.

## The files

| | Length | What is in it | Silence |
|---|---|---|---|
| 2 | 38.8 s | 27 cracks: 10 strong, 7 middle, 6 light, 4 too faint to use | about 1 s after each |
| 3 | 5.6 s | Wet squelching from 0.2 to 4.0 s without a real pause, five clear peaks | the last 1.5 s |
| 5 | 11.9 s | One even sizzle. Its level stays within 4 dB from start to end | none |
| 6 | 9.0 s | One long squeeze from 0.5 to 1.8 s, then small ones and drips | from 7.9 s |
| 8 | 1.6 s | A knock at 0.14 s, a crunch from 0.25 to 0.85 s, a click at 1.0 s | from 1.2 s |
| 9 | 6.9 s | Bubbles all the way, 14 dB between loud and soft | none |
| 10 | 9.8 s | Six short tears up to 2.6 s, then two long ones | between all of them |
| 11 | 0.9 s | Three clicks. The last one, the lock, is the loudest | between them |
| 12 | 46.0 s | A heart at 73 beats a minute. 54 beats are free of rustling | between the beats |
| 1 | 10 files | One break in each, 0.4 to 0.8 s. The two channels are the same | – |
| 4 | 29.4 s | One MP3. Very deep, and far over full level. Six rips that stand clear | hiss, 30 dB below its loudest parts |
| 7 | 25 files, 12 s together | 0.2 to 0.8 s each, OGG | none |

## The cuts

From and to are seconds in the file. **Gain** brings the loudest 50 ms of each take to -24 dB, so that all takes of a sound are equally loud. It stops 1 dB below the largest number that a sample can hold, so a few stay softer. Every cut gets 2 ms of fade at the start and 10 ms at the end.

### 2. A body is crushed

**Every take is played 8 half-tones lower, with a deep knock of sound 1 under it.** The owner chose that by ear.

As they are, the owner hears celery. The numbers say why: half of a crack's energy lies above 2,400 to 7,000 Hz, and only about 2% of it, at most, below 700 Hz. In sound 1, by its name bone inside flesh, 6 to 46% lies there. So two things are needed: **lower** takes the crispness away, and **a deep knock underneath** gives the weight. Lower alone doesn't, as there is nothing deep in 2 that could come out.

8 half-tones lower means 63% of the speed, so a crack of 0.15 s lasts 0.24 s. The owner compared that with 4 and with 12 half-tones.

| Group | Takes: from–to (gain in dB, for the take as it is) |
|---|---|
| **One crack,** 7 takes | 6.94–7.08 (-1), 25.06–25.36 (-1), 26.50–26.70 (-1), 2.24–2.58 (+4), 5.33–5.60 (+2), 3.85–4.00 (-3), 23.64–23.78 (-3) |
| **A row of clicks,** for splintering, 4 takes | 0.51–0.95 (+7), 31.44–31.74 (+2), 8.80–9.12 (+4), 28.45–28.84 (+4) |
| **Not used:** too bright until 12 lower | 13.99–14.20 (+8), 34.63–34.83 (+2), 33.01–33.24 (+9), 36.55–36.99 (+1), 10.32–10.50 (+5) |
| **Not used:** too bright even then | 18.72–19.15 (+1), 20.36–20.72 (+3), 38.12–38.39 (+1), 11.83–12.45 (+7), 17.49–17.79 (+11), 21.74–22.17 (+12), 29.78–30.22 (+12) |

- **Too bright** means: less than half of the energy lies below 2,550 Hz. In nine of the ten files of sound 1 at least half does.
- **Many takes are really a row of small clicks.** Played slower, the clicks drift apart, and it rattles. That is right for splintering, but not for a single crack.
- **The gain is set again after the lowering,** to the same -24 dB.

**What lies under them:** a knock out of sound 1, with everything above 1,000 Hz taken away, so that only the crack itself crackles.

| Knock | File of sound 1, from | For |
|---|---|---|
| Short | 9 from 0.085 s, 2 from 0.075 s, 3 from 0.165 s, 4 from 0.435 s, 7 from 0.255 s | Under a single crack: 0.08 s in full, then gone within 0.14 s |
| Long | 1 from 0.145 s, 6 from 0.365 s | Under the last cracks of the press: up to the end of the file |

- **At its own pitch.** Only the crack is lowered.
- **6 dB softer than the crack.** The two together then have 17 to 44% below 700 Hz, as sound 1 has. At the same loudness the knock covers the crack.
- **Its first swing falls on the loudest point of the crack.** The script that makes the bank lays them together, not the game while it runs. Two different knocks for each of the 7 cracks make 14 takes.
- **8 and 2 can't do this themselves.** 2 has nothing down there. 8 has one deep knock of 0.07 s, soft and always the same. It is used where flesh must not be heard: gore on "Reduced".

**Put together** by how far the press has closed: rows of clicks every 0.25 s or so, then single cracks every 0.12 s with a wet one of 7 between them, and at the end three cracks within 0.1 s on the two long knocks. All of them 8 half-tones lower: the end gets heavier through the long knocks, and not through a pitch that nobody has chosen.

### 3. A cutter goes through flesh

| Take | From–to (gain) | For |
|---|---|---|
| a | 2.20–2.60 (-1) | The splitsaw: the strongest peak |
| b | 0.30–0.80 (+4) | The splitsaw, second take |
| c | 3.42–3.62 (+3) | The stinger's first moment: short |
| d, e | 0.84–1.28 (+10), 1.72–2.08 (+13) | Softer ones, for a limb. Raised a lot, so listen for hiss |

Always with 5 on top, and one break of sound 1 where the beam meets bone.

### 5. Flesh burns

| Take | From–to (gain) | For |
|---|---|---|
| Loop | 0.10–4.30 (+2), the last 0.2 s laid over the first | As long as the beam stays, and for a body on fire. Makes 4.0 s |
| Burst | 5.20–5.60 (+3), 8.00–8.40 (+4), 10.20–10.60 (+3) | The first moment of a hit. The file has no burst, so our code shapes one: full after 3 ms, gone after 0.4 s |

### 6. Blood spurts

| Take | From–to (gain) |
|---|---|
| Strong | 1.29–1.52 (-3), 1.09–1.29 (-1), 0.73–0.97 (+8), 0.50–0.64 (+6) |
| Weak | 3.72–4.24 (+11), 4.38–4.80 (+11) |

One take for each beat in which [blood is drawn](damage-and-death.md): the strong ones first, then the weak ones, each softer than the last.

### 8. A body hits a wall

| Take | From–to (gain) | |
|---|---|---|
| Knock | 0.14–0.21 (+12) | The only deep part of the file |
| Crunch | 0.40–0.80 (+4) | |
| Click | 0.99–1.12 (+1) | Only for the hardest hits |

**Put together:** the game's `sfx_dirtyAir_impact_m_body` and the knock at once, the crunch 10 ms later, and for hard hits a break of sound 1. There is one take of each, so the bank gets three versions: as it is, and two half-tones up and down.

### 9. Blood boils without air

0.00–6.86 (-2) as a loop, the last 0.4 s laid over the first. Makes 6.5 s. It is deep already and needs no dull copy. With so few bubbles, one may hear it repeat.

### 10. A suit tears

| Group | Takes: from–to (gain) | For |
|---|---|---|
| Short | 0.10–0.23 (+5), 0.47–0.60 (+9), 0.82–1.00 (+4), 1.83–1.96 (+10), 2.20–2.46 (+12), 2.53–2.62 (+10) | A hole, a cut |
| Long | 4.58–6.12 (+10), 7.14–9.60 (+14) | A limb torn off, with 4, and with "Off" alone. End it where the limb comes free |

The short ones are also the dry cut for the gore setting "Reduced". Its dry crack is a crack of 2, also 8 half-tones lower, with the knock of 8 under it instead of sound 1.

**The tear plays at every gore setting.** Pieces come off with "Off" too (the owner, 2026-12-24: only the looks differ), and 1 to 9 are silent there. [Which sounds play when](sound-and-ui-sounds.md#how-each-fits-the-silence-of-space).

### 11. A hook takes hold of a suit

0.445–0.51 (+6), then 60 ms later 0.795–0.88 (-4): the catch and the lock. One take, so three versions as for 8.

### 12. Your heart

Six single beats: 5.80–6.21 (-12), 9.92–10.35 (-11), 10.76–11.19 (-13), 11.58–12.00 (-13), 13.24–13.67 (-12), 27.20–27.64 (-10).

**Single beats and not a loop.** Then our code sets the pace, and it can change with the health. The recording is a calm heart, and slowed down it would only get deeper. It is very deep already: almost all of it lies below 150 Hz. The owner hears it clearly, **so it keeps its pitch.**

### 1, 4 and 7

- **1:** each file whole, without the silence at its start and end, both channels as one. Gain -8 to -12, as these are far louder than the others. Its deep part also lies under [the cracks of 2](#2-a-body-is-crushed). **The owner hears bone,** so it may be used wherever this page asks for it.
- **4:** six rips, 1.80–2.34, 3.46–3.82, 7.62–7.94, 19.16–19.46, 24.16–24.40 and 26.90–27.22. They are deep enough for a dull copy of each.
- **7:** all 25 files, each whole. Dull copies of 3, 8, 11, 12, 17, 18, 19 and 24, which have something deep in them.
- Blender's audio module decodes both, so no other decoder is needed.

## The dull copy

The plan was: take away everything above 700 Hz, and make it 10 dB quieter. This is what the first half alone takes away, in the loudest 50 ms:

| Sound | Lost by the filter | Lost when it is played an octave lower first |
|---|---|---|
| **1** bone | **1 to 11 dB** | 0 to 5 dB |
| 2 crushed | 14 to 33 dB | 5 to 23 dB |
| 3 cut | 20 to 31 dB | 8 to 27 dB |
| 5 burns | 29 to 30 dB | 22 to 24 dB |
| 6 spurts | 15 to 29 dB | 7 to 22 dB |
| 8 wall | knock 4 dB, crunch 17 dB, click 29 dB | 1, 13 and 22 dB |
| 9 boils | 1 dB | nothing |
| 10 tears | 11 to 26 dB | 9 to 21 dB |
| 11 hook | 29 to 43 dB | 20 to 34 dB |
| 12 heart | nothing | nothing |

**Proposal:**

1. Play the take an octave lower, then take away everything above 700 Hz. For 2 the octave counts from the file, not from the crack that is lower already.
2. **Set the level after that:** 10 dB below the clear copy. Not 10 dB below whatever the filter has left.
3. Only from takes that still have depth: **2** the 7 single cracks, which lose 5 to 12 dB. **3** c. **6** 4.38 and 0.73. **8** knock and crunch. **10** 0.47, 0.82, 1.83, and the first second of both long ones, which lose 10 and 11 dB. **1** any.
4. Put a dull break of sound 1 under 2, 3 and 8. In vacuum that is most of what one hears.
5. **5 has no depth at all.** Raised by over 20 dB it is a soft rumble. Try that. If it is nothing, a burn without air is only the dull 3.
6. **11** needs none for others: a small click doesn't come through a suit.

The dull copies only hold sound below 700 Hz, so 24 kHz is enough for them, and they are no larger than the clear ones.

**Size:** 7.9 MB for all 162 takes, clear and dull.

## What was decided

The owner listened on 2026-12-24, to clips cut from the files:

| | What they heard | Decision |
|---|---|---|
| 3 | 2.2 to 2.6 s (take a) | **Flesh. Use it** |
| 1 | Three of its ten breaks: files 9, 2 and 1 | **Bone. Use it** |
| 2 | The first 9 s, six cracks | **Celery.** Lower, with a deeper break underneath |
| 2 | Three of its cracks (from 3.85, 5.33 and 6.94 s), 4, 8 and 12 half-tones lower, each on its knock | **8 lower is bone.** [Use it so](#2-a-body-is-crushed) |
| 6 | 1.1 to 1.5 s (the two strongest) | **It spurts. Use it** |
| 8 | The whole file, without the game's thud | **Fits under the thud. Use it** |
| 9 | The whole file, once | **Blood. Use it as it is** |
| 12 | 8 s from 5 s on | **Heard clearly. It keeps its pitch** |

So for 1, 2, 3, 6, 8, 9 and 12 no second choice is needed, and no question is open.

The clips lie in `local/sounds/listen/` of the main checkout, which git ignores. So does `lower_cracks.py`, which lays a knock under a crack exactly as the owner heard it (`7-crack-lower.wav`, from 6.6 s on). The script that makes the bank can take that over.

Nobody has listened to 4, 5, 7, 10 and 11, nor to the softer takes of 3 and 6, the rows of clicks of 2, the other four cracks of 2 at this pitch, and the other seven breaks of 1. Nor to the dull copies, the whole press and the loop of 9.

## For whoever builds it

- **A cut list, and not cut files made by hand.** The tables above go into the script that makes the bank. Then a cut is changed in one line, and `reference/assets.csv` still names the untouched files.
- **5 and 10 have 44.1 kHz,** the others 48. 3, 6, 8, 11 and 12 have 24 bits. All of the nine are mono WAV and need no decoder.
- **Sound 1 needs no decoder either.** The zip holds ten WAV files of 32-bit floating point, 44.1 kHz, two channels. The script only has to know that format too: four bytes for each sample. Only 4 (MP3) and 7 (OGG) need a decoder.
- **Never the same take twice in a row.**
- **Loudness and reach** should be changeable while playing, as all tuneable values ([goals](../../../docs/goals.md)). For the reach the game's sound engine has `AkSoundEngine.SetScalingFactor`, which stretches the distances of one source. It works in the engine alone (`test\BankTest.cs`).
- **How loud all this is next to the game's own sounds isn't known.** -24 dB only makes our own sounds equal to each other.
