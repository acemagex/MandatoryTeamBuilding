// How it looks where a splitsaw cuts somebody, as on a part of the ship: sparks where the beams meet them, fewer than there, and ends that glow until they have cooled. Shown at every gore level, as it is heat and no gore.
//
//   SawMarks.Swung(player, flash);   a splitsaw's beams begin to swing on this screen, this player's own or another one's
//   SawMarks.Hot()                   when a splitsaw's cut is made: the time that goes with the ends that it lays open (ShapePart.Since)
//   SawMarks.Ends                    the ends that are hot in this frame: where, whose, and how hot still, for a sizzle that fades with the glow
//   SawMarks.Left(since)             the same for one end: from 1 to 0, by the game's own time and curve
//
// The game itself has neither for a player: its beams only look for parts of the ship, and its glow is worked out in the faces that it cuts. The sparks are its own effect, and the glow has its time, curve and color.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using Carbon.Core.Unity;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.VFX;
using Set = ShipCoop.Dials.SawMarks;

namespace ShipCoop
{
    // Number: its own for as long as it is on this figure. Own: on this player's own living body. Left: from 1 to 0, whatever the dial says of its light.
    public struct HotEnd { public uint Number; public Vector3 Place; public bool Own; public float Left; }

    public static class SawMarks
    {
        const float Above = 0.02f;   // metres: the sparks begin so far outside of the rounded shapes, as those are a little inside of the suit in places

        internal static Action<Exception> Broken = e => { };
        static bool sOn;

        // ---- What others call

        public static void Swung(int player, CutFlash flash)
        {
            if (!sOn || player < 0 || player >= sSwings.Length || flash.Seconds <= 0) return;
            var swing = sSwings[player]; swing.Flash = flash; swing.Start = Time.time;
        }

        // Cold when nothing is to glow. It never stops a cut.
        public static float Hot()
        {
            if (!sOn) return ShapePart.Cold;
            try { Read(); } catch (Exception e) { Broken(e); }
            if (sLasts <= 0) return ShapePart.Cold;
            sUntil = Time.time + sLasts; return Time.time;
        }

        // The one place that says how hot a cut still is.
        public static float Left(float since) => sOn ? CutHeat.Left(Time.time - since, sLasts, sFalloff) : 0;

        // Both ends of each cut, of the living and the dead, from the frame in which they are seen until they are cold or closed. Made anew in every frame, in Late.
        public static IReadOnlyList<HotEnd> Ends => sEnds;
        static readonly List<HotEnd> sEnds = new List<HotEnd>();

        // ---- In every frame

        internal static void Begin() { sOn = true; sLooks = 0; Read(); }
        internal static void Late(Coop coop) { foreach (var swing in sSwings) if (swing.Flash != null) Sweep(coop, swing); Glow(coop); }
        internal static void End(Coop coop) { sOn = false; foreach (var swing in sSwings) swing.End(); if (Glowing > 0 || sEnds.Count > 0) Glows(coop); }

        // ---- The sparks

        sealed class Swing
        {
            public CutFlash Flash; public float Start; public readonly Spray A = new Spray(), B = new Spray();
            public void End() { Flash = null; A.End(); B.End(); }
        }

        static readonly Swing[] sSwings = Enumerable.Range(0, Session.MaxPlayers).Select(_ => new Swing()).ToArray();
        static readonly List<PlayerBody> sThere = new List<PlayerBody>();

        public static int Sprays; public static float Burnt, Met;   // for tests: how often sparks began on somebody, and for how many seconds they were on, of those in which a beam met somebody

        static void Sweep(Coop coop, Swing swing)
        {
            var player = Array.IndexOf(sSwings, swing); var part = (Time.time - swing.Start) / swing.Flash.Seconds; var walls = 0;
            var from = player == coop.MyNumber ? OwnCutter.Muzzle(true) : coop.MuzzleOf(player); var looks = part >= 1 || from == null || Set.Sparks <= 0 ? null : OwnCutter.SawLooks(out _, out walls);
            if (looks == null) { swing.End(); return; }
            sThere.Clear(); foreach (var id in coop.Visible()) if (id != player) sThere.Add(coop.FigureOf(id));
            var own = coop.Own.Body; if (own != null && player != coop.MyNumber && own.Root.activeSelf) sThere.Add(own);
            foreach (var piece in coop.Dead.Pieces) sThere.Add(piece.Figure);
            var flash = swing.Flash; Beam(swing.A, from.Value, flash.FromA, flash.ToA, part, looks, walls); Beam(swing.B, from.Value, flash.FromB, flash.ToB, part, looks, walls); sThere.Clear();
        }

