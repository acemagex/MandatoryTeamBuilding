// -ToMenu, joining: the player leaves the host's ship for the main menu. They read how to come back and aren't loaded into it again by
// themselves, as what happened before would be missing. With -Rejoin they had joined again just before, which forgets that it was tried.
// They never chose a career, like somebody who accepts an invite right after the start. So the game shows them the page with the careers, which has no CO-OP.
using System;
using System.Collections;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    static class MenuTest
    {
        public static IEnumerator Run(Coop coop, bool comesBack, string folder, Action<string> say)
        {
            var visit = coop.Visit; var steps = coop.Share == null ? -1 : coop.Share.Log.Steps;
            SceneLoader.Instance.TearDownAndLoadFrontEndAsync(false);
            for (var until = Time.realtimeSinceStartup + 120; !Game.AtMainMenu; ) { if (Time.realtimeSinceStartup > until) throw new TimeoutException("Going to the main menu"); yield return null; }
            var loads = 0;
            for (var until = Time.realtimeSinceStartup + 8; Time.realtimeSinceStartup < until; ) { if (coop.Flow.Loading) loads++; yield return null; }   // following would begin after 3
            var said = coop.Note;
            say("LEFT THE SHIP: with " + steps + " steps, visit " + coop.Visit + ", loading again " + (loads > 0) + ", the line says \"" + said + "\". RESULT " +
                (steps > 0 && coop.Visit == 0 && loads == 0 && !Game.Loading && coop.Level != null && said.Contains(ShipFlow.JoinAgain.Trim()) ? "PASS" : "FAIL"));
            if (!comesBack) yield break;
            yield return CoopPageTest.Careers(coop, folder, say);
            yield return MenuPictures.FromCareers(say);
            yield return CoopPageTest.GoThere(coop, folder, say);
            // CaughtUp alone isn't enough: it only says that nothing waits, which is so before the first message too.
            // And the line "Loading the host's ship..." only goes a moment after the ship is there.
            for (var until = Time.realtimeSinceStartup + 120; coop.Flow.Loading || coop.Share == null || !coop.Share.Follows || coop.Share.Log.Steps < steps || !coop.Share.CaughtUp; )
            {
                if (Time.realtimeSinceStartup > until) throw new TimeoutException("Coming back from the menu, with " + (coop.Share == null ? "no ship" : coop.Share.Log.Steps + " of " + steps + " steps"));
                yield return null;
            }
            say("BACK FROM THE MENU: the same ship " + (coop.Visit == visit) + ", " + coop.Share.Log.Steps + " of " + steps + " steps, the line says \"" + coop.Note + "\". RESULT " + (coop.Visit == visit && coop.Note == "" ? "PASS" : "FAIL"));
        }
    }
}
