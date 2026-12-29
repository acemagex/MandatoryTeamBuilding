// How near death is, the air that leaves a suit, and which holes are in the visor: src\Core\Dying.cs, Gust.cs and Visor.cs.
using System;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("dying")]
        static void DyingGroup()
        {
            Test("in a career: how near, from what, and how long", DyingInCareer);
            Test("air and blood don't flicker, and being saved shows at once", DyingSteady);
            Test("in Free Play only the clock of a lost limb counts", DyingInFreePlay);
            Test("out of breath in 4 s, and soon well again", DyingBreath);
            Test("air shoots out at first, gets thinner, and ends", GustFalls);
            Test("none in a room with air, and all of it on leaving", GustInRoom);
            Test("all holes of a suit share its air", GustShared);
            Test("a dead body's empty suit stays empty, and a living player's is whole again after a kit", GustWorn);
            Test("the air pushes the other way, and as usual never more than one can steer against", GustPushes);
            Test("a push that is turned up counts, also of one hole alone", GustTurnedUp);
            Test("whoever searches the values for leaking gas finds them", GustFound);
            Test("what was saved with 0.53.0, whose limits were narrower, still counts", GustSaved);
            Test("as thick at any frame rate", GustEven);
            Test("a hole through the visor, and beside it", VisorHit);
        }

        static void DyingInCareer()
        {
            var well = Dying.InCareer(100, 100, 0, 0, 0); Check(well.Of == DyingOf.Nothing && !well.Any && float.IsPositiveInfinity(well.Left), "nothing wrong");
            var hole = Dying.InCareer(75, 100, OpenWounds.Choking, 0, 0.5f); Check(hole.Of == DyingOf.Air && hole.Breathless == 0.5f && !hole.Dead, "a hole: the air"); Near(hole.Near, 0.25, 1e-4, "after a hole"); Near(hole.Left, 30, 1e-3, "seconds after a hole");
            var stump = Dying.InCareer(100, 100, OpenWounds.Choking, 4, 0); Check(stump.Of == DyingOf.Blood, "a stump takes more than the air"); Near(stump.Left, 100 / 6.5, 1e-3, "seconds with a stump");
            var leaks = Dying.InCareer(100, 100, 0, 4, 0, 15); Check(leaks.Of == DyingOf.Blood, "it bleeds while the air leaks"); Near(leaks.Left, 15 + 40 / 6.5, 1e-3, "seconds, with the choking that comes"); Near(Dying.InCareer(40, 100, 0, 4, 0, 15).Left, 10, 1e-3, "dead before that");
            var torn = Dying.InCareer(75, 100, 0, 0, 0, 15); Check(torn.Of == DyingOf.Health && float.IsPositiveInfinity(torn.Left), "a hole takes no life before the air is gone");
            var room = Dying.InCareer(50, 100, 0, 4, 0); Check(room.Of == DyingOf.Blood, "it bleeds in a room with air too"); Near(room.Left, 12.5, 1e-3, "seconds in a room");
            var hurt = Dying.InCareer(50, 100, 0, 0, 0); Check(hurt.Of == DyingOf.Health && float.IsPositiveInfinity(hurt.Left), "hurt, and nothing takes more"); Near(hurt.Near, 0.5, 1e-4, "half");
            var last = Dying.InCareer(0, 100, OpenWounds.Choking, 0, 1); Check(last.Near < 1 && last.Left == 0 && !last.Dead, "1 is only for the dead"); var dead = last.Dies(); Check(dead.Near == 1 && dead.Dead && dead.Of == DyingOf.Air && dead.Left == 0, "dead, of the same");
            Check(Dying.InCareer(50, 0, 0, 0, 0).Near == 0 && Dying.InCareer(140, 100, 0, 0, 0).Near == 0, "odd numbers");
        }

        static void DyingSteady()
        {
            Check(Dying.Steady(DyingOf.Blood, DyingOf.Air, 0.5f) == DyingOf.Air && Dying.Steady(DyingOf.Blood, DyingOf.Air, 1.1f) == DyingOf.Blood, "air to blood"); Check(Dying.Steady(DyingOf.Air, DyingOf.Nothing, 0) == DyingOf.Air, "begins at once");
            Check(Dying.Steady(DyingOf.Health, DyingOf.Air, 0) == DyingOf.Health && Dying.Steady(DyingOf.Nothing, DyingOf.Blood, 0) == DyingOf.Nothing, "saved at once");
        }

        static void DyingInFreePlay()
        {
            var w = new OpenWounds(); w.Add(1, 0, 90); var hole = Dying.InFreePlay(w.Since(100), 15, 0.7f); Check(hole.Of == DyingOf.Nothing && hole.Near == 0 && float.IsPositiveInfinity(hole.Left) && hole.Any, "a hole only takes the breath");
            w.Add(2, 1, 100); w.Add(3, 2, 104); var limb = Dying.InFreePlay(w.Since(105), 15, 1); Check(limb.Of == DyingOf.Blood, "a lost limb"); Near(limb.Near, 1 / 3.0, 1e-4, "a third of the time, from the first limb"); Near(limb.Left, 10, 1e-3, "seconds left");
            var late = Dying.InFreePlay(w.Since(130), 15, 1); Check(late.Near < 1 && late.Left == 0, "over, and not dead before the short death says so"); w.NewLife(); Check(w.Since(130) < 0, "a new life");
        }

        static void DyingBreath()
        {
            var b = 0f; for (var t = 0f; t < 2; t += 0.02f) b = Dying.Breath(b, true, 0.02f); Near(b, 0.5, 0.01, "after 2 s"); for (var t = 0f; t < 5; t += 0.02f) b = Dying.Breath(b, true, 0.02f); Check(b == 1, "no more than all of it");
            for (var t = 0f; t < 0.4f; t += 0.02f) b = Dying.Breath(b, false, 0.02f); Check(b == 0, "back within a third of a second");
        }

        static void GustFalls()
        {
            var suit = new SuitAir(); var g = new Gust(); g.Step(suit, false); Check(g.Now == 1, "all of it at once"); var was = 1f;
            for (var t = 0.02f; t < 60; t += 0.02f)
            {
                suit.Step(0.02f, 5); g.Step(suit, false); Check(g.Now < was || g.Now == 0, "it only gets less, at " + t); was = g.Now;
                if (t < 0.9f) Check(g.Now > 0.7f, "strong at " + t + ": " + g.Now); if (t > 4 && t < 4.9f) Check(g.Now > 0 && g.Now < 0.13f, "thin at " + t + ": " + g.Now); if (t > 5.05f) Check(g.Now == 0 && g.Out(1) == 0, "nothing is left at " + t);
            }
        }

        static void GustInRoom()
        {
            var suit = new SuitAir(); var g = new Gust(); for (var t = 0f; t < 30; t += 0.1f) { g.Step(suit, true); Check(g.Now == 0 && g.Out(0.1f) == 0, "in a room"); }
            g.Step(suit, false); Check(g.Now == 1, "on leaving"); for (var t = 0f; t < 2.5f; t += 0.02f) suit.Step(0.02f, 5); g.Step(suit, true); Check(g.Now == 0, "back inside"); g.Step(suit, false); Near(g.Now, 0.397, 0.01, "outside again: what was left");
        }

        static void GustShared()
        {
            var suit = new SuitAir(); Gust first = new Gust(), behind = new Gust(), second = new Gust(); first.Step(suit, false); behind.Step(suit, false, Gust.Behind); Check(first.Now > behind.Now && behind.Now > 0, "weaker where the beam came out");
            for (var t = 0f; t < 4; t += 0.02f) suit.Step(0.02f, 5); first.Step(suit, false); second.Step(suit, false); Check(second.Now == first.Now && second.Now < 0.15f, "a second hole gets what is left: " + second.Now);
            for (var t = 0f; t < 1.1f; t += 0.02f) suit.Step(0.02f, 5); first.Step(suit, false); second.Step(suit, false); Check(first.Now == 0 && second.Now == 0, "and they end together"); suit = new SuitAir(); suit.Step(1, 0); Check(suit.Now == 0, "a time of nothing");
        }

        static void GustWorn()
        {
            const int Me = 1, Body = -3; const bool Alive = true, Dead = false; var all = new WornSuits(); WornSuit At(int suit, bool alive, float now) { all.Forget(now); return all.Of(suit, Me, alive, now); }
            void Blows(int suit, WornSuit its, float from, float to) { for (var t = from; t < to; t += 0.1f) { all.Keep(suit, its, t); its.Air.Step(0.1f, 15); } }
            var first = At(Me, Alive, 0); Blows(Me, first, 0, 5); Check(At(Me, Alive, 5) == first, "a second hole is in the same suit"); Blows(Me, first, 5, 8);
            var body = At(Body, Dead, 8); Check(body == first && body.Air.Left < 0.5f, "whoever dies takes along what is left"); Blows(Body, body, 8, 28); Check(body.Air.Now == 0, "empty");
            Check(At(Me, Alive, 28) != first, "a new life has a new suit"); Check(At(Body, Dead, 28.2f) == body, "cut again at once"); Check(At(Body, Dead, 300) == body, "and long after the last drop: still the empty one");
            var mended = At(Me, Alive, 300); all.Keep(Me, mended, 300); Check(At(Me, Alive, 300.4f) == mended, "one frame that took long is no kit"); Check(At(Me, Alive, 301) != mended, "after a kit the suit is whole");
            var other = At(-9, Dead, 400); Check(other != body && other.Air.Now == 1, "whoever dies without a wound has a full suit, and the first cut opens it"); all.Clear(); Check(At(Body, Dead, 400) != body, "nothing is kept for the next ship");
        }

        static void GustEven()
        {
            int In(float frame) { var suit = new SuitAir(); var g = new Gust(); var all = 0; for (var i = 0; i < (int)Math.Round(3 / frame); i++) { suit.Step(frame, 5); g.Step(suit, false); all += g.Out(frame); } return all; }
            var many = new[] { 1 / 30f, 1 / 60f, 1 / 144f }.Select(In).ToArray(); Check(many.Max() - many.Min() <= 5 && many.Min() > 60, "puffs in 3 s: " + string.Join(", ", many)); Check(new Gust().Out(1) == 0, "none before it began");
            var slow = new Gust(); slow.Step(new SuitAir(), false); Check(slow.Out(0.5f) <= 6, "a long frame isn't made up for");
        }

        // What a player gets in all, in m/s, from jets that go these ways, with the values as they are.
        static P3 Pushed(float frame, bool stump, params P3[] ways)
        {
            var suit = new SuitAir(); var speed = new P3(); float most = Dials.Wounds.AirMost, lasts = Dials.Wounds.AirLasts;
            for (var t = 0f; t < lasts + 3; t += frame)
            {
                suit.Step(frame, lasts); var all = new P3(); var strongest = 0f; foreach (var way in ways) { var one = Gust.Push(way, stump, suit.Now); all += one; strongest = Math.Max(strongest, one.Length); }
                all = Gust.Together(all, strongest); Check(all.Length <= most + 1e-4f && all.Length < 1.75f, "stronger than a suit's thrust: " + all.Length); speed += all * frame;
            }
            return speed;
        }

        static void GustPushes()
        {
            foreach (var frame in new[] { 1 / 30f, 1 / 144f })
            {
                var hole = Pushed(frame, false, P3.Ahead); Near(hole.Z, -4.5, 0.05, "a hole, the other way: the 4.5 m/s that the value's text names"); Check(Math.Abs(hole.X) + Math.Abs(hole.Y) < 1e-4f, "and straight"); Near(Pushed(frame, true, P3.Up * 7).Y, -7.71, 0.08, "a stump, however long that arrow is");
                Near(Pushed(frame, false, P3.Ahead, P3.Ahead).Z, -9, 0.1, "two holes add up"); Check(Pushed(frame, false, P3.Ahead, -P3.Ahead).Length < 1e-4f, "from both sides, nothing"); Check(Pushed(frame, true, P3.Up, P3.Up, P3.Up, P3.Up).Length < Dials.Wounds.AirLasts * 1.6f, "four stumps are held back");
            }
        }

        static void GustTurnedUp()
        {
            void Turn(Dial dial, float value) { var refused = Dials.List.Turn(dial, value); Check(refused == null, dial.Key + " at " + value + " was refused: " + refused); }
            float Of(int holes) { var all = new P3(); for (var i = 0; i < holes; i++) all += Gust.Push(P3.Ahead, false, 1); return Gust.Together(all, Gust.Push(P3.Ahead, false, 1).Length).Length; }
            Near(Of(1), 0.7, 1e-4, "one hole"); Near(Of(2), 1.4, 1e-4, "two"); Near(Of(3), 1.6, 1e-4, "three are held back");
            try
            {
                Turn(Dials.Wounds.AirHole, 5); Near(Of(1), 5, 1e-4, "one hole alone, turned up"); Near(Of(3), 5, 1e-4, "three of those give no more than one"); Turn(Dials.Wounds.AirMost, 8); Near(Of(3), 8, 1e-4, "until all together is turned up too");
                Turn(Dials.Wounds.AirLasts, 120); var suit = new SuitAir(); for (var t = 0; t < 60; t++) suit.Step(1, Dials.Wounds.AirLasts); Near(suit.Now, 0.397, 0.01, "half of two minutes"); for (var t = 0; t < 61; t++) suit.Step(1, Dials.Wounds.AirLasts); Check(suit.Now == 0, "over after two minutes");
            }
            finally { Dials.List.Reset(); }
        }

        // The owner spoke of "gas" and "perforated", and hadn't found these values among the others (27 December 2026).
        static void GustFound()
        {
            var page = new DialPage(Dials.List, 100); Dial[] pushes = { Dials.Wounds.AirHole, Dials.Wounds.AirStump, Dials.Wounds.AirMost, Dials.Wounds.AirLasts }, hole = { Dials.Wounds.AirHole, Dials.Wounds.AirLasts };
            void Finds(string search, Dial[] want) { page.Look(search); foreach (var dial in want) Check(page.Found.Contains(dial), "searching \"" + search + "\" doesn't find " + dial.Key); }
            foreach (var word in new[] { "gas", "leak", "air" }) Finds(word, pushes); foreach (var word in new[] { "perforated", "hole", "suit" }) Finds(word, hole); Finds("velocity", new[] { Dials.Wounds.AirHole });
        }

        // Lines as 0.53.0 wrote them, with its usual values and at both ends of its limits. The first text also has the values that the owner had changed by then.
        static void GustSaved()
        {
            const string First = "ShipCoop values, 0.53.0 (00000000), 2026-12-27 00:30"; var list = Dials.List; Dial hole = Dials.Wounds.AirHole, stump = Dials.Wounds.AirStump, most = Dials.Wounds.AirMost, lasts = Dials.Wounds.AirLasts;
            void Reads(string[] lines, params (Dial Dial, float Value, float Usual)[] want)
            {
                Check(list.Load(First + "\r\n" + string.Join("\r\n", lines) + "\r\n"), "not taken for a set"); Check(list.Left.Count == 0, "doesn't count: " + string.Join("; ", list.Left.Select(l => l.Line + ": " + l.Why)));
                foreach (var one in want) Check(one.Dial == one.Value && one.Dial.Own == one.Value && one.Dial.Then == one.Usual, one.Dial.Key + " is " + one.Dial.Now + ", and its usual one was " + one.Dial.Then);
                var again = list.Text("0.54.0").Split('\n').Select(l => l.Trim()).ToArray(); foreach (var line in lines) Check(again.Contains(line), "not written as it was: " + line + "\n" + string.Join("\n", again));
            }
            try
            {
                Reads(new[] { "wounds.airHole = 1.5 m/s\u00b2, usual 0.7", "wounds.airLasts = 12 s, usual 5", "wounds.airMost = 1.7 m/s\u00b2, usual 1.6", "wounds.airStump = 1.6 m/s\u00b2, usual 1.2", "bodies.cuts = 5, usual 3", "bodies.holes = 10, usual 6", "bodies.kept = 10, usual 8",
                    "bodies.leaves = 60 s, usual 5", "bodies.limbsKept = 20, usual 8", "bodies.pieces = 200, usual 100", "cutters.burn = 0.5 s, usual 1", "cutters.near = 30.5 cm, usual 15" }, (hole, 1.5f, 0.7f), (lasts, 12, 5), (most, 1.7f, 1.6f), (stump, 1.6f, 1.2f));
                Reads(new[] { "wounds.airHole = 0 m/s\u00b2, usual 0.7", "wounds.airLasts = 0.5 s, usual 5", "wounds.airMost = 0 m/s\u00b2, usual 1.6", "wounds.airStump = 0 m/s\u00b2, usual 1.2" }, (hole, 0, 0.7f), (lasts, 0.5f, 5), (most, 0, 1.6f), (stump, 0, 1.2f));
                Reads(new[] { "wounds.airHole = 1.6 m/s\u00b2, usual 0.7", "wounds.airLasts = 20 s, usual 5", "wounds.airStump = 0.1 m/s\u00b2, usual 1.2" }, (hole, 1.6f, 0.7f), (lasts, 20, 5), (most, 1.6f, 1.6f), (stump, 0.1f, 1.2f));
            }
            finally { list.Reset(); }
        }

        static void VisorHit()
        {
            var shell = Tube(SuitPart.Helmet, new[] { new P3(0, 1.5f, 0), new P3(0, 1.8f, 0) }, 0.12f, (p, s, i) => { }); var glass = Sheet(SuitPart.Helmet, new P3(-0.1f, 1.55f, 0.15f), P3.Right * 0.2f, P3.Up * 0.2f, 4, 4);
            var lamp = Sheet(SuitPart.Helmet, new P3(0.1f, 1.7f, 0.2f), P3.Right * 0.03f, P3.Up * 0.03f, 1, 1); var chest = Sheet(SuitPart.Plate, new P3(-0.2f, 1, 0.3f), P3.Right * 0.4f, P3.Up * 0.4f, 1, 1);
            var suit = BodyShape.Join(new[] { shell, chest, lamp, glass }); Check(Visor.PieceOf(suit) == 3, "the visor is piece " + Visor.PieceOf(suit));
            P3 face = new P3(0.02f, 1.63f, 0), top = P3.Up; Check(Visor.Hit(suit, face + P3.Ahead * 0.6f, -P3.Ahead), "into the face"); Check(Visor.Hit(suit, face - P3.Ahead * 0.6f, P3.Ahead * 3), "in at the back, out through the face");
            Check(!Visor.Hit(suit, face + P3.Right * 0.6f, -P3.Right), "through both ears"); Check(!Visor.Hit(suit, face + top * 0.6f, -top), "from above"); Check(!Visor.Hit(suit, face + P3.Ahead * 0.6f, P3.Ahead), "away from it"); Check(!Visor.Hit(suit, face + P3.Ahead * 0.6f, new P3()), "no way at all");
            Check(!Visor.Hit(suit, new P3(0.02f, 1.2f, 0.6f), -P3.Ahead), "through the chest"); Check(Visor.PieceOf(BodyShape.Join(new[] { chest })) == -1 && !Visor.Hit(BodyShape.Join(new[] { chest }), face + P3.Ahead * 0.6f, -P3.Ahead), "a suit without a helmet");
        }
    }
}
