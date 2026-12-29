// Who may send which message to whom. Those with real connections were written from the switches in Session.cs as they were in 0.50.0:
// they say the same whatever decides it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Goes = ShipCoop.Way;   // the tests of the player's body have a method called Way in this class

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("ways")]
        static void WayTests()
        {
            Test("who may send which message to whom", Ways);
            Test("what may go loosely", LooseWays);
            Test("broken ones aren't passed on, and their sender is dropped", BrokenWays);
            Test("what is counted, as the others hear of it too", CountedWays);
            Test("the table says the same", TableAgrees);
            Test("every message has a line, under its own name", TableIsWhole);
            Test("what is about a ship begins with its number", ShipFirst);
            Test("what is about another ship isn't handed on", InboxDrops);
            Test("every message is received in one place", EveryoneIsHeard);
            Test("every change to the ship is made", EveryChangeIsMade);
            Test("the list of parts only goes out while the host shares", ListOnlyWhenShared);
            Test("a message that is broken is bad data, and no other error", BrokenIsBadData);
        }

        const string ToHost = "ShipResult Cut Where Report Died Ready Gripped Pulled Knock Again HitClaim LimbAsk", Both = "Joints Burn Together Use Moves Shove BodyCut Problem Bodies",
            FromHost = "Level ShipParts LeftBay Cuts Gone Switched Blast Salvage Shift Safe Rules Hazards Rooms Cold Crew Board Step Story HabAgain Owners Wound LimbBack",
            ToAll = "Pose Flash Ropes Sound Mark Freed Checks Killed Launch Chat Leash HandHold Stickers TurnedOff Patched Alive Hurt Cry Fallen BodyMoves";
        const string Answered = "Cut Joints Burn Together Use Moves Gripped Shove Knock BodyCut";   // not passed on, but the host's game tells the others what came of it
        const int AShip = 0x01020304;

        static bool In(string names, Msg type) { return names.Split(' ').Contains(type.ToString()); }
        static string WayOf(Msg type) { return In(ToHost, type) ? "to the host" : In(FromHost, type) ? "from the host" : In(Both, type) ? "both" : In(ToAll, type) ? "to all" : "refused"; }
        static bool Counts(Msg type) { return In(Answered, type) || (In(ToAll, type) && type != Msg.Pose); }
        // All of the game's, so that a new one is asked about too, and three numbers that nobody has. Not the session's own.
        static readonly Msg[] sAsked = Enum.GetValues(typeof(Msg)).Cast<Msg>().Where(t => t >= Msg.Pose && t < Msg.Connected && t != Msg.Loose).Concat(new[] { (Msg)11, (Msg)99, (Msg)199 }).ToArray();

        // One that is fine.
        static byte[] Good(Msg type)
        {
            var end = new RopeEnd { Part = 1, Point = new Vec(1, 2, 3), Normal = new Vec(0, 1, 0) };
            switch (type)
            {
                case Msg.Level: return new LevelInfo { Visit = AShip, Ship = new string('b', 32) }.ToBytes();
                case Msg.ShipParts: return new ShipParts { Visit = AShip, Parts = new Part[1] }.ToBytes();
                case Msg.ShipResult: return new ShipResult { Visit = AShip, Same = 1 }.ToBytes();
                case Msg.Rules: return new DialSet().ToBytes(Dials.List);
                case Msg.Cut: return new CutRequest { Visit = AShip, Split = ASplit(7, 1, 0) }.ToBytes();
                case Msg.Cuts: return new CutsDone { Visit = AShip, Step = 1, Splits = new[] { ASplit(7, 1, 2) } }.ToBytes();
                case Msg.Gone: case Msg.Where: case Msg.Safe: return new PartsGone { Visit = AShip, Step = 1, Parts = new ulong[] { 1 } }.ToBytes();
                case Msg.Joints: return new JointsBroken { Visit = AShip, Step = 1, Part = 1 }.ToBytes();
                case Msg.Burn: return new Burning { Visit = AShip, Part = 1, Amount = 1, Max = 2 }.ToBytes();
                case Msg.Moves: return new Travel { Visit = AShip, Groups = new[] { new Move { Part = 1, Parts = 1, Qw = 1 } } }.ToBytes();
                case Msg.Again: return new Again { Visit = AShip, From = 3 }.ToBytes();
                case Msg.Gripped: return new Gripped { Visit = AShip, Parts = new[] { new KeyValuePair<ulong, Grasp>(1, Grasp.Hands) } }.ToBytes();
                case Msg.Owners: return new Owners { Visit = AShip, Groups = new[] { new Owner { Group = 1, Turn = 2, By = 1, Grips = 0x50 } } }.ToBytes();
                case Msg.Pulled: return new Pulled { Visit = AShip, Time = 3, Pulls = new[] { new Pull { Part = 1, Spring = 10, Damper = 5, Turns = true, Turn = new Rot(0, 0, 0, 1) } } }.ToBytes();
                case Msg.Shove: return new Shove { Visit = AShip, Number = 1, Part = 1, Way = new Vec(0, 0, 5) }.ToBytes();
                case Msg.Knock: return new Knock { Visit = AShip, A = 1, B = 2, Normal = new Vec(0, 1, 0), Speed = 3 }.ToBytes();
                case Msg.Together: return new Together { Visit = AShip, Part = 1 }.ToBytes();
                case Msg.Use: return new Use { Visit = AShip, Part = 1 }.ToBytes();
                case Msg.Switched: return new Switched { Visit = AShip }.ToBytes();
                case Msg.Hazards: return new HazardsNow { Visit = AShip }.ToBytes();
                case Msg.Rooms: return new RoomsNow { Visit = AShip }.ToBytes();
                case Msg.Cold: return new ColdNow { Visit = AShip }.ToBytes();
                case Msg.Salvage: return new Salvaged { Visit = AShip, Items = new[] { new Salvaged.Item { Part = 1, How = Outcome.Salvaged, By = 1 } } }.ToBytes();
                case Msg.Blast: return new Blast { Visit = AShip }.ToBytes();
                case Msg.Shift: return new ShiftNews { Visit = AShip, Number = 1 }.ToBytes();
                case Msg.Died: return new Died { Visit = AShip, Number = 1, Times = 1, Price = 5 }.ToBytes();
                case Msg.Ready: return new Sign { Round = 1, Ready = true }.ToBytes();
                case Msg.Crew: return new Crew { Round = 1, Ready = new[] { 1 } }.ToBytes();
                case Msg.Board: return new HostBoard { Career = true, There = true, Rank = 3, Ships = new[] { new BoardShip { Key = 7, Layout = new byte[] { 1, 2 } } } }.ToBytes();
                case Msg.Story: return new HostStory { Work = true, Back = true, Rank = 7, Held = new byte[] { 3 }, Counts = { { StoryBook.Silent, 1 } } }.ToBytes();
                case Msg.Step: return new StepOver { Step = (byte)Array.FindIndex(StoryBook.Steps, s => s.Marks == StoryBook.Goals), Failed = 2 }.ToBytes();
                case Msg.HabAgain: return new HabAgain { Plays = true }.ToBytes();
                case Msg.Pose: return Said(new Pose { Visit = AShip, Time = 1, Qw = 1 }).ToBytes();
                case Msg.Flash: return new CutFlash { Visit = AShip, Seconds = 0.4f }.ToBytes();
                case Msg.Ropes: return new Ropes { Visit = AShip, From = new[] { end }, To = new[] { end } }.ToBytes();
                case Msg.Sound: return new Sound { Visit = AShip, Kind = Sounds.Say, Keys = new[] { "a" }, Values = new[] { "b" } }.ToBytes();
                case Msg.Mark: return new Mark { Visit = AShip, On = true, At = end }.ToBytes();
                case Msg.Launch: return new Launch { Visit = AShip, Victim = 1, Way = new Vec(1, 0, 0), Speed = 5 }.ToBytes();
                case Msg.Leash: return new Leash { Visit = AShip, Owner = 1, Victim = 2, Anchor = end, On = true }.ToBytes();
                case Msg.HandHold: return new HandHold { Visit = AShip, Victim = 2, Hands = HandHold.Left, Bone = Bones.Spine3, Wanted = new Vec(0, 0, 1) }.ToBytes();
                case Msg.Freed: return new Freed { Visit = AShip, Holders = 1 }.ToBytes();
                case Msg.Killed: return new Killed { Visit = AShip, Killer = 1 }.ToBytes();
                case Msg.HitClaim: return new HitClaim { Visit = AShip, Victim = 1, Does = HitDoes.Hole, Way = new Vec(0, 0, 1) }.ToBytes();
                case Msg.Wound: return new WoundNews { Visit = AShip, Victim = 1, Does = HitDoes.Hole, Cause = HurtCause.Stinger, Way = new Vec(0, 0, 1), Wide = 50 }.ToBytes();
                case Msg.Patched: return new Patched { Visit = AShip, Life = 1, Last = 1 }.ToBytes();
                case Msg.LimbAsk: return new LimbAsk { Visit = AShip, Life = 1, Limb = 4 }.ToBytes();
                case Msg.LimbBack: return new LimbBack { Visit = AShip, Life = 1, Last = 3, Price = 100000, Player = 1, Limb = 4, Payer = 2 }.ToBytes();
                case Msg.Alive: return new Alive { Visit = AShip, Life = 1 }.ToBytes();
                case Msg.Hurt: return new HurtNews { Visit = AShip, Cause = HurtCause.Impact, Speed = 9, Health = 5 }.ToBytes();
                case Msg.Cry: return new CryNews { Visit = AShip, What = Uttered.Scream, Voice = 2, Loud = 100 }.ToBytes();
                case Msg.Fallen: return new Fallen { Visit = AShip, Number = 1, Cause = HurtCause.Splitsaw, Bone = Bones.Spine3, Way = P3.Up, Pose = new BodyPose() }.ToBytes();
                case Msg.BodyCut: return new BodyCut { Visit = AShip, Number = 1, Is = CutKind.InTwo, Bone = Bones.Spine2, Way = P3.Up, Pose = new BodyPose() }.ToBytes();
                case Msg.BodyMoves: return new BodyMoves { Visit = AShip, Piece = new PieceName { Number = 1 }, Limbs = 3, When = 1, At = new[] { new Brief { Turn = Sums.Straight }, new Brief { Turn = Sums.Straight } } }.ToBytes();
                case Msg.Bodies: return new BodiesHere { Visit = AShip, All = new[] { StayBody() } }.ToBytes();
                case Msg.Checks: return new Checks { Done = 1, Bad = 2 }.ToBytes();
                case Msg.Chat: return new Chat { Text = "hello" }.ToBytes();
                case Msg.TurnedOff: return new TurnedOff { Visit = AShip, Which = FeatureId.Chat }.ToBytes();
                case Msg.Stickers: var worn = new Stickers(); worn.Worn["place"] = "sticker"; return worn.ToBytes();
                case Msg.Report: return Reports.Pack("a report");
                case Msg.Problem: return new Problem { Text = "it fell" }.ToBytes();
                default: return new byte[0];   // LeftBay says nothing more
            }
        }

        // Bad data is its sender's fault, and any other error is ours: Core\Features.cs tells the two apart by that.
        static void BrokenIsBadData()
        {
            foreach (var m in Messages.All)
            {
                var good = Good(m.Type);
                for (var length = 0; length < good.Length; length++) Broken(m, good.Take(length).ToArray(), length + " of its " + good.Length + " bytes");
                for (var at = 0; at < good.Length; at++)
                    foreach (var other in new byte[] { 0, 127, 128, 255 }) { var body = (byte[])good.Clone(); body[at] = other; Broken(m, body, "byte " + at + " is " + other); }
            }
        }

        static void Broken(Message m, byte[] body, string how)
        {
            try { m.Check(body); }
            catch (InvalidDataException) { }
            catch (Exception e) { throw new Exception(m.Type + ", " + how + ": " + e.GetType().Name + ", " + e.Message); }
        }

        // What comes of a message: null when it arrives, and the reason when the connection ends over it.
        static string Refusal(Session at, int from, Msg type)
        {
            Frame got = null;
            Wait(() => { Frame f; while (got == null && at.TryReceive(out f)) if (f.From == from && (f.Type == type || f.Type == Msg.Disconnected)) got = f; return got != null; }, type + " from " + from);
            return got.Type == type ? null : got.Text;
        }

        // A new guest in place of the last one. others: how many stay. They come after those, so their number is one higher.
        static Session Again(Session host, Session was, int others)
        {
            if (was != null) was.Dispose();
            Wait(() => host.Others().Length == others, "the place to be free");
            var a = JoinAs("A");
            Wait(() => host.Others().Length == others + 1 && a.State == Link.Connected, "A to be in");
            NextFrom(host, Msg.Connected, others + 1);   // and with it whatever is left of the one before, such as the news that they are gone
            return a;
        }

        static void Ways()
        {
            var wrong = new List<string>();
            using (var host = new Session(Make(true)))
            using (var b = JoinAs("B"))
            {
                Next(host, Msg.Connected); Next(b, Msg.Connected);
                Session a = null;
                try
                {
                    a = Again(host, a, 1);
                    var turn = 0;
                    foreach (var type in sAsked)
                    {
                        var good = Good(type); var passed = false;
                        a.Send(type, good);
                        var toHost = Refusal(host, 2, type);
                        if (toHost == null)
                        {
                            // B hears what is said after it. By then it has the message, or it won't get it.
                            var after = "after " + turn++;
                            a.Send(Msg.Chat, new Chat { Text = after }.ToBytes());
                            Wait(() =>
                            {
                                Frame f;
                                while (b.TryReceive(out f))
                                {
                                    if (f.From != 2) continue;
                                    if (f.Type == Msg.Chat && Chat.From(f.Body).Text == after) return true;
                                    if (f.Type == type) { passed = true; Check(f.Body.SequenceEqual(good), type + " changed on its way"); }
                                }
                                return false;
                            }, "what comes after " + type);
                            NextFrom(host, Msg.Chat, 2);   // the host has it too
                            if (type == Msg.Pose && !passed) passed = Refusal(b, 2, type) == null;   // goes past the others, so it can come later
                        }
                        else { Check(toHost.EndsWith("message " + type + " is only for hosts"), type + ": " + toHost); a = Again(host, a, 1); }
                        host.SendTo(2, type, good);
                        var fromHost = Refusal(a, 0, type);
                        if (fromHost != null) { Check(fromHost.EndsWith("message " + type + " isn't expected from a host"), type + ": " + fromHost); a = Again(host, a, 1); }
                        var way = passed ? "to all" : toHost == null ? (fromHost == null ? "both" : "to the host") : fromHost == null ? "from the host" : "refused";
                        if (way != WayOf(type) || (passed && fromHost != null)) wrong.Add(type + " is " + way + " instead of " + WayOf(type));
                    }
                }
                finally { if (a != null) a.Dispose(); }
            }
            Check(wrong.Count == 0, string.Join("; ", wrong));
        }

        static void LooseWays()
        {
            using (var host = new Session(Make(true)))
            {
                Session a = null;
                try
                {
                    foreach (var type in sAsked)
                        foreach (var toHost in new[] { true, false })
                        {
                            if (a == null) a = Again(host, a, 0);
                            (toHost ? a : host).SendLoose(type, Good(type));
                            var why = Refusal(toHost ? host : a, toHost ? 1 : 0, type);
                            var may = type == Msg.Pose || type == Msg.Moves || type == Msg.BodyMoves || (type == Msg.Pulled && toHost);
                            Check((why == null) == may && (may || why.EndsWith("message " + type + " can't be sent loosely")), type + (toHost ? " to the host: " : " from the host: ") + (why ?? "arrives"));
                            if (why != null) { a.Dispose(); a = null; }
                        }
                }
                finally { if (a != null) a.Dispose(); }
            }
        }

        static void BrokenWays()
        {
            using (var host = new Session(Make(true)))
            using (var b = JoinAs("B"))
            {
                Next(host, Msg.Connected); Next(b, Msg.Connected);
                Session a = null;
                try
                {
                    foreach (var type in sAsked.Where(t => In(ToAll, t)))
                    {
                        a = Again(host, a, 1);
                        a.Send(type, new byte[0]);
                        Check(Refusal(host, 2, type) != null, "an empty " + type + " was taken");
                        // B hears that A is gone, and nothing before that.
                        Frame f = null;
                        Wait(() => { while (b.TryReceive(out f)) { if (f.From == 2 && f.Type == Msg.Disconnected) return true; Check(f.Type != type, "an empty " + type + " was passed on"); } return false; }, "A to be gone");
                    }
                    // The rest is read by the game's side, and not before.
                    a = Again(host, a, 1);
                    foreach (var type in sAsked.Where(t => In(ToHost, t) || In(Both, t))) { a.Send(type, new byte[0]); Check(Refusal(host, 2, type) == null, type + " was looked at"); }
                }
                finally { if (a != null) a.Dispose(); }
            }
        }

        // What a flood of would fill the queues to the others. Not the positions: only the newest of those is kept.
        static void CountedWays()
        {
            using (var host = new Session(Make(true)))
            {
                Session a = null;
                try
                {
                    foreach (var type in sAsked.Where(t => In(ToHost, t) || In(Both, t) || In(ToAll, t)))
                    {
                        a = Again(host, a, 0);
                        a.Send(type, Good(type));
                        Check(Refusal(host, 1, type) == null, type + " is refused");
                        Check(host.Others().Single().Busiest > 0 == Counts(type), type + " is " + (host.Others().Single().Busiest > 0 ? "" : "not ") + "counted");
                    }
                }
                finally { if (a != null) a.Dispose(); }
            }
        }

        // ---- The table in src\Core\Messages.cs

        static void TableAgrees()
        {
            foreach (var type in sAsked)
            {
                var line = Messages.Of(type);
                var way = line == null ? "refused" : line.Way == Goes.ToHost || line.Way == Goes.Asks ? "to the host" : line.Way == Goes.FromHost ? "from the host" : line.Way == Goes.Both || line.Way == Goes.EachWay ? "both" : line.Way == Goes.ToAll ? "to all" : line.Way.ToString();
                Check(way == WayOf(type), type + " is " + way + " in the table");
                Check(line == null || line.Spreads == Counts(type), type + " is " + (Counts(type) ? "" : "not ") + "counted, and the table has it the other way");
            }
            Check(string.Join(" ", Messages.All.Where(m => m.Travels != Travels.Certain).Select(m => m.Type + "=" + m.Travels)) == "Pose=Newest Moves=Loose Pulled=Loose BodyMoves=Loose", "how they travel");
        }

        static void TableIsWhole()
        {
            foreach (Msg type in Enum.GetValues(typeof(Msg)))
            {
                if (type <= Msg.Relayed || type == Msg.Loose || type >= Msg.Connected) { Check(Messages.Of(type) == null, type + " is the session's own"); continue; }
                var field = typeof(Messages).GetField(type.ToString());
                Check(field != null && field.GetValue(null) == Messages.Of(type), "no line called " + type + " in src\\Core\\Messages.cs");
                Messages.Of(type).Check(Good(type));
            }
            // A connection keeps one place for each player. A second kind that is Newest would push the first one out of it.
            Check(Messages.All.Count(m => m.Travels == Travels.Newest) == 1, "Session.Peer.Poses is for one kind only");
        }

        static void ShipFirst()
        {
            Func<Message, bool> names = m => { var body = Good(m.Type); return body != null && body.Length >= 4 && BitConverter.ToInt32(body, 0) == AShip; };
            foreach (var m in Messages.All.Where(m => m.About != About.Session)) Check(names(m), m.Type + " doesn't begin with the number of its ship");
            // These name a ship that the player may not be in yet. About.Ship would drop them there: nobody would be taken along to the next shift,
            // and a guest who is still loading would then wait for a host who shares nothing.
            var early = string.Join(" ", Messages.All.Where(m => m.About == About.Session && names(m)).Select(m => m.Type));
            Check(early == "Level ShipParts Shift TurnedOff", "about the session although they begin with a ship's number: " + early);
        }

        // ---- Who receives them

        static void InboxDrops()
        {
            var got = 0; var on = new Inbox();
            foreach (var m in Messages.All.Where(m => m.Type != Msg.Flash)) on.Receive(m, frame => got++);
            Check(string.Join(" ", on.NobodyReceives) == "Flash", "says that nobody receives " + string.Join(" ", on.NobodyReceives));
            on.Receive(Messages.Flash, (frame, flash) => got++);
            Check(on.NobodyReceives.Length == 0, "somebody is left out");
            foreach (var m in Messages.All)
                foreach (var visit in new[] { AShip, 5, 0 })
                {
                    got = 0;
                    on.Deliver(new Frame { Type = m.Type, Body = Good(m.Type) }, visit);
                    Check(got == (m.About == About.Ship && visit != AShip ? 0 : 1), m.Type + " for a player in " + visit);
                }
            got = 0;
            on.Deliver(new Frame { Type = Msg.Mark, Body = new Mark().ToBytes() }, 0);
            Check(got == 0, "one about no ship, for a player in none");
            Throws(() => on.Deliver(new Frame { Type = Msg.Flash, Body = Good(Msg.Flash).Concat(new byte[1]).ToArray() }, 5), "a broken one about another ship");
            try { on.Receive(Messages.Chat, frame => { }); } catch (InvalidOperationException) { return; }
            throw new Exception("received twice");
        }

        // The mod's source as it was when this was built: Tests.csproj puts it in, so Tests.exe also runs in other places.
        static IEnumerable<string> Source(string ending)
        {
            var here = Assembly.GetExecutingAssembly();
            foreach (var name in here.GetManifestResourceNames().Where(n => n.StartsWith("src\\") && n.EndsWith(ending)))
                using (var reader = new StreamReader(here.GetManifestResourceStream(name))) yield return reader.ReadToEnd();
        }

        // Those who receive them are in the game's part of the code, which can't run here. So this reads the source.
        static void EveryoneIsHeard()
        {
            var text = string.Join("\n", Source(".cs"));
            foreach (var m in Messages.All.Where(m => m.About != About.Changes))
            {
                var n = Regex.Matches(text, @"\bon\.Receive\(Messages\." + m.Type + @"\b").Count;
                Check(n == 1, m.Type + " is received in " + n + " places instead of one: on.Receive(Messages." + m.Type + ", ...)");
            }
            Check(Regex.Matches(text, @"m\.About == About\.Changes\)\) on\.Receive\(").Count == 1, "the changes to the ship");
        }

        // Guests follow whoever sent them the list. One without sharing would never answer them.
        static void ListOnlyWhenShared()
        {
            var sends = Source(".cs").SelectMany(s => s.Split('\n')).Where(l => Regex.IsMatch(l, @"\.Send(To)?\(.*Msg\.ShipParts\b")).ToArray();
            Check(sends.Length == 2, sends.Length + " places send the list instead of two");
            foreach (var line in sends) Check(line.Contains("Share != null"), "without looking whether sharing is on: " + line.Trim());
            // And one that came before the host's sharing broke isn't used again after a break in the connection.
            Check(Regex.IsMatch(Source("\\ShipFlow.cs").Single(), @"void HostsShip\(LevelInfo level\)\s*\{\s*mHosts = null;"), "the list from before is still there when the host's ship comes again");
        }

        // Sharing takes them all, and its two switches have no default: a forgotten one would be dropped without a word.
        // What guests send is made in Receive, what the host sends in Work.
        static void EveryChangeIsMade()
        {
            var text = Source("\\Sharing.cs").Single();
            foreach (var early in new[] { "Moves", "Owners" }) Check(text.Contains("frame.Type == Msg." + early), early + " isn't looked at");   // before all others: they aren't made in turn
            foreach (var m in Messages.All.Where(m => m.About == About.Changes && m.Type != Msg.Moves && m.Type != Msg.Owners))
            {
                if (m.Goes(Goes.FromHost)) Has(text, "void Work()", m.Type);
                if (m.Goes(Goes.ToHost)) Has(text, "void Asked(Frame frame)", m.Type);
            }
            // What still waits when the host leaves.
            foreach (var type in new[] { Msg.Cuts, Msg.Joints, Msg.Gone, Msg.Salvage, Msg.Burn }) Has(text, "void Finish(Frame frame)", type);
        }

        static void Has(string text, string method, Msg type)
        {
            var body = Regex.Match(text, Regex.Escape(method) + @"\s*\{.*?\n        \}", RegexOptions.Singleline);
            Check(body.Success, method + " isn't in Sharing.cs");
            var n = Regex.Matches(body.Value, @"\bcase Msg\." + type + ":").Count;
            Check(n == 1, type + " has " + n + " cases in " + method + " instead of one");
        }
    }
}
