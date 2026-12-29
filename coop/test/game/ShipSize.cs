// Measures how big the stock Free Play ships are and how this PC copes with the biggest:
// load time, parts, size, frame times idle, during heavy cutting and after a big split. Test only (-Measure).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class ShipSize
    {
        static StructurePart[] InBay() { return Resources.FindObjectsOfTypeAll<StructurePart>().Where(p => p != null && p.gameObject.scene.IsValid() && p.gameObject.activeInHierarchy).ToArray(); }

        static Bounds Box(StructurePart[] parts)
        {
            var box = new Bounds(); var first = true;
            foreach (var p in parts)
                foreach (var r in p.GetComponentsInChildren<Renderer>())
                {
                    if (first) { box = r.bounds; first = false; } else box.Encapsulate(r.bounds);
                }
            return box;
        }

        static string V(Vector3 v) { return v.x.ToString("F0") + " x " + v.y.ToString("F0") + " x " + v.z.ToString("F0"); }

        public static IEnumerator Load(Coop coop, LevelAsset.LevelData level, int seed, Action<string> say, float[] took)
        {
            level.SetSeed = true; level.Seed = seed;
            var before = coop.Visit; var start = Time.realtimeSinceStartup;
            SceneLoader.Instance.TearDownAndLoadLevelAsync(level, new ShipPreview.OptionalCreateParams(), false);
            var limit = start + 240;
            while (coop.Visit == before || !coop.ShipReady || Game.Loading)
            {
                if (Time.realtimeSinceStartup > limit) { say("Ship didn't load in 240 s"); took[0] = -1; yield break; }
                yield return null;
            }
            took[0] = Time.realtimeSinceStartup - start;
        }

        static string Describe(Coop coop)
        {
            var parts = InBay();
            var box = Box(parts);
            var bodies = UnityEngine.Object.FindObjectsOfType<Rigidbody>().Length;
            var ids = parts.Where(p => p.EntityBlueprintComponent != null && p.EntityBlueprintComponent.LastKnownShipMemberID.IsValid()).Select(p => p.EntityBlueprintComponent.LastKnownShipMemberID.Value.Value).Distinct().Count();
            var entities = World.DefaultGameObjectInjectionWorld != null ? World.DefaultGameObjectInjectionWorld.EntityManager.UniversalQuery.CalculateEntityCount() : -1;
            var preview = ModuleService.Instance != null ? ModuleService.Instance.CurrentShipPreview : null;
            return (preview != null ? "\"" + preview.ShipName + "\" seed " + preview.Seed + ", " : "") + "ship " + (coop.Level != null ? coop.Level.Ship : "?") +
                   ": " + parts.Length + " parts, " + ids + " ship member ids, " + bodies + " rigidbodies, " + entities + " ECS entities, size " + V(box.size) + " m centred at " + V(box.center);
        }

        // Frame times over some seconds while something runs.
        internal static IEnumerator Frames(float seconds, List<float> into)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) { yield return null; into.Add(Time.unscaledDeltaTime * 1000); }
        }

        internal static string Sum(string what, List<float> ms)
        {
            if (ms.Count == 0) return what + ": no frames";
            var sorted = ms.OrderBy(m => m).ToList();
            var avg = ms.Average();
            return what + ": " + ms.Count + " frames, average " + avg.ToString("F1") + " ms (" + (1000 / avg).ToString("F0") + " fps), 95th " + sorted[(int)(sorted.Count * 0.95f)].ToString("F1") +
                   " ms, worst " + sorted.Last().ToString("F0") + " ms, hitches over 50 ms " + ms.Count(m => m > 50) + ", over 100 ms " + ms.Count(m => m > 100) + ". Split: " + Timing.Average();
        }

        internal static void Split(StructurePart part, System.Random random)
        {
            var mesh = part.Shatterable.GetMesh();
            var middle = part.transform.TransformPoint(mesh.bounds.center);
            var normal = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f).normalized;
            var tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var info = new SplitInfo(new[] { new Plane(normal, middle) }, 0.02f, middle, new ForceInfo(0.5f, ForceMode.VelocityChange), ForceInfo.None, Vector3.zero, VaporizationInfo.None, new[] { tangent });
            Main.EventSystem.Post(RequestHierarchySplitEvent.GetEvent(part, info));
        }

        internal static StructurePart[] Cuttable()
        {
            return InBay().Where(p => p.CuttingTargetable != null && p.CuttingTargetable.IsCuttable && p.Shatterable != null && p.Shatterable.IsInitialized && p.Shatterable.GetMesh() != null).ToArray();
        }

        public static int Only = -1;
        public static bool Two;   // also a second copy of the ship stacked above the first

        static int Salvaged() { var s = World.DefaultGameObjectInjectionWorld.GetExistingSystem<SalvageableSystem>(); return s == null ? -1 : s.SalvagedSalvageables.Count; }

        static string Counts()
        {
            var parts = InBay();
            return parts.Length + " parts, " + parts.Where(p => p.EntityBlueprintComponent != null && p.EntityBlueprintComponent.LastKnownShipMemberID.IsValid()).Select(p => p.EntityBlueprintComponent.LastKnownShipMemberID.Value.Value).Distinct().Count() + " distinct ship member ids, " +
                   UnityEngine.Object.FindObjectsOfType<Rigidbody>().Length + " rigidbodies, " + World.DefaultGameObjectInjectionWorld.EntityManager.UniversalQuery.CalculateEntityCount() + " ECS entities";
        }

        // Cuts parts that match, one every so often, while timing frames.
        static IEnumerator CutWhere(Func<StructurePart, bool> where, int count, float every, System.Random random, List<float> into)
        {
            var parts = Cuttable().Where(where).ToArray();
            var end = Time.realtimeSinceStartup + count * every + 4;
            var next = 0f; var made = 0;
            while (Time.realtimeSinceStartup < end)
            {
                if (made < count && parts.Length > 0 && Time.realtimeSinceStartup >= next)
                {
                    var part = parts[(int)((long)made * parts.Length / Math.Min(count, parts.Length))];
                    try { if (part != null && part.Shatterable != null && part.Shatterable.GetMesh() != null) Split(part, random); } catch (Exception) { }
                    made++; next = Time.realtimeSinceStartup + every;
                }
                yield return null; into.Add(Time.unscaledDeltaTime * 1000);
            }
        }

        static IEnumerator TwoShips(Coop coop, System.Random random, Action<string> say)
        {
            var a = Box(InBay());
            say("MEASURE two ships: ship A alone: " + Counts() + ", box min " + V(a.min) + " max " + V(a.max));
            var start = Time.realtimeSinceStartup;
            var bytes = Game.WriteLayout(ModuleService.Instance.CurrentShipPreview);
            var reading = ShipPreview.CreateFromStreamAsync(new LynxBinaryReader(new System.IO.MemoryStream(bytes)));
            while (!reading.IsCompleted) yield return null;
            if (reading.IsFaulted || reading.Result == null) { say("MEASURE two ships: reading the copy failed: " + reading.Exception); yield break; }
            var copy = reading.Result;
            var spawn = ModuleService.Instance.CurrentSpawnPoint;
            if (spawn == null) { say("MEASURE two ships: no spawn point"); yield break; }
            var at = spawn.ToRigidTransform();
            var lift = a.size.y + 10;
            at.pos.y += lift;
            say("MEASURE two ships: spawning B " + lift.ToString("F0") + " m above A with ShipPreview.SpawnModuleWithoutSaveDataAsync, copy read in " + (Time.realtimeSinceStartup - start).ToString("F1") + " s");
            var root = Entity.Null;
            System.Threading.Tasks.Task<bool> spawning = null;
            try { spawning = copy.SpawnModuleWithoutSaveDataAsync(at, e => root = e, p => { }); }
            catch (Exception e) { say("MEASURE two ships: spawn threw " + e); yield break; }
            var limit = Time.realtimeSinceStartup + 180;
            while (!spawning.IsCompleted && Time.realtimeSinceStartup < limit) yield return null;
            say("MEASURE two ships: spawn " + (spawning.IsCompleted ? (spawning.IsFaulted ? "FAILED " + spawning.Exception : "finished, result " + spawning.Result) : "timed out") + " after " + (Time.realtimeSinceStartup - start).ToString("F1") + " s, root " + (root == Entity.Null ? "none" : "set"));
            if (!spawning.IsCompleted || spawning.IsFaulted) yield break;
            ILynxAsyncHandle joint = null;
            try { joint = ShipRandomizationHelper.JointAllScenePartsAsync(Main.Instance.MainSettings.HierarchySettings.JointabilityInfoRef); }
            catch (Exception e) { say("MEASURE two ships: jointing threw " + e.Message); }
            while (joint != null && !joint.IsDone && Time.realtimeSinceStartup < limit) yield return null;
            say("MEASURE two ships: B ready after " + (Time.realtimeSinceStartup - start).ToString("F1") + " s total, jointing " + (joint == null ? "skipped" : joint.IsSuccessful ? "ok" : "not ok"));
            yield return Steps.Seconds(5);
            var cut = a.max.y + 5;
            Func<StructurePart, bool> onA = p => p != null && p.transform.position.y < cut, onB = p => p != null && p.transform.position.y >= cut;
            var both = InBay();
            var countA = both.Count(onA);
            var b = Box(both.Where(onB).ToArray());
            say("MEASURE two ships: both: " + Counts() + "; parts above A " + both.Count(onB) + ", B box min " + V(b.min) + " max " + V(b.max) + ", ModuleService current ship is " + (ModuleService.Instance.CurrentShipPreview == copy ? "B" : "still A"));

            var idle = new List<float>();
            yield return Frames(10, idle);
            say("MEASURE two ships: " + Sum("Idle", idle));
            var ms = new List<float>();
            yield return CutWhere(onA, 80, 0.1f, random, ms);
            say("MEASURE two ships: " + Sum("80 cuts on A, 10 a second", ms));
            ms = new List<float>();
            yield return CutWhere(onB, 80, 0.1f, random, ms);
            say("MEASURE two ships: " + Sum("80 cuts on B, 10 a second", ms));
            // Three people cutting, one cut a second each, in different places: 45 cuts over 15 s.
            ms = new List<float>();
            coop.StartCoroutine(CutWhere(p => onA(p) && p.transform.position.x < -10, 15, 1f, new System.Random(1), new List<float>()));
            coop.StartCoroutine(CutWhere(p => onA(p) && p.transform.position.x >= -10, 15, 1f, new System.Random(2), new List<float>()));
            coop.StartCoroutine(CutWhere(onB, 15, 1f, new System.Random(3), new List<float>()));
            yield return Frames(19, ms);
            say("MEASURE two ships: " + Sum("3 cutters at 1 cut a second each (2 on A, 1 on B)", ms));

            // Pieces of B drifting into A, then B's salvage: send some loose B pieces to the barge and processors.
            var now = InBay();
            say("MEASURE two ships: parts inside the box of A now " + now.Count(p => a.Contains(p.transform.position)) + " (A alone had " + countA + "), parts above A " + now.Count(onB));
            var loose = now.Where(p => onB(p)).Select(p => p.GetComponentInParent<Rigidbody>()).Where(r => r != null && !r.isKinematic).Distinct().Take(6).ToArray();
            var targets = new List<Vector3>();
            foreach (var t in UnityEngine.Object.FindObjectsOfType<Transform>()) if (t.name == "Barge Target" || t.name == "Processor Indicator Left" || t.name == "Furnace Indicator Right") targets.Add(t.position);
            var before = Salvaged();
            for (var i = 0; i < loose.Length && targets.Count > 0; i++)
            {
                var r = loose[i]; var to = targets[i % targets.Count];
                r.position = to + (to.y < -20 ? Vector3.up * 2 : Vector3.zero);
                r.velocity = (to.y < -20 ? Vector3.down : (to.x < 0 ? Vector3.left : Vector3.right)) * 8;
            }
            yield return Steps.Seconds(10);
            say("MEASURE two ships: salvaged count " + before + " -> " + Salvaged() + " after sending " + loose.Length + " loose B pieces to " + targets.Count + " targets (barge, processor, furnace)");
        }   // a level to go straight to, skipping the survey
        public static IEnumerator Run(Coop coop, List<LevelAsset.LevelData> levels, Action<string> say)
        {
            SceneLoader.Instance.LoadScreenToggleEnabled = false;
            say("MEASURE PC: " + SystemInfo.processorType + " (" + SystemInfo.processorCount + " threads), " + SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsMemorySize + " MB), RAM " + SystemInfo.systemMemorySize + " MB, screen " + Screen.width + "x" + Screen.height + ", quality " + QualitySettings.GetQualityLevel());
            var took = new float[1];
            var biggest = -1; var most = 0;
            for (var i = 0; i < levels.Count; i++)
            {
                if (Only >= 0) { biggest = Only; break; }
                yield return Load(coop, levels[i], 1, say, took);
                if (took[0] < 0) continue;
                yield return Steps.Seconds(3);
                var count = InBay().Length;
                say("MEASURE level " + i + ": loaded in " + took[0].ToString("F1") + " s, " + Describe(coop));
                if (count > most) { most = count; biggest = i; }
            }
            if (biggest < 0) yield break;

            var random0 = new System.Random(7);
            say("MEASURE biggest is level " + biggest + "; loading it again for the frame tests");
            yield return Load(coop, levels[biggest], 1, say, took);
            say("MEASURE reload took " + took[0].ToString("F1") + " s");
            yield return Steps.Seconds(5);
            var player = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            var box = Box(InBay());
            say("MEASURE player at " + V(player) + ", ship box min " + V(box.min) + " max " + V(box.max));
            foreach (var go in UnityEngine.Object.FindObjectsOfType<Transform>().Where(t => t.parent == null && t.gameObject.scene.IsValid() && System.Text.RegularExpressions.Regex.IsMatch(t.name, "Barge|Processor|Furnace|Bay|Hab|Kill|Bounds|Boundary", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).Take(20))
            {
                var colliders = go.GetComponentsInChildren<Collider>(); var b = new Bounds(go.position, Vector3.zero);
                foreach (var c in colliders) b.Encapsulate(c.bounds);
                say("MEASURE landmark " + go.name + " at " + V(go.position) + ", box " + V(b.size) + " centred " + V(b.center));
            }

            if (Two) { yield return TwoShips(coop, random0, say); say("MEASURE done"); yield break; }
            var idle = new List<float>();
            yield return Frames(10, idle);
            say("MEASURE " + Sum("Idle in the bay", idle));

            // Heavy cutting: 80 cuts spread over the ship, one every 0.1 s.
            var random = new System.Random(7);
            var cutting = new List<float>();
            var parts = Cuttable();
            var before = InBay().Length;
            var done = false;
            coop.StartCoroutine(Frames(12, cutting));
            for (var i = 0; i < 80 && i < parts.Length; i++)
            {
                var part = parts[(int)((long)i * parts.Length / Math.Min(80, parts.Length))];
                if (part != null && part.Shatterable != null && part.Shatterable.GetMesh() != null) Split(part, random);
                yield return Steps.Seconds(0.1f);
            }
            done = true;
            yield return Steps.Seconds(5);
            say("MEASURE " + Sum("Heavy cutting (80 cuts in 8 s)", cutting) + ". Parts " + before + " -> " + InBay().Length + (done ? "" : ""));

            // A big split: the largest cuttable part, cut through its middle.
            StructurePart large = null; var largest = 0f;
            foreach (var p in Cuttable())
            {
                try { var s = Vector3.Scale(p.Shatterable.GetMesh().bounds.size, p.transform.lossyScale).sqrMagnitude; if (s > largest) { largest = s; large = p; } } catch (Exception) { }
            }
            if (large != null)
            {
                var size = V(Vector3.Scale(large.Shatterable.GetMesh().bounds.size, large.transform.lossyScale));
                var name = large.name;
                var after = new List<float>();
                var parts0 = InBay().Length;
                Split(large, random);
                yield return Frames(6, after);
                say("MEASURE " + Sum("After splitting the largest part (" + name + ", " + size + " m)", after) + ". Parts " + parts0 + " -> " + InBay().Length);
            }
            say("MEASURE done");
        }
    }
}
