// How the others' cries come out of the radio. The game gives every voice of its crew three of the sound engine's own effects: a compressor, a distortion and an equaliser (read in Speech.bnk).
// They are on the voices and not on the bus, and our cries have only that bus in common with them. So they came through without a filter.
// Here they get effects of the same kinds, and the band of a small loudspeaker. The settings are written into our bank (SoundBank.cs), and the sound engine does the rest. No game code here.
//
// The bus has effects as well: a compressor, a light distortion, an equaliser. The filters of our own go round it, so that a cry is pressed once and not twice. Nothing else is lost (docs\dying.md).
using System;
using System.IO;

namespace ShipCoop
{
    // One of the sound engine's own effects with its settings, for sounds in a bank.
    public sealed class BankEffect { public string Name; public uint Kind; public byte[] Settings; }

    public static class RadioFilter
    {
        enum Rough : uint { Overdrive = 1, Heavy = 2 }
        public const int Clear = 0, Crew = 1, Helmet = 2, Bad = 3, Usual = Bad;   // Clear: as before. Crew: as the game's own, whose recordings sound like a radio already. Bad: a bad line, which the owner has chosen (2026-12-27)

        enum Shape : uint { LowPass, HighPass, Peak = 6 }
        struct Band { public Shape Is; public float Db, Hz, Q; }
        static Band Above(float hz) => new Band { Is = Shape.HighPass, Hz = hz, Q = 1 };
        static Band Below(float hz) => new Band { Is = Shape.LowPass, Hz = hz, Q = 1 };
        static Band Peak(float hz, float db, float q) => new Band { Is = Shape.Peak, Hz = hz, Db = db, Q = q };

        // In the order in which a voice goes through them. Four are the most that a sound can have. The band comes twice: what the distortion adds outside of it goes away again.
        static readonly BankEffect[][] sEffects =
        {
            new BankEffect[0],
            new[] { Compressor("crew-press", -18, 2, 0.1f, 0.1f), Distortion("crew-grit", Rough.Heavy, 20, 0, 81), Equaliser("crew-tone", Peak(2500, -4, 0.7f)) },
            new[] { Equaliser("helmet-in", Above(450), Below(3400)), Compressor("helmet-press", -24, 4, 0.01f, 0.15f), Distortion("helmet-grit", Rough.Overdrive, 20, 0, 50), Equaliser("helmet-out", Above(420), Below(3000), Peak(1800, 5, 1)) },
            new[] { Equaliser("bad-in", Above(700), Below(2600)), Compressor("bad-press", -30, 8, 0.005f, 0.1f), Distortion("bad-grit", Rough.Heavy, 40, 20, 80), Equaliser("bad-out", Above(650), Below(2300), Peak(1500, 7, 1)) },
        };

        // So that a scream is about as loud through each as a clear one, in dB. Measured with BankTest.exe. What is recorded softly comes out louder than that: Utter.Lifted.
        static readonly float[] sLouder = { 0, 9.5f, 12.5f, 18 };

        public static int Many => sEffects.Length;
        public static BankEffect[] Effects(int strong) => sEffects[strong];
        public static float Louder(int strong) => sLouder[strong];
        public static uint Bus(int strong) => strong <= Crew ? SoundBank.RadioBus : SoundBank.SpeechBus;
        // What the game takes off every voice of its crew besides, at the top and at the bottom: from 0 to 100, as the sound engine counts it.
        public static float NoHighs(int strong) => strong == Crew ? 12 : 0;
        public static float NoLows(int strong) => strong == Crew ? 10 : 0;

        // ---- The settings, as the sound engine reads them

        static byte[] Bytes(Action<BinaryWriter> fill) { var s = new MemoryStream(); fill(new BinaryWriter(s)); return s.ToArray(); }

        static void Three(BinaryWriter w, params Band[] bands)
        {
            if (bands.Length > 3) throw new ArgumentException("an equaliser has three bands");
            for (var i = 0; i < 3; i++)
            {
                var on = i < bands.Length; var b = on ? bands[i] : Peak(1000, 0, 1);
                w.Write((uint)b.Is); w.Write(b.Db); w.Write(b.Hz); w.Write(b.Q); w.Write(on);
            }
        }

        static BankEffect Equaliser(string name, params Band[] bands) => new BankEffect { Name = name, Kind = 0x00690003, Settings = Bytes(w => { Three(w, bands); w.Write(0f); w.Write(true); }) };

        // above: dB from which on it presses. by: 4 leaves a quarter of what is above. attack, release: seconds.
        static BankEffect Compressor(string name, float above, float by, float attack, float release) =>
            new BankEffect { Name = name, Kind = 0x006C0003, Settings = Bytes(w => { w.Write(above); w.Write(by); w.Write(attack); w.Write(release); w.Write(0f); w.Write(true); w.Write(true); }) };

        // All in percent. drive: how hard it is pushed. rough: how much of the lower half of the wave is turned up. wet: how much of the voice goes through it.
        static BankEffect Distortion(string name, Rough kind, float drive, float rough, float wet) =>
            new BankEffect { Name = name, Kind = 0x007E0003, Settings = Bytes(w => { Three(w); Three(w); w.Write((uint)kind); w.Write(drive); w.Write(0f); w.Write(rough); w.Write(-4f); w.Write(wet); }) };   // the game has the heavy one on its crew
    }
}
