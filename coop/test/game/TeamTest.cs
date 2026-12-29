// Test only. The team in the game's shift breakdown: its rows are on top of the list, say what the shift's news says, and the list has
// room for all rows. With ui=1 also pictures with made-up crews, for a person to look at.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    static class TeamTest
    {
        static string Verdict(bool good) { return ". RESULT " + (good ? "PASS" : "FAIL"); }
        public static double Shown = -1;   // the clone costs this player has by the news on the end screen

        static Share Someone(int player, string name, double salvaged, double destroyed, double pay, int deaths, int kills, int accidents, double own, double kill, bool left = false)
        {
            return new Share { Player = (byte)player, Name = name, Here = !left, Left = left, Salvaged = salvaged, Destroyed = destroyed, Pay = pay, Team = pay, Deaths = deaths, Kills = kills, Accidents = accidents, OwnCost = own, KillCost = kill };
        }

        static IEnumerable<KeyValuePair<string, ShiftNews>> Crews()
        {
            var host = Someone(0, "Host player", 4215300, 184250, 3120775, 1, 1, 1, 150000, 150000);
            var guest = Someone(1, "Second player", 2026250, 912400, 3120775, 3, 0, 2, 300000, 0);
            yield return new KeyValuePair<string, ShiftNews>("two", new ShiftNews { State = ShiftState.Ended, Players = new[] { host, guest } });
            var four = new[] { host, guest, Someone(2, "A player with quite a long name indeed", 1322000, 0, 2010400, 0, 2, 0, 0, 300000), Someone(3, "Fourth", 214000, 1450900, 1104200, 4, 0, 4, 0, 0, true) };
            yield return new KeyValuePair<string, ShiftNews>("four", new ShiftNews { State = ShiftState.Ended, OthersSalvaged = 48200, OthersDestroyed = 12950, Players = four });
            yield return new KeyValuePair<string, ShiftNews>("equal", new ShiftNews { State = ShiftState.Ended, Players = new[] { Someone(0, "Host player", 0, 0, 0, 0, 0, 0, 0, 0), Someone(1, "Second player", 0, 0, 0, 0, 0, 0, 0, 0) } });
            yield return new KeyValuePair<string, ShiftNews>("sixteen", new ShiftNews { State = ShiftState.Ended, OthersSalvaged = 48200, Players = Enumerable.Range(0, Ledger.Most).Select(i => Someone(i < 4 ? i : 255, "Player " + (i + 1), 900000 - i * 50000, i * 1000, 400000, i % 3, 0, i % 3, i < 4 ? i % 3 * 150000 : 0, 0, i > 3)).ToArray() });
        }

        static IEnumerator Picture(string name, Action<string> say)
        {
            var folder = Path.Combine(BepInEx.Paths.BepInExRootPath, "ShipCoop" + Path.DirectorySeparatorChar + "shots");
            Directory.CreateDirectory(folder);
            yield return Steps.Seconds(0.7f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "team-" + name + ".png"));
            say("Picture of the team's rows, " + name + ", " + Screen.width + "x" + Screen.height);
            yield return Steps.Seconds(0.5f);
        }

        // How far the lower edge of a row is above that of what it lies in. Less than nothing: the row sticks out below.
        static float Under(RectTransform row, RectTransform within) { var corners = new Vector3[4]; row.GetWorldCorners(corners); return within.InverseTransformPoint(corners[0]).y - within.rect.yMin; }

        // Pulls the scroll bar all the way down, as a player does to see the rows below the edge. The last one, which is the game's own, has to be in the
        // window as a whole then.
        static IEnumerator ToTheEnd(RectTransform list, float tall, string folder, Action<string> say)
        {
            var window = list.GetComponentInParent<UnityEngine.UI.ScrollRect>(); var bar = window == null ? null : window.verticalScrollbar;
            if (bar == null) { say("The list has no scroll bar" + Verdict(false)); yield break; }
            var frame = window.viewport != null ? window.viewport : (RectTransform)window.transform; var from = bar.value; var shown = bar.gameObject.activeInHierarchy && bar.IsInteractable();
            var wheel = Resources.FindObjectsOfTypeAll<ScrollController>().Where(c => c.isActiveAndEnabled && (UnityEngine.UI.ScrollRect)AccessTools.Field(typeof(ScrollController), "m_ScrollRect").GetValue(c) == window)
                .Select(c => (bool)AccessTools.Field(typeof(ScrollController), "m_UseThisForMouseScroll").GetValue(c) ? "with the wheel too" : "with a controller too").FirstOrDefault() ?? "only by the bar, as far as this can tell";
            bar.value = 0;
            yield return Steps.Seconds(0.5f);
            var last = (RectTransform)list.Cast<Transform>().Last(c => c.gameObject.activeSelf); var corners = new Vector3[4]; last.GetWorldCorners(corners);
            float under = frame.InverseTransformPoint(corners[0]).y - frame.rect.yMin, over = frame.rect.yMax - frame.InverseTransformPoint(corners[1]).y;
            var text = last.GetComponentsInChildren<TMPro.TMP_Text>().Select(x => x.text).FirstOrDefault(x => !string.IsNullOrEmpty(x));
            say("Scrolled to the end, " + wheel + ": the bar can be used " + shown + ", pulled from " + from.ToString("F2") + " to " + window.verticalNormalizedPosition.ToString("F2") + "; the last row, \"" + text + "\", is " + (last.name == "Ship Co-op team" ? "the team's" : "the game's") +
                " and has " + under.ToString("F0") + " of the window below it and " + over.ToString("F0") + " above it" + Verdict(shown && window.verticalNormalizedPosition < 0.01f && under > -tall / 10 && over > -tall / 10));
            CareerTest.Shot(folder, 10);
            yield return Steps.Seconds(1);
            bar.value = 1;
            yield return null;
        }

        // The game's hints for beginners stay over this screen too, until the player has done what they say.
        static string Hints()
        {
            return string.Join(", ", Resources.FindObjectsOfTypeAll<TriggerableTutorialUIPopup>().Where(h => (UnityEngine.Object)AccessTools.Field(typeof(TriggerableTutorialUIPopup), "mPopup").GetValue(h) != null)
                .Select(h => (string)AccessTools.Field(typeof(TriggerableTutorialUIPopup), "m_UIPopupName").GetValue(h) + " of " + h.name).ToArray());
        }

        // Which texts of its row the game turns red for something destroyed, and the red of the words above its bar: for our clone costs. On a row of its
        // own that nobody sees, as the game doesn't say in its code which texts those are.
        static string Reds(PostMissionScreen screen)
        {
            var made = UnityEngine.Object.Instantiate((GameObject)AccessTools.Field(typeof(PostMissionScreen), "m_EntryPrefab").GetValue(screen), screen.transform);
            try
            {
                var entry = made.GetComponent<PostMissionSalvageableUIEntry>(); var texts = made.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true);
                var usual = (DoozyThemePropertyMod[])AccessTools.Field(typeof(PostMissionSalvageableUIEntry), "m_NoQuality").GetValue(entry); var gone = (DoozyThemePropertyMod[])AccessTools.Field(typeof(PostMissionSalvageableUIEntry), "m_DestroyedQuality").GetValue(entry);
                Func<DoozyThemePropertyMod[], string> look = mods => { DoozyUtils.ApplyThemePropertyMods(mods); return mods.Length + " changes: " + string.Join(", ", texts.Select(x => x.name + " \"" + x.text + "\" " + ColorUtility.ToHtmlStringRGBA(x.color)).ToArray()); };
                var above = Resources.FindObjectsOfTypeAll<SalvageIndicatorController>().Where(c => c.gameObject.activeInHierarchy).Select(c => (TMPro.TextMeshProUGUI)AccessTools.Field(typeof(SalvageIndicatorController), "m_DestroyedValueText").GetValue(c)).Where(x => x != null);
                return "a row without a quality, " + look(usual) + "; destroyed, " + look(gone) + "; above the bar " + string.Join(", ", above.Select(x => x.name + " \"" + x.text + "\" " + ColorUtility.ToHtmlStringRGBA(x.color)).ToArray());
            }
            finally { made.SetActive(false); UnityEngine.Object.Destroy(made); }
        }

        // How much room each text of a row has, from the row's own left side: long words are made smaller to fit in it.
        static string Room(RectTransform row)
        {
            var corners = new Vector3[4];
            return row.rect.width.ToString("F0") + " wide: " + string.Join(", ", row.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true).Select(x =>
            {
                x.rectTransform.GetWorldCorners(corners); var parent = x.transform.parent;
                return x.name + " \"" + x.text + "\" in " + parent.name + (parent.GetComponent<UnityEngine.UI.LayoutGroup>() != null ? " (which lays it out)" : "") + " from " + (row.InverseTransformPoint(corners[0]).x - row.rect.xMin).ToString("F0") + " to " + (row.InverseTransformPoint(corners[2]).x - row.rect.xMin).ToString("F0") + ", letters of " + x.fontSize.ToString("F0");
            }).ToArray());
        }

        // At the game's end screen. pictures: also the made-up crews. folder: also scrolls to the end, with a picture there.
        public static IEnumerator Look(bool pictures, int shift, Action<string> say, string folder = null)
        {
            Shown = -1;
            if (shift > 1) say("Counts in shift " + shift + ": deaths " + GameSession.NumDeaths + ", excused " + CloneBill.Excused + ", owed " + CloneBill.Owed + ", owed from before " + CloneBill.Late + ", nothing left over from the shift before" + Verdict(CloneBill.Excused == 0 && CloneBill.Owed == 0 && CloneBill.Late == 0));
            var news = Campaign.Team();
            if (news == null) { say("Shift breakdown: this player worked alone; rows of a team " + TeamScreen.Open + Verdict(!TeamScreen.Open)); yield break; }
            var mine = Campaign.MyShare(news);
            Shown = mine == null ? -1 : mine.OwnCost + mine.KillCost;
            var rows = TeamRank.Rows(news); var best = TeamRank.Best(rows); var worst = TeamRank.Worst(rows);
            say("The team: " + string.Join("; ", rows.Select(p => p.Name + (p.Left ? " (left)" : "") + " worth " + TeamRank.Worth(p).ToString("N0") + ", deaths " + p.Deaths + ", kills " + p.Kills + ", accidents " + p.Accidents + ", own clones " + p.OwnCost.ToString("N0") + ", clones of kills " + p.KillCost.ToString("N0")).ToArray()) +
                ". Best: " + (best == null ? "nobody" : best.Name) + ", worst: " + (worst == null ? "nobody" : worst.Name));
            var want = string.Join("; ", TeamScreen.Lines(news).Select(l => l.Name + " | " + l.Tally + " | " + l.Money).ToArray());
            say("Shift breakdown: " + TeamScreen.Said + "; should be " + want + Verdict(TeamScreen.Open && TeamScreen.Said == want));
            var screen = Resources.FindObjectsOfTypeAll<PostMissionScreen>().First(s => s.gameObject.scene.IsValid());
            var list = (RectTransform)AccessTools.Field(typeof(PostMissionScreen), "m_SalvageList").GetValue(screen);
            float tall = (float)AccessTools.Field(typeof(PostMissionScreen), "m_EntrySize").GetValue(screen), gap = (float)AccessTools.Field(typeof(PostMissionScreen), "m_Spacing").GetValue(screen);
            var ours = TeamScreen.Lines(news).Length; var first = list.childCount == 0 ? "nothing" : list.GetChild(0).name;
            // The game's code makes the list as high as so many equal rows, but on the screen it is as high as its rows really are: about 52 with money and
            // 39 without. So what counts is where the last one ends.
            var last = list.Cast<Transform>().LastOrDefault(c => c.gameObject.activeSelf); var under = last == null ? 0 : Under((RectTransform)last, list);
            say("Its list: " + list.childCount + " rows, " + ours + " of the team, the first is " + first + ", " + list.rect.height.ToString("F0") + " high, and the last one ends " + under.ToString("F0") + " above its lower edge" +
                Verdict(first == "Ship Co-op team" && list.childCount >= ours && under > -tall / 10 && under < tall));
            var window = list.GetComponentInParent<UnityEngine.UI.ScrollRect>();   // with more players the list may be higher than what is seen of it
            say(window == null ? "The list can't be scrolled" : "The list can be scrolled " + window.vertical + ", and " + ((RectTransform)(window.viewport != null ? window.viewport : window.transform)).rect.height.ToString("F0") + " of it are seen, " + (ours * (tall + gap)).ToString("F0") + " are the team's");
            if (folder != null && list.childCount > 1) { say("The game's hints that are shown here: " + Hints()); say("The game's colours: " + Reds(screen)); say("Our second row: " + Room((RectTransform)list.GetChild(1))); yield return ToTheEnd(list, tall, folder, say); }
            if (pictures)
            {
                yield return Picture("real", say);
                int wide = Screen.width, high = Screen.height; var mode = Screen.fullScreenMode;
                foreach (var crew in Crews()) { TeamScreen.TestNews = crew.Value; yield return Picture(crew.Key, say); }
                TeamScreen.TestNews = Crews().First(c => c.Key == "four").Value;
                foreach (var size in new[] { new[] { 1280, 800 }, new[] { 1920, 1080 }, new[] { 2560, 1080 } })
                {
                    Screen.SetResolution(size[0], size[1], FullScreenMode.Windowed);
                    yield return Steps.Seconds(2);
                    yield return Picture("four-" + size[0] + "x" + size[1], say);
                }
                Screen.SetResolution(wide, high, mode);
                TeamScreen.TestNews = null;
                yield return Steps.Seconds(2);
            }
        }

        // In the Hab: what it charges for clones is what the screen said.
        public static void Compare(double price, Action<string> say)
        {
            if (Shown < 0) return;
            var charged = CloneBill.ChargedDeaths() * price;
            say("Clone costs: by the end screen's news " + Shown.ToString("N0") + ", the Hab charges " + charged.ToString("N0") + Verdict(Math.Abs(charged - Shown) < 1));
        }
    }
}
