// The page behind CO-OP in the game's menus (docs\design\co-op-menu.md): what this PC knows, and the rows that come of it. The texts are in
// CoopWords.cs. MenuPage.cs shows them in the shape of the game's options, and CoopScreens.cs does what a row says. No game code here.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public enum CoopTab { Crew, Rules, Yours }

    public enum CoopShape { Head, Words, Button, Switch, List, Slider }   // as the rows of the game's options

    public enum CoopDoes { Nothing, Host, Cancel, Join, Invite, OpenSteam, GoThere, Report, Leave, End, Rule, LevelMe, Chat, Gore, Tools, EndShift, LeaveSite }

    // Asking: Steam is making a session. Joining: until the host has let this player in. Lost: the host was there, and this PC tries to reach them again. Over: nothing is tried any more
    public enum CoopLink { None, Asking, Joining, Lost, Over, Hosting, Guest }

    public enum CoopWhere { NoShip, Coming, InShip, Out, Unknown, InHab, Ready, NotReady, EndScreen, InCall }   // Coming: not there yet. From Ready on: only while the host is in the Hab

    public enum CoopSignal { None, Good, Slow, Bad }

    public sealed class CoopPlayer
    {
        public int Id;
        public string Name = "";
        public int Ping = -1;                 // ms, or -1
        public CoopWhere Where;
        public string Different = "";         // what is different about their ship, or nothing

        public const int Slow = 150, Bad = 300;
        // Where another player is while the host is in the Hab. A guest's PC only tells whether they are ready, and not whether they are in the Hab or in the main menu.
        public static CoopWhere WhileHome(Crew crew, int player) => Array.IndexOf(crew.Calls, player) >= 0 ? CoopWhere.InCall : player == 0 ? CoopWhere.InHab
            : Array.IndexOf(crew.Ready, player) >= 0 ? CoopWhere.Ready : Array.IndexOf(crew.Away, player) >= 0 ? CoopWhere.EndScreen : CoopWhere.NotReady;

        // The same while the host isn't in the Hab. ship: they have one, and are at work in it then. here: this player is in it too. Otherwise no positions come in (Inbox), and nothing tells where the other guests are.
        public static CoopWhere AtWork(int player, bool ship, bool here, bool moved) => !ship ? CoopWhere.NoShip : player == 0 || (here && moved) ? CoopWhere.InShip : here ? CoopWhere.Coming : CoopWhere.Unknown;

        public CoopSignal Signal => Ping < 0 ? CoopSignal.None : Ping < Slow ? CoopSignal.Good : Ping < Bad ? CoopSignal.Slow : CoopSignal.Bad;
    }

    public sealed class CoopFriend
    {
        public ulong Id;
        public string Name = "";
        public bool Hosts, Invited;
    }

    // What this PC knows, at one moment.
    public sealed class CoopSeen
    {
        public CoopLink Link;
        public bool Steam;                    // it answers
        public bool AtWork;                   // the page is open in the pause menu of a ship, and not in the main menu
        public string CantHost = "";          // why this player can't, as in the training
        public bool HomeNetwork;              // hosting without Steam, from F8
        public int Me;
        public CoopPlayer[] Players = new CoopPlayer[0];   // everybody in the session, this player too
        public CoopFriend[] Friends = new CoopFriend[0];   // who has the game open now
        public bool Astray;                   // a guest who left the host's ship, or never got in, and has to join again for it
        public string Why = "";               // the reason for that, or for the end of the session (Over)
        public bool LevelMe, Chat;
        public int Gore;                      // 0 full, 1 reduced, 2 off
        public float Tools = 1;               // how loud the others' cutters and grapples are

        public CoopPlayer Host => Players.FirstOrDefault(p => p.Id == 0);
        public string HostName => Host == null || Host.Name == "" ? "the host" : Host.Name;
        public bool Guest => Link == CoopLink.Guest;
        public bool Together => Link == CoopLink.Hosting || Guest;
        public string[] Others => Players.Where(p => p.Id != Me).Select(p => p.Name).ToArray();
        public bool Full => Players.Length >= Session.MaxPlayers;
    }

    public sealed class CoopRow
    {
        public CoopShape Shape;
        public CoopDoes Does;
        public string Name = "", Tag = "", Says = "", Button = "", About = "";   // Says: at the right end. About: at the bottom of the page while this row is chosen
        public int Suit = -1;                 // the player whose suit's colour stands before the name
        public CoopSignal Signal;
        public bool Grey;                     // as it is, and nothing to change
        public bool On;                       // the game's box
        public float Share;                   // where the slider's knob is, 0 to 1
        public ulong Friend;
        public Dial Dial;

        public bool CanBeChosen => Shape != CoopShape.Head && (Shape != CoopShape.Words || About != "");
        public bool Works => !Grey && Does != CoopDoes.Nothing;

        // What it is, whatever stands above it: the choice stays on it when others come and go.
        public string Key => Does + "|" + Suit + "|" + Friend + "|" + (Dial == null ? "" : Dial.Key) + (Does == CoopDoes.Nothing ? "|" + Name : "");

        // All that shows, so that the page is only written again when something is different.
        public string State => string.Join("\t", new[] { Key, Shape.ToString(), Name, Tag, Says, Button, About, Signal.ToString(), Grey.ToString(), On.ToString(), Share.ToString("R") });
    }

    // Which row is chosen, and which rows are on the page when there are more than fit.
    public sealed class CoopCursor
    {
        public const int Fits = 11;           // of 50 with gaps of 15, on a page of 702

        CoopRow[] mRows = new CoopRow[0];
        string mKey = "";
        public int At { get; private set; } = -1;
        public int Top { get; private set; }

        public CoopRow[] Rows => mRows;
        public CoopRow Row => At < 0 ? null : mRows[At];
        public bool Scrolls => mRows.Length > Fits;
        int Last => Math.Max(0, mRows.Length - Fits);

        // Another tab, or the page has just opened: the first row that can be chosen.
        public void Open(CoopRow[] rows) { mRows = rows; Top = 0; At = -1; mKey = ""; Choose(Next(-1, 1)); }

        // The same tab a moment later. If the chosen row has gone, the one in its place is chosen, or the last above it. True: so it was, and a press that is on its way isn't meant for that one.
        public bool Take(CoopRow[] rows)
        {
            var was = At; var key = mKey;
            mRows = rows;
            At = mKey == "" ? -1 : Array.FindIndex(rows, r => r.Key == mKey && r.CanBeChosen);
            if (At < 0) { var from = Math.Min(Math.Max(was, 0), rows.Length); At = Next(from - 1, 1); if (At < 0) At = Next(from, -1); }
            mKey = At < 0 ? "" : rows[At].Key;
            if (At != was) Show(); else Turn(0);   // otherwise the page would jump back while somebody reads on with the wheel
            return key != "" && mKey != key;
        }

        int Next(int from, int by)
        {
            for (var i = from + by; i >= 0 && i < mRows.Length; i += by) if (mRows[i].CanBeChosen) return i;
            return -1;
        }

        // True: another one is chosen.
        public bool Choose(int row)
        {
            if (row < 0 || row >= mRows.Length || row == At || !mRows[row].CanBeChosen) return false;
            At = row; mKey = mRows[row].Key;
            Show();
            return true;
        }

        public bool Move(int by) => Choose(Next(At, by));

        // With the mouse's wheel. The chosen row may leave the page meanwhile.
        public void Turn(int by) { Top = Math.Max(0, Math.Min(Last, Top + by)); }

        // So that the chosen one is on the page, with the head above it when it is the first under one.
        void Show()
        {
            Top = Math.Max(0, Math.Min(Last, Top));
            if (At < 0) return;
            var head = At;
            while (head > 0 && !mRows[head - 1].CanBeChosen) head--;
            if (Top > head) Top = head;
            if (Top < At - Fits + 1) Top = At - Fits + 1;
        }
    }
}
