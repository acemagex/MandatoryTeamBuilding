// Tests cutting a body in two and making holes in it, without the game.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("cuts")]
        static void CutTests()
        {
            Test("a cut gives two closed halves", CutCloses);
            Test("a cut that misses changes nothing", CutMisses);
            Test("only who wants gore sees flesh, and a patched end is grey for all", EndsByLevel);
            Test("the message alone says which bones each piece has, and a cut suit agrees", PieceBones);
            Test("a suit that couldn't be cut ends where the cut would have been", PieceEnds);
            Test("and nothing of it stretches from one limb to the next", PieceLumps);
            Test("a limb that is cut twice has only what is left of it", PieceTwice);
            Test("a wound stays on the piece that has its place, whatever is cut later", WoundStays);
            Test("and on the skin of a limb's shorter end, when a cut in two gives the bone to the other half", WoundOnEnd);
            Test("also when that end is cut again", WoundOnEndAgain);
            Test("a slanted beam at a limb that was cut makes its hole in that piece", HoleNearCut);
            Test("beside a cut in two is always a bone of the half that it is told of", CutBeside);
            Test("each lump of a cut gets its own lid", CutLids);
            Test("an outline is filled, whatever its shape", OutlineFilled);
            Test("limbs that touch get a lid each", LidsApart);
            Test("skin that is parted beside the plane gets a wall", WallCloses);
            Test("a cut follows the plane, and another rule where that says so", CutTwoRules);
            Test("a hole goes right through and has walls", HoleThrough);
            Test("a hole also goes through triangles larger than itself", HoleInPlate);
            Test("dividing for a hole opens no cracks", HoleCracks);
            Test("a hole stays in the limb that was hit", HoleStays);
            Test("skin bends on the processor as on the graphics card", SkinBends);
            Test("a hole is the same in every pose", HoleAnyPose);
            Test("halves stay where they were and forget each other", HalvesForget);
            Test("what a cut doesn't touch keeps its mesh", CutKeeps);
            Test("a wounded body can be cut again", CutAgain);
            Test("limbs come off at their joints", LimbsOff);
            Test("cut below the pelvis, each side goes with its own thigh", OwnThigh);
            Test("a limb comes off at any place, and the bone that is cut stays in both pieces", OffAnywhere);
            Test("near the shoulder and the hip a cut is deadly, and no limb", OffDeadly);
            Test("a saw's plane goes across the limb, whichever way it came", OffAcross);
            Test("a slanted cut through the foot leaves the shin alone", OffFoot);
            Test("a limb comes off where the saw went in any pose", OffAnyPose);
            Test("cloth is drawn again where its pad went with the other piece", PadGone);
            Test("an arm in one cloth with the trunk is closed at the armpit, also when it is cut twice", OffArmpit);
            Test("a second cut further up, and none where nothing is left", OffAgain);
        }

        // ---- A doll in a suit

        static BodyShape sDoll;
        static BodyShape Doll()
        {
            if (sDoll != null) return sDoll;
            var body = Person(); var at = body.SkinAt; var parts = new List<BodyShape>(); Action<SuitPart, float, int[]> add = (kind, radius, bones) => parts.Add(Tube(kind, bones.Select(b => at[b]).ToArray(), radius, Along(at, bones)));
            add(SuitPart.Cloth, 0.14f, new[] { Bones.Pelvis, Bones.Spine1, Bones.Spine2, Bones.Spine3 }); add(SuitPart.Helmet, 0.12f, new[] { Bones.Neck1, Bones.Neck2, Bones.Head });
            foreach (var first in new[] { Bones.LeftHip, Bones.RightHip }) add(SuitPart.Pads, 0.07f, new[] { first, first + 1, first + 2, first + 3 });
            foreach (var first in new[] { Bones.LeftShoulder, Bones.RightShoulder }) add(SuitPart.Gloves, 0.05f, new[] { first, first + 1, first + 2 });
            for (var i = 0; i < parts.Count; i++) parts[i].Parts[0].Material = i;
            return sDoll = BodyShape.Join(parts);
        }

        static BodyPose Bending() { var p = Hanging(); p.Turn[Bones.Spine2] = Q4.About(P3.Right, 35); p.Turn[Bones.Spine1] = Q4.About(P3.Up, 15); p.Turn[Bones.RightElbow] = Q4.About(P3.Right, -70); p.Turn[Bones.RightKnee] = Q4.About(P3.Right, 80); p.Move = new P3(0.02f, 0.05f, 0); return p; }

        static double Volume(IList<P3> at, IList<int> tri, P3 from) { var v = 0.0; for (var t = 0; t < tri.Count; t += 3) v += P3.Dot(at[tri[t]] - from, P3.Cross(at[tri[t + 1]] - from, at[tri[t + 2]] - from)) / 6.0; return v; }
        static int[] AllOf(int count) { return Enumerable.Range(0, count).ToArray(); }

        // ---- The slicer

        static void CutCloses()
        {
            var tube = Tube(SuitPart.Cloth, new[] { new P3(0, 0, 0), new P3(0, 0.6f, 0) }, 0.15f, (p, s, i) => { }, 40); var all = Volume(tube.At, tube.Tri, new P3()); Near(all, Math.PI * 0.0225 * 0.6, 0.0008, "the tube, seen from outside");
            foreach (var normal in new[] { P3.Up, new P3(0.4f, 1, 0.2f).Unit, new P3(0.2f, -1, 0).Unit })
            {
                var middle = new P3(0, 0.251f, 0); var half = Slicer.Cut(tube.At, tube.Tri, normal, P3.Dot(middle, normal), new[] { 0 }); double sum = 0; Check(half[0].Cut && half[1].Cut, "it was cut");
                for (var h = 0; h < 2; h++)
                {
                    var one = half[h]; for (var i = 0; i < one.At.Count; i++) { var away = P3.Dot(one.At[i] - middle, normal) * (h == 0 ? 1 : -1); Check(away > -1e-5f, "each point on its own side: " + away); if (one.From[i] == one.To[i]) Close(one.At[i], tube.At[one.From[i]], 0, "a kept point"); else { Near(away, 0, 1e-5, "a new point on the cut"); Close(one.At[i], P3.Mix(tube.At[one.From[i]], tube.At[one.To[i]], one.Part[i]), 1e-6, "and on its old edge"); } }
                    foreach (var p in one.CapAt) Near(P3.Dot(p - middle, normal), 0, 1e-4, "the lid lies in the cut"); var away2 = middle + normal * (h == 0 ? 0.3f : -0.3f); double skin = Volume(one.At, one.Skin, away2), lid = Volume(one.CapAt, one.Cap, away2); Check(lid > 0.004, "the lid faces out: " + lid); sum += skin + lid; Check(one.Starts.Count == 1 && one.Starts[0] == 0, "one part");
                }
                Near(sum / all, 1, 0.04, "both halves together are the whole");
            }
        }

        // ---- Pieces without a cut suit

        static void PieceBones()
        {
            var body = Person(); var doll = Handed(); var whole = new BodyPiece(body); Func<int, bool> end = b => Bones.IsFinger(b) || b == Bones.Head || b == Bones.LeftToe || b == Bones.RightToe; Check(doll.Follows(0)[Bones.Spine2] && !doll.Follows(0)[Bones.Head] && doll.Follows(1)[Bones.Head], "which bones a part follows");
            Func<IList<BodyPiece>, IList<Wounded>, string, bool> agree = (said, made, what) =>
            {
                if (said == null) { Check(made == null, what + ": nothing comes apart, so nothing is cut"); return false; }
                // The doll's skin doesn't reach over the last bones of its limbs. Where only those would come off, there is nothing to cut.
                if (made == null) { Check(said.Any(p => Enumerable.Range(0, Bones.All).All(b => !p.Has(b) || end(b))), what + ": it wasn't cut, and should have been"); return false; }
                Check(said.Count == made.Count, what + ": " + said.Count + " pieces, not " + made.Count);
                for (var i = 0; i < said.Count; i++) for (var b = 0; b < Bones.All; b++) Check(said[i].Has(b) == made[i].Shape.Has(b), what + ": piece " + i + " and " + Bones.Names[b]);
                return true;
            };
            foreach (var joints in new[] { Wound.Tears, new[] { Bones.LeftElbow, Bones.LeftElbow }, new[] { Bones.RightKnee, Bones.RightHip, Bones.Spine1 }, new[] { Bones.Head } }) agree(whole.Torn(joints), Wound.Torn(body, doll, joints), "torn at " + string.Join(", ", joints));
            foreach (var bone in new[] { Bones.LeftShoulder, Bones.RightElbow, Bones.RightHand, Bones.LeftHip, Bones.RightKnee, Bones.LeftFoot }) foreach (var cm in new[] { 0, 3, 12, 21, 60 }) agree(whole.Off(bone, Way(body, bone), cm / 100f), Wound.Off(body, doll, bone, Way(body, bone), cm / 100f), Bones.Names[bone] + " at " + cm + " cm");
            int both = 0, tried = 0; var j = new Joints(body); var some = new Random(7); Func<float> any = () => (float)some.NextDouble() * 2 - 1;
            foreach (var pose in new[] { body.Standing, Bending() }) for (var i = 0; i < 30; i++)
            {
                j.Set(pose); var normal = new P3(any(), any(), any()); var away = P3.Dot(j.At(Bones.Spine2) + new P3(any() * 0.3f, any() * 0.8f, any() * 0.2f), normal); tried++;
                if (agree(whole.InTwo(pose, normal, away), Wound.InTwo(body, doll, pose, normal, away), "plane " + i)) both++;
            }
            Check(both > tried * 0.7f, "most of these planes cut something: " + both + " of " + tried);
            var one = whole.InTwo(body.Standing, P3.Up, 1.2f); Check(one[0].InTwo(body.Standing, P3.Up, 0.5f) == null && one[1].Torn(new[] { Bones.Neck1 }) == null && one[0].Off(Bones.LeftKnee, Way(body, Bones.LeftKnee), 0.1f) == null, "only what is there comes apart");
        }

        // Every point of the suit as this piece shows it, for one of its lumps. Where bones are is worked out here once more, from the pose alone.
        static P3[] Shown(Joints pose, BodyShape suit, BodyPiece piece, BodyPiece cut, int lump) { new Bend(pose, piece.Draw(lump, cut)).Skin(suit, out var at, out _); foreach (var p in at) Check(!float.IsNaN(p.X + p.Y + p.Z), "a sound point"); return at; }

        static void PieceEnds()
        {
            var body = Person(); var doll = Handed(); var whole = new BodyPiece(body); var j = new Joints(body);
            // Not beside a bent joint: there the next bone's skin reaches over the plane, with a real cut too.
            foreach (var pose in new[] { body.Standing, Bending() }) foreach (var cut in new[] { new[] { Bones.LeftShoulder, 9 }, new[] { Bones.RightShoulder, 22 }, new[] { Bones.LeftElbow, 4 }, new[] { Bones.RightElbow, 15 }, new[] { Bones.RightHand, 3 }, new[] { Bones.LeftHip, 11 }, new[] { Bones.RightKnee, 20 }, new[] { Bones.LeftFoot, 10 } })
            {
                j.Set(pose); var bone = cut[0]; var what = Bones.Names[bone] + " at " + cut[1] + " cm"; var two = whole.Off(bone, Way(body, bone), cut[1] / 100f); Check(two != null, what); Wound.Stump(body, bone, Way(body, bone), cut[1] / 100f, out var end);
                P3 there = j.At(bone) + j.Turned(bone) * end, faces = j.Turned(bone) * Way(body, bone); new Bend(j).Skin(doll, out var was, out _); var next = bone == Bones.RightHand ? bone + 4 : bone + 1; var length = (body.SkinAt[next] - body.SkinAt[bone]).Length;
                for (var h = 0; h < 2; h++)
                {
                    Check(two[h].Lumps().Where(l => l >= 0).Distinct().Count() == 1, what + ": one lump"); var at = Shown(j, doll, two[h], whole, h == 0 ? bone : Bones.Pelvis); var most = -9f;
                    for (var i = 0; i < at.Length; i++)
                    {
                        if (Bones.Limb(doll.Skin.Bone[i * 4]) == Bones.Limb(bone))
                        {
                            // Skin that follows this bone and reaches over the next joint, as around the heel, still does, pressed together like the rest.
                            float along = P3.Dot(doll.At[i] - body.SkinAt[bone], body.SkinTurned[bone] * Way(body, bone)), over = Math.Max(0, h == 0 ? -along : along - length) * (two[h].To(bone) - two[h].From(bone)) * (Follows(doll.Skin, i, bone) + (bone == Bones.RightElbow ? Follows(doll.Skin, i, Bones.RightTwist) : bone == Bones.LeftElbow ? Follows(doll.Skin, i, Bones.LeftTwist) : 0));
                            most = Math.Max(most, P3.Dot(at[i] - there, faces) * (h == 0 ? -1 : 1) - over);
                        }
                        else if (h == 0) Check((at[i] - there).Length < 0.01f, what + ": of the rest of the body there is nothing to see on what comes off"); else if (doll.Skin.Weight[i * 4] > 0.999f) Close(at[i], was[i], 1e-4, "and nothing else has moved");
                    }
                    Check(most > -0.01f && most < 0.002f, what + (h == 0 ? ", what comes off" : ", the rest") + ": it ends " + most * 100 + " cm beyond the cut");
                }
            }
            // The skin of a forearm hangs on two bones, and the second begins half way down and rolls with the hand. Both have to press it together in the same way, or it tears. The doll
            // has no skin on the second one, so here are three places of it, once for each bone.
            var elbow = Bones.LeftElbow; var deep = new[] { 0.02f, 0.11f, 0.2f }; var pairs = new BodyShape { At = new P3[6], Out = Enumerable.Repeat(P3.Up, 6).ToArray(), Skin = new Skin(6) };
            for (var i = 0; i < 6; i++) { pairs.At[i] = body.SkinAt[elbow] + body.SkinTurned[elbow] * Way(body, elbow) * deep[i / 2]; pairs.Skin.Bone[i * 4] = i % 2 == 0 ? elbow : Bones.LeftTwist; pairs.Skin.Weight[i * 4] = 1; }
            var wrung = Bending(); wrung.Turn[Bones.LeftHand] = Q4.About(body.LeftRoll, 60); j.Set(wrung); var arm = whole.Off(elbow, Way(body, elbow), 0.1f);
            for (var h = 0; h < 2; h++) { var at = Shown(j, pairs, arm[h], whole, h == 0 ? elbow : Bones.Pelvis); for (var i = 0; i < 6; i += 2) Close(at[i], at[i + 1], 1e-4, (h == 0 ? "what comes off" : "the stump") + ": both bones of the forearm bring its skin to the same place"); }

            // Cut in two, through the thighs: above and below their middle, which decides where the bone goes.
            j.Set(body.Standing); foreach (var share in new[] { 0.4f, 0.6f })
            {
                var normal = new P3(0, 1, 0.1f).Unit; var away = P3.Dot(P3.Mix(j.At(Bones.LeftHip), j.At(Bones.LeftKnee), share), normal); var half = whole.InTwo(body.Standing, normal, away);
                for (var h = 0; h < 2; h++) foreach (var lump in half[h].Lumps().Where(l => l >= 0).Distinct()) { var at = Shown(j, doll, half[h], whole, lump); var worst = at.Max(p => (away - P3.Dot(p, normal)) * (h == 0 ? 1 : -1)); Check(worst < 0.05f, "half " + h + ", " + Bones.Names[lump] + ": " + worst * 100 + " cm on the wrong side"); }
                var has = share < 0.5f ? half[1] : half[0]; Check(has.Has(Bones.LeftHip), "who has the thigh"); Near(share < 0.5f ? has.From(Bones.LeftHip) : has.To(Bones.LeftHip), share, 0.001, "how much of it"); Check(half[1].To(Bones.LeftKnee) == 1 && half[1].From(Bones.LeftKnee) == 0, "and the shin is whole");
            }
        }

        static void PieceLumps()
        {
            var body = Person(); var doll = Doll(); var j = new Joints(body); var whole = new BodyPiece(body);
            foreach (var pose in new[] { body.Standing, Bending() }) foreach (var up in new[] { new P3(0, 1, 0), new P3(1, 0.05f, 0), new P3(0.4f, 1, 0.2f) }) foreach (var high in new[] { 0.6f, 1.15f, 1.4f })
            {
                j.Set(pose); j.All(out var at, out var turned); var normal = up.Unit; var two = whole.InTwo(pose, normal, P3.Dot(new P3(0.03f, high, 0), normal)); if (two == null) continue;
                foreach (var piece in two)
                {
                    var lumps = piece.Lumps(); foreach (var lump in lumps.Where(l => l >= 0).Distinct())
                    {
                        // Skin lies around the lump's own bones, or on the way from those to where it is drawn in.
                        var lines = new List<P3[]>(); foreach (var d in piece.Draw(lump, whole)) if (d.Point) lines.Add(new[] { at[d.On], at[d.On] + turned[d.On] * d.At }); for (var b = 1; b < Bones.All; b++) if (lumps[b] == lump) lines.Add(new[] { at[b], lumps[Bones.Up[b]] == lump ? at[Bones.Up[b]] : at[b] });
                        lines.Add(new[] { at[lump], at[lump] }); var far = 0f;
                        foreach (var p in Shown(j, doll, piece, whole, lump)) far = Math.Max(far, lines.Min(l => { var d = l[1] - l[0]; var t = d.Length < 1e-5f ? 0 : Math.Max(0, Math.Min(1, P3.Dot(p - l[0], d) / P3.Dot(d, d))); return (p - P3.Mix(l[0], l[1], t)).Length; }));
                        Check(far < 0.2f, "skin " + far * 100 + " cm from the bones that hang together with " + Bones.Names[lump]);
                    }
                }
            }
        }

        static void WoundStays()
        {
            var body = Person(); var bone = Bones.LeftShoulder; var way = Way(body, bone); var whole = new BodyPiece(body); var two = whole.Off(bone, way, 0.15f); BodyPiece off = two[0], rest = two[1]; P3 near = way * 0.05f, far = way * 0.25f;
            Wound.Stump(body, bone, way, 0.15f, out var cut); Check(whole.Holds(bone, near) == 2 && whole.Holds(bone, far) == 2 && whole.Holds(Bones.Pelvis, near) == 1 && whole.Holds(-1, near) == 0, "a whole body has everything");
            Check(rest.Holds(bone, near) == 2 && off.Holds(bone, near) == 0, "above the cut it stays"); Check(rest.Holds(bone, far) == 0 && off.Holds(bone, far) == 1, "below it goes with the arm"); Check(rest.Holds(bone, cut) == 2 && off.Holds(bone, cut) == 1, "the stump is where the arm hung");
            Check(rest.Holds(Bones.LeftElbow, near) == 0 && off.Holds(Bones.LeftElbow, near) == 2 && rest.Holds(Bones.Spine2, near) == 2 && off.Holds(Bones.Spine2, near) == 0, "other bones");
            // And then through the waist: a hole in the chest goes with the upper half, and so does the stump.
            var j = new Joints(body); j.Set(Hanging()); var halves = rest.InTwo(Hanging(), P3.Up, j.At(Bones.Spine1).Y); Check(halves != null && halves[0].Holds(Bones.Spine3, new P3()) > 0 && halves[1].Holds(Bones.Spine3, new P3()) == 0 && halves[0].Holds(bone, cut) == 2 && halves[1].Holds(bone, cut) == 0, "a cut at the waist");
        }

        static readonly int[] sLong = { Bones.LeftShoulder, Bones.LeftElbow, Bones.RightShoulder, Bones.RightElbow, Bones.LeftHip, Bones.LeftKnee, Bones.RightHip, Bones.RightKnee };

        // A cut in two gives a whole bone to one half. A hole on the other end of that limb stopped bleeding, as no half said that it has it: 100 of 360 of them. It has to go where its skin goes.
        static void WoundOnEnd()
        {
            var body = Person(); var doll = Doll(); var whole = new BodyPiece(body); var j = new Joints(body); var later = new Joints(body); int holes = 0, ends = 0, skin = 0;
            var moved = Bending(); moved.Turn[Bones.Pelvis] = Q4.About(P3.Ahead, 50); foreach (var b in sLong) moved.Turn[b] = Q4.About(new P3(1, b % 3, 0.3f).Unit, 25 + b % 5 * 9) * moved.Turn[b]; later.Set(moved);
            foreach (var pose in new[] { body.Standing, Bending() }) foreach (var bone in sLong) for (var at = 1; at <= 9; at++)
            {
                j.Set(pose); P3 from = j.At(bone), to = j.At(bone + 1), normal = (to - from).Unit; var away = P3.Dot(P3.Mix(from, to, at / 10f), normal); var what = Bones.Names[bone] + " cut at " + at + "/10";
                var two = whole.InTwo(pose, normal, away); Check(two != null, what); var suits = at % 4 == 1 ? Wound.InTwo(body, doll, pose, normal, away) : null; var way = body.SkinTurned[bone].Back * (body.SkinAt[bone + 1] - body.SkinAt[bone]);
                for (var hole = 0; hole < 10; hole++)
                {
                    var place = way * ((hole + 0.5f) / 10); var stands = j.At(bone) + j.Turned(bone) * place; var half = P3.Dot(stands, normal) > away ? 0 : 1; holes++;
                    if (two[half].Holds(bone, place) > 0) { Check(two[1 - half].Holds(bone, place) == 0, what + ": both halves have hole " + hole); continue; }
                    Check(two[1 - half].Holds(bone, place) == 0, what + ": the other half has hole " + hole); Check(two[half].Keeps(bone, place, out var on, out var lies, out var turned) && !two[1 - half].Keeps(bone, place, out _, out _, out _), what + ": no half has hole " + hole);
                    Check(two[half].Has(on), what + ": it goes along with " + Bones.Names[on] + ", which that half hasn't got"); Close(j.At(on) + j.Turned(on) * (lies + turned * place), stands, 1e-4, what + ": hole " + hole + " is where it was"); ends++;
                    if (suits == null) continue;
                    // Then that half floats on, bent otherwise. The skin right around the hole is as far from it as before.
                    var suit = suits[half].Shape; new Bend(j).Skin(suit, out var then, out _); new Bend(later).Skin(suit, out var now, out _); var goes = later.At(on) + later.Turned(on) * (lies + turned * place);
                    for (var i = 0; i < then.Length; i++) if ((then[i] - stands).Length < 0.09f && Follows(suit.Skin, i, on) > 0.999f) { skin++; Near((now[i] - goes).Length, (then[i] - stands).Length, 0.002, what + ": hole " + hole + " has left its skin"); }
                }
            }
            Check(holes == 2 * 8 * 90 && ends > holes / 5 && skin > 100, "of " + holes + " holes " + ends + " are on a shorter end, with " + skin + " points of skin around them");
        }

        // A plane through what the first cut has left of a limb on the half without its bone, and a limb that comes off with such an end or without it.
        static void WoundOnEndAgain()
        {
            var body = Person(); var whole = new BodyPiece(body); var j = new Joints(body); var pose = body.Standing; j.Set(pose); int bone = Bones.LeftHip, both = 0; P3 place(float share) => body.SkinTurned[bone].Back * (body.SkinAt[bone + 1] - body.SkinAt[bone]) * share; float high(float share) => P3.Mix(j.At(bone), j.At(bone + 1), share).Y;
            BodyPiece[] first = whole.InTwo(pose, P3.Up, high(0.4f)), again = first[0].InTwo(pose, new P3(0.3f, 1, 0).Unit, P3.Dot(P3.Mix(j.At(bone), j.At(bone + 1), 0.2f), new P3(0.3f, 1, 0).Unit));
            Check(first[1].Has(bone) && !first[0].Has(bone) && again != null, "the thigh is on the lower half, and the upper one can be cut again");
            for (var share = 0.02f; share < 0.4f; share += 0.02f)
            {
                if (Math.Abs(share - 0.2f) < 0.005f) continue; Check(first[0].Keeps(bone, place(share), out _, out _, out _), "after the first cut");
                var side = share < 0.2f ? 0 : 1; Check(!again[1 - side].Keeps(bone, place(share), out _, out _, out _), "a hole at " + share + " isn't on the wrong side of the second cut"); if (!again[side].Keeps(bone, place(share), out var on, out var lies, out var turned)) { Check(side == 1, "above the second cut the hole stays"); continue; }
                Check(again[side].Has(on), "it goes along with a bone that is there"); Close(j.At(on) + j.Turned(on) * (lies + turned * place(share)), P3.Mix(j.At(bone), j.At(bone + 1), share), 1e-4, "it is where it was"); both++;
            }
            Check(both >= 9, "holes on what is left: " + both);
            // The lower end of a thigh stays with the shin's upper part when that is sawn through, and goes with the shin when it is torn off.
            var low = whole.InTwo(pose, P3.Up, high(0.6f))[1]; Check(!low.Has(bone) && low.Keeps(bone, place(0.8f), out var shin, out _, out _) && shin == Bones.LeftKnee, "the lower end goes along with the shin");
            var off = low.Off(Bones.LeftKnee, Way(body, Bones.LeftKnee), 0.15f); Check(off != null && !off[0].Keeps(bone, place(0.8f), out _, out _, out _) && off[1].Keeps(bone, place(0.8f), out _, out _, out _), "a foot that comes off leaves it");
            var torn = first[0].Torn(new[] { Bones.Spine1 }); Check(torn != null && torn.Count == 2 && torn.Count(p => p.Keeps(bone, place(0.2f), out _, out _, out _)) == 1 && torn.Single(p => p.Keeps(bone, place(0.2f), out _, out _, out _)).Has(Bones.Pelvis), "the trunk that is torn off leaves it with the hips");
        }

        static void HoleNearCut()
        {
            var body = Person(); var whole = new BodyPiece(body); int beams = 0, beyond = 0; Check((whole.Within(Bones.LeftShoulder, P3.Right) - P3.Right).Length == 0, "a whole limb: nothing moves");
            foreach (var bone in new[] { Bones.LeftShoulder, Bones.RightElbow, Bones.LeftHip, Bones.RightKnee }) foreach (var away in new[] { 0.1f, 0.15f, 0.2f })
            {
                var two = whole.Off(bone, Way(body, bone), away); Check(two != null, Bones.Names[bone] + " at " + away); var turn = body.SkinTurned[bone];
                for (var i = 0; i < 2; i++)
                {
                    var plan = new LimpPlan(body, two[i]);
                    foreach (var h in plan.Lines.Where(l => l.Bone == bone)) for (var part = 0f; part <= 1; part += 0.25f) for (var a = 0; a < 12; a++) foreach (var slant in new[] { -2f, -1f, 0f, 1f, 2f })
                    {
                        var carries = plan.Bone[h.Limb]; var on = body.SkinAt[carries] + body.SkinTurned[carries] * P3.Mix(h.From, h.To, part);
                        var line = (turn * Way(body, bone)).Unit; var side = P3.Cross(line, Math.Abs(line.Y) > 0.7f ? P3.Ahead : P3.Up).Unit; var along = (Q4.About(line, a * 30) * side + line * slant).Unit;
                        var at = Struck.Enters(body, plan, bone, turn.Back * (on - along * 2 - body.SkinAt[bone]), turn.Back * along); beams++; if (two[i].Holds(bone, at) <= two[1 - i].Holds(bone, at)) beyond++;
                        Check(two[i].Holds(bone, two[i].Within(bone, at)) > 0 && two[1 - i].Holds(bone, two[i].Within(bone, at)) == 0, Bones.Names[bone] + " at " + away + ", piece " + i + ": the hole is on the other one, or on none");
                    }
                }
            }
            Check(beams > 1000 && beyond > beams / 50, "of " + beams + " beams " + beyond + " go in beyond the end");
        }

        // The cut goes by the middles of the bones. A joint can lie on the other side: whoever goes by the joints would name a bone of the other half, and blood would stay behind there.
        static void CutBeside()
        {
            var body = Person(); var whole = new BodyPiece(body); int cuts = 0, crossed = 0;
            foreach (var pose in new[] { Hanging(), Bending() }) foreach (var normal in new[] { P3.Up, P3.Up * -1, new P3(0.5f, 1, 0.2f).Unit, new P3(-0.3f, 0.6f, 0.8f).Unit, P3.Right, P3.Ahead })
            {
                var j = new Joints(body); j.Set(pose); j.All(out var at, out var turned);
                for (var away = -2f; away < 2; away += 0.01f)
                {
                    var two = whole.InTwo(pose, normal, away); if (two == null) continue; cuts++; var plane = away; Func<int, float> off = b => P3.Dot(at[b], normal) - plane; var what = normal + " at " + away.ToString("F2");
                    var best = BodyPiece.Beside(two, off, out var kept); Check(best >= 0 && two[kept].Has(Bones.Pelvis), what + ": nothing beside it"); var place = turned[best].Back * (normal * -off(best));
                    Check(two[kept].Holds(best, place) > 0 && two[1 - kept].Holds(best, place) == 0, what + ": " + Bones.Names[best] + " is on the other half");
                    if (Enumerable.Range(0, Bones.Count).Any(b => Bones.Limb(b) == 0 && off(b) > 0 != two[0].Has(b))) crossed++;
                }
            }
            Check(cuts > 500 && crossed > 50, "tried " + cuts + " cuts, " + crossed + " of them between a joint and its bone's middle");
        }

        static void PieceTwice()
        {
            var body = Person(); var doll = Doll(); var bone = Bones.LeftShoulder; var way = Way(body, bone); var whole = new BodyPiece(body); var once = whole.Off(bone, way, 0.25f); var j = new Joints(body); j.Set(Bending());
            Check(once[1].Off(bone, way, 0.25f) == null && once[1].Off(bone, way, 0.28f) == null && once[0].Off(bone, way, 0.25f) == null && once[0].Off(bone, way, 0.2f) == null, "what is gone can't come off"); Check(once[1].Off(Bones.LeftElbow, Way(body, Bones.LeftElbow), 0.1f) == null, "nor what hung on it");
            var again = once[1].Off(bone, way, 0.12f); Check(again != null, "further up"); Near(again[1].To(bone), again[0].From(bone), 1e-6, "both end at the same place"); Near(again[0].To(bone), once[1].To(bone), 1e-6, "the bit between two cuts"); Check(again[1].From(bone) == 0 && !again[0].Has(Bones.LeftElbow), "and nothing below it");
            // The first cut went well, and the second one failed: so the suit is a stump already, and only the rest of it has to go. Then both failed.
            var stump = Wound.Off(body, doll, bone, way, 0.25f)[1].Shape; P3 there = j.At(bone) + j.Turned(bone) * way * 0.12f, faces = j.Turned(bone) * way;
            foreach (var cut in new[] { once[1], whole })
            {
                var suit = cut == whole ? doll : stump; var at = Shown(j, suit, again[1], cut, Bones.Pelvis); var most = Enumerable.Range(0, at.Length).Where(i => Bones.Limb(suit.Skin.Bone[i * 4]) == 3).Max(i => P3.Dot(at[i] - there, faces)); Check(Math.Abs(most) < 0.012f, "the stump ends " + most * 100 + " cm beyond the second cut");
                at = Shown(j, suit, again[0], cut, bone); float low = at.Min(p => P3.Dot(p - there, faces)), high = at.Max(p => P3.Dot(p - there, faces)); Check(low > -0.012f && high > 0.115f && high < 0.142f, "the bit is 13 cm long: from " + low * 100 + " to " + high * 100);
            }
        }

        static void EndsByLevel()
        {
            Check(Ends.Level == Gore.Off, "nobody sees flesh before their own setting is read"); Check(Ends.Of(Gore.Reduced, false) == CutEnd.Burnt && Ends.Of(Gore.Off, false) == CutEnd.Cloth, "burnt cloth, and plain cloth");
            foreach (Gore level in Enum.GetValues(typeof(Gore)))
            {
                Check(Ends.Of(level, true) == CutEnd.Cap, level + ": a grey cap"); Check((Ends.Of(level, false) == CutEnd.Flesh) == (level == Gore.Full), level + ": flesh only at the full level"); Check(Ends.Holes(level) == (level != Gore.Off), level + ": holes");
            }
        }

        static void CutMisses()
        {
            var tube = Tube(SuitPart.Cloth, new[] { new P3(), new P3(0, 0.6f, 0) }, 0.15f, (p, s, i) => { }); var half = Slicer.Cut(tube.At, tube.Tri, P3.Up, 0.7f, new[] { 0 }); Check(!half[0].Cut && half[0].Skin.Count == 0 && half[1].Skin.Count == tube.Tri.Length && half[1].Cap.Count == 0, "a plane above it");
            Check(!Slicer.Hole(tube.At, tube.Tri, new P3(1, 0.3f, -1), P3.Ahead, 0.03f, null, new[] { 0 }).Cut, "a line beside it"); Check(Wound.InTwo(Person(), Doll(), Bending(), P3.Up, 5) == null && Wound.Hole(Person(), Doll(), Bones.Spine2, new P3(3, 0, -1), P3.Ahead, 0.03f) == null, "and a body");
            Check(Wound.Hole(Person(), Doll(), Bones.Spine2, new P3(0, 0, -1), P3.Ahead, 0) == null && Wound.InTwo(Person(), Doll(), Bending(), new P3(), 1) == null, "a hole without a width, a plane without a direction"); Check(Wound.InTwo(Person(), Doll(), Bending(), P3.Up, 1.2f, Enumerable.Repeat(true, Bones.All).ToArray()) == null, "one side without a bone: a graze");
        }

        static void CutLids()
        {
            var j = new Joints(Person()); j.Set(Person().Standing); new Bend(j).Skin(Doll(), out var at, out _); var half = Slicer.Cut(at, Doll().Tri, P3.Up, 0.6f, Doll().Parts.Select(p => p.First).ToArray()); var lids = Lumps(half[0]);
            Check(lids == 2, "two thighs, two lids: " + lids); half = Slicer.Cut(at, Doll().Tri, P3.Up, 1.15f, new[] { 0 }); lids = Lumps(half[1]); Check(lids == 3, "the trunk and two arms: " + lids);
        }
        static int Lumps(Half h) { var up = AllOf(h.CapAt.Count); Func<int, int> root = i => { while (up[i] != i) i = up[i]; return i; }; for (var t = 0; t < h.Cap.Count; t += 3) { up[root(h.Cap[t])] = root(h.Cap[t + 1]); up[root(h.Cap[t + 1])] = root(h.Cap[t + 2]); } return h.Cap.Select(root).Distinct().Count(); }

        static void OutlineFilled()
        {
            // A star, whose corners go in and out, in both directions.
            var x = new float[40]; var y = new float[40]; for (var i = 0; i < 40; i++) { var r = i % 2 == 0 ? 1f : 0.4f; x[i] = r * (float)Math.Cos(i * Math.PI / 20); y[i] = r * (float)Math.Sin(i * Math.PI / 20); } var area = 0.0; for (var i = 0; i < 40; i++) { var k = (i + 1) % 40; area += (x[i] * y[k] - x[k] * y[i]) / 2; }
            for (var way = 0; way < 2; way++) { var tri = Slicer.Fill(x, y); var sum = 0.0; Check(tri.Count == 38 * 3, "38 triangles for 40 corners"); for (var t = 0; t < tri.Count; t += 3) { int a = tri[t], b = tri[t + 1], c = tri[t + 2]; var one = ((x[b] - x[a]) * (y[c] - y[a]) - (y[b] - y[a]) * (x[c] - x[a])) / 2; Check(one > 0, "all the same way round"); sum += one; } Near(sum, area, 1e-4, "they fill it exactly"); Array.Reverse(x); Array.Reverse(y); }
        }

        // As at the armpit: on one side the cut is higher, and between the two the skin is parted lengthways.
        static void WallCloses()
        {
            var tube = Tube(SuitPart.Cloth, new[] { new P3(), new P3(0, 0.6f, 0) }, 0.07f, (p, k, i) => { }, 40); var side = tube.At.Select(p => p.Y - (p.X > 0.02f ? 0.31f : 0.45f)).ToArray();
            foreach (var with in new[] { true, false }) foreach (var h in Slicer.Cut(tube.At, tube.Tri, (float[])side.Clone(), P3.Up, 0.45f, null, new[] { 0 }, new[] { with ? Closing.Lining : Closing.None }))
                {
                    var lids = h.Lining < 0 ? h.Cap.Count : h.Lining; var open = new P3(); for (var t = 0; t < h.Skin.Count; t += 3) open += Area(h.At, h.Skin, t); for (var t = 0; t < lids; t += 3) open += Area(h.CapAt, h.Cap, t);   // closed skin: the areas, each with its direction, add up to nothing
                    if (with) Check(open.Length < 0.0008f, "nothing stands open: " + open); else Check(open.Length > 0.015f, "without the wall it does: " + open);
                    for (var t = 0; t < h.Cap.Count; t += 3) if (Area(h.CapAt, h.Cap, t).Length > 1e-6f) Check(P3.Dot(Area(h.CapAt, h.Cap, t).Unit, h.CapOut[h.Cap[t]]) > 0.5f, "it is lit from the side that one sees");
                    Check(with == h.Lining >= 0, "a lining only where a wall is"); if (!with) continue;
                    for (var t = lids; t < h.Cap.Count; t += 3) { var p = h.CapAt[h.Cap[t]]; p.Y = 0; Check(P3.Dot(h.CapOut[h.Cap[t]], p) < 0 && p.Length < 0.0695f, "the lining faces inwards, inside the skin"); }
                    Check(h.LiningOf.Count == h.Cap.Count - lids, "all of it lies under some skin"); for (var i = 0; i < h.LiningOf.Count; i++) Check((h.CapAt[h.CapAt.Count - h.LiningOf.Count + i] - h.At[h.LiningOf[i]]).Length < 0.0016f, "and each point under its own");
                    for (var t = 0; t < h.Skin.Count; t += 3) { var m = (h.At[h.Skin[t]] + h.At[h.Skin[t + 1]] + h.At[h.Skin[t + 2]]) * (1 / 3f); if (Math.Abs(m.X - 0.02f) < 0.005f && m.Y > 0.33f && m.Y < 0.43f) Check(Enumerable.Range(0, (h.Cap.Count - lids) / 3).Any(k => (h.CapAt[h.Cap[lids + k * 3]] - h.At[h.Skin[t]]).Length < 0.003f), "every bit of skin at such an edge has one"); }
                }
        }
        // Both rules are straight across each triangle, so each new point lies exactly where one of them changes, and where the other says yes.
        static void CutTwoRules()
        {
            var tube = Tube(SuitPart.Cloth, new[] { new P3(), new P3(0, 0.6f, 0) }, 0.07f, (p, k, i) => { }, 7); Func<P3, float> one = p => p.Y - 0.31f, two = p => p.X * 2 + p.Y * 0.7f - 0.25f; float[] side = tube.At.Select(one).ToArray(), also = tube.At.Select(two).ToArray();
            var half = Slicer.Cut(tube.At, tube.Tri, side, P3.Up, 0.31f, null, new[] { 0 }, null, also); int plane = 0, beside = 0;
            for (var h = 0; h < 2; h++) for (var i = 0; i < half[h].At.Count; i++)
                {
                    var p = half[h].At[i]; float a = one(p), b = two(p); if (half[h].From[i] == half[h].To[i]) { Check(h == 0 == (a > 0 && b > 0), "each point on its side: " + p); continue; }
                    Check(Math.Min(a, b) > -1e-4f && Math.Min(a, b) < 1e-4f, "parted where the first of the two says no: " + a + " and " + b); if (a < b) plane++; else beside++;
                }
            Check(plane > 6 && beside > 6, "some by each rule: " + plane + " and " + beside);
        }

        static P3 Area(IList<P3> at, IList<int> tri, int t) { return P3.Cross(at[tri[t + 1]] - at[tri[t]], at[tri[t + 2]] - at[tri[t]]) * 0.5f; }

        static void LidsApart()
        {
            // An edge that lies beside the plane doesn't take the lid with it, also when it comes first.
            var ring = new List<P3>(); for (var i = 0; i < 40; i++) foreach (var k in new[] { i, i + 1 }) ring.Add(new P3(0.05f * (float)Math.Cos(k * Math.PI / 20), i == 0 ? 0.33f : 0.3f, 0.05f * (float)Math.Sin(k * Math.PI / 20)));
            var lines = Slicer.Outlines(ring, new int[40], P3.Right, P3.Ahead, -0.3f); Check(lines.Count == 1 && lines[0].At.All(p => Math.Abs(p.Y - 0.3f) < 1e-4f), "the lid lies in the plane");
            // Two thighs with a millimetre between them.
            Func<float, BodyShape> thigh = x => Tube(SuitPart.Cloth, new[] { new P3(x, 0, 0), new P3(x, 0.6f, 0) }, 0.07f, (p, k, i) => { }, 40); var both = BodyShape.Join(new[] { thigh(-0.0705f), thigh(0.0705f) }); var side = both.At.Select(p => p.Y - 0.31f).ToArray();
            var one = Slicer.Cut(both.At, both.Tri, (float[])side.Clone(), P3.Up, 0.31f, null, new[] { 0 }); Check(Lumps(one[0]) == 1, "without limbs they run together: " + Lumps(one[0])); var two = Slicer.Cut(both.At, both.Tri, side, P3.Up, 0.31f, both.At.Select(p => p.X < 0 ? 1 : 2).ToArray(), new[] { 0 });
            foreach (var h in two)
            {
                Check(Lumps(h) == 2, "two limbs, two lids: " + Lumps(h)); for (var t = 0; t < h.Cap.Count; t += 3) Check(h.CapLid[h.Cap[t]] == h.CapLid[h.Cap[t + 1]] && h.CapLid[h.Cap[t]] == h.CapLid[h.Cap[t + 2]], "no triangle from one to the other");
                foreach (var limb in new[] { 1, 2 }) { double area = 0; for (var t = 0; t < h.Cap.Count; t += 3) if (h.CapLid[h.Cap[t]] == limb) area += P3.Cross(h.CapAt[h.Cap[t + 1]] - h.CapAt[h.Cap[t]], h.CapAt[h.Cap[t + 2]] - h.CapAt[h.Cap[t]]).Length / 2; Near(area, Math.PI * 0.0049, 0.0012, "each as large as its thigh"); }
                for (var i = 0; i < h.At.Count; i++) if (h.Lid[i] >= 0) Check(h.Lid[i] == (h.At[i].X < 0 ? 1 : 2), "the skin knows its lid");
            }
            // Neither gets some of the other, however near they are, and also when they press into each other.
            for (var gap = -16; gap <= 10; gap += 2)
            {
                ring.Clear(); foreach (var way in new[] { -1, 1 }) for (var i = 0; i < 40; i++) foreach (var k in new[] { i, i + 1 }) ring.Add(new P3(way * (0.07f + gap * 0.0005f) + 0.07f * (float)Math.Cos(k * Math.PI / 20), 0.3f, 0.07f * (float)Math.Sin(k * Math.PI / 20)));
                lines = Slicer.Outlines(ring, Enumerable.Range(0, 80).Select(i => 1 + i / 40).ToArray(), P3.Right, P3.Ahead, 0); Check(lines.Count == 2, gap / 2 + " mm between them: " + lines.Count + " lids");
                foreach (var line in lines) { double area = 0; for (var i = 0; i < line.At.Count; i++) { P3 a = line.At[i], b = line.At[(i + 1) % line.At.Count]; area += (a.X * b.Z - b.X * a.Z) / 2; } Near(Math.Abs(area), Math.PI * 0.0049, 0.0009, gap / 2 + " mm between them, lid " + line.Lid); }
            }
        }

        static void HoleThrough()
        {
            var tube = Tube(SuitPart.Cloth, new[] { new P3(), new P3(0, 0.6f, 0) }, 0.15f, (p, s, i) => { }, 60); var start = new P3(0.02f, 0.3f, -0.5f); var hole = Slicer.Hole(tube.At, tube.Tri, start, P3.Ahead, 0.04f, null, new[] { 0 }); Check(hole.Cut, "it was cut"); foreach (var i in hole.Skin) { var d = hole.At[i] - start; d.Z = 0; Check(d.Length > 0.036f, "nothing is left in it: " + d.Length); }
            Check(hole.CapAt.All(p => Math.Abs(p.Z) < 0.152f), "the lining ends at the skin"); Check(hole.CapAt.Min(p => p.Z) < -0.13f && hole.CapAt.Max(p => p.Z) > 0.13f, "and goes from front to back"); for (var t = 0; t < hole.Cap.Count; t += 3) { P3 a = hole.CapAt[hole.Cap[t]], f = P3.Cross(hole.CapAt[hole.Cap[t + 1]] - a, hole.CapAt[hole.Cap[t + 2]] - a), to = start - a; to.Z = 0; Check(P3.Dot(f, to) > 0, "it is seen from inside the hole"); }
            for (var i = 0; i < 20; i++) foreach (var ring in new[] { 0, hole.CapAt.Count - 20 }) Near(hole.CapAt[ring + i].Z, hole.CapAt[ring + (i + 1) % 20].Z, 0.015, "its rim runs along the skin, without folds"); for (var i = 0; i < hole.CapAt.Count; i++) { var to = start - hole.CapAt[i]; to.Z = 0; Close(hole.CapOut[i], to.Unit, 1e-3, "it faces the middle"); }
            var half = Slicer.Hole(tube.At, tube.Tri, new P3(0.02f, 0.3f, 0), P3.Ahead, 0.04f, null, new[] { 0 }); Check(half.Cut && half.Cap.Count == 0, "one that starts inside has no walls"); Check(half.Skin.Any(i => { var d = half.At[i] - start; return d.Z < 0.4f && Math.Abs(d.X) < 0.03f && Math.Abs(d.Y) < 0.03f; }), "and leaves the front whole");
        }

        // ---- Bodies

        static void HoleInPlate()
        {
            var plate = Sheet(SuitPart.Plate, new P3(-0.15f, 1.2f, 0.1f), P3.Right * 0.3f, P3.Up * 0.3f, 1, 1); var suit = BodyShape.Join(new[] { plate }); var body = Person(); var bone = Bones.Spine2; var from = new P3(0.03f, 1.33f, 0.5f) - body.SkinAt[bone]; var made = Wound.Hole(body, suit, bone, from, -P3.Ahead, 0.025f); Check(made != null, "two triangles of 30 cm, a hole of 5 cm"); var s = made.Shape; double area = 0;
            for (var t = 0; t < s.Parts[0].Count; t += 3) { P3 a = s.At[s.Tri[t]], b = s.At[s.Tri[t + 1]], c = s.At[s.Tri[t + 2]]; var f = P3.Cross(b - a, c - a); Check(f.Z > -1e-9f, "it still faces the same way"); area += f.Length / 2; var middle = (a + b + c) * (1 / 3f) - new P3(0.03f, 1.33f, 0.1f); Check(middle.Length > 0.021f, "nothing in the hole: " + middle.Length); }
            Near(area, 0.09 - Math.PI * 0.025 * 0.025, 0.0003, "all but the hole is there"); Check(s.Parts.Length == 1, "a single sheet has no walls"); AddsUp(s.Skin, "divided"); for (var i = 0; i < s.At.Length; i++) if (s.Piece[i] == 0) { Near(Follows(s.Skin, i, bone), 1, 1e-5, "it follows what it did"); Near(s.Uv[i * 2], (s.At[i].X + 0.15f) / 0.3f, 1e-4, "its picture"); Close(s.Out[i], P3.Ahead, 1e-4, "its outside"); }
        }

        static void HoleCracks()
        {
            // Two plates side by side. The hole is in the right one, close to the seam.
            Func<float, BodyShape> sheet = x => Sheet(SuitPart.Plate, new P3(x, 1.2f, 0.1f), P3.Right * 0.15f, P3.Up * 0.3f, 1, 1); var body = Person(); var hole = new P3(0.03f, 1.33f, 0.1f); var made = Wound.Hole(body, BodyShape.Join(new[] { sheet(-0.15f), sheet(0) }), Bones.Spine2, hole + P3.Ahead * 0.4f - body.SkinAt[Bones.Spine2], -P3.Ahead, 0.025f); Check(made != null, "a hole"); var s = made.Shape; var count = new Dictionary<string, int>(); var ends = new Dictionary<string, P3[]>();
            for (var t = 0; t < s.Tri.Length; t += 3) for (var k = 0; k < 3; k++) { P3 a = s.At[s.Tri[t + k]], b = s.At[s.Tri[t + (k + 1) % 3]]; long x = Slicer.Spot(a), y = Slicer.Spot(b); var key = Math.Min(x, y) + " " + Math.Max(x, y); count.TryGetValue(key, out var n); count[key] = n + 1; ends[key] = new[] { a, b }; }
            foreach (var e in ends) { P3 a = e.Value[0], b = e.Value[1]; Func<Func<P3, bool>, bool> on = where => where(a) && where(b); if (on(p => Math.Abs(p.X) > 0.1499f) || on(p => p.Y < 1.2001f) || on(p => p.Y > 1.4999f) || on(p => (p - hole).Length < 0.0256f)) continue; Check(count[e.Key] == 2, "a triangle on both sides of " + a + " " + b + ", not " + count[e.Key]); }
        }

        static void HoleStays()
        {
            var body = Person(); var shin = Wound.Hole(body, Doll(), Bones.LeftKnee, new P3(-0.6f, -0.17f, -0.04f), P3.Right, 0.025f); Check(shin != null, "from the side through the left shin"); for (var i = 0; i < shin.Same.Length; i++) Check(shin.Same[i] == (i != 2), "and not on through the right one: part " + i); var flesh = shin.Shape.Parts.Last(); var at = Enumerable.Range(flesh.First, flesh.Count).Select(t => shin.Shape.At[shin.Shape.Tri[t]].X).ToArray(); Check(flesh.Kind == SuitPart.Flesh && at.Max() - at.Min() < 0.15f && at.Max() < -0.05f, "the walls are as long as a shin is thick: " + at.Min() + " to " + at.Max());
            var chest = Wound.Hole(body, Doll(), Bones.Spine2, new P3(-1, 0.05f, 0), P3.Right, 0.025f); Check(chest != null && !chest.Same[0] && chest.Same[4] && chest.Same[5], "through the chest, and not through the arms that hang there at rest");
        }

        static void SkinBends()
        {
            var body = Person(); var doll = Doll(); var j = new Joints(body); j.Set(body.Standing); new Bend(j).Skin(doll, out var at, out var o); for (var i = 0; i < at.Length; i++) { Close(at[i], doll.At[i], 1e-4, "standing, the suit is as it rests"); if (doll.Out[i].Length > 0.5f) Close(o[i], doll.Out[i], 1e-3, "and faces the same way"); }
            j.Set(Bending()); var bend = new Bend(j); bend.Skin(doll, out at, out o); var hand = body.SkinAt[Bones.RightHand]; var near = AllOf(at.Length).OrderBy(i => (doll.At[i] - hand).Length).First(); Near((at[near] - j.At(Bones.RightHand)).Length, (doll.At[near] - hand).Length, 0.01, "the skin of the hand is at the hand");
            for (var i = 0; i < at.Length; i += 7) { var skin = new Skin(1); Array.Copy(doll.Skin.Bone, i * 4, skin.Bone, 0, 4); Array.Copy(doll.Skin.Weight, i * 4, skin.Weight, 0, 4); bend.Back(skin, 0, at[i], o[i], bend.Turned(skin, 0, P3.Right), out var rest, out _, out var way); if (skin.Weight[0] == doll.Skin.Weight[i * 4]) { Close(rest, doll.At[i], 1e-3, "and back to where it rests"); Close(way, P3.Right, 1e-3, "with its relief"); } }
            var both = new Skin(1); both.Bone[0] = 0; both.Bone[1] = 1; both.Weight[0] = both.Weight[1] = 0.5f; var flat = new BodyPose(); flat.Copy(body.Standing); flat.Turn[1] = Q4.About(P3.Ahead, 180); j.Set(flat); new Bend(j).Back(both, 0, new P3(0, 1, 0), P3.Ahead, P3.Right, out var where, out _, out _); Check(!float.IsNaN(where.X) && where.Length < 3 && both.Weight[0] == 1, "bones that cancel each other out: the stronger alone");
        }

        static void HoleAnyPose()
        {
            var body = Person(); var m = new BodyMotion(body); m.Step(new BodyFeel(), Looks(new P3(5, 6, 7), Looking(40, 120)), Bending());
            foreach (var bone in new[] { Bones.RightHip, Bones.RightElbow })
            {
                var joint = m.At(bone); var next = m.At(bone + 1); var aim = P3.Mix(joint, next, 0.5f); var way = P3.Cross(next - joint, m.Turned * P3.Right).Unit; Wound.Seen(m, bone, aim - way * 0.5f, way, out var from, out var along); Close(m.Turned * m.Joints.Turned(bone) * from + m.At(bone), aim - way * 0.5f, 1e-3, "the line in the world again");
                var made = Wound.Hole(body, Doll(), bone, from, along, 0.025f); Check(made != null, "it hits " + Bones.Names[bone]); var flesh = made.Shape.Parts.Last(); Check(flesh.Kind == SuitPart.Flesh && flesh.Material == -1, "with walls"); new Bend(m.Joints).Skin(made.Shape, out var at, out _);
                foreach (var t in Enumerable.Range(flesh.First, flesh.Count)) { var i = made.Shape.Tri[t]; Check(Follows(made.Shape.Skin, i, bone) > 0.95f, "they follow that bone"); var off = (m.Place + m.Turned * at[i] - aim).Across(way).Length; Check(off > 0.022f && off < 0.028f, "and lie around the line in the world: " + off); }
                var part = bone == Bones.RightHip ? 3 : 5; for (var i = 0; i < made.Same.Length; i++) Check(made.Same[i] == (i != part), "only that limb changes: part " + i); AddsUp(made.Shape.Skin, "weights");
            }
        }

        static void HalvesForget()
        {
            var body = Person(); var doll = Doll(); var j = new Joints(body); j.Set(Bending()); var bend = new Bend(j); bend.Skin(doll, out var was, out _); var normal = new P3(0.1f, 1, 0.1f).Unit; var away = P3.Dot(P3.Mix(j.At(Bones.Spine1), j.At(Bones.Spine2), 0.6f), normal); var made = Wound.InTwo(body, doll, Bending(), normal, away); var first = Wound.Sides(j, normal, away);
            Check(first[Bones.Head] && first[Bones.Spine2] && !first[Bones.Pelvis] && !first[Bones.LeftToe], "which bones go where");
            for (var h = 0; h < 2; h++)
            {
                var s = made[h].Shape; AddsUp(s.Skin, "half " + h); for (var k = 0; k < s.Skin.Bone.Length; k++) if (s.Skin.Weight[k] > 0) Check(first[s.Skin.Bone[k]] == (h == 0), "a half follows only its own bones, not " + Bones.Names[s.Skin.Bone[k]]);
                bend.Skin(s, out var at, out var o); var worst = 0f; for (var i = 0; i < at.Length; i++) { var side = (P3.Dot(at[i], normal) - away) * (h == 0 ? 1 : -1); worst = Math.Min(worst, side); Check(!float.IsNaN(s.At[i].X) && Math.Abs(s.Out[i].Length - 1) < 0.01f, "a sound point"); } Check(worst > -0.002f, "it stands where it was cut: " + worst);
                double before = 0; for (var i = 0; i < at.Length; i++) if (s.Piece[i] < doll.Pieces) before = Math.Max(before, was.Min(p => (p - at[i]).Length)); Check(before < 0.03, "and nothing of it has moved: " + before);
                foreach (var f in s.Parts.Where(p => p.Kind == SuitPart.Flesh)) for (var t = f.First; t < f.First + f.Count; t++) Near(P3.Dot(at[s.Tri[t]], normal), away, 0.002, "the lid lies in the cut");
                Stays(s);
            }
            int[] above = made[0].Shape.Lump, below = made[1].Shape.Lump; Check(above[Bones.Head] == above[Bones.Spine3] && above[Bones.Pelvis] == -1 && above[Bones.LeftHand] == -1, "what hangs together above"); Check(below[Bones.LeftToe] == below[Bones.Pelvis] && below[Bones.LeftHand] >= 0 && below[Bones.LeftHand] != below[Bones.Pelvis] && below[Bones.Head] == -1, "below, half an arm is a piece of its own");
            Wounded[] once = Wound.InTwo(body, doll, Bending(), P3.Up, 1.2f), twice = Wound.InTwo(body, doll, Bending(), P3.Up * 2, 2.4f); for (var h = 0; h < 2; h++) { Check(twice[h].Shape.At.Length == once[h].Shape.At.Length, "however long the plane's direction is"); Close(twice[h].Shape.At.Last(), once[h].Shape.At.Last(), 1e-4, "the same cut"); }
            // As it comes in a message, which knows nothing of the skin of the forearms.
            var told = first.Take(Bones.Count).ToArray(); var same = Wound.InTwo(body, doll, Bending(), normal, away, told); for (var h = 0; h < 2; h++) Check(same[h].Shape.At.Length == made[h].Shape.At.Length && same[h].Shape.Tri.SequenceEqual(made[h].Shape.Tri), "told which bones go where, it is the same cut");
            foreach (var up in new[] { true, false }) { told[Bones.LeftElbow] = up; told[Bones.RightElbow] = !up; var said = new BodyPiece(body).InTwo(Bending(), normal, away, told); Check(said[0].Has(Bones.LeftTwist) == up && said[0].Has(Bones.RightTwist) == !up && said[1].Has(Bones.LeftTwist) == !up, "the skin of a forearm goes with its bone"); }
        }

        // Skin of a limb follows that limb or the trunk, and never another limb.
        static void Stays(BodyShape s)
        {
            for (var p = 0; p < 6; p++) for (var t = s.Parts[p].First; t < s.Parts[p].First + s.Parts[p].Count; t++) for (var k = 0; k < 4; k++) { var o = s.Tri[t] * 4 + k; var limb = Bones.Limb(s.Skin.Bone[o]); Check(s.Skin.Weight[o] <= 0 || limb == 0 || limb == new[] { 0, 5, 1, 2, 3, 4 }[p], "skin of " + p + " on " + Bones.Names[s.Skin.Bone[o]]); }
            foreach (var f in s.Parts.Where(p => p.Kind == SuitPart.Flesh)) for (var t = f.First; t < f.First + f.Count; t += 3) { var on = Enumerable.Range(t, 3).Select(i => Bones.Limb(s.Skin.Bone[s.Tri[i] * 4])).Where(l => l != 0).Distinct().Count(); Check(on < 2, "a lid from one limb to another"); }
        }

        static void CutKeeps()
        {
            var body = Person(); var doll = Doll(); var j = new Joints(body); j.Set(body.Standing); var made = Wound.InTwo(body, doll, body.Standing, P3.Up, 0.6f); Check(made[0].Same[0] && made[0].Same[1] && !made[0].Same[2] && !made[0].Same[3], "above: trunk and helmet are as before, the legs aren't"); Check(!made[1].Same[0], "below there is no trunk");
            Check(made[1].Shape.Whole(made[1].Same).All(m => m.Kind == SuitPart.Pads || m.Kind == SuitPart.Flesh), "and no mesh for one"); var fresh = made[0].Shape.Whole(made[0].Same); Check(fresh.Count == 3 && fresh.All(m => m.Part >= 2), "three new meshes: two legs and the lids, not " + fresh.Count);
            foreach (var m in made) Stays(m.Shape); PartMesh was = doll.Take(0, null), now = made[0].Shape.Take(0, null); Check(was.At.Length == now.At.Length && was.Tri.SequenceEqual(now.Tri), "what is the same has the same points"); for (var i = 0; i < was.At.Length; i++) Close(now.At[i], was.At[i], 0, "in the same places");
            Check(made[1].Shape.Lump[Bones.LeftKnee] != made[1].Shape.Lump[Bones.RightKnee] && made[0].Shape.Lump[Bones.LeftHip] == made[0].Shape.Lump[Bones.RightHip], "two shins are two pieces");
        }

        static void CutAgain()
        {
            var body = Person(); var one = Wound.Hole(body, Doll(), Bones.Spine2, new P3(0, 0.05f, 0.5f), -P3.Ahead, 0.03f); Check(one != null, "a hole"); var two = Wound.Hole(body, one.Shape, Bones.Spine2, new P3(0.05f, 0.02f, 0.5f), -P3.Ahead, 0.03f); Check(two != null && two.Shape.Parts.Count(p => p.Kind == SuitPart.Flesh) == 2, "a second one, through the edge of the first"); Check(two.Same.Length == one.Shape.Parts.Length && !two.Same[0] && two.Same[1], "only the trunk again");
            var halves = Wound.InTwo(body, two.Shape, Bending(), P3.Up, 1.2f); Check(halves != null, "and then in two"); foreach (var h in halves) { AddsUp(h.Shape.Skin, "after three cuts"); Check(h.Shape.Tri.All(i => i >= 0 && i < h.Shape.At.Length) && h.Shape.Tri.Length > 300, "sound triangles"); OwnView.Take(h.Shape, body.Eyes, out var seen, out _); Check(seen.All(m => m.Tri.Length > 0), "and it can be seen from inside"); }
        }

        // The doll with hands, a palm and fingers as one, and with boots that go on past the toes' joint. Parts 6 to 9, the left one first.
        static BodyShape sHanded;
        static BodyShape Handed()
        {
            if (sHanded != null) return sHanded;
            var at = Person().SkinAt; Func<int, BodyShape> hand = h => { var b = new[] { h, h + 4, h + 6 }; return Tube(SuitPart.Gloves, b.Select(k => at[k]).ToArray(), 0.035f, Along(at, b)); };
            Func<int, BodyShape> boot = b => Tube(SuitPart.Pads, new[] { at[b], at[b] + P3.Ahead * 0.1f }, 0.04f, (p, k, i) => { k.Bone[i * 4] = b; k.Weight[i * 4] = 1; });
            return sHanded = BodyShape.Join(new[] { Doll(), hand(Bones.LeftHand), hand(Bones.RightHand), boot(Bones.LeftToe), boot(Bones.RightToe) });
        }

        // Straight across a bone, this far along it.
        static Wounded[] Straight(BodyShape suit, int bone, float along) { return Straight(suit, bone, along, out _); }
        static Wounded[] Straight(BodyShape suit, int bone, float along, out float away)
        {
            var body = Person(); var way = (body.SkinTurned[bone].Back * (body.SkinAt[bone == Bones.LeftHand || bone == Bones.RightHand ? bone + 4 : bone + 1] - body.SkinAt[bone])).Unit; var b = bone; var normal = way;
            Check(Wound.Across(body, Handed(), ref b, way * along, ref normal, out away), "a limb: " + Bones.Names[bone]); return Wound.Off(body, suit, b, normal, away);
        }

        // The newest lid of a piece covers what its skin goes around, and nothing else. Looked at every 3 mm in the plane of the lid: skins that lie in each other, as a
        // glove in a sleeve, count once. A lid is drawn on a grid of 5 mm, so along the edge it is off by a little: up to 2 mm on average,
        // and 2.5 where the doll's thick leg folds into itself at the ankle. With a fifth of the lid missing it is 23.
        static double sOff;
        static double Closed(BodyShape s, string what)
        {
            var end = s.Parts.Last(); var n = new P3(); for (var t = end.First; t < end.First + end.Count; t += 3) n += P3.Cross(s.At[s.Tri[t + 1]] - s.At[s.Tri[t]], s.At[s.Tri[t + 2]] - s.At[s.Tri[t]]); n = n.Unit;
            var from = s.At[s.Tri[end.First]]; P3 u = P3.Cross(Math.Abs(n.Y) < 0.9f ? P3.Up : P3.Right, n).Unit, v = P3.Cross(n, u); var rim = new List<float[]>(); var lid = new List<float[]>(); var round = 0.0;
            for (var t = 0; t < s.Tri.Length; t += 3)
            {
                var d = new P3[3]; var there = new bool[3]; for (var k = 0; k < 3; k++) { d[k] = s.At[s.Tri[t + k]] - from; there[k] = Math.Abs(P3.Dot(d[k], n)) < 3e-4f; }
                if (t >= end.First && t < end.First + end.Count) { Check(there.All(k => k), what + ": the lid is flat"); lid.Add(d.SelectMany(q => new[] { P3.Dot(q, u), P3.Dot(q, v) }).ToArray()); continue; }
                for (var k = 0; k < 3; k++) if (there[k] && there[(k + 1) % 3] && !there[(k + 2) % 3]) { P3 a = d[k], b = d[(k + 1) % 3]; rim.Add(new[] { P3.Dot(a, u), P3.Dot(a, v), P3.Dot(b, u), P3.Dot(b, v) }); round += (b - a).Length; }
            }
            Check(rim.Count > 5 && lid.Count > 0, what + ": it has a rim and a lid"); const float step = 0.003f; int open = 0, over = 0; var all = rim.Concat(lid).ToArray();
            float x0 = all.Min(e => e.Where((_, i) => i % 2 == 0).Min()), x1 = all.Max(e => e.Where((_, i) => i % 2 == 0).Max()), y0 = all.Min(e => e.Where((_, i) => i % 2 == 1).Min()), y1 = all.Max(e => e.Where((_, i) => i % 2 == 1).Max());
            for (var y = y0; y <= y1; y += step) for (var x = x0; x <= x1; x += step)
                {
                    var times = 0; foreach (var e in rim) if ((e[1] <= y) != (e[3] <= y) && e[0] + (e[2] - e[0]) * (y - e[1]) / (e[3] - e[1]) > x) times += e[1] <= y ? 1 : -1;
                    var covered = lid.Any(e => { var turns = 0; for (var k = 0; k < 6; k += 2) { int q = (k + 2) % 6; turns += (e[q] - e[k]) * (y - e[k + 1]) - (e[q + 1] - e[k + 1]) * (x - e[k]) >= 0 ? 1 : -1; } return Math.Abs(turns) == 3; });
                    if (times != 0 && !covered) open++; if (times == 0 && covered) over++;
                }
            var off = (open + over) * step * step / round; sOff = Math.Max(sOff, off); Check(off < 0.003, what + " is closed: " + (open * step * step * 1e4).ToString("F1") + " cm2 stand open, " + (over * step * step * 1e4).ToString("F1") + " stick out, around it are " + (round * 100).ToString("F0") + " cm");
            return Volume(s.At, s.Tri, new P3(0, 1, 0));
        }

        static void OffAnywhere()
        {
            var body = Person(); var suit = Handed(); var whole = Volume(suit.At, suit.Tri, new P3(0, 1, 0));
            var bad = Straight(suit, Bones.LeftElbow, 0.1f)[0].Shape; bad.Parts.Last().Count = bad.Parts.Last().Count / 15 * 12; var seen = false; try { Closed(bad, ""); } catch (Exception) { seen = true; } Check(seen, "a lid with a piece missing is noticed"); sOff = 0;
            foreach (var cut in new[] { new[] { Bones.LeftShoulder, 9 }, new[] { Bones.RightShoulder, 20 }, new[] { Bones.RightShoulder, 31 }, new[] { Bones.LeftElbow, 2 }, new[] { Bones.RightElbow, 15 }, new[] { Bones.RightHand, 3 }, new[] { Bones.LeftHip, 11 }, new[] { Bones.RightHip, 30 }, new[] { Bones.LeftKnee, 1 }, new[] { Bones.RightKnee, 20 }, new[] { Bones.LeftFoot, 6 } })
            {
                var bone = cut[0]; var what = Bones.Names[bone] + " at " + cut[1] + " cm"; var two = Straight(suit, bone, cut[1] / 100f, out var away); Check(two != null && two.Length == 2, what + ": two pieces"); BodyShape off = two[0].Shape, rest = two[1].Shape;
                Check(off.Has(bone) && rest.Has(bone), what + ": the bone is in both"); for (var b = 0; b < Bones.Count; b++) { if (b == bone) continue; var b1 = b; while (b1 >= 0 && b1 != bone) b1 = Bones.Up[b1]; Check(off.Has(b) == (b1 == bone) && rest.Has(b) == (b1 != bone), what + ": who has " + Bones.Names[b]); }
                foreach (var one in new[] { off, rest })
                {
                    AddsUp(one.Skin, what); Check(one.Lump.Where(l => l >= 0).Distinct().Count() == 1, what + ": it hangs together"); Check(one.Parts.Last().Kind == SuitPart.Flesh && one.Parts.Last().Wound == ShapePart.Never, what + ": a lid that no kit closes yet");
                    foreach (var i in one.Tri) for (var k = 0; k < 4; k++) Check(one.Skin.Weight[i * 4 + k] <= 0 || one.Has(one.Skin.Bone[i * 4 + k]), what + ": skin on its own bones");
                }
                double a = Closed(off, what + ", what comes off"), r = Closed(rest, what + ", the rest"); Check(a > 0.00005 && a < 0.015, what + ": as large as a piece of a limb: " + a); Near(a + r, whole, 0.0006, what + ": together they are the whole");
                // The trunk and the other limbs keep their meshes, and nothing of them comes along.
                for (var p = 0; p < 6; p++) if (p != Bones.Limb(bone) + 1) Check(two[1].Same[p] && off.Parts[p].Count == 0, what + ": part " + p + " isn't touched");
                foreach (var one in new[] { off, rest }) { var end = one.Parts.Last(); for (var t = end.First; t < end.First + end.Count; t++) Near(P3.Dot(one.At[one.Tri[t]] - body.SkinAt[bone], body.SkinTurned[bone] * Way(body, bone)), away, 0.001, what + ": the lid lies in the cut"); }
                P3 at; Check(Wound.Stump(body, bone, Way(body, bone), away, out at), what + ": there is a stump"); var lid = rest.Parts.Last(); at = body.SkinAt[bone] + body.SkinTurned[bone] * at; Check(Enumerable.Range(lid.First, lid.Count).All(t => (rest.At[rest.Tri[t]] - at).Length < 0.13f), what + ": in the middle of the lid");
            }
        }
        static P3 Way(Skeleton body, int bone) { return (body.SkinTurned[bone].Back * (body.SkinAt[bone == Bones.LeftHand || bone == Bones.RightHand ? bone + 4 : bone + 1] - body.SkinAt[bone])).Unit; }

        static void OffDeadly()
        {
            var body = Person(); Func<int, float, bool> limb = (bone, along) => { var n = Way(body, bone); return Wound.Across(body, Handed(), ref bone, n * along, ref n, out _); };
            foreach (var b in new[] { Bones.LeftShoulder, Bones.RightShoulder }) Check(!limb(b, 0.07f) && limb(b, 0.09f), "8 cm from the shoulder"); foreach (var b in new[] { Bones.LeftHip, Bones.RightHip }) Check(!limb(b, 0.09f) && limb(b, 0.11f), "10 cm from the hip");
            foreach (var b in new[] { Bones.Pelvis, Bones.Spine2, Bones.Neck1, Bones.Head, Bones.LeftCollar, Bones.RightCollar }) { var bone = b; var n = P3.Up; Check(!Wound.Across(body, Handed(), ref bone, new P3(0, 0.1f, 0), ref n, out _), "no limb: " + Bones.Names[b]); Check(Wound.Off(body, Handed(), b, P3.Up, 0.1f) == null, "and nothing comes off"); }
            // What nobody would send.
            var up = Way(body, Bones.LeftElbow); foreach (var n in new[] { new P3(), new P3(float.NaN, 0, 0), P3.Cross(up, P3.Up).Unit, Q4.About(P3.Cross(up, P3.Up).Unit, 60) * up, -up }) Check(Wound.Off(body, Handed(), Bones.LeftElbow, n, 0.1f) == null, "no plane across it: " + n);
            foreach (var b in new[] { -1, 99, Bones.All, Bones.LeftTwist, Bones.LeftToe, Bones.LeftHand + 2, Bones.Head, Bones.Pelvis, Bones.LeftCollar }) Check(!Wound.Stump(body, b, up, 0.1f, out _), "no stump there: " + b);
            foreach (var away in new[] { float.NaN, -0.5f, 0.6f, float.PositiveInfinity }) Check(Wound.Off(body, Handed(), Bones.LeftElbow, up, away) == null, "beside the bone: " + away); foreach (var b in new[] { -1, 99, Bones.LeftTwist, Bones.LeftToe, Bones.LeftHand + 2 }) Check(Wound.Off(body, Handed(), b, up, 0.1f) == null, "no bone for it: " + b);
            Check(Wound.Off(body, Handed(), Bones.LeftShoulder, Way(body, Bones.LeftShoulder), 0.05f) == null, "too near to the shoulder, whoever says so");
        }

        static void OffAcross()
        {
            var body = Person();
            foreach (var hit in new[] { Bones.LeftShoulder, Bones.RightElbow, Bones.LeftHand, Bones.RightHip, Bones.LeftKnee, Bones.RightFoot, Bones.LeftToe, Bones.RightHand + 5, Bones.RightTwist })
                foreach (var way in new[] { P3.Right, P3.Up, P3.Ahead, new P3(1, 1, 0).Unit, new P3(-1, 0.3f, 1).Unit, new P3(0.2f, -1, 0.3f).Unit })
                    foreach (var along in new[] { 0.02f, 0.13f, 0.28f })
                    {
                        var seen = Bones.Worked(hit); var bone = hit; var normal = body.SkinTurned[seen].Back * way; var axis = seen == Bones.LeftToe ? P3.Ahead : Way(body, seen); var what = Bones.Names[hit] + " " + way + " at " + along;
                        if (!Wound.Across(body, Handed(), ref bone, axis * along, ref normal, out var away)) { Check(seen == Bones.LeftShoulder || seen == Bones.RightHip, what + ": only at the top it is deadly"); continue; }
                        Check(bone < Bones.Count && !Bones.IsFinger(bone) && bone != Bones.LeftToe, what + ": a bone that can be cut"); Near(normal.Length, 1, 1e-4, what + ": one metre long"); Check(P3.Dot(normal, Way(body, bone)) > 0.7f, what + ": not steeper than 45 degrees, and it points outward");
                        var two = Wound.Off(body, Handed(), bone, normal, away); Check(two != null, what + ": it comes off"); Closed(two[0].Shape, what + ", what comes off"); Closed(two[1].Shape, what + ", the rest");
                        InPlane(two, body, bone, normal, away, what);
                        // And no toe or finger stays behind, nor does a piece of the shin come along with a foot.
                        if (bone == Bones.LeftKnee || bone == Bones.RightKnee) Check(two[1].Shape.Parts[bone == Bones.LeftKnee ? 8 : 9].Count == 0, what + ": the whole boot comes off");
                        // A second time it is as it was.
                        var again = bone; var same = normal; Check(Wound.Across(body, Handed(), ref again, normal * away, ref same, out var where) && again == bone, what + ": still a limb"); Near(P3.Dot(same, normal), 1, 1e-4, what + ": the same way");
                    }
            Console.WriteLine("     the lids' edges are off by up to " + (sOff * 1000).ToString("F1") + " mm on average");
            // A plane that isn't too steep stays exactly as the saw went.
            var b2 = Bones.RightElbow; var given = Q4.About(P3.Cross(Way(body, b2), P3.Ahead).Unit, 30) * Way(body, b2); var n2 = given; Check(Wound.Across(body, Handed(), ref b2, Way(body, b2) * 0.1f, ref n2, out var a2), "slanted by 30"); Close(n2, given, 1e-4, "as it came"); Near(a2, P3.Dot(given, Way(body, b2)) * 0.1f, 1e-4, "through the same place");
        }

        // The saw comes straight at the foot from the front, across its middle. The plane leans against the shin, and went through its skin 20 cm further up: a strip
        // of it came off with the foot, and the edge up there stayed open.
        static void OffFoot()
        {
            var body = Person();
            foreach (var foot in new[] { Bones.LeftFoot, Bones.RightFoot }) foreach (var way in new[] { P3.Ahead, new P3(-1, 0.3f, 1).Unit, new P3(1, 0.3f, 1).Unit })
                {
                    var bone = foot; var normal = body.SkinTurned[bone].Back * way; Check(Wound.Across(body, Handed(), ref bone, Way(body, bone) * 0.13f, ref normal, out var away) && bone == foot, "through the foot"); var two = Wound.Off(body, Handed(), bone, normal, away);
                    var top = two[0].Shape.Tri.Max(i => two[0].Shape.At[i].Y) - body.SkinAt[foot].Y; Check(top < 0.1f, Bones.Names[foot] + " " + way + ": nothing of the shin comes along, but it reaches " + top + " m above the ankle");
                    InPlane(two, body, bone, normal, away, Bones.Names[foot] + " " + way);
                }
        }
        // Every place where the skin is new lies in the plane: nothing is parted beside it, where no lid would be.
        static HashSet<long> sWhole;
        static void InPlane(Wounded[] two, Skeleton body, int bone, P3 normal, float away, string what)
        {
            sWhole = sWhole ?? new HashSet<long>(Handed().At.Select(Slicer.Spot)); var across = body.SkinTurned[bone] * normal;
            foreach (var one in two) foreach (var i in one.Shape.Tri) { var q = one.Shape.At[i]; if (!sWhole.Contains(Slicer.Spot(q))) Near(P3.Dot(q - body.SkinAt[bone], across), away, 0.001, what + ": parted in the plane, not at " + q); }
        }

        static void OffAnyPose()
        {
            var body = Person(); var m = new BodyMotion(body); m.Step(new BodyFeel(), Looks(new P3(5, 6, 7), Looking(40, 120)), Bending());
            foreach (var hit in new[] { Bones.RightElbow, Bones.LeftHip, Bones.RightKnee })
            {
                P3 joint = m.At(hit), next = m.At(hit + 1), aim = P3.Mix(joint, next, 0.5f), way = ((next - joint).Unit + (m.Turned * P3.Ahead).Across((next - joint).Unit) * 0.4f).Unit;
                Wound.Seen(m, hit, aim, way, out var reached, out var normal); var bone = hit; Check(Wound.Across(body, Handed(), ref bone, reached, ref normal, out var away) && bone == hit, "a limb"); var two = Wound.Off(body, Handed(), bone, normal, away); Check(two != null, "it comes off");
                foreach (var one in two)
                {
                    new Bend(m.Joints).Skin(one.Shape, out var at, out _); var lid = one.Shape.Parts.Last();
                    foreach (var t in Enumerable.Range(lid.First, lid.Count)) { var off = P3.Dot(m.Place + m.Turned * at[one.Shape.Tri[t]] - aim, way); Near(off, 0, 0.012, Bones.Names[hit] + ": the lid lies in the saw's plane"); }
                }
                // What isn't cut stays where it was: nothing jumps in the picture.
                new Bend(m.Joints).Skin(Handed(), out var before, out _); new Bend(m.Joints).Skin(two[1].Shape, out var after, out _); var spots = new HashSet<long>(before.Select(Slicer.Spot)); var lost = 0; var cloth = two[1].Shape.Parts.Last().First;
                for (var t = 0; t < cloth; t++) if (!spots.Contains(Slicer.Spot(after[two[1].Shape.Tri[t]]))) lost++; Check(lost < cloth * 0.03, Bones.Names[hit] + ": the skin stays in place, but for the edge: " + lost + " of " + cloth);
            }
        }

        // As if the right boot reached up to the knee and hid the leg in it. Then the foot comes off with it.
        static void PadGone()
        {
            var suit = BodyShape.Join(new[] { Handed() }); int leg = Bones.Limb(Bones.RightKnee) + 1, boot = 9; var pad = suit.Piece[suit.Tri[suit.Parts[boot].First]]; var p = suit.Parts[leg]; Check(suit.Parts[boot].Count > 0 && p.Kind == SuitPart.Pads, "a leg and a boot");
            for (var t = p.First; t < p.First + p.Count; t++) if (suit.At[suit.Tri[t]].Y < 0.42f) suit.Under[suit.Tri[t]] = pad; Func<BodyShape, int> hidden = s => Enumerable.Range(0, s.Tri.Length / 3).Count(t => s.Hidden(t * 3, null)); Check(hidden(suit) > 300, "hidden at first");
            var two = Straight(suit, Bones.RightKnee, 0.3f); Check(hidden(two[1].Shape) == 0 && !two[1].Same[leg], "nothing covers the stump any more: " + hidden(two[1].Shape)); Check(hidden(two[0].Shape) > 50, "the boot still hides the foot: " + hidden(two[0].Shape));
            var other = Straight(suit, Bones.LeftKnee, 0.3f); Check(hidden(other[1].Shape) == hidden(suit), "the other leg's boot is where it was");
        }

        // One cloth from the chest to the hand. On the side of the ribs it goes on following the trunk down to 20 cm from the shoulder, on the outside only to 5.
        static BodyShape Sewn()
        {
            var at = Person().SkinAt; P3 top = at[Bones.RightShoulder], way = (at[Bones.RightElbow] - top).Unit, ribs = (P3.Right * -1).Across(way).Unit; var s = Tube(SuitPart.Cloth, new[] { at[Bones.Spine3], top, at[Bones.RightElbow], at[Bones.RightHand] }, 0.06f, Along(at, Bones.RightShoulder, Bones.RightElbow, Bones.RightHand));
            for (var i = 0; i < s.At.Length; i++)
            {
                var d = s.At[i] - top; var arm = 0.5f + (P3.Dot(d, way) - 0.125f - P3.Dot(d, ribs) * 1.25f) / 0.1f; if (arm >= 1) continue; arm = Math.Max(0, arm); var more = arm > 0.5f ? 0 : 1;   // the strongest comes first
                for (var k = 0; k < 4; k++) s.Skin.Weight[i * 4 + k] = 0; s.Skin.Bone[i * 4 + more] = Bones.RightShoulder; s.Skin.Weight[i * 4 + more] = arm; s.Skin.Bone[i * 4 + 1 - more] = Bones.Spine3; s.Skin.Weight[i * 4 + 1 - more] = 1 - arm;
            }
            return BodyShape.Join(new[] { s });
        }

        static void OffArmpit()
        {
            P3 top = Person().SkinAt[Bones.RightShoulder], way = (Person().SkinAt[Bones.RightElbow] - top).Unit;
            Action<BodyShape, string, float, float> whole = (s, what, cut, older) =>
            {
                Func<int, bool> inner = t => s.Under[s.Tri[t]] == BodyShape.Inner; var open = new P3(); var cloth = new List<P3>(); var lining = 0; Func<int, P3> middle = t => (s.At[s.Tri[t]] + s.At[s.Tri[t + 1]] + s.At[s.Tri[t + 2]]) * (1 / 3f);
                for (var t = 0; t < s.Tri.Length; t += 3) if (inner(t)) lining++; else open += Area(s.At, s.Tri, t); Check(open.Length < 0.001f, what + ": nothing stands open: " + open); Check(lining > 5, what + ": it has a lining: " + lining);
                foreach (var p in s.Parts) for (var t = p.First; p.Kind == SuitPart.Cloth && t < p.First + p.Count; t += 3) cloth.Add(middle(t));
                foreach (var p in s.Parts) for (var t = p.First; p.Kind == SuitPart.Flesh && t < p.First + p.Count; t += 3) { var m = middle(t); if (inner(t)) Check(cloth.All(q => (q - m).Length > 0.001f), what + ": no flesh lies on the cloth, at " + m); }
                // Nor two sheets of flesh on each other, whichever way they face: a second wall at an old edge, or a second lining. Added up, areas that face each other hide that.
                var flesh = new List<int>(); foreach (var p in s.Parts) for (var t = p.First; p.Kind == SuitPart.Flesh && t < p.First + p.Count; t += 3) if (Area(s.At, s.Tri, t).Length > 1e-6f) flesh.Add(t);
                foreach (var t in flesh)
                {
                    var m = middle(t); var facing = Area(s.At, s.Tri, t).Unit; var along = P3.Dot(m - top, way);
                    if (!inner(t) && Math.Abs(P3.Dot(facing, way)) > 0.999f) Check(Math.Abs(along - cut) < 5e-4f || Math.Abs(along - older) < 5e-4f, what + ": the lid lies where the saw went, not at " + along);   // more than half of the edges lie beside it here
                    foreach (var o in flesh)
                    {
                        if (o == t) continue; P3 a = s.At[s.Tri[o]], b = s.At[s.Tri[o + 1]], q = s.At[s.Tri[o + 2]], n = P3.Cross(b - a, q - a).Unit; if (Math.Abs(P3.Dot(facing, n)) < 0.99f || Math.Abs(P3.Dot(m - a, n)) > 1e-4f) continue;
                        Check(P3.Dot(P3.Cross(b - a, m - a), n) < 0 || P3.Dot(P3.Cross(q - b, m - b), n) < 0 || P3.Dot(P3.Cross(a - q, m - q), n) < 0, what + ": no flesh lies on other flesh, at " + m);
                    }
                }
            };
            var one = Straight(Sewn(), Bones.RightShoulder, 0.14f); Check(one != null, "it comes off"); whole(one[0].Shape, "the arm", 0.14f, 0.14f); whole(one[1].Shape, "the stump", 0.14f, 0.14f);
            var stump = one[1].Shape; var hidden = new HashSet<long>(); for (var i = 0; i < stump.At.Length; i++) if (stump.Under[i] == BodyShape.Inner) hidden.Add(Slicer.Spot(stump.At[i]));
            OwnView.Take(stump, Person().Eyes, out var seen, out var cast); Check(seen.Count > 0 && seen.Concat(cast).All(m => m.At.All(p => !hidden.Contains(Slicer.Spot(p)))), "one doesn't see one's own lining");
            Check(Straight(stump, Bones.RightShoulder, 0.17f) == null, "further down there is no arm any more, only the edge of the cut");
            var two = Straight(stump, Bones.RightShoulder, 0.1f); Check(two != null, "and once more, further up"); whole(two[0].Shape, "the piece between", 0.1f, 0.14f); whole(two[1].Shape, "the shorter stump", 0.1f, 0.14f);
            var again = Straight(one[0].Shape, Bones.RightShoulder, 0.2f); Check(again != null, "the loose arm as well"); whole(again[1].Shape, "its short piece", 0.2f, 0.14f);
        }

        static void OffAgain()
        {
            var body = Person(); var shot = Wound.Hole(body, Handed(), Bones.RightElbow, Way(body, Bones.RightElbow) * 0.1f + P3.Cross(Way(body, Bones.RightElbow), P3.Ahead).Unit * 0.5f, -P3.Cross(Way(body, Bones.RightElbow), P3.Ahead).Unit, 0.02f); Check(shot != null, "a hole in the forearm"); shot.Shape.Parts.Last().Wound = 1;
            var one = Straight(shot.Shape, Bones.RightElbow, 0.04f); Check(one != null, "the forearm comes off"); Check(one[0].Shape.Parts.Any(p => p.Wound == 1 && p.Count > 0) && !one[1].Shape.Parts.Any(p => p.Wound == 1 && p.Count > 0), "and the hole goes with it"); one[1].Shape.Parts.Last().Wound = 2;
            Check(Straight(one[1].Shape, Bones.RightHand, 0.02f) == null, "there is no hand any more"); Check(Straight(one[1].Shape, Bones.RightElbow, 0.15f) == null, "nor a forearm at that place");
            var two = Straight(one[1].Shape, Bones.RightShoulder, 0.15f); Check(two != null, "further up"); Check(two[0].Shape.Parts.Count(p => p.Kind == SuitPart.Flesh && p.Count > 0) == 2 && two[0].Shape.Parts.Any(p => p.Wound == 2 && p.Count > 0), "a piece with an end on both sides, one of them old"); Closed(two[0].Shape, "the piece between");
            var legs = Straight(two[1].Shape, Bones.LeftHip, 0.2f); legs = legs == null ? null : Straight(legs[1].Shape, Bones.RightKnee, 0.1f); Check(legs != null, "both legs too"); OwnView.Take(legs[1].Shape, body.Eyes, out var seen, out _); Check(seen.Count > 0 && seen.All(m => m.Tri.Length > 0), "and it can be seen from inside"); AddsUp(legs[1].Shape.Skin, "after five wounds");
            var dead = Wound.InTwo(body, legs[1].Shape, Bending(), P3.Up, 1.2f); Check(dead != null, "and then the saw goes through the trunk"); var loose = Straight(one[0].Shape, Bones.RightElbow, 0.16f); Check(loose != null, "what came off can be cut as well"); Closed(loose[0].Shape, "its half");
        }

        // Both thighs are equally near to the lost pelvis, and each point has a little of the other one too.
        static void OwnThigh()
        {
            var cloth = Sheet(SuitPart.Cloth, new P3(-0.2f, 0.51f, 0.12f), P3.Right * 0.4f, P3.Up * 0.6f, 20, 30); cloth.Skin = new Skin(cloth.At.Length);
            for (var i = 0; i < cloth.At.Length; i++) { var left = cloth.At[i].X < 0; Two(cloth.Skin, i, Bones.Pelvis, 0.6f, left ? Bones.LeftHip : Bones.RightHip); cloth.Skin.Weight[i * 4 + 1] = 0.3f; cloth.Skin.Bone[i * 4 + 2] = left ? Bones.RightHip : Bones.LeftHip; cloth.Skin.Weight[i * 4 + 2] = 0.1f; }
            var made = Wound.InTwo(Person(), BodyShape.Join(new[] { cloth }), Person().Standing, P3.Up, 0.9f); Check(made != null, "a cut just below the middle of the pelvis"); var legs = made[1].Shape; AddsUp(legs.Skin, "the legs"); Check(!legs.Has(Bones.Pelvis) && legs.Has(Bones.LeftHip) && legs.Has(Bones.RightHip), "they have no pelvis");
            var part = legs.Parts.Single(p => p.Kind == SuitPart.Cloth); var seen = new int[2];
            for (var t = part.First; t < part.First + part.Count; t++) { var i = legs.Tri[t]; var x = legs.At[i].X; if (Math.Abs(x) < 0.03f) continue; seen[x < 0 ? 0 : 1]++; Near(Follows(legs.Skin, i, x < 0 ? Bones.LeftHip : Bones.RightHip), 1, 1e-4, "it follows its own thigh alone, at " + legs.At[i]); }
            Check(seen[0] > 100 && seen[1] > 100, "both sides were seen: " + seen[0] + ", " + seen[1]);
        }

        static void LimbsOff()
        {
            var body = Person(); var all = Wound.Torn(body, Doll(), Wound.Tears); Check(all != null && all.Count == 11, "ten joints, eleven pieces, not " + (all == null ? 0 : all.Count)); Check(all[0].Shape.Has(Bones.Pelvis), "the first has the pelvis"); for (var b = 0; b < Bones.All; b++) Check(all.Count(p => p.Shape.Has(b)) == 1, "each bone is in one of them: " + Bones.Names[b]);
            foreach (var one in all) { AddsUp(one.Shape.Skin, "weights"); Stays(one.Shape); Check(one.Shape.Tri.Length > 100, "skin"); foreach (var i in one.Shape.Tri) for (var k = 0; k < 4; k++) Check(one.Shape.Skin.Weight[i * 4 + k] <= 0 || one.Shape.Has(one.Shape.Skin.Bone[i * 4 + k]), "on its own bones"); }
            var arm = Wound.Torn(body, Doll(), new[] { Bones.LeftElbow, Bones.LeftElbow }); Check(arm != null && arm.Count == 2, "a joint goes only once"); for (var i = 0; i < 6; i++) { Check(arm[0].Same[i] == (i != 4), "the trunk beside it isn't touched: part " + i); Check(arm[1].Shape.Parts[i].Count > 0 == (i == 4), "and only the forearm comes off"); } foreach (var one in arm) Check(one.Shape.Parts.Last().Kind == SuitPart.Flesh, "both ends are closed");
            Check(Wound.Torn(body, arm[1].Shape, new[] { Bones.RightKnee }) == null && Wound.Torn(body, arm[0].Shape, new[] { Bones.RightKnee }).Count == 2 && Wound.Torn(body, Doll(), new[] { Bones.Head }) == null, "only what is there");
        }
    }
}
