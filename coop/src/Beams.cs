// The cutter's beams, as the other players see them: the stinger's steady beam and the splitsaw's two sweeping ones.
// They only look like something. What they do to the ship is shared separately.
using System;
using System.Linq;
using Carbon.Core.Unity;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.VFX;

namespace ShipCoop
{
    // This PC's own cutter: what it shows right now, and what its beams are made of.
    public static class OwnCutter
    {
        static class Its
        {
            public static readonly Private<ScalpelFXController, LineRenderer> Line = new Private<ScalpelFXController, LineRenderer>("m_CuttingBeamLineRenderer");
            public static readonly Private<ScalpelFXController, FXElement> Sparks = new Private<ScalpelFXController, FXElement>("mHitFX");
            public static readonly Private<ScalpelFXController, bool> Melts = new Private<ScalpelFXController, bool>("mIsValidhit");
            public static readonly Private<CuttingFXController, CuttingController> Cutter = new Private<CuttingFXController, CuttingController>("mCuttingController");
            public static readonly Private<ScalpelFXController, ScalpelController> Aims = new Private<ScalpelFXController, ScalpelController>("mScalpelController");
            public static readonly Private<ScalpelFXController, CuttingToolController> Tool = new Private<ScalpelFXController, CuttingToolController>("mCuttingToolController");
            public static readonly Private<CuttingToolController, MeshRenderer> Body = new Private<CuttingToolController, MeshRenderer>("m_CutterBodyMeshRenderer");
            public static readonly Private<CuttingToolController, MeshRenderer> Rail = new Private<CuttingToolController, MeshRenderer>("m_CutterRailMeshRenderer");
            public static readonly Private<CuttingFXController, Transform> RailHub = new Private<CuttingFXController, Transform>("m_CuttingRail");
            public static readonly Private<ScalpelFXController, Transform> From = new Private<ScalpelFXController, Transform>("m_CutOriginTransform");
            public static readonly Private<ScalpelFXController, Vector3> Offset = new Private<ScalpelFXController, Vector3>("m_CutOriginOffset");
            public static readonly Private<CuttingFXController, Transform> SawFrom = new Private<CuttingFXController, Transform>("m_CutOriginTransform");
            public static readonly Private<CuttingFXController, Vector3> SawOffset = new Private<CuttingFXController, Vector3>("m_CutOriginOffset");
            public static readonly Private<CuttingFXController, LineRenderer> SawLine = new Private<CuttingFXController, LineRenderer>("m_CuttingBeamLineRendererA");
        }

        static ScalpelFXController sStinger;
        static CuttingFXController sSaw;
        static float sNextLook;
        static readonly Fuse sFuse = new Fuse(FeatureId.OwnBeams);

        public static T Own<T>() where T : Component { return Resources.FindObjectsOfTypeAll<T>().FirstOrDefault(c => c.gameObject.scene.IsValid()); }

        static bool Find()
        {
            if (sFuse.Blown) return false;
            if (sStinger != null && sSaw != null) return true;
            if (Time.realtimeSinceStartup < sNextLook) return false;
            sNextLook = Time.realtimeSinceStartup + 2;
            sStinger = Own<ScalpelFXController>();
            sSaw = Own<CuttingFXController>();
            return sStinger != null && sSaw != null;
        }

        static void Break(Exception e) { Coop.Instance.Blew(sFuse, e); }

        public static Beam Stinger(out Vec hit)
        {
            hit = new Vec();
            try
            {
                if (!Find()) return Beam.None;
                var line = Its.Line.Of(sStinger);
                if (line == null || line.positionCount < 2 || !line.gameObject.activeInHierarchy) return Beam.None;
                var end = line.GetPosition(1);
                if (!Vec.Sane(end.x) || !Vec.Sane(end.y) || !Vec.Sane(end.z)) return Beam.None;
                hit = new Vec(end.x, end.y, end.z);
                return Its.Sparks.Of(sStinger) == null ? Beam.Air : Its.Melts.Of(sStinger) ? Beam.Melting : Beam.Hard;
            }
            catch (Exception e) { Break(e); return Beam.None; }
        }

        // The part that the stinger's beam ends on, and where it is.
        public static void StungPart(ref Pose pose)
        {
            try
            {
                var controller = sStinger == null ? null : sStinger.GetComponent<ScalpelController>();
                var target = controller == null ? null : controller.Target;
                var part = target != null && target.IsValid ? target.Part : null;
                pose.On = Cutting.NameOf(part);
                if (pose.On != 0) pose.OnAt = Vectors.V(part.transform.position);
            }
            catch (Exception e) { Break(e); }
        }

