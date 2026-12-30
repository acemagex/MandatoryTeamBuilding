// Where a stinger heats a suit: the spot glows until the hole is there, and then the hole's edge does until it has cooled. Shown at every gore level, as it is heat and no gore.
//
//   HotSpots.Show(id, body, own, bone, at, outward, heat);     in every frame for as long as it is hot, before or after this file's Late. at, outward: in that bone's space, as in FreshWound. heat: 0 to 1
//
// What glows is a small copy of the surface that is drawn there, on the same bones and with the same paint, so it bends with the limb and has no edge of its own.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;
using Set = ShipCoop.Dials.HotSpots;

namespace ShipCoop
{
    public static class HotSpots
    {
        const int Most = 8;             // at one time: then the one that was there first goes
        const float From = 0.04f;       // of the whole heat: a beam that only passes by makes no spot
        const int Known = 3;            // so many surfaces are kept for the next time, once nothing is hot
        const float Lift = 0.0012f;     // metres above the suit, or the two would flicker
        const float Edge = 0.015f;      // metres: how much of the suit around a hole glows, at the least
        const float Strong = 40;        // the light at full heat
        const float Spare = 0.02f;      // metres: how much more of the suit is copied, as the spot creeps while the beam wanders
        const float Again = 0.15f;      // seconds: a new copy comes not sooner after the last one, when the spot has crept off it

        static readonly int Color = Shader.PropertyToID("_EmissiveColor");
        const string Map = "_EmissiveColorMap", Keyword = "_EMISSIVE_COLOR_MAP";

        // A part of what is drawn, and our copy of the piece with the spot.
        sealed class Piece { public SkinnedMeshRenderer Of, Shown; public Mesh OfMesh, Mesh; public Material Paint; }

        sealed class Spot
        {
            public int Id, Frame; public PlayerBody Body; public bool Own; public int Bone; public Vector3 At, Out; public float Heat, Wide;
            public FreshWound? Hole; public float Age;                      // it has burned through, and cools
            public WoundPlace? There;                                       // where that hole is by now, once it is on another piece
            public bool Made, OnArms; public P3? Middle; public P3 Facing;  // OnArms: on the game's own arms. Middle: in the resting suit, when At was From
            public Vector3 From; public float When; public Matrix4x4 ToRest = Matrix4x4.identity; public SpotShape Shape;   // of the copy
            public P3 Crept => BodyMeshes.P(ToRest.MultiplyVector(At - From));   // since then, in the resting suit
            public readonly List<Piece> Pieces = new List<Piece>();
        }

        static readonly List<Spot> sSpots = new List<Spot>();
        static Texture2D sPicture;
        static SkinnedMeshRenderer sArms; static float sNextLook;
        internal static Action<Exception> Broken = e => { };
        static bool sOn;

        public static int Shown => sSpots.Count(s => s.Pieces.Count > 0);   // for tests
        public static string Says = "";                                      // for tests: what the last one was made of, or why there is none
        public static bool ArmsAtHand;                                       // for tests: the game's arms were found without a search
        public static int Made; public static double Longest;                // for tests: how many copies so far, and the milliseconds that the slowest one took

        // ---- What others call

        // body: null when this player has none of their own, and own says that it is on them.
        public static void Show(int id, PlayerBody body, bool own, int bone, Vector3 at, Vector3 outward, float heat)
        {
            if (!sOn) return;
            var spot = sSpots.Find(s => s.Hole == null && s.Id == id);
            if (spot == null) { if (heat < From) return; Add(spot = new Spot { Id = id, Wide = Set.Wide / 200 }); }
            if (spot.Body != body || spot.Own != own || spot.Bone != bone) { spot.Body = body; spot.Own = own; spot.Bone = bone; spot.Made = false; }
            spot.At = at; spot.Out = outward; spot.Heat = heat; spot.Frame = Time.frameCount;
        }

        static void Add(Spot spot) { if (sSpots.Count >= Most) { Clear(sSpots[0]); sSpots.RemoveAt(0); } sSpots.Add(spot); }