        // The same line as the beam that is seen (Beams.cs). It goes on behind them, and does there what it always does.
        static void Beam(Spray spray, Vector3 from, Vec start, Vec end, float part, ICutExecutionData looks, int walls)
        {
            var way = (Vector3.Lerp(Vectors.V(start), Vectors.V(end), part) - from).normalized; var reach = Physics.Raycast(from, way, out var wall, looks.Range, walls) ? wall.distance : looks.Range;
            var nearest = float.MaxValue; var outward = new P3();
            foreach (var body in sThere) if (body != null && !body.Gone && body.Touches(BodyMeshes.P(from), BodyMeshes.P(way), reach, out var far, out var there) && far < nearest) { nearest = far; outward = there; }
            if (nearest == float.MaxValue) { spray.End(); return; }
            var off = BodyMeshes.V(outward); if (off.sqrMagnitude < 0.5f) off = -way;
            spray.Show(looks.CuttingBeamImpactFX, from + way * nearest + off * Above, Quaternion.LookRotation(off), Set.Sparks / 100);
        }

        // One of the game's effects, from the store that its own cuts take theirs from: whatever is changed on it is put back.
        sealed class Spray
        {
            static readonly int Start = Shader.PropertyToID("Start"), Stop = Shader.PropertyToID("Stop");
            FXElement mSparks; VisualEffect mEffect; Light mLight; HDAdditionalLightData mLamp; float mDimmer; bool mBurns; readonly Thinned mThinned = new Thinned();

            public void Show(FXElement kind, Vector3 at, Quaternion turn, float share)
            {
                if (mSparks == null && !Begin(kind, at, turn)) return;
                mSparks.transform.SetPositionAndRotation(at, turn); if (mLamp != null) mLamp.lightDimmer = mDimmer * share;
                var burns = mThinned.Next(share, Time.deltaTime); Met += Time.deltaTime; if (burns) Burnt += Time.deltaTime;
                if (burns != mBurns && mEffect != null) mEffect.SendEvent(burns ? Start : Stop);
                mBurns = burns;
            }

            // False: there is none now, as when it wouldn't be in the picture.
            bool Begin(FXElement kind, Vector3 at, Quaternion turn)
            {
                if (kind == null || GameSession.SpawnPoolManager == null) return false;
                mSparks = GameSession.SpawnPoolManager.SpawnObject<FXElement>(kind, at, turn, null, null); if (mSparks == null) return false;
                mEffect = mSparks.GetComponentInChildren<VisualEffect>(); mLight = mSparks.GetComponentInChildren<Light>(); mLamp = mSparks.GetComponentInChildren<HDAdditionalLightData>();
                if (mLamp != null) mDimmer = mLamp.lightDimmer;
                if (mLight != null) mLight.enabled = true;
                mBurns = false; mThinned.Begin(); Sprays++; return true;
            }

            public void End()
            {
                if (mSparks != null)
                {
                    if (mEffect != null) mEffect.SendEvent(Stop);
                    if (mLight != null) mLight.enabled = false;
                    if (mLamp != null) mLamp.lightDimmer = mDimmer;
                    mSparks.DetachElement();   // back to the game once the last sparks are out
                }
                mSparks = null; mEffect = null; mLight = null; mLamp = null;
            }
        }

        // ---- The glow

        static readonly int Emissive = Shader.PropertyToID("_EmissiveColor"), Exposed = Shader.PropertyToID("_EmissiveExposureWeight"), Tinted = Shader.PropertyToID("_AlbedoAffectEmissive"), CutGlow = Shader.PropertyToID("_CutGlow");
        static float sLasts, sUntil; static Func<float, float> sFalloff; static Vector4 sColor; static MaterialPropertyBlock sPaint; static int sLooks;

