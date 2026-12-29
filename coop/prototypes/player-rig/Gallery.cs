// Spike, not shipped: takes the place of src\Gallery.cs in a test build, so "run-local.ps1 -Role looks" runs these checks in a real bay.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.VFX;

namespace ShipCoop
{
    public static class Gallery
    {
        const string Clips = "Assets/Content/Art/Props/Constructed/Character/Animations/", Fx = "Prefabs/Approved/", Elemental = "Assets/Content/Prefabs/Core Systems/Elemental/";
        static Coop sCoop; static string sFolder; static Action<string> say; static Camera sCamera; static Light sLight; static Vector3 sStage; static BodyKit sKit; static readonly List<Body> sBodies = new List<Body>(); static int sErrors; static string sFirst;

        public static IEnumerator Run(Coop coop, string folder, Action<string> tell)
        {
            sCoop = coop; sFolder = folder; say = t => tell(DateTime.Now.ToString("HH:mm:ss ", CultureInfo.InvariantCulture) + t); var eyes = LynxCameraController.MainCamera; sStage = eyes.transform.position + new Vector3(0, 12, 0);
            Application.logMessageReceived += Heard;
            sCamera = new GameObject("ShipCoop gallery camera").AddComponent<Camera>(); sCamera.CopyFrom(eyes); sCamera.depth = eyes.depth + 10; sCamera.fieldOfView = 45; Home();
            sLight = new GameObject("ShipCoop gallery light").AddComponent<Light>(); sLight.type = LightType.Point; sLight.range = 30; sLight.intensity = 150; sLight.transform.position = sCamera.transform.position + new Vector3(-2, 2.5f, 0);
            foreach (var canvas in Resources.FindObjectsOfTypeAll<Canvas>().Where(c => c.gameObject.scene.IsValid())) canvas.enabled = false;
            var end = Time.realtimeSinceStartup + 40; while (!coop.Suits.Ready(0) && !coop.Suits.Failed && Time.realtimeSinceStartup < end) yield return null;
            yield return Guard("rest", Rest());
            if (sKit == null || sBodies.Count == 0) yield break;
#if SHORT
            // What failed or was changed after the first run (build.ps1 -Short).
            yield return Guard("suit for Cascadeur", ForCascadeur()); yield return Guard("own clip", OwnClip()); yield return Guard("own view", OwnView()); yield return Guard("creases", Creases()); yield return Guard("cuts", Cuts()); yield return Guard("effects", Effects()); yield return Guard("blood", Blood()); yield return Guard("grapple", Grapple());
#else
            yield return Guard("dressed", Dressed()); yield return Guard("game clips", GameClips()); yield return Guard("own clip", OwnClip()); yield return Guard("reach", Reaching()); yield return Guard("own view", OwnView()); yield return Guard("speed", Speed());
            yield return Guard("cuts", Cuts()); yield return Guard("effects", Effects()); yield return Guard("blood", Blood()); yield return Guard("sound", Sounds());
            yield return Guard("limp", Limp()); yield return Guard("halves", Halves()); yield return Guard("grapple", Grapple()); yield return Guard("hand", Hand());
#endif
            Application.logMessageReceived -= Heard; say("RIG done");
        }

        static void Heard(string text, string trace, LogType type) { if (type != LogType.Exception && type != LogType.Error) return; sErrors++; if (sFirst == null) sFirst = text + " | " + trace.Split('\n').FirstOrDefault(); }
        static void Home() { sCamera.transform.SetPositionAndRotation(sStage + new Vector3(0, -0.75f, -4.2f), Quaternion.identity); }

        static IEnumerator Guard(string name, IEnumerator work)
        {
            var steps = new Steps(work); sErrors = 0; sFirst = null; var start = Time.realtimeSinceStartup;
            while (true)
            {
                bool more; try { more = steps.Run(); } catch (Exception e) { say("RIG " + name + " FAILED: " + e.ToString().Replace("\r", "").Replace("\n", " / ")); break; }
                if (!more) break; yield return null;
            }
            say("RIG " + name + " took " + (Time.realtimeSinceStartup - start).ToString("F1") + " s, errors in the log " + sErrors + (sFirst == null ? "" : ": " + sFirst));
        }

