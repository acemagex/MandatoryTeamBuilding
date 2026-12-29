// Spike, not shipped: plays a converted clip on the T-pose's joints and compares with where the animation tool had them.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static class ClipTest
    {
        static int Main(string[] a)
        {
            var bones = File.ReadAllLines(a[0]).Select(l => l.Split(' ')).ToDictionary(p => p[0], p => new KeyValuePair<string, P3>(p[1], V(p, 2))); var clip = Clip.Read(File.ReadAllBytes(a[1]));
            var turns = new Q4[clip.Bones.Length]; var worst = 0f; var where = ""; var count = 0; var frame = -1; var at = new Dictionary<string, P3>();
            foreach (var p in File.ReadLines(a[2]).Select(l => l.Split(' ')))
            {
                var f = int.Parse(p[0]);
                if (f != frame)
                {
                    frame = f; at.Clear(); P3 move; clip.At(f / 30f, turns, out move); var whole = new Dictionary<string, Q4>();
                    for (var i = 0; i < clip.Bones.Length; i++)
                    {
                        var n = clip.Bones[i]; var up = bones[n].Key; if (up == "-") { whole[n] = turns[i]; at[n] = bones[n].Value + move; continue; }
                        whole[n] = whole[up] * turns[i]; at[n] = at[up] + whole[up] * (bones[n].Value - bones[up].Value);
                    }
                }
                var off = (at[p[1]] - V(p, 2)).Length; count++; if (off > worst) { worst = off; where = p[1] + " in frame " + f; }
            }
            Console.WriteLine(count + " joints checked, furthest off " + (worst * 1000).ToString("F2") + " mm: " + where); return worst < 0.002f ? 0 : 1;
        }
        static P3 V(string[] p, int i) { return new P3(float.Parse(p[i], CultureInfo.InvariantCulture), float.Parse(p[i + 1], CultureInfo.InvariantCulture), float.Parse(p[i + 2], CultureInfo.InvariantCulture)); }
    }
}