        // It has burned through. The spot that was there becomes the hole's edge.
        static void Told(FreshWound fresh)
        {
            try
            {
                if (fresh.Is != WoundKind.Hole || Set.Cools <= 0) return;
                var spot = sSpots.Find(s => s.Hole == null && s.Body == fresh.Body && s.Bone == fresh.Bone && (s.At - fresh.At).magnitude < 0.1f);
                if (spot == null) Add(spot = new Spot { Body = fresh.Body, Own = fresh.Own, Bone = fresh.Bone, At = fresh.At, Out = fresh.Out });
                var wide = Mathf.Max(Set.Wide / 200, Wounds.HoleSize + Edge); if (wide != spot.Wide) { spot.Wide = wide; spot.Made = false; }
                spot.At = fresh.At; spot.Hole = fresh; spot.Heat = 1; spot.Age = 0;
            }
            catch (Exception e) { Broken(e); }
        }

        // ---- In every frame

        internal static void Begin() { sOn = true; Wounds.Told += Told; }
        internal static void End() { sOn = false; Wounds.Told -= Told; foreach (var spot in sSpots) Clear(spot); sSpots.Clear(); sSurfaces.Clear(); sArms = null; }

        internal static void Late(Coop coop)
        {
            if (sSpots.Count == 0 && sSurfaces.Count > Known) sSurfaces.RemoveAt(0);
            for (var i = sSpots.Count - 1; i >= 0; i--)
            {
                var spot = sSpots[i];
                if (spot.Hole == null ? spot.Frame + 1 < Time.frameCount : !Cools(coop, spot)) { Clear(spot); sSpots.RemoveAt(i); continue; }
                if (!spot.Made || spot.Pieces.Any(p => p.Of == null || p.Of.sharedMesh != p.OfMesh)) Timed(coop, spot);   // cut meanwhile, or it hasn't been there
                else if (spot.Hole == null && Time.time >= spot.When + Again && spot.Crept.Length > Spare + spot.Wide * (1 - Glow.Size(spot.Heat))) Timed(coop, spot);   // it has crept off its copy
                Glow.Color(spot.Heat, out var red, out var green, out var blue); var light = new Color(red, green, blue) * (Strong * Set.Bright / 100);
                var size = Glow.Size(spot.Heat); float x = 0.5f, y = 0.5f; if (spot.Shape != null) spot.Shape.InPicture(spot.Shape.Middle + spot.Crept, out x, out y);
                foreach (var piece in spot.Pieces)
                {
                    if (piece.Of == null || piece.Shown == null) continue;   // that body has gone, and the next copy comes in a moment
                    piece.Paint.SetColor(Color, light);
                    piece.Paint.SetTextureScale(Map, Vector2.one / size); piece.Paint.SetTextureOffset(Map, new Vector2(0.5f - x / size, 0.5f - y / size));
                    var shows = piece.Of.enabled && piece.Of.gameObject.activeInHierarchy; if (piece.Shown.enabled != shows) piece.Shown.enabled = shows;
                }
            }
        }

        // The edge of a hole. False when it is over.
        static bool Cools(Coop coop, Spot spot)
        {
            spot.Age += Time.deltaTime; if (spot.Age >= Set.Cools) return false;
            spot.Heat = 1 - spot.Age / Set.Cools;
            if (!(coop.Wounds.Where(spot.Hole.Value) is WoundPlace there)) return true;   // for a moment nobody has it
            if (spot.Body != there.Body || (spot.There?.Bone ?? spot.Bone) != there.Bone) { spot.Body = there.Body; spot.There = there; spot.Made = false; }   // on another piece from now on
            return true;
        }

        static void Clear(Spot spot)
        {
            foreach (var piece in spot.Pieces)
            {
                if (piece.Shown != null) UnityEngine.Object.Destroy(piece.Shown.gameObject);
                UnityEngine.Object.Destroy(piece.Mesh); UnityEngine.Object.Destroy(piece.Paint);
            }
            spot.Pieces.Clear();
        }

        // ---- The copy of the surface. All in one frame, so it has to be quick: a few hundred points are found among 100,000, and copied

        // What a spot can lie on: a suit as others see it, what a player sees of themselves, or the game's arms. The first time it takes some frames until it is ready, as another thread does that.
        sealed class Surface { public object Of; public BodyShape Shape; public SpotMap Map; public Exception Wrong; public volatile bool Ready; }
        static readonly List<Surface> sSurfaces = new List<Surface>();   // the last used one at the end

        // A part of it, and what draws that.
        struct Worn { public SkinnedMeshRenderer By; public int Part; public Material Paint; }

