// Joining players: shows their own cut at once, before the host has answered.
// Only looks. The part itself stays whole until the host's cut arrives, so this can't make two ships differ, and if the
// host doesn't make the cut the part simply looks whole again.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    public static class CutPreview
    {
        const float Timeout = 2.5f, Longest = 12, MostWork = 0.008f;   // seconds; the last one per frame

        sealed class Shown { public Renderer Whole; public GameObject[] Pieces; public float Since, Until; }

        static readonly Private<ShatterableComponent, MeshFilter> sFilter = new Private<ShatterableComponent, MeshFilter>("mMeshFilter");
        static readonly Dictionary<ShatterableComponent, Shown> sShown = new Dictionary<ShatterableComponent, Shown>();
        static int sFrame;
        static float sWork, sAnswers;
        public static int Made, Right, Back, Skipped;
        static readonly Fuse sFuse = new Fuse(FeatureId.Preview);

        public static int PiecesOf(StructurePart part) { Shown shown; return part != null && part.Shatterable != null && sShown.TryGetValue(part.Shatterable, out shown) ? shown.Pieces.Length : 0; }
        public static int Count { get { return sShown.Count; } }
        public static string Summary() { return Made + " own cuts shown at once (" + Right + " then made by the host, after " + (Right == 0 ? 0 : sAnswers / Right * 1000).ToString("F0") + " ms on average, " + Back + " taken back, " + Skipped + " not shown)"; }

        public static void Show(StructurePart part, SplitInfo info)
        {
            if (sFuse.Blown) return;
            var start = Time.realtimeSinceStartup;
            if (Time.frameCount != sFrame) { sFrame = Time.frameCount; sWork = 0; }
            var whole = part.Shatterable;
            if (whole == null || !whole.IsInitialized || sShown.ContainsKey(whole)) return;
            if (sWork > MostWork) { Skipped++; return; }
            var meshes = new List<Mesh>();
            GameObject[] made = null;
            try
            {
                var filter = sFilter.Of(whole);
                var looks = filter == null ? null : filter.GetComponent<MeshRenderer>();
                if (looks == null || !looks.enabled || filter.sharedMesh == null || !filter.sharedMesh.isReadable) { Skipped++; return; }
                PooledFastHullCollection hulls; PooledCutInfo cut;
                CuttingService.Instance.SplitMesh(whole, info.Planes, info.Tangents, info.SplitGap / whole.transform.lossyScale.magnitude, out hulls, out cut);
                try { foreach (var hull in hulls.Hulls) if (!hull.IsEmpty) { var mesh = hull.GetMesh(); if (mesh != null && mesh.vertexCount > 0) meshes.Add(mesh); else if (mesh != null) UnityEngine.Object.Destroy(mesh); } }
                finally { hulls.Release(); cut.Release(); }
                if (meshes.Count < 2) { Drop(meshes); Skipped++; return; }   // it misses the part
                var block = new MaterialPropertyBlock();
                looks.GetPropertyBlock(block);
                var paint = looks.sharedMaterials;
                var inside = whole.Asset.Data.UvMapper == null ? null : whole.Asset.Data.UvMapper.FillMaterial;
                made = meshes.Select(mesh => Piece(filter.transform, mesh, looks, paint, inside, block)).ToArray();
                looks.enabled = false;
                sShown[whole] = new Shown { Whole = looks, Pieces = made, Since = start, Until = start + Timeout };
                Made++;
            }
            catch (Exception e)
            {
                Coop.Instance.Blew(sFuse, e);   // the real cut doesn't need this
                if (made == null) Drop(meshes); else Remove(made);
            }
            finally { sWork += Time.realtimeSinceStartup - start; }
        }

        static GameObject Piece(Transform whole, Mesh mesh, MeshRenderer like, Material[] paint, Material inside, MaterialPropertyBlock block)
        {
            var piece = new GameObject("ShipCoop cut") { hideFlags = HideFlags.DontSave, layer = whole.gameObject.layer };
            piece.transform.SetParent(whole, false);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            var looks = piece.AddComponent<MeshRenderer>();
            var all = paint;
            if (mesh.subMeshCount > paint.Length)   // as the game does for the face of the cut
            {
                all = new Material[paint.Length + 1];
                Array.Copy(paint, all, paint.Length);
                all[paint.Length] = inside != null ? inside : paint.Length > 0 ? paint[0] : null;
            }
            looks.sharedMaterials = all;
            looks.SetPropertyBlock(block);
            looks.shadowCastingMode = like.shadowCastingMode; looks.receiveShadows = like.receiveShadows; looks.renderingLayerMask = like.renderingLayerMask;
            looks.lightProbeUsage = like.lightProbeUsage; looks.reflectionProbeUsage = like.reflectionProbeUsage;
            return piece;
        }

        static void Drop(IEnumerable<Mesh> meshes) { foreach (var mesh in meshes) UnityEngine.Object.Destroy(mesh); }

        // At once, as the game copies the part with everything on it when it makes the real cut.
        static void Remove(GameObject[] pieces)
        {
            foreach (var piece in pieces)
            {
                if (piece == null) continue;
                UnityEngine.Object.Destroy(piece.GetComponent<MeshFilter>().sharedMesh);
                UnityEngine.Object.DestroyImmediate(piece);
            }
        }

        static void End(ShatterableComponent whole, bool right)
        {
            Shown shown;
            if (ReferenceEquals(whole, null) || !sShown.TryGetValue(whole, out shown)) return;
            sShown.Remove(whole);
            if (shown.Whole != null) shown.Whole.enabled = true;
            Remove(shown.Pieces);
            if (right) { Right++; sAnswers += Time.realtimeSinceStartup - shown.Since; }
        }

        // The game is about to make the real cut.
        public static void Real(ShatterableComponent whole) { if (sShown.Count > 0) End(whole, true); }

        // busy: news from the host is still waiting here, so the answer may be in it.
        public static void Update(bool busy)
        {
            if (sShown.Count == 0) return;
            var now = Time.realtimeSinceStartup;
            foreach (var one in sShown.ToArray())
            {
                if (busy) one.Value.Until = Mathf.Min(one.Value.Since + Longest, Mathf.Max(one.Value.Until, now + 1));
                if (one.Key == null) { End(one.Key, false); continue; }   // gone, and its pieces with it
                if (now > one.Value.Until) { Back++; End(one.Key, false); }
            }
        }

        public static void Clear() { foreach (var whole in sShown.Keys.ToArray()) End(whole, false); }
    }
}