// Tests the messages about changes to the ship, without the game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("changes")]
        static void ChangeTests()
        {
            Test("cuts round trip", CutsRoundTrip);
            Test("bad cuts are refused", BadCuts);
            Test("lost parts round trip, bad ones refused", LostParts);
            Test("broken joints and burning round trip, bad ones refused", Loose);
            Test("movement round trip, bad ones refused", Movement);
            Test("joined parts round trip, and the right ones come loose", JoinedParts);
            Test("fires and the air in rooms round trip, bad ones refused", FiresAndAir);
            Test("cold, leaks and radioactive clouds round trip, bad ones refused", ColdAndClouds);
            Test("piece names are steady and don't clash", NamesDontClash);
            Test("parts with the same id are told apart", SameIds);
            Test("changes are made once and in order", InOrder);
            Test("a missing change is asked for", OneIsMissing);
            Test("long messages go out in pieces, and a slow line isn't a dead one", InPieces);
            Test("waiting in the menu keeps every change, and doesn't pile up movement", WaitingOutside);
            Test("coming back while the host cuts takes every change once, from the first on", ComingBackToChanges);
            Test("cuts travel, and only the host can announce them", CutsTravel);
            Test("stickers travel, and bad ones are refused", StickersTravel);
        }

        static Split ASplit(ulong part, int slices, int pieces)
        {
            return new Split
            {
                Part = part, Tangents = true, Gap = 0.02f, Point = new Vec(1, 2, 3), ImpactDirection = new Vec(0, 0, 1),
                Slices = Enumerable.Range(0, slices).Select(i => new Slice { Point = new Vec(i, 0, 0), Normal = new Vec(0, 1, 0), Tangent = new Vec(1, 0, 0) }).ToArray(),
                Push = new Force { Amount = 5, Mode = 1 }, Impact = new Force { Amount = 2, Mode = 5 }, Vaporize = new[] { 0.1f, 0.2f, 0.3f, 0.4f },
                Pieces = Enumerable.Range(0, pieces).Select(i => new Piece { Center = new Vec(i, 1, 1), Size = new Vec(1, 1, i) }).ToArray()
            };
        }

        static void CutsRoundTrip()
        {
            var done = new CutsDone { Visit = 4, Step = 9, Splits = new[] { ASplit(1, 1, 2), ASplit(ulong.MaxValue, 5, 6) } };
            done.Splits[1].Tangents = false;
            for (var i = 0; i < 5; i++) done.Splits[1].Slices[i].Tangent = new Vec();
            var bytes = done.ToBytes();
            var back = CutsDone.From(bytes);
            Check(back.ToBytes().SequenceEqual(bytes), "changed");
            var s = back.Splits[1];
            Check(back.Visit == 4 && back.Step == 9 && s.Part == ulong.MaxValue && s.Slices.Length == 5 && s.Slices[3].Point.X == 3 && s.Vaporize[3] == 0.4f && s.Impact.Mode == 5 && s.Pieces[5].Size.Z == 5, "wrong values");
            var request = CutRequest.From(new CutRequest { Visit = 4, Split = ASplit(7, 1, 0) }.ToBytes());
            Check(request.Visit == 4 && request.Split.Part == 7 && request.Split.Point.Z == 3, "request");
            Check(new Piece { Center = new Vec(1, 1, 1) }.Like(new Piece { Center = new Vec(1.001f, 1, 1) }), "tiny difference");
            Check(!new Piece { Center = new Vec(1, 1, 1) }.Like(new Piece { Center = new Vec(1.1f, 1, 1) }), "real difference");
            Check(!new Piece { Center = new Vec(float.NaN, 1, 1) }.Like(new Piece { Center = new Vec(1, 1, 1) }), "NaN");
        }

        static void RefuseCut(Action<Split> spoil, string what)
        {
            var split = ASplit(7, 1, 0);
            spoil(split);
            Throws(() => CutRequest.From(new CutRequest { Visit = 1, Split = split }.ToBytes()), what);
        }

        static void BadCuts()
        {
            RefuseCut(s => s.Part = 0, "no part");
            RefuseCut(s => s.Slices = new Slice[0], "no slices");
            RefuseCut(s => s.Slices = ASplit(1, 65, 0).Slices, "too many slices");
            RefuseCut(s => s.Slices[0].Normal = new Vec(), "no direction");
            RefuseCut(s => s.Slices[0].Point = new Vec(float.NaN, 0, 0), "NaN point");
            RefuseCut(s => s.Gap = -1, "negative gap");
            RefuseCut(s => s.Gap = float.NaN, "NaN gap");
            RefuseCut(s => s.Push.Amount = float.PositiveInfinity, "endless force");
            RefuseCut(s => s.Push.Mode = 3, "unknown kind of force");
            RefuseCut(s => s.Vaporize[2] = float.NaN, "NaN limit");
            RefuseCut(s => s.Pieces = new Piece[1], "a request with pieces");
            Throws(() => CutsDone.From(new CutsDone { Visit = 1, Step = 1 }.ToBytes()), "no cuts");
            var good = new CutsDone { Visit = 1, Step = 1, Splits = new[] { ASplit(1, 2, 3) } }.ToBytes();
            for (var length = 0; length < good.Length; length++) { var cut = good.Take(length).ToArray(); Throws(() => CutsDone.From(cut), "cut short at " + length); }
            Throws(() => CutsDone.From(good.Concat(new byte[1]).ToArray()), "long");
        }

        static void LostParts()
        {
            var back = PartsGone.From(new PartsGone { Visit = 2, Step = 3, Why = Gone.Barge, Parts = new ulong[] { 5, 6 } }.ToBytes());
            Check(back.Visit == 2 && back.Step == 3 && back.Why == Gone.Barge && back.Parts.SequenceEqual(new ulong[] { 5, 6 }), "changed");
            Throws(() => PartsGone.From(new PartsGone { Why = (Gone)4, Parts = new ulong[1] }.ToBytes()), "unknown reason");
            Throws(() => PartsGone.From(new PartsGone().ToBytes()), "nothing lost");
            var bytes = new PartsGone { Parts = new ulong[2] }.ToBytes();
            BitConverter.GetBytes(int.MaxValue).CopyTo(bytes, 9);
            Throws(() => PartsGone.From(bytes), "huge count");
        }

        static void Loose()
        {
            var j = JointsBroken.From(new JointsBroken { Visit = 1, Step = 2, Part = 3, Keep = new ulong[] { 4, 5 } }.ToBytes());
            Check(j.Visit == 1 && j.Step == 2 && j.Part == 3 && !j.All && j.Keep.SequenceEqual(new ulong[] { 4, 5 }), "joints changed");
            Throws(() => JointsBroken.From(new JointsBroken().ToBytes()), "no part");
            Throws(() => JointsBroken.From(new JointsBroken { Part = 1, All = true, Keep = new ulong[1] }.ToBytes()), "all but some");
            var b = Burning.From(new Burning { Visit = 1, Part = 2, Amount = 3, Max = 4 }.ToBytes());
            Check(b.Visit == 1 && b.Part == 2 && b.Amount == 3 && b.Max == 4, "burning changed");
            Throws(() => Burning.From(new Burning { Part = 2, Amount = float.NaN, Max = 4 }.ToBytes()), "NaN");
            Throws(() => Burning.From(new Burning { Part = 2, Max = 0 }.ToBytes()), "no limit");
        }

        static void Movement()
        {
            var moves = new Travel { Visit = 2, Time = 8.5, Number = 65535, By = 3, Nth = 2, Whole = true, Took = 60000, Groups = new[] { new Move { Part = 3, Parts = 12, At = new Vec(1, 2, 3), Qw = 1, Speed = new Vec(4, 5, 6), Spin = new Vec(7, 8, 9), Middle = new Vec(-1, -2, -3), Shape = 70000, Turn = 80000, Flags = Travel.Coasts }, new Move { Part = 4, Qx = 1 } } };
            var back = Travel.From(moves.ToBytes());
            Check(back.Visit == 2 && back.Time == 8.5 && back.Number == 65535 && back.By == 3 && back.Nth == 2 && back.Whole && back.Took == 60000 && back.Groups.Length == 2, "changed");
            for (var i = 0; i < 2; i++)
            {
                Move a = moves.Groups[i], b = back.Groups[i];
                Check(a.Part == b.Part && a.Parts == b.Parts && a.Shape == b.Shape && a.Turn == b.Turn && a.Flags == b.Flags && a.Middle.Equals(b.Middle), "changed what may not be rounded");
                Check(a.At.Minus(b.At).Size() < 0.002 && a.Speed.Minus(b.Speed).Size() < 0.004 && Worst(a.Spin, b.Spin) < 0.00801 && Math.Abs(a.Qx - b.Qx) + Math.Abs(a.Qw - b.Qw) < 0.0002, "rounded too much");
            }
            Check(moves.ToBytes().Length == Travel.Header + 2 * Travel.Size, "the size it is said to have");
            Check(Travel.From(new Travel().ToBytes()).Groups.Length == 0, "one that only says that everything goes on");
            moves.By = Session.MaxPlayers; Throws(() => Travel.From(moves.ToBytes()), "nobody's"); moves.By = 3;
            moves.Groups[1].Shape = -1; Throws(() => Travel.From(moves.ToBytes()), "before the first change"); moves.Groups[1].Shape = 0;
            moves.Groups[1].Qx = 0; var none = Travel.From(moves.ToBytes()).Groups[1]; Check(none.Qw * none.Qw + none.Qx * none.Qx + none.Qy * none.Qy + none.Qz * none.Qz > 0.99, "no rotation");
            Throws(() => Travel.From(new Travel { Groups = Enumerable.Repeat(new Move { Part = 1, Qw = 1 }, Travel.MostGroups + 1).ToArray() }.ToBytes()), "more than fits in a packet");
            var bytes = new Travel().ToBytes(); bytes[Travel.Header - 1] = 3;
            Throws(() => Travel.From(bytes), "says there is more than there is");
        }

        // Ten minutes in the menu while the host takes the ship apart, then in.
        static void WaitingOutside()
        {
            var early = new Early();
            var log = new ShipLog(7);
            for (var second = 0; second < 600; second++)
            {
                for (var i = 0; i < 10; i++) early.Keep(new Frame { Type = Msg.Moves, Loose = true, Body = new Travel { Visit = 7, Number = 1, Time = second + i * 0.1, Groups = new[] { new Move { Part = 3, Qw = 1 } } }.ToBytes() });
                // Two parts that come to rest again and again. What is said for certain counts, but only the last time.
                early.Keep(new Frame { Type = Msg.Moves, At = second + 0.5, Body = new Travel { Visit = 7, By = 1, Time = second, Groups = new[] { new Move { Part = (ulong)(second % 2 + 5), At = new Vec(second, 0, 0), Shape = second / 10, Qw = 1 } } }.ToBytes() });
                early.Keep(new Frame { Type = Msg.Hazards, Body = new HazardsNow { Visit = 7, Burning = new[] { (ulong)second + 1 } }.ToBytes() });
                early.Keep(new Frame { Type = Msg.Cold, Body = new ColdNow { Visit = 7, Frozen = new[] { (ulong)second + 1 } }.ToBytes() });
                early.Keep(new Frame { Type = Msg.Safe, Body = new PartsGone { Visit = 7, Parts = new[] { (ulong)second } }.ToBytes() });
                for (var i = 0; i < 20; i++) early.Keep(Melting((ulong)(second % 3 + 20), second + i * 0.05f));
                if (second % 10 == 0) early.Keep(new Frame { Type = Msg.Gone, Body = log.Add(Msg.Gone, step => new PartsGone { Visit = 7, Step = step, Parts = new[] { (ulong)second + 100 } }.ToBytes()) });
            }
            Check(early.Count == 68, early.Count + " messages kept");
            var mine = new Row(7);
            var all = early.Take();
            foreach (var f in all.Where(f => f.Type == Msg.Gone)) Check(mine.Take(7, PartsGone.From(f.Body).Step), "a change twice");
            Check(mine.Made == 60 && early.Count == 0, "changes");
            var rested = all.Where(f => f.Type == Msg.Moves).OrderBy(f => f.At).ToArray();
            Check(rested.Length == 2 && Array.IndexOf(all, rested[0]) > 0 && rested[1].At == 599.5, "where they came to rest: " + rested.Length);
            var last = Travel.From(rested[1].Body);
            Check(last.By == 1 && last.Number == 0 && last.Time == 599 && last.Groups.Single().Part == 6 && last.Groups[0].At.X == 599 && last.Groups[0].Shape == 59, "not where they came to rest last");
            Check(HazardsNow.From(all.Single(f => f.Type == Msg.Hazards).Body).Burning[0] == 600 && ColdNow.From(all.Single(f => f.Type == Msg.Cold).Body).Frozen[0] == 600 && PartsGone.From(all.Single(f => f.Type == Msg.Safe).Body).Parts[0] == 599, "not the newest");
            var burns = all.Where(f => f.Type == Msg.Burn).Select(f => Burning.From(f.Body)).ToArray();
            Check(burns.Select(b => b.Part).SequenceEqual(new ulong[] { 20 + 597 % 3, 20 + 598 % 3, 20 + 599 % 3 }) && burns[2].Amount > 599.9f && burns[0].Amount > 597.9f, "not how far it was melted last");

            // Across a cut the order counts, as one of the pieces has the name of the whole.
            early.Keep(Melting(20, 1)); early.Keep(Melting(21, 1)); early.Keep(Melting(20, 2));
            early.Keep(new Frame { Type = Msg.Cuts, Body = new CutsDone { Visit = 7, Step = 61, Splits = new[] { ASplit(20, 1, 2) } }.ToBytes() });
            early.Keep(Melting(20, 3)); early.Keep(Melting(20, 4));
            all = early.Take();
            Check(string.Join(" ", all.Select(f => f.Type == Msg.Burn ? Burning.From(f.Body).Part + ":" + Burning.From(f.Body).Amount : "cut").ToArray()) == "21:1 20:2 cut 20:4", "burning around a cut");
        }

        // The host cuts while someone comes back. The connection counts before the host has sent the ship's story, so the newest changes
        // get here first, and then again in the story. Played as they came, the first one looks as if changes were missed.
        static void ComingBackToChanges()
        {
            var host = new ShipLog(7);
            Func<ulong, Frame> change = part => new Frame { Type = Msg.Gone, Body = host.Add(Msg.Gone, step => new PartsGone { Visit = 7, Step = step, Parts = new[] { part } }.ToBytes()) };
            for (ulong i = 1; i <= 4; i++) change(i);
            Func<bool, int> back = clears =>
            {
                var early = new Early();
                early.Keep(new Frame { Type = Msg.Gone, Body = host.All().Last().Value });   // before the host's ship comes
                if (clears) early.Clear();   // it comes
                foreach (var one in host.All()) early.Keep(new Frame { Type = one.Key, Body = one.Value });
                var mine = new Row(7);
                foreach (var f in early.Take()) mine.Take(7, PartsGone.From(f.Body).Step);
                return mine.Missing ? -1 : mine.Made;
            };
            Check(back(true) == 4, "changes after coming back");
            Check(back(false) == 4, "and with the newest change first, which would only be asked for");
        }

        static Frame Melting(ulong part, float amount) { return new Frame { Type = Msg.Burn, Body = new Burning { Visit = 7, Part = part, Amount = amount, Max = 1000 }.ToBytes() }; }

        static void FiresAndAir()
        {
            var fires = HazardsNow.From(new HazardsNow { Visit = 5, Burning = new ulong[] { 3, ulong.MaxValue }, Live = new ulong[] { 8 } }.ToBytes());
            Check(fires.Visit == 5 && fires.Burning.SequenceEqual(new ulong[] { 3, ulong.MaxValue }) && fires.Live.SequenceEqual(new ulong[] { 8 }), "fires");
            var none = HazardsNow.From(new HazardsNow { Visit = 5 }.ToBytes());
            Check(none.Burning.Length == 0 && none.Live.Length == 0, "nothing burns");
            Throws(() => HazardsNow.From(new HazardsNow { Live = new ulong[HazardsNow.Max + 1] }.ToBytes()), "too many fires");
            var bytes = new HazardsNow { Burning = new ulong[2] }.ToBytes();
            bytes[4] = 200;
            Throws(() => HazardsNow.From(bytes), "a wrong count of fires");
            var rooms = RoomsNow.From(new RoomsNow { Visit = 6, Rooms = new[] { new RoomNow { At = new Vec(1, -2, 3.5f), Air = RoomAir.Hole }, new RoomNow { Air = RoomAir.Air } } }.ToBytes());
            Check(rooms.Visit == 6 && rooms.Rooms.Length == 2 && rooms.Rooms[0].At.Y == -2 && rooms.Rooms[0].Air == RoomAir.Hole && rooms.Rooms[1].Air == RoomAir.Air, "rooms");
            Throws(() => RoomsNow.From(new RoomsNow { Rooms = new[] { new RoomNow { Air = RoomAir.Unsure } } }.ToBytes()), "a room in an unknown state");
            Throws(() => RoomsNow.From(new RoomsNow { Rooms = new[] { new RoomNow { At = new Vec(float.NaN, 0, 0) } } }.ToBytes()), "a room nowhere");
            Throws(() => RoomsNow.From(new RoomsNow { Rooms = new RoomNow[RoomsNow.Max + 1] }.ToBytes()), "too many rooms");
        }

        static ColdNow SomeCold()
        {
            var cloud = new Cloud { Number = 4, At = new Vec(1, 2, 3), State = Element.Fire, Grows = true, Grown = 0.5f, Left = 12, Look = new[] { 1, 2, 3, 4 }, Harm = new[] { 5, 6, 7, 8 } };
            for (var i = 0; i < cloud.Sizes.Length; i++) cloud.Sizes[i] = i + 0.25f;
            return new ColdNow
            {
                Visit = 7, Frozen = new ulong[] { 3, ulong.MaxValue }, Chills = new ulong[] { 9 }, Weak = new[] { new WeakPart { Part = 6, Left = 0.25f } },
                Leaks = new[] { new Leak { Part = 8, At = new Vec(0, -1, 0), Way = new Vec(0, 1, 0), State = Element.Cold } }, Clouds = new[] { cloud, new Cloud { Number = 5, Left = -1 } }
            };
        }

        static void ColdAndClouds()
        {
            var sent = SomeCold(); var back = ColdNow.From(sent.ToBytes());
            Check(back.Visit == 7 && back.Frozen.SequenceEqual(sent.Frozen) && back.Chills.SequenceEqual(sent.Chills) && back.Weak.SequenceEqual(sent.Weak) && back.Leaks.SequenceEqual(sent.Leaks), "cold and leaks");
            var a = sent.Clouds[0]; var b = back.Clouds[0];
            Check(back.Clouds.Length == 2 && b.Number == 4 && b.At.Equals(a.At) && b.State == Element.Fire && b.Grows && b.Grown == 0.5f && b.Left == 12 && b.Look.SequenceEqual(a.Look) && b.Harm.SequenceEqual(a.Harm) && b.Sizes.SequenceEqual(a.Sizes), "a cloud");
            var none = ColdNow.From(new ColdNow { Visit = 7 }.ToBytes());
            Check(none.Frozen.Length + none.Chills.Length + none.Weak.Length + none.Leaks.Length + none.Clouds.Length == 0, "nothing is cold");
            Check(sent.Same(back) && !sent.Same(none) && !sent.Same(null), "whether anything changed");
            back.Clouds[0].Grown = 3; back.Clouds[0].Left = 1;
            Check(sent.Same(back), "a growing cloud isn't news");
            back.Clouds[0].State = Element.Cold;
            Check(!sent.Same(back), "a frozen cloud is news");
            var warmer = SomeCold(); warmer.Chills = new ulong[0];
            Check(!sent.Same(warmer), "a pipe that no longer gives off cold is news");
            Throws(() => ColdNow.From(new ColdNow { Frozen = new ulong[ColdNow.Max + 1] }.ToBytes()), "too many frozen parts");
            Throws(() => ColdNow.From(new ColdNow { Weak = new[] { new WeakPart { Part = 1, Left = 1.5f } } }.ToBytes()), "stronger than whole");
            Throws(() => ColdNow.From(new ColdNow { Weak = new[] { new WeakPart { Part = 1, Left = float.NaN } } }.ToBytes()), "no strength at all");
            Throws(() => ColdNow.From(new ColdNow { Clouds = new[] { new Cloud { Grown = float.PositiveInfinity } } }.ToBytes()), "an endless cloud");
            var blast = Blast.From(new Blast { Splash = Element.Cold, SplashReach = 4 }.ToBytes());
            Check(blast.Splash == Element.Cold && blast.SplashReach == 4, "an explosion that freezes");
            Throws(() => Blast.From(new Blast { Splash = Element.Unknown }.ToBytes()), "an unknown splash");
            Throws(() => Blast.From(new Blast { SplashReach = float.NaN }.ToBytes()), "a splash without reach");
            Throws(() => ColdNow.From(new ColdNow { Leaks = new[] { new Leak { Part = 1, State = Element.Unknown } } }.ToBytes()), "an unknown leak");
            Throws(() => ColdNow.From(new ColdNow { Leaks = new[] { new Leak { Part = 1, At = new Vec(float.NaN, 0, 0) } } }.ToBytes()), "a leak nowhere");
            Throws(() => ColdNow.From(new ColdNow { Clouds = new[] { new Cloud { Number = 1 }, new Cloud { Number = 1 } } }.ToBytes()), "the same cloud twice");
            var bytes = SomeCold().ToBytes();
            bytes[4] = 200;
            Throws(() => ColdNow.From(bytes), "a wrong count");
        }

        static void JoinedParts()
        {
            var use = Use.From(new Use { Visit = 3, Part = 7, Which = 4000000000, Step = 2, Player = 1 }.ToBytes());
            Check(use.Visit == 3 && use.Part == 7 && use.Which == 4000000000 && use.Step == 2 && use.Player == 1, "a pressed switch");
            Throws(() => Use.From(new Use { Visit = 3, Step = 2 }.ToBytes()), "a switch on nothing");
            Throws(() => Use.From(new Use { Part = 7, Step = 6 }.ToBytes()), "an unknown step");
            var all = Switched.From(new Switched { Visit = 4, States = new[] { new SwitchState { Part = 9, Which = 8, Known = 129, On = 128 } } }.ToBytes());
            Check(all.Visit == 4 && all.States.Length == 1 && all.States[0].Part == 9 && all.States[0].Which == 8 && all.States[0].Known == 129 && all.States[0].On == 128, "states of switches");
            Throws(() => Switched.From(new Switched { States = new SwitchState[Switched.Max + 1] }.ToBytes()), "too many switches");
            var back = Together.From(new Together { Visit = 3, Part = 7, Parts = new ulong[] { 5, 7 } }.ToBytes());
            Check(back.Visit == 3 && back.Part == 7 && back.Parts.SequenceEqual(new ulong[] { 5, 7 }), "changed");
            Check(Together.From(new Together { Visit = 3, Part = 7 }.ToBytes()).Parts.Length == 0, "question");
            Throws(() => Together.From(new Together { Parts = new ulong[] { 5 } }.ToBytes()), "no part");
            Throws(() => Together.From(new Together { Part = 7, Parts = new ulong[] { 5 } }.ToBytes()), "not in its own group");
            var bytes = new Together { Part = 7, Parts = new ulong[] { 7 } }.ToBytes();
            for (var length = 0; length < bytes.Length; length++) { var cut = bytes.Take(length).ToArray(); Throws(() => Together.From(cut), "cut short at " + length); }
            BitConverter.GetBytes(int.MaxValue).CopyTo(bytes, 12);
            Throws(() => Together.From(bytes), "huge count");

            var here = new ulong[] { 1, 2, 3, 4, 5, 6, 7 };
            Check(Together.Loosen(here, new ulong[] { 5, 6 }).SequenceEqual(new ulong[] { 5, 6 }), "a small chunk");
            Check(Together.Loosen(here, new ulong[] { 1, 2, 3, 4, 5 }).SequenceEqual(new ulong[] { 6, 7 }), "the rest is smaller");
            Check(Together.Loosen(here, new ulong[] { 5, 6, 99 }).SequenceEqual(new ulong[] { 5, 6 }), "a part this PC doesn't have");
            Check(Together.Loosen(here, here.Concat(new ulong[] { 8 }).ToArray()).Length == 0, "the same on both");
            Check(Together.Loosen(here, new ulong[] { 8, 9 }).Length == 0, "nothing in common");
        }

        static void NamesDontClash()
        {
            Check(PartNames.Piece(5, 1) == PartNames.Piece(5, 1), "not steady");
            var names = Enumerable.Range(1, 2000).SelectMany(p => Enumerable.Range(0, 50).Select(i => PartNames.Piece((ulong)p, i))).ToList();
            names.AddRange(names.Take(5000).SelectMany(n => new[] { PartNames.Piece(n, 0), PartNames.Piece(n, 1) }).ToArray());
            Check(names.Distinct().Count() == names.Count && !names.Contains(0), "clash");
        }

        static void SameIds()
        {
            var host = new[] { P(7, 1), P(7, 2), P(7, 3), P(8, 9) };
            var names = PartNames.Host(host);
            Check(names.Distinct().Count() == 4 && names[0] == 7 && names[3] == 8, "host names");
            var mine = PartNames.Join(host, new[] { P(8, 9), P(7, 3.001f), P(7, 1), P(6, 0), P(7, 2), P(7, 2) });
            Check(mine.SequenceEqual(new[] { names[3], names[2], names[0], 0UL, names[1], 0UL }), "joining player's names: " + string.Join(", ", mine));
        }

        static void InOrder()
        {
            var host = new ShipLog(5);
            for (var i = 0; i < 3; i++) host.Add(Msg.Gone, step => new PartsGone { Visit = 5, Step = step, Parts = new ulong[1] }.ToBytes());
            var late = new Row(5);   // someone who joins after three changes
            foreach (var change in host.All()) { var g = PartsGone.From(change.Value); Check(change.Key == Msg.Gone && late.Take(g.Visit, g.Step), "refused step " + g.Step); }
            Check(late.Made == 3 && !late.Take(5, 3) && !late.Take(4, 4) && !late.Missing, "made a change twice, or one for another ship");
            Check(late.Take(5, 4), "the next step");
        }

        // One is missing: it is asked for with all that come after it. When nobody answers, the ship is loaded again.
        static void OneIsMissing()
        {
            var row = new Row(3); Func<int, bool> made = step => row.Take(3, step);
            Check(made(1) && made(2) && !made(2) && !row.Take(4, 3) && !row.Ask(0, out var from), "in order");
            Check(!made(5) && row.Missing && row.Ask(1, out from) && from == 3 && !row.Ask(1.1, out from), "number 5 came, so 3 is missing");
            Check(!made(6) && made(3) && made(4) && row.Missing && made(5) && row.Missing && made(6) && !row.Missing && made(7) && !row.Ask(9, out from) && !row.Lost, "the answer");
            Check(!made(9) && row.Ask(10, out from) && from == 8 && !row.Ask(14, out from) && row.Ask(15.1, out from) && !row.Lost && row.Ask(20.2, out from) && from == -1 && row.Lost && !row.Ask(30, out from) && row.Asked == 2, "nobody answers: the whole ship, once");
            var log = new ShipLog(3); for (byte i = 1; i <= 3; i++) log.Keep(Msg.Gone, new[] { i });
            Check(log.Steps == 3 && log.All().Length == 3 && log.All(2).Select(x => x.Value[0]).SequenceEqual(new byte[] { 2, 3 }) && log.All(4).Length == 0, "the log, for when this player hosts");
            var back = new Row(3, log.Steps); Check(!back.Take(3, 3) && back.Take(3, 4) && !back.Missing, "who comes back goes on where they were");
            Throws(() => ShipCoop.Again.Read(new ShipCoop.Again { Visit = 3, From = 0 }.ToBytes()), "a change that there never is");
        }

        // A line of its own for what may get lost, that takes as much as it is told to.
        sealed class Slow : MemoryStream, ILoose
        {
            public int Room = int.MaxValue; public bool Alone = true; public readonly List<int> Sizes = new List<int>();
            public void SendLoose(byte[] frame) { }
            public Action<byte[], double> Arrived { get; set; }
            public double CameIn => 0;
            public bool Apart => Alone;
            public int Ahead { get; set; }
            public override void Write(byte[] buffer, int offset, int count) { Sizes.Add(count); if (Room != int.MaxValue) Ahead += count; base.Write(buffer, offset, count); }
        }

        static void InPieces()
        {
            var one = Enumerable.Range(0, 100000).Select(i => (byte)(i * 7)).ToArray(); var two = new byte[] { 1, 2, 3 };
            foreach (var alone in new[] { true, false })
            {
                var line = new Slow { Alone = alone }; var queue = new System.Collections.Concurrent.ConcurrentQueue<byte[]>(new[] { one, two });
                var pieces = new Pieces(line, queue, 10); var turns = 1;
                while (pieces.Write(0)) turns++;
                Check(line.ToArray().SequenceEqual(one.Concat(two)) && !pieces.Midway && !pieces.Full, "it arrives as it was");
                Check(alone ? turns == 7 && line.Sizes.Max() == Pieces.Size : line.Sizes.SequenceEqual(new[] { one.Length, two.Length }), (alone ? "in pieces: " : "whole, where all goes into one stream: ") + string.Join(" ", line.Sizes));
            }
            // A slow line isn't a dead one: 1 KB a second for a minute, and then nothing.
            var slow = new Slow { Room = 0 }; var much = new System.Collections.Concurrent.ConcurrentQueue<byte[]>(new[] { new byte[500000] }); var out_ = new Pieces(slow, much, 10);
            for (var t = 0; t < 60; t++) { while (out_.Write(t)) { } Check(out_.Full && slow.Ahead <= Pieces.MostAhead + Pieces.Size, "more than the line takes: " + slow.Ahead); slow.Ahead -= 1000; }
            Check(out_.Midway && slow.Length < 200000, "still at it");
            var last = 60; try { for (; last < 90; last++) out_.Write(last); } catch (IOException) { }
            Check(last >= 69 && last <= 72, "given up after " + (last - 60) + " s");
        }

        static void StickersTravel()
        {
            var full = new Stickers();
            for (var i = 0; i < Stickers.Max + 3; i++) full.Worn["place " + i.ToString("00")] = "sticker " + i;
            var got = Stickers.From(full.ToBytes()).Worn;
            Check(got.Count == Stickers.Max && got["place 07"] == "sticker 7", "stickers");
            Check(Stickers.From(new Stickers().ToBytes()).Worn.Count == 0, "no stickers");
            var odd = new Stickers { Worn = { { "a", "" }, { "b", "<b>" }, { "c", new string('x', Stickers.MaxName + 1) }, { "d", "fine" } } };
            Check(Stickers.From(odd.ToBytes()).Worn.Count == 1, "names that don't fit are left out");
            Throws(() => Stickers.From(new byte[] { Stickers.Max + 1 }), "too many stickers");
            Throws(() => Stickers.From(new byte[Stickers.Max * 2 * (2 + Stickers.MaxName * 4) + 2]), "a sticker message that is too long");
            Throws(() => Stickers.From(Wire.Write(w => { w.Write((byte)1); w.Write("a"); w.Write("<b>"); })), "a sticker name with markup");
            Throws(() => Stickers.From(Wire.Write(w => { w.Write((byte)2); w.Write("a"); w.Write("x"); w.Write("a"); w.Write("y"); })), "two stickers in one place");
            Throws(() => Stickers.From(Wire.Write(w => { w.Write((byte)1); w.Write("a"); w.Write("x"); w.Write("more"); })), "extra data");
        }

        static void CutsTravel()
        {
            var request = new CutRequest { Visit = 1, Split = ASplit(7, 1, 0) }.ToBytes();
            var done = new CutsDone { Visit = 1, Step = 1, Splits = new[] { ASplit(7, 1, 2) } }.ToBytes();
            using (var host = new Session(Make(true)))
            {
                using (var join = new Session(Make(false)))
                {
                    Next(host, Msg.Connected); Next(join, Msg.Connected);
                    join.Send(Msg.Cut, request);
                    var got = Next(host, Msg.Cut);
                    Check(got.From == 1 && CutRequest.From(got.Body).Split.Part == 7, "request");
                    host.Send(Msg.Cuts, done);
                    Check(CutsDone.From(Next(join, Msg.Cuts).Body).Splits[0].Pieces.Length == 2, "answer");
                    host.Send(Msg.Gone, new PartsGone { Visit = 1, Step = 2, Parts = new ulong[1] }.ToBytes());
                    Next(join, Msg.Gone);
                    join.Send(Msg.Cuts, done);
                    Check(Next(host, Msg.Disconnected).Text.Contains("only for hosts"), "a joining player announced a cut");
                }
            }
        }
    }
}
