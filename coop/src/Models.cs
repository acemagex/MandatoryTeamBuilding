// The other players' suits, put together from the game's own models.
// Nothing from the game's prefabs is ever run: a copy gets the shapes and materials, but no scripts,
// colliders or physics, so it can't be cut, grappled, scanned or counted as a ship part.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Rendering;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ShipCoop
{
    public sealed class Wardrobe
    {
        // The suit comes with a body inside it. Its backpack is swapped for the real thruster pack.
        public static string SuitKey = "Assets/Content/Art/Structures/Kitbash/Hab/Models/PRF_Shipbreaker_BodysuitMesh_HabVersion.prefab";
        const string PackKey = "Assets/Content/Prefabs/Player/PRF_Character_ThrusterPack_Cine.prefab";
        const string Backpack = "SM_Bodysuit_Mesh_Backpack";

        // Puts the eyes just behind the visor, and the pack where the backpack was.
        public static readonly Vector3 SuitPlace = new Vector3(-0.01f, -0.75f, -0.1f), PackPlace = new Vector3(0.01f, 0.27f, -0.11f);

        const int TextureSize = 1024;

        readonly Journal mLog;
        readonly Dictionary<int, Dictionary<Material, Material>> mPaint = new Dictionary<int, Dictionary<Material, Material>>();
        readonly HashSet<int> mWanted = new HashSet<int>();
        Steps mSteps;
        GameObject mSuit, mPack;

        public bool Failed { get; private set; }
        public GameObject Prefab { get { return mSuit; } }   // null until loaded

        public Wardrobe(Journal log) { mLog = log; }

        // Loading can stall a slow disk for a second, so start as soon as there is a session,
        // in the menu or behind the loading screen, rather than when someone appears.
        public void Load() { if (mSteps == null && !Failed) mSteps = new Steps(Work()); }

        // True once this player's suit can be put on. Painting starts the first time anyone asks.
        public bool Ready(int player)
        {
            if (mPaint.ContainsKey(player)) return true;   // also when another player's paint went wrong later
            if (Failed) return false;
            mWanted.Add(player);
            Load();
            return false;
        }

        public void Update()
        {
            if (mSteps == null || Failed) return;
            try { mSteps.Run(); }
            catch (Exception e)
            {
                Failed = true;
                mLog.LogWarning("Couldn't prepare the suits, using the plain figures: " + e.Message);
            }
        }

        IEnumerator Work()
        {
            var start = Time.realtimeSinceStartup;
            var suit = Addressables.LoadAssetAsync<GameObject>(SuitKey);
            var pack = Addressables.LoadAssetAsync<GameObject>(PackKey);
            while (!suit.IsDone || !pack.IsDone) yield return null;
            if (suit.Status != AsyncOperationStatus.Succeeded || suit.Result == null) throw new InvalidOperationException("the suit didn't load");
            if (pack.Status != AsyncOperationStatus.Succeeded || pack.Result == null) throw new InvalidOperationException("the thruster pack didn't load");
            mSuit = suit.Result;
            mPack = pack.Result;
            mLog.LogInfo("Suits loaded in " + ((Time.realtimeSinceStartup - start) * 1000).ToString("F0") + " ms");
            while (true)
            {
                if (mWanted.Count > mPaint.Count) foreach (var player in mWanted.Where(p => !mPaint.ContainsKey(p)).ToArray()) yield return Recolor(player);
                yield return null;
            }
        }

        // ---- Painting: only the yellow areas change, so metal, cloth and dirt keep their look.

        IEnumerator Recolor(int player)
        {
            var paint = new Dictionary<Material, Material>();
            var color = Avatar.Suits[player];
            if (player != 0)   // the host wears the game's own yellow
            {
                var materials = mSuit.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name != Backpack)
                    .Concat(mPack.GetComponentsInChildren<MeshRenderer>(true)).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToArray();
                float hue, saturation, value;
                Color.RGBToHSV(color, out hue, out saturation, out value);
                foreach (var material in materials)
                {
                    var map = material.HasProperty("_BaseColorMap") ? material.GetTexture("_BaseColorMap") : null;
                    if (map == null) continue;
                    var small = ReadSmall(map);
                    yield return null;
                    var pixels = small.GetPixels32();
                    var changed = 0;
                    var done = false;
                    Exception error = null;
                    var job = new Thread(() =>
                    {
                        try { changed = Repaint(pixels, hue); } catch (Exception e) { error = e; }
                        Thread.MemoryBarrier();
                        done = true;
                    }) { IsBackground = true, Name = "ShipCoop paint" };
                    job.Start();
                    while (job.IsAlive) yield return null;
                    if (error != null || !done) throw new InvalidOperationException("painting failed", error);
                    if (changed < pixels.Length / 100) { UnityEngine.Object.Destroy(small); continue; }   // nothing yellow on it
                    small.SetPixels32(pixels);
                    small.Apply(true, true);
                    paint[material] = new Material(material) { name = material.name + " " + Avatar.SuitNames[player], hideFlags = HideFlags.HideAndDontSave };
                    paint[material].SetTexture("_BaseColorMap", small);
                    yield return null;
                }
            }
            mPaint[player] = paint;
            mLog.LogInfo("The " + Avatar.SuitNames[player] + " suit is ready" + (player == 0 ? "" : ", " + paint.Count + " materials painted"));
        }

        // The game's textures can't be read directly, so draw them into one that can.
        static Texture2D ReadSmall(Texture map)
        {
            var target = RenderTexture.GetTemporary(TextureSize, TextureSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var before = RenderTexture.active;
            try
            {
                Graphics.Blit(map, target);
                RenderTexture.active = target;
                var small = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, true) { name = map.name + " copy", hideFlags = HideFlags.HideAndDontSave, anisoLevel = 4 };
                small.ReadPixels(new Rect(0, 0, TextureSize, TextureSize), 0, 0, false);
                return small;
            }
            finally { RenderTexture.active = before; RenderTexture.ReleaseTemporary(target); }
        }

        static int Repaint(Color32[] pixels, float hue)
        {
            var changed = 0;
            for (var i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                int max = Math.Max(p.r, Math.Max(p.g, p.b)), min = Math.Min(p.r, Math.Min(p.g, p.b));
                if (max < 20 || p.r != max || p.b != min) continue;              // yellow and orange: most red, least blue
                var saturation = (max - min) / (float)max;
                var old = (p.g - min) / (float)(max - min + 0.001f) / 6;         // hue: 0 red, 1/6 yellow
                var amount = Mathf.Clamp01((saturation - 0.35f) / 0.2f) * Mathf.Clamp01((old - 0.04f) / 0.03f);
                if (amount <= 0) continue;
                // Keep the small differences in shade.
                var h = Mathf.Repeat(hue + (old - 0.115f) * 0.5f, 1) * 6;
                var sector = (int)h;
                var f = h - sector;
                float v = max, a = v * (1 - saturation), b = v * (1 - saturation * f), c = v * (1 - saturation * (1 - f));
                float r2, g2, b2;
                switch (sector)
                {
                    case 0: r2 = v; g2 = c; b2 = a; break;
                    case 1: r2 = b; g2 = v; b2 = a; break;
                    case 2: r2 = a; g2 = v; b2 = c; break;
                    case 3: r2 = a; g2 = b; b2 = v; break;
                    case 4: r2 = c; g2 = a; b2 = v; break;
                    default: r2 = v; g2 = a; b2 = b; break;
                }
                pixels[i] = new Color32((byte)(p.r + (r2 - p.r) * amount), (byte)(p.g + (g2 - p.g) * amount), (byte)(p.b + (b2 - p.b) * amount), p.a);
                changed++;
            }
            return changed;
        }

        // This player's own copy of one of the suit's materials, or the material itself where nothing on it is yellow. Only once Ready says so.
        public Func<Material, Material> Paint(int player) { var paint = mPaint[player]; return m => m != null && paint.TryGetValue(m, out var own) ? own : m; }

        // ---- Putting it on

        public GameObject Make(int player, Transform parent)
        {
            var whole = new GameObject("suit");
            whole.transform.SetParent(parent, false);
            whole.transform.localPosition = SuitPlace;
            var paint = mPaint[player];
            Copy(mSuit, whole.transform, paint, Backpack);
            Copy(mPack, whole.transform, paint, null).transform.localPosition = PackPlace;
            return whole;
        }

        static GameObject Copy(GameObject original, Transform parent, Dictionary<Material, Material> paint, string without)
        {
            var copy = new GameObject(original.name);
            copy.transform.SetParent(parent, false);
            var toOriginal = original.transform.worldToLocalMatrix;
            foreach (var renderer in original.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (renderer.name == without || !renderer.enabled || filter == null || filter.sharedMesh == null) continue;
                var part = new GameObject(renderer.name);
                part.transform.SetParent(copy.transform, false);
                var place = toOriginal * renderer.transform.localToWorldMatrix;
                part.transform.localPosition = place.GetColumn(3);
                part.transform.localRotation = place.rotation;
                part.transform.localScale = place.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var made = part.AddComponent<MeshRenderer>();
                made.sharedMaterials = renderer.sharedMaterials.Select(m => m != null && paint.ContainsKey(m) ? paint[m] : m).ToArray();
                made.shadowCastingMode = ShadowCastingMode.On;
            }
            if (copy.transform.childCount == 0) throw new InvalidOperationException(original.name + " has nothing to show");
            return copy;
        }
    }
}