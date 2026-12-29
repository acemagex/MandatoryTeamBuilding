// Problem reports: what goes in, what is taken out, and sending them.
using System;
using System.IO;
using System.Linq;
using System.Text;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("reports")]
        static void ReportTests()
        {
            Test("a report keeps this mod's lines and errors only", ReportPick);
            Test("a report leaves out personal details", ReportClean);
            Test("a report can be made while the log is being written", ReportFiles);
            Test("a report survives sending, and bad ones are refused", ReportPack);
            Test("a player's name can't choose the file", ReportNames);
            Test("only the newest reports are kept", ReportOld);
            Test("a report goes to the host only, and the host can only ask", ReportSend);
            Test("what a player types for a report", ReportTyped);
            Test("what they typed is at the top, and the host can read it", ReportWords);
            Test("a pause doesn't send off what they type, and leaving does", ReportLeft);
        }

        static void ReportLeft()
        {
            foreach (var place in new[] { "Hab", "Gameplay", "None" })
            {
                var there = new AskedAt(place, "1", "Paused");        // the window goes to the back and comes again, or the pause menu in which it was opened closes
                Check(!there.Left("Paused", "1") && !there.Left(place, "1") && !there.Left("Paused", "1") && !there.Left(place, "1"), "a pause in " + place);
                Check(there.Left("GameOver", "1") && there.Left("LoadingInProgress", "1"), "somewhere else after " + place);
                Check(there.Left(place, "2") && there.Left("Paused", "2"), "another ship, or no connection, in " + place);
            }
        }

        static void ReportPick()
        {
            var kept = Reports.Pick(new[] { "Loading textures", "[Info   :Ship Co-op] 12:00:00 Connected to Bob", "Chat window opened", "NullReferenceException: Object", "  at Some.Method ()", "  at Other.Method ()", "Back to normal", "  at nothing" });
            Check(string.Join("|", kept) == "[Info   :Ship Co-op] 12:00:00 Connected to Bob|NullReferenceException: Object|  at Some.Method ()|  at Other.Method ()", string.Join("|", kept));
            // By the name that it has now, and by those before.
            foreach (var name in new[] { ModName.Short, "Comp. HSSB Co-Op", "Ship Co-op" }) Check(Reports.Pick(new[] { "[Info   :" + name + "] 12:00:00 Hosting", "[Info   :Another mod] ready" }).Length == 1, "the lines of " + name);
            // Some errors have a second line in front of where they happened.
            kept = Reports.Pick(new[] { "ArgumentOutOfRangeException: < 0 || > this.Length", "Parameter name: startIndex", "  at System.String.LastIndexOfAny ()", "  at Some.Method ()", "Back to normal", "Parameter name: other", "  at nothing" });
            Check(string.Join("|", kept) == "ArgumentOutOfRangeException: < 0 || > this.Length|Parameter name: startIndex|  at System.String.LastIndexOfAny ()|  at Some.Method ()", string.Join("|", kept));
        }

        static void ReportClean()
        {
            var clean = Reports.Clean("in C:\\Users\\Jane Doe\\AppData\\x.cs:line 5, C:/Users/jane/y, from 192.168.1.20:27123, 76561198000000001, lobby 109775243340535053, jane@example.com, version 1.3.0.1263554, at 12.50 4.25 -3.10");
            foreach (var bad in new[] { "Jane", "jane", "192.168", "7656119", "109775", "example" }) Check(!clean.Contains(bad), "still has " + bad + ": " + clean);
            foreach (var good in new[] { "AppData\\x.cs:line 5", "1.3.0.1263554", "12.50 4.25 -3.10", ":27123" }) Check(clean.Contains(good), "lost " + good + ": " + clean);
        }

        static string ReportFolder() { var f = Path.Combine(Path.GetTempPath(), "shipcoop-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(f); return f; }

        static void ReportFiles()
        {
            var folder = ReportFolder();
            try
            {
                var file = Path.Combine(folder, "Player.log");
                using (var open = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.Read))
                {
                    var bytes = Encoding.UTF8.GetBytes(string.Join("\n", Enumerable.Range(0, 60000).Select(i => "[Info   :Ship Co-op] line " + i + " and some more text").ToArray()) + "\n");
                    open.Write(bytes, 0, bytes.Length);
                    open.Flush();
                    var text = Reports.Make("HEAD", file, Path.Combine(folder, "none.log"));
                    Check(text.StartsWith("HEAD"), "head missing");
                    Check(text.Contains("line 59999 ") && !text.Contains("line 5 ") && text.Contains("older lines left out"), "should keep the newest");
                    Check(text.Length < Reports.MaxText, "too long");
                    Check(text.Contains("(nothing)"), "a missing log should be fine");
                }
            }
            finally { Directory.Delete(folder, true); }
        }

        static void ReportPack()
        {
            var text = "Hello, café\r\n" + new string('x', 200000);
            var body = Reports.Pack(text);
            Check(Reports.Unpack(body) == text, "changed on the way");
            Check(body.Length < 5000, "not compressed: " + body.Length);
            Check(Reports.Unpack(Reports.Pack("a\0b\u001bc")) == "abc", "control characters");
            var random = new Random(5);
            var noise = new StringBuilder();
            while (noise.Length < Reports.MaxText + 1000) noise.Append((char)random.Next(32, 127));
            Check(Reports.Pack(noise.ToString()).Length < Wire.MaxFrame, "the largest report doesn't fit in a message");
            Refused(new byte[0]); Refused(new byte[] { 1, 2, 3 });
            using (var bomb = new MemoryStream())
            {
                using (var zip = new System.IO.Compression.GZipStream(bomb, System.IO.Compression.CompressionMode.Compress, true)) for (var i = 0; i < 200; i++) zip.Write(new byte[65536], 0, 65536);
                Refused(bomb.ToArray());
            }
        }

        static void Refused(byte[] body)
        {
            try { Reports.Unpack(body); } catch (InvalidDataException) { return; }
            throw new Exception("a bad report of " + body.Length + " bytes was accepted");
        }

        static void ReportNames()
        {
            var when = new DateTime(2026, 1, 2, 3, 4, 5);
            Check(Reports.FileName(when, "Bob-1") == "2026-01-02_03-04-05_Bob-1.txt", Reports.FileName(when, "Bob-1"));
            foreach (var name in new[] { "..\\..\\x", "a/b:c", "", null, "CON.txt", "名前" })
            {
                var file = Reports.FileName(when, name);
                Check(file.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !file.Contains("..") && file.EndsWith(".txt"), file);
            }
        }

        static void ReportOld()
        {
            var folder = ReportFolder();
            try
            {
                File.WriteAllText(Path.Combine(folder, "my notes.txt"), "keep");
                for (var i = 0; i < 65; i++) Reports.Save(folder, new DateTime(2026, 1, 1).AddMinutes(i), "Bob", "text " + i);
                var first = Reports.Save(folder, new DateTime(2026, 1, 1).AddMinutes(64), "Bob", "again");
                Check(File.ReadAllText(first) == "again", "overwrote another report");
                Check(Directory.GetFiles(folder, "*_Bob*.txt").Length == 60, "kept " + Directory.GetFiles(folder).Length);
                Check(File.Exists(Path.Combine(folder, "my notes.txt")), "deleted something that isn't a report");
            }
            finally { Directory.Delete(folder, true); }
        }

        static void ReportSend()
        {
            using (var host = new Session(Make(true)))
            using (var a = new Session(Make(false)))
            using (var b = new Session(Make(false)))
            {
                Next(a, Msg.Connected); Next(b, Msg.Connected);
                Wait(() => host.Others().Length == 2, "both connected");
                a.Send(Msg.Report, Reports.Pack("from a"));
                var got = Next(host, Msg.Report);
                Check(got.From == a.Me && Reports.Unpack(got.Body) == "from a", "wrong report");
                host.Send(Msg.Problem, new Problem { Text = "it fell" }.ToBytes());
                Check(Problem.From(Next(a, Msg.Problem).Body).Text == "it fell" && Next(b, Msg.Problem) != null, "what the host typed");
                a.Send(Msg.Problem, new Problem().ToBytes());
                Check(Problem.From(Next(host, Msg.Problem).Body).Text == "", "a guest who begins to type");
                // Nobody else may have seen the report.
                for (var i = 0; i < 20; i++) { Frame f; while (b.TryReceive(out f)) Check(f.Type != Msg.Report && f.Type != Msg.Problem, "the report went to another player"); System.Threading.Thread.Sleep(10); }
            }
        }

        static void ReportTyped()
        {
            var line = new TypedLine(10);
            Check(!line.Add("Hel") && !line.Add("") && !line.Add("lp\b\bo") && line.Text == "Helo", line.Text);
            Check(!line.Add("\b\b\b\b\b\b") && line.Text == "", "more backspaces than letters");
            Check(!line.Add("0123456789abc\t\u001b") && line.Text == "0123456789", "at most 10, and no control characters: " + line.Text);
            Check(line.Add("\bx\ry") && line.Text == "012345678x", "Enter, and nothing after it: " + line.Text);
        }

        static void ReportWords()
        {
            var text = Reports.With("the hook let go", "Ship Co-op 1\r\nWritten today");
            Check(text.StartsWith("What happened: the hook let go\r\n") && text.EndsWith("\r\nWritten today"), text);
            Check(Reports.Words(Reports.Unpack(Reports.Pack(text))) == "the hook let go", "on the host's side: " + Reports.Words(text));
            Check(Reports.Words("Ship Co-op 1\r\nWhat happened: no") == "" && Reports.Words("") == "" && Reports.Words("What happened: x") == "x", "only at the top");
            var bad = Reports.Words("What happened: <b>" + new string('y', 5000) + "\r\n");   // whatever a guest sends: it goes on the host's screen
            Check(bad.Length <= Reports.MostWords && !bad.Contains("<"), "from somebody else's mod: " + bad.Length);
            Check(Problem.From(new Problem { Text = "<b>" + new string('y', 5000) }.ToBytes()).Text.Length <= Reports.MostWords, "and in the message");
        }
    }
}
