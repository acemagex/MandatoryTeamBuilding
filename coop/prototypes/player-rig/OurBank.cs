// Spike, not shipped: writes a sound bank for the game's own sound engine (Wwise 2019.2, bank version 135) out of plain PCM sounds,
// so ours play through the game's mix, its volume settings, its room for voices and its distances. No Wwise tools and no game data needed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ShipCoop
{
    public sealed class OurSound
    {
        public string Name; public short[] Pcm; public int Rate = 48000; public int Channels = 1;
        public float Reach;          // metres until silent; 0: not placed in the world
        public float Louder;         // dB
        public bool Again;           // loops until stopped
    }

    public static class OurBank
    {
        const uint Version = 135, SfxLanguage = 393239870;   // the hash of "SFX": no language
        public const uint PlayerBus = 4083419649;            // where the game's own player impacts and helmet break play: under its effects volume

        // Names become numbers the way Wwise does it, so PostEvent works by name as well.
        public static uint Hash(string name) { var h = 2166136261u; foreach (var b in Encoding.ASCII.GetBytes(name.ToLowerInvariant())) h = unchecked(h * 16777619) ^ b; return h; }

        public static byte[] Make(string bank, IList<OurSound> sounds, uint bus)
        {
            var media = new MemoryStream(); var index = new MemoryStream(); var things = new MemoryStream(); BinaryWriter m = new BinaryWriter(media), x = new BinaryWriter(index), h = new BinaryWriter(things); var count = 0;
            foreach (var s in sounds)
            {
                while (media.Length % 16 != 0) m.Write((byte)0);
                var at = (uint)media.Length; Wave(m, s); var size = (uint)media.Length - at; uint source = Hash(s.Name + "/pcm"), sound = Hash(s.Name + "/sound"), play = Hash(s.Name + "/play"), stop = Hash(s.Name + "/stop"), far = Hash(s.Name + "/reach");
                x.Write(source); x.Write(at); x.Write(size);
                if (s.Reach > 0) { Thing(h, 14, far, w => Attenuation(w, s.Reach)); count++; }
                Thing(h, 2, sound, w =>
                {
                    w.Write(0x00010001u); w.Write((byte)0); w.Write(source); w.Write(size); w.Write((byte)0);       // PCM, kept in the bank
                    w.Write((byte)0); w.Write((byte)0); w.Write((byte)0);                                          // no effects
                    w.Write(bus); w.Write(0u); w.Write((byte)0);                                                  // its bus, no parent
                    var have = new List<KeyValuePair<byte, uint>>(); if (s.Louder != 0) have.Add(P(0, BitConverter.ToUInt32(BitConverter.GetBytes(s.Louder), 0))); if (s.Again) have.Add(P(58, 0)); if (s.Reach > 0) have.Add(P(70, far));
                    w.Write((byte)have.Count); foreach (var p in have) w.Write(p.Key); foreach (var p in have) w.Write(p.Value); w.Write((byte)0);
                    if (s.Reach > 0) { w.Write((byte)3); w.Write((byte)10); } else w.Write((byte)0);               // placed in the world, with distance; or not
                    w.Write((byte)0); w.Write(0u);                                                                // no extra sends
                    w.Write((byte)0); w.Write((byte)1); w.Write((ushort)0); w.Write((byte)0); w.Write((byte)0);   // no limit of its own
                    w.Write((byte)0); w.Write((byte)0); w.Write((ushort)0);
                });
                Thing(h, 3, play, w => { w.Write((ushort)0x0403); w.Write(sound); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); w.Write((byte)4); w.Write(Hash(bank)); });
                Thing(h, 4, Hash(s.Name), w => { w.Write((byte)1); w.Write(play); });
                Thing(h, 3, stop, w => { w.Write((ushort)0x0103); w.Write(sound); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); w.Write((byte)4); w.Write((byte)6); w.Write((byte)0); });
                Thing(h, 4, Hash(s.Name + "_stop"), w => { w.Write((byte)1); w.Write(stop); }); count += 5;
            }
            var file = new MemoryStream(); var f = new BinaryWriter(file);
            Chunk(f, "BKHD", w => { w.Write(Version); w.Write(Hash(bank)); w.Write(SfxLanguage); w.Write(16u); w.Write(0u); while ((8 + w.BaseStream.Length + 8 + index.Length + 8) % 16 != 0) w.Write((byte)0); });
            Chunk(f, "DIDX", w => w.Write(index.ToArray())); Chunk(f, "DATA", w => w.Write(media.ToArray())); Chunk(f, "HIRC", w => { w.Write((uint)count); w.Write(things.ToArray()); });
            return file.ToArray();
        }

        static KeyValuePair<byte, uint> P(byte k, uint v) { return new KeyValuePair<byte, uint>(k, v); }
        static void Chunk(BinaryWriter f, string name, Action<BinaryWriter> fill) { var s = new MemoryStream(); fill(new BinaryWriter(s)); f.Write(Encoding.ASCII.GetBytes(name)); f.Write((uint)s.Length); f.Write(s.ToArray()); }
        static void Thing(BinaryWriter h, byte kind, uint id, Action<BinaryWriter> fill) { var s = new MemoryStream(); fill(new BinaryWriter(s)); h.Write(kind); h.Write((uint)s.Length + 4); h.Write(id); h.Write(s.ToArray()); }

        static void Attenuation(BinaryWriter w, float reach)
        {
            w.Write((byte)0); w.Write((byte)0); for (var i = 0; i < 6; i++) w.Write((byte)255);                      // only volume follows distance
            w.Write((byte)1); w.Write((byte)2); w.Write((ushort)3);
            w.Write(0f); w.Write(0f); w.Write(4u); w.Write(reach * 0.35f); w.Write(-0.6f); w.Write(4u); w.Write(reach); w.Write(-1f); w.Write(4u); w.Write((ushort)0);
        }

        static void Wave(BinaryWriter w, OurSound s)
        {
            var bytes = s.Pcm.Length * 2;
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(4 + 8 + 24 + 8 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(24); w.Write((ushort)0xFFFE); w.Write((ushort)s.Channels); w.Write(s.Rate); w.Write(s.Rate * 2 * s.Channels); w.Write((ushort)(2 * s.Channels)); w.Write((ushort)16);
            w.Write((ushort)6); w.Write((ushort)0); w.Write((uint)(s.Channels | 1 << 8 | (s.Channels == 1 ? 4 : 3) << 12));
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes); foreach (var v in s.Pcm) w.Write(v);
        }
    }
}
