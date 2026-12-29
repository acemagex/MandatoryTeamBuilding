// The cut list: which stretch of which download becomes which take, and what is done to it. Change a line, run tools\sounds.ps1.
// Why each stretch: docs\design\sound-cuts.md. Times are seconds in the untouched file. How loud each file is doesn't
// matter here: every take ends up equally loud.
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    sealed class Made { public string Name; public double[] X; public int Rate; }

    sealed class Cuts
    {
        public const int Clear = 48000, Dull = 24000;   // the dull ones have nothing above 700 Hz
        const double Lower = -8;                        // half-tones, for every crack of sound 2. The owner's choice by ear, 2026-12-24
        const double Under = -6;                        // dB, a knock against the crack that it lies under
        const double Deep = 1000;                       // Hz: only what is below this in a knock goes under a crack
        const double DullBelow = 700;                   // Hz
        static readonly double[] sVersions = { 0, 2, -2 };   // half-tones, where there is one good stretch only

        // The breaks of sound 1 that lie under other sounds: which file, and where in it. The long ones ring to their end.
        static readonly KeyValuePair<int, double> k9 = Knock(9, 0.085), k2 = Knock(2, 0.075), k3 = Knock(3, 0.165), k4 = Knock(4, 0.435), k7 = Knock(7, 0.255);
        static readonly KeyValuePair<int, double> kLong1 = Knock(1, 0.145), kLong6 = Knock(6, 0.365);
        static KeyValuePair<int, double> Knock(int file, double from) => new KeyValuePair<int, double>(file, from);

        readonly Originals mFrom;
        readonly Dictionary<string, int> mCount = new Dictionary<string, int>();
        public Cuts(Originals from) { mFrom = from; }

        public IEnumerable<Made> All()
        {
            // 1. A bone breaks
            for (var n = 1; n <= 10; n++) yield return Take(Heard.Break, Sound(Whole(1, n)));
            for (var n = 1; n <= 10; n++) yield return Take(Heard.Break, Muffled(Whole(1, n)), true);

            // 2. A body in the press. Each crack on two knocks
            var cracks = new[] { Cut(2, 3.85, 4.00), Cut(2, 5.33, 5.60), Cut(2, 6.94, 7.08), Cut(2, 25.06, 25.36), Cut(2, 26.50, 26.70), Cut(2, 2.24, 2.58), Cut(2, 23.64, 23.78) };
            var first = new[] { k9, k2, k3, k4, k7, k9, k2 };
            var second = new[] { k4, k7, k9, k2, k3, k7, k4 };
            for (var i = 0; i < cracks.Length; i++) yield return Take(Heard.Crack, On(first[i], Sound(cracks[i], Lower)));
            for (var i = 0; i < cracks.Length; i++) yield return Take(Heard.Crack, On(second[i], Sound(cracks[i], Lower)));
            for (var i = 0; i < cracks.Length; i++) yield return Take(Heard.Crack, MuffledOn(first[i], cracks[i]), true);
            yield return Take(Heard.LastCrack, On(kLong1, Sound(cracks[0], Lower)));
            yield return Take(Heard.LastCrack, On(kLong6, Sound(cracks[6], Lower)));
            yield return Take(Heard.LastCrack, On(kLong1, Sound(cracks[4], Lower)));
            yield return Take(Heard.LastCrack, On(kLong6, Sound(cracks[2], Lower)));
            yield return Take(Heard.LastCrack, MuffledOn(kLong1, cracks[0]), true);
            yield return Take(Heard.LastCrack, MuffledOn(kLong6, cracks[6]), true);
            yield return Take(Heard.Clicks, On(k9, Sound(Cut(2, 0.51, 0.95), Lower)));
            yield return Take(Heard.Clicks, On(k2, Sound(Cut(2, 31.44, 31.74), Lower)));
            yield return Take(Heard.Clicks, On(k3, Sound(Cut(2, 8.80, 9.12), Lower)));
            yield return Take(Heard.Clicks, On(k4, Sound(Cut(2, 28.45, 28.84), Lower)));

            // 3. A cutter goes through flesh. Without air it is mostly the bone under it
            yield return Take(Heard.Cut, Sound(Cut(3, 2.20, 2.60)));
            yield return Take(Heard.Cut, Sound(Cut(3, 0.30, 0.80)));
            yield return Take(Heard.Stab, Sound(Cut(3, 3.42, 3.62)));
            foreach (var knock in new[] { k2, k3, k9 }) yield return Take(Heard.Stab, MuffledOn(knock, Cut(3, 3.42, 3.62)), true);
            yield return Take(Heard.SoftCut, Sound(Cut(3, 0.84, 1.28)));
            yield return Take(Heard.SoftCut, Sound(Cut(3, 1.72, 2.08)));

            // 4. Something is torn off
            var rips = new[] { Cut(4, 1.80, 2.34), Cut(4, 3.46, 3.82), Cut(4, 7.62, 7.94), Cut(4, 19.16, 19.46), Cut(4, 24.16, 24.40), Cut(4, 26.90, 27.22) };
            foreach (var rip in rips) yield return Take(Heard.Rip, Sound(rip));
            foreach (var rip in rips) yield return Take(Heard.Rip, Muffled(rip), true);

            // 5. Flesh burns. Hardly anything deep in it: without air a soft rumble
            yield return Take(Heard.Burning, Shape.Round(Sound(Raw(5, 0.10, 4.30)), Clear, 0.2));
            yield return Take(Heard.Burning, Shape.Round(Muffled(Raw(5, 0.10, 4.30)), Dull, 0.4), true);
            foreach (var from in new[] { 5.20, 8.00, 10.20 }) yield return Take(Heard.Burst, Sound(Faded(Raw(5, from, from + 0.4), 0.003, 0.397)));

            // 6. Blood spurts: the strong ones, then the weak ones
            foreach (var cut in new[] { Cut(6, 1.29, 1.52), Cut(6, 1.09, 1.29), Cut(6, 0.73, 0.97), Cut(6, 0.50, 0.64) }) yield return Take(Heard.Spurt, Sound(cut));
            foreach (var cut in new[] { Cut(6, 0.73, 0.97), Cut(6, 4.38, 4.80) }) yield return Take(Heard.Spurt, Muffled(cut), true);
            foreach (var cut in new[] { Cut(6, 3.72, 4.24), Cut(6, 4.38, 4.80) }) yield return Take(Heard.WeakSpurt, Sound(cut));

            // 7. Blood lands. Dull only those with something deep in them
            for (var n = 1; n <= 25; n++) yield return Take(Heard.Drop, Sound(Whole(7, n)));
            foreach (var n in new[] { 3, 8, 11, 12, 17, 18, 19, 24 }) yield return Take(Heard.Drop, Muffled(Whole(7, n)), true);

            // 8. A body meets a wall: a knock, and at once a crunch. A hard one also breaks something, and clicks
            Original knock8 = Cut(8, 0.14, 0.21), crunch = Cut(8, 0.40, 0.80), click = Cut(8, 0.99, 1.12);
            var breaks = new[] { 2, 9, 3 };
            for (var i = 0; i < 3; i++)
            {
                double[] knock = Sound(knock8, sVersions[i]), crunch_ = Sound(crunch, sVersions[i]), click_ = Sound(click, sVersions[i]), bone = Sound(Whole(1, breaks[i]));
                yield return Take(Heard.Hit, Shape.Together(Clear, Shape.At(0, knock), Shape.At(0.010, crunch_)));
                yield return Take(Heard.HardHit, Shape.Together(Clear, Shape.At(0, knock), Shape.At(0.010, crunch_), Shape.At(0, bone), Shape.At(0.45, click_)));
            }
            for (var i = 0; i < 3; i++)
            {
                double[] knock = Muffled(knock8), crunch_ = Muffled(crunch), bone = Muffled(Whole(1, breaks[i]));
                yield return Take(Heard.Hit, Shape.Together(Dull, Shape.At(0, knock), Shape.At(0.010, crunch_), Shape.At(0, Shape.Louder(bone, Under))), true);
                yield return Take(Heard.HardHit, Shape.Together(Dull, Shape.At(0, knock), Shape.At(0.010, crunch_), Shape.At(0, bone)), true);
            }

            // 9. One's own blood boils
            yield return Take(Heard.Boiling, Shape.Round(Sound(Raw(9, 0, 6.86)), Clear, 0.4));

            // 10. A suit tears
            foreach (var cut in new[] { Cut(10, 0.10, 0.23), Cut(10, 0.47, 0.60), Cut(10, 0.82, 1.00), Cut(10, 1.83, 1.96), Cut(10, 2.20, 2.46), Cut(10, 2.53, 2.62) }) yield return Take(Heard.Tear, Sound(cut));
            foreach (var cut in new[] { Cut(10, 0.47, 0.60), Cut(10, 0.82, 1.00), Cut(10, 1.83, 1.96) }) yield return Take(Heard.Tear, Muffled(cut), true);
            foreach (var cut in new[] { Cut(10, 4.58, 6.12), Cut(10, 7.14, 9.60) }) yield return Take(Heard.LongTear, Sound(cut));
            foreach (var cut in new[] { Cut(10, 4.58, 5.58), Cut(10, 7.14, 8.14) }) yield return Take(Heard.LongTear, Muffled(cut), true);

            // 11. A hook takes hold of a suit: the catch, and then the lock
            foreach (var version in sVersions) yield return Take(Heard.Hook, Shape.Together(Clear, Shape.At(0, Sound(Cut(11, 0.445, 0.51), version)), Shape.At(0.125, Sound(Cut(11, 0.795, 0.88), version))));

            // 12. One's own heart
            foreach (var cut in new[] { Cut(12, 5.80, 6.21), Cut(12, 9.92, 10.35), Cut(12, 10.76, 11.19), Cut(12, 11.58, 12.00), Cut(12, 13.24, 13.67), Cut(12, 27.20, 27.64) }) yield return Take(Heard.Heart, Sound(cut));

            // For the gore level Reduced: the cracks of 2, on the knock of 8 and not on a bone
            var dry = Shape.Louder(Shape.Levelled(Shape.Below(Sound(knock8), Clear, Deep), Clear), Under);
            foreach (var crack in cracks) yield return Take(Heard.DryCrack, Shape.Under(Sound(crack, Lower), dry));
            for (var i = 0; i < 3; i++) yield return Take(Heard.DryCrack, Shape.Under(Muffled(cracks[i]), Muffled(knock8)), true);
        }

        Made Take(Heard what, double[] x, bool dull = false)
        {
            var key = what + (dull ? " dull" : "");
            mCount.TryGetValue(key, out var n);
            mCount[key] = ++n;
            var rate = dull ? Dull : Clear;
            return new Made { Name = SoundList.Take(what, dull, n), X = Shape.Levelled(x, rate), Rate = rate };
        }

        // ---- What is done

        Original Raw(int sound, double from, double to) { var o = mFrom.Get(sound); return new Original { X = Shape.Part(o.X, o.Rate, from, to), Rate = o.Rate }; }
        static Original Faded(Original o, double start = 0.002, double end = 0.010) => new Original { X = Shape.Faded(o.X, o.Rate, start, end), Rate = o.Rate };
        Original Cut(int sound, double from, double to) => Faded(Raw(sound, from, to));
        Original Whole(int sound, int part) { var o = mFrom.Get(sound, part); return Faded(new Original { X = Shape.Trimmed(o.X), Rate = o.Rate }); }

        static double[] Sound(Original o, double halfTones = 0) => Shape.Levelled(Shape.Read(o.X, (double)o.Rate / Clear * System.Math.Pow(2, halfTones / 12)), Clear);

        // For where there is no air. An octave lower first: most of these have next to nothing below 700 Hz.
        static double[] Muffled(Original o)
        {
            var x = Shape.Below(Shape.Read(o.X, (double)o.Rate / Clear / 2), Clear, DullBelow);
            return Shape.Levelled(Shape.Read(x, (double)Clear / Dull), Dull);
        }

        Original Bone(KeyValuePair<int, double> knock)
        {
            var o = mFrom.Get(1, knock.Key);
            var isLong = knock.Equals(kLong1) || knock.Equals(kLong6);
            return new Original { X = Shape.Part(o.X, o.Rate, knock.Value, isLong ? 99 : knock.Value + 0.08 + 0.14), Rate = o.Rate };
        }

        // Exactly as in the clip that the owner heard: the knock at its own pitch, only what is deep in it, softer than the crack.
        double[] On(KeyValuePair<int, double> knock, double[] crack)
        {
            var o = mFrom.Get(1, knock.Key);
            var whole = Shape.Below(Shape.Read(o.X, (double)o.Rate / Clear), Clear, Deep);
            var isLong = knock.Equals(kLong1) || knock.Equals(kLong6);
            var part = Shape.Faded(Shape.Part(whole, Clear, knock.Value, isLong ? 99 : knock.Value + 0.08 + 0.14), Clear, 0.003, 0.14);
            return Shape.Under(crack, Shape.Louder(Shape.Levelled(part, Clear), Under));
        }

        double[] MuffledOn(KeyValuePair<int, double> knock, Original crack) => Shape.Under(Muffled(crack), Muffled(Faded(Bone(knock), 0.003, 0.14)));
    }
}
