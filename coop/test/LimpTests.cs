// Tests limp bodies, without the game: which limbs a piece has, what they weigh, what can be touched, how a body stands afterwards, when it rests and which one goes.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("limp")]
        static void LimpTests()
        {
            Test("a whole body has eleven limbs that hang together", LimpWhole);
            Test("the dead look at their own body, as far as a neck goes", LimpLooks);
            Test("every limb that is cut off, and what is left, is a body too", LimpOff);
            Test("torn at every joint: eleven pieces, and nothing is lost", LimpTorn);
            Test("cut in two anywhere and in any pose: both halves are bodies", LimpInTwo);
            Test("what only the cloth holds together stays together", LimpTied);
            Test("shapes that are in each other don't push", LimpThrough);
            Test("from the bones back to the same pose, also without a pelvis", LimpStands);
            Test("a body that nothing touches comes to rest", LimpCalms);
            Test("the oldest of nine goes, but none that somebody needs", LimpStaying);
        }

        // A limb with all that has to be true of it, whatever was cut.
        static void LimpHolds(LimpPlan plan, BodyPiece piece, string what)
        {
            for (var b = 0; b < Bones.All; b++) Check(piece.Has(b) == (plan.Limb[b] >= 0), what + ": " + Bones.Names[b] + (piece.Has(b) ? " goes with nothing" : " isn't there, and goes with a limb"));
            for (var i = 0; i < Limbs.Count; i++)
            {
                var here = Limbs.Has(plan.Has, i); Check(here == plan.Limb.Contains(i) && here == plan.Bone[i] >= 0, what + ": limb " + i); if (!here) { Check(!Limbs.Has(plan.Joined, i) && plan.Mass[i] == 0, what + ": limb " + i + " isn't there, but hangs on something"); continue; }
                Check(plan.Limb[plan.Bone[i]] == i, what + ": limb " + i + " is carried by a bone of another one"); Check(plan.Mass[i] >= LimpPlan.Lightest && plan.Mass[i] <= Limbs.Mass[i] + 1e-3, what + ": limb " + i + " weighs " + plan.Mass[i]);
                Check(plan.Hulls.Any(h => h.Limb == i), what + ": nobody can touch limb " + i); Check(plan.Middle[i].Length < 0.45f, what + ": the middle of limb " + i + " is at " + plan.Middle[i]);
                if (Limbs.Has(plan.Joined, i)) Check(Limbs.Has(plan.Has, Limbs.Up[i]), what + ": limb " + i + " hangs on one that isn't there");
            }
            foreach (var h in plan.Hulls) Check(h.Radius > 0.03f && h.From.Length < 0.6f && h.To.Length < 0.6f && !float.IsNaN(h.From.Length + h.To.Length), what + ": a shape of limb " + h.Limb + " from " + h.From + " to " + h.To);
        }

        static void LimpLooks()
        {
            var eyes = new P3(3, 1.7f, 4); var head = Q4.About(P3.Up, 70) * Q4.About(P3.Right, -20); Func<Q4, P3> ahead = q => q * P3.Ahead;
            // Something 40 degrees below where the head looks: right at it, and not tilted to a side.
            var low = Q4.About(P3.Right, 40); var there = eyes + head * (low * P3.Ahead) * 2; var view = DeadView.Toward(head, eyes, new System.Collections.Generic.List<P3> { there }, 80);
            Near(P3.Dot(ahead(view), (there - eyes).Unit), 1, 1e-4, "right at it"); Near(Q4.Apart(view, head * low), 0, 0.1, "not tilted");
            // Straight below and behind: only as far as it may. At 0 where the head looks.
            foreach (var way in new[] { 100f, 180f }) Near(Q4.Apart(head, DeadView.Toward(head, eyes, new System.Collections.Generic.List<P3> { eyes + head * (Q4.About(P3.Right, way) * P3.Ahead) }, 80)), 80, 0.1, "as far as it may, " + way);
            Near(Q4.Apart(head, DeadView.Toward(head, eyes, new System.Collections.Generic.List<P3> { there }, 0)), 0, 0.1, "not at all"); Near(Q4.Apart(head, DeadView.Toward(head, eyes, new System.Collections.Generic.List<P3>(), 80)), 0, 0.1, "nothing to see");
            // Of two things the nearer one counts for more.
            var near = eyes + head * (P3.Ahead + P3.Right) * 0.7f; var far = eyes + head * (P3.Ahead - P3.Right) * 7; view = DeadView.Toward(head, eyes, new System.Collections.Generic.List<P3> { near, far }, 80); Check(P3.Dot(ahead(view), (near - eyes).Unit) > 0.9f, "the nearer one");
            // It leans out as it turns, and not at once.
            Near(DeadView.Out(head, head, 0.25f), 0, 1e-3, "in the head at first"); Near(DeadView.Out(head, head * Q4.About(P3.Right, 15), 0.25f), 0.125, 1e-3, "half"); Near(DeadView.Out(head, head * Q4.About(P3.Right, 80), 0.25f), 0.25, 1e-3, "all of it");
        }

        static void LimpWhole()
        {
            var piece = new BodyPiece(Person()); var plan = new LimpPlan(Person(), piece); LimpHolds(plan, piece, "whole");
            Check(plan.Has == Limbs.All && plan.Joined == (Limbs.All & ~1), "all of it"); Near(plan.Mass.Sum(), 112, 0.01, "its weight"); for (var i = 1; i < Limbs.Count; i++) Check(Limbs.Up[i] < i && plan.Bone[i] == Limbs.Bone[i], "limb " + i);
            Check(plan.Limb[Bones.Of("rig_right_hand_index1")] == Limbs.RightForearm && plan.Limb[Bones.LeftToe] == Limbs.LeftShin && plan.Limb[Bones.Neck2] == Limbs.Chest && plan.Limb[Bones.LeftCollar] == Limbs.Chest && plan.Limb[Bones.Spine1] == Limbs.Pelvis && plan.Limb[Bones.LeftTwist] == Limbs.LeftForearm, "which bones go with what");
            foreach (var h in plan.Hulls.Where(h => h.Limb == Limbs.LeftThigh)) { Check(h.From.Length > 0.1f, "the thigh begins below the hip"); Near(h.To.Length, Person().From[Bones.LeftKnee].Length, 1e-3, "and ends at the knee"); }
        }

        static void LimpOff()
        {
            var body = Person();
            foreach (var bone in new[] { Bones.LeftShoulder, Bones.LeftElbow, Bones.LeftHand, Bones.RightShoulder, Bones.RightElbow, Bones.RightHand, Bones.LeftHip, Bones.LeftKnee, Bones.LeftFoot, Bones.RightHip, Bones.RightKnee, Bones.RightFoot })
                foreach (var share in new[] { 0.05f, 0.3f, 0.5f, 0.9f })
                {
                    // Straight across the bone, this far along it.
                    var axis = body.SkinTurned[bone].Back * Wound.Axis(body, bone, out var length); var two = new BodyPiece(body).Off(bone, axis, share * length); var what = Bones.Names[bone] + " at " + share;
                    if (two == null) continue;   // too near the joint
                    LimpPlan off = new LimpPlan(body, two[0]), rest = new LimpPlan(body, two[1]); LimpHolds(off, two[0], what + ", what came off"); LimpHolds(rest, two[1], what + ", the rest");
                    Check(rest.Has == Limbs.All || rest.Has == (Limbs.All & ~off.Has) || (rest.Has | off.Has) == Limbs.All, what + ": a limb is missing"); Near(off.Mass.Sum() + rest.Mass.Sum(), 112, 1.1, what + ": the weight of both");
                    Check(Limbs.Has(rest.Has, Limbs.Pelvis) && !Limbs.Has(off.Has, Limbs.Pelvis) && !Limbs.Has(off.Has, Limbs.Chest), what + ": which is which");
                    for (var i = 1; i < Limbs.Count; i++) if (Limbs.Has(rest.Has, i)) Check(Limbs.Has(rest.Joined, i), what + ": limb " + i + " of the body hangs on nothing");
                    var first = Enumerable.Range(0, Limbs.Count).First(i => Limbs.Has(off.Has, i)); for (var i = first + 1; i < Limbs.Count; i++) if (Limbs.Has(off.Has, i)) Check(Limbs.Has(off.Joined, i), what + ": what came off is in pieces");
                    // Cut once more, further down.
                    if (bone == Bones.LeftShoulder && share == 0.5f) { var again = two[0].Off(Bones.LeftElbow, body.SkinTurned[Bones.LeftElbow].Back * Wound.Axis(body, Bones.LeftElbow, out length), length / 2); foreach (var p in again) LimpHolds(new LimpPlan(body, p), p, "cut twice"); }
                }
        }

        static void LimpTorn()
        {
            var body = Person(); var pieces = new BodyPiece(body).Torn(Wound.Tears); Check(pieces.Count == 11, pieces.Count + " pieces"); var seen = 0; var mass = 0f;
            foreach (var p in pieces)
            {
                var plan = new LimpPlan(body, p); LimpHolds(plan, p, "torn"); Check((plan.Has & plan.Has - 1) == 0 && plan.Joined == 0, "one limb each, and not " + plan.Has); Check((seen & plan.Has) == 0, "a limb is there twice"); seen |= plan.Has; mass += plan.Mass.Sum();
            }
            Check(seen == Limbs.All, "every limb"); Near(mass, 112, 0.5, "their weight");
            var neck = new BodyPiece(body).Torn(new[] { Bones.Neck1 }); var head = new LimpPlan(body, neck[1]); Check(head.Limb[Bones.Neck1] == Limbs.Head && head.Limb[Bones.Neck2] == Limbs.Head && head.Bone[Limbs.Head] == Bones.Head, "a neck goes with the head that it is on");
            var waist = new BodyPiece(body).Torn(new[] { Bones.Spine1 }); var chest = new LimpPlan(body, waist[1]); Check(chest.Limb[Bones.Spine1] == Limbs.Chest && chest.Bone[Limbs.Chest] == Bones.Spine2 && !Limbs.Has(chest.Has, Limbs.Pelvis), "and the lowest of the spine with the chest");
        }

        static void LimpInTwo()
        {
            var body = Person(); var random = new Random(7); Func<P3> any = () => new P3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f).Unit; var made = 0;
            for (var n = 0; n < 300; n++)
            {
                var pose = new BodyPose(); for (var i = 0; i < Bones.Count; i++) if (!Bones.IsFinger(i)) pose.Turn[i] = Q4.About(any(), (float)random.NextDouble() * 40);
                var normal = any(); var through = new P3(0, 0.3f + (float)random.NextDouble() * 1.4f, 0); var two = new BodyPiece(body).InTwo(pose, normal, P3.Dot(through, normal)); if (two == null) continue; made++;
                foreach (var piece in two)
                {
                    var plan = new LimpPlan(body, piece); LimpHolds(plan, piece, "cut " + n);
                    // Limbs whose bones hang together hang together, so that no skin is drawn out between two that drift apart.
                    var lump = piece.Lumps(); for (var i = 1; i < Limbs.Count; i++) if (Limbs.Has(plan.Has, i) && Limbs.Has(plan.Has, Limbs.Up[i])) Check(Limbs.Has(plan.Joined, i) == (lump[plan.Bone[i]] == lump[plan.Bone[Limbs.Up[i]]]), "cut " + n + ": the joint of limb " + i);
                }
            }
            Check(made > 200, "only " + made + " cuts");
            // Straight through the middle of the chest: the upper half has the head and both arms.
            var chest = P3.Mix(body.SkinAt[Bones.Spine2], body.SkinAt[Bones.Spine3], 0.9f); var half = new LimpPlan(body, new BodyPiece(body).InTwo(body.Standing, P3.Up, chest.Y)[0]);
            Check(half.Bone[Limbs.Chest] == Bones.Spine3 && Limbs.Has(half.Joined, Limbs.Head) && !Limbs.Has(half.Has, Limbs.Pelvis), "half a chest"); Check(half.Mass[Limbs.Chest] < Limbs.Mass[Limbs.Chest] * 0.6f, "it weighs " + half.Mass[Limbs.Chest]);
        }

        // The suit is cut too, and says which bones its skin still holds together. The limbs have to hang together in just the same groups.
        static void LimpTied()
        {
            var body = Person(); var suit = Handed(); var whole = new BodyPiece(body); var random = new Random(9); var ties = 0; var halves = 0;
            for (var n = 0; n < 120; n++)
            {
                // Mostly lengthways, beside the spine: that is where an arm and a leg are left without a trunk.
                var normal = (P3.Right + new P3(0, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * (n % 3 == 0 ? 2f : 0.3f)).Unit; var place = body.SkinAt[Bones.Spine1] + new P3(((float)random.NextDouble() - 0.5f) * 0.3f, 0, 0); var away = P3.Dot(normal, place); var pose = body.Standing;
                var two = whole.InTwo(pose, normal, away); var cut = Wound.InTwo(body, suit, pose, normal, away); if (two == null || cut == null) continue;
                for (var h = 0; h < 2; h++)
                {
                    var plan = new LimpPlan(body, two[h], cut[h].Shape.Lump); LimpHolds(plan, two[h], "half " + h + " of cut " + n); halves++; ties += plan.Tied.Count(t => t >= 0);
                    var here = Enumerable.Range(0, Limbs.Count).Where(i => Limbs.Has(plan.Has, i)).ToArray(); Func<int, int> root = i => { while (Limbs.Has(plan.Joined, i) || plan.Tied[i] >= 0) i = Limbs.Has(plan.Joined, i) ? Limbs.Up[i] : plan.Tied[i]; return i; };
                    foreach (var i in here) foreach (var k in here) Check((root(i) == root(k)) == (cut[h].Shape.Lump[plan.Bone[i]] == cut[h].Shape.Lump[plan.Bone[k]]), "half " + h + " of cut " + n + ": limbs " + i + " and " + k + (root(i) == root(k) ? " hang together, and the suit has nothing between them" : " fly apart, and the cloth between them stretches"));
                }
            }
            Console.WriteLine("     " + halves + " halves, " + ties + " ties"); Check(halves > 100, "most of these cuts part the body: " + halves);
            var plain = new LimpPlan(body, whole); Check(plain.Tied.All(t => t < 0), "a whole one needs none");
        }

        static void LimpThrough()
        {
            var plan = new LimpPlan(Person(), new BodyPiece(Person())); Func<int, int, bool> any = (a, b) => plan.Hulls.Where(h => h.Limb == a).All(x => plan.Hulls.Where(h => h.Limb == b).All(y => plan.Through(x, y)));
            for (var i = 1; i < Limbs.Count; i++) Check(any(i, Limbs.Up[i]) && any(Limbs.Up[i], i), "limb " + i + " pushes the one it hangs on"); Check(!any(Limbs.LeftForearm, Limbs.RightForearm) && !any(Limbs.LeftShin, Limbs.RightShin) && !any(Limbs.Head, Limbs.LeftForearm) && !any(Limbs.Chest, Limbs.LeftShin), "limbs that are apart must not go through each other");
        }

        static void LimpStands()
        {
            var body = Person(); var random = new Random(5); Func<float, Q4> any = most => Q4.About(new P3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f).Unit, (float)random.NextDouble() * most);
            var pieces = new List<BodyPiece> { new BodyPiece(body) }; pieces.AddRange(new BodyPiece(body).Torn(new[] { Bones.Spine1, Bones.LeftShoulder, Bones.RightKnee }));
            for (var n = 0; n < 40; n++)
            {
                var pose = new BodyPose { Move = new P3(0.1f, -0.2f, 0.05f) }; for (var i = 0; i < Bones.Count; i++) pose.Turn[i] = any(60);
                var j = new Joints(body); j.Set(pose); j.All(out var at, out var turned); var where = new P3(4, 5, 6); var round = any(180); for (var i = 0; i < Bones.All; i++) { at[i] = where + round * at[i]; turned[i] = round * turned[i]; }
                foreach (var piece in pieces)
                {
                    // What isn't there says nothing, and must not be asked.
                    var some = at.Select((p, i) => piece.Has(i) ? p : new P3(float.NaN, 0, 0)).ToArray(); var ways = turned.Select((q, i) => piece.Has(i) ? q : new Q4(float.NaN, 0, 0, 0)).ToArray();
                    var stands = LimpPlan.Stands(body, piece, some, ways, out var place, out var facing); var back = new Joints(body); back.Set(stands); back.All(out var got, out var gotTurned);
                    for (var i = 0; i < Bones.Count; i++) if (piece.Has(i)) { Close(place + facing * got[i], at[i], 1e-3, "where " + Bones.Names[i] + " is"); Near(Q4.Apart(facing * gotTurned[i], turned[i]), 0, 0.2, "how " + Bones.Names[i] + " is turned"); }
                }
            }
        }

        static void LimpCalms()
        {
            // Drifting at 5 m/s, with limbs that swing for two seconds.
            var c = new Calming(); var speed = 5f; double now = 0, calm = -1, rests = -1;
            for (; now < 40 && rests < 0; now += 0.04)
            {
                c.Look(now, new P3(speed, 0, 0), speed + (now < 2 ? 0.5f : 0), now < 2 ? 3 : 0, false); if (c.Calm && calm < 0) calm = now; if (c.Rests) rests = now;
                for (var i = 0; i < 2; i++) speed *= 1 - (c.Calm ? Limbs.LateDrag : Limbs.Drag) * 0.02f;
            }
            Near(calm, 5, 0.1, "seconds until it slows down"); Check(rests > 9 && rests < 12, "it rests after " + rests + " s");
            // A push, or a hand, and it starts again.
            c.Look(now, new P3(0.5f, 0, 0), 0.5f, 0, false); Check(!c.Calm && !c.Rests, "a push wakes it"); now += 6; c.Look(now, new P3(), 0, 0, false); c.Look(now + 5.1, new P3(), 0, 0, false); Check(c.Calm && c.Rests, "and it calms down again");
            c.Look(now + 5.2, new P3(), 0, 0, true); Check(!c.Calm && !c.Rests, "a hand on it"); c.Again(); Check(!c.Rests && !c.Calm, "from the start");
        }

        static void LimpStaying()
        {
            Func<string, int, int> next = (all, most) => Staying.Next(all.Select(x => new Staying.One { Held = x == 'h', Watched = x == 'w', Goes = x == 'g' }).ToArray(), most);
            Check(next("oooooooo", 8) == -1 && next("ooooooooo", 8) == 0, "eight stay, and the oldest goes for the ninth"); Check(next("hwooooooo", 8) == 2 && next("hhhhwwwwh", 8) == -1, "never one that somebody holds or looks out of");
            Check(next("goooooooo", 8) == -1 && next("gooooooooo", 8) == 1, "one that is on its way counts as gone"); Check(next("ooooo", Staying.Within(1)) == 0 && next("oooo", Staying.Within(1)) == -1 && next(new string('o', 13), Staying.Within(50)) == 0 && next(new string('o', 12), Staying.Within(50)) == -1, "never fewer than four and never more than twelve"); Check(next(new string('o', 15), 14) == 0 && next(new string('o', 14), 14) == -1, "of loose limbs and pieces there may be more");
        }
    }
}
