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
            Test("a fate there and back, and nonsense is refused", FateSent);
            Test("whoever dies of a blast is thrown by it, once and not twice", FateThrows);
            Test("right beside a reactor nothing is left", FateGone);
        }

        static Joints FateStand() { var pose = new Joints(Person()); pose.Set(Person().Standing); return pose; }
        static Fate Became(HurtCause cause, Element on = Element.None, float speed = 15) => Fates.Of(cause, on, speed, FateStand().At(Bones.LeftKnee), FateStand());

        static void FateGone()
        {
            Fate By(HurtCause cause, bool beside, Element on = Element.None) => Fates.Of(cause, on, 0, null, FateStand(), beside);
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
            Check(Fates.Of(HurtCause.Impact, Element.None, 20, null, FateStand()).Broken == 0, "nobody knows where it hit");
        }

        static void FateBreaks()
        {
            var pose = FateStand(); Func<int, int> bits = b => Enumerable.Range(0, Limbs.Count).Count(i => Limbs.Has(b, i));
            foreach (var one in new[] { new { Speed = 0f, Many = 0 }, new { Speed = 8.4f, Many = 0 }, new { Speed = 8.5f, Many = 1 }, new { Speed = 13f, Many = 2 }, new { Speed = 20f, Many = 3 }, new { Speed = 60f, Many = 3 }, new { Speed = float.NaN, Many = 0 } })
                Check(bits(Became(HurtCause.Impact, Element.None, one.Speed).Broken) == one.Many, one.Speed + " m/s break " + bits(Became(HurtCause.Impact, Element.None, one.Speed).Broken));
            for (var limb = Limbs.Head; limb < Limbs.Count; limb++) Check(Fates.Breaks(pose, pose.At(Limbs.Bone[limb]), 1) == 1 << limb, "a hit right on joint " + limb);
            Check(!Limbs.Has(Fates.Breaks(pose, pose.At(Limbs.Bone[Limbs.Chest]), 9), Limbs.Chest) && Fates.Breaks(pose, new P3(), 10) == Fates.AllJoints && Fates.Breaks(pose, new P3(), 99) == Fates.AllJoints, "the chest goes last");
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
            foreach (var bad in new[] { new byte[] { 3 }, new byte[] { 16 }, new byte[] { 33 }, new byte[] { 48 }, new byte[] { 64 }, new byte[] { 255 }, new byte[] { 8, 0, 0 }, new byte[] { 8, 1, 0 }, new byte[] { 8, 0, 8 } })
            {
                var refused = false; try { FateBack(bad); } catch (InvalidDataException) { refused = true; } Check(refused, "taken: " + BitConverter.ToString(bad));
            }
        }
    }
}