        // of: what stands for it for as long as it is the same. read: on the game's thread, and what it returns on the other one.
        static Surface Find(object of, Func<Func<BodyShape>> read)
        {
            var at = sSurfaces.FindIndex(s => ReferenceEquals(s.Of, of)); Surface found;
            if (at >= 0) { found = sSurfaces[at]; sSurfaces.RemoveAt(at); }
            else
            {
                var made = found = new Surface { Of = of }; var shape = read(); if (sSurfaces.Count >= Most) sSurfaces.RemoveAt(0);   // one for each spot: with fewer, spots that wait would push each other's out for ever
                new Thread(() => { try { made.Shape = shape(); made.Map = new SpotMap(made.Shape.At, made.Shape.Out, made.Shape.Tri); } catch (Exception e) { made.Wrong = e; } made.Ready = true; }) { IsBackground = true, Name = "ShipCoop hot spot" }.Start();
            }
            sSurfaces.Add(found); return found;
        }

        // From meshes, for what no other array says. One part for each of their materials. Unity is asked for all of it at once, and the rest is for the other thread.
        static Func<BodyShape> Read(IEnumerable<Mesh> meshes)
        {
            var all = meshes.Select(m => { if (!m.isReadable) throw new InvalidOperationException(m.name + " can't be read"); return (m.name, at: m.vertices, outward: m.normals, side: m.tangents, uv: m.uv, weights: m.boneWeights, tri: Enumerable.Range(0, m.subMeshCount).Select(k => m.GetTriangles(k)).ToArray()); }).ToList();
            return () =>
            {
                var points = all.Sum(m => m.at.Length); var s = new BodyShape { At = new P3[points], Out = new P3[points], Side = new float[points * 4], Uv = new float[points * 2], Skin = new Skin(points) };
                var tri = new List<int>(); var parts = new List<ShapePart>(); var n = 0; int[] bone = s.Skin.Bone; var weight = s.Skin.Weight;
                foreach (var m in all)
                {
                    for (var k = 0; k < m.tri.Length; k++) { parts.Add(new ShapePart { Name = m.name, Material = k, First = tri.Count, Count = m.tri[k].Length }); foreach (var i in m.tri[k]) tri.Add(i + n); }
                    for (var i = 0; i < m.at.Length; i++, n++)
                    {
                        s.At[n] = BodyMeshes.P(m.at[i]); if (i < m.outward.Length) s.Out[n] = BodyMeshes.P(m.outward[i]); if (i < m.uv.Length) { s.Uv[n * 2] = m.uv[i].x; s.Uv[n * 2 + 1] = m.uv[i].y; }
                        var k = n * 4; var side = i < m.side.Length ? m.side[i] : new Vector4(1, 0, 0, 1); s.Side[k] = side.x; s.Side[k + 1] = side.y; s.Side[k + 2] = side.z; s.Side[k + 3] = side.w; if (i >= m.weights.Length) continue;
                        var w = m.weights[i]; bone[k] = w.boneIndex0; bone[k + 1] = w.boneIndex1; bone[k + 2] = w.boneIndex2; bone[k + 3] = w.boneIndex3; weight[k] = w.weight0; weight[k + 1] = w.weight1; weight[k + 2] = w.weight2; weight[k + 3] = w.weight3;
                    }
                }
                s.Tri = tri.ToArray(); s.Parts = parts.ToArray(); return s;
            };
        }

        static void Timed(Coop coop, Spot spot) { var clock = System.Diagnostics.Stopwatch.StartNew(); Make(coop, spot); Longest = Math.Max(Longest, clock.Elapsed.TotalMilliseconds); }

