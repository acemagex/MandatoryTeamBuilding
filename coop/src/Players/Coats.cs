// What lies on a whole suit after some deaths: soot or frost (Fate.cs). Every player has painted materials, so on each part of the figure a few numbers of its own one are overridden, once, and that goes away
// again by clearing them. Not on the ends of cuts: those are parts of their own, and may glow (SawMarks.cs).
// Frost is the game's own: the suit has the shader of the ship's parts, and one number in it lays the game's rime over the color and leaves the shine and the relief as they are (FrozenMaterialDrawerSystem).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    public static class Coats
    {
        const float Soot = 0.3f;        // how much of the suit's own color is left, as a color picker counts: about 7% of the light
        const float Tint = 0.25f;       // how much of the player's color comes through our own frost, which is for what can't have the game's: glass, and the grey over a wound
        const float Iced = 0.75f;       // how thick frost or soot lies on glass

        static readonly int Color = Shader.PropertyToID("_BaseColor"), Map = Shader.PropertyToID("_BaseColorMap"), Glow = Shader.PropertyToID("_EmissiveColor"), Smooth = Shader.PropertyToID("_Smoothness"), Metal = Shader.PropertyToID("_Metallic"),
            SmoothMin = Shader.PropertyToID("_SmoothnessRemapMin"), SmoothMax = Shader.PropertyToID("_SmoothnessRemapMax"), MetalMin = Shader.PropertyToID("_MetallicRemapMin"), MetalMax = Shader.PropertyToID("_MetallicRemapMax");
        public static readonly int Freezes = Shader.PropertyToID("_FreezingIntensity");
        static readonly string[] sMarks = { "_StencilRef", "_StencilWriteMask", "_StencilRefDepth", "_StencilWriteMaskDepth", "_StencilRefGBuffer", "_StencilWriteMaskGBuffer", "_StencilRefMV", "_StencilWriteMaskMV" };   // which kind of surface the light takes it for: each shader has its own numbers for that
        static readonly string[] sGrains = { "_NoiseMap", "_MicroAlbedo" };   // pictures that only that shader asks for
        static MaterialPropertyBlock sPaint; static Texture2D sFrost; static volatile byte[] sPainted; static BodyKit sKit;
        static readonly Dictionary<Material, Material> sIced = new Dictionary<Material, Material>(), sFirst = new Dictionary<Material, Material>();   // from the suit's own to the one that can freeze, and back

        // Ahead of time and aside, so that the first one who freezes costs no hitch. Without it, it is painted then.
        public static void Prepare(BodyKit kit) { sKit = kit; ThreadPool.QueueUserWorkItem(_ => { try { sPainted = FrostPaint.Paint(); } catch (Exception) { } }); }

        // None takes it off again.
        public static void Put(Renderer on, Coat coat, int player)
        {
            var was = on.sharedMaterial; if (was != null && sFirst.TryGetValue(was, out var first)) on.sharedMaterial = was = first;
            if (coat == Coat.None || was == null) { on.SetPropertyBlock(null); return; }
            sPaint ??= new MaterialPropertyBlock(); sPaint.Clear();
            if (coat == Coat.Frosted && Icy(was) is Material icy) { if (icy != was) on.sharedMaterial = icy; sPaint.SetFloat(Freezes, Frozen); on.SetPropertyBlock(sPaint); return; }
            var its = was.HasProperty(Color) ? was.GetColor(Color) : UnityEngine.Color.white; var glass = was.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"); var solid = glass ? Mathf.Max(its.a, Iced) : its.a;
            if (coat == Coat.Charred) { its *= Soot; Shine(0, 0.2f); sPaint.SetColor(Glow, UnityEngine.Color.black); }   // its lamps are burnt out too
            else { its = UnityEngine.Color.Lerp(UnityEngine.Color.white, Avatar.Suits[player >= 0 && player < Avatar.Suits.Length ? player : 0], Tint); Shine(0.25f, 0.5f); sPaint.SetTexture(Map, Frost()); }
            its.a = solid; sPaint.SetColor(Color, its); on.SetPropertyBlock(sPaint);
        }

        // What the game gives a part that is frozen through.
        public static float Frozen
        {
            get
            {
                var all = Main.Instance == null ? null : Main.Instance.MainSettings; var cold = all == null ? null : all.ElementalSettings; var ramp = cold == null ? null : cold.FrozenMaterialRamp;
                return ramp == null || ramp.length == 0 ? 1 : ramp.Evaluate(1);
            }
        }

        static bool Can(Material m) => m.HasProperty(Freezes) && m.shader.name != "HDRP/Lit";   // the helmet's has the number saved as well, and does nothing with it

        // The material that this one freezes in, or null if there is none. Most of the suit's can by themselves. The helmet has another shader, so it gets a copy with that of the rest, once for each player's color.
        static Material Icy(Material was)
        {
            if (Can(was)) return was; if (sIced.TryGetValue(was, out var made)) return made;
            var like = sKit?.Materials?.FirstOrDefault(m => m != null && Can(m));
            if (like != null && was.IsKeywordEnabled("_MASKMAP") && was.IsKeywordEnabled("_NORMALMAP") && !was.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"))   // the game has that shader only for materials with these pictures
            {
                made = new Material(was) { name = was.name + " frozen", hideFlags = HideFlags.HideAndDontSave, shader = like.shader, shaderKeywords = was.shaderKeywords, renderQueue = was.renderQueue };
                foreach (var mark in sMarks) if (like.HasProperty(mark)) made.SetFloat(mark, like.GetFloat(mark));
                foreach (var grain in sGrains) if (like.HasProperty(grain) && made.GetTexture(grain) == null) made.SetTexture(grain, like.GetTexture(grain));
                sFirst[made] = was;
            }
            return sIced[was] = made;
        }

        // A material with a picture of what shines goes by the two ends of that, one without by a number.
        static void Shine(float least, float most) { sPaint.SetFloat(SmoothMin, least); sPaint.SetFloat(SmoothMax, most); sPaint.SetFloat(Smooth, (least + most) / 2); sPaint.SetFloat(Metal, 0); sPaint.SetFloat(MetalMin, 0); sPaint.SetFloat(MetalMax, 0); }

        static Texture2D Frost()
        {
            if (sFrost != null) return sFrost;
            var made = new Texture2D(FrostPaint.Wide, FrostPaint.Wide, TextureFormat.RGB24, true) { name = "ShipCoop frost", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            made.SetPixelData(sPainted ?? FrostPaint.Paint(), 0); made.Apply(true, true); sPainted = null; return sFrost = made;
        }
    }
}
