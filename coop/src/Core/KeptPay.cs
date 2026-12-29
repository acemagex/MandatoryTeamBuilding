// What a guest has earned in shifts that they may never finish: they quit, the game crashed, or the connection or the host was lost.
// The game only pays at the end of a shift, so without this they would get nothing. A small text file outlives the game.
// No game code here, so it can be tested on its own. When it is noted and paid is in Keeping.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ShipCoop
{
    // One career's part in one shift of a host's.
    public sealed class Kept
    {
        public string Career = "", Name = "";   // Name: as the host's ledger has this player, whose share it is
        public int Visit, Number;               // which ship, and which shift on it
        public double Earned;                   // the most the host said
        public double Alone;                    // what they salvaged by themselves since the host was lost, and wasn't paid yet
        public double Paid;                     // how much of Earned has gone into the career, and was saved with it
        public double Owed { get { return Math.Max(0, Math.Ceiling(Earned) + Math.Ceiling(Alone) - Paid); } }

        public bool Is(string career, int visit, int number, string name) { return Visit == visit && Number == number && Career == career && Name == name; }
    }

    // A payment on its way into the career. It only counts once the career was saved with it. The amounts are as they were
    // when it was made, as more may be earned before the career is saved.
    public sealed class Bill
    {
        public Kept For;
        public double Earned, Alone;
        public double Adds;                     // what this payment puts into the career
        public double Total;                    // with earlier payments for the same shift that weren't saved yet either
    }

    // The shift a guest works in, or on whose end screen they are. What the game pays at the end goes against what was kept for this one,
    // so it has to be forgotten once they are somewhere else: also when pay itself is off, as nobody says then that another shift began.
    public sealed class ShiftNow
    {
        string mCareer, mName;
        int mVisit, mNumber = -1;               // -1: none
        int mOwn;                               // the ship in which their latest shift began without the host, or 0

        // A shift starts from the Hab, so the one before is over. own: no host starts this one.
        public void Begin(int visit, bool own) { mOwn = own ? visit : 0; if (own) mNumber = -1; }

        // Whether they are in a shift of their own there, or on its end screen: none of the host's numbers are about that one, however late they
        // come. Until it becomes part of a shift of the host's (Hear). Without this, the shift before was paid a second time with it.
        public bool Own(int visit) { return mOwn != 0 && mOwn == visit && mNumber < 0; }

        public int Number(int visit) { return mNumber >= 0 && mVisit == visit ? mNumber : -1; }
        public Kept In(KeptPay pay) { return mNumber < 0 ? null : pay.Find(mCareer, mVisit, mNumber, mName); }

        // The host's news. ending: this player's own shift is about to end with the host's. byHost: the host's game counts this player's shift.
        // False when the host is ahead, but this player still has to end the one before, and when this PC goes its own way, as after an error in
        // sharing: then only the shift they are still in is noted. They may be in a second one by then, and the host still in the first.
        public bool Hear(string career, string name, int visit, int number, bool ending, bool byHost)
        {
            if (mNumber >= 0 && mVisit == visit && mNumber == number) return true;
            if (!byHost || (ending && mNumber >= 0 && mVisit == visit)) return false;
            mCareer = career; mName = name; mVisit = visit; mNumber = number; mOwn = 0;
            return true;
        }

        // Every frame. home: in the Hab or the main menu. ship: the one that has loaded, or 0. Only once they are really somewhere else:
        // the ship may already count as nobody's while they still work in it. True when the shift is over with that.
        public bool Leave(bool home, int ship)
        {
            if (mNumber < 0 || !(home || (ship != 0 && ship != mVisit))) return false;
            mNumber = -1;
            return true;
        }

        public bool Earn(KeptPay pay, double earned) { return mNumber >= 0 && pay.Earn(mCareer, mVisit, mNumber, mName, earned); }
        public bool Alone(KeptPay pay, double all) { return mNumber >= 0 && pay.Alone(mCareer, mVisit, mNumber, mName, all); }

        // What this player is paid at the end. Null: what the game says, as nothing was kept that it could go against.
        public Bill Finish(KeptPay pay, string career, double normal, bool byHost, Func<Kept, Bill> unsaved)
        {
            if (mNumber < 0 || career != mCareer) return null;
            var one = In(pay);
            return pay.Finish(mCareer, mVisit, mNumber, mName, normal, byHost, one == null ? null : unsaved(one));
        }
    }

    public sealed class KeptPay
    {
        const string First = "Ship Co-op: pay from shifts that weren't finished. It goes into the career the next time it is opened in the Hab. And the salvage goals of hosts' ships that a career has the rewards for.";
        public const int Settled = 30;          // shifts with nothing owed that are remembered, so that finishing one later doesn't pay it again
        readonly string mFile;
        readonly List<Kept> mAll = new List<Kept>();   // oldest first
        public readonly PaidGoals Goals = new PaidGoals();
        public int Ignored { get; private set; }       // lines that made no sense

        public KeptPay(string file)
        {
            mFile = file;
            // Without the file but with a half-made one, the game was stopped just as they were swapped.
            var from = File.Exists(file) ? file : File.Exists(file + ".tmp") ? file + ".tmp" : null;
            if (from == null) return;
            foreach (var line in File.ReadAllLines(from, Encoding.UTF8).Skip(1))
            {
                if (line.Trim() == "") continue;
                if (line.StartsWith(PaidGoals.Begins, StringComparison.Ordinal)) { if (!Goals.Read(line)) Ignored++; continue; }
                var one = Read(line);
                if (one == null || Find(one.Career, one.Visit, one.Number, one.Name) != null) Ignored++; else mAll.Add(one);
            }
        }

        public IEnumerable<Kept> All { get { return mAll; } }
        public Kept Find(string career, int visit, int number, string name) { return mAll.FirstOrDefault(k => k.Is(career, visit, number, name)); }
        public Kept[] Owed(string career) { return mAll.Where(k => k.Career == career && k.Owed >= 1).ToArray(); }

        Kept Make(string career, int visit, int number, string name)
        {
            var one = Find(career, visit, number, name);
            if (one == null) mAll.Add(one = new Kept { Career = career, Visit = visit, Number = number, Name = name });
            return one;
        }

        // What this player's other careers have of the same share. For the host it is one player, who comes back and carries on, whichever career
        // they have open by then. So a career only gets what comes on top of what the others have.
        public double Elsewhere(string career, int visit, int number, string name) { return mAll.Where(k => k.Visit == visit && k.Number == number && k.Name == name && k.Career != career).Sum(k => k.Earned); }

        // The host's latest word on what this player has earned. True if it changed by enough to write it down.
        public bool Earn(string career, int visit, int number, string name, double earned)
        {
            if (string.IsNullOrEmpty(career) || !Money(earned)) return false;
            earned -= Elsewhere(career, visit, number, name);
            if (earned <= 0) return false;
            var one = Make(career, visit, number, name);
            var before = Math.Ceiling(one.Earned);
            one.Earned = Math.Max(one.Earned, earned);   // never less: a share only grows
            return Math.Ceiling(one.Earned) > before;
        }

        // Working on without the host. all: what this player would get now, with what the host said. True if it changed by enough to write it down.
        public bool Alone(string career, int visit, int number, string name, double all)
        {
            if (string.IsNullOrEmpty(career) || !Money(all)) return false;
            all -= Elsewhere(career, visit, number, name);
            var one = Find(career, visit, number, name);
            if (all - (one == null ? 0 : one.Earned + one.Alone) < 1) return false;
            if (one == null) one = Make(career, visit, number, name);
            one.Alone = all - one.Earned;
            return true;
        }

        // Following the host again in this ship. Their ship still has the parts that this player salvaged by themselves, in this shift or in an
        // earlier one, so the pay for those is off, whichever career they were in. Not what is in the career already. there: it is, but it wasn't
        // saved yet. True if something is off.
        public bool Undo(int visit, Func<Kept, bool> there)
        {
            var off = mAll.Where(k => k.Visit == visit && k.Alone > 0 && !there(k)).ToArray();
            foreach (var one in off) one.Alone = 0;
            return off.Length > 0;
        }

        // A career was made just now, so what is kept under its name is that of a deleted one. True if there was something.
        public bool Forget(string career) { return mAll.RemoveAll(k => k.Career == career) > 0; }

        // The shift is over for this player, and the game is about to pay them. normal: what they get without anything kept.
        // They get what is owed, or the normal pay if that is more, less what they already had. Null if there is nothing to pay or note.
        public Bill Finish(string career, int visit, int number, string name, double normal, bool byHost, Bill before)
        {
            if (string.IsNullOrEmpty(career) || !Money(normal)) return null;
            if (byHost) Earn(career, visit, number, name, normal);
            var others = Elsewhere(career, visit, number, name);
            var one = Find(career, visit, number, name);
            if (one == null) { if (normal <= 0) return null; one = Make(career, visit, number, name); }   // also when the others have all of it: then this one is paid nothing
            // More than the host said was salvaged alone, so that what the host says later isn't taken for paid.
            one.Alone = Math.Max(one.Alone, Math.Ceiling(normal - others) - Math.Ceiling(one.Earned));
            return Charge(one, before);
        }

        // A payment of everything that is owed. before: one for the same shift that is in the career, but not saved yet.
        public static Bill Charge(Kept one, Bill before)
        {
            var had = before == null ? 0 : before.Total;
            var adds = Math.Max(0, one.Owed - had);
            return new Bill { For = one, Earned = Math.Ceiling(one.Earned), Alone = Math.Ceiling(one.Alone), Adds = adds, Total = had + adds };
        }

        // The career was saved with it.
        public static void Settle(Bill bill)
        {
            bill.For.Paid = Math.Max(bill.For.Paid, bill.Earned);
            bill.For.Alone = Math.Max(0, bill.For.Alone - bill.Alone);
        }

        // Never half a file.
        public void Save()
        {
            var spare = mAll.Count(k => k.Owed < 1) - Settled;
            for (var i = 0; i < mAll.Count && spare > 0; ) if (mAll[i].Owed < 1) { mAll.RemoveAt(i); spare--; } else i++;
            var folder = Path.GetDirectoryName(mFile);
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            var half = mFile + ".tmp";
            File.WriteAllLines(half, new[] { First }.Concat(mAll.Select(Write)).Concat(Goals.Lines()).ToArray(), new UTF8Encoding(false));
            if (File.Exists(mFile)) File.Replace(half, mFile, null); else File.Move(half, mFile);
        }

        // As text comes out of a message or a file: a name cut in the middle of an emoji changes on the way.
        public static string Clean(string text) { return Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(text ?? "")); }

        static bool Money(double v) { return v >= 0 && v < 1e12; }   // also false for NaN
        static string Text(double v) { return v.ToString("R", CultureInfo.InvariantCulture); }
        static string Text(int v) { return v.ToString(CultureInfo.InvariantCulture); }

        // Tabs apart. Names can hold anything a player types, so they are escaped.
        static string Write(Kept k) { return string.Join("\t", new[] { Text(k.Visit), Text(k.Number), Text(k.Earned), Text(k.Alone), Text(k.Paid), Uri.EscapeDataString(Clean(k.Career)), Uri.EscapeDataString(Clean(k.Name)), "." }); }

        static bool Amount(string text, out double money) { return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out money) && Money(money); }

        static Kept Read(string line)
        {
            var w = line.Split('\t');
            int visit, number; double earned, alone, paid;
            if (w.Length != 8 || w[7] != "." || w[5] == "" || !int.TryParse(w[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out visit) || !int.TryParse(w[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out number)
                || !Amount(w[2], out earned) || !Amount(w[3], out alone) || !Amount(w[4], out paid)) return null;
            return new Kept { Visit = visit, Number = number, Earned = earned, Alone = alone, Paid = paid, Career = Uri.UnescapeDataString(w[5]), Name = Uri.UnescapeDataString(w[6]) };
        }
    }
}
