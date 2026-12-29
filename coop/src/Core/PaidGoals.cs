// Which salvage goals of a host's ship a guest's career already has the rewards for. A guest who loads that ship again passes all of its
// marks once more, as what was salvaged before counts for the ship, and the game would pay for each of them again at the end of the shift.
// It's in the file of the kept pay, which KeptPay reads and writes. No game code here, so it can be tested on its own.
//
// A goal is paid once the career was saved with its rewards. In doubt it isn't: rather once too often than never.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ShipCoop
{
    public sealed class PaidGoals
    {
        public const int Ships = 60;                // the ones that were paid longest ago are forgotten
        public const string Begins = "goals\t";     // such a line in the file

        // Beside each goal: how many the career had met, by the game's own count, once it had this one. An older save of the career
        // has a lower count, and so has a new career that got the name of a deleted one.
        sealed class One { public string Career, Ship; public readonly SortedDictionary<int, int> Goals = new(); }
        sealed class Given { public object Profile; public string Career, Ship; public int[] Goals; public int Met; }

        readonly List<One> mAll = new();            // the one that was paid last at the end
        readonly List<Given> mGiven = new();        // in a career that wasn't saved since

        One Find(string career, string ship) => mAll.FirstOrDefault(o => o.Career == career && o.Ship == ship);

        // profile: the career as it was loaded, which is another object each time.
        public int[] Had(object profile, string career, string ship)
        {
            var given = mGiven.Where(g => ReferenceEquals(g.Profile, profile) && g.Ship == ship).SelectMany(g => g.Goals);
            return (Find(career, ship)?.Goals.Keys ?? Enumerable.Empty<int>()).Concat(given).Distinct().OrderBy(g => g).ToArray();
        }

        // The game has just given the rewards of these goals, and counts them next. met: its count before that.
        public void Give(object profile, string career, string ship, int[] goals, int met)
        {
            mGiven.RemoveAll(g => !ReferenceEquals(g.Profile, profile));   // that career was loaded again without them
            if (goals.Length > 0 && !string.IsNullOrEmpty(career) && !string.IsNullOrEmpty(ship)) mGiven.Add(new Given { Profile = profile, Career = career, Ship = ship, Goals = goals, Met = met + goals.Length });
        }

        public bool Waits(object profile) => mGiven.Any(g => ReferenceEquals(g.Profile, profile));

        // The career was saved with this count. True if there is something to write down.
        public bool Saved(object profile, int met)
        {
            var saved = mGiven.Where(g => ReferenceEquals(g.Profile, profile) && met >= g.Met).ToArray();
            foreach (var given in saved)
            {
                var one = Find(given.Career, given.Ship) ?? new One { Career = given.Career, Ship = given.Ship };
                mAll.Remove(one); mAll.Add(one);
                foreach (var goal in given.Goals) one.Goals[goal] = given.Met;
                mGiven.Remove(given);
            }
            while (mAll.Count > Ships) mAll.RemoveAt(0);
            return saved.Length > 0;
        }

        // A career was loaded that has met this many goals. What it was paid with a higher count isn't in it, and has to be forgotten now:
        // it soon meets more goals elsewhere. Says how many goals that were.
        public int Loaded(string career, int met)
        {
            var gone = 0;
            foreach (var one in mAll.Where(o => o.Career == career).ToArray())
            {
                foreach (var goal in one.Goals.Where(g => g.Value > met).Select(g => g.Key).ToArray()) { one.Goals.Remove(goal); gone++; }
                if (one.Goals.Count == 0) mAll.Remove(one);
            }
            return gone;
        }

        // ---- In the file: tabs apart, and the career's name escaped, as a player types it

        static string Text(int v) => v.ToString(CultureInfo.InvariantCulture);
        static bool Number(string text, out int v) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out v);

        public IEnumerable<string> Lines() => mAll.Select(o => Begins + string.Join("\t", new[] { o.Ship, string.Join(" ", o.Goals.Select(g => Text(g.Key) + ":" + Text(g.Value)).ToArray()), Uri.EscapeDataString(KeptPay.Clean(o.Career)), "." }));

        // False when it makes no sense: then those goals count as not paid.
        public bool Read(string line)
        {
            var w = line.Split('\t');
            if (w.Length != 5 || w[4] != "." || w[1] == "" || w[2] == "" || w[3] == "") return false;
            var one = new One { Ship = w[1], Career = Uri.UnescapeDataString(w[3]) };
            foreach (var goal in w[2].Split(' '))
            {
                var parts = goal.Split(':');
                if (parts.Length != 2 || !Number(parts[0], out var which) || !Number(parts[1], out var met) || one.Goals.ContainsKey(which)) return false;
                one.Goals[which] = met;
            }
            if (Find(one.Career, one.Ship) != null) return false;
            mAll.Add(one);
            return true;
        }
    }
}
