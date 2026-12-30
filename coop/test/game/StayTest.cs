// Test only: the dead are still there. In a career (runs 50 and 52): two bodies are laid, one with a hole, in two and charred, the other with an arm and a shin torn off and frozen, and looked for in the next
// shift, and after the game was closed. For whoever comes later (135): this player leaves and is back. Every piece has to lie within 5 cm of where it was, and to look as it did.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    static class StayTest
    {
        const float Near = 0.05f;   // metres
        static string Written => Path.Combine(CareerTest.Folder, "test-bodies.txt");   // beside the saves, as the run that goes on with this career gets that folder

        public struct Place { public int Player, Body, Limbs, Holes; public Vector3 At; public string Fate; }

        static string Passed(bool yes) { return ". RESULT " + (yes ? "PASS" : "FAIL"); }

        public static List<Place> Places(Coop coop) { return coop.Dead.All.SelectMany((d, i) => d.Pieces.Select(p => new Place { Player = d.Player, Body = i, Limbs = p.Plan.Has, Holes = d.Holes, At = p.Middle(), Fate = p.Fate.ToString() })).ToList(); }

        // In front of this player, beside each other.
        public static IEnumerator Lay(Coop coop, Action<string> say)
        {
            DeadBody one = null, two = null;
            for (var end = Time.realtimeSinceStartup + 40; (one == null || two == null) && Time.realtimeSinceStartup < end; ) { if (one == null) one = LimpTest.Float(coop, 2, -1.2f); else two = LimpTest.Float(coop, 3, 1.2f); yield return null; }
            if (one == null || two == null) { say("THE DEAD that stay: none could be made. RESULT FAIL"); yield break; }
            yield return Steps.Seconds(1);
            var whole = one.Pieces[0]; var chest = whole.Figure.Bone(Bones.Spine2); coop.Dead.Ask(one, new BodyCut { Is = CutKind.Hole, Bone = Bones.Spine2, Way = BodyMeshes.P(Quaternion.Inverse(chest.rotation) * LynxCameraController.MainCameraTransform.forward).Unit });
            var pose = whole.Pose(out var place, out var facing); var waist = whole.Figure.Bone(Bones.Spine1); var way = BodyMeshes.P(Quaternion.Inverse(facing) * waist.up).Unit;
            coop.Dead.Ask(one, new BodyCut { Is = CutKind.InTwo, Bone = Bones.Spine2, Way = way, Away = P3.Dot(way, BodyMeshes.P(Quaternion.Inverse(facing) * (waist.position - place))) + 0.03f, Pose = pose });
            coop.Dead.Ask(two, new BodyCut { Is = CutKind.Torn, Bone = Bones.Spine2, Way = P3.Up, Joints = 1 << 2 | 1 << 9 });
            for (var end = Time.realtimeSinceStartup + 10; (one.Pieces.Count < 2 || two.Pieces.Count < 3) && Time.realtimeSinceStartup < end; ) yield return null;
            // Crushed as well, from the front and from behind. Both pieces know it, and the one with the chest has the broken suit.
            var stands = new Joints(coop.Kit.Body); stands.Set(coop.Kit.Body.Standing); var met = Fates.Crushed(Fate.Whole, coop.Kit.Look.Shape, stands, stands.At(Bones.Spine3) + P3.Ahead * 0.5f, stands.At(Bones.Spine3) - P3.Ahead * 0.5f, P3.Ahead * -1, 5, 128);
            foreach (var p in one.Pieces.ToArray()) coop.Dead.Become(one, p, new Fate(Coat.Charred, broken: 1 << Limbs.LeftShin, crushed: met.Crushed, might: met.Might));
            foreach (var p in two.Pieces.ToArray()) coop.Dead.Become(two, p, new Fate(Coat.Frosted, true));
            Func<bool> became = () => one.Pieces.All(p => p.Fate.Coat == Coat.Charred) && two.Pieces.All(p => p.Fate.Stiff) && Broken(coop); for (var end = Time.realtimeSinceStartup + 10; !became() && Time.realtimeSinceStartup < end; ) yield return null;
            say("THE DEAD that stay: two, in " + one.Pieces.Count + " and " + two.Pieces.Count + " pieces, with " + one.Holes + " hole; " + one.Pieces[0].Fate + "; " + two.Pieces[0].Fate + Passed(one.Pieces.Count == 2 && two.Pieces.Count == 3 && one.Holes == 1 && became()));
        }

        // Whoever was crushed has a broken suit, where there is a chest.
        static bool Broken(Coop coop) => coop.Dead.Pieces.All(p => p.Fate.Crushed == null || !p.Figure.Look.Is.Has(Bones.Spine3) || BodyPictures.Torn(p));

        // Where they lie at the end of a shift.
        public static IEnumerator Write(Coop coop, Action<string> say)
        {
            for (var end = Time.realtimeSinceStartup + 30; coop.Dead.Pieces.Any(p => !p.Calming.Rests) && Time.realtimeSinceStartup < end; ) yield return null;
            var all = Places(coop); Func<float, string> exact = v => v.ToString("R", CultureInfo.InvariantCulture);
            File.WriteAllLines(Written, all.Select(p => string.Join(" ", new[] { p.Player.ToString(), p.Body.ToString(), p.Limbs.ToString(), p.Holes.ToString(), exact(p.At.x), exact(p.At.y), exact(p.At.z), p.Fate })).ToArray());
            say("THE DEAD at the end of the shift: " + all.Count + " pieces, at rest " + coop.Dead.Pieces.All(p => p.Calming.Rests));
        }

        public static List<Place> Read()
        {
            if (!File.Exists(Written)) return new List<Place>(); Func<string, float> f = v => float.Parse(v, CultureInfo.InvariantCulture);
            return File.ReadAllLines(Written).Select(l => l.Split(new[] { ' ' }, 8)).Select(w => new Place { Player = int.Parse(w[0]), Body = int.Parse(w[1]), Limbs = int.Parse(w[2]), Holes = int.Parse(w[3]), At = new Vector3(f(w[4]), f(w[5]), f(w[6])), Fate = w[7] }).ToList();
        }

        // The ship's file as it is now. After the next save it is what somebody has who puts a copy back.
        static string Older => Path.Combine(CareerTest.Folder, "test-ship-before.bin");
        public static void Copy(Action<string> say)
        {
            try { File.Copy(CareerTest.Profile.ShipInProgressFileName(), Older, true); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { say("THE DEAD and a copy of the ship's file: it can't be copied. RESULT FAIL. " + e.Message); }   // the rest of the run is worth more
        }

        // It isn't put back here: only what the mod asks for a ship that is loaded is asked for both files.
        public static void FromCopy(Action<string> say)
        {
            if (!File.Exists(Older)) return; var words = new List<string>();
            try
            {
                Func<string, int> lie = ship => KeptBodies.Of(Path.Combine(Keeping.Folder, KeptBodies.FileName), KeptPay.Clean(CareerTest.Profile.ProfileName), () => KeptBodies.PrintOf(ship), words.Add).Length;
                int now = lie(CareerTest.Profile.ShipInProgressFileName()), before = lie(Older); File.Delete(Older);
                var laid = Read().Select(p => p.Body).Distinct().Count();   // three: the run raises this player's count of deaths, and the mod takes that for a death of theirs, right where they stand
                say("THE DEAD and a copy of the ship's file: " + now + " of " + laid + " bodies for the last save, " + before + " for the one before it" + (words.Count == 0 ? "" : " (" + string.Join("; ", words) + ")") + Passed(laid >= 2 && now == laid && before == 0));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { say("THE DEAD and a copy of the ship's file: one of them can't be read. RESULT FAIL. " + e.Message); }
        }

        public static IEnumerator Look(Coop coop, List<Place> was, string when, Action<string> say)
        {
            var bodies = was.Select(p => p.Body).Distinct().Count(); var began = Time.realtimeSinceStartup;
            while ((coop.Dead.Coming.Count > 0 || coop.Dead.All.Count < bodies) && Time.realtimeSinceStartup < began + 30) yield return null;
            var took = Time.realtimeSinceStartup - began; yield return Steps.Seconds(1); for (var end = Time.realtimeSinceStartup + 4; !Broken(coop) && Time.realtimeSinceStartup < end; ) yield return null;   // a suit breaks on another thread, one after the other
            var now = Places(coop); var worst = 0f; var gone = 0; var whose = -1; var me = Doing.MyBody();
            foreach (var p in was) { var same = now.Where(n => n.Player == p.Player && n.Limbs == p.Limbs && n.Holes == p.Holes && n.Fate == p.Fate).ToArray(); if (same.Length == 0) { gone++; continue; } var off = same.Min(n => Vector3.Distance(n.At, p.At)); if (off > worst) { worst = off; whose = p.Player; } }
            var seen = coop.Dead.Pieces.All(p => p.Figure.Root.activeInHierarchy && p.Figure.Coat == p.Fate.Coat) && Broken(coop);   // also black, white and broken, as they should be
            say("THE DEAD " + when + ": " + coop.Dead.All.Count + " of " + bodies + " bodies in " + now.Count + " of " + was.Count + " pieces after " + took.ToString("F1") + " s, " + gone + " pieces not found, at most " + (worst * 100).ToString("F1") + " cm from where they lay" + (whose < 0 ? "" : " (player " + whose + "'s)") + ", seen " + seen + ". This player moves at " + (me == null ? "?" : me.velocity.magnitude.ToString("F2")) + " m/s; " + string.Join("; ", now.Select(n => n.Fate).Distinct().ToArray())
                + (was.Count == 0 ? ", but nothing was written down" : "") + Passed(was.Count > 0 && coop.Dead.All.Count == bodies && now.Count == was.Count && gone == 0 && worst < Near && seen));
        }
    }
}
