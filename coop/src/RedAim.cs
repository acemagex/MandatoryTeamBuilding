// The reticle turns red on another player and latches to them (the owner, 25 December 2026), whatever tool is in hand:
//
//   grapple, tether   it goes to the place on them that would be caught, as the game's own goes to a part of the ship
//   stinger           it is in the middle of the view, and that is where the beam meets them
//   splitsaw          its line stays where the cut goes
//
// So it never shows something else than what the tool does: whom it is on, the tools themselves are asked (Catching.cs, Tethering.cs, Beams.cs, Hitting.cs), and for the stinger what its beam goes by (UnderAim.cs). Red says that a living player is there
// and in reach, not that the tool can harm them now. Four wedges close in on it as well, so that it can be told without colours. The player's view isn't turned, and the one aimed at isn't told.
//
// The game moves and colours its reticle a little further in every frame, from wherever it is towards where it should be. This writes over it late in the frame. Once this
// stops, the game goes on from there, and so the reticle fades back by itself.
using System;
using System.Collections.Generic;
using System.Globalization;
using BBI.Unity.Game;
using UnityEngine;
using UnityEngine.UI;

namespace ShipCoop
{
    static class RedAim
    {
        static class Its
        {
            public static readonly Private<CuttingUIController, CuttingController> Saw = new Private<CuttingUIController, CuttingController>("m_CuttingController");
            public static readonly Private<CuttingUIController, ScalpelController> Stinger = new Private<CuttingUIController, ScalpelController>("m_ScalpelController");
            public static readonly Private<CuttingUIController, Image> SawMiddle = new Private<CuttingUIController, Image>("m_AimedCenterReticleIcon");
            public static readonly Private<CuttingUIController, Image> StingerMiddle = new Private<CuttingUIController, Image>("m_ScalpelReticle");
            public static readonly Private<CuttingUIController, List<CutLineUIObject>> SawLines = new Private<CuttingUIController, List<CutLineUIObject>>("mCutLines");
            public static readonly Private<GrappleCrosshairController, int> Metres = new Private<GrappleCrosshairController, int>("mPrevDistance");
            public static readonly Private<GrapplingHook, GameObject> OnPart = new Private<GrapplingHook, GameObject>("m_ReticleScaleObject");
            public static readonly Private<GrapplingHook, GrabController> Hands = new Private<GrapplingHook, GrabController>("m_GrabController");
        }

        public static void Patch(PatchSet patches) { patches.Needs(typeof(Its)); }

        static readonly Color sRed = new Color(1, 0.424f, 0.424f);   // the game's own for danger, #FF6C6C

        enum Sight { None, Grapple, Stinger, Saw }

        static readonly Latch sNow = new Latch();
        static Sight sSight;
        static GrappleCrosshairController sCross; static CuttingUIController sCutter; static float sNextLook;
        static Image[] sMain, sArrows;   // of the grapple's reticle: what is all red, and the arrows around it that show the jets

        public static Latch Now => sNow;                                                                                   // for tests
        public static Image Shown => sWedges != null && sWedges.enabled ? sWedges : null;                                  // the same
        public static Color Shade => !Find() ? Color.clear : (sSight == Sight.Stinger ? Its.StingerMiddle.Of(sCutter) : sSight == Sight.Saw ? Its.SawMiddle.Of(sCutter) : sCross.CrosshairIcon).color;   // the same: of the game's reticle for the tool in hand
        public static float Off(Vector3 at) { var grips = sCross.CrosshairGrips.rectTransform; return ((Vector2)sCross.CrosshairIcon.rectTransform.position - OnDisplay(at)).magnitude / Mathf.Max(1e-6f, grips.rect.width * Mathf.Abs(grips.lossyScale.x)); }   // the same: how far the grapple's is from a place, in widths of itself

        // The game has one of each, and makes them anew with every ship.
        static bool Find()
        {
            if (sCross != null && sCutter != null) return true;
            if (Time.realtimeSinceStartup < sNextLook) return false;
            sNextLook = Time.realtimeSinceStartup + 2;
            sCross = OwnCutter.Own<GrappleCrosshairController>(); sCutter = OwnCutter.Own<CuttingUIController>();
            if (sCross == null || sCutter == null) return false;
            sMain = new[] { sCross.CrosshairIcon, sCross.CrosshairGrips, sCross.ReticuleCenterDot };
            sArrows = new[] { sCross.ReticuleRightThrustIndicator, sCross.ReticuleLeftThrustIndicator, sCross.ReticuleUpThrustIndicator, sCross.ReticuleDownThrustIndicator, sCross.ReticuleForwardThrustIndicator, sCross.ReticuleBackwardThrustIndicator };
            return true;
        }

