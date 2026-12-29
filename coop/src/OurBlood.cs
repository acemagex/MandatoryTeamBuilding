// Draws blood and debris: what flies and where it is now comes from Core\Blood.cs. Shapes and colours are ours, on a copy of the
// suit's own material and of the smoke that the jets use. Nothing here can be touched, and nothing is hung on the ship's parts.
// What takes long to make is made ahead of time: BloodLook.cs.
//
//   OurBlood.Make(Spill.Limb, place, way, 1, air, seed, moving);                     something happens
//   OurBlood.Bleed(Spill.Stump, seed, wound, place, way, air, moving, openFor, own); in every frame for as long as it is open
//   OurBlood.Hit(place, off, speed, health, pushed, air, seed, moving, suit, down);  a body met something hard, or was in a blast (D10, D13)
//
// way: out of the body. air: whether there is some at that place. moving: how fast the body itself is, and wind: the air. The player's own gore level
// decides what shows, so call them at every level. They do nothing while this is off, and an error in here turns only this off.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Rendering;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ShipCoop
{
    public static class OurBlood
    {
        public static readonly Blood Now = new Blood();
        public static bool Ready => sOn && sReady;
        public static int Rays;   // for tests: looks into the way and at what a stain lies on, in the last frame

        static readonly Meets sMeets = Meet;
        static Steps sSteps;
        static Material sBase, sSmoke, sCutOut, sWet, sDull;
        static Layer sGlass, sHot, sBurnt, sMist;
        static readonly Layer[] sForms = new Layer[Enum.GetValues(typeof(BloodForm)).Length];
        static readonly Layer[] sCloth = new Layer[Avatar.Suits.Length];
        static Material[] sStained;   // the wettest first. Null until there is a picture
        static readonly Mark[] sMarks = new Mark[Blood.RoomForStains];
        static GameObject sHolder;
        static bool sOn, sReady;
        public static int Solid;   // the layers that it lands on
        static float sNextLook, sDropAt;
        internal static Action<Exception> Broken = e => { };

        // ---- What others call

        public static void Make(Spill what, Vector3 place, Vector3 way, float strength, bool air, uint seed, Vector3 moving = default, int suit = 0, Vector3 wind = default) { Make(what, place, way, strength, air, seed, moving, suit, wind, 0, default); }

        static void Make(Spill what, Vector3 place, Vector3 way, float strength, bool air, uint seed, Vector3 moving, int suit, Vector3 wind, uint of, Vector3 down)
        {
            if (!Ready) return;
            try { Now.Level = Ends.Level; Now.Make(what, To(place), To(way), strength, air, seed, To(moving), To(wind), (byte)Mathf.Clamp(suit, 0, sCloth.Length - 1), of, sMeets, To(down)); }
            catch (Exception e) { Broken(e); }
        }

        // openFor: seconds since the wound was made, which have to grow by Time.deltaTime: with another clock a drop comes twice or not at all. Make the first gush with Make(Hole) or Make(Stump), and go on with this.
        // seed: the same on every PC. wound: another one for each wound on this PC, as only so many stains come from one.
        public static void Bleed(Spill from, uint seed, uint wound, Vector3 place, Vector3 way, bool air, Vector3 moving, float openFor, bool own)
        {
            if (!Ready) return;
            var many = Now.Bleed(from, openFor - Time.deltaTime, openFor);
            for (var i = 0; i < many; i++) Make(from == Spill.Hole ? Spill.Drip : Spill.Beat, place, way, 1, air, seed * 31 + (uint)(openFor * 1000) + (uint)i, moving, 0, default, wound + 1, default);
            if (many == 0 || from != Spill.Stump) return;
            var sound = openFor < 4 ? Heard.Spurt : Heard.WeakSpurt;
            if (own) OurSounds.Own(sound); else OurSounds.At(place, air, sound);
        }

        // off: away from what it hit. speed: how fast it was, or 0 for a blast, where the health says how hard. pushed: after a blast, or thrown by somebody. down: from there to the feet.
        public static void Hit(Vector3 place, Vector3 off, float speed, float health, bool pushed, bool air, uint seed, Vector3 moving, int suit, Vector3 down = default)
        {
            var hard = speed > 0 ? Blood.Hard(speed) : Mathf.Clamp01(health / 60);
            if (Blood.TearsSuit(speed, health, pushed)) Make(speed > 0 ? Spill.Torn : Spill.Shreds, place, off, hard, air, seed, moving, suit, default, 0, down);
            if (Blood.DrawsBlood(speed, health, pushed)) Make(Spill.Impact, place, off, hard, air, seed + 1, moving, suit, default, 0, down);
        }

        // ---- What is in the way

        static bool Meet(Vec from, Vec to, out Contact what)
        {
            what = default;
            Rays++;
            Vector3 a = From(from), way = From(to) - a;
            var far = way.magnitude;
            if (far < 1e-4f || !Physics.Raycast(a, way / far, out var hit, far, Solid, QueryTriggerInteraction.Ignore)) return false;
            what = new Contact { At = To(hit.point), Normal = To(hit.normal), On = hit.collider.transform };
            return true;
        }

        // The same that the cutters' beams stop at, which leaves out the player. Until there is a cutter: ordinary things, and the ship's parts.
        static void LookWhatIsSolid()
        {
            if (Time.realtimeSinceStartup < sNextLook) return;
            sNextLook = Time.realtimeSinceStartup + 5;
            Solid = OwnCutter.SawLooks(out _, out var hits) != null && hits != 0 ? hits : 1 | 1 << 27;
        }

        // ---- Stains. Each stays at its place on what it is on, without being a part of it: a ship's part is cut, saved and compared.

        sealed class Mark
        {
            public GameObject Shown; public MeshRenderer Draw; public Mesh Shape;
            public Vector3 At, Normal, Along; public float Laid, Turn; public int Dry;   // Laid: how large it was when its shape was made, or 0
        }

        static void Land(Stain s)
        {
            var i = Array.IndexOf(Now.Stains, s);
            var on = (Transform)s.On;
            var mark = sMarks[i] ?? (sMarks[i] = new Mark());
            if (mark.Shown == null)
            {
                mark.Shown = new GameObject("stain") { hideFlags = HideFlags.DontSave };
                mark.Shown.SetActive(false);   // until ShowStains has put it in its place
                mark.Shown.transform.SetParent(sHolder.transform, false);
                mark.Shape = new Mesh { name = "ShipCoop stain", hideFlags = HideFlags.HideAndDontSave }; mark.Shape.MarkDynamic();
                mark.Shown.AddComponent<MeshFilter>().sharedMesh = mark.Shape;
                mark.Draw = mark.Shown.AddComponent<MeshRenderer>(); mark.Draw.shadowCastingMode = ShadowCastingMode.Off;
            }
            mark.Laid = 0; mark.Dry = -1; mark.Shown.SetActive(false);
            mark.At = on.InverseTransformPoint(From(s.At)); mark.Normal = on.InverseTransformDirection(From(s.Normal)); mark.Along = on.InverseTransformDirection(From(s.Along));
            if (!s.Flew || Time.realtimeSinceStartup < sDropAt) return;
            sDropAt = Time.realtimeSinceStartup + 0.08f;
            OurSounds.At(From(s.At), true, Heard.Drop);   // blood lands only where there is air: without, it bounces off
        }

        static void ShowStains()
        {
            if (sStained == null && sCutOut != null && BloodLook.Color != null) sStained = Stained();
            var turn = true;   // looking what is below one costs some rays, so each frame has one of them
            for (var i = 0; i < sMarks.Length; i++)
            {
                var mark = sMarks[i];
                if (mark == null || mark.Shown == null) continue;
                var s = Now.Stains[i];
                var on = s.On as Transform;
                if (s.There && (on == null || !on.gameObject.activeInHierarchy)) s.On = null;   // what it was on is gone
                if (!s.There) { if (mark.Shown.activeSelf) mark.Shown.SetActive(false); continue; }
                Vector3 at = on.TransformPoint(mark.At), normal = on.TransformDirection(mark.Normal), along = on.TransformDirection(mark.Along);
                s.At = To(at); s.Normal = To(normal); s.Along = To(along);
                if (turn && sStained != null && s.Size > mark.Laid * 1.12f) { turn = false; Lay(mark, s, on, at, Quaternion.LookRotation(along, normal), i); }
                if (mark.Laid <= 0) continue;
                var dry = Splats.Dry(s.Age); if (dry != mark.Dry) { mark.Dry = dry; mark.Draw.sharedMaterial = sStained[dry]; }
                mark.Shown.transform.SetPositionAndRotation(at, Quaternion.LookRotation(along, normal) * Quaternion.Euler(0, mark.Turn, 0));
                mark.Shown.transform.localScale = Vector3.one * Mathf.Max(0.001f, s.Now / mark.Laid);
                if (!mark.Shown.activeSelf) mark.Shown.SetActive(true);
            }
        }

        // The shape of one: what it lies on doesn't change while it is there, so this is done once, and again when it has grown.
        static readonly StainSheet sSheet = new StainSheet(); static readonly StainSheet.Touch sBelow = Below;
        static readonly Vector3[] sAt = new Vector3[StainSheet.Most * StainSheet.Most], sOut = new Vector3[StainSheet.Most * StainSheet.Most]; static readonly Vector4[] sSide = new Vector4[StainSheet.Most * StainSheet.Most]; static readonly Vector2[] sUv = new Vector2[StainSheet.Most * StainSheet.Most];
        static Vector3 sMiddle, sRight, sUp, sAhead; static Transform sOnto; static Rigidbody sBody; static float sDeep;

        static bool Below(float x, float z, out float high, out P3 outward)
        {
            high = 0; outward = default; Rays++;
            if (!Physics.Raycast(sMiddle + sRight * x + sAhead * z + sUp * sDeep, -sUp, out var hit, 2 * sDeep, Solid, QueryTriggerInteraction.Ignore)) return false;
            if (hit.collider.transform != sOnto && (sBody == null || hit.rigidbody != sBody)) return false;   // another thing, which may go its own way
            high = sDeep - hit.distance; outward = new P3(Vector3.Dot(hit.normal, sRight), Vector3.Dot(hit.normal, sUp), Vector3.Dot(hit.normal, sAhead)); return true;
        }

        static void Lay(Mark mark, Stain s, Transform on, Vector3 at, Quaternion facing, int number)
        {
            var piece = Splats.Of(s.Size, s.Stretch, s.Look); mark.Turn = piece.Turn; mark.Laid = s.Size; facing *= Quaternion.Euler(0, piece.Turn, 0);
            sMiddle = at; sRight = facing * Vector3.right; sUp = facing * Vector3.up; sAhead = facing * Vector3.forward; sOnto = on; sBody = on.GetComponentInParent<Rigidbody>(); sDeep = Mathf.Clamp(piece.Half * 0.4f, 0.02f, 0.10f);
            sSheet.Lay(piece.Half, sBelow); sOnto = null; sBody = null;
            var off = 0.0015f + number * 0.00005f; var side = piece.Mirrored ? -1 : 1;   // no two at the same height, or they flicker
            for (var i = 0; i < sSheet.Points; i++)
            {
                Vector3 p = BodyMeshes.V(sSheet.At[i]), outward = BodyMeshes.V(sSheet.Out[i]); sAt[i] = p + outward * off; sOut[i] = outward;
                var along = (Vector3.right - outward * outward.x).normalized * side; sSide[i] = new Vector4(along.x, along.y, along.z, -side);
                sUv[i] = new Vector2(piece.U + piece.Size * (piece.Mirrored ? 1 - sSheet.U[i] : sSheet.U[i]), piece.V + 2 * piece.Size * sSheet.V[i]);
            }
            var mesh = mark.Shape; var many = sSheet.Points; mesh.Clear(); mesh.SetVertices(sAt, 0, many); mesh.SetNormals(sOut, 0, many); mesh.SetTangents(sSide, 0, many); mesh.SetUVs(0, sUv, 0, many); mesh.SetTriangles(sSheet.Tri, 0, sSheet.Corners, 0); mesh.RecalculateBounds();
        }

        // ---- Spurts: a shape made ahead of time, and the drops pull it to where they are now

        sealed class Drawn
        {
            readonly Transform mRoot; readonly SkinnedMeshRenderer mBy; readonly Transform[] mBones = new Transform[Plan.Most + 1]; P3[] mPlaces; int mFrost;
            static readonly P3[] sBy = new P3[Plan.Most + 1]; static readonly float[] sSize = new float[Plan.Most + 1];
            public int Shown { get; private set; }

            public Drawn(int number)
            {
                mRoot = new GameObject("spurt " + number).transform; mRoot.gameObject.SetActive(false); mRoot.SetParent(sHolder.transform, false);
                for (var i = 0; i < mBones.Length; i++) { mBones[i] = new GameObject("drop " + i).transform; mBones[i].SetParent(mRoot, false); }
                mBy = mRoot.gameObject.AddComponent<SkinnedMeshRenderer>(); mBy.bones = mBones; mBy.rootBone = mRoot; mBy.quality = SkinQuality.Bone4; mBy.shadowCastingMode = ShadowCastingMode.Off; mBy.skinnedMotionVectors = false; mBy.updateWhenOffscreen = false; mBy.sharedMaterials = sFrost[0];
            }

            public void Show(Spurt s)
            {
                if (!s.There) { if (Shown > 0) { Shown = 0; mRoot.gameObject.SetActive(false); } return; }
                var mesh = BloodLook.Of(s.Of, Spurts.Moment(s.Age, s.Air), out var places); if (mBy.sharedMesh != mesh) { mBy.sharedMesh = mesh; mPlaces = places; }
                var frost = Spurts.Frost(s.Age, s.Air); if (frost != mFrost) { mFrost = frost; mBy.sharedMaterials = sFrost[frost]; }
                s.Pull(mPlaces, sBy, sSize); Vector3 low = Vector3.zero, high = Vector3.zero;
                mRoot.SetPositionAndRotation(From(s.At), Quaternion.LookRotation(From(s.Z), From(s.Y)));
                for (var i = 0; i <= s.Of.Many; i++)
                {
                    var by = BodyMeshes.V(sBy[i]); mBones[i].localPosition = by; mBones[i].localScale = Vector3.one * Mathf.Max(sSize[i], 1e-4f);
                    var at = by + BodyMeshes.V(mPlaces[i]) * sSize[i]; low = Vector3.Min(low, at); high = Vector3.Max(high, at);
                }
                var bounds = new Bounds(); bounds.SetMinMax(low - Vector3.one * 0.12f, high + Vector3.one * 0.12f); mBy.localBounds = bounds;
                if (Shown == 0) mRoot.gameObject.SetActive(true); Shown = s.Many;
            }
        }

        static readonly Drawn[] sDrawn = new Drawn[Blood.RoomForSpurts];
        static Material[][] sFrost;   // of both parts of a shape: nothing is frozen, only the second part, and all of it
        static void ShowSpurts() { for (var i = 0; i < sDrawn.Length; i++) sDrawn[i].Show(Now.Spurts[i]); }

        // ---- What flies

        // Many of one shape and material in one go: Unity's particles, but our places. They don't move by themselves.
        sealed class Layer
        {
            readonly ParticleSystem mAll;
            readonly ParticleSystem.Particle[] mNow;
            int mCount, mShown;
            public readonly int Shapes;

            // shapes: four at most, or null for a cloud. Each one says which it has.
            public Layer(string name, Mesh[] shapes, Material material, int most)
            {
                foreach (var one in shapes ?? new Mesh[0]) if (!one.isReadable) throw new ArgumentException("particles can't draw " + one.name + ": there is no copy of it in memory");
                var holder = new GameObject(name);
                holder.transform.SetParent(sHolder.transform, false);
                mAll = holder.AddComponent<ParticleSystem>();
                mAll.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = mAll.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = most; main.playOnAwake = false; main.loop = true; main.startSpeed = 0; main.startRotation3D = main.startSize3D = shapes != null;
                var emission = mAll.emission; emission.enabled = false;
                var from = mAll.shape; from.enabled = false;
                var draw = holder.GetComponent<ParticleSystemRenderer>();
                draw.sharedMaterial = material; draw.shadowCastingMode = ShadowCastingMode.Off;
                draw.enableGPUInstancing = false;   // the suit's shader can't do that for particles
                if (shapes != null) { draw.renderMode = ParticleSystemRenderMode.Mesh; draw.SetMeshes(shapes); draw.alignment = ParticleSystemRenderSpace.World; }
                else { draw.renderMode = ParticleSystemRenderMode.Billboard; draw.receiveShadows = false; }
                mNow = new ParticleSystem.Particle[most]; Shapes = shapes == null ? 1 : shapes.Length;
                mAll.Play();
            }

            public int Shown => mShown;
            public void Forget() { mCount = 0; }   // what an error left half done

            public void Add(Vector3 at, Vector3 size, Vector3 turn, Color32 color, int shape = 0)
            {
                if (mCount == mNow.Length || size.x <= 0) return;
                var one = new ParticleSystem.Particle { position = at, startSize3D = size, rotation3D = turn, startColor = color, startLifetime = 1000, remainingLifetime = 1000, randomSeed = 1 };
                one.SetMeshIndex(shape % Shapes); mNow[mCount++] = one;
            }

            public void Show()
            {
                if (mCount > 0 || mShown > 0) mAll.SetParticles(mNow, mCount);
                mShown = mCount; mCount = 0;
            }
        }

        static readonly Color32 sWhite = new Color32(255, 255, 255, 255);

        static void ShowFlying()
        {
            for (var i = 0; i < Now.Globules.Length; i++)
            {
                if (!Now.Globules[i].There) continue;
                ref readonly var g = ref Now.Globules[i]; if (Now.Held(g)) continue;   // as a part of its spurt
                var form = Blood.Shape(g, out var size, out var turn); sForms[(int)form].Add(From(g.At), From(size), From(turn), sWhite, g.Look);
            }
            for (var i = 0; i < Now.Crumbs.Length; i++)
            {
                if (!Now.Crumbs[i].There) continue;
                ref readonly var g = ref Now.Crumbs[i]; var form = Blood.ShapeOf(g, out var size, out var turn); sForms[(int)form].Add(From(g.At), From(size), From(turn), sWhite, g.Look);
            }
            for (var i = 0; i < Now.Bits.Length; i++)
            {
                if (!Now.Bits[i].There) continue;
                var g = Now.Bits[i];
                var layer = g.Is == Bit.Glass ? sGlass : g.Is == Bit.Ember ? (Blood.Glow(g) > 0 ? sHot : sBurnt) : Cloth(g.Suit);
                layer.Add(From(g.At), Vector3.one * Blood.SizeOf(g), From(g.Turn), sWhite);
            }
            if (sMist != null)
                foreach (var c in Now.Clouds)
                {
                    if (!c.There) continue;
                    // Soot as grey as a burnt body's smoke: nearly black, nobody saw it before dark space.
                    var color = c.Is == Mist.Red ? new Color(0.42f, 0.02f, 0.02f) : c.Is == Mist.Soot ? new Color(0.45f, 0.43f, 0.41f) : new Color(0.75f, 0.78f, 0.8f);
                    foreach (var p in c.All) { color.a = Mathf.Clamp01(p.Alpha); sMist.Add(From(p.At), Vector3.one * p.Size, new Vector3(0, 0, p.Turn), color); }
                }
            foreach (var layer in Layers) layer.Show();
        }

        static readonly List<Layer> Layers = new List<Layer>();
        // How bright a burning bit is. A test asks for others, to compare. A vector, as in SawMarks.Paint.
        internal const float Glows = 40; static Material sGlow;
        internal static void Embers(float light) { if (sGlow != null && sGlow.HasProperty("_EmissiveColor")) sGlow.SetVector("_EmissiveColor", new Vector4(light, 0.35f * light, 0.08f * light, 1)); }

        static Layer New(string name, Mesh[] shapes, Material material, int most) { var layer = new Layer(name, shapes, material, most); Layers.Add(layer); return layer; }
        static Layer Cloth(int suit) => sCloth[suit] ?? (sCloth[suit] = New("bits of suit " + suit, new[] { sShred }, Plain(Avatar.Suits[suit] * 0.55f, 0.2f), Blood.RoomForBits));

        // For tests: how many red things are drawn
        public static int RedShown => !sReady ? 0 : sForms.Sum(l => l.Shown) + sDrawn.Sum(d => d.Shown) + sMarks.Count(m => m != null && m.Shown != null && m.Shown.activeSelf) + Now.Clouds.Count(c => c.There && c.Is == Mist.Red);

        public static int SpurtsShown => !sReady ? 0 : sDrawn.Count(d => d.Shown > 0);   // and how many of the shapes that were made ahead of time. RedShown can't tell: it counts their drops

        // ---- Shapes and colours

        const string CutOutKey = "Assets/Content/Art/Props/Kitbash/Crates/Materials/M_SoftCrateSmall_A_Pack_blue.mat";   // the game only has the kinds of a shader that its own materials use, and this one is cut out by its picture
        static Mesh sShred;

        public static Material Plain(Color color, float smooth)   // once Ready
        {
            var m = new Material(sBase) { hideFlags = HideFlags.HideAndDontSave };
            foreach (var map in new[] { "_NormalMap", "_MaskMap", "_BaseColorMap" }) m.SetTexture(map, null);
            m.DisableKeyword("_NORMALMAP"); m.DisableKeyword("_MASKMAP");
            color.a = 1; m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0);
            return m;
        }

        // The reds side by side, from thin to thick: each point of a shape says where in there it is.
        static Material Reds(string name, Func<int, float, float> red, float smooth)
        {
            const int wide = 128; var all = new Color[wide * 2]; for (var i = 0; i < all.Length; i++) { var t = (i % wide + 0.5f) / wide; all[i] = new Color(red(0, t), red(1, t), red(2, t)); }
            var picture = new Texture2D(wide, 2, TextureFormat.RGB24, false) { name = "ShipCoop " + name, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp }; picture.SetPixels(all); picture.Apply(false, true);
            var m = Plain(UnityEngine.Color.white, smooth); m.SetTexture("_BaseColorMap", picture); m.SetTextureScale("_BaseColorMap", Vector2.one); m.SetTextureOffset("_BaseColorMap", Vector2.zero); return m;
        }

        // Of stains, the wettest first. Dry blood is darker, browner and dull.
        static Material[] Stained()
        {
            var one = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { name = "ShipCoop wet", hideFlags = HideFlags.HideAndDontSave }; one.SetPixel(0, 0, new Color(0, 1, 0, 1)); one.Apply(false, true);   // no metal, no shade, and as smooth as the numbers below say
            return Enumerable.Range(0, Splats.Steps).Select(n =>
            {
                var dry = n / (Splats.Steps - 1f); var m = new Material(sCutOut) { name = "ShipCoop stain " + n, hideFlags = HideFlags.HideAndDontSave };
                foreach (var (map, picture) in new[] { ("_BaseColorMap", BloodLook.Color), ("_NormalMap", BloodLook.Bumps), ("_MaskMap", one) }) { m.SetTexture(map, picture); m.SetTextureScale(map, Vector2.one); m.SetTextureOffset(map, Vector2.zero); }
                m.SetColor("_BaseColor", UnityEngine.Color.Lerp(UnityEngine.Color.white, new Color(0.40f, 0.42f, 0.45f), dry)); var smooth = Mathf.Lerp(0.86f, 0.42f, dry);
                foreach (var (what, to) in new[] { ("_NormalScale", 1f), ("_SmoothnessRemapMin", smooth), ("_SmoothnessRemapMax", smooth), ("_AORemapMin", 1f), ("_AORemapMax", 1f), ("_Metallic", 0f), ("_AlphaCutoff", 0.5f), ("_UVBase", 0f) }) if (m.HasProperty(what)) m.SetFloat(what, to);
                return m;
            }).ToArray();
        }

        // A torn piece, seen from both sides.
        static Mesh Shred()
        {
            var edge = new[] { new Vector3(-0.5f, 0.05f, -0.2f), new Vector3(-0.15f, -0.04f, 0.4f), new Vector3(0.3f, 0.08f, 0.3f), new Vector3(0.5f, -0.05f, -0.1f), new Vector3(0.05f, 0.03f, -0.45f) };
            var points = new List<Vector3>(); var normals = new List<Vector3>(); var faces = new List<int>();
            foreach (var side in new[] { 1, -1 })
            {
                var from = points.Count;
                foreach (var p in edge) { points.Add(p + Vector3.up * 0.015f * side); normals.Add(new Vector3(p.x * 0.3f, side, p.z * 0.3f).normalized); }
                for (var i = 1; i < edge.Length - 1; i++) faces.AddRange(side > 0 ? new[] { from, from + i, from + i + 1 } : new[] { from, from + i + 1, from + i });
            }
            return Build("shred", points, normals, faces);
        }

        static Mesh Build(string name, List<Vector3> points, List<Vector3> normals, List<int> faces, float[] thick = null)
        {
            var mesh = new Mesh { name = "ShipCoop " + name, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetTriangles(faces, 0);
            mesh.SetUVs(0, thick != null ? thick.Select(t => new Vector2(t, 0.5f)).ToList() : points.Select(p => new Vector2(p.x + 0.5f, p.z + 0.5f)).ToList());
            mesh.RecalculateTangents(); mesh.RecalculateBounds(); mesh.UploadMeshData(false);   // particles read it in every frame: without that copy they draw nothing, and only the log says so
            return mesh;
        }

        static Vec To(Vector3 v) => new Vec(v.x, v.y, v.z);
        static Vector3 From(Vec v) => new Vector3(v.X, v.Y, v.Z);

        // ---- Its beginning, every frame, its end

        static IEnumerator Prepare()
        {
            var suit = Addressables.LoadAssetAsync<GameObject>(Wardrobe.SuitKey);
            var smoke = Addressables.LoadAssetAsync<Material>(Gear.SmokeKey); var cut = Addressables.LoadAssetAsync<Material>(CutOutKey); var forms = new Shell[sForms.Length][];
            yield return BodyMeshes.Aside("the shapes of drops", () => { for (var f = 0; f < forms.Length; f++) forms[f] = BloodShapes.Of((BloodForm)f); });
            while (!suit.IsDone || !smoke.IsDone || !cut.IsDone) yield return null;
            if (suit.Status != AsyncOperationStatus.Succeeded || suit.Result == null) throw new Exception("the suit didn't load, and blood needs its material");
            sBase = suit.Result.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.Contains("Bodysuit")).SelectMany(r => r.sharedMaterials).First(m => m != null && m.HasProperty("_BaseColor") && m.HasProperty("_Smoothness"));
            sSmoke = smoke.Status == AsyncOperationStatus.Succeeded ? smoke.Result : null;
            sCutOut = cut.Status == AsyncOperationStatus.Succeeded && cut.Result != null && cut.Result.IsKeywordEnabled("_ALPHATEST_ON") && cut.Result.IsKeywordEnabled("_NORMALMAP") && cut.Result.IsKeywordEnabled("_MASKMAP") ? cut.Result : null;
            if (sCutOut == null) BloodLook.Say("Blood leaves no stains: there is no material for them");
            sHolder = new GameObject("ShipCoop blood") { hideFlags = HideFlags.DontSave };
            UnityEngine.Object.DontDestroyOnLoad(sHolder);
            sShred = Shred(); var glow = new Color(1, 0.35f, 0.08f);
            sWet = Reds("blood", BloodShapes.Flying, 0.86f); sDull = Reds("frozen blood", BloodShapes.Dull, 0.12f); var crust = Reds("a crust of blood", BloodShapes.Crust, 0.12f); sFrost = new[] { new[] { sWet, sWet }, new[] { sWet, crust }, new[] { crust, crust } };
            for (var f = 0; f < forms.Length; f++)
            {
                var form = (BloodForm)f; var left = form == BloodForm.Small || form >= BloodForm.Ice ? Blood.RoomForCrumbs : 0;
                sForms[f] = New("blood: " + form, forms[f].Select((s, n) => Build(form + " " + n, s.At.Select(BodyMeshes.V).ToList(), s.Out.Select(BodyMeshes.V).ToList(), s.Wet.ToList(), s.Thick)).ToArray(), form <= BloodForm.Small ? sWet : sDull, (form < BloodForm.Stick ? Blood.RoomFor : 0) + left);
                yield return null;
            }
            for (var i = 0; i < sDrawn.Length; i++) { sDrawn[i] = new Drawn(i); yield return null; }
            sGlass = New("glass", new[] { sShred }, Plain(new Color(0.85f, 0.6f, 0.2f), 0.95f), Blood.RoomForBits);
            sGlow = Plain(glow, 0.2f); sGlow.SetTexture("_EmissiveColorMap", null);   // the suit's own says where it glows: only at its lamps
            if (sGlow.HasProperty("_EmissiveExposureWeight")) sGlow.SetFloat("_EmissiveExposureWeight", 1); if (sGlow.HasProperty("_AlbedoAffectEmissive")) sGlow.SetFloat("_AlbedoAffectEmissive", 0);   // as SawMarks does
            Embers(Glows); sHot = New("embers", new[] { sShred }, sGlow, Blood.RoomForBits);
            sBurnt = New("burnt bits", new[] { sShred }, Plain(new Color(0.03f, 0.03f, 0.03f), 0.1f), Blood.RoomForBits);
            if (sSmoke != null) sMist = New("mist", null, sSmoke, Blood.RoomForClouds * Haze.Puffs);
        }

        internal static void Begin()
        {
            sOn = true;
            Now.Landed = Land; Now.Made = BloodLook.Has;
            if (sReady) Hide(false);
            if (!sReady && sSteps == null) sSteps = new Steps(Prepare());
        }

        internal static void Update()
        {
            if (!sReady)
            {
                if (sSteps.Run()) return;
                sSteps = null; sReady = true;
            }
            LookWhatIsSolid();
            Rays = 0;
            Now.Level = Ends.Level;
            if (Now.Level == Gore.Full) BloodLook.Start();   // when they turned it on in a ship
            BloodLook.Update();
            Now.Step(Time.deltaTime, sMeets);
            ShowFlying();
            ShowSpurts();
            ShowStains();
        }

        internal static void End()
        {
            sOn = false;
            if (!sReady) { sSteps = null; Layers.Clear(); if (sHolder != null) UnityEngine.Object.Destroy(sHolder); return; }   // it broke halfway: from the beginning, the next time
            Hide(true);   // first of all: the drawing may be what broke
            Now.Clear();
            foreach (var layer in Layers) layer.Forget();
            ShowFlying();
            ShowSpurts();
            ShowStains();
        }

        static void Hide(bool all) { foreach (var one in sHolder.GetComponentsInChildren<Renderer>(true)) one.enabled = !all; }
    }

    sealed class OurBloodFeature : Feature
    {
        public OurBloodFeature(Coop coop) { BloodLook.Say = text => coop.Log.LogInfo(text); }
        public override FeatureId Is => FeatureId.OurBlood;
        public override When Runs => When.InShip;
        public override void Begin(int visit) { OurBlood.Broken = Broke; OurBlood.Begin(); }
        public override void Late() { OurBlood.Update(); }   // after the players were moved, or it would leave them a frame late
        public override void End() { OurBlood.End(); }
    }
}
