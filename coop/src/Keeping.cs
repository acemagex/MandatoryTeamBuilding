// A guest keeps the pay they have earned when they don't get to the end of the shift (the author's choice, B-026).
//
// While they work, what the host says they have earned is noted in a file (KeptPay). When their career is next in the Hab, what is
// still owed goes toward the debt, and the career is saved. If they finish that shift after all, they are only paid the rest.
// Only the salvage pay: no rank points or goal rewards, and an unfinished shift costs no rentals, interest or clones.
// The file also says which salvage goals of a host's ship a career has the rewards for, so that they aren't paid twice (PaidGoals).
// Nothing here may stop the rest of the campaign, so everything called from outside catches its own errors.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    public static class Keeping
    {
        sealed class Mark { public Bill Bill; public PlayerProfile Profile; }   // paid into this career, which wasn't saved since

        static Coop Coop { get { return Campaign.Coop; } }
        static KeptPay sPay;                    // null: off
        static readonly ShiftNow sShift = new ShiftNow();   // joining
        static readonly Dictionary<Kept, Mark> sMarks = new Dictionary<Kept, Mark>();
        static Bill sPaying;                    // on the end screen, between working out the pay and paying it
        static double sBefore, sNormal = -1;    // sNormal: the pay as if nothing had been kept, when that is something else
        static bool sChanged;
        static float sNextLook, sNextWrite, sNextAlone, sNextPay;
        public static string LastPaid = "";     // for tests

        public static bool On { get { return sPay != null; } }
        public static Kept[] All { get { return sPay == null ? new Kept[0] : sPay.All.ToArray(); } }   // for tests
        public static double Normal { get { return sNormal; } }
        // The number of the shift this player is in or has just ended, or -1.
        public static int Number(int visit) { return sShift.Number(visit); }
        public static bool Own(int visit) { return sShift.Own(visit); }
        public static void Begins(int visit, bool own) { sShift.Begin(visit, own); }

        static void Warn(string what, Exception e) { Coop.Log.LogWarning("Kept pay: " + what + ": " + e); }

        public const string FileName = "Ship Co-op kept pay.txt";
        public static string Folder;            // where that file is: beside the game's Saves folder, or in a test's own

        public static void Patch(PatchSet patches)
        {
            var file = Path.Combine(Folder, FileName);
            var pay = new KeptPay(file);   // a file that can't be read is left alone, and nothing is kept this time
            patches.Add(typeof(PostMissionScreen), "UpdateSalvageableEntries", after: "AfterPaid");
            patches.Add(typeof(PlayerProfileSaveLoadManager), "TrySavePlayerProfile", after: "AfterSave");
            patches.Add(typeof(PlayerProfileSaveLoadManager), "TryCreateNewPlayerProfile", after: "AfterMade", optional: true);
            patches.Apply();
            sPay = pay;   // only with the first two, or something could be paid twice
            if (pay.Ignored > 0) patches.Log.LogWarning("Kept pay: " + pay.Ignored + " lines of \"" + FileName + "\" made no sense");
        }

        internal static PlayerProfile Profile
        {
            get
            {
                var service = PlayerProfileService.Instance;
                var profile = service == null || !service.ValidProfileLoaded() ? null : service.Profile;
                // A career that was only just made has the type Invalid until it is loaded the next time.
                return profile == null || profile.PlayerProfileType == PlayerProfileType.FreeMode || profile.PlayerProfileType == PlayerProfileType.Automation || string.IsNullOrEmpty(profile.ProfileName) ? null : profile;
            }
        }

        static AssetTypeID<CurrencyAsset> Currency { get { return Main.Instance.MainSettings.PlayerSettings.CreditsCurrencyAsset.ID; } }
        static double Credits(PlayerProfile profile) { var id = Currency; return profile.CurrencyController.Currencies.Where(c => c.Key == id).Sum(c => (double)c.Value.Amount); }

        // The game's event system swallows errors, so look whether the money is there. It counts a debt of a billion in steps of about 100.
        static bool Arrived(PlayerProfile profile, double before, double adds) { return adds < 200 || Credits(profile) > before; }

        static Bill Unsaved(Kept one, PlayerProfile profile) { Mark mark; return sMarks.TryGetValue(one, out mark) && ReferenceEquals(mark.Profile, profile) ? mark.Bill : null; }

        // ---- What was earned

        // The host's news of a shift, while this player is working. ending: their own shift is about to end with the host's.
        public static void Heard(ShiftNews news, bool ending, bool byHost)
        {
            try
            {
                var profile = Profile;
                if (profile == null || news.State == ShiftState.Hab) return;
                var career = KeptPay.Clean(profile.ProfileName);
                if (!sShift.Hear(career, Coop.LastName, news.Visit, news.Number, ending, byHost) || sPay == null) return;
                if (sPay.Undo(news.Visit, k => Unsaved(k, profile) != null)) sChanged = true;
                var mine = news.Mine(Coop.LastMe, Coop.LastName);
                if (mine != null && sShift.Earn(sPay, mine.Pay)) sChanged = true;
            }
            catch (Exception e) { Warn("couldn't note what was earned", e); }
        }

        // Working on without the host. pay: everything this player would now get, including what they had from the host.
        public static void Alone(Func<double> pay)
        {
            if (sPay == null || sShift.Number(Coop.Visit) < 0 || Time.realtimeSinceStartup < sNextAlone) return;
            sNextAlone = Time.realtimeSinceStartup + 1;
            try
            {
                var one = sShift.In(sPay); var profile = Profile;
                if (profile == null || (one != null && Unsaved(one, profile) != null)) return;
                if (sShift.Alone(sPay, pay())) sChanged = true;
            }
            catch (Exception e) { Warn("couldn't note what was salvaged alone", e); }
        }

        // Called every frame, also when pay is off because of an error (ShiftNow says why).
        public static void Update()
        {
            if (Game.Loading || Time.realtimeSinceStartup < sNextLook) return;
            sNextLook = Time.realtimeSinceStartup + 0.5f;
            try
            {
                if (sShift.Leave(Campaign.InHab || Game.AtMainMenu, Coop.ShipReady ? Coop.Visit : 0)) { sPaying = null; sNormal = -1; Write(); }
                if (sChanged && Time.realtimeSinceStartup >= sNextWrite) Write();
                if (sPay != null && Campaign.InCareer && Profile is PlayerProfile profile) LookAtGoals(profile);
                if (sPay != null && Campaign.InHab && Campaign.InCareer && Time.realtimeSinceStartup >= sNextPay) { sNextPay = Time.realtimeSinceStartup + 1; PayOut(); }
            }
            catch (Exception e) { sNextPay = Time.realtimeSinceStartup + 60; Warn("couldn't be paid", e); }
        }

        // Also when the player disconnects or quits.
        public static void Write()
        {
            if (sPay == null || !sChanged) return;
            sNextWrite = Time.realtimeSinceStartup + 3;
            try { sPay.Save(); sChanged = false; }
            catch (Exception e) { sNextWrite = Time.realtimeSinceStartup + 15; Warn("couldn't be written down", e); }
        }

        // ---- The salvage goals of a host's ship. Nothing here may stop the pay, so each of these catches its own errors.

        static PlayerProfile sLooked;

        // Once for each time that a career was loaded: only then can it be an older save.
        static void LookAtGoals(PlayerProfile profile)
        {
            if (ReferenceEquals(sLooked, profile)) return;
            sLooked = profile;
            try
            {
                var gone = sPay.Goals.Loaded(KeptPay.Clean(profile.ProfileName), profile.NumberOfSalvageGoals);
                if (gone == 0) return;
                sChanged = true;
                Coop.Log.LogInfo("Kept pay: this career is from before it got the rewards of " + gone + " salvage goals, so it can get them again");
            }
            catch (Exception e) { Warn("couldn't tell whether this career is an older save", e); }
        }

        static void GoalsSaved(PlayerProfile profile)
        {
            try { if (sPay.Goals.Waits(profile) && sPay.Goals.Saved(profile, profile.NumberOfSalvageGoals)) sChanged = true; }
            catch (Exception e) { Warn("couldn't note that the salvage goals were paid", e); }
        }

        // The goals of this ship whose rewards the career has already. When something is wrong here, none: rather paid twice than never.
        public static int[] GoalsHad(string ship)
        {
            try
            {
                var profile = Profile;
                if (sPay == null || profile == null) return new int[0];
                LookAtGoals(profile);
                return sPay.Goals.Had(profile, KeptPay.Clean(profile.ProfileName), ship);
            }
            catch (Exception e) { Warn("couldn't tell which salvage goals were paid before", e); return new int[0]; }
        }

        // The end screen has just given the rewards for these. It counts them right after that.
        public static void GoalsGiven(string ship, int[] goals)
        {
            try { var profile = Profile; if (sPay != null && profile != null) sPay.Goals.Give(profile, KeptPay.Clean(profile.ProfileName), ship, goals, profile.NumberOfSalvageGoals); }
            catch (Exception e) { Warn("couldn't note which salvage goals were paid", e); }
        }

        // ---- Paying it

        // The end of the shift. normal: what this player would be paid. Returns what they are paid.
        public static double Finish(double normal, bool byHost)
        {
            sPaying = null; sNormal = -1;
            try
            {
                var profile = Profile;
                if (sPay == null || profile == null) return normal;
                var one = sShift.In(sPay);
                var had = one == null ? 0 : one.Paid;
                var bill = sShift.Finish(sPay, KeptPay.Clean(profile.ProfileName), normal, byHost, k => Unsaved(k, profile));
                if (bill == null) return normal;
                sChanged = true; Write();   // if the game stops now, it is still owed
                sBefore = Credits(profile); sPaying = bill;
                if (Math.Abs(bill.Adds - normal) < 1) return normal;
                sNormal = normal;
                had = Math.Max(had, bill.Total - bill.Adds);
                var others = sPay.Elsewhere(bill.For.Career, bill.For.Visit, bill.For.Number, bill.For.Name);
                Coop.Log.LogInfo("Kept pay: this shift pays " + bill.Adds.ToString("N0") + " instead of " + normal.ToString("N0") + "; the career already had " + had.ToString("N0") + ", and others " + others.ToString("N0"));
                if (had + others >= 1) Coop.Tell("You already had $" + (had + others).ToString("N0") + " of this shift's pay" + (others >= 1 ? ", some of it in another career" : "") + ". This is the rest.", 15);
                return bill.Adds;
            }
            catch (Exception e) { sPaying = null; sNormal = -1; Warn("couldn't work out the rest of this shift's pay", e); return normal; }
        }

        // After the end screen paid it out.
        static void AfterPaid()
        {
            var bill = sPaying; sPaying = null;
            if (bill == null) return;
            try
            {
                var profile = Profile;
                if (profile == null) return;
                if (Arrived(profile, sBefore, bill.Adds)) sMarks[bill.For] = new Mark { Bill = bill, Profile = profile };
                else Coop.Log.LogWarning("Kept pay: the shift's pay didn't reach the career. It will be paid in the Hab");
            }
            catch (Exception e) { Warn("couldn't tell whether the shift was paid", e); }
        }

        // Whenever the game has saved a career.
        static void AfterSave(PlayerProfile __0, bool __result)
        {
            if (!__result || sPay == null) return;
            try
            {
                var saved = sMarks.Where(m => ReferenceEquals(m.Value.Profile, __0)).ToArray();
                if (saved.Length == 0 && !sPay.Goals.Waits(__0)) return;
                // The game says yes even if it couldn't put the new file in place, but then its half-made one is still there.
                if (File.Exists(SaveFile.MakePlayerProfileFilePath(__0.ProfileName) + ".tmp")) { Coop.Log.LogWarning("Kept pay: the career wasn't really saved"); return; }
                foreach (var one in saved) { KeptPay.Settle(one.Value.Bill); sMarks.Remove(one.Key); }
                if (saved.Length > 0) sChanged = true;
                GoalsSaved(__0);
                Write();
            }
            catch (Exception e) { Warn("couldn't note that it was paid", e); }
        }

        // Whenever the game has made a new career. It is on the disk by now.
        static void AfterMade(PlayerProfile __0, bool __result)
        {
            if (!__result || sPay == null) return;
            try
            {
                if (!sPay.Forget(KeptPay.Clean(__0.ProfileName))) return;
                sChanged = true; Write();
                Coop.Log.LogInfo("Kept pay: a deleted career had the name of this new one. What was kept for it is gone");
            }
            catch (Exception e) { Warn("couldn't forget a deleted career", e); }
        }

        static void PayOut()
        {
            var profile = Profile;
            if (profile == null || profile.LockProfileSaving) return;
            var blocker = ActionBlockerService.Instance;
            if (blocker != null && blocker.IsFrontEndBasicActionRestricted()) return;   // a scene is playing. The game doesn't save then either
            var career = KeptPay.Clean(profile.ProfileName);
            // The career was loaded again without having been saved, so what was paid into it is gone.
            foreach (var lost in sMarks.Where(m => m.Key.Career == career && !ReferenceEquals(m.Value.Profile, profile)).Select(m => m.Key).ToArray()) sMarks.Remove(lost);

            var bills = sPay.Owed(career).Select(k => KeptPay.Charge(k, Unsaved(k, profile))).Where(b => b.Adds >= 1).ToArray();
            if (bills.Length > 0)
            {
                var sum = bills.Sum(b => b.Adds); var before = Credits(profile);
                Main.EventSystem.Post(CurrencyChangedEvent.Add(Currency, (float)sum));   // as the end of a shift does
                if (!Arrived(profile, before, sum)) { sNextPay = Time.realtimeSinceStartup + 60; Coop.Log.LogWarning("Kept pay: " + sum.ToString("N0") + " didn't reach the career"); return; }
                foreach (var bill in bills) sMarks[bill.For] = new Mark { Bill = bill, Profile = profile };
                LastPaid = sum.ToString("N0");
                Coop.Log.LogInfo("Kept pay: paid " + LastPaid + " for " + string.Join(", ", bills.Select(b => "shift " + b.For.Number + " on " + b.For.Visit.ToString("x") + ": " + b.Adds.ToString("N0")).ToArray()));
                Coop.Tell("$" + LastPaid + " that you earned in " + (bills.Length == 1 ? "a shift" : bills.Length + " shifts") + " you didn't finish has been paid toward your debt.", 20);
            }
            if (!sMarks.Values.Any(m => ReferenceEquals(m.Profile, profile))) return;
            string problem;
            if (PlayerProfileService.Instance.TrySavePlayerProfile(out problem) && !sMarks.Values.Any(m => ReferenceEquals(m.Profile, profile))) return;   // AfterSave took the marks away
            sNextPay = Time.realtimeSinceStartup + 10;
            Coop.Log.LogWarning("Kept pay: the career couldn't be saved yet" + (string.IsNullOrEmpty(problem) ? "" : ": " + problem));
        }
    }
}