        // The part that the splitsaw cuts: one look for each shot.
        static StructurePart Aimed(Vector3 at, int hits)
        {
            var eyes = LynxCameraController.MainCameraTransform.position; RaycastHit hit;
            return Physics.Raycast(eyes, at - eyes, out hit, Vector3.Distance(eyes, at) + 0.3f, hits) ? hit.collider.GetComponentInParent<StructurePart>() : null;
        }

        // Where the stinger points: from the player's eyes to where the game aims it. The beam itself comes from the tool beside them, and with no part of the ship in reach it
        // meets that line only at the end of its reach. Whom it is on, UnderAim.cs says. False: it is off.
        public static bool StingerAims(out Vector3 from, out Vector3 to)
        {
            from = to = Vector3.zero; if (Stinger(out _) == Beam.None) return false;
            try { from = LynxCameraController.MainCameraTransform.position; to = Its.Aims.Of(sStinger).Target.Position; return true; }
            catch (Exception e) { Break(e); return false; }
        }

        // The stinger is on a body, here: its beam is seen to end there, by the others too.
        public static void Meets(Vector3 at)
        {
            var eyes = LynxCameraController.MainCameraTransform.position; if (sBodyIn == Time.frameCount && Vector3.Distance(eyes, sBody) < Vector3.Distance(eyes, at)) return;   // of the dead and the living, whoever is nearer
            sBody = at; sBodyIn = Time.frameCount;
        }
        static Vector3 sBody; static int sBodyIn = -9;

        // The splitsaw's last swing goes through somebody.
        public static void Cuts() { sCuts = true; }
        static bool sCuts; static int sAsked = -9, sAsking;   // frames: when the game last wanted to write "OUT OF RANGE", and since when it has wanted to without a break

        // The game writes "OUT OF RANGE" when the cutter has nothing of the ship before it, also while it works on somebody: whoever shoots would think that it does nothing, and let go.
        // Where it does nothing to them, as with friendly fire off, the text stays. Who is hit is known a frame or two after the shot, so the text waits for that.
        static bool BeforeOutOfRange(CutWarningUIController __instance)
        {
            if (sFuse.Blown) return true;
            try
            {
                var now = Time.frameCount; if (now > sAsked + 1) sAsking = now; sAsked = now;
                if (IsSaw(out _) ? sCuts : now <= sBodyIn + 1) { __instance.Hide(); return false; }   // it would stay for most of a second
                return now > sAsking + 2;
            }
            catch (Exception e) { Break(e); return true; }
        }

        // Late in the frame, once everybody stands where they are seen: the stinger's beam ends there (UnderAim.cs).
        static void Ends(Vector3 at)
        {
            if (sStinger == null || sFuse.Blown) return;
            try { var line = Its.Line.Of(sStinger); if (line != null && line.positionCount > 1 && line.gameObject.activeInHierarchy) line.SetPosition(1, at); }
            catch (Exception e) { Break(e); }
        }

        static void AfterUpdateLine(ScalpelFXController __instance)
        {
            if (sFuse.Blown || Time.frameCount > sBodyIn + 1) return;
            try { var line = Its.Line.Of(__instance); if (line != null && line.positionCount > 1) line.SetPosition(1, sBody); }
            catch (Exception e) { Break(e); }
        }

        // Where this player's own beam comes out, in the world. Null until the cutter is ready.
        public static Vector3? Muzzle(bool saw)
        {
            try { if (!Find()) return null; return saw ? Its.SawFrom.Of(sSaw).TransformPoint(Its.SawOffset.Of(sSaw)) : Its.From.Of(sStinger).TransformPoint(Its.Offset.Of(sStinger)); }
            catch (Exception e) { Break(e); return null; }
        }

        // The stinger's looks; null until this PC's own cutter is ready.
        public static IScalpelData StingerLooks(out LineRenderer like)
        {
            like = null;
            try
            {
                if (!Find()) return null;
                like = Its.Line.Of(sStinger);
                var controller = sStinger.GetComponent<ScalpelController>();
                return controller == null || like == null ? null : controller.Data;
            }
            catch (Exception e) { Break(e); return null; }
        }