        static void Make(Coop coop, Spot spot)
        {
            var arms = spot.Own && spot.Hole?.Dead != true && Bones.IsArm(spot.Bone); var mine = arms ? Arms() : null; var there = arms ? mine != null && mine.sharedMesh != null : spot.Body != null && !spot.Body.Gone && coop.Kit.Binds != null;
            // Others see the whole suit, and of that all is in arrays already. What a player sees of themselves is less, and only its meshes say how much.
            var look = arms || !there ? null : spot.Body.Look; var own = look != null && spot.Body.By == SeenBy.Alive; var parts = look == null ? null : own ? look.Seen : look.Whole;
            var on = !there ? null : arms ? Find(mine.sharedMesh, () => Read(new[] { mine.sharedMesh })) : own ? Find(parts, () => Read(parts.Select(p => p.Mesh))) : Find(look.Shape, () => () => look.Shape);
            if (on != null && !on.Ready) return;   // until then the last copy stays, so that nothing blinks when the suit is cut

            Clear(spot); spot.Made = true; Made++; if (on?.Wrong != null) throw new InvalidOperationException("a suit couldn't be read for the glow", on.Wrong);
            if (spot.Hole == null) spot.Middle = null; else if (spot.Middle != null) spot.Middle = spot.Middle.Value + spot.Crept;   // a line would go through the hole, so its middle has to be known
            spot.From = spot.At; spot.When = Time.time; spot.Shape = null; if (arms != spot.OnArms) { spot.OnArms = arms; spot.Middle = null; }   // the game's arms rest otherwise
            if (!there) { Says = "nothing: there " + (arms ? "are no arms" : "is no body"); return; }
            Vector3 place, way; var worn = new List<Worn>();
            if (arms)
            {
                if (!OnArms(coop.Kit, mine, spot, out place, out way, out spot.ToRest)) { Says = "nothing: the game's arms have no such bone"; return; }
                var paints = mine.sharedMaterials; for (var k = 0; k < on.Shape.Parts.Length && k < paints.Length; k++) if (paints[k] != null) worn.Add(new Worn { By = mine, Part = k, Paint = paints[k] });
            }
            else
            {
                // A hole that goes along with another bone now lies elsewhere in the resting suit too, together with its skin, and so does the middle that is known of it.
                var carries = spot.There?.Bone ?? spot.Bone; var rest = coop.Kit.Binds[carries].inverse * (spot.There?.Seen ?? Matrix4x4.identity); var moved = rest * spot.ToRest.inverse; spot.ToRest = rest;
                if (spot.Middle != null && carries != spot.Bone) { spot.Middle = BodyMeshes.P(moved.MultiplyPoint3x4(BodyMeshes.V(spot.Middle.Value))); spot.Facing = BodyMeshes.P(moved.MultiplyVector(BodyMeshes.V(spot.Facing))); }
                place = rest.MultiplyPoint3x4(spot.At); way = rest.MultiplyVector(spot.Out);
                foreach (var r in spot.Body.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var i = r.sharedMesh == null || r.sharedMaterial == null || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly ? -1 : parts.FindIndex(p => p.Mesh == r.sharedMesh);
                    if (i >= 0 && parts[i].Material != -1) worn.Add(new Worn { By = r, Part = own ? i : parts[i].Part, Paint = r.sharedMaterial });   // no flesh, but the patch over a hole too (ShapePart.Material)
                }
            }
            if (worn.Count == 0) { Says = "nothing: no part is drawn"; return; }

            var s = on.Shape; var limb = Bones.Limb(spot.There?.Bone ?? spot.Bone);
            Func<int, bool> drawn = t => (s.Under == null || !s.Hidden(t, null)) && worn.Any(w => Has(s.Parts[w.Part], t));
            Func<int, bool> hit = t => Bones.Limb(Heaviest(s.Skin, s.Tri[t])) == limb;
            var shape = spot.Middle == null ? SpotShape.On(on.Map, BodyMeshes.P(place), BodyMeshes.P(way), spot.Wide, spot.Hole == null ? Spare : 0, drawn, arms ? null : hit)   // the game's arms have their own numbers, and are nothing but arms
                : SpotShape.Around(on.Map, spot.Middle.Value, spot.Facing, spot.Wide, 0, drawn);
            if (shape == null || shape.Keep.Count == 0) { Says = "nothing: no surface there, on " + worn.Count + " parts"; return; }
            spot.Shape = shape; spot.Middle = shape.Middle; spot.Facing = shape.Facing;
            foreach (var w in worn) { var piece = Copy(coop.Kit, s, w, shape); if (piece != null) spot.Pieces.Add(piece); }
            Says = (spot.Pieces.Count == 0 ? "nothing: no paint for " : "") + shape.Keep.Count + " triangles, " + (shape.Middle - BodyMeshes.P(place)).Length.ToString("F3") + " m from where the beam goes in, on " + string.Join(", ", spot.Pieces.Select(p => p.Of.name + " (" + p.OfMesh.vertexCount + " points)"));
        }

        static bool Has(ShapePart part, int triangle) => triangle >= part.First && triangle < part.First + part.Count;

        static int Heaviest(Skin skin, int point)
        {
            var most = point * 4; for (var k = most + 1; k < point * 4 + 4; k++) if (skin.Weight[k] > skin.Weight[most]) most = k;
            return skin.Bone[most];
        }

