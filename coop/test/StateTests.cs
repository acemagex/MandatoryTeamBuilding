// How a player is, as the others see it (src\Core\PlayerState.cs).
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("states")]
        static void StateTests()
        {
            Test("a state there and back, in two bytes", StateBits);
            Test("what the game knows of its player gives the right state", StateOfVitals);
            Test("each state begins and ends, whatever the order", StateOrder);
            Test("glass breaks once, and not for somebody who comes into view", StateOnce);
            Test("whoever is irradiated coughs now and then", StateCough);
            Test("each fire gets one of the two moves, and keeps it", StateFires);
            Test("flames start all over the body, and nowhere else", StateDots);
            Test("the visor is found, and all that is drawn lies on it", GlassFound);
            Test("a hole stays inside the rim, cracks and mist too", GlassInside);
            Test("the light at the rim leaves the face and the cracks free", RimFree);
            Test("a visor lights up when somebody speaks, and it ends by itself", RimSpeaks);
            Test("the dead burn on for a while, smoke for longer, and twitch only from the current", StateAfter);
            Test("fire passes on by touch, current from near by, and neither without end", CatchesFire);
        }

        // ---- A helmet: a round pane in front, as wide as a face and deeper than that, as the real one is, and a tube behind it

        const float Pane = 0.13f, Deep = 0.21f; static readonly P3 PaneAt = new P3(0, 1.74f, 0.05f);

        static BodyShape Helmet(bool pane = true)
        {
            const int around = 64, up = 24; int n = around * up + 1; var tri = new List<int>();
            var s = new BodyShape { At = new P3[n], Out = new P3[n], Side = new float[n * 4], Uv = new float[n * 2], Skin = Skin.Stiff(n, Bones.Head), Piece = new int[n], Pieces = 1 };
            for (var i = 0; i < n; i++)
            {
                double off = i == 0 ? 0 : ((i - 1) / around + 1) * 1.3 / up, turn = i == 0 ? 0 : (i - 1) % around * 2 * Math.PI / around;
                var ball = new P3((float)(Math.Sin(off) * Math.Cos(turn)), (float)(Math.Sin(off) * Math.Sin(turn)), (float)Math.Cos(off));
                s.At[i] = PaneAt + new P3(ball.X * Pane, ball.Y * Pane, ball.Z * Deep); s.Out[i] = new P3(ball.X / Pane, ball.Y / Pane, ball.Z / Deep).Unit;
            }
            for (var k = 0; k < around; k++) tri.AddRange(new[] { 0, 1 + k, 1 + (k + 1) % around });
            for (var r = 0; r + 1 < up; r++) for (var k = 0; k < around; k++) { int a = 1 + r * around + k, b = 1 + r * around + (k + 1) % around; tri.AddRange(new[] { a, a + around, b, b, a + around, b + around }); }
            s.Tri = tri.ToArray(); s.Parts = new[] { new ShapePart { Name = "pane", Kind = SuitPart.Helmet, First = 0, Count = s.Tri.Length } };
            var shell = Tube(SuitPart.Helmet, new[] { new P3(0, 1.6f, -0.05f), new P3(0, 1.88f, -0.05f) }, 0.14f, (p, skin, i) => { }); var belly = Tube(SuitPart.Cloth, new[] { new P3(0, 1, 0), new P3(0, 1.4f, 0) }, 0.3f, (p, skin, i) => { });
            return BodyShape.Join(pane ? new[] { belly, shell, s } : new[] { belly });
        }

        static IEnumerable<OnGlass> AllOf(VisorGlass g) => new[] { g.Cracked, g.Shattered, g.Open, g.Edge }.Concat(g.Mist).Concat(g.Rim);
        // How far a place is above the pane, and how far from its middle: 0, and 1.3 at the rim.
        static double OverPane(P3 at) { var p = InSuit(at) - PaneAt; var out1 = new P3(p.X / Pane / Pane, p.Y / Pane / Pane, p.Z / Deep / Deep); return (P3.Dot(p, out1) - 1) / (2 * out1.Length); }
        static double FromMiddle(P3 at) { var p = InSuit(at) - PaneAt; return Math.Atan2(Math.Sqrt(p.X * p.X + p.Y * p.Y) / Pane, p.Z / Deep); }
        static P3 InSuit(P3 at) { var b = Person(); return b.SkinAt[Bones.Head] + b.SkinTurned[Bones.Head] * at; }

        static void GlassFound()
        {
            var body = Person(); Check(VisorGlass.Of(Helmet(false), body) == null, "a suit without a helmet"); var g = VisorGlass.Of(Helmet(), body); Check(g != null, "the pane");
            foreach (var on in AllOf(g))
            {
                Check(on.Tri.Length > 100 && on.At.Length < 65536 && on.Tri.All(t => t >= 0 && t < on.At.Length), "enough of it, and not too much: " + on.Tri.Length / 3);
                foreach (var at in on.At) { var above = OverPane(at); Check(above > -0.0005f && above < 0.002f, "a point " + above * 1000 + " mm above the glass"); }
                for (var t = 0; t < on.Tri.Length; t += 3)
                {
                    P3 a = on.At[on.Tri[t]], b = on.At[on.Tri[t + 1]], c = on.At[on.Tri[t + 2]], face = P3.Cross(b - a, c - a);
                    var lowest = new[] { P3.Mix(a, b, 0.5f), P3.Mix(b, c, 0.5f), P3.Mix(c, a, 0.5f), (a + b + c) * (1 / 3f) }.Min(OverPane);
                    Check(lowest > 0, "the glass comes through it: " + lowest * 1000 + " mm above, between the corners");   // flat, and the glass is round
                    Check(P3.Dot(face, on.Out[on.Tri[t]]) >= 0, "a triangle that faces inwards");
                }
            }
            var again = VisorGlass.Of(Helmet(), body); Check(AllOf(g).Zip(AllOf(again), (x, y) => x.At.SequenceEqual(y.At) && x.Tri.SequenceEqual(y.Tri)).All(same => same), "the same on every PC");
        }

        static void GlassInside()
        {
            var g = VisorGlass.Of(Helmet(), Person()); Func<P3, double> off = FromMiddle;
            foreach (var on in AllOf(g)) Check(on.At.Max(off) < 1.34, "over the rim: " + on.At.Max(off));
            Func<OnGlass, double> much = on => { var sum = 0.0; for (var t = 0; t < on.Tri.Length; t += 3) sum += P3.Cross(on.At[on.Tri[t + 1]] - on.At[on.Tri[t]], on.At[on.Tri[t + 2]] - on.At[on.Tri[t]]).Length / 2; return sum; };
            var pane = 0.0; for (var o = 0.0005; o < 1.3; o += 0.001) pane += 2 * Math.PI * Pane * Math.Sin(o) * Math.Sqrt(Math.Pow(Pane * Math.Cos(o), 2) + Math.Pow(Deep * Math.Sin(o), 2)) * 0.001;
            double small = much(g.Cracked) / pane, large = much(g.Shattered) / pane, open = much(g.Open) / pane;
            Check(small > 0.002 && large > small * 2 && large < 0.2 && open > 0.4 && open < 0.9, "of the glass: a small star " + small + ", large ones " + large + ", the hole " + open);
            Check(g.Mist[0].At.Average(off) > g.Mist[3].At.Average(off) + 0.1, "it comes in from the rim");
        }

        static void RimFree()
        {
            var g = VisorGlass.Of(Helmet(), Person()); var all = g.Rim.SelectMany(r => r.At).ToArray(); double inner = all.Min(FromMiddle), outer = all.Max(FromMiddle);
            Check(inner > 1.3 * 0.78 && outer > 1.27, "from " + inner + " to " + outer + " of 1.3");
            for (var k = 0; k < 36; k++) { var way = k * 2 * Math.PI / 36; Check(g.Rim[0].At.Any(at => { var p = InSuit(at) - PaneAt; return Math.Cos(Math.Atan2(p.Y, p.X) - way) > 0.998; }), "a gap at " + way); }
            for (var i = 1; i < VisorGlass.Rims; i++) Check(Math.Abs(g.Rim[i].At.Max(FromMiddle) - g.Rim[i - 1].At.Min(FromMiddle)) < 0.02, "a gap between two rings, or they overlap: " + i);
            Check(all.Max(OverPane) < Math.Min(g.Cracked.At.Min(OverPane), g.Shattered.At.Min(OverPane)), "it covers the cracks: " + all.Max(OverPane) * 1000 + " mm above the glass");
        }

        static void RimSpeaks()
        {
            double lasts = Dials.VisorLight.Lasts; Check(RimLight.Of(2, 50) == 0, "before anybody has said anything");
            RimLight.Speaks(2, 100); Check(RimLight.Of(2, 100.1) > 0.99f && RimLight.Of(2, 100 + lasts * 0.5) > 0.99f && RimLight.Of(2, 100 + lasts + 0.001) == 0, "all of it for half of the time, and then it goes");
            Check(RimLight.Of(1, 100.1) == 0 && RimLight.Of(-1, 100.1) == 0 && RimLight.Of(Session.MaxPlayers, 100.1) == 0, "only on whoever spoke");
            var was = 1f; for (var t = lasts * 0.5; t < lasts + 0.1; t += 0.01) { var now = RimLight.Of(2, 100 + t); Check(now <= was && was - now < 0.05f, "a jump at " + t); was = now; }
            RimLight.Speaks(2, 200); RimLight.Speaks(2, 200.4); Check(RimLight.Of(2, 200.4) > 0.99f && RimLight.Of(2, 200.4 + lasts * 0.4) > 0.99f, "a second line makes it flicker");
            RimLight.Speaks(-1, 300); RimLight.Speaks(Session.MaxPlayers, 300);
        }

        static void StateAfter()
        {
            const double First = 0.2;   // seconds: whatever begins before that is of the first cramp
            float burns = Dials.Deaths.Burns, smokes = Dials.Deaths.Smokes, twitches = AfterDeath.Twitching; Func<Element, double, AfterDeath> died = (on, ago) => new AfterDeath(new PlayerState { Element = on, Visor = HelmetState.Cracked }, ago, 1);
            var fire = died(Element.Fire, 0.1); Check(fire.Shows(0) && fire.Shows(burns - 0.1) && !fire.Shows(burns + 0.1), "burns for " + burns + " s");
            Check(fire.Smoke(0) == 1 && fire.Smoke(burns) == 1 && fire.Smoke(smokes) == 0 && fire.Smoke(-1) == 0, "smoke at the start and at the end"); var thick = 1f;
            for (var t = 0.0; t < smokes + 5; t += 0.1) { var now = fire.Smoke(t); Check(now <= thick && now >= 0, "smoke gets thicker at " + t); thick = now; }
            Check(fire.Pulls.Count == 0, "a burnt one twitches");

            // Cramps: locked for a while, within what each joint can do, and loose before the same limb is pulled again. All of the body in the beginning, less and weaker towards the end, and to all sides.
            var live = died(Element.Current, 0.1); float bends = 0, aside = 0;
            for (var seed = 1; seed <= 60; seed++)
            {
                var its = new AfterDeath(new PlayerState { Element = Element.Current }, 0.1, seed).Pulls; var free = new double[Limbs.Count];
                for (var i = 0; i < its.Count; i++)
                {
                    var p = its[i]; var can = Limbs.Bends[p.Limb]; Check(p.From > 0 && p.Until <= twitches && p.Until - p.From > 0.08 && p.Until - p.From < Dials.Deaths.Tense * 2 && (i == 0 || p.From >= its[i - 1].From), "pull " + i + " of " + seed + " from " + p.From + " to " + p.Until);
                    Check(p.Bend.X > can.Low && p.Bend.X < can.High && Math.Abs(p.Bend.Y) < can.Side && Math.Abs(p.Bend.Z) < can.Twist && p.Bend.Length > 2, "limb " + p.Limb + " is bent by " + p.Bend); Check(p.From > free[p.Limb] + 0.03, "limb " + p.Limb + " is pulled again before it was let go, at " + p.From + " of " + seed); free[p.Limb] = p.Until;
                    var off = 0f; for (var t = p.From; t < p.Until; t += 0.005) off = Math.Max(off, (p.At(t) - p.Bend).Length); Check(off <= Dials.Deaths.Trembles * 1.8f, "it trembles by " + off); bends += Math.Abs(p.Bend.X); aside += Math.Abs(p.Bend.Y) + Math.Abs(p.Bend.Z);
                }
                var most = Enumerable.Range(0, 40).Max(k => Enumerable.Range(1, Limbs.Count - 1).Count(l => its.Any(p => p.Limb == l && p.From <= k * 0.025 && p.Until > k * 0.025))); Check(most == Limbs.Count - 1, "only " + most + " joints lock at first, of " + seed);
                var locked = its.Where(p => p.From < First).ToArray(); Check(locked.Length == Limbs.Count - 1 && locked.All(p => p.Until - p.From > Dials.Deaths.Tense * 0.8 && p.Until - locked[0].Until < 0.05), "the first cramp of " + seed + " lets go one by one, or too soon");
                Check(its.Any(p => p.From > twitches * 0.5) && its.Count < 60, its.Count + " pulls of " + seed); Func<IEnumerable<AfterDeath.Pull>, float> arms = all => all.Where(p => p.Limb == Limbs.LeftForearm || p.Limb == Limbs.RightForearm).Select(p => -p.Bend.X).DefaultIfEmpty(0).Max();
                Check(arms(its.Where(p => p.From > twitches * 0.8)) < 85 && arms(locked) > 75, "as hard at the end as at first, of " + seed);
            }
            Check(aside > bends * 0.35f, "it all goes up and down: " + aside + " to the side and about the limbs, and " + bends + " forwards and back");
            for (var i = 0; i < live.Pulls.Count; i++) { var p = live.Pulls[i]; Check(live.Pulled(p.Limb, (p.From + p.Until) / 2) == i && live.Pulled(p.Limb, p.Until + 0.01) < 0, "pull " + i + " isn't there while it lasts, or longer"); }
            Check(live.Pulled(Limbs.Head, 0) < 0 && Enumerable.Range(0, Limbs.Count).All(l => live.Pulled(l, twitches) < 0), "before it begins, and after its end"); Check(live.Shows(0.5) && !live.Shows(2) && live.Smoke(1) == 0, "sparks for a moment, and no smoke");

            var well = died(Element.None, 0.1); Check(!well.Shows(0) && well.Smoke(0) == 0 && well.Pulls.Count == 0 && well.Was.Visor == HelmetState.Cracked, "nothing was on them, and the helmet stays cracked");
            var old = died(Element.Fire, 3); Check(!old.Shows(0) && old.Smoke(0) == 0 && old.Was.Packed == 0, "they were seen on fire long before");
            Check(new AfterDeath(new PlayerState { Dead = true, Element = Element.Fire }, 0, 1).Was.Packed == 0, "of somebody who was dead already");
            var blown = new AfterDeath(new PlayerState(), 0.1, 1, true); Check(blown.Smokes && blown.Smoke(burns) == 1 && blown.Smoke(smokes) == 0 && !blown.Shows(0) && blown.Was.Packed == 0, "charred by a blast: smoke, and no flames"); Check(!well.Smokes && !live.Smokes && fire.Smokes, "who smokes");
        }

        static void CatchesFire()
        {
            const int nobody = Hurt.Nobody; var c = new Spreading(); Func<double, bool, Element, float, int> near = (now, burns, has, gap) => c.Step(burns, false, new List<Spreading.Near> { new Spreading.Near { Player = 2, Has = has, Gap = gap } }, now, out _);
            Check(near(0, false, Element.Fire, 0.1f) == nobody && near(0.05, false, Element.Fire, 0.1f) == nobody && near(0.11, false, Element.Fire, 0.1f) == 2, "after a moment");
            Check(near(0.2, true, Element.Fire, 0.1f) == nobody && near(5, true, Element.Fire, 0.1f) == nobody && Enumerable.Range(1, 20).All(i => near(5 + i * 0.5, false, Element.Fire, 0.1f) == nobody), "not again as long as it goes on next to them");
            Check(near(15.1, false, Element.Fire, 1) == nobody && near(18.1, false, Element.Fire, 0.1f) == nobody && near(18.25, false, Element.Fire, 0.1f) == 2 && near(18.3, false, Element.Fire, 0.1f) == nobody, "once they have parted for a while, and then once");
            Check(near(20, false, Element.Fire, 0.3f) == nobody && near(21, false, Element.Fire, 0.3f) == nobody && near(22, false, Element.Cold, 0) == nobody && near(23, false, Element.Cold, 0) == nobody, "not from further off, and no cold");
            c.Forget(); Check(near(30, false, Element.Current, 0.9f) == nobody && near(31, false, Element.Current, 1.1f) == nobody && near(31.1, false, Element.Current, 0.9f) == nobody && near(32, false, Element.Current, 0.9f) == nobody && near(32.7, false, Element.Current, 0.9f) == 2, "in reach all the time");
            c.Forget(); var two = new List<Spreading.Near> { new Spreading.Near { Player = 1, Has = Element.Fire, Gap = 0 }, new Spreading.Near { Player = 3, Has = Element.Current, Gap = 0 } };
            c.Step(false, false, two, 40, out _); Check(c.Step(false, false, two, 42, out var what) == 1 && what == Element.Fire && c.Step(true, false, two, 42.1, out what) == 3 && what == Element.Current, "one after the other");
            c.Forget(); Check(near(50, false, Element.Fire, float.NaN) == nobody && near(51, false, Element.Fire, float.NaN) == nobody, "nor from nowhere");

            // Two who hold on to each other from any moment on: it goes there once, and then it is over. The late ones are the hard ones, as the second still burns when the first has been out for a while.
            foreach (var on in new[] { Element.Fire, Element.Current })
            {
                for (var from = 0.0; from < 1.3; from += 0.1) Check(Passes(2, on, on == Element.Fire ? 5 : 3, (i, k) => from) == 1, on + " between two, in touch from " + from.ToString("F1") + " s on");
                for (var from = 1.3; from < 4.85 && on == Element.Fire; from += 0.1) Check(Passes(2, on, 5, (i, k) => from) == 1, "fire between two, in touch from " + from.ToString("F1") + " s on");
                var any = new Random(5); for (var n = 0; n < 150; n++) { var starts = Enumerable.Range(0, 16).Select(i => any.NextDouble() * 6).ToArray(); var many = 2 + n % 3; Check(Passes(many, on, on == Element.Fire ? 5 : 3, (i, k) => starts[Math.Min(i, k) * 4 + Math.Max(i, k)]) <= 2 * many, on + " among " + many + ", group " + n); }
            }
        }

        // How often it passes on among so many, of whom the first has it at the start, or 999 when it is still going round after a minute. from: when two of them get in touch, and they stay so.
        static int Passes(int many, Element what, double lasts, Func<int, int, double> from)
        {
            const double Frame = 0.04; var all = Enumerable.Range(0, many).Select(i => new Spreading()).ToArray(); var ends = new double[many]; ends[0] = lasts; var passed = 0; var near = new List<Spreading.Near>();
            for (var now = 0.0; now < 60; now += Frame)
            {
                var has = ends.Select(e => now < e).ToArray();
                for (var i = 0; i < many; i++)
                {
                    near.Clear(); for (var k = 0; k < many; k++) if (k != i && has[k] && now >= from(i, k)) near.Add(new Spreading.Near { Player = k, Has = what });
                    if (all[i].Step(has[i] && what == Element.Fire, has[i] && what == Element.Current, near, now, out _) != Hurt.Nobody) { ends[i] = now + lasts; passed++; }
                }
            }
            return ends.Any(e => e > 55) ? 999 : passed;
        }

        static void StateBits()
        {
            for (var bits = 0; bits < 1024; bits++) Check(PlayerState.From((ushort)bits).Packed == bits, "state " + bits);
            Check(PlayerState.From(0xFFFF).Packed == 1023, "bits that nobody knows yet are left out");
            Check(new PlayerState { Element = Element.Unknown }.Packed == 0, "an element that nobody can have");
            var pose = Pose.From(new Pose { Qw = 1, State = new PlayerState { Element = Element.Current, Leaking = true, Visor = HelmetState.Shattered } }.ToBytes());
            Check(pose.State.Element == Element.Current && pose.State.Leaking && !pose.State.Choking && pose.State.Visor == HelmetState.Shattered && pose.Pull.X == 0, "with a position");
            var pulled = Pose.From(new Pose { Qw = 1, State = new PlayerState { Pulled = true }, Pull = new Vec(0, 0.6f, -0.8f) }.ToBytes()); Check(pulled.State.Pulled && pulled.Pull.Y == 0.6f && pulled.Pull.Z == -0.8f, "which way air pulls");
            var bad = false; try { Pose.From(new Pose { Qw = 1, State = new PlayerState { Pulled = true } }.ToBytes()); } catch (System.IO.InvalidDataException) { bad = true; } Check(bad, "a pull that goes nowhere is refused");
        }

        static Vitals Healthy => new Vitals { Lives = true, Health = 100, Air = 80, Pips = 4, Glass = 4, Most = 4 };
        static Vitals Pips(Vitals v, int pips) { v.Pips = v.Glass = pips; return v; }

        static void StateOfVitals()
        {
            Func<Func<Vitals, Vitals>, string> of = change => change(Healthy).State.ToString();
            Action<string, Func<Vitals, Vitals>> gives = (want, change) => Check(of(change) == want, want + ", not " + of(change));
            gives("none", v => v);
            gives("fire", v => { v.Burns = v.Live = v.Frozen = true; return v; });
            gives("current", v => { v.Live = v.Frozen = true; return v; });
            gives("cold", v => { v.Frozen = true; return v; });
            gives("none, irradiated", v => { v.Irradiated = true; v.Health = 30; return v; });
            gives("none, irradiated, fog", v => { v.Irradiated = true; v.Health = 29; return v; });
            gives("none", v => { v.Health = 5; return v; });
            gives("none, visor cracked", v => Pips(v, 3));
            gives("none, visor cracked", v => Pips(v, 2));
            gives("none, leaking, visor shattered", v => Pips(v, 1));
            gives("none, visor shattered", v => { v.Pressure = true; return Pips(v, 1); });                    // nothing gets out into air
            gives("none, choking, visor shattered", v => { v.Air = 0; return Pips(v, 1); });                   // and nothing when nothing is left
            gives("none, choking, visor gone", v => { v.Air = 0; return Pips(v, 0); });
            gives("none, visor gone", v => { v.Air = 0; v.Pressure = true; return Pips(v, 0); });              // a room with air
            gives("none, choking", v => { v.Air = 0; return v; });
            gives("none", v => { v.Most = 1; return Pips(v, 1); });                                               // all that this suit has
            gives("none", v => { v.Most = 0; v.Pressure = true; return Pips(v, 0); });                            // no suit to speak of
            gives("none", v => { v.Torn = true; v.Pips = 1; return v; });                                         // a hole in the arm: its air shoots out there, and the glass is whole
            gives("none, choking", v => { v.Torn = true; v.Pips = 0; v.Air = 0; return v; });                     // and when it is gone
            gives("none, visor cracked", v => { v.Torn = true; v.Pips = 1; v.Glass = 3; return v; });             // cracked before that
            gives("none, pulled", v => { v.Pulled = true; return v; });
            gives("dead", v => { v.Lives = false; v.Burns = v.Irradiated = true; v.Air = 0; return v; });
        }

        static void StateOrder()
        {
            var all = Enumerable.Range(0, 1024).Select(i => PlayerState.From((ushort)i)).ToArray(); var random = new Random(5); var seen = new StateSeen(1);
            for (var i = 0; i < 20000; i++)
            {
                var next = all[random.Next(all.Length)]; seen.Step(next, i * 0.05);
                if (next.Dead) { Check(seen.Now.Packed == new PlayerState { Dead = true }.Packed && !seen.Breaks && !seen.Sprays && !seen.Coughs && seen.Now.Lasts == BodyState.Nothing, "nothing goes on after death"); continue; }
                Check(seen.Now.Packed == next.Packed, "what is shown is what was said last");
                Check((next.Lasts & BodyState.Burning) != 0 == (next.Element == Element.Fire) && (next.Lasts & BodyState.Choking) != 0 == next.Choking && (next.Lasts & BodyState.Pulled) != 0 == next.Pulled, "the clips for it");
            }
        }

        static void StateOnce()
        {
            var seen = new StateSeen(1); PlayerState whole = new PlayerState(), gone = new PlayerState { Visor = HelmetState.Gone }, leaks = new PlayerState { Leaking = true, Visor = HelmetState.Shattered };
            seen.Step(gone, 0); Check(!seen.Breaks, "it was broken before"); seen.Step(whole, 1); seen.Step(gone, 2); Check(seen.Breaks, "now it breaks"); seen.Step(gone, 3); Check(!seen.Breaks, "once");
            seen.Step(new PlayerState { Dead = true, Visor = HelmetState.Gone }, 4); Check(!seen.Breaks, "not for the dead"); seen.Step(whole, 5); seen.Step(leaks, 6); Check(seen.Sprays && !seen.Breaks, "a leak begins"); seen.Step(leaks, 7); Check(!seen.Sprays, "once");
            seen.Forget(); seen.Step(gone, 8); Check(!seen.Breaks, "out of sight, and back");
        }

        // The choice between the two moves for a fire.
        static void StateFires()
        {
            Func<int, int, int, List<bool>> fires = (ship, player, wanted) =>
            {
                var f = new FireMoves(); var all = new List<bool>(); var t = 0.0;
                for (var i = 0; i < 40; i++)
                {
                    for (var end = t + 5; t < end; t += 0.1) { f.Step(true, ship, player, wanted, t); if (t > end - 5 + 0.05) Check(f.Second == all[all.Count - 1], "it changed while they burn"); else all.Add(f.Second); }
                    for (var end = t + 3; t < end; t += 0.1) { f.Step(false, ship, player, 0, t); Check(f.Second == all[all.Count - 1], "it changed when the fire went out, and the end of the other move would play"); }
                }
                return all;
            };
            Check(fires(7, 1, 1).All(b => !b) && fires(7, 1, 2).All(b => b), "always the one that is wanted"); Check(fires(7, 1, 0).SequenceEqual(fires(7, 1, 0)), "the same on another PC");
            var many = Enumerable.Range(1, 50).SelectMany(ship => Enumerable.Range(0, 4).Select(p => fires(ship, p, 0))).ToArray(); var share = many.Average(a => a.Count(b => b)) / 40; Check(share > 0.45 && share < 0.55, "both come up: " + share);
            var first = many.Count(a => a[0]); Check(first > 70 && first < 130, "also as the first fire in a ship: " + first + " of 200"); Check(many.All(a => a.Contains(true) && a.Contains(false)), "nobody has only one of them");
            // The game puts a fire out and lights it again at once when somebody stays in the flames.
            var one = new FireMoves(); one.Step(true, 3, 0, 1, 0); one.Step(false, 3, 0, 2, 1); one.Step(true, 3, 0, 2, 1.5); Check(!one.Second, "still the same fire"); one.Step(false, 3, 0, 2, 2); one.Step(true, 3, 0, 2, 4.5); Check(one.Second, "a new one, with what is wanted now");
        }

        static void StateCough()
        {
            var seen = new StateSeen(3); var ill = new PlayerState { Irradiated = true }; var at = new List<double>();
            for (var t = 100.0; t < 160; t += 0.05) { seen.Step(ill, t); if (seen.Coughs) at.Add(t); }
            Check(at.Count >= 6 && at.Count <= 15 && at[0] > 100.9 && at[0] < 101.2, at.Count + " times, the first after " + (at[0] - 100)); for (var i = 1; i < at.Count; i++) Check(at[i] - at[i - 1] > 3.9 && at[i] - at[i - 1] < 9.1, "between two: " + (at[i] - at[i - 1]));
            for (var t = 160.0; t < 200; t += 0.05) { seen.Step(new PlayerState { Irradiated = true, Choking = true }, t); Check(!seen.Coughs, "not while choking"); }
            for (var t = 200.0; t < 240; t += 0.05) { seen.Step(new PlayerState(), t); Check(!seen.Coughs, "not when it is over"); }
        }

        static void StateDots()
        {
            var plan = new LimpPlan(Person(), new BodyPiece(Person())); var dots = new BodyDots(plan, 256, 1); var again = new BodyDots(plan, 256, 1); var limbs = new HashSet<int>();
            for (var i = 0; i < dots.Count; i++)
            {
                Check(dots.Bone[i] == again.Bone[i] && (dots.At[i] - again.At[i]).Length == 0, "the same every time");
                var near = plan.Hulls.Where(h => plan.Bone[h.Limb] == dots.Bone[i]).Min(h => Math.Abs(Away(h, dots.At[i]) - h.Radius)); Check(near < 0.002f, "a place " + near + " m from the skin");
                limbs.Add(plan.Limb[dots.Bone[i]]);
            }
            Check(limbs.Count == Limbs.Count, "only " + limbs.Count + " limbs burn");
            var stiff = BodyDots.Stiff(256, 1); Check(stiff.Bone.All(b => b == -1) && stiff.At.All(p => p.Y < 0.2f && p.Y > -1.7f && Math.Abs(p.X) < 0.23f), "around a stiff suit");
        }

        static float Away(LimpHull h, P3 at) { var line = h.To - h.From; var t = P3.Dot(line, line) < 1e-9f ? 0 : Math.Max(0, Math.Min(1, P3.Dot(at - h.From, line) / P3.Dot(line, line))); return (at - P3.Mix(h.From, h.To, t)).Length; }
    }
}
