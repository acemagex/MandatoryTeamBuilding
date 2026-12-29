// What a player's file knows about the story of their careers, beside the game's saves: whether the steps that a career missed in other
// players' ships come back, and which steps were played with a friend. Nothing of it goes into the save itself. No game code here, so it
// can be tested on its own.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ShipCoop
{
    // A step of the story that was over on the host's PC while this player was in the crew.
    public sealed class StoryDone
    {
        public string Date = "", With = "";   // 2026-12-27, and the host's name
        public int Failed;                    // the goals of Industrial Action that failed
    }

    public sealed class StoryNotes
    {
        public const string FileName = "Ship Co-op story.txt";
        const string First = "Ship Co-op: the story of your careers. back: whether the steps that a career missed in other players' ships come back. done: a step that it can skip, as you played it with a friend.",
            Answer = "back", Played = "done";

        readonly string mFile;
        readonly List<string> mOther = new();                 // lines that a later version made, or that make no sense. They stay in the file
        readonly SortedDictionary<string, bool> mBack = new(StringComparer.Ordinal);
        readonly SortedDictionary<string, Dictionary<string, StoryDone>> mDone = new(StringComparer.Ordinal);   // by career, then by the step's name (StoryStep.Note)
        static readonly Dictionary<string, StoryDone> sNone = new();

        public StoryNotes(string file)
        {
            mFile = file;
            // Without the file but with a half-made one, the game was stopped just as they were swapped.
            var from = File.Exists(file) ? file : File.Exists(file + ".tmp") ? file + ".tmp" : null;
            if (from == null) return;
            foreach (var line in File.ReadAllLines(from, Encoding.UTF8).Skip(1))
            {
                var w = line.Split('\t');
                if (w.Length == 4 && w[0] == Answer && w[1] != "" && (w[2] == "yes" || w[2] == "no") && w[3] == ".") mBack[Uri.UnescapeDataString(w[1])] = w[2] == "yes";
                else if (w.Length == 7 && w[0] == Played && w[1] != "" && StoryBook.Steps.Any(s => s.CanSkip && s.Note == w[2]) && int.TryParse(w[5], out var failed) && failed >= 0 && failed <= StoryBook.Goals && w[6] == ".")
                    Of(Uri.UnescapeDataString(w[1]))[w[2]] = new StoryDone { Date = w[3], With = Uri.UnescapeDataString(w[4]), Failed = failed };
                else if (line.Trim() != "") mOther.Add(line);
            }
        }

        // Whether the missed steps of a career come back. Null: nobody has been asked yet.
        public bool? Back(string career) => mBack.TryGetValue(career, out var yes) ? yes : null;

        public void Say(string career, bool yes) { if (!string.IsNullOrEmpty(career)) mBack[career] = yes; }

        // There is a new career with that name, so it is asked for itself. False: nothing was said about the old one.
        public bool Unsay(string career) => mBack.Remove(career);

        // The steps that a career can skip, by their names. Not to be changed from outside.
        public Dictionary<string, StoryDone> Done(string career) => mDone.TryGetValue(career, out var all) ? all : sNone;

        // False: it is noted already, and the first time counts.
        public bool Add(string career, StoryStep step, StoryDone done)
        {
            if (string.IsNullOrEmpty(career) || !step.CanSkip || Of(career).ContainsKey(step.Note)) return false;
            Of(career)[step.Note] = done;
            return true;
        }

        // The player wants to play it after all.
        public void Forget(string career, StoryStep step) { if (mDone.TryGetValue(career, out var all)) all.Remove(step.Note); }

        Dictionary<string, StoryDone> Of(string career) { if (!mDone.TryGetValue(career, out var all)) mDone[career] = all = new Dictionary<string, StoryDone>(); return all; }

        // Never half a file. Names can hold anything a player types, so they are escaped.
        public void Save()
        {
            var folder = Path.GetDirectoryName(mFile);
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            var half = mFile + ".tmp";
            var lines = new List<string> { First };
            foreach (var back in mBack) lines.Add(string.Join("\t", new[] { Answer, Uri.EscapeDataString(back.Key), back.Value ? "yes" : "no", "." }));
            foreach (var career in mDone)
                foreach (var one in career.Value) lines.Add(string.Join("\t", new[] { Played, Uri.EscapeDataString(career.Key), one.Key, one.Value.Date, Uri.EscapeDataString(one.Value.With), one.Value.Failed.ToString(), "." }));
            File.WriteAllLines(half, lines.Concat(mOther).ToArray(), new UTF8Encoding(false));
            if (File.Exists(mFile)) File.Replace(half, mFile, null); else File.Move(half, mFile);
        }
    }
}
