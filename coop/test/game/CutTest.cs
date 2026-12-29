// Can one PC's cuts be made again on another and give the same pieces? Answers that on a single PC:
// cuts up a ship, loads the same ship again, makes the recorded cuts there, and compares.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class CutTest
    {
        static readonly List<string> sProblems = new List<string>();

        public static IEnumerator Run(Coop coop, List<LevelAsset.LevelData> levels, string folder, Action<string> say)
        {
            Cutting.Problem = text => { sProblems.Add(text); if (sProblems.Count <= 20) say("Problem: " + text); };
            var level = coop.Level;

            // ---- The host's side
            var host = NameAll(null, say);
            var strangers = Strangers();
            var made = new List<byte[]>();
            Cutting.Done = splits => made.Add(new CutsDone { Visit = level.Visit, Step = made.Count + 1, Splits = splits }.ToBytes());
            var random = new System.Random(1);
            yield return Cut(random, 60, false, 0.1f);
            say("After 60 cuts: " + Count(made));
            yield return Cut(random, 30, false, 0);          // all at once, pieces of pieces included
            say("After 30 at once: " + Count(made));
            yield return Cut(random, 15, true, 0.1f);        // the game's own random shatter lines
            yield return Steps.Seconds(3);
            say("After 15 shatters: " + Count(made) + ", largest message " + made.Max(m => m.Length) + " bytes, " + made.Sum(m => m.Length) + " in all");
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "shot-1.png"));
            yield return Steps.Seconds(1);
            say("Parts the mod can't name: " + strangers.Count + " before, " + Strangers().Count + " after. New: " + string.Join(", ", Strangers().Except(strangers).Take(10).ToArray()));
            var hostGroups = Groups();
            var hostNames = new HashSet<ulong>(Cutting.All().Select(p => p.Key));

            // ---- The same ship again, as a joining player would load it
            Cutting.Done = null;
            Cutting.Forget();
            var reading = ShipPreview.CreateFromStreamAsync(new LynxBinaryReader(new MemoryStream(level.Layout)));
            while (!reading.IsCompleted) yield return null;
            if (reading.IsFaulted) throw reading.Exception;
            var before = coop.Visit;
            SceneLoader.Instance.TearDownAndLoadLevelWithShipPreviewAsync(levels.First(l => l.StartingShipRef.AssetGUID == level.Ship), reading.Result, level.HabStart);
            while (coop.Visit == before || !coop.ShipReady || Game.Loading) yield return null;
            yield return Steps.Seconds(2);

            // ---- The joining player's side
            NameAll(host, say);
            Cutting.OnlyOurs = true;
            var row = new Row(level.Visit);
            var waiting = new Dictionary<ulong, Split>();
            int same = 0, different = 0, missing = 0, extra = 0;
            Cutting.Done = splits =>
            {
                foreach (var split in splits)
                {
                    Split want;
                    if (!waiting.TryGetValue(split.Part, out want)) { extra++; continue; }
                    waiting.Remove(split.Part);
                    if (split.Pieces.Length == want.Pieces.Length && split.Pieces.Zip(want.Pieces, (a, b) => a.Like(b)).All(ok => ok)) { same++; continue; }
                    if (++different <= 10) say("Different pieces: " + Describe(want.Pieces) + " became " + Describe(split.Pieces));
                }
            };
            foreach (var message in made)
            {
                var done = CutsDone.From(message);
                if (!row.Take(done.Visit, done.Step)) throw new Exception("Step " + done.Step + " refused");
                foreach (var split in done.Splits) { if (Cutting.Make(split)) waiting[split.Part] = split; else missing++; }
                for (var i = 0; i < 4; i++) yield return null;
            }
            yield return Steps.Seconds(3);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "shot-2.png"));
            yield return Steps.Seconds(1);

            say("Cuts made again: " + same + " gave the same pieces, " + different + " gave different pieces, " + waiting.Count + " did nothing, " + missing + " had no part to cut, " + extra + " weren't asked for");
            var names = new HashSet<ulong>(Cutting.All().Select(p => p.Key));
            say("Parts at the end: " + hostNames.Count + " and " + names.Count + ", " + hostNames.Intersect(names).Count() + " on both");
            // Compares which parts are still joined, whatever the groups themselves are called.
            var groups = Groups();
            var shared = hostGroups.Keys.Where(groups.ContainsKey).ToArray();
            var whole = shared.GroupBy(n => hostGroups[n]).Count(g => g.Select(n => groups[n]).Distinct().Count() == 1 && shared.Count(n => groups[n] == groups[g.First()]) == g.Count());
            say("Joined groups: " + shared.Select(n => hostGroups[n]).Distinct().Count() + " and " + shared.Select(n => groups[n]).Distinct().Count() + ", " + whole + " exactly the same");
            say("Problems: " + sProblems.Count);
            Cutting.OnlyOurs = false;
        }

        static string Count(List<byte[]> made)
        {
            var splits = made.SelectMany(m => CutsDone.From(m).Splits).ToArray();
            return splits.Length + " splits in " + made.Count + " steps, " + splits.Sum(s => s.Pieces.Length) + " pieces";
        }

        static string Describe(Piece[] pieces)
        {
            return pieces.Length + " [" + string.Join("; ", pieces.Take(4).Select(p => p.Center.X.ToString("F3") + " " + p.Center.Y.ToString("F3") + " " + p.Center.Z.ToString("F3") + " size " + p.Size.X.ToString("F3") + " " + p.Size.Y.ToString("F3") + " " + p.Size.Z.ToString("F3")).ToArray()) + "]";
        }

        static StructurePart[] InBay() { return Resources.FindObjectsOfTypeAll<StructurePart>().Where(p => p.gameObject.scene.IsValid()).ToArray(); }

        static Part[] NameAll(Part[] host, Action<string> say)
        {
            Cutting.Forget();
            var objects = InBay().Where(p => p.EntityBlueprintComponent != null && p.EntityBlueprintComponent.LastKnownShipMemberID.IsValid()).ToArray();
            var parts = objects.Select(o =>
            {
                var p = o.transform.position;
                return new Part { Id = o.EntityBlueprintComponent.LastKnownShipMemberID.Value.Value, X = p.x, Y = p.y, Z = p.z };
            }).ToArray();
            var names = host == null ? PartNames.Host(parts) : PartNames.Join(host, parts);
            for (var i = 0; i < objects.Length; i++) if (names[i] != 0) Cutting.Name(objects[i], names[i]);
            say("Named " + names.Count(n => n != 0) + " of " + parts.Length + " parts, " + (parts.Length - parts.Select(p => p.Id).Distinct().Count()) + " share an id with another");
            return parts;
        }

        static HashSet<string> Strangers()
        {
            return new HashSet<string>(InBay().Where(p => Cutting.NameOf(p) == 0).Select(p => p.name + " " + p.GetInstanceID()));
        }

        static Dictionary<ulong, Entity> Groups()
        {
            var groups = new Dictionary<ulong, Entity>();
            foreach (var part in Cutting.All())
            {
                EntityManager manager;
                Entity entity;
                if (part.Value.TryGetEntity(out manager, out entity) && manager.HasComponent<HierarchyMember>(entity)) groups[part.Key] = manager.GetComponentData<HierarchyMember>(entity).Parent;
            }
            return groups;
        }

        // Cuts parts spread over the whole ship through the middle, at a random angle.
        static IEnumerator Cut(System.Random random, int count, bool shatter, float pause)
        {
            var parts = Cutting.All().Select(p => p.Value).Where(p => p.CuttingTargetable != null && p.CuttingTargetable.IsCuttable && p.Shatterable != null && p.Shatterable.IsInitialized && p.Shatterable.GetMesh() != null).ToArray();
            for (var i = 0; i < count && i < parts.Length; i++)
            {
                var part = parts[(int)((long)i * parts.Length / Math.Min(count, parts.Length))];
                if (part == null) continue;   // an earlier cut carried on into it
                var middle = part.transform.TransformPoint(part.Shatterable.GetMesh().bounds.center);
                var normal = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f).normalized;
                var tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var info = new SplitInfo(new[] { new Plane(normal, middle) }, 0.02f, middle, new ForceInfo(0.5f, ForceMode.VelocityChange), ForceInfo.None, Vector3.zero, VaporizationInfo.None, new[] { tangent });
                if (shatter && !ShatterableComponent.GetShatterInfo(part.Shatterable, normal, middle, VaporizationInfo.None, out info, false)) continue;
                Main.EventSystem.Post(RequestHierarchySplitEvent.GetEvent(part, info));
                if (pause > 0) yield return Steps.Seconds(pause);
            }
            yield return Steps.Seconds(1);
        }
    }
}
