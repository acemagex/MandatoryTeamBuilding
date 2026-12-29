// Tests the stinger on a person, without the game: it heats a spot first and then burns through, once (src\Core\Body\Heating.cs), and what the other PCs see of that.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("heat")]
        static void HeatTests()
        {
            Test("whoever stays on a spot burns through it once, and never again beside it", HeatStays);
            Test("a short slip only takes that much longer", HeatSlips);
            Test("a beam that goes over somebody burns nothing, however often", HeatSweeps);
            Test("a hand that isn't quite steady still gets through", HeatWobbles);
            Test("how steady a hand has to be, on somebody who moves", HeatAims);
            Test("each spot begins cold, and four holes take four times as long", HeatSpots);
            Test("somebody else, another limb and a dead body are spots of their own", HeatOthers);
            Test("beside an open hole nothing heats, on neither side, and after a kit it does", HeatHoles);
            Test("a long frame burns nobody", HeatStutter);
            Test("on whom a beam is, there and back over the network", HeatPacked);
            Test("another PC sees the same heat, a moment later", HeatSeen);
            Test("what was hot cools there too, also when the news stops", HeatCools);
        }

        // On the chest, so far up from the middle of that bone, at the front of it.
        static P3 OnChest(float up) => new P3(0, up, 0.12f);
        static Heating Cold(List<BodyHole> holes = null) => new Heating((on, all) => { if (holes != null && on == 1) all.AddRange(holes); });

        // The beam goes over places in time, 100 looks a second. When it burnt through.
        static List<double> Burns(Heating heat, double from, double to, Func<double, P3?> at, Func<double, int> bone = null)
        {
            var body = Person(); var made = new List<double>();
            for (var i = (int)Math.Round(from * 100); i < Math.Round(to * 100); i++) { var t = i / 100.0; var place = at(t); if (heat.Look(body, t, place == null ? 0 : 1, bone == null ? Bones.Spine3 : bone(t), place ?? new P3()) != null) made.Add(t); }
            return made;
        }

        static void HeatStays()
        {
            var holes = new List<BodyHole>(); var heat = Cold(holes); var made = Burns(heat, 0, 1.5, t => OnChest(0)); Check(made.Count == 1, made.Count + " holes in 1.5 s"); Near(made[0], Dials.Cutters.Burn, 0.03, "when"); Check(heat.All.Count == 0, "the spot is gone with it");
            // The host's answer is there by now, and the hole with it.
            holes.Add(new BodyHole { Number = 1, Bone = Bones.Spine3, In = OnChest(0), Out = new P3(0, 0, -0.12f) });
            Check(Burns(heat, 1.5, 30, t => OnChest(0.03f * (float)Math.Sin(t * 5))).Count == 0 && heat.All.Count == 0, "again while it stays on");
            // The host has said no: then it begins anew, once that is sure.
            heat = Cold(); made = Burns(heat, 0, 4.5, t => OnChest(0)); Check(made.Count == 2, made.Count + " without an answer"); Near(made[1], 2 * Dials.Cutters.Burn + Dials.Wounds.Claim, 0.05, "the second");
        }

        static void HeatSlips()
        {
            var made = Burns(Cold(), 0, 3, t => t >= 0.6 && t < 0.8 ? (P3?)null : OnChest(0)); Check(made.Count == 1, made.Count + " holes"); Near(made[0], 1.4, 0.04, "0.2 s beside it, and 0.2 s to heat again what cooled");
            made = Burns(Cold(), 0, 3, t => t >= 0.6 && t < 1.3 ? (P3?)null : OnChest(0)); Check(made.Count == 1, made.Count + " holes after a long one"); Near(made[0], 2.3, 0.04, "it was cold again");
            Check(Burns(Cold(), 0, 20, t => t % 0.5 < 0.25 ? OnChest(0) : (P3?)null).Count == 0, "half of the time on it is never enough");
            var heat = Cold(); Burns(heat, 0, 0.5, t => OnChest(0)); var id = heat.All[0].Id; Near(heat.All[0].Share, 0.5, 0.02, "half hot"); Check(heat.All[0].Lit, "the beam is on it");
            Burns(heat, 0.5, 0.7, t => null); Check(heat.All.Count == 1 && heat.All[0].Id == id && !heat.All[0].Lit, "it cools"); Near(heat.All[0].Share, 0.3, 0.02, "by as much"); Burns(heat, 0.7, 1.1, t => null); Check(heat.All.Count == 0, "and then it is gone");
        }

        static void HeatSweeps()
        {
            // Up and down over the trunk and past both its ends, at half a metre a second and at five. Then slower and slower, until it is no sweep any more.
            foreach (var speed in new[] { 0.5, 1, 5 }) Check(Burns(Cold(), 0, 60, t => { var up = Math.Abs((t * speed) % 4 - 2) - 1; return Math.Abs(up) > 0.4 ? (P3?)null : OnChest((float)up); }).Count == 0, "at " + speed + " m/s");
            var fastest = 0.0; foreach (var speed in new[] { 0.05, 0.1, 0.2, 0.25, 0.3, 0.35, 0.4, 0.5 }) if (Burns(Cold(), 0, 4 / (speed * 10), t => OnChest((float)(t * speed) - 0.2f)).Count > 0) fastest = speed;
            Check(fastest >= 0.1 && fastest <= 0.35, "a beam that slides along burns through up to " + fastest + " m/s"); Console.WriteLine("     a beam that slides along burns through up to " + fastest + " m/s");
        }

        static void HeatWobbles()
        {
            var random = new Random(5); Func<float> any = () => (float)(random.NextDouble() * 2 - 1);
            for (var i = 0; i < 20; i++)
            {
                float a = any() * 6, b = any() * 6; var made = Burns(Cold(), 0, 3, t => new P3(0.05f * (float)Math.Sin(t * a), 0.08f * (float)Math.Sin(t * b + i), 0.12f));
                Check(made.Count >= 1 && made[0] < Dials.Cutters.Burn + 0.05, "wobble " + i + ": " + (made.Count == 0 ? "never" : made[0] + " s"));
            }
        }

        // Somebody aims at a trunk that moves, and is off by so much: to and fro, now more and now less. A beam goes through a trunk up to 10 cm beside its middle.
        static void HeatAims()
        {
            var said = "";
            foreach (var off in new[] { 0.02, 0.05, 0.08, 0.12, 0.2 })
            {
                var random = new Random(3); var took = new List<double>(); var never = 0;
                for (var n = 0; n < 100; n++)
                {
                    double x = 0, y = 0; Func<double, double> next = was => { var by = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble()); return was * 0.967 + by * off * Math.Sqrt(1 - 0.967 * 0.967); };   // half forgotten after a fifth of a second
                    for (var i = 0; i < 100; i++) { x = next(x); y = next(y); }
                    var made = Burns(Cold(), 0, 10, t => { x = next(x); y = next(y); return Math.Abs(x) > 0.1 ? (P3?)null : new P3((float)x, (float)y, 0.12f); }); if (made.Count == 0) never++; else took.Add(made[0]);
                }
                took.Sort(); var half = took.Count > 50 ? took[50] : 99; said += (said == "" ? "" : ", ") + (off * 100).ToString("F0") + " cm: " + (half > 90 ? "more than 10 s" : half.ToString("F1") + " s") + (never > 0 ? " (" + never + " of 100 not in 10 s)" : "");
                if (off <= 0.05) Check(half < Dials.Cutters.Burn * 1.3 && never == 0, "off by " + off + " m: " + half + " s, and " + never + " never");
            }
            Console.WriteLine("     half of them are through after, with an aim that is off by about " + said);
        }

        static void HeatSpots()
        {
            // From one limb to the next as soon as each is through: nobody can be quicker.
            var bones = new[] { Bones.Spine3, Bones.LeftElbow, Bones.RightElbow, Bones.LeftKnee }; var next = 0; var heat = Cold(); var made = new List<double>(); var body = Person();
            for (var i = 0; i < 1000 && next < 4; i++) if (heat.Look(body, i / 100.0, 1, bones[next], new P3(0, 0.1f, 0)) != null) { made.Add(i / 100.0); next++; }
            Check(made.Count == 4, made.Count + " holes"); Near(made[3], 4 * Dials.Cutters.Burn, 0.1, "the fourth");
            // By turns between two: each cools while the other one heats.
            Check(Burns(Cold(), 0, 20, t => OnChest(t % 0.8 < 0.4 ? 0.12f : -0.12f)).Count == 0, "two spots of the chest, by turns");
        }

        static void HeatOthers()
        {
            var body = Person(); var heat = Cold(); var at = new P3(0, 0.1f, 0);
            for (var i = 0; i < 90; i++) Check(heat.Look(body, i / 100.0, i < 45 ? 1 : 2, Bones.Head, at) == null, "two people in a row"); Check(heat.All.Count == 1 && heat.All[0].On == 2, "the first is cold again");
            heat = Cold(); for (var i = 0; i < 90; i++) Check(heat.Look(body, i / 100.0, 1, i < 60 ? Bones.LeftHand : Bones.LeftHip, at) == null, "the hand, and then the hip beside it");
            Check(heat.All.Count == 2 && heat.All.Single(s => s.Lit).Bone == Bones.LeftHip, "each for itself");
            heat = Cold(); for (var i = 0; i < 60; i++) heat.Look(body, i / 100.0, 1 + i % 20, Bones.Head, at); Check(heat.All.Count <= Heating.Most, heat.All.Count + " spots");
            // Over the elbow it is one place, though the bone is another one.
            var length = (body.SkinAt[Bones.LeftElbow] - body.SkinAt[Bones.LeftShoulder]).Length; var on = body.SkinTurned[Bones.LeftShoulder].Back * (body.SkinAt[Bones.LeftElbow] - body.SkinAt[Bones.LeftShoulder]).Unit;
            Check(Burns(Cold(), 0, 1.2, t => t % 0.1 < 0.05 ? on * (length - 0.02f) : new P3(), t => t % 0.1 < 0.05 ? Bones.LeftShoulder : Bones.LeftElbow).Count == 1, "at the elbow");
        }

        static void HeatHoles()
        {
            var hole = new List<BodyHole> { new BodyHole { Number = 3, Bone = Bones.Spine3, In = OnChest(0), Out = new P3(0, 0, -0.13f) } };
            Check(Burns(Cold(hole), 0, 5, t => OnChest(0.1f)).Count == 0, "10 cm beside it"); Check(Burns(Cold(hole), 0, 5, t => new P3(0, 0.05f, -0.13f)).Count == 0, "where it came out");
            Check(Burns(Cold(hole), 0, 1.5, t => OnChest(0.2f)).Count == 1, "20 cm beside it"); Check(Burns(Cold(hole), 0, 1.5, t => new P3(0, 0.1f, 0), t => Bones.LeftElbow).Count == 1, "an arm");
            var one = hole[0]; hole.Clear(); var heat = Cold(hole); Burns(heat, 0, 0.8, t => OnChest(0)); Check(heat.All.Count == 1, "hot"); hole.Add(one); Burns(heat, 0.8, 0.82, t => null); Check(heat.All.Count == 0, "somebody else was quicker");
            Check(Burns(heat, 0.82, 1, t => OnChest(0)).Count == 0, "it is open"); hole.Clear(); Check(Burns(heat, 1, 2.5, t => OnChest(0)).Count == 1, "after a kit");
        }

        static void HeatStutter()
        {
            var body = Person(); var heat = Cold(); heat.Look(body, 0, 1, Bones.Head, new P3(0, 0.1f, 0));
            Check(heat.Look(body, 5, 1, Bones.Head, new P3(0, 0.1f, 0)) == null && heat.All[0].Share < 0.2, "five seconds in one frame"); Check(heat.Look(body, 4, 1, Bones.Head, new P3(0, 0.1f, 0)) == null && heat.All[0].Share < 0.2, "a clock that goes back");
        }

        static void HeatPacked()
        {
            foreach (var number in new[] { 0, 1, -1000, int.MaxValue, int.MinValue }) foreach (var dead in new[] { false, true }) foreach (var bone in new[] { 0, Bones.Head, Bones.LeftKnee }) foreach (var share in new[] { 0f, 0.5f, 1f })
            {
                if (number != 0 && !dead) continue; var one = new BodySpot { Player = 3, Number = number, Bone = bone, Dead = dead, Share = share }; var back = BodySpot.From(one.Packed);
                Check(back.Player == 3 && back.Number == number && back.Bone == bone && back.Dead == dead && Math.Abs(back.Share - share) < 0.003f && BodySpot.Good(one.Packed, new Vec(0, 0.9f, 0)), "changed: " + number + ", " + dead + ", " + bone + ", " + share);
            }
            var a = new BodySpot { Player = 1, Bone = Bones.Head }; var b = a; b.Share = 1; var other = a; other.Dead = true; Check(BodySpot.Same(a.Packed, b.Packed) && !BodySpot.Same(a.Packed, other.Packed), "the same place"); Near(BodySpot.From(BodySpot.Mix(b.Packed, a.Packed, 0.75)).Share, 1, 1e-6, "as hot as before until it is through"); Near(BodySpot.From(BodySpot.Mix(a.Packed, b.Packed, 0.25)).Share, 0.25, 0.003, "between");
            var p = At(1, 0); p.Beam = Beam.Body; p.Hit = new Vec(1, 2, 3); p.On = b.Packed; p.OnAt = new Vec(0, 0.1f, 0); Check(Pose.From(p.ToBytes()).Equals(p), "in a pose");
            Action<string, ulong> wrong = (what, on) => { var bad = p; bad.On = on; Throws(() => Pose.From(bad.ToBytes()), what); };
            wrong("a bone that nobody has", new BodySpot { Bone = Bones.All }.Packed); wrong("the last number there can be", new BodySpot { Bone = 127 }.Packed); wrong("skin that has no place of its own", new BodySpot { Bone = Bones.LeftTwist }.Packed);
            wrong("a finger", new BodySpot { Bone = Enumerable.Range(0, Bones.Count).First(Bones.IsFinger) }.Packed); wrong("somebody alive with a dead one's number", new BodySpot { Bone = Bones.Head, Number = 7 }.Packed);
            foreach (var far in new[] { new Vec(0, 1.5f, 0), new Vec(1e5f, 0, 0), new Vec(float.NaN, 0, 0) }) { var bad = p; bad.OnAt = far; Throws(() => Pose.From(bad.ToBytes()), "a place that isn't on them"); }
            wrong("a player that nobody is", new BodySpot { Player = Session.MaxPlayers }.Packed); wrong("more than that", b.Packed | 1ul << 60); wrong("a part of the ship", ulong.MaxValue);
            p.Beam = (Beam)5; Throws(() => Pose.From(p.ToBytes()), "another kind of beam");
        }

        // The shooter looks 100 times a second and says it 25 times, and one in ten is lost. They go on it and off it as a hand does.
        static void HeatSeen()
        {
            var body = Person(); var random = new Random(8); var mine = Cold(); var theirs = Cold(); var shown = new ShownPlayer(1); var was = new List<float>(); var heard = 0.0; const double Late = 0.12; double gap = 0, worst = 0, sum = 0; var looks = 0;
            Func<double, bool> on = t => t % 1.9 < 0.7 || (t % 1.9 > 0.8 && t % 1.9 < 1.0);   // never long enough
            for (var i = 0; i < 3000; i++)
            {
                var t = i / 100.0; var at = OnChest(0.03f * (float)Math.Sin(t)); Check(mine.Look(body, t, on(t) ? 1 : 0, Bones.Spine3, at) == null, "burnt through"); var lit = mine.All.FirstOrDefault(s => s.Lit); was.Add(mine.All.Count == 0 ? 0 : mine.All.Max(s => s.Share));
                if (i % 4 == 0 && random.Next(10) > 0) { var p = At(t, 0); if (on(t)) { p.Beam = Beam.Body; p.On = new BodySpot { Player = 2, Bone = Bones.Spine3, Share = lit == null ? 0 : lit.Share }.Packed; p.OnAt = new Vec(at.X, at.Y, at.Z); } shown.Add(new Posed { Pose = p }, heard); gap = Math.Max(gap, t - heard); heard = t; }
                if (t < 0.5 || !shown.At(t - Late, heard, 0.01, out var seen)) continue; var spot = BodySpot.From(seen.On); var there = seen.Beam == Beam.Body;
                theirs.Told(body, t, there ? 1 : 0, spot.Bone, new P3(seen.OnAt.X, seen.OnAt.Y, seen.OnAt.Z), spot.Share);
                var off = Math.Abs((theirs.All.Count == 0 ? 0 : theirs.All.Max(s => s.Share)) - was[i - (int)Math.Round(Late * 100)]); worst = Math.Max(worst, off); sum += off; looks++;
            }
            Check(looks > 2900 && was.Max() > 0.6, "it never got hot"); Console.WriteLine("     the heat on another PC: " + (100 * sum / looks).ToString("F1") + "% off on average, " + (100 * worst).ToString("F0") + "% at most, with up to " + gap.ToString("F2") + " s without news");
            Check(sum / looks < 0.03 && worst < 2 * gap / Dials.Cutters.Burn + 0.02, "too far off");   // while nothing comes, it can grow for the one and drain for the other
        }

        static void HeatCools()
        {
            var body = Person(); var heat = Cold(); var at = OnChest(0); for (var i = 0; i < 50; i++) heat.Told(body, i / 100.0, 1, Bones.Spine3, at, i / 50f);
            Check(heat.All.Count == 1 && heat.All[0].Lit, "hot"); Near(heat.All[0].Share, 0.98, 0.01, "as it was said"); var id = heat.All[0].Id; for (var i = 50; i < 100; i++) heat.Told(body, i / 100.0, 0, 0, at, 0);
            Near(heat.All[0].Share, 0.48, 0.02, "half of a second later"); Check(heat.All[0].Id == id && !heat.All[0].Lit, "the same spot"); for (var i = 100; i < 160; i++) heat.Told(body, i / 100.0, 0, 0, at, 0); Check(heat.All.Count == 0, "cold");
            heat.Told(body, 2, 1, Bones.Spine3, at, 0); Check(heat.All.Count == 0, "on somebody who can't be hurt");
            var holes = new List<BodyHole>(); heat = Cold(holes); heat.Told(body, 2.1, 1, Bones.Spine3, at, 0.9f); heat.Told(body, 2.15, 1, Bones.Spine3, at, 0); Check(heat.All.Count == 1 && !heat.All[0].Lit, "burnt through, and the hole isn't there yet");
            holes.Add(new BodyHole { Number = 1, Bone = Bones.Spine3, In = at, Out = at * -1 }); heat.Told(body, 2.2, 0, 0, at, 0); Check(heat.All.Count == 0, "it goes with the hole"); heat.Told(body, 2.21, 1, Bones.Spine3, at, 0.9f); Check(heat.All.Count == 0, "late news");
        }
    }
}
