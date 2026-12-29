// All numbers that can be tuned while playing, and turning them. No game code here.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace ShipCoop
{
    // Ours. Each part of the mod declares its own in a file beside this one (Dials.Ship.cs, Dials.Damage.cs), so that nobody meets in one place:
    //
    //     public static partial class Dials
    //     {
    //         public static class Grapple
    //         {
    //             public static readonly Dial Slack = Dial.Rule("Line goes slack at", 2.5f, 1, 10, "m", "Closer than this, the line doesn't pull.");
    //         }
    //         public static partial class Pairs   // those that only fit together
    //         {
    //             public static readonly DialPair Slack = new DialPair("The line would tear before it pulls.", () => Grapple.Slack < Grapple.Longest, Grapple.Slack, Grapple.Longest);
    //         }
    //     }
    //
    // Where it is used: "using static ShipCoop.Dials.Grapple;", and Slack is read like the constant it was. Whatever was made with a value
    // (a joint, a voice) keeps Dials.Number from then, and is set up again when that has changed.
    public static partial class Dials
    {
        // Worked out when it is asked for, and not in a static part of ours: whoever touches Dials.Grapple first would then have us look into
        // a Grapple that is only half there. And once, as the connection's threads read messages with it.
        static readonly Lazy<DialList> sList = new Lazy<DialList>(() => new DialList(typeof(Dials)));
        public static DialList List => sList.Value;
        public static int Number => List.Number;
    }

    // A line of a saved set that doesn't count here. It is kept word for word, as the next version may know it again.
    public sealed class LeftLine
    {
        public readonly string Line, Why;
        public readonly Dial Of;            // null: nobody here knows it

        public LeftLine(string line, string why, Dial of) { Line = line; Why = why; Of = of; }
    }

    public sealed class DialList
    {
        const string First = "ShipCoop values";
        const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        public readonly Dial[] All;                             // sorted by key, so the same order on every PC
        public readonly Dial[] Written;                         // as they stand in the source: so they are shown
        public readonly Dial[] Crew;                            // the crew's rules among them
        public readonly DialPair[] Pairs;
        public readonly uint Print;                             // of all keys, limits and usual values: whether somebody else has the same list
        public int Number { get; private set; }                 // goes up with every change
        public IReadOnlyList<LeftLine> Left => mLeft;

        readonly Dictionary<string, Dial> mByKey = new Dictionary<string, Dial>(StringComparer.Ordinal);
        readonly Dictionary<string, Dial> mByOldKey = new Dictionary<string, Dial>(StringComparer.Ordinal);
        readonly List<LeftLine> mLeft = new List<LeftLine>();

        // from: a class with classes in it that have the dials, as Dials is.
        public DialList(Type from)
        {
            var pairs = new List<DialPair>(); var written = new List<Dial>();
            foreach (var group in from.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                foreach (var field in group.GetFields(Any))
                {
                    if (field.FieldType != typeof(Dial) && field.FieldType != typeof(DialPair)) continue;
                    var key = Small(group.Name) + "." + Small(field.Name);
                    var value = field.GetValue(null) ?? throw new InvalidOperationException(key + " is empty");
                    if (value is DialPair pair) { pairs.Add(pair); continue; }
                    var dial = (Dial)value;
                    if (dial.Key != null && dial.Key != key) throw new InvalidOperationException(key + " is " + dial.Key + " again");
                    dial.Key = key;
                    dial.Group = Regex.Replace(group.Name, "(?<=.)[A-Z]", m => " " + char.ToLowerInvariant(m.Value[0]));
                    mByKey.Add(key, dial);
                    written.Add(dial);
                    foreach (var old in dial.Before) mByOldKey.Add(old, dial);
                }
            All = mByKey.Values.OrderBy(d => d.Key, StringComparer.Ordinal).ToArray();
            Pairs = pairs.ToArray();
            Written = written.ToArray();
            Crew = written.Where(d => d.Sort == Sort.Crew).ToArray();
            Print = 2166136261;
            foreach (var dial in All)
                foreach (var letter in dial.Key + " " + Dial.Text(dial.Usual) + " " + Dial.Text(dial.Least) + " " + Dial.Text(dial.Most) + "\n") Print = unchecked((Print ^ letter) * 16777619);
        }

        // Without the PC's language: in Turkish, a small I is another letter.
        static string Small(string name) => char.ToLowerInvariant(name[0]) + name.Substring(1);

        public Dial Find(string key)
        {
            Dial dial;
            return mByKey.TryGetValue(key, out dial) || mByOldKey.TryGetValue(key, out dial) ? dial : null;
        }

        // Which of them don't fit together now, as a sentence. Null when all do.
        public string Wrong() => Broken()?.Why;
        DialPair Broken() => Pairs.FirstOrDefault(p => !p.Holds());

        // ---- Turning them

        // Null when it is done, or a sentence that says why not. Then nothing has changed.
        public string Turn(Dial dial, float value)
        {
            if (Following) return "Only the host can change this.";
            value = (float)Math.Round(value, 4);                // ten times 0.1 is 1, and not 1.0000001
            if (!dial.Fits(value)) return dial.Name + " goes from " + dial.Show(dial.Least) + " to " + dial.Show(dial.Most) + ".";
            var was = dial.Now;
            dial.Now = value;
            var wrong = Wrong();
            if (wrong != null) { dial.Now = was; return wrong; }
            dial.Own = value;
            dial.Then = dial.Usual;
            mLeft.RemoveAll(l => l.Of == dial);
            Number++;
            return null;
        }

        // The crew's rules stay: they are what friends have agreed on, and nothing that somebody tries.
        public void Reset() { WithOwn(AllUsual); }

        void AllUsual()
        {
            foreach (var dial in All.Where(d => d.Sort != Sort.Crew)) SetUsual(dial);
            mLeft.Clear();
            Number++;
        }

        // Some of them, or none and a sentence that says why. Together, as one alone may not go with the others.
        public string Reset(Dial[] some)
        {
            if (Following) return "Only the host can change this.";
            var was = some.Select(d => d.Now).ToArray();
            foreach (var dial in some) dial.Now = dial.Usual;
            var wrong = Wrong();
            if (wrong != null) { for (var i = 0; i < some.Length; i++) some[i].Now = was[i]; return wrong; }
            foreach (var dial in some) SetUsual(dial);
            mLeft.RemoveAll(l => l.Of != null && some.Contains(l.Of));
            Number++;
            return null;
        }

        static void SetUsual(Dial dial) { dial.Now = dial.Own = dial.Then = dial.Usual; }

        // Does something to one's own values. A host's that count here meanwhile are the same afterwards.
        void WithOwn(Action what)
        {
            var theirs = Following ? All.Select(d => d.Now).ToArray() : null;
            if (theirs == null) { what(); return; }
            foreach (var dial in All) dial.Now = dial.Own;
            try { what(); }
            finally { for (var i = 0; i < All.Length; i++) All[i].Now = theirs[i]; }
        }

        // How many aren't as usual, without the crew's rules: those are a choice, and nothing that somebody tries.
        public int Tuned
        {
            get
            {
                if (mTunedAt != Number) { mTuned = All.Count(d => d.Sort != Sort.Crew && d.Changed); mTunedAt = Number; }
                return mTuned;
            }
        }
        int mTuned, mTunedAt = -1;
        public int OwnTuned => All.Count(d => d.Sort != Sort.Crew && d.Own != d.Usual);
        public static string Many(int count) => count + (count == 1 ? " changed value" : " changed values");

        // ---- The host's, for whoever plays with them. One's own stay in Own meanwhile

        public bool Following => mConnected && !mApart;         // connected to a host whose values count here
        bool mConnected, mApart;                                // apart: in a ship of one's own meanwhile
        Dictionary<Dial, float> mHeard;                         // what the host said last, who may have gone since. Null: these are one's own

        public DialSet Set()
        {
            var places = Enumerable.Range(0, All.Length).Where(i => All[i].Changed).ToArray();
            return new DialSet { Places = places, Values = places.Select(i => All[i].Now).ToArray() };
        }

        // What it changed of the crew's rules, in words for the player. Nothing for the first set: that isn't a change.
        public string[] Take(DialSet set)
        {
            var was = All.ToDictionary(d => d, d => d.Now);
            foreach (var dial in All) dial.Now = dial.Usual;
            for (var i = 0; i < set.Places.Length; i++) All[set.Places[i]].Now = set.Values[i];
            var wrong = Wrong();
            if (wrong != null) { foreach (var dial in All) dial.Now = was[dial]; throw new InvalidDataException(wrong); }
            var said = mHeard != null ? Crew.Where(d => d.Now != mHeard[d]).Select(d => Small(d.Name) + " " + d.Show(d.Now)).ToArray() : new string[0];
            mHeard = All.ToDictionary(d => d, d => d.Now);
            if (mApart) foreach (var dial in All) dial.Now = was[dial];
            mConnected = true;
            Number++;
            return said;
        }

        public bool Heard => mHeard != null;                    // a host has said theirs, and nobody has gone back to their own since

        // Not connected any more. In the host's ship theirs go on counting, but one's own can be turned again.
        public void Free() { mConnected = false; }

        // Still connected, but in a ship of one's own, which nobody else sees: there one's own count. And back again.
        public void Apart(bool apart)
        {
            if (apart == mApart) return;
            mApart = apart;
            if (mHeard == null) return;                         // the host hasn't said any yet
            if (apart) TakeOwn(); else foreach (var dial in All) dial.Now = mHeard[dial];
            Number++;
        }

        // Hosting, or in a ship of one's own.
        public void Mine()
        {
            mConnected = mApart = false; mHeard = null;
            if (All.All(d => d.Now == d.Own)) return;
            TakeOwn();
            Number++;
        }

        void TakeOwn()
        {
            foreach (var dial in All) dial.Now = dial.Own;
            // One that was turned while a host's still counted may not go with one's own others. All of them hold as usual, so this ends.
            for (var broken = Broken(); broken != null; broken = Broken()) foreach (var dial in broken.Of) SetUsual(dial);
        }

        // For tests in the game: it counts on this PC, also for a guest, and is neither kept nor refused.
        internal void Pretend(Dial dial, float value) { dial.Now = value; Number++; }

        // ---- What isn't as usual, for the log, a report and a recording

        public string Values()
        {
            var changed = All.Where(d => d.Changed).ToArray();
            if (changed.Length == 0) return "Values: all as usual";
            return "Values: " + changed.Length + (changed.Length == 1 ? " isn't" : " aren't") + " as usual: " + string.Join(", ", changed.Select(d => d.Key + " " + Plain(d, d.Now) + " (" + Plain(d, d.Usual) + ")"));
        }

        public string Short() => string.Join(";", All.Where(d => d.Changed).Select(d => d.Key + "=" + d));
        static string Plain(Dial dial, float value) => dial.OnOff ? dial.Show(value) : Dial.Text(value);

        // ---- As text: the file that keeps them, sets with a name, and the clipboard

        // about: which version, and when. Only what isn't as usual, without the crew's rules, and the lines that don't count here.
        public string Text(string about)
        {
            var text = new StringBuilder(First).Append(", ").Append(about).Append("\r\n");
            foreach (var dial in All.Where(d => d.Sort != Sort.Crew && d.Own != d.Usual))
                text.Append(dial.Key).Append(" = ").Append(dial.Show(dial.Own)).Append(", usual ").Append(Dial.Text(dial.Then)).Append("\r\n");
            foreach (var line in mLeft) text.Append(line.Line).Append("\r\n");
            return text.ToString();
        }

        // The usual value stands at the end so that a line that was cut off is noticed: 1.25 without its end is a good 1.
        static readonly Regex sValue = new Regex(@"^([-+]?[0-9]+(?:\.[0-9]+)?(?:[eE][-+]?[0-9]+)?)([^,=]*), usual ([-+]?[0-9]+(?:\.[0-9]+)?(?:[eE][-+]?[0-9]+)?)$");

        // Everything as usual, and then what the text has. It may be of another version: what doesn't count here is in Left, with the reason.
        // False when it isn't a set at all. Then nothing has changed.
        public bool Load(string text)
        {
            if (!Is(text)) return false;
            WithOwn(() => Read(Lines(text)));
            return true;
        }

        static string[] Lines(string text) => (text ?? "").Split('\n').Select(l => l.Trim()).Where(l => l != "").ToArray();
        public bool Is(string text) => (Lines(text).FirstOrDefault() ?? "").StartsWith(First, StringComparison.Ordinal);

        void Read(string[] lines)
        {
            AllUsual();
            var counts = new Dictionary<Dial, string>();
            // A PC that goes back and forth between two versions has both names in its file. Today's comes first, wherever it stands.
            foreach (var line in lines.Skip(1).OrderBy(l => mByKey.ContainsKey(KeyIn(l)) ? 0 : 1))
            {
                var dial = Find(KeyIn(line));
                var why = dial == null ? "Not known here: it is from another version." : counts.ContainsKey(dial) ? "It stands there twice." : Take(dial, line);
                if (why != null) mLeft.Add(new LeftLine(line, why, dial));
                else counts.Add(dial, line);
            }
            // Each fits by itself, but not together with a usual value that has moved since. All of them hold as usual, so this ends.
            for (var broken = Broken(); broken != null; broken = Broken())
            {
                var back = broken.Of.Where(d => d.Changed && counts.ContainsKey(d)).ToArray();
                if (back.Length == 0) break;
                foreach (var dial in back) { SetUsual(dial); mLeft.Add(new LeftLine(counts[dial], broken.Why, dial)); counts.Remove(dial); }
            }
        }

        static string KeyIn(string line) { var end = line.IndexOf('='); return end < 0 ? line : line.Substring(0, end).TrimEnd(); }

        // Null when it counts, or why it doesn't.
        static string Take(Dial dial, string line)
        {
            if (dial.Sort == Sort.Crew) return "A rule of the crew: it stands under Settings.";
            var found = sValue.Match(line.Substring(line.IndexOf('=') + 1).Trim());
            float value, then;
            if (!found.Success || !Read(found.Groups[1].Value, out value) || !Read(found.Groups[3].Value, out then)) return "The line isn't whole.";
            var unit = found.Groups[2].Value.Trim();
            if (unit != dial.Unit) return "It was measured in " + Named(unit) + ", and is in " + Named(dial.Unit) + " now.";
            // Usual, and not the nearest limit: nobody has chosen that.
            if (!dial.Fits(value)) return dial.Show(value) + " doesn't fit any more: " + Dial.Text(dial.Least) + " to " + Dial.Text(dial.Most) + ".";
            dial.Now = dial.Own = value;
            dial.Then = then;
            return null;
        }

        static string Named(string unit) => unit == "" ? "a plain number" : unit;
        static bool Read(string text, out float value) => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
