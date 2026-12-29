// Which wounds bleed, for how long, and what is heard of them (src\Core\Bleeding.cs).
using System;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("bleeding")]
        static void Bleeding_()
        {
            Test("every wound tears the suit, and that is all there is to hear at Off", BleedingTests.Heard_);
            Test("a patch kit closes a living player's wounds, up to one", BleedingTests.Closed);
            Test("a new limb takes its own wounds along, and no others", BleedingTests.Healed);
            Test("a med kit stops the stumps of now, and closes nothing", BleedingTests.Stops);
            Test("a stump bleeds in beats until its player dies, then it drips for a while", BleedingTests.Dies);
            Test("what happens to one body at once is heard once", BleedingTests.Once);
            Test("the first blood waits for the piece, but not for ever", BleedingTests.Waits);
            Test("all wounds of one suit lose the same air, and each of the dead has a suit of their own", BleedingTests.Suits);
            Test("there are never too many", BleedingTests.Many);
        }
    }

    static class BleedingTests
    {
        static readonly object sOne = new object(), sOther = new object();
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

        static OpenWound New(Spill is_, int bone, int number = 1, int player = 1, bool dead = false) => new OpenWound { Is = is_, Bone = bone, Number = number, Player = player, Dead = dead };

        static Bleeding With(params OpenWound[] all) { Dials.List.Reset(); var b = new Bleeding(); foreach (var w in all) b.Add(w); return b; }
        static string Left(Bleeding b) => string.Join(" ", b.Open.Select(w => w.Number));

        public static void Heard_()
        {
            foreach (var is_ in new[] { Spill.Hole, Spill.Stump, Spill.Saw, Spill.Limb })
                foreach (var bone in new[] { Bones.Head, Bones.LeftElbow, Bones.Spine2 })
                    foreach (var dead in new[] { false, true })
                    {
                        var all = Bleeding.Sounds(New(is_, bone, dead: dead));
                        var off = SoundList.At(Gore.Off, all);
                        Check(off.Length == 1 && (off[0] == Heard.Tear || off[0] == Heard.LongTear), is_ + " at Off: " + string.Join(" ", off));
                        Check(SoundList.At(Gore.Reduced, all).All(h => h == Heard.Tear || h == Heard.LongTear || h == Heard.DryCrack || h == Heard.Burst), is_ + " at Reduced: " + string.Join(" ", SoundList.At(Gore.Reduced, all)));
                    }
            Check(Bleeding.Sounds(New(Spill.Hole, Bones.Head)).Contains(Heard.Break) && !Bleeding.Sounds(New(Spill.Hole, Bones.Spine2)).Contains(Heard.Break), "only a hole in the head breaks a bone");
            Check(Bleeding.First(New(Spill.Hole, Bones.Head)) == Spill.Head && Bleeding.First(New(Spill.Hole, Bones.LeftHip)) == Spill.Hole && Bleeding.First(New(Spill.Stump, Bones.LeftHip)) == Spill.Stump, "a head bleeds more");
        }

        public static void Closed()
        {
            var b = With(New(Spill.Hole, Bones.Spine2, 1), New(Spill.Stump, Bones.LeftHip, 2), New(Spill.Hole, Bones.Spine2, 3), New(Spill.Hole, Bones.Spine2, 1, 2), New(Spill.Hole, Bones.Spine2, 1, 1, true));
            b.Close(1, 2);
            Check(b.Open.Count == 3 && b.Open.Count(w => w.Player == 1 && !w.Dead) == 1, "after a kit: " + Left(b));
            b.Close(1, int.MaxValue);
            Check(b.Open.Count == 2 && b.Open.Any(w => w.Player == 2) && b.Open.Any(w => w.Dead), "in the next life: " + Left(b));
            var again = New(Spill.Stump, Bones.LeftHip, 2); b.Add(again);
            Check(again.Here == 6 && b.Open.Select(w => w.Here).Distinct().Count() == 3, "its stains count as those of an earlier life: " + again.Here);
        }

        // The dead can have a wound with the same number.
        public static void Healed()
        {
            var b = With(New(Spill.Hole, Bones.RightElbow, 1), New(Spill.Hole, Bones.Spine2, 2), New(Spill.Stump, Bones.RightElbow, 3), New(Spill.Hole, Bones.Spine2, 1, 2), New(Spill.Hole, Bones.RightElbow, 3, 1, true));
            b.Heal(1, new[] { 1, 3 }); Check(Left(b) == "2 1 3" && b.Open[1].Player == 2 && b.Open[2].Dead, "the hole in the arm and the stump are gone, and no others: " + Left(b)); b.Heal(1, new[] { 99 }); Check(b.Open.Count == 3, "nothing of theirs");
        }

        public static void Stops()
        {
            var b = With(New(Spill.Hole, Bones.Spine2, 1), New(Spill.Stump, Bones.LeftHip, 2), New(Spill.Stump, Bones.LeftHip, 2, 2), New(Spill.Stump, Bones.LeftHip, 2, 1, true));
            b.Stop(1, 2); Check(b.Open.Count == 4 && b.Open.Count(w => w.Dry) == 1 && b.Open.Single(w => w.Dry).Is == Spill.Stump && b.Open.Single(w => w.Dry).Player == 1, "dry: " + b.Open.Count(w => w.Dry) + ", open: " + Left(b));
            b.Add(New(Spill.Stump, Bones.LeftElbow, 3)); Check(!b.Open[4].Dry, "a later one bleeds");
        }

        public static void Dies()
        {
            var w = New(Spill.Stump, Bones.LeftHip); var b = With(w);
            Check(Bleeding.GoesOn(w) == Spill.Stump, "no beats");
            for (var i = 0; i < 300; i++) b.Step(0.1f);
            Check(b.Open.Count == 1, "a living player's stump closes by itself");
            w = New(Spill.Stump, Bones.LeftHip); b = With(w);
            b.Step(5); w.Dead = true;
            Check(Bleeding.GoesOn(w) == Spill.Hole, "the heart goes on");
            b.Step(Dials.Blood.DropsAfter - 5.5f); Check(b.Open.Count == 1, "it ends too soon");
            b.Step(1); Check(b.Open.Count == 0, "the dead bleed without end");
        }

        public static void Waits()
        {
            var one = New(Spill.Saw, Bones.Spine1); var b = With(one);
            Check(!Bleeding.Comes(one, false) && Bleeding.Comes(one, true), "it doesn't wait for the piece, or longer than for that");
            b.Step(2); Check(!Bleeding.Comes(one, false), "it doesn't wait long enough for a cut in two on a slow PC"); b.Step(1.5f); Check(Bleeding.Comes(one, false), "without a piece it never bleeds");
        }

        public static void Suits()
        {
            int one = Bleeding.Suit(New(Spill.Stump, Bones.LeftElbow, 2)), other = Bleeding.Suit(New(Spill.Hole, Bones.Spine2, 2, 2));
            Check(one == Bleeding.Suit(New(Spill.Hole, Bones.Spine2, 70)) && one != other, "the living: " + one + " and " + other);
            int body = Bleeding.Suit(New(Spill.Hole, Bones.Spine2, 64 * 5 + 1, dead: true)), next = Bleeding.Suit(New(Spill.Saw, Bones.Spine1, 64 * 6 + 1, dead: true));
            Check(body == Bleeding.Suit(New(Spill.Saw, Bones.Spine1, 64 * 5 + 2, dead: true)) && body != next, "the dead: " + body + " and " + next);
            Check(Bleeding.Suit(New(Spill.Hole, Bones.Spine2, 1, 0, true)) < 0 && Bleeding.Suit(New(Spill.Hole, Bones.Spine2, 1, 0)) >= 0, "one of the dead has the suit of somebody alive");
        }

        public static void Once()
        {
            var b = With();
            Check(b.IsHeard(sOne, 10) && !b.IsHeard(sOne, 10) && !b.IsHeard(sOne, 10.1), "one cut is heard twice");
            Check(b.IsHeard(sOther, 10.1) && b.IsHeard(sOther, 10.4), "the next one isn't heard");
        }

        public static void Many()
        {
            var b = With();
            for (var i = 1; i <= Bleeding.Most + 5; i++) b.Add(New(Spill.Hole, Bones.Spine2, i));
            Check(b.Open.Count == Bleeding.Most && b.Open[0].Number == 6, b.Open.Count + ", from " + b.Open[0].Number);
        }
    }
}
