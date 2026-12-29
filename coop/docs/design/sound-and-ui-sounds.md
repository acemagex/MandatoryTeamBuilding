# The missing sounds: free ones to choose from

Part 3 of [Sound and interface](sound-and-ui.md), of 2026-12-23. The game has nothing for flesh, bone and blood ([player rig, section 7](player-rig.md#7-sound)). These are free sounds for that, and for a few more things.

**The owner approved the 12 first picks** (2026-12-23). The untouched downloads go in `local/sounds/` of the main checkout, which git ignores. What we cut from them for the mod is committed, with a row for each file in [`reference/assets.csv`](../../reference/assets.csv). Any other sound still needs the owner's yes.

| | Downloaded | What it is | SHA-256 |
|---|---|---|---|
| 1 | `01-bone-breaks/wet_breaks.zip` | 10 WAV files | `56c1690b3f6dc231c5e5ea6f651182ecb8f0a43a087f3c864d6f8dc9ec5280cd` |
| 4 | `04-limb-torn-off/rippingintomeat_0.mp3` | one MP3, needs a decoder | `709f1e5be9774d2d4cb141a09b8bffc5995af7c36474e1883899a7e94f7f0fa1` |
| 7 | `07-blood-lands/25-CC0-mud-sfx.zip` | 25 OGG files, need a decoder | `3f3dccc202c0a010053e1775ec257d0038b69291fc10fc49e8488a9355d4cfdf` |
| 2 | `02-body-crushed.wav` | WAV | `615d0c4c30c4dd284c6dd8b6faeabca2aec3805f8e4f7d861c0e532af88c5e1f` |
| 3 | `03-flesh-cut.wav` | WAV | `31417232ecb1a0a687819c82643fa9c110c3dd10eaf43a0b8d728e4ae0fdaf92` |
| 5 | `05-flesh-burns.wav` | WAV | `cfd402c937872f0d248d888f4cf2fb0cd76da51cd20f6a7d5da8b626ab85ce7e` |
| 6 | `06-blood-spurts.wav` | WAV | `2ae0ad7492560376ba59ed660f569e2a3183ca7956bd32084c4f2cbb40c221fe` |
| 8 | `08-body-hits-wall.wav` | WAV | `9077053d768c8197e597025f341088ae3f61463df53acd37eb113b89ade7a7d1` |
| 9 | `09-blood-boils.wav` | WAV | `7e2396fc05141b51080fa4fff828da92a502e728622c662f99da62855739d93f` |
| 10 | `10-suit-tears.wav` | WAV | `7427de6e911d52a966c8a1106c160358f8703e71689637b7e86add909a8ff91e` |
| 11 | `11-hook-on-suit.wav` | WAV | `0e50253fdf24b2d5964fdc78c94e836280c9ea836b2880b80abf6bcdf8635060` |
| 12 | `12-heart.wav` | WAV | `2ac30b170e6d34460b740f057f1a4e2ad35ca287550e0ecb38f5faa790691cac` |

**2, 3, 5, 6, 8, 9, 10, 11 and 12 are from BigSoundBank,** whose download page checks for bots. A script gets a web page instead of the sound, and we don't work around that. On each page the button "Download" gives a person the WAV.

**The owner has listened to seven of them** (2026-12-24): 1, 3, 6, 8, 9 and 12 are right as they are, and 2 is bone when it is played 8 half-tones lower ([what was decided](sound-cuts.md#what-was-decided)). Nobody has heard 4, 5, 7, 10 and 11 yet. The picks go by what each page says: how it was made, length, quality. Every page has a play button, so the owner can judge by ear. Where the first pick disappoints, take the second, or one of the [further second choices](#further-second-choices).

## How they were chosen

- **Licence:** CC0 1.0 for all in the list, read on each sound's own page on 2026-12-23. CC0 means: use, change and pass on, without naming anybody.
- **No account needed for the picks.** OpenGameArt and BigSoundBank let any person download. Freesound asks for an account, so its sounds are the second choice, and the owner would have to fetch them.
- **The rule: a person fetches sounds from these three sites, never a script or an agent.** OpenGameArt doesn't want automated downloads: its `robots.txt` shuts out AI tools by name. BigSoundBank's keeps all tools away from the sound files, and Freesound's shuts out Claude's crawler.
- **Sounds with many takes** are better than one good one: the same crack ten times in a row sounds like a machine.
- **Format:** our bank needs plain 16-bit samples at 48 kHz, one channel. WAV and AIFF can be turned into that by a small script. MP3, M4A and FLAC need a decoder on this PC once. What is in the zip files isn't stated on their pages.

## The list

Take **A** unless it disappoints. Numbers are the same in the owner's list.

### 1. A bone breaks (needed)

| | Sound | By | Length | Format | Licence |
|---|---|---|---|---|---|
| **A** | [Fleshy Bone Break/Snap SFX](https://opengameart.org/content/fleshy-bone-breaksnap-sfx) | Zane Little Music | 10 sounds, length not stated | zip, 2.7 MB | CC0 |
| B | [Deep Bone Crack/Break SFX](https://opengameart.org/content/deep-bone-crackbreak-sfx) | Zane Little Music | 10 sounds, length not stated | zip, 2.6 MB | CC0 |
| C | [Bone Breaks (celery snaps)](https://freesound.org/people/ericnorcross81/sounds/574752/) | ericnorcross81 | 8.3 s | AIFF, 48 kHz, 16 bit, stereo | Creative Commons 0 |

By its name, A is bone inside flesh, which is our case. B is deeper, good for a helmet full of head. Both together give 20 takes.

### 2. A body is crushed (needed)

| | Sound | By | Length | Format | Licence |
|---|---|---|---|---|---|
| **A** | [Bones cracking #1](https://bigsoundbank.com/bones-cracking-s0596.html) | Joseph Sardin | 39 s | WAV, 48 kHz, 16 bit, mono, 3.6 MB | CC0 (public domain) |
| B | [Crunching Bones](https://freesound.org/people/spookymodem/sounds/249811/) | spookymodem | 4.8 s | WAV, 44.1 kHz, 16 bit, stereo | Creative Commons 0 |

27 single cracks with silence between them. As they are, they sound like celery. So they are played 8 half-tones lower, each with a deep knock of sound 1 under it, which the owner hears as bone, and laid close together as the press closes, with sound 7 on top ([how](sound-cuts.md#2-a-body-is-crushed)).

### 3. The splitsaw or a cutter goes through flesh (needed)

| | Sound | By | Length | Format | Licence |
|---|---|---|---|---|---|
| **A** | [Gore (zucchini) #3](https://bigsoundbank.com/gore-zucchini-3-s2584.html) | Joseph Sardin | 6 s | WAV, 48 kHz, 24 bit, mono, 0.8 MB | CC0 (public domain) |
| B | [Knife Stab](https://freesound.org/people/Mixedupmoviestuff/sounds/179222/) | Mixedupmoviestuff | 1.7 s | WAV, 44.1 kHz, 24 bit, stereo | Creative Commons 0 |

Always together with sound 5, as our tools burn.

### 4. A part of a body is torn off (needed)

| | Sound | By | Length | Format | Licence |
|---|---|---|---|---|---|
| **A** | [Ripping Into Meat](https://opengameart.org/content/ripping-into-meat) | Eldritch Grim | not stated | MP3, 588 KB | CC0 |
| B | [Ripping Apart Carcass](https://freesound.org/people/ProductionNow/sounds/234236/) | ProductionNow | 60 s | WAV, 44.1 kHz, 16 bit, stereo, 10.1 MB | Creative Commons 0 |
| C | [Tearing Sinews, Breaking Bones](https://freesound.org/people/qubodup/sounds/211621/) | qubodup | 22.5 s | FLAC, 96 kHz, 16 bit, stereo | Creative Commons 0 |

B is probably the best of the three: a real chicken, a full minute, no compression. It needs an account at Freesound. C is CC0 only since 2 November 2026, and its text still points to the maker's rules for an older licence, so keep a copy of the page if it is taken.

### 5. Flesh burns (needed)

| | Sound | By | Length | Format | Licence |
|---|---|---|---|---|---|
| **A** | [Frying pan #2](https://bigsoundbank.com/frying-pan-2-s0144.html) | Joseph Sardin | 12 s | WAV, 44.1 kHz, 16 bit, mono, 1.0 MB | CC0 (public domain) |
| B | [Frying meat](https://freesound.org/people/giddster/sounds/387968/) | giddster | 26.1 s | WAV, 44.1 kHz, 32 bit, stereo | Creative Commons 0 |
| C | [Water that burns](https://bigsoundbank.com/water-that-burns-s0202.html) | Joseph Sardin | 2 min 3 s | WAV, 44.1 kHz, 16 bit, mono, 10.6 MB | CC0 (public domain) |

For the stinger's hole, the edges of a cut, and a body on fire. C is blood that lands on hot metal: 16 small and large drops.

### 6. Blood spurts (needed)

| | Sound | By | Length | Format | Licence |
|---|---|---|---|---|---|
| **A** | [Gore (grapefruit) #2](https://bigsoundbank.com/gore-grapefruit-2-s2588.html) | Joseph Sardin | 9 s | WAV, 48 kHz, 24 bit, mono, 1.3 MB | CC0 (public domain) |
| B | [Blood Gush / Spray](https://freesound.org/people/clif_creates/sounds/345985/) | clif_creates | 11.8 s | WAV, 48 kHz, 24 bit, mono | Creative Commons 0 |

B's page describes exactly what we need, a steady spray and then several spurts, but it needs an account.

### 7. Blood lands on metal or a suit (needed)

| | Sound | By | Length | Format | Licence |
|---|---|---|---|---|---|
| **A** | [25 CC0 mud sfx](https://opengameart.org/content/25-cc0-mud-sfx) | rubberduck | 25 sounds, length not stated | zip, 526 KB | CC0 |
| B | [Blood_Drips_Tomato](https://freesound.org/people/melissapons/sounds/178156/) | melissapons | 83 s | WAV, 48 kHz, 24 bit, mono | Creative Commons 0 |

25 takes, as this one is heard most often. B is tomatoes being squished: wet, but not only drops.

### 8. A body hits a wall (needed)

| | Sound | By | Length | Format | Licence |
|---|---|---|---|---|---|
| **A** | [Gore (pepper) #1](https://bigsoundbank.com/gore-pepper-1-s2589.html) | Joseph Sardin | 2 s | WAV, 48 kHz, 24 bit, mono, 0.2 MB | CC0 (public domain) |
| B | [Gore Impact - "LOT OF HEART"](https://freesound.org/people/magnuswaker/sounds/641046/) | magnuswaker | 1.1 s | WAV, 96 kHz, 24 bit, stereo | Creative Commons 0 |

On top of the game's own thud, `sfx_dirtyAir_impact_m_body` (40 m). Only for hits that hurt.

### 9. Blood boils without air (good)

| | Sound | By | Length | Format | Licence |
|---|---|---|---|---|---|
| **A** | [Big broth in a pot](https://bigsoundbank.com/big-broth-in-a-pot-s0491.html) | Joseph Sardin | 7 s | WAV, 48 kHz, 16 bit, mono, 0.6 MB | CC0 (public domain) |
| B | [Boiling Stew](https://freesound.org/people/Electroviolence/sounds/234552/) | Electroviolence | 32.8 s | WAV, 44.1 kHz, 16 bit, stereo | Creative Commons 0 |

Only for one's own wound, through one's own body, soft and dull. Others don't hear it.

### 10. A suit tears (needed)

| | Sound | By | Length | Format | Licence |
|---|---|---|---|---|---|
| **A** | [Cloth](https://bigsoundbank.com/cloth-s0013.html) | Joseph Sardin | 10 s, two short and two long tears | WAV, 44.1 kHz, 16 bit, mono, 0.8 MB | CC0 (public domain) |
| B | [Fabric Tear](https://freesound.org/people/exterminat/sounds/164805/) | exterminat | 27.1 s, a paper towel | WAV, 44.1 kHz, 16 bit, stereo | Creative Commons 0 |

Then the game's hiss, `sfx_player_suit_sprayed`.

### 11. A hook takes hold of a suit (extra)

| | Sound | By | Length | Format | Licence |
|---|---|---|---|---|---|
| **A** | [Climbing carabiner #1](https://bigsoundbank.com/climbing-carabiner-1-s1237.html) | Joseph Sardin | 1 s | WAV, 48 kHz, 24 bit, mono, 0.1 MB | CC0 (public domain) |
| B | [Karabiner_Click_05](https://freesound.org/people/Rudmer_Rotteveel/sounds/457461/) | Rudmer_Rotteveel | 0.8 s | WAV, 44.1 kHz, 16 bit, stereo | Creative Commons 0 |

### 12. Your heart, close to death (extra)

| | Sound | By | Length | Format | Licence |
|---|---|---|---|---|---|
| **A** | [Heart Beat #4](https://bigsoundbank.com/heart-beat-4-s1929.html) | Joseph Sardin | 47 s | WAV, 48 kHz, 24 bit, mono, 6.5 MB | CC0 (public domain) |
| B | [Lo-Fi Heartbeat](https://freesound.org/people/WatermelonDreams/sounds/794470/) | WatermelonDreams | 8 s | WAV, 48 kHz, 16 bit, stereo | Creative Commons 0 |

All the picks together are about 20 MB. What ends up in the mod is 7.9 MB. **Which stretches to cut, for which effect, is on [a page of its own](sound-cuts.md).**

## How each fits the silence of space

How the game does it is under [Sound without air](sound-and-ui.md#sound-without-air).

| Sounds | With air | Without air, somebody else's | Without air, one's own |
|---|---|---|---|
| 1, 2, 3, 4, 8 | clear, up to 40 m | dull copy, up to 15 m | dull and close: it comes through the bones |
| 5, 6, 7 | clear, up to 20 m | dull copy, up to 15 m, and softer than the first row | dull and soft |
| 10, 11 | clear, up to 15 m | dull copy, up to 15 m | clear: it is your suit |
| 9, 12 | not at all | not at all: only for one's own ears | dull and soft |

That others' bodies are dull and quiet without air, up to 15 m, is the owner's decision ([goals](../../../docs/goals.md#decisions-2026-12-23)). The dull copy is made by our own code when the bank is built: an octave lower, nothing above about 700 Hz, and after that 10 dB quieter than the clear one. Most of these sounds have little below 700 Hz, so the order matters ([why](sound-cuts.md#the-dull-copy)).

In the gore setting "Reduced", 1 to 4 become a dry cut or crack, and 6, 7 and 9 are off, as no blood is seen. With "Off", all of 1 to 9 are off ([Damage and death, section 5](damage-and-death.md#with-gore-on-full-reduced-and-off)).

**10, 11 and 12 play at every gore setting:** they are cloth, metal and your own heart, not flesh. Bodies are cut and limbs come off with "Off" too, and there the tear of the suit is all that is left of our sounds for it. So 10 plays once wherever a suit is cut, pierced or torn open: D1, D2, D3, D10, D11, D16 and D20. With "Reduced", where 10 also stands in for flesh, it still plays only once.

## What needs no download

| For | Use |
|---|---|
| Radio, chat, joining and leaving, a lost connection | the game's own, see [sounds of the interface](sound-and-ui.md#sounds-of-the-interface) |
| Ping, danger | the game's own alarms |
| Glass, cold, electricity, fire, air that escapes | the game's own, in [player rig, section 7](player-rig.md#7-sound) |
| Cries and breath | the game's own, `vo_player_grunt_*`, `vo_player_exertion_*` |
| Choking | the game's own, `vo_player_exertion_breath_panic_os`: 8 to 15 s of panicked breath. It is flat, so it goes over the radio |
| A long tone when a team-mate's heart stops | a plain tone. Our code can make that itself |

## Further second choices

Only for the case that a first pick disappoints. **None is approved,** and nobody has listened to them. Our tools may fetch all but 8, once the owner says yes.

| | Sound | File | Licence | How it fits |
|---|---|---|---|---|
| 2 | [Grizzly Bear Eating](https://www.nps.gov/yell/learn/photosmultimedia/grizzlysounds.htm), 13 s | [MP3, 0.3 MB](https://www.nps.gov/nps-audiovideo/legacy/mp3/imr/avElement/yell-YELLgrizzlyB20160624SM3031431.mp3) | public domain (N) | A bear breaks the bones of a dead bison. Growls have to be cut out |
| 3 | [Grizzly Bear Eating](https://www.nps.gov/yell/learn/photosmultimedia/grizzlysounds.htm), 10 s | [MP3, 0.3 MB](https://www.nps.gov/nps-audiovideo/legacy/mp3/imr/avElement/yell-YELLgrizzlyA20160624SM3031431.mp3) | public domain (N) | Real flesh, but tearing and not a clean cut |
| 5 | [Sauteing leeks](https://commons.wikimedia.org/wiki/File:Sauteing_leeks.ogg), 23 s | [OGG, 0.3 MB](https://upload.wikimedia.org/wikipedia/commons/2/2c/Sauteing_leeks.ogg) | public domain (P) | An even sizzle that can loop |
| 6 | [Emptying syringe in water, fast](https://commons.wikimedia.org/wiki/File:Emptying_syringe_in_water_fast.ogg), 1.5 s | [OGG, 34 KB](https://upload.wikimedia.org/wikipedia/commons/4/46/Emptying_syringe_in_water_fast.ogg) | public domain (P) | A thin jet under pressure |
| 8 | 12 wet towel hitting/falling/punching floor sounds, qubodup at OpenGameArt | [7z, 1.2 MB](https://opengameart.org/sites/default/files/wet_towel_on_floor.7z), only by a person | CC0 | A wet towel on a stone floor. The text file inside names another licence. The maker says on the page to ignore it |
| 11 | [Buckling on seatbelt](https://commons.wikimedia.org/wiki/File:Buckling_on_seatbelt_clattering.ogg), 4.7 s | [OGG, 0.1 MB](https://upload.wikimedia.org/wikipedia/commons/b/b3/Buckling_on_seatbelt_clattering.ogg) | public domain (P) | Metal, webbing and a lock, as on a suit's harness |
| 12 | [Athletic bradycardia](https://commons.wikimedia.org/wiki/File:Athletic_bradycardia_wav.wav), 20 s | [WAV, 1.8 MB](https://upload.wikimedia.org/wikipedia/commons/5/59/Athletic_bradycardia_wav.wav) | CC0 | A real heart at 42 beats a minute |
| 13 | [Man coughing](https://commons.wikimedia.org/wiki/File:Man_coughing.ogg), 4.8 s, and [Short coughs](https://commons.wikimedia.org/wiki/File:Short_coughs.ogg), 3.1 s | [OGG, 78 KB](https://upload.wikimedia.org/wikipedia/commons/c/cc/Man_coughing.ogg), [OGG, 54 KB](https://upload.wikimedia.org/wikipedia/commons/a/a6/Short_coughs.ogg) | public domain (P) | Not in the twelve: the cough that [Damage and death](damage-and-death.md#12-what-is-needed-from-other-work) wants for radiation |

- **Public domain (P):** from the project PDSounds, whose makers release their recordings with "no strings attached", as each page quotes. Copied to Wikimedia Commons by a volunteer.
- **Public domain (N):** from the National Park Service of the USA. Its [sound library](https://www.nps.gov/yell/learn/photosmultimedia/soundlibrary.htm) may be "used without limitation" and asks for credit to the "National Park Service" where that fits.
- For 9 and 10 nothing better than the first picks was found.

## Looked at and not taken

| Sound | Why |
|---|---|
| [8 wet squish, slurp impacts](https://opengameart.org/content/8-wet-squish-slurp-impacts) | CC0 on the page, but somebody else than its maker put it there, and the maker's own terms couldn't be read: the page only links to a copy in a web archive |
| [bone_flesh crush/ punch](https://freesound.org/people/satanicupsman/sounds/144015/) | CC0 on the page, but it is mixed from a sound "that someone uploaded", with no word on that one's licence |
| [Splatter - body falling apart](https://freesound.org/people/Aegersum/sounds/344904/) | The same: made "from various sounds" |
| [Bone Crunch Fast](https://freesound.org/people/BrassKnucklesFilms/sounds/192146/) | CC0 on the page, but its text asks to be named |
| [Carabiner Attach to Harness](https://freesound.org/people/Kinoton/sounds/399926/) | CC0 on the page, but its text speaks of a further agreement |
| [R15-45-Heart Beat](https://freesound.org/people/craigsmith/sounds/482826/) | Copied from old film studio tapes. Who owns those isn't said |
| [Sizzling Steaks on a Gas Grill](https://freesound.org/people/Urkki69/sounds/587177/), [Squish Sounds Effects](https://opengameart.org/content/squish-sounds-effects) | Compressed too much |
| 5 break, crunch impacts, 37 hits/punches, 2 wooden squish splatter sequences (OpenGameArt) | CC0 on the page, but put there by somebody else than their maker, whose own terms aren't on it |
| Packs at itch.io, BudgetPixel, Remotion | Paid, or not CC0 |
