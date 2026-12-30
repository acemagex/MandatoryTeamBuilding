// Cracks, the opening, the mist and the light at the rim on another player's helmet (Core\Body\VisorGlass.cs), as thin meshes that hang on the bone of the
// head. The meshes and materials are made once, when somebody else is seen for the first time, and are the same for everyone. A suit that doesn't bend has none.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShipCoop
{
    sealed class VisorLook
    {
        const float MistIn = 6;     // seconds until all of it is there, and until it is gone again

        const float Bright = 3;     // of the light at the rim, when all of it is there: 1 is as bright as the screen gets without a glow around it
        const float Dark = 0.03f;   // a ring with less light than this is taken away. They aren't transparent, so without light they would be black on the glass
        static readonly float[] sRings = { 1, 0.5f, 0.2f, 0.06f };   // how much of the light each ring has, from the rim inwards

        enum What { Cracked, Shattered, Open, Edge, Mist, Rim = Mist + VisorGlass.Mists }   // Mist, Rim and the numbers after them: from the rim inwards

        static Steps sSteps; static bool sReady;
        static readonly Mesh[] sShapes = new Mesh[(int)What.Rim + VisorGlass.Rims];
        static Material sPale, sDark, sMisty, sCrease;
        // Black metal mirrors nothing, so it looks like a hole
        public static Material Hole { get { if (sDark == null) { sDark = BodyCuts.Plain("the dark in a helmet", Color.black, 0); if (sDark.HasProperty("_Metallic")) sDark.SetFloat("_Metallic", 1); } return sDark; } }
        // Where glass has folded it is white, but less so than along the cracks of one that still stands
        public static Material Crease => sCrease != null ? sCrease : (sCrease = BodyCuts.Plain("creases", new Color(0.5f, 0.5f, 0.48f), 0.3f));
        static MaterialPropertyBlock sPaint;
        static readonly int Emissive = Shader.PropertyToID("_EmissiveColor"), Exposed = Shader.PropertyToID("_EmissiveExposureWeight"), Tinted = Shader.PropertyToID("_AlbedoAffectEmissive");

        // In every frame until it is done. A suit without a visor that we know, or an error, leaves all of them whole.
        public static void Prepare(BodyKit kit)
        {
            if (sReady || kit == null || !kit.Ready) return;
            sSteps ??= new Steps(Work(kit));
            try { if (!sSteps.Run()) { sReady = true; sSteps = null; } }
            catch (Exception e) { sReady = true; sSteps = null; Array.Clear(sShapes, 0, sShapes.Length); Coop.Instance.Log.LogWarning("No cracks on visors: " + e); }
        }

        static IEnumerator Work(BodyKit kit)
        {
            VisorGlass glass = null; var shape = kit.Look.Shape; var body = kit.Body;
            yield return BodyMeshes.Aside("the visor", () => glass = VisorGlass.Of(shape, body));
            if (glass == null) { Coop.Instance.Log.LogWarning("No cracks on visors: this suit's helmet has none that we know"); yield break; }
            sPale = BodyCuts.Plain("cracks", new Color(0.85f, 0.88f, 0.9f), 0.6f); sMisty = BodyCuts.Plain("mist", new Color(0.62f, 0.65f, 0.67f), 0.1f);
            sPaint = new MaterialPropertyBlock();
            var made = new Mesh[sShapes.Length];
            made[(int)What.Cracked] = Make(glass.Cracked); made[(int)What.Shattered] = Make(glass.Shattered); yield return null;
            made[(int)What.Open] = Make(glass.Open); made[(int)What.Edge] = Make(glass.Edge); yield return null;
            for (var i = 0; i < VisorGlass.Mists; i++) { made[(int)What.Mist + i] = Make(glass.Mist[i]); yield return null; }
            for (var i = 0; i < VisorGlass.Rims; i++) made[(int)What.Rim + i] = Make(glass.Rim[i]);
            Array.Copy(made, sShapes, made.Length);
        }

        static Mesh Make(OnGlass from)
        {
            var mesh = new Mesh { name = "ShipCoop on a visor", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(Array.ConvertAll(from.At, BodyMeshes.V)); mesh.SetNormals(Array.ConvertAll(from.Out, BodyMeshes.V)); mesh.SetTriangles(from.Tri, 0); mesh.UploadMeshData(true);
            return mesh;
        }

        // ---- On one player

        readonly GameObject mHolder; readonly Transform mHead; readonly MeshRenderer[] mShown = new MeshRenderer[sShapes.Length];
        float mMist;    // 0 to 1

        public VisorLook(Transform head)
        {
            mHead = head; mHolder = new GameObject("ShipCoop visor"); mHolder.transform.SetParent(head, false);
        }

        public bool IsOn(Transform head) => mHolder != null && mHead == head;   // a figure can get another body

        public void Step(HelmetState visor, bool fog)
        {
            Show(What.Cracked, visor == HelmetState.Cracked); Show(What.Shattered, visor == HelmetState.Shattered); Show(What.Open, visor == HelmetState.Gone); Show(What.Edge, visor == HelmetState.Gone);
            mMist = Mathf.MoveTowards(mMist, fog && visor != HelmetState.Gone ? 1 : 0, Time.deltaTime / MistIn);
            for (var i = 0; i < VisorGlass.Mists; i++) Show(What.Mist + i, mMist > (float)i / VisorGlass.Mists);
        }

        // How much of it is there, 0 to 1. Without the glass there is nothing that could light up.
        public void Light(float much, Color of, HelmetState visor)
        {
            much = visor == HelmetState.Gone ? 0 : much * Bright * Dials.VisorLight.Strength / 100;
            for (var i = 0; i < VisorGlass.Rims; i++)
            {
                var its = much * sRings[i]; Show(What.Rim + i, its > Dark); var shown = mShown[(int)What.Rim + i]; if (its <= Dark || shown == null) continue;
                // Not exposed: it is as bright on the screen in the sun as in a dark ship. As a vector, as a color would be taken for one that isn't light.
                sPaint.SetVector(Emissive, Color.Lerp(of, Color.white, 0.15f).linear * its); sPaint.SetFloat(Exposed, 0); sPaint.SetFloat(Tinted, 0); shown.SetPropertyBlock(sPaint);
            }
        }

        void Show(What what, bool on)
        {
            var i = (int)what; var shown = mShown[i];
            if (shown == null)
            {
                if (!on || sShapes[i] == null) return;
                var o = new GameObject(what.ToString()); o.transform.SetParent(mHolder.transform, false); o.AddComponent<MeshFilter>().sharedMesh = sShapes[i];
                mShown[i] = shown = o.AddComponent<MeshRenderer>(); shown.sharedMaterial = what == What.Open || what >= What.Rim ? Hole : what >= What.Mist ? sMisty : sPale; shown.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (shown.enabled != on) shown.enabled = on;
        }

        // For tests: what is drawn, by name.
        public override string ToString()
        {
            var on = new List<string>(); int mist = 0, rings = 0;
            for (var i = 0; i < mShown.Length; i++) { if (mShown[i] == null || !mShown[i].enabled) continue; if (i >= (int)What.Rim) rings++; else if (i >= (int)What.Mist) mist++; else on.Add(((What)i).ToString()); }
            if (mist > 0) on.Add("mist " + mist); if (rings > 0) on.Add("light " + rings); return string.Join(", ", on);
        }

        public void Remove() { if (mHolder != null) UnityEngine.Object.Destroy(mHolder); }
    }
}
