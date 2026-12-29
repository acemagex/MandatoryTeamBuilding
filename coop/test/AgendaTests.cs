// What happened on one PC, at the right moment on the others.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("agenda")]
        static void Agendas()
        {
            Test("a change waits for its moment", AgendaWaits);
            Test("changes stay in the host's order", AgendaOrder);
            Test("a player's own cut doesn't wait", AgendaOwn);
            Test("an answer without a moment waits for its turn, and rushes nobody", AgendaTurn);
            Test("nothing waits for ever", AgendaLongest);
            Test("a chain of explosions", AgendaChain);
            Test("beams and blasts, each at its own moment", MomentsEach);
            Test("the moment on its way", HappenedPacked);
            Test("a beam and its cut, seen by a third player", BeamAndCut);
            Test("a beam goes along with the part that it is on", BeamAlong);
        }

        // Whose moment it is, over real connections: from a guest by way of the host, from the host for a guest, and for somebody who came later.
        [Group("moments")]
        static void MomentsOverSessions()
        {
            Test("a moment goes along with what happened", MomentGoes);
            Test("which messages have a moment", WhichHaveOne);
        }

        static void MomentGoes()
        {
            using (var host = new Session(Make(true)))
            using (var a = JoinAs("A"))
            using (var b = JoinAs("B"))
            {
                Next(a, Msg.Connected); Next(b, Msg.Connected); Wait(() => a.Others().Length == 2 && b.Others().Length == 2, "three players");
                var flash = new CutFlash { Visit = 1, Seconds = 0.2f }.ToBytes();
                a.Moment = () => new Happened { Time = 123.4567, By = (byte)b.Me };   // it says that it was somebody else
                a.Send(Msg.Flash, flash);
                foreach (var s in new[] { host, b }) { var f = Next(s, Msg.Flash); Check(Math.Abs(f.When.Time - 123.4567) < 0.0001 && f.When.By == a.Me && f.Body.SequenceEqual(flash), "a beam from " + a.Me + " came as from " + f.When.By + " at " + f.When.Time); }
                host.Send(Msg.Gone, new PartsGone { Visit = 1, Step = 1, Parts = new ulong[] { 5 } }.ToBytes(), new Happened { Time = 7, By = (byte)b.Me });
                foreach (var s in new[] { a, b }) { var f = Next(s, Msg.Gone); Check(f.When.Time == 7 && f.When.By == b.Me && PartsGone.From(f.Body).Step == 1, "for another player"); }
                var before = host.Time; host.Send(Msg.Gone, new PartsGone { Visit = 1, Step = 2, Parts = new ulong[] { 5 } }.ToBytes());
                var now = Next(a, Msg.Gone); Check(now.When.By == 0 && now.When.Time > before - 0.001 && now.When.Time <= host.Time + 0.001, "the host's own, now");
                host.SendTo(b.Me, Msg.Gone, new PartsGone { Visit = 1, Step = 3, Parts = new ulong[] { 5 } }.ToBytes()); Next(b, Msg.Gone);
                Check(Next(b, Msg.Gone).When.By == Happened.Past, "what happened before they came");
            }
        }

        static void WhichHaveOne()
        {
            const string InTime = "Cut Cuts Gone Joints Burn Use Switched Salvage Rooms Hazards Cold Flash Blast Sound Shove Fallen Cry";
            foreach (var m in Messages.All) { Check(m.InTime == InTime.Split(' ').Contains(m.Type.ToString()), m.Type + (m.InTime ? " has a moment, and isn't on the list" : " has no moment")); Check(!m.InTime || m.Travels == Travels.Certain, m.Type + " may get lost, and has a moment"); }
        }

        static void BeamAlong()
        {
            var turn = Rot.By(new Vec(0.3f, -0.5f, 0.2f), 1); var part = new Vec(10, 2, -3);
            var flash = new CutFlash { Visit = 1, Seconds = 0.2f, Part = 5, PartAt = part, PartTurn = turn, FromA = part.Add(turn.Of(new Vec(1, 0, 0))), ToA = part.Add(turn.Of(new Vec(0, 1, 0))), FromB = part.Add(turn.Of(new Vec(0, 0, 1))), ToB = part };
            var there = new Vec(10.5f, 2.1f, -3); var turned = Rot.By(new Vec(0, 0.1f, 0), 1) * turn; var seen = CutFlash.From(flash.ToBytes()).On(there, turned);
            Equal(seen.FromA.Minus(there.Add(turned.Of(new Vec(1, 0, 0)))).Size() + seen.ToA.Minus(there.Add(turned.Of(new Vec(0, 1, 0)))).Size() + seen.FromB.Minus(there.Add(turned.Of(new Vec(0, 0, 1)))).Size() + seen.ToB.Minus(there).Size(), 0, 0.0001, "it isn't on the same places of the part");
        }

        static Happened Then(double time, int by = 0) { return new Happened { Time = time, By = (byte)by }; }

        // All that may be made now.
        static string Made(Agenda<string> agenda, double now, params double[] behind)
        {
            var made = new List<string>(); string what;
            while (agenda.Next(by => now - behind[by], now, out what)) made.Add(what);
            return string.Join(" ", made);
        }

        static void Is(string value, string should, string what) { Check(value == should, what + ": \"" + value + "\", should be \"" + should + "\""); }

        static void AgendaWaits()
        {
            var a = new Agenda<string>();
            a.Add("cut", Then(10), Due.InTime, 10.05);
            Is(Made(a, 10.07, 0.1), "", "too early"); Is(Made(a, 10.081, 0.1), "cut", "a physics step before its moment");
            Check(a.Count == 0 && a.InTime == 1 && a.TooLate == 0, "counted wrong");
            a.Add("late", Then(10), Due.InTime, 10.2);
            Is(Made(a, 10.2, 0.1), "late", "too late already"); Check(a.TooLate == 1, "not counted"); Equal(a.Worst, 0.1, 1e-6, "too late by");
        }

        static void AgendaOrder()
        {
            // The host's own cut comes first in the ship, but its moment is later than that of the guest's cut.
            var a = new Agenda<string>();
            a.Add("host's", Then(10.03, 0), Due.InTime, 10.06); a.Add("guest's", Then(10, 1), Due.InTime, 10.06);
            Is(Made(a, 10.07, 0.1, 0.1), "", "nothing is due"); Is(Made(a, 10.09, 0.1, 0.1), "host's guest's", "the second one is due, so both are"); Check(a.Early == 1, "not counted as early");
            // The other way round the second one waits for itself.
            a.Add("guest's", Then(20, 1), Due.InTime, 20.05); a.Add("host's", Then(20.03, 0), Due.InTime, 20.05);
            Is(Made(a, 20.09, 0.1, 0.1), "guest's", "only the first"); Is(Made(a, 20.12, 0.1, 0.1), "host's", "then the other");
        }

        static void AgendaOwn()
        {
            var a = new Agenda<string>();
            a.Add("blast", Then(10, 0), Due.InTime, 10.03); a.Add("mine", Then(9.95, 1), Due.Now, 10.03); a.Add("next", Then(10.02, 0), Due.InTime, 10.03);
            Is(Made(a, 10.03, 0.1, 0.1), "blast mine", "own cut"); Is(Made(a, 10.11, 0.1, 0.1), "next", "what comes after it");
        }

        static void AgendaTurn()
        {
            var a = new Agenda<string>();
            a.Add("cut", Then(10), Due.InTime, 10.03); a.Add("answer", new Happened(), Due.InTurn, 10.03);
            Is(Made(a, 10.04, 0.1), "", "it rushed the cut"); Is(Made(a, 10.09, 0.1), "cut answer", "in turn");
            a.Add("alone", new Happened(), Due.InTurn, 11); Is(Made(a, 11, 0.1), "alone", "nothing before it");
        }

        static void AgendaLongest()
        {
            var a = new Agenda<string>();
            a.Add("from a wrong clock", Then(99), Due.InTime, 10); a.Add("after it", Then(10), Due.InTime, 10);
            Is(Made(a, 10.05, 0.1), "", "too early"); Is(Made(a, 10.09, 0.1), "from a wrong clock after it", "the next one's moment frees it");
            a.Add("wrong", Then(99), Due.InTime, 20); Is(Made(a, 20.5, 0.1), "", "too early"); Is(Made(a, 20.61, 0.1), "wrong", "long enough");
        }

        // 355 changes in 5 seconds, as in the big explosion on record. The game needs a few frames for each, so they queue up.
        static void AgendaChain()
        {
            var a = new Agenda<int>(); var random = new Random(5); var times = Enumerable.Range(0, 355).Select(i => 10 + 5 * random.NextDouble()).OrderBy(t => t).ToArray();
            int next = 0, made = 0, busy = 0; var late = new List<double>();
            for (var now = 10.0; now < 17; now += 1 / 130.0)
            {
                while (next < times.Length && times[next] + 0.04 < now) { a.Add(next, Then(times[next]), Due.InTime, now); next++; }
                if (busy > 0) { busy--; continue; }
                int what; var at = now;
                while (busy == 0 && a.Next(by => at - 0.1, now, out what)) { Check(what == made, "out of order: " + what + " after " + (made - 1)); late.Add(now - 0.1 - times[what]); made++; if (what % 3 == 0) busy = 3; }   // a third of them are cuts
            }
            Check(made == 355, "made " + made); late.Sort();
            Console.WriteLine("     355 changes in 5 s: half within " + (late[177] * 1000).ToString("F0") + " ms of their moment, the last at " + (late[354] * 1000).ToString("F0") + " ms");
            Check(late[0] > -0.0201 && late[177] < 0.05 && late[354] < 0.4, "from " + late[0] + " to " + late[354]);
        }

        static void MomentsEach()
        {
            var m = new Moments<string>(); string what; Func<int, double> shown = by => by == 0 ? 9.9 : 9.8;
            m.Add("blast", Then(9.9, 0), 9.95); m.Add("beam", Then(9.85, 1), 9.95); m.Add("sound", Then(9.8, 1), 9.95);
            Check(m.Next(shown, 10, 0, out what) && what == "sound", "the earliest first: " + what); Check(m.Next(shown, 10, 0, out what) && what == "blast", "then the other: " + what); Check(!m.Next(shown, 10, 0, out what) && m.Count == 1, "too early");
            m.Left(1); Check(m.Count == 0, "of a player who left");
            for (var i = 0; i < 2000; i++) m.Add("noise", Then(99), 10);
            Check(m.Count == Moments<string>.Most, "it keeps " + m.Count);
        }

        static void HappenedPacked()
        {
            byte[] body; var h = Happened.Unpack(Happened.Pack(12345.67891, 3, new byte[] { 7, 8 }), 4, out body);
            Equal(h.Time, 12345.6789, 0.00006, "time"); Check(h.By == 3 && body.Length == 2 && body[1] == 8, "by or body");
            Check(Happened.Unpack(Happened.Pack(0, Happened.Past, new byte[1]), 4, out body).By == Happened.Past, "history has no moment");
            Refuses(() => Happened.Unpack(new byte[4], 4, out body), "too short"); Refuses(() => Happened.Unpack(Happened.Pack(1, 4, new byte[0]), 4, out body), "a player who can't be");
        }

        static int Which(byte[] m) { byte[] body; Happened.Unpack(m.Skip(1).ToArray(), 4, out body); return BitConverter.ToInt32(body, 0); }

        // Player 1 fires. The beam goes straight to the others, the cut goes to the host, who needs two frames for it and then
        // tells everyone. Player 2 has to see both at once.
        static void BeamAndCut()
        {
            var bad = new List<string>();
            foreach (var way in new[] { new { Text = AsPlayed, Host = 130.0 }, new { Text = "Far", Host = 130.0 }, new { Text = AsPlayed, Host = 45.0 }, new { Text = "ping=60 wobble=40 loss=3", Host = 130.0 } })
            {
                Rough first = Rough.Parse(way.Text), second = Rough.Parse(way.Text); first.Start = second.Start = 0;
                RoughLane up = new RoughLane(first, 1, true), down = new RoughLane(second, 2, false);
                var timeline = new Timeline(4); var agenda = new Agenda<int>(); var beams = new Moments<int>(); var random = new Random(3);
                double shot = 1, pose = 0, hostNext = 0, seenNext = 0; ushort number = 0; int shots = 0;
                var working = new List<KeyValuePair<double, byte[]>>(); Dictionary<int, double> beamAt = new Dictionary<int, double>(), cutAt = new Dictionary<int, double>(); var firedAt = new List<double>();
                // How long a cut's packets were held up, both ways together: longer than the way and its wobble. That is a lost packet, or waiting behind one.
                var held = new List<double>(); var passedOn = new Dictionary<int, double>(); Func<double, double, double> over = (sent, due) => Math.Max(0, due - sent - first.Ping / 2 - first.Wobble);
                for (var t = 0.0; t < 1000; t += 0.001)    // long enough for 1,100 cuts: at Far 1% lose their packet, and of 200 that can be 3% by chance. Everybody's clock is right here: that is N2's part
                {
                    if (t >= pose) { pose += 0.04; up.AddLoose(new byte[] { 1 }.Concat(BitConverter.GetBytes(t)).ToArray(), t); }
                    if (t >= shot) { shot += 0.4 + random.NextDouble(); firedAt.Add(t); held.Add(0); up.Add(new byte[] { 2 }.Concat(Happened.Pack(t, 1, BitConverter.GetBytes(shots))).ToArray(), t); up.Add(new byte[] { 3 }.Concat(Happened.Pack(t, 1, BitConverter.GetBytes(shots++))).ToArray(), t); }
                    // Positions and beams are passed on when they come in, a cut when the host's game has made it.
                    foreach (var m in up.TakeLoose(t)) down.AddLoose(m.Value, m.Key);
                    while (up.Any && up.Due <= t) { var due = up.Due; var m = up.Take(); if (m[0] == 2) { down.Add(m, t); continue; } var of = Which(m); held[of] += over(firedAt[of], due); working.Add(new KeyValuePair<double, byte[]>(due, m)); }
                    if (t >= hostNext)
                    {
                        hostNext = t + 1 / way.Host;
                        for (var i = working.Count - 1; i >= 0; i--) if (working[i].Value[0] == 5) { passedOn[Which(working[i].Value)] = t; down.Add(new byte[] { 3 }.Concat(working[i].Value.Skip(1)).ToArray(), t); working.RemoveAt(i); } else working[i].Value[0]++;   // 3: just in. 4: the game has it. 5: it is made
                    }
                    if (t < seenNext) continue;
                    seenNext = t + 1 / 100.0;
                    foreach (var m in down.TakeLoose(t)) timeline.Poses(1).Heard(++number, BitConverter.ToDouble(m.Value, 1), 0, true, m.Key);
                    while (down.Any && down.Due <= t)
                    {
                        byte[] body; var due = down.Due; var m = down.Take(); var when = Happened.Unpack(m.Skip(1).ToArray(), 4, out body); var which = BitConverter.ToInt32(body, 0);
                        if (m[0] == 3) held[which] += over(passedOn[which], due);
                        if (m[0] == 2) beams.Add(which, when, t); else agenda.Add(which, when, Due.InTime, t);
                    }
                    timeline.Frame(t, t);
                    Func<int, double> shown = by => timeline.At(t, by);
                    int what;
                    while (beams.Next(shown, t, 0, out what)) beamAt[what] = t;
                    while (agenda.Next(shown, t, out what)) cutAt[what] = t + Step;
                }
                // Looked at in the end: a cut can come before its beam too, and that has to count.
                var apart = cutAt.Where(c => firedAt[c.Key] > 10 && firedAt[c.Key] < 998 && beamAt.ContainsKey(c.Key)).Select(c => c.Value - beamAt[c.Key]).OrderBy(v => v).ToList();
                Check(apart.Count > 1000 && apart.Count == firedAt.Count(f => f > 10 && f < 998), "some never came: " + apart.Count);
                double low = apart[(int)(0.025 * apart.Count)], high = apart[(int)(0.975 * apart.Count)], last = apart[apart.Count - 1];
                Console.WriteLine("     " + way.Text + ", host at " + way.Host + " fps: 95% of " + apart.Count + " cuts from " + (low * 1000).ToString("F0") + " to " + (high * 1000).ToString("F0") + " ms after the beam, the last at " + (last * 1000).ToString("F0") + "; " + agenda.TooLate + " too late");
                var lossy = way.Text.Contains("loss=3");
                if (low < -0.02 || high > (lossy ? 0.2 : 0.045)) bad.Add(way.Text + ", host at " + way.Host + ": 95% from " + low + " to " + high);
                // Every single one, not 95%: a cut trails its beam only by what the connection held it up.
                var why = cutAt.Where(c => firedAt[c.Key] > 10 && firedAt[c.Key] < 998 && beamAt.ContainsKey(c.Key)).Select(c => c.Value - beamAt[c.Key] - held[c.Key]).OrderBy(v => v).Last();
                Console.WriteLine("     " + held.Count(h => h > 0) + " were held up on the way; without that the last one came at " + (why * 1000).ToString("F0") + " ms");
                if (why > 0.045) bad.Add(way.Text + ", host at " + way.Host + ": one came " + why + " after its beam, and the connection isn't why");
                // One lost packet costs 90 ms, 180 at Far. Two for the same cut are 1 in 14,000 there.
                if (way.Text == "Far" ? apart.Count(v => v > 0.25) > 1 : last > (lossy ? 0.4 : 0.15)) bad.Add(way.Text + ", host at " + way.Host + ": the last one at " + last);
            }
            Check(bad.Count == 0, string.Join("; ", bad.ToArray()));
        }
    }
}
