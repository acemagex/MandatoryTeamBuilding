// Problem reports: the parts of the game's log that matter for this mod, without personal details. No game code here.
// A player's report only leaves their PC when they press the key for it, and only goes to the host they are connected to.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ShipCoop
{
    public static class Reports
    {
        public const int MaxText = 1500000;          // characters; the newest are kept
        const int MaxBytes = 4 * MaxText + 16;
        const int ReadLast = 16 * 1024 * 1024;       // of each log file
        const int StackLines = 12;                   // kept after an error

        // ---- Making one

        // The newest part of a log, also while the game is still writing to it.
        public static string[] Tail(string file)
        {
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return new string[0];
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var cut = stream.Length > ReadLast;
                if (cut) stream.Seek(-ReadLast, SeekOrigin.End);
                var lines = new List<string>();
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    for (string line; (line = reader.ReadLine()) != null; ) lines.Add(line);
                if (cut && lines.Count > 0) lines.RemoveAt(0);   // half a line
                return lines.ToArray();
            }
        }

        static readonly Regex sError = new Regex(@"Exception|\bCrash|\bfatal\b|out of memory|\[Error", RegexOptions.IgnoreCase);

        // This mod's own lines, and errors with where they happened. The rest of the game's log is left out.
        public static string[] Pick(string[] lines)
        {
            var kept = new List<string>();
            var stack = 0;
            var error = false;
            foreach (var line in lines)
            {
                if (ModName.IsIn(line)) { kept.Add(line); error = !line.Contains("[Info"); stack = error ? StackLines : 0; continue; }
                if (sError.IsMatch(line)) { kept.Add(line); stack = StackLines; error = true; continue; }
                if (error && line.StartsWith("Parameter name: ")) { kept.Add(line); continue; }   // the second line of some errors, before where they happened
                error = false;
                var trace = line.TrimStart();
                if (stack > 0 && (trace.StartsWith("at ") || trace.StartsWith("---") || trace.StartsWith("(Filename"))) { kept.Add(line); stack--; }
                else stack = 0;
            }
            return kept.ToArray();
        }

        static readonly Regex sUser = new Regex(@"((?:[a-z]:)?[\\/]+(?:users|home|documents and settings)[\\/]+)[^\\/\r\n]+", RegexOptions.IgnoreCase);
        static readonly Regex sAddress = new Regex(@"(?<![\d.])\d{1,3}(?:\.\d{1,3}){3}(?![\d.])");
        static readonly Regex sSteam = new Regex(@"(?<!\d)(?:7656119\d{10}|10977\d{13})(?!\d)");
        static readonly Regex sMail = new Regex(@"[\w.+-]+@[\w-]+(?:\.[\w-]+)+");

        // Takes out the Windows user name, network addresses, Steam numbers and mail addresses.
        public static string Clean(string text)
        {
            text = sUser.Replace(text, "$1(user)");
            text = sAddress.Replace(text, "(address)");
            text = sSteam.Replace(text, "(Steam number)");
            return sMail.Replace(text, "(mail)");
        }

        public static string Make(string head, string now, string before)
        {
            var text = new StringBuilder();
            text.AppendLine(head).AppendLine();
            foreach (var file in new[] { now, before })
            {
                text.AppendLine(file == now ? "==== This time" : "==== The time before");
                try
                {
                    var lines = Pick(Tail(file));
                    if (lines.Length == 0) text.AppendLine("(nothing)");
                    var size = 0;
                    var from = lines.Length;
                    while (from > 0 && size + lines[from - 1].Length < MaxText / 2 - 5000) size += lines[--from].Length + 2;
                    if (from > 0) text.AppendLine("(" + from + " older lines left out)");
                    for (var i = from; i < lines.Length; i++) text.AppendLine(lines[i]);
                }
                catch (Exception e) { text.AppendLine("(couldn't read it: " + e.Message + ")"); }
                text.AppendLine();
            }
            return Clean(text.ToString());
        }

        // ---- What the player typed about it

        public const int MostWords = 300;
        const string Said = "What happened: ";

        // At the top, on one line.
        public static string With(string words, string text) { return Said + words + "\r\n\r\n" + text; }

        // What is there, or "".
        public static string Words(string text)
        {
            if (!text.StartsWith(Said, StringComparison.Ordinal)) return "";
            var end = text.IndexOfAny(new[] { '\r', '\n' });
            return Wire.Text(text.Substring(Said.Length, (end < 0 ? text.Length : end) - Said.Length), MostWords);
        }

        // ---- Sending one

        public static byte[] Pack(string text)
        {
            if (text.Length > MaxText) text = text.Substring(text.Length - MaxText);
            using (var memory = new MemoryStream())
            {
                using (var zip = new GZipStream(memory, CompressionMode.Compress, true))
                {
                    var bytes = Encoding.UTF8.GetBytes(text);
                    zip.Write(bytes, 0, bytes.Length);
                }
                // Only text that hardly compresses gets this far.
                return memory.Length < Wire.MaxFrame - 1024 ? memory.ToArray() : Pack(text.Substring(text.Length / 2));
            }
        }

        public static string Unpack(byte[] body)
        {
            try
            {
                using (var zip = new GZipStream(new MemoryStream(body), CompressionMode.Decompress))
                using (var memory = new MemoryStream())
                {
                    var part = new byte[65536];
                    for (int n; (n = zip.Read(part, 0, part.Length)) > 0; )
                    {
                        if (memory.Length + n > MaxBytes) throw new InvalidDataException("Report too large");
                        memory.Write(part, 0, n);
                    }
                    if (memory.Length == 0) throw new InvalidDataException("Empty report");
                    // Plain text only, whatever was sent.
                    return new string(Encoding.UTF8.GetString(memory.ToArray()).Where(c => c == '\n' || c == '\r' || c == '\t' || !char.IsControl(c)).ToArray());
                }
            }
            catch (InvalidDataException) { throw; }
            catch (Exception e) { throw new InvalidDataException("Bad report: " + e.Message); }
        }

        // ---- Keeping them

        const int MaxFiles = 60;

        // A name another player chose can't decide where the file goes.
        public static string FileName(DateTime when, string player)
        {
            var safe = new string((player ?? "").Select(c => (c < 128 && char.IsLetterOrDigit(c)) || c == '-' || c == '_' ? c : '_').Take(24).ToArray());
            return when.ToString("yyyy-MM-dd_HH-mm-ss") + "_" + (safe.Trim('_') == "" ? "player" : safe) + ".txt";
        }

        public static void Write(string file, string text) { File.WriteAllText(file, text, new UTF8Encoding(true)); }

        public static string Save(string folder, DateTime when, string player, string text)
        {
            Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, FileName(when, player));
            for (var i = 2; File.Exists(file); i++) file = Path.Combine(folder, FileName(when, player).Replace(".txt", "_" + i + ".txt"));
            Write(file, text);
            foreach (var old in Directory.GetFiles(folder, "????-??-??_??-??-??_*.txt").OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal).Skip(MaxFiles)) File.Delete(old);
            return file;
        }
    }

    // Where the game was when somebody began to type for a report. Once they are somewhere else, as when they die, leave the ship or lose the connection, it goes off with what is there so far.
    // A pause is no such change, neither its begin nor its end: the game pauses by itself when its window isn't in front, and the box can be opened from the pause menu, in the Hab as well as in a ship.
    public sealed class AskedAt
    {
        readonly string mState, mRest, mPause;
        // state: in a pause, the one that the pause is over.
        public AskedAt(string state, string rest, string pause) { mState = state; mRest = rest; mPause = pause; }
        public bool Left(string state, string rest) => rest != mRest || (state != mPause && state != mState);
    }
}
