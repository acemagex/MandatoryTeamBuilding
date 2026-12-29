// Test only. Joining: does an own cut show at once, does the host's cut take its place, does a refused one go away, and
// do parts that are loose on this PC only get joined again?
using System;
using System.Collections;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    static class EarlyTest
    {
        static string Verdict(bool good) { return ". RESULT " + (good ? "PASS" : "FAIL"); }
        static int Leftovers() { return Resources.FindObjectsOfTypeAll<GameObject>().Count(g => g.name == "ShipCoop cut"); }

        public static IEnumerator Run(Coop coop, string folder, int seed, Action<string> say)
        {
            BeamTest.Ready();
            yield return ShareTest.Told(coop);   // a recorded host answers no question before
            var body = BeamTest.Body();
            var random = new System.Random(seed);
            var mended = new System.Collections.Generic.Dictionary<ulong, ulong>(); var stuck = coop.Share.Stuck;
            // Loose on this PC only. The recorded host goes on with the ship meanwhile, and may take away the very part we wait for. That says nothing about joining, so another one is taken. A part that only this PC lost is a fault.
            var gone = 0; Func<ulong, ulong, bool> there = (a, b) => Cutting.Find(a) != null && Cutting.Find(b) != null, onlyHere = (a, b) => coop.Share.LostOnlyHere(a) || coop.Share.LostOnlyHere(b);
            for (var round = 0; round < 4; round++)
            {
                ulong name = 0, with = 0; Vector3 offset = Vector3.zero;
                foreach (var pair in ShareTest.Spread(Cutting.All().Where(p => coop.Share.GroupSize(p.Key) >= 6).ToArray(), 40, seed * 11 + round * 5 + gone))
                {
                    if (pair.Value == null) continue;
                    var others = coop.Share.PartsWith(pair.Key);
                    with = others.First(n => n != pair.Key);
                    offset = Cutting.Find(with).transform.InverseTransformPoint(pair.Value.transform.position);
                    coop.Share.LoosenHere(pair.Key);
                    yield return Steps.Seconds(1);
                    if (coop.Share.BodyOf(pair.Key) == null || coop.Share.BodyOf(with) == null || coop.Share.BodyOf(pair.Key) == coop.Share.BodyOf(with) || coop.Share.BodyOf(pair.Key).isKinematic) continue;
                    name = pair.Key; break;
                }
                if (name == 0) { say("Joining again: nothing came loose" + Verdict(false)); continue; }
                var part = Cutting.Find(name); var start = Time.realtimeSinceStartup; var size = coop.Share.GroupSize(name);
                while (Time.realtimeSinceStartup < start + 25 && there(name, with) && coop.Share.BodyOf(name) != coop.Share.BodyOf(with)) yield return null;
                var took = Time.realtimeSinceStartup - start; var joined = coop.Share.BodyOf(name) == coop.Share.BodyOf(with);
                yield return Steps.Seconds(3);
                if (!there(name, with))
                {
                    var fault = onlyHere(name, with) || ++gone > 8;
                    say("Joining again: " + name.ToString("x") + " or " + with.ToString("x") + " went away meanwhile, " + (onlyHere(name, with) ? "only here" : "for the host too, " + gone + " times so far") + (fault ? Verdict(false) : ", so another one"));
                    if (!fault) round--;
                    continue;
                }
                var off = part == null ? 99 : Vector3.Distance(Cutting.Find(with).transform.TransformPoint(offset), part.transform.position);
                if (joined) mended[name] = with;
                say("Joining again: " + part.name_() + " with " + size + " in its group, " + (joined ? "joined after " + took.ToString("F1") + " s" : "STILL LOOSE, " + coop.Share.GoalOf(name, part.transform.position)) + ", " + off.ToString("F3") + " m from its place, " + coop.Share.GroupSize(name) + " parts together" + Verdict(joined && coop.Share.BodyOf(name) == coop.Share.BodyOf(with) && off < 0.01f));
            }

            // The mod must not think later on that they should be apart, and they must still come loose when the host says so.
            yield return Steps.Seconds(26);
            int loose = 0, left = 0, lost = 0;
            foreach (var pair in mended)
            {
                if (there(pair.Key, pair.Value)) { coop.Share.LoosenHere(pair.Key); yield return Steps.Seconds(1); }
                if (!there(pair.Key, pair.Value)) { if (onlyHere(pair.Key, pair.Value)) lost++; continue; }
                left++;
                if (coop.Share.BodyOf(pair.Key) != coop.Share.BodyOf(pair.Value)) loose++;
            }
            say("Joined again before: " + mended.Count + ", still there: " + left + ", lost only here: " + lost + ", came loose again: " + loose + ", wrongly thought stuck: " + (coop.Share.Stuck - stuck) + Verdict(left > 0 && loose == left && lost == 0 && coop.Share.Stuck == stuck));

            var done = 0;
            foreach (var pair in ShareTest.Spread(Cutting.All().Where(p => p.Value.CuttingTargetable != null && p.Value.CuttingTargetable.IsCuttable && p.Value.Shatterable != null && p.Value.Shatterable.IsInitialized && p.Value.Shatterable.GetMesh() != null).ToArray(), 400, seed * 7))
            {
                if (done == 8) break;
                var part = pair.Value;
                if (part == null) continue;
                var size = part.Shatterable.GetMesh().bounds.size.magnitude;
                Vector3 point;
                if (size < 1.5f || size > 8) continue;
                var spot = BeamTest.Spot(part, ~0, out point, 5, 4, 3);
                if (spot == null) continue;
                for (var until = Time.time + 0.5f; Time.time < until; ) { BeamTest.Aim(body, spot.Value, point); yield return null; }
                if (part == null) continue;
                var looks = part.GetComponent<MeshRenderer>();
                var before = CutPreview.Right; var back = CutPreview.Back;
                var start = Time.realtimeSinceStartup;
                ShareTest.Cut(part, random);
                var took = (Time.realtimeSinceStartup - start) * 1000;
                var pieces = CutPreview.PiecesOf(part); var hidden = !looks.enabled; var whole = Cutting.Find(pair.Key) == part;
                if (pieces == 0) { say("Cut not shown on " + part.name + ", " + size.ToString("F1") + " m"); yield return Steps.Seconds(3); continue; }
                done++;
                if (done <= 4) { ScreenCapture.CaptureScreenshot(Path.Combine(folder, "shot-" + (done + 2) + ".png")); yield return null; yield return null; }
                while (CutPreview.Count > 0 && Time.realtimeSinceStartup < start + 15) { BeamTest.Aim(body, spot.Value, point); yield return null; }
                var answer = Time.realtimeSinceStartup - start;
                var made = CutPreview.Right > before;
                yield return Steps.Seconds(0.3f);
                var good = pieces >= 2 && hidden && whole && Leftovers() == 0 && (made ? Cutting.Find(pair.Key) == null && Cutting.Find(PartNames.Piece(pair.Key, 0)) != null && Cutting.Find(PartNames.Piece(pair.Key, 0)).GetComponent<MeshRenderer>().enabled : CutPreview.Back == back + 1 && Cutting.Find(pair.Key) == part && looks.enabled);
                say("Cut " + done + " of " + part.name_() + ": " + pieces + " pieces shown in " + took.ToString("F1") + " ms, " + (made ? "made by the host" : "taken back") + " after " + answer.ToString("F2") + " s, " + Leftovers() + " left over" + Verdict(good));
                if (done <= 1) { ScreenCapture.CaptureScreenshot(Path.Combine(folder, "shot-7.png")); yield return null; yield return null; }
            }
            say("Own cuts: " + done + " tried, " + CutPreview.Summary() + Verdict(done >= 4 && CutPreview.Right > 0 && CutPreview.Back > 0 && CutPreview.Count == 0));

            say(coop.Share.Summary());
        }

        static string name_(this StructurePart part) { return part == null ? "a part that is gone" : part.name.Replace("(Clone)", ""); }
    }
}