// What goes on with somebody for a while after they died: flames, smoke, and limbs that cramp from the current. It follows from what was seen on them last,
// so nothing has to be sent for it. No game code here. How it is shown: Damage\SufferingDead.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public sealed class AfterDeath
    {
        public const double Fresh = 1;                                // seconds: what was seen on them longer ago says nothing about how they died
        public static float Twitching => Dials.Deaths.Cramps;        // seconds
        const double Sparks = 1, Mist = 2;                            // seconds that current and cold are still seen
        // Cramps, by turns. Tense: the current has the muscles of whole limbs, and the strongest of them wins. Their joints lock where it pulls them, and tremble there. Loose: it lets go of all of them at once, and they hang.
        // In between single limbs jerk. A back that arches or curls, and arms that are drawn in, do most of what one sees: with forearms and shins alone everything went up and down.
        const double First = 0.1, Apart = 0.05, Jerks = 0.09, Least = 0.25;   // seconds until the first cramp, how far apart its limbs begin, how long a single jerk lasts, and until the same limb can be pulled again after a cramp
        static readonly int[][] sTogether = { new[] { Limbs.Chest, Limbs.Head }, new[] { Limbs.LeftArm, Limbs.LeftForearm }, new[] { Limbs.RightArm, Limbs.RightForearm }, new[] { Limbs.LeftThigh, Limbs.LeftShin }, new[] { Limbs.RightThigh, Limbs.RightShin } };
        static readonly int[] sJerk = { Limbs.LeftForearm, Limbs.RightForearm, Limbs.LeftShin, Limbs.RightShin, Limbs.Head };

        // One pull at one limb: from when until when, and where to. X: degrees as Limbs.Bends counts them. Y: to the side, and more than 0 is to the right for what hangs down. Z: about the limb.
        public readonly struct Pull
        {
            public readonly int Limb; public readonly double From, Until; public readonly P3 Bend; readonly float mHard, mOwn;
            public Pull(int limb, double from, double until, P3 bend, float hard, float own) { Limb = limb; From = from; Until = until; Bend = bend; mHard = hard; mOwn = own; }

            // Where to at this moment. It trembles about 7 times a second, to each side in its own time.
            public P3 At(double since)
            {
                var t = (since - From) * 2 * Math.PI; var much = Dials.Deaths.Trembles * mHard;
                return Bend + new P3((float)Math.Sin(t * 7.1 + mOwn), (float)Math.Sin(t * 8.3 + mOwn * 2 + 1), (float)Math.Sin(t * 6.1 + mOwn * 3 + 2)) * much;
            }
        }

        public readonly PlayerState Was;
        public readonly bool Smokes;      // they burnt, or a blast has charred them
        public readonly List<Pull> Pulls = new List<Pull>();   // all of them, by when they begin. None for whoever didn't die from current

        // ago: seconds since they were seen like that, alive. charred: by the death itself.
        public AfterDeath(PlayerState was, double ago, int seed, bool charred = false) { Was = ago <= Fresh && !was.Dead ? was : new PlayerState(); Smokes = charred || Was.Element == Element.Fire; if (Was.Element == Element.Current) Cramps(new Random(seed)); }

        void Cramps(Random random)
        {
            double ends = Twitching; Func<double, double, double> any = (a, b) => a + (b - a) * random.NextDouble();
            for (var t = First; t < ends - Least; )
            {
                // The first one takes everything and arches the back. Later ones are weaker, shorter and take less.
                var how = (float)(1 - t / ends); var first = Pulls.Count == 0; var arch = first || random.NextDouble() < 0.6; var many = first ? sTogether.Length : how > 0.6f ? random.Next(3, 5) : how > 0.3f ? random.Next(2, 4) : random.Next(1, 3);
                var stops = Math.Min(ends - Apart, t + Dials.Deaths.Tense * any(0.7, 1.3) * (first ? 1.3 : 0.4 + 0.6 * how)); var lean = (float)any(-1, 1); var turns = (float)any(-1, 1);   // to which side the trunk goes, and which half of the body is the stronger one
                foreach (var together in sTogether.OrderBy(_ => random.Next()).Take(many)) foreach (var limb in together)
                {
                    var from = t + any(0, Apart); var hard = (0.5f + 0.5f * how) * (float)any(0.75, 1); if (limb > Limbs.Head) hard *= 1 - 0.3f * Math.Max(0, Left(limb) ? lean : -lean);
                    Pulls.Add(new Pull(limb, from, Math.Max(from + Jerks, stops + any(0, Apart / 2)), Within(limb, Wants(limb, arch, lean, turns, any) * (hard * Dials.Deaths.Pulls / 100)), hard, (float)any(0, 6)));
                }
                var next = Math.Max(stops + Apart / 2, t + Jerks + Apart) + any(Least, Least * 2) * (2 - how);
                if (random.NextDouble() < 0.6 && next < ends) foreach (var limb in sJerk.OrderBy(_ => random.Next()).Take(random.Next(1, 3)))
                {
                    var from = next - 0.06 - Jerks + any(-0.02, 0.02); Pulls.Add(new Pull(limb, from, from + Jerks, Within(limb, Wants(limb, limb == Limbs.Head, lean, turns, any) * ((0.4f + 0.6f * how) * Dials.Deaths.Pulls / 100)), 0, 0));
                }
                t = next;
            }
            Pulls.Sort((a, b) => a.From.CompareTo(b.From));
        }

        // Where the muscles draw a limb, in degrees. The back and the neck go back or forward, arms are drawn in before the chest with the fists together, legs are stretched, or drawn up when the back curls.
        static P3 Wants(int limb, bool arch, float lean, float turns, Func<double, double, double> any)
        {
            var inwards = Left(limb) ? 1 : -1;
            if (limb == Limbs.Chest) return new P3(arch ? -15 : 34, 20 * lean, 25 * turns);
            if (limb == Limbs.Head) return new P3(arch ? -24 : 26, 18 * lean + (float)any(-8, 8), 40 * (float)any(-1, 1));
            if (limb == Limbs.LeftArm || limb == Limbs.RightArm) return new P3(arch ? -45 : -75, inwards * (float)any(5, 35), -inwards * (float)any(20, 44));
            if (limb == Limbs.LeftForearm || limb == Limbs.RightForearm) return new P3(-118, 0, 35 * (float)any(-1, 1));
            if (limb == Limbs.LeftThigh || limb == Limbs.RightThigh) return new P3(arch ? 18 : -65, inwards * (float)any(-14, 10), 18 * (float)any(-1, 1));
            return new P3(arch ? 14 : 95, 0, 8 * (float)any(-1, 1));
        }

        static bool Left(int limb) => limb == Limbs.LeftArm || limb == Limbs.LeftForearm || limb == Limbs.LeftThigh || limb == Limbs.LeftShin;

        // What the joint can do, and a degree less.
        static P3 Within(int limb, P3 to) { var can = Limbs.Bends[limb]; Func<float, float, float, float> keep = (at, low, high) => Math.Max(low + 1, Math.Min(high - 1, at)); return new P3(keep(to.X, can.Low, can.High), keep(to.Y, -can.Side, can.Side), keep(to.Z, -can.Twist, can.Twist)); }

        // since: seconds after the death, in all of these. Whether the flames, sparks or mist are still around the body.
        public bool Shows(double since) => since < (Was.Element == Element.Fire ? Dials.Deaths.Burns : Was.Element == Element.Current ? Sparks : Was.Element == Element.Cold ? Mist : 0);

        // How thick the smoke is, 0 to 1. Thick as long as it burns, and then less and less.
        public float Smoke(double since)
        {
            float burns = Dials.Deaths.Burns, ends = Dials.Deaths.Smokes; if (!Smokes || since < 0 || since >= ends) return 0;
            return since <= burns ? 1 : (float)((ends - since) / (ends - burns));
        }

        // Which of the pulls is at this limb now, or -1.
        public int Pulled(int limb, double since)
        {
            for (var i = 0; i < Pulls.Count && Pulls[i].From <= since; i++) if (Pulls[i].Limb == limb && since < Pulls[i].Until) return i;
            return -1;
        }
    }
}