        // Late in every frame, once the game has done its own and the camera and the others are where they will be seen.
        public static void Late(Coop coop)
        {
            if (!Find()) return;
            var sight = InHand(coop); if (sight != sSight) { Forget(); sSight = sight; }
            if (sight == Sight.None) return;
            var spot = -1; var who = sight == Sight.Grapple ? Caught(coop, out spot) : sight == Sight.Stinger ? Stung() : Cut(coop, Its.Saw.Of(sCutter));
            if (who < 0 && sNow.On >= 0 && Array.IndexOf(coop.Visible(), sNow.On) < 0) sNow.Forget();   // they left, or died: nobody is there to stay on
            var middle = sight == Sight.Grapple ? sCross.CrosshairIcon : Middle(sight);
            if (sNow.Shape <= 0) sPlain = middle.color;   // not red any more, or not yet
            sNow.Step(who, spot, Dials.Reticle.Sticks, Time.deltaTime);
            if (sNow.On >= 0)
            {
                var at = sNow.Moves ? coop.SpotsOf(sNow.On)[sNow.Spot] : coop.ChestOf(sNow.On);
                if (sight == Sight.Grapple) Grapple(at); else Paint(middle, 1);
                if (sight == Sight.Saw) foreach (var line in Its.SawLines.Of(sCutter)) line.LerpColor(sRed, sNow.Red);
                Far(at);
            }
            else Far(null);
            Wedges(middle, sight == Sight.Grapple ? sCross.CrosshairGrips.rectTransform : middle.rectTransform);
        }

        static Sight InHand(Coop coop)
        {
            if (!coop.Playing || EquipmentController.ToolMenuOpen || coop.Dead.Watching) return Sight.None;   // the game shows no reticle then
            var tool = Doing.Tool();
            return tool == Tool.Grapple ? Sight.Grapple : tool != Tool.Cutter ? Sight.None : Its.Stinger.Of(sCutter).IsCurrentEquipment ? Sight.Stinger : Its.Saw.Of(sCutter).IsCurrentEquipment ? Sight.Saw : Sight.None;
        }

        // ---- Whom the tool is on

        // The grapple and the tether are one tool with one reticle. While a tether is being placed, it shows where that would end, and otherwise whom the grapple catches, or else the tether.
        static int Caught(Coop coop, out int spot)
        {
            spot = -1; var grapple = coop.Catch; var hook = OwnRopes.Tool;
            if (grapple != null && grapple.Tethers.Places) return grapple.Tethers.Aims(out spot);
            if (grapple != null && grapple.Victim < 0 && hook != null && hook.GrappledRigidbody == null)
            {
                // While the right hand holds on to something, the game takes no press of the grapple. Our tether doesn't ask about that hand.
                var hands = Its.Hands.Of(hook); var full = hands != null && hands.RightHand.CurrentHandState == HandGrab.HandState.Success;
                var who = full ? -1 : grapple.Aims(out spot); if (who < 0) who = grapple.Tethers.Aims(out spot);
                if (who >= 0 || Dials.Grapple.Allowed.On || Dials.Tether.Allowed.On) return who;
            }
            // Somebody or a part is on the line, and a throw goes to the middle of the view. Or nobody can be caught at all. So the game's stays where it is, and only says whether a player is in the middle.
            return hook == null ? -1 : Ahead(coop, hook.MaxDistance);
        }

        // The living player in the middle of the view, unless a part of the ship or a dead body is in front of them.
        static int Ahead(Coop coop, float reach)
        {
            var eyes = LynxCameraController.MainCameraTransform; var walls = Its.Stinger.Of(sCutter).Data; if (eyes == null || walls == null) return -1;
            return UnderAim.First(coop, eyes.position, eyes.position + eyes.forward * reach, walls.LayerMask, out var on) ? on.Player : -1;
        }

