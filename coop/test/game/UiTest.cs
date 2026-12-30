// Test only. The F8 menu in the game's look, its settings reaching the others, the chat both ways and the test list,
// with a screenshot of each in BepInEx\ShipCoop\shots for a person to look at.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using TMPro;
using UnityEngine;

namespace ShipCoop
{
    static class UiTest
    {
        static string Verdict(bool good) { return ". RESULT " + (good ? "PASS" : "FAIL"); }
        static string sRole;

        static void Shot(string what)
        {
            try
            {
                var folder = Path.Combine(BepInEx.Paths.BepInExRootPath, "ShipCoop" + Path.DirectorySeparatorChar + "shots");
                Directory.CreateDirectory(folder);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, sRole + "-" + what + ".png"));
            }
            catch (Exception) { }
        }

        static void Order(Coop coop, int order) { coop.Session.Send(Msg.Mark, new Mark { Visit = coop.Visit, On = true, At = new RopeEnd { Part = ulong.MaxValue, Point = new Vec(), Normal = new Vec(order, 0, 0) } }.ToBytes()); }

        // How high a page of the menu is and how high it is shown. Every screen counts as 1080 high, whatever its size, and a page may take 1000.
        // From where its lower edge is on the screen, not from what the menu says about itself. tooLong: a page that has to get smaller.
        static void Fits(Coop coop, string page, bool tooLong, Action<string> say)
        {
            var sheet = coop.MenuSheet; var shown = (Screen.height - sheet.Bottom) * 1080 / Screen.height - 40;
            say("MENU " + page + ": " + sheet.Height.ToString("F0") + " high, shown at " + (shown / sheet.Height * 100).ToString("F0") + "%, " + shown.ToString("F0") + " high. Bottom at " + sheet.Bottom.ToString("F0") + " of " + Screen.height + " pixels"
                + (tooLong && sheet.Height <= 1000 ? ". RESULT NOTHING, it isn't too long" : Verdict(sheet.Bottom >= 0 && Mathf.Abs(shown - Mathf.Min(sheet.Height, 1000)) < 2)));
        }

        public static IEnumerator Run(Coop coop, bool host, Action<string> say)
        {
            yield return Menu(coop, host, say);
            yield return Chatting(coop, say);
            yield return Reporting(coop, "playing", "The hook let go of the panel", say);
            yield return Reporting(coop, "playing", "", say);
            yield return Boxes(coop, say);
        }

        // F9 with its box, as the player uses it: Enter with words, or Esc for none. The report is on the disk before they are done, and a second press does nothing.
        static IEnumerator Reporting(Coop coop, string where, string words, Action<string> say)
        {
            yield return Steps.Seconds(5.5f);   // no report sooner after another
            var box = coop.ReportBox; coop.LastReport = null;
            Func<string> newest = () => Directory.Exists(coop.ReportFolder) ? Directory.GetFiles(coop.ReportFolder).OrderBy(f => f, StringComparer.Ordinal).LastOrDefault() : null;
            var before = newest();
            coop.Report(null, true);
            yield return null;
            var open = box.Open && Talk.Typing && Controls.AreOff && KeysRest();
            box.Test = words == "" ? "never mind" : words;
            yield return Steps.Seconds(5.5f);
            var early = newest(); var saved = early != before && early != null && !File.ReadAllText(early).StartsWith("What happened");
            coop.Report(null, true);
            yield return null;
            var same = box.Open && box.Text == (words == "" ? "never mind" : words) && newest() == early;
            Shot("report-" + where);
            yield return Steps.Seconds(0.3f);
            box.Test = words == "" ? "" + Ui.Esc : "\r";
            for (var until = Time.realtimeSinceStartup + 5; Time.realtimeSinceStartup < until && coop.LastReport == null; ) yield return null;
            yield return null;
            var top = coop.LastReport == null ? "no report" : File.ReadAllLines(coop.LastReport)[0]; var on = !Controls.AreOff && !KeysRest();
            say("REPORT box, " + where + ", " + (words == "" ? "Esc" : "Enter") + ": open with the controls off " + open + ", saved while typing " + saved + ", a second press does nothing " + same + ", in the game's look " + box.GameLook + ", then gone " + !box.Open + ", controls on " + on + ". The report begins with: " + top
                + Verdict(open && saved && same && !box.Open && on && (words == "" ? top.StartsWith(Plugin.Name) : top == "What happened: " + words)));
        }

        // Whether none of the game's keys act. It has a set of them for the ship and others for its menus, and a letter may be in any.
        static bool KeysRest()
        {
            var sets = LynxControls.AllPlayerActionSetTypes.Select(t => LynxControls.Instance.TryGetLoadedActionSet(t)).Where(s => s != null).ToArray();
            return sets.Length > 0 && sets.All(s => !s.Enabled);
        }

        // What stands on the helmet display: messages, the other one's name, and the box of a connection that is lost, which only this PC is made to believe.
        static IEnumerator Boxes(Coop coop, Action<string> say)
        {
            var other = coop.Session == null ? null : coop.Session.Others().FirstOrDefault();
            if (other == null || !coop.OnDisplay) { say("BOXES: NOT TESTED, " + (other == null ? "nobody else is here" : "the display is off") + ". RESULT SKIP"); yield break; }
            const string died = "A test: somebody died here", plain = "A test: an ordinary message, long enough for a second line on the helmet display";
            coop.Tell(died, 8, true); coop.Tell(plain, 8);
            coop.LinkChanged(other.Id, other.Name, "a test");
            yield return Steps.Seconds(0.5f);
            var lost = Hud.Says("CO-OP LINK LOST"); var signal = Hud.Says(Coop.NoSignal); var says = coop.LinkSays; var told = Hud.Says(died) && Hud.Says(plain);
            Hud.Where(died, out var first); Hud.Where(plain, out var second);
            Shot("boxes-lost");
            yield return Steps.Seconds(0.3f);
            coop.LinkChanged(other.Id, other.Name, null);
            yield return Steps.Seconds(0.5f);
            Shot("boxes");
            var gone = !Hud.Says("CO-OP LINK LOST") && !Hud.Says(Coop.NoSignal);
            var apart = Hud.SizeOf("one\ntwo", 14, 400).y - Hud.SizeOf("one", 14, 400).y;
            say("BOXES: messages " + told + ", one under the other from " + first.y.ToString("F0") + " to " + second.yMax.ToString("F0") + ", the lines of a long one " + apart.ToString("F1") + " apart, in the display's font " + Hud.OwnFont + Verdict(told && apart > 16 && Hud.OwnFont && second.y >= first.yMax && first.y >= 184));
            say("BOXES: a lost connection: \"" + says + "\", the box " + lost + ", at the name " + signal + ", gone afterwards " + gone + Verdict(lost && signal && gone));
            yield return Steps.Seconds(0.3f);
        }

        // The F8 menu alone. Run V 96 does only this, in Free Play.
        public static IEnumerator Menu(Coop coop, bool host, Action<string> say)
        {
            sRole = host ? "host" : "guest";
            var font = Ui.Font("SemiBold");
            say("UI as " + sRole + ": the game's font " + (font == null ? "not found" : font.name) + Verdict(font != null));

            // The menu, each tab.
            coop.PanelOpen = true; coop.MenuTab = "Session";
            yield return Steps.Seconds(1.5f);
            say("Menu: shown in the game's look " + coop.MenuShown + ", mouse " + Cursor.lockState + (Cursor.visible ? " shown" : " hidden") + Verdict(coop.MenuShown && Cursor.visible));
            Fits(coop, "session", false, say);
            Shot("menu-session");
            yield return Steps.Seconds(0.5f);
            coop.MenuTab = "Settings";
            yield return Steps.Seconds(1);
            Shot("menu-settings");
            yield return Steps.Seconds(0.5f);

            // A rule changed by the host reaches the guest at once.
            if (host)
            {
                var before = coop.RuleChanges;
                coop.Turn(Dials.Throw.Allowed, 0);
                yield return Steps.Seconds(1);
                var off = !Dials.Throw.Allowed.On;
                coop.Turn(Dials.Throw.Allowed, 1);
                yield return Steps.Seconds(1);
                say("Settings: throwing players off then on, sent twice " + (coop.RuleChanges - before == 2) + ", off here " + off + ", on again " + Dials.Throw.Allowed.On + Verdict(coop.RuleChanges - before == 2 && off && Dials.Throw.Allowed.On));
            }
            Fits(coop, "settings", false, say);
            // The sliders, dragged with a stand-in mouse: the host's change goes to the config and to everyone once; a guest can't drag them.
            foreach (var name in new[] { "Push and throw speed", "Tether strength" })
            {
                var push = name[0] == 'P'; var dial = push ? Dials.Throw.Speed : Dials.Tether.Strength;
                var was = dial.Own; var changes = coop.RuleChanges;
                var from = coop.MenuSheet.SliderAt(name, 0.2f); var to = coop.MenuSheet.SliderAt(name, 0.8f);
                if (!host || from == null || to == null) { say("Slider " + name + ": can be dragged " + (from != null) + Verdict(!host && from == null)); continue; }
                Ui.TestMouse = from; Ui.TestDown = Ui.TestHeld = true; yield return null;
                Ui.TestDown = false; yield return null;
                Ui.TestMouse = to; yield return null; yield return null;
                var during = dial.Own; var dragging = coop.MenuSheet.Sliding;
                Ui.TestHeld = false; yield return null; yield return null;
                Ui.TestMouse = null;
                yield return Steps.Seconds(0.7f);
                say("Slider " + name + ": " + was + ", still " + during + " while dragging " + dragging + ", then " + dial.Own + ", counting " + dial.Now + ", sent " + (coop.RuleChanges - changes) + " times" + Verdict(dragging && during == was && dial.Own == (push ? 24 : 160) && dial.Now == dial.Own && coop.RuleChanges == changes + 1));
                Shot(push ? "menu-slider-push" : "menu-slider-tether");
                yield return Steps.Seconds(0.3f);
                coop.Turn(dial, was);
                yield return Steps.Seconds(0.7f);
            }
            // Closing the menu in the middle of a drag changes nothing, also not once it opens again.
            var grab = coop.MenuSheet.SliderAt("Push and throw speed", 0.2f);
            if (host && grab != null)
            {
                var was = Dials.Throw.Speed.Own; var changes = coop.RuleChanges;
                Ui.TestMouse = grab; Ui.TestDown = Ui.TestHeld = true; yield return null;
                Ui.TestDown = false; yield return null;
                var dragging = coop.MenuSheet.Sliding;
                coop.PanelOpen = false; yield return null; yield return null;
                Ui.TestHeld = false; Ui.TestMouse = new Vector3(Screen.width / 2f, Screen.height / 2f, 0);
                yield return Steps.Seconds(0.5f);
                coop.PanelOpen = true;
                yield return Steps.Seconds(0.7f);
                Ui.TestMouse = null;
                say("Slider let go by closing the menu: dragging " + dragging + ", speed " + was + " then " + Dials.Throw.Speed.Own + ", sent " + (coop.RuleChanges - changes) + " times" + Verdict(dragging && Dials.Throw.Speed.Own == was && coop.RuleChanges == changes));
            }
            // The longest page there can be: twelve lines, each as long as a name and the chat allow. Only shown here, never sent.
            var said = Talk.Lines.ToArray();
            var words = string.Concat(Enumerable.Repeat("Cutting the reactor loose, stay clear of the front. ", 5).ToArray()).Substring(0, Chat.Longest);
            for (var i = 0; i < 12; i++) Talk.Lines.Add(new string('W', Wire.MaxName) + ": " + words);
            coop.MenuTab = "Chat";
            yield return Steps.Seconds(1);
            Fits(coop, "chat with twelve long lines", true, say); MayType(coop, "in the ship", true, say);
            Shot("menu-long");
            yield return Steps.Seconds(0.5f);
            Talk.Lines.Clear(); Talk.Lines.AddRange(said);
            yield return Values(coop, say);
            coop.PanelOpen = false;
            yield return Steps.Seconds(1);
            say("Menu closed: mouse " + Cursor.lockState + (Cursor.visible ? " shown" : " hidden") + Verdict(!coop.MenuShown && Cursor.lockState == CursorLockMode.Locked));
        }

        // The button on the chat page is only there where the chat can open. Pressed in the Hab, it opened minutes later, in the next ship.
        static void MayType(Coop coop, string where, bool may, Action<string> say)
        {
            var there = coop.MenuSheet.Root.GetComponentsInChildren<TMP_Text>().Any(t => t.text.StartsWith("SAY SOMETHING"));
            say("Chat page " + where + ": the button to type is " + (there ? "there" : "not there") + Verdict(there == may));
        }

        public static IEnumerator AtHome(Coop coop, Action<string> say)
        {
            coop.PanelOpen = true; coop.MenuTab = "Chat"; yield return Steps.Seconds(1); MayType(coop, "in the Hab", false, say);
            coop.PanelOpen = false; yield return Steps.Seconds(1);
        }

        // The tab with every number that can be tuned, by its own clicks, wheel and keys. A guest can only look.
        static IEnumerator Values(Coop coop, Action<string> say)
        {
            // A player's own number, which nothing in this run needs.
            Dial life = Dials.Blood.Life, most = Dials.Blood.Most, drops = Dials.Blood.Drops, late = Dials.Blood.DropsLate;
            var can = !Dials.List.Following;
            coop.MenuTab = "Values";
            yield return Steps.Seconds(1);
            var tab = coop.MenuValues; var sheet = coop.MenuSheet;
            if (tab == null) { say("VALUES the tab: not there" + Verdict(false)); yield break; }
            var page = tab.Page; var asked = coop.RuleChanges;
            Fits(coop, "values", false, say);
            Shot("menu-values");
            yield return Steps.Seconds(0.5f);
            page.Open(page.Groups.OrderByDescending(g => g.All.Length).First());
            yield return Steps.Seconds(0.7f);
            Fits(coop, "values, the longest group, " + page.Group.Name + " with " + page.Group.All.Length, false, say);
            Shot("menu-values-long");
            yield return Steps.Seconds(0.5f);
            // Units and names have signs of their own, and one that the font doesn't have is a box on the screen.
            var font = Ui.Font("SemiBold");
            var none = new string(Dials.List.All.SelectMany(d => d.Name + d.About + DialPage.Facts(d) + d.Group).Distinct().Where(c => c != ' ' && !font.HasCharacter(c, true)).ToArray());
            say("VALUES signs that the font doesn't have: " + (none == "" ? "none" : none) + Verdict(none == ""));

            page.Open(page.Groups.First(g => g.All.Contains(life)));
            yield return Steps.Seconds(0.7f);
            say("VALUES as " + (can ? "somebody who can change them" : "a guest") + ": a bar to drag " + (sheet.SliderAt(life.Key, 0.5f) != null) + ", a field to type in " + (sheet.FieldAt(life.Key) != null)
                + Verdict((sheet.SliderAt(life.Key, 0.5f) != null) == can && (sheet.FieldAt(life.Key) != null) == can));

            // Searching: the list follows each key, and the field keeps the keyboard.
            var field = sheet.FieldAt("search");
            if (field == null) { say("VALUES search: no field" + Verdict(false)); yield break; }
            yield return Click(field.Value);
            var found = "";
            foreach (var key in "loud") { Ui.TestTyped = "" + key; yield return Steps.Seconds(0.45f); found += " " + page.Found.Length; }
            say("VALUES search \"loud\": found" + found + ", field still typed in " + sheet.Typing + ", searched for \"" + page.Search + "\"" + Verdict(page.Search == "loud" && sheet.Typing && page.Found.Length < Dials.List.All.Length));
            Shot("menu-values-search");
            yield return Steps.Seconds(0.3f);
            Ui.TestTyped = "" + Ui.Esc; yield return null; yield return null;
            Ui.TestMouse = null;
            page.Open(page.Groups.First(g => g.All.Contains(life)));
            yield return Steps.Seconds(0.7f);
            if (!can) yield break;

            // Typing: only Enter counts, and what can't be is refused.
            var usual = life.Own; var number = Dials.Number;
            yield return Click(sheet.FieldAt(life.Key) ?? Vector3.zero);
            Ui.TestTyped = "35"; yield return null; yield return null;
            var typing = sheet.Typing; var during = life.Now;
            Ui.TestTyped = "" + Ui.Esc; yield return null; yield return null;
            var dropped = life.Now == usual && Dials.Number == number && !sheet.Typing;
            yield return Steps.Seconds(0.5f);
            yield return Click(sheet.FieldAt(life.Key) ?? Vector3.zero);
            Ui.TestTyped = "35\r"; yield return null; yield return null;
            var after = life.Now;
            yield return Steps.Seconds(0.7f);
            Shot("menu-values-typed");
            yield return Steps.Seconds(0.3f);
            yield return Click(sheet.FieldAt(life.Key) ?? Vector3.zero);
            Ui.TestTyped = "500\r"; yield return null; yield return null;
            say("VALUES typed 35: " + during + " while typing, dropped by Esc " + dropped + ", " + after + " after Enter. Then 500: " + life.Now + ", \"" + page.Refused + "\"" + Verdict(typing && during == usual && dropped && after == 35 && life.Now == 35 && page.Refused != ""));
            yield return Steps.Seconds(0.5f);
            Shot("menu-values-refused");
            yield return Steps.Seconds(0.3f);

            // The bar, and then the wheel over the row that was chosen by it.
            var from = sheet.SliderAt(most.Key, 0.4f); var to = sheet.SliderAt(most.Key, 0.75f);
            if (from == null || to == null) { say("VALUES bar: not there" + Verdict(false)); yield break; }
            usual = most.Own;
            Ui.TestMouse = from; Ui.TestDown = Ui.TestHeld = true; yield return null;
            Ui.TestDown = false; yield return null;
            Ui.TestMouse = to; yield return null; yield return null;
            during = most.Now; var dragging = sheet.Sliding;
            Ui.TestHeld = false; yield return null; yield return null;
            var dragged = most.Now;
            yield return Steps.Seconds(0.5f);
            for (var i = 0; i < 3; i++) { Ui.TestWheel = 1; yield return null; yield return null; }
            say("VALUES bar of " + most.Name + ": " + during + " while dragging " + dragging + ", then " + dragged + ", after three steps of the wheel " + most.Now + Verdict(dragging && during == usual && Mathf.Abs(dragged - 450) <= most.Step && most.Now == dragged + 3 * most.Step));
            yield return Steps.Seconds(0.5f);

            // Two that go together: neither may pass the other, and both go back at once.
            coop.Turn(drops, 12); coop.Turn(late, 11); page.Choose(late);
            page.Only(true);
            yield return Steps.Seconds(0.7f);
            Shot("menu-values-changed");
            yield return Steps.Seconds(0.3f);
            say("VALUES changed: " + string.Join(", ", page.Found.Select(d => d.Key + " " + d).ToArray()) + ", told " + (coop.RuleChanges - asked) + " times" + Verdict(page.Found.Length == 4 && Dials.List.Tuned == 4 && (coop.Session == null || coop.RuleChanges > asked)));
            var refused = coop.Turn(late, 13);
            var back = coop.Reset(page.Groups.First(g => g.All.Contains(life)).All);
            yield return Steps.Seconds(0.7f);
            Shot("menu-values-reset");
            Ui.TestMouse = null;
            yield return Steps.Seconds(0.3f);
            say("VALUES reset: a pair that doesn't go together \"" + refused + "\", the group " + (back ?? "is back") + ", still changed " + Dials.List.Tuned + Verdict(refused != null && back == null && Dials.List.Tuned == 0));
            page.Only(false);
            yield return Files(coop, page, life, say);
        }

        // What is changed goes into a file, and a set with a name comes back. In a folder of the test's own.
        static IEnumerator Files(Coop coop, DialPage page, Dial life, Action<string> say)
        {
            var folder = TestFolder(Path.Combine(BepInEx.Paths.BepInExRootPath, "ShipCoop")); var file = Path.Combine(folder, SavedValues.FileName);
            coop.KeepValues(folder);
            coop.Turn(life, 45);
            yield return Steps.Seconds(1.2f);
            var written = File.Exists(file) ? File.ReadAllText(file).Trim() : "nothing";
            var said = coop.WithValues(v => v.Save("a test", DateTime.Now)); page.Open(DialView.Sets);
            yield return Steps.Seconds(0.7f);
            Shot("menu-values-sets");
            yield return Steps.Seconds(0.3f);
            var reset = coop.ResetValues();
            yield return Steps.Seconds(1.2f);
            var gone = !File.Exists(file) && life.Now == life.Usual;
            var loaded = coop.WithValues(v => v.Open("a test", DateTime.Now)); var again = life.Now;
            coop.ResetValues();
            yield return Steps.Seconds(1.2f);
            say("VALUES kept: " + written.Replace("\r\n", " / ") + ". " + said + " " + reset + " Gone " + gone + ". " + loaded + " Then " + life.Show(again)
                + Verdict(written.Contains(life.Key + " = 45") && gone && again == 45 && !File.Exists(file) && Dials.List.Tuned == 0));
            page.Open(page.Groups[0]);
        }

        static string TestFolder(string folder)
        {
            var own = Path.Combine(folder, "test-values");
            if (Directory.Exists(own)) Directory.Delete(own, true);
            return own;
        }

        // Writes a file with every value at one end of its limits, and reads it as a start of the game does.
        public static void StartWith(Coop coop, string folder, bool highest)
        {
            var own = TestFolder(folder); var list = Dials.List;
            var saved = new SavedValues(list, own, "a test");
            for (var pass = 0; pass < 2; pass++) foreach (var dial in list.All) if (dial.Sort != Sort.Crew) { list.Turn(dial, highest ? dial.Most : dial.Least); }   // twice, as some fit only after the one they go with
            saved.Write(DateTime.Now);
            list.Reset();
            coop.KeepValues(own);
        }

        // Where a text stands, in pixels from the bottom left: as wide as its letters, and as high as its font.
        static Rect OnScreen(TextMeshProUGUI text)
        {
            var root = text.canvas.rootCanvas; var camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera; var letters = text.textBounds;
            Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, text.transform.TransformPoint(letters.min)), high = RectTransformUtility.WorldToScreenPoint(camera, text.transform.TransformPoint(letters.max));
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        // At the main menu, with the values that StartWith has set: it opens, the player is told, and F8 resets them.
        public static IEnumerator Kept(Coop coop, string folder, Action<string> say)
        {
            sRole = "kept";
            foreach (var highest in new[] { true, false })
            {
                var all = Dials.List.All.Count(d => d.Sort != Sort.Crew); var file = Path.Combine(Path.Combine(folder, "test-values"), SavedValues.FileName);
                if (!highest) StartWith(coop, folder, false);
                yield return Steps.Seconds(3);
                var many = Dials.List.Tuned; var told = coop.TellingOf(" are changed, since today.");
                Shot(highest ? "start-highest" : "start-lowest");
                coop.PanelOpen = true; coop.MenuTab = "Session";
                yield return Steps.Seconds(2);
                Shot(highest ? "menu-highest" : "menu-lowest");
                if (highest)
                {
                    var head = coop.MenuSheet.Root.GetComponentsInChildren<TextMeshProUGUI>().Take(2).Select(OnScreen).ToArray();
                    say("THE TITLE of F8: the name ends at " + head[0].xMax.ToString("F0") + ", the version begins at " + head[1].xMin.ToString("F0") + Verdict(head[0].width > 100 && head[0].xMax + 8 < head[1].xMin));
                }
                yield return Steps.Seconds(0.5f);
                var there = File.Exists(file); var reset = coop.ResetValues();
                yield return Steps.Seconds(1.5f);
                say("KEPT VALUES at their " + (highest ? "highest" : "lowest") + ": " + many + " of " + all + " changed, told " + told + ", at the main menu " + Game.AtMainMenu + ", menu shown " + coop.MenuShown + ". " + reset + " Still changed " + Dials.List.Tuned
                    + ", file gone " + (there && !File.Exists(file)) + Verdict(many > all / 2 && told && Game.AtMainMenu && coop.MenuShown && Dials.List.Tuned == 0 && there && !File.Exists(file)));
                coop.PanelOpen = false;
                yield return Steps.Seconds(0.5f);
            }
            // The crew's card, which a guest has here while the others are in the Hab.
            var missing = CrewScreens.Missing(); CrewScreens.TestSeen = CrewTest.Four(null);
            yield return Steps.Seconds(2);
            var card = CrewScreens.Menu.Says; var panel = HabCrew.Panel; var unseen = CrewTest.Unseen();
            var ours = Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().Where(t => t.gameObject.scene.IsValid() && t.isActiveAndEnabled && t.name == "Ship Co-op text").ToArray(); var hint = ours.FirstOrDefault(t => t.text == CrewWords.JoinFirst);
            var gap = hint == null || ours.Length < 2 ? -1 : (ours.Where(t => t != hint).Min(t => OnScreen(t).yMin) - OnScreen(hint).yMax) * 1080 / Screen.height;
            say("THE HINT under four players: " + gap.ToString("F1") + " of 1080 pixels below the last name" + Verdict(gap >= 7));   // measured from line to line of the font: about 2 as it was, about 11 as it is
            var version = Plugin.MenuLabel == null ? new Rect() : OnScreen(Plugin.MenuLabel);
            say("THE VERSION on the main menu: from " + version.xMin.ToString("F0") + " to " + version.xMax.ToString("F0") + " of " + Screen.width + Verdict(version.width > 100 && version.xMin > 0 && version.xMax < Screen.width - 20));
            Shot("crew-in-the-menu");
            yield return Steps.Seconds(1);
            CrewScreens.TestSeen = null;
            yield return Steps.Seconds(1);
            say("THE CREW'S CARD in the main menu: missing in this game " + (missing == "" ? "nothing" : missing) + ", it said " + card + ", of which can't be seen " + unseen + ", our panel " + panel + ", gone afterwards " + (CrewScreens.Menu.Says == "")
                + Verdict(missing == "" && unseen == "nothing" && card.Split(';').Length == 4 && card.Contains("YOU:") && !panel && CrewScreens.Able && CrewScreens.Menu.Says == ""));
            yield return Reporting(coop, "main menu", "It didn't start", say);   // with nobody connected
        }

        static IEnumerator Click(Vector3 at)
        {
            Ui.TestMouse = at; Ui.TestDown = Ui.TestHeld = true; yield return null;
            Ui.TestDown = Ui.TestHeld = false; yield return null;
        }

        static IEnumerator Chatting(Coop coop, Action<string> say)
        {
            // Typing, as the player would, then sending.
            int sent = Talk.Sent, comms = Talk.InComms, shown = Talk.Shown;
            Talk.Begin();
            yield return null;
            const string line = "Cutting the reactor loose, stay clear of the front"; const float underTheAim = 495;
            var field = Talk.Field; field.Test = line;
            yield return Steps.Seconds(1);
            var rest = KeysRest(); var said = HudSpace.Subtitles();
            Shot("chat-typing");
            yield return Steps.Seconds(0.3f);
            field.Test = string.Concat(Enumerable.Repeat(" and then the next one", Chat.Longest / 10).ToArray());   // as much as goes in, and back to that line
            yield return null; yield return null;
            var full = field.Text.Length == Chat.Longest; var highest = field.Top;
            field.Test = new string('\b', Chat.Longest) + line;
            yield return null; yield return null;
            say("Chat field: open " + Talk.Typing + ", the game's keys rest " + rest + ", in the display's font " + field.GameLook + ", its lower edge at " + field.Low.ToString("F0") + ", the crew's lines up to " + said.ToString("F0") +
                ", full " + full + " with its upper edge at " + highest.ToString("F0") + ", Steam pictures shown " + Talk.Pictured + Verdict(Talk.Typing && rest && field.GameLook && field.Low > said && full && highest < underTheAim && field.Text == line));
            // Somebody who types for help while dying has to see their clock, also while the crew speak and it goes higher.
            OwnDying.Test = () => new Dying { Of = DyingOf.Blood, Near = 0.15f, Left = 12.75f };
            yield return Steps.Seconds(1);
            var dying = DyingScreen.Shown; var clock = DyingScreen.Top; var above = field.Low; said = HudSpace.Subtitles();
            Shot("chat-dying");
            yield return Steps.Seconds(0.3f);
            OwnDying.Test = null;
            say("Chat field while dying: the clock shows " + dying + " up to " + clock.ToString("F0") + ", the field from " + above.ToString("F0") + ", the crew's lines up to " + said.ToString("F0") + Verdict(dying && above > clock && above > said));
            field.Test = "\r";
            for (var until = Time.time + 15; Time.time < until && Talk.InComms <= comms; ) yield return null;   // waits its turn behind the crew's lines
            yield return Steps.Seconds(1.2f);
            say("Chat sent: " + (Talk.Sent - sent) + ", in the comms box " + (Talk.InComms - comms) + ", the field gone " + !Talk.Typing + ", the game's keys act again " + !KeysRest() + Verdict(Talk.Sent == sent + 1 && Talk.InComms > comms && !Talk.Typing && !KeysRest()));
            Shot("chat-sent");
            yield return Steps.Seconds(4);

            // A line from the other player.
            comms = Talk.InComms;
            Order(coop, 10);
            // A line waits for its turn in the comms box, as the crew's do.
            for (var until = Time.time + 15; Time.time < until && (Talk.Shown <= shown + 1 || Talk.InComms <= comms); ) yield return null;
            yield return Steps.Seconds(1.2f);
            say("Chat from the other player: shown " + (Talk.Shown - shown - 1) + ", in the comms box " + (Talk.InComms - comms) + ", last: " + Talk.Lines.LastOrDefault() + Verdict(Talk.Shown > shown + 1 && Talk.InComms > comms));
            Shot("chat-received");
            yield return Steps.Seconds(5);

            coop.PanelOpen = true; coop.MenuTab = "Chat";
            yield return Steps.Seconds(1.2f);
            Shot("menu-chat");
            yield return Steps.Seconds(0.5f);
            coop.PanelOpen = false;
            if (coop.List != null)
            {
                coop.List.Open = true;
                yield return Steps.Seconds(1);
                Shot("checklist");
                yield return Steps.Seconds(0.5f);
                coop.List.Open = false;
            }
            yield return Steps.Seconds(1);
        }
    }
}
