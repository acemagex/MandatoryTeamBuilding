// Spike, not shipped: the Hab suit on the game's own skeleton. Everything is worked out while the game runs, from the player's own files.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace ShipCoop
{
    // Made once: the skeleton, and the suit's meshes with bone weights.
    public sealed class BodyKit
    {
        const string Character = "Assets/Content/Art/Props/Constructed/Character/";
        public string[] Names; public int[] Up; public Vector3[] Place; public Quaternion[] Turn;    // the skeleton in its T-pose, by parent
        public Matrix4x4[] Rest;                                                                    // arms down, as the suit stands
        public UnityEngine.Avatar Human; public readonly List<Part> Parts = new List<Part>(), Hung = new List<Part>(); public Vector3 Feet;   // Feet: from the eyes
        public sealed class Part { public string Name; public Mesh Mesh; public Material[] Materials; public int Bone; public Matrix4x4 Place; }

        // The turns from the arms' bound pose to where the suit's sleeves are. Measured offline (docs/design/player-rig.md).
        static readonly Dictionary<string, Quaternion> sArms = new Dictionary<string, Quaternion> {
            { "shoulder", new Quaternion(-0.0217f, 0.0132f, -0.2394f, 0.9706f) }, { "elbow", new Quaternion(0.1281f, 0.0603f, -0.2981f, 0.9440f) }, { "hand", new Quaternion(0.1193f, 0.0981f, -0.2978f, 0.9420f) } };

        static P3 P(Vector3 v) { return new P3(v.x, v.y, v.z); }
        public int Bone(string name) { return Array.IndexOf(Names, name); }

        sealed class Source { public Vector3[] At, Out; public BoneWeight[] Weights; public int[] Bones; }

        public IEnumerator Make(Wardrobe wardrobe, Action<string> say)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var body = Addressables.LoadAssetAsync<GameObject>(Character + "Models/unit_player.fbx"); while (!body.IsDone) yield return null;
            say("RIG unit_player.fbx loaded in " + clock.ElapsedMilliseconds + " ms: " + string.Join(", ", body.Result.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r => r.name + " " + r.sharedMesh.vertexCount + " points, " + r.bones.Length + " bones, readable " + r.sharedMesh.isReadable).ToArray()));
            Human = body.Result.GetComponent<Animator>().avatar; say("RIG avatar " + Human.name + ", valid " + Human.isValid + ", human " + Human.isHuman);
            clock.Reset(); clock.Start();
            var all = body.Result.GetComponentsInChildren<Transform>(true).Where(t => t.GetComponent<Renderer>() == null && t != body.Result.transform).ToArray();
            Names = all.Select(t => t.name).ToArray(); Up = all.Select(t => Array.IndexOf(all, t.parent)).ToArray(); Place = all.Select(t => t.localPosition).ToArray(); Turn = all.Select(t => t.localRotation).ToArray();
            var bind = new Matrix4x4[all.Length]; var known = new bool[all.Length]; var sources = new List<Source>();
            foreach (var r in body.Result.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderBy(r => r.name))   // arms first
            {
                var bones = r.bones.Select(b => Array.IndexOf(all, b)).ToArray(); var poses = r.sharedMesh.bindposes;
                for (var i = 0; i < bones.Length; i++) if (bones[i] >= 0 && !known[bones[i]]) { bind[bones[i]] = poses[i].inverse; known[bones[i]] = true; }
                sources.Add(new Source { At = r.sharedMesh.vertices, Out = r.sharedMesh.normals, Weights = r.sharedMesh.boneWeights, Bones = bones });
            }
            for (var i = 0; i < all.Length; i++) if (!known[i]) bind[i] = (Up[i] < 0 ? Matrix4x4.identity : bind[Up[i]]) * Matrix4x4.TRS(Place[i], Turn[i], Vector3.one);
            // Lower the arms.
            var delta = new Quaternion[all.Length]; Rest = new Matrix4x4[all.Length];
            for (var i = 0; i < all.Length; i++)
            {
                delta[i] = Up[i] < 0 ? Quaternion.identity : delta[Up[i]];
                foreach (var a in sArms) foreach (var right in new[] { true, false }) if (Names[i] == "rig_" + (right ? "right_" : "left_") + a.Key) delta[i] = right ? a.Value : new Quaternion(a.Value.x, -a.Value.y, -a.Value.z, a.Value.w);
                Vector3 at = bind[i].GetColumn(3); if (Up[i] >= 0) at = (Vector3)Rest[Up[i]].GetColumn(3) + delta[Up[i]] * (at - (Vector3)bind[Up[i]].GetColumn(3));
                Rest[i] = Matrix4x4.TRS(at, delta[i] * bind[i].rotation, Vector3.one);
            }
            var suit = wardrobe.Prefab; Feet = Wardrobe.SuitPlace - suit.transform.localPosition;
            var parts = suit.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled && r.name.IndexOf("Backpack", StringComparison.Ordinal) < 0).Select(r => new { Renderer = r, Mesh = r.GetComponent<MeshFilter>().sharedMesh, To = r.transform.localToWorldMatrix }).ToArray();
            var pack = Addressables.LoadAssetAsync<GameObject>("Assets/Content/Prefabs/Player/PRF_Character_ThrusterPack_Cine.prefab"); while (!pack.IsDone) yield return null;
            var given = parts.Select(p => new { At = p.Mesh.vertices, Out = p.Mesh.normals, Tri = p.Mesh.triangles }).ToArray();
            say("RIG shapes read on the main thread in " + clock.ElapsedMilliseconds + " ms. The suit's root is at " + suit.transform.localPosition.ToString("F3") + ", feet from the eyes " + Feet.ToString("F3"));
            yield return null;
            var called = parts.Select(p => p.Renderer.name).ToArray(); var places = parts.Select(p => p.To).ToArray();   // nothing of Unity's is touched off the main thread
            var skins = new Skin[parts.Length]; Exception error = null; long took = 0; var move = bind.Select((b, i) => Rest[i] * b.inverse).ToArray(); var names = Names; var up = Up;
            var job = new Thread(() => { try { var t = System.Diagnostics.Stopwatch.StartNew(); Weigh(names, up, move, sources, called, given.Select(g => g.At).ToArray(), given.Select(g => g.Out).ToArray(), given.Select(g => g.Tri).ToArray(), places, skins); took = t.ElapsedMilliseconds; } catch (Exception e) { error = e; } }) { IsBackground = true };
            var slowest = 0f; job.Start(); while (job.IsAlive) { yield return null; slowest = Mathf.Max(slowest, Time.unscaledDeltaTime); }
            if (error != null) throw new InvalidOperationException("no weights", error);
            clock.Reset(); clock.Start();
            for (var i = 0; i < parts.Length; i++)
            {
                var mesh = UnityEngine.Object.Instantiate(parts[i].Mesh); mesh.name = parts[i].Mesh.name + " skinned"; mesh.hideFlags = HideFlags.HideAndDontSave;
                var w = new BoneWeight[skins[i].Bone.Length / 4];
                for (var k = 0; k < w.Length; k++) w[k] = new BoneWeight { boneIndex0 = skins[i].Bone[k * 4], boneIndex1 = skins[i].Bone[k * 4 + 1], boneIndex2 = skins[i].Bone[k * 4 + 2], boneIndex3 = skins[i].Bone[k * 4 + 3], weight0 = skins[i].Weight[k * 4], weight1 = skins[i].Weight[k * 4 + 1], weight2 = skins[i].Weight[k * 4 + 2], weight3 = skins[i].Weight[k * 4 + 3] };
                mesh.boneWeights = w; var to = parts[i].To; mesh.bindposes = Rest.Select(r => r.inverse * to).ToArray();
                Parts.Add(new Part { Name = parts[i].Renderer.name, Mesh = mesh, Materials = parts[i].Renderer.sharedMaterials });
                yield return null;
            }
            // The thruster pack is stiff, so it needs no weights: it hangs on the upper back.
            var back = Bone("rig_spine3"); var packTo = Matrix4x4.Translate(suit.transform.localPosition + Wardrobe.PackPlace) * pack.Result.transform.worldToLocalMatrix;
            foreach (var r in pack.Result.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled)) { var mesh = r.GetComponent<MeshFilter>().sharedMesh; Hung.Add(new Part { Name = r.name, Mesh = mesh, Materials = r.sharedMaterials, Bone = back, Place = Rest[back].inverse * packTo * r.transform.localToWorldMatrix }); say("RIG " + r.name + ": " + mesh.vertexCount + " points, readable " + mesh.isReadable); }
            Flatten(); say("RIG weights in the game: " + took + " ms on a thread (slowest frame meanwhile " + (slowest * 1000).ToString("F0") + " ms), meshes " + clock.ElapsedMilliseconds + " ms over " + parts.Length + " frames; " + Parts.Count + " parts, " + Parts.Sum(p => p.Mesh.vertexCount) + " points");
        }

        // The whole body as plain arrays, for cutting, in the space of the body's root. Only the points move between poses; the rest is kept.
        public int[] Tri, Starts; public string[] Of; public Material[] Paints; public Vector2[] Uv; public BoneWeight[] Weights; public Vector3[] At, Out; public int Stiff;   // Stiff: where the hung parts begin
        void Flatten()
        {
            var at = new List<Vector3>(); var o = new List<Vector3>(); var uv = new List<Vector2>(); var w = new List<BoneWeight>(); var tri = new List<int>(); var starts = new List<int>(); var of = new List<string>(); var paints = new List<Material>();
            foreach (var hung in new[] { false, true })
            {
                if (hung) Stiff = at.Count;
                foreach (var p in hung ? Hung : Parts)
                {
                    if (!p.Mesh.isReadable) continue;
                    var to = hung ? Rest[p.Bone] * p.Place : Rest[0] * p.Mesh.bindposes[0]; var first = at.Count; var bone = p.Bone;
                    at.AddRange(p.Mesh.vertices.Select(v => to.MultiplyPoint3x4(v))); o.AddRange(p.Mesh.normals.Select(v => to.MultiplyVector(v).normalized)); var u = p.Mesh.uv; uv.AddRange(u.Length == p.Mesh.vertexCount ? u : new Vector2[p.Mesh.vertexCount]);
                    w.AddRange(hung ? Enumerable.Repeat(new BoneWeight { boneIndex0 = bone, weight0 = 1 }, p.Mesh.vertexCount) : p.Mesh.boneWeights);
                    for (var k = 0; k < p.Mesh.subMeshCount; k++) { starts.Add(tri.Count); of.Add(p.Name); tri.AddRange(p.Mesh.GetTriangles(k).Select(i => i + first)); paints.Add(p.Materials[Mathf.Min(k, p.Materials.Length - 1)]); }
                }
            }
            At = at.ToArray(); Out = o.ToArray(); Uv = uv.ToArray(); Weights = w.ToArray(); Tri = tri.ToArray(); Starts = starts.ToArray(); Of = of.ToArray(); Paints = paints.ToArray();
        }

        // The suit in the T-pose for Cascadeur, from the very weights the game uses.
        public byte[] ForCascadeur()
        {
            var t = new Matrix4x4[Names.Length]; for (var i = 0; i < t.Length; i++) t[i] = (Up[i] < 0 ? Matrix4x4.identity : t[Up[i]]) * Matrix4x4.TRS(Place[i], Turn[i], Vector3.one);
            var move = t.Select((m, i) => m * Rest[i].inverse).ToArray(); var used = new Dictionary<int, int>(); var parts = new List<Glb.Part>();
            for (var s = 0; s < Starts.Length; s++)
            {
                used.Clear(); var end = s + 1 < Starts.Length ? Starts[s + 1] : Tri.Length; var tri = new int[end - Starts[s]]; var of = new List<int>();
                for (var k = 0; k < tri.Length; k++) { int to; if (!used.TryGetValue(Tri[Starts[s] + k], out to)) { used[Tri[Starts[s] + k]] = to = of.Count; of.Add(Tri[Starts[s] + k]); } tri[k] = to; }
                P3[] at = new P3[of.Count], o = new P3[of.Count]; var bone = new int[of.Count * 4]; var weight = new float[of.Count * 4];
                for (var i = 0; i < of.Count; i++)
                {
                    var w = Weights[of[i]]; int[] b = { w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3 }; float[] f = { w.weight0, w.weight1, w.weight2, w.weight3 }; Vector3 p = Vector3.zero, n = Vector3.zero;
                    for (var j = 0; j < 4; j++) { bone[i * 4 + j] = b[j]; weight[i * 4 + j] = f[j]; if (f[j] <= 0) continue; p += move[b[j]].MultiplyPoint3x4(At[of[i]]) * f[j]; n += move[b[j]].MultiplyVector(Out[of[i]]) * f[j]; }
                    at[i] = P(p); o[i] = P(n);
                }
                var c = Of[s].Contains("Accesories") ? new P3(0.75f, 0.45f, 0.12f) : Of[s].Contains("Bodysuit_Mesh_Bodysuit") ? new P3(0.42f, 0.38f, 0.32f) : Of[s].Contains("Gloves") ? new P3(0.15f, 0.15f, 0.15f) : new P3(0.65f, 0.65f, 0.7f); parts.Add(new Glb.Part { Name = Of[s] + (s > 0 && Of[s - 1] == Of[s] ? "_" + s : ""), Color = c, At = at, Out = o, Bone = bone, Weight = weight, Tri = tri });
            }
            return Glb.Make(Names, Up, t.Select(m => P(m.GetColumn(3))).ToArray(), parts);
        }

        void Weigh(string[] names, int[] up, Matrix4x4[] move, List<Source> sources, string[] called, Vector3[][] at, Vector3[][] outward, int[][] tri, Matrix4x4[] to, Skin[] into)
        {
            var posed = new List<KeyValuePair<P3[], P3[]>>(); var skins = new List<Skin>();
            foreach (var s in sources)
            {
                P3[] a = new P3[s.At.Length], o = new P3[s.At.Length]; var k = new Skin(s.At.Length);
                for (var i = 0; i < a.Length; i++)
                {
                    var w = s.Weights[i]; Vector3 p = Vector3.zero, n = Vector3.zero; int[] b = { w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3 }; float[] f = { w.weight0, w.weight1, w.weight2, w.weight3 };
                    for (var j = 0; j < 4; j++) { if (f[j] <= 0) continue; var m = move[s.Bones[b[j]]]; p += m.MultiplyPoint3x4(s.At[i]) * f[j]; n += m.MultiplyVector(s.Out[i]) * f[j]; k.Bone[i * 4 + j] = s.Bones[b[j]]; k.Weight[i * 4 + j] = f[j]; }
                    a[i] = P(p); o[i] = P(n);
                }
                DropHelpers(names, up, k); posed.Add(new KeyValuePair<P3[], P3[]>(a, o)); skins.Add(k);
            }
            var arm = names.Select(n => n.Contains("_hand") || n.Contains("elbow") || n.Contains("lowerarm") || n.EndsWith("_shoulder") || n.Contains("shoulder_twist")).ToArray();
            Func<int, int, bool> body = (s, i) => s == 0 || posed[s].Key[i].Y < 1.60f, ribs = (s, i) => s == 1 && posed[s].Key[i].Y < 1.60f && Enumerable.Range(i * 4, 4).Sum(j => arm[skins[1].Bone[j]] ? skins[1].Weight[j] : 0) < 0.15f;
            SkinSource hand = Join(posed, skins, (s, i) => s == 0), whole = Join(posed, skins, body), chest = Join(posed, skins, ribs);
            for (var p = 0; p < at.Length; p++)
            {
                var name = called[p]; P3[] a = at[p].Select(v => P(to[p].MultiplyPoint3x4(v))).ToArray(), o = outward[p].Select(v => P(to[p].MultiplyVector(v))).ToArray();
                if (name.Contains("Helmet")) { into[p] = new Skin(a.Length); var head = Array.IndexOf(names, "rig_head"); for (var i = 0; i < a.Length; i++) { into[p].Bone[i * 4] = head; into[p].Weight[i * 4] = 1; } continue; }
                const float Armpit = 1.27f; Func<int, SkinSource> from; float stiff = 0; var smooth = 1;
                if (name.Contains("Gloves")) from = i => hand;
                else if (name.Contains("Chestplate")) { from = i => chest; stiff = 9; }
                else if (name.Contains("Accesories")) { var reach = SkinFit.PieceReach(a, tri[p], 9); from = i => reach[i] > 0.35f && a[i].Y > 1.2f ? whole : chest; stiff = 0.45f; smooth = 3; }
                else { var side = SkinFit.PieceReach(a, tri[p], Armpit); from = i => a[i].Y >= Armpit ? whole : side[i] > 0.35f ? hand : chest; smooth = 10; }
                into[p] = SkinFit.Make(a, o, tri[p], from, names.Length, stiff, smooth);
            }
        }

        static SkinSource Join(List<KeyValuePair<P3[], P3[]>> posed, List<Skin> skins, Func<int, int, bool> keep)
        {
            var at = new List<P3>(); var o = new List<P3>(); var bone = new List<int>(); var weight = new List<float>();
            for (var s = 0; s < posed.Count; s++) for (var i = 0; i < posed[s].Key.Length; i++) { if (!keep(s, i)) continue; at.Add(posed[s].Key[i]); o.Add(posed[s].Value[i]); for (var k = 0; k < 4; k++) { bone.Add(skins[s].Bone[i * 4 + k]); weight.Add(skins[s].Weight[i * 4 + k]); } }
            return new SkinSource(at.ToArray(), o.ToArray(), new Skin(at.Count) { Bone = bone.ToArray(), Weight = weight.ToArray() });
        }

        static void DropHelpers(string[] names, int[] up, Skin skin)
        {
            var to = new int[names.Length]; for (var i = 0; i < names.Length; i++) { to[i] = -1; if (names[i].EndsWith("_elbow_stretchtracker")) to[i] = Array.IndexOf(names, names[i].Replace("_elbow_stretchtracker", "_elbow")); if (names[i].EndsWith("_collar_shoulder_track")) to[i] = Array.IndexOf(names, names[i].Replace("_collar_shoulder_track", "_shoulder")); }
            for (var i = 0; i < skin.Bone.Length; i += 4)
            {
                var sum = new Dictionary<int, float>(6); Action<int, float> add = (b, w) => { float v; sum.TryGetValue(b, out v); sum[b] = v + w; };
                for (var k = 0; k < 4; k++) { var w = skin.Weight[i + k]; if (w == 0) continue; var b = skin.Bone[i + k]; if (to[b] >= 0) { add(to[b], w / 2); add(up[to[b]], w / 2); } else if (names[b].EndsWith("_base")) add(up[b], w); else add(b, w); }
                var best = sum.OrderByDescending(p => p.Value).Take(4).ToArray(); var total = best.Sum(p => p.Value);
                for (var k = 0; k < 4; k++) { skin.Bone[i + k] = k < best.Length ? best[k].Key : 0; skin.Weight[i + k] = k < best.Length ? best[k].Value / total : 0; }
            }
        }
    }

    // One player's body.
    public sealed class Body
    {
        public readonly BodyKit Kit; public readonly GameObject Root; public readonly Transform[] Bones; public readonly SkinnedMeshRenderer[] Skins; public readonly List<MeshRenderer> Hangers = new List<MeshRenderer>(); public readonly Animator Animator;
        readonly Dictionary<string, Quaternion> mFrom = new Dictionary<string, Quaternion>(), mTo = new Dictionary<string, Quaternion>();

        public Body(BodyKit kit, Vector3 eyes, Quaternion turn)
        {
            Kit = kit; Root = new GameObject("ShipCoop body"); Bones = new Transform[kit.Names.Length];
            for (var i = 0; i < Bones.Length; i++) { Bones[i] = new GameObject(kit.Names[i]).transform; Bones[i].SetParent(kit.Up[i] < 0 ? Root.transform : Bones[kit.Up[i]], false); Bones[i].localPosition = kit.Place[i]; Bones[i].localRotation = kit.Turn[i]; }
            var whole = new Quaternion[Bones.Length]; for (var i = 0; i < Bones.Length; i++) { whole[i] = Bones[i].rotation; mTo[kit.Names[i]] = whole[i]; mFrom[kit.Names[i]] = kit.Up[i] < 0 ? Quaternion.identity : Quaternion.Inverse(whole[kit.Up[i]]); }
            Skins = kit.Parts.Select(p =>
            {
                var part = new GameObject(p.Name); part.transform.SetParent(Root.transform, false); var r = part.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh = p.Mesh; r.bones = Bones; r.rootBone = this["rig_pelvis"]; r.sharedMaterials = p.Materials; r.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.6f); r.quality = SkinQuality.Bone4; return r;
            }).ToArray();
            foreach (var h in kit.Hung) { var part = new GameObject(h.Name); part.transform.SetParent(Bones[h.Bone], false); part.transform.localPosition = h.Place.GetColumn(3); part.transform.localRotation = h.Place.rotation; part.transform.localScale = h.Place.lossyScale; part.AddComponent<MeshFilter>().sharedMesh = h.Mesh; var r = part.AddComponent<MeshRenderer>(); r.sharedMaterials = h.Materials; Hangers.Add(r); }
            Animator = Root.AddComponent<Animator>(); Animator.avatar = kit.Human; Animator.applyRootMotion = false; Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; Animator.enabled = false;
            Root.transform.SetPositionAndRotation(eyes + turn * kit.Feet, turn);
        }

        public Transform this[string name] { get { return Bones[Kit.Bone(name)]; } }
        public void Stand() { for (var i = 0; i < Bones.Length; i++) { var m = Root.transform.localToWorldMatrix * Kit.Rest[i]; Bones[i].SetPositionAndRotation(m.GetColumn(3), m.rotation); } }

        // Our own clip: only the bones it has, over whatever pose is there. much: how strongly.
        public void Play(Clip clip, float seconds, float much)
        {
            var turns = new Q4[clip.Bones.Length]; P3 move; clip.At(seconds, turns, out move);
            for (var i = 0; i < turns.Length; i++) { var t = this[clip.Bones[i]]; var q = mFrom[clip.Bones[i]] * new Quaternion(turns[i].X, turns[i].Y, turns[i].Z, turns[i].W) * mTo[clip.Bones[i]]; t.localRotation = much >= 1 ? q : Quaternion.Slerp(t.localRotation, q, much); var home = Kit.Place[Kit.Bone(clip.Bones[i])]; if (clip.Bones[i] != "rig_pelvis") t.localPosition = much >= 1 ? home : Vector3.Lerp(t.localPosition, home, much); }   // standing has the fingers up to 9 mm elsewhere
            var pelvis = this["rig_pelvis"]; var up = Kit.Up[Kit.Bone("rig_pelvis")]; pelvis.localPosition = Vector3.Lerp(pelvis.localPosition, Kit.Place[Kit.Bone("rig_pelvis")] + Quaternion.Inverse(Bones[up].rotation) * Root.transform.rotation * new Vector3(move.X, move.Y, move.Z), much);
            Twist();
        }

        // The skin along a forearm follows half of the hand's roll, or the wrist would wring like a sweet wrapper.
        public void Twist()
        {
            foreach (var side in new[] { "right", "left" })
            {
                Transform hand = this["rig_" + side + "_hand"], half = this["rig_" + side + "_lowerarm_twist"]; var h = Kit.Bone(hand.name); var a = Kit.Place[h].normalized;
                var d = hand.localRotation * Quaternion.Inverse(Kit.Turn[h]); var along = a * Vector3.Dot(new Vector3(d.x, d.y, d.z), a); var l = Mathf.Sqrt(along.sqrMagnitude + d.w * d.w); if (l < 0.0001f) continue;
                half.localRotation = Quaternion.Slerp(Quaternion.identity, new Quaternion(along.x / l, along.y / l, along.z / l, d.w / l), 0.5f) * Kit.Turn[Kit.Bone(half.name)];
            }
        }

        // Two bones and a goal: an arm to a grip, a leg to a wall. bend: which way the elbow or knee points. Returns how far off the end is.
        public float Reach(string first, string second, string end, Vector3 goal, Vector3 bend)
        {
            Transform a = this[first], b = this[second], c = this[end]; float ab = Vector3.Distance(a.position, b.position), bc = Vector3.Distance(b.position, c.position); var to = goal - a.position; var d = Mathf.Clamp(to.magnitude, Mathf.Abs(ab - bc) + 0.01f, (ab + bc) * 0.998f);
            var cos = Mathf.Clamp((ab * ab + d * d - bc * bc) / (2 * ab * d), -1, 1); var line = to.normalized; var side = Vector3.ProjectOnPlane(bend, line).normalized; var knee = a.position + line * (ab * cos) + side * (ab * Mathf.Sqrt(1 - cos * cos));
            a.rotation = Quaternion.FromToRotation(b.position - a.position, knee - a.position) * a.rotation; b.rotation = Quaternion.FromToRotation(c.position - b.position, a.position + line * d - b.position) * b.rotation;
            return Vector3.Distance(c.position, goal);
        }

        // The head turns up to what a neck and collar allow, shared over neck and head.
        public void Look(Vector3 at, float most)
        {
            var from = Root.transform.forward; var to = Vector3.RotateTowards(from, (at - this["rig_head"].position).normalized, most * Mathf.Deg2Rad, 0); var turn = Quaternion.FromToRotation(from, to);
            foreach (var n in new[] { "rig_neck1", "rig_neck2", "rig_head" }) this[n].rotation = Quaternion.Slerp(Quaternion.identity, turn, 1f / 3) * this[n].rotation;
        }

        // ---- Limp

        public readonly List<Rigidbody> Limbs = new List<Rigidbody>(); public readonly List<ConfigurableJoint> Joints = new List<ConfigurableJoint>(); public readonly List<Collider> Hulls = new List<Collider>();
        public const int Layer = 20;   // the game's "salvaged" layer: hands and grapple take hold of it, cutter and stinger pass through

        Rigidbody Limb(string bone, float mass) { var b = this[bone].gameObject.AddComponent<Rigidbody>(); b.useGravity = false; b.mass = mass; b.drag = 0.02f; b.angularDrag = 0.08f; b.solverIterations = 14; b.solverVelocityIterations = 4; b.interpolation = RigidbodyInterpolation.Interpolate; b.maxDepenetrationVelocity = 1.5f; b.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; Limbs.Add(b); return b; }
        void Hull(string bone, Vector3 from, Vector3 to, float radius)
        {
            var hull = new GameObject("hull") { layer = Layer }; hull.transform.SetParent(this[bone], false); hull.transform.SetPositionAndRotation((from + to) / 2, Quaternion.FromToRotation(Vector3.up, to - from));
            var c = hull.AddComponent<CapsuleCollider>(); c.radius = radius; c.height = Vector3.Distance(from, to) + radius * 2; c.material = sSkin; Hulls.Add(c);
        }
        static readonly PhysicMaterial sSkin = new PhysicMaterial("ShipCoop suit") { dynamicFriction = 0.5f, staticFriction = 0.6f, bounciness = 0.05f };

        public static bool Other = true;   // whether Unity counts the turn of the other body, so low and high swap: the probe measures it
        void Joint(string bone, string on, Vector3 axis, float low, float high, float swing, float twist, float stiff)
        {
            var body = this[bone].GetComponent<Rigidbody>(); var j = body.gameObject.AddComponent<ConfigurableJoint>(); j.connectedBody = this[on].GetComponent<Rigidbody>(); j.anchor = Vector3.zero;
            j.axis = body.transform.InverseTransformDirection(Root.transform.TransformDirection(axis)); j.secondaryAxis = body.transform.InverseTransformDirection(Root.transform.TransformDirection(Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.5f ? Vector3.forward : Vector3.up)));
            j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked; j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Limited;
            j.lowAngularXLimit = new SoftJointLimit { limit = Other ? -high : low }; j.highAngularXLimit = new SoftJointLimit { limit = Other ? -low : high }; j.angularYLimit = new SoftJointLimit { limit = twist }; j.angularZLimit = new SoftJointLimit { limit = swing };
            j.angularXLimitSpring = j.angularYZLimitSpring = new SoftJointLimitSpring { spring = 0, damper = 0 };
            j.rotationDriveMode = RotationDriveMode.Slerp; j.slerpDrive = new JointDrive { positionSpring = stiff, positionDamper = stiff * 0.45f, maximumForce = 400 };
            j.projectionMode = JointProjectionMode.PositionAndRotation; j.projectionDistance = 0.02f; j.projectionAngle = 5; j.enablePreprocessing = false; Joints.Add(j);
        }

        // Always built standing, so limits count from there; the pose the body has at the time is put back after.
        public void GoLimp(float stiff)
        {
            Animator.enabled = false; var pose = Bones.Select(b => b.localRotation).ToArray(); var hip = this["rig_pelvis"].localPosition; Stand();
            Limb("rig_pelvis", 16); Limb("rig_spine2", 30); Limb("rig_head", 8); foreach (var s in new[] { "right_", "left_" }) { Limb("rig_" + s + "shoulder", 4); Limb("rig_" + s + "elbow", 4); Limb("rig_" + s + "hip", 12); Limb("rig_" + s + "knee", 9); }
            Func<string, Vector3> at = n => this[n].position; Func<float, float, float, Vector3> v = (x, y, z) => Root.transform.TransformVector(new Vector3(x, y, z));
            Hull("rig_pelvis", at("rig_pelvis") + v(-0.09f, 0.02f, 0), at("rig_pelvis") + v(0.09f, 0.02f, 0), 0.15f); Hull("rig_spine2", at("rig_spine2") + v(-0.06f, 0.05f, 0.03f), at("rig_spine2") + v(0.06f, 0.05f, 0.03f), 0.2f); Hull("rig_spine2", at("rig_spine2") + v(0, -0.1f, -0.2f), at("rig_spine2") + v(0, 0.2f, -0.2f), 0.13f);
            Hull("rig_head", at("rig_head") + v(0, 0.03f, 0.03f), at("rig_head") + v(0, 0.08f, 0.03f), 0.17f);
            foreach (var s in new[] { "right_", "left_" })
            {
                Hull("rig_" + s + "shoulder", Vector3.Lerp(at("rig_" + s + "shoulder"), at("rig_" + s + "elbow"), 0.25f), at("rig_" + s + "elbow"), 0.075f); Hull("rig_" + s + "elbow", Vector3.Lerp(at("rig_" + s + "elbow"), at("rig_" + s + "hand"), 0.3f), at("rig_" + s + "hand") + (at("rig_" + s + "hand") - at("rig_" + s + "elbow")) * 0.5f, 0.055f);
                Hull("rig_" + s + "hip", Vector3.Lerp(at("rig_" + s + "hip"), at("rig_" + s + "knee"), 0.3f), at("rig_" + s + "knee"), 0.1f); Hull("rig_" + s + "knee", Vector3.Lerp(at("rig_" + s + "knee"), at("rig_" + s + "foot"), 0.15f), at("rig_" + s + "foot"), 0.095f); Hull("rig_" + s + "knee", at("rig_" + s + "foot") + v(0, -0.04f, -0.02f), at("rig_" + s + "toe") + v(0, 0.02f, 0.05f), 0.06f);
            }
            var side = Vector3.right;   // turning about it by a positive angle tips up towards forward
            Joint("rig_spine2", "rig_pelvis", side, -15, 45, 20, 25, stiff * 1.6f); Joint("rig_head", "rig_spine2", side, -25, 30, 20, 45, stiff * 0.6f);
            foreach (var s in new[] { "right_", "left_" })
            {
                Joint("rig_" + s + "shoulder", "rig_spine2", side, -140, 40, 80, 45, stiff * 0.7f); Joint("rig_" + s + "elbow", "rig_" + s + "shoulder", side, -120, 5, 5, 40, stiff * 0.5f);
                Joint("rig_" + s + "hip", "rig_pelvis", side, -95, 20, 30, 20, stiff); Joint("rig_" + s + "knee", "rig_" + s + "hip", side, -5, 110, 5, 10, stiff * 0.7f);
            }
            foreach (var a in Hulls) foreach (var b in Hulls) if (a != b && (Near(a, b) || Vector3.Distance(a.bounds.center, b.bounds.center) < 0.2f)) Physics.IgnoreCollision(a, b);
            for (var i = 0; i < Bones.Length; i++) Bones[i].localRotation = pose[i]; this["rig_pelvis"].localPosition = hip;
        }
        static bool Near(Collider a, Collider b) { Rigidbody x = a.attachedRigidbody, y = b.attachedRigidbody; return x == y || Joined(x, y) || Joined(y, x); }
        static bool Joined(Rigidbody a, Rigidbody b) { var j = a.GetComponent<ConfigurableJoint>(); return j != null && j.connectedBody == b; }

        public float Energy() { return Limbs.Sum(b => b.mass * b.velocity.sqrMagnitude / 2); }
        public float Apart() { return Joints.Max(j => Vector3.Distance(j.transform.TransformPoint(j.anchor), j.connectedBody.transform.TransformPoint(j.connectedAnchor))); }

        // The points of the whole body as it is now, in Root's own space, in the order of the kit's arrays.
        readonly List<Mesh> mScratch = new List<Mesh>();
        public void Posed(out Vector3[] at, out Vector3[] outward)
        {
            at = new Vector3[Kit.At.Length]; outward = new Vector3[at.Length]; var n = 0; var points = new List<Vector3>();
            for (var i = 0; i < Skins.Length; i++)
            {
                if (mScratch.Count <= i) mScratch.Add(new Mesh()); Skins[i].BakeMesh(mScratch[i]); mScratch[i].GetVertices(points); points.CopyTo(at, n); mScratch[i].GetNormals(points); points.CopyTo(outward, n); n += points.Count;
            }
            for (var i = Kit.Stiff; i < at.Length; i++) { var b = Kit.Weights[i].boneIndex0; if (i == Kit.Stiff || b != mLast) { mLast = b; mTo2 = Root.transform.worldToLocalMatrix * Bones[b].localToWorldMatrix * Kit.Rest[b].inverse; } at[i] = mTo2.MultiplyPoint3x4(Kit.At[i]); outward[i] = mTo2.MultiplyVector(Kit.Out[i]); }
        }
        int mLast; Matrix4x4 mTo2;
        public Mesh Baked() { Vector3[] at, o; Posed(out at, out o); return new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = at, normals = o, triangles = Kit.Tri }; }
        public void Clear() { foreach (var m in mScratch) UnityEngine.Object.Destroy(m); mScratch.Clear(); }

        // A cut shape that still follows the bones. own: the bones this piece keeps (null: all), stump: the bone that takes over where the skin followed only lost ones.
        // The slow part is plain numbers, so it can run on any thread.
        public sealed class Wound { public Vector3[] At, Out; public Vector2[] Uv; public BoneWeight[] Weights; public Half Half; }
        public static Wound Dress(BodyKit kit, Half h, Vector3[] outward, bool[] own, int stump)
        {
            var n = h.At.Count; var c = h.CapAt.Count; var w = new Wound { At = new Vector3[n + c], Out = new Vector3[n + c], Uv = new Vector2[n + c], Weights = new BoneWeight[n + c], Half = h }; var fresh = new List<int>(); var sum = new float[kit.Names.Length];
            for (var i = 0; i < n; i++)
            {
                int a = h.From[i], b = h.To[i]; var t = h.Part[i]; w.At[i] = new Vector3(h.At[i].X, h.At[i].Y, h.At[i].Z); w.Out[i] = Vector3.Lerp(outward[a], outward[b], t); w.Uv[i] = Vector2.Lerp(kit.Uv[a], kit.Uv[b], t);
                if (a != b) fresh.Add(i); w.Weights[i] = a == b && own == null ? kit.Weights[a] : Mix(kit.Weights[a], kit.Weights[b], a == b ? 0 : t, own, stump, sum);
            }
            for (var i = 0; i < c; i++)
            {
                var p = h.CapAt[i]; w.At[n + i] = new Vector3(p.X, p.Y, p.Z); w.Uv[n + i] = new Vector2(p.X + p.Y, p.Z + p.Y) * 5; var best = -1; var least = float.MaxValue;
                foreach (var f in fresh) { var d = (w.At[f] - w.At[n + i]).sqrMagnitude; if (d < least) { least = d; best = f; } } w.Weights[n + i] = best < 0 ? new BoneWeight { boneIndex0 = stump, weight0 = 1 } : w.Weights[best];
            }
            for (var i = 0; i < h.Cap.Count; i += 3) { int x = n + h.Cap[i], y = n + h.Cap[i + 1], z = n + h.Cap[i + 2]; var f = Vector3.Cross(w.At[y] - w.At[x], w.At[z] - w.At[x]); w.Out[x] += f; w.Out[y] += f; w.Out[z] += f; }
            for (var i = n; i < n + c; i++) w.Out[i].Normalize();
            return w;
        }
        static BoneWeight Mix(BoneWeight a, BoneWeight b, float t, bool[] own, int stump, float[] sum)
        {
            var bones = new[] { a.boneIndex0, a.boneIndex1, a.boneIndex2, a.boneIndex3, b.boneIndex0, b.boneIndex1, b.boneIndex2, b.boneIndex3 }; var parts = new[] { a.weight0 * (1 - t), a.weight1 * (1 - t), a.weight2 * (1 - t), a.weight3 * (1 - t), b.weight0 * t, b.weight1 * t, b.weight2 * t, b.weight3 * t };
            for (var i = 0; i < 8; i++) if (own == null || own[bones[i]]) sum[bones[i]] += parts[i];
            var r = new BoneWeight(); var total = 0f;
            for (var k = 0; k < 4; k++)
            {
                var best = -1; for (var i = 0; i < 8; i++) if (sum[bones[i]] > 0 && (best < 0 || sum[bones[i]] > sum[best])) best = bones[i]; if (best < 0) break; var v = sum[best]; sum[best] = 0; total += v;
                if (k == 0) { r.boneIndex0 = best; r.weight0 = v; } else if (k == 1) { r.boneIndex1 = best; r.weight1 = v; } else if (k == 2) { r.boneIndex2 = best; r.weight2 = v; } else { r.boneIndex3 = best; r.weight3 = v; }
            }
            for (var i = 0; i < 8; i++) sum[bones[i]] = 0;
            if (total < 0.0001f) return new BoneWeight { boneIndex0 = stump, weight0 = 1 };
            r.weight0 /= total; r.weight1 /= total; r.weight2 /= total; r.weight3 /= total; return r;
        }
        public static Mesh Build(BodyKit kit, Wound w)
        {
            var h = w.Half; var n = h.At.Count; var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = w.At, normals = w.Out, uv = w.Uv, subMeshCount = h.Starts.Count + 1 };
            for (var s = 0; s < h.Starts.Count; s++) { var first = h.Starts[s]; var last = s + 1 < h.Starts.Count ? h.Starts[s + 1] : h.Skin.Count; mesh.SetTriangles(h.Skin.GetRange(first, last - first), s); }
            mesh.SetTriangles(h.Cap.Select(i => i + n).ToList(), h.Starts.Count); mesh.RecalculateTangents(); mesh.boneWeights = w.Weights; return mesh;
        }
        // resting: the cut was made on the body at rest. Otherwise on the body as it is now, and that pose becomes the one the skin counts from.
        public SkinnedMeshRenderer Wear(Mesh mesh, Material flesh, bool resting)
        {
            mesh.bindposes = Bones.Select((b, i) => resting ? Kit.Rest[i].inverse : b.worldToLocalMatrix * Root.transform.localToWorldMatrix).ToArray();
            var part = new GameObject("wounded"); part.transform.SetParent(Root.transform, false); var r = part.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh = mesh; r.bones = Bones; r.rootBone = this["rig_pelvis"]; r.localBounds = new Bounds(Vector3.zero, Vector3.one * 5); r.sharedMaterials = Kit.Paints.Concat(new[] { flesh }).ToArray(); r.quality = SkinQuality.Bone4; return r;
        }
        // ---- The own body, seen from its own eyes. The game's arms stay, so no sleeves; no helmet and no pack. A piece of the suit that comes nearer to the eyes than clear goes as a whole, so no edge is cut open; only the suit itself, one piece from collar to boots, is cut by distance.
        public static Mesh OwnView(BodyKit kit, float clear, string without)
        {
            var arm = kit.Names.Select(n => n.Contains("_hand") || n.Contains("elbow") || n.Contains("lowerarm") || n.EndsWith("_shoulder") || n.Contains("shoulder_twist")).ToArray(); var head = kit.Bone("rig_head"); var eyes = -kit.Feet; var seen = new bool[kit.At.Length];
            for (var i = 0; i < kit.Stiff; i++) { var w = kit.Weights[i]; var lost = (arm[w.boneIndex0] || w.boneIndex0 == head ? w.weight0 : 0) + (arm[w.boneIndex1] || w.boneIndex1 == head ? w.weight1 : 0) + (arm[w.boneIndex2] || w.boneIndex2 == head ? w.weight2 : 0) + (arm[w.boneIndex3] || w.boneIndex3 == head ? w.weight3 : 0); seen[i] = lost < 0.5f; }
            // The pieces: points joined by triangles, or lying in the same place.
            var piece = Enumerable.Range(0, kit.At.Length).ToArray(); Func<int, int> top = i => { while (piece[i] != i) i = piece[i] = piece[piece[i]]; return i; }; var place = new Dictionary<Vector3, int>();
            for (var i = 0; i < kit.Stiff; i++) { int same; if (place.TryGetValue(kit.At[i], out same)) piece[top(i)] = top(same); else place[kit.At[i]] = i; }
            for (var t = 0; t < kit.Tri.Length; t += 3) if (kit.Tri[t] < kit.Stiff) { piece[top(kit.Tri[t + 1])] = top(kit.Tri[t]); piece[top(kit.Tri[t + 2])] = top(kit.Tri[t]); }
            var size = new int[piece.Length]; var near = new bool[piece.Length]; for (var i = 0; i < kit.Stiff; i++) { size[top(i)]++; if ((kit.At[i] - eyes).magnitude < clear) near[top(i)] = true; }
            for (var i = 0; i < kit.Stiff; i++) if (size[top(i)] > 4000 ? (kit.At[i] - eyes).magnitude < clear : near[top(i)]) seen[i] = false;
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = kit.At, normals = kit.Out, uv = kit.Uv, subMeshCount = kit.Starts.Length };
            for (var s = 0; s < kit.Starts.Length; s++) { var tri = new List<int>(); var end = s + 1 < kit.Starts.Length ? kit.Starts[s + 1] : kit.Tri.Length; if (without == null || !kit.Of[s].Contains(without)) for (var t = kit.Starts[s]; t < end; t += 3) if (seen[kit.Tri[t]] && seen[kit.Tri[t + 1]] && seen[kit.Tri[t + 2]]) { tri.Add(kit.Tri[t]); tri.Add(kit.Tri[t + 1]); tri.Add(kit.Tri[t + 2]); } mesh.SetTriangles(tri, s); }
            mesh.RecalculateTangents(); mesh.boneWeights = kit.Weights; return mesh;
        }

        // Puts the body behind the view: the view looks down degrees further down than the hips. The spine takes part of that, the neck the rest, and the eyes stay where they are.
        // back: how far the shown body stands behind its true place, so less of it is right under the eyes.
        public void Trail(Transform eyes, float down, float spine, float back)
        {
            Root.transform.rotation = eyes.rotation * Quaternion.Euler(-down, 0, 0); Stand(); var side = Root.transform.right; var bend = down * spine; foreach (var n in new[] { "rig_spine1", "rig_spine2", "rig_spine3" }) this[n].rotation = Quaternion.AngleAxis(bend / 3, side) * this[n].rotation;
            foreach (var r in new[] { "right_", "left_" }) { this["rig_" + r + "hip"].rotation = Quaternion.AngleAxis(r == "right_" ? -40 : -32, side) * this["rig_" + r + "hip"].rotation; this["rig_" + r + "knee"].rotation = Quaternion.AngleAxis(r == "right_" ? 55 : 45, side) * this["rig_" + r + "knee"].rotation; }
            var neck = (Vector3)Kit.Rest[Kit.Bone("rig_neck1")].GetColumn(3); var sight = this["rig_neck1"].position + eyes.rotation * (-Kit.Feet - neck); Root.transform.position += eyes.position - sight - Root.transform.forward * back;
        }

        public void Hide() { foreach (var s in Skins) s.enabled = false; foreach (var h in Hangers) h.enabled = false; }

        // Which bones go with a limb that is still joined to it once the cut joint is gone.
        public bool[] With(Rigidbody start, ConfigurableJoint cut)
        {
            var side = new HashSet<Rigidbody> { start }; bool more = true;
            while (more) { more = false; foreach (var j in Joints) { if (j == null || j == cut) continue; var b = j.GetComponent<Rigidbody>(); if (side.Contains(b) != side.Contains(j.connectedBody)) { side.Add(b); side.Add(j.connectedBody); more = true; } } }
            return Bones.Select(b => { var t = b; while (t != null && t.GetComponent<Rigidbody>() == null) t = t.parent; return side.Contains(t == null ? this["rig_pelvis"].GetComponent<Rigidbody>() : t.GetComponent<Rigidbody>()); }).ToArray();
        }
    }
}
