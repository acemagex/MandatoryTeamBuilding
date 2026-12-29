// Makes the takes in sounds\ out of the untouched downloads. Started by tools\sounds.ps1.
//   MakeSounds.exe <downloads> <decoded 4 and 7> <where to> <reference\assets.csv, which gets a line for each>
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ShipCoop
{
    static class MakeSounds
    {
        static int Main(string[] args)
        {
            if (args.Length != 4) { Console.WriteLine("MakeSounds.exe <folder with the downloads> <folder with 4 and 7 as WAV> <folder for the takes> <list of assets>"); return 2; }
            var made = new Cuts(new Originals(args[0], args[1])).All().ToArray();   // all of them first, so that a mistake leaves the old ones whole
            var files = made.ToDictionary(m => m.Name + ".wav", m => File(m));
            Directory.CreateDirectory(args[2]);
            foreach (var old in Directory.GetFiles(args[2], "*.wav")) if (!files.ContainsKey(Path.GetFileName(old))) { System.IO.File.Delete(old); Console.WriteLine("gone     " + Path.GetFileName(old)); }
            var changed = 0;
            foreach (var f in files)
            {
                var path = Path.Combine(args[2], f.Key);
                if (System.IO.File.Exists(path) && System.IO.File.ReadAllBytes(path).SequenceEqual(f.Value)) continue;
                Console.WriteLine((System.IO.File.Exists(path) ? "changed  " : "new      ") + f.Key);
                System.IO.File.WriteAllBytes(path, f.Value);
                changed++;
            }
            List(args[3], files.Keys);
            foreach (var kind in made.GroupBy(m => m.Name.Substring(0, m.Name.LastIndexOf('-'))))
                Console.WriteLine(kind.Key.PadRight(18) + kind.Count().ToString().PadLeft(3) + " takes, " + kind.Sum(m => (double)m.X.Length / m.Rate).ToString("F1").PadLeft(5) + " s");
            Console.WriteLine(files.Count + " takes, " + (files.Sum(f => (long)f.Value.Length) / 1e6).ToString("F1") + " MB, " + changed + " new or changed");
            return 0;
        }

        // Which downloads are in each, by their numbers in docs\design\sound-and-ui-sounds.md. The dull copies have the bone of 1 in them.
        static int[] From(Heard what)
        {
            switch (what)
            {
                case Heard.Break: return new[] { 1 };
                case Heard.Crack: case Heard.LastCrack: case Heard.Clicks: return new[] { 1, 2 };
                case Heard.Cut: case Heard.SoftCut: return new[] { 3 };
                case Heard.Stab: return new[] { 1, 3 };
                case Heard.Rip: return new[] { 4 };
                case Heard.Burning: case Heard.Burst: return new[] { 5 };
                case Heard.Spurt: case Heard.WeakSpurt: return new[] { 6 };
                case Heard.Drop: return new[] { 7 };
                case Heard.Hit: case Heard.HardHit: return new[] { 1, 8 };
                case Heard.Boiling: return new[] { 9 };
                case Heard.Tear: case Heard.LongTear: return new[] { 10 };
                case Heard.Hook: return new[] { 11 };
                case Heard.Heart: return new[] { 12 };
                case Heard.DryCrack: return new[] { 2, 8 };
                default: throw new ArgumentOutOfRangeException(nameof(what), what, "say which downloads it is made of");
            }
        }

        static string Maker(int sound) => sound == 1 ? "Zane Little Music" : sound == 4 ? "Eldritch Grim" : sound == 7 ? "rubberduck" : "Joseph Sardin (BigSoundBank)";

        // Nothing without an origin gets into git: tools\check.ps1.
        static void List(string path, IEnumerable<string> takes)
        {
            var others = System.IO.File.ReadAllLines(path).Where(l => l.Length > 0 && !l.StartsWith("\"sounds/", StringComparison.Ordinal));
            var ours = takes.OrderBy(t => t, StringComparer.Ordinal).Select(t =>
            {
                var from = From(SoundList.KindOf(Path.GetFileNameWithoutExtension(t)).Is);
                return "\"sounds/" + t + "\",\"" + string.Join(" and ", from.Select(Maker).Distinct()) + "; cut by tools/sounds.ps1\",\"CC0. The owner chose it on 2026-12-23: sound " + string.Join(" and ", from) + " of docs/design/sound-and-ui-sounds.md\"";
            });
            System.IO.File.WriteAllText(path, string.Join("\n", others.Concat(ours)) + "\n", new UTF8Encoding(false));
        }

        static byte[] File(Made made)
        {
            var pcm = new byte[made.X.Length * 2];
            Buffer.BlockCopy(Shape.Samples(made.X), 0, pcm, 0, pcm.Length);
            return new Wave { Rate = made.Rate, Pcm = pcm }.ToFile();
        }
    }
}
