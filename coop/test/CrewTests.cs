// The crew's rules: what their settings file says still counts, and everybody plays by the host's.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("crew")]
        static void CrewGroup()
        {
            Test("every setting from before the dials still counts", CrewTests.Settings);
            Test("a set there and back, and everything else as usual", CrewTests.Back);
            Test("a set that can't be right is refused, and nothing has changed", CrewTests.Nonsense);
            Test("values that don't go together are refused as a whole", CrewTests.Together);
            Test("a guest hears what changed, keeps their own and can't turn any", CrewTests.Guest);
            Test("a guest in a ship of their own has their own there, and the host's again after it", CrewTests.Apart);
            Test("resetting and loading one's own leaves the host's alone", CrewTests.OwnOnly);
            Test("ten times a second at most, and the last one always", CrewTests.Often);
            Test("the log and a recording say what isn't as usual", CrewTests.Said);
            Test("both ends of every limit give a number", CrewTests.Ends);
            Test("a hundred changes while somebody joins, leaves and comes back", () => CrewTests.Real(sPort));
        }
    }

    static class CrewTests
    {
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
        static void Same(string got, string want, string when) { Check(got == want, when + ": \"" + got + "\" instead of \"" + want + "\""); }

        // From src\Plugin.cs of 0.50.0 before the dials (263b43d): section, name, what it was without a file, and how far it went.
        static readonly string[] sBefore =
        {
            "Grappling players|Allowed|true||", "Grappling players|StunSeconds|3|0|10", "Grappling players|SafeSeconds|3|0|10", "Cutters hurt players|Allowed|true||", "Throwing players|Allowed|true||",
            "Throwing players|Speed|10|0|30", "Tethering players|Allowed|true||", "Tethering players|Strength|100|0|200", "Bumping into players|Allowed|true||",
        };

        // And those that came after the dials.
        static readonly string[] sSince = { "Cutters hurt players|FreePlay|true||" };

        public static void Settings()
        {
            Check(Dials.List.Crew.Length == sBefore.Length + sSince.Length, "there are " + Dials.List.Crew.Length);
            foreach (var one in sBefore.Concat(sSince).Select(b => b.Split('|')))
            {
                var dial = Dials.List.Crew.SingleOrDefault(d => d.Section == one[0] && d.Setting == one[1]);
                Check(dial != null, "nobody reads " + one[0] + ", " + one[1]);
                Check(dial.OnOff == (one[2] == "true"), dial.Key + " is another kind of setting");
                Same(dial.OnOff ? dial.Show(dial.Usual) : Dial.Text(dial.Usual), dial.OnOff ? "on" : one[2], dial.Key);
                if (!dial.OnOff) Same(Dial.Text(dial.Least) + " to " + Dial.Text(dial.Most), one[3] + " to " + one[4], dial.Key);
            }
        }

        // ---- A list of its own for each player: there is only one Dials in a process

        static class Some
        {
            public static class Grapple
            {
                public static readonly Dial Allowed = Dial.Switch("Grapple players", true, "On or off.").Kept("G", "A"), Slack = Dial.Rule("Slack", 2.5f, 1, 10, "m", "From here on."), Longest = Dial.Rule("Longest", 8, 1, 30, "m", "It tears.");
            }
            public static class Tether { public static readonly Dial Strength = Dial.Crew("Tether strength", 100, 0, 200, "%", "How hard.").Kept("T", "S"); }
            public static class Pairs { public static readonly DialPair Tears = new DialPair("The line would tear before it pulls.", () => Grapple.Slack < Grapple.Longest, Grapple.Slack, Grapple.Longest); }
        }
        static class Fewer { public static class Tether { public static readonly Dial Strength = Dial.Crew("Tether strength", 100, 0, 200, "%", "How hard.").Kept("T", "S"); } }
        static class Wider { public static class Tether { public static readonly Dial Strength = Dial.Crew("Tether strength", 100, 0, 250, "%", "How hard.").Kept("T", "S"); } }

        static DialList Fresh() { var list = new DialList(typeof(Some)); list.Mine(); foreach (var d in list.All) Done(list.Turn(d, d.Usual)); return list; }
        static void Done(string refused) { Check(refused == null, "refused: " + refused); }
        static string Now(DialList list) => string.Join(" ", list.All.Select(d => d.Key + "=" + d));
        static string Own(DialList list) => string.Join(" ", list.All.Select(d => d.Key + "=" + Dial.Text(d.Own)));

        public static void Back()
        {
            var list = Fresh();
            Check(list.Set().ToBytes(list).Length == 6, "a set of nothing has " + list.Set().ToBytes(list).Length + " bytes");
            Done(list.Turn(Some.Tether.Strength, 140)); Done(list.Turn(Some.Grapple.Allowed, 0));
            var sent = list.Set().ToBytes(list); var had = Now(list);
            Check(sent.Length == 6 + 2 * 6, "two values are " + sent.Length + " bytes");
            Done(list.Turn(Some.Tether.Strength, 70)); Done(list.Turn(Some.Grapple.Allowed, 1)); Done(list.Turn(Some.Grapple.Slack, 4));   // the last isn't in the set, so it goes back to usual
            list.Take(DialSet.From(sent, list));
            Same(Now(list), had, "after taking it");
        }

        static byte[] Raw(uint print, params object[] rest) => Wire.Write(w => { w.Write(print); foreach (var one in rest) if (one is ushort u) w.Write(u); else w.Write((float)one); });

        public static void Nonsense()
        {
            var list = Fresh(); var p = list.Print; const ushort none = 0, one = 1, two = 2;
            Done(list.Turn(Some.Tether.Strength, 140)); var had = Now(list); var number = list.Number;
            Check(new DialList(typeof(Fewer)).Print != p && new DialList(typeof(Fewer)).Print != new DialList(typeof(Wider)).Print, "another list looks the same");
            var bad = new Dictionary<string, byte[]>
            {
                { "another list", Raw(p + 1, none) }, { "nothing", new byte[0] }, { "cut off", Raw(p, one, one) }, { "too long", Raw(p, none, one) }, { "more than there are", Raw(p, (ushort)60000) },
                { "a place that isn't there", Raw(p, one, (ushort)4, 1f) }, { "the same place twice", Raw(p, two, one, 5f, one, 6f) }, { "out of order", Raw(p, two, two, 3f, one, 5f) },
                { "above the limit", Raw(p, one, (ushort)3, 200.1f) }, { "below it", Raw(p, one, (ushort)3, -1f) }, { "no number", Raw(p, one, (ushort)3, float.NaN) }, { "endless", Raw(p, one, (ushort)3, float.PositiveInfinity) },
                { "half on", Raw(p, one, none, 0.5f) }, { "good, and then a bad one", Raw(p, two, one, 5f, (ushort)3, 900f) },
            };
            foreach (var b in bad)
            {
                var refused = false;
                try { list.Take(DialSet.From(b.Value, list)); } catch (InvalidDataException) { refused = true; } catch (EndOfStreamException) { refused = true; }
                Check(refused, "taken: " + b.Key);
                Same(Now(list), had, "after " + b.Key); Check(list.Number == number && !list.Following, "something counts after " + b.Key);
            }
        }

        public static void Together()
        {
            var list = Fresh(); var had = Now(list);
            var set = DialSet.From(Raw(list.Print, (ushort)2, (ushort)1, 3f, (ushort)2, 9f), list);   // each fits: the line tears at 3 m and pulls from 9 m on
            try { list.Take(set); } catch (InvalidDataException e) { Same(e.Message, "The line would tear before it pulls.", "why"); Same(Now(list), had, "after it"); Check(!list.Following, "it follows"); return; }
            throw new Exception("taken");
        }

        public static void Guest()
        {
            var list = Fresh();
            Done(list.Turn(Some.Tether.Strength, 80));
            DialSet Host(float strength, float allowed) => new DialSet { Places = new[] { 0, 3 }, Values = new[] { allowed, strength } };
            Check(list.Take(Host(140, 1)).Length == 0, "coming in was told as a change");
            Check(list.Take(Host(140, 1)).Length == 0, "the same again was told");
            Same(string.Join(", ", list.Take(Host(150, 0))), "grapple players off, tether strength 150%", "what is told");
            var had = Now(list);
            Same(list.Turn(Some.Tether.Strength, 10), "Only the host can change this.", "a guest turning one");
            Same(Now(list), had, "after that");
            Same(Own(list), "grapple.allowed=1 grapple.longest=8 grapple.slack=2.5 tether.strength=80", "their own meanwhile");
            // The connection is gone, and comes back: what changed meanwhile is told. Then for good: in the host's ship theirs count on.
            list.Free();
            Same(Now(list), had, "after the host has gone");
            Done(list.Turn(Some.Tether.Strength, 80));   // one's own doing, which the host didn't change
            Same(string.Join(", ", list.Take(Host(150, 1))), "grapple players on", "what is told on coming back");
            list.Free();
            Done(list.Turn(Some.Grapple.Slack, 4));
            list.Mine();
            Same(Now(list), "grapple.allowed=1 grapple.longest=8 grapple.slack=4 tether.strength=80", "in a ship of their own");
            Check(list.Take(Host(140, 1)).Length == 0, "the next host's were told as a change");
            // One turned beside the host's others, which doesn't go with one's own: that pair is as usual then, and the rest stays.
            list.Mine(); Done(list.Turn(Some.Grapple.Slack, 2)); Done(list.Turn(Some.Grapple.Longest, 5));
            list.Take(new DialSet { Places = new[] { 1 }, Values = new[] { 20f } }); list.Free(); Done(list.Turn(Some.Grapple.Slack, 9));
            list.Mine();
            Same(Now(list), "grapple.allowed=1 grapple.longest=8 grapple.slack=2.5 tether.strength=80", "a pair that no longer goes together");
        }

        static DialSet Strong(float strength) => new DialSet { Places = new[] { 3 }, Values = new[] { strength } };

        public static void Apart()
        {
            var list = Fresh();
            Done(list.Turn(Some.Tether.Strength, 80)); var own = Now(list);
            list.Take(Strong(140)); var hosts = Now(list);
            list.Apart(true);
            Same(Now(list), own, "in a ship of their own");
            var number = list.Number;
            Same(string.Join(", ", list.Take(Strong(150))), "tether strength 150%", "what is told meanwhile");
            Same(Now(list), own, "after the host has turned one"); Check(list.Number > number, "the menu wouldn't see it");
            Done(list.Turn(Some.Grapple.Slack, 4));   // theirs to turn
            list.Apart(false);
            Same(Now(list), hosts.Replace("140", "150"), "in the host's ship again");
            Same(list.Turn(Some.Grapple.Slack, 5), "Only the host can change this.", "a guest turning one there");
            // They join from a ship of their own, before the host has said anything. And the connection ends while they are apart.
            list.Mine(); list.Apart(true); own = Now(list);
            Check(list.Take(Strong(140)).Length == 0 && Now(list) == own, "the first set counts at once: " + Now(list));
            list.Free(); list.Mine();
            Same(Now(list), own, "without a connection");
            list.Take(Strong(140));
            Same(Now(list), hosts, "joining the next one, from the menu");
        }

        public static void OwnOnly()
        {
            var list = Fresh();
            Done(list.Turn(Some.Grapple.Slack, 4)); Done(list.Turn(Some.Grapple.Longest, 20)); var text = list.Text("");
            list.Take(new DialSet { Places = new[] { 1, 2 }, Values = new[] { 3f, 1.5f } }); var hosts = Now(list);
            list.Reset();
            Same(Now(list), hosts, "after a reset"); Same(Own(list), "grapple.allowed=1 grapple.longest=8 grapple.slack=2.5 tether.strength=100", "their own then");
            Check(list.Load(text), "not taken for a set");   // 4 m wouldn't go with the host's 3 m, and does with their own 20
            Same(Now(list), hosts, "after loading"); Same(Own(list), "grapple.allowed=1 grapple.longest=20 grapple.slack=4 tether.strength=100", "their own after loading");
            Check(list.Left.Count == 0, "left: " + string.Join("; ", list.Left.Select(l => l.Why)));
            Check(list.Tuned == 2 && list.OwnTuned == 2, "changed ones: " + list.Tuned + ", own " + list.OwnTuned);
            list.Mine(); Done(list.Turn(Some.Tether.Strength, 50)); Done(list.Turn(Some.Grapple.Slack, 2.5f));
            Check(list.Tuned == 1 && list.OwnTuned == 1, "a rule of the crew counts as changed: " + list.Tuned + ", own " + list.OwnTuned);
        }

        public static void Often()
        {
            var teller = new DialTeller(7); var sent = new List<int>(); var number = 7; var last = -1.0;
            for (var frame = 0; frame < 600; frame++)
            {
                var now = frame / 60.0;
                if (frame >= 60 && frame < 300) number++;   // a wheel that is turned for four seconds
                if (!teller.Due(number, now)) continue;
                Check(now - last >= DialTeller.Every - 1e-9, "sent again after " + (now - last)); last = now; sent.Add(number);
            }
            Check(sent.Count > 25 && sent.Count <= 41, sent.Count + " times in four seconds");
            Check(sent[sent.Count - 1] == number, "the last one wasn't sent");
            Check(!new DialTeller(7).Due(7, 0), "sent without a change");
        }

        public static void Said()
        {
            var list = Fresh();
            Same(list.Values(), "Values: all as usual", "as usual"); Same(list.Short(), "", "as usual, in a recording");
            Done(list.Turn(Some.Tether.Strength, 140));
            Same(list.Values(), "Values: 1 isn't as usual: tether.strength 140 (100)", "one");
            Done(list.Turn(Some.Grapple.Allowed, 0)); Done(list.Turn(Some.Grapple.Slack, 1.5f));
            var before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                Same(list.Values(), "Values: 3 aren't as usual: grapple.allowed off (on), grapple.slack 1.5 (2.5), tether.strength 140 (100)", "three");
                Same(list.Short(), "grapple.allowed=0;grapple.slack=1.5;tether.strength=140", "three, in a recording");
            }
            finally { CultureInfo.CurrentCulture = before; }
            // A recording with such lines is read as before, and says them.
            var file = Path.GetTempFileName();
            try
            {
                using (var recording = new Recording(file, 1, "t")) { recording.Values(1, ""); recording.Add(1, "P1", true, new Vec(1, 2, 3), 0, 0, 0, 1); recording.Values(312.4, list.Short()); }
                var lines = File.ReadAllLines(file).Skip(2).ToArray();
                Same(lines[0] + " " + lines[2], "1.0000,values, 312.4000,values,grapple.allowed=0;grapple.slack=1.5;tether.strength=140", "in the file");
                Check(lines.Count(l => l.Split(',').Length == 10) == 1, "a line with values looks like a place");
            }
            finally { File.Delete(file); }
        }

        public static void Ends()
        {
            Dial strength = Dials.Tether.Strength, speed = Dials.Throw.Speed;
            foreach (var one in new[] { strength.Least, strength.Usual, strength.Most })
                foreach (var far in new[] { 0f, 1.5f, 3, 500 })
                    foreach (var going in new[] { -50f, 0, 50 })
                    { var pull = Leash.PullAt(far, going, one / 100, 0.02f); Check(pull >= 0 && pull <= 6 * strength.Most / 100, "a pull of " + pull); }
            foreach (var one in new[] { speed.Least, speed.Usual, speed.Most })
                foreach (var charge in new[] { 0f, 0.5f, 1 })
                {
                    var push = Launch.SpeedAt(one, charge); Check(push >= 0 && push <= speed.Most, "a push of " + push);
                    Launch.From(new Launch { Victim = 1, Way = new Vec(0, 0, 1), Speed = push }.ToBytes());
                }
        }

        // Real sessions on a bad connection, each with a list of its own. A busy PC takes longer to let somebody in, so nothing here has to be done
        // within a time: whoever comes is waited for, and at the end a last message, as all that was said before it has come in by then.
        public static void Real(int port)
        {
            const string code = "ABCD-2345"; const int turns = 100, visits = 3, apart = 40;   // the second visit begins after 40 turns, the third after 80
            Session Begin(bool host, string name) => new Session(new ShipCoop.Settings { Host = host, Address = "127.0.0.1", Port = port, Code = code, Name = name, ModVersion = "1", ModBuild = "b", GameId = "g", Rough = Rough.Parse("ping=60 wobble=30 loss=3") });
            // There is only one Some in a process, so what each guest took is kept here, and compared with the host's values.
            var list = Fresh(); var teller = new DialTeller(list.Number); var random = new Random(3);
            var got = new Dictionary<Session, byte[]>(); var through = new HashSet<Session>(); var turned = 0; var turnedAt = 0.0; var visit = 0; var ended = false; Session guest = null, stays = null;
            using (var host = Begin(true, "Host"))
            try
            {
                stays = Begin(false, "Stays");
                for (var from = Session.Now; !through.Contains(stays) || !through.Contains(guest); System.Threading.Thread.Sleep(5))
                {
                    var now = Session.Now - from; var told = guest != null && got.ContainsKey(guest);
                    Check(now < 90, "it hangs: turned " + turned + " times, on visit " + visit + (guest == null || told ? "" : ", and who came was never told") + (got.ContainsKey(stays) ? "" : ", and who stayed was never told"));
                    // One who comes three times, goes twice, and is there at the end. They go only after they were told.
                    if (guest == null && turned == visit * apart) { guest = Begin(false, "Goes"); visit++; }
                    else if (told && visit < visits && turned == visit * apart - 10) { guest.Dispose(); got.Remove(guest); guest = null; }
                    // Ten changes while they come in, and the rest after it. None on the second visit: then nobody tells them but the answer to their coming.
                    var most = guest == null ? visit * apart : !told ? (visit - 1) * apart + (visit == 2 ? 0 : 10) : visit < visits ? visit * apart - 10 : turns;
                    if (turned < most && now > turnedAt + 0.09) { Done(list.Turn(Some.Tether.Strength, random.Next(0, 201))); Done(list.Turn(Some.Grapple.Allowed, turned % 2)); turned++; turnedAt = now; }
                    if (teller.Due(list.Number, now)) host.Send(Msg.Rules, list.Set().ToBytes(list));
                    if (!ended && turned == turns && got.ContainsKey(stays) && now > turnedAt + DialTeller.Every) { host.Send(Msg.Gone, new byte[4]); ended = true; }   // by now the teller has said the last one
                    for (Frame f; host.TryReceive(out f); ) if (f.Type == Msg.Connected) host.SendTo(f.From, Msg.Rules, list.Set().ToBytes(list));
                    foreach (var one in new[] { stays, guest }.Where(g => g != null))
                        for (Frame f; one.TryReceive(out f); )
                        {
                            if (f.Type == Msg.Rules) { DialSet.From(f.Body, list); got[one] = f.Body; }
                            if (f.Type == Msg.Gone) through.Add(one);
                        }
                }
                foreach (var one in new[] { stays, guest })
                    Check(got[one].SequenceEqual(list.Set().ToBytes(list)), (one == stays ? "who stayed" : "who came back") + " has other values than the host");
            }
            finally { guest?.Dispose(); stays?.Dispose(); }
        }
    }
}
