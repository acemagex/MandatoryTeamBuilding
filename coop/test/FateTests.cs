// What becomes of a body, by the cause of the death (src\Core\Body\Fate.cs).
using System;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("fates")]
        static void FateTests()
        {
            Test("each cause leaves the body that the design says", FateOfCauses);
            Test("the joints nearest to the hit break, more with more speed", FateBreaks);
            Test("a joint bends past what it can, to where the blow pushed it", FateBends);
            Test("a fate there and back, and nonsense is refused", FateSent);
            Test("whoever dies of a blast is thrown by it, once and not twice", FateThrows);
            Test("right beside a reactor nothing is left", FateGone);
            Test("a blow brings a joint to where it bends it, and it stays there", FateSnap);
        }
        // One joint in the physics' steps, as the game's physics counts a spring and a damper. most: something slows the limb down, as a helmet that it passes, in radians a second. Ends: how far it is off after 1.5 s, in degrees.
        static float Snapped(float heavy, float goes, float most, Func<float, bool> drives, out float furthest)
        {
            const float Step = 0.02f, Hold = 5.6f, Damp = 6.3f; float at = -goes / 57.3f, speed = 0, spring = 0, damper = 0; furthest = 0;   // what holds a broken arm: 20 Nm, 0.7, 40% and 45%
            for (var n = 0; n < 75; n++)
            {
                if (n % 2 == 0) { float k = 0, c = 0; if (drives(n * Step)) Snap.Drive(n * Step, heavy, out k, out c); spring = Math.Max(k, Hold); damper = Math.Max(c, Damp); }   // it is told at every second step
                speed = (speed - Step * spring / heavy * at) / (1 + Step * damper / heavy + Step * Step * spring / heavy); speed = Math.Max(-most, Math.Min(most, speed)); at += Step * speed; furthest = Math.Max(furthest, at * 57.3f);
            }
            return Math.Abs(at) * 57.3f;
        }
        static void FateSnap()
        {
            foreach (var heavy in new[] { 0.3f, 0.6f, 1, 2, 3 }) foreach (var goes in new[] { 20f, 60, 126, 170 }) foreach (var most in new[] { 8f, 12, 20, 30 })
            {
                var off = Snapped(heavy, goes, most, t => true, out var past); Check(off < 3 && past < 5, "with " + heavy + " kg m², " + goes + " degrees and at most " + most + " rad/s it is " + off + " off, and was " + past + " too far");
            }
            Snapped(1, 126, 12, t => t < 0.15f, out var flew); Check(flew > 30, "let go at once, an arm flies on, or this would show nothing: " + flew);
        }

        static Joints FateStand() { var pose = new Joints(Person()); pose.Set(Person().Standing); return pose; }
        static Fate Became(HurtCause cause, Element on = Element.None, float speed = 15) => Fates.Of(cause, on, speed, FateStand().At(Bones.LeftKnee), P3.Ahead * -1, FateStand());

        static void FateGone()
        {
            Fate By(HurtCause cause, bool beside, Element on = Element.None) => Fates.Of(cause, on, 0, null, new P3(), FateStand(), beside);
            Check(By(HurtCause.Reactor, true).ToString() == "gone" && By(HurtCause.Reactor, true, Element.Cold).ToString() == "gone", "beside it"); Check(By(HurtCause.Reactor, false).ToString() == "charred", "further off");
            Check(By(HurtCause.Explosion, true).ToString() == "charred" && By(HurtCause.Fire, true).ToString() == "charred", "of anything else");
            var gone = new Fate(Coat.Charred, true, 6, true); Check(gone.Any && gone.Coat == Coat.None && !gone.Stiff && gone.Broken == 0, "and nothing else is said of it");
            var bytes = Wire.Write(gone.Write); Check(bytes.Length == 1 && Wire.Parse(bytes, Fate.Read).Gone, "there and back in one byte");

            var all = new Blasts(); all.Add(new Blasts.One { At = new P3(0, 0, 0), Speed = 4, Reach = 10, Frame = 10 }); Check(!all.Reactor(new P3(), 5, 10), "another blast");
            all.Add(new Blasts.One { At = new P3(0, 0, 0), Speed = 8, Reach = 40, Frame = 12, Reactor = true });
            Check(all.Reactor(new P3(0, 4.9f, 0), 5, 14) && !all.Reactor(new P3(0, 5.1f, 0), 5, 14) && !all.Reactor(new P3(), 5, 13 + Blasts.Frames), "how near, and how long ago");
        }

        static void FateThrows()
        {
            var all = new Blasts(); Check(!all.Throws(new P3(), new P3(), 100, out _, out _), "nothing blew up");
            all.Add(new Blasts.One { At = new P3(0, 0, 0), Speed = 10, Reach = 10, Frame = 100 });
            Check(all.Throws(new P3(0, 0, 5), new P3(), 103, out var by, out var more) && by.Speed == 10, "beside it: " + by.Speed); Close(more, new P3(0, 0, 5), 1e-4, "half as hard halfway out");
            Check(all.Throws(new P3(0, 0, 5), new P3(1, 0, 3), 103, out by, out more), "pushed by the game already"); Close(more, new P3(0, 0, 2), 1e-4, "only what is missing"); Check(Math.Abs(by.Speed - 4) < 1e-4, "each limb too: " + by.Speed);
            Check(!all.Throws(new P3(0, 0, 5), new P3(0, 0, 5.1f), 103, out _, out more) && more.Length == 0, "as fast as it throws anybody");
            Check(all.Throws(new P3(0, 0, 5), new P3(0, 0, -4), 103, out _, out more), "flying at it"); Close(more, new P3(0, 0, 5), 1e-4, "is thrown as hard as whoever stands there");
            Check(all.Throws(new P3(), new P3(), 100, out _, out more), "in the middle of it"); Close(more, new P3(0, 10, 0), 1e-4, "goes up");
            Check(!all.Throws(new P3(0, 0, 10), new P3(), 100, out _, out _), "out of its reach"); Check(!all.Throws(new P3(0, 0, 5), new P3(), 101 + Blasts.Frames, out _, out _), "long after it");
            all.Add(new Blasts.One { At = new P3(0, 0, 6), Speed = 4, Reach = 8, Frame = 104 }); Check(all.Throws(new P3(0, 0, 5), new P3(), 104, out by, out _) && by.At.Z == 0 && all.Throws(new P3(0, 0, 9), new P3(), 104, out by, out _) && by.At.Z == 6, "of two the one that throws harder");
        }

        static void FateOfCauses()
        {
            foreach (var cause in new[] { HurtCause.Fire, HurtCause.OwnCutter, HurtCause.Explosion, HurtCause.Reactor }) Check(Became(cause).ToString() == "charred", cause + ": " + Became(cause));
            foreach (var cause in new[] { HurtCause.Unknown, HurtCause.Splitsaw, HurtCause.StingerHead, HurtCause.Stinger, HurtCause.Current, HurtCause.Radiation, HurtCause.NoAir, HurtCause.Helmet, HurtCause.Crushed, HurtCause.Furnace, HurtCause.Processor, HurtCause.Barge, HurtCause.Bounds, HurtCause.LimbOff }) Check(!Became(cause).Any, cause + ": " + Became(cause));
            Check(Became(HurtCause.Cold).ToString() == "frosted, stiff", "cold: " + Became(HurtCause.Cold));
            var air = Became(HurtCause.Decompression); Check(air.ToString() == "frosted, stiff", "decompression: " + air); Check(Became(HurtCause.Decompression, Element.Fire).ToString() == "charred", "and while they burnt");
            var knock = Became(HurtCause.Impact); Check(knock.Coat == Coat.None && !knock.Stiff && knock.Broken != 0, "impact: " + knock);

            // What was on them stays on them, whatever killed them in the end.
            Check(Became(HurtCause.Splitsaw, Element.Fire).ToString() == "charred", "cut in two while they burnt"); Check(Became(HurtCause.NoAir, Element.Cold).ToString() == "frosted, stiff", "choked while frozen");
            var both = Became(HurtCause.Impact, Element.Fire); Check(both.Coat == Coat.Charred && both.Broken != 0, "burnt and then the wall: " + both);
            var ice = Became(HurtCause.Impact, Element.Cold); Check(ice.Stiff && ice.Broken == 0, "a frozen one breaks as a whole or not at all: " + ice);
            Check(!Became(HurtCause.Splitsaw, Element.Current).Any && !Became(HurtCause.Splitsaw, Element.Unknown).Any, "current leaves nothing");
            Check(Fates.Of(HurtCause.Impact, Element.None, 20, null, P3.Ahead, FateStand()).Broken == 0, "nobody knows where it hit");
        }

        static void FateBreaks()
        {
            var pose = FateStand(); Func<int, int> bits = b => Enumerable.Range(0, Limbs.Count).Count(i => Limbs.Has(b, i));
            foreach (var one in new[] { new { Speed = 0f, Many = 0 }, new { Speed = 8.4f, Many = 0 }, new { Speed = 8.5f, Many = 1 }, new { Speed = 13f, Many = 2 }, new { Speed = 20f, Many = 3 }, new { Speed = 60f, Many = 3 }, new { Speed = float.NaN, Many = 0 } })
                Check(bits(Became(HurtCause.Impact, Element.None, one.Speed).Broken) == one.Many, one.Speed + " m/s break " + bits(Became(HurtCause.Impact, Element.None, one.Speed).Broken));
            for (var limb = Limbs.Head; limb < Limbs.Count; limb++) Check(Fates.Breaks(pose, pose.At(Limbs.Bone[limb]), 1) == 1 << limb, "a hit right on joint " + limb);
            Check(!Limbs.Has(Fates.Breaks(pose, pose.At(Limbs.Bone[Limbs.Chest]), 9), Limbs.Chest) && Fates.Breaks(pose, new P3(), 10) == Fates.AllJoints && Fates.Breaks(pose, new P3(), 99) == Fates.AllJoints, "the chest goes last");
        }

        // Turns a limb from how the suit stands to a bend, as the physics does.
        static Joints FateBent(int limb, P3 to)
        {
            var pose = FateStand(); var bone = Limbs.Bone[limb]; var skin = pose.Body.SkinTurned; var about = new P3(to.X, -to.Z, to.Y);
            pose.Put(bone, Limbs.Turned(pose, Limbs.Up[limb]) * Q4.About(about.Unit, about.Length) * skin[bone]); return pose;
        }

        static void FateBends()
        {
            foreach (var to in new[] { new P3(40, 0, 0), new P3(-25, 0, 0), new P3(0, 30, 0), new P3(0, 0, 20), new P3(30, -40, 10) }) for (var limb = 1; limb < Limbs.Count; limb++) Close(Limbs.Bent(FateBent(limb, to), limb), to, 0.1, "read back, joint " + limb);
            var stand = FateStand(); int Knee = Limbs.LeftShin, Elbow = Limbs.LeftForearm; var knee = stand.At(Bones.LeftKnee);
            P3 Bends(int limb, P3 hit, P3 way, float speed = 15) => Fates.Gives(stand, 1 << limb, hit, way, speed)[limb];

            var wrong = Bends(Knee, knee, P3.Ahead * -1); Check(wrong.X < Limbs.Bends[Knee].Low - 20 && Math.Abs(wrong.Y) < 15, "a knee that is hit from the front: " + wrong);
            foreach (var side in new[] { 1, -1 })
            {
                var to = Bends(Knee, knee, P3.Right * side); Check(Math.Abs(to.Y) > Limbs.Bends[Knee].Side + 20 && (Limbs.End(FateBent(Knee, to), Knee) - Limbs.End(stand, Knee)).X * side < -0.1f, "a knee that is hit from the side, " + side + ": " + to);
                to = Bends(Knee, stand.At(Bones.LeftFoot), P3.Right * side); Check((Limbs.End(FateBent(Knee, to), Knee) - Limbs.End(stand, Knee)).X * side > 0.1f, "a foot that is hit from the side, " + side + ": " + to);
            }

            var ways = new[] { P3.Ahead, P3.Ahead * -1, P3.Right, P3.Right * -1, P3.Up, P3.Up * -1, new P3(1, 1, 1).Unit, new P3(-1, 0.5f, -1).Unit };
            for (var limb = 1; limb < Limbs.Count; limb++) foreach (var way in ways) foreach (var out_ in new[] { 0f, 1f })
            {
                var at = stand.At(Limbs.Bone[limb]); var end = Limbs.End(stand, limb); var to = Bends(limb, P3.Mix(at, end, out_), way); var can = Limbs.Bends[limb]; var around = can.Around(to); var what = "joint " + limb + ", pushed to " + way + " at " + out_ + ": " + to;
                Check(to.Length > 20 && to.Length <= 171 && !float.IsNaN(to.X + to.Y + to.Z), what);
                Check(to.X > can.High + 5 || to.X < can.Low - 5 || Math.Abs(to.Y) > can.Side + 5, "no further than it can: " + what);
                var q = Q4.About(to.Unit, to.Length); var about = 2 * Math.Atan2(q.X, q.W) * Q4.Degrees; var twist = Q4.About(P3.Right, (float)about).Back;
                foreach (var swing in new[] { q * twist, twist * q }) { double y = 2 * Math.Asin(Math.Min(1, Math.Abs(swing.Y))) * Q4.Degrees / around.Side, z = 2 * Math.Asin(Math.Min(1, Math.Abs(swing.Z))) * Q4.Degrees / around.Twist; Check(Math.Abs(swing.X) < 0.001 && y * y + z * z < 1, "the joint doesn't let it to the side: " + what); }
                Check(around.Low <= about && around.High >= about && around.Low <= can.Low && around.High >= can.High && around.Side >= can.Side && around.Twist >= can.Twist && around.High <= Limbs.Furthest && around.Low >= -Limbs.Furthest && around.Side <= Limbs.Furthest && around.Twist <= Limbs.Furthest, "the joint doesn't let it: " + what);
                var along = (end - at).Unit; var went = Limbs.End(FateBent(limb, to), limb) - end; if (way.Across(along).Length > 0.5f) Check(P3.Dot(went, way) * (out_ > 0.5f ? 1 : -1) > -0.12f, "to the wrong side by " + P3.Dot(went, way) + " m: " + what);
            }

            Check(Bends(Knee, knee, P3.Right, 9).Length < Bends(Knee, knee, P3.Right, 14).Length && Bends(Knee, knee, P3.Right, 40).Length == Bends(Knee, knee, P3.Right, 90).Length, "further with more speed, and there is a most");
            Check(Bends(Elbow, stand.At(Bones.LeftElbow), new P3()).Length == 0, "nobody knows which way: it dangles");
            var many = Became(HurtCause.Impact, Element.None, 25); Check(Enumerable.Range(1, Limbs.Count - 1).All(i => Limbs.Has(many.Broken, i) == many.Gives(i).Length > 20), "each broken joint and no other");
            var bytes = FateBytes(many); var back = FateBack(bytes); Check(bytes.Length == 3 + 3 * 3, bytes.Length + " bytes"); for (var i = 0; i < Limbs.Count; i++) Close(back.Gives(i), many.Gives(i), 1.4, "there and back, joint " + i);
        }

        static byte[] FateBytes(Fate fate) { using (var s = new MemoryStream()) using (var w = new BinaryWriter(s)) { fate.Write(w); w.Flush(); return s.ToArray(); } }
        static Fate FateBack(byte[] body) { using (var r = new BinaryReader(new MemoryStream(body))) { var fate = Fate.Read(r); if (r.BaseStream.Position != body.Length) throw new InvalidDataException("Something is left over"); return fate; } }

        static void FateSent()
        {
            Check(FateBytes(Fate.Whole).Length == 1 && FateBytes(Became(HurtCause.Fire)).Length == 1, "one byte for most");
            foreach (var cause in (HurtCause[])Enum.GetValues(typeof(HurtCause))) foreach (var on in new[] { Element.None, Element.Fire, Element.Cold })
            {
                Fate said = Became(cause, on), back = FateBack(FateBytes(said)); Check(back.ToString() == said.ToString() && back.Broken == said.Broken, said + " came as " + back);
            }
            foreach (var cause in (HurtCause[])Enum.GetValues(typeof(HurtCause))) foreach (var on in (Element[])Enum.GetValues(typeof(Element))) { var fate = Became(cause, on); Check(fate.Coat == Coat.Frosted == fate.Stiff && !(fate.Stiff && fate.Broken != 0), "frost without the lock, or a joint that is loose in it: " + cause + " with " + on + ": " + fate); }
            foreach (var bad in new[] { new byte[] { 3 }, new byte[] { 16 }, new byte[] { 33 }, new byte[] { 48 }, new byte[] { 96 }, new byte[] { 255 }, new byte[] { 8, 0, 0 }, new byte[] { 8, 1, 0 }, new byte[] { 8, 0, 8 }, new byte[] { 8, 2, 0, 1, 1 }, new byte[] { 8, 2, 0, 127, 0, 0 }, new byte[] { 8, 2, 0, 90, 90, 90 } })
            {
                var refused = false; try { Wire.Parse(bad, Fate.Read); } catch (InvalidDataException) { refused = true; } Check(refused, "taken: " + BitConverter.ToString(bad));
            }
        }
    }
}
