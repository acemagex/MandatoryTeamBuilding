// The "Values" tab of F8: every number that can be tuned, to look at, and for the host or somebody alone to change.
// Which rows it shows and what it says about them is in Core\DialPage.cs, the design in docs\design\dev-menu.md.
// An error in here closes only this tab (CoopMenu.cs).
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipCoop
{
    public sealed class DevMenu
    {
        public const float Wide = 1000;
        const int Rows = 17;
        const float Left = 196, RowHigh = 34, GroupHigh = 28, Bottom = 176;   // the bottom: pages, what the chosen one does, and the buttons

        public readonly DialPage Page = new DialPage(Dials.List, Rows);
        readonly Coop mCoop;
        readonly List<KeyValuePair<Dial, Image>> mRows = new List<KeyValuePair<Dial, Image>>();
        TextMeshProUGUI mName, mAbout, mFacts;
        Dial mTold, mOver;
        bool mSilent;                                           // the game doesn't have such sounds

        string mSetName = "";

        public DevMenu(Coop coop) { mCoop = coop; }

        public string State => Page.State + "|" + Hosting;
        bool Hosting => mCoop.Session != null && mCoop.Session.IsHost;

        public Vector3? RowAt(Dial dial) { var row = mRows.Find(r => r.Key == dial).Value; return row == null ? (Vector3?)null : Sheet.Middle(row); }   // for tests

        // ---- Drawing it

        public void Build(Sheet sheet)
        {
            mRows.Clear(); mTold = null;
            var can = !Dials.List.Following;
            sheet.Text(Page.Whose(Hosting), 16, Ui.Dim);
            var top = sheet.At + 2; const float right = Sheet.Pad + Left + 12, wide = Wide - Sheet.Pad - right;
            sheet.Type(sheet.Root, "search", right, top, 380, RowHigh, () => Page.Search, Page.Look, 40, false, Ui.Text, "Search");
            sheet.Small(sheet.Root, "Only changed", right + 390, top, 180, RowHigh, () => Page.Only(!Page.OnlyChanged), true, Page.OnlyChanged);
            if (LivesWarning.Danger(Dials.List) && Coop.LimitedLives)
            {
                var red = Ui.Fill(sheet.Root, "Danger", new Color(1f, 0.42f, 0.42f)); Put(red, right + 578, top, wide - 578, RowHigh);
                Put(Label(sheet, "THIS CAN END A CAREER", 14, Color.white, "Bold", red.transform, TextAlignmentOptions.Center), 4, 0, wide - 586, RowHigh);
            }
            top += RowHigh + 8;

            var y = sheet.At + 2;
            foreach (var group in Page.Groups) { DrawGroup(sheet, group, y); y += GroupHigh; }
            if (Dials.List.Left.Count > 0) { DrawSide(sheet, "Don't count any more", Dials.List.Left.Count, Page.View == DialView.Left, y, () => Page.Open(DialView.Left)); y += GroupHigh; }
            var end = Mathf.Max(y, top + Rows * RowHigh + Bottom);
            sheet.At = end;
            if (Page.View == DialView.Sets) DrawSets(sheet, right, top, wide, can);
            else if (Page.View == DialView.Left) DrawLeft(sheet, right, top, wide, can);
            else DrawValues(sheet, right, top, wide, can);
            DrawBottom(sheet, right, top + Rows * RowHigh, wide, can);
        }

        void DrawValues(Sheet sheet, float right, float top, float wide, bool can)
        {
            var y = top;
            var shown = Page.Shown;
            foreach (var dial in shown) { DrawRow(sheet, dial, right, y, wide, can); y += RowHigh; }
            if (shown.Length == 0) Put(Label(sheet, Page.OnlyChanged && Page.Search.Trim() == "" ? "Everything is as usual." : "Nothing found.", 17, Ui.Dim), right + 12, top + 6, wide, 26);
        }

        // Values under a name of one's own. "before the reset" is there by itself.
        void DrawSets(Sheet sheet, float x, float y, float wide, bool can)
        {
            sheet.Type(sheet.Root, "set", x, y, 380, RowHigh, () => mSetName, v => mSetName = v, 40, false, Ui.Text, "A name for your changed values");
            sheet.Small(sheet.Root, "Save", x + 390, y, 120, RowHigh, () => Page.Answer(mCoop.WithValues(v => v.Save(mSetName, DateTime.Now))), can);
            y += RowHigh + 10;
            var sets = mCoop.Values == null ? new string[0] : mCoop.Values.Sets();
            foreach (var one in sets.Take(Rows - 2))
            {
                var name = one;
                var back = Ui.Fill(sheet.Root, "Set", Ui.CellOff); Put(back, x, y, wide, RowHigh - 2);
                Put(Label(sheet, name, 17, Ui.Text, "SemiBold", back.transform), 12, 0, wide - 150, RowHigh - 2);
                sheet.Small(back.transform, "Load", wide - 122, 3, 116, RowHigh - 8, () => Page.Answer(mCoop.WithValues(v => v.Open(name, DateTime.Now))), can);
                y += RowHigh;
            }
            if (sets.Length > Rows - 2) Put(Label(sheet, "And " + (sets.Length - Rows + 2) + " older ones, in BepInEx\\ShipCoop\\" + SavedValues.Folder + ".", 15, Ui.Dim), x + 12, y, wide, 24);
        }

        // Lines of another version. They stay in the file, as that version may be used again.
        void DrawLeft(Sheet sheet, float x, float y, float wide, bool can)
        {
            foreach (var line in Dials.List.Left.Take(Rows / 2))
            {
                Put(Label(sheet, line.Line, 16, Ui.Text, "SemiBold"), x + 12, y, wide - 12, 24);
                Put(Label(sheet, line.Why, 15, Ui.Dim), x + 12, y + 24, wide - 12, 22);
                y += 2 * RowHigh;
            }
            if (Dials.List.Tuned == 0 && Dials.List.Left.Count > 0) sheet.Small(sheet.Root, "Forget these", x + 12, y, 160, 34, () => Page.Answer(mCoop.ResetValues()), can);   // otherwise "Reset all" stands above
        }

        static TextMeshProUGUI Label(Sheet sheet, string text, float size, Color color, string weight = "Medium", Transform on = null, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var label = Ui.Label(on ?? sheet.Root, text, size, color, weight, align);
            label.enableWordWrapping = false; label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        static void Put(Component c, float x, float y, float w, float h) { Ui.Place(c, x, y, w, h); }

        void DrawGroup(Sheet sheet, DialGroup group, float y) { DrawSide(sheet, group.Name, group.Changed, Page.View == DialView.Values && !Page.Everywhere && Page.Group == group, y, () => Page.Open(group)); }

        void DrawSide(Sheet sheet, string name, int many, bool here, float y, Action open)
        {
            var normal = here ? new Color(1f, 0.58f, 0.12f, 0.16f) : Ui.CellOff;
            var back = Ui.Fill(sheet.Root, "Group", normal);
            Put(back, Sheet.Pad, y, Left, GroupHigh - 2);
            Put(Label(sheet, name.ToUpperInvariant(), 15, here ? Ui.Orange : Ui.Text, "Bold", back.transform), 10, 0, Left - 46, GroupHigh - 2);
            if (many > 0) Put(Label(sheet, many.ToString(), 15, Ui.Orange, "Bold", back.transform, TextAlignmentOptions.Right), Left - 40, 0, 32, GroupHigh - 2);
            if (here) Put(Ui.Fill(back.transform, "Mark", Ui.Orange), 0, 0, 3, GroupHigh - 2);
            sheet.Hit(back, normal, () => { Sound("sfx_ui_hud_btn_select"); open(); });
        }

        void DrawRow(Sheet sheet, Dial dial, float x, float y, float wide, bool can)
        {
            const float high = RowHigh - 2, name = 316, value = 110, bar = 196;
            var chosen = Page.Chosen == dial;
            var normal = chosen ? new Color(1f, 0.58f, 0.12f, 0.16f) : Ui.CellOff;
            var back = Ui.Fill(sheet.Root, "Row", normal);
            Put(back, x, y, wide, high);
            mRows.Add(new KeyValuePair<Dial, Image>(dial, back));
            sheet.Hit(back, normal, () => Choose(dial));
            if (chosen || dial.Changed) Put(Ui.Fill(back.transform, "Mark", Ui.Orange), 0, 0, chosen ? 5 : 3, high);
            Put(Label(sheet, (Page.Everywhere ? (dial.Sort == Sort.Crew ? DialPage.CrewRules : dial.Group) + ": " : "") + dial.Name, 17, can ? Ui.Text : Ui.Dim, "SemiBold", back.transform), 12, 0, name - 16, high);
            Put(Label(sheet, DialPage.Usual(dial), 14, Ui.Dim, "Medium", back.transform), name + value + bar + 24, 0, wide - name - value - bar - 30, high);
            if (dial.OnOff)
            {
                sheet.Small(back.transform, dial.Show(dial.Now), name, 3, value, high - 6, () => { Choose(dial); Turn(dial, dial.On ? 0 : 1); }, can, dial.On);
                return;
            }
            TextMeshProUGUI number;
            if (can) number = sheet.Type(back.transform, dial.Key, name, 3, value, high - 6, () => dial.Show(dial.Now), text => Typed(dial, text), 16, true, Ui.Orange);
            else Put(number = Label(sheet, dial.Show(dial.Now), 17, Ui.Dim, "Bold", back.transform, TextAlignmentOptions.Right), name + 8, 3, value - 16, high - 6);
            sheet.Bar(back.transform, dial.Key, name + value + 12, 3, bar, number, dial.Now, dial.Least, dial.Most, dial.Step, dial.Show, v => Turn(dial, v), can);
        }

        void DrawBottom(Sheet sheet, float x, float y, float wide, bool can)
        {
            if (Page.View == DialView.Values && Page.Pages > 1)
            {
                sheet.Small(sheet.Root, "<", x, y + 2, 60, 26, () => Page.Turn(-1), Page.Page > 0);
                Put(Label(sheet, "Page " + (Page.Page + 1) + " of " + Page.Pages, 16, Ui.Dim, "SemiBold", null, TextAlignmentOptions.Center), x + 66, y + 2, 140, 26);
                sheet.Small(sheet.Root, ">", x + 212, y + 2, 60, 26, () => Page.Turn(1), Page.Page < Page.Pages - 1);
            }
            y += 34;
            Put(Ui.Fill(sheet.Root, "Line", new Color(Ui.Orange.r, Ui.Orange.g, Ui.Orange.b, 0.35f)), x, y, wide, 1);
            mName = Label(sheet, "", 18, Ui.Text, "SemiBold"); Put(mName, x, y + 6, wide, 22);
            mAbout = Label(sheet, "", 15, Ui.Text); mAbout.enableWordWrapping = true; mAbout.alignment = TextAlignmentOptions.TopLeft; Put(mAbout, x, y + 29, wide, 40);
            mFacts = Label(sheet, "", 15, Ui.Dim); Put(mFacts, x, y + 70, wide, 22);
            Explain(Page.Chosen);
            var one = Page.Chosen; y += 98; const float each = 134;
            var from = x + wide - 2 * each - 108;
            sheet.Small(sheet.Root, "Copy", from, y, each - 8, 34, () => Page.Answer(Copy()), Dials.List.OwnTuned > 0);
            sheet.Small(sheet.Root, "Paste", from + each, y, each - 8, 34, () => Page.Answer(mCoop.WithValues(v => v.Use(GUIUtility.systemCopyBuffer, "the clipboard", DateTime.Now))), can);
            sheet.Small(sheet.Root, "Sets", from + 2 * each, y, 108, 34, () => Page.Open(DialView.Sets), true, Page.View == DialView.Sets);
            if (one == null) return;
            var group = Page.Groups.First(g => g.All.Contains(one));
            sheet.Small(sheet.Root, "Reset this", x, y, 140, 34, () => Reset(new[] { one }), can && one.Changed);
            sheet.Small(sheet.Root, "Reset " + (one.Sort == Sort.Crew ? "the " + DialPage.CrewRules : group.Name), x + 148, y, 216, 34, () => Reset(group.All), can && group.Changed > 0);
        }

        // For a message to somebody: one's own, also for a guest.
        string Copy() => mCoop.WithValues(v => { GUIUtility.systemCopyBuffer = v.Copy(DateTime.Now); return DialList.Many(Dials.List.OwnTuned) + " copied. Paste them wherever you write."; });

        // What it does. The row under the mouse shows its own only for that moment: on its way to the buttons the mouse crosses others.
        void Explain(Dial dial)
        {
            mTold = dial;
            var refused = dial == Page.Chosen && Page.Refused != "";
            mName.text = dial == null ? "Click a value to choose it." : dial.Name;
            mAbout.text = dial == null ? "Drag its bar, turn the wheel over it, use the arrow keys, or click the number and type." : dial.About;
            mFacts.text = refused ? Page.Refused : dial == null ? "" : DialPage.Facts(dial);
            mFacts.color = refused ? Ui.Orange : Ui.Dim;
        }

        // ---- Every frame while it is shown, before the sheet's own turn

        public void Update(Sheet sheet)
        {
            if (mName == null) return;
            var over = sheet.Sliding ? mOver : mRows.Where(r => Ui.Under(r.Value)).Select(r => r.Key).FirstOrDefault();
            if (over != mOver && over != null && !sheet.Sliding) Sound("sfx_ui_hud_btn_over");
            mOver = over;
            if ((over ?? Page.Chosen) != mTold) Explain(over ?? Page.Chosen);
            var wheel = Ui.Wheel;
            if (sheet.Busy || sheet.Typing || Dials.List.Following) return;
            var one = Page.Chosen; var steps = one != null && over == one ? Math.Sign(wheel) : 0;
            if (Input.GetKeyDown(KeyCode.RightArrow)) steps++;
            if (Input.GetKeyDown(KeyCode.LeftArrow)) steps--;
            if (Input.GetKeyDown(KeyCode.DownArrow)) Page.Move(1);
            if (Input.GetKeyDown(KeyCode.UpArrow)) Page.Move(-1);
            if (one == null || steps == 0) return;
            var to = Page.Step(one, steps);
            if (to == null) return;
            Turn(one, to.Value);
            sheet.Put(one.Key, one.Now);
        }

        void Choose(Dial dial) { Sound("sfx_ui_hud_btn_select"); Page.Choose(dial); }
        void Turn(Dial dial, float value) { Page.Choose(dial); Told(mCoop.Turn(dial, value), "sfx_ui_hud_btn_slider"); }
        void Typed(Dial dial, string text)
        {
            Page.Choose(dial);
            var value = Page.Typed(dial, text);
            if (value != null) Turn(dial, value.Value); else if (Page.Refused != "") Sound("sfx_HAB_interaction_blocked");
        }

        void Reset(Dial[] dials) { Told(mCoop.Reset(dials), "sfx_ui_hud_btn_select"); }
        void Told(string refused, string sound) { Page.Answer(refused); Sound(refused == null ? sound : "sfx_HAB_interaction_blocked"); }

        void Sound(string name)
        {
            if (mSilent) return;
            try { Main.EventSystem.Post(MasterSFXEvent.GetEvent(Listening.Id(name))); }
            catch (Exception e) { mSilent = true; mCoop.Log.LogWarning("The Values tab has no sounds: " + e.Message); }
        }
    }
}
