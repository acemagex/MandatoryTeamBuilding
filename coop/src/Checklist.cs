// The list of things to try together, in Free Play or a career shift. It ticks itself when this PC sees that something was done, and shows how far
// the others are. Whether it looked and sounded right is for the players to say: they can mark anything as a problem.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    public enum Test
    {
        SameShip, Report, Ping, Saw, Stinger, NoFreeze, Carry, Float, Taken, Tether, Door, Furnace, Processor, Barge, Grapple, BreakFree, Bump, Rejoin, Minutes,
        LooksRight, Thrown, Total, Sounds,
        Career, Chat, Settings, ThrowPlayer, PushPlayer, FriendlyFire, KillerPays, Hurt,   // since 0.14
        TetherPlayer
    }

    public sealed class Checklist
    {
        const float Long = 15 * 60, Frozen = 0.5f, Watching = 10;   // seconds; a frame this long is a freeze; how long after the first cut

        sealed class Row { public Test Is; public string Text, How; public bool Asks, Guest; }
        static Row R(Test test, string text, string how, bool asks = false, bool guest = false) { return new Row { Is = test, Text = text, How = how, Asks = asks, Guest = guest }; }

        static readonly Row[] sRows =
        {
            R(Test.Career, "Career shift together", "each on your own career"),
            R(Test.Chat, "Text chat", "Enter, type, Enter; both ways"),
            R(Test.Settings, "Change a crew rule", "F8, Settings (host); guests see it"),
            R(Test.ThrowPlayer, "Throw a player", "grapple them, then push"),
            R(Test.PushPlayer, "Push a player", "the push with nothing held"),
            R(Test.TetherPlayer, "Tether a player", "tether them to a part; they tap thrust up"),
            R(Test.FriendlyFire, "Friendly fire", "stinger or splitsaw on a player (career)"),
            R(Test.KillerPays, "Killer pays the clone", "kill or launch someone; see the Hab bill"),
            R(Test.Hurt, "Hazards hurt everyone", "fire, explosion or a hard knock (career)"),
            R(Test.SameShip, "Same ship", "load a ship together"),
            R(Test.Report, "Send a report", "F9, one after the other"),
            R(Test.Ping, "Ping a part", "B"),
            R(Test.Saw, "Cut with the splitsaw", "through a panel"),
            R(Test.Stinger, "Melt a connector", "stinger, until it's gone"),
            R(Test.NoFreeze, "No freeze at the first cut", "checked by itself"),
            R(Test.Carry, "Carry a part", "grapple or hands, 2 seconds"),
            R(Test.Float, "Float into a loose part", "without grabbing it"),
            R(Test.Taken, "Grab what someone holds", "you both pull at it"),
            R(Test.Tether, "Place a tether", "between two parts"),
            R(Test.Door, "Use a door or switch", "also airlocks"),
            R(Test.Furnace, "Furnace", "anyone puts a part in"),
            R(Test.Processor, "Processor", "anyone puts a part in"),
            R(Test.Barge, "Barge", "anyone puts a part on it"),
            R(Test.Grapple, "Grapple a player", "hold them for a moment"),
            R(Test.BreakFree, "Break free", "tap thrust up when grappled, 2 to 6 s"),
            R(Test.Bump, "Bump into a player", "once you're apart"),
            R(Test.Rejoin, "Leave and join again", "friends only", false, true),
            R(Test.Minutes, "Play for 15 minutes", "counts by itself"),
            R(Test.LooksRight, "Others' cuts and tools look right", "you decide", true),
            R(Test.Thrown, "Thrown parts keep going", "you decide", true),
            R(Test.Total, "Same salvage total for everyone", "you decide", true),
            R(Test.Sounds, "Sounds are right", "you decide", true),
        };

        public static bool Testing;              // automatic tests: keep the player's own list out of it
        public const uint All = uint.MaxValue;   // 32 rows: every bit. A 33rd needs a wider mask (and protocol change)

        readonly Coop mCoop;
        readonly string mFile;
        readonly Dictionary<int, Checks> mOthers = new Dictionary<int, Checks>();
        uint mDone, mBad;
        bool mChanged, mSend;
        int mWith;
        public bool Open;

        public uint Done { get { return mDone; } }
        public uint Bad { get { return mBad; } }
        public Checks Of(int player) { Checks checks; return mOthers.TryGetValue(player, out checks) ? checks : null; }

        public Checklist(Coop coop, string folder) { mCoop = coop; mFile = Path.Combine(folder, "checklist.txt"); Load(); }

        static uint Bit(Test test) { return 1u << (int)test; }

        void Load()
        {
            if (Testing) return;
            try
            {
                if (!File.Exists(mFile)) return;
                var lines = File.ReadAllLines(mFile);
                if (lines.Length < 3 || lines[0] != Plugin.Version) return;   // a new version is tested afresh
                mDone = uint.Parse(lines[1]) & All; mBad = uint.Parse(lines[2]) & All & ~mDone;
            }
            catch (Exception e) { mDone = mBad = 0; mCoop.Log.LogWarning("Checklist: couldn't read it, so it starts again: " + e.Message); }
        }

        void Save()
        {
            if (Testing) return;
            try { Directory.CreateDirectory(Path.GetDirectoryName(mFile)); File.WriteAllLines(mFile, new[] { Plugin.Version, mDone.ToString(), mBad.ToString() }); }
            catch (Exception e) { mCoop.Log.LogWarning("Checklist: couldn't save it: " + e.Message); }
        }

        // ---- What happened. Only in Free Play with someone else, and what was marked as a problem stays one.

        bool Counts { get { return mCoop.Session != null && mCoop.Session.State == Link.Connected && mCoop.Level != null && mCoop.VisibleCount > 0; } }

        public void Tick(Test test)
        {
            if ((mDone & Bit(test)) != 0 || (mBad & Bit(test)) != 0 || !Counts) return;
            mDone |= Bit(test);
            mChanged = true;
            var row = sRows.First(r => r.Is == test);
            mCoop.Log.LogInfo("Checklist: done, " + row.Text + " (" + Count() + ")");
            if (!Open) mCoop.Tell("Checklist: " + row.Text + " done, " + Count() + ". F7 shows the list.", 3);
        }

        void Fail(Test test, string why)
        {
            if ((mBad & Bit(test)) != 0 || !Counts) return;
            mBad |= Bit(test); mDone &= ~Bit(test); mChanged = true;
            mCoop.Log.LogInfo("Checklist: PROBLEM, " + sRows.First(r => r.Is == test).Text + (why == null ? "" : ": " + why));
        }

        bool Mine(Row row) { return !row.Guest || mCoop.Session == null || !mCoop.Session.IsHost; }
        string Count() { var rows = sRows.Where(Mine).ToArray(); return rows.Count(r => (mDone & Bit(r.Is)) != 0) + " of " + rows.Length; }

        public string Summary()
        {
            Func<uint, string> names = bits => bits == 0 ? "none" : string.Join(", ", sRows.Where(r => Mine(r) && (bits & Bit(r.Is)) != 0).Select(r => r.Text).ToArray());
            return "Checklist: " + Count() + ". Problems: " + names(mBad) + ". Not yet: " + names(All & ~mDone & ~mBad) + string.Join("", mOthers.Select(o => ". " + mCoop.NameOf(o.Key) + " has problems: " + names(o.Value.Bad) + "; not yet: " + names(All & ~o.Value.Done & ~o.Value.Bad)).ToArray());
        }

        public void Receive(int from, Checks checks) { mOthers[from] = checks; }

        // ---- Watching

        float mNext, mTogether, mHeld, mFirstCut = -1, mSlowest; int mSteps = -1, mLeft, mWas; float mShot = -100; bool mJudged;

        public void Shot() { mShot = Time.realtimeSinceStartup; Cutting_(); }
        public void Melted() { Tick(Test.Stinger); }
        void Cutting_() { if (mFirstCut < 0 && !Game.Loading) { mFirstCut = Time.realtimeSinceStartup; mSlowest = 0; } }

        public void Update()
        {
            var now = Time.realtimeSinceStartup;
            // The freeze comes with the cutter's first effects. It counts once for every start of the game.
            if (mFirstCut >= 0 && !mJudged)
            {
                if (!Game.Loading) mSlowest = Mathf.Max(mSlowest, Time.unscaledDeltaTime);
                if (now - mFirstCut > Watching)
                {
                    mJudged = true;
                    mCoop.Log.LogInfo("First cut: slowest frame in " + Watching + " seconds " + (mSlowest * 1000).ToString("F0") + " ms, effects " + (Warmup.Finished ? "" : "not ") + "prepared before");
                }
            }
            Vec hit; if (mFirstCut < 0 && mCoop.ShipReady && mCoop.Visit != 0 && !Game.Loading && !Campaign.InHab && OwnCutter.Stinger(out hit) != Beam.None) Cutting_();
            if (now < mNext) return;
            var passed = Mathf.Min(1, now - mNext + 0.2f);
            mNext = now + 0.2f;

            var session = mCoop.Session;
            var connected = session != null && session.State == Link.Connected;
            if (!connected) { mOthers.Clear(); mWith = 0; if (mWas != 0) { mLeft = mWas; mWas = 0; } }
            else
            {
                var with = session.Others().Select(o => o.Id).ToArray();
                foreach (var id in mOthers.Keys.Where(k => Array.IndexOf(with, k) < 0).ToArray()) mOthers.Remove(id);
                if (with.Length > mWith) mSend = true;   // someone new doesn't know ours
                mWith = with.Length;
            }
            if (mChanged) { mChanged = false; mSend = true; Save(); }
            if (mSend && connected && mWith > 0) { mSend = false; session.Send(Msg.Checks, new Checks { Done = mDone, Bad = mBad }.ToBytes()); }
            if (!Counts) { mHeld = 0; return; }

            if (!session.IsHost && mCoop.Visit != 0) { if (mLeft == mCoop.Visit) Tick(Test.Rejoin); mWas = mCoop.Visit; }
            if (session.IsHost ? mCoop.HasSameShip : mCoop.Result != null && mCoop.Result.Match) Tick(Test.SameShip);
            if (mCoop.Marks != null && mCoop.Marks.Has(session.Me)) Tick(Test.Ping);
            if (mCoop.Catch != null) { if (mCoop.Catch.Caught > 0) Tick(Test.Grapple); if (mCoop.Catch.Breaks > 0) Tick(Test.BreakFree); }
            if (mCoop.Bump != null && mCoop.Bump.Hits > 0) Tick(Test.Bump);
            if (mCoop.Level.Career) Tick(Test.Career);
            if (Talk.Sent > 0 && Talk.Shown > Talk.Sent) Tick(Test.Chat);
            if (mCoop.RuleChanges > 0) Tick(Test.Settings);
            if (mCoop.Catch != null) { if (mCoop.Catch.Throws + mCoop.Catch.Thrown > 0) Tick(Test.ThrowPlayer); if (mCoop.Catch.Pushes + mCoop.Catch.Pushed > 0) Tick(Test.PushPlayer); }
            if (Harm.Stings + Harm.Cuts > 0) Tick(Test.FriendlyFire);
            if (mCoop.Catch != null && mCoop.Catch.Tethers.Placed + mCoop.Catch.Tethers.Tethered > 0) Tick(Test.TetherPlayer);
            if (CloneBill.Excused + CloneBill.Owed > 0) Tick(Test.KillerPays);
            if (mCoop.Level.Career && Injury.Hurting()) Tick(Test.Hurt);
            if (mJudged) { if (mSlowest > Frozen) Fail(Test.NoFreeze, (mSlowest * 1000).ToString("F0") + " ms"); else Tick(Test.NoFreeze); }
            var share = mCoop.Share;
            if (share != null)
            {
                // A shot that changed the ship.
                if (mSteps != share.Log.Steps) { if (mSteps >= 0 && now - mShot < 3) Tick(Test.Saw); mSteps = share.Log.Steps; }
                mHeld = share.InHand() != 0 ? mHeld + passed : 0;
                if (mHeld > 2) Tick(Test.Carry);
                if (share.Nudges > 0) Tick(Test.Float);
                if (share.Switches.Pressed > 0) Tick(Test.Door);
            }
            if (OwnRopes.Tethers(mCoop.Visit).From.Length > 0) Tick(Test.Tether);
            mTogether += passed;
            if (mTogether > Long) Tick(Test.Minutes);
        }

        public void Salvaged(SalvagedBy by) { if (by == SalvagedBy.Furnace) Tick(Test.Furnace); else if (by == SalvagedBy.Processor) Tick(Test.Processor); else if (by == SalvagedBy.Barge) Tick(Test.Barge); }

        // ---- On the screen. The mouse only works while the game shows it, such as in the pause menu.

        GUIStyle mText, mSmall, mBox;
        const float Wide = 470, High = 23;
        public Rect Where;

        // During a shift Esc opens the game's pause menu, where the mouse can tick boxes, so the list stays. Elsewhere Esc closes it.
        public void Escape()
        {
            var state = GameSession.CurrentGameState;
            if (state != GameSession.GameState.Gameplay && state != GameSession.GameState.Paused) Open = false;
        }

        public void Draw(float width, float height, GUIStyle label)
        {
            if (!Open) return;
            if (mText == null)
            {
                mText = new GUIStyle(label) { alignment = TextAnchor.MiddleLeft, fontSize = 15 };
                mSmall = new GUIStyle(mText) { fontSize = 12, fontStyle = FontStyle.Normal };
                mBox = new GUIStyle(label) { fontSize = 15 };
            }
            var menu = PauseMenuController.Instance != null && PauseMenuController.Instance.IsShowing;
            var mouse = menu || Game.AtMainMenu || (Cursor.visible && Cursor.lockState != CursorLockMode.Locked);
            var rows = sRows.Where(Mine).ToArray();
            var others = mCoop.Session == null ? new int[0] : mCoop.Session.Others().Select(o => o.Id).ToArray();
            var wide = Wide + others.Length * 26 + (mouse ? 80 : 0);
            var box = Where = new Rect(mCoop.PanelOpen ? 460 : 20, 60, wide, rows.Length * High + 82);
            if (mouse) { box.x = width - wide - 20; box.y = 20; }   // away from the buttons of the game's menus, and of the F8 panel
            Where = box;
            Fill(box, new Color(0.03f, 0.05f, 0.08f, 0.82f));
            GUI.color = Color.white;
            GUI.Label(new Rect(box.x + 12, box.y + 6, wide - 24, 24), "Co-op test list: " + Count() + (Dials.List.Tuned == 0 ? "   (F7 to close)" : ", with " + DialList.Many(Dials.List.Tuned)), mText);
            var y = box.y + 34;
            foreach (var row in rows)
            {
                var x = box.x + 12;
                if (Mark(new Rect(x, y, 18, 18), mDone, mBad, row.Is, mCoop.Session == null ? Color.white : Avatar.Suits[mCoop.Session.Me], mouse)) Choose(row.Is, (mDone & Bit(row.Is)) != 0 ? 0 : 1);
                x += 26;
                foreach (var id in others) { var theirs = Of(id); if (row.Guest && id == 0) { } else Mark(new Rect(x, y, 18, 18), theirs == null ? 0 : theirs.Done, theirs == null ? 0 : theirs.Bad, row.Is, Avatar.Suits[id], false); x += 26; }
                GUI.color = (mBad & Bit(row.Is)) != 0 ? new Color(1, 0.45f, 0.4f) : (mDone & Bit(row.Is)) != 0 ? new Color(0.65f, 0.7f, 0.75f) : Color.white;
                GUI.Label(new Rect(x, y - 2, 245, 22), row.Text, mText);
                GUI.color = row.Asks ? new Color(1, 0.8f, 0.4f) : new Color(0.65f, 0.7f, 0.75f);
                GUI.Label(new Rect(x + 245, y - 1, 190, 22), row.How, mSmall);
                GUI.color = Color.white;
                if (mouse && GUI.Button(new Rect(box.xMax - 82, y - 1, 72, 20), (mBad & Bit(row.Is)) != 0 ? "Solved" : "Problem")) Choose(row.Is, (mBad & Bit(row.Is)) != 0 ? 0 : 2, true);
                y += High;
            }
            GUI.color = new Color(0.8f, 0.85f, 0.9f);
            GUI.Label(new Rect(box.x + 12, y + 2, wide - 16, 20), mouse ? "Click a box to tick it. Problem also sends a report, like F9." : "Esc gives you the mouse, to tick a box or mark a problem.", mSmall);
            GUI.Label(new Rect(box.x + 12, y + 20, wide - 16, 20), "Boxes tick themselves once someone else is in the ship. Yours come first.", mSmall);
            GUI.color = Color.white;
            if (mouse && !Cursor.visible && box.Contains(Event.current.mousePosition)) Fill(new Rect(Event.current.mousePosition.x - 3, Event.current.mousePosition.y - 3, 6, 6), Color.white);   // the game hides its own with a controller
            GUI.color = Color.white;
            if (mouse && GUI.Button(new Rect(box.xMax - 102, box.y + 7, 92, 22), "Start over")) { mDone = mBad = 0; mTogether = 0; mChanged = true; mCoop.Log.LogInfo("Checklist: started over"); }
        }

        // By hand. 0: not yet, 1: done, 2: a problem, and ask: with a box to say what it is.
        public void Choose(Test test, int what, bool ask = false)
        {
            mDone &= ~Bit(test); mBad &= ~Bit(test); mChanged = true;
            if (what == 1) mDone |= Bit(test); else if (what == 2) mBad |= Bit(test);
            mCoop.Log.LogInfo("Checklist: " + (what == 2 ? "PROBLEM, " : what == 1 ? "done, " : "not yet, ") + sRows.First(r => r.Is == test).Text + ", by hand");
            if (what == 2) mCoop.Report(null, ask);
        }

        bool Mark(Rect where, uint done, uint bad, Test test, Color color, bool click)
        {
            var isBad = (bad & Bit(test)) != 0; var isDone = (done & Bit(test)) != 0;
            var edge = Color.Lerp(color, Color.white, 0.25f);
            Fill(where, edge);
            Fill(new Rect(where.x + 2, where.y + 2, where.width - 4, where.height - 4), isBad ? new Color(0.75f, 0.12f, 0.1f) : new Color(0.06f, 0.08f, 0.11f));
            if (isDone) Fill(new Rect(where.x + 4, where.y + 4, where.width - 8, where.height - 8), edge);
            GUI.color = Color.white;
            if (isBad) GUI.Label(where, "!", mBox);
            return click && GUI.Button(where, GUIContent.none, GUIStyle.none);
        }

        static void Fill(Rect where, Color color) { GUI.color = color; GUI.DrawTexture(where, Texture2D.whiteTexture); }
    }
}