        // Whom the stinger's beam meets, or would if it were on. Nobody when that is a dead body.
        static int Stung()
        {
            UnderAim.Watch(Its.Stinger.Of(sCutter)); UnderAim.Late();
            return UnderAim.Stinger(out var on) ? on.Player : -1;
        }

        // The nearest one whom the cut goes through that the splitsaw would make now.
        static int Cut(Coop coop, CuttingController saw)
        {
            var eyes = LynxCameraController.MainCameraTransform; if (eyes == null) return -1;
            var from = P(eyes.position); var range = saw.ActiveCutData.Range; var best = -1; var nearest = float.MaxValue;
            foreach (var id in coop.Visible())
            {
                var body = coop.FigureOf(id); if (body == null || Vector3.Distance(coop.BodyOf(id).position, eyes.position) > range + Tall) continue;
                foreach (var line in saw.ActiveCutData.BuffableCutLines)
                {
                    var cut = OwnCutter.Whole(saw, line); if (cut == null) continue;
                    var one = body.Meets(new Sweep(from, P(cut.FromA), P(cut.ToA)), range, out var far); var other = body.Meets(new Sweep(from, P(cut.FromB), P(cut.ToB)), range, out var far2);
                    if ((!one && !other) || Mathf.Min(far, far2) >= nearest || !Hitting.Through(id, cut)) continue;
                    nearest = Mathf.Min(far, far2); best = id;
                }
            }
            return best;
        }
        const float Tall = 2.5f;   // metres: nobody's feet are further from their eyes
        static P3 P(Vec v) => new P3(v.X, v.Y, v.Z);
        static P3 P(Vector3 v) => BodyMeshes.P(v);

        // ---- What is seen

        static void Paint(Graphic one, float alpha)
        {
            if (one == null) return;
            var was = one.color; one.color = Color.Lerp(was, new Color(sRed.r, sRed.g, sRed.b, alpha < 0 ? was.a : alpha), sNow.Red);
        }

        static void Grapple(Vector3 at)
        {
            foreach (var one in sMain) Paint(one, 1);
            foreach (var one in sArrows) Paint(one, -1);   // how strong they are says how much gas there is
            Paint(sCross.ReticuleDeniedImage, 0);          // the cross for "nothing there to grapple", which is about whatever is behind them
            if (!sNow.Moves) return;
            var now = sCross.CrosshairIcon.rectTransform.position; var place = OnDisplay(at); sNow.Follow(ref place.x, ref place.y, now.x, now.y, Time.deltaTime);
            sCross.CrosshairIcon.rectTransform.position = sCross.ReticuleDeniedImage.rectTransform.position = place;
            // The game's other mark lies on the part that a hook would go to, behind them. It gets its size anew in every frame.
            var hook = OwnRopes.Tool; var mark = hook == null ? null : Its.OnPart.Of(hook); if (mark != null) mark.transform.localScale = Vector3.zero;
        }

        // As the game finds the place on its display for a part.
        static Vector2 OnDisplay(Vector3 at)
        {
            Vector2 place = sCross.HUDCamera.WorldToScreenPoint(at);
            return sCross.HUDCanvas.renderMode == RenderMode.ScreenSpaceCamera && RectTransformUtility.ScreenPointToWorldPointInRectangle(sCross.HUDCanvasRect, place, sCross.HUDCamera, out var there) ? (Vector2)there : place;
        }

        // How far away they are, where the game says it of whatever is behind them. Null: it is the game's again.
        static void Far(Vector3? at)
        {
            var eyes = LynxCameraController.MainCameraTransform;
            if (at == null || eyes == null) { if (sFar >= 0) { sFar = -1; if (sCross != null) Its.Metres.Set(sCross, int.MaxValue); } return; }   // or it would only write again once its own number is another one
            var far = Mathf.RoundToInt(Vector3.Distance(eyes.position, at.Value)); if (far != sFar) { sFar = far; sSays = far.ToString(CultureInfo.InvariantCulture); }
            if (sCross.DistanceText.text != sSays) sCross.DistanceText.text = sSays;
            if (!sCross.MetersText.enabled) sCross.MetersText.enabled = true;
        }
        static int sFar = -1; static string sSays;

        // ---- The wedges: ours, but on the game's display beside its reticle, so that they are bent, dimmed and switched off as that is

