// Tests the short record of how something moves (Brief), and that rounding it does no harm. Without the game.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("packing")]
        static void Packings()
        {
            Test("a record keeps what counts", PackRecord);
            Test("still is still", PackStill);
            Test("nonsense in, no nonsense out", PackNonsense);
            Test("the rounding doesn't add up", PackedTelling);
            Test("what lies still is told once, and stays where it is", PackedRest);
            Test("from hand to hand, and it doesn't creep", PackedHands);
        }

        static Vec Within(Random r, double most) { return new Vec((float)((r.NextDouble() * 2 - 1) * most), (float)((r.NextDouble() * 2 - 1) * most), (float)((r.NextDouble() * 2 - 1) * most)); }
        static Rot Anyhow(Random r) { return new Rot(r.NextDouble() - 0.5, r.NextDouble() - 0.5, r.NextDouble() - 0.5, r.NextDouble() - 0.5).Unit(); }
        static double Worst(Vec a, Vec b) { var d = a.Minus(b); return Math.Max(Math.Abs(d.X), Math.Max(Math.Abs(d.Y), Math.Abs(d.Z))); }

        static void PackRecord()
        {
            var r = new Random(1); var bytes = new byte[40];
            foreach (var c in new[] { new { Place = 100.0, Speed = 8.0, Spin = 2.0, Off = 0.00102, Slow = 0.00201, Turns = 0.00051 }, new { Place = 2000.0, Speed = 32.0, Spin = 8.0, Off = 0.0012, Slow = 0.00801, Turns = 0.00201 }, new { Place = 16000.0, Speed = 520.0, Spin = 130.0, Off = 0.0095, Slow = 0.1282, Turns = 0.0321 } })
                for (var i = 0; i < 2000; i++)
                {
                    var b = new Brief { At = Within(r, c.Place), Turn = Anyhow(r), Speed = Within(r, c.Speed), Spin = Within(r, c.Spin), Coasts = i % 2 == 0 };
                    var said = b.Write(bytes, 7); var read = Brief.Read(bytes, 7);
                    Check(Worst(said.At, read.At) == 0 && Worst(said.Speed, read.Speed) == 0 && said.Turn.To(read.Turn).Size() < 1e-7, "what Write gives back isn't what is read");
                    Equal(Worst(b.At, read.At), 0, c.Off, "place"); Equal(Worst(b.Speed, read.Speed), 0, c.Slow, "speed"); Equal(Worst(b.Spin, read.Spin), 0, c.Turns, "spin");
                    Equal(b.Turn.To(read.Turn).Size(), 0, 2e-4, "turn"); Check(read.Coasts == b.Coasts, "coasting");
                    var again = read.Write(bytes, 0);
                    Check(Worst(again.At, read.At) < 1e-3 && Worst(again.Speed, read.Speed) < 1e-3, "it creeps: " + Worst(again.At, read.At));
                }
        }

        static void PackStill()
        {
            var bytes = new byte[24]; var b = new Brief { At = new Vec(1, 2, 3), Turn = Sums.Straight }.Write(bytes, 0);
            Check(new Stance { Speed = b.Speed, Spin = b.Spin }.Still, "it moves"); Check(b.Turn.To(Sums.Straight).Size() == 0, "it is turned");
            b = new Brief { Speed = new Vec(0.003f, 0.003f, 0.003f), Turn = Sums.Straight }.Write(bytes, 0);   // 5.2 mm/s: what isn't rounded to nothing before it is sent
            Check(!new Stance { Speed = b.Speed, Spin = b.Spin }.Still, "it stands still");
        }

        static void PackNonsense()
        {
            var r = new Random(2); var bytes = new byte[24];
            foreach (var v in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.MaxValue }) { var b = new Brief { At = new Vec(v, 0, 0), Speed = new Vec(0, v, 0), Spin = new Vec(0, 0, v) }.Write(bytes, 0); Fine(b, "from " + v); }
            for (var i = 0; i < 20000; i++) { r.NextBytes(bytes); Fine(Brief.Read(bytes, 0), "from any bytes"); }
        }

        static void Fine(Brief b, string what)
        {
            Check(Vec.Sane(b.At.X) && Vec.Sane(b.At.Y) && Vec.Sane(b.At.Z) && b.Speed.Size() < 1000 && b.Spin.Size() < 300, "out of bounds, " + what);
            Equal(b.Turn.X * b.Turn.X + b.Turn.Y * b.Turn.Y + b.Turn.Z * b.Turn.Z + b.Turn.W * b.Turn.W, 1, 1e-6, "a turn, " + what);
        }

        // Something that flies on for a minute, and nobody touches it. What the others have must be what this PC takes them to have, and near what is.
        static void PackedTelling()
        {
            var teller = new Teller(); var telling = new Telling(); var course = new Stance(); var records = 0; double worst = 0;
            var real = new Stance { At = new Vec(120.3337f, -40.1111f, 77.7773f), Turn = Sums.Straight, Speed = new Vec(1.2345f, 0.0567f, -0.3333f), Spin = new Vec(0.0123f, 0.0234f, 0.0345f), Middle = new Vec(3.21f, -7.65f, 0.98f), Drag = Stance.PartDrag, Coasts = true };
            for (var i = 0; i < 1500; i++)
            {
                var now = real.Carried(i * 0.04); now.Time = i * 0.04; bool certain;
                if (telling.Look(ref now, 9, false, out certain, now.Speed.Size() * Travel.Swift)) teller.Add(telling, now, Travel.Record(now, 5, 12, 3), certain);
                teller.Send(1, i * 0.04, 0, 0, (said, sure) => { var got = Travel.From(said.ToBytes()); foreach (var move in got.Groups) { records++; course = Travel.Stance(move, got.Time, 0); } });
                Check(course.Named.Minus(telling.Told.Named).Size() < 1e-4 && course.Speed.Minus(telling.Told.Speed).Size() < 1e-6, "the others have something else than this PC thinks");
                worst = Math.Max(worst, course.Carried(now.Time - course.Time).Named.Minus(now.Named).Size());
            }
            Check(worst < 0.012, "off by " + worst); Check(records < 90, records + " records in a minute for something that nobody touches");
        }

        static readonly KeyValuePair<double, double>[] sPlaces = { new KeyValuePair<double, double>(100, 1), new KeyValuePair<double, double>(60, 100), new KeyValuePair<double, double>(2500, 1), new KeyValuePair<double, double>(12000, 40) };   // where, and how far its middle can be from the part it is named after: a panel, a long hull, and two far away

        // A minute at rest, trembling a little, as things that lean on each other do.
        static void PackedRest()
        {
            var r = new Random(3);
            foreach (var place in sPlaces)
                for (var n = 0; n < 40; n++)
                {
                    var teller = new Teller(); var telling = new Telling(); Move? first = null; var told = 0; var last = 0; var what = place.Key + " m out, middle " + place.Value + " m off: ";
                    var lies = new Stance { At = Within(r, place.Key), Turn = Anyhow(r), Middle = Within(r, place.Value), Drag = Stance.PartDrag };
                    for (var i = 0; i < 1500; i++)
                    {
                        var now = lies; now.Time = i * 0.04; bool certain;
                        now.At = now.At.Add(Within(r, 0.0001)); now.Turn = Rot.By(Within(r, 0.00001), 1) * now.Turn; now.Speed = Within(r, 0.002); now.Spin = Within(r, 0.002);
                        if (telling.Look(ref now, 1 + place.Value, false, out certain, now.Speed.Size() * Travel.Swift)) { teller.Add(telling, now, Travel.Record(now, 5, 1, 0), certain); told++; last = i; }
                        teller.Send(1, now.Time, 0, 0, (said, sure) =>
                        {
                            foreach (var move in Travel.From(said.ToBytes()).Groups)
                            {
                                if (first == null) first = move;
                                Check(move.At.Equals(first.Value.At) && move.Qx == first.Value.Qx && move.Qy == first.Value.Qy && move.Qz == first.Value.Qz && move.Qw == first.Value.Qw && Travel.Stance(move, 0, 0).Still, what + "it trembles at the others");
                            }
                        });
                    }
                    Check(telling.Quiet && told <= 5 && last < 25, what + "told " + told + " times, the last after " + last * 0.04 + " s");
                    Check(first.Value.At.Minus(lies.Named).Size() < Brief.Blur(lies.At, lies.Middle), what + "put " + first.Value.At.Minus(lies.Named).Size() + " m off");
                }
        }

        // Each PC takes it from the last one and says where it is. Also turns of which two or all four numbers are the same size: which of them is left out may change on the way.
        static void PackedHands()
        {
            var r = new Random(5);
            foreach (var place in sPlaces)
                for (var n = 0; n < 4000; n++)
                {
                    var even = 0.5 + r.NextDouble() * 0.00003; var turn = n % 4 == 0 ? new Rot(even, -0.5, n % 8 == 0 ? 0.5 : 0, n % 8 == 0 ? -even : 0).Unit() : Anyhow(r); var middle = Within(r, place.Value);
                    var state = new Stance { At = Within(r, place.Key), Turn = turn, Middle = middle }; var from = state.Named; var move = new Move();
                    for (var hand = 0; hand < 40; hand++)
                    {
                        var said = Travel.From(new Travel { Groups = new[] { Travel.Record(state, 5, 1, 0) } }.ToBytes()).Groups[0];
                        var turned = hand == 0 ? 0 : Travel.Stance(said, 0, 0).Turn.To(Travel.Stance(move, 0, 0).Turn).Size();   // the same four numbers with the other sign are the same turn
                        Check(hand == 0 || said.At.Minus(move.At).Size() < (place.Key > 2000 ? 0.004 : 0.001) && turned < 1e-5, "in hand " + hand + " it moves by " + said.At.Minus(move.At).Size() + " m and turns by " + turned);
                        move = said; state = Travel.Stance(move, 0, 0);
                    }
                    Check(move.At.Minus(from).Size() < Brief.Blur(state.At, middle), "it crept by " + move.At.Minus(from).Size() + " m, " + place.Key + " m out");
                }
        }
    }
}
