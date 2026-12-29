// Our boxes on the helmet display: messages, the names of the others, and the one for a connection that is bad or gone. What draws them is Hud.cs, and where names and arrows go is in Core\BoxPlaces.cs.
// The features add their own (Feature.Boxes): pings, the prompt of level me, and the warning at a grapple.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    public sealed partial class Coop
    {
        // Right before Unity draws its canvases: by then the camera and everybody else are where this frame shows them.
        void StartBoxes()
        {
            Canvas.preWillRenderCanvases += ShowBoxes;
            Wounds.Told += wound => { if (!wound.Dead) mOpen.Add(wound.Player, wound.Number); };
            Wounds.Closed += (player, number) => mOpen.Close(player, number);
            Wounds.Healed += (player, numbers) => mOpen.Heal(player, numbers);
        }

        int mBoxVisit;
        void ShowBoxes()
        {
            var start = Timing.Start();
            if (mBoxVisit != Visit) { mBoxVisit = Visit; mOpen.Clear(); Hud.Anew(); }
            Hud.Begin();
            Turn("the names", c => c.ShowNames());
            Turn("the boxes of the features", c => c.Features.Each(f => f.Boxes()));
            Turn("the box of the connection", c => c.ShowLink());
            Turn("the messages' boxes", c => c.ShowMessages());
            Turn("the display", c => Hud.End());
            Timing.Stop("mod: boxes on the display", start);
        }

        // The game's display is there: in a ship, not in the pause menu, on the screen after a shift or on the report after a death, and not while the suit starts anew.
        public bool OnDisplay => InShipNow && !Hud.Off && !Campaign.Showing && GameSession.CurrentGameState != GameSession.GameState.Paused && GameSession.CurrentGameState != GameSession.GameState.GameOver;
        // For what stands at a place in the ship. The game takes its own markers away while somebody is at its shop, and there and at its message windows they would lie over what is to be read.
        public bool MarksPlaces => OnDisplay && GameSession.CurrentGameState != GameSession.GameState.NIS;

        // ---- Messages

        static readonly Color sNoSignal = new Color(1, 0.69f, 0.69f);

        // At the left under the game's own ones. Without a display they are in the middle, where the menus have nothing.
        void ShowMessages()
        {
            if (mMessages.Count == 0) return;
            var left = InShipNow && !Campaign.Showing && GameSession.CurrentGameState == GameSession.GameState.Gameplay;
            float x = left ? 88 : (Hud.Width - 480) / 2, y = left ? GameNotices.Under() : 190;
            foreach (var message in mMessages) { Hud.Fade = Mathf.Clamp01(message.Left); y = Hud.Notice(message.Text, x, y, message.Red); }
            Hud.Fade = 1;
        }

        // ---- Names

        struct Head { public Vector3 At; public float Round; public int Visit; }   // the helmet as a ball
        readonly Head[] mHeads = new Head[Session.MaxPlayers];                     // where this PC last showed them
        readonly OpenSuits mOpen = new OpenSuits();
        Vector3 mHelmet; float mHelmetRound;                                        // of the suit: seen from the bone of the head
        public const string NoSignal = "! NO SIGNAL", WeakSignal = "! WEAK SIGNAL", Leak = "! O2 LEAK";

        void ShowNames()
        {
            var camera = LynxCameraController.MainCamera;
            if (camera == null || !MarksPlaces) return;
            foreach (var other in mOthers.Values)   // all helmets first, as no name may lie on any of them
            {
                var avatar = mAvatars[other.Id]; if (avatar == null || !avatar.Root.activeSelf) continue;
                mHeads[other.Id] = HeadOf(avatar);
                var middle = Hud.At(camera, mHeads[other.Id].At, out var deep);
                if (deep > 0) Hud.Take(Helmet(camera, other.Id, middle, deep), other.Id);
            }
            foreach (var other in mOthers.Values)
            {
                var avatar = mAvatars[other.Id]; var way = mWays[other.Id];
                if ((avatar == null || !avatar.Root.activeSelf) && !way.Silent) continue;   // dead, loading or at home, and not just gone quiet
                ShowName(camera, other.Id, other.Name, way.Silent ? NoSignal : mOpen.Leaks(other.Id) ? Leak : way.Weak ? WeakSignal : null);
            }
            foreach (var lost in mLost.All) ShowName(camera, lost.Player, lost.Name, NoSignal);
        }

        Head HeadOf(Avatar avatar)
        {
            var figure = avatar.Body;
            if (figure == null) { var eyes = avatar.Root.transform; return new Head { At = eyes.position - eyes.forward * 0.06f, Round = 0.2f, Visit = Visit }; }   // the stiff suit
            if (mHelmetRound == 0) MeasureHelmet();
            return new Head { At = figure.Bone(Bones.Head).TransformPoint(mHelmet), Round = mHelmetRound, Visit = Visit };
        }

        void MeasureHelmet()
        {
            mHelmet = new Vector3(0, 0.1f, 0.05f); mHelmetRound = 0.2f;   // about as large as it is
            var suit = Kit.Look.Shape; var stands = Kit.Binds[Bones.Head]; var points = new HashSet<int>();
            foreach (var part in suit.Parts) if (part.Kind == SuitPart.Helmet) for (var t = part.First; t < part.First + part.Count; t++) points.Add(suit.Tri[t]);
            BoxPlaces.Ball(points.Select(i => BodyMeshes.P(stands.MultiplyPoint3x4(BodyMeshes.V(suit.At[i])))), out var middle, out var round);
            if (round > 0.1f && round < 0.5f) { mHelmet = BodyMeshes.V(middle); mHelmetRound = round; }
            Log.LogInfo("The helmet for the names: " + points.Count + " points, " + round.ToString("F2") + " m around " + BodyMeshes.V(middle).ToString("F2") + (mHelmetRound == round ? "" : ". That can't be, so an ordinary size is used"));
        }

        SeenBox Helmet(Camera camera, int player, Vector2 at, float deep) => BoxPlaces.Edges(at.x, at.y, mHeads[player].Round, deep, Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2), Hud.Width, Hud.Height);

        void ShowName(Camera camera, int player, string name, string sign)
        {
            if (player < 0 || player >= mHeads.Length || mHeads[player].Visit != Visit) return;   // never seen in this ship
            var head = mHeads[player]; var far = BoxPlaces.Metres(Vector3.Distance(camera.transform.position, head.At)); var color = Color.Lerp(Avatar.Suits[player], Color.white, 0.35f);
            var at = Hud.At(camera, head.At, out var deep);
            if (!Hud.InPicture(at, deep)) { Hud.Arrow(camera, head.At, name, far, sign, color); return; }
            float wide = Hud.NameWide(name, sign), high = Hud.NameHigh + (sign == null ? 0 : Hud.SignHigh);
            var spot = BoxPlaces.Name(Helmet(camera, player, at, deep), at.x, wide, high, Hud.Width, Hud.Height);
            if (spot.Shows) Hud.Name(Hud.Free(spot, wide, high, true, player), name, far, sign, color);
        }

        // ---- The connection

        struct Way { public bool Silent, Weak; public int Ping; }
        readonly Way[] mWays = new Way[Session.MaxPlayers];
        readonly WeakLink[] mWeak = Enumerable.Range(0, Session.MaxPlayers).Select(i => new WeakLink()).ToArray();
        readonly LostPlayers mLost = new LostPlayers();
        double mNextWays;
        string mLinkTitle, mLinkMore; bool mLinkRed;
        public string LinkSays => mLinkTitle == null ? "" : mLinkTitle + ", " + mLinkMore;   // for tests

        // Four times a second, and at once when somebody goes or comes.
        void WatchWays()
        {
            var now = Session.Now;
            if (Session == null || Session.State == Link.Failed) { mLost.Clear(); Array.Clear(mWays, 0, mWays.Length); mLinkTitle = null; return; }
            if (now < mNextWays) return;
            mNextWays = now + 0.25;
            if (Session.IsHost) mLost.Forget(now, Dials.Boxes.Waits);   // whoever joined goes on trying until they give up
            Array.Clear(mWays, 0, mWays.Length);
            foreach (var one in Session.Others())
                if (one.Id >= 0 && one.Id < mWays.Length) mWays[one.Id] = new Way { Ping = one.PingMs, Weak = mWeak[one.Id].Step(now, one.PingMs, Dials.Boxes.Weak), Silent = one.Heard > 0 && now - one.Heard > Dials.Boxes.Quiet };
            var alone = !Session.IsHost && (mWays[0].Silent || mLost.All.Any(o => o.Player == 0));
            if (alone) for (var i = 0; i < mWays.Length; i++) mWays[i].Silent = true;   // everybody else is only heard through the host
            var gone = mLost.All.Select(o => o.Name).Concat(mOthers.Values.Where(o => mWays[o.Id].Silent).Select(o => o.Name)).Distinct().ToArray();
            var weak = mOthers.Values.FirstOrDefault(o => mWays[o.Id].Weak);
            mLinkRed = gone.Length > 0;
            mLinkTitle = mLinkRed ? "CO-OP LINK LOST" : weak != null ? "WEAK CO-OP LINK" : null;
            mLinkMore = !mLinkRed ? weak == null ? "" : weak.Name + ": " + mWays[weak.Id].Ping + " ms" : alone ? "Retrying" : "Waiting for " + string.Join(" and ", gone);
        }

        // gone: why, or null when they are back.
        internal void LinkChanged(int player, string name, string gone)
        {
            if (gone == null) mLost.Back(player, name); else mLost.Gone(player, name, gone, Session.Now);
            mNextWays = 0;
        }

        // Under the place where the game shows that its own radio is gone.
        void ShowLink()
        {
            WatchWays();
            if (mLinkTitle == null || !OnDisplay) return;
            const float wide = 290; var x = Hud.Width - 445;
            Hud.Fill(x, 194, wide, 30, mLinkRed ? Hud.With(Hud.Red, 0.88f) : Hud.With(Hud.Amber, 0.93f));
            var color = mLinkRed ? Color.white : Hud.Dark;
            Hud.Words("!", x + 12, 194, 20, 30, 16, color); Hud.Words(mLinkTitle, x + 34, 194, wide - 34, 30, 16, color);
            Hud.Words(mLinkMore, x, 228, wide, 18, 13, mLinkRed ? sNoSignal : Hud.Amber, Lies.Right, shadow: true);
        }
    }

    // How far down the game's own notices reach on the helmet display, so that ours go below them.
    static class GameNotices
    {
        const float First = 184, Apart = 5;
        static Transform sList; static CanvasGroup[] sAll; static float sNextLook;

        public static float Under()
        {
            if (sList == null)
            {
                if (Time.realtimeSinceStartup < sNextLook) return First;
                sNextLook = Time.realtimeSinceStartup + 2;
                var shows = UnityEngine.Object.FindObjectOfType<SalvageNotificationUIController>(); var stack = shows == null || shows.transform.parent == null ? null : shows.transform.parent.parent;
                sList = stack == null ? null : stack.Find("Left Container/Mask Layer");
                if (sList == null) return First;   // the place of the first one
                sAll = sList.Cast<Transform>().Select(t => t.GetComponent<CanvasGroup>()).Where(g => g != null).ToArray();
            }
            var y = First;
            foreach (var one in sAll) if (one != null && one.alpha > 0.02f && one.gameObject.activeInHierarchy) y += ((RectTransform)one.transform).rect.height + Apart;
            return y;
        }
    }
}
