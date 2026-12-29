// What goes on with somebody for a while after they died: flames, smoke, and limbs that twitch from the current. It follows from what was seen on them last,
// so nothing has to be sent for it. No game code here. How it is shown: Damage\SufferingDead.cs.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    public sealed class AfterDeath
    {
        public const double Fresh = 1;                                // seconds: what was seen on them longer ago says nothing about how they died
        public const float Twitching = 4;                             // seconds. A value that people can change comes with the owner's yes to it (Suffering.Twitches)
        const double Sparks = 1, Mist = 2;                            // seconds that current and cold are still seen
        // Cramps. Each one takes a few limbs, and pulls each of them once or twice. A muscle pulls hard and lets go at once; one push that fades only looks like somebody who shifts their weight.
        const double First = 0.1, Holds = 0.09, Loose = 0.07, Apart = 0.03;   // seconds until the first cramp, how long one pull lasts, until the same limb is pulled again, and how far apart the limbs of a cramp begin
        const double Soon = 0.36, Later = 0.5, More = 0.55;           // seconds from one cramp to the next: while the sparks are seen, afterwards, and by chance on top of that
        static readonly int[] sTwitch = { Limbs.LeftForearm, Limbs.RightForearm, Limbs.LeftShin, Limbs.RightShin, Limbs.LeftForearm, Limbs.RightForearm, Limbs.Head };   // arms more often than legs
        static float Bent(int limb) => limb == Limbs.Head ? -22 : limb == Limbs.LeftShin || limb == Limbs.RightShin ? 65 : -105;   // degrees, as Limbs.Bends counts: the head goes back, knees and elbows bend

        // One pull at one limb: from when until when, and how far it is bent by it.
        public readonly struct Pull
        {
            public readonly int Limb; public readonly double From, Until; public readonly float Bend;
            public Pull(int limb, double from, float bend) { Limb = limb; From = from; Until = from + Holds; Bend = bend; }
        }

        public readonly PlayerState Was;
        public readonly bool Smokes;      // they burnt, or a blast has charred them
        public readonly List<Pull> Pulls = new List<Pull>();   // all of them, by when they begin. None for whoever didn't die from current

        // ago: seconds since they were seen like that, alive. charred: by the death itself.
        public AfterDeath(PlayerState was, double ago, int seed, bool charred = false) { Was = ago <= Fresh && !was.Dead ? was : new PlayerState(); Smokes = charred || Was.Element == Element.Fire; if (Was.Element == Element.Current) Cramps(new Random(seed)); }

        void Cramps(Random random)
        {
            for (var t = First; t < Twitching - Apart - Holds * 2 - Loose; t += (t < Sparks ? Soon : Later) + More * random.NextDouble() * (t < Sparks ? 0.3 : 1))
            {
                var how = (float)(1 - t / Twitching); var many = t < Sparks ? 3 : how > 0.4f ? 2 : 1; var twice = t < Sparks || random.NextDouble() < 0.5; var limbs = new List<int>();
                while (limbs.Count < many) { var limb = sTwitch[random.Next(sTwitch.Length)]; if (!limbs.Contains(limb)) limbs.Add(limb); }
                foreach (var limb in limbs)
                {
                    var from = t + Apart * random.NextDouble(); var bend = Bent(limb) * (0.4f + 0.6f * how) * (0.8f + 0.2f * (float)random.NextDouble());
                    Pulls.Add(new Pull(limb, from, bend)); if (twice) Pulls.Add(new Pull(limb, from + Holds + Loose, bend * 0.75f));
                }
            }
            Pulls.Sort((a, b) => a.From.CompareTo(b.From));
        }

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
