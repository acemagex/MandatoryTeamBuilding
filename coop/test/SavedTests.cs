// Changed values that stay after the game was closed, sets with a name, and the warning for careers with limited lives.
using System;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("saved")]
        static void SavedGroup()
        {
            Test("changed values are there again at the next start, and nothing else", SavedTests.Again);
            Test("the file is written once somebody stops turning, and goes when all is as usual", SavedTests.Written);
            Test("a guest's file isn't touched by the host's values", SavedTests.Guest);
            Test("a file that can't be read costs nobody a start", SavedTests.Broken);
            Test("what doesn't count any more is said, and stays in the file", SavedTests.Older);
            Test("sets: saved, loaded, and what was before is kept", SavedTests.Sets);
            Test("names of sets that Windows wouldn't take", SavedTests.Names);
            Test("limited lives: when it warns, and when not", SavedTests.Lives);
        }
    }

    static class SavedTests
    {
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
        static void Same(string got, string want, string when) { Check(got == want, when + ": \"" + got + "\" instead of \"" + want + "\""); }
        static void Done(string refused) { Check(refused == null, "refused: " + refused); }

        static class Some
        {
            public static class Grapple
            {
                public static readonly Dial Allowed = Dial.Switch("Grapple players", true, "On or off.").Kept("G", "A"), Pull = Dial.Rule("Pull", 6, 0, 30, "m/s²", "How hard."), Slack = Dial.Rule("Slack", 2.5f, 1, 10, "m", "From here on.");
            }
            public static class Blood { public static readonly Dial Life = Dial.Look("A globule stays", 20, 2, 120, "s", "Then it goes."); }
        }

        const string Version = "0.51.0 (6ef293eb)";
        static readonly DateTime sDay = new DateTime(2027, 1, 3, 20, 15, 0);
        static readonly char[] sEnds = { '\r', '\n' };

        static DialList Fresh() { var list = new DialList(typeof(Some)); list.Mine(); foreach (var d in list.All) Done(list.Turn(d, d.Usual)); list.Reset(); return list; }
        static string Now(DialList list) => string.Join(" ", list.All.Where(d => d.Changed).Select(d => d.Key + "=" + d));

        static void In(Action<string> what)
        {
            var folder = Path.Combine(Path.GetTempPath(), "shipcoop-saved-" + Guid.NewGuid().ToString("N"));
            try { what(folder); } finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        static string[] Files(string folder) => !Directory.Exists(folder) ? new string[0] : Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(f => f.Substring(folder.Length + 1)).OrderBy(f => f, StringComparer.Ordinal).ToArray();

        public static void Again()
        {
            In(folder =>
            {
                var list = Fresh(); var saved = new SavedValues(list, folder, Version);
                Check(saved.Read(sDay) == null && Files(folder).Length == 0, "the first start");
                Done(list.Turn(Some.Grapple.Pull, 9.5f)); Done(list.Turn(Some.Blood.Life, 35)); Done(list.Turn(Some.Grapple.Allowed, 0));
                saved.Write(sDay);
                Same(File.ReadAllText(Path.Combine(folder, "values.txt")), "ShipCoop values, 0.51.0 (6ef293eb), 2027-01-03 20:15\r\nblood.life = 35 s, usual 20\r\ngrapple.pull = 9.5 m/s², usual 6\r\n", "the file");
                Same(string.Join(" ", Files(folder)), "values.txt", "what lies there");

                list = Fresh(); saved = new SavedValues(list, folder, Version);
                Same(saved.Read(sDay.AddDays(4)), "2 values are changed, since 3 January. F8 shows them.", "the notice");
                Same(Now(list), "blood.life=35 grapple.pull=9.5", "the next start");
                Same(saved.Changed(1, sDay.AddYears(1)), "1 value is changed, since 3 January 2027.", "a year later"); Same(saved.Changed(2, sDay.AddHours(1)), "2 values are changed, since today.", "the same evening");
                var before = File.GetLastWriteTimeUtc(Path.Combine(folder, "values.txt")).AddDays(-1); File.SetLastWriteTimeUtc(Path.Combine(folder, "values.txt"), before);
                saved.Watch(1, sDay.AddDays(4)); saved.Watch(9, sDay.AddDays(4)); saved.Write(sDay.AddDays(4));
                Check(File.GetLastWriteTimeUtc(Path.Combine(folder, "values.txt")) == before, "written again though nothing has changed");
            });
        }

        public static void Written()
        {
            In(folder =>
            {
                var list = Fresh(); var saved = new SavedValues(list, folder, Version); var writes = 0; var last = ""; var file = Path.Combine(folder, "values.txt");
                for (var frame = 0; frame < 600; frame++)
                {
                    if (frame >= 60 && frame < 300) Done(list.Turn(Some.Grapple.Pull, 6 + (frame - 59) * 0.1f));   // a wheel for four seconds
                    saved.Watch(frame / 60.0, sDay);
                    var text = File.Exists(file) ? File.ReadAllText(file) : "";
                    if (text != last) { writes++; last = text; }
                }
                Check(writes == 1 && last.Contains("grapple.pull = 30 m/s², usual 6"), writes + " times: " + last);
                Done(list.Turn(Some.Grapple.Pull, 6));
                saved.Watch(11, sDay); Check(File.Exists(file), "gone before somebody has let go");
                saved.Watch(12, sDay); Check(Files(folder).Length == 0, "still there: " + string.Join(" ", Files(folder)));
                Check(saved.Changed(1, sDay) == "1 value is changed.", "since a day that is over");
                Done(list.Turn(Some.Grapple.Pull, 7)); saved.Watch(13, sDay); Done(list.Turn(Some.Grapple.Pull, 6)); saved.Watch(14, sDay); saved.Write(sDay);
                Check(Files(folder).Length == 0, "there and back within a moment wrote a file");
            });
        }

        public static void Guest()
        {
            In(folder =>
            {
                var list = Fresh(); var saved = new SavedValues(list, folder, Version); var file = Path.Combine(folder, "values.txt");
                Done(list.Turn(Some.Blood.Life, 35)); saved.Write(sDay); var mine = File.ReadAllText(file);
                list.Take(new DialSet { Places = new[] { 0, 2 }, Values = new[] { 60f, 25f } });
                saved.Watch(1, sDay); saved.Watch(9, sDay); saved.Write(sDay.AddDays(1));
                Same(File.ReadAllText(file), mine, "while the host's count");
                Same(saved.ResetAll(sDay) + saved.Use(mine, "x", sDay), "Only the host can change this.Only the host can change this.", "a guest who resets, or loads a set");
                Same(Now(list), "blood.life=60 grapple.pull=25", "what counts then"); Check(Files(folder).Length == 1, "a set was written");
                list.Mine(); saved.Write(sDay.AddDays(1)); Same(File.ReadAllText(file), mine, "in a ship of their own");
            });
        }

        public static void Broken()
        {
            foreach (var bad in new[] { "", "something else\r\ngrapple.pull = 9 m/s², usual 6", "\0\0\0\0" })
                In(folder =>
                {
                    Directory.CreateDirectory(folder); File.WriteAllText(Path.Combine(folder, "values.txt"), bad); File.WriteAllText(Path.Combine(folder, "values-unreadable.txt"), "from last time");
                    var list = Fresh(); var said = new SavedValues(list, folder, Version).Read(sDay);
                    Check(said != null && said.Contains("can't be read") && list.OwnTuned == 0, "it said " + said);
                    Same(string.Join(" ", Files(folder)), "values-unreadable.txt", "what lies there"); Same(File.ReadAllText(Path.Combine(folder, "values-unreadable.txt")), bad, "what is in it");
                });
            In(folder =>
            {
                Directory.CreateDirectory(folder); var file = Path.Combine(folder, "values.txt"); File.WriteAllText(file, "ShipCoop values, x\r\ngrapple.pull = 9 m/s², usual 6\r\n");
                var list = Fresh(); var saved = new SavedValues(list, folder, Version);
                using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { var said = saved.Read(sDay); Check(said != null && said.Contains("can't be read") && list.OwnTuned == 0, "held by another program: " + said); }
                saved.Write(sDay); Check(File.Exists(file), "deleted, though nobody has changed anything");
                // A reset at a moment when the file can't be changed: no new try in every frame, but one as the game closes.
                saved.Read(sDay); Check(list.OwnTuned == 1, "not read"); list.Reset();
                using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    var failed = 0; for (var at = 0; at < 9; at++) try { saved.Watch(at, sDay); } catch (IOException) { failed++; }
                    Check(failed == 1, "tried " + failed + " times");
                }
                saved.Write(sDay); Check(!File.Exists(file), "the reset is lost"); File.WriteAllText(file, "ShipCoop values, x\r\ngrapple.pull = 9 m/s², usual 6\r\n");
                // Half a file from a moment when the PC went off: who deletes values.txt wants everything as usual.
                File.Move(file, file + ".tmp"); Check(new SavedValues(Fresh(), folder, Version).Read(sDay) == null, "read from the half one");
            });
        }

        public static void Older()
        {
            In(folder =>
            {
                Directory.CreateDirectory(folder); var file = Path.Combine(folder, "values.txt");
                File.WriteAllText(file, "ShipCoop values, 0.50.0 (11111111), 2026-12-25 10:00\r\ngrapple.pull = 9 m/s², usual 4\r\nbump.wide = 40 cm, usual 30\r\ngrapple.slack = 25 m, usual 2.5\r\n");
                var list = Fresh(); var saved = new SavedValues(list, folder, Version);
                Same(saved.Read(sDay), "1 value is changed, since 25 December 2026. F8 shows it. Usual is something else now for Pull. 2 from before don't count any more.", "the notice");
                Done(list.Turn(Some.Blood.Life, 35)); saved.Write(sDay);
                var lines = File.ReadAllText(file).Split(sEnds, StringSplitOptions.RemoveEmptyEntries);
                Same(string.Join("; ", lines.Skip(1)), "blood.life = 35 s, usual 20; grapple.pull = 9 m/s², usual 4; grapple.slack = 25 m, usual 2.5; bump.wide = 40 cm, usual 30", "the file after a change");
                File.WriteAllText(file, "ShipCoop values, 0.50.0 (11111111), 2026-12-25 10:00\r\nbump.wide = 40 cm, usual 30\r\n");
                Same(new SavedValues(Fresh(), folder, Version).Read(sDay), "1 from before doesn't count any more: see F8.", "nothing else in it");
                File.WriteAllText(file, "ShipCoop values, 0.50.0 (11111111), 2026-12-25 10:00\r\ngrapple.pull = 6 m/s², usual 4\r\n");
                Check(new SavedValues(Fresh(), folder, Version).Read(sDay) == null, "theirs has become the usual one, and it is still said");
            });
        }

        public static void Sets()
        {
            In(folder =>
            {
                var list = Fresh(); var saved = new SavedValues(list, folder, Version);
                Check(saved.Sets().Length == 0, "sets before there are any"); Same(saved.Save("one", sDay), "Everything is as usual: there is nothing to save.", "nothing to save");
                Done(list.Turn(Some.Grapple.Pull, 9)); Same(saved.Save(" soft: line ", sDay), "Saved as \"soft line\".", "saved"); Same(saved.Save(" ./ ", sDay), "It needs a name.", "without a name");
                Done(list.Turn(Some.Grapple.Pull, 12)); Done(list.Turn(Some.Grapple.Allowed, 0));
                Same(saved.Open("soft line", sDay), "1 changed value from \"soft line\".", "loaded"); Same(Now(list), "grapple.allowed=0 grapple.pull=9", "with the crew's rule as it was");
                Same(string.Join("; ", saved.Sets().OrderBy(s => s, StringComparer.Ordinal)), "before the reset; soft line", "what there is");
                Same(saved.Open("before the reset", sDay), "1 changed value from \"before the reset\".", "back again"); Same(Now(list), "grapple.allowed=0 grapple.pull=12", "after going back");
                Same(saved.ResetAll(sDay), "Everything is as usual. What it was before is saved as \"before the reset\".", "reset"); Same(Now(list), "grapple.allowed=0", "after the reset"); Same(saved.ResetAll(sDay), "Everything is as usual.", "again");
                Same(saved.Use("hello", "the clipboard", sDay), "There are no values in the clipboard.", "something else"); Same(Now(list), "grapple.allowed=0", "after that");
                Same(saved.Use("\n ShipCoop values, 0.50.0 (11111111), 2026-12-25 10:00\ngrapple.pull = 8 m/s², usual 6\nbump.wide = 40 cm, usual 30\n", "the clipboard", sDay), "1 changed value from the clipboard, and 1 that doesn't count here. It was made with another version of the mod.", "from another version");
                var text = saved.Copy(sDay); var other = Fresh(); var theirs = new SavedValues(other, folder, Version); theirs.Use(text, "the clipboard", sDay);
                Same(theirs.Copy(sDay), text, "there and back");
            });
        }

        public static void Names()
        {
            foreach (var one in new[] { "soft line|soft line", " a/b\\c:d*e?f\"g<h>i|j |abcdefghij", "..|", "|", "nul|_nul", "Con.x|_Con.x", "com1|_com1", "come|come", "a\tb|ab", "Größe 2|Größe 2" })
            {
                var at = one.LastIndexOf('|'); var name = SavedValues.Name(one.Substring(0, at));
                Same(name, one.Substring(at + 1), "\"" + one.Substring(0, at) + "\"");
            }
            Check(SavedValues.Name(new string('x', 99)).Length == 40 && SavedValues.Name(null) == "", "too long, or none");
        }

        public static void Lives()
        {
            var list = Fresh(); Func<int, string> changed = n => n + " are changed.";
            string Due(LivesWarning w, bool menu, bool working, bool limited) => w.Due(list, menu, working, limited, changed);
            var warning = new LivesWarning();
            Check(Due(warning, false, true, true) == null, "as usual");
            Done(list.Turn(Some.Blood.Life, 35)); Done(list.Turn(Some.Grapple.Allowed, 0)); Check(Due(warning, false, true, true) == null, "a look and a rule of the crew can kill");
            Done(list.Turn(Some.Grapple.Pull, 9)); Done(list.Turn(Some.Grapple.Slack, 3));
            Check(Due(warning, false, true, false) == null && Due(warning, false, false, true) == null && Due(warning, true, false, true) == null, "a career without limits, or nobody at work");
            Same(Due(warning, false, true, true), "2 are changed. With limited lives this can end your career. F8 resets them.", "in such a career");
            Check(Due(warning, false, true, true) == null && Due(warning, false, false, true) == null && Due(warning, false, true, true) == null, "said again");
            Due(warning, true, false, false); Check(Due(warning, false, true, true) != null, "the career was opened again, and nothing is said");
            // A guest, whose own values are as usual.
            list.Reset(); Due(warning, true, false, false);
            list.Take(new DialSet { Places = new[] { 0 }, Values = new[] { 60f } }); Check(Due(warning, false, true, true) == null, "the host's look");
            list.Take(new DialSet { Places = new[] { 2 }, Values = new[] { 25f } }); Same(Due(warning, false, true, true), "The host has changed 1 value. With limited lives this can end your career.", "the host's first change");
            Check(Due(warning, false, true, true) == null, "the host's said again"); list.Mine(); Check(Due(warning, false, true, true) == null, "their own are as usual");
            // One who has heard of their own, and joins without the main menu in between.
            Done(list.Turn(Some.Grapple.Pull, 9)); Check(Due(warning, false, true, true) != null, "their own, after a host's");
            Due(warning, true, false, false); Check(Due(warning, false, true, true) != null, "their own first");
            list.Take(new DialSet { Places = new[] { 2 }, Values = new[] { 25f } }); Same(Due(warning, false, true, true), "The host has changed 1 value. With limited lives this can end your career.", "the host's, after their own");
            list.Mine(); Check(Due(warning, false, true, true) == null, "their own said again after the host's");
        }
    }
}
