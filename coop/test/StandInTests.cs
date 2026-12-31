// The stand-in for another PC (FakePeer.cs), without the game. The test plays the real player, and the stand-in is a process of its own with
// the options that test\run-local.ps1 gives it. A run in the game proves only what the stand-in gives it the chance to: on 25 December 2026
// three runs showed nothing of what they are for, as the stand-in asked too rarely, broke too late, or had gone.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("standin")]
        static void StandIns()
        {
            Test("run 116: it asks for ten cuts in the second ship too", AsksInEachShip);
            Test("run 118: its pay breaks in the middle of the salvage, and stays broken for who joins again", BreaksInTheMiddle);
            Test("run 118: it says when the recording leaves nothing to salvage after that", NothingAfterTheBreak);
            Test("run 64: it waits with its countdown until the guest is done, and then goes on at the recorded pace", WaitsWithItsCountdown);
            Test("run 236: told to hold the player it doesn't reel them in, told to reel it does, and then it stops", HoldsOrReels);
            Test("run 24: hosting, it leaves when the guest says so, and not before", LeavesWhenTold);
            Test("run 58: hosting on another port first doesn't reach them, then all three come and one leaves", HostedElsewhereFirst);
            Test("one that is there when the hosting ends doesn't come back, so that check would fail", GoneWithTheFirst);
        }

        [Group("recorded")]   // not with those above, so that the build doesn't wait for them one after the other
        static void RecordedShips()
        {
            Test("run 224: a career's ships come in the order they were recorded, each with all of its shifts", ShipsOfACareer);
            Test("run 222: other ships come shuffled, a moment after the last one is loaded", OtherShipsShuffled);
            Test("a recording with a message that has changed since is told from one that can be read", OldRecording);
            Test("run 237: the host is still at home when the guest has left and joins again", BackToAHostAtHome);
        }

        sealed class StandIn : IDisposable
        {
            readonly Process mProcess;
            readonly StringBuilder mSaid = new StringBuilder();

            // last: hosting, the order of the ships; joining, after how many seconds it leaves. options: SHIPCOOP_FAILS=Pay and the like.
            public StandIn(string role, string name, string folder, int last, params string[] options)
            {
                var start = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "-stand-in " + role + " " + sPort + " ABCD-2345 g 1 b " + name + " \"" + folder + "\" " + last)
                    { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true };
                foreach (var o in options) start.EnvironmentVariables[o.Split('=')[0]] = o.Split('=')[1];
                mProcess = new Process { StartInfo = start };
                mProcess.OutputDataReceived += (s, e) => { if (e.Data != null) lock (mSaid) mSaid.AppendLine(e.Data); };
                mProcess.Start();
                mProcess.BeginOutputReadLine();
            }

            public string Said { get { lock (mSaid) return mSaid.ToString(); } }
            public bool Gone { get { return mProcess.HasExited; } }
            public void Dispose() { if (!mProcess.HasExited) mProcess.Kill(); mProcess.WaitForExit(); mProcess.Dispose(); }
        }

        static void InFolder(Action<string> with)
        {
            var folder = Path.Combine(Path.GetTempPath(), "shipcoop-standin-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try { with(folder); }
            finally { Directory.Delete(folder, true); }
        }

        static ShipParts SmallShip(int visit) { return new ShipParts { Visit = visit, Parts = Enumerable.Range(1, 20).Select(n => new Part { Id = (ulong)n, X = n }).ToArray() }; }

        static void OldRecording()
        {
            InFolder(folder =>
            {
                var file = Path.Combine(folder, "00.changes"); var crew = new Crew { Round = 3, Ship = "Lynx", Ready = new[] { 0 } }.ToBytes();
                Action<byte, byte[]> add = (type, body) => { using (var to = new BinaryWriter(File.Open(file, FileMode.Append))) { to.Write(1.5); to.Write(type); to.Write(body.Length); to.Write(body); } };
                File.WriteAllBytes(Path.Combine(folder, "00.parts"), SmallShip(1).ToBytes());
                Check(RecordedMessages.Unreadable(folder) == null, "a ship in which nothing happened: " + RecordedMessages.Unreadable(folder));
                add((byte)Msg.Crew, crew); add((byte)Msg.Chat, new Chat { Text = "home" }.ToBytes());
                Check(RecordedMessages.Unreadable(folder) == null, "one of this build: " + RecordedMessages.Unreadable(folder));
                add((byte)Msg.Crew, crew.Concat(new byte[] { 0 }).ToArray());   // as if it had had one list more
                Check(RecordedMessages.Unreadable(folder) == "1 of 2 Crew (Message has extra data)", "one of them is longer: " + RecordedMessages.Unreadable(folder));
                add(199, new byte[4]);
                Check(RecordedMessages.Unreadable(folder) == "1 of 1 199, 1 of 2 Crew (Message has extra data)", "a number that nobody has: " + RecordedMessages.Unreadable(folder));
                File.Delete(file); add((byte)Msg.Crew, crew); File.WriteAllBytes(file, File.ReadAllBytes(file).Take(20).ToArray());
                Check(RecordedMessages.Unreadable(folder) == "1 of 1 the end of 00.changes (cut short)", "the run was killed while it recorded: " + RecordedMessages.Unreadable(folder));
            });
        }

        static void AsksInEachShip()
        {
            InFolder(folder =>
            {
                using (var host = new Session(Make(true)))
                using (var other = new StandIn("join", "Test-1", folder, 0, "SHIPCOOP_FAILS=Sharing"))
                {
                    Next(host, Msg.Connected);
                    foreach (var visit in new[] { 1, 2 })
                    {
                        host.Send(Msg.ShipParts, SmallShip(visit).ToBytes());
                        var cuts = 0; Frame f;
                        Wait(() => { while (host.TryReceive(out f)) if (f.Type == Msg.Cut && CutRequest.From(f.Body).Visit == visit) cuts++; return cuts >= 10; }, "ten cuts in ship " + visit, 20);
                    }
                }
            });
        }

        // Order 34 once did nothing at all, and the run measured how far somebody drifts whom nobody holds.
        static void HoldsOrReels()
        {
            InFolder(folder =>
            {
                using (var host = new Session(Make(true)))
                using (var other = new StandIn("join", "Test-1", folder, 0))
                {
                    Next(host, Msg.Connected);
                    foreach (var order in new[] { 34, 3, 34 })
                    {
                        host.Send(Msg.Mark, new Mark { Visit = 1, On = true, At = new RopeEnd { Part = ulong.MaxValue, Point = new Vec(10, 0, 0), Normal = new Vec(order, 0, 0) } }.ToBytes());
                        var does = false; Frame f;
                        Wait(() =>
                        {
                            host.SendPose(Said(At(host.Time, 1)));
                            while (host.TryReceive(out f)) if (f.Type == Msg.Pose) { var pose = ShipCoop.Posed.From(f.Body).Pose; does = pose.Rope == Rope.Hooked && pose.Victim == 1 && pose.Reels == (order == 3); }
                            return does;
                        }, "what order " + order + " asks for", 20);
                    }
                }
            });
        }

        // ---- Run 24: a number of seconds after sharing was too early for a slower PC, which hadn't begun to load the ship by then

        static void LeavesWhenTold()
        {
            InFolder(folder =>
            {
                WriteCareer(folder, PayNews(0));
                using (var other = new StandIn("host", "Test-1", folder, 1, "SHIPCOOP_STAY=1"))
                using (var join = InCareer(new List<Frame>()))
                {
                    Check(!other.Gone && join.State == Link.Connected, "before it is told: " + other.Said);
                    join.Send(Msg.Mark, new Mark { Visit = 0, On = true, At = new RopeEnd { Part = ulong.MaxValue, Point = new Vec(), Normal = new Vec(35, 0, 0) } }.ToBytes());
                    Frame f; Wait(() => { while (join.TryReceive(out f)) { } return other.Gone && join.State != Link.Connected; }, "that it leaves: " + other.Said, 20);
                    Check(other.Said.Contains("order 35"), other.Said);
                }
            });
        }

        // ---- Run 118: a career that another PC recorded

        static Frame PayNews(double each) { return new Frame { Type = Msg.Shift, Body = new ShiftNews { Visit = 7, Number = 1, State = ShiftState.Working, Players = new[] { new Share { Player = 0, Name = "Cutter", Here = true, Pay = each }, new Share { Player = 1, Name = "Test-1", Here = true, Pay = each } } }.ToBytes() }; }
        static Frame Scrap(int first, int many) { return new Frame { Type = Msg.Salvage, Body = new Salvaged { Visit = 7, Items = Enumerable.Range(first, many).Select(n => new Salvaged.Item { Part = (ulong)n, How = Outcome.Salvaged, By = 2 }).ToArray() }.ToBytes() }; }
        static int Scrapped(IEnumerable<Frame> frames) { return frames.Where(f => f.Type == Msg.Salvage).Sum(f => Salvaged.From(f.Body).Items.Length); }

        // As the stand-in writes it down while it joins: a tenth of a second between two of them.
        static void WriteCareer(string folder, params Frame[] changes) { WriteShip(folder, "00", 7, true, changes, i => i * 0.1); }

        static void WriteShip(string folder, string name, int visit, bool career, Frame[] changes, Func<int, double> at)
        {
            File.WriteAllBytes(Path.Combine(folder, name + ".level"), new LevelInfo { Visit = visit, Ship = LevelInfo.NoShip, Career = career }.ToBytes());
            File.WriteAllBytes(Path.Combine(folder, name + ".parts"), SmallShip(visit).ToBytes());
            using (var to = new BinaryWriter(File.Create(Path.Combine(folder, name + ".changes"))))
                for (var i = 0; i < changes.Length; i++) { to.Write(at(i)); to.Write((byte)changes[i].Type); to.Write(changes[i].Body.Length); to.Write(changes[i].Body); }
        }

        // Joins as the real player does, up to when the ship is loaded. key: for one who comes back, as the game sends the same one each time.
        static Session InCareer(List<Frame> heard, byte[] key = null)
        {
            var settings = Make(false); settings.Key = key;
            var join = new Session(settings); Frame f = null;
            Wait(() => { while (join.TryReceive(out f)) { heard.Add(f); if (f.Type == Msg.ShipParts) return true; } return false; }, "the ship");
            var parts = ShipParts.From(f.Body);
            join.Send(Msg.ShipResult, ShipResult.Compare(parts, parts).ToBytes());
            return join;
        }

        static void HearAll(Session join, List<Frame> heard, int scrapped)
        {
            Frame f;
            Wait(() => { while (join.TryReceive(out f)) heard.Add(f); return Scrapped(heard) >= scrapped && heard.Any(x => x.Type == Msg.TurnedOff); }, "all of the salvage, and that the pay broke", 30);
        }

        static void BreaksInTheMiddle()
        {
            InFolder(folder =>
            {
                // Half of it is gone after the second news with pay. By the third nothing is left.
                WriteCareer(folder, PayNews(0), Scrap(1, 1), Scrap(2, 1), PayNews(100), Scrap(3, 2), PayNews(200), Scrap(5, 4), PayNews(600), PayNews(600));
                using (var other = new StandIn("host", "Test-1", folder, 1, "SHIPCOOP_FAILS=Pay", "SHIPCOOP_STAY=1"))
                {
                    var heard = new List<Frame>();
                    using (var join = InCareer(heard))
                    {
                        HearAll(join, heard, 8);
                        var at = heard.FindIndex(f => f.Type == Msg.TurnedOff); var before = heard.Take(at).ToArray(); var after = heard.Skip(at).ToArray();
                        var last = before.LastOrDefault(f => f.Type == Msg.Shift);
                        Check(last != null && ShiftNews.From(last.Body).Mine(1, "Laptop").Pay == 200, "the last news before it has pay for this player");
                        Check(TurnedOff.From(heard[at].Body).Which == FeatureId.Pay && Scrapped(before) == 4 && Scrapped(after) == 4, "salvaged before it " + Scrapped(before) + ", after it " + Scrapped(after));
                        Thread.Sleep(500); Frame f1; while (join.TryReceive(out f1)) heard.Add(f1);
                        Check(!heard.Skip(at).Any(f => f.Type == Msg.Shift), "news of the shift after its pay broke");
                    }
                    heard.Clear();
                    using (var join = InCareer(heard))
                    {
                        Check(heard.FindIndex(f => f.Type == Msg.TurnedOff) >= 0 && heard.FindIndex(f => f.Type == Msg.TurnedOff) < heard.FindIndex(f => f.Type == Msg.Level), "joining again: that the pay is off comes before the ship");
                        HearAll(join, heard, 8);
                        Check(!heard.Any(f => f.Type == Msg.Shift), "joining again: news of the shift");
                    }
                }
            });
        }

        static void NothingAfterTheBreak()
        {
            InFolder(folder =>
            {
                WriteCareer(folder, PayNews(0), Scrap(1, 8), PayNews(400), PayNews(400));
                using (var other = new StandIn("host", "Test-1", folder, 1, "SHIPCOOP_FAILS=Pay", "SHIPCOOP_STAY=1"))
                using (InCareer(new List<Frame>()))
                    Wait(() => other.Said.Contains("NOTHING is left to salvage"), "that it says so: " + other.Said);
            });
        }

        // ---- Run 64: the guest's test in the Hab takes longer than the real host did there

        static Frame CrewNews(float left) { return new Frame { Type = Msg.Crew, Body = new ShipCoop.Crew { Round = 3, Left = left }.ToBytes() }; }

        static void WaitsWithItsCountdown()
        {
            InFolder(folder =>
            {
                WriteCareer(folder, new[] { PayNews(0), CrewNews(-1), CrewNews(3) }.Concat(Enumerable.Repeat(CrewNews(-1), 20)).Concat(new[] { PayNews(100) }).ToArray());
                using (var other = new StandIn("host", "Test-1", folder, 1, "SHIPCOOP_CREW=1"))
                {
                    var heard = new List<Frame>(); Frame f; Func<float[]> lefts = () => heard.Where(x => x.Type == Msg.Crew).Select(x => ShipCoop.Crew.From(x.Body).Left).ToArray();
                    using (var join = InCareer(heard))
                    {
                        Wait(() => { while (join.TryReceive(out f)) heard.Add(f); return other.Said.Contains("waits with its countdown"); }, "that it waits");
                        Thread.Sleep(3000); while (join.TryReceive(out f)) heard.Add(f);
                        Check(lefts().SequenceEqual(new[] { -1f }), "before the guest is done: " + string.Join(" ", lefts()));
                        var asked = Session.Now;
                        join.Send(Msg.Mark, new Mark { Visit = 7, On = true, At = new RopeEnd { Part = ulong.MaxValue, Point = new Vec(), Normal = new Vec(26, 0, 0) } }.ToBytes());
                        Wait(() => { while (join.TryReceive(out f)) heard.Add(f); return heard.Count(x => x.Type == Msg.Shift) == 2; }, "the rest of the recording", 20);
                        Check(lefts().Length == 22 && lefts()[1] == 3 && lefts().Skip(2).All(l => l == -1), "after it: " + string.Join(" ", lefts()));
                        Check(Session.Now - asked > 1, "what it had to say meanwhile came at once: " + (Session.Now - asked).ToString("F2") + " s for 2.1");   // less than 2.1 when this PC is busy
                        Check(other.Said.Contains("order 26") && !other.Said.Contains("NOTHING came"), other.Said);
                    }
                }
            });
        }

        // ---- Run 224: the host claimed another ship for the third shift. The stand-in played that one first, and went on before its shifts were over

        // Two ships with three shifts each, and what a guest hears of them up to `last`: "ship 7", and "7.3" for the third shift there.
        static string Hears(bool career, double third, string last)
        {
            var heard = new List<string>();
            InFolder(folder =>
            {
                foreach (var visit in new[] { 7, 8 })
                    WriteShip(folder, "0" + (visit - 7), visit, career, Enumerable.Range(1, 3).Select(n => new Frame { Type = Msg.Shift, Body = new ShiftNews { Visit = visit, Number = n, State = ShiftState.Working, Players = new Share[0] }.ToBytes() }).ToArray(), i => i < 2 ? i * 0.1 : third);
                using (var other = new StandIn("host", "Test-1", folder, 1))   // 1 as in the runs, and that shuffle has the second one first
                using (var join = new Session(Make(false)))
                {
                    Frame f; var end = Session.Now + 30;
                    while (!heard.Contains(last) && Session.Now < end)
                    {
                        while (join.TryReceive(out f))
                            if (f.Type == Msg.ShipParts) { var parts = ShipParts.From(f.Body); heard.Add("ship " + parts.Visit); join.Send(Msg.ShipResult, ShipResult.Compare(parts, parts).ToBytes()); }
                            else if (f.Type == Msg.Shift) { var news = ShiftNews.From(f.Body); heard.Add(news.Visit + "." + news.Number); }
                        Thread.Sleep(5);
                    }
                }
            });
            return string.Join(" ", heard);
        }

        static void ShipsOfACareer()
        {
            var heard = Hears(true, 1.4, "8.3");   // later than the second that lies between two ships
            Check(heard == "ship 7 7.1 7.2 7.3 ship 8 8.1 8.2 8.3", heard);
        }

        static void OtherShipsShuffled()
        {
            var heard = Hears(false, 60, "ship 7");
            Check(heard == "ship 8 8.1 8.2 ship 7", heard);
        }

        // ---- Run 237: part 5 of test\game\FromHabTest.cs. On 27 December 2026 nobody was there any more, as the stand-in had gone when the guest left

        static void BackToAHostAtHome()
        {
            InFolder(folder =>
            {
                WriteCareer(folder, PayNews(0), new Frame { Type = Msg.Board, Body = new HostBoard { Career = true, There = true, Ships = new[] { new BoardShip { Key = 5, As = Listed.InBay } } }.ToBytes() },
                    new Frame { Type = Msg.Crew, Body = new ShipCoop.Crew { Round = 9, Ship = "Old Tub", Offers = new[] { new Offer { Key = 5, Name = "Old Tub" } } }.ToBytes() });
                using (var other = new StandIn("host", "Test-1", folder, 1, "SHIPCOOP_FROMHAB=1", "SHIPCOOP_FROMSHIP=1", "SHIPCOOP_STAY=1"))
                {
                    var heard = new List<Frame>(); Frame f;
                    Func<bool> fromHab = () => LevelInfo.From(heard.Last(x => x.Type == Msg.Level).Body).HabStart;
                    Func<int> round = () => { var last = heard.LastOrDefault(x => x.Type == Msg.Crew); return last == null ? 0 : ShipCoop.Crew.From(last.Body).Round; };
                    int stay; var key = Login.Random(16);
                    using (var join = InCareer(heard, key))
                    {
                        Check(!fromHab(), "at first the host is at work");
                        join.Send(Msg.Chat, new Chat { Text = "home" }.ToBytes());
                        Wait(() => { while (join.TryReceive(out f)) heard.Add(f); return round() != 0; }, "the host coming home: " + other.Said);
                        stay = round();
                    }
                    heard.Clear();
                    using (var join = InCareer(heard, key))
                    {
                        Check(fromHab(), "whoever joins now lands in the Hab of the host's ship");
                        Wait(() => { while (join.TryReceive(out f)) heard.Add(f); return round() != 0 && heard.Any(x => x.Type == Msg.Shift) && heard.Any(x => x.Type == Msg.Board); }, "the crew, the ships on the board and the news of the shift: " + other.Said);
                        Check(round() == stay, "it is the same stay in the Hab: " + round() + " after " + stay);
                        var news = heard.Where(x => x.Type == Msg.Shift).Select(x => ShiftNews.From(x.Body)).ToArray();
                        Check(news.All(n => n.State == ShiftState.Hab), "no shift is on");
                        Check(join.MyName == "Laptop" && news.All(n => n.Players.Any(p => p.Player == join.Me && p.Name == join.MyName)), "the host knows them again, so their pay is under the same name: " + join.MyName);
                    }
                    Wait(() => other.Gone, "it to go when they leave for good");
                }
            });
        }

        // ---- Run 58: test\game\AutoTest.cs hosts twice from inside a ship, and the stand-ins try every two seconds all along

        static void HostedElsewhereFirst()
        {
            InFolder(folder =>
            {
                var others = Enumerable.Range(1, 3).Select(n => new StandIn("join", "Test-" + n, n == 1 ? folder : "-", n == 3 ? 1 : 0)).ToArray();
                try
                {
                    var elsewhere = Make(true); elsewhere.Port += 2;
                    using (var first = new Session(elsewhere)) { Thread.Sleep(2500); Check(first.Others().Length == 0, "somebody joined the first hosting: " + Names(first)); }
                    using (var host = new Session(Make(true)))
                    {
                        Frame f;
                        Wait(() => { while (host.TryReceive(out f)) { } return host.Others().Length == 3; }, "all three", 20);
                        Wait(() => { host.SendPose(Said(At(host.Time, 1))); while (host.TryReceive(out f)) { } return host.Others().Length < 3; }, "one leaving", 20);
                        Thread.Sleep(500);
                        Check(host.Others().Select(p => p.Name).OrderBy(n => n).SequenceEqual(new[] { "Test-1", "Test-2" }), "still there: " + Names(host));
                    }
                }
                finally { foreach (var o in others) o.Dispose(); }
            });
        }

        static void GoneWithTheFirst()
        {
            using (var other = new StandIn("join", "Test-1", "-", 0))
            {
                using (var first = new Session(Make(true))) Next(first, Msg.Connected);
                using (new Session(Make(true))) Wait(() => other.Gone, "it to go");
            }
        }
    }
}
