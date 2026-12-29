// How well what a player was shown fits where things really were. For the judge (JudgeTests.cs), and for the recordings of
// two real PCs:
//   Tests.exe -compare <recording> <recording>
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    // Where one thing was at which moment, in the order of time.
    sealed class Track
    {
        public readonly List<double> Times = new List<double>();
        public readonly List<Vec> Places = new List<Vec>();
        public readonly List<Rot> Turns = new List<Rot>();
        public double MaxGap = double.MaxValue;            // nothing is known between two moments further apart

        public void Add(double time, Vec at, Rot turn)
        {
            if (Times.Count > 0 && time <= Times[Times.Count - 1]) return;
            Times.Add(time); Places.Add(at); Turns.Add(turn);
        }

        // Straight from one known place to the next.
        public bool At(double time, out double x, out double y, out double z)
        {
            x = y = z = 0;
            var i = Times.BinarySearch(time);
            if (i < 0) i = ~i - 1;
            if (i < 0 || i >= Times.Count) return false;
            var a = Places[i];
            if (i == Times.Count - 1) { x = a.X; y = a.Y; z = a.Z; return time == Times[i]; }
            var b = Places[i + 1]; var apart = Times[i + 1] - Times[i];
            if (apart > MaxGap) return false;
            var f = (time - Times[i]) / apart;
            x = a.X + (b.X - a.X) * f; y = a.Y + (b.Y - a.Y) * f; z = a.Z + (b.Z - a.Z) * f;
            return true;
        }
    }

    sealed class Score
    {
        public int Frames;
        public double Behind;                              // ms that it is shown late (below 0: early), where it fits best
        public double Off, Off99;                          // mm from the path at that moment: average (root mean square) and worst 1%
        public double Speed, Speed99;                      // m/s that its speed on screen was wrong: average and worst 1%
        public double Still, Back;                         // % of the frames of a moving thing in which it stood still, or went back

        public const string Head = "  behind   off its path   speed wrong by   still   back";
        public override string ToString()
        {
            Func<double, string, int, string> n = (v, how, wide) => v.ToString(how, CultureInfo.InvariantCulture).PadLeft(wide);
            return n(Behind, "F0", 5) + " ms " + n(Off, "F0", 5) + "/" + n(Off99, "F0", 4) + " mm " + n(Speed, "F2", 6) + "/" + n(Speed99, "F2", 5) + " m/s " + n(Still, "F1", 5) + "% " + n(Back, "F1", 5) + "%";
        }

        static double Far(double x, double y, double z) { return Math.Sqrt(x * x + y * y + z * z); }
        static double Mean(List<double> all) { return all.Count == 0 ? 0 : Math.Sqrt(all.Sum(v => v * v) / all.Count); }
        static double Worst(List<double> all) { if (all.Count == 0) return 0; var sorted = all.OrderBy(v => v).ToArray(); return sorted[(int)(0.99 * sorted.Length)]; }

        // Both in the same time. A path that is only followed late is still smooth, so how late comes first, and then how well.
        public static Score Of(Track truth, Track shown, double from = double.MinValue, double to = double.MaxValue)
        {
            double x, y, z;
            var frames = Enumerable.Range(0, shown.Times.Count).Where(i => shown.Times[i] > from && shown.Times[i] <= to).ToArray();
            double best = double.MaxValue, lag = 0;
            for (var ms = -440; ms <= 420; ms += 4)
            {
                var sum = 0.0; var count = 0;
                for (var k = 0; k < frames.Length; k += 4)
                {
                    var p = shown.Places[frames[k]];
                    if (!truth.At(shown.Times[frames[k]] - ms / 1000.0, out x, out y, out z)) continue;
                    x -= p.X; y -= p.Y; z -= p.Z; sum += x * x + y * y + z * z; count++;
                }
                if (count * 8 < frames.Length || sum / count >= best) continue;   // at least half of them
                best = sum / count; lag = ms / 1000.0;
            }
            var off = new List<double>(); var wrong = new List<double>();
            int moving = 0, still = 0, back = 0;
            for (var k = 0; k < frames.Length; k++)
            {
                var i = frames[k]; var p = shown.Places[i];
                if (!truth.At(shown.Times[i] - lag, out x, out y, out z)) continue;
                off.Add(Far(p.X - x, p.Y - y, p.Z - z));
                if (k + 1 == frames.Length) break;
                double nx, ny, nz; var q = shown.Places[i + 1]; var dt = shown.Times[i + 1] - shown.Times[i];
                if (dt > 0.05 || !truth.At(shown.Times[i + 1] - lag, out nx, out ny, out nz)) continue;
                double vx = (q.X - p.X) / dt, vy = (q.Y - p.Y) / dt, vz = (q.Z - p.Z) / dt, tx = (nx - x) / dt, ty = (ny - y) / dt, tz = (nz - z) / dt, fast = Far(tx, ty, tz);
                wrong.Add(Far(vx - tx, vy - ty, vz - tz));
                if (fast <= 0.5) continue;
                moving++;
                if (vx * tx + vy * ty + vz * tz < 0) back++;
                if (Far(vx, vy, vz) < 0.1 * fast) still++;
            }
            return new Score { Frames = off.Count, Behind = lag * 1000, Off = Mean(off) * 1000, Off99 = Worst(off) * 1000, Speed = Mean(wrong), Speed99 = Worst(wrong), Still = 100.0 * still / Math.Max(1, moving), Back = 100.0 * back / Math.Max(1, moving) };
        }

        // ---- Two recordings

        sealed class Heard
        {
            public string First;
            public readonly Dictionary<string, Track> True = new Dictionary<string, Track>(), Shown = new Dictionary<string, Track>();
            public readonly List<KeyValuePair<double, string>> Values = new List<KeyValuePair<double, string>>();   // what wasn't as usual, and from when on
            public double Last;

            // Null: it hadn't begun yet.
            public string At(double time) { string found = null; foreach (var v in Values) if (v.Key <= time) found = v.Value; return found; }
        }

        // As long as both PCs had the same values.
        sealed class Stretch { public double From, To; public string Values; public bool Settles; }

        const double Settling = 10;                        // seconds after a change that don't count: a new delay takes a while

        // apart: how many seconds they had different ones, as when a change is on its way. Those are in no stretch.
        static List<Stretch> Stretches(Heard a, Heard b, out double apart)
        {
            var all = new List<Stretch>(); apart = 0;
            if (a.Values.Count == 0 || b.Values.Count == 0) { all.Add(new Stretch { From = double.MinValue, To = double.MaxValue }); return all; }
            var times = a.Values.Concat(b.Values).Select(v => v.Key).Distinct().OrderBy(t => t).ToArray();
            string wasA = null, wasB = null;
            for (var i = 0; i < times.Length; i++)
            {
                string isA = a.At(times[i]), isB = b.At(times[i]); var to = i + 1 < times.Length ? times[i + 1] : double.MaxValue; var last = all.LastOrDefault();
                if (isA != null && isB != null && isA != isB) apart += Math.Max(0, Math.Min(to, Math.Min(a.Last, b.Last)) - times[i]);
                else if (isA != null && isB != null)
                {
                    if (last != null && last.To == times[i] && last.Values == isA) last.To = to;
                    else all.Add(new Stretch { From = times[i], To = to, Values = isA, Settles = (wasA != null && wasA != isA) || (wasB != null && wasB != isB) });
                }
                wasA = isA; wasB = isB;
            }
            return all;
        }

        static Heard Read(string file)
        {
            var all = new Heard();
            using (var read = new StreamReader(file))
            {
                all.First = read.ReadLine();
                if (all.First == null || !all.First.StartsWith(Recording.First)) throw new Exception(Path.GetFileName(file) + " isn't a recording that this version can read");
                read.ReadLine();
                for (var line = read.ReadLine(); line != null; line = read.ReadLine())
                {
                    var w = line.Split(',');
                    if (w.Length == 3 && w[1] == "values") all.Values.Add(new KeyValuePair<double, string>(double.Parse(w[0], CultureInfo.InvariantCulture), w[2]));
                    if (w.Length != 10) continue;          // the last line, when the game was closed in the middle of it
                    var to = w[2] == "1" ? all.True : all.Shown;
                    Track track;
                    if (!to.TryGetValue(w[1], out track)) to[w[1]] = track = new Track { MaxGap = 0.25 };
                    var n = w.Where((v, i) => i != 1).Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                    all.Last = Math.Max(all.Last, n[0]);
                    track.Add(n[0], new Vec((float)n[2], (float)n[3], (float)n[4]), new Rot(n[5], n[6], n[7], n[8]));
                }
            }
            return all;
        }

        // Everything that one PC decided about and the other one showed. A table for each stretch with the same values, so that two of
        // them can be compared in one ship: two runs never play the same one after the first cut.
        public static int Compare(string one, string two)
        {
            var a = Read(one); var b = Read(two);
            Console.WriteLine("A: " + a.First); Console.WriteLine("B: " + b.First);
            double apart; var stretches = Stretches(a, b, out apart); var found = false; var began = stretches.Count == 0 ? 0 : stretches[0].From;
            if (apart > 1) Console.WriteLine("For " + apart.ToString("F0", CultureInfo.InvariantCulture) + " s they had different values. That isn't compared");
            foreach (var s in stretches)
            {
                Func<double, string> when = t => (t - began).ToString("F0", CultureInfo.InvariantCulture) + " s"; var from = s.Settles ? s.From + Settling : s.From;
                var lines = Pairs(a, b, "A to B", from, s.To).Concat(Pairs(b, a, "B to A", from, s.To)).ToArray();
                Console.WriteLine((s.Values == null ? "Which values counted isn't written down in both of them" : "Values: " + (s.Values == "" ? "all as usual" : s.Values))
                    + (stretches.Count == 1 ? "" : ", from " + when(s.From) + (s.To == double.MaxValue ? " to the end" : " to " + when(s.To)) + (s.Settles ? ", without the first " + Settling.ToString(CultureInfo.InvariantCulture) + " s" : "")));
                if (lines.Length == 0) { Console.WriteLine("  Nothing that one of them moved and the other one showed for two seconds"); continue; }
                found = true;
                Console.WriteLine("".PadRight(28) + Head);
                foreach (var line in lines.OrderByDescending(l => l.Key)) Console.WriteLine(line.Value);
            }
            if (stretches.Count == 0) Console.WriteLine("They never had the same values at the same time, so there is nothing to compare");
            return found ? 0 : 1;
        }

        static IEnumerable<KeyValuePair<int, string>> Pairs(Heard from, Heard to, string way, double since, double until)
        {
            foreach (var truth in from.True)
            {
                Track shown;
                if (!to.Shown.TryGetValue(truth.Key, out shown)) continue;
                var score = Of(truth.Value, shown, since, until);
                if (score.Frames >= 100) yield return new KeyValuePair<int, string>(score.Frames, (way + " " + truth.Key).PadRight(28) + score + "   " + score.Frames + " frames");
            }
        }
    }
}
