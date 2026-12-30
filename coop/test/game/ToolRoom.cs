// Test only (role=bodies): how deep a tool goes into the suit while it is changed and held up, and how far the hand would have to go for it not to.
// It keeps the poses while the move plays, and works all of it out afterwards: the sums take seconds, and a slow frame would change what they are about.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    sealed class ToolRoom
    {
        const float Every = 0.05f, May = 0.01f, Most = 0.08f;   // seconds between two poses; how deep is still all right, and how far a hand is tried, both in metres

        static readonly (string Name, int Bone)[] sParts = { ("trunk", Bones.Pelvis), ("thigh", Bones.RightHip), ("shin", Bones.RightKnee) };
        // The parts of the move by the seconds since it began. The clip has the arm until 2.5 s, then the code takes it over.
        static readonly (string Name, float Till)[] sTimes = { ("on its way down", 0.2f), ("at the hip", 0.7f), ("on its way up", 1.25f), ("up, by the clip", 2.5f), ("handed over", 2.9f), ("up, by the code", float.MaxValue) };
        // Seen as the player looks: to the right, up, ahead.
        static readonly (string Name, Vector3 Way)[] sWays = { ("out", new Vector3(1, 0, 0)), ("ahead", new Vector3(0, 0, 1)), ("up", new Vector3(0, 1, 0)), ("out and ahead, each", new Vector3(1, 0, 1)), ("out and up, each", new Vector3(1, 1, 0)) };

        sealed class Moment { public Tool Held; public int Time; public float After; public Joints Body; public P3[] Points; public P3 Right, Up, Ahead; }   // all seen from the body

        readonly Girth mGirth; readonly Dictionary<Tool, List<Vector3>> mFaces = new Dictionary<Tool, List<Vector3>>(); readonly List<Moment> mMoments = new List<Moment>(); float mNext;

        public ToolRoom(Girth girth) { mGirth = girth; }

        public void Starts() { mNext = 0; }

        // After a step of the figure. gone: seconds since the move began.
        public void Keep(Avatar a, Quaternion view, float gone)
        {
            var held = a.Held; if (held == null || gone < mNext) return; mNext = gone + Every;
            if (!mFaces.TryGetValue(a.Holding, out var faces)) mFaces[a.Holding] = faces = Faces(held);
            var motion = a.Body.Motion; var back = motion.Turned.Back; var body = new Joints(motion.Joints.Body); body.Set(motion.Joints.Pose);
            mMoments.Add(new Moment
            {
                Held = a.Holding, Time = Array.FindIndex(sTimes, t => gone < t.Till), After = gone, Body = body, Points = faces.Select(p => back * (BodyMeshes.P(held.transform.position + held.transform.rotation * p) - motion.Place)).ToArray(),
                Right = back * BodyMeshes.P(view * Vector3.right), Up = back * BodyMeshes.P(view * Vector3.up), Ahead = back * BodyMeshes.P(view * Vector3.forward)
            });
        }

        public IEnumerator Say(Action<string> say)
        {
            if (mGirth == null) { say("SWITCH: there is no map of the suit. RESULT FAIL"); yield break; }
            foreach (var its in mMoments.GroupBy(m => m.Held))
            {
                var told = new List<string>(); if (its.First().Points.Length == 0) { say("SWITCH: the shape of " + its.Key + " can't be read. RESULT FAIL"); continue; }
                foreach (var time in its.GroupBy(m => m.Time).OrderBy(g => g.Key))
                {
                    var most = new float[sParts.Length]; var after = new float[sParts.Length]; var where = new P3();
                    foreach (var m in time)
                    {
                        foreach (var p in m.Points) for (var i = 0; i < sParts.Length; i++) { var deep = mGirth.Depth(m.Body, sParts[i].Bone, p); if (deep <= most[i]) continue; most[i] = deep; after[i] = m.After; if (i == 0) where = mGirth.Resting(m.Body, Bones.Pelvis, p); }
                        yield return null;
                    }
                    var line = sTimes[time.Key].Name + ": " + string.Join(", ", sParts.Select((part, i) => part.Name + " " + (most[i] <= 0 ? "free" : Cm(most[i]) + " after " + after[i].ToString("F2") + " s")));
                    if (most[0] > May) line += " (in the resting suit " + Cm(where.X) + " right, " + Cm(where.Y) + " high, " + Cm(where.Z) + " ahead)";
                    if (time.Key == 3 || time.Key == 5) { var m = time.Last(); var hand = m.Body.At(Bones.RightHand) - m.Body.At(Bones.RightShoulder); line += "; the hand is " + Cm(P3.Dot(hand, m.Right)) + " right of the shoulder, " + Cm(P3.Dot(hand, m.Up)) + " up, " + Cm(P3.Dot(hand, m.Ahead)) + " ahead"; }
                    if (most.Max() > May)
                    {
                        // Not every pose again: five, spread over this part of the move.
                        var all = time.ToArray(); var some = Enumerable.Range(0, Math.Min(5, all.Length)).Select(i => all[i * all.Length / Math.Min(5, all.Length)]).ToArray(); var ways = new List<string>();
                        foreach (var (name, way) in sWays)
                        {
                            var far = 0.01f; while (far < Most + 0.001f && !some.All(m => Clear(m, way * far))) { far += 0.01f; yield return null; }
                            ways.Add(name + " " + (far < Most + 0.001f ? (far * 100).ToString("F0") + " cm" : "not enough"));
                        }
                        line += "; no deeper than " + Cm(May) + " with the hand moved " + string.Join(", or ", ways);
                    }
                    told.Add(line);
                }
                say("SWITCH, how deep the " + its.Key + " goes into the suit. " + string.Join(". ", told) + ". RESULT only written down");
            }
        }

        bool Clear(Moment m, Vector3 way)
        {
            var by = m.Right * way.x + m.Up * way.y + m.Ahead * way.z;
            foreach (var p in m.Points) foreach (var part in sParts) if (mGirth.Depth(m.Body, part.Bone, p + by) > May) return false;
            return true;
        }

        static string Cm(float metres) { return (metres * 100).ToString("F1") + " cm"; }

        // Points on all faces of a tool, 3 cm apart at most: its corners alone would miss a leg between them. Seen from the tool, in metres.
        static List<Vector3> Faces(GameObject held)
        {
            var known = new HashSet<Vector3Int>(); var all = new List<Vector3>(); var back = Quaternion.Inverse(held.transform.rotation);
            foreach (var filter in held.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh; if (mesh == null || !mesh.isReadable) continue;
                var at = mesh.vertices.Select(v => back * (filter.transform.TransformPoint(v) - held.transform.position)).ToArray(); var corners = mesh.triangles;
                for (var i = 0; i < corners.Length; i += 3)
                {
                    Vector3 p = at[corners[i]], q = at[corners[i + 1]] - p, r = at[corners[i + 2]] - p; var n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(q.magnitude, r.magnitude, (q - r).magnitude) / 0.03f), 1, 40);
                    for (var j = 0; j <= n; j++) for (var k = 0; k <= n - j; k++) { var s = p + q * j / n + r * k / n; if (known.Add(Vector3Int.RoundToInt(s / 0.02f))) all.Add(s); }
                }
            }
            return all;
        }
    }
}
