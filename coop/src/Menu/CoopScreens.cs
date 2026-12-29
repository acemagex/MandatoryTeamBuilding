// CO-OP in the game's own menus (docs\design\co-op-menu.md): the button in the main menu and the pause menu, the page behind it, and the
// questions. Here is what a press does, and that all of it is given back when it breaks. Then there is the F8 menu, as before.
//
// The rows and all texts are in Core\CoopRows.cs and CoopWords.cs, and what the owner still chooses is in CoopChoices.cs. MenuPlace.cs has
// the two menus, MenuPage.cs the page, MenuBox.cs the question and MenuKeys.cs the keys.
using System;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ShipCoop
{
    static class CoopScreens
    {
        const int Quiet = 3;                        // frames without keys, after something of ours has opened: the press that did it isn't meant for that
        const float Settles = 0.4f;                 // seconds without a Yes or a click, so that the second half of a double click does nothing (Rest)

        static readonly MainPlace sMain = new MainPlace();
        static readonly PausePlace sPause = new PausePlace();
        static readonly MenuPlace[] sPlaces = { sMain, sPause };

        static Coop Coop => Coop.Instance;
        static bool sAble;
        static MenuPlace sAt;                       // the menu that our page is over, or where a question stands. Null: the game's menus are the game's
        static MenuPage sPage; static MenuBox sBox;
        static readonly CoopCursor sCursor = new CoopCursor();
        static CoopTab sTab;
        static CoopSeen sSeen;
        static string sSaid = ""; static float sSaidUntil, sNext;   // why something didn't work, in the place of what the row is about
        static int sFrom; static float sCounts;     // the first frame with keys, and when a Yes and a click count
        static readonly Action<MenuPlace> sPress = Press;
        static Vector3 sMouse;
        static int sDrag = -1;                      // the place of the slider that the mouse holds
        static bool sBack;                          // the game's own key for going back was on
        static Action sAgain;                       // what TRY AGAIN does

        public static Action<Exception> Broke = e => { };
        public static bool Open => sPage != null;
        public static bool Asking => sBox != null;
        public static bool Works => sAble && !sPlaces.Any(p => p.Here && p.Without);   // the texts send the player to CO-OP in the menu, and to F8 otherwise
        public static bool SaysGoesOn => sPause.SaysGoesOn;   // the pause menu has the line that the game goes on
        public static MenuPage Page => sPage;       // for tests
        public static MenuBox Box => sBox;          // the same
        public static CoopCursor Cursor => sCursor; // the same
        public static CoopTab Tab => sTab;          // the same
        public static bool Shows => sPlaces.Any(p => p.Shows);   // the same: CO-OP is there to be pressed
        public static bool Counts => Time.frameCount >= sFrom && Time.unscaledTime >= sCounts;   // the same: a click does something by now
        public static Func<CoopSeen> TestSeen;           // the same: the page shows this, and not what this PC knows
        public static Action<CoopDoes, ulong> TestDoes;  // the same: hears what a press would do, with the friend, and nothing is done

        public static void Patch(PatchSet patches)
        {
            MenuKeys.Patch(patches.Of(typeof(MenuKeys)));
            MenuPlace.Patch(patches.Of(typeof(MenuPlace)));
            MenuPage.Patch(patches.Of(typeof(MenuPage)));
            MenuBox.Patch(patches.Of(typeof(MenuBox)));
        }

        public static void Begin() { sAble = true; }

        public static void Update()
        {
            foreach (var place in sPlaces) if (place.Here) place.Keep(sPress); else place.Left();
            if (sAt == null) return;
            if (!sAt.Stays || (sPage != null && !sPage.There) || (sBox != null && !sBox.There)) { Close(); return; }   // a ship is being loaded, or the pause menu has closed
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null) EventSystem.current.SetSelectedGameObject(null);   // or the game's button behind it gets the keys too
            if (Talk.Typing || Coop.PanelOpen) Rest();   // the box of F9 or the F8 menu lies over it, and has the keys and the mouse
            if (sBox == null && Time.unscaledTime >= sNext)
            {
                sNext = Time.unscaledTime + 0.2f; sSeen = Seen();
                if (sCursor.Take(CoopWords.Rows(sTab, sSeen, Dials.List))) Rest();
            }
            var keys = Time.frameCount >= sFrom; var counts = Counts;
            var press = keys ? MenuKeys.Take(counts) : new MenuPress();
            if (sBox != null) { Answer(press, counts); return; }
            Keys(press);
            if (sPage == null || sBox != null) return;
            if (keys) Mouse(counts); else { sMouse = Ui.Mouse; sDrag = -1; }
            if (sPage == null || sBox != null) return;
            sPage.Show((int)sTab, sCursor, Time.unscaledTime < sSaidUntil ? sSaid : sCursor.Row == null ? "" : sCursor.Row.About);
        }

        static CoopSeen Seen() => TestSeen != null ? TestSeen() : Coop.CoopNow();

        // Something else lies where the player has just pressed: HOST has become CANCEL, a question has come or gone, or whatever lay over it has.
        static void Rest() { sFrom = Time.frameCount + Quiet; sCounts = Time.unscaledTime + Settles; }

        // ---- Opening and closing

        // From the button's own event, so an error here isn't seen by the feature.
        static void Press(MenuPlace place)
        {
            try { if (place.Shows && Time.frameCount >= sFrom) OpenOver(place); }
            catch (Exception e) { Broke(e); }
        }

        public static void OpenOver(MenuPlace place)
        {
            if (sAt != null) return;
            sPage = new MenuPage(place.Options, place.Beside);
            Take(place);
            sSeen = Seen(); sTab = CoopTab.Crew; sSaidUntil = 0; sDrag = -1; sMouse = Ui.Mouse; sNext = 0;
            sCursor.Open(CoopWords.Rows(sTab, sSeen, Dials.List));
        }

        public static void OpenHere() { var place = sPlaces.FirstOrDefault(p => p.Shows); if (place != null) OpenOver(place); }   // for tests

        // The game's own buttons and its key for going back rest from now on.
        static void Take(MenuPlace place)
        {
            Rest();
            if (sAt != null) return;
            sAt = place;
            var back = BackButtonService.Instance; sBack = back != null && back.Enabled;
            if (back != null) back.Enabled = false;
            if (sPage != null) place.Cover(true);
        }

        public static void Close()
        {
            var place = sAt; var page = sPage != null;
            sAt = null; sAgain = null;
            if (sBox != null) sBox.Close();
            if (sPage != null) sPage.Close();
            sBox = null; sPage = null;
            Rest();   // or the press that closed it opens it again
            if (place == null) return;
            var back = BackButtonService.Instance; if (back != null) back.Enabled = sBack;
            if (page) place.Cover(false);
            if (place.Here) place.Choose();
        }

        public static void LetGo()
        {
            sAble = false;
            Exception wrong = null;
            try { Close(); } catch (Exception e) { wrong = e; }
            foreach (var place in sPlaces) try { place.LetGo(); } catch (Exception e) { wrong = wrong ?? e; }
            if (wrong != null) throw new InvalidOperationException("Not all of the game's menus are as they were", wrong);
        }

        // ---- What is pressed

        static void Keys(MenuPress press)
        {
            if (press.No) { Close(); return; }
            if (press.Tab != 0) GoTo((CoopTab)CoopWords.Round((int)sTab, press.Tab, CoopWords.Tabs.Length));
            if (press.Down != 0 && sCursor.Move(press.Down)) { sSaidUntil = 0; sPage.TurnSound(); }
            if (press.Across != 0) Turn(sCursor.Row, press.Across);
            else if (press.Yes) Do(sCursor.Row);
        }

        // It chooses the row that it is moved onto. While it lies still, the keys choose. counts: whether a click does by now.
        static void Mouse(bool counts)
        {
            if (sDrag >= 0)
            {
                if (Ui.Held && sCursor.Row != null && sCursor.Row.Dial != null) { Rule(sCursor.Row.Dial, CoopWords.At(sCursor.Row.Dial, sPage.Share(sDrag))); return; }
                sDrag = -1;
            }
            var wheel = Ui.Wheel;
            if (wheel != 0) sCursor.Turn(wheel > 0 ? -1 : 1);
            var moved = Ui.Mouse != sMouse; sMouse = Ui.Mouse; var click = counts && Ui.Pressed;
            if (!moved && !click) return;
            var part = sPage.Under(out var place, out var share);
            var row = part == MenuPart.Row || part == MenuPart.Less || part == MenuPart.More || part == MenuPart.Slider ? sCursor.Top + place : -1;
            if (row >= 0 && sCursor.Choose(row)) { sSaidUntil = 0; sPage.TurnSound(); }
            if (!click) return;
            if (part == MenuPart.Back) Close();
            else if (part == MenuPart.Tab) GoTo((CoopTab)place);
            else if (part == MenuPart.Before || part == MenuPart.Next) GoTo((CoopTab)CoopWords.Round((int)sTab, part == MenuPart.Next ? 1 : -1, CoopWords.Tabs.Length));
            else if (row < 0 || row != sCursor.At) return;   // a head
            else if (part == MenuPart.Slider) { if (sCursor.Row.Works) { sDrag = place; Rule(sCursor.Row.Dial, CoopWords.At(sCursor.Row.Dial, share)); } }
            else if (part == MenuPart.Less || part == MenuPart.More) Turn(sCursor.Row, part == MenuPart.Less ? -1 : 1);
            else Do(sCursor.Row);
        }

        static void GoTo(CoopTab tab)
        {
            if (tab == sTab) return;
            sTab = tab; sSaidUntil = 0;
            sCursor.Open(CoopWords.Rows(tab, sSeen, Dials.List));
            sPage.TabSound();
        }

        static void Say(string why) { sSaid = why; sSaidUntil = Time.unscaledTime + 5; }

        static void Rule(Dial dial, float value)
        {
            if (dial.Own == value) return;
            var refused = Coop.Turn(dial, value);
            if (refused != null) Say(refused); else { sSaidUntil = 0; sPage.TurnSound(); }
            sNext = 0;
        }

        // To the left or right: only what has values.
        static void Turn(CoopRow row, int by)
        {
            if (row == null || !row.Works) return;
            if (row.Does == CoopDoes.Rule) { var to = CoopWords.Turned(row.Dial, by); if (to != null) Rule(row.Dial, to.Value); return; }
            if (row.Does == CoopDoes.LevelMe) Coop.LevelMeOn.Value = !Coop.LevelMeOn.Value;
            else if (row.Does == CoopDoes.Chat) Talk.On.Value = !Talk.On.Value;
            else if (row.Does == CoopDoes.Gore) Coop.GoreLevel.Value = (Gore)CoopWords.Round((int)Coop.GoreLevel.Value, by, CoopWords.Gores.Length);
            else if (row.Does == CoopDoes.Tools) Coop.ToolVolume.Value = CoopWords.Louder(Coop.ToolVolume.Value, by);
            else return;
            sPage.TurnSound(); sNext = 0;
        }

        static void Do(CoopRow row)
        {
            if (row == null || !row.Works) return;
            if (row.Shape == CoopShape.Slider) return;
            if (row.Shape != CoopShape.Button) { Turn(row, 1); return; }
            sPage.TurnSound(); sNext = 0; Rest();
            var ask = CoopChoices.AsksFirst ? CoopWords.Before(row.Does, sSeen) : null;
            if (ask != null) { Ask(sAt, ask); return; }
            Now(row.Does, row.Friend);
        }

        // Nothing asks any more.
        static void Now(CoopDoes does, ulong friend)
        {
            if (TestDoes != null) { TestDoes(does, friend); return; }
            var atWork = sAt == sPause;
            switch (does)
            {
                case CoopDoes.Host: Coop.HostSteam(); break;
                case CoopDoes.Cancel: case CoopDoes.Leave: case CoopDoes.End: Coop.Disconnect(); break;
                case CoopDoes.Join: if (atWork) Leave(); Coop.JoinFriend(friend); break;   // the ship that is loaded next can't come while the game waits in its menu
                case CoopDoes.GoThere: if (atWork) Leave(); Coop.JoinAgain(); break;
                case CoopDoes.Invite: Coop.InviteFriend(friend); break;
                case CoopDoes.OpenSteam: Coop.SteamLink.Invite(); break;
                case CoopDoes.Report: Leave(); Coop.Report(null, true); break;
            }
        }

        // Out of the page, and at work out of the pause menu too.
        static void Leave()
        {
            var atWork = sAt == sPause;
            Close();
            if (atWork) sPause.Close();
        }

        // ---- The questions

        static void Ask(MenuPlace place, CoopQuestion ask)
        {
            if (sBox != null) sBox.Close();
            sBox = null;
            sBox = new MenuBox(place.Options, place.Beside, ask);
            Take(place);
        }

        static void Answer(MenuPress press, bool counts)
        {
            var answer = sBox.Update(press, counts);
            if (answer == null) return;
            var ask = sBox.Asks; var again = sAgain;
            Drop();
            if (answer != true) return;
            if (again != null) again(); else Now(ask.Does, 0);
        }

        static void Drop()
        {
            sBox.Close(); sBox = null; sAgain = null; Rest(); sNext = 0;
            if (sPage == null) Close();   // it stood over the main menu alone
        }

        // Hosting or joining begins, such as by an invite that was accepted in Steam. A question that is still open is about the session before: its Yes would leave the new one.
        public static void Anew() { if (sBox != null) Drop(); }

        // In the main menu, when hosting or joining came to nothing. False: this player isn't in it, or has the F8 menu open, or can't be shown a box. again: null when it can't be tried again.
        public static bool Failed(string why, string host, CoopDoes does, Action again)
        {
            return InMain(CoopWords.Failed(why, host, again == null ? CoopDoes.Nothing : does), again);
        }

        // The same, when the host has gone or has ended it.
        public static bool Gone(string why) => InMain(CoopWords.HostGone(why), null);

        static bool InMain(CoopQuestion ask, Action again)
        {
            if (!sAble || Coop.PanelOpen || !(sAt == sMain || (sAt == null && sMain.Shows))) return false;
            try { Ask(sMain, ask); sAgain = ask.Yes == "" ? null : again; return true; }
            catch (Exception e) { Broke(e); return false; }
        }
    }

    // When it breaks, everything is in the F8 menu, as it was before.
    sealed class CoopScreensFeature : Feature
    {
        public CoopScreensFeature() { CoopScreens.Broke = Broke; }
        public override FeatureId Is => FeatureId.CoopMenu;
        public override When Runs => When.Always;
        public override string WithoutPatches => "Co-op is only in the F8 menu, and not in the game's own";
        public override void Patch(PatchSet patches) { CoopScreens.Patch(patches.Of(typeof(CoopScreens))); }
        public override void Begin(int visit) { CoopScreens.Begin(); }
        public override void Update() { CoopScreens.Update(); }
        public override void End() { CoopScreens.LetGo(); }
    }
}
