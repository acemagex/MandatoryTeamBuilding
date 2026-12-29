// Test only: the mouse on everything of CO-OP in the game's menus that can be clicked (src/Menu/), for -Board. The button in the menu, the tabs, the arrows beside
// them, every row, both answers of every question, and the way back. After each click: did it do what it's there for, and is there a new error in the log?
//
// What a click on a row's button would do is only said (CoopScreens.TestDoes), so nothing is ended, left or sent. Rows that this PC hasn't got just now, such as JOIN
// and LEAVE, come from a made-up state (CoopScreens.TestSeen). Rules and the player's own four are really changed, and are as before afterwards.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ShipCoop
{
    static class CoopClickTest
    {
        // Every error in the log, ours and the game's. It listens until the game closes.
        sealed class Errors : ILogListener
        {
            public int Many; public string Last = "";
            public void LogEvent(object sender, LogEventArgs said)
            {
                if ((said.Level & (LogLevel.Error | LogLevel.Fatal)) == 0) return;
                Many++; Last = ("" + said.Data).Split('\n')[0].Trim();
            }
            public void Dispose() { }
        }

        static Errors sErrors; static int sKnown;                  // so many errors were there before this click
        static readonly List<string> sDone = new List<string>();   // what the last clicks would have done
        static readonly List<string> sTold = new List<string>(); static int sWrong;   // for the line that is written next
        static Coop sCoop;

        static void Begin(Coop coop)
        {
            sCoop = coop;
            if (sErrors == null) { sErrors = new Errors(); BepInEx.Logging.Logger.Listeners.Add(sErrors); }
            sKnown = sErrors.Many; sDone.Clear(); sTold.Clear(); sWrong = 0;
            CoopScreens.TestDoes = (does, friend) => sDone.Add(Name(does, friend));
        }

        static void End() { CoopScreens.TestDoes = null; CoopScreens.TestSeen = null; Ui.TestMouse = null; Ui.TestDown = Ui.TestHeld = false; }

        static string Name(CoopDoes does, ulong friend) { return does + (friend == 0 ? "" : " " + friend); }
        static string Done { get { return sDone.Count == 0 ? "nothing" : string.Join(" and ", sDone.ToArray()); } }

        // One thing that was clicked. right: it did what it should. A new error in the log is wrong too, and so is a page that went off.
        static void Told(string what, bool right)
        {
            if (sErrors.Many != sKnown) { what += ", with an error in the log: " + sErrors.Last; right = false; sKnown = sErrors.Many; }
            if (!sCoop.Features.IsOn(FeatureId.CoopMenu)) { what += ", and CO-OP is off"; right = false; }
            if (!right) sWrong++;
            sTold.Add(what + (right ? "" : " (WRONG)"));
        }

        static void Say(string where, Action<string> say)
        {
            say("CLICKS, " + where + ": " + string.Join(" | ", sTold.ToArray()) + ". " + sWrong + " of " + sTold.Count + " wrong" + CoopPageTest.Passed(sTold.Count > 0 && sWrong == 0));
            sTold.Clear(); sWrong = 0;
        }

        // ---- One click

        static IEnumerator Until(float seconds, Func<bool> so) { for (var end = Time.realtimeSinceStartup + seconds; !so() && Time.realtimeSinceStartup < end; ) yield return null; }

        // Moved there first, then down in one frame and up in the next, once a click counts again.
        static IEnumerator At(Func<Vector3> spot)
        {
            yield return Until(3, () => CoopScreens.Counts);
            Ui.TestMouse = spot(); yield return null; yield return null;
            Ui.TestDown = Ui.TestHeld = true; yield return null;
            Ui.TestDown = Ui.TestHeld = false; yield return null; yield return null;
        }

        static IEnumerator On(MenuPart part, int place = 0, float share = 0)
        {
            yield return Until(3, () => CoopScreens.Counts);
            if (!CoopScreens.Open) { Told("no page to click on", false); yield break; }
            Ui.TestMouse = CoopScreens.Page.Spot(part, place, share);
            var under = CoopScreens.Page.Under(out var its, out _);
            if (under != part || its != place) Told("the mouse is on " + under + " " + its + ", and should be on " + part + " " + place, false);
            yield return At(() => CoopScreens.Page.Spot(part, place, share));
        }

        static IEnumerator Answer(bool yes)
        {
            yield return Until(3, () => CoopScreens.Counts);
            if (!CoopScreens.Asking) { Told("no question to answer", false); yield break; }
            yield return At(() => yes ? CoopScreens.Box.YesAt : CoopScreens.Box.NoAt);
        }

        // ---- The rows

        static float Value(CoopRow row)
        {
            return row.Does switch
            {
                CoopDoes.Rule => row.Dial.Own, CoopDoes.LevelMe => sCoop.LevelMeOn.Value ? 1 : 0, CoopDoes.Chat => Talk.On.Value ? 1 : 0,
                CoopDoes.Gore => (int)sCoop.GoreLevel.Value, CoopDoes.Tools => sCoop.ToolVolume.Value, _ => -1
            };
        }

        static float Share(Dial dial, float value) { return (value - dial.Least) / (dial.Most - dial.Least); }

        // There and back. A slider goes to its far end.
        static IEnumerator Changes(CoopRow row, int place)
        {
            var was = Value(row); var values = new List<float>(); bool right;
            if (row.Shape == CoopShape.Slider)
            {
                var far = Share(row.Dial, was) < 0.5f ? 1f : 0f;
                yield return On(MenuPart.Slider, place, far); values.Add(Value(row));
                yield return On(MenuPart.Slider, place, Share(row.Dial, was)); values.Add(Value(row));
                right = values[0] == CoopWords.At(row.Dial, far) && values[0] != was && Mathf.Abs(values[1] - was) < row.Dial.Step;
                if (values[1] != was) sCoop.Turn(row.Dial, was);   // it was set to something between two steps
            }
            else
            {
                foreach (var part in row.Shape == CoopShape.List ? new[] { MenuPart.Row, MenuPart.Less, MenuPart.More, MenuPart.Less } : new[] { MenuPart.Row, MenuPart.Row }) { yield return On(part, place); values.Add(Value(row)); }
                right = values.Where((v, i) => (v != was) != (i % 2 == 0)).Count() == 0;
            }
            Told(row.Name + " " + was + ": " + string.Join(", ", values.Select(v => v.ToString("0.##")).ToArray()), right && Done == "nothing" && !CoopScreens.Asking);
        }

        static IEnumerator Row(int at, CoopSeen seen)
        {
            var row = CoopScreens.Cursor.Rows[at]; var place = at - CoopScreens.Cursor.Top;
            sDone.Clear();
            if (place < 0 || place >= CoopCursor.Fits) { Told(row.Name + " isn't in sight", false); yield break; }
            if (row.Works && row.Shape != CoopShape.Button) { yield return Changes(row, place); yield break; }
            var ask = row.Works && CoopChoices.AsksFirst ? CoopWords.Before(row.Does, seen) : null;
            yield return On(MenuPart.Row, place);
            if (ask == null) { Told(row.Name + ": " + Done, Done == (row.Works ? Name(row.Does, row.Friend) : "nothing") && !CoopScreens.Asking && CoopScreens.Open); yield break; }

            var title = CoopScreens.Asking ? CoopScreens.Box.Asks.Title : "nothing";
            yield return Answer(false);
            var no = Done; var open = CoopScreens.Open && !CoopScreens.Asking;
            yield return On(MenuPart.Row, place);
            yield return Answer(true);
            Told(row.Name + ": asks \"" + title + "\", No does " + no + ", Yes does " + Done, title == ask.Title && no == "nothing" && open && Done == Name(row.Does, 0) && !CoopScreens.Asking && CoopScreens.Open);
        }

        static IEnumerator Rows(string where, CoopSeen seen, Action<string> say)
        {
            for (var i = 0; CoopScreens.Open && i < CoopScreens.Cursor.Rows.Length; i++) yield return Row(i, seen);
            Say(where, say);
        }

        // ---- The page

        // By the game's own way for a click: what lies on top under the mouse hears of it.
        static IEnumerator Open(string where)
        {
            yield return Until(10, () => CoopScreens.Shows && CoopScreens.Counts);
            var all = CoopPageTest.Buttons(); PointerEventData mouse = null;
            var reached = all.Length == 1 && CoopPageTest.Reached(all[0], out mouse);
            if (reached)
            {
                var on = mouse.pointerCurrentRaycast.gameObject; mouse.button = PointerEventData.InputButton.Left;
                ExecuteEvents.ExecuteHierarchy(on, mouse, ExecuteEvents.pointerDownHandler);
                yield return null;
                ExecuteEvents.ExecuteHierarchy(on, mouse, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.ExecuteHierarchy(on, mouse, ExecuteEvents.pointerClickHandler);
            }
            yield return Steps.Seconds(0.5f);
            Told("CO-OP in the " + where + ": reached " + reached + ", page open " + CoopScreens.Open, reached && CoopScreens.Open);
        }

        // In a menu that is open. rows: every row of the three tabs too, as this PC is now.
        public static IEnumerator Menu(Coop coop, string where, bool rows, Action<string> say)
        {
            Begin(coop);
            yield return Open(where);
            if (CoopScreens.Open)
            {
                for (var i = 0; i < CoopWords.Tabs.Length; i++)   // the first one last, so that each of them is a change
                {
                    var tab = (i + 1) % CoopWords.Tabs.Length;
                    yield return On(MenuPart.Tab, tab);
                    Told("tab " + CoopWords.Tabs[tab], (int)CoopScreens.Tab == tab);
                }
                yield return On(MenuPart.Next); Told("the arrow on", CoopScreens.Tab == CoopTab.Rules);
                yield return On(MenuPart.Before); Told("the arrow back", CoopScreens.Tab == CoopTab.Crew);
                Say(where, say);
                for (var i = 0; rows && CoopScreens.Open && i < CoopWords.Tabs.Length; i++)
                {
                    if (i > 0) yield return On(MenuPart.Tab, i);
                    yield return Rows(where + ", " + CoopWords.Tabs[i], coop.CoopNow(), say);
                }
                if (rows && where == "main menu") yield return Others(say);
            }
            yield return On(MenuPart.Back);
            yield return Until(2, () => CoopScreens.Shows);
            Told("back", !CoopScreens.Open && CoopScreens.Shows);
            Say(where + ", closing it", say);
            End();
        }

        // The rows of the crew's tab in every other state. Nobody of that name is there.
        static IEnumerator Others(Action<string> say)
        {
            yield return On(MenuPart.Tab, (int)CoopTab.Crew);
            var friends = new[] { new CoopFriend { Id = 11, Name = "Ann", Hosts = true }, new CoopFriend { Id = 12, Name = "Ben" } };
            var me = new CoopPlayer { Name = "Me" }; var guest = new[] { new CoopPlayer { Name = "Ann", Ping = 20, Where = CoopWhere.InShip }, new CoopPlayer { Id = 1, Name = "Me" } };
            foreach (var one in new Dictionary<string, CoopSeen>
            {
                { "without a session", new CoopSeen { Steam = true, Friends = friends } },
                { "joining", new CoopSeen { Steam = true, Friends = friends, Link = CoopLink.Joining } },
                { "with the connection lost", new CoopSeen { Steam = true, Link = CoopLink.Lost } },
                { "after the session has ended", new CoopSeen { Steam = true, Link = CoopLink.Over, Why = "Ann left" } },
                { "hosting alone in Steam", new CoopSeen { Steam = true, Friends = friends, Link = CoopLink.Hosting, Players = new[] { me } } },
                { "as a guest", new CoopSeen { Steam = true, Link = CoopLink.Guest, Me = 1, Players = guest } },
                { "as a guest who isn't in the ship", new CoopSeen { Steam = true, Link = CoopLink.Guest, Me = 1, Players = guest, Astray = true, Why = "You left the ship." } }
            })
            {
                CoopScreens.TestSeen = () => one.Value;
                yield return Steps.Seconds(0.3f);   // the page asks five times a second
                yield return Rows("made up, " + one.Key, one.Value, say);
                if (!CoopScreens.Open) yield break;
            }
            CoopScreens.TestSeen = null;
            yield return Steps.Seconds(0.3f);
        }

        // ---- The questions that open by themselves

        static IEnumerator Question(string what, bool two, Func<Action, bool> ask)
        {
            foreach (var yes in two ? new[] { false, true } : new[] { false })
            {
                yield return Until(3, () => CoopScreens.Shows && CoopScreens.Counts);
                var again = 0; var there = ask(() => again++) && CoopScreens.Asking;
                var says = there ? (yes ? CoopScreens.Box.Asks.Yes : CoopScreens.Box.Asks.No) : "no question";
                yield return Answer(yes);
                yield return Until(2, () => CoopScreens.Shows);
                Told(what + ", " + says + ": tried again " + again + " times", there && !CoopScreens.Asking && again == (yes ? 1 : 0) && !CoopScreens.Open && CoopScreens.Shows);
            }
        }

        // The main menu, with everything.
        public static IEnumerator Front(Coop coop, Action<string> say)
        {
            yield return Menu(coop, "main menu", true, say);
            Begin(coop);
            yield return Question("couldn't join", true, again => CoopScreens.Failed("Couldn't join: the session is full (4 players).", "Sam", CoopDoes.Join, again));
            yield return Question("couldn't host", true, again => CoopScreens.Failed("Steam didn't answer.", "", CoopDoes.Host, again));
            yield return Question("two versions", false, again => CoopScreens.Failed("Couldn't join: different versions of the co-op mod (0.1.0, and the host has 0.2.0).", "Sam", CoopDoes.Join, again));
            yield return Question("the host has gone", false, again => CoopScreens.Gone("Sam left the game."));
            Say("questions in the main menu", say);
            End();
        }
    }
}
