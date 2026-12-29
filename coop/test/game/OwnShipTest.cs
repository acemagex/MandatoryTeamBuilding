// Test only (-Career -Role join -Resume -HostLeaves 15 -Kept own, or ownblocked). This player's career has a half-finished ship of its
// own. They work on a host's ship, the host goes, and they claim another one: the game then writes that one over the file of their own.
//   own         the ship from before has to be in a copy, byte for byte, and the player is told where
//   ownblocked  the file can be read but not written meanwhile: nobody may say then that the new ship is saved, and the one from before never
//               left its file. At the main menu the new one can be saved, and then it is as with own. All ways: docs\design\own-ship.md
using System;
using System.Collections;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;
using State = BBI.Unity.Game.GameSession.GameState;

namespace ShipCoop
{
    static class OwnShipTest
    {
        static string Verdict(bool good) { return ". RESULT " + (good ? "PASS" : "FAIL"); }
        internal static string[] Copies()
        {
            var folder = Path.Combine(CareerTest.Folder, Backups.Folder);
            return Directory.Exists(folder) ? Directory.GetDirectories(folder, "Own ship *") : new string[0];
        }
        internal static bool Holds(string file, byte[] ship) { return File.Exists(file) && File.ReadAllBytes(file).SequenceEqual(ship); }

        // From work to the Hab, with nobody else there. The game saves the ship on the way.
        static IEnumerator GoHome(string folder, int shot)
        {
            CareerTest.SendToHab();
            yield return CareerTest.Until(() => GameSession.CurrentGameState == State.GameComplete, 10, "ending the shift alone");
            yield return Steps.Seconds(8);
            CareerTest.Shot(folder, shot);
            yield return Steps.Seconds(1);
            yield return KeepTest.Home();
        }

        public static IEnumerator Run(Coop coop, bool blocked, string folder, Action<string> say)
        {
            SceneLoader.Instance.LoadScreenToggleEnabled = false;
            Harm.TestOff = () => true;
            var file = CareerTest.Profile.ShipInProgressFileName();
            if (!File.Exists(file)) { say("This career has no ship of its own to lose" + Verdict(false)); yield break; }
            var own = File.ReadAllBytes(file);
            say("This career's own ship: " + own.Length + " bytes in " + Path.GetFileName(file));
            yield return CareerTest.Until(() => coop.ShipReady && CareerTest.Working, 240, "the host's shift");
            yield return CareerTest.Until(() => coop.Session == null || coop.Session.State != Link.Connected, 120, "losing the host");
            yield return Steps.Seconds(3);
            yield return GoHome(folder, 1);
            var same = Holds(file, own);
            say("Home from the host's ship: kept out of the save " + Campaign.KeptOut + " times, the own ship still in its file " + same + ", copies " + Copies().Length + Verdict(Campaign.KeptOut > 0 && same && Copies().Length == 0));

            // Another one from the job board, as once the player has confirmed it.
            var offer = CareerTest.Profile.ShipClassToAvailablePreviewsMap.Values.SelectMany(v => v).First(p => p != null);
            Main.EventSystem.Post(SetNextModuleEvent.GetEvent(offer));
            yield return Steps.Seconds(1);
            CareerTest.StartShift();
            yield return CareerTest.Until(() => CareerTest.Working, 120, "a shift on a ship of their own");
            yield return Steps.Seconds(5);
            say("Claimed " + offer.ShipName + ". In the bay: " + (ModuleService.Instance.CurrentShipPreview == null ? "nothing" : ModuleService.Instance.CurrentShipPreview.ShipName));
            var hold = blocked ? new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
            try
            {
                yield return GoHome(folder, 2);
                bool saved = coop.TellingOf("This ship takes the place of your own from before"), failed = coop.TellingOf("This ship couldn't be saved");
                CareerTest.Shot(folder, 3);
                yield return Steps.Seconds(1);
                say("Home from the new ship" + (blocked ? ", which couldn't be written" : "") + ": told that it took the other's place " + saved + ", that it couldn't be saved " + failed + Verdict(saved == !blocked && failed == blocked));
            }
            finally { if (hold != null) hold.Dispose(); }
            Look(file, own, !blocked, "Then", say);

            // On the way out of the Hab the game saves it once more. By now it can.
            yield return KeepTest.ToMenu();
            if (blocked)
            {
                var told = false;
                for (var until = Time.realtimeSinceStartup + 20; !told && Time.realtimeSinceStartup < until; ) { told = coop.TellingOf("This ship takes the place of your own from before"); yield return null; }
                say("At the main menu it could be written: told so " + told + Verdict(told));
            }
            yield return Steps.Seconds(3);
            Look(file, own, true, "At the main menu", say);
        }

        static void Look(string file, byte[] own, bool written, string when, Action<string> say)
        {
            var copies = Copies(); var whole = copies.Length == 1 && Holds(Path.Combine(copies[0], Path.GetFileName(file)), own); var still = Holds(file, own);
            say(when + ": the file holds " + (!File.Exists(file) ? "nothing" : still ? "the ship from before" : "another ship, " + new FileInfo(file).Length + " bytes") + "; copies " + copies.Length + ", with the ship from before byte for byte " + whole
                + Verdict(written ? whole && File.Exists(file) && !still : still && copies.Length == 0));
        }
    }
}
