// Prepares the suit that bends, once for each start of the game: the game's own skeleton under the Hab suit, with weights worked out on this PC.
// Nothing of the game's is stored or sent. If any of it fails, Failed says so, and players keep today's stiff suit.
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
    public sealed class BodyKit
    {
        // The game's own full body: crude to look at, but with bones and weights. The pack is the one Wardrobe puts on.
        public static string ModelKey = "Assets/Content/Art/Props/Constructed/Character/Models/unit_player.fbx";
        const string PackKey = "Assets/Content/Prefabs/Player/PRF_Character_ThrusterPack_Cine.prefab";
        const float Slow = 60;   // seconds

        public bool Ready { get; private set; }
        public bool Failed { get; private set; }

        public Skeleton Body { get; private set; }
        public Matrix4x4[] Binds { get; private set; }           // how the bones stand in the resting suit
        public Q4[] GameTurned { get; private set; }             // how the game's own bones stand in the T-pose, where ours have the body's axes: for its arms (OwnArms)
        public Vector3 SuitPlace { get; private set; }           // where the suit's own space begins, seen from the ground between the feet. Tools and nozzles are placed in it
        public P3 EyesInSuit { get; private set; }               // where they are in the resting suit
        public BodyLook Look { get; private set; }               // the suit without a wound, for everyone
        public Girth Girth { get; private set; }                 // how far out that goes: for a hand that lies on it. Null when that couldn't be worked out
        public Material[] Materials { get; private set; }

        readonly Journal mLog;
        Steps mSteps;
        BodyLook mMaking;
        readonly List<string> mLeft = new List<string>();        // what the suit's meshes have that ours don't

        readonly IBodyMove mFlinch, mStomach;   // the poses of somebody who has been hit and the whole move for the belly, to try once where a hand goes then

        public BodyKit(Journal log, IBodyMove flinch = null, IBodyMove stomach = null) { mLog = log; mFlinch = flinch; mStomach = stomach; }

        // suit: what Wardrobe has loaded. Call it in every frame until Ready or Failed.
        public void Update(GameObject suit)
        {
            if (Ready || Failed || suit == null) return;
            if (mSteps == null) mSteps = new Steps(Work(suit));
            try { if (!mSteps.Run()) { Ready = true; mSteps = null; } }
            catch (Exception e)
            {
                Failed = true;
                mLog.LogWarning("Couldn't give the suits bones, so they stay stiff: " + e);
                if (mMaking != null) foreach (var p in mMaking.Whole.Concat(mMaking.Seen).Concat(mMaking.Cast)) p.Destroy();
                mMaking = null; Look = null; mSteps = null;   // it still has all that was read
            }
        }

        // What is read on the game's own thread, to be worked on elsewhere.
        sealed class Raw { public string Name; public SuitPart Kind; public Vector3[] At, Out; public Vector4[] Side; public Vector2[] Uv; public int[][] Tri; public int[] Materials; public Matrix4x4 To; public bool Mirrored; }
        sealed class RawBody { public bool Arms; public Vector3[] At, Out; public BoneWeight[] Weights; public int[] Bones; }

        IEnumerator Work(GameObject suit)
        {
            var start = Time.realtimeSinceStartup;
            var model = Addressables.LoadAssetAsync<GameObject>(ModelKey); var pack = Addressables.LoadAssetAsync<GameObject>(PackKey);
            for (var told = false; !model.IsDone || !pack.IsDone; )
            {
                if (!told && Time.realtimeSinceStartup - start > Slow) { told = true; mLog.LogWarning("The game's body still hasn't loaded after " + Slow.ToString("F0") + " s. The suits stay stiff until it has"); }
                yield return null;
            }
            if (model.Status != AsyncOperationStatus.Succeeded || model.Result == null) throw new InvalidOperationException("the game's body didn't load");
            if (pack.Status != AsyncOperationStatus.Succeeded || pack.Result == null) throw new InvalidOperationException("the thruster pack didn't load");
            SuitPlace = suit.transform.localPosition;

            // The game's body: its bones, and its two meshes.
            var all = model.Result.GetComponentsInChildren<Transform>(true).Where(t => t.GetComponent<Renderer>() == null && t != model.Result.transform).ToArray();
            var names = all.Select(t => t.name).ToArray(); var up = all.Select(t => Array.IndexOf(all, t.parent)).ToArray();
            var move = Read(all, names, up, model.Result);
            yield return null;
            var bodies = new List<RawBody>();
            foreach (var r in model.Result.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.sharedMesh == null || !r.sharedMesh.isReadable) throw new InvalidOperationException("the game's body can't be read: " + r.name);
                bodies.Add(new RawBody { Arms = r.name.IndexOf("arms", StringComparison.OrdinalIgnoreCase) >= 0, At = r.sharedMesh.vertices, Out = r.sharedMesh.normals, Weights = r.sharedMesh.boneWeights, Bones = r.bones.Select(b => Array.IndexOf(all, b)).ToArray() });
                yield return null;
            }
            if (bodies.Count(b => b.Arms) != 1 || bodies.Count < 2) throw new InvalidOperationException("the game's body has other parts than expected: " + bodies.Count);

            // The suit and its pack.
            var materials = new List<Material>(); var raw = new List<Raw>();
            foreach (var r in suit.GetComponentsInChildren<MeshRenderer>(true))
                if (r.enabled && r.name.IndexOf("Backpack", StringComparison.Ordinal) < 0 && Read(r, SuitFit.Kind(r.name), r.transform.localToWorldMatrix, materials, raw)) yield return null;
            var hang = Matrix4x4.Translate(SuitPlace + Wardrobe.PackPlace) * pack.Result.transform.worldToLocalMatrix;
            foreach (var r in pack.Result.GetComponentsInChildren<MeshRenderer>(true))
                if (r.enabled && Read(r, SuitPart.Pack, hang * r.transform.localToWorldMatrix, materials, raw)) yield return null;
            Materials = materials.ToArray();

            var map = SuitFit.Map(names, up); BodyShape shape = null; ReadyMesh[] others = null, own = null, shadow = null; Exception wrong = null; var clock = new System.Diagnostics.Stopwatch();
            yield return BodyMeshes.Aside("fitting the suit", () =>
            {
                clock.Start();
                var game = bodies.Select(b => Stand(b, move, map)).ToArray();
                var parts = raw.Select(Plain).ToArray();
                SuitFit.Weigh(parts, game, Body);
                shape = BodyShape.Join(parts);
                SuitFit.Tuck(shape);
                others = BodyMeshes.Ready(shape.Whole());
                OwnView.Take(shape, EyesInSuit, out var seen, out var cast);
                if (seen.Count == 0) throw new InvalidOperationException("nothing of the suit is left for the own body");
                own = BodyMeshes.Ready(seen); shadow = BodyMeshes.Ready(cast);
                try { var girth = new Girth(Body, shape); Clasp.Prepare(girth, Body); if (mFlinch != null) WoundHold.Prepare(girth, Body, mFlinch, mStomach); Girth = girth; } catch (Exception e) { wrong = e; }
                clock.Stop();
            });
            if (wrong != null) mLog.LogWarning("Nobody knows how far out the suit goes, so a hand that holds a player doesn't lie flat on them, and none goes to a hole: " + wrong);
            mMaking = new BodyLook { Shape = shape, Is = new BodyPiece(Body) }; mMaking.Cut = mMaking.Is;
            yield return BodyMeshes.Make(others, Binds, mMaking.Whole);
            yield return BodyMeshes.Make(own, Binds, mMaking.Seen);
            yield return BodyMeshes.Make(shadow, Binds, mMaking.Cast);
            Look = mMaking; Look.Use();   // the kit itself, so it stays when nobody wears it
            mLog.LogInfo("The suits can bend: ready in " + (Time.realtimeSinceStartup - start).ToString("F1") + " s, of which " + clock.ElapsedMilliseconds + " ms on a second thread; " + shape.At.Length + " points, " +
                Look.Whole.Count + " meshes for others, " + (Look.Seen.Count + Look.Cast.Count) + " for the own body, " + Missing(shape) + "% of the cloth lies under pads" + (mLeft.Count == 0 ? "" : ". Left out of the meshes: " + string.Join(", ", mLeft)));
        }

        static int Missing(BodyShape s)
        {
            int all = 0, hidden = 0;
            foreach (var p in s.Parts) if (p.Kind == SuitPart.Cloth) for (var t = p.First; t < p.First + p.Count; t += 3) { all++; if (s.Hidden(t, null)) hidden++; }
            return all == 0 ? 0 : hidden * 100 / all;
        }

        bool Read(MeshRenderer r, SuitPart kind, Matrix4x4 to, List<Material> materials, List<Raw> into)
        {
            var filter = r.GetComponent<MeshFilter>(); var mesh = filter == null ? null : filter.sharedMesh; if (mesh == null) return false;
            if (!mesh.isReadable) throw new InvalidOperationException("a part of the suit can't be read: " + r.name);
            var own = new int[mesh.subMeshCount]; var tri = new int[own.Length][];
            for (var k = 0; k < own.Length; k++)
            {
                var m = r.sharedMaterials.Length == 0 ? null : r.sharedMaterials[Mathf.Min(k, r.sharedMaterials.Length - 1)];
                own[k] = materials.IndexOf(m); if (own[k] < 0) { own[k] = materials.Count; materials.Add(m); }
                tri[k] = mesh.GetTriangles(k);
            }
            into.Add(new Raw { Name = r.name, Kind = kind, At = mesh.vertices, Out = mesh.normals, Side = mesh.tangents, Uv = mesh.uv, Tri = tri, Materials = own, To = to, Mirrored = to.determinant < 0 });
            // Only one picture is carried over. If a material of the suit wants more than that, its look will differ, and this says why.
            foreach (var more in new[] { VertexAttribute.Color, VertexAttribute.TexCoord1, VertexAttribute.TexCoord2, VertexAttribute.TexCoord3 }) if (mesh.HasVertexAttribute(more) && !mLeft.Contains(more + "")) mLeft.Add(more + "");
            return true;
        }

        // The skeleton in its T-pose, and lowered into the suit.
        // Returns how each of the game's bones moves for that.
        Matrix4x4[] Read(Transform[] all, string[] names, int[] up, GameObject model)
        {
            var count = all.Length; Matrix4x4[] bind = new Matrix4x4[count], straight = new Matrix4x4[count]; var known = new bool[count];
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderBy(r => r.name, StringComparer.Ordinal))   // the arms first: where the two disagree, theirs count
            {
                var bones = r.bones; var poses = r.sharedMesh.bindposes;
                for (var i = 0; i < bones.Length; i++) { var b = Array.IndexOf(all, bones[i]); if (b >= 0 && !known[b]) { bind[b] = poses[i].inverse; known[b] = true; } }
            }
            for (var i = 0; i < count; i++)   // each comes after the one it hangs on
            {
                var step = Matrix4x4.TRS(all[i].localPosition, all[i].localRotation, Vector3.one);
                straight[i] = up[i] < 0 ? step : straight[up[i]] * step;
                if (!known[i]) bind[i] = up[i] < 0 ? step : bind[up[i]] * step;
            }
            SuitFit.Lower(names, up, bind.Select(m => BodyMeshes.P(m.GetColumn(3))).ToArray(), bind.Select(m => BodyMeshes.P(m.rotation)).ToArray(), out var places, out var turns);
            var rest = places.Select((p, i) => Matrix4x4.TRS(BodyMeshes.V(p), BodyMeshes.V(turns[i]), Vector3.one)).ToArray(); var move = rest.Select((m, i) => m * bind[i].inverse).ToArray();

            // Ours: the same joints, but every bone's axes are the body's own in the T-pose. The fingers' are the suit's own (Glove).
            P3[] joints = new P3[Bones.All], stood = new P3[Bones.All]; var stands = new Q4[Bones.All]; GameTurned = new Q4[Bones.All];
            for (var b = 0; b < Bones.All; b++)
            {
                var i = Array.IndexOf(names, Bones.Names[Bones.InGame(b)]); if (i < 0) throw new InvalidOperationException("the game's body has no bone " + Bones.Names[b]);
                joints[b] = BodyMeshes.P(straight[i].GetColumn(3)); stood[b] = BodyMeshes.P(rest[i].GetColumn(3));
                GameTurned[b] = BodyMeshes.P(straight[i].rotation).Unit; stands[b] = BodyMeshes.P(rest[i].rotation * Quaternion.Inverse(straight[i].rotation)).Unit;
            }
            EyesInSuit = BodyMeshes.P(SuitPlace - Wardrobe.SuitPlace);
            Body = Skeleton.Fitted(joints, stood, stands, EyesInSuit);
            Binds = Enumerable.Range(0, Bones.All).Select(b => Matrix4x4.TRS(BodyMeshes.V(Body.SkinAt[b]), BodyMeshes.V(Body.SkinTurned[b]), Vector3.one).inverse).ToArray();
            return move;
        }

        // ---- On the second thread

        static GameBody Stand(RawBody b, Matrix4x4[] move, int[][] map)
        {
            var n = b.At.Length; var skin = new Skin(n); var g = new GameBody { Arms = b.Arms, At = new P3[n], Out = new P3[n] };
            for (var i = 0; i < n; i++)
            {
                var w = b.Weights[i]; Vector3 at = Vector3.zero, o = Vector3.zero;
                for (var k = 0; k < 4; k++)
                {
                    int bone = k == 0 ? w.boneIndex0 : k == 1 ? w.boneIndex1 : k == 2 ? w.boneIndex2 : w.boneIndex3; var much = k == 0 ? w.weight0 : k == 1 ? w.weight1 : k == 2 ? w.weight2 : w.weight3;
                    if (much <= 0) continue;
                    bone = b.Bones[bone]; if (bone < 0) throw new InvalidOperationException("the game's body follows a bone that isn't in it");
                    at += move[bone].MultiplyPoint3x4(b.At[i]) * much; o += move[bone].MultiplyVector(b.Out[i]) * much;
                    skin.Bone[i * 4 + k] = bone; skin.Weight[i * 4 + k] = much;
                }
                g.At[i] = BodyMeshes.P(at); g.Out[i] = BodyMeshes.P(o).Unit;
            }
            g.Skin = SuitFit.Fixed(skin, map);
            return g;
        }

        static BodyShape Plain(Raw r)
        {
            var n = r.At.Length; var s = new BodyShape { At = new P3[n], Out = new P3[n], Side = new float[n * 4], Uv = new float[n * 2], Tri = r.Tri.SelectMany(t => t).ToArray(), Parts = new ShapePart[r.Tri.Length] };
            for (int k = 0, first = 0; k < r.Tri.Length; first += r.Tri[k++].Length) s.Parts[k] = new ShapePart { Name = r.Name, Kind = r.Kind, Material = r.Materials[k], First = first, Count = r.Tri[k].Length };
            for (var i = 0; i < n; i++)
            {
                s.At[i] = BodyMeshes.P(r.To.MultiplyPoint3x4(r.At[i])); if (r.Out.Length == n) s.Out[i] = BodyMeshes.P(r.To.MultiplyVector(r.Out[i])).Unit;
                if (r.Uv.Length == n) { s.Uv[i * 2] = r.Uv[i].x; s.Uv[i * 2 + 1] = r.Uv[i].y; }
                if (r.Side.Length != n) continue;
                var side = BodyMeshes.P(r.To.MultiplyVector(r.Side[i])).Unit; s.Side[i * 4] = side.X; s.Side[i * 4 + 1] = side.Y; s.Side[i * 4 + 2] = side.Z; s.Side[i * 4 + 3] = r.Side[i].w;
            }
            if (r.Mirrored)   // or it would be inside out
            {
                for (var t = 0; t < s.Tri.Length; t += 3) { var k = s.Tri[t]; s.Tri[t] = s.Tri[t + 1]; s.Tri[t + 1] = k; }
                for (var i = 3; i < n * 4; i += 4) s.Side[i] = -s.Side[i];
            }
            if (r.Side.Length != n) Relief.Find(s.At, s.Out, s.Uv, s.Tri, s.Side);
            return s;
        }
    }
}