        const string Name = "ShipCoop hot spot";

        static Piece Copy(BodyKit kit, BodyShape s, Worn worn, SpotShape shape)
        {
            var part = s.Parts[worn.Part]; var tri = new List<int>(); var has = new Dictionary<int, int>(); var from = new List<int>();
            foreach (var t in shape.Keep)
                if (Has(part, t)) for (var c = 0; c < 3; c++) { var i = s.Tri[t + c]; if (!has.TryGetValue(i, out var n)) { has[i] = n = from.Count; from.Add(i); } tri.Add(n); }
            if (tri.Count == 0) return null;
            var paint = Paint(kit, worn.Paint); if (paint == null) return null;
            var many = from.Count; Vector3[] at = new Vector3[many], outward = new Vector3[many]; var side = new Vector4[many]; Vector2[] uv = new Vector2[many], round = new Vector2[many]; var weights = new BoneWeight[many]; int[] b = s.Skin.Bone; var w = s.Skin.Weight;
            for (var n = 0; n < many; n++)
            {
                int i = from[n], k = i * 4; at[n] = BodyMeshes.V(s.At[i] + s.Out[i] * Lift); outward[n] = BodyMeshes.V(s.Out[i]); side[n] = new Vector4(s.Side[k], s.Side[k + 1], s.Side[k + 2], s.Side[k + 3]); uv[n] = new Vector2(s.Uv[i * 2], s.Uv[i * 2 + 1]);
                shape.InPicture(s.At[i], out var x, out var y); round[n] = new Vector2(x, y);
                weights[n] = new BoneWeight { boneIndex0 = b[k], boneIndex1 = b[k + 1], boneIndex2 = b[k + 2], boneIndex3 = b[k + 3], weight0 = w[k], weight1 = w[k + 1], weight2 = w[k + 2], weight3 = w[k + 3] };
            }
            var by = worn.By; var of = by.sharedMesh; var mesh = new Mesh { name = Name, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(at); mesh.SetNormals(outward); mesh.SetTangents(side); mesh.SetUVs(0, uv); mesh.SetUVs(1, round); mesh.SetTriangles(tri, 0, false); mesh.boneWeights = weights; mesh.bindposes = of.bindposes; mesh.bounds = of.bounds;
            mesh.UploadMeshData(false);   // the copy in memory stays: the processor needs it where the game does the skinning there
            var o = new GameObject(Name) { layer = by.gameObject.layer }; o.transform.SetParent(by.transform.parent, false);
            o.transform.localPosition = by.transform.localPosition; o.transform.localRotation = by.transform.localRotation; o.transform.localScale = by.transform.localScale;
            var r = o.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = mesh; r.bones = by.bones; r.rootBone = by.rootBone; r.sharedMaterial = paint; r.quality = by.quality; r.shadowCastingMode = ShadowCastingMode.Off; r.localBounds = by.localBounds; r.updateWhenOffscreen = false;
            return new Piece { Of = by, OfMesh = of, Shown = r, Mesh = mesh, Paint = paint };
        }

        // ---- The same paint as that part has, with a light in it

        static readonly string[] sNot = { "_ALPHATEST_ON", "_SURFACE_TYPE_TRANSPARENT" };

        // The game only has those kinds of a shader that its own materials use, and says nothing about one that is missing. The suit's helmet has the one with a picture of what glows (run 133).
        public static Material Kind(BodyKit kit) => (kit.Materials ?? new Material[0]).Where(m => m != null && m.IsKeywordEnabled(Keyword) && m.HasProperty(Map) && !sNot.Any(m.IsKeywordEnabled)).OrderBy(m => m.shaderKeywords.Length).FirstOrDefault();

        static Material Paint(BodyKit kit, Material like)
        {
            var kind = Kind(kit); if (kind == null) return null;
            var paint = new Material(like) { name = Name, hideFlags = HideFlags.HideAndDontSave };
            if (sNot.Any(like.IsKeywordEnabled)) { UnityEngine.Object.Destroy(paint); paint = new Material(kind) { name = Name, hideFlags = HideFlags.HideAndDontSave }; paint.SetTexture("_BaseColorMap", null); paint.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.05f)); }   // a visor: dark there
            else if (like.shader != kind.shader || !like.IsKeywordEnabled(Keyword)) { paint.shader = kind.shader; paint.shaderKeywords = kind.shaderKeywords; }
            // That kind takes these from a picture. A plain material, as the grey over a hole, has none, and would be a mirror there: so the picture's darkest and its brightest both give what it had.
            if (paint.GetTexture("_MaskMap") == null) foreach (var (what, much) in new[] { ("_Smoothness", paint.GetFloat("_Smoothness")), ("_Metallic", paint.GetFloat("_Metallic")), ("_AO", 1) }) { paint.SetFloat(what + "RemapMin", much); paint.SetFloat(what + "RemapMax", much); }
            paint.SetTexture(Map, Picture());
            // By the second set of coordinates: the first one is for the suit's own pictures.
            paint.SetFloat("_UVEmissive", 1); paint.SetVector("_UVMappingMaskEmissive", new Vector4(0, 1, 0, 0)); paint.SetFloat("_AlbedoAffectEmissive", 0);
            paint.SetColor(Color, UnityEngine.Color.black);
            return paint;
        }

