// What the "Values" tab of F8 shows: the groups, the values on this page, and what it says about one of them. No game code here.
using System;
using System.Linq;

namespace ShipCoop
{
    public sealed class DialGroup
    {
        public readonly string Name;
        public readonly Dial[] All;
        public DialGroup(string name, Dial[] all) { Name = name; All = all; }
        public int Changed => All.Count(d => d.Changed);
    }

    public enum DialView { Values, Sets, Left }                 // Left: what a file of an earlier version has, and doesn't count here

    public sealed class DialPage
    {
        public const string CrewRules = "Crew rules";
        readonly DialList mList;
        public readonly int Rows;                               // on one page
        public readonly DialGroup[] Groups;                     // the crew's rules, and then by name

        public DialView View { get; private set; }
        public DialGroup Group { get; private set; }
        public string Search { get; private set; } = "";
        public bool OnlyChanged { get; private set; }
        public Dial Chosen { get; private set; }                // the one that the buttons and the keys are for
        public string Refused { get; private set; } = "";       // why the last change didn't count, or what a button has done
        int mPage;

        public DialPage(DialList list, int rows)
        {
            mList = list; Rows = rows;
            var groups = list.Written.Where(d => d.Sort != Sort.Crew).GroupBy(d => d.Group).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => new DialGroup(g.Key, g.ToArray()));
            Groups = (list.Crew.Length == 0 ? new DialGroup[0] : new[] { new DialGroup(CrewRules, list.Crew) }).Concat(groups).ToArray();
            Group = Groups.FirstOrDefault();
        }

        // ---- Which ones

        public bool Everywhere => OnlyChanged || Search.Trim() != "";   // from all groups, so each row says which one it is of

        // The crew's rules aren't among the changed ones: they don't count as such, and would make four of the "3 changed values".
        public Dial[] Found
        {
            get
            {
                if (!Everywhere) return Group == null ? new Dial[0] : Group.All;
                var words = Search.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                return Groups.SelectMany(g => g.All).Where(d => (!OnlyChanged || (d.Changed && d.Sort != Sort.Crew)) && words.All(w => Has(d, w))).ToArray();
            }
        }

        static bool Has(Dial dial, string word) => new[] { dial.Name, dial.Key, dial.About, dial.Sort == Sort.Crew ? CrewRules : dial.Group }.Any(t => t.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);

        public int Pages => Math.Max(1, (Found.Length + Rows - 1) / Rows);
        public int Page => Math.Min(mPage, Pages - 1);          // there can be fewer than a moment ago
        public Dial[] Shown => Found.Skip(Page * Rows).Take(Rows).ToArray();

        public void Open(DialGroup group) { Group = group; Search = ""; OnlyChanged = false; First(DialView.Values); }
        public void Look(string search) { Search = search ?? ""; First(DialView.Values); }
        public void Only(bool changed) { OnlyChanged = changed; First(DialView.Values); }
        public void Open(DialView view) { First(view); }
        void First(DialView view) { View = view; mPage = 0; Refused = ""; }
        public void Turn(int pages) { mPage = Math.Max(0, Math.Min(Pages - 1, Page + pages)); }
        public void Choose(Dial dial) { Chosen = dial; Refused = ""; }

        // The one above or below, also on the next page.
        public void Move(int by)
        {
            var found = Found;
            if (found.Length == 0) return;
            var at = Array.IndexOf(found, Chosen);
            at = at < 0 ? Page * Rows : Math.Max(0, Math.Min(found.Length - 1, at + by));
            Choose(found[at]);
            mPage = at / Rows;
        }

        // ---- Changing: what comes back is the value to ask for, or null

        public float? Step(Dial dial, int steps)
        {
            var to = (float)Math.Round(Math.Max(dial.Least, Math.Min(dial.Most, dial.Now + steps * dial.Step)), 4);
            return to == dial.Now ? (float?)null : to;
        }

        public float? Typed(Dial dial, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            if (dial.Typed(text, out var value)) return value;
            Refused = "\"" + text.Trim() + "\" isn't a number.";
            return null;
        }

        public void Answer(string refused) { Refused = refused ?? ""; }

        // ---- What it says

        public static string Usual(Dial dial) => dial.Changed ? "usual " + dial.Show(dial.Usual) : "";

        public static string Facts(Dial dial) =>
            (dial.OnOff ? "On or off, usually " + dial.Show(dial.Usual) : Dial.Text(dial.Least) + " to " + dial.Show(dial.Most) + ", usual " + Dial.Text(dial.Usual))
            + (dial.Changed && dial.Now == dial.Own && dial.Then != dial.Usual ? " (it was " + Dial.Text(dial.Then) + " when this was chosen)" : "")
            + ".   " + (dial.Sort == Sort.Look ? "Only what is seen and heard" : dial.Sort == Sort.Crew ? "A rule of the crew" : "A rule of the game")
            + ".   " + (dial.Counts == Counts.AtOnce ? "Counts at once" : dial.Counts == Counts.NextTime ? "Counts for the next one" : "Counts from the next ship on") + ".   " + dial.Key;

        public string Whose(bool hosting)
        {
            if (!mList.Following) return hosting ? "Changes reach the others at once." : "They count when you host, and when you play alone.";
            var own = mList.OwnTuned;
            return "Set by the host. Shown as they are now." + (own == 0 ? "" : " Your own " + DialList.Many(own) + (own == 1 ? " waits" : " wait") + " until you host.");
        }

        // Everything that the tab shows, so that it is built again only when something has changed.
        public string State => mList.Number + "|" + View + "|" + Group?.Name + "|" + Search + "|" + OnlyChanged + "|" + Page + "|" + Chosen?.Key + "|" + Refused + "|" + mList.Following;
    }
}
