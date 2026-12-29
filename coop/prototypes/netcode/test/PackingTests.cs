// DRAFT for N5, all of it passes (2026-12-24). Written against cbe5249 of claude/refactor-frame-1-3e24cb.
// Short records, who is told what, missing changes, and the home network. Uses Refuses of AgendaTests.cs and Equal of PathTests.cs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("packing")]
        static void Packings()
        {
            Test("the message with the numbers", PackTags);
            Test("a packet, and passing it on", PackPacket);
            Test("a player in a packet", PackPlayer);
        }

        static void PackTags()
        {
            var g = new Tag { Number = 7, Group = 99, Parts = 3, Shape = 12, Turn = 5, Middle = new Vec(0.5f, 0, 0), Flags = Tag.Done, Now = new Brief { At = new Vec(1, 2, 3), Turn = Sums.Straight } };
            var bytes = new Tags { Visit = 4, Time = 8.5, By = 2, Groups = new[] { g } }.ToBytes(); var said = Tags.From(bytes); var h = said.Groups[0];
            Check(bytes.Length == 14 + Tag.Size && said.Visit == 4 && said.Time == 8.5 && said.By == 2, bytes.Length + " bytes");
            Check(h.Number == 7 && h.Group == 99 && h.Parts == 3 && h.Shape == 12 && h.Turn == 5 && h.Middle.X == 0.5f && h.Flags == Tag.Done && Worst(h.Now.At, g.Now.At) < 0.0011, "a group");
            g.Number = 0; Refuses(() => Tags.From(new Tags { Groups = new[] { g } }.ToBytes()), "number 0"); Refuses(() => Tags.From(new Tags { By = 4 }.ToBytes()), "player 4");

            // A record that is here before its number means anything.
            var known = new Known(); var before = new List<KeyValuePair<double, Brief>>(); g.Number = 7; Tag found;
            Check(!known.Find(2, 7, out found), "known too early"); known.Later(2, 7, 9, g.Now); known.Later(1, 7, 9, g.Now); known.Is(2, g, before);
            Check(before.Count == 1 && before[0].Key == 9 && known.Find(2, 7, out found) && found.Group == 99, "it waited for its number");
            g.Number = 8; known.Is(2, g, before); Check(!known.Find(2, 7, out found) && known.Find(2, 8, out found), "another number for the same group");
            g.Parts = 0; known.Is(2, g, before); Check(!known.Find(2, 8, out found), "gone");
        }

        static void PackPacket()
        {
            var packet = new byte[Motion.Header + 3 * Brief.Numbered]; Motion.Begin(packet, new Motion.Head { Flags = Motion.Whole, By = 1, Nth = 3, Visit = 200, Time = 1234.56789, Number = 65535 });
            for (ushort i = 0; i < 3; i++) { Brief.Put(packet, Motion.Header + i * Brief.Numbered, (ulong)(i + 10), 2); new Brief { At = new Vec(i, 0, 0) }.Write(packet, Motion.Header + i * Brief.Numbered + 2); }
            int at; var head = Motion.Read(packet, out at);
            Check(head.IsWhole && !head.HasPlayer && head.By == 1 && head.Nth == 3 && head.Visit == 200 && head.Number == 65535 && at == Motion.Header, "header"); Equal(head.Time, 1234.5679, 1e-9, "time"); Check(head.Time == Motion.Round(1234.56789), "Round");
            var passed = (byte[])packet.Clone(); Motion.From(passed, 3); head = Motion.Read(passed, out at);
            Check(head.By == 3 && head.IsWhole && head.Nth == 3 && head.Visit == 200 && Motion.Number(passed, at) == 10 && Motion.Number(passed, at + 2 * Brief.Numbered) == 12 && passed.Skip(1).SequenceEqual(packet.Skip(1)), "passed on");
            Refuses(() => { int x; Motion.Read(new byte[5], out x); }, "too short"); Refuses(() => { int x; Motion.Read(new byte[Motion.Header + 5], out x); }, "half a record");
            var wrong = (byte[])packet.Clone(); Motion.PlayerIs(wrong, 5000); Refuses(() => { int x; Motion.Read(wrong, out x); }, "a player longer than the packet");
            Check(Motion.Short(0) == 0 && Motion.Short(255) == 255 && Motion.Short(256) == 1 && Motion.Short(1) == 1, "the ship in one byte");
            var bad = new byte[Motion.Header + 97]; Motion.Begin(bad, new Motion.Head { Flags = Motion.Player }); Motion.PlayerIs(bad, Players.Write(bad, Motion.Header, new Posed { Pose = new Pose { Qw = 1, Beam = Beam.Melting, Hit = new Vec(float.NaN, 0, 0) } }));
            Array.Resize(ref bad, Motion.Header + 63); Refuses(() => Motion.From(bad, 1), "a player who points at nowhere, before it is passed on");
        }

        static void PackPlayer()
        {
            var bytes = new byte[200]; var p = new Posed { Speed = new Vec(1, 0, -2), Spin = new Vec(0, 1, 0), Took = 77, Pose = new Pose { X = 1, Y = 2, Z = 3, Qw = 1, Push = Push.Up | Push.Leveling, Tool = Tool.Charge, Strain = 40 } };
            Action<int, string> same = (length, what) =>
            {
                var n = Players.Write(bytes, 5, p); var q = Players.Read(bytes, 5, 5 + n, 9, 4.5, 3); Pose a = p.Pose, b = q.Pose;
                Check(n == length && n <= Players.Most, what + ": " + n + " bytes"); Check(q.Number == 3 && q.Took == 77 && b.Visit == 9 && b.Time == 4.5 && b.Push == a.Push && b.Tool == a.Tool && b.Strain == 40 && b.Saw == a.Saw && b.Beam == a.Beam && b.Rope == a.Rope && b.Victim == a.Victim, what);
                Equal(b.SawTurn, a.SawTurn, 0.01, what + ", saw"); Check(b.On == a.On && b.Hit.X == a.Hit.X && b.OnAt.Z == a.OnAt.Z && b.Hook.Part == a.Hook.Part && b.Hook.Normal.Y == a.Hook.Normal.Y, what + ", ends"); Equal(Worst(p.Speed, q.Speed), 0, 0.0021, what + ", speed");
            };
            same(31, "alone"); p.Pose.Saw = true; p.Pose.SawTurn = -123.4f; p.Pose.Tool = Tool.Cutter; same(33, "with the saw");
            p.Pose.Beam = Beam.Melting; p.Pose.Hit = new Vec(5, 6, 7); p.Pose.On = 1234567890123; p.Pose.OnAt = new Vec(0, 0, 9); p.Pose.Rope = Rope.Hooked; p.Pose.Victim = 4; p.Pose.Hook = new RopeEnd { Part = 5, Normal = new Vec(0, 1, 0) }; same(97, "with everything");
            Refuses(() => Players.Read(bytes, 5, 5 + 96, 9, 4.5, 3), "a byte too few"); bytes[5 + 24 + 3] = 5; Refuses(() => Players.Read(bytes, 5, 5 + 97, 9, 4.5, 3), "holding player 5");
        }

        // ---- Who is told what

        [Group("speaker")]
        static void Speakers()
        {
            Test("what is near goes first", SpeakBusy);
            Test("rounding doesn't add up", SpeakLong);
            Test("lost packets", SpeakLoss);
            Test("numbers", SpeakNumbers);
        }

        // One PC that moves groups, and what another one believes about them.
        sealed class Told
        {
            public readonly Speaker Speaker = new Speaker(); public readonly Known Known = new Known(); public readonly Dictionary<ulong, Stance> Real = new Dictionary<ulong, Stance>(), Believed = new Dictionary<ulong, Stance>();
            public double Now; public int Records, Sure, Longest; public Func<bool> Lost = () => false;
            readonly byte[] mPacket = new byte[Motion.Room]; readonly List<KeyValuePair<double, Brief>> mBefore = new List<KeyValuePair<double, Brief>>();

            public void Look()
            {
                Now += 2 * Tests.Step;
                foreach (var name in Real.Keys.ToArray()) { var s = Real[name].Carried(2 * Tests.Step); s.Time = Now; Real[name] = s; Speaker.Look(name, s, 1, 0, 1, false, s.At.Size()); }
                Tags sure;
                while ((sure = Speaker.Certain(1, Now, 0)) != null) foreach (var tag in Tags.From(sure.ToBytes()).Groups) { Sure++; Known.Is(0, tag, mBefore); Believed[tag.Group] = tag.Now.Stance(tag, sure.Time, 0); }
                var length = Speaker.Fill(mPacket, 0, 1, Now, 0); Longest = Math.Max(Longest, length);
                if (Lost()) return;
                var packet = new byte[length]; Array.Copy(mPacket, packet, length); int at; var head = Motion.Read(packet, out at);
                for (; at < length; at += Brief.Numbered) { Tag tag; Records++; Check(Known.Find(0, Motion.Number(packet, at), out tag), "a number that nobody knows"); Believed[tag.Group] = Brief.Read(packet, at + 2).Stance(tag, head.Time, 0); }
            }

            public double Off(ulong name) { var b = Believed[name]; return b.Carried(Now - b.Time).At.Minus(Real[name].At).Size(); }
            public void Knock(ulong name, Vec speed) { var s = Real[name]; s.Speed = speed; Real[name] = s; }
        }

        static Stance Thing5(Random r, double far, double fast) { return new Stance { At = Within(r, far), Turn = Anyhow(r), Speed = Within(r, fast), Spin = Within(r, 0.5), Middle = Within(r, 1), Drag = Stance.PartDrag, Shape = 1 }; }

        // The worst seconds of a big explosion: 620 groups, each knocked 1.1 times a second. Half of all that there is to say doesn't fit.
        static void SpeakBusy()
        {
            var r = new Random(3); var t = new Told(); for (ulong i = 1; i <= 620; i++) t.Real[i] = Thing5(r, i <= 40 ? 6 : 90, 3);
            var near = new List<double>(); var far = new List<double>(); double oldest = 0, held = 0;
            for (var look = 0; look < 500; look++)
            {
                foreach (var name in t.Real.Keys.ToArray()) if (r.NextDouble() < 1.1 * 0.04) t.Knock(name, Within(r, 3));
                t.Look();
                if (look < 50) continue;
                foreach (var pair in t.Real) { var away = pair.Value.At.Size(); (away < 10 ? near : far).Add(t.Off(pair.Key) / Math.Max(1, away)); var had = t.Believed[pair.Key]; oldest = Math.Max(oldest, t.Now - had.Time); if (away < 10 && !had.Coasts && !had.Still) held = Math.Max(held, t.Now - had.Time); }
            }
            near.Sort(); far.Sort();
            Check(t.Longest <= Motion.Room, "a packet of " + t.Longest + " bytes"); Check(t.Speaker.Left > 0, "everything fits, so this tests nothing");
            Check(near.Count > 1000, "nothing is near"); Check(near[near.Count * 95 / 100] < 0.02, "near ones are off by " + near[near.Count * 95 / 100] + " of their distance"); Check(far[far.Count * 95 / 100] < 0.02, "far ones are off by " + far[far.Count * 95 / 100] + " of theirs");
            Check(oldest < Course.Coast, "one wasn't told about for " + oldest + " s, so it stops in the air");
            Check(held < 0.3, "one nearby that they take for pushed wasn't told about for " + held + " s, so it stops in the air");
        }

        static void SpeakLong()
        {
            var r = new Random(4); var t = new Told(); for (ulong i = 1; i <= 20; i++) t.Real[i] = Thing5(r, 5, 4);
            var worst = 0.0;
            for (var look = 0; look < 750; look++) { t.Look(); foreach (var name in t.Real.Keys) worst = Math.Max(worst, t.Off(name) / Math.Max(1, t.Real[name].At.Size() / 5)); }
            Check(worst < 0.016, "off by " + worst); Check(t.Records < 20 * 30 * 1.6, t.Records + " records for 20 things in 30 s");
        }

        static void SpeakLoss()
        {
            var r = new Random(5); var t = new Told { Lost = () => r.NextDouble() < 0.1 }; for (ulong i = 1; i <= 50; i++) t.Real[i] = Thing5(r, 5, 2);
            for (var look = 0; look < 250; look++) { foreach (var name in t.Real.Keys.ToArray()) if (r.NextDouble() < 0.02) t.Knock(name, Within(r, 2)); t.Look(); }
            for (var look = 0; look < 100; look++) t.Look();
            foreach (var name in t.Real.Keys) Check(t.Off(name) < 0.05, name + " is off by " + t.Off(name));
            foreach (var name in t.Real.Keys.ToArray()) { var s = t.Real[name]; s.Speed = s.Spin = new Vec(); t.Real[name] = s; }
            var sure = t.Sure; for (var look = 0; look < 40; look++) t.Look();
            Check(t.Sure == sure + 50, "said for certain that " + (t.Sure - sure) + " of 50 lie still"); foreach (var name in t.Real.Keys) Check(t.Believed[name].Still && t.Off(name) < 0.002, name + " lies still, off by " + t.Off(name));
            var records = t.Records; for (var look = 0; look < 100; look++) t.Look(); Check(t.Records == records && t.Sure == sure + 50, "it goes on about what lies still");
        }

        static void SpeakNumbers()
        {
            var s = new Speaker(); var a = new Stance { Turn = Sums.Straight, Shape = 1 }; var b = a; b.At = new Vec(1, 0, 0);
            s.Look(1, a, 5, 0, 1, false, 0); s.Look(2, b, 5, 0, 1, false, 0); var first = s.Certain(1, 0, 0).Groups; Check(first.Length == 2 && first[0].Number != first[1].Number && s.Certain(1, 0, 0) == null, "two groups");
            for (var i = 2; i < 70000; i++) { a.Shape = i; a.Time = i; s.Look(1, a, 5, 0, 1, false, 0); var said = s.Certain(1, i, 0).Groups; Check(said.Length == 1 && said[0].Number != first[1].Number && said[0].Number != 0, "a number was given out twice, or 0, at " + i); }
            s.Over(2, b); var over = s.Certain(1, 0, 0).Groups; Check(over.Length == 1 && over[0].Flags == Tag.Done && over[0].Number == first[1].Number, "given back"); s.Over(2, b); Check(s.Certain(1, 0, 0) == null, "given back twice");
            s.Look(2, b, 5, 0, 1, false, 0); Check(s.Certain(1, 0, 0).Groups[0].Flags == 0, "taken again");
            s.None(77); s.None(2); over = Tags.From(s.Certain(1, 0, 0).ToBytes()).Groups; Check(over.Length == 2 && over[0].Group == 77 && over[0].Parts == 0 && over[0].Number != 0 && over[1].Parts == 0, "what isn't here"); Check(!s.Quiet(2, 5, 1, 0), "and is forgotten");
        }

        // ---- A change that is missing

        // ---- The home network, over this PC's own

        [Group("lane")]
        static void Lanes()
        {
            Test("loose messages find their own way", () => Lane(true));
            Test("and go through the stream where there is none", () => Lane(false));
        }

        static void Lane(bool open)
        {
            TcpListener listener; IPEndPoint there; HomeLane hosts;
            for (var tries = 0; ; tries++)
            {
                listener = new TcpListener(IPAddress.Loopback, 0); listener.Start(); there = (IPEndPoint)listener.LocalEndpoint;
                try { hosts = new HomeLane(open ? there : new IPEndPoint(IPAddress.Loopback, 0)); break; }   // not open: it listens where nobody sends to
                catch (SocketException) { listener.Stop(); if (tries == 20) throw; }   // some other program has that port already, for UDP
            }
            var client = new TcpClient(); client.Connect(there); var server = listener.AcceptTcpClient();
            using (hosts)
            using (var joins = new HomeLane(new IPEndPoint(IPAddress.Loopback, 0)))
            using (var host = new HomeStream(server, hosts, null))
            using (var guest = new HomeStream(client, joins, there))
            {
                int atHost = 0, atGuest = 0; host.Arrived = (bytes, at) => Interlocked.Increment(ref atHost); guest.Arrived = (bytes, at) => Interlocked.Increment(ref atGuest);
                host.Use(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }); guest.Use(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 });
                var frame = Wire.Pack(Msg.Loose, new byte[20]); var watch = Stopwatch.StartNew(); var sent = 0;
                while (watch.Elapsed.TotalSeconds < (open ? 20 : 1.5) && !(open && host.Apart && guest.Apart && Volatile.Read(ref atHost) > 5 && Volatile.Read(ref atGuest) > 5)) { guest.SendLoose(frame, false); host.SendLoose(frame, false); sent++; Thread.Sleep(20); }
                if (open)
                {
                    Check(host.Apart && guest.Apart && atHost > 5 && atGuest > 5, "after " + sent + " messages the host has " + atHost + " and the guest " + atGuest);
                    using (var stranger = new UdpClient()) stranger.Send(new byte[30], 30, there);
                    for (watch.Restart(); hosts.Strange == 0 && watch.Elapsed.TotalSeconds < 20;) Thread.Sleep(5);
                    Check(hosts.Strange == 1, "a stranger's packet");
                }
                else
                {
                    Check(!host.Apart && !guest.Apart && atHost == 0, "there is no way");
                    host.ReadTimeout = 20000; var got = Wire.Read(host, 1000); Check(got.Type == Msg.Loose && got.Body.Length == 20, "through the stream");
                    guest.SendLoose(frame, true);          // in the middle of another message: it is dropped
                    var last = Wire.Pack(Msg.Bye, new byte[3]); guest.Write(last, 0, last.Length);
                    for (var i = 1; i < sent; i++) Check(Wire.Read(host, 1000).Type == Msg.Loose, "message " + i);
                    Check(Wire.Read(host, 1000).Type == Msg.Bye, "one went into the middle of another message");
                }
            }
            listener.Stop();
        }
    }

    // What changes in N2's tests when Travel and Teller go:
    //   PathTests.TellMany goes: SpeakBusy asks more.
    //   JudgeTimelineTests: Member gets   public readonly Speaker Speaker = new Speaker(); public readonly Known Known = new Known();   for Teller. In this stage everybody is told
    //   the same, with 0 m of distance. Tell: for each thing   m.Speaker.Look(thing.Name, state, 1, 0, b.Arm.Size() + 1, thing.Handled, 0);   and then
    //       Tags sure; while ((sure = m.Speaker.Certain(1, stamp, m.Me)) != null) Send(m, 2, sure.ToBytes(), true);
    //       var length = m.Speaker.Fill(m.Packet, 0, 1, stamp, m.Me); Send(m, 3, m.Packet.Take(length).ToArray(), false);
    //   Take: 2 is Tags: m.Known.Is(said.By, tag, before), Course.Add(tag.Now.Stance(tag, said.Time, said.By), source.Known), and those in before with their own times.
    //         3 is Motion: Source.Heard and Again as now; for each record Known.Find, then Course.Add(Brief.Read(...).Stance(tag, head.Time, head.By), source.KnownBefore), or Known.Later.
}