        // Which head is on the cutter, and how far the splitsaw's rail is turned.
        public static bool IsSaw(out float turn)
        {
            turn = 0;
            try
            {
                if (!Find()) return false;
                var tool = Its.Tool.Of(sStinger);
                var cutter = Its.Cutter.Of(sSaw);
                if (tool == null || cutter == null || tool.CurrentMode != CuttingToolController.CutterMode.Cutter) return false;
                var way = cutter.CutRotation;
                turn = way.sqrMagnitude < 0.0001f ? 0 : Vector2.SignedAngle(Vector2.up, way);
                return true;
            }
            catch (Exception e) { Break(e); return false; }
        }

        // The splitsaw's rail, measured from the cutter's body. It turns around its hub.
        public sealed class RailShape
        {
            public Mesh Mesh;
            public Material[] Materials;
            public Vector3 HubPlace, HubSize, Place, Size;
            public Quaternion HubTurn, Turn;
        }

        static Vector3? sTip, sSawTip;

        // Where the beams come out, measured from the cutter's body as in the game itself. Null until this PC's own cutter is ready.
        public static Vector3? Tip(bool saw)
        {
            if (sTip != null) return saw ? sSawTip : sTip;
            try
            {
                if (!Find()) return null;
                var tool = Its.Tool.Of(sStinger);
                var body = tool == null ? null : Its.Body.Of(tool);
                Transform a = Its.From.Of(sStinger), b = Its.SawFrom.Of(sSaw);
                if (body == null || a == null || b == null || Mathf.Abs(body.transform.lossyScale.x) < 1e-4f) return null;
                sSawTip = body.transform.InverseTransformPoint(b.TransformPoint(Its.SawOffset.Of(sSaw)));
                sTip = body.transform.InverseTransformPoint(a.TransformPoint(Its.Offset.Of(sStinger)));
                var shape = body.GetComponent<MeshFilter>();
                Coop.Instance.Log.LogInfo("Cutter: the stinger's beam starts at " + sTip.Value.ToString("F3") + " (" + a.name + ", parent " + (a.parent == null ? "none" : a.parent.name) + "), the splitsaw's at " + sSawTip.Value.ToString("F3") + " (" + b.name + ")" +
                    (shape == null || shape.sharedMesh == null ? "" : ", on " + shape.sharedMesh.name + " from " + shape.sharedMesh.bounds.min.ToString("F3") + " to " + shape.sharedMesh.bounds.max.ToString("F3")));
                return saw ? sSawTip : sTip;
            }
            catch (Exception e) { Break(e); return null; }
        }

        static RailShape sRail;

        // Null until this PC's own cutter is ready.
        public static RailShape Rail()
        {
            if (sRail != null) return sRail;
            try
            {
                if (!Find()) return null;
                var tool = Its.Tool.Of(sStinger);
                if (tool == null) return null;
                var body = Its.Body.Of(tool);
                var rail = Its.Rail.Of(tool);
                var hub = Its.RailHub.Of(sSaw);
                var shape = rail == null ? null : rail.GetComponent<MeshFilter>();
                if (body == null || hub == null || hub.parent == null || shape == null || shape.sharedMesh == null) return null;
                if (Mathf.Abs(body.transform.lossyScale.x) < 1e-4f || Mathf.Abs(hub.lossyScale.x) < 1e-4f) return null;
                sRail = new RailShape
                {
                    Mesh = shape.sharedMesh,
                    Materials = rail.sharedMaterials,
                    HubPlace = body.transform.InverseTransformPoint(hub.position),
                    HubSize = Over(hub.lossyScale, body.transform.lossyScale),
                    HubTurn = Quaternion.Inverse(body.transform.rotation) * hub.parent.rotation,   // before the player turns it
                    Place = hub.InverseTransformPoint(rail.transform.position),
                    Size = Over(rail.transform.lossyScale, hub.lossyScale),
                    Turn = Quaternion.Inverse(hub.rotation) * rail.transform.rotation
                };
                var mesh = body.GetComponent<MeshFilter>();
                Coop.Instance.Log.LogInfo("Splitsaw rail: " + sRail.Mesh.name + " on " + (mesh == null || mesh.sharedMesh == null ? "?" : mesh.sharedMesh.name) + ", hub at " + sRail.HubPlace.ToString("F3") + " size " + sRail.HubSize.ToString("F2") + " turn " + sRail.HubTurn.eulerAngles.ToString("F0") +
                    ", rail at " + sRail.Place.ToString("F3") + " size " + sRail.Size.ToString("F2") + " turn " + sRail.Turn.eulerAngles.ToString("F0") + ", " + string.Join(" ", sRail.Materials.Select(m => m == null ? "none" : m.name).ToArray()));
                return sRail;
            }
            catch (Exception e) { Break(e); return null; }
        }

