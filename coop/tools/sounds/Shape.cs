// What is done to a sound before it goes into the mod. Samples are numbers from -1 to 1.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public static class Shape
    {
        public const double Level = -24, Top = -1;   // dB: the loudest 50 ms of every take, and the largest single sample
        const int Neighbours = 16;                   // on each side of a new sample

        public static double[] Part(double[] x, int rate, double from, double to)
        {
            int a = (int)(from * rate), b = Math.Min(x.Length, (int)(to * rate));
            if (a < 0 || b <= a) throw new ArgumentException("nothing between " + from + " and " + to + " s");
            var part = new double[b - a];
            Array.Copy(x, a, part, 0, part.Length);
            return part;
        }

        // Without the silence at both ends: what is 40 dB below the largest sample.
        public static double[] Trimmed(double[] x)
        {
            var least = Largest(x) * 0.01;
            int a = Array.FindIndex(x, v => Math.Abs(v) > least), b = Array.FindLastIndex(x, v => Math.Abs(v) > least);
            return x.Skip(a).Take(b - a + 1).ToArray();
        }

        public static double[] Faded(double[] x, int rate, double start, double end)
        {
            int a = (int)(start * rate), b = (int)(end * rate);
            return x.Select((v, i) => v * Math.Min(1, Math.Min(a == 0 ? 1 : (i + 1) / (double)a, b == 0 ? 1 : (x.Length - i) / (double)b))).ToArray();
        }

        // Reads x in steps of another width: below 1 it gets longer and lower, above 1 shorter and higher. For a change of the rate too.
        public static double[] Read(double[] x, double step)
        {
            var wide = Math.Max(1, step);             // above 1 the high tones that no longer fit have to go, or they come back as noise
            var reach = Neighbours * wide;
            var result = new double[(int)(x.Length / step)];
            for (var n = 0; n < result.Length; n++)
            {
                var at = n * step;
                var sum = 0.0;
                for (var k = Math.Max(0, (int)Math.Ceiling(at - reach)); k <= Math.Min(x.Length - 1, (int)Math.Floor(at + reach)); k++)
                {
                    var d = (at - k) / wide;
                    sum += x[k] * (d == 0 ? 1 : Math.Sin(Math.PI * d) / (Math.PI * d) * (0.5 + 0.5 * Math.Cos(Math.PI * d / (Neighbours + 1))));
                }
                result[n] = sum / wide;
            }
            return result;
        }

        // Takes away what is higher, 24 dB for each octave.
        public static double[] Below(double[] x, int rate, double hz)
        {
            for (var round = 0; round < 2; round++)
            {
                double k = Math.Tan(Math.PI * hz / rate), n = 1 / (1 + Math.Sqrt(2) * k + k * k);
                double a = k * k * n, b1 = 2 * (k * k - 1) * n, b2 = (1 - Math.Sqrt(2) * k + k * k) * n, z1 = 0, z2 = 0;
                var y = new double[x.Length];
                for (var i = 0; i < x.Length; i++)
                {
                    var o = x[i] * a + z1;
                    z1 = 2 * a * x[i] - b1 * o + z2;
                    z2 = a * x[i] - b2 * o;
                    y[i] = o;
                }
                x = y;
            }
            return x;
        }

        public static double Largest(double[] x) => x.Max(v => Math.Abs(v));
        public static double Db(double ratio) => 20 * Math.Log10(Math.Max(ratio, 1e-9));

        // The loudest 50 ms, in dB.
        public static double Loudest(double[] x, int rate)
        {
            int h = Math.Min(x.Length, rate / 20), step = Math.Max(1, h / 10);
            var most = 0.0;
            for (var i = 0; i + h <= x.Length; i += step)
            {
                var sum = 0.0;
                for (var k = i; k < i + h; k++) sum += x[k] * x[k];
                most = Math.Max(most, sum / h);
            }
            return 10 * Math.Log10(most + 1e-12);
        }

        public static double[] Louder(double[] x, double db) { var by = Math.Pow(10, db / 20); return x.Select(v => v * by).ToArray(); }

        public static double[] Levelled(double[] x, int rate) => Louder(x, Math.Min(Level - Loudest(x, rate), Top - Db(Largest(x))));

        // Several at once, each from its own moment on (seconds).
        public static double[] Together(int rate, params KeyValuePair<double, double[]>[] parts)
        {
            var all = new double[parts.Max(p => (int)(p.Key * rate) + p.Value.Length)];
            foreach (var p in parts) { var at = (int)(p.Key * rate); for (var i = 0; i < p.Value.Length; i++) all[at + i] += p.Value[i]; }
            return all;
        }

        public static KeyValuePair<double, double[]> At(double seconds, double[] x) => new KeyValuePair<double, double[]>(seconds, x);

        // under begins so that its first swing falls on the loudest point of over.
        public static double[] Under(double[] over, double[] under)
        {
            double most = Largest(over), half = Largest(under) / 2;
            int hit = Array.FindIndex(over, v => Math.Abs(v) == most), first = Array.FindIndex(under, v => Math.Abs(v) > half), shift = Math.Max(0, hit - first);
            var all = new double[Math.Max(over.Length, shift + under.Length)];
            Array.Copy(over, all, over.Length);
            for (var i = 0; i < under.Length; i++) all[shift + i] += under[i];
            return all;
        }

        // One round of a sound that goes on for ever: its end is laid over its beginning. Both together are as loud as each was alone,
        // as this is for noise, whose two halves have nothing to do with each other.
        public static double[] Round(double[] x, int rate, double over)
        {
            var o = (int)(over * rate);
            var round = new double[x.Length - o];
            Array.Copy(x, round, round.Length);
            for (var i = 0; i < o; i++)
            {
                var way = (i + 0.5) / o * Math.PI / 2;
                round[i] = x[i] * Math.Sin(way) + x[round.Length + i] * Math.Cos(way);
            }
            return round;
        }

        public static short[] Samples(double[] x) => x.Select(v => { if (Math.Abs(v) > 1) throw new ArgumentException("a sample of " + v + " is too large"); return (short)Math.Round(v * 32767); }).ToArray();
    }
}
