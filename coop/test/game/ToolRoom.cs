// Test only (role=bodies): how deep a tool goes into the suit while it is changed and held up, and how far the hand would have to go for it not to.
// It keeps the poses while the move plays, and works all of it out afterwards: the sums take seconds, and a slow frame would change what they are about.
// bodies-tool-room.csv beside the pictures has the depths for every place of the hand that was tried, so that a later one can be looked up without another run.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    sealed class ToolRoom
    {
        const float Every = 0.05f, May = 0.01f, Near = 0.1f;   // seconds between two poses; how deep is still all right, and how near a point has to come to count, both in metres
        const int Far = 6, Low = -2, High = 4, Poses = 5; const double Long = 90;   // how far a hand is tried, in cm: out and ahead by 1, up by 2; in how many poses of each part of the move; and for how many seconds

        static readonly (string Name, int Bone)[] sParts = { ("trunk", Bones.Pelvis), ("thigh", Bones.RightHip), ("shin", Bones.RightKnee) };
        // The parts of the move by the seconds since it began. The clip has the arm until 2.5 s, then the code takes it over.
        static readonly (string Name, float Till)[] sTimes = { ("on its way down", 0.2f), ("at the hip, the old one", 0.7f), ("at the hip, the new one", 0.7f), ("on its way up", 1.25f), ("up, by the clip", 2.5f), ("handed over", 2.9f), ("up, by the code", float.MaxValue) };
        sealed class Moment { public Tool Held; public int Time; public float After; public Joints Body; public P3[] Points; public P3 Right, Up, Ahead; }   // all seen from the body

        readonly Girth mGirth; readonly Dictionary<Tool, List<Vector3>> mFaces = new Dictionary<Tool, List<Vector3>>(); readonly List<Moment> mMoments = new List<Moment>(); float mNext;
        readonly Stopwatch mTook = new Stopwatch();

        public ToolRoom(Girth girth) { mGirth = girth; }

        public void Starts() { mNext = 0; }

        // After a step of the figure. wanted: the tool that it changes to; gone: seconds since the move began.
        public void Keep(Avatar a, Quaternion view, Tool wanted, float gone)
        {
            var held = a.Held; if (held == null || gone < mNext) return; mNext = gone + Every;
            if (!mFaces.TryGetValue(a.Holding, out var faces)) mFaces[a.Holding] = faces = Faces(held);
            var motion = a.Body.Motion; var back = motion.Turned.Back; var body = new Joints(motion.Joints.Body); body.Set(motion.Joints.Pose);
            var time = Array.FindIndex(sTimes, t => gone < t.Till); if (time == 1 && a.Holding == wanted) time = 2;
            mMoments.Add(new Moment
            {
                Held = a.Holding, Time = time, After = gone, Body = body, Points = faces.Select(p => back * (BodyMeshes.P(held.transform.position + held.transform.rotation * p) - motion.Place)).ToArray(),
                Right = back * BodyMeshes.P(view * Vector3.right), Up = back * BodyMeshes.P(view * Vector3.up), Ahead = back * BodyMeshes.P(view * Vector3.forward)
            });
        }

        public IEnumerator Say(string folder, Action<string> say)
        {
            var table = new List<string> { "tool;when;out cm;ahead cm;up cm;trunk cm;thigh cm;shin cm" }; mTook.Restart();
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
                    if (time.Key == 4 || time.Key == 6) { var m = time.Last(); var hand = m.Body.At(Bones.RightHand) - m.Body.At(Bones.RightShoulder); line += "; the hand is " + Cm(P3.Dot(hand, m.Right)) + " right of the shoulder, " + Cm(P3.Dot(hand, m.Up)) + " up, " + Cm(P3.Dot(hand, m.Ahead)) + " ahead"; }
                    if (most.Max() > May)
                    {
                        // Not every pose again: a few, spread over this part of the move.
                        var all = time.ToArray(); var n = Math.Min(Poses, all.Length); var some = Enumerable.Range(0, n).Select(i => { var m = all[i * all.Length / n]; return (Pose: m, Points: Close(m)); }).ToArray(); var free = new List<(int Out, int Ahead, int Up)>(); var whole = true;
                        for (var up = Low; up <= High && whole; up += 2) for (var right = 0; right <= Far && whole; right++)
                        {
                            for (var ahead = 0; ahead <= Far; ahead++)
                            {
                                var deep = new float[sParts.Length]; foreach (var (m, points) in some) { var by = (m.Right * right + m.Up * up + m.Ahead * ahead) * 0.01f; foreach (var p in points) for (var i = 0; i < deep.Length; i++) deep[i] = Math.Max(deep[i], mGirth.Depth(m.Body, sParts[i].Bone, p + by)); }
                                if (deep.Max() <= May) free.Add((right, ahead, up));
                                table.Add(its.Key + ";" + sTimes[time.Key].Name + ";" + right + ";" + ahead + ";" + up + ";" + string.Join(";", deep.Select(d => (d * 100).ToString("F1", CultureInfo.InvariantCulture))));
                            }
                            yield return null; whole = mTook.Elapsed.TotalSeconds < Long;
                        }
                        line += "; no deeper than " + Cm(May) + " with the hand moved " + (free.Count == 0 ? "NOWHERE that was tried" : string.Join(", or ", free.OrderBy(f => f.Out * f.Out + f.Ahead * f.Ahead + f.Up * f.Up).Take(3).Select(f => f.Out + " out, " + f.Ahead + " ahead, " + f.Up + " up"))) + (whole ? "" : " (NOT ALL TRIED, the time was over)");
                    }
                    told.Add(line);
                }
                try { File.WriteAllLines(Path.Combine(folder, "bodies-tool-room.csv"), table.ToArray()); } catch (IOException e) { told.Add("The table could not be written: " + e.Message); }
                say("SWITCH, how deep the " + its.Key + " goes into the suit. " + string.Join(". ", told) + " (after " + mTook.Elapsed.TotalSeconds.ToString("F0") + " s of sums). RESULT only written down");
            }
        }

        // The points that a hand moved by that much could bring near the suit: most of a tool is far ahead of it.
        P3[] Close(Moment m)
        {
            var corners = new List<P3> { new P3() }; foreach (var right in new[] { 0, Far }) foreach (var ahead in new[] { 0, Far }) foreach (var up in new[] { Low, High }) corners.Add((m.Right * right + m.Up * up + m.Ahead * ahead) * 0.01f);
            return m.Points.Where(p => corners.Any(by => sParts.Any(part => mGirth.Depth(m.Body, part.Bone, p + by) > -Near))).ToArray();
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