        static Vector3 Over(Vector3 a, Vector3 b) { return new Vector3(a.x / b.x, a.y / b.y, a.z / b.z); }

        public static ICutExecutionData SawLooks(out LineRenderer like, out int hits)
        {
            like = null; hits = 0;
            try
            {
                if (!Find()) return null;
                like = Its.SawLine.Of(sSaw);
                var controller = Its.Cutter.Of(sSaw);
                if (controller == null || like == null) return null;
                hits = controller.RaycastLayerMask.value;
                return controller.ActiveCutData;
            }
            catch (Exception) { like = null; return null; }   // not set up yet: try again at the next cut
        }

        static class Lines   // the splitsaw's two beams. Filled in by Patch, so a problem here only turns this part off
        {
            static readonly Type State = AccessTools.Inner(typeof(CuttingFXController), "CutLineState");   // the game keeps it to itself
            public static readonly Private<object> A = new Private<object>(typeof(CuttingFXController), "mCutLineA"), B = new Private<object>(typeof(CuttingFXController), "mCutLineB");
            public static readonly Private<Vector3> Start = new Private<Vector3>(State, "mLineDestinationWorldStartPos"), End = new Private<Vector3>(State, "mLineDestinationWorldEndPos");
        }

        static void AfterCutLine(CuttingFXController __instance)
        {
            if (sFuse.Blown) return;
            try
            {
                var a = Lines.A.Of(__instance);
                var b = Lines.B.Of(__instance);
                var cutter = Its.Cutter.Of(__instance);
                if (sWhole != null) Over(sWhole, a, b, cutter);
                var flash = new CutFlash { Seconds = Mathf.Clamp(cutter.CutTravelDuration, 0.05f, 5), FromA = Point(Lines.Start, a), ToA = Point(Lines.End, a), FromB = Point(Lines.Start, b), ToB = Point(Lines.End, b) };
                var part = Aimed(Vectors.V(flash.FromA.Add(flash.ToA).Add(flash.FromB).Add(flash.ToB).Times(0.25)), cutter.RaycastLayerMask.value);
                flash.Part = Cutting.NameOf(part);
                if (flash.Part != 0) { flash.PartAt = Vectors.V(part.transform.position); flash.PartTurn = Vectors.R(part.transform.rotation); }
                Coop.Instance.SendFlash(flash);
            }
            catch (Exception e) { Break(e); }
        }

        // The game's beams only swing as far as there is a part of the ship, and with none in reach they go straight ahead. With somebody in the way they swing over the whole line, and
        // are on it where that body is: they come from the tool and not from the eyes, so aimed at something far behind they would be seen to go by beside it.
        static void Over(CutFlash whole, object a, object b, CuttingController cutter)
        {
            var eyes = LynxCameraController.MainCameraTransform.position; var from = BodyMeshes.P(eyes); var range = cutter.ActiveCutData.Range; var nearest = float.MaxValue;
            foreach (var sweep in new[] { new Sweep(from, P(whole.FromA), P(whole.ToA)), new Sweep(from, P(whole.FromB), P(whole.ToB)) })
                foreach (var body in Coop.Instance.InReach()) if (body.Meets(sweep, range, out var far, true)) nearest = Mathf.Min(nearest, far);
            if (nearest == float.MaxValue) return;
            Vector3 There(Vec far) => eyes + (Vectors.V(far) - eyes).normalized * nearest;
            Lines.Start.Set(a, There(whole.FromA)); Lines.End.Set(a, There(whole.ToA)); Lines.Start.Set(b, There(whole.FromB)); Lines.End.Set(b, There(whole.ToB));
        }
        static P3 P(Vec v) => new P3(v.X, v.Y, v.Z);

        // The whole cut, as the game makes it in the ship: in the plane through the player's eyes and the line on their screen, from its middle out to both ends.
        // The beams that are seen only go as far as there is a part of the ship, and with none in reach they don't swing at all. A body is cut all the same.
        static CutFlash sWhole;
        static void AfterCutting() { var whole = sWhole; sWhole = null; if (whole != null) try { Coop.Instance.Swung(whole); } catch (Exception e) { Break(e); } }
        static void BeforeCutting(CuttingFXController __instance, CuttingChangedEvent __0)
        {
            sWhole = null;
            if (sFuse.Blown || (__0.State != CuttingChangedEvent.CutState.Cutting && __0.State != CuttingChangedEvent.CutState.Missed)) return;
            sCuts = false;
            try
            {
                sWhole = Whole(Its.Cutter.Of(__instance), __0.Data);
            }
            catch (Exception e) { Break(e); }
        }

