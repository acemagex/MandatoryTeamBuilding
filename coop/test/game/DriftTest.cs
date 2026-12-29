// Test only. Does a part that is loose on the joining PC, but still joined on the host's, stay where it belongs?
// The host moves a group of parts around in the open. The joining PC takes one part of it loose, on that PC only. First it
// doesn't ask the host where the part belongs, so the part should drift off; then it asks, and the part should come back and stay.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class DriftTest
    {
        const int Rounds = 3;
        const float Speed = 0.4f, Bend = 0.5f, Near = 0.1f;   // m/s, radians/s, and how close counts as in place (m)

        static string At(Vector3 v) { return v.x.ToString("F2") + " " + v.y.ToString("F2") + " " + v.z.ToString("F2"); }
        static string M(float v) { return v.ToString("F3") + " m"; }

        public static IEnumerator Run(Coop coop, int seed, Action<string> say)
        {
            BeamTest.Ready();
            var used = new HashSet<ulong>();
            if (!coop.Share.Follows) yield return Loosen(coop, seed, say);
            for (var round = 1; round <= Rounds; round++)
            {
                if (coop.Share.Follows) yield return Follow(coop, round, say); else yield return Lead(coop, round, used, say);
            }
            coop.Share.Asks = true;
            say("After the drift test: " + coop.Share.Summary());
        }

        // ---- The host

        static IEnumerator Loosen(Coop coop, int seed, Action<string> say)
        {
            for (var i = 0; i < 5; i++)
            {
                foreach (var part in ShareTest.Spread(Cutting.All().Select(p => p.Value).Where(p => p.BreakableJoint != null).ToArray(), 40, seed * 3 + i * 5))
                {
                    if (part == null || part.BreakableJoint == null || !EntityBlueprintComponent.IsValid(part.EntityBlueprintComponent)) continue;
                    var commands = new EntityCommandBuffer(Allocator.TempJob);
                    try { part.BreakableJoint.BreakAllJoints(BreakableJointComponent.ForceAppliedBy.Grapple, commands); commands.Playback(part.EntityManager); }
                    finally { commands.Dispose(); }
                    yield return null;
                }
                yield return Steps.Seconds(3);
                if (Groups(coop).Count >= Rounds) break;
            }
            coop.Share.Freeze();
            say("Loose groups to move: " + Groups(coop).Count);
        }

        // Loose groups of 2 to 30 parts, pairs last, by the name the mod gives them.
        static List<ulong> Groups(Coop coop)
        {
            var found = new List<ulong>();
            foreach (var pair in Cutting.All().ToArray())
            {
                var body = coop.Share.BodyOf(pair.Key);
                if (body == null || body.isKinematic || body.mass > 5000) continue;
                var parts = coop.Share.PartsWith(pair.Key);
                if (parts.Length < 2 || parts.Length > 30 || parts[0] != pair.Key) continue;
                if (parts.Any(n => { var p = Cutting.Find(n); return p == null || Explodes(p); })) continue;
                found.Add(pair.Key);
            }
            return found.OrderBy(n => coop.Share.GroupSize(n) < 3 ? 1 : 0).ToList();
        }

        static bool Explodes(StructurePart part) { return EntityBlueprintComponent.IsValid(part.EntityBlueprintComponent) && part.EntityManager.HasComponent<ExplosiveComponent>(part.Entity); }

        // Somewhere the group can circle without touching anything.
        static Vector3? Open(float radius)
        {
            var from = BeamTest.Body().position;
            for (var far = radius + 4; far < 45; far += 3)
                for (var i = 0; i < 60; i++)
                {
                    var y = 1 - 2 * (i + 0.5f) / 60;
                    var turn = i * 2.399963f;
                    var r = Mathf.Sqrt(1 - y * y);
                    var at = from + new Vector3(r * Mathf.Cos(turn), y, r * Mathf.Sin(turn)) * far;
                    if (!Physics.OverlapSphere(at, radius, ~0, QueryTriggerInteraction.Collide).Any(c => !c.isTrigger || c.GetComponentInParent<SalvageAcceptorVolumeBase>() != null)) return at;
                }
            return null;
        }

        static IEnumerator Lead(Coop coop, int round, HashSet<ulong> used, Action<string> say)
        {
            var name = Groups(coop).FirstOrDefault(n => !used.Contains(n));
            if (name == 0) { say("Drift " + round + ": NOTHING to move"); yield break; }
            used.Add(name);
            var body = coop.Share.BodyOf(name);
            var parts = coop.Share.PartsWith(name);
            var bounds = new Bounds(body.worldCenterOfMass, Vector3.zero);
            foreach (var c in body.GetComponentsInChildren<Collider>()) if (!c.isTrigger) bounds.Encapsulate(c.bounds);
            var open = Open(bounds.extents.magnitude + 2 * Speed / Bend + 1);
            if (open == null) { say("Drift " + round + ": NO ROOM for " + name.ToString("x")); yield break; }
            body.velocity = body.angularVelocity = Vector3.zero;
            body.position += open.Value - bounds.center;
            Sharing.TestHold = body;
            say("Drift " + round + ": moving " + name.ToString("x") + " " + Cutting.Find(name).name + ", " + parts.Length + " parts, " + body.mass.ToString("F0") + " kg, at " + At(open.Value));
            yield return Steps.Seconds(3);
            var start = Time.time;
            while (Time.time - start < 50 && body != null)
            {
                var turn = (Time.time - start) * Bend;
                body.velocity = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)) * Speed;
                body.angularVelocity = new Vector3(0, 0.2f, 0);
                yield return null;
            }
            if (body != null) body.velocity = body.angularVelocity = Vector3.zero;
            yield return Steps.Seconds(5);
            say("Drift " + round + ": stopped, " + coop.Share.GroupSize(name) + " parts" + (Cutting.Find(name) == null ? "" : ", at " + At(Cutting.Find(name).transform.position)));
            Sharing.TestHold = null;
            yield return Steps.Seconds(5);
        }

        // ---- The joining player

        static float sWorst, sEnd, sBack;
        static readonly HashSet<ulong> sDone = new HashSet<ulong>();

        static IEnumerator Follow(Coop coop, int round, Action<string> say)
        {
            var head = "Drift " + round + ": ";
            var start = Time.time;
            StructurePart anchor = null;
            while (anchor == null && Time.time - start < 90) { anchor = coop.Share.HeldBy(0, sDone); yield return null; }
            if (anchor == null) { say(head + "the host moved NOTHING"); yield break; }
            var name = Cutting.NameOf(anchor);
            sDone.Add(name);
            yield return Steps.Seconds(3);
            var parts = coop.Share.PartsWith(name);
            foreach (var p in parts) sDone.Add(p);   // what else comes loose here isn't the next round's group
            coop.Share.Asks = false;
            ulong stray = 0;
            StructurePart part = null;
            var offset = Vector3.zero;
            foreach (var n in ShareTest.Spread(parts.Where(p => p != name && !coop.Share.Told(p)).ToArray(), 8, round))
            {
                part = Cutting.Find(n);
                if (part == null || anchor == null) continue;
                offset = anchor.transform.InverseTransformPoint(part.transform.position);
                coop.Share.LoosenHere(n);
                yield return Steps.Seconds(0.8f);
                if (part == null || coop.Share.BodyOf(n) == null || coop.Share.BodyOf(n) == coop.Share.BodyOf(name) || coop.Share.HasGoal(n)) continue;
                stray = n;
                sDone.Add(coop.Share.PartsWith(n)[0]);
                break;
            }
            if (stray == 0) { say(head + "NOTHING came loose from " + name.ToString("x") + ", " + parts.Length + " parts"); coop.Share.Asks = true; }
            else
            {
                say(head + "took " + stray.ToString("x") + " " + part.name + " loose here only, " + coop.Share.GroupSize(stray) + " with it, from " + name.ToString("x") + " with " + parts.Length + " parts");
                yield return Measure(coop, say, stray, part, anchor, offset, 8);
                var alone = sEnd;
                say(head + "NOT asking for 8 s: at most " + M(sWorst) + " off, now " + M(sEnd));
                coop.Share.Asks = true;
                yield return Measure(coop, say, stray, part, anchor, offset, 6);
                var back = sBack; var after = sEnd;
                say(head + "asking again: " + (back < 0 ? "NOT back" : "back after " + back.ToString("F1") + " s") + ", now " + M(sEnd));
                yield return Measure(coop, say, stray, part, anchor, offset, 12);
                var worst = sWorst;
                say(head + "following for 12 s: at most " + M(sWorst) + " off, now " + M(sEnd));
                var body = coop.Share.BodyOf(stray);
                if (body != null && anchor != null)
                {
                    body.position += (part.transform.position - coop.Share.BodyOf(name).worldCenterOfMass).normalized * 0.7f;
                    yield return new WaitForFixedUpdate();
                    yield return null;
                }
                yield return Measure(coop, say, stray, part, anchor, offset, 5);
                say(head + "pushed 0.7 m away: at most " + M(sWorst) + " off, " + (sBack < 0 ? "NOT back" : "back after " + sBack.ToString("F1") + " s") + ", now " + M(sEnd));
                var pushed = sBack;
                while (coop.Share.Holder(name) == 0 && Time.time - start < 120) yield return null;
                yield return Steps.Seconds(1);
                yield return Measure(coop, say, stray, part, anchor, offset, 1);
                say(head + "at rest: " + M(sEnd) + " off" + (part == null ? "" : ", at " + At(part.transform.position)));
                say(head + "RESULT " + (part == null || anchor == null ? "part gone" : alone < 0.3f ? "unclear, it did not drift without asking" : back >= 0 && worst < Near && pushed >= 0 && sEnd < Near ? "PASS" : "FAIL"));
            }
            start = Time.time;
            while (coop.Share.Holder(name) == 0 && Time.time - start < 90) yield return null;
        }

        // How far the part is from its place in the group, which is worked out from before it came loose and not from what the host answers.
        static IEnumerator Measure(Coop coop, Action<string> say, ulong stray, StructurePart part, StructurePart anchor, Vector3 offset, float seconds)
        {
            var start = Time.time;
            sWorst = sEnd = 0; sBack = -1;
            var next = 2f;
            while (Time.time - start < seconds && part != null && anchor != null)
            {
                sEnd = Vector3.Distance(part.transform.position, anchor.transform.TransformPoint(offset));
                sWorst = Mathf.Max(sWorst, sEnd);
                if (sEnd >= Near) sBack = -1; else if (sBack < 0) sBack = Time.time - start;   // and stays there
                if (Time.time - start > next) { next += 2; say("  " + M(sEnd) + " off, " + coop.Share.GoalOf(stray, anchor.transform.TransformPoint(offset)) + ", group at " + At(anchor.transform.position) + "; " + coop.Share.GoalOf(Cutting.NameOf(anchor), anchor.transform.position)); }
                yield return null;
            }
        }
    }
}
