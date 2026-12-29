// What OurBlood draws with: the shapes of the spurts, and the picture of all stains. They are made from fixed numbers (Core\Spurts.cs,
// Core\Splats.cs), which takes a second thread some time, so that begins while the first ship loads. Nothing waits for it: until a shape
// is there, its drops fly by themselves. Once per game, and only when this player wants to see blood.
using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace ShipCoop
{
    static class BloodLook
    {
        sealed class Shape { public Plan Of; public int Moment; public Vector3[] At, Out; public Vector2[] Thick; public BoneWeight[] On; public int[] Wet, Dull; }
        sealed class Made { public readonly Mesh[] Shapes = new Mesh[Spurts.Moments]; public readonly P3[][] Places = new P3[Spurts.Moments][]; public int Count; }

        static readonly Queue<Action> sDone = new Queue<Action>();   // for the game's own thread, one in each frame
        static readonly Dictionary<Plan, Made> sMade = new Dictionary<Plan, Made>();
        static readonly Matrix4x4[] sBinds = new Matrix4x4[Plan.Most + 1];
        static Thread sMaker;
        static volatile Exception sWrong;
        public static Texture2D Color, Bumps;   // of all stains. Null until they are there
        public static string Told = "nothing was made yet";   // for the log and for tests
        internal static Action<string> Say = s => { };

        public static bool Has(Plan plan) => sMade.TryGetValue(plan, out var made) && made.Count == Spurts.Moments;
        public static bool All { get; private set; }
        public static Mesh Of(Plan plan, int moment, out P3[] places) { var made = sMade[plan]; places = made.Places[moment]; return made.Shapes[moment]; }

        public static void Start()
        {
            if (sMaker != null) return;
            for (var i = 0; i < sBinds.Length; i++) sBinds[i] = Matrix4x4.identity;
            sMaker = new Thread(Make) { IsBackground = true, Name = "ShipCoop blood", Priority = System.Threading.ThreadPriority.BelowNormal }; sMaker.Start();
        }

        static void Give(Action what) { lock (sDone) sDone.Enqueue(what); }

        // On the second thread: only plain numbers, and nothing of Unity's own.
        static void Make()
        {
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew(); Plan.Of(Flow.Jet, 0);   // the plans first: the drops fly by them, also while there are no shapes yet
                var stains = Splats.Packed(); Give(() => { Color = Picture("blood", stains.Color, false); Bumps = Picture("blood's bumps", stains.Bumps, true); });
                var pictures = clock.Elapsed.TotalSeconds; long bytes = 0, points = 0, faces = 0; var shapes = 0;
                foreach (var flow in new[] { Flow.Jet, Flow.Beat, Flow.Fan })   // a limb and a hole first
                    for (var look = 0; look < Plan.Looks(flow); look++)
                    {
                        var plan = Plan.Of(flow, look);
                        for (var m = 0; m < Spurts.Moments; m++)
                        {
                            var one = Turned(plan, m, Spurts.Make(plan, m)); shapes++; points += one.At.Length; faces += (one.Wet.Length + one.Dull.Length) / 3; bytes += one.At.Length * (12L + 12 + 8 + 32) + (one.Wet.Length + one.Dull.Length) * 2L; Give(() => Put(one));
                        }
                    }
                var all = clock.Elapsed.TotalSeconds; Give(() => { All = true; Told = shapes + " shapes of blood with " + points + " points and " + faces + " faces, " + (bytes / 1048576f).ToString("F1") + " MB, and its stains, made in " + all.ToString("F1") + " s on a second thread, " + pictures.ToString("F1") + " s of that for the stains"; Say(Told); });
            }
            catch (Exception e) { sWrong = e; }
        }

        static Shape Turned(Plan plan, int moment, Shell s)
        {
            var many = s.At.Length; var to = new Shape { Of = plan, Moment = moment, At = new Vector3[many], Out = new Vector3[many], Thick = new Vector2[many], On = new BoneWeight[many], Wet = s.Wet, Dull = s.Dull };
            for (var i = 0; i < many; i++)
            {
                var k = i * 4; to.At[i] = BodyMeshes.V(s.At[i]); to.Out[i] = BodyMeshes.V(s.Out[i]); to.Thick[i] = new Vector2(s.Thick[i], 0.5f);
                to.On[i] = new BoneWeight { boneIndex0 = s.On[k], boneIndex1 = s.On[k + 1], boneIndex2 = s.On[k + 2], boneIndex3 = s.On[k + 3], weight0 = s.Much[k], weight1 = s.Much[k + 1], weight2 = s.Much[k + 2], weight3 = s.Much[k + 3] };
            }
            return to;
        }

        // In every frame, on the game's own thread. When the other one fails, the drops go on flying by themselves.
        public static void Update()
        {
            if (sWrong != null) { Told = "The shapes of blood couldn't all be made, so some of it is only drops: " + sWrong; sWrong = null; Say(Told); }
            Action next = null; if (!All) lock (sDone) if (sDone.Count > 0) next = sDone.Dequeue();
            next?.Invoke();
        }

        static void Put(Shape s)
        {
            if (!sMade.TryGetValue(s.Of, out var made)) sMade[s.Of] = made = new Made();
            var mesh = new Mesh { name = "ShipCoop spurt " + s.Of.Is + " " + s.Of.Look + " at " + s.Moment, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(s.At); mesh.SetNormals(s.Out); mesh.SetUVs(0, s.Thick); mesh.boneWeights = s.On; mesh.bindposes = sBinds; mesh.subMeshCount = 2; mesh.SetTriangles(s.Wet, 0, false); mesh.SetTriangles(s.Dull, 1, false);   // two parts, as one of the shapes freezes in two steps: OurBlood.sFrost
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4);   // not used while the drops move it
            mesh.UploadMeshData(false);   // the copy in memory stays: the processor needs it where the game does the skinning there
            made.Shapes[s.Moment] = mesh; made.Places[s.Moment] = Spurts.Places(s.Of, s.Moment); made.Count++;
        }

        static Texture2D Picture(string name, byte[] all, bool numbers)
        {
            var t = new Texture2D(Splats.Wide, Splats.High, TextureFormat.DXT5, true, numbers) { name = "ShipCoop " + name, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            t.LoadRawTextureData(all); t.Apply(false, true); return t;
        }
    }
}
