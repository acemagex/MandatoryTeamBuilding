// Test only: CO-OP in the game's menus (src/Menu/), as a player uses it with the keys and with the mouse, with a picture of each page. For -Board: the
// main menu before the career is loaded, and the pause menu in its shift, with the stand-in connected. And for -ToMenu the way back to the host's ship.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ShipCoop
{
    static class CoopPageTest
    {
        const string Ours = "Button - CO-OP";
        static readonly Vector4 sPauseFrame = new Vector4(316, 218, 1880, 1040);   // in a ship and in the Hab
        static bool sBackKey;   // the game's key for going back worked before our page was opened

        internal static string Passed(bool yes) { return ". RESULT " + (yes ? "PASS" : "FAIL"); }
        static string Line(string text) { return text.Replace("\n", " / "); }
        static IEnumerator Shot(string folder, string name) { ScreenCapture.CaptureScreenshot(Path.Combine(folder, "coop-" + name + ".png")); yield return null; yield return null; }
        internal static Button[] Buttons() { return Resources.FindObjectsOfTypeAll<Button>().Where(b => b.name == Ours && b.isActiveAndEnabled).ToArray(); }

        // One press, as soon as the page takes any.
        static IEnumerator Press(MenuPress press)
        {
            MenuKeys.Test = press;
            for (var until = Time.realtimeSinceStartup + 3; MenuKeys.Test != null && Time.realtimeSinceStartup < until; ) yield return null;
            MenuKeys.Test = null;
            yield return null; yield return null;
        }

        static readonly MenuPress sDown = new MenuPress { Down = 1 }, sRight = new MenuPress { Across = 1 }, sLeft = new MenuPress { Across = -1 }, sTab = new MenuPress { Tab = 1 }, sYes = new MenuPress { Yes = true }, sNo = new MenuPress { No = true };

        // On our button, as the game's own script for the keys presses one.
        static IEnumerator Open(Action<string> say, string where)
        {
            for (var until = Time.realtimeSinceStartup + 10; !CoopScreens.Shows && Time.realtimeSinceStartup < until; ) yield return null;
            var all = Buttons();
            if (all.Length != 1 || !CoopScreens.Shows) { say("CO-OP in the " + where + ": " + all.Length + " buttons, and a player can press it " + CoopScreens.Shows + Passed(false)); yield break; }
            sBackKey = BackButtonService.Instance.Enabled;
            all[0].onClick.Invoke();
            yield return Steps.Seconds(1.5f);   // for the picture: everything has come to rest
        }

        // Where a part is on the screen, as if that were 1080 high: left, top, right, bottom.
        static Vector4 At(Component part)
        {
            var canvas = part.GetComponentInParent<Canvas>().rootCanvas; var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var corners = new Vector3[4]; ((RectTransform)part.transform).GetWorldCorners(corners);
            Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]), high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            return new Vector4(low.x, Screen.height - high.y, high.x, Screen.height - low.y) * (1080f / Screen.height);
        }

        // The page is there with the rows it should have, at the place of the game's options, and all of it can be seen.
        static void Look(Coop coop, string what, Vector4 frame, Action<string> say)
        {
            if (!CoopScreens.Open) { say("CO-OP PAGE, " + what + ": it isn't open" + Passed(false)); return; }
            var page = CoopScreens.Page; var rows = CoopScreens.Cursor.Rows.Skip(CoopScreens.Cursor.Top).Take(CoopCursor.Fits).ToArray(); var says = page.Says.Split('\n');
            var back = page.Root.GetComponentsInChildren<Image>().First(i => i.name == "Background" && i.transform.parent.name == "Group"); var at = At(back);
            var clear = 1f; foreach (var group in back.GetComponentsInParent<CanvasGroup>()) clear *= group.alpha;
            var texts = page.Root.GetComponentsInChildren<TextMeshProUGUI>().Where(t => t.isActiveAndEnabled && t.text.Trim() != "").ToArray();
            var cut = texts.Where(t => t.isTextTruncated || t.isTextOverflowing && t.overflowMode == TextOverflowModes.Ellipsis).Select(t => t.text).ToArray();
            var scripts = page.Root.GetComponentsInChildren<MonoBehaviour>(true).Where(m => m != null && !GameCopy.Stays(m) && !(m is BaseRaycaster)).Select(m => m.GetType().Name).Distinct().ToArray();
            var lit = CoopScreens.Cursor.Row == null || page.Lit(CoopScreens.Cursor.At - CoopScreens.Cursor.Top);
            var good = says.Length == rows.Length && rows.Select((r, i) => says[i].StartsWith(r.Name)).All(y => y);
            var placed = Mathf.Abs(at.x - frame.x) < 4 && Mathf.Abs(at.y - frame.y) < 4 && Mathf.Abs(at.z - frame.z) < 4 && Mathf.Abs(at.w - frame.w) < 4;
            say("CO-OP PAGE, " + what + ": " + rows.Length + " rows: " + string.Join(" | ", says) + ". Below: " + Line(page.About) + ". Its frame is at " + at.ToString("F0") + " and the game's at " + frame.ToString("F0") + ", seen " + clear.ToString("F2")
                + ", cut off: " + (cut.Length == 0 ? "nothing" : string.Join(", ", cut)) + ", scripts of the game on it: " + (scripts.Length == 0 ? "none" : string.Join(", ", scripts)) + ", the chosen row can be seen: " + lit
                + Passed(good && placed && lit && clear > 0.99f && cut.Length == 0 && scripts.Length == 0 && page.About != "" && EventSystem.current.currentSelectedGameObject == null));
        }

        // How bright the yellow bar at the top of the pause menu is on the screen, 0 to 1. It lies behind every page there, and is in the dark behind the game's own.
        static float sBright, sAlone, sOurs;
        static IEnumerator Bar(Coop coop)
        {
            sBright = -1; coop.StartCoroutine(Measure());   // in a coroutine of its own: a test's steps only go on in the next frame
            for (var until = Time.realtimeSinceStartup + 5; sBright < 0 && Time.realtimeSinceStartup < until; ) yield return null;
        }

        static IEnumerator Measure()
        {
            yield return new WaitForEndOfFrame();
            var picture = ScreenCapture.CaptureScreenshotAsTexture();
            sBright = picture.GetPixel(picture.width * 900 / 1920, picture.height * (1080 - 100) / 1080).grayscale;   // nothing is written there
            UnityEngine.Object.Destroy(picture);
        }

        // What we write under the player's money, and how many of its letters are drawn.
        static void Money(string where, bool together, Action<string> say)
        {
            var lines = Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().Where(t => t.name == "Ship Co-op line" && t.isActiveAndEnabled && t.text != "").ToArray();
            say("UNDER THE MONEY in the " + where + ": " + string.Join(" | ", lines.Select(t => t.text + " (" + CrewTest.Drawn(t) + " letters drawn)").ToArray())
                + Passed(lines.Length > 0 && lines.All(t => CrewTest.Drawn(t) > 0) && lines.Any(t => t.text == CoopWords.GoesOn) == together && lines.Any(t => t.text.StartsWith(CoopWords.Button))));
        }

        // Where everybody is, by the crew's rows. here: what this player's says.
        static void Places(string where, string here, Action<string> say)
        {
            var rows = CoopScreens.Cursor.Rows.Where(r => r.Suit >= 0).ToArray(); var me = rows.Where(r => r.Tag.StartsWith("You")).ToArray(); var ship = where == "pause menu";
            say("WHERE they are, by the page in the " + where + ": " + string.Join(", ", rows.Select(r => r.Name + ": " + r.Says).ToArray())
                + Passed(rows.Length > 1 && me.Length == 1 && me[0].Says == here && rows.All(r => (r.Says == "In the ship") == ship) && CoopScreens.Page.Says.Contains(here)));
        }

        // Down to the first row that does this. False: there is none.
        static IEnumerator Down(CoopDoes does)
        {
            for (var i = 0; i < CoopScreens.Cursor.Rows.Length && CoopScreens.Cursor.Row != null && CoopScreens.Cursor.Row.Does != does; i++) yield return Press(sDown);
        }

        // Closed with the key for going back, and the game's menu is the game's again.
        static IEnumerator Back(string where, Action<string> say)
        {
            yield return Press(sNo);
            yield return Steps.Seconds(1.5f);
            var chosen = EventSystem.current.currentSelectedGameObject;
            say("BACK in the " + where + ": page open " + CoopScreens.Open + ", CO-OP there " + CoopScreens.Shows + ", chosen " + (chosen == null ? "nothing" : chosen.name) + ", the game's key for going back works " + BackButtonService.Instance.Enabled + ", and did before " + sBackKey
                + Passed(!CoopScreens.Open && CoopScreens.Shows && chosen != null && chosen.name == Ours && BackButtonService.Instance.Enabled == sBackKey));
        }

        // The mouse would click this button if it were over it.
        static bool Reached(Button button) { return Reached(button, out _); }

        // mouse: over the middle of it, with what lies on top there.
        internal static bool Reached(Button button, out PointerEventData mouse)
        {
            var at = At(button); var hits = new List<RaycastResult>();
            mouse = new PointerEventData(EventSystem.current) { position = new Vector2((at.x + at.z) / 2, 1080 - (at.y + at.w) / 2) * (Screen.height / 1080f) };
            EventSystem.current.RaycastAll(mouse, hits);
            if (hits.Count > 0) mouse.pointerCurrentRaycast = mouse.pointerPressRaycast = hits[0];
            return hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(button.transform);
        }

        public static IEnumerator Main(Coop coop, string folder, Action<string> say)
        {
            for (var until = Time.realtimeSinceStartup + 10; !CoopScreens.Shows && Time.realtimeSinceStartup < until; ) yield return null;
            var ours = Buttons().FirstOrDefault();
            if (ours == null) { say("CO-OP in the main menu: no button" + Passed(false)); yield break; }
            var column = ours.transform.parent.Cast<Transform>().Where(t => t.gameObject.activeSelf).ToArray(); var place = Array.IndexOf(column, ours.transform); var last = At(column.Last()).w;
            say("CO-OP in the main menu: " + string.Join(", ", column.Select(b => b.name.Replace("Button - ", "")).ToArray()) + ". The last one ends at " + last.ToString("F0") + " of 1080" + Passed(place > 0 && column[place - 1].name == "Button - FREE PLAY" && last < 1060));

            var frame = new Vector4(406, 219, 1848, 1001);
            var reached = Reached(ours);
            yield return Open(say, "main menu");
            Look(coop, "main menu, crew", frame, say);
            yield return Shot(folder, "main-crew");
            say("BESIDE the page: the mouse reached CO-OP before " + reached + ", now " + Reached(ours) + ", and it is still in sight " + ours.isActiveAndEnabled + Passed(reached && !Reached(ours) && ours.isActiveAndEnabled));

            yield return Press(sTab);
            Look(coop, "main menu, rules", frame, say);
            yield return Shot(folder, "main-rules");
            yield return Rules(coop, say);

            yield return Press(sTab);
            Look(coop, "main menu, yours", frame, say);
            yield return Shot(folder, "main-yours");
            yield return Mouse(coop, say);
            yield return Back("main menu", say);
            say("AFTER the page: the mouse reaches CO-OP " + Reached(ours) + Passed(Reached(ours)));

            // A question over it, as after an invite that came to nothing. Its Yes does what it was given, once.
            var again = 0;
            var there = CoopScreens.Failed("Couldn't join: the session is full (4 players).", "Sam", CoopDoes.Join, () => again++);
            yield return Steps.Seconds(0.5f);
            yield return Shot(folder, "main-question");
            var asked = CoopScreens.Asking;
            yield return Press(sYes);
            yield return Steps.Seconds(0.5f);
            say("QUESTION in the main menu: there " + there + ", asked " + asked + ", tried again " + again + " times, gone " + !CoopScreens.Asking + ", page open " + CoopScreens.Open + Passed(there && asked && again == 1 && !CoopScreens.Asking && !CoopScreens.Open && CoopScreens.Shows));
            yield return Quick(say);
        }

        // The second half of a double click comes as the question has just opened under it. And whoever accepts another invite isn't asked about the one before any more.
        // One click on Yes or No of the question, as a mouse does it: down in one frame, up in the next. Nothing, when there is no question.
        static IEnumerator Click(bool yes)
        {
            if (CoopScreens.Box == null) yield break;
            Ui.TestMouse = yes ? CoopScreens.Box.YesAt : CoopScreens.Box.NoAt; Ui.TestDown = Ui.TestHeld = true; yield return null;
            Ui.TestDown = Ui.TestHeld = false; yield return null;
        }

        static IEnumerator Quick(Action<string> say)
        {
            yield return Steps.Seconds(1);
            var again = 0; var from = Time.unscaledTime;
            CoopScreens.Failed("Couldn't join: the session is full (4 players).", "Sam", CoopDoes.Join, () => again++);
            for (var i = 0; i < 6; i++) yield return null;   // the few frames in which nothing counts at all are over
            if (!CoopScreens.Asking) { say("DOUBLE CLICK: no question" + Passed(false)); yield break; }
            var after = Time.unscaledTime - from;
            yield return Click(true);
            var early = again; var stays = CoopScreens.Asking;
            yield return Steps.Seconds(0.6f);
            var later = CoopScreens.Asking;
            yield return Click(true);
            Ui.TestMouse = null;
            say("DOUBLE CLICK on a question that has just opened: after " + after.ToString("F2") + " s it tried again " + early + " times and stayed " + stays + ", 0.6 s later it was still there " + later + ", and after another click it tried again " + again + " times, gone " + !CoopScreens.Asking
                + (after < 0.4f ? Passed(early == 0 && stays && later && again == 1 && !CoopScreens.Asking) : ". This PC was too slow for it. RESULT NONE"));

            yield return Steps.Seconds(1);
            var not = 0; CoopScreens.Failed("Couldn't join: the session is full (4 players).", "Sam", CoopDoes.Join, () => not++);
            yield return Steps.Seconds(0.6f);
            var up = CoopScreens.Asking;
            yield return Click(false);
            Ui.TestMouse = null;
            say("NO with the mouse: asked " + up + ", gone " + !CoopScreens.Asking + ", tried again " + not + " times, CO-OP there " + CoopScreens.Shows + Passed(up && !CoopScreens.Asking && not == 0 && CoopScreens.Shows));

            yield return Steps.Seconds(1);
            var old = 0; var there = CoopScreens.Failed("Couldn't join: the session is full (4 players).", "Sam", CoopDoes.Join, () => old++);
            yield return Steps.Seconds(0.5f);
            var asked = CoopScreens.Asking;
            CoopScreens.Anew();   // as Coop.JoinSteam does
            yield return Steps.Seconds(0.5f);
            say("ANOTHER INVITE while a question is open: there " + there + ", asked " + asked + ", gone " + !CoopScreens.Asking + ", tried again " + old + " times, CO-OP there " + CoopScreens.Shows + Passed(there && asked && !CoopScreens.Asking && old == 0 && CoopScreens.Shows));
        }

        // The game's own options are open beside the main menu, which stays in sight. Ours can't open over them, and is there again once they are closed.
        public static IEnumerator Beside(Action<string> say)
        {
            var ours = Buttons().FirstOrDefault(); var back = BackButtonService.Instance.Enabled;
            if (ours == null) { say("CO-OP beside the options: no button" + Passed(false)); yield break; }
            var reached = Reached(ours);
            ours.onClick.Invoke();
            yield return Steps.Seconds(0.5f);
            say("CO-OP beside the main menu's options: the mouse reaches it " + reached + ", a press opens the page " + CoopScreens.Open + ", a player can press it " + CoopScreens.Shows + ", the game's key for going back " + BackButtonService.Instance.Enabled + ", and did before " + back
                + Passed(!CoopScreens.Open && !CoopScreens.Shows && BackButtonService.Instance.Enabled == back));
        }

        public static void Again(Action<string> say)
        {
            say("CO-OP after the main menu's options: a player can press it " + CoopScreens.Shows + ", the game's key for going back works " + BackButtonService.Instance.Enabled + Passed(CoopScreens.Shows && BackButtonService.Instance.Enabled));
        }

        // A switch and a slider, one step and back, with the keys. Everything is as the player had it afterwards.
        static IEnumerator Rules(Coop coop, Action<string> say)
        {
            foreach (var onOff in new[] { true, false })
            {
                for (var i = 0; i < CoopScreens.Cursor.Rows.Length && (CoopScreens.Cursor.Row.Dial == null || CoopScreens.Cursor.Row.Dial.OnOff != onOff); i++) yield return Press(sDown);
                var row = CoopScreens.Cursor.Row; var dial = row == null ? null : row.Dial;
                if (dial == null || dial.OnOff != onOff) { say("RULE with the keys: no " + (onOff ? "switch" : "slider") + Passed(false)); continue; }
                var was = dial.Own; var up = onOff || was < dial.Most;
                yield return Press(up ? sRight : sLeft);
                yield return Steps.Seconds(0.4f);
                var now = dial.Own; var shows = CoopScreens.Cursor.Row.Says;
                yield return Press(up ? sLeft : sRight);
                yield return Steps.Seconds(0.4f);
                say("RULE with the keys, " + dial.Name + ": " + was + ", then " + now + " (" + shows + "), then " + dial.Own + Passed(now != was && dial.Own == was));
            }
        }

        // Over a row, and one click on it. Then once more, so that it is as before.
        static IEnumerator Mouse(Coop coop, Action<string> say)
        {
            var row = Array.FindIndex(CoopScreens.Cursor.Rows, r => r.Does == CoopDoes.Chat); var was = Talk.On.Value;
            if (row < 0) { say("MOUSE: no row for the chat" + Passed(false)); yield break; }
            Ui.TestMouse = new Vector3(2, 2); yield return null; yield return null;
            Ui.TestMouse = CoopScreens.Page.Middle(row - CoopScreens.Cursor.Top); yield return null; yield return null;
            var chosen = CoopScreens.Cursor.At == row;
            Ui.TestDown = true; yield return null; Ui.TestDown = false; yield return null;
            var clicked = Talk.On.Value;
            Ui.TestDown = true; yield return null; Ui.TestDown = false; yield return null;
            Ui.TestMouse = null;
            say("MOUSE over the chat's row: chosen " + chosen + ", " + was + ", after a click " + clicked + ", after another " + Talk.On.Value + Passed(chosen && clicked != was && Talk.On.Value == was));
            Talk.On.Value = was;
        }

        // With the pause menu open, hosting.
        public static IEnumerator Pause(Coop coop, string folder, Action<string> say)
        {
            var state = GameSession.CurrentGameState; var others = coop.CoopNow().Others;
            Money("pause menu", true, say);
            yield return Bar(coop); sAlone = sBright; sOurs = -1;
            yield return Open(say, "pause menu");
            if (!CoopScreens.Open) yield break;
            Look(coop, "pause menu, crew", sPauseFrame, say);
            Places("pause menu", "In the ship", say);
            yield return Shot(folder, "pause-crew");
            yield return Bar(coop); sOurs = sBright;
            say("THE CREW on it: " + others.Length + " others, " + string.Join(", ", others) + Passed(others.Length > 0 && others.All(o => CoopScreens.Page.Says.Contains(o))));

            yield return Down(CoopDoes.End);
            yield return Press(sYes);
            yield return Steps.Seconds(0.5f);
            yield return Shot(folder, "pause-question");
            var asked = CoopScreens.Asking; var about = asked ? CoopScreens.Box.Asks.Title + " " + Line(CoopScreens.Box.Asks.Text) : "nothing";
            yield return Press(sNo);
            say("END SESSION asks first: " + about + ". After NO the page is open " + CoopScreens.Open + ", still hosting " + (coop.Session != null && coop.Session.IsHost) + Passed(asked && !CoopScreens.Asking && CoopScreens.Open && coop.Session != null && coop.CoopNow().Others.Length == others.Length));
            yield return Back("pause menu", say);
            say("The pause menu is still open " + PauseMenuController.Instance.IsShowing + ", the game was in " + state + " and is in " + GameSession.CurrentGameState + ". A message had to say that it goes on: " + RunsOn.ToldMenu + Passed(PauseMenuController.Instance.IsShowing && GameSession.CurrentGameState == state && !RunsOn.ToldMenu));
        }

        // Right after it, with the game's own options open in the same place: as dark behind ours as behind those. And CO-OP can't be pressed over them, whatever calls it.
        public static IEnumerator Options(Coop coop, Action<string> say)
        {
            yield return Bar(coop); var theirs = sBright;
            say("DARK behind the page: the bar at the top is at " + sOurs.ToString("F2") + ", behind the game's options at " + theirs.ToString("F2") + ", and at " + sAlone.ToString("F2") + " with neither"
                + Passed(sAlone > 0.5f && theirs > 0 && theirs < sAlone / 2 && Mathf.Abs(sOurs - theirs) < 0.03f));
            var ours = Buttons().FirstOrDefault(); if (ours != null) ours.onClick.Invoke();
            yield return null; yield return null;
            say("CO-OP over the game's options: a player can press it " + CoopScreens.Shows + ", and it opened " + CoopScreens.Open + Passed(ours != null && !CoopScreens.Shows && !CoopScreens.Open));
        }

        // And closed again.
        public static IEnumerator After(Coop coop, Action<string> say)
        {
            yield return Bar(coop);
            say("AFTER the game's options: a player can press CO-OP " + CoopScreens.Shows + ", the bar is at " + sBright.ToString("F2") + Passed(CoopScreens.Shows && Mathf.Abs(sBright - sAlone) < 0.03f));
        }

        // The same menu in the Hab, where the game shows it with other buttons.
        public static IEnumerator Hab(Coop coop, string folder, Action<string> say)
        {
            const string Where = "Hab's pause menu";
            Money(Where, false, say);
            yield return Bar(coop); var alone = sBright;
            yield return Open(say, Where);
            if (!CoopScreens.Open) yield break;
            Look(coop, Where + ", crew", sPauseFrame, say);
            Places(Where, "In the Hab", say);
            yield return Shot(folder, "hab-crew");
            yield return Bar(coop); var dark = sBright;
            yield return Back(Where, say);
            yield return Bar(coop);
            say("DARK behind the page in the Hab: the bar at the top went from " + alone.ToString("F2") + " to " + dark.ToString("F2") + " and back to " + sBright.ToString("F2") + Passed(alone > 0.5f && dark > 0 && dark < alone / 2 && Mathf.Abs(sBright - alone) < 0.03f));
        }

        static bool Shown(string view) => CrewTest.Views().Contains(view);

        // -ToMenu: a guest without a career comes out of the host's ship onto the page with the careers. CO-OP isn't there (the owner's choice), so what they read begins with the career.
        public static IEnumerator Careers(Coop coop, string folder, Action<string> say)
        {
            for (var until = Time.realtimeSinceStartup + 10; !Shown("ProfileSelectView") && Time.realtimeSinceStartup < until; ) yield return null;
            bool careers = Shown("ProfileSelectView"), menu = Shown("MainMenu"), first = coop.Note.EndsWith(CoopWords.JoinAgain(true));
            yield return Shot(folder, "careers");
            say("OUT OF THE SHIP without a career: the page with the careers " + careers + ", the main menu " + menu + ", a player can press CO-OP " + CoopScreens.Shows + ", and they read of the career first " + first + Passed(careers && !menu && !CoopScreens.Shows && first));
        }

        // A guest with a career comes out of the host's ship right into the main menu. It is only looked at.
        public static IEnumerator AfterShip(Coop coop, string folder, Action<string> say)
        {
            for (var until = Time.realtimeSinceStartup + 10; !CoopScreens.Shows && Time.realtimeSinceStartup < until; ) yield return null;
            yield return Steps.Seconds(2);   // the menu slides in
            var many = Buttons().Length; var first = coop.Note.Contains(CoopWords.JoinAgain(true));
            yield return Shot(folder, "main-after");
            say("CO-OP in the main menu after a ship: " + many + " buttons, and a player can press it " + CoopScreens.Shows + ", the page with the careers " + Shown("ProfileSelectView") + ", they are told to choose a career " + first + Passed(many == 1 && CoopScreens.Shows && !first));
        }

        // -ToMenu: a guest in the main menu, out of the host's ship, presses GO THERE. When that can't be shown, they come back as before, so that the rest of the run has something to look at.
        public static IEnumerator GoThere(Coop coop, string folder, Action<string> say)
        {
            yield return Open(say, "main menu");
            yield return Down(CoopDoes.GoThere);
            yield return Shot(folder, "main-gothere");
            var row = CoopScreens.Cursor.Row; var there = CoopScreens.Open && row != null && row.Does == CoopDoes.GoThere; var old = coop.Session;
            say("GO THERE: " + (there ? row.Name + ", " + row.Button + ". " + Line(row.About) : "no such row, page open " + CoopScreens.Open) + Passed(there));
            var host = CoopScreens.Cursor.Rows.FirstOrDefault(r => r.Suit == 0);
            say("THE HOST, seen from outside their ship: " + (host == null ? "no row" : host.Name + ": " + host.Says) + Passed(host != null && host.Says == "In the ship"));
            if (there) yield return Press(sYes);
            yield return Steps.Seconds(1);
            if (there && coop.Session != null && coop.Session != old) yield break;
            say("GO THERE: it didn't join again" + Passed(false));
            coop.Disconnect();
            yield return Steps.Seconds(2);
            coop.Connect(false, null);
        }
    }
}