        public static int Glowing { get; private set; }   // for tests: how many ends glow in this frame
        public static float Lasts => sLasts;              // the same: the game's own time, in seconds. 0: it wasn't found

        // How the game's own cuts cool. It has one such asset for all parts, and nearly all have the same kind of cut face. Once found, it is kept: the game may put it away with a ship.
        // It looks as a ship begins, and once more at the first cut there: each look goes through all that is loaded.
        static void Read()
        {
            if (sLasts > 0 || sLooks >= 2) return;
            sLooks++;
            var cools = Resources.FindObjectsOfTypeAll<ScorchGlowAsset>().Select(a => a.Data).FirstOrDefault(d => d != null && d.GlowTime > 0 && d.Falloff != null && d.Falloff.length > 1);
            var glows = Resources.FindObjectsOfTypeAll<ShatterableComponentAsset>().Select(Face).Where(m => m != null && m.HasProperty(CutGlow)).GroupBy(m => m.GetVector(CutGlow)).OrderByDescending(g => g.Count()).FirstOrDefault();
            if (cools == null || glows == null)
            {
                if (sLooks == 2) Coop.Instance.Log.LogWarning("Cuts through somebody don't glow, as the game's own " + (cools == null ? "time" : "color") + " for that wasn't found");
                return;
            }
            var curve = new AnimationCurve(cools.Falloff.keys) { preWrapMode = cools.Falloff.preWrapMode, postWrapMode = cools.Falloff.postWrapMode };
            sFalloff = curve.Evaluate; sColor = glows.Key; sPaint = new MaterialPropertyBlock(); sLasts = cools.GlowTime;
            Coop.Instance.Log.LogInfo("Saw marks: a cut glows for " + sLasts.ToString("F1") + " s, as the game's do, half of the way at " + (sFalloff(0.5f) * 100).ToString("F0") + "%, in the color " + sColor.ToString("F1") + " of " + glows.First().name);
        }

        static Material Face(ShatterableComponentAsset of) { var how = of.Data == null ? null : of.Data.UvMapper; return how == null ? null : how.FillMaterial; }

        static void Glow(Coop coop) { if (Time.time <= sUntil || Glowing > 0 || sEnds.Count > 0) Glows(coop); }

        static void Glows(Coop coop)
        {
            Glowing = 0; sEnds.Clear();
            for (var id = 0; id < Session.MaxPlayers; id++) { var body = coop.FigureOf(id); if (body == null) continue; body.Glow(); body.Hot(sEnds, body == coop.Own.Body); }
            foreach (var piece in coop.Dead.Pieces) { piece.Figure.Glow(); piece.Figure.Hot(sEnds, false); }
            coop.Wounds?.Arms.Glow();
        }

        // Whoever shows an end asks for this, for as long as anything glows. part: which of its materials, or -1 for all. The end has the shape and the picture that it has: the light is only added to it, so its bones come out as
        // it cools. A vector, as a color would be taken for one that isn't light.
        internal static void Paint(Renderer by, int part, float since)
        {
            var left = Left(since) * Set.Bright / 100; MaterialPropertyBlock paint = null;
            if (left > 0) { paint = sPaint; paint.SetVector(Emissive, sColor * left); paint.SetFloat(Exposed, 1); paint.SetFloat(Tinted, 0); Glowing++; } else if (part < 0 && !by.HasPropertyBlock()) return;
            if (part < 0) by.SetPropertyBlock(paint); else by.SetPropertyBlock(paint, part);
        }
    }

    sealed class SawMarksFeature : Feature
    {
        readonly Coop mCoop;
        public SawMarksFeature(Coop coop) { mCoop = coop; }

        public override FeatureId Is => FeatureId.SawMarks;
        public override When Runs => When.InShip;
        public override void Begin(int visit) { SawMarks.Broken = Broke; SawMarks.Begin(); }
        public override void Late() { SawMarks.Late(mCoop); }
        public override void End() { SawMarks.End(mCoop); }
    }
}
