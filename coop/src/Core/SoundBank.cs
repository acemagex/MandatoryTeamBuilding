// Writes a sound bank for the game's own sound engine (Wwise 2019.2, bank version 135) out of plain samples. So our sounds
// play through the game's mix: its volume settings, its room for voices, its distances, and its silence without air.
// Needs no tool of Wwise and nothing of the game's. How it was found out: docs\sounds.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ShipCoop
{
    // One recording: one channel, 16 bits.
    public sealed class Wave
    {
        public int Rate;
        public byte[] Pcm;

        public float Seconds => Pcm.Length / 2f / Rate;

        public byte[] ToFile()
        {
            var file = new MemoryStream();
            var w = new BinaryWriter(file);
            w.Write(Letters("RIFF")); w.Write(36 + Pcm.Length); w.Write(Letters("WAVEfmt ")); w.Write(16);
            w.Write((ushort)1); w.Write((ushort)1); w.Write(Rate); w.Write(Rate * 2); w.Write((ushort)2); w.Write((ushort)16);
            w.Write(Letters("data")); w.Write(Pcm.Length); w.Write(Pcm);
            return file.ToArray();
        }

        // Only what ToFile writes. Anything else is an error, and no reason to guess.
        public static Wave Read(byte[] file)
        {
            if (file.Length < 44 || !Has(file, 0, "RIFF") || !Has(file, 8, "WAVEfmt ") || !Has(file, 36, "data")) throw new InvalidDataException("not a WAV file of ours");
            if (BitConverter.ToUInt16(file, 20) != 1 || BitConverter.ToUInt16(file, 22) != 1 || BitConverter.ToUInt16(file, 34) != 16) throw new InvalidDataException("not one channel of 16 bits");
            var size = BitConverter.ToInt32(file, 40);
            if (size <= 0 || size % 2 != 0 || size != file.Length - 44) throw new InvalidDataException("the WAV file is " + (file.Length - 44) + " bytes long and says " + size);
            var pcm = new byte[size];
            Buffer.BlockCopy(file, 44, pcm, 0, size);
            return new Wave { Rate = BitConverter.ToInt32(file, 24), Pcm = pcm };
        }

        static bool Has(byte[] file, int at, string word) { for (var i = 0; i < word.Length; i++) if (file[at + i] != word[i]) return false; return true; }
        internal static byte[] Letters(string word) => Encoding.ASCII.GetBytes(word);
    }

    // One way to play a recording, with an event of its own. Several can share a recording.
    public sealed class BankVoice
    {
        public string Event, Of;     // Of: the name of its recording
        public GameTake Theirs;      // instead of Of: one that the game has in a bank of its own. Only its number is written down here
        public uint Bus;
        public float Reach;          // metres until it is silent. 0: not placed in the world
        public float Louder;         // dB
        public bool Again;           // until it is stopped
        public float From, Long;     // seconds: only a stretch of the recording. Long 0: all of it
        public BankEffect[] Effects = new BankEffect[0];   // of the sound engine's own, four at the most
        public float NoHighs, NoLows; // how much it takes off at the top and at the bottom, 0 to 100
    }

    public static class SoundBank
    {
        const uint Version = 135, NoLanguage = 393239870;   // the hash of "SFX"
        const int Rises = 10, Falls = 50;                   // milliseconds at both ends of a stretch, so that it doesn't click

        // Of the game's own (docs\design\sound-and-ui.md#sound-without-air).
        public const uint PlayerBus = 4083419649;           // the player's own body: always heard
        public const uint WorldBus = 2644828554;            // collisions: silent without air, until the suit makes the sound up
        public const uint RadioBus = 476965299;             // the voices of the crew: as over the radio, in one's own helmet
        public const uint SpeechBus = 2383602519;           // the one above it: the same setting for the volume of speech, and none of the radio's effects

        // Wwise goes by numbers, and makes them from the names like this.
        public static uint Hash(string name)
        {
            var h = 2166136261u;
            foreach (var c in name.ToLowerInvariant()) h = unchecked(h * 16777619) ^ (byte)c;
            return h;
        }

        public static byte[] Make(string bank, IEnumerable<KeyValuePair<string, Wave>> recordings, IEnumerable<BankVoice> voices)
        {
            var media = new MemoryStream(); var index = new MemoryStream(); var things = new MemoryStream();
            BinaryWriter m = new BinaryWriter(media), x = new BinaryWriter(index), h = new BinaryWriter(things);
            var sizes = new Dictionary<string, uint>();
            foreach (var one in recordings)
            {
                while (media.Length % 16 != 0) m.Write((byte)0);
                var at = (uint)media.Length;
                Sample(m, one.Value);
                sizes.Add(one.Key, (uint)media.Length - at);
                x.Write(Media(one.Key)); x.Write(at); x.Write(sizes[one.Key]);
            }

            var all = voices.ToArray();
            var count = 0u;
            foreach (var effect in all.SelectMany(v => v.Effects).GroupBy(e => e.Name).Select(g => g.First())) { Thing(h, 16, Effect(bank, effect), w => { w.Write(effect.Kind); w.Write(effect.Settings.Length); w.Write(effect.Settings); w.Write(new byte[7]); }); count++; }
            foreach (var reach in all.Select(v => v.Reach).Where(r => r > 0).Distinct()) { Thing(h, 14, Fading(bank, reach), w => Fade(w, reach)); count++; }
            foreach (var v in all)
            {
                uint sound = Hash(v.Event + "/sound"), play = Hash(v.Event + "/play");
                Thing(h, 2, sound, w => Sound(w, bank, v, v.Theirs == null ? sizes[v.Of] : 0));
                var does = new List<uint> { play };
                Thing(h, 3, play, w => { Does(w, 0x0403, sound, v.Long > 0 ? new[] { (Rising, Rises) } : new (byte, int)[0]); w.Write((byte)4); w.Write(Hash(bank)); });
                if (v.Long > 0)   // the engine itself goes to its beginning and ends it: that is exact, and our frames aren't
                {
                    uint seek = Hash(v.Event + "/seek"), stop = Hash(v.Event + "/stop"); does.Add(seek); does.Add(stop);
                    Thing(h, 3, seek, w => { Does(w, 0x1E03, sound); w.Write((byte)0); w.Write(v.From * 1000); w.Write(0f); w.Write(0f); w.Write((byte)0); w.Write((byte)0); });   // to a time in milliseconds, not to a part of it, and with nothing by chance
                    Thing(h, 3, stop, w => { Does(w, 0x0103, sound, (Waiting, Math.Max(0, (int)(v.Long * 1000) - Falls)), (Rising, Falls)); w.Write((byte)4); w.Write((byte)6); w.Write((byte)0); });
                }
                Thing(h, 4, Hash(v.Event), w => { w.Write((byte)does.Count); foreach (var one in does) w.Write(one); });
                count += (uint)does.Count + 2;
            }

            var file = new MemoryStream();
            var f = new BinaryWriter(file);
            Chunk(f, "BKHD", w =>
            {
                w.Write(Version); w.Write(Hash(bank)); w.Write(NoLanguage); w.Write(16u); w.Write(0u);
                while ((8 + w.BaseStream.Length + 8 + index.Length + 8) % 16 != 0) w.Write((byte)0);   // the recordings have to start at a multiple of 16
            });
            if (index.Length > 0) { Chunk(f, "DIDX", w => w.Write(index.ToArray())); Chunk(f, "DATA", w => w.Write(media.ToArray())); }   // the game's own without recordings have neither
            Chunk(f, "HIRC", w => { w.Write(count); w.Write(things.ToArray()); });
            return file.ToArray();
        }

        // The first part of everything that an event can do: what, to which sound, and when and how slowly, in milliseconds.
        const byte Waiting = 15, Rising = 16;   // the same number for how slowly it falls
        static void Does(BinaryWriter w, ushort what, uint sound, params (byte Is, int Ms)[] with)
        {
            w.Write(what); w.Write(sound); w.Write((byte)0); w.Write((byte)with.Length);
            foreach (var one in with) w.Write(one.Is);
            foreach (var one in with) w.Write(one.Ms);
            w.Write((byte)0);   // and nothing by chance
        }

        static uint Media(string recording) => Hash(recording + "/pcm");
        static uint Effect(string bank, BankEffect effect) => Hash(bank + "/effect/" + effect.Name);
        static uint Fading(string bank, float reach) => Hash(bank + "/reach/" + (int)(reach * 100));

        static void Sound(BinaryWriter w, string bank, BankVoice v, uint size)
        {
            if (v.Theirs != null) { w.Write(0x00040001u); w.Write((byte)0); w.Write(v.Theirs.Id); w.Write(v.Theirs.Size); w.Write((byte)0); }   // packed (Vorbis), and in whichever bank has it, as the game's own sounds say it
            else { w.Write(0x00010001u); w.Write((byte)0); w.Write(Media(v.Of)); w.Write(size); w.Write((byte)0); }   // plain samples, kept in the bank
            var effects = v.Effects;
            w.Write((byte)(effects.Length > 0 ? 1 : 0)); w.Write((byte)effects.Length);                     // its own effects
            if (effects.Length > 0) w.Write((byte)0);                                                       // none of them is turned off
            for (var i = 0; i < effects.Length; i++) { w.Write((byte)i); w.Write(Effect(bank, effects[i])); w.Write((byte)1); w.Write((byte)0); }   // shared by all sounds that have it
            w.Write((byte)0);
            w.Write(v.Bus); w.Write(0u); w.Write((byte)0);                                                  // its bus, no parent
            var has = new List<KeyValuePair<byte, uint>>();
            if (v.Louder != 0) has.Add(new KeyValuePair<byte, uint>(0, BitConverter.ToUInt32(BitConverter.GetBytes(v.Louder), 0)));
            if (v.NoHighs > 0) has.Add(new KeyValuePair<byte, uint>(3, BitConverter.ToUInt32(BitConverter.GetBytes(v.NoHighs), 0)));
            if (v.NoLows > 0) has.Add(new KeyValuePair<byte, uint>(4, BitConverter.ToUInt32(BitConverter.GetBytes(v.NoLows), 0)));
            if (v.Again) has.Add(new KeyValuePair<byte, uint>(58, 0));
            if (v.Reach > 0) has.Add(new KeyValuePair<byte, uint>(70, Fading(bank, v.Reach)));
            w.Write((byte)has.Count);
            foreach (var p in has) w.Write(p.Key);
            foreach (var p in has) w.Write(p.Value);
            w.Write((byte)0);
            if (v.Reach > 0) { w.Write((byte)3); w.Write((byte)10); } else w.Write((byte)0);                // placed in the world, with distance; or not
            w.Write((byte)0); w.Write(0u);                                                                 // no extra sends
            w.Write((byte)0); w.Write((byte)1); w.Write((ushort)0); w.Write((byte)0); w.Write((byte)0);    // no limit of its own
            w.Write((byte)0); w.Write((byte)0); w.Write((ushort)0);
        }

        // Only the loudness follows the distance: 8 dB down at a third of the way, and gone at the end.
        static void Fade(BinaryWriter w, float reach)
        {
            w.Write((byte)0); w.Write((byte)0);
            for (var i = 0; i < 6; i++) w.Write((byte)255);
            w.Write((byte)1); w.Write((byte)2); w.Write((ushort)3);
            w.Write(0f); w.Write(0f); w.Write(4u);
            w.Write(reach * 0.35f); w.Write(-0.6f); w.Write(4u);
            w.Write(reach); w.Write(-1f); w.Write(4u);
            w.Write((ushort)0);
        }

        static void Sample(BinaryWriter w, Wave wave)
        {
            w.Write(Wave.Letters("RIFF")); w.Write(4 + 8 + 24 + 8 + wave.Pcm.Length); w.Write(Wave.Letters("WAVEfmt ")); w.Write(24);
            w.Write((ushort)0xFFFE); w.Write((ushort)1); w.Write(wave.Rate); w.Write(wave.Rate * 2); w.Write((ushort)2); w.Write((ushort)16);
            w.Write((ushort)6); w.Write((ushort)0); w.Write(1u | 1u << 8 | 4u << 12);   // one channel, in the middle
            w.Write(Wave.Letters("data")); w.Write(wave.Pcm.Length); w.Write(wave.Pcm);
        }

        static void Chunk(BinaryWriter f, string name, Action<BinaryWriter> fill)
        {
            var s = new MemoryStream();
            fill(new BinaryWriter(s));
            f.Write(Wave.Letters(name)); f.Write((uint)s.Length); f.Write(s.ToArray());
        }

        static void Thing(BinaryWriter h, byte kind, uint id, Action<BinaryWriter> fill)
        {
            var s = new MemoryStream();
            fill(new BinaryWriter(s));
            h.Write(kind); h.Write((uint)s.Length + 4); h.Write(id); h.Write(s.ToArray());
        }
    }
}
