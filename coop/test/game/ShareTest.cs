// Takes a shared ship apart by itself, then writes down how it ended up, so that two PCs can be compared.
// No keyboard or mouse: everything goes through the same game code that the tools use.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class ShareTest
    {
        static StructurePart[] Parts(Func<StructurePart, bool> want) { return Cutting.All().Select(p => p.Value).Where(p => p.CuttingTargetable != null && p.Shatterable != null && p.Shatterable.IsInitialized && p.Shatterable.GetMesh() != null && want(p)).ToArray(); }

        public static T[] Spread<T>(T[] all, int count, int offset) { return Enumerable.Range(0, Math.Min(count, all.Length)).Select(i => all[(int)(((long)i * all.Length / count + offset) % all.Length)]).ToArray(); }

        // The cutter's own route, so a joining player's cut becomes a request.
        public static void Cut(StructurePart part, System.Random random)
        {
            var middle = part.transform.TransformPoint(part.Shatterable.GetMesh().bounds.center);
            var normal = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f).normalized;
            var tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            part.CuttingTargetable.Split(new[] { new Plane(normal, middle) }, new ForceInfo(0.5f, ForceMode.VelocityChange), 0.02f, middle, normal, tangent, ForceInfo.None, Vector3.zero, 100, VaporizationInfo.None, new[] { tangent });
        }

        public static IEnumerator Act(Coop coop, int seed, Action<string> say)
        {
            var random = new System.Random(seed);
            var cuts = 0;
            foreach (var part in Spread(Parts(p => p.CuttingTargetable.IsCuttable), 25, seed * 7))
            {
                if (part == null || part.CuttingTargetable == null || !EntityBlueprintComponent.IsValid(part.EntityBlueprintComponent)) continue;
                Cut(part, random);
                cuts++;
                yield return Steps.Seconds(0.2f);
            }
            say("Made " + cuts + " cuts. " + coop.Share.Summary());

            // Pull parts loose, as a hard yank with the grapple does.
            var broken = 0;
            foreach (var part in Spread(Cutting.All().Select(p => p.Value).Where(p => p.BreakableJoint != null).ToArray(), 8, seed * 3))
            {
                if (part == null || part.BreakableJoint == null || !EntityBlueprintComponent.IsValid(part.EntityBlueprintComponent)) continue;   // gone by now
                var commands = new EntityCommandBuffer(Allocator.TempJob);
                try { part.BreakableJoint.BreakAllJoints(BreakableJointComponent.ForceAppliedBy.Grapple, commands); commands.Playback(part.EntityManager); broken++; }
                finally { commands.Dispose(); }
                yield return Steps.Seconds(0.2f);
            }
            say("Pulled " + broken + " parts loose. " + coop.Share.Summary());

            var burned = 0;
            foreach (var part in Spread(Cutting.All().Where(p => coop.Share.GroupSize(p.Key) > 0 && coop.Share.GroupSize(p.Key) <= 5).ToArray(), 6, seed * 11))   // melting takes the whole group
            {
                if (part.Value == null) continue;
                var melt = coop.Share.Melt(part.Value, 0.5f);
                while (melt.MoveNext()) yield return melt.Current;
                burned++;
                yield return Steps.Seconds(0.3f);
            }
            yield return Steps.Seconds(2);
            say("Burned " + burned + " parts. " + coop.Share.Summary());

            // Throw some loose groups.
            var thrown = 0;
            var bodies = Cutting.All().Select(p => p.Value.GetComponentInParent<Rigidbody>()).Where(b => b != null && !b.isKinematic && b.mass < 2000).Distinct().ToArray();
            foreach (var body in Spread(bodies, 12, seed * 5))
            {
                if (body == null) continue;
                Holding.Throw(body, new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f).normalized * 2, body.worldCenterOfMass, ForceMode.VelocityChange);
                thrown++;
                yield return Steps.Seconds(0.2f);
            }
            say("Threw " + thrown + " of " + bodies.Length + " loose groups. " + coop.Share.Summary());
        }

        public static void Save(Coop coop, string file, Action<string> say)
        {
            if (coop.Share.Follows) say(coop.Share.Trouble());
            var lines = coop.Share.Snapshot();
            File.WriteAllLines(file, lines);
            // Enough in the log to compare two PCs without sending the file.
            var names = lines.Select(l => l.Split(' ')).OrderBy(w => w[0], StringComparer.Ordinal).ToArray();
            var sum = 17UL;
            foreach (var w in names) foreach (var c in w[0] + w[1]) sum = unchecked((sum ^ c) * 1099511628211UL);
            say("FINGERPRINT " + names.Length + " parts, " + names.Select(w => w[1]).Distinct().Count() + " groups, " + sum.ToString("x"));
            foreach (var w in names.Where(w => w[0][w[0].Length - 1] == '7')) say("AT " + string.Join(" ", w.Take(5).Select((x, i) => i < 2 ? x : x.Split('.')[0] + "." + (x + ".00").Split('.')[1].PadRight(2, '0').Substring(0, 2)).ToArray()));   // the same sixteenth of the parts on every PC
            say("Wrote down " + lines.Length + " parts. " + coop.Share.Summary());
        }

        // Until the host has said nothing new about the ship for three seconds. A recorded one is only through then: before, its parts are still moving, and it answers no question.
        public static IEnumerator Told(Coop coop)
        {
            float quiet = Time.realtimeSinceStartup, most = quiet + 90, heard = -1;
            while (Time.realtimeSinceStartup < Mathf.Min(quiet + 3, most))
            {
                var now = coop.Share == null ? 0f : coop.Share.Log.Steps + coop.Share.Moving.MovesIn;
                if (heard != now) { heard = now; quiet = Time.realtimeSinceStartup; }
                yield return null;
            }
        }

        // How a ship here compares with what another PC wrote down.
        public static string Compare(string[] theirs, string[] ours)
        {
            var a = theirs.Select(l => l.Split(' ')).ToDictionary(w => w[0]);
            var b = ours.Select(l => l.Split(' ')).ToDictionary(w => w[0]);
            var both = a.Keys.Where(b.ContainsKey).ToArray();
            Func<string[], Vector3> at = w => new Vector3(float.Parse(w[2], System.Globalization.CultureInfo.InvariantCulture), float.Parse(w[3], System.Globalization.CultureInfo.InvariantCulture), float.Parse(w[4], System.Globalization.CultureInfo.InvariantCulture));
            var apart = both.Select(n => Vector3.Distance(at(a[n]), at(b[n]))).OrderBy(d => d).ToArray();
            var groupsA = both.GroupBy(n => a[n][1]).ToArray();
            var sameGroups = groupsA.Count(g => g.Select(n => b[n][1]).Distinct().Count() == 1 && both.Count(n => b[n][1] == b[g.First()][1]) == g.Count());
            if (both.Length == 0) return "nothing in common";
            return both.Length + " parts on both, " + (a.Count - both.Length) + " only there, " + (b.Count - both.Length) + " only here. Groups: " + groupsA.Length + " there, " + both.Select(n => b[n][1]).Distinct().Count() + " here, " + sameGroups + " the same. " +
                "Distance apart: middle " + apart[apart.Length / 2].ToString("F3") + " m, 95% under " + apart[(int)(apart.Length * 0.95)].ToString("F3") + " m, worst " + apart[apart.Length - 1].ToString("F2") + " m";
        }
    }
}
