// The game's own arms, as players see them of themselves, when one of them is cut off: the same cut as in the suit, on the game's mesh and its bones. So the stump
// is there whenever the game shows that arm, with every movement the game has for it. Where that can't be done, the whole arm isn't shown.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    public sealed class OwnArms
    {
        readonly BodyKit mKit; readonly Journal mLog;
        readonly Queue<IEnumerator> mWaiting = new Queue<IEnumerator>(); Steps mNow;
        SkinnedMeshRenderer mArms;                                          // the game's, while there is something of ours on it
        Mesh mGames; Material[] mMaterials; Transform[] mBones;             // what it had before
        BodyShape mShape; Skeleton mBody; Matrix4x4[] mBinds; Transform[] mOurs;   // the arms in our numbers, at rest as the game has bound them
        Mesh mMade; int mPatched, mPlayer; bool mHides; Ready mReady;
        readonly List<Opening> mEnds = new List<Opening>();                 // the stumps that are on it, and that no kit has closed

        public OwnArms(BodyKit kit, Journal log) { mKit = kit; mLog = log; }

        // The same numbers as for BodyCuts.Off, at every gore level. on: the player's GrabController or anything else above the arms. player: their number, for the suit's colour. A leg does nothing here.
        public void Off(Component on, int player, int bone, P3 normal, float away, int wound, float since = ShapePart.Cold) { mPlayer = player; if (Bones.IsArm(bone)) mWaiting.Enqueue(Make(on, bone, () => Cut(bone, normal, away, wound, since))); }

        // For an arm of which nobody knows where it was cut: it just doesn't come into view any more. Off does the same by itself when the cut fails.
        public void Hide(Component on, int bone) { if (Bones.IsArm(bone)) mWaiting.Enqueue(Make(on, bone, null)); }

        // As in PlayerBody. The game's arms show no holes, so there is nothing to put over those. A wound can be shown after its kit, and is then closed by the same number again.
        public void Patch(int last) { if (last > mPatched) { mPatched = last; Repaint(); } mWaiting.Enqueue(Close(last)); }
        public void Repaint() { if (mMade != null && mArms != null) mArms.sharedMaterials = Painted(); }

        // As in PlayerBody: only our ends are touched, and none of the game's own materials.
        public void Glow() { if (mMade != null && mArms != null) for (var p = 0; p < mShape.Parts.Length; p++) { var one = mShape.Parts[p]; if (one.Material == -1) SawMarks.Paint(mArms, p, one.Wound <= mPatched ? ShapePart.Cold : one.Since); } }

        // Once in each frame.
        public void Update()
        {
            if (mNow == null) { if (mWaiting.Count == 0) return; mNow = new Steps(mWaiting.Dequeue()); }
            try { if (!mNow.Run()) mNow = null; } catch (Exception e) { mNow = null; mLog.LogWarning("Couldn't cut the own arms: " + e); }
        }

        // A new life, or the ship is gone: the game's arms as they were.
        public void End() { mWaiting.Clear(); mNow = null; mPatched = 0; Restore(); }

        void Restore()
        {
            if (mMade != null && mArms != null) for (var p = 0; p < mShape.Parts.Length; p++) if (mShape.Parts[p].Material == -1) mArms.SetPropertyBlock(null, p);   // or the game's own would glow there
            mShape = null; mHides = false; mEnds.Clear();
            if (mArms != null && mGames != null) { mArms.sharedMesh = mGames; mArms.bones = mBones; mArms.sharedMaterials = mMaterials; }
            if (mMade != null) UnityEngine.Object.Destroy(mMade);
            mMade = null; mArms = null; mGames = null; mMaterials = null; mBones = null; mOurs = null; mReady = null;
        }

        // The grey cap over a stump. Without it the stump is closed all the same, only flat.
        IEnumerator Close(int last)
        {
            var closes = mEnds.Where(e => e.Number <= last).ToList(); mEnds.RemoveAll(e => e.Number <= last); if (closes.Count == 0 || mArms == null || mHides) yield break;
            var shape = mShape; Ready ready = null; var job = BodyMeshes.Aside("a cap for the own arm", () => { var made = SuitPatch.Make(mBody, shape, closes); if (made != null) ready = new Ready(made.Shape); });
            while (job.MoveNext()) yield return null;
            if (ready != null && mArms != null && mShape == shape) Wear(ready);
        }

        // cut: null to hide the arm. It leaves what it made in mReady, or null when nothing was there any more.
        IEnumerator Make(Component on, int bone, Func<IEnumerator> cut)
        {
            if (on == null) yield break;
            if (mArms == null)
            {
                Restore();   // what may be left of arms that are gone
                var arms = on.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "geo_arms"); if (arms == null || arms.sharedMesh == null) throw new InvalidOperationException("the game's arms weren't found");
                mArms = arms; mGames = arms.sharedMesh; mMaterials = arms.sharedMaterials; mBones = arms.bones;
            }
            mHides |= cut == null; mReady = null; Exception wrong = null; var job = mHides ? null : cut();   // once an arm is hidden, the next one is as well
            while (job != null)
            {
                try { if (!job.MoveNext()) job = null; } catch (Exception e) { wrong = e; job = null; }
                if (job != null) yield return null;
            }
            if (mArms == null) yield break;   // gone meanwhile
            if (mReady != null) try { Wear(mReady); } catch (Exception e) { wrong = e; }
            if (wrong == null && !mHides) yield break;
            if (wrong != null) mLog.LogWarning("Couldn't cut the own arm, so all of it is hidden: " + wrong);
            mHides = true; Vanish(bone);
        }

        IEnumerator Cut(int bone, P3 normal, float away, int wound, float since)
        {
            var read = mShape == null ? Read() : null; var shape = mShape; Ready ready = null; Exception plain = null;
            var job = BodyMeshes.Aside("the own arms", () =>
            {
                if (read != null) shape = read();
                var made = Wound.Off(mBody, shape, bone, normal, away); if (made == null) { if (read != null) throw new InvalidOperationException("nothing came off a whole arm"); return; }   // later on, that limb may be gone already
                for (var p = shape.Parts.Length; p < made[1].Shape.Parts.Length; p++) { made[1].Shape.Parts[p].Wound = wound; made[1].Shape.Parts[p].Since = since; }
                var rest = made[1].Shape; try { rest = Section.Fill(rest, CutInsides.Body(mKit.Body), Bones.Limb(bone)); } catch (Exception e) { plain = e; }   // an arm takes no longer than some milliseconds. Without its bones it is still an arm
                ready = new Ready(rest);
            });
            while (job.MoveNext()) yield return null;
            if (plain != null) mLog.LogWarning("The end of the own arm keeps its plain picture: " + plain);
            if (mShape == null) mShape = shape;
            mReady = ready; if (ready != null && Wound.Stump(mBody, bone, normal, away, out var at)) mEnds.Add(new Opening { Number = wound, Bone = bone, At = at, Way = normal });
        }

        // Everything for the mesh, made on the second thread.
        sealed class Ready
        {
            public readonly BodyShape Shape; public readonly Vector3[] At, Out; public readonly Vector4[] Side; public readonly Vector2[] Uv; public readonly BoneWeight[] Weights; public readonly int[][] Tri;
            public Ready(BodyShape s)
            {
                Shape = s; var all = Enumerable.Range(0, s.At.Length); int[] b = s.Skin.Bone; var w = s.Skin.Weight;
                At = s.At.Select(p => BodyMeshes.V(p)).ToArray(); Out = s.Out.Select(p => BodyMeshes.V(p)).ToArray(); Uv = all.Select(i => new Vector2(s.Uv[i * 2], s.Uv[i * 2 + 1])).ToArray();
                Side = all.Select(i => new Vector4(s.Side[i * 4], s.Side[i * 4 + 1], s.Side[i * 4 + 2], s.Side[i * 4 + 3])).ToArray();
                Weights = all.Select(i => i * 4).Select(k => new BoneWeight { boneIndex0 = b[k], boneIndex1 = b[k + 1], boneIndex2 = b[k + 2], boneIndex3 = b[k + 3], weight0 = w[k], weight1 = w[k + 1], weight2 = w[k + 2], weight3 = w[k + 3] }).ToArray();
                Tri = s.Parts.Select(p => s.Tri.Skip(p.First).Take(p.Count).ToArray()).ToArray();
            }
        }

        // The game's mesh in our numbers. Its helper bones give their weight to the ones beside them, as in the suit: nobody will see that on a stump.
        // What Unity has to be asked for is read at once, and the rest is for the second thread.
        Func<BodyShape> Read()
        {
            var m = mGames; if (!m.isReadable) throw new InvalidOperationException("the mesh can't be read");
            var binds = m.bindposes; var names = mBones.Select(b => b.name).ToArray(); var place = Enumerable.Range(0, Bones.All).Select(b => Array.IndexOf(names, Bones.Names[Bones.InGame(b)])).ToArray();
            P3[] joints = new P3[Bones.All], at = new P3[Bones.All]; var turned = new Q4[Bones.All]; mBinds = new Matrix4x4[Bones.All]; mOurs = new Transform[Bones.All];
            for (var b = 0; b < Bones.All; b++)
            {
                joints[b] = mKit.Body.Rest[b]; at[b] = mKit.Body.SkinAt[b]; turned[b] = Q4.None; mBinds[b] = Matrix4x4.identity; mOurs[b] = mArms.transform;
                if (place[b] < 0) { if (Bones.IsArm(b)) throw new InvalidOperationException("the arms have no bone " + Bones.Names[b]); continue; }   // the legs and the trunk don't matter here
                mBinds[b] = binds[place[b]]; mOurs[b] = mBones[place[b]]; var rest = mBinds[b].inverse;
                at[b] = BodyMeshes.P(rest.GetColumn(3)); turned[b] = (BodyMeshes.P(rest.rotation) * mKit.GameTurned[b].Back).Unit;
            }
            mBody = new Skeleton(joints, mKit.Body.Eyes, mKit.Body.Standing, at, turned);

            var n = m.vertexCount; var vertices = m.vertices; var o = m.normals; var side = m.tangents; var uv = m.uv; var weights = m.boneWeights; var parts = Enumerable.Range(0, m.subMeshCount).Select(k => m.GetTriangles(k)).ToArray();
            if (weights.Length != n) throw new InvalidOperationException("the mesh has no weights");
            // A helper bone hangs on others, and the mesh may not use all of those. They are climbed as well, but only one that is bound to the mesh can take the weight. If there is none, the shoulder on that side does.
            var all = new List<Transform>(mBones); for (var i = 0; i < all.Count; i++) if (all[i].parent != null && !all.Contains(all[i].parent)) all.Add(all[i].parent);
            var every = all.Select(b => b.name).ToArray(); var up = all.Select(b => all.IndexOf(b.parent)).ToArray();
            return () =>
            {
                var map = SuitFit.Map(every, up).Take(names.Length).Select(to => to.Where(b => place[b] >= 0).ToArray()).ToArray();
                for (var i = 0; i < map.Length; i++) if (map[i].Length == 0) map[i] = new[] { names[i].Contains("_right_") ? Bones.RightShoulder : names[i].Contains("_left_") ? Bones.LeftShoulder : throw new InvalidOperationException("nothing to follow for " + names[i]) };
                return Plain(vertices, o, side, uv, weights, parts, map);
            };
        }

        static BodyShape Plain(Vector3[] vertices, Vector3[] o, Vector4[] side, Vector2[] uv, BoneWeight[] weights, int[][] parts, int[][] map)
        {
            var n = vertices.Length; var skin = new Skin(n); var s = new BodyShape { At = vertices.Select(v => BodyMeshes.P(v)).ToArray(), Out = new P3[n], Side = new float[n * 4], Uv = new float[n * 2], Piece = new int[n], Pieces = 1, Under = Enumerable.Repeat(-1, n).ToArray(), Parts = new ShapePart[parts.Length] };
            for (var i = 0; i < n; i++)
            {
                if (o.Length == n) s.Out[i] = BodyMeshes.P(o[i]); if (uv.Length == n) { s.Uv[i * 2] = uv[i].x; s.Uv[i * 2 + 1] = uv[i].y; }
                if (side.Length == n) { s.Side[i * 4] = side[i].x; s.Side[i * 4 + 1] = side[i].y; s.Side[i * 4 + 2] = side[i].z; s.Side[i * 4 + 3] = side[i].w; }
                var w = weights[i]; var k = i * 4;
                skin.Bone[k] = w.boneIndex0; skin.Bone[k + 1] = w.boneIndex1; skin.Bone[k + 2] = w.boneIndex2; skin.Bone[k + 3] = w.boneIndex3; skin.Weight[k] = w.weight0; skin.Weight[k + 1] = w.weight1; skin.Weight[k + 2] = w.weight2; skin.Weight[k + 3] = w.weight3;
            }
            s.Skin = SuitFit.Fixed(skin, map); var tri = new List<int>();
            for (var p = 0; p < s.Parts.Length; p++) { var one = parts[p]; s.Parts[p] = new ShapePart { Name = "arms", Kind = SuitPart.Gloves, Material = p, First = tri.Count, Count = one.Length }; tri.AddRange(one); }
            s.Tri = tri.ToArray(); return s;
        }

        // All in one mesh, as the game switches this one renderer on and off.
        void Wear(Ready r)
        {
            var m = new Mesh { name = "ShipCoop own arms", hideFlags = HideFlags.HideAndDontSave };
            try
            {
                m.vertices = r.At; m.normals = r.Out; m.tangents = r.Side; m.uv = r.Uv; m.boneWeights = r.Weights; m.bindposes = mBinds;
                m.subMeshCount = r.Tri.Length; for (var p = 0; p < r.Tri.Length; p++) m.SetTriangles(r.Tri[p], p, false);
                m.bounds = mGames.bounds; m.UploadMeshData(false);
            }
            catch { UnityEngine.Object.Destroy(m); throw; }
            var old = mMade; mMade = m; mShape = r.Shape;
            mArms.bones = mOurs; mArms.sharedMesh = m; mArms.sharedMaterials = Painted();
            if (old != null) UnityEngine.Object.Destroy(old);
        }

        Material[] Painted() { return mShape.Parts.Select(p => p.Material >= 0 ? mMaterials[Math.Min(p.Material, mMaterials.Length - 1)] : p.Material == ShapePart.Grey ? BodyCuts.Grey : BodyCuts.End(p.Wound <= mPatched, mPlayer)).ToArray(); }

        // Every bone of that arm becomes one point in the shoulder, and its skin with it.
        void Vanish(int bone)
        {
            var left = bone < Bones.Neck1; var names = Bones.Names.Where((_, b) => Bones.IsArm(b) && (Bones.Limb(b) == 3) == left).ToArray(); var bones = mArms.bones; var shoulder = Array.Find(mBones, b => b.name == Bones.Names[left ? Bones.LeftShoulder : Bones.RightShoulder]); if (shoulder == null) return;
            var point = shoulder.Find("ShipCoop no arm"); if (point == null) { point = new GameObject("ShipCoop no arm").transform; point.SetParent(shoulder, false); point.localScale = Vector3.zero; }
            for (var i = 0; i < bones.Length; i++) if (names.Contains(bones[i].name) || bones[i].IsChildOf(shoulder)) bones[i] = point;
            mArms.bones = bones;
        }
    }
}
