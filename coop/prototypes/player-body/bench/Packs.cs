// Whether the pack makes room for the helmet wherever the head leans back against the chest, and what its lower end meets when it does, on the real suit.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Bench
    {
        static void Packs(BodyShape suit, string some)
        {
            var whole = suit.Whole(); whole.Add(Thrusters()); Action<Player> looks(float down) => p => p.Looks = Q4.About(P3.Right, down); Action<Player> struck(float speed) => p => p.Meets(P3.Ahead, speed, false, false);
            var all = new Dictionary<string, Action<Player>[]>
            {
                { "nothing", new[] { Do(4) } }, { "thrust ahead, and let go", new[] { Do(5, Push.Forward), Do(4) } }, { "thrust ahead with a tool", new[] { Do(4, Push.Forward, Tool.Cutter) } },
                { "taps ahead", Enumerable.Range(0, 6).SelectMany(i => new[] { Do(0.12f, Push.Forward), Do(0.4f) }).Concat(new[] { Do(2) }).ToArray() }, { "ahead, rolling left", new[] { Do(4, Push.Forward | Push.RollLeft), Do(4, Push.Forward) } },
                { "thrust down", new[] { Do(3, Push.Down) } }, { "looks up by 25", new[] { looks(-25), Do(2) } }, { "looks up by 50", new[] { looks(-50), Do(2) } }, { "looks down by 40", new[] { looks(40), Do(2) } }, { "ahead, looking up by 25", new[] { Do(2, Push.Forward), looks(-25), Do(2, Push.Forward) } },
                { "burning", new[] { Do(5, suffers: BodyState.Burning) } }, { "a blow in front at 5 m/s", new[] { struck(5), Do(3) } }, { "a blow in front at 10 m/s", new[] { struck(10), Do(3) } }, { "a blow in front at 20 m/s", new[] { struck(20), Do(4) } }
            };
            foreach (var one in all.Where(a => some == "" || a.Key.Contains(some)))
            {
                var p = new Player { Thuds = new Thud(sBody) }; Do(Calm)(p); var from = p.Film.Count - 1; foreach (var next in one.Value) next(p); var film = p.Film;
                var lean = film.Skip(from).Select(LeansBack).ToArray(); var down = film.Skip(from).Select(s => s.Slid.Length * 100).ToArray(); var fast = Enumerable.Range(1, down.Length - 1).Max(i => Math.Abs(down[i] - down[i - 1]));
                string row(float[] of, string how) => string.Join(" ", of.Where((v, i) => i % 15 == 0).Select(v => v.ToString(how)));
                Console.WriteLine("  " + one.Key + ": the head leans back by " + lean.Min().ToString("F1") + " to " + lean.Max().ToString("F1") + " degrees, the pack goes down by up to " + down.Max().ToString("F1") + " cm, " + fast.ToString("F2") + " in a frame");
                Console.WriteLine("     four times a second: " + row(lean, "F0") + "; the pack, cm: " + row(down, "F1"));
                // As it is shown, and as if the pack stayed so many cm down all the time.
                var frames = Enumerable.Range(0, (film.Count - from) / 10).Select(i => from + i * 10).ToArray(); var slides = new[] { -1f, 0, 2, 3, 4, 5, 6 }; var helmet = new float[slides.Length, frames.Length]; var below = new float[slides.Length, frames.Length];
                System.Threading.Tasks.Parallel.For(0, frames.Length, f =>
                {
                    var snap = film[frames[f]]; var j = Standing(snap);
                    for (var s = 0; s < slides.Length; s++)
                    {
                        var parts = Slid(whole, slides[s] < 0 ? snap : new Snap { Slid = sBody.SkinTurned[Bones.Spine3].Back * P3.Up * (slides[s] / -100) });
                        helmet[s, f] = Inside(j, parts, SuitPart.Helmet, null, SuitPart.Pack); below[s, f] = Inside(j, parts, SuitPart.Pack, 1.2f, SuitPart.Cloth, SuitPart.Pads);
                    }
                });
                for (var s = 0; s < slides.Length; s++)
                {
                    float most(float[,] of, out string when) { var at = Enumerable.Range(0, frames.Length).OrderByDescending(f => of[s, f]).First(); when = " at " + ((frames[at] - from) * Frame).ToString("F1") + " s, leaning by " + lean[frames[at] - from].ToString("F0"); return of[s, at]; }
                    var head = most(helmet, out var one1); var seat = most(below, out var one2);
                    Console.WriteLine("     " + (slides[s] < 0 ? "as shown" : slides[s].ToString("F0") + " cm down") + ": the helmet in the pack " + (head * 100).ToString("F1") + (head > 0 ? one1 : "") + "; the pack's lower half in the suit " + (seat * 100).ToString("F1") + (seat > 0 ? one2 : ""));
                }
            }
        }

        // As BodyMotion has it.
        static float LeansBack(Snap s)
        {
            var j = Standing(s); var up = (j.Turned(Bones.Spine3) * sBody.SkinTurned[Bones.Spine3].Back).Back * (j.Turned(Bones.Head) * sBody.SkinTurned[Bones.Head].Back * P3.Up); return (float)Math.Atan2(-up.Z, up.Y) * Q4.Degrees;
        }

        // How far the points of one part are inside others, by the nearest way out, in metres. under: only the points that are lower than this in the resting suit.
        static float Inside(Joints j, List<PartMesh> parts, SuitPart what, float? under, params SuitPart[] others)
        {
            var points = new List<P3>(); foreach (var m in parts.Where(p => p.Kind == what)) { Posed(j, m, out var at, out _); points.AddRange(at.Where((p, i) => under == null || m.At[i].Y < under)); }
            var most = 0f; foreach (var kind in others) { var corner = new List<P3>(); foreach (var m in parts.Where(p => p.Kind == kind)) { Posed(j, m, out var at, out _); corner.AddRange(m.Tri.Select(t => at[t])); } if (corner.Count == 0) continue; var deep = new List<P3>(); Within(points, corner, deep, 300); foreach (var q in deep) most = Math.Max(most, corner.Min(c => (c - q).Length)); }
            return most;
        }
    }
}
