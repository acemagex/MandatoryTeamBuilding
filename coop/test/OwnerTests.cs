// Who moves what, two players at one part, and players who are thrown.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("owners")]
        static void Ownings()
        {
            Test("whose it is", OwnDecide);
            Test("a player who takes something has it at once", OwnTake);
            Test("two at one part, and one lets go", OwnShared);
            Test("everybody agrees in the end, whatever happens", OwnAgree);
            Test("a throw isn't stopped by a tether", OwnThrow);
            Test("letting go, and a tether against hands", OwnRights);
            Test("a cut through what someone holds", OwnCut);
            Test("someone leaves, or falls silent", OwnGone);
            Test("news in the wrong order", OwnLate);
            Test("something thrown goes back", OwnLoose);
            Test("a push that got there too late is made by the next one", OwnShoves);
            Test("the messages about it", OwnMessages);
        }

        // Four players, the first one hosts. Messages take their time, and arrive in order.
        sealed class Desk
        {
            struct Mail { public double At; public int From, To; public byte[] Body; }

            public readonly Judge Judge = new Judge();
            public readonly Owned[] Owned = Enumerable.Range(0, 4).Select(i => new Owned { Me = i }).ToArray();
            public readonly Gripping[] Grips = Enumerable.Range(0, 4).Select(i => new Gripping()).ToArray();
            public readonly Dictionary<ulong, Grasp>[] Holds = Enumerable.Range(0, 4).Select(i => new Dictionary<ulong, Grasp>()).ToArray();   // what they have in hand right now
            public readonly Dictionary<ulong, ulong> Groups = new Dictionary<ulong, ulong>();   // by part
            public readonly Dictionary<ulong, double> Speeds = new Dictionary<ulong, double>();   // by part. Nothing here: 0.1 m/s
            public double Now, Late = 0.05; public Func<double> Wobble = () => 0;
            readonly List<Mail> mMail = new List<Mail>(); readonly double[,] mLast = new double[4, 4];

            public ulong GroupOf(ulong part) { ulong group; return Groups.TryGetValue(part, out group) ? group : 0; }

            Grasp Strongest(int player, ulong group)
            {
                var parts = new List<ulong>(); Grips[player].Parts(parts);
                return parts.Where(p => GroupOf(p) == group).Select(p => Grips[player].On(p)).DefaultIfEmpty(Grasp.None).Max();
            }

            public int By(int player, ulong group) { return player == 0 ? Judge.By(group) : Owned[player].By(group, Strongest(player, group)); }
            public string All(ulong group) { return string.Join(" ", Enumerable.Range(0, 4).Select(p => By(p, group).ToString()).ToArray()); }

            void Post(int from, int to, byte[] body)
            {
                mLast[from, to] = Math.Max(mLast[from, to], Now + Late + Wobble());
                mMail.Add(new Mail { At = mLast[from, to], From = from, To = to, Body = body });
            }

            public Desk Run(double seconds)
            {
                for (var i = 0; i < (int)Math.Round(seconds / Tests.Step); i++) Once();
                return this;
            }

            void Once()
            {
                Now += Tests.Step;
                foreach (var mail in mMail.Where(m => m.At <= Now).ToArray())
                    if (mail.To == 0) foreach (var p in Gripped.From(mail.Body).Parts) Judge.Said(mail.From, p.Key, p.Value);
                    else foreach (var owner in Owners.From(mail.Body).Groups) Owned[mail.To].Said(owner);
                mMail.RemoveAll(m => m.At <= Now);
                for (var player = 0; player < 4; player++)
                {
                    var me = player; var news = new List<KeyValuePair<ulong, Grasp>>();
                    Grips[me].Begin();
                    foreach (var hold in Holds[me]) Grips[me].Has(hold.Key, hold.Value);
                    Grips[me].End(Now, part => By(me, GroupOf(part)) == me, part => { double speed; return GroupOf(part) == 0 ? -1 : Speeds.TryGetValue(part, out speed) ? speed : 0.1; }, news);
                    if (me == 0) foreach (var p in news) Judge.Said(0, p.Key, p.Value);
                    else if (news.Count > 0) Post(me, 0, new Gripped { Parts = news.ToArray() }.ToBytes());
                }
                var said = new List<Owner>();
                Judge.Look(GroupOf, Now, said);
                if (said.Count > 0) for (var to = 1; to < 4; to++) Post(0, to, new Owners { Groups = said.ToArray() }.ToBytes());
            }
        }

        // Three groups of two parts: 1 and 2, 3 and 4, 5 and 6.
        static Desk Sixes() { var d = new Desk(); for (ulong part = 1; part <= 6; part++) d.Groups[part] = (part - 1) / 2 * 2 + 1; return d; }

        static ushort Gripped4(Grasp a, Grasp b, Grasp c, Grasp d) { return Owning.With(Owning.With(Owning.With(Owning.With(0, 0, a), 1, b), 2, c), 3, d); }

        static void OwnDecide()
        {
            Action<ushort, int, int, bool, string> says = (grips, by, should, two, what) => { bool shared; var is_ = Owning.Decide(grips, by, out shared); Check(is_ == should && shared == two, what + ": player " + is_ + (shared ? ", shared" : "")); };
            Grasp no = Grasp.None, bump = Grasp.Bumped, thrown = Grasp.Thrown, tether = Grasp.Tether, rope = Grasp.Rope, hands = Grasp.Hands;
            says(Gripped4(no, no, no, no), 2, 0, false, "nobody has it");
            says(Gripped4(no, hands, no, no), 0, 1, false, "a guest's hands");
            says(Gripped4(hands, no, no, no), 1, 0, false, "the host's hands");
            says(Gripped4(no, hands, rope, no), 1, 0, true, "hands and a grapple");
            says(Gripped4(hands, no, hands, no), 0, 0, true, "the host and a guest");
            says(Gripped4(no, rope, tether, no), 2, 1, false, "a grapple against a tether");
            says(Gripped4(tether, no, hands, no), 0, 2, false, "hands against the host's tether");
            says(Gripped4(no, tether, tether, no), 1, 0, true, "two tethers");
            says(Gripped4(tether, thrown, no, no), 1, 0, false, "thrown into the host's tether");
            says(Gripped4(no, thrown, bump, no), 2, 2, false, "loose twice: it stays");
            says(Gripped4(no, thrown, bump, no), 0, 1, false, "loose twice: the first");
            Check(Owning.Counts(0, 2) == 2 && Owning.Counts(2, 0) == 2 && Owning.Counts(3, 1) == 1 && Owning.Counts(0, 0) == 0, "where an impact counts");
            for (var p = 0; p < 4; p++) Check(Owning.Of(Gripped4(rope, hands, bump, tether), p) == new[] { rope, hands, bump, tether }[p], "packed grips of player " + p);
        }

        static void OwnTake()
        {
            var d = Sixes(); d.Holds[1][1] = Grasp.Hands; d.Run(0.02);
            Check(d.By(1, 1) == 1 && d.Judge.By(1) == 0, "right away: " + d.All(1));
            d.Run(0.2);
            Check(d.All(1) == "1 1 1 1", "a little later: " + d.All(1)); Check(d.All(3) == "0 0 0 0", "the next group: " + d.All(3));
        }

        static void OwnShared()
        {
            var d = Sixes(); d.Holds[1][1] = Grasp.Hands; d.Run(0.5);
            d.Holds[2][2] = Grasp.Hands; d.Run(0.02);
            Check(d.By(2, 1) == 0, "the second one knows at once that they don't get it alone: " + d.All(1));
            d.Run(0.2); Check(d.All(1) == "0 0 0 0", "both pull: " + d.All(1));
            d.Run(1); d.Holds[2].Clear(); d.Run(0.4);
            Check(d.All(1) == "0 0 0 0", "just let go: " + d.All(1));
            d.Run(0.4); Check(d.All(1) == "1 1 1 1", "after half a second: " + d.All(1));
            Check(d.Judge.Changes == 3, "it went to and fro " + d.Judge.Changes + " times");
        }

        static void OwnAgree()
        {
            var random = new Random(5); var kinds = new[] { Grasp.Hands, Grasp.Hands, Grasp.Rope, Grasp.Tether };
            var d = Sixes(); d.Wobble = () => random.NextDouble() * 0.15;
            for (var round = 0; round < 60; round++)
            {
                for (var i = 0; i < 15; i++)
                {
                    var player = random.Next(4); var part = (ulong)random.Next(1, 7);
                    if (d.Holds[player].ContainsKey(part) || d.Holds[player].Count > 2) d.Holds[player].Clear(); else d.Holds[player][part] = kinds[random.Next(kinds.Length)];
                    d.Run(random.NextDouble() * 0.3);
                }
                d.Run(3);                                  // what was let go is slow, so it is over by now
                foreach (ulong group in new ulong[] { 1, 3, 5 })
                {
                    ushort grips = 0; bool shared;
                    for (var player = 0; player < 4; player++) foreach (var hold in d.Holds[player]) if (d.GroupOf(hold.Key) == group && hold.Value > Owning.Of(grips, player)) grips = Owning.With(grips, player, hold.Value);
                    var by = d.Judge.By(group);
                    Check(d.All(group) == by + " " + by + " " + by + " " + by, "round " + round + ", group " + group + ": they don't agree: " + d.All(group));
                    Check(Owning.Decide(grips, by, out shared) == by, "round " + round + ", group " + group + ": it should be with player " + Owning.Decide(grips, by, out shared) + " and is with " + by);
                }
            }
        }

        static void OwnThrow()
        {
            var d = Sixes(); d.Holds[2][2] = Grasp.Tether; d.Run(0.5); Check(d.All(1) == "2 2 2 2", "on a tether: " + d.All(1));
            d.Holds[1][1] = Grasp.Hands; d.Run(0.3); Check(d.All(1) == "1 1 1 1", "hands are stronger: " + d.All(1));
            d.Holds[1].Clear(); d.Speeds[1] = d.Speeds[2] = 5; d.Run(0.9);
            Check(d.All(1) == "1 1 1 1", "thrown: " + d.All(1));
            d.Run(0.5); Check(d.All(1) == "2 2 2 2", "the tether has it again: " + d.All(1));
        }

        // Who has let go has nothing to keep, and a tether doesn't pull at what somebody has in their hands.
        static void OwnRights()
        {
            var j = new Judge(); var news = new List<Owner>(); var t = 1.0; Action look = () => j.Look(part => part, t += 0.1, news);
            j.Said(1, 5, Grasp.Thrown); look(); j.Said(1, 5, Grasp.None); look(); Check(j.By(5) == 0, "given back");
            j.Said(2, 5, Grasp.Thrown); look(); Check(j.By(5) == 2, "thrown a moment later by another player");
            j.Said(3, 5, Grasp.Bumped); look(); Check(j.By(5) == 2, "bumped into by a third"); j.Said(2, 5, Grasp.None); look(); Check(j.By(5) == 3, "who has it when the second is done");
            j.Said(0, 6, Grasp.Hands); j.Said(1, 6, Grasp.Tether); look(); Check(j.By(6) == 0 && !j.Shared(6, t) && j.Pulls(0, 6) && !j.Pulls(1, 6), "a tether against the host's hands");
            var o = new Owned { Me = 1 }; o.Said(new Owner { Group = 6, Turn = 1, Grips = Owning.With(0, 0, Grasp.Hands) }); Check(!o.Pulls(6, Grasp.Tether) && o.Pulls(6, Grasp.Rope), "and the guest knows");
            j.Said(1, 6, Grasp.Rope); look(); Check(j.Shared(6, t) && j.Pulls(0, 6) && j.Pulls(1, 6), "a rope counts as much as hands");
            j.Said(1, 6, Grasp.None); look(); Check(j.Shared(6, t) && !j.Pulls(1, 6), "just let go"); t += Judge.Settle; look(); Check(!j.Shared(6, t), "and after that the host's alone");
        }

        static void OwnCut()
        {
            var d = Sixes(); d.Holds[1][1] = Grasp.Hands; d.Run(0.5);
            d.Groups[2] = 2; d.Run(0.3);
            Check(d.All(1) == "1 1 1 1" && d.All(2) == "0 0 0 0", "the held piece kept the name: " + d.All(1) + ", " + d.All(2));
            d = Sixes(); d.Holds[1][2] = Grasp.Hands; d.Run(0.5);
            d.Groups[2] = 2; Check(d.By(1, 2) == 1, "it goes on without a break: " + d.All(2));
            d.Run(0.3); Check(d.All(2) == "1 1 1 1" && d.All(1) == "0 0 0 0", "the held piece got a new name: " + d.All(2) + ", " + d.All(1));
            // Two pull, and the cut goes between them.
            d = Sixes(); d.Holds[1][1] = Grasp.Hands; d.Holds[3][2] = Grasp.Rope; d.Run(0.5); Check(d.All(1) == "0 0 0 0", "both pull: " + d.All(1));
            d.Groups[2] = 2; d.Run(0.9); Check(d.All(1) == "1 1 1 1" && d.All(2) == "3 3 3 3", "each has a half: " + d.All(1) + ", " + d.All(2));
            d.Groups.Remove(1); d.Run(0.3); Check(d.Judge.By(1) == 0, "melted away in their hands");
        }

        static void OwnGone()
        {
            var d = Sixes(); d.Holds[1][1] = Grasp.Hands; d.Run(0.5);
            d.Judge.Away(1, true); d.Run(0.2); Check(d.All(1) == "0 1 0 0", "silent, so the others have it from the host. They themselves go on: " + d.All(1));
            d.Judge.Away(1, false); d.Run(0.2); Check(d.All(1) == "1 1 1 1", "back again: " + d.All(1));
            d.Holds[1].Clear(); d.Grips[1].Clear(); d.Judge.Left(1); d.Run(0.2); Check(d.All(1) == "0 0 0 0", "left: " + d.All(1));
            var late = new Owned { Me = 3 }; foreach (var owner in d.Judge.Story()) late.Said(owner);
            Check(late.For(1).Turn == d.Judge.Turn(1) && d.Judge.Turn(1) == 4, "somebody who joins hears of turn " + late.For(1).Turn);
        }

        static void OwnLate()
        {
            var o = new Owned { Me = 2 }; o.Said(new Owner { Group = 7, Turn = 5, By = 1 });
            Check(o.Accept(7, 1, 5), "from the one who has it"); Check(!o.Accept(7, 0, 4), "from the one before"); Check(!o.Accept(7, 3, 5), "from somebody else");
            Check(o.Accept(7, 0, 6), "the next one's news came before the host's word"); Check(!o.Accept(7, 1, 5), "then the last one doesn't count any more");
            o.Said(new Owner { Group = 7, Turn = 5, By = 1 }); Check(o.For(7).Turn == 6, "an old word came after that");
            Check(o.Accept(8, 0, 0), "something nobody ever had");
        }

        static void OwnLoose()
        {
            Func<Func<double, double>, double> ends = speed =>
            {
                var g = new Gripping(); var news = new List<KeyValuePair<ulong, Grasp>>(); g.Loose(4, Grasp.Thrown, 0);
                for (var i = 0; i < 200; i++) { var t = i * 0.1; news.Clear(); g.Begin(); g.End(t, part => true, part => speed(t), news); if (news.Any(n => n.Value == Grasp.None)) return t; }
                return -1;
            };
            Equal(ends(t => t < 5 ? 3 : 0.1), 5.95, 0.11, "slow for a second"); Equal(ends(t => 3), 10.05, 0.11, "never slow"); Equal(ends(t => t < 2 ? 1 : -1), 2.05, 0.11, "gone");
            var many = new Gripping(); Check(Enumerable.Range(1, 10).Count(i => many.Loose((ulong)i, Grasp.Bumped, 0)) == Gripping.MostBumped, "too many at once");
            var held = new Gripping(); held.Begin(); held.Has(3, Grasp.Hands); held.Loose(3, Grasp.Bumped, 0); Check(held.On(3) == Grasp.Hands, "bumped while in hand");
            var lost = new Gripping(); var said = new List<KeyValuePair<ulong, Grasp>>(); lost.Begin(); lost.Has(3, Grasp.Hands); lost.End(0, part => false, part => 5, said); said.Clear();
            lost.Begin(); lost.End(0.1, part => false, part => 5, said); Check(said.Count == 1 && said[0].Value == Grasp.None, "let go of something that another player moves: nothing stays");
        }

        static void OwnShoves()
        {
            var s = new Shoves(); var missed = new List<Shove>();
            for (ulong part = 1; part <= 3; part++) Check(s.Send(1, new Shove { Part = part }, 0).Number == part, "number " + part);
            s.Send(2, new Shove { Part = 1 }, 0); s.Took(1, 1);
            s.Missed(1, part => true, missed); Check(missed.Select(m => m.Part).SequenceEqual(new ulong[] { 2, 3 }), "missed: " + string.Join(", ", missed.Select(m => m.Part.ToString()).ToArray()));
            missed.Clear(); s.Missed(1, part => true, missed); Check(missed.Count == 0, "twice");
            s.Send(1, new Shove { Part = 5 }, 1); s.Send(1, new Shove { Part = 6 }, 4); s.Missed(1, part => true, missed); Check(missed.Count == 1 && missed[0].Part == 6, "one from three seconds ago");

            // An older message comes after a later one: what was made isn't made again. The numbers begin again after 65,535.
            for (var round = 0; round < 70000; round += 1000)
            {
                ushort first = 0, last = 0;
                for (var i = 0; i < 1000; i++) { last = s.Send(3, new Shove { Part = (ulong)i }, 10 + round).Number; if (i == 0) first = last; }
                s.Took(3, last); s.Took(3, first); missed.Clear(); s.Missed(3, part => true, missed); Check(missed.Count == 0, missed.Count + " made twice, up to number " + last);
            }
            // They load the ship again, and a late word from before that comes in.
            s.Left(3); s.Took(3, 900); missed.Clear(); s.Send(3, new Shove { Part = 1 }, 90000); s.Missed(3, part => true, missed); Check(missed.Count == 1, "a push was taken for made");
        }

        static void OwnMessages()
        {
            var g = new Gripped { Visit = 3, Took = 9, Parts = new[] { new KeyValuePair<ulong, Grasp>(7, Grasp.Rope), new KeyValuePair<ulong, Grasp>(8, Grasp.None) } }; var bytes = g.ToBytes(); var g2 = Gripped.From(bytes);
            Check(bytes.Length == 25 && g2.Visit == 3 && g2.Took == 9 && g2.Parts.SequenceEqual(g.Parts), "Gripped, " + bytes.Length + " bytes");
            bytes[bytes.Length - 1] = 6; Refuses(() => Gripped.From(bytes), "a grip that doesn't exist");
            var many = Enumerable.Range(1, 450).Select(i => new KeyValuePair<ulong, Grasp>((ulong)i, Grasp.Tether)).ToList(); var split = Gripped.Of(3, 9, many).Select(m => Gripped.From(m.ToBytes())).ToArray();
            Check(split.Length == 3 && split.All(m => m.Visit == 3 && m.Took == 9) && split.SelectMany(m => m.Parts).SequenceEqual(many), "450 at once, in " + split.Length + " messages");
            var o = new Owner { Group = 5, Turn = 77, By = 3, Grips = 0x5043 }; bytes = new Owners { Visit = 3, Groups = new[] { o } }.ToBytes(); var o2 = Owners.From(bytes).Groups[0];
            Check(bytes.Length == 5 + Owner.Size && o2.Group == 5 && o2.Turn == 77 && o2.By == 3 && o2.Grips == 0x5043, "Owners, " + bytes.Length + " bytes");
            o.By = 4; Refuses(() => Owners.From(new Owners { Groups = new[] { o } }.ToBytes()), "a player who can't be");
            var s = new Shove { Visit = 1, Number = 2, Part = 3, At = new Vec(1, 2, 3), Way = new Vec(4, 5, 6), Mode = 1, Force = 7, Reach = 8 }; bytes = s.ToBytes(); var s2 = Shove.From(bytes);
            Check(bytes.Length == 48 && s2.Part == 3 && s2.Way.Y == 5 && s2.Mode == 1 && s2.Reach == 8 && !s2.Blast, "Shove, " + bytes.Length + " bytes");
            s.Force = float.NaN; Refuses(() => Shove.From(s.ToBytes()), "no number");
            var k = new Knock { A = 1, B = 2, Speed = 5 }; Check(k.ToBytes().Length == 48 && Knock.From(k.ToBytes()).Speed == 5, "Knock"); k.Speed = -1; Refuses(() => Knock.From(k.ToBytes()), "a speed below nothing");
            var p = new Pull { Part = 9, Want = new Vec(1, 2, 3), Spring = 60, Damper = 10, Middle = true, Turns = true, Turn = Rot.By(new Vec(0, 1, 0), 1), TurnSpring = 5 };
            bytes = new Pulled { Time = 4, Pulls = new[] { p, new Pull { Part = 10 } } }.ToBytes(); var p2 = Pulled.From(bytes);
            Check(bytes.Length == Pulled.Header + 2 * Pull.Size + Pull.WithTurn && p2.Pulls[0].Middle && p2.Pulls[0].Turns && p2.Pulls[0].TurnSpring == 5 && !p2.Pulls[1].Turns, "Pulled, " + bytes.Length + " bytes");
            p.Spring = -1; Refuses(() => Pulled.From(new Pulled { Pulls = new[] { p } }.ToBytes()), "a spring that pushes");
        }

        // ---- Two at one part

        [Group("pulls")]
        static void Pullings()
        {
            Test("it settles between them", PullBetween);
            Test("a pull that isn't heard of any more ends", PullOld);
            Test("at the end of a beam", PullEnd);
            Test("along a beam", PullAlong);
            Test("it turns as the hands do", PullTurned);
            Test("two far away players don't make it swing", PullFar);
            Test("it calms down, whoever pulls", PullCalm);
            Test("a guest pulls as hard as the host", PullAlike);
            Test("which pulls count", PullNewest);
            Test("a thrown player flies off at once", FlungOff);
        }

        sealed class Lump
        {
            public Vec At, Speed, Spin; public Rot Turn = Sums.Straight; public double Mass = 100; public Vec Inertia = new Vec(20, 20, 20);
            public Weight Weight { get { return new Weight { Middle = At, Speed = Speed, Spin = Spin, Mass = Mass, Inertia = Inertia, Axes = Turn }; } }

            public void Step(PullSum sum)
            {
                var w = Weight;
                for (var i = 0; i < sum.Count; i++) { var f = sum.Force(i); Speed = Speed.Add(f.Times(Tests.Step / Mass)); Spin = Spin.Add(w.Gives(sum.At(i).Minus(w.Middle).Cross(f)).Times(Tests.Step)); }
                Spin = Spin.Add(sum.Turn.Times(Tests.Step));
                At = At.Add(Speed.Times(Tests.Step)); Turn = (Rot.By(Spin, Tests.Step) * Turn).Unit();
            }
        }

        static Pull Pulls(double x, double spring, double damper) { return new Pull { Want = new Vec((float)x, 0, 0), Spring = (float)spring, Damper = (float)damper, Middle = true, Turn = Sums.Straight }; }

        static void PullBetween()
        {
            var b = new Lump { At = new Vec(0.8f, 0, 0) }; var sum = new PullSum(); var furthest = 0.0;
            for (var i = 0; i < 250; i++) { sum.Begin(b.Weight); sum.Add(Pulls(-1, 60, 10), 0, b.At, b.Turn); sum.Add(Pulls(1, 60, 10), 0.05, b.At, b.Turn); b.Step(sum); furthest = Math.Min(furthest, b.At.X); }
            Equal(b.At.X, 0, 0.01, "where"); Equal(b.Speed.Size(), 0, 0.01, "how fast"); Check(furthest > -0.1, "it swung to " + furthest);
            // One of them pulls three times as hard.
            b = new Lump(); for (var i = 0; i < 250; i++) { sum.Begin(b.Weight); sum.Add(Pulls(-1, 90, 10), 0, b.At, b.Turn); sum.Add(Pulls(1, 30, 10), 0, b.At, b.Turn); b.Step(sum); }
            Equal(b.At.X, -0.5, 0.01, "against a weaker one");
        }

        static void PullOld()
        {
            var b = new Lump(); var sum = new PullSum(); var was = double.MaxValue;
            foreach (var age in new[] { 0, 0.14, 0.2, 0.25, 0.29 }) { sum.Begin(b.Weight); sum.Add(Pulls(0.5, 60, 0), age, b.At, b.Turn); var now = sum.Force(0).Size(); Check(now > 0 && now < was, "at " + age + " s: " + now + " N"); was = now; }
            sum.Begin(b.Weight); sum.Add(Pulls(0.5, 60, 0), 0.3, b.At, b.Turn); Check(sum.Count == 0, "it still pulls");
            sum.Begin(b.Weight); sum.Add(Pulls(500, 5000, 0), 0, b.At, b.Turn); Check(sum.Force(0).Size() <= PullSum.Strongest * b.Mass + 0.01, "too strong: " + sum.Force(0).Size());
        }

        // Three metres from the middle a push moves a panel 46 times as far as at its middle.
        // Pulled along itself, and swinging a little: that must not grow. The first is far lighter at its ends than any real beam, the second is one.
        static void PullAlong()
        {
            foreach (var inertia in new[] { 20f, 300f })
            {
                var b = new Lump { Inertia = new Vec(5, inertia, inertia), Spin = new Vec(0, 0, 0.3f) }; var sum = new PullSum(); var fastest = 0.0; var point = new Vec(3, 0, 0);
                for (var i = 0; i < 500; i++)
                {
                    sum.Begin(b.Weight); sum.Add(new Pull { Point = point, Want = new Vec(4, 0, 0), Spring = 125, Damper = 25, Turn = Sums.Straight }, 0, b.At, b.Turn);
                    b.Step(sum); fastest = Math.Max(fastest, Math.Abs(b.Speed.Y) + 3 * Math.Abs(b.Spin.Z));
                }
                Check(fastest < 2, "inertia " + inertia + ": its end whips about at " + fastest + " m/s"); Equal(b.At.Add(b.Turn.Of(point)).Minus(new Vec(4, 0, 0)).Size(), 0, 0.15, "where it is pulled");
            }
        }

        static void PullEnd()
        {
            var b = new Lump { Inertia = new Vec(5, 20, 20) }; var sum = new PullSum(); var fastest = 0.0; var point = new Vec(3, 0, 0);
            for (var i = 0; i < 250; i++)
            {
                sum.Begin(b.Weight); sum.Add(new Pull { Point = point, Want = new Vec(3, 1, 0), Spring = 125, Damper = 25, Turn = Sums.Straight }, 0, b.At, b.Turn);
                b.Step(sum); fastest = Math.Max(fastest, b.Speed.Size() + 3 * b.Spin.Size());
            }
            Check(fastest < 10, "it whips about at " + fastest + " m/s"); Equal(b.At.Add(b.Turn.Of(point)).Minus(new Vec(3, 1, 0)).Size(), 0, 0.1, "where it is pulled");
        }

        static void PullTurned()
        {
            var b = new Lump(); var sum = new PullSum(); var to = Rot.By(new Vec(0, 1, 0), 1);
            for (var i = 0; i < 150; i++) { sum.Begin(b.Weight); sum.Add(new Pull { Middle = true, Turns = true, Turn = to, TurnSpring = 100, TurnDamper = 20 }, 0, b.At, b.Turn); b.Step(sum); }
            Equal(b.Turn.To(to).Size(), 0, 0.02, "how it is turned"); Equal(b.Spin.Size(), 0, 0.05, "how fast it turns");
        }

        // Each player is pulled along by the part as they see it, a while ago. Their hands pull it to where they are, and the host hears of that a while later.
        // The two in the middle are the hard ones: further away the pull is so soft that it swings less. With PullSum.Guests at 0.08 they fail.
        static void PullFar()
        {
            foreach (var way in new[] { new { Up = 0.05, Shown = 0.2, Most = 0.05 }, new { Up = 0.12, Shown = 0.25, Most = 0.05 }, new { Up = 0.15, Shown = 0.3, Most = 0.3 }, new { Up = 0.2, Shown = 0.25, Most = 0.3 } })
            {
                var b = new Lump { Speed = new Vec(3, 0, 0) }; var sum = new PullSum(); var parts = new List<Lump>(); var hands = new[] { new List<Pull>(), new List<Pull>() }; var me = new[] { new Vec(-1.5f, 0, 0), new Vec(1.5f, 0, 0) }; var goes = new Vec[2]; var furthest = 0.0;
                for (var i = 0; i < 1000; i++)
                {
                    parts.Add(new Lump { At = b.At, Speed = b.Speed });
                    var seen = parts[Math.Max(0, i - (int)Math.Round(way.Shown / Tests.Step))]; var before = i < way.Shown / Tests.Step;
                    sum.Begin(b.Weight);
                    for (var p = 0; p < 2; p++)
                    {
                        var arm = new Vec(p == 0 ? -1.5f : 1.5f, 0, 0);
                        if (!before) goes[p] = goes[p].Add(seen.At.Add(arm).Minus(me[p]).Times(62.5).Add(seen.Speed.Minus(goes[p]).Times(12.5)).Times(Tests.Step));
                        me[p] = me[p].Add(goes[p].Times(Tests.Step));
                        var pull = Pulls(0, 62.5, 12.5); pull.Want = me[p].Minus(arm); pull.Speed = goes[p]; hands[p].Add(pull);
                        sum.Add(hands[p][Math.Max(0, i - (int)Math.Round(way.Up / Tests.Step))], way.Up, b.At, b.Turn);
                    }
                    b.Step(sum); furthest = Math.Max(furthest, b.At.Size());
                }
                Check(b.Speed.Size() < way.Most, "after 20 s it still goes at " + b.Speed.Size() + " m/s, " + way.Shown); Check(furthest < 5, "it swung " + furthest + " m, " + way.Shown);
            }
        }

        // Ways to the host, and how far behind each guest is shown the part.
        static readonly double[][] Trips = { new[] { 0.05, 0.2 }, new[] { 0.1, 0.2 }, new[] { 0.12, 0.25 }, new[] { 0.15, 0.3 }, new[] { 0.2, 0.5 } };

        // What is left of a swing after each second; over 1 it grows. host: whether they pull in this step. share: how much of each pull moves the player and not the part, so a high one is a heavy part.
        static double Swing(Func<int, bool> host, double share, params double[][] guests)
        {
            var b = new Lump { Speed = new Vec(1, 0, 0) }; var sum = new PullSum(); var parts = new List<Lump>(); var all = guests.Length + 1; double early = 0, late = 0;
            var at = new double[all]; var goes = new double[all]; Func<int, Pull> hold = p => { var pull = Pulls(at[p], 125 * (1 - share), 25 * (1 - share)); pull.Speed = new Vec((float)goes[p], 0, 0); return pull; };
            var said = Enumerable.Range(0, all).Select(p => new List<Pull> { hold(p) }).ToArray();
            for (var i = 0; i < 1000; i++)
            {
                parts.Add(new Lump { At = b.At, Speed = b.Speed });
                var here = host(i); if (here && i > 0 && !host(i - 1)) { at[0] = b.At.X; goes[0] = b.Speed.X; }   // they take hold of it where it is
                sum.Begin(b.Weight, here); if (here) sum.Add(hold(0), 0, b.At, b.Turn);
                for (var p = 1; p < all; p++) { var heard = Math.Max(0, i - (int)Math.Round(guests[p - 1][0] / Tests.Step)); heard -= heard % 2; sum.Add(said[p][heard], (i - heard) * Tests.Step, b.At, b.Turn); }   // a packet every second step
                for (var p = here ? 0 : 1; p < all; p++)
                {
                    var seen = parts[p == 0 ? i : Math.Max(0, i - (int)Math.Round(guests[p - 1][1] / Tests.Step))];
                    goes[p] += ((seen.At.X - at[p]) * 125 + (seen.Speed.X - goes[p]) * 25) * share * Tests.Step; at[p] += goes[p] * Tests.Step; said[p].Add(hold(p));
                }
                b.Step(sum);
                var off = Math.Abs(b.Speed.X - goes.Skip(here ? 0 : 1).Average()); if (i >= 200 && i < 400) early = Math.Max(early, off); if (i >= 800) late = Math.Max(late, off);
            }
            return early < 1e-6 ? 0 : Math.Pow(late / early, 1 / 12.0);
        }

        // Left out, as it does swing up there: two guests at 0.2 s and three at 0.15 s, without the host. The page says so.
        static void PullCalm()
        {
            Action<string, double> calm = (what, left) => Check(left < 0.9, what + ": " + left.ToString("0.00") + " of a swing is left after each second");
            foreach (var share in new[] { 0.2, 0.5, 0.8 })
            {
                for (var a = 0; a < 4; a++) for (var c = a; c < 4; c++) calm("two guests, " + Trips[a][0] + " and " + Trips[c][0] + " s, share " + share, Swing(i => false, share, Trips[a], Trips[c]));
                calm("three guests, 0.05 s, share " + share, Swing(i => false, share, Trips[0], Trips[0], Trips[0]));
                foreach (var way in Trips) for (var count = 1; count <= 3; count++) calm("the host and " + count + " guests, " + way[0] + " s, share " + share, Swing(i => true, share, Enumerable.Repeat(way, count).ToArray()));
                calm("the host takes it and lets go twice a second, share " + share, Swing(i => i / 12 % 2 == 0, share, Trips[2], Trips[2]));
            }
        }

        // The host pulls one way and a guest just as hard the other way: it has to stay in the middle, as between two at one PC.
        static void PullAlike()
        {
            foreach (var way in new[] { new { Late = 0.04, Most = 0.01 }, new { Late = 0.08, Most = 0.01 }, new { Late = 0.1, Most = 0.15 } })
            {
                var b = new Lump(); var sum = new PullSum();
                for (var i = 0; i < 500; i++) { sum.Begin(b.Weight, true); sum.Add(Pulls(-1, 60, 10), 0, b.At, b.Turn); sum.Add(Pulls(1, 60, 10), way.Late + i % 2 * Tests.Step, b.At, b.Turn); b.Step(sum); }
                Equal(b.At.X, 0, way.Most, "with " + way.Late + " s to the host");
            }
        }

        static void PullNewest()
        {
            var p = new Pulling(); Check(p.Age(1, 5) > PullSum.Gone, "nothing was heard yet");
            Check(p.Heard(1, new Pulled { Time = 10, Pulls = new Pull[2] }, 10.04), "the first"); Equal(p.Age(1, 10.1), 0.1, 1e-9, "its age");
            Check(!p.Heard(1, new Pulled { Time = 9.96 }, 10.05) && p.Of(1).Length == 2, "one that was overtaken");
            Check(p.Heard(1, new Pulled { Time = 8 }, 10.1) && p.Of(1).Length == 0, "their clock was put back"); Equal(p.Age(1, 10.2), 2.2, 1e-9, "and is wrong now");
            p.Heard(1, new Pulled { Time = 14 }, 10.3); Equal(p.Age(1, 10.5), 0.2, 1e-9, "a clock that is ahead: it still ends"); p.Left(1); Check(p.Age(1, 10.5) > PullSum.Gone, "they left");
        }

        static void FlungOff()
        {
            var way = new Vec(1, 0, 0);
            foreach (var speed in new[] { 1.0, 8.0, 30.0 })
                foreach (var after in new[] { 0.1, 0.25, 0.4 })   // when the position that is shown knows of the throw
                {
                    var f = new Flung(); var was = 0.0; f.Throw(Flung.Name(2, 5), way, speed, 0);
                    for (var t = 0.01; t < 1.6; t += 0.01)
                    {
                        var x = f.Off(t < after ? Flung.Name(2, 4) : Flung.Name(2, 5), t).X + (t < after ? 0 : speed * (t - after));
                        Check(x >= was - 1e-3, "at " + speed + " m/s, known after " + after + ": back from " + was + " to " + x); was = x;
                        if (t < after) Equal(f.Off(Flung.Name(1, 5), t).X, Math.Min(Flung.Most, speed * t), 1e-3, "at " + t);
                    }
                    Equal(was, speed * (1.6 - after), speed * 0.02 + 1e-3, "in the end");
                }
            var twice = new Flung(); twice.Throw(Flung.Name(2, 1), way, 8, 0); var first = twice.Off(0, 0.1).X; twice.Throw(Flung.Name(2, 2), way, 8, 0.1); var last = twice.Off(0, 0.1).X;
            Equal(last, first, 1e-3, "thrown again, at once"); for (var t = 0.11; t < 0.3; t += 0.01) { var x = twice.Off(0, t).X; Check(x >= last - 1e-3, "thrown again: back from " + last + " to " + x); last = x; }
            Check(Flung.Next(2, 0, Flung.Name(2, 7)) == 8 && Flung.Next(2, 0, Flung.Name(1, 7)) == 1 && Flung.Next(2, 3, Flung.Name(2, 7)) == 4, "the next number");
            var never = new Flung(); never.Throw(Flung.Name(0, 63), way, 8, 0); never.Off(0, 0.9); Equal(never.Off(0, 0.99).X, Flung.Most, 1e-3, "nobody has heard of it"); never.Off(0, 1.01); Equal(never.Off(0, 1.5).X, 0, 1e-6, "so it didn't happen");
            var next = new Flung(); next.Throw(Flung.Name(3, 63), way, 8, 0); next.Off(Flung.Name(3, 64), 0.2); Check(next.Off(Flung.Name(3, 64), 0.6).X == 0, "the number starts again at 1"); Check(Flung.Name(3, 64) == Flung.Name(3, 1) && Flung.Name(0, 1) != 0, "names");
            Equal(Flung.Ahead(new Vec(), new Vec(4, 0, 0), 0.4).X, 0.6, 1e-6, "ahead, at most");
        }
    }
}
