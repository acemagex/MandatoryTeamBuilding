// Offline tests of how a living player reacts to a hole: how far out the suit goes, and what the body and its hands do. On a plain suit of tubes, for holes all round.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("holes")]
        static void HolesGroup()
        {
            Test("the map of a suit says how deep a point is in it, wherever the limb has turned to", GirthLimb);
            Test("in a trunk that bends, too", GirthTrunk);
            Test("the outermost layer counts, and the surface faces out", GirthSurface);
            Test("he bends round the hole: over it in front and at the side, away from it at the back", HoleBends);
            Test("the part that was hit gives way with the beam, a little and only for a moment", HoleJerks);
            Test("after it, everything is as the clip has it, and a hole in the head or a missing clip does nothing", HoleEnds);
            Test("nothing jumps, not even when a second hole comes while he still reacts", HoleSmooth);
            Test("he bends the same at 30 and at 144 frames a second", HoleFrames);
            Test("who thrusts gets his legs back, and who looks around his head", HoleGives);
            Test("a free hand lies on the hole, or as near as it gets, and stays out of the suit", HoleHands);
            Test("a hand that holds a tool, or is gone, never comes", HoleBusyHands);
            Test("the palm stays where it was put while the body moves on, and the arm is free again after it", HolePalm);
            Test("a hand that holds a wound is never quite still, and never presses deeper than it was found", HoleHolds);
            Test("the arm that holds a wound keeps ahead of the belly on its way there and back, while he is bent", HoleAhead);
            Test("after a hole in the back he arches with his legs nearly straight, and then they float forward: he doesn't kneel", HoleBack);
        }

        // A plain suit: a tube of 15 cm around the trunk with a plate of 20 cm in front of the chest, 6 cm around each arm and 9 around each leg.
        const float Belly = 0.15f, Plate = 0.2f, Sleeve = 0.06f, Trouser = 0.09f;
        static BodyShape sPlain;
        static BodyShape PlainSuit()
        {
            if (sPlain != null) return sPlain;
            var body = Person(); var at = new List<P3>(); var tri = new List<int>(); var bone = new List<int>();
            void Tube(P3 from, P3 to, Func<float, float, float> thick, Func<P3, int> goes)
            {
                const int Rings = 40, Corners = 48; var along = (to - from).Unit; var ahead = P3.Ahead.Across(along).Unit; var side = P3.Cross(along, ahead); var first = at.Count;
                for (var j = 0; j <= Rings; j++) for (var i = 0; i < Corners; i++)
                {
                    var a = 2 * Math.PI * i / Corners; var p = P3.Mix(from, to, j / (float)Rings); p += (side * (float)Math.Sin(a) + ahead * (float)Math.Cos(a)) * thick(j / (float)Rings, (float)a); at.Add(p); bone.Add(goes(p));
                }
                for (var j = 0; j < Rings; j++) for (var i = 0; i < Corners; i++) { int a = first + j * Corners + i, b = first + j * Corners + (i + 1) % Corners; tri.AddRange(new[] { a, a + Corners, b, b, a + Corners, b + Corners }); }
            }
            var s = body.SkinAt; var spine = new[] { Bones.Pelvis, Bones.Spine1, Bones.Spine2, Bones.Spine3 }; var line = new P3(0, 0, s[Bones.Spine1].Z);
            Tube(new P3(0, s[Bones.Pelvis].Y - 0.15f, line.Z), new P3(0, s[Bones.Neck1].Y, line.Z), (t, a) => Belly, p => spine.Last(b => b == Bones.Pelvis || s[b].Y <= p.Y));
            Tube(new P3(0, s[Bones.Spine2].Y, line.Z), new P3(0, s[Bones.Neck1].Y, line.Z), (t, a) => Math.Cos(a) > 0.8 ? Plate : 0.1f, p => Bones.Spine3);
            foreach (var b in Girth.Parts.Skip(1)) Tube(s[b], s[b + 1], (t, a) => Bones.IsArm(b) ? Sleeve : Trouser, p => b);
            Tube(s[Bones.Head] - P3.Up * 0.05f, s[Bones.Head] + P3.Up * 0.3f, (t, a) => 0.2f, p => Bones.Head);
            var skin = new Skin(at.Count); for (var i = 0; i < at.Count; i++) { skin.Bone[i * 4] = bone[i]; skin.Weight[i * 4] = 1; }
            return sPlain = new BodyShape { At = at.ToArray(), Out = new P3[at.Count], Tri = tri.ToArray(), Skin = skin };
        }

        static void Near(float is_, float should, float by, string what) { if (Math.Abs(is_ - should) > by) throw new Exception(what + ": " + is_.ToString("F4") + " and not " + should.ToString("F4")); }

        static void GirthLimb()
        {
            var body = Person(); var girth = new Girth(body, PlainSuit()); var j = new Joints(body); j.Set(body.Standing);
            foreach (var turned in new[] { 0, 70 })
            {
                j.Turn(Bones.LeftElbow, Q4.About(P3.Right, -turned)); j.Turn(Bones.RightHip, Q4.About(P3.Right, -turned));
                foreach (var bone in new[] { Bones.LeftElbow, Bones.RightHip })
                {
                    var thick = bone == Bones.LeftElbow ? Sleeve : Trouser; P3 line = j.At(bone + 1) - j.At(bone), middle = j.At(bone) + line * 0.5f, aside = P3.Cross(line.Unit, new P3(0.3f, 0.2f, 0.9f)).Unit;
                    Near(girth.Depth(j, bone, middle + aside * (thick - 0.02f)), 0.02f, 0.003f, "2 cm in, turned by " + turned); Near(girth.Depth(j, bone, middle + aside * (thick + 0.03f)), -0.03f, 0.003f, "3 cm off, turned by " + turned);
                }
            }
            if (girth.Depth(j, Bones.LeftElbow, j.At(Bones.LeftElbow) - (j.At(Bones.LeftHand) - j.At(Bones.LeftElbow)).Unit * 0.3f) > 0) throw new Exception("beyond the end of a limb there is nothing to be in");
        }

        static void GirthTrunk()
        {
            var body = Person(); var girth = new Girth(body, PlainSuit()); var j = new Joints(body); j.Set(body.Standing); foreach (var b in new[] { Bones.Spine1, Bones.Spine2, Bones.Spine3 }) j.Turn(b, Q4.About(P3.Right, 14));
            // A point that is fixed to a bone stays as deep as it was, however the trunk bends.
            foreach (var bone in new[] { Bones.Pelvis, Bones.Spine1, Bones.Spine2 })
            {
                var rest = body.SkinAt[bone]; rest = new P3(0.1f, (rest.Y + body.SkinAt[bone == Bones.Pelvis ? Bones.Spine1 : bone + 1].Y) / 2, body.SkinAt[Bones.Spine1].Z - (float)Math.Sqrt((Belly - 0.03f) * (Belly - 0.03f) - 0.01f));
                var now = j.At(bone) + j.Turned(bone) * (body.SkinTurned[bone].Back * (rest - body.SkinAt[bone])); Near(girth.Depth(j, Bones.Pelvis, now), 0.03f, 0.015f, "3 cm in at " + Bones.Names[bone]);
            }
        }

        static void GirthSurface()
        {
            var body = Person(); var girth = new Girth(body, PlainSuit()); var chest = body.SkinAt[Bones.Spine3]; var line = new P3(0, chest.Y, body.SkinAt[Bones.Spine1].Z);
            P3 Seen(P3 at) => body.SkinTurned[Bones.Spine3].Back * (at - chest); P3 Stood(P3 at) => chest + body.SkinTurned[Bones.Spine3] * at;
            if (!girth.Surface(Bones.Spine3, Seen(line + P3.Ahead * 0.1f), out var there, out var faces)) throw new Exception("the chest has no surface");
            Near((Stood(there) - line).Length, Plate, 0.004f, "the plate, and not the cloth under it"); if (P3.Dot(body.SkinTurned[Bones.Spine3] * faces, P3.Ahead) < 0.98f) throw new Exception("the plate faces " + faces);
            girth.Surface(Bones.Spine3, Seen(line + P3.Right * 0.1f), out there, out faces); Near((Stood(there) - line).Length, Belly, 0.004f, "the flank"); if (P3.Dot(body.SkinTurned[Bones.Spine3] * faces, P3.Right) < 0.98f) throw new Exception("the flank faces " + faces);
            if (girth.Surface(Bones.Head, new P3(), out _, out _)) throw new Exception("a head has no part in the map");
        }

        // ---- The reaction

        // Six poses as in the approved clip, roughly: the trunk folds, opens for a moment and folds again; the legs come up late.
        sealed class SixPoses : IBodyMove
        {
            public string Name => Flinch.Poses; public float Seconds => 0.2f; public bool Loops => false; public ClipKeeps Keeps => default; public IList<ClipEvent> Events => new List<ClipEvent>();
            static readonly float[] sHips = { 1, -7, -16, -23, -21, -5 }, sFold = { 15, 32, 39, 33, 37, 17 }, sThigh = { -8, -14, -34, -46, -42, -20 }, sKnee = { 20, 26, 34, 30, 28, 26 };
            public void At(float seconds, BodyPose into)
            {
                var k = Math.Max(0, Math.Min(5, (int)Math.Round(seconds * 30))); into.Turn[Bones.Pelvis] = Q4.About(P3.Right, sHips[k]); foreach (var b in new[] { Bones.Spine1, Bones.Spine2, Bones.Spine3 }) into.Turn[b] = Q4.About(P3.Right, sFold[k] / 3);
                foreach (var hip in new[] { Bones.LeftHip, Bones.RightHip }) { into.Turn[hip] = Q4.About(P3.Right, sThigh[k]); into.Turn[hip + 1] = Q4.About(P3.Right, sKnee[k]); into.Turn[hip + 2] = Q4.About(P3.Right, 15); }
            }
        }

        static Girth sPlainGirth; static Girth PlainGirth() => sPlainGirth ??= new Girth(Person(), PlainSuit());

        // A hole at a height of the trunk, from a side in degrees: 0 in front, 90 on the right.
        static Blow InTrunk(float high, float round)
        {
            var body = Person(); var bone = high < body.SkinAt[Bones.Spine1].Y ? Bones.Pelvis : high < body.SkinAt[Bones.Spine2].Y ? Bones.Spine1 : high < body.SkinAt[Bones.Spine3].Y ? Bones.Spine2 : Bones.Spine3;
            var from = Q4.About(P3.Up, round) * P3.Ahead; return In(bone, new P3(0, high, body.SkinAt[Bones.Spine1].Z) + from * 0.1f, from);
        }
        static Blow InLimb(int bone, float share, P3 from) { var body = Person(); return In(bone, P3.Mix(body.SkinAt[bone], body.SkinAt[bone + 1], share) + from * 0.03f, from); }
        static Blow In(int bone, P3 at, P3 from)
        {
            var body = Person(); var back = body.SkinTurned[bone].Back; var seen = back * (at - body.SkinAt[bone]); if (!PlainGirth().Surface(bone, seen, out var there, out var faces)) { there = seen; faces = back * from; }
            return new Blow { Bone = bone, At = there, Out = faces, Way = back * -from };
        }

        sealed class Reacting
        {
            public readonly BodyFeel Feel = new BodyFeel(); public readonly Flinch Flinch; public readonly BodyMotion Motion = new BodyMotion(Person()) { Girth = PlainGirth() }; public readonly BodyPose Pose = new BodyPose(); public Q4 View = Q4.None; public bool Used, Tool, Exact; public float Frame = 1 / 60f;
            public Press[] Hands = new Press[2];
            public Reacting(IBodyMove stomach = null) { Flinch = new Flinch(Person(), new SixPoses(), stomach); Step(); }
            public Joints Step() { Pose.Copy(Hanging()); Flinch.Step(Feel, Frame, Used, View, Pose); Motion.Step(Feel, new BodyInput { Seconds = Frame, Eyes = new P3(0, 1.7f, 0), View = View, Used = Used, Tool = Tool, Exact = Exact, Bows = Flinch.Bows, ClipLegs = Flinch.LegsStay, RightPress = Flinch.Hand(true), LeftPress = Flinch.Hand(false) }, Pose); return Motion.Joints; }
            public Reacting Hit(Blow blow, bool right = true, bool left = true) { if (!Flinch.Hit(Feel, blow, Tool, right, left)) return this; if (Flinch.Whole) { Hands = new[] { Flinch.Hand(true), Flinch.Hand(false) }; return this; } Hands = Presses.Find(PlainGirth(), Flinch.Stands(Hanging(), Motion, Tool), blow, Flinch.Number, right && !Tool, left); Flinch.Lead(Flinch.Number, Hands); return this; }
            public StumpHold Held; public Reacting Lose(Stump on, bool free = true)
            {
                if (!Flinch.Lose(Feel, on, Tool)) return this; Motion.Girth = PlainGirth().Without(on); var stands = Flinch.Stands(Hanging(), Motion, Tool, out var drawn); Held = Presses.Hold(PlainGirth(), stands, drawn, on, Flinch.Number, free && !(on.Right && Tool)); Flinch.Lead(Flinch.Number, Held); return this;
            }
            public Joints For(float seconds) { for (var i = (int)Math.Round(seconds / Frame); i > 0; i--) Step(); return Motion.Joints; }
            public P3 Chest => Motion.Joints.Turned(Bones.Pelvis).Back * (Motion.Joints.Turned(Bones.Spine3) * P3.Up);   // which way the chest is up, seen from the hips
        }

        static void HoleBends()
        {
            P3 Way(Blow blow) { var h = new Reacting { Exact = true }; var calm = h.Chest; h.Hit(blow).For(2); return h.Chest - calm; }
            P3 front = Way(InTrunk(1.12f, 0)), right = Way(InTrunk(1.12f, 90)), left = Way(InTrunk(1.12f, -90)), back = Way(InTrunk(1.12f, 180)), slant = Way(InTrunk(1.12f, 45));
            Check(front.Z > 0.2f && Math.Abs(front.X) < 0.05f, "in front: " + front); Check(right.X > 0.1f && left.X < -0.1f && Math.Abs(right.X + left.X) < 0.02f, "at the sides: " + right + " and " + left); Check(back.Z < -0.05f && back.Length < front.Length, "at the back: " + back); Check(slant.X > 0.05f && slant.Z > 0.05f, "between: " + slant);
            Check(Way(InTrunk(1.45f, 0)).Z < front.Z * 0.85f, "high in the chest he folds less");
            foreach (var hip in new[] { Bones.LeftHip, Bones.RightHip }) foreach (var share in new[] { 0.4f, 1.4f }) { var h = new Reacting { Exact = true }; var bone = share > 1 ? hip + 1 : hip; h.Hit(InLimb(bone, share % 1, P3.Ahead)).For(2); int other = hip == Bones.LeftHip ? Bones.RightHip : Bones.LeftHip; var j = h.Motion.Joints; Check(j.At(hip + 1).Y > j.At(other + 1).Y + 0.1f, "the leg that was hit is drawn up: " + Bones.Names[bone]); }
        }

        // Only what the reaction asks of that arm, before the hand has its say: how far the upper arm points ahead, against how the clip has it.
        static void HoleAhead()
        {
            foreach (var blow in new[] { InTrunk(1.12f, 0), InLimb(Bones.LeftHip, 0.4f, P3.Ahead) })
            {
                var h = new Reacting().Hit(blow); var has = h.Hands[1]; Check(has != null, "the left hand comes for " + Bones.Names[blow.Bone]); float Ahead() => ((h.Pose.Turn[Bones.LeftShoulder] * P3.Right).Z - (Hanging().Turn[Bones.LeftShoulder] * P3.Right).Z) * -1;
                h.For(0.6f); Check(Ahead() > 0.1f, "on its way there: " + Ahead()); h.For(has.Until - 0.3f); Check(Ahead() > 0.05f, "on its way back: " + Ahead()); h.For(3); Check(Math.Abs(Ahead()) < 0.01f, "at the end: " + Ahead());
            }
        }

        static void HoleJerks()
        {
            foreach (var round in new[] { 0, 90, 180, -90 })
            {
                Reacting with = new Reacting { Exact = true }, without = new Reacting { Exact = true }; without.Feel.HoleJerk = 0; with.Flinch.Hit(with.Feel, InTrunk(1.2f, round)); without.Flinch.Hit(without.Feel, InTrunk(1.2f, round)); var way = -(Q4.About(P3.Up, round) * P3.Ahead); float most = 0, late = 0;
                for (var i = 1; i <= 60; i++) { with.Step(); without.Step(); var by = P3.Dot((with.Motion.Joints.At(Bones.Spine2) - with.Motion.Joints.At(Bones.Pelvis)) - (without.Motion.Joints.At(Bones.Spine2) - without.Motion.Joints.At(Bones.Pelvis)), way); most = Math.Max(most, by); if (i > 30) late = Math.Max(late, Math.Abs(by)); }
                Check(most > 0.004f && most < 0.05f, "from " + round + " degrees it goes with the beam by " + most); Check(late < 0.001f, "and half a second later it still does, by " + late);
            }
        }

        static void HoleEnds()
        {
            foreach (var blow in new[] { InTrunk(1.12f, 0), InTrunk(1.2f, 100), InLimb(Bones.LeftHip, 0.4f, P3.Ahead), InLimb(Bones.RightShoulder, 0.5f, P3.Ahead) })
            {
                var h = new Reacting().Hit(blow); h.For(9); var calm = new Reacting(); calm.For(9); Check(!h.Flinch.On && h.Flinch.Bows == 0, "it is over"); for (var b = 0; b < Bones.Count; b++) Check(Q4.Apart(h.Motion.Pose.Turn[b], calm.Motion.Pose.Turn[b]) < 0.5f, Bones.Names[b] + " stays bent");
            }
            var dead = new Reacting(); dead.Hit(In(Bones.Head, Person().SkinAt[Bones.Head], P3.Ahead)); Check(!dead.Flinch.On, "a hole in the head");
            var none = new Flinch(Person(), null); none.Hit(new BodyFeel(), InTrunk(1.12f, 0)); Check(!none.On && none.Hand(true) == null && none.Stands(Hanging(), new BodyMotion(Person()), false).Length == 0, "without the clip");
        }

        static void HoleSmooth()
        {
            // The animation page's limit: 25 degrees in 1/30 s for any joint. A hand that a second hole sends right across the chest may turn a little faster.
            var blows = new[] { InTrunk(1.12f, 0), InTrunk(1.12f, 90), InTrunk(1.3f, 180), InTrunk(1.45f, -40), InLimb(Bones.LeftShoulder, 0.5f, P3.Ahead), InLimb(Bones.RightElbow, 0.5f, P3.Ahead), InLimb(Bones.RightHip, 0.4f, P3.Ahead), InLimb(Bones.LeftKnee, 0.4f, P3.Ahead) };
            for (var one = 0; one < blows.Length; one++) foreach (var next in new[] { 0, 1, 3, 4 }) foreach (var after in next == 0 ? new[] { 20f } : new[] { 0.5f, 2.5f })
            {
                Blow first = blows[one], second = blows[(one + next) % blows.Length]; var h = new Reacting().Hit(first); var was = (Q4[])h.Motion.Pose.Turn.Clone(); var j = h.Motion.Joints; var head = j.Turned(Bones.Head); var most = 0f; var say = "";
                for (var i = 0; i < (next == 0 ? 540 : after * 60 + 90); i++)
                {
                    if (i == (int)(after * 60)) h.Hit(second); h.Step();
                    for (var b = 0; b < Bones.Count; b++) { var by = Q4.Apart(was[b], h.Motion.Pose.Turn[b]); if (by > most) { most = by; say = Bones.Names[b] + " turns by " + by.ToString("F1") + " degrees in one frame, " + (i / 60f).ToString("F2") + " s after a hole in " + Bones.Names[first.Bone] + (next == 0 ? "" : ", with one in " + Bones.Names[second.Bone] + " at " + after); } was[b] = h.Motion.Pose.Turn[b]; }
                    Check(Q4.Apart(head, j.Turned(Bones.Head)) < 3, "the head jumps"); head = j.Turned(Bones.Head);
                }
                Check(most < (next == 0 ? 12.5f : 16), say);
            }
        }

        static void HoleFrames()
        {
            Reacting slow = new Reacting { Frame = 1 / 30f }.Hit(InTrunk(1.12f, 20)), fast = new Reacting { Frame = 1 / 144f }.Hit(InTrunk(1.12f, 20));
            foreach (var part in new[] { 0.5f, 1, 2, 3, 2 }) { slow.For(part); fast.For(part); for (var b = 0; b < Bones.Count; b++) Check(Q4.Apart(slow.Motion.Pose.Turn[b], fast.Motion.Pose.Turn[b]) < 5, Bones.Names[b] + " " + Q4.Apart(slow.Motion.Pose.Turn[b], fast.Motion.Pose.Turn[b]) + " degrees apart"); }
        }

        static void HoleGives()
        {
            float Knee(Reacting h) => h.Motion.Joints.At(Bones.LeftKnee).Z - h.Motion.Joints.At(Bones.Pelvis).Z; var calm = Knee(new Reacting()); Reacting rests = new Reacting { Exact = true }.Hit(InTrunk(1.12f, 0)), pushes = new Reacting { Exact = true }.Hit(InTrunk(1.12f, 0)); rests.For(1.5f); pushes.For(1.5f); pushes.Used = true; rests.For(1); pushes.For(1);
            Check(Knee(pushes) - calm < (Knee(rests) - calm) * 0.6f, "the legs give way: " + Knee(pushes) + " and " + Knee(rests) + ", calm " + calm);
            var looks = new Reacting().Hit(InTrunk(1.12f, 0)); looks.For(1.5f); Check(looks.Flinch.Bows > 15, "the head hangs by " + looks.Flinch.Bows); looks.View = Q4.About(P3.Up, 40); looks.For(0.5f); Check(looks.Flinch.Bows == 0, "it still hangs by " + looks.Flinch.Bows + " after looking away"); Check(Q4.Apart(looks.Motion.Turned * looks.Motion.Joints.Turned(Bones.Head), looks.View) < 0.5f, "and looks where the player does");
            var own = new Reacting { Exact = true }.Hit(InTrunk(1.12f, 0)); own.For(1.5f); Close(own.Motion.Place + own.Motion.Turned * own.Motion.Joints.Eyes, new P3(0, 1.7f, 0), 0.001, "the own eyes"); Check(Q4.Apart(own.Motion.Turned * own.Motion.Joints.Turned(Bones.Head), Q4.None) < 0.5f, "the own head never hangs");
        }

        static void HoleHands()
        {
            foreach (var high in new[] { 1.02f, 1.15f, 1.3f, 1.42f }) for (var round = -180; round < 180; round += 30)
            {
                var h = new Reacting().Hit(InTrunk(high, round)); var where = high + " m up, from " + round + " degrees"; var hands = h.Hands.Where(p => p != null).ToArray(); if (Math.Abs(round) < 100 && high < 1.4f) Check(hands.Length > 0, "no hand comes: " + where); if (hands.Length > 1) Check(Math.Abs(round) < 40, "two hands: " + where);
                // Low in the flank it is the hand on that side. Higher up its forearm would have to fold into its own upper arm, so there the other one may come round the front.
                if (round != 0 && round != -180 && hands.Length == 1) Check(h.Hands[round > 0 ? 0 : 1] != null || Math.Abs(round) < 60 || high > 1.25f, "the wrong hand: " + where); foreach (var p in hands) Check(p.Deep <= 0.025f, "it sinks in by " + p.Deep + ": " + where);
                if (Math.Abs(round) < 100 && high < 1.4f) Check(hands.Min(p => p.Off) < 0.13f, "it stays " + hands.Min(p => p.Off) + " m off: " + where);
            }
            foreach (var right in new[] { false, true })
            {
                int own = right ? 0 : 1, arm = right ? Bones.RightShoulder : Bones.LeftShoulder, leg = right ? Bones.RightHip : Bones.LeftHip; var thigh = new Reacting().Hit(InLimb(leg, 0.4f, P3.Ahead)); Check(thigh.Hands[own] != null && thigh.Hands[own].Bone == leg && thigh.Hands[1 - own] == null, "a thigh gets its own side's hand");
                var shin = new Reacting().Hit(InLimb(leg + 1, 0.5f, P3.Ahead)); Check(shin.Hands[own] != null && (shin.Hands[own].Bone == leg || shin.Hands[own].Bone == leg + 1), "for a shin he holds that leg"); var upper = new Reacting().Hit(InLimb(arm, 0.5f, P3.Ahead)); Check(upper.Hands[own] != null && upper.Hands[own].Loose && upper.Hands[1 - own] != null && upper.Hands[1 - own].Bone == arm, "for an arm it comes forward, and the other one holds it");
            }
        }

        static void HoleBusyHands()
        {
            foreach (var blow in new[] { InTrunk(1.12f, 0), InTrunk(1.12f, 90), InTrunk(1.3f, 180), InLimb(Bones.RightHip, 0.4f, P3.Ahead), InLimb(Bones.LeftShoulder, 0.5f, P3.Ahead), InLimb(Bones.RightShoulder, 0.5f, P3.Ahead) })
            {
                Check(new Reacting { Tool = true }.Hit(blow).Hands[0] == null, "a tool in the right hand: " + Bones.Names[blow.Bone]); Check(new Reacting().Hit(blow, right: false).Hands[0] == null && new Reacting().Hit(blow, left: false).Hands[1] == null, "that arm is gone: " + Bones.Names[blow.Bone]); Check(new Reacting().Hit(blow, false, false).Hands.All(p => p == null), "both are");
            }
            // Without a hand that comes the shoulders stay where they are, and the arm with the tool out of the belly.
            foreach (var arm in new[] { Bones.LeftShoulder, Bones.RightElbow }) foreach (var tool_ in new[] { false, true }) { Reacting calm = new Reacting { Tool = tool_ }, hit = new Reacting { Tool = tool_ }.Hit(InLimb(arm, 0.5f, P3.Ahead)); calm.For(2); hit.For(2); var by = Q4.Apart(calm.Motion.Pose.Turn[Bones.RightCollar], hit.Motion.Pose.Turn[Bones.RightCollar]); Check(tool_ ? by < 5 : by > 15, "the right shoulder comes forward by " + by + (tool_ ? " with a tool" : "")); }
            // A hand that gets something else to do lets go, and a stump goes first.
            var tool = new Reacting().Hit(InTrunk(1.12f, 60)); tool.For(2); tool.Tool = true; tool.For(1.5f); Close(tool.Motion.Joints.At(Bones.RightHand) - tool.Motion.Joints.At(Bones.RightShoulder), BodyMotion.ToolHand, 0.01, "the tool goes on pointing where he looks");
        }

        static void HolePalm()
        {
            foreach (var blow in new[] { InTrunk(1.12f, 0), InTrunk(1.12f, 90), InTrunk(1.12f, -90), InLimb(Bones.LeftHip, 0.4f, P3.Ahead), InLimb(Bones.LeftShoulder, 0.5f, P3.Ahead), InLimb(Bones.RightElbow, 0.4f, P3.Ahead) })
            {
                var h = new Reacting().Hit(blow); h.For(1.3f); var held = 0;
                for (var i = 0; i < 180; i++)
                {
                    var j = h.Step(); foreach (var right in new[] { true, false }) { var p = h.Hands[right ? 0 : 1]; if (p == null) continue; var there = j.At(p.Bone) + j.Turned(p.Bone) * p.At; held++; Close(j.At(right ? Bones.RightHand : Bones.LeftHand), there, 0.02, "a hand for " + Bones.Names[blow.Bone]); if (!p.Loose) Check(Q4.Apart(j.Turned(right ? Bones.RightHand : Bones.LeftHand), j.Turned(p.Bone) * p.Turn) < 2, "it lies there as it was found"); }
                }
                Check(held > 0, "no hand at all for " + Bones.Names[blow.Bone]);
            }
        }

        static void HoleHolds()
        {
            foreach (var blow in new[] { InTrunk(1.12f, 0), InTrunk(1.12f, -90), InLimb(Bones.LeftHip, 0.4f, P3.Ahead) })
            {
                var h = new Reacting().Hit(blow); h.For(1.5f); var right = h.Hands[0] != null; var p = h.Hands[right ? 0 : 1]; int hand = right ? Bones.RightHand : Bones.LeftHand; float opens = 0, up = 0, closes = 0;
                for (var i = 0; i < 180; i++)
                {
                    h.Step(); for (var f = 0; f < 4; f++) { var by = (p.Fingers[f * 3].Back * h.Motion.Pose.Turn[hand + 1 + f * 3]).AngleAbout(P3.Ahead * (right ? 1 : -1)); opens = Math.Max(opens, by); closes = Math.Max(closes, -by); }
                    var away = P3.Dot(p.Up, p.Turn * P3.Up); up = Math.Max(up, away); Check(away >= 0, "the palm presses deeper by " + -away);
                }
                Check(opens > 2 && opens < 8, "the fingers open by " + opens); Check(closes < 0.2f, "they close further than they fit, by " + closes); Check(up > 0.002f && up < 0.006f, "the palm comes up by " + up);
            }
        }

        static void HoleBack()
        {
            foreach (var round in new[] { 180f, 165, -165 })
            {
                var h = new Reacting().Hit(InTrunk(1.3f, round)); var j = h.Motion.Joints; float most = 0;
                float Bends(int hip) => (float)Math.Acos(Math.Max(-1, Math.Min(1, P3.Dot((j.At(hip + 1) - j.At(hip)).Unit, (j.At(hip + 2) - j.At(hip + 1)).Unit)))) * Q4.Degrees; float Ahead(int hip) => (j.Turned(Bones.Pelvis).Back * (j.At(hip + 1) - j.At(hip)).Unit).Z;
                var calm = Math.Max(Bends(Bones.LeftHip), Bends(Bones.RightHip)); for (var i = 0; i < 300; i++) { h.Step(); most = Math.Max(most, Math.Max(Bends(Bones.LeftHip), Bends(Bones.RightHip))); if (i == 60) Check(Math.Max(Bends(Bones.LeftHip), Bends(Bones.RightHip)) < calm - 12, "a second after it the knees are bent by " + Bends(Bones.RightHip) + ", calm " + calm); }
                Check(most < calm + 8, "a knee bends by " + most + ", calm " + calm); Check(Ahead(Bones.LeftHip) > 0.4f && Ahead(Bones.RightHip) > 0.4f, "the thighs are ahead by " + Ahead(Bones.LeftHip) + " and " + Ahead(Bones.RightHip));
            }
        }
    }
}
