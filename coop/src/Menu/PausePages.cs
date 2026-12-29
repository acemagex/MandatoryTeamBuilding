// Closes the game's pause menu for the player, also while one of its pages is open, such as OPTIONS.
//
// The game never does that itself: the key that closes the menu rests while a page is open. Closed all the same, the page stays open below
// a menu that is off, and the key rests on, as only the end of the page wakes it. The menu lives until another ship is loaded, so on the
// same ship the pause key would do nothing in the next shift. So the page goes first, and while the menu is still on: a page in a menu
// that is off can't be closed any more, and the game's own way back from a page only does it a frame later.
using System;
using System.Linq;
using BBI.Unity.Game;
using Doozy.Engine.Nody;
using Doozy.Engine.UI;

namespace ShipCoop
{
    static class PausePages
    {
        static class Its
        {
            public static readonly Private<PauseMenuController, UIView> Whole = new Private<PauseMenuController, UIView>("m_PauseMenu");
            public static readonly Private<PauseMenuController, bool> Rests = new Private<PauseMenuController, bool>("mControlsLocked");
        }

        const string Ways = "PauseScreenController", Start = "Pause Menu";   // which page the menu is on, as the game keeps it, and its name for none

        static bool sKnows;
        public static int Left;   // for tests

        public static void Patch(PatchSet patches) { sKnows = patches.Has(typeof(Its)); }

        // True: one of its pages was open.
        public static bool CloseMenu(PauseMenuController menu)
        {
            var open = false;
            if (sKnows)
            {
                try { open = Leave(menu); }
                catch (Exception e) { Coop.Instance.Log.LogWarning("A page of the pause menu may stay open: " + e); }
                if (Its.Rests.Of(menu)) menu.EnableMainButtonNavigation();   // our own page does that too, but only in the next frame
            }
            menu.HidePauseMenu();
            return open;
        }

        static bool Leave(PauseMenuController menu)
        {
            var whole = Its.Whole.Of(menu);
            var pages = whole.GetComponentsInChildren<UIView>().Where(v => v != whole && v.IsVisible && v.transform.parent.GetComponentInParent<UIView>() == whole).ToArray();   // what is part of a page goes with it
            if (pages.Length == 0) return false;
            foreach (var page in pages) page.Hide(true);
            foreach (var ways in menu.transform.parent.GetComponentsInChildren<GraphController>()) if (ways.ControllerName == Ways) ways.GoToNodeByName(Start);
            Left++;
            return true;
        }
    }
}
