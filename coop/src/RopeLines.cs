// Grapple lines and tethers, as the other players see them. They only look like something: what they pull on is
// moved by the game of the player who fired them, and shared like everything else that moves.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using Carbon.Core.Unity;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShipCoop
{
    // What a line is made of, taken from this PC's own tools.
    public sealed class RopeLooks
    {
        public List<GrappleLineSettingsAsset> Lines;
        public float BendFrom, BendTo;
        public FXElement HookFrom, HookTo;
        // For when it is about to break, and breaks.
        public FXElement Crackle, Along, AtBarrel, AtHook;
        public float AlongSeconds;
    }

    // This PC's own grapple and tethers.
    public static class OwnRopes
    {
        static class Its
        {
            public static readonly Private<GrapplingHook, LaserRope> Rope = new Private<GrapplingHook, LaserRope>("m_GrapplingRope");
            public static readonly Private<GrapplingHook, IGrapplingHookData> Data = new Private<GrapplingHook, IGrapplingHookData>("mData");
            public static readonly Private<GrapplingHook, Transform> Barrel = new Private<GrapplingHook, Transform>("m_GrapplingGunBarrel");
            public static readonly Private<GrapplingHook, GameObject> Gun = new Private<GrapplingHook, GameObject>("m_GrappleGunMeshRoot");
            public static readonly Private<LaserRope, FXElement[]> Release = new Private<LaserRope, FXElement[]>("m_RopeReleaseFX");
            public static readonly Private<LaserRope, float> ReleaseSeconds = new Private<LaserRope, float>("m_RopeReleaseTravelSpeed");   // the game calls it a speed, and uses it as a time
            public static readonly Private<LaserRope, FXElement> Crossed = new Private<LaserRope, FXElement>("m_RopeIntersectionFX");
            public static readonly Private<LaserRope, Carbon.Audio.Unity.UnityWwiseObjectIDWrapper> Tension = new Private<LaserRope, Carbon.Audio.Unity.UnityWwiseObjectIDWrapper>("m_RopeTensionAudioParameter");
            public static readonly Private<LaserRope, List<GrappleLineSettingsAsset>> Lines = new Private<LaserRope, List<GrappleLineSettingsAsset>>("mRopeInstance");
            public static readonly Private<TetherController, List<Tether>> Active = new Private<TetherController, List<Tether>>("mActiveTethers");
            public static readonly Private<TetherController, ITethersData> Tethers = new Private<TetherController, ITethersData>("mData");
            public static readonly Private<Tether, GrappleUpgradesVFXSettings> Upgrades = new Private<Tether, GrappleUpgradesVFXSettings>("m_GrappleUpgradesVFX");
            public static readonly Private<Tether, int> Level = new Private<Tether, int>("m_BaseTetherUpgradeVFXLevel");
            public static readonly Private<Tether, FXElement> HookFrom = new Private<Tether, FXElement>("m_HookPrefab");
            public static readonly Private<Tether, FXElement> HookTo = new Private<Tether, FXElement>("m_TetherEndPrefab");
        }

        static GrapplingHook sHook;
        static TetherController sTool;
        static float sNextLook;
        static bool sTold;
        static readonly Fuse sFuse = new Fuse(FeatureId.OwnLines);

        static bool Find()
        {
            if (sFuse.Blown) return false;
            if (sHook != null && sTool != null) return true;
            if (Time.realtimeSinceStartup < sNextLook) return false;
            sNextLook = Time.realtimeSinceStartup + 2;
            sHook = OwnCutter.Own<GrapplingHook>();
            sTool = OwnCutter.Own<TetherController>();
            return sHook != null && sTool != null;
        }

        public static GrapplingHook Tool { get { return Find() ? sHook : null; } }
        public static IGrapplingHookData Data(GrapplingHook hook) { return Its.Data.Of(hook); }
        public static Vector3 Barrel(GrapplingHook hook) { return Its.Barrel.Of(hook).position; }

        static void Break(Exception e) { Coop.Instance.Blew(sFuse, e); }

        public static RopeEnd Place(Rigidbody body, Vector3 point, Vector3 normal)
        {
            var share = Coop.Instance.Share;
            var name = share == null ? 0 : share.NameOf(body);
            var part = name == 0 ? null : Cutting.Find(name);
            if (part != null) { point = part.transform.InverseTransformPoint(point); normal = part.transform.InverseTransformDirection(normal); }
            return new RopeEnd { Part = part == null ? 0 : name, Point = new Vec(point.x, point.y, point.z), Normal = new Vec(normal.x, normal.y, normal.z) };
        }

        static bool Sane(Vector3 v) { return Vec.Sane(v.x) && Vec.Sane(v.y) && Vec.Sane(v.z); }

        public static Rope Grapple(out RopeEnd end)
        {
            end = new RopeEnd();
            try
            {
                if (!Find()) return Rope.None;
                var rope = Its.Rope.Of(sHook);
                if (rope == null || !rope.IsInitialized) return Rope.None;
                var to = rope.EndAnchorData;
                if (to.Anchor == null) return Rope.None;
                if (rope.State == LaserRope.RopeState.Traveling)
                {
                    if (!Sane(rope.VisualEndPoint)) return Rope.None;
                    end = Place(null, rope.VisualEndPoint, Vector3.zero);
                    return Rope.Flying;
                }
                if (!Sane(to.WorldAttachPoint)) return Rope.None;
                end = Place(to.Anchor, to.WorldAttachPoint, to.WorldAttachNormal);
                return Rope.Hooked;
            }
            catch (Exception e) { Break(e); return Rope.None; }
        }

        public static int Count { get { try { var all = Find() ? Its.Active.Of(sTool) : null; return all == null ? 0 : all.Count(t => t != null); } catch (Exception) { return 0; } } }

        public static Ropes Tethers(int visit)
        {
            var ropes = new Ropes { Visit = visit };
            try
            {
                var all = Find() ? Its.Active.Of(sTool) : null;
                if (all == null || all.Count == 0) return ropes;
                var from = new List<RopeEnd>();
                var to = new List<RopeEnd>();
                foreach (var tether in all)
                {
                    if (tether == null || tether.StartAnchor == null || tether.EndAnchor == null || from.Count >= Ropes.Max) continue;
                    if (!Sane(tether.WorldStartAttachPoint) || !Sane(tether.WorldEndAttachPoint)) continue;
                    from.Add(Place(tether.StartAnchor, tether.WorldStartAttachPoint, tether.WorldStartNormal));
                    to.Add(Place(tether.EndAnchor, tether.WorldEndAttachPoint, tether.WorldEndNormal));
                }
                ropes.From = from.ToArray(); ropes.To = to.ToArray();
            }
            catch (Exception e) { Break(e); }
            return ropes;
        }

        // Null until this PC's own tools are ready.
        public static RopeLooks GrappleLooks()
        {
            try
            {
                if (!Find()) return null;
                var rope = Its.Rope.Of(sHook);
                var lines = rope == null ? null : Its.Lines.Of(rope);
                var data = Its.Data.Of(sHook);
                if (lines == null || lines.Count == 0 || data == null) return null;
                var release = Its.Release.Of(rope); const int cut = (int)LaserRope.RopeReleaseType.Intersect;
                return new RopeLooks
                {
                    Lines = lines, BendFrom = rope.StartAnchorBezierFactor, BendTo = rope.EndAnchorBezierFactor, HookTo = data.HookFXPrefab,
                    Crackle = Its.Crossed.Of(rope), Along = release != null && release.Length > cut ? release[cut] : null, AlongSeconds = Its.ReleaseSeconds.Of(rope), AtBarrel = data.RopeBreakMuzzleFX, AtHook = data.RopeBreakIntersectionFX
                };
            }
            catch (Exception e) { Break(e); return null; }
        }

        // The sound of a grapple that pulls, and how strained it sounds, 0 to 100.
        public static void PullSound(bool on) { var hook = Tool; if (hook != null) Main.EventSystem.Post(MasterSFXEvent.GetEvent(on ? Data(hook).GrapplingPullStartAudioEvent : Data(hook).GrapplingPullEndAudioEvent)); }
        public static void StrainSound(float value)
        {
            var rope = Find() ? Its.Rope.Of(sHook) : null;
            if (rope != null) Main.EventSystem.Post(SetRTPCEvent.GetMasterEvent(Its.Tension.Of(rope).WwiseObjectIDWrapper, value));
        }

        public static RopeLooks TetherLooks()
        {
            try
            {
                var data = Find() ? Its.Tethers.Of(sTool) : null;
                var like = data == null ? null : data.TetherPrefab;
                var upgrades = like == null ? null : Its.Upgrades.Of(like);
                if (upgrades == null || upgrades.VFXUpgrades == null || upgrades.VFXUpgrades.Count == 0) return null;
                var looks = upgrades.VFXUpgrades[Mathf.Clamp(Its.Level.Of(like), 0, upgrades.VFXUpgrades.Count - 1)];
                return new RopeLooks { Lines = looks.Lines, BendFrom = like.StartAnchorBezierFactor, BendTo = like.EndAnchorBezierFactor, HookFrom = Its.HookFrom.Of(like), HookTo = Its.HookTo.Of(like) };
            }
            catch (Exception e) { Break(e); return null; }
        }

        static Mesh sGun;
        static Vector3 sBarrel;

        // The middle of the four prongs at the front of the gun that others are seen with. The one in your own hands is another model.
        public static Vector3 Barrel(Mesh gun)
        {
            if (sGun == gun) return sBarrel;
            sGun = gun;
            var box = gun.bounds;
            sBarrel = new Vector3(box.center.x, box.center.y + 0.74f * box.extents.y, box.max.z);   // where it is on the other model
            var how = "guessed";
            if (gun.isReadable)
            {
                var front = new Bounds(); var any = false;
                foreach (var v in gun.vertices)
                {
                    if (v.z < box.max.z - 0.15f * box.size.z) continue;
                    if (any) front.Encapsulate(v); else { front = new Bounds(v, Vector3.zero); any = true; }
                }
                sBarrel = new Vector3(front.center.x, front.center.y, box.max.z);
                how = "measured";
            }
            Coop.Instance.Log.LogInfo("Grapple line starts at " + sBarrel.ToString("F3") + " (" + how + ") on " + gun.name + " from " + box.min.ToString("F3") + " to " + box.max.ToString("F3"));
            return sBarrel;
        }

        // For finding out where the line leaves the gun.
        public static void Tell()
        {
            if (sTold || !Find()) return;
            sTold = true;
            try
            {
                var barrel = Its.Barrel.Of(sHook);
                var gun = Its.Gun.Of(sHook);
                if (barrel == null || gun == null) return;
                foreach (var shape in gun.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).Take(8))
                    Coop.Instance.Log.LogInfo("Grapple gun: " + shape.sharedMesh.name + " from " + shape.sharedMesh.bounds.min.ToString("F3") + " to " + shape.sharedMesh.bounds.max.ToString("F3") + ", the line starts at " + shape.transform.InverseTransformPoint(barrel.position).ToString("F3"));
            }
            catch (Exception e) { Coop.Instance.Log.LogWarning("Grapple gun: " + e.Message); }
        }
    }

    // One line between two points, curved like the game's.
    public sealed class RopeLine
    {
        const int Points = 24;

        readonly GameObject mHolder;
        readonly LineRenderer[] mLines;
        readonly RopeLooks mLooks;
        readonly Vector3[] mPoints = new Vector3[Points];
        FXElement mFrom, mTo, mCrackle;

        // How close it is to breaking, 0 to 1. It starts to shake, flashes red, and is all red and crackling near the end, with the game's own red.
        public float Strain;
        public static float AllRed => Dials.Ropes.RedAll / 100;
        static float SomeRed => Dials.Ropes.RedFrom / 100;
        public bool Red { get; private set; }
        public Vector3[] Path { get { return Showing ? (Vector3[])mPoints.Clone() : null; } }
        public RopeLooks Looks { get { return mLooks; } }

        void Shake(Vector3 from, Vector3 to)
        {
            var now = Time.realtimeSinceStartup;
            var red = Strain >= AllRed || (Strain > SomeRed && Mathf.PerlinNoise(now * 9, 0.5f) < (Strain - SomeRed) / (AllRed - SomeRed) * 0.8f);
            if (red != Red) { Red = red; for (var i = 0; i < mLines.Length; i++) mLines[i].sharedMaterial = red && mLooks.Lines[i].BreakingMaterial != null ? mLooks.Lines[i].BreakingMaterial : mLooks.Lines[i].ActiveMaterial; }
            if (Strain > 0.05f)
            {
                var along = (to - from).normalized;
                var side = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var other = Vector3.Cross(along, side);
                var size = Dials.Ropes.Shake / 100 * Strain * Strain * Mathf.Min(1, Vector3.Distance(from, to) / 3);
                for (var i = 1; i < Points - 1; i++)
                {
                    var t = i / (Points - 1f);
                    mPoints[i] += (side * (Mathf.PerlinNoise(now * 31, i * 0.9f) - 0.5f) + other * (Mathf.PerlinNoise(i * 0.9f, now * 27 + 50) - 0.5f)) * 2 * size * Mathf.Sin(t * Mathf.PI);
                }
            }
            Hook(ref mCrackle, Strain >= AllRed ? mLooks.Crackle : null, to, (from - to));
        }

        public RopeLine(Transform parent, RopeLooks looks)
        {
            mLooks = looks;
            mHolder = new GameObject("rope");
            mHolder.transform.SetParent(parent, false);
            mLines = new LineRenderer[looks.Lines.Count];
            for (var i = 0; i < mLines.Length; i++)
            {
                var one = new GameObject("line");
                one.transform.SetParent(mHolder.transform, false);
                var line = mLines[i] = one.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.startWidth = line.endWidth = looks.Lines[i].LineWidth;
                line.widthMultiplier = looks.Lines[i].LineWidth;
                line.sharedMaterial = looks.Lines[i].ActiveMaterial;
                line.positionCount = 0;
            }
        }

        // The directions say how the line leaves each end; zero for straight. Without hold the far end is still in flight.
        public void Show(Vector3 from, Vector3 away, Vector3 to, Vector3 normal, bool hold)
        {
            var reach = Vector3.Distance(from, to) * 0.45f;
            var a = from + away * Mathf.Min(mLooks.BendFrom, reach);
            var b = to + normal * Mathf.Min(mLooks.BendTo, reach);
            for (var i = 0; i < Points; i++)
            {
                var t = i / (float)(Points - 1); var u = 1 - t;
                mPoints[i] = u * u * u * from + 3 * u * u * t * a + 3 * u * t * t * b + t * t * t * to;
            }
            Shake(from, to);
            foreach (var line in mLines) { if (line.positionCount != Points) line.positionCount = Points; line.SetPositions(mPoints); }
            Hook(ref mFrom, hold ? mLooks.HookFrom : null, from, away);
            Hook(ref mTo, hold ? mLooks.HookTo : null, to, normal);
        }

        static void Hook(ref FXElement made, FXElement kind, Vector3 at, Vector3 way)
        {
            if (kind == null) { End(ref made); return; }
            var turn = way.sqrMagnitude < 1e-6f ? Quaternion.identity : Quaternion.LookRotation(way);
            if (made == null)
            {
                if (GameSession.SpawnPoolManager == null) return;
                made = GameSession.SpawnPoolManager.SpawnObject<FXElement>(kind, at, turn, null, null);
            }
            if (made != null) made.transform.SetPositionAndRotation(at, turn);
        }

        static void End(ref FXElement made) { if (made != null) made.DetachElement(); made = null; }

        public bool Showing { get { return mLines.Length > 0 && mLines[0] != null && mLines[0].positionCount > 0; } }

        public void Hide()
        {
            if (mHolder == null) return;
            foreach (var line in mLines) if (line.positionCount > 0) line.positionCount = 0;
            End(ref mFrom); End(ref mTo); End(ref mCrackle);
        }

        public void Remove() { Hide(); UnityEngine.Object.Destroy(mHolder); }
    }

    // A grapple that has just broken: red, shaking hard for a moment, then torn in two, with the game's own effects for it.
    public sealed class RopeSnap
    {
        const float Crackle = 0.22f, Tear = 0.28f;

        readonly Vector3[] mPath;
        readonly RopeLooks mLooks;
        readonly GameObject mHolder = new GameObject("broken rope");
        readonly LineRenderer[] mLines;                      // both halves of each line
        readonly float mStart = Time.realtimeSinceStartup;
        FXElement mAlong;
        bool mTorn;

        public RopeSnap(RopeLine line)
        {
            mPath = line.Path; mLooks = line.Looks;
            mLines = new LineRenderer[mLooks.Lines.Count * 2];
            for (var i = 0; i < mLines.Length; i++)
            {
                var look = mLooks.Lines[i / 2];
                var one = new GameObject("line");
                one.transform.SetParent(mHolder.transform, false);
                var made = mLines[i] = one.AddComponent<LineRenderer>();
                made.useWorldSpace = true;
                made.shadowCastingMode = ShadowCastingMode.Off;
                made.startWidth = made.endWidth = look.LineWidth;
                made.widthMultiplier = look.LineWidth;
                made.sharedMaterial = look.BreakingMaterial != null ? look.BreakingMaterial : look.ActiveMaterial;
                made.positionCount = 0;
            }
            var to = mPath[mPath.Length - 1]; var way = mPath[0] - to;
            Spark(mLooks.AtHook, to, way);
            Spark(mLooks.AtBarrel, mPath[0], -way);
        }

        static FXElement Spark(FXElement kind, Vector3 at, Vector3 way)
        {
            if (kind == null || GameSession.SpawnPoolManager == null) return null;
            return GameSession.SpawnPoolManager.SpawnObject<FXElement>(kind, at, way.sqrMagnitude < 1e-6f ? Quaternion.identity : Quaternion.LookRotation(way), null, null);
        }

        Vector3 At(float t) { var x = Mathf.Clamp01(t) * (mPath.Length - 1); var i = Mathf.Min((int)x, mPath.Length - 2); return Vector3.Lerp(mPath[i], mPath[i + 1], x - i); }

        // False when it is over.
        public bool Update()
        {
            if (mHolder == null) return false;
            var age = Time.realtimeSinceStartup - mStart;
            var open = Mathf.Clamp01((age - Crackle) / Tear);
            if (age >= Crackle && !mTorn)
            {
                mTorn = true;
                Spark(mLooks.AtHook, At(0.5f), Vector3.up);
                mAlong = Spark(mLooks.Along, mPath[0], Vector3.forward);
                var effect = mAlong == null ? null : mAlong.GetComponentInChildren<UnityEngine.VFX.VisualEffect>();
                if (effect != null) effect.SendEvent(LaserRope.sLevel1ID, null);
            }
            if (mAlong != null)
            {
                var part = (age - Crackle) / Mathf.Max(0.05f, mLooks.AlongSeconds);
                if (part >= 1) { mAlong.DetachElement(); mAlong = null; } else mAlong.transform.position = At(part);
            }
            const int points = 14;
            var size = Mathf.Min(0.12f, Vector3.Distance(mPath[0], mPath[mPath.Length - 1]) * 0.04f);
            for (var half = 0; half < 2; half++)
            {
                // The halves shrink towards their ends.
                float from = half == 0 ? 0 : 0.5f + 0.5f * open, to = half == 0 ? 0.5f - 0.5f * open : 1;
                var spots = new Vector3[points];
                for (var i = 0; i < points; i++) { var t = Mathf.Lerp(from, to, i / (points - 1f)); spots[i] = At(t) + UnityEngine.Random.insideUnitSphere * size * Mathf.Sin(t * Mathf.PI) * (1 + open); }
                for (var i = half; i < mLines.Length; i += 2)
                {
                    mLines[i].positionCount = open >= 1 ? 0 : points;
                    if (open < 1) mLines[i].SetPositions(spots);
                }
            }
            if (open < 1 || mAlong != null) return true;
            Remove();
            return false;
        }

        public void Remove() { if (mAlong != null) mAlong.DetachElement(); mAlong = null; if (mHolder != null) UnityEngine.Object.Destroy(mHolder); }
    }

    // All lines of one other player.
    public sealed class RopeView
    {
        const float Forget = 10;   // they're repeated every 2 seconds

        readonly Transform mRoot;
        RopeLine mGrapple;
        readonly List<RopeLine> mTethers = new List<RopeLine>();
        Ropes mNow;
        float mHeard;
        static readonly Fuse sFuse = new Fuse(FeatureId.Lines);   // one for all of them

        public RopeView()
        {
            var root = new GameObject("ShipCoop ropes") { hideFlags = HideFlags.DontSave };
            UnityEngine.Object.DontDestroyOnLoad(root);
            mRoot = root.transform;
        }

        public int Tethers { get { return mTethers.Count(t => t.Showing); } }
        public bool Grapple { get { return mGrapple != null && mGrapple.Showing; } }

        // How many of their tethers this PC has been told of, or -1 when nothing was said for a while.
        public int Placed(int visit) => mNow == null || mNow.Visit != visit || Time.realtimeSinceStartup - mHeard > Forget ? -1 : mNow.From.Length;

        public void Set(Ropes ropes) { mNow = ropes; mHeard = Time.realtimeSinceStartup; }

        static bool Find(RopeEnd end, out Vector3 point, out Vector3 normal)
        {
            point = new Vector3(end.Point.X, end.Point.Y, end.Point.Z);
            normal = new Vector3(end.Normal.X, end.Normal.Y, end.Normal.Z);
            if (end.Part == 0) return true;
            var part = Cutting.Find(end.Part);
            if (part == null) return false;   // just cut, burned or salvaged
            point = part.transform.TransformPoint(point);
            normal = part.transform.TransformDirection(normal);
            return true;
        }

        // The line as it is now, if it shows.
        public RopeLine GrappleLine { get { return Grapple ? mGrapple : null; } }

        public void ShowGrapple(Vector3 barrel, Vector3 ahead, Rope rope, RopeEnd hook, float strain)
        {
            if (sFuse.Blown) { Gone(); return; }
            try
            {
                Vector3 to, normal;
                if (rope == Rope.None || !Find(hook, out to, out normal)) { HideGrapple(); return; }
                if (mGrapple == null)
                {
                    var looks = OwnRopes.GrappleLooks();
                    if (looks == null) return;
                    mGrapple = new RopeLine(mRoot, looks);
                }
                mGrapple.Strain = strain;
                mGrapple.Show(barrel, ahead, to, normal, rope == Rope.Hooked);
            }
            catch (Exception e) { Fail(e); }
        }

        public void ShowTethers(int visit)
        {
            if (sFuse.Blown) { Gone(); return; }
            try
            {
                var count = mNow == null || mNow.Visit != visit || Time.realtimeSinceStartup - mHeard > Forget ? 0 : mNow.From.Length;
                while (mTethers.Count > count) { mTethers[mTethers.Count - 1].Remove(); mTethers.RemoveAt(mTethers.Count - 1); }
                for (var i = 0; i < count; i++)
                {
                    if (mTethers.Count <= i)
                    {
                        var looks = OwnRopes.TetherLooks();
                        if (looks == null) return;
                        mTethers.Add(new RopeLine(mRoot, looks));
                    }
                    Vector3 from, away, to, normal;
                    if (Find(mNow.From[i], out from, out away) & Find(mNow.To[i], out to, out normal)) mTethers[i].Show(from, away, to, normal, true); else mTethers[i].Hide();
                }
            }
            catch (Exception e) { Fail(e); }
        }

        public void HideGrapple() { if (mGrapple != null) mGrapple.Hide(); }

        public void Clear()
        {
            mNow = null;
            foreach (var tether in mTethers) tether.Remove();
            mTethers.Clear();
            if (mGrapple != null) { mGrapple.Remove(); mGrapple = null; }   // another ship may come with another upgrade
        }

        void Fail(Exception e) { Coop.Instance.Blew(sFuse, e); Gone(); }

        // Also when another player's lines broke while these were on.
        void Gone()
        {
            if (mGrapple == null && mTethers.Count == 0) return;
            try { Clear(); } catch (Exception) { }
        }
    }
}