        static IEnumerator Shot(string name) { yield return Steps.Seconds(0.3f); ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "suits-rig" + name + ".png")); yield return Steps.Seconds(0.2f); }
        static Vector3 Spot(int i) { return sStage + new Vector3((i - 1.5f) * 1.25f, 0, 0); }
        static IEnumerator Load<T>(string key, Action<T> got) { var load = Addressables.LoadAssetAsync<T>(key); while (!load.IsDone) yield return null; if (load.Result == null) throw new InvalidOperationException(key + " didn't load"); got(load.Result); }

        // The suit as it is now, and the same on bones: standing, and in the T-pose.
        static IEnumerator Rest()
        {
            var kit = new BodyKit(); yield return kit.Make(sCoop.Suits, say); sKit = kit;
            var now = new GameObject("now"); now.transform.SetPositionAndRotation(Spot(0), Quaternion.Euler(0, 180, 0)); sCoop.Suits.Make(0, now.transform);
            for (var i = 0; i < 4; i++) sBodies.Add(new Body(kit, Spot(i), Quaternion.Euler(0, 180, 0)));
            foreach (var b in sBodies) b.Stand(); sBodies[0].Root.SetActive(false);
            for (var i = 0; i < sKit.Names.Length; i++) { sBodies[2].Bones[i].localPosition = sKit.Place[i]; sBodies[2].Bones[i].localRotation = sKit.Turn[i]; }   // T-pose
            sBodies[3].Root.transform.rotation = Quaternion.identity; yield return Shot("Rest"); UnityEngine.Object.Destroy(now); sBodies[0].Root.SetActive(true);
        }

        static IEnumerator GameClips()
        {
            var want = new[] { "idle", "fire", "electrical", "cryo", "death_asphyxiation", "died_generic", "died_fast_generic", "generic_react", "thumbsup", "idle_cutter" };
            for (var i = 0; i < 4; i++) sBodies[i].Root.transform.SetPositionAndRotation(Spot(i) + Quaternion.Euler(0, 205, 0) * sKit.Feet, Quaternion.Euler(0, 205, 0));
            foreach (var file in want)
            {
                IList<AnimationClip> clips = null; yield return Load<IList<AnimationClip>>(Clips + "anim_player_" + file + ".fbx", c => clips = c);
                say("RIG " + file + ": " + string.Join(", ", clips.Select(c => c.name + " " + c.length.ToString("F1") + " s" + (c.isLooping ? " loop" : "") + (c.humanMotion ? " human" : "")).ToArray()));
                foreach (var clip in clips.OrderByDescending(c => c.length).Take(file == "fire" || file == "electrical" ? 2 : 1))
                {
                    var graphs = new List<PlayableGraph>();
                    for (var i = 0; i < 4; i++)
                    {
                        var body = sBodies[i]; body.Animator.enabled = true; var graph = PlayableGraph.Create("ShipCoop"); graph.SetTimeUpdateMode(DirectorUpdateMode.Manual); var output = AnimationPlayableOutput.Create(graph, "body", body.Animator); var play = AnimationClipPlayable.Create(graph, clip); output.SetSourcePlayable(play);
                        play.SetTime(clip.length * new[] { 0.1f, 0.35f, 0.6f, 0.9f }[i]); graph.Evaluate(0); graphs.Add(graph); body.Twist();
                    }
                    yield return Shot("Clip" + file.Replace("_", "") + clip.name.Replace("anim_player_", "").Replace("_", "")); foreach (var g in graphs) g.Destroy();
                }
            }
            foreach (var b in sBodies) { b.Animator.enabled = false; b.Stand(); }
        }

        static IEnumerator ForCascadeur() { byte[] file = null; var clock = System.Diagnostics.Stopwatch.StartNew(); file = sKit.ForCascadeur(); File.WriteAllBytes(Path.Combine(sFolder, "suit.glb"), file); say("RIG suit.glb for Cascadeur: " + file.Length / 1024 + " KB in " + clock.ElapsedMilliseconds + " ms"); yield break; }

        static byte[] Resource(string name) { using (var s = typeof(Gallery).Assembly.GetManifestResourceStream(name)) { if (s == null) throw new FileNotFoundException(name); var b = new byte[s.Length]; s.Read(b, 0, b.Length); return b; } }

        // A clip made outside the game, against where the tool had every joint.
        static IEnumerator OwnClip()
        {
            var clip = Clip.Read(Resource("test.clip")); var worst = 0f; var where = ""; var count = 0; var body = sBodies[0]; body.Root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); var frame = -1;
            foreach (var p in new StreamReader(new MemoryStream(Resource("test-truth.txt"))).ReadToEnd().Split('\n').Where(l => l.Length > 5).Select(l => l.Split(' ')))
            {
                var f = int.Parse(p[0]); if (f != frame) { frame = f; body.Play(clip, f / 30f, 1); }
                var off = Vector3.Distance(body[p[1]].position, new Vector3(float.Parse(p[2], CultureInfo.InvariantCulture), float.Parse(p[3], CultureInfo.InvariantCulture), float.Parse(p[4], CultureInfo.InvariantCulture))); count++; if (off > worst) { worst = off; where = p[1] + " frame " + f; }
            }
            say("RIG own clip: " + count + " joints, furthest off " + (worst * 1000).ToString("F2") + " mm at " + where + (worst < 0.003f ? " PASS" : " FAIL"));
            for (var i = 0; i < 4; i++) { sBodies[i].Root.transform.SetPositionAndRotation(Spot(i) + Quaternion.Euler(0, 180, 0) * sKit.Feet, Quaternion.Euler(0, 180, 0)); sBodies[i].Play(clip, 0.25f + i * 0.45f, 1); }
            yield return Shot("OwnClip"); foreach (var b in sBodies) b.Stand();
        }

        static IEnumerator Reaching()
        {
            var marks = new List<GameObject>(); Func<Body, Vector3, Vector3> of = (b, v) => b.Root.transform.TransformPoint(v - sKit.Feet); var off = new List<string>();
            Action<Vector3> mark = at => { var m = GameObject.CreatePrimitive(PrimitiveType.Sphere); UnityEngine.Object.DestroyImmediate(m.GetComponent<Collider>()); m.transform.position = at; m.transform.localScale = Vector3.one * 0.06f; marks.Add(m); };
            var goals = new[] { new Vector3(0.25f, 0.1f, 0.5f), new Vector3(0.55f, -0.2f, 0.1f), new Vector3(0.1f, -0.5f, 0.4f), new Vector3(0.3f, 0.35f, 0.1f) };
            for (var i = 0; i < 4; i++)
            {
                var b = sBodies[i]; Vector3 right = of(b, goals[i]), left = of(b, new Vector3(-goals[i].x - 0.05f, goals[i].y - 0.15f, goals[i].z)), foot = of(b, new Vector3(-0.1f, -1.25f, 0.35f)); mark(right); mark(left); mark(foot);
                var down = -b.Root.transform.up; var a = b.Reach("rig_right_shoulder", "rig_right_elbow", "rig_right_hand", right, down + b.Root.transform.right * 0.6f); var c = b.Reach("rig_left_shoulder", "rig_left_elbow", "rig_left_hand", left, down - b.Root.transform.right * 0.6f); var d = b.Reach("rig_left_hip", "rig_left_knee", "rig_left_foot", foot, b.Root.transform.forward);
                b.Look(right, 60); off.Add((Mathf.Max(a, Mathf.Max(c, d)) * 1000).ToString("F1"));
            }
            say("RIG hands and a foot off their goals, at most, mm: " + string.Join(", ", off.ToArray())); yield return Shot("Reach");
            foreach (var m in marks) UnityEngine.Object.Destroy(m); foreach (var b in sBodies) b.Stand();
        }

        // What the game draws of the player's own body, and ours in its place, under the game's own camera and arms.
        static IEnumerator OwnView()
        {
            var eyes = LynxCameraController.MainCamera; var own = UnityEngine.Object.FindObjectOfType<GrabController>().GetComponentsInChildren<Renderer>(true).Where(r => r is SkinnedMeshRenderer || r.name.Contains("ThrusterPack") || r.name.Contains("Visor")).ToArray(); say("RIG own camera: near " + eyes.nearClipPlane + ", view " + eyes.fieldOfView.ToString("F0") + ", layers " + eyes.cullingMask.ToString("X"));
            foreach (var r in own) say("RIG the game's own " + r.name + ": shown " + (r.enabled && r.gameObject.activeInHierarchy) + ", layer " + LayerMask.LayerToName(r.gameObject.layer) + ", shadows " + r.shadowCastingMode + ", at the eyes' " + eyes.transform.InverseTransformPoint(r.bounds.center).ToString("F2") + ", paint " + string.Join(", ", r.sharedMaterials.Select(m => m == null ? "none" : m.name).ToArray()));
            var off = own.Where(r => r.enabled && (r.name == "geo_suit" || r.name.Contains("ThrusterPack"))).ToArray(); var b = new Body(sKit, eyes.transform.position, eyes.transform.rotation); b.Hide(); var clock = System.Diagnostics.Stopwatch.StartNew(); Mesh mesh = Body.OwnView(sKit, 0.2f, null), bare = Body.OwnView(sKit, 0.2f, "Chestplate"); var took = clock.Elapsed.TotalMilliseconds / 2; mesh.bindposes = bare.bindposes = sKit.Rest.Select(r => r.inverse).ToArray();
            var part = new GameObject("own"); part.transform.SetParent(b.Root.transform, false); var skin = part.AddComponent<SkinnedMeshRenderer>(); skin.sharedMesh = mesh; skin.bones = b.Bones; skin.rootBone = b["rig_pelvis"]; skin.localBounds = new Bounds(Vector3.zero, Vector3.one * 5); skin.sharedMaterials = sKit.Paints; say("RIG own body: " + Enumerable.Range(0, mesh.subMeshCount).Sum(i => (int)mesh.GetIndexCount(i)) / 3 + " triangles of " + sKit.Tri.Length / 3 + ", made in " + took.ToString("F0") + " ms");
            sCamera.gameObject.SetActive(false); var lamp = sLight.transform.position; sLight.transform.position = eyes.transform.position + eyes.transform.up * 1.5f - eyes.transform.forward; sLight.intensity = 25;
            try
            {
                foreach (var r in off) r.enabled = false;
                // The chest plate hides the rest of the body. Without it; without it and with a rounder back; with it, but the body 10 cm further back.
                foreach (var way in new[] { new { N = "Bare", Mesh = bare, Spine = 0.4f, Back = 0f }, new { N = "Round", Mesh = bare, Spine = 0.6f, Back = 0f }, new { N = "Back", Mesh = mesh, Spine = 0.4f, Back = 0.1f } })
                {
                    skin.sharedMesh = way.Mesh;
                    foreach (var down in new[] { 45f, 65f, 85f }) { var until = Time.realtimeSinceStartup + 0.5f; var shot = false; while (Time.realtimeSinceStartup < until) { b.Trail(eyes.transform, down, way.Spine, way.Back); if (!shot && Time.realtimeSinceStartup > until - 0.25f) { shot = true; ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "suits-rigOwn" + way.N + down + ".png")); } yield return null; } }
                }
            }
            finally { foreach (var r in off) if (r != null) r.enabled = true; }
            UnityEngine.Object.Destroy(b.Root); UnityEngine.Object.Destroy(mesh); UnityEngine.Object.Destroy(bare); sCamera.gameObject.SetActive(true); sLight.transform.position = lamp; sLight.intensity = 150;
        }

        // Armpits and hips from close by: both arms straight up (the left one with a third of the turn in the collarbone), an arm across the chest, the knees drawn up. The same poses and views as offline.
        static IEnumerator Creases()
        {
            var lamp = sLight.transform.position; sLight.intensity = 20; Action<Body, string, Vector3, float> bend = (b, n, axis, turn) => b[n].rotation = Quaternion.AngleAxis(turn, b.Root.transform.TransformDirection(axis)) * b[n].rotation; Action<Body, string, string, Vector3> aim = (b, n, to, way) => b[n].rotation = Quaternion.FromToRotation(b[to].position - b[n].position, b.Root.transform.TransformDirection(way)) * b[n].rotation;
            Body up = sBodies[0], over = sBodies[1], tuck = sBodies[2]; foreach (var b in sBodies) { b.Stand(); b.Root.SetActive(false); }
            foreach (var right in new[] { true, false })
            {
                var s = right ? "rig_right_" : "rig_left_"; var k = right ? 1 : -1; var arm = up.Root.transform.InverseTransformVector(up[s + "elbow"].position - up[s + "shoulder"].position); var full = (Mathf.Atan2(1, 0.12f) - Mathf.Atan2(arm.y, k * arm.x)) * Mathf.Rad2Deg; var part = right ? 0 : full * 0.33f;
                bend(up, s + "collarbone", Vector3.forward, k * part); bend(up, s + "shoulder", Vector3.forward, k * (full - part)); aim(up, s + "elbow", s + "hand", new Vector3(k * 0.05f, 1, 0)); bend(tuck, s + "hip", Vector3.right, right ? -105 : -80); bend(tuck, s + "knee", Vector3.right, right ? 115 : 90);
            }
            bend(over, "rig_right_collarbone", Vector3.up, -30); aim(over, "rig_right_shoulder", "rig_right_elbow", new Vector3(-0.25f, -0.15f, 1)); aim(over, "rig_right_elbow", "rig_right_hand", new Vector3(-1, 0.25f, 0.12f)); bend(tuck, "rig_spine1", Vector3.right, 12); bend(tuck, "rig_spine2", Vector3.right, 12); foreach (var b in new[] { up, over, tuck }) b.Twist();
            var views = new[] { new { B = up, N = "UpFront", From = new Vector3(0, 1.4f, 1.35f), At = new Vector3(0, 1.42f, 0) }, new { B = up, N = "UpRight", From = new Vector3(0.62f, 1.28f, 0.85f), At = new Vector3(0.17f, 1.42f, 0) }, new { B = up, N = "UpLeft", From = new Vector3(-0.62f, 1.28f, 0.85f), At = new Vector3(-0.17f, 1.42f, 0) }, new { B = up, N = "UpBehind", From = new Vector3(0.62f, 1.28f, -0.95f), At = new Vector3(0.1f, 1.42f, 0) },
                new { B = over, N = "AcrossFront", From = new Vector3(0.35f, 1.55f, 1.1f), At = new Vector3(0.12f, 1.36f, 0.1f) }, new { B = over, N = "AcrossBehind", From = new Vector3(0.8f, 1.5f, -0.65f), At = new Vector3(0.18f, 1.4f, 0) }, new { B = tuck, N = "KneesRight", From = new Vector3(0.8f, 1.4f, 0.85f), At = new Vector3(0.1f, 0.95f, 0.1f) }, new { B = tuck, N = "KneesLeft", From = new Vector3(-0.8f, 1.4f, 0.85f), At = new Vector3(-0.1f, 0.95f, 0.1f) }, new { B = tuck, N = "KneesBehind", From = new Vector3(0.3f, 0.5f, -1.1f), At = new Vector3(0, 0.9f, 0) } };
            foreach (var v in views) { foreach (var b in sBodies) b.Root.SetActive(b == v.B); var t = v.B.Root.transform; sCamera.transform.position = t.TransformPoint(v.From); sCamera.transform.LookAt(t.TransformPoint(v.At), t.up); sLight.transform.position = sCamera.transform.position + t.up * 0.7f - sCamera.transform.right * 0.5f; yield return Shot("Crease" + v.N); }
            Home(); sLight.transform.position = lamp; sLight.intensity = 150; foreach (var b in sBodies) { b.Root.SetActive(true); b.Stand(); }
        }

        static IEnumerator Speed()
        {
            int sync = QualitySettings.vSyncCount, most = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; var clip = Clip.Read(Resource("test.clip"));
            IList<AnimationClip> clips = null; yield return Load<IList<AnimationClip>>(Clips + "anim_player_idle.fbx", c => clips = c);
            var stiff = Enumerable.Range(0, 4).Select(i => { var g = new GameObject("stiff"); g.transform.SetPositionAndRotation(Spot(i), Quaternion.Euler(0, 180, 0)); sCoop.Suits.Make(0, g.transform); return g; }).ToArray(); var watch = new System.Diagnostics.Stopwatch();
            foreach (var round in new[] { 1, 2 }) foreach (var what in new[] { "nobody", "4 stiff suits", "4 on bones, still", "4 on bones, our clip", "4 on bones, game clip" })
            {
                foreach (var g in stiff) g.SetActive(what == "4 stiff suits"); foreach (var b in sBodies) b.Root.SetActive(what.StartsWith("4 on"));
                var graphs = new List<PlayableGraph>();
                if (what.EndsWith("game clip")) foreach (var b in sBodies) { b.Animator.enabled = true; var g = PlayableGraph.Create(); var o = AnimationPlayableOutput.Create(g, "", b.Animator); o.SetSourcePlayable(AnimationClipPlayable.Create(g, clips[0])); g.Play(); graphs.Add(g); }
                yield return Steps.Seconds(0.4f); var ms = new List<float>(); var end = Time.realtimeSinceStartup + 2; double own = 0;
                while (Time.realtimeSinceStartup < end) { if (what.EndsWith("our clip")) { watch.Reset(); watch.Start(); foreach (var b in sBodies) b.Play(clip, Time.time % clip.Seconds, 1); own += watch.Elapsed.TotalMilliseconds; } yield return null; ms.Add(Time.unscaledDeltaTime * 1000); }
                ms.Sort(); say("RIG speed, " + what + ": " + ms.Count + " frames, average " + ms.Average().ToString("F2") + " ms, middle " + ms[ms.Count / 2].ToString("F2") + " ms" + (own > 0 ? ", our clips " + (own / ms.Count).ToString("F2") + " ms of it" : ""));
                foreach (var g in graphs) g.Destroy(); foreach (var b in sBodies) b.Animator.enabled = false;
            }
            foreach (var g in stiff) UnityEngine.Object.Destroy(g); foreach (var b in sBodies) { b.Root.SetActive(true); b.Stand(); } QualitySettings.vSyncCount = sync; Application.targetFrameRate = most;
        }

        // ---- Cutting

        static Texture2D sFlesh;
        static Material Wet(Color color, float smooth)
        {
            var m = new Material(sKit.Parts.First(p => p.Name.Contains("Bodysuit")).Materials[0]) { hideFlags = HideFlags.HideAndDontSave }; m.SetTexture("_NormalMap", null); m.SetTexture("_MaskMap", null); m.SetTexture("_BaseColorMap", null);
            m.DisableKeyword("_NORMALMAP"); m.DisableKeyword("_MASKMAP"); m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0); return m;
        }
        static Material Flesh()
        {
            if (sFlesh == null)
            {
                sFlesh = new Texture2D(256, 256, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave }; var p = new Color[256 * 256];
                for (var i = 0; i < p.Length; i++) { float x = i % 256 / 256f, y = i / 256 / 256f, n = Mathf.PerlinNoise(x * 9, y * 9) * 0.6f + Mathf.PerlinNoise(x * 31, y * 31) * 0.4f; p[i] = Color.Lerp(new Color(0.16f, 0.005f, 0.005f), new Color(0.55f, 0.09f, 0.06f), n); }
                sFlesh.SetPixels(p); sFlesh.Apply();
            }
            var m = Wet(Color.white, 0.75f); m.SetTexture("_BaseColorMap", sFlesh); return m;
        }

        static IEnumerator Work(Action job) { Exception error = null; var t = new Thread(() => { try { job(); } catch (Exception e) { error = e; } }) { IsBackground = true }; t.Start(); while (t.IsAlive) yield return null; if (error != null) throw new InvalidOperationException("on the second thread", error); }
        static P3[] Points(Vector3[] v) { var r = new P3[v.Length]; for (var i = 0; i < r.Length; i++) r[i] = new P3(v[i].x, v[i].y, v[i].z); return r; }

        // Three plane cuts on posed bodies, shown a little apart, and a hole that goes on moving with its leg.
        static IEnumerator Cuts()
        {
            var clip = Clip.Read(Resource("test.clip")); var flesh = Flesh(); var made = new List<GameObject>(); var clock = new System.Diagnostics.Stopwatch();
            var how = new[] { new { N = "waist", D = new P3(0.15f, 1, 0.1f), P = new P3(0, 1.08f, 0), A = 0.13f }, new { N = "neck", D = new P3(0, 1, 0.2f), P = new P3(0, 1.57f, 0), A = 0.16f }, new { N = "slant", D = new P3(0.8f, 1, 0.1f), P = new P3(0.05f, 1.2f, 0), A = 0.14f } };
            for (var i = 0; i < 3; i++)
            {
                var b = sBodies[i]; b.Play(clip, i * 0.4f, 0.5f); Vector3[] v, o; clock.Reset(); clock.Start(); b.Posed(out v, out o); var read = clock.Elapsed.TotalMilliseconds; clock.Reset(); clock.Start(); b.Posed(out v, out o); var again = clock.Elapsed.TotalMilliseconds;
                var h = how[i]; var d = h.D * (1 / h.D.Length); var wounds = new Body.Wound[2]; double cut = 0, dress = 0;
                yield return Work(() => { var t = System.Diagnostics.Stopwatch.StartNew(); var halves = Slicer.Cut(Points(v), sKit.Tri, d, P3.Dot(h.P, d), sKit.Starts); cut = t.Elapsed.TotalMilliseconds; for (var k = 0; k < 2; k++) wounds[k] = Body.Dress(sKit, halves[k], o, null, 0); dress = t.Elapsed.TotalMilliseconds - cut; });
                clock.Reset(); clock.Start();
                for (var k = 0; k < 2; k++) { var g = new GameObject("cut"); made.Add(g); g.transform.SetPositionAndRotation(b.Root.transform.position + b.Root.transform.TransformVector(new Vector3(d.X, d.Y, d.Z)) * (k == 0 ? h.A : -h.A), b.Root.transform.rotation); g.AddComponent<MeshFilter>().sharedMesh = Body.Build(sKit, wounds[k]); g.AddComponent<MeshRenderer>().sharedMaterials = sKit.Paints.Concat(new[] { flesh }).ToArray(); }
                say("RIG cut " + h.N + ": reading the pose " + read.ToString("F1") + " ms, a second time " + again.ToString("F1") + " ms, both on the main thread; cut " + cut.ToString("F1") + " and weights " + dress.ToString("F1") + " ms on a thread; new meshes " + clock.Elapsed.TotalMilliseconds.ToString("F1") + " ms; " + v.Length + " points"); b.Root.SetActive(false); b.Clear();
            }
            // The hole: a line in the thigh's own space, cut on the body at rest, so it comes out the same on every PC whatever the pose.
            var leg = sBodies[3]; leg.Play(clip, 0.2f, 1); var bone = sKit.Bone("rig_right_hip"); Vector3 hip = sKit.Rest[bone].GetColumn(3), knee = sKit.Rest[sKit.Bone("rig_right_knee")].GetColumn(3); var from = (hip + knee) / 2 + new Vector3(0.02f, 0.03f, 0.35f); Body.Wound hole = null; double took = 0;
            yield return Work(() => { var t = System.Diagnostics.Stopwatch.StartNew(); hole = Body.Dress(sKit, Slicer.Hole(Points(sKit.At), sKit.Tri, new P3(from.x, from.y, from.z), new P3(0, 0, -1), 0.7f, 0.035f, sKit.Starts), sKit.Out, null, bone); took = t.Elapsed.TotalMilliseconds; });
            clock.Reset(); clock.Start(); var worn = leg.Wear(Body.Build(sKit, hole), flesh, true); leg.Hide(); say("RIG hole at rest: " + took.ToString("F1") + " ms on a thread, new mesh " + clock.Elapsed.TotalMilliseconds.ToString("F1") + " ms, nothing read from the pose");
            yield return Shot("Cuts"); sCamera.transform.position = sStage + new Vector3(0, 0.35f, -2.9f); sCamera.transform.LookAt(sStage + new Vector3(0, -0.6f, 0)); yield return Shot("CutsAbove");
            foreach (var g in made) UnityEngine.Object.Destroy(g); foreach (var at in new[] { 0.2f, 0.9f }) { leg.Play(clip, at, 1); var thigh = leg["rig_right_hip"].position + (leg["rig_right_knee"].position - leg["rig_right_hip"].position) / 2; sCamera.transform.position = thigh + new Vector3(0.25f, 0.2f, -1.1f); sCamera.transform.LookAt(thigh); yield return Shot("Hole" + (at < 0.5f ? 1 : 2)); }
            Home(); UnityEngine.Object.Destroy(worn.gameObject); foreach (var s in leg.Skins) s.enabled = true; foreach (var s in leg.Hangers) s.enabled = true; foreach (var b in sBodies) { b.Root.SetActive(true); b.Stand(); }
        }

        // A limp body sawn in two at the waist: both halves go on being limp bodies, and no skin may stretch between them.
        static IEnumerator Halves()
        {
            foreach (var s in sBodies) s.Root.SetActive(false); var b = new Body(sKit, Spot(1) + new Vector3(0.6f, 0, 0), Quaternion.Euler(0, 200, 0)); b.Play(Clip.Read(Resource("test.clip")), 0.5f, 0.7f); b.GoLimp(20); b["rig_spine2"].GetComponent<Rigidbody>().AddForce(new Vector3(0, 0, 25), ForceMode.Impulse); yield return Steps.Seconds(0.6f);
            Rigidbody chest = b["rig_spine2"].GetComponent<Rigidbody>(), hips = b["rig_pelvis"].GetComponent<Rigidbody>(); var joint = b["rig_spine2"].GetComponent<ConfigurableJoint>(); bool[] up = b.With(chest, joint), down = b.With(hips, joint); say("RIG bones of the two halves: " + up.Count(x => x) + " and " + down.Count(x => x) + " of " + up.Length + ", shared " + up.Where((x, i) => x && down[i]).Count());
            Vector3[] v, o; b.Posed(out v, out o); var root = b.Root.transform; Vector3 middle = root.InverseTransformPoint((chest.position + hips.position) / 2), n = root.InverseTransformDirection(chest.position - hips.position).normalized; var skins = Enumerable.Range(0, sKit.Names.Length).Select(i => b.Bones[i].worldToLocalMatrix * root.localToWorldMatrix).ToArray(); var w = new Body.Wound[2]; double took = 0;
            yield return Work(() => { var t = System.Diagnostics.Stopwatch.StartNew(); var d = new P3(n.x, n.y, n.z); var h = Slicer.Cut(Points(v), sKit.Tri, d, P3.Dot(new P3(middle.x, middle.y, middle.z), d), sKit.Starts); w[0] = Body.Dress(sKit, h[0], o, up, sKit.Bone("rig_spine2")); w[1] = Body.Dress(sKit, h[1], o, down, sKit.Bone("rig_pelvis")); took = t.Elapsed.TotalMilliseconds; });
            var flesh = Flesh(); var worn = w.Select(x => b.Wear(Body.Build(sKit, x), flesh, false)).ToArray(); foreach (var r in worn) r.sharedMesh.bindposes = skins;   // the pose when it was read, not a frame or two later
            b.Hide(); UnityEngine.Object.Destroy(joint); b.Joints.Remove(joint); var apart = chest.position - hips.position; chest.AddForce(apart.normalized * 22 + new Vector3(6, 0, 0), ForceMode.Impulse); hips.AddForce(-apart.normalized * 22, ForceMode.Impulse); hips.AddTorque(new Vector3(0, 0, 3), ForceMode.Impulse); say("RIG halves ready in " + took.ToString("F1") + " ms on a thread");
            yield return Shot("Halves0"); yield return Steps.Seconds(0.8f); yield return Shot("Halves1"); yield return Steps.Seconds(1); yield return Shot("Halves2");
            for (var k = 0; k < 2; k++)
            {
                var now = new Mesh(); worn[k].BakeMesh(now); var p = now.vertices; var tri = w[k].Half.Skin; var most = 0f; var many = 0; yield return Work(() => { for (var i = 0; i < tri.Count; i += 3) for (var e = 0; e < 3; e++) { int a = tri[i + e], c = tri[i + (e + 1) % 3]; var longer = (p[a] - p[c]).magnitude - (w[k].At[a] - w[k].At[c]).magnitude; if (longer > most) most = longer; if (longer > 0.03f) many++; } });
                say("RIG half " + k + ": skin stretched by at most " + (most * 1000).ToString("F0") + " mm, " + many + " edges by more than 30 mm" + (most < 0.1f ? " PASS" : " FAIL"));
            }
            say("RIG the halves are " + Vector3.Distance(chest.position, hips.position).ToString("F2") + " m apart, joints apart at most " + (b.Apart() * 1000).ToString("F1") + " mm"); UnityEngine.Object.Destroy(b.Root); foreach (var s in sBodies) s.Root.SetActive(true);
        }

        // Every player's colours, a tool in the hand with its stickers, and the tool following the arm.
        static IEnumerator Dressed()
        {
            var end = Time.realtimeSinceStartup + 25; while (Time.realtimeSinceStartup < end && (!sCoop.Gear.Ready || Enumerable.Range(0, 4).Any(i => !sCoop.Suits.Ready(i)))) { if (!sCoop.Gear.Ready) sCoop.Gear.Update(sCoop.Suits.Prefab); yield return null; }
            var tools = new[] { Tool.Cutter, Tool.Grapple, Tool.Charge, Tool.Cutter }; var names = ToolStickers.All().Where(s => !s.Value.IsShiny).Select(s => s.Key).OrderBy(n => n, StringComparer.Ordinal).ToArray(); var held = new List<GameObject>(); var before = new List<Vector3>();
            for (var i = 0; i < 4; i++)
            {
                var b = sBodies[i]; b.Root.transform.SetPositionAndRotation(Spot(i) + Quaternion.Euler(0, 215, 0) * sKit.Feet, Quaternion.Euler(0, 215, 0)); b.Stand(); var like = new GameObject("like"); var suit = sCoop.Suits.Make(i, like.transform); var paints = suit.GetComponentsInChildren<MeshRenderer>(true).GroupBy(r => r.name).ToDictionary(g => g.Key, g => g.First().sharedMaterials); var matched = 0;
                for (var k = 0; k < sKit.Parts.Count; k++) if (paints.ContainsKey(sKit.Parts[k].Name)) { b.Skins[k].sharedMaterials = paints[sKit.Parts[k].Name]; matched++; }
                for (var k = 0; k < sKit.Hung.Count; k++) if (paints.ContainsKey(sKit.Hung[k].Name)) { b.Hangers[k].sharedMaterials = paints[sKit.Hung[k].Name]; matched++; } UnityEngine.Object.Destroy(like);
                // The tool goes where it is today, in front of a bent right arm; the arm goes there, and then the tool belongs to the hand.
                var place = new GameObject("place").transform; place.SetParent(b.Root.transform, false); place.localPosition = sCoop.Suits.Prefab.transform.localPosition; var tool = sCoop.Gear.Make(tools[i], place); Transform elbow = b["rig_right_elbow"], hand = b["rig_right_hand"]; var goal = elbow.position + b.Root.transform.forward * Vector3.Distance(elbow.position, hand.position); var off = b.Reach("rig_right_shoulder", "rig_right_elbow", "rig_right_hand", goal, -b.Root.transform.up); b.Twist();
                var shown = 0; var spots = sCoop.Gear.Spots(tools[i]); if (tool != null) { if (names.Length > 0) shown = ToolStickers.Put(tool, spots, spots.Select((s, n) => new { s.Place, Name = names[(n + i * 3) % names.Length] }).ToDictionary(p => p.Place, p => p.Name)); tool.transform.SetParent(hand, true); held.Add(tool); before.Add(hand.InverseTransformPoint(tool.transform.position)); }
                say("RIG player " + i + ": " + matched + " of " + (sKit.Parts.Count + sKit.Hung.Count) + " parts in their colours, " + tools[i] + " in hand " + (tool != null) + ", stickers " + shown + " of " + spots.Length + ", hand off its place " + (off * 1000).ToString("F1") + " mm");
            }
            yield return Shot("Dressed1"); for (var i = 0; i < 4; i++) { var b = sBodies[i]; var aim = b["rig_right_shoulder"].position + b.Root.transform.TransformDirection(new Vector3(0.1f + i * 0.08f, -0.25f + i * 0.17f, 0.42f)); b.Reach("rig_right_shoulder", "rig_right_elbow", "rig_right_hand", aim, -b.Root.transform.up + b.Root.transform.right * 0.5f); b.Look(aim + b.Root.transform.forward, 60); b.Twist(); }
            yield return Shot("Dressed2"); sCamera.transform.position = Spot(0) + new Vector3(0.2f, -0.2f, -1.3f); sCamera.transform.LookAt(sBodies[0]["rig_right_hand"].position); yield return Shot("DressedClose"); Home(); foreach (var h in held) UnityEngine.Object.Destroy(h); foreach (var b in sBodies) b.Stand();
        }

        // ---- Effects: only the graph is taken from the game's prefab, none of its scripts.

        static IEnumerator Effects()
        {
            // Not FX_Player_*: those are rings around the player's own view, and nothing in them reads the surface. Changed after the second run, so not seen in the game.
            var keys = new[] { Elemental + "FX_Fire_01.prefab", Elemental + "FX_Electricity_01.prefab", Elemental + "FX_Cryo_Shatter_01.prefab", Elemental + "FX_Cryo_01.prefab" }; var made = new List<GameObject>(); var clip = Clip.Read(Resource("test.clip")); var clock = new System.Diagnostics.Stopwatch();
            for (var i = 0; i < 4; i++)
            {
                GameObject from = null; yield return Load<GameObject>(keys[i], g => from = g); var graph = from.GetComponentInChildren<VisualEffect>(true); var b = sBodies[i]; b.Play(clip, i * 0.5f, 1); var g2 = new GameObject("effect"); g2.transform.SetParent(b.Root.transform, false); var fx = g2.AddComponent<VisualEffect>(); fx.visualEffectAsset = graph.visualEffectAsset; made.Add(g2);
                clock.Reset(); clock.Start(); var mesh = b.Baked(); PointCacheUtilities.SetVFXPointCacheFromMesh(fx, mesh); say("RIG effect " + graph.visualEffectAsset.name + ": takes a surface " + fx.HasTexture("PositionMap") + ", given ours in " + clock.Elapsed.TotalMilliseconds.ToString("F1") + " ms; its own size " + (fx.HasVector3("Size") ? fx.GetVector3("Size").ToString("F2") : "none"));
                if (!fx.HasTexture("PositionMap")) g2.transform.position = b["rig_spine2"].position; fx.Play();
            }
            yield return Steps.Seconds(0.5f); yield return Shot("Effects1"); yield return Steps.Seconds(1); yield return Shot("Effects2"); foreach (var g in made) UnityEngine.Object.Destroy(g);
            GameObject glass = null; yield return Load<GameObject>(Fx + "FX_ShatteredGlass_Helmet_01.prefab", g => glass = g); var shell = new GameObject("glass"); var n = 0;
            foreach (var r in glass.GetComponentsInChildren<MeshRenderer>(true)) { var p = new GameObject("piece"); p.transform.SetParent(shell.transform, false); p.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh; p.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials; n++; say("RIG glass: " + r.name + " " + r.GetComponent<MeshFilter>().sharedMesh.vertexCount + " points, size " + r.bounds.size.ToString("F2") + ", " + r.sharedMaterials[0].shader.name); }
            shell.transform.position = Spot(1) + new Vector3(0.6f, -0.1f, -1.4f); shell.transform.rotation = Quaternion.Euler(0, 180, 0); sCamera.transform.position = sStage + new Vector3(0, -0.1f, -3.2f); yield return Shot("Glass"); UnityEngine.Object.Destroy(shell); Home(); foreach (var b in sBodies) b.Stand();
        }

        static Texture2D Splat()
        {
            var t = new Texture2D(256, 256, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave }; var p = new Color[65536]; var random = new System.Random(3); var drops = Enumerable.Range(0, 46).Select(k => { var a = random.NextDouble() * 6.283; var d = Math.Pow(random.NextDouble(), 0.6) * 0.42; return new Vector3((float)(0.5 + Math.Cos(a) * d), (float)(0.5 + Math.Sin(a) * d), (float)(0.09 * (1.1 - d * 2.1) * (0.4 + random.NextDouble()))); }).ToArray();
            for (var i = 0; i < p.Length; i++) { float x = i % 256 / 256f, y = i / 256 / 256f, sum = 0; foreach (var d in drops) sum += d.z * d.z / ((x - d.x) * (x - d.x) + (y - d.y) * (y - d.y) + 0.00001f); p[i] = new Color(0.28f, 0.008f, 0.006f, Mathf.Clamp01((sum - 0.85f) * 3)); }
            t.SetPixels(p); t.Apply(); return t;
        }

        static IEnumerator Blood()
        {
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere); var round = ball.GetComponent<MeshFilter>().sharedMesh; UnityEngine.Object.Destroy(ball); var made = new List<UnityEngine.Object>(); var g = new GameObject("blood"); made.Add(g); var b = sBodies[1]; g.transform.position = b["rig_neck1"].position; g.transform.rotation = Quaternion.LookRotation(b.Root.transform.up + b.Root.transform.right);
            var ps = g.AddComponent<ParticleSystem>(); ps.Stop(); var main = ps.main; main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 1.6f); main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.06f); main.startLifetime = 30; main.maxParticles = 300; main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = 0; main.startRotation3D = true;
            var emit = ps.emission; emit.rateOverTime = 0; emit.SetBursts(new[] { new ParticleSystem.Burst(0, 120), new ParticleSystem.Burst(0.35f, 60), new ParticleSystem.Burst(0.7f, 40) }); var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 28; shape.radius = 0.04f; var slow = ps.limitVelocityOverLifetime; slow.enabled = true; slow.dampen = 0.03f; slow.limit = 0.05f;
            var hits = ps.collision; hits.enabled = true; hits.type = ParticleSystemCollisionType.World; hits.quality = ParticleSystemCollisionQuality.High; hits.dampen = 0.9f; hits.bounce = 0; var draw = g.GetComponent<ParticleSystemRenderer>(); draw.renderMode = ParticleSystemRenderMode.Mesh; draw.mesh = round; draw.material = Wet(new Color(0.3f, 0.006f, 0.005f), 0.93f); draw.alignment = ParticleSystemRenderSpace.World; ps.Play();
            Material smoke = null; yield return Load<Material>("Assets/Content/Art/FX/Materials/M_FX_Smoke_17.mat", m => smoke = m); var g3 = new GameObject("mist"); made.Add(g3); g3.transform.SetPositionAndRotation(sBodies[2]["rig_neck1"].position, Quaternion.LookRotation(Vector3.up + Vector3.right)); var mist = g3.AddComponent<ParticleSystem>(); mist.Stop(); var mm = mist.main; mm.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.7f); mm.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.5f); mm.startLifetime = 6; mm.startColor = new Color(0.35f, 0.01f, 0.01f, 0.5f); mm.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); var me = mist.emission; me.rateOverTime = 0; me.SetBursts(new[] { new ParticleSystem.Burst(0, 40) }); var red = new Material(smoke); if (red.HasProperty("_TintColor")) red.SetColor("_TintColor", new Color(0.4f, 0.01f, 0.01f, 0.35f)); g3.GetComponent<ParticleSystemRenderer>().material = red; mist.Play();
            // Draws nothing: the game's renderer has decals switched off. Stains have to be thin meshes (docs/design/player-rig.md, section 8).
            Material line = null; var key = "Assets/Content/Art/Structures/Kitbash/PartitionWallKit/Materials/RoomLine.mat"; yield return Load<Material>(key, m => line = m); var stain = new Material(line) { hideFlags = HideFlags.HideAndDontSave }; stain.SetTexture("_BaseColorMap", Splat()); say("RIG stain: " + stain.shader.name + " " + string.Join(" ", stain.shaderKeywords));
            var on = new GameObject("stain on the suit"); made.Add(on); on.transform.SetParent(sBodies[0]["rig_spine2"], false); on.transform.position = sBodies[0]["rig_spine2"].position + sBodies[0].Root.transform.forward * 0.3f; on.transform.rotation = Quaternion.LookRotation(-sBodies[0].Root.transform.forward); on.SetActive(false); var d1 = on.AddComponent<DecalProjector>(); d1.material = stain; d1.size = new Vector3(0.45f, 0.45f, 0.5f); on.SetActive(true);   // awake only once it has its material
            yield return Steps.Seconds(0.6f); yield return Shot("Blood1"); yield return Steps.Seconds(2); yield return Shot("Blood2");
            // And one on the nearest wall.
            var eyes = LynxCameraController.MainCamera.transform; var best = new RaycastHit(); var found = false; for (var i = 0; i < 60; i++) { RaycastHit hit; var dir = Quaternion.Euler(i * 47 % 120 - 60, i * 137.5f, 0) * Vector3.forward; if (Physics.Raycast(eyes.position, dir, out hit, 60, 1 | 1 << 27, QueryTriggerInteraction.Ignore) && hit.distance > 1.5f && (!found || hit.distance < best.distance)) { best = hit; found = true; } }
            say("RIG wall: " + (found ? best.collider.name + " at " + best.distance.ToString("F1") + " m, layer " + best.collider.gameObject.layer : "none"));
            if (found) { var w = new GameObject("stain on a wall"); made.Add(w); w.transform.SetPositionAndRotation(best.point + best.normal * 0.2f, Quaternion.LookRotation(-best.normal)); w.SetActive(false); var d2 = w.AddComponent<DecalProjector>(); d2.material = stain; d2.size = new Vector3(1.2f, 1.2f, 0.8f); w.SetActive(true); sCamera.transform.position = best.point + best.normal * 1.6f + Vector3.up * 0.4f; sCamera.transform.LookAt(best.point); var lit = sLight.transform.position; sLight.transform.position = sCamera.transform.position + Vector3.up * 0.5f; sLight.intensity = 20; yield return Shot("Wall"); sLight.transform.position = lit; sLight.intensity = 150; Home(); }
            foreach (var o in made) UnityEngine.Object.Destroy(o);
        }

        static IEnumerator Sounds()
        {
            var pcm = new short[24000]; for (var i = 0; i < pcm.Length; i++) pcm[i] = (short)(9000 * Math.Sin(i * 2 * Math.PI * (300 + i * 0.02) / 48000) * Math.Min(1, (pcm.Length - i) / 8000.0));
            var bank = OurBank.Make("ShipCoopTest", new[] { new OurSound { Name = "shipcoop_test_near", Pcm = pcm }, new OurSound { Name = "shipcoop_test_placed", Pcm = pcm, Reach = 40 } }, OurBank.PlayerBus); var memory = Marshal.AllocHGlobal(bank.Length); Marshal.Copy(bank, 0, memory, bank.Length); uint id;
            var result = AkSoundEngine.LoadBankMemoryCopy(memory, (uint)bank.Length, out id); Marshal.FreeHGlobal(memory); say("RIG our sound bank: " + result + ", " + bank.Length + " bytes"); if (result != AKRESULT.AK_Success) yield break;
            var source = new GameObject("ShipCoop sound"); source.transform.position = LynxCameraController.MainCamera.transform.position + LynxCameraController.MainCamera.transform.right * 2; source.AddComponent<AkGameObj>(); yield return null;
            foreach (var name in new[] { "shipcoop_test_near", "shipcoop_test_placed" })
            {
                float ended = -1, length = -1; var start = Time.realtimeSinceStartup; AkCallbackManager.EventCallback heard = (cookie, type, info) => { if (type == AkCallbackType.AK_EndOfEvent) ended = Time.realtimeSinceStartup - start; else if (type == AkCallbackType.AK_Duration) length = ((AkDurationCallbackInfo)info).fDuration; };
                var playing = AkSoundEngine.PostEvent(name, source, (uint)(AkCallbackType.AK_EndOfEvent | AkCallbackType.AK_Duration), heard, null); while (ended < 0 && Time.realtimeSinceStartup < start + 3) yield return null;
                say("RIG " + name + ": playing id " + playing + ", length " + length.ToString("F0") + " ms, ended after " + ended.ToString("F2") + " s" + (playing != 0 && length > 400 && ended > 0.3f ? " PASS" : " FAIL"));
            }
            UnityEngine.Object.Destroy(source);
        }

        // ---- Limp bodies

        static IEnumerator Limp()
        {
            // Which way round Unity counts a joint's limits.
            var reached = new float[2];
            for (var way = 0; way < 2; way++)
            {
                GameObject a = new GameObject("a"), c = new GameObject("c"); a.transform.position = sStage + new Vector3(0, 6, 0); c.transform.position = a.transform.position; var ra = a.AddComponent<Rigidbody>(); ra.isKinematic = true; var rc = c.AddComponent<Rigidbody>(); rc.useGravity = false; rc.inertiaTensor = Vector3.one * 0.1f; rc.maxAngularVelocity = 7; var j = c.AddComponent<ConfigurableJoint>(); j.connectedBody = ra; j.axis = Vector3.right; j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked; j.angularXMotion = ConfigurableJointMotion.Limited; j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Locked; j.lowAngularXLimit = new SoftJointLimit { limit = -10 }; j.highAngularXLimit = new SoftJointLimit { limit = 80 };
                var end = Time.time + 0.8f; while (Time.time < end) { rc.AddTorque(Vector3.right * (way == 0 ? 1 : -1) * 0.5f, ForceMode.Force); yield return new WaitForFixed(); } var angle = c.transform.eulerAngles.x; float turn; Vector3 axis; c.transform.rotation.ToAngleAxis(out turn, out axis); reached[way] = turn * Mathf.Sign(axis.x) * (turn > 180 ? 0 : 1); UnityEngine.Object.Destroy(a); UnityEngine.Object.Destroy(c);
            }
            Body.Other = Mathf.Abs(reached[0]) < Mathf.Abs(reached[1]); say("RIG joint limits -10 to 80: pushed one way " + reached[0].ToString("F0") + ", the other " + reached[1].ToString("F0") + ", so the other body is counted: " + Body.Other);
            var clip = Clip.Read(Resource("test.clip")); foreach (var b in sBodies) b.Root.SetActive(false); var limp = new List<Body>();
            for (var i = 0; i < 4; i++) { var b = new Body(sKit, Spot(i), Quaternion.Euler(0, 180, 0)); b.Play(clip, 0.3f + i * 0.4f, 1); b.GoLimp(new[] { 8f, 20f, 45f, 20f }[i]); foreach (var l in b.Limbs) l.drag = l.angularDrag = i == 0 ? 0.02f : 0.1f; limp.Add(b); }
            yield return null; sCamera.transform.position = sStage + new Vector3(0, -0.75f, -5.5f); limp[0]["rig_spine2"].GetComponent<Rigidbody>().AddForce(new Vector3(0, 0, 60), ForceMode.Impulse); limp[1]["rig_head"].GetComponent<Rigidbody>().AddForce(new Vector3(18, 0, 6), ForceMode.Impulse); limp[2]["rig_right_knee"].GetComponent<Rigidbody>().AddForce(new Vector3(0, 25, 10), ForceMode.Impulse); limp[3]["rig_spine2"].GetComponent<Rigidbody>().AddForceAtPosition(new Vector3(0, 0, 50), limp[3]["rig_right_shoulder"].position, ForceMode.Impulse);
            var begin = Time.time; var apart = new float[4]; var next = 0; var times = new[] { 0.3f, 0.9f, 2f, 4f, 7f }; var worst = 0f;
            while (next < times.Length)
            {
                yield return null; if (Time.time - begin > 3) foreach (var l in limp[3].Limbs) l.drag = l.angularDrag = 1; for (var i = 0; i < 4; i++) apart[i] = Mathf.Max(apart[i], limp[i].Apart()); worst = Mathf.Max(worst, Time.unscaledDeltaTime); if (Time.time - begin < times[next]) continue;
                say("RIG limp after " + times[next] + " s: energy " + string.Join(", ", limp.Select(b => b.Energy().ToString("F2")).ToArray()) + " J; fastest turning " + string.Join(", ", limp.Select(b => b.Limbs.Max(l => l.angularVelocity.magnitude).ToString("F1")).ToArray()) + " rad/s"); ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "suits-rigLimp" + next + ".png")); next++;
            }
            say("RIG limp: joints apart at most, mm: " + string.Join(", ", apart.Select(a => (a * 1000).ToString("F1")).ToArray()) + "; slowest frame " + (worst * 1000).ToString("F0") + " ms; weight " + limp[0].Limbs.Sum(l => l.mass)); foreach (var b in limp) UnityEngine.Object.Destroy(b.Root); Home(); foreach (var b in sBodies) b.Root.SetActive(true);
        }
        sealed class WaitForFixed { }   // our steps run once a frame; that is enough here

        // The game's own grapple, aimed by the game at a limp body in front of the player.
        static bool Stay() { return false; }

        static IEnumerator Grapple()
        {
            var eyes = LynxCameraController.MainCamera.transform; foreach (var s in sBodies) s.Root.SetActive(false); var masks = Main.Instance.MainSettings.RaycastSettings; var hands = UnityEngine.Object.FindObjectOfType<EquipmentController>(); AccessTools.Method(typeof(EquipmentController), "SetEquipment").Invoke(hands, new object[] { EquipmentController.Equipment.GrappleHook }); yield return Steps.Seconds(1.5f);
            var hook = UnityEngine.Object.FindObjectOfType<GrapplingHook>(); if (hook == null) { say("RIG no grapple found FAIL"); yield break; } say("RIG grapple: takes up to " + hook.MaxMass + " kg, medium from " + hook.MinMediumMass + ", reach " + hook.MaxDistance + " m");
            var b = new Body(sKit, eyes.position + eyes.forward * 6 + eyes.up * 0.5f, Quaternion.LookRotation(-eyes.forward, eyes.up)); b.Stand(); b.GoLimp(20); yield return Steps.Seconds(0.5f);
            sCamera.gameObject.SetActive(false); RaycastHit hit; var seen = Physics.Raycast(eyes.position, eyes.forward, out hit, 30, masks.GrappleValidLayerMask.value, QueryTriggerInteraction.Ignore); say("RIG ray from the eyes: " + (seen ? hit.collider.name + " of " + (hit.rigidbody == null ? "nothing" : hit.rigidbody.name) + " at " + hit.distance.ToString("F1") + " m, hookable " + AccessTools.Method(typeof(GrapplingHook), "IsValidHookable").Invoke(hook, new object[] { hit }) : "nothing"));
            say("RIG the game's own aim: " + (hook.HitRigidbody == null ? "nothing" : hook.HitRigidbody.name) + (hook.HitRigidbody != null && b.Limbs.Contains(hook.HitRigidbody) ? " PASS" : " FAIL"));
            var cutter = Resources.FindObjectsOfTypeAll<CuttingController>().FirstOrDefault(c => c.gameObject.scene.IsValid()); if (cutter != null && seen) { var way = AccessTools.Method(typeof(CuttingController), "TryGetValidTargetable"); var a = new object[] { hit, 9, null, false, false }; say("RIG the cutter would take it: " + way.Invoke(cutter, a)); }
            say("RIG not a ship part: " + (b.Root.GetComponentsInChildren<StructurePart>(true).Length == 0) + ", nothing the barge counts: " + (hit.collider != null && hit.collider.GetComponentInParent<EntityBlueprintComponent>() == null));
            ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "suits-rigGrapple0.png")); yield return Steps.Seconds(0.2f); var from = Vector3.Distance(eyes.position, b["rig_spine2"].position); // The game lets go in every frame in which the button isn't pressed, so letting go is switched off for the test.
            var letGo = AccessTools.Method(typeof(GrapplingHook), "OnGrappleReleased"); var hold = new Harmony("local.shipcoop.rigtest"); hold.Patch(letGo, new HarmonyMethod(typeof(Gallery), "Stay")); AccessTools.Method(typeof(GrapplingHook), "OnGrapplePressed").Invoke(hook, null); say("RIG hooked in the same frame: " + (hook.GrappledRigidbody == null ? "nothing" : hook.GrappledRigidbody.name)); yield return Steps.Seconds(0.3f); say("RIG hooked: " + (hook.GrappledRigidbody == null ? "nothing FAIL" : hook.GrappledRigidbody.name + (b.Limbs.Contains(hook.GrappledRigidbody) ? " PASS" : " FAIL")));
            var apart = 0f; var end = Time.time + 3; var shot = false; while (Time.time < end) { eyes.parent.Rotate(0, 12 * Time.deltaTime, 0, Space.World); apart = Mathf.Max(apart, b.Apart()); if (!shot && Time.time > end - 1.8f) { shot = true; ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "suits-rigGrapple1.png")); } yield return null; }
            say("RIG pulled about: from " + from.ToString("F2") + " m to " + Vector3.Distance(eyes.position, b["rig_spine2"].position).ToString("F2") + " m, moving " + b["rig_spine2"].GetComponent<Rigidbody>().velocity.magnitude.ToString("F2") + " m/s, joints apart at most " + (apart * 1000).ToString("F1") + " mm, still held " + (hook.GrappledRigidbody != null));
            ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "suits-rigGrapple2.png")); yield return Steps.Seconds(0.2f); hold.Unpatch(letGo, HarmonyPatchType.Prefix, "local.shipcoop.rigtest"); letGo.Invoke(hook, null); yield return Steps.Seconds(0.5f); say("RIG let go: " + (hook.GrappledRigidbody == null)); UnityEngine.Object.Destroy(b.Root); sCamera.gameObject.SetActive(true);
        }

        // The game's own left hand on a limp body within arm's reach.
        static IEnumerator Hand()
        {
            var eyes = LynxCameraController.MainCamera.transform; var hands = UnityEngine.Object.FindObjectOfType<GrabController>(); if (hands == null) { say("RIG no hands found FAIL"); yield break; } sCamera.gameObject.SetActive(false); foreach (var s in sBodies) s.Root.SetActive(false);
            var b = new Body(sKit, eyes.position + eyes.forward * 1.25f + eyes.up * 0.35f, Quaternion.LookRotation(-eyes.forward, eyes.up)); b.Stand(); b.GoLimp(20); yield return Steps.Seconds(0.5f);
            var info = AccessTools.Field(typeof(GrabController), "mClosestHitInfo").GetValue(hands); say("RIG the hand sees: " + (info == null ? "nothing" : string.Join(", ", AccessTools.GetDeclaredFields(info.GetType()).Select(f => f.Name + " " + f.GetValue(info)).ToArray())));
            var hit = info == null ? null : AccessTools.Field(info.GetType(), "hitRigidbody").GetValue(info) as Rigidbody; if (hit == null || !b.Limbs.Contains(hit)) { say("RIG the hand doesn't see the body FAIL"); UnityEngine.Object.Destroy(b.Root); sCamera.gameObject.SetActive(true); yield break; }
            AccessTools.Method(typeof(HandGrab), "ForceGrab").Invoke(hands.LeftHand, new[] { info, 3f }); yield return Steps.Seconds(0.3f); var held = hands.LeftHand.GrabbedRigidbody;   // the game's own way to hold without a button
            say("RIG the hand holds: " + (held == null ? "nothing FAIL" : held.name + (b.Limbs.Contains(held) ? " PASS" : " FAIL")) + ", state " + hands.LeftHand.CurrentHandState + ", weight ratio " + hands.LeftHand.GrabMassRatio.ToString("F2"));
            ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "suits-rigHand.png")); var apart = 0f; var end = Time.time + 1.5f; while (Time.time < end) { apart = Mathf.Max(apart, b.Apart()); yield return null; }
            say("RIG after 1.5 s in the hand: still held " + (hands.LeftHand.GrabbedRigidbody != null) + ", joints apart at most " + (apart * 1000).ToString("F1") + " mm"); AccessTools.Method(typeof(GrabController), "ReleaseHands").Invoke(hands, new object[] { true }); yield return Steps.Seconds(0.3f); UnityEngine.Object.Destroy(b.Root); sCamera.gameObject.SetActive(true);
        }
    }
}