        // The cut that this line would make right now, whether it is made or not: the reticle asks for that in every frame. Null when nobody can say.
        public static CutFlash Whole(CuttingController cutter, ICutLineData line)
        {
            if (sFuse.Blown) return null;
            try
            {
                var camera = LynxCameraController.MainCamera; if (cutter == null || line == null || camera == null) return null;
                CuttingController.GetRotatedCutLine(line, cutter.CutRotation, out var aside, out var along);
                float wide = LynxCameraController.ScreenWidth, range = cutter.ActiveCutData.Range; Vector2 middle = LynxCameraController.ScreenCenter + aside * wide, half = along * (line.CutLineWidth * wide / 2);
                Vec Far(Vector2 at) { var ray = camera.ScreenPointToRay(at); return Vectors.V(camera.transform.position + ray.direction * range); }
                var from = Far(middle);
                return new CutFlash { Seconds = Mathf.Clamp(cutter.CutTravelDuration, 0.05f, 5), FromA = from, ToA = Far(middle - half), FromB = from, ToB = Far(middle + half) };
            }
            catch (Exception e) { Break(e); return null; }
        }

        // The stinger's beam stays in whoever is in its way. The game's own look leaves bodies out, so the beam would go on to the part behind them, and burn that; and as it comes from the
        // tool and not from the eyes, it would go by beside the body that the player aims at.
        static bool BeforeTargeting(ScalpelController __instance)
        {
            if (sFuse.Blown) return true;
            try
            {
                var target = __instance.Target; if (target == null || __instance.Data == null) return true;
                UnderAim.Watch(__instance); if (!UnderAim.Stinger(out var on)) return true;
                target.Reset(__instance.Data.Range); target.Position = on.Place; return false;
            }
            catch (Exception e) { Break(e); return true; }
        }

