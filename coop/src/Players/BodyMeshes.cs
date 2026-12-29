// From plain arrays to meshes. Everything that takes time happens on a second thread; the game's own thread only hands the finished numbers over, one mesh in a frame.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShipCoop
{
    // A part of a body in Unity's own types. These are plain numbers too, so they can be filled on any thread.
    public sealed class ReadyMesh
    {
        readonly PartMesh mFrom;
        readonly Vector3[] mAt, mOut; readonly Vector4[] mSide; readonly Vector2[] mUv; readonly BoneWeight[] mWeights;

        public ReadyMesh(PartMesh m)
        {
            mFrom = m;
            var n = m.At.Length; mAt = new Vector3[n]; mOut = new Vector3[n]; mSide = new Vector4[n]; mUv = new Vector2[n]; mWeights = new BoneWeight[n];
            int[] b = m.Skin.Bone; var w = m.Skin.Weight;
            for (var i = 0; i < n; i++)
            {
                mAt[i] = BodyMeshes.V(m.At[i]); mOut[i] = BodyMeshes.V(m.Out[i]); mUv[i] = new Vector2(m.Uv[i * 2], m.Uv[i * 2 + 1]);
                var k = i * 4; mSide[i] = new Vector4(m.Side[k], m.Side[k + 1], m.Side[k + 2], m.Side[k + 3]);
                mWeights[i] = new BoneWeight { boneIndex0 = b[k], boneIndex1 = b[k + 1], boneIndex2 = b[k + 2], boneIndex3 = b[k + 3], weight0 = w[k], weight1 = w[k + 1], weight2 = w[k + 2], weight3 = w[k + 3] };
            }
        }

        // On the game's own thread. binds: how the bones stand in the resting suit.
        public BodyPart Make(Matrix4x4[] binds)
        {
            var mesh = new Mesh { name = "ShipCoop " + mFrom.Name, hideFlags = HideFlags.HideAndDontSave, indexFormat = mAt.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(mAt); mesh.SetNormals(mOut); mesh.SetTangents(mSide); mesh.SetUVs(0, mUv);
            mesh.SetTriangles(mFrom.Tri, 0, false); mesh.boneWeights = mWeights; mesh.bindposes = binds;
            mesh.bounds = new Bounds(Vector3.up, Vector3.one * 3);   // not used while bones move it, so no need to look for the real one
            // To the graphics card now, and not when it is first drawn: that is the frame in which all of them appear. The copy in memory stays (false),
            // as the processor needs it where the game does the skinning there.
            mesh.UploadMeshData(false);
            return new BodyPart(mFrom.Part, mFrom.Name, mFrom.Material, mFrom.Wound, mesh);
        }
    }

    // One mesh of a suit. Several looks can have the same one; when none has it any more, it goes.
    public sealed class BodyPart
    {
        public readonly int Part;        // its place in the shape's Parts
        public readonly string Name;
        public readonly int Material;    // -1 for flesh
        public readonly int Wound;       // for flesh: which wound laid it open
        public Mesh Mesh { get; private set; }
        int mUsers;

        public BodyPart(int part, string name, int material, int wound, Mesh mesh) { Part = part; Name = name; Material = material; Wound = wound; Mesh = mesh; }

        public void Use() { mUsers++; }
        public void Leave() { if (--mUsers <= 0) Destroy(); }
        public void Destroy() { if (Mesh != null) UnityEngine.Object.Destroy(Mesh); Mesh = null; }

        // For flesh: whoever shows it, as its true inside comes a moment after the cut (CutInsides.cs). From this frame on all of them show the new mesh.
        readonly List<SkinnedMeshRenderer> mShown = new List<SkinnedMeshRenderer>();
        public void Shows(SkinnedMeshRenderer by) { if (Material != -1) return; mShown.RemoveAll(r => r == null); mShown.Add(by); }
        public void Take(Mesh mesh) { foreach (var r in mShown) if (r != null) { var room = r.localBounds; r.sharedMesh = mesh; r.localBounds = room; } Destroy(); Mesh = mesh; }   // Unity may work the bounds out anew with a new mesh
    }

    // How a suit looks at the moment, and the meshes for that. All bodies without a wound have the kit's.
    public sealed class BodyLook
    {
        public BodyShape Shape;                          // to be cut again
        public List<BodyPart> Whole = new List<BodyPart>();                                      // as others see it, and as a dead body lies there
        public List<BodyPart> Seen = new List<BodyPart>(), Cast = new List<BodyPart>();          // as its own player sees it, and what only throws a shadow for them
        public BodyPiece Is, Cut;                        // what it is of a body, the same on every PC; and to which piece its meshes were cut
        int mUsers;

        // Cutting the suit has failed here. So its meshes are of more than it is, and the body draws the rest in to where it ends.
        public bool StandsIn => Is != Cut;

        // The same suit for another piece. No mesh is made for it and nothing is worked out, so there is hardly anything that can fail.
        public BodyLook Instead(BodyPiece piece) { return new BodyLook { Shape = Shape, Whole = Whole, Seen = Seen, Cast = Cast, Is = piece, Cut = Cut }; }

        // For each bone: -1 when this piece doesn't have it, and the same number for those that hang together. Null for a whole body.
        public int[] Lump => StandsIn ? Is.Lumps() : Shape.Lump;

        IEnumerable<BodyPart> Parts => Whole.Concat(Seen).Concat(Cast);
        public void Use() { if (mUsers++ == 0) foreach (var p in Parts) p.Use(); }
        public void Leave() { if (--mUsers == 0) foreach (var p in Parts) p.Leave(); }

        // The bone that says where this suit is, to know whether it is in the picture: half a body may be far from the pelvis it has lost.
        public int Middle { get { var lump = Lump; return lump == null ? Bones.Pelvis : Math.Max(0, Array.FindIndex(lump, l => l >= 0)); } }
    }

    public static class BodyMeshes
    {
        public static Vector3 V(P3 p) { return new Vector3(p.X, p.Y, p.Z); }
        public static P3 P(Vector3 v) { return new P3(v.x, v.y, v.z); }
        public static Quaternion V(Q4 q) { return new Quaternion(q.X, q.Y, q.Z, q.W); }
        public static Q4 P(Quaternion q) { return new Q4(q.x, q.y, q.z, q.w); }

        public static ReadyMesh[] Ready(IEnumerable<PartMesh> parts) { return parts.Select(p => new ReadyMesh(p)).ToArray(); }

        // One mesh in a frame.
        public static IEnumerator Make(ReadyMesh[] parts, Matrix4x4[] binds, List<BodyPart> into)
        {
            foreach (var p in parts) { into.Add(p.Make(binds)); yield return null; }
        }

        // Waits for work on a second thread. Nothing of Unity's may be touched in there but its plain numbers.
        public static IEnumerator Aside(string what, Action work)
        {
            Exception error = null;
            var job = new Thread(() => { try { work(); } catch (Exception e) { error = e; } }) { IsBackground = true, Name = "ShipCoop " + what, Priority = System.Threading.ThreadPriority.BelowNormal };
            job.Start();
            while (job.IsAlive) yield return null;
            job.Join();   // so that everything it wrote can be seen here
            if (error != null) throw new InvalidOperationException(what + ": " + error.Message, error);
        }

        // Puts one part on a body.
        public static SkinnedMeshRenderer Wear(BodyPart part, Transform root, Transform[] bones, Transform middle, Material material, ShadowCastingMode shadow)
        {
            var o = new GameObject(part.Name); o.transform.SetParent(root, false);
            var r = o.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = part.Mesh; r.bones = bones; r.rootBone = middle; r.sharedMaterial = material; r.quality = SkinQuality.Bone4; r.shadowCastingMode = shadow;
            r.localBounds = new Bounds(Vector3.zero, Vector3.one * 3.4f);   // seen from that bone, with room for stretched arms and legs
            r.updateWhenOffscreen = false; part.Shows(r);
            return r;
        }
    }
}
