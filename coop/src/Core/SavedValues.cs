// Changed values that are still there after the game was closed, and sets with a name. No game code here.
// One file, values.txt, with only what isn't as usual: without the file, everything is. Why it is read as it is: docs/design/dev-menu.md.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ShipCoop
{
    public sealed class SavedValues
    {
        public const string FileName = "values.txt", Unreadable = "values-unreadable.txt", Folder = "values", BeforeReset = "before the reset";
        const double Wait = 0.5;                                // after the last change: a wheel changes many times in a second
        const string Day = "yyyy-MM-dd HH:mm";

        readonly DialList mList;
        readonly string mFolder, mFile, mVersion;
        string mWritten;                                        // what the file has, without its first line
        int mSeen;
        double mAt = double.MaxValue;
        DateTime? mSince;

        // version: with the build, "0.51.0 (6ef293eb)".
        public SavedValues(DialList list, string folder, string version)
        {
            mList = list; mFolder = folder; mFile = Path.Combine(folder, FileName); mVersion = version;
            mWritten = Body(); mSeen = list.Number;
        }

        string Body() { var text = mList.Text(""); return text.Substring(text.IndexOf('\n') + 1); }
        string About(DateTime now) => mVersion + ", " + now.ToString(Day, CultureInfo.InvariantCulture);

        // At the start of the game. What to tell the player, or null. It never throws: then everything is as usual.
        public string Read(DateTime now)
        {
            try
            {
                if (!File.Exists(mFile)) return null;
                var text = File.ReadAllText(mFile, Encoding.UTF8);
                if (!mList.Load(text))
                {
                    var aside = Path.Combine(mFolder, Unreadable);
                    if (File.Exists(aside)) File.Delete(aside);
                    File.Move(mFile, aside);
                    return "Your changed values can't be read, so all of them are as usual. The file is now called " + Unreadable + ".";
                }
                mSince = SinceIn(text) ?? File.GetLastWriteTime(mFile);
                return Notice(now);
            }
            catch (Exception e) { mList.Reset(); return "Your changed values can't be read, so all of them are as usual: " + e.Message; }
            finally { mWritten = Body(); mSeen = mList.Number; }
        }

        static DateTime? SinceIn(string text)
        {
            var first = text.Split('\n')[0].Trim(); var at = first.LastIndexOf(", ", StringComparison.Ordinal);
            return at >= 0 && DateTime.TryParseExact(first.Substring(at + 2), Day, CultureInfo.InvariantCulture, DateTimeStyles.None, out var when) ? when : (DateTime?)null;
        }

        string Notice(DateTime now)
        {
            var many = mList.OwnTuned; var moved = mList.Written.Where(d => d.Own != d.Usual && d.Then != d.Usual).Select(d => d.Name).ToArray(); var left = mList.Left.Count;
            var said = many == 0 ? "" : Changed(many, now) + " F8 shows " + (many == 1 ? "it." : "them.");
            if (moved.Length > 0) said += " Usual is something else now for " + string.Join(", ", moved.Take(3)) + (moved.Length > 3 ? " and " + (moved.Length - 3) + " more." : ".");
            if (left > 0) said += " " + left + (left == 1 ? " from before doesn't" : " from before don't") + " count any more" + (many == 0 ? ": see F8." : ".");
            return said == "" ? null : said.Trim();
        }

        // "3 values are changed, since 3 January."
        public string Changed(int many, DateTime now) => many + (many == 1 ? " value is changed" : " values are changed") + (mSince == null ? "" : ", since " + When(mSince.Value, now)) + ".";

        static string When(DateTime day, DateTime now) => day.Date == now.Date ? "today" : day.ToString(day.Year == now.Year ? "d MMMM" : "d MMMM yyyy", CultureInfo.InvariantCulture);

        // Every frame. seconds: any clock. It may throw when the file can't be written, and tries again with the next change, or when the game closes.
        public void Watch(double seconds, DateTime now)
        {
            if (mSeen != mList.Number) { mSeen = mList.Number; mAt = seconds + Wait; }
            if (seconds >= mAt) Write(now);
        }

        // At once: also when the game closes.
        public void Write(DateTime now)
        {
            mAt = double.MaxValue;
            var body = Body();
            if (body == mWritten) return;
            mSince = now;
            if (body == "") { mSince = null; File.Delete(mFile); }
            else Put(mFile, mList.Text(About(now)));
            mWritten = body;   // not before it is: a reset that can't be written would be undone at the next start
        }

        // Never half a file.
        static void Put(string file, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var half = file + ".tmp";
            File.WriteAllText(half, text, new UTF8Encoding(false));
            if (File.Exists(file)) File.Replace(half, file, null); else File.Move(half, file);
        }

        // ---- Sets with a name, and the clipboard. They are the same text

        public string Copy(DateTime now) => mList.Text(About(now));

        public string[] Sets()
        {
            var folder = Path.Combine(mFolder, Folder);
            return !Directory.Exists(folder) ? new string[0] : Directory.GetFiles(folder, "*.txt").OrderByDescending(File.GetLastWriteTimeUtc).Select(Path.GetFileNameWithoutExtension).ToArray();
        }

        // Without the signs that Windows doesn't allow. "" when nothing is left.
        public static string Name(string typed)
        {
            var name = new string((typed ?? "").Where(c => c >= ' ' && "\\/:*?\"<>|".IndexOf(c) < 0).Take(40).ToArray()).Trim(' ', '.');
            var stem = name.Split('.')[0].TrimEnd().ToUpperInvariant();   // CON.txt is a device and not a file
            return new[] { "CON", "PRN", "AUX", "NUL" }.Contains(stem) || (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)) && char.IsDigit(stem[3])) ? "_" + name : name;
        }

        string SetFile(string name) => Path.Combine(Path.Combine(mFolder, Folder), name + ".txt");

        // What to say to the player.
        public string Save(string typed, DateTime now)
        {
            var name = Name(typed);
            if (name == "") return "It needs a name.";
            if (mList.OwnTuned == 0) return "Everything is as usual: there is nothing to save.";
            Put(SetFile(name), Copy(now));
            return "Saved as \"" + name + "\".";
        }

        public string Open(string name, DateTime now) => Use(File.ReadAllText(SetFile(name), Encoding.UTF8), "\"" + name + "\"", now);

        // Everything as usual, and then what the text has. What was changed before is kept as a set.
        public string Use(string text, string what, DateTime now)
        {
            if (mList.Following) return "Only the host can change this.";
            if (!mList.Is(text)) return "There are no values in " + what + ".";
            KeepBefore(now);
            mList.Load(text);
            var first = text.Trim().Split('\n')[0].Trim(); var left = mList.Left.Count;
            return DialList.Many(mList.OwnTuned) + " from " + what + (left == 0 ? "" : ", and " + left + (left == 1 ? " that doesn't" : " that don't") + " count here") + "."
                + (first.Contains(mVersion) ? "" : " It was made with another version of the mod.");
        }

        public string ResetAll(DateTime now)
        {
            if (mList.Following) return "Only the host can change this.";
            var had = KeepBefore(now);
            mList.Reset();
            return "Everything is as usual." + (had ? " What it was before is saved as \"" + BeforeReset + "\"." : "");
        }

        bool KeepBefore(DateTime now) { if (mList.OwnTuned == 0) return false; Put(SetFile(BeforeReset), Copy(now)); return true; }
    }

    // A career with limited lives can end through a changed value. Said once for each time that a career is opened, and once more when a host's
    // values count: whoever has heard of their own can still not know about those. No game code here.
    public sealed class LivesWarning
    {
        bool mOwn, mTheirs;   // said, about one's own values and about a host's

        // Every frame. working: in the Hab or in a shift of a career. limited: this player's own career, also for a guest.
        public string Due(DialList list, bool menu, bool working, bool limited, Func<int, string> changed)
        {
            if (menu) mOwn = mTheirs = false;
            if ((list.Following ? mTheirs : mOwn) || !working || !limited || !Danger(list)) return null;
            if (list.Following) mTheirs = true; else mOwn = true;
            var many = list.All.Count(d => d.Sort == Sort.Rule && d.Changed);
            return (list.Following ? "The host has changed " + many + (many == 1 ? " value." : " values.") : changed(many)) + " With limited lives this can end your career." + (list.Following ? "" : " F8 resets " + (many == 1 ? "it." : "them."));
        }

        public static bool Danger(DialList list) => list.All.Any(d => d.Sort == Sort.Rule && d.Changed);   // only looks: they can't kill
    }
}