        static Vec Point(Private<Vector3> end, object line) { var v = end.Of(line); return new Vec(v.x, v.y, v.z); }

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Lines)); UnderAim.Met = Ends;
            patches.Add(typeof(CuttingFXController), "StartCutLine", after: "AfterCutLine");
            patches.Add(typeof(CuttingFXController), "OnCuttingChangedEvent", before: "BeforeCutting", after: "AfterCutting");
            patches.Add(typeof(ScalpelController), "UpdateTargeting", before: "BeforeTargeting");
            patches.Add(typeof(ScalpelFXController), "UpdateLine", after: "AfterUpdateLine");
            patches.Add(typeof(CutWarningUIController), "ShowOutOfRange", before: "BeforeOutOfRange", optional: true);
        }
    }

    // One beam of another player, with the sparks where it ends.
    public sealed class BeamLine
    {
        static readonly int Start = Shader.PropertyToID("Start"), Stop = Shader.PropertyToID("Stop");

        readonly LineRenderer mLine;
        FXElement mSparks, mKind;

        public BeamLine(Transform parent, LineRenderer like)
        {
            var holder = new GameObject("beam") { layer = like.gameObject.layer };
            holder.transform.SetParent(parent, false);
            mLine = holder.AddComponent<LineRenderer>();
            mLine.useWorldSpace = true;
            mLine.textureMode = like.textureMode;
            mLine.alignment = LineAlignment.View;
            mLine.numCapVertices = like.numCapVertices;
            mLine.colorGradient = like.colorGradient;
            mLine.shadowCastingMode = ShadowCastingMode.Off;
            mLine.receiveShadows = false;
            mLine.positionCount = 0;
        }

        public void Show(Vector3 from, Vector3 to, Material material, float startWidth, float endWidth, FXElement sparks, Quaternion turn)
        {
            if (mLine.sharedMaterial != material) mLine.sharedMaterial = material;
            mLine.startWidth = startWidth; mLine.endWidth = endWidth;
            mLine.positionCount = 2;
            mLine.SetPosition(0, from); mLine.SetPosition(1, to);
            if (sparks != mKind || (sparks != null && mSparks == null)) { End(); Begin(sparks, to, turn); }
            if (mSparks != null) mSparks.transform.SetPositionAndRotation(to, turn);
        }

        public void Hide() { if (mLine.positionCount > 0) mLine.positionCount = 0; End(); }

        void Begin(FXElement kind, Vector3 at, Quaternion turn)
        {
            mKind = kind;
            if (kind == null || GameSession.SpawnPoolManager == null) return;
            mSparks = GameSession.SpawnPoolManager.SpawnObject<FXElement>(kind, at, turn, null, null);
            if (mSparks == null) return;
            var effect = mSparks.GetComponentInChildren<VisualEffect>();
            if (effect != null) effect.SendEvent(Start);
            var light = mSparks.GetComponentInChildren<Light>();
            if (light != null) light.enabled = true;
        }

        void End()
        {
            mKind = null;
            if (mSparks != null)
            {
                var effect = mSparks.GetComponentInChildren<VisualEffect>();
                if (effect != null) effect.SendEvent(Stop);
                var light = mSparks.GetComponentInChildren<Light>();
                if (light != null) light.enabled = false;
                mSparks.DetachElement();   // back to the game once the last sparks are out
            }
            mSparks = null;
        }
    }

    // All beams of one other player.
    public sealed class Beams
    {
        readonly Transform mRoot;
        BeamLine mStinger, mSawA, mSawB;
        CutFlash mFlash;
        float mFlashed;
        static readonly Fuse sFuse = new Fuse(FeatureId.Beams);   // one for all of them

        public Beams(Transform root) { mRoot = root; }

        public string Showing { get; private set; }   // "stinger", "saw" or null

        public void Flash(CutFlash flash) { mFlash = flash; mFlashed = Time.time; }
        public bool Swings => mFlash != null && Time.time - mFlashed < mFlash.Seconds;   // the splitsaw cuts right now

        public void Hide()
        {
            mFlash = null;
            Showing = null;
            if (mStinger != null) mStinger.Hide();
            HideSaw();
        }

        void HideSaw() { if (mSawA != null) mSawA.Hide(); if (mSawB != null) mSawB.Hide(); }

        public void Update(Vector3 from, Beam beam, Vec hit)
        {
            if (sFuse.Blown) { if (Showing != null) Gone(); return; }   // another player's beams broke while these were on
            Showing = null;
            try { Sting(from, beam, new Vector3(hit.X, hit.Y, hit.Z)); Saw(from); }
            catch (Exception e) { Coop.Instance.Blew(sFuse, e); Gone(); }
        }

        void Gone() { try { Hide(); } catch (Exception) { } }

        void Sting(Vector3 from, Beam beam, Vector3 to)
        {
            LineRenderer like = null;
            var looks = beam == Beam.None ? null : OwnCutter.StingerLooks(out like);
            if (looks == null) { if (mStinger != null) mStinger.Hide(); return; }
            if (mStinger == null) mStinger = new BeamLine(mRoot, like);
            Showing = "stinger";
            mStinger.Show(from, to, looks.LineMaterial, looks.LineStartWidth, looks.LineEndWidth, beam == Beam.Melting ? looks.HitFX : beam == Beam.Hard ? looks.UncuttableHitFX : null, Facing(from - to));
        }

        static Quaternion Facing(Vector3 way) { return way.sqrMagnitude < 1e-6f ? Quaternion.identity : Quaternion.LookRotation(way); }

        void Saw(Vector3 from)
        {
            if (mFlash == null) return;
            var part = (Time.time - mFlashed) / mFlash.Seconds;
            LineRenderer like = null;
            var hits = 0;
            var looks = part >= 1 ? null : OwnCutter.SawLooks(out like, out hits);
            if (looks == null) { mFlash = null; HideSaw(); return; }
            if (mSawA == null) { mSawA = new BeamLine(mRoot, like); mSawB = new BeamLine(mRoot, like); }
            Showing = "saw";
            Sweep(mSawA, from, mFlash.FromA, mFlash.ToA, part, looks, hits);
            Sweep(mSawB, from, mFlash.FromB, mFlash.ToB, part, looks, hits);
        }

        static void Sweep(BeamLine line, Vector3 from, Vec start, Vec end, float part, ICutExecutionData looks, int hits)
        {
            var to = Vector3.Lerp(new Vector3(start.X, start.Y, start.Z), new Vector3(end.X, end.Y, end.Z), part);
            var way = (to - from).normalized;
            RaycastHit hit;
            var found = Physics.Raycast(from, way, out hit, looks.Range, hits);
            line.Show(from, found ? hit.point : to, looks.CuttingBeamMaterial, looks.CuttingBeamStartWidth, looks.CuttingBeamEndWidth, found ? looks.CuttingBeamImpactFX : null, Facing(found ? hit.normal : -way));
        }
    }
}
