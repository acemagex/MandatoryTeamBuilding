// The numbers that can be tuned while playing, and the text that keeps them from one version to the next.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("dials")]
        static void DialsGroup()
        {
            Test("every dial has what the menu needs, and all hold as usual", () => { var wrong = DialTests.Faults(Dials.List); Check(wrong.Count == 0, string.Join("\n", wrong)); });
            Test("one that is declared wrong is found", DialTests.Bad);
            Test("every dial in the code is in the list", DialTests.InCode);
            Test("the key comes from the place, and the order is the same on every PC", DialTests.Keys);
            Test("a dial is used like the number it replaces", DialTests.Use);
            Test("one turn of the wheel is an easy number", DialTests.Steps);
            Test("a value that doesn't fit is refused, and nothing has changed", DialTests.Refused);
            Test("turning by small steps leaves no crumbs", DialTests.Crumbs);
            Test("reset all leaves the crew's rules", DialTests.Reset);
            Test("a text there and back, on every PC", DialTests.ThereAndBack);
            Test("an older text: nobody knows the value any more", () => DialTests.OldLine(o => o.Turn(DialTests.OldDials.Bump.Wide, 40), "bump.wide = 40 cm, usual 30", "Not known here: it is from another version."));
            Test("an older text: it has another name now", DialTests.Renamed);
            Test("an older text: it is measured in something else now", () => DialTests.OldLine(o => o.Turn(DialTests.OldDials.Grapple.Aim, 25), "grapple.aim = 25 cm, usual 45", "It was measured in cm, and is in m now."));
            Test("an older text: the usual value has changed since", DialTests.UsualMoved);
            Test("an older text: it is outside the limits now", () => DialTests.OldLine(o => o.Turn(DialTests.OldDials.Throw.Cone, 45), "throw.cone = 45°, usual 20", "45° doesn't fit any more: 5 to 30."));
            Test("an older text: two that no longer go together", DialTests.Pairs);
            Test("an older text: it is a rule of the crew now", () => DialTests.OldLine(o => o.Turn(DialTests.OldDials.Throw.Speed, 25), "throw.speed = 25 m/s, usual 10", "A rule of the crew: it stands under Settings."));
            Test("half a text: cut off anywhere, nothing counts that wasn't meant", DialTests.Half);
            Test("a line that stands there twice counts once", DialTests.Twice);
            Test("what isn't a set changes nothing", DialTests.NoSet);
            Test("a line that doesn't count goes when its value is turned, or all are reset", DialTests.LeftGoes);
            Test("the tab: groups, pages and choosing", DialTests.Pages);
            Test("the tab: searching, and only the changed ones", DialTests.Search);
            Test("the tab: typing a value and turning by steps", DialTests.Typing);
            Test("the tab: what it says to the host, to somebody alone and to a guest", DialTests.Words);
            Test("the tab: whatever changes what it shows, it is built again", DialTests.State);
        }
    }

    static class DialTests
    {
        // ---- Two versions of one list

        public static class OldDials
        {
            public static class Grapple
            {
                public static readonly Dial
                    Loose = Dial.Rule("Line goes slack at", 2.5f, 1, 10, "m", "Closer than this, the line doesn't pull."),
                    Pull = Dial.Rule("Pull", 6, 0, 30, "m/s²", "How hard the line pulls, at most."),
                    Eager = Dial.Rule("Eager", 1.5f, 0.2f, 5, "", "How fast it wants to be, for each metre too far."),
                    Aim = Dial.Rule("Aim", 45, 10, 150, "cm", "How near the aim has to pass.");
            }
            public static class Throw
            {
                public static readonly Dial Cone = Dial.Rule("Cone", 20, 5, 60, "°", "How far off straight ahead a push still catches somebody.");
                public static readonly Dial Speed = Dial.Rule("Speed", 10, 0, 30, "m/s", "A fully charged push.");
            }
            public static class Bump { public static readonly Dial Wide = Dial.Rule("Wide", 30, 10, 60, "cm", "How thick a player is."); }
            public static class Sounds
            {
                public static readonly Dial Full = Dial.Look("Full", 5, 1, 30, "m", "As loud as it gets up to here.");
                public static readonly Dial Reach = Dial.Look("Reach", 40, 10, 100, "m", "Not heard from here on.");
                public static readonly Dial Tools = Dial.Look("Tools", 100, 0, 150, "%", "How loud the others' tools are.");
            }
        }

        static class NewDials
        {
            public static class Grapple
            {
                public static readonly Dial
                    Slack = Dial.Rule("Line goes slack at", 2.5f, 1, 10, "m", "Closer than this, the line doesn't pull.").Was("grapple.loose"),
                    Pull = Dial.Rule("Pull", 8, 0, 30, "m/s²", "How hard the line pulls, at most."),
                    Eager = Dial.Rule("Eager", 1.5f, 0.2f, 5, "", "How fast it wants to be, for each metre too far."),
                    Aim = Dial.Rule("Aim", 0.45f, 0.1f, 1.5f, "m", "How near the aim has to pass.");
            }
            public static class Throw
            {
                public static readonly Dial Cone = Dial.Rule("Cone", 20, 5, 30, "°", "How far off straight ahead a push still catches somebody.");
                public static readonly Dial Speed = Dial.Crew("Speed", 10, 0, 30, "m/s", "A fully charged push.").Kept("Throwing players", "Speed");
                public static readonly Dial Allowed = Dial.Switch("Throw players", true, "Whether players can throw each other.").Kept("Throwing players", "Allowed");
            }
            public static class Sounds
            {
                public static readonly Dial Full = Dial.Look("Full", 5, 1, 30, "m", "As loud as it gets up to here.");
                public static readonly Dial Reach = Dial.Look("Reach", 25, 10, 100, "m", "Not heard from here on.");
                public static readonly Dial Tools = Dial.Look("Tools", 100, 0, 150, "%", "How loud the others' tools are.");
            }
            public static class Impacts { public static readonly Dial Icy = Dial.Look("Icy", 1, 0, 5, "", "A name that a Turkish PC writes in its own way.").Next(); }
            public static class Pairs { public static readonly DialPair Heard = new DialPair("The sound would be gone before it fades.", () => Sounds.Full < Sounds.Reach, Sounds.Full, Sounds.Reach); }
        }

        static DialList Fresh(Type of)
        {
            var list = new DialList(of);
            list.Reset();
            foreach (var crew in list.All.Where(d => d.Sort == Sort.Crew)) Done(list.Turn(crew, crew.Usual));
            return list;
        }

        static void Done(string refused) { Check(refused == null, "refused: " + refused); }

        // What the older version wrote, read by the newer one.
        static DialList Upgraded(Func<DialList, string>[] turns)
        {
            var old = Fresh(typeof(OldDials));
            foreach (var turn in turns) Done(turn(old));
            var now = Fresh(typeof(NewDials));
            Check(now.Load(old.Text("0.51.0")), "not taken for a set");
            return now;
        }

        // One line that doesn't count any more: it is named, it is there again after the next writing and the one after that, and the others count.
        public static void OldLine(Func<DialList, string> turn, string line, string why)
        {
            var now = Upgraded(new[] { turn, o => o.Turn(OldDials.Sounds.Tools, 60), o => o.Turn(OldDials.Grapple.Eager, 0.7f) });
            for (var again = 0; again < 3; again++)
            {
                Check(now.Left.Count == 1 && now.Left[0].Line == line && now.Left[0].Why == why, "left: " + string.Join("; ", now.Left.Select(l => l.Line + ": " + l.Why)));
                Same(string.Join(" ", now.All.Where(d => d.Changed).Select(d => d.Key + " " + d)), "grapple.eager 0.7 sounds.tools 60", "what counts, time " + again);
                var text = now.Text("0.52.0");
                Check(text.Split('\n').Count(l => l.Trim() == line) == 1, "the line isn't in the next text once:\n" + text);
                Check(now.Load(text), "its own text isn't a set");
            }
        }

        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
        static void Same(string got, string want, string when) { Check(got == want, when + ": \"" + got + "\" instead of \"" + want + "\""); }

        // ---- What every dial has to have

        public static List<string> Faults(DialList list)
        {
            var wrong = new List<string>();
            foreach (var d in list.All)
            {
                if (string.IsNullOrWhiteSpace(d.Name)) wrong.Add(d.Key + " has no name");
                if (string.IsNullOrEmpty(d.About) || !d.About.EndsWith(".")) wrong.Add(d.Key + " has no sentence");
                if (!(d.Least < d.Most)) wrong.Add(d.Key + " has no room between its limits");
                if (!d.Fits(d.Usual)) wrong.Add(d.Key + ": the usual value doesn't fit");
                if (!(d.Step > 0) || d.Step > d.Most - d.Least) wrong.Add(d.Key + ": one turn of the wheel is " + d.Step);
                if (d.Unit == null || d.Unit != d.Unit.Trim() || Regex.IsMatch(d.Unit, @"[,=\r\n]|^[-+.0-9]")) wrong.Add(d.Key + ": its unit can't be read back");
                foreach (var one in new[] { d.Usual, d.Least, d.Most }) if ((float)Math.Round(one, 4) != one) wrong.Add(d.Key + ": " + one + " has more than four places");
                if ((d.Sort == Sort.Crew) != (d.Section != null && d.Setting != null)) wrong.Add(d.Key + (d.Sort == Sort.Crew ? " has no place in the settings file" : " isn't for the settings file"));
                foreach (var old in d.Before) if (list.All.Any(o => o.Key == old)) wrong.Add(d.Key + " was " + old + ", which is another one today");
            }
            foreach (var p in list.Pairs)
            {
                if (string.IsNullOrEmpty(p.Why) || !p.Why.EndsWith(".")) wrong.Add("A pair has no sentence");
                if (p.Of.Length == 0 || p.Of.Any(d => d == null || !list.All.Contains(d))) wrong.Add("Which dials belong to this? " + p.Why);
                else if (p.Of.Any(d => d.Sort == Sort.Crew)) wrong.Add("A saved set can't put back a rule of the crew: " + p.Why);
                if (!p.Holds()) wrong.Add("Doesn't hold with the usual values: " + p.Why);
            }
            return wrong;
        }

        static class BadDials
        {
            public static class A
            {
                public static readonly Dial
                    Fine = Dial.Rule("Fine", 1, 0, 2, "m", "It is fine."),
                    NoName = Dial.Rule(" ", 1, 0, 2, "m", "It has no name."),
                    NoSentence = Dial.Rule("One", 1, 0, 2, "m", "no sentence"),
                    NoRoom = Dial.Rule("One", 1, 1, 1, "m", "Nowhere to go."),
                    Outside = Dial.Rule("One", 3, 0, 2, "m", "It is outside."),
                    Unit = Dial.Rule("One", 1, 0, 2, "m, or so", "A comma ends the value."),
                    Places = Dial.Rule("One", 0.00001f, 0, 2, "m", "It is rounded away."),
                    Wheel = Dial.Rule("One", 1, 0, 2, "m", "The wheel does nothing.").By(0),
                    Homeless = Dial.Crew("One", 1, 0, 2, "m", "A rule without its place."),
                    Lodger = Dial.Look("One", 1, 0, 2, "m", "A look with a place.").Kept("Game", "One"),
                    Name = Dial.Rule("One", 1, 0, 2, "m", "It has somebody's name.").Was("a.fine");
            }
            public static class Pairs
            {
                public static readonly DialPair
                    Never = new DialPair("It never holds.", () => A.Fine < 0, A.Fine),
                    Nobody = new DialPair("It is about nobody.", () => true),
                    Crew = new DialPair("It has a rule of the crew.", () => true, A.Homeless);
            }
        }

        public static void Bad()
        {
            var wrong = Faults(new DialList(typeof(BadDials)));
            var want = new[]
            {
                "a.noName has no name", "a.noSentence has no sentence", "a.noRoom has no room", "a.outside: the usual value doesn't fit", "a.unit: its unit can't", "a.places: 1E-05 has more", "a.wheel: one turn",
                "a.homeless has no place", "a.lodger isn't for", "a.name was a.fine", "Doesn't hold with the usual values: It never holds.", "Which dials belong to this? It is about nobody.", "back a rule of the crew: It has a rule",
            };
            foreach (var one in want) Check(wrong.Any(w => w.Contains(one)), "not found: " + one + "\n" + string.Join("\n", wrong));
            Check(!wrong.Any(w => w.StartsWith("a.fine")), "a good one was named: " + string.Join("\n", wrong));
            Refuses(() => new DialList(typeof(EmptyDials)), "a.none is empty");
            Refuses(() => new DialList(typeof(TwiceDials)), "a.two is a.one again");
        }

        static class EmptyDials { public static class A { public static readonly Dial None = null; } }
        static class TwiceDials { public static class A { public static readonly Dial One = Dial.Rule("One", 1, 0, 2, "m", "One."), Two = One; } }

        static void Refuses(Action action, string what)
        {
            try { action(); } catch (InvalidOperationException e) { Same(e.Message, what, "the error"); return; }
            throw new Exception("Accepted: " + what);
        }

        // One that stands in a class of the feature, or two classes deep, would work, but be missing in the menu and in the message.
        public static void InCode()
        {
            var here = Assembly.GetExecutingAssembly();
            var sources = new Dictionary<string, string>();
            foreach (var name in here.GetManifestResourceNames().Where(n => n.StartsWith("src\\") && n.EndsWith(".cs")))
                using (var reader = new StreamReader(here.GetManifestResourceStream(name))) sources.Add(name, reader.ReadToEnd());
            Check(sources.ContainsKey("src\\Core\\Dials.cs"), "the sources aren't here");
            Same(Strays(sources, Dials.List.All.Length), "", "ours");

            const string One = "public static readonly Dial X = Dial.Rule(\"X\", 1, 0, 2, \"m\", \"X.\");";
            Same(Strays(new Dictionary<string, string> { { "src\\Core\\Dials.Ship.cs", One + "\n// Dial.Rule(...) in a remark\n" + One.Replace("Rule", "Look") } }, 2), "", "two in their place");
            Same(Strays(new Dictionary<string, string> { { "src\\Core\\Dials.Ship.cs", One } }, 0), "1 dials are declared, and 0 are in the list", "one that isn't in the list");
            Same(Strays(new Dictionary<string, string> { { "src\\Catching.cs", One } }, 0), "src\\Catching.cs has a dial. It belongs in src\\Core\\Dials.*.cs", "one in a feature");
        }

        static string Strays(Dictionary<string, string> sources, int listed)
        {
            var declared = 0;
            foreach (var one in sources.Where(s => s.Key != "src\\Core\\Dial.cs"))
            {
                var here = one.Value.Split('\n').Sum(l => Regex.Matches(Regex.Replace(l, "//.*", ""), @"\bDial\.(Switch|Crew|Rule|Look)\(").Count);
                if (here > 0 && !Regex.IsMatch(one.Key, @"^src\\Core\\Dials(\.\w+)?\.cs$")) return one.Key + " has a dial. It belongs in src\\Core\\Dials.*.cs";
                declared += here;
            }
            return declared == listed ? "" : declared + " dials are declared, and " + listed + " are in the list";
        }

        // ---- Using and turning them

        static void In(string language, Action action)
        {
            var before = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo(language);
            try { action(); } finally { Thread.CurrentThread.CurrentCulture = before; }
        }

        public static void Keys()
        {
            foreach (var language in new[] { "en-US", "de-DE", "tr-TR", "cs-CZ" })
                In(language, () => Same(string.Join(" ", new DialList(typeof(NewDials)).All.Select(d => d.Key)),
                    "grapple.aim grapple.eager grapple.pull grapple.slack impacts.icy sounds.full sounds.reach sounds.tools throw.allowed throw.cone throw.speed", "in " + language));
            var list = Fresh(typeof(NewDials));
            Check(list.Find("grapple.slack") == NewDials.Grapple.Slack && list.Find("grapple.loose") == NewDials.Grapple.Slack && list.Find("grapple.Slack") == null && list.Find("") == null, "found by the wrong key");
        }

        public static void Use()
        {
            var list = Fresh(typeof(NewDials));
            Dial pull = NewDials.Grapple.Pull, eager = NewDials.Grapple.Eager;
            var before = list.Number;
            Done(list.Turn(pull, 9.5f));
            Check(list.Number > before, "nobody can see that something has changed");
            float now = pull;
            Check(now == 9.5f && pull > 9 && pull * 2 == 19 && Math.Min(pull, 20f) == 9.5f && eager < pull && pull.Whole == 10 && pull.Changed && !eager.Changed, "read wrong: " + now);
            In("de-DE", () => { Same("pull " + pull, "pull 9.5", "in a text"); Same(pull.Show(9.5f), "9.5 m/s²", "shown"); });
            Same(NewDials.Throw.Cone.Show(20) + ", " + NewDials.Sounds.Tools.Show(60) + ", " + eager.Show(0.7f), "20°, 60%, 0.7", "shown");
            var allowed = NewDials.Throw.Allowed;
            Check(allowed.On && allowed.Show(1) == "on" && allowed.Show(0) == "off", "a switch that is on");
            Done(list.Turn(allowed, 0));
            Check(!allowed.On, "a switch that was turned off");
            Check(allowed.Counts == Counts.AtOnce && NewDials.Impacts.Icy.Counts == Counts.NextTime && Dial.Rule("One", 1, 0, 2, "m", "One.").NextShip().Counts == Counts.NextShip, "when it counts");
        }

        public static void Steps()
        {
            Action<float, float, string> step = (least, most, want) => Same(Dial.Text(Dial.Rule("One", least, least, most, "m", "One.").Step), want, least + " to " + most);
            step(0, 30, "0.5"); step(1, 10, "0.1"); step(0, 100, "2"); step(0, 1, "0.02"); step(0, 0.5f, "0.01"); step(0, 5000, "100"); step(20, 200, "2");
            Check(Dial.Rule("One", 1, 0, 30, "m", "One.").By(1).Step == 1, "a step of one's own");
        }

        public static void Refused()
        {
            var list = Fresh(typeof(NewDials));
            Done(list.Turn(NewDials.Sounds.Reach, 60));
            Done(list.Turn(NewDials.Sounds.Full, 28));
            int number = list.Number;
            var text = list.Text(""); var now = list.All.Select(d => d.Now).ToArray();
            Action<Dial, float, string> refused = (dial, value, why) =>
            {
                Same(list.Turn(dial, value), why, dial.Key + " to " + value);
                Check(list.Number == number && list.Text("") == text && list.All.Select(d => d.Now).SequenceEqual(now), "something has changed with " + dial.Key + " to " + value);
            };
            foreach (var value in new[] { -0.1f, 30.1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.MaxValue }) refused(NewDials.Grapple.Pull, value, "Pull goes from 0 m/s² to 30 m/s².");
            refused(NewDials.Throw.Allowed, 0.5f, "Throw players goes from off to on.");
            refused(NewDials.Sounds.Reach, 28, "The sound would be gone before it fades.");
            Done(list.Turn(NewDials.Sounds.Reach, 28.1f));
            foreach (var dial in list.All.Where(d => !NewDials.Pairs.Heard.Of.Contains(d))) { Done(list.Turn(dial, dial.Least)); Done(list.Turn(dial, dial.Most)); }
        }

        public static void Crumbs()
        {
            var list = Fresh(typeof(NewDials));
            Dial icy = NewDials.Impacts.Icy;                    // 0 to 5
            Done(list.Turn(icy, 0));
            for (var i = 0; i < 10; i++) Done(list.Turn(icy, icy + 0.1f));
            Same(icy.ToString(), "1", "ten times 0.1");         // 1.00000012 as floats
            Check(!icy.Changed, "not at the usual value again");
            Done(list.Turn(icy, 0));
            for (var i = 0; i < 100; i++) Done(list.Turn(icy, icy + 0.05f));
            Same(icy.ToString(), "5", "up to the limit");       // 5.00000095, which wouldn't fit
        }

        public static void Reset()
        {
            var list = Fresh(typeof(NewDials));
            Done(list.Turn(NewDials.Throw.Speed, 25));
            Done(list.Turn(NewDials.Grapple.Pull, 25));
            Check(!list.Text("").Contains("throw.speed"), "a rule of the crew is in a set");
            list.Reset();
            Check(NewDials.Throw.Speed == 25f && NewDials.Throw.Speed.Own == 25 && !NewDials.Grapple.Pull.Changed, "reset the wrong ones");
            Done(list.Turn(NewDials.Grapple.Pull, 25));
            Check(list.Load("ShipCoop values, empty") && NewDials.Throw.Speed == 25f && !NewDials.Grapple.Pull.Changed, "an empty set");
        }

        // ---- The tab in the menu

        static string Names(IEnumerable<Dial> dials) => string.Join(" ", dials.Select(d => d.Key));

        public static void Pages()
        {
            var list = Fresh(typeof(NewDials));
            var page = new DialPage(list, 2);
            Same(string.Join(", ", page.Groups.Select(g => g.Name)), "Crew rules, Grapple, Impacts, Sounds, Throw", "the groups");
            Same(Names(page.Shown), "throw.speed throw.allowed", "the crew's rules");
            Same(Names(page.Groups[4].All), "throw.cone", "without the rules, which have their own group");
            page.Open(page.Groups[1]);
            Same(Names(page.Shown), "grapple.slack grapple.pull", "as they stand in the source"); Check(page.Pages == 2 && page.Page == 0, "pages");
            page.Turn(1); Same(Names(page.Shown), "grapple.eager grapple.aim", "the second page");
            page.Turn(1); Check(page.Page == 1, "past the last page"); page.Turn(-5); Check(page.Page == 0, "before the first page");
            page.Move(1); Check(page.Chosen == NewDials.Grapple.Slack, "the first one");
            page.Move(1); page.Move(1); Check(page.Chosen == NewDials.Grapple.Eager && page.Page == 1, "on to the next page");
            page.Move(9); Check(page.Chosen == NewDials.Grapple.Aim, "past the last one"); page.Move(-9); Check(page.Chosen == NewDials.Grapple.Slack && page.Page == 0, "back to the first");
            page.Turn(1); page.Open(page.Groups[3]); Check(page.Page == 0 && page.Shown.Length == 2 && page.Pages == 2, "another group begins at its first page");
            Same(string.Join(", ", new DialPage(new DialList(typeof(LongNames)), 5).Groups.Select(g => g.Name)), "Living body, Who is named", "names of several words");
            Check(new DialPage(new DialList(typeof(DialTests)), 5).Shown.Length == 0, "a list without any");
        }

        static class LongNames
        {
            public static class WhoIsNamed { public static readonly Dial One = Dial.Rule("One", 1, 0, 2, "m", "One."); }
            public static class LivingBody { public static readonly Dial One = Dial.Rule("One", 1, 0, 2, "m", "One."); }
        }

        public static void Search()
        {
            var list = Fresh(typeof(NewDials));
            var page = new DialPage(list, 3);
            Action<string, string> finds = (search, want) => { page.Look(search); Same(Names(page.Found), want, "searching \"" + search + "\""); };
            finds("LOUD", "sounds.full sounds.tools"); finds("grapple.p", "grapple.pull"); finds("sound", "sounds.full sounds.reach sounds.tools");
            finds("line far", ""); finds("  line   hard ", "grapple.pull"); finds("crew", "throw.speed throw.allowed"); finds("xyz", "");
            Check(page.Pages == 1 && page.Page == 0, "pages of nothing");
            page.Move(1); page.Turn(1);
            finds("  ", "throw.speed throw.allowed"); Check(!page.Everywhere, "spaces are a search");
            Done(list.Turn(NewDials.Throw.Speed, 25)); Done(list.Turn(NewDials.Grapple.Pull, 9)); Done(list.Turn(NewDials.Sounds.Tools, 60)); Done(list.Turn(NewDials.Impacts.Icy, 2)); Done(list.Turn(NewDials.Throw.Cone, 10));
            page.Look(""); page.Only(true);
            Same(Names(page.Found), "grapple.pull impacts.icy sounds.tools throw.cone", "only the changed ones, without the crew's rules");
            Same(string.Join(" ", page.Groups.Select(g => g.Changed)), "1 1 1 1 1", "how many in each group");
            page.Turn(1); Same(Names(page.Shown), "throw.cone", "the second page");
            Done(list.Turn(NewDials.Throw.Cone, 20)); Same(Names(page.Shown), "grapple.pull impacts.icy sounds.tools", "when the page has gone");
            finds("loud", "sounds.tools");
            page.Open(page.Groups[2]); Check(!page.Everywhere && page.Search == "" && Names(page.Shown) == "impacts.icy", "opening a group ends the search");
        }

        public static void Typing()
        {
            var list = Fresh(typeof(NewDials));
            var page = new DialPage(list, 9); Dial pull = NewDials.Grapple.Pull, cone = NewDials.Throw.Cone;
            foreach (var language in new[] { "en-US", "de-DE" })
                In(language, () =>
                {
                    foreach (var typed in new[] { "9.5", "9,5", " 9.5 m/s\u00b2 ", "+9.5", "09.50" }) Check(page.Typed(pull, typed) == 9.5f, "\"" + typed + "\" in " + language);
                    Check(page.Typed(cone, "12\u00b0") == 12 && page.Typed(pull, "-3") == -3 && page.Refused == "", "a degree, or below nothing");
                });
            Check(page.Typed(pull, "") == null && page.Typed(pull, "  ") == null && page.Refused == "", "nothing typed is a change");
            foreach (var typed in new[] { "abc", "1.234,5", "NaN", "1e3", "9 m", "9.5.1", "-" }) { page.Answer(null); Check(page.Typed(pull, typed) == null && page.Refused.EndsWith("isn't a number."), "\"" + typed + "\" was taken"); }
            page.Answer(list.Turn(pull, 31)); Same(page.Refused, "Pull goes from 0 m/s\u00b2 to 30 m/s\u00b2.", "too much");
            page.Choose(pull); Check(page.Refused == "", "it still stands there for the next one");
            Done(list.Turn(pull, 29.8f));
            Check(page.Step(pull, 1) == 30 && page.Step(pull, -1) == 29.3f, "a step");
            Done(list.Turn(pull, 30)); Check(page.Step(pull, 1) == null && page.Step(pull, -100) == 0, "past the limit");
        }

        public static void Words()
        {
            var list = Fresh(typeof(NewDials)); var page = new DialPage(list, 9);
            Same(DialPage.Facts(NewDials.Grapple.Pull), "0 to 30 m/s\u00b2, usual 8.   A rule of the game.   Counts at once.   grapple.pull", "one of the game");
            Same(DialPage.Facts(NewDials.Impacts.Icy), "0 to 5, usual 1.   Only what is seen and heard.   Counts for the next one.   impacts.icy", "a look");
            Same(DialPage.Facts(NewDials.Throw.Allowed), "On or off, usually on.   A rule of the crew.   Counts at once.   throw.allowed", "a switch");
            Same(DialPage.Usual(NewDials.Grapple.Pull), "", "as usual"); Done(list.Turn(NewDials.Grapple.Pull, 9)); Same(DialPage.Usual(NewDials.Grapple.Pull), "usual 8 m/s\u00b2", "changed");
            Same(page.Whose(true), "Changes reach the others at once.", "to the host"); Same(page.Whose(false), "They count when you host, and when you play alone.", "alone");
            list.Take(new DialSet());
            Same(page.Whose(false), "Set by the host. Shown as they are now. Your own 1 changed value waits until you host.", "to a guest");
            Same(DialList.Many(1) + ", " + DialList.Many(2), "1 changed value, 2 changed values", "how many");
            list.Reset(); Same(page.Whose(false), "Set by the host. Shown as they are now.", "to a guest without own ones");
            list.Mine();
        }

        public static void State()
        {
            var list = Fresh(typeof(NewDials)); var page = new DialPage(list, 2); var seen = new HashSet<string> { page.State };
            Action<string, Action> shows = (what, act) => { act(); Check(seen.Add(page.State), "not seen: " + what); };
            shows("another group", () => page.Open(page.Groups[1])); shows("another page", () => page.Turn(1)); shows("one is chosen", () => page.Choose(NewDials.Grapple.Aim));
            shows("one is turned", () => Done(list.Turn(NewDials.Grapple.Aim, 1))); shows("one is refused", () => page.Answer(list.Turn(NewDials.Grapple.Aim, 9)));
            shows("a search", () => page.Look("line")); shows("only the changed ones", () => page.Only(true));
            shows("the host's", () => list.Take(new DialSet())); shows("the host has gone", list.Free); list.Mine(); page.Answer(null);
            shows("the sets", () => page.Open(DialView.Sets)); shows("what doesn't count", () => page.Open(DialView.Left)); shows("a group again", () => page.Open(page.Groups[1])); Check(page.View == DialView.Values, "it isn't shown");
        }

        // ---- As text

        public static void ThereAndBack()
        {
            var random = new Random(5);
            var list = Fresh(typeof(NewDials));
            var tuned = list.All.Where(d => d.Sort != Sort.Crew).ToArray();
            foreach (var write in new[] { "en-US", "de-DE", "tr-TR", "fa-IR" })
                foreach (var read in new[] { "en-US", "de-DE" })
                    for (var i = 0; i < 200; i++)
                    {
                        list.Reset();
                        foreach (var dial in tuned.Where(d => random.Next(2) == 0)) list.Turn(dial, dial.Least + (float)random.NextDouble() * (dial.Most - dial.Least));   // refused when two don't go together
                        var want = tuned.Select(d => d.Now).ToArray();
                        var text = "";
                        In(write, () => text = list.Text("0.51.0 (6ef293eb), 2027-01-03 20:15"));
                        list.Reset();
                        In(read, () => Check(list.Load(text), "not taken for a set"));
                        Check(list.Left.Count == 0, "doesn't count: " + string.Join("; ", list.Left.Select(l => l.Line + ": " + l.Why)));
                        Check(want.SequenceEqual(tuned.Select(d => d.Now)) && want.SequenceEqual(tuned.Select(d => d.Own)), "another value, from " + write + " to " + read + ":\n" + text);
                        Same(list.Text("0.51.0 (6ef293eb), 2027-01-03 20:15"), text, "written again");
                    }
            list.Reset();
            Done(list.Turn(NewDials.Grapple.Pull, 9));
            Same(list.Text("0.51.0"), "ShipCoop values, 0.51.0\r\ngrapple.pull = 9 m/s², usual 8\r\n", "how it looks");
            Check(list.Load("\n  ShipCoop values, 0.51.0\n\n  grapple.pull = 9 m/s², usual 8  \n") && NewDials.Grapple.Pull == 9f && list.Left.Count == 0, "with other line ends, as the clipboard may bring it");
        }

        public static void Renamed()
        {
            var now = Upgraded(new Func<DialList, string>[] { o => o.Turn(OldDials.Grapple.Loose, 4) });
            Check(NewDials.Grapple.Slack == 4f && now.Left.Count == 0, "the old name doesn't count");
            var text = now.Text("0.52.0");
            Check(text.Contains("grapple.slack = 4 m, usual 2.5") && !text.Contains("loose"), "written under the old name:\n" + text);
            // The older version knew nothing of the new name, kept that line and wrote its own above it.
            const string Loose = "grapple.loose = 5 m, usual 2.5", Slack = "grapple.slack = 4 m, usual 2.5";
            foreach (var both in new[] { Loose + "\n" + Slack, Slack + "\n" + Loose })
            {
                Check(now.Load("ShipCoop values\n" + both) && NewDials.Grapple.Slack == 4f, "the old name won: " + both);
                Check(now.Left.Count == 1 && now.Left[0].Line == Loose && now.Left[0].Why == "It stands there twice.", "the other isn't named");
            }
        }

        public static void UsualMoved()
        {
            var now = Upgraded(new Func<DialList, string>[] { o => o.Turn(OldDials.Grapple.Pull, 9) });
            var pull = NewDials.Grapple.Pull;
            for (var again = 0; again < 3; again++)
            {
                Check(pull == 9f && pull.Then == 6 && pull.Usual == 8 && now.Left.Count == 0, "the value doesn't stay, or nobody can say that the usual one was another: " + pull + ", " + pull.Then);
                Check(now.Load(now.Text("0.52.0")), "its own text isn't a set");
            }
            Done(now.Turn(pull, 10));
            Check(pull.Then == 8, "chosen anew, and still measured by the old one");
            now = Upgraded(new Func<DialList, string>[] { o => o.Turn(OldDials.Grapple.Pull, 8) });
            Check(!pull.Changed && now.Left.Count == 0, "what is usual now is still a change");
            Same(now.Text("0.52.0"), "ShipCoop values, 0.52.0\r\n", "the next text");
        }

        public static void Pairs()
        {
            const string Why = "The sound would be gone before it fades.";
            // 28 of 40 was fine. The usual reach is 25 now.
            OldLine(o => o.Turn(OldDials.Sounds.Full, 28), "sounds.full = 28 m, usual 5", Why);
            // Both were changed, and still go together. So they stay, although 28 wouldn't go with the usual 25.
            var now = Upgraded(new Func<DialList, string>[] { o => o.Turn(OldDials.Sounds.Full, 28), o => o.Turn(OldDials.Sounds.Reach, 30) });
            Check(NewDials.Sounds.Full == 28f && NewDials.Sounds.Reach == 30f && now.Left.Count == 0, "a pair that fits doesn't stay");
            // Both were changed, and don't.
            Check(now.Load("ShipCoop values\nsounds.full = 28 m, usual 5\nsounds.reach = 20 m, usual 40\nsounds.tools = 60%, usual 100"), "not taken for a set");
            Check(!NewDials.Sounds.Full.Changed && !NewDials.Sounds.Reach.Changed && NewDials.Sounds.Tools == 60f && now.Wrong() == null, "one of them stays");
            Check(now.Left.Count == 2 && now.Left.All(l => l.Why == Why), "not both are named");
        }

        public static void Half()
        {
            var list = Fresh(typeof(NewDials));
            var wanted = new Dictionary<Dial, float> { { NewDials.Grapple.Eager, 1.25f }, { NewDials.Grapple.Pull, 12.5f }, { NewDials.Throw.Cone, 25 }, { NewDials.Sounds.Tools, 105 } };
            foreach (var one in wanted) Done(list.Turn(one.Key, one.Value));
            var text = list.Text("0.51.0");
            for (var length = 0; length <= text.Length; length++)
            {
                list.Reset();
                var half = text.Substring(0, length);
                if (!list.Load(half)) { Check(length < "ShipCoop values".Length, "not taken for a set: " + half); continue; }
                foreach (var dial in list.All) Check(!dial.Changed || dial == wanted[dial], dial.Key + " is " + dial + " after:\n" + half);
                // Whole lines count, and the last one does or is named.
                var lines = half.Split('\n').Skip(1).Count(l => l.Trim() != "");
                Check(list.All.Count(d => d.Changed) + list.Left.Count == lines && list.Left.Count <= 1, "a line is lost in:\n" + half);
            }
            Check(list.All.Count(d => d.Changed) == wanted.Count, "the whole text doesn't count");
            Check(list.Load("ShipCoop values\ngrapple.pull = 9,5 m/s², usual 6") && !NewDials.Grapple.Pull.Changed && list.Left.Count == 1, "9,5 was read as something");
        }

        public static void Twice()
        {
            var list = Fresh(typeof(NewDials));
            Check(list.Load("ShipCoop values\ngrapple.pull = 9 m/s², usual 8\ngrapple.pull = 12 m/s², usual 8") && NewDials.Grapple.Pull == 9f && list.Left.Count == 1 && list.Left[0].Line.Contains("12"), "twice");
        }

        public static void NoSet()
        {
            var list = Fresh(typeof(NewDials));
            Done(list.Turn(NewDials.Grapple.Pull, 12));
            int number = list.Number;
            var random = new Random(3);
            var noise = new string(Enumerable.Range(0, 500).Select(i => (char)random.Next(1, 256)).ToArray());
            foreach (var text in new[] { null, "", "\r\n\r\n", "grapple.pull = 9 m/s², usual 8", "shipcoop values", "\0\0\0\0", noise })
                Check(!list.Load(text) && NewDials.Grapple.Pull == 12f && list.Number == number, "taken for a set: " + text);
        }

        public static void LeftGoes()
        {
            var list = Fresh(typeof(NewDials));
            const string Text = "ShipCoop values\ngrapple.aim = 25 cm, usual 45\nbump.wide = 40 cm, usual 30";
            Check(list.Load(Text) && list.Left.Count == 2, "both don't count");
            Done(list.Turn(NewDials.Grapple.Pull, 9));
            Check(list.Left.Count == 2, "another value was turned");
            Done(list.Turn(NewDials.Grapple.Aim, 0.3f));
            Check(list.Left.Count == 1 && list.Left[0].Of == null, "its value was turned");
            list.Reset();
            Check(list.Left.Count == 0 && !list.Text("").Contains("bump"), "all were reset");
        }
    }
}
