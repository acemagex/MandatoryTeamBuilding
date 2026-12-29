// The F8 menu, in the game's own look (Ui.cs): connecting and inviting, the players, the settings and the chat.
// If the game's font can't be found, the plain menu in Plugin.cs shows instead.
using System;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    public sealed partial class Coop
    {
        const float MenuWide = 580;
        const string ValuesTab = "Values";
        Canvas mMenu;
        RectTransform mMenuPanel;
        Sheet mSheet;
        string mTab = "Session", mMenuSeen;
        float mMenuNext;
        bool mMenuBlocks, mMenuBroken, mNoValues;
        DevMenu mDev;

        public SteamLobby SteamLink { get { return mSteam; } }
        public bool MenuShown { get { return mMenu != null && mMenu.gameObject.activeSelf; } }
        public bool MenuTyping { get { return MenuShown && mSheet != null && mSheet.Typing; } }
        public Sheet MenuSheet { get { return mSheet; } }   // for tests
        public DevMenu MenuValues { get { return mDev; } }  // for tests
        public string MenuTab { get { return mTab; } set { mTab = value; mMenuSeen = null; } }

        void UpdateMenu()
        {
            StartChatIfAsked();
            if (!PanelOpen || mMenuBroken || !Ui.Ready) { HideMenu(); return; }
            try
            {
                if (mMenu == null)
                {
                    mMenu = Ui.MakeCanvas("Ship Co-op menu", 500);
                    var back = Ui.Fill(mMenu.transform, "Panel", Ui.Back);
                    mMenuPanel = back.rectTransform;
                    Ui.Place(back, 40, 40, MenuWide, 200);
                    mSheet = new Sheet(mMenuPanel, MenuWide);
                }
                if (!mMenu.gameObject.activeSelf) { mMenu.gameObject.SetActive(true); mMenuSeen = null; }
                FreeMouse(true);
                if (Talk.Typing) return;   // for a report: it stands still, or a field in it would get the letters too
                var seen = MenuState();
                if (seen != mMenuSeen && (Time.unscaledTime >= mMenuNext || mMenuSeen == null) && !mSheet.Busy)
                {
                    mMenuSeen = seen; mMenuNext = Time.unscaledTime + 0.3f;
                    BuildMenu();
                    mMenuPanel.sizeDelta = new Vector2(mSheet.Width, mSheet.Height);
                    mMenuPanel.localScale = Vector3.one * Mathf.Min(1, (1080 - 2 * 40) / mSheet.Height);   // smaller when it is too long for the screen, which is 1080 high here
                }
                var values = mTab == ValuesTab;
                if (values && mDev != null) InValues(() => mDev.Update(mSheet));
                var picked = mSheet.Update();
                if (picked != null) { if (values) InValues(picked); else picked(); mMenuSeen = null; }
            }
            catch (Exception e)
            {
                Log.LogError("The co-op menu in the game's look failed; the plain one shows instead: " + e);
                mMenuBroken = true;
                HideMenu();
            }
        }

        // An error in this tab costs only this tab, until the game is started again.
        void InValues(Action what)
        {
            try { what(); }
            catch (Exception e)
            {
                Log.LogError("The Values tab is closed: " + e);
                mNoValues = true; mMenuSeen = null;
                if (mTab == ValuesTab) mTab = "Session";
            }
        }

        void HideMenu()
        {
            if (mMenu != null && mMenu.gameObject.activeSelf) mMenu.gameObject.SetActive(false);
            if (mSheet != null) mSheet.Drop();   // closed in the middle of a drag: that changes nothing
            FreeMouse(false);
        }

        // In a ship the mouse is the player's view: while the menu is open it is a pointer, and the controls are off.
        void FreeMouse(bool free)
        {
            var playing = GameSession.CurrentGameState == GameSession.GameState.Gameplay;
            if (free && playing)
            {
                if (!mMenuBlocks) { mMenuBlocks = true; Controls.Off("menu", true); }
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            }
            else if (!free && mMenuBlocks)
            {
                mMenuBlocks = false;
                Controls.Off("menu", false);
                if (playing) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            }
        }

        // Everything the menu shows, so that it is built again only when something changed.
        string MenuState()
        {
            if (mTab == ValuesTab && mDev != null) return mTab + mDev.State;
            var parts = new[]
            {
                mTab, Summary(), Session == null ? "-" : Session.State + " " + Session.IsHost, mSteamBusy.ToString(), mShowNetwork.ToString(), (mSteam != null).ToString(),
                string.Join(",", mOthers.Values.Select(o => o.Name + PingOf(o.Id) / 20 + Where(o)).ToArray()),
                string.Join(",", mFriends.Select(f => f.Name + f.Lobby.IsValid()).ToArray()),
                LevelMeOn.Value + " " + Talk.On.Value + " " + ToolVolume.Value + " " + GoreLevel.Value, Dials.Number + " " + Dials.List.Following, Talk.Lines.Count + " " + (GameSession.CurrentGameState == GameSession.GameState.Gameplay), (List != null && List.Open).ToString(), (Story.Missing != null) + " " + Story.Wants
            };
            return string.Join("|", parts);
        }

        void BuildMenu()
        {
            if (mTab == ValuesTab) InValues(() => { if (mDev == null) mDev = new DevMenu(this); BuildHead(DevMenu.Wide); mDev.Build(mSheet); });
            if (mTab == ValuesTab) return;
            BuildHead(MenuWide);
            if (mTab == "Settings") BuildSettings();
            else if (mTab == "Chat") BuildChat();
            else BuildSession();
        }

        void BuildHead(float wide)
        {
            mSheet.Clear(wide);
            mSheet.Title(Plugin.Short.ToUpperInvariant(), "VERSION " + Plugin.Version + "   ·   F8 TO CLOSE");
            mSheet.Tabs(new[] { "Session", "Settings", "Chat", ValuesTab }.Where(t => t != ValuesTab || !mNoValues).ToArray(), mTab, t => MenuTab = t);
            var many = Dials.List.Tuned;
            if (many == 0) return;
            // On every tab, and here and not in the tab itself: resetting has to work when something is wrong with that one.
            var y = mSheet.At; var end = wide - Sheet.Pad;
            Ui.Place(Ui.Label(mSheet.Root, ValuesChanged(many).ToUpperInvariant(), 16, Ui.Orange, "Bold", TMPro.TextAlignmentOptions.Left), Sheet.Pad, y, end - Sheet.Pad - 224, 34);
            if (!mNoValues) mSheet.Small(mSheet.Root, "Show", end - 216, y, 88, 34, () => { MenuTab = ValuesTab; if (mDev == null) mDev = new DevMenu(this); mDev.Page.Look(""); mDev.Page.Only(true); });
            if (!Dials.List.Following) mSheet.Small(mSheet.Root, "Reset all", end - 120, y, 120, 34, () => { var said = ResetValues(); if (mDev != null && mTab == ValuesTab) mDev.Page.Answer(said); else Tell(said); });
            mSheet.At = y + 44;
        }

        void BuildSession()
        {
            mSheet.Text(Summary(), 19, Ui.Text, "Medium");
            if (Session != null && mOthers.Count > 0)
            {
                mSheet.Heading("Crew");
                mSheet.Text("You: " + Avatar.SuitNames[Session.Me] + " suit", 18, Color.Lerp(Avatar.Suits[Session.Me], Color.white, 0.35f), "SemiBold");
                foreach (var other in mOthers.Values)
                    mSheet.Text(other.Name + (other.Id == 0 ? " (host)" : "") + ": " + Avatar.SuitNames[other.Id] + " suit" + (PingOf(other.Id) < 0 ? "" : ", " + PingOf(other.Id) + " ms") + Where(other), 18, Color.Lerp(Avatar.Suits[other.Id], Color.white, 0.35f), "SemiBold");
            }
            if (Session != null && Session.IsHost)
            {
                mSheet.Heading("Invite");
                if (mSteam != null && mSteam.InLobby)
                {
                    if (mOthers.Count >= Session.MaxPlayers - 1) mSheet.Text("The crew is full.", 18, Ui.Dim);
                    else
                    {
                        mSheet.Button("Invite friends (opens Steam)", () => mSteam.Invite());
                        foreach (var friend in mFriends) { var f = friend; mSheet.Button("Invite " + f.Name, () => { mSteam.Invite(f.Id); Note = "Invited " + f.Name + "."; }); }
                    }
                }
                else
                {
                    mSheet.Text("This PC's address: " + (mHostAddresses == "" ? "no network found" : mHostAddresses), 17, Ui.Dim);
                    mSheet.Text("Session code: " + Code.Value, 17, Ui.Dim);
                }
            }
            mSheet.Heading("Tools");
            if (List != null) mSheet.Buttons(new[] { "Report (F9)", "Test list (F7)", "Reports folder" }, new Action[] { () => Report(null, true), () => List.Open = !List.Open, OpenReports });
            else mSheet.Buttons(new[] { "Report (F9)", "Reports folder" }, new Action[] { () => Report(null, true), OpenReports });
            if (Session != null || mSteamBusy) { mSheet.Space(6); mSheet.Button(Session != null ? "Disconnect" : "Cancel", Disconnect); return; }

            mSheet.Heading("Play together");
            if (mSteam == null) mSheet.Text("Steam isn't ready yet. Go to the main menu.", 18, Ui.Dim);
            else
            {
                mSheet.Button("Host for Steam friends", HostSteam);
                foreach (var friend in mFriends) if (friend.Lobby.IsValid()) { var f = friend; mSheet.Button("Join " + f.Name, () => JoinSteam(f.Lobby)); }
                mSheet.Text("To join, accept a friend's invite, or pick them here once they're hosting.", 16, Ui.Dim);
            }
            mSheet.Toggle("Home network", "Connect by address instead of through Steam.", mShowNetwork, v => mShowNetwork = v);
            if (!mShowNetwork) return;
            mSheet.Input("Your name", () => PlayerName.Value, v => PlayerName.Value = v, 40);
            mSheet.Input("Host's address", () => Address.Value, v => Address.Value = v, 40);
            mSheet.Input("Session code", () => Code.Value, v => Code.Value = v, 40);
            mSheet.Input("Port", () => mPortText, v => { mPortText = new string(v.Where(char.IsDigit).Take(5).ToArray()); int port; if (int.TryParse(mPortText, out port) && port > 1023 && port < 65536) Port.Value = port; }, 5);
            mSheet.Buttons(new[] { "Host", "Join" }, new Action[] { () => Connect(true, null), () => Connect(false, null) });
        }

        void OpenReports() { Directory.CreateDirectory(ReportFolder); Application.OpenURL("file:///" + ReportFolder.Replace('\\', '/').Replace(" ", "%20")); }

        void BuildSettings()
        {
            // A guest sees the host's rules, as they are now. The host, or anyone not playing together, changes their own.
            var guest = Dials.List.Following;
            mSheet.Heading("Crew rules");
            mSheet.Text(guest ? "Set by the host. Shown as the host has them now." : Session != null ? "Changes reach the others at once." : "Used when you host.", 16, Ui.Dim);
            foreach (var dial in Dials.List.Crew)
            {
                var value = guest ? dial.Now : dial.Own;
                if (dial.OnOff) mSheet.Toggle(dial.Name, dial.About, value == 1, v => TurnRule(dial, v ? 1 : 0), !guest);
                else mSheet.Slider(dial.Name, dial.About, value, dial.Least, dial.Most, dial.Step, v => v == 0 && dial == Dials.Throw.Speed ? "OFF" : dial.Show(v).ToUpperInvariant(), v => TurnRule(dial, v), !guest);
            }
            mSheet.Heading("Your game");
            mSheet.Toggle("Level me", "Hold both roll buttons (Q and E) while still to turn level with the spawn platform.", LevelMeOn.Value, v => LevelMeOn.Value = v);
            mSheet.Toggle("Text chat", "Press Enter to type to the others. Their lines show like the crew's comms.", Talk.On.Value, v => Talk.On.Value = v);
            var missed = Story.Missing;
            if (missed != null) mSheet.Toggle(StoryWords.Switch, StoryWords.About(missed, Story.Done.Keys, Story.Wants == true), Story.Wants == true, Story.Answer);
            mSheet.Text("Gore: " + GoreLevel.Value.ToString().ToLowerInvariant(), 18, Ui.Text, "Medium");
            mSheet.Text("Changes only what you see and hear. Bodies are there for everyone.", 15, Ui.Dim);
            mSheet.Buttons(new[] { "Full", "Reduced", "Off" }, new Action[] { () => GoreLevel.Value = Gore.Full, () => GoreLevel.Value = Gore.Reduced, () => GoreLevel.Value = Gore.Off });
            var loud = ToolVolume.Value;
            mSheet.Text("Other players' cutters and grapples: " + (loud <= 0 ? "off" : loud == 0.5f ? "low" : loud >= 1 ? "normal" : Mathf.RoundToInt(loud * 100) + "%"), 18, Ui.Text, "Medium");
            mSheet.Buttons(new[] { "Off", "Low", "Normal" }, new Action[] { () => ToolVolume.Value = 0, () => ToolVolume.Value = 0.5f, () => ToolVolume.Value = 1 });
        }

        void TurnRule(Dial dial, float value) { var refused = Turn(dial, value); if (refused != null) Tell(refused, 5); }

        void BuildChat()
        {
            if (Talk.Lines.Count == 0) mSheet.Text("Nothing said yet.", 18, Ui.Dim);
            foreach (var line in Talk.Lines.Skip(Math.Max(0, Talk.Lines.Count - 12))) mSheet.Text(line, 18, Ui.Text, "Medium");
            mSheet.Space(6);
            if (!Talk.On.Value) mSheet.Text("Text chat is off (Settings).", 16, Ui.Dim);
            else if (Session == null) mSheet.Text("Chat works once you're playing together.", 16, Ui.Dim);
            else if (GameSession.CurrentGameState != GameSession.GameState.Gameplay) mSheet.Text("You can type while you're in a ship. Close the game's own menu first.", 16, Ui.Dim);
            else mSheet.Button("Say something (Enter)", () => { PanelOpen = false; HideMenu(); mStartChat = Time.realtimeSinceStartup + 1; });
        }

        float mStartChat;   // the menu just closed to type: the chat opens next frame, once the controls are back as they were. Until then, as it would open by itself in the next shift otherwise
        void StartChatIfAsked()
        {
            if (mStartChat == 0) return;
            if (GameSession.CurrentGameState == GameSession.GameState.Gameplay) { mStartChat = 0; Talk.Begin(); }
            else if (Time.realtimeSinceStartup > mStartChat) mStartChat = 0;
        }
    }
}