        const float Least = 50, Most = 130;   // how large the game's reticle can be for them, in units of its display
        const float Around = 1.35f, Opens = 0.6f;   // how much larger they are than that, and how much further out they come from
        static Image sWedges; static Texture2D sPicture; static Sprite sSprite;

        static void Wedges(Image middle, RectTransform like)
        {
            if (sNow.Shape <= 0) { if (sWedges != null) sWedges.enabled = false; return; }
            if (sWedges == null) Make();
            var it = sWedges.rectTransform; var beside = middle.rectTransform;
            if (it.parent != beside.parent) { it.SetParent(beside.parent, false); it.gameObject.layer = middle.gameObject.layer; it.anchorMin = it.anchorMax = it.pivot = Vector2.one / 2; }
            it.position = beside.position; it.rotation = beside.rotation;
            it.sizeDelta = Vector2.one * (Mathf.Clamp(Mathf.Max(like.rect.width, like.rect.height) * Mathf.Abs(like.localScale.x), Least, Most) * Around);
            it.localScale = Vector3.one * (Dials.Reticle.Size / 100 * (1 + Opens * (1 - sNow.Shape)));
            sWedges.color = new Color(sRed.r, sRed.g, sRed.b, sNow.Shape); sWedges.enabled = true;
        }

        static void Make()
        {
            if (sPicture == null)
            {
                // One in each corner, with its tip to the middle.
                sPicture = Pings.Shape((x, y) => { x = Mathf.Abs(x); y = Mathf.Abs(y); float along = (x + y) * 0.707f, aside = Mathf.Abs(x - y) * 0.707f; return Mathf.Min(((along - 24) * 0.55f - aside) * 0.876f, 38 - along); });
                sSprite = Sprite.Create(sPicture, new Rect(0, 0, sPicture.width, sPicture.height), Vector2.one / 2); sSprite.hideFlags = HideFlags.HideAndDontSave;
            }
            var thing = new GameObject("ShipCoop reticle", typeof(RectTransform)); thing.AddComponent<LayoutElement>().ignoreLayout = true;
            sWedges = thing.AddComponent<Image>(); sWedges.sprite = sSprite; sWedges.raycastTarget = false;
        }

        // The game colours the reticle of a cutter only while that one is in hand. So whoever puts it away while it is red would see it red for a moment when they take it out again.
        static Color sPlain;   // what the game had there before
        static Image Middle(Sight cutter) => cutter == Sight.Stinger ? Its.StingerMiddle.Of(sCutter) : Its.SawMiddle.Of(sCutter);
        static void Unpaint()
        {
            if (sNow.Shape <= 0 || (sSight != Sight.Stinger && sSight != Sight.Saw) || sCutter == null) return;
            var middle = Middle(sSight); if (middle != null) middle.color = sPlain;
            if (sSight == Sight.Saw) foreach (var line in Its.SawLines.Of(sCutter)) if (line != null) line.LerpColor(sPlain, 1);   // the game gives them the same colour
        }

        static void Forget() { Unpaint(); sNow.Forget(); Far(null); if (sWedges != null) sWedges.enabled = false; }

        public static void End()
        {
            Forget(); sSight = Sight.None;
            if (sWedges != null) UnityEngine.Object.Destroy(sWedges.gameObject);
            sWedges = null; sCross = null; sCutter = null; sNextLook = 0;
        }
    }

    sealed class RedAimFeature : Feature
    {
        readonly Coop mCoop; LateInFrame mLate;
        public RedAimFeature(Coop coop) { mCoop = coop; }

        public override FeatureId Is => FeatureId.RedAim;
        public override When Runs => When.Together;
        public override string WithoutPatches => "The reticle won't turn red on players";
        public override void Patch(PatchSet patches) { RedAim.Patch(patches.Of(typeof(RedAim))); }

        public override void Begin(int visit)
        {
            mLate = new GameObject("ShipCoop reticle late") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<LateInFrame>();
            mLate.Then = () => { try { RedAim.Late(mCoop); } catch (Exception e) { Broke(e); } };
        }

        public override void End()
        {
            if (mLate != null) { mLate.Then = null; UnityEngine.Object.Destroy(mLate.gameObject); }
            mLate = null; RedAim.End();
        }
    }
}