        static Texture2D Picture()
        {
            if (sPicture != null) return sPicture;
            const int wide = 64; var all = new Color[wide * wide];
            for (var i = 0; i < all.Length; i++)
            {
                float x = (i % wide + 0.5f) / wide * 2 - 1, y = (i / wide + 0.5f) / wide * 2 - 1;
                var last = i % wide == 0 || i % wide == wide - 1 || i / wide == 0 || i / wide == wide - 1;   // beyond its edge the picture goes on as its last row is: dark
                Glow.Picture(last ? 1 : Mathf.Sqrt(x * x + y * y), out var red, out var green, out var blue); all[i] = new Color(red, green, blue);
            }
            sPicture = new Texture2D(wide, wide, TextureFormat.RGBA32, false, true) { name = Name, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            sPicture.SetPixels(all); sPicture.Apply(false, true); return sPicture;
        }

        // ---- The game's own arms: what a player sees of their own

        static SkinnedMeshRenderer Arms()
        {
            if (sArms != null || Time.realtimeSinceStartup < sNextLook) return sArms;
            sNextLook = Time.realtimeSinceStartup + 2;
            // From the player's body, as a search through the whole scene is one long frame. That is only for when the game has its things in another order.
            var me = Doing.MyBody(); var on = me == null ? null : me.GetComponentInParent<BBI.Unity.Game.GrabController>(); if (on == null && me != null) on = me.GetComponentInChildren<BBI.Unity.Game.GrabController>(true);
            ArmsAtHand = on != null; if (on == null) on = UnityEngine.Object.FindObjectOfType<BBI.Unity.Game.GrabController>();
            return sArms = on == null ? null : on.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "geo_arms");
        }

        // Where the spot is on the resting arms: their bones stand otherwise than ours, as in OwnArms.
        static bool OnArms(BodyKit kit, SkinnedMeshRenderer arms, Spot spot, out Vector3 place, out Vector3 way, out Matrix4x4 toRest)
        {
            place = way = Vector3.zero; toRest = Matrix4x4.identity; var mesh = arms.sharedMesh; if (mesh == null || kit.GameTurned == null) return false;
            var name = Bones.Names[Bones.InGame(spot.Bone)]; var i = Array.FindIndex(arms.bones, b => b != null && b.name == name); var binds = mesh.bindposes; if (i < 0 || i >= binds.Length) return false;
            var rest = binds[i].inverse; var turned = rest.rotation * Quaternion.Inverse(BodyMeshes.V(kit.GameTurned[spot.Bone]));
            place = (Vector3)rest.GetColumn(3) + turned * spot.At; way = turned * spot.Out; toRest = Matrix4x4.Rotate(turned); return true;
        }
    }

    sealed class HotSpotsFeature : Feature
    {
        readonly Coop mCoop;
        public HotSpotsFeature(Coop coop) { mCoop = coop; }

        public override FeatureId Is => FeatureId.HotSpots;
        public override When Runs => When.InShip;
        public override void Begin(int visit) { HotSpots.Broken = Broke; HotSpots.Begin(); }
        public override void Late() { HotSpots.Late(mCoop); HeatWarning.Late(); }   // after the bodies were changed in this frame
        public override void DrawHud() { HeatWarning.Draw(Paper.Width, Paper.Height, Paper.Label); }
        public override void End() { HeatWarning.End(); HotSpots.End(); }
    }
}
