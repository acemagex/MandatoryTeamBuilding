// How hard two things have crushed somebody, and its way to every PC (src\Core\Might.cs, Past.cs, Fate.cs and Fates.Crushed).
using System;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("might")]
        static void MightTests()
        {
            Test("the least that the game kills with is light, and from there it grows evenly up to hard", MightGrows);
            Test("what the lighter thing weighs counts most, and a speed that doesn't go towards them counts nothing", MightPush);
            Test("light, middle and hard all come up in ordinary play", MightInPlay);
            Test("how hard it was is known as they die, and forgotten after that", MightKept);
            Test("somebody between two things: both sides, how hard, and the limb that was met", MightFate);
            Test("a fate that is said again is the same to the last byte, and what follows it stays", MightAgain);
            Test("the value that this one replaces does no harm in somebody's file, and the file stays as it is", MightOldValue);
        }

        static float MightOf(float push) => Might.Share(Might.Of(push, 20));

        static void MightGrows()
        {
            Check(Might.Of(Might.Least, 20) == 0 && Might.Of(Might.Least * 20, 20) == 255, "the ends"); Check(Might.Of(0, 20) == 0 && Might.Of(1e9f, 20) == 255 && Might.Of(float.PositiveInfinity, 20) == 255, "nothing lies outside of them");
            for (var times = 1f; times <= 20; times += 0.5f) Near(MightOf(times * Might.Least), (times - 1) / 19, 0.003, times + " times the least");
            Dials.List.Reset(); Check(Dials.Deaths.CrushHard == 20f, "the usual"); foreach (var hard in new[] { Dials.Deaths.CrushHard.Least, Dials.Deaths.CrushHard.Most }) Check(Might.Of(Might.Least, hard) == 0 && Might.Of(Might.Least * hard, hard) == 255 && Might.Of(Might.Least * (1 + hard) / 2, hard) is byte middle && middle >= 127 && middle <= 128, "hard from " + hard);
        }

        static void MightPush()
        {
            Near(Might.Push(100, 5, 100, 5), 500, 0.01, "the lightest two"); Near(Might.Push(750, 0.75f, 750, 0.75f), 562.5, 0.01, "the slowest two"); Near(Might.Push(100, 5, 1e6f, 0), 500, 0.1, "a small one against something huge"); Near(Might.Push(400, 3.04f, 9000, 0.75f), Might.Push(9000, 0.75f, 400, 3.04f), 0.01, "whichever comes first");
            Near(Might.Push(1000, 2, 1000, -3), 1000, 0.01, "one that goes away from them"); foreach (var none in new[] { Might.Push(0, 5, 100, 5), Might.Push(100, 0, 100, 0), Might.Push(-5, 5, 100, 5), Might.Push(float.NaN, 5, 100, 5), Might.Push(100, float.NaN, 100, 5), Might.Push(100, float.PositiveInfinity, 100, 5) }) Check(none == 0 && Might.Of(none, 20) == 0, "nonsense gives " + none);
        }

        // Of the table by which the usual value was chosen (docs\design\damage-and-death.md, D14). A push of the grapple gives a thing 1500 kg m/s, whatever it weighs.
        static void MightInPlay()
        {
            float Pushed(float heavy, float other) => Might.Push(heavy, 1500 / heavy, other, 1500 / other); Near(MightOf(Pushed(400, 400)), 0.105, 0.01, "two panels, each pushed with the grapple"); Near(MightOf(Pushed(300, 1200)), 0.105, 0.01, "two others of those");
            Near(MightOf(Might.Push(400, 8, 10000, 0.75f)), 0.30, 0.01, "a panel that is blown off, against a drifting piece"); Near(MightOf(Might.Push(1203, 4.1f, 1203, 4.1f)), 0.47, 0.01, "two parts on one tether"); Near(MightOf(Might.Push(1989, 2.95f, 1989, 2.95f)), 0.56, 0.01, "two heavier ones");
            Near(MightOf(Might.Push(5000, 1.42f, 5000, 1.42f)), 0.70, 0.01, "two pieces of 5 t on one tether"); Check(MightOf(Might.Push(14000, 0.75f, 14000, 0.75f)) == 1 && MightOf(Might.Push(48000, 1, 20000, 1)) == 1, "two pieces of the hull that only drift");
        }

        static void MightKept()
        {
            var past = Sams(); past.Squeezed(new Past.Knock { Speed = 5, Push = 5250, By = Hurt.Nobody, Way = new Vec(1, 0, 0) }, 30); Take(past, 30.02, Of(HurtCause.Crushed, 1000)); var death = past.Dying(30.1); Check(death.Last == HurtCause.Crushed && death.Push == 5250 && death.Fast == 5, "between two things: " + death); Check(death.ToString().Contains("5250 kg m/s"), "it isn't in the log: " + death);
            past.Died(30.1); Take(past, 60, Of(HurtCause.Crushed, 1000)); Check(past.Dying(60).Push == 0, "of the last life"); past = Sams(); past.Hit(new Past.Knock { Speed = 15, By = Hurt.Nobody }, 10); Take(past, 10.02, Of(HurtCause.Impact, 60)); Check(past.Dying(10.1).Push == 0, "a wall crushes nobody");
        }

        static void MightFate()
        {
            var stand = FateStand(); var knee = stand.At(Bones.LeftKnee); Fate By(Fate fate, P3 one, P3 other, P3 way, byte might = 131) => Fates.Crushed(fate, Armored(), stand, one, other, way, 5, might);
            var fate = By(Fate.Whole, knee + P3.Ahead * 0.5f, stand.At(Bones.Spine2) - P3.Ahead * 0.6f, P3.Ahead * -1); Check(fate.Any && fate.Crushed != null && fate.Might == 131 && fate.ToString().Contains("51% hard"), fate.ToString()); Check(Limbs.Has(fate.Broken, Limbs.LeftShin) && fate.Gives(Limbs.LeftShin).X < -20, "the knee gives way: " + fate.Gives(Limbs.LeftShin));
            var bytes = FateBytes(fate); var back = FateBack(bytes); Check(back.ToString() == fate.ToString() && back.Might == 131 && back.Crushed.Length == fate.Crushed.Length, "there and back: " + back); for (var i = 0; i < fate.Crushed.Length; i++) { Close(back.Crushed[i].At, fate.Crushed[i].At, 0.001, "its place"); Close(back.Crushed[i].Way, fate.Crushed[i].Way, 0.02, "its way"); }
            // Whoever gets it breaks the same suit from it, and a harder one goes in further.
            BodyShape Suit(Fate of) => Crush.Between(Person(), Armored(), of.Crushed, Might.Share(of.Might)).Shape; BodyShape here = Suit(fate), there = Suit(back); Check(here.At.SequenceEqual(there.At) && here.Tri.SequenceEqual(there.Tri), "another suit from the same bytes");
            float Front(byte might) { var it = Suit(By(Fate.Whole, knee, knee, P3.Ahead * -1, might)); var part = Armored().Parts.Length - 1; return Enumerable.Range(it.Parts[part].First, it.Parts[part].Count).Max(t => it.At[it.Tri[t]].Z); }
            float light = Front(0), middle = Front(128), hard = Front(255); Check(light > middle && middle > hard, "the plate ends at " + light + ", " + middle + " and " + hard);
            var ice = By(new Fate(Coat.Frosted, true), knee + P3.Ahead * 0.5f, knee - P3.Ahead * 0.5f, P3.Ahead * -1); Check(ice.Stiff && ice.Broken == 0 && ice.Crushed != null && ice.Might == 131, "a frozen one bends nowhere: " + ice);
            Check(By(new Fate(gone: true), knee, knee, P3.Ahead).Crushed == null && !By(Fate.Whole, knee, knee, new P3()).Any, "nobody knows from where"); Check(new Fate(might: 9).Might == 0 && FateBytes(new Fate(might: 9)).Length == 1, "nobody else has one");
            foreach (var bad in new[] { new byte[] { 64 }, new byte[] { 64, 0, 0 }, new byte[] { 64, Crush.Most + 1, 0 }, new byte[] { 64, 1, 99, 0, 0, 0, 0, 0, 0, 100, 0, 0, 0 }, new byte[] { 64, 1, 5, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, new byte[] { 64, 1, 5, 0, 0, 0, 0 }, new byte[] { 64, 1, 5, 0, 0, 0, 0, 0, 0, 100, 0, 0 } }) { var refused = false; try { Wire.Parse(bad, Fate.Read); } catch (InvalidDataException) { refused = true; } Check(refused, "taken: " + BitConverter.ToString(bad)); }
        }

        // The bytes of a place throw the dice for its cracks. The dead are said again to whoever comes later, and written beside the save.
        static void MightAgain()
        {
            var dice = new Random(5); float Any(float most) => (float)(dice.NextDouble() * 2 - 1) * most; P3 Turn(float most) => new P3(Any(most), Any(most), Any(most));
            for (var n = 0; n < 2000; n++)
            {
                var gives = new P3[Limbs.Count]; for (var i = 1; i < gives.Length; i++) gives[i] = Turn(100); Met Place() => new Met { Bone = dice.Next(Bones.Count), At = Turn(0.4f), Way = Turn(1).Unit };
                var fate = new Fate(broken: dice.Next(2) == 0 ? 0 : (1 + dice.Next(999)) * 2 & Fates.AllJoints, gives: gives, crushed: Enumerable.Range(0, 1 + dice.Next(Crush.Most)).Select(_ => Place()).ToArray(), might: (byte)dice.Next(256)); var once = FateBack(FateBytes(fate));
                var both = Wire.Write(w => { once.Write(w); w.Write(1234567); }); Check(both.Take(both.Length - 4).SequenceEqual(FateBytes(fate)), "said again it is another one: " + BitConverter.ToString(FateBytes(fate)) + " and " + BitConverter.ToString(both));
                Check(Wire.Parse(both, r => { var it = Fate.Read(r); return r.ReadInt32() == 1234567 && it.ToString() == fate.ToString() && it.Might == fate.Might; }), "it took more or less than its own bytes: " + fate);
            }
        }

        static void MightOldValue()
        {
            var folder = Path.Combine(Path.GetTempPath(), "shipcoop-might-" + Guid.NewGuid().ToString("N")); var file = Path.Combine(folder, SavedValues.FileName); const string Old = "ShipCoop values, 0.55.0 (6ef293eb), 2026-12-29 20:15\r\ndeaths.crushTears = 40 cm, usual 25\r\ndeaths.burns = 8 s, usual 5\r\n"; var day = new DateTime(2026, 12, 31);
            try
            {
                Directory.CreateDirectory(folder); File.WriteAllText(file, Old); Dials.List.Reset(); var saved = new SavedValues(Dials.List, folder, "0.55.0 (0123abcd)"); var said = saved.Read(day); Check(Dials.Deaths.Burns == 8f && Dials.Deaths.CrushHard == 20f, "the others don't count"); Check(said != null && said.Contains("1 from before doesn't count any more"), "what the player reads: " + said);
                saved.Watch(1, day); saved.Watch(9, day); saved.Write(day); Check(File.ReadAllText(file) == Old && Directory.GetFiles(folder).Length == 1, "the file was written: " + File.ReadAllText(file));
            }
            finally { Dials.List.Reset(); if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }
    }
}
