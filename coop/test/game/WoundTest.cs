// Test only (role=wounds): holes, cuts, limbs that come off and the three gore levels, in a real bay. On figures that stand there, on the player themselves, and on the dead with the player's own cutter.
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
    public static class WoundTest
    {
        static Coop sCoop; static string sFolder; static Action<string> sSay; static Rigidbody sMe;
        static readonly List<Avatar> sFigures = new List<Avatar>();

        const float Bad = 250;   // ms: a frame that everybody would notice. It is written down and decides nothing (BodyTest.Hoped)
        // How far from the middle of a piece's weight a cut on it can be: across the fingers of an arm stretched away from a whole body it's 1.29 m, half way down the forearm 0.79. So this only finds an end that
        // is told of somewhere else altogether. That each is within 3 cm of its cut is proven without the game (GlowPlaced in test/SawMarksTests.cs).
        const float Farthest = 1.3f;   // m
        static readonly float[] sGlows = { 100, 25, 10 };   // percent: of the light of a cut part of the ship, what the owner chose, and what leaves the view clear (docs/blood.md)
        static string Hoped(float ms) { return BodyTest.Hoped(ms < Bad, Bad + " ms for one frame"); }
        static readonly List<FreshWound> sTold = new List<FreshWound>(); static readonly List<int> sClosed = new List<int>();   // what blood and sounds hear
        static bool Fits(FreshWound w) { return w.On != null && w.At.magnitude < 0.6f && Mathf.Abs(w.Out.magnitude - 1) < 0.01f; }

        static string Passed(bool yes) { return ". RESULT " + (yes ? "PASS" : "FAIL"); }
        static void Snap(string name) { ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-wound-" + name + ".png")); }
        static IEnumerator Shot(string name) { yield return null; Snap(name); yield return null; yield return null; }
        static Transform Eyes => LynxCameraController.MainCameraTransform;
        static string[] Ends(PlayerBody body) { return body.Root.GetComponentsInChildren<Renderer>().Select(r => r.sharedMaterial == null ? "" : r.sharedMaterial.name).Where(n => n == "ShipCoop flesh" || n == "ShipCoop burnt cloth" || n == "ShipCoop cloth" || n == "ShipCoop cap").Distinct().ToArray(); }

        static bool Patches(PlayerBody body) { return body.Look.Shape.Parts.Any(p => p.Kind == SuitPart.Patch && p.Count > 0); }

        // A patch kit for a figure that isn't a player's, as Wounds.Patched does it.
        static IEnumerator Kit(PlayerBody body, int number) { var closes = body.Opened(number); body.Patch(number); sCoop.Wounds.Cuts.Close(() => body, closes, number); yield return Cutting(); }

        // Waits for the cutting, and then for what its ends look like inside (CutInsides.cs). Says how long each took, and what the longest frame was meanwhile.
        static float sTook, sSlowest, sLongest; static readonly List<float> sAfter = new List<float>();   // sAfter, sLongest: the insides, since they were last told
        static IEnumerator Cutting()
        {
            var cuts = sCoop.Wounds.Cuts; var start = Time.realtimeSinceStartup; float cut = 0, filled = 0; var follows = false; sSlowest = 0; yield return null;
            while (true)
            {
                var now = Time.realtimeSinceStartup; bool cutting = cuts.Busy, filling = !cutting && cuts.Filling;
                if (cutting) cut = 0; else if (cut == 0) cut = now;
                if (filling) { follows = true; filled = 0; } else if (follows && filled == 0) filled = now;
                if (now > start + 10 || !cutting && !filling && now > start + 0.1f) break;
                yield return null; var frame = Time.unscaledDeltaTime * 1000; if (filling) sLongest = Mathf.Max(sLongest, frame); else sSlowest = Mathf.Max(sSlowest, frame);
            }
            sTook = ((cut > 0 ? cut : Time.realtimeSinceStartup) - start) * 1000; if (follows) sAfter.Add(cut > 0 && filled > cut ? (filled - cut) * 1000 : 10000); yield return null;
        }

        // Every end has to show its bones by now: none is plain any more, and each figure has the mesh of the finer suit.
        static void Insides(string whose, IEnumerable<BodyLook> looks)
        {
            int ends = 0, plain = 0, old = 0;
            foreach (var look in looks.Where(l => !l.StandsIn)) foreach (var part in look.Whole.Where(p => p.Material == -1))
            {
                ends++; if (look.Shape.Parts[part.Part].Plane != null) plain++;
                var one = look.Shape.Whole(look.Shape.Parts.Select((p, i) => i != part.Part).ToArray()).FirstOrDefault(); if (part.Mesh == null || one == null || part.Mesh.GetIndexCount(0) != one.Tri.Length) old++;
            }
            var latest = sAfter.Count == 0 ? 0 : sAfter.Max();
            sSay("INSIDE " + whose + ": of " + ends + " ends and linings " + plain + " are still plain, and " + old + " show another mesh than their suit has. The insides came " + string.Join(", ", sAfter.Select(ms => ms.ToString("F0"))) + " ms after their cuts, the longest frame meanwhile " + sLongest.ToString("F0") + " ms" +
                BodyTest.Hoped(latest < Late, Late + " ms until an inside is there") + Hoped(sLongest) + Passed(ends > 0 && plain == 0 && old == 0 && sAfter.Count > 0));
            sAfter.Clear(); sLongest = 0;
        }
        const float Late = 400;   // ms

        static string Times => sTook.ToString("F0") + " ms until it is there, the longest frame " + sSlowest.ToString("F0") + " ms";

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            sCoop = coop; sFolder = folder; sSay = say; sMe = BeamTest.Body(); var level = coop.GoreLevel.Value;
            for (var end = Time.realtimeSinceStartup + 60; coop.Own.Body == null && Time.realtimeSinceStartup < end; ) yield return null;
            say("WOUNDS: own body there " + (coop.Own.Body != null) + ", gore " + level + Passed(coop.Own.Body != null)); if (coop.Own.Body == null) yield break;
            coop.GoreLevel.Value = Gore.Full; Wounds.Told += sTold.Add; Wounds.Closed += (player, number) => sClosed.Add(number);
            var place = Eyes.position; var looks = Eyes.rotation;   // where the run begins there is free space ahead
            yield return BodyTest.Dressed(coop, sFigures, say);
            foreach (var a in sFigures) a.Hide(); yield return HipsTest.Run(coop, Figure(0, Eyes.position + Eyes.forward * 3, Eyes.rotation), sMe, say);   // has nothing to do with wounds: it only needs a player alone in a bay and a figure, for 18 s
            yield return Standing();
            yield return ByCause();
            yield return Own();
            yield return Sawn();
            yield return Marks();
            yield return Dead();
            yield return ByOneCall();
            // Has nothing to do with wounds: it only needs four figures, for 40 s.
            foreach (var a in sFigures) a.Hide(); yield return MovesTest.Ready(BeamTest.Body(), place, looks);
            var ahead = Eyes.position + Eyes.forward * 3 + Eyes.right * 0.4f + Eyes.up * 0.6f; var faces = Quaternion.LookRotation(-Eyes.forward, Eyes.up) * Quaternion.Euler(0, 25, 0); yield return MovesTest.Run(coop, Enumerable.Range(0, 4).Select(i => Figure(i, ahead, faces)).ToArray(), ahead, Eyes.right, faces, folder, say);
            coop.GoreLevel.Value = level; foreach (var a in sFigures) UnityEngine.Object.Destroy(a.Root); sFigures.Clear();
        }

        static Avatar Figure(int player, Vector3 at, Quaternion view)
        {
            while (sFigures.Count <= player) sFigures.Add(new Avatar(sFigures.Count));
            var a = sFigures[player]; sCoop.Gear.Update(sCoop.Suits.Prefab); a.Dress(sCoop.Suits, sCoop.Kit, sCoop.Moves); a.Hide(); Pose(a, at, view, 100); return a;   // hidden first, or one that was used before keeps its hips as they were, and lies on its side
        }

        // The eyes in this place, and turned like this. BeamTest.Aim turns them the shortest way, so after a few looks around the view is rolled by chance, and "right" can be inside of the ship.
        static IEnumerator Back(Vector3 eyes, Quaternion looks)
        {
            for (var end = Time.time + 0.3f; Time.time < end; ) { sMe.velocity = sMe.angularVelocity = Vector3.zero; sMe.transform.rotation = looks * Quaternion.Inverse(Eyes.rotation) * sMe.rotation; sMe.transform.position += eyes - Eyes.position; yield return null; }   // the camera follows only after this
        }

        // What of the ship stands between the splitsaw and this place, as nothing behind that is cut.
        static string Between(Vector3 at)
        {
            var muzzle = OwnCutter.Muzzle(true); if (muzzle == null || OwnCutter.SawLooks(out _, out var walls) == null) return "nobody knows, as the saw isn't ready";
            return Physics.Linecast(muzzle.Value, at, out var hit, walls, QueryTriggerInteraction.Ignore) ? hit.collider.name + ", " + hit.distance.ToString("F1") + " m from the saw" : "nothing";
        }
        static void Pose(Avatar a, Vector3 at, Quaternion view, double time)
        {
            a.Root.SetActive(true); a.Root.transform.SetPositionAndRotation(at, view); for (var f = 0; f < 40; f++) a.Move(new Pose { X = at.x, Y = at.y, Z = at.z, Qx = view.x, Qy = view.y, Qz = view.z, Qw = view.w, Tool = Tool.None, Push = Push.None, Time = time + f / 60.0 }, time + f / 60.0, null, 0);
            a.Act(sCoop.Gear, Tool.None, Push.None);
        }

        // ---- Four that stand there: a hole, an arm off, a leg off, and both

        static IEnumerator Standing()
        {
            var cuts = sCoop.Wounds.Cuts; var middle = Eyes.position + Eyes.forward * 2.6f; var side = Eyes.right; var facing = Quaternion.LookRotation(-Eyes.forward, Eyes.up); var body = sCoop.Kit.Body; var number = 0; var worst = 0f;
            var all = Enumerable.Range(0, 4).Select(i => Figure(i, middle + side * ((i - 1.5f) * 0.95f) + Eyes.up * 0.5f, facing)).ToArray(); if (all.Any(a => a.Body == null)) { sSay("STANDING: no figures. RESULT FAIL"); yield break; }
            Func<Avatar, int, float, IEnumerator> off = (a, bone, along) => Off(a.Body, bone, along, ++number);
            Func<Avatar, int, IEnumerator> hole = (a, bone) => Hole(a.Body, bone, ++number);
            yield return Shot("standing-before");
            var said = new List<string>();
            yield return hole(all[0], Bones.Spine2); said.Add("hole in the chest: " + Times); worst = Mathf.Max(worst, sSlowest);
            yield return hole(all[0], Bones.RightHip); said.Add("in the thigh: " + Times); worst = Mathf.Max(worst, sSlowest);
            yield return off(all[1], Bones.LeftElbow, 0.4f); said.Add("forearm off: " + Times); worst = Mathf.Max(worst, sSlowest);
            yield return off(all[2], Bones.RightHip, 0.7f); said.Add("thigh off: " + Times); worst = Mathf.Max(worst, sSlowest);
            yield return hole(all[3], Bones.Head); yield return off(all[3], Bones.RightShoulder, 0.6f); said.Add("hole in the head and upper arm off: " + Times); worst = Mathf.Max(worst, sSlowest);
            var loose = sCoop.Dead.All.Count(d => d.Limb); sSay("STANDING: " + string.Join("; ", said) + ". Loose limbs " + loose + Hoped(worst) + Passed(loose == 3 && all.All(a => a.Body.Look != sCoop.Kit.Look))); Insides("of three limbs", all.Select(a => a.Body.Look).Concat(sCoop.Dead.Pieces.Select(p => p.Figure.Look)));
            // The hand goes to the stump.
            for (var t = 0f; t < 2.5f; t += Time.deltaTime) { foreach (var a in all) { var p = a.Root.transform; var one = new Pose { X = p.position.x, Y = p.position.y, Z = p.position.z, Qx = p.rotation.x, Qy = p.rotation.y, Qz = p.rotation.z, Qw = p.rotation.w, Time = 200 + t }; a.Move(one, one.Time, null, 0); a.Act(sCoop.Gear, Tool.None, Push.None); } yield return null; }

            var ends = new List<string>(); var right = true;
            foreach (var gore in new[] { Gore.Full, Gore.Reduced, Gore.Off })
            {
                sCoop.GoreLevel.Value = gore; foreach (var a in all) a.Body.Repaint();   // the mod does so with the players it knows, and these are the test's own
                yield return Shot("standing-" + gore.ToString().ToLowerInvariant()); var want = gore == Gore.Full ? "ShipCoop flesh" : gore == Gore.Reduced ? "ShipCoop burnt cloth" : "ShipCoop cloth";
                var there = all.SelectMany(a => Ends(a.Body)).Concat(sCoop.Dead.Pieces.SelectMany(p => Ends(p.Figure))).Distinct().ToArray(); ends.Add(gore + " " + string.Join(" and ", there)); right &= there.Length == 1 && there[0] == want;
                if (gore == Gore.Off) continue;
                yield return Close(all[2].Body, Bones.RightHip, Bones.RightKnee, 0.7f, 1, "end-thigh-" + gore.ToString().ToLowerInvariant());
                var arm = sCoop.Dead.Pieces.FirstOrDefault(p => p.Figure.Look.Is.Has(Bones.LeftHand)); if (arm != null) yield return Close(arm.Figure, Bones.LeftElbow, Bones.LeftHand, 0.4f, -1, "end-forearm-" + gore.ToString().ToLowerInvariant());
            }
            var pieces = sCoop.Dead.Pieces.Count(); if (ShipCoop.Ends.Holes(ShipCoop.Ends.Level)) right = false; sCoop.GoreLevel.Value = Gore.Full; foreach (var a in all) a.Body.Repaint();
            var longest = 0f; foreach (var a in all) { yield return Kit(a.Body, number); longest = Mathf.Max(longest, sTook); }
            yield return Shot("standing-patched"); var caps = all.SelectMany(a => Ends(a.Body)).Distinct().ToArray(); var stuck = all.Count(a => Patches(a.Body));
            yield return Close(all[2].Body, Bones.RightHip, Bones.RightKnee, 0.7f, 1, "end-thigh-patched");
            sSay("GORE LEVELS: " + string.Join("; ", ends) + "; after a kit " + string.Join(" and ", caps) + ", with patches on the suit of " + stuck + " of 4, the slowest in " + longest.ToString("F0") + " ms; pieces to touch " + pieces + " at every level" + Passed(right && caps.Length == 1 && caps[0] == "ShipCoop cap" && stuck == 4 && pieces == 3));
            sSay("FLESH made from " + BodyCuts.FleshFrom + Passed(BodyCuts.FleshFrom.StartsWith("the suit's")));
            foreach (var a in all) { a.Body.Heal(); a.Hide(); }
            sSay("A NEW LIFE: all four are whole " + all.All(a => a.Body.Look == sCoop.Kit.Look && !a.Body.Lost(Bones.LeftHand)) + Passed(all.All(a => a.Body.Look == sCoop.Kit.Look && !a.Body.Lost(Bones.LeftHand))));
            while (sCoop.Dead.All.Count > 0) sCoop.Dead.Remove(sCoop.Dead.All[0]);
        }

        // An end, seen from half a metre. along: how far from this bone to the next it was cut. way: 1 for the stump, -1 for what came off.
        static IEnumerator Close(PlayerBody body, int bone, int next, float along, int way, string name)
        {
            var was = sMe.position; var turned = sMe.rotation;
            for (var end = Time.time + 0.5f; Time.time < end; )
            {
                var from = body.Bone(bone).position; var line = body.Bone(next).position - from; var at = from + line * along; var off = line.normalized * way; var aside = Vector3.Cross(off, Vector3.up); if (aside.sqrMagnitude < 0.01f) aside = Vector3.right;
                BeamTest.Aim(sMe, at + off * 0.45f + aside.normalized * 0.15f, at); yield return null;
            }
            yield return Shot(name); sMe.transform.SetPositionAndRotation(was, turned); yield return null; yield return null;
        }

        // Straight into the end of a body that was cut through, with a lamp beside the eyes. The other pieces are hidden meanwhile. bone: one that this piece has, near its end. way: 1 to look from above, -1 from below.
        // glows: with the glow's own light, one picture for each of these strengths. Without any: one picture by a lamp, as an end that has cooled is black in the dock. The lamp is weak, as it is so close: with one of 150
        // the walls of a cockpit were as white as if the glow had done that.
        static IEnumerator Into(DeadBody dead, LimpBody piece, int bone, int way, string name, params float[] glows)
        {
            if (piece == null) { sSay("INTO " + name + ": no such piece. RESULT FAIL"); yield break; }
            var was = sMe.position; var turned = sMe.rotation; var hidden = dead.Pieces.Where(p => p != piece).SelectMany(p => p.Figure.Root.GetComponentsInChildren<Renderer>()).Where(r => r.enabled).ToArray(); foreach (var r in hidden) r.enabled = false;
            var lamp = new GameObject("ShipCoop wound light").AddComponent<Light>(); lamp.type = LightType.Point; lamp.range = 30; lamp.intensity = glows.Length > 0 ? 0 : 4;
            void Aim() { Still(dead); var b = piece.Figure.Bone(bone); var from = b.position + b.up * (way * 0.6f) + b.forward * 0.2f; BeamTest.Aim(sMe, from, b.position); lamp.transform.position = from + b.right * 0.5f + b.up * (way * 0.3f); }
            for (var end = Time.time + 0.5f; Time.time < end; ) { Aim(); yield return null; }
            var seen = LimpTest.InPicture(new[] { piece }); var wall = Hides(Eyes.position, piece.Figure.Bone(bone).position);
            sSay("INTO " + name + ": " + SawMarks.Glowing + " ends glow, in the picture: " + (seen.Length == 0 ? "nothing of that piece. LOOK, the camera isn't where it should be" : string.Join(", ", seen)) + ", before it: " + (wall == null ? "nothing" : wall + ". LOOK, that hides it"));
            if (glows.Length > 0) yield return Strengths(name, Aim, glows); else yield return Shot(name);
            UnityEngine.Object.Destroy(lamp.gameObject); foreach (var r in hidden) if (r != null) r.enabled = true;
            sMe.transform.SetPositionAndRotation(was, turned); yield return null; yield return null;
        }

        // What of the ship is around the first place, or between the two. Null: nothing. The player and the bodies don't count.
        static string Hides(Vector3 from, Vector3 at)
        {
            var to = at - from; var near = Physics.OverlapSphere(from, 0.1f, Solid(), QueryTriggerInteraction.Ignore);
            var first = near.Concat(Physics.RaycastAll(from, to, to.magnitude, Solid(), QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).Select(h => h.collider)).FirstOrDefault(c => Bodies.Of(c) == null && c.attachedRigidbody != sMe);
            return first == null ? null : first.name;
        }

        // The same view with the glow at several strengths, for the owner to choose from. Some frames for each, as the game smooths a picture over the last ones. Then the dial stands as it did.
        static IEnumerator Strengths(string name, Action aim, params float[] glows)
        {
            float was = Dials.SawMarks.Bright; yield return null;   // a picture that was asked for in this frame is taken at its end
            foreach (var glow in glows) { Dials.List.Turn(Dials.SawMarks.Bright, glow); for (var i = 0; i < 8; i++) { aim(); yield return null; } Snap(name + "-" + glow.ToString("F0")); yield return null; }
            Dials.List.Turn(Dials.SawMarks.Bright, was);
        }

        // Held where it is, piece by piece, for as long as this is called in every frame: whatever is cut off drifts out of the picture.
        static void Still(DeadBody dead) { foreach (var piece in dead.Pieces) for (var i = 0; i < Limbs.Count; i++) { var limb = piece.Limb(i); if (limb != null) limb.velocity = limb.angularVelocity = Vector3.zero; } }

        static IEnumerator Hole(PlayerBody body, int bone, int number)
        {
            var t = body.Bone(bone); var from = t.position + (Eyes.position - t.position).normalized * 1.5f; Wound.Seen(body.Motion, bone, BodyMeshes.P(from), BodyMeshes.P(t.position + t.up * 0.05f - from), out var start, out var along);
            body.Pierce(number, bone, sCoop.Wounds.Enters(body, bone, start, along), along); sCoop.Wounds.Cuts.Hole(() => body, bone, start, along, Wounds.HoleSize, number); yield return Cutting();
        }

        static bool Plane(PlayerBody body, ref int bone, float along, out P3 normal, out float away)
        {
            var kit = sCoop.Kit.Body; var axis = kit.SkinTurned[bone].Back * (kit.SkinAt[bone + 1] - kit.SkinAt[bone]); normal = (axis.Unit + new P3(0.2f, 0.1f, 0.2f)).Unit;
            return Wound.Across(kit, body.Look.Shape, ref bone, axis * along, ref normal, out away);
        }

        static IEnumerator Off(PlayerBody body, int bone, float along, int number)
        {
            if (!Plane(body, ref bone, along, out var normal, out var away) || !Wound.Stump(sCoop.Kit.Body, bone, normal, away, out var at)) { sSay("No cut through " + Bones.Names[bone] + ". RESULT FAIL"); yield break; }
            body.Lose(bone, at, normal, number); sCoop.Wounds.Cuts.Off(() => body, bone, normal, away, number, look => { if (look != null) sCoop.Dead.Loose(3, body, look, body.Bone(bone).rotation * BodyMeshes.V(normal), Vector3.zero, null); }); yield return Cutting();
        }

        // ---- What becomes of somebody by how they died (LimpBody.Become): each of them in one picture with one who only went limp

        // How far the broken joints of a body are from where the blow bends them, in degrees, and how near is near enough: what is broken hangs only loosely around that.
        internal const float Near = 30;
        internal static float Missed(LimpBody piece, Skeleton body) { var now = new Joints(body); now.Set(piece.Pose(out _, out _)); return Enumerable.Range(1, Limbs.Count - 1).Where(i => Limbs.Has(piece.Fate.Broken, i) && piece.Joint(i) != null).Select(i => Off(Limbs.Bent(now, i), piece.Fate.Gives(i))).DefaultIfEmpty(0).Max(); }
        // By the shortest turn from the one to the other. The plain difference of two such turns says up to a quarter more for an arm that is raised.
        static float Off(P3 one, P3 other) => Q4.Apart(Q4.About(one.Unit, one.Length), Q4.About(other.Unit, other.Length));
        // For each broken joint: how it is bent, how the blow bends it, about the line to the right, the one to the front and the one up, and how far apart those are.
        internal static string Bent(LimpBody piece, Skeleton body) { var now = new Joints(body); now.Set(piece.Pose(out _, out _)); return string.Join(", ", Enumerable.Range(1, Limbs.Count - 1).Where(i => Limbs.Has(piece.Fate.Broken, i) && piece.Joint(i) != null).Select(i => { P3 is_ = Limbs.Bent(now, i), to = piece.Fate.Gives(i); string Say(P3 p) => p.X.ToString("F0") + "/" + p.Y.ToString("F0") + "/" + p.Z.ToString("F0"); return Bones.Names[Limbs.Bone[i]] + " " + Say(is_) + " for " + Say(to) + " (" + Off(is_, to).ToString("F0") + ")"; })); }

        static IEnumerator ByCause()
        {
            var body = sCoop.Kit.Body; Vector3 from = Eyes.position, up = Eyes.up, right = Eyes.right, way = Eyes.forward; var facing = Quaternion.LookRotation(-way, up); var place = from + way * 2.4f + up * 0.6f; sAfter.Clear(); sLongest = 0; var block = new MaterialPropertyBlock();
            var beside = place - right * 0.35f;   // the pair stands a little to the left, or the tool in the hand hides one of them
            bool Ice(Renderer r) { r.GetPropertyBlock(block); return r.sharedMaterial.HasProperty(Coats.Freezes) && Mathf.Abs(block.GetFloat(Coats.Freezes) - Coats.Frozen) < 0.001f; }   // as the game shows a part that is frozen through
            // A knee that was hit from the front at 15 m/s; and somebody who drew arms and legs in.
            var stands = new Joints(body); stands.Set(body.Standing); var knock = Fates.Of(HurtCause.Impact, Element.None, 15, stands.At(Bones.LeftKnee), P3.Ahead * -1, stands);
            var drawn = new Joints(body); drawn.Set(body.Standing); foreach (var (bone, turn) in new[] { (Bones.LeftShoulder, -70), (Bones.RightShoulder, -50), (Bones.LeftElbow, -70), (Bones.RightElbow, -80), (Bones.LeftHip, -50), (Bones.LeftKnee, 70) }) drawn.Turn(bone, Q4.About(P3.Right, turn));
            foreach (var (name, fate, pose) in new[]
            {
                ("charred", new Fate(Coat.Charred), null), ("broken", knock, null), ("frozen", new Fate(Coat.Frosted, true), drawn.Pose),
                ("frosted", new Fate(Coat.Frosted), null)
            })
            {
                // From the side, or nobody would see which way a joint bends. Each by the camera's own line to it: two that face the same way in the room are seen from two sides.
                Quaternion View(Vector3 there) { return name != "broken" ? facing : Quaternion.AngleAxis(90, up) * Quaternion.LookRotation(Vector3.ProjectOnPlane(from - there, up), up); }
                Vector3 left = beside - right * 0.55f, next = beside + right * 0.55f; DeadBody plain = Die(0, left, View(left)), one = Die(0, next, View(next)); if (plain == null || one == null) { sSay("BY CAUSE, " + name + ": no body. RESULT FAIL"); yield break; }
                var piece = one.Pieces[0]; sCoop.Dead.Become(one, piece, fate, pose); yield return Cutting(); var frame = sSlowest;
                for (var end = Time.time + 1.5f; Time.time < end; ) { BeamTest.Aim(sMe, from, place - up * 0.75f); yield return null; }
                yield return Shot("fate-" + name); var lies = piece.Pose(out _, out _); var coats = piece.Figure.Root.GetComponentsInChildren<Renderer>().Where(r => r.HasPropertyBlock()).ToArray(); var covered = coats.Length; string is_; bool right_;
                if (name == "broken") { var off = Missed(piece, body); is_ = knock + ": each broken joint is within " + off.ToString("F0") + " degrees of where the blow bends it"; right_ = off < Near && piece.Fate.Broken != 0; }
                else if (name == "frozen")
                {
                    var ice = coats.Count(Ice); var made = coats.Count(r => r.sharedMaterial.name.EndsWith(" frozen")); var off = lies.Far(pose); var spin = Enumerable.Range(0, Limbs.Count).Max(i => piece.Limb(i).angularVelocity.magnitude);
                    var pulled = 0f; for (var n = 0; n < 50; n++) { if (n < 30) piece.Limb(Limbs.LeftForearm).AddForce(up * (n < 15 ? 600 : -600)); yield return new WaitForFixedUpdate(); pulled = Mathf.Max(pulled, piece.Pose(out _, out _).Far(pose)); }   // as hard as somebody who tears at it with 60 kg: "nothing of it goes limp"
                    is_ = "after 1.5 s a joint is " + off.ToString("F1") + " degrees from where it froze, turning at most " + spin.ToString("F2") + " a second, and at most " + pulled.ToString("F1") + " while a forearm is pulled up and down with 600 N. Of " + covered + " parts of the suit " + ice + " had the game's ice at " + Coats.Frozen.ToString("F2") + ", " + made + " by a material made for it";
                    right_ = off < 5 && spin < 1 && pulled < 5 && piece.Fate.Stiff && covered > 3 && ice == covered && made > 0;
                }
                else { is_ = covered + " parts of the suit are covered"; right_ = covered > 0 && piece.Fate.Coat == fate.Coat; }
                sSay("BY CAUSE, " + name + ": " + is_ + Hoped(frame) + Passed(right_ && plain.Pieces[0].Figure.Look == sCoop.Kit.Look && !plain.Pieces[0].Fate.Any)); sCoop.Dead.Remove(one); sCoop.Dead.Remove(plain); yield return null;
            }

            // Cut in two by what killed them: the cut is made first, and both halves are charred.
            var cut = Die(0, place, facing); if (cut == null) { sSay("BY CAUSE, halves: no body. RESULT FAIL"); yield break; }
            var whole = cut.Pieces[0]; AtWaist(cut, whole); sCoop.Dead.Become(cut, whole, new Fate(Coat.Charred)); yield return Cutting(); for (var end = Time.time + 0.5f; Time.time < end; ) { BeamTest.Aim(sMe, from, place - up * 0.75f); yield return null; }
            yield return Shot("fate-halves"); var black = cut.Pieces.Count(p => p.Fate.Coat == Coat.Charred && p.Figure.Coat == Coat.Charred); sSay("BY CAUSE, cut in two: " + black + " of " + cut.Pieces.Count + " halves are charred" + Passed(cut.Pieces.Count == 2 && black == 2)); Insides("of charred halves", cut.Pieces.Select(p => p.Figure.Look)); sCoop.Dead.Remove(cut);
        }

        // ---- The player themselves

        static IEnumerator Own()
        {
            var wounds = sCoop.Wounds; var me = sCoop.Own.Player; var body = sCoop.Own.Body; var hands = UnityEngine.Object.FindObjectOfType<EquipmentController>(); AccessTools.Method(typeof(EquipmentController), "SetEquipment").Invoke(hands, new object[] { EquipmentController.Equipment.CuttingTool });
            yield return Steps.Seconds(1.5f); yield return Shot("own-before"); sTold.Clear();   // the body that ByCause cuts in two was told of too
            var t = body.Bone(Bones.Spine1); Wound.Seen(body.Motion, Bones.Spine1, BodyMeshes.P(t.position + t.forward), BodyMeshes.P(-t.forward), out var start, out var along); wounds.Hole(me, 1, Bones.Spine1, start, along); yield return Cutting(); var hole = Times; var slowest = sSlowest;
            var leg = Bones.LeftKnee; var fine = Plane(body, ref leg, 0.5f, out var n1, out var a1); wounds.Limb(me, 2, leg, n1, a1, sMe.velocity); yield return Cutting(); slowest = Mathf.Max(slowest, sSlowest);
            var arm = Bones.RightElbow; fine &= Plane(body, ref arm, 0.5f, out var n2, out var a2); wounds.Limb(me, 3, arm, n2, a2, sMe.velocity); yield return Cutting(); slowest = Mathf.Max(slowest, sSlowest);
            yield return Steps.Seconds(1); var arms = hands.GetComponentsInChildren<SkinnedMeshRenderer>(true).Concat(UnityEngine.Object.FindObjectOfType<GrabController>().GetComponentsInChildren<SkinnedMeshRenderer>(true)).FirstOrDefault(r => r.name == "geo_arms");
            var ours = arms != null && arms.sharedMesh != null && arms.sharedMesh.name == "ShipCoop own arms"; var loose = sCoop.Dead.All.Count(d => d.Limb && d.Player == me);
            sSay("YOURSELF: a hole, a shin and the right forearm. The hole: " + hole + "; the longest frame of all " + slowest.ToString("F0") + " ms; the game's arms are cut " + ours + ", loose limbs " + loose + "; told to blood and sounds: " + string.Join(", ", sTold.Select(w => w.Is + " " + Bones.Names[w.Bone])) + Hoped(slowest) + Passed(fine && ours && loose == 2 && sTold.Count == 3 && sTold.All(w => w.Own && !w.Dead && Fits(w)))); yield return Shot("own-stump");
            var level = Quaternion.LookRotation(Vector3.ProjectOnPlane(sMe.transform.forward, Vector3.up), Vector3.up);
            for (float gone = 0; gone < 0.8f; gone += Time.deltaTime) { var turn = Quaternion.RotateTowards(sMe.rotation, level * Quaternion.Euler(70, 0, 0), 150 * Time.deltaTime); sMe.velocity = sMe.angularVelocity = Vector3.zero; sMe.rotation = turn; sMe.transform.rotation = turn; yield return null; }
            yield return Shot("own-down"); var bare = arms == null || arms.sharedMesh == null ? 0 : arms.sharedMesh.subMeshCount; wounds.Patched(me, 3); yield return Cutting(); for (var end = Time.realtimeSinceStartup + 3; bare > 0 && arms.sharedMesh.subMeshCount == bare && Time.realtimeSinceStartup < end; ) yield return null;
            yield return Shot("own-patched"); var caps = Ends(body); bool stuck = Patches(body), armToo = bare > 0 && arms.sharedMesh.subMeshCount > bare; wounds.NewLife(me); yield return null; yield return null;
            var whole = arms != null && arms.sharedMesh != null && arms.sharedMesh.name != "ShipCoop own arms" && body.Look == sCoop.Kit.Look; sSay("YOURSELF, after a kit " + string.Join(" and ", caps) + ", patches on the suit " + stuck + " and on the game's arms " + armToo + ", and in the next life whole " + whole + Passed(whole && stuck && armToo && caps.Contains("ShipCoop cap") && !caps.Contains("ShipCoop flesh") && sClosed.Contains(3) && sClosed.Contains(int.MaxValue))); yield return Shot("own-after");
            for (float gone = 0; gone < 0.8f; gone += Time.deltaTime) { var turn = Quaternion.RotateTowards(sMe.rotation, level, 150 * Time.deltaTime); sMe.velocity = sMe.angularVelocity = Vector3.zero; sMe.rotation = turn; sMe.transform.rotation = turn; yield return null; }
            while (sCoop.Dead.All.Count > 0) sCoop.Dead.Remove(sCoop.Dead.All[0]);
        }

        // ---- The dead, and the player's own cutter

        static DeadBody Die(int player, Vector3 at, Quaternion view)
        {
            var a = Figure(player, at, view); if (a.Body == null) return null; var figure = a.Release(); a.Hide(); return figure == null ? null : sCoop.Dead.Add(figure, player, Vector3.zero, Vector3.zero, false);
        }

        static IEnumerator Sawn()
        {
            BeamTest.Ready(); var tool = UnityEngine.Object.FindObjectOfType<CuttingToolController>(); if (tool == null) { sSay("OWN CUTTER: none there. RESULT FAIL"); yield break; }
            sTold.Clear(); sAfter.Clear(); sLongest = 0; var facing = Quaternion.LookRotation(-Eyes.forward, Eyes.up); var from = sMe.position; var eyes = Eyes.position; var looks = Eyes.rotation; var dead = Die(1, eyes + Eyes.forward * 3 + Eyes.up * 0.6f, facing); if (dead == null) { sSay("OWN CUTTER: no body. RESULT FAIL"); yield break; }
            tool.SetCutterMode(CuttingToolController.CutterMode.Scalpel); yield return Steps.Seconds(1);
            var chest = dead.Pieces[0]; for (var end = Time.time + 0.5f; Time.time < end; ) { BeamTest.Aim(sMe, eyes, chest.Limb(Limbs.Chest).worldCenterOfMass); yield return null; }
            BeamTest.Press(380); var start = Time.time; var burning = false; while (Time.time < start + 6 && dead.Holes < 2) { if (!burning && Time.time > start + 0.5f) { burning = true; Snap("dead-burning"); } BeamTest.Aim(sMe, eyes, dead.Holes == 0 ? chest.Limb(Limbs.Chest).worldCenterOfMass : chest.Limb(Limbs.LeftThigh).worldCenterOfMass); yield return null; }
            var took = Time.time - start; BeamTest.LetGo(); yield return Cutting(); sSay("STINGER on a body: " + dead.Holes + " holes in " + took.ToString("F1") + " s, and it looks it " + (chest.Figure.Look != sCoop.Kit.Look) + Passed(dead.Holes == 2 && chest.Figure.Look != sCoop.Kit.Look)); yield return Shot("dead-holes");

            // Three cuts with the splitsaw, each through the middle of what is still there. The fourth does nothing.
            tool.SetCutterMode(CuttingToolController.CutterMode.Cutter); yield return Steps.Seconds(1); var pieces = new List<int>(); var made = false; var frames = 0; var apart = 0f; var slowest = 0f;
            for (var n = 0; n < 4; n++)
            {
                var piece = dead.Pieces.OrderByDescending(p => p.Mass).First(); for (var end = Time.time + 0.6f; Time.time < end; ) { BeamTest.Aim(sMe, eyes, piece.Middle()); yield return null; }
                var cuts = dead.Cuts; BeamTest.Press(380); for (var end = Time.time + 2; Time.time < end && dead.Cuts == cuts; ) { BeamTest.Aim(sMe, eyes, piece.Middle()); yield return null; if (Time.time > end - 1.7f) BeamTest.LetGo(); if (n == 0 && frames++ == 12) Snap("dead-sawing"); }
                BeamTest.LetGo();
                if (dead.Cuts == cuts && n < 3)   // then the rest of this can still be seen, but it has failed
                {
                    made = true; var m = piece.Middle(); Vec one = V(m - Eyes.right * 4), other = V(m + Eyes.right * 4), here = V(m); sCoop.Wounds.Swung(new CutFlash { Seconds = 0.5f, FromA = here, ToA = one, FromB = here, ToB = other });
                    for (var end = Time.time + 1; Time.time < end; ) { BeamTest.Aim(sMe, eyes, m); yield return null; }
                }
                yield return Cutting(); slowest = Mathf.Max(slowest, sSlowest); pieces.Add(dead.Pieces.Count); for (var end = Time.time + 1.2f; Time.time < end; ) { yield return null; apart = Mathf.Max(apart, dead.Pieces.Max(p => p.Apart())); } yield return Shot("dead-cut-" + (n + 1));
            }
            var speeds = dead.Pieces.Max(p => Enumerable.Range(0, Limbs.Count).Max(i => p.Limb(i) == null ? 0 : p.Limb(i).velocity.magnitude));
            // Each wound is on a piece that has the bone which it goes along with by now, or it would stop bleeding, or its blood would hang in the air. That bone is another one when only the shorter end of a cut limb is left there.
            var places = sTold.Select(sCoop.Wounds.Where).ToArray(); var ends = sTold.Where((w, i) => places[i] is WoundPlace p && p.Bone != w.Bone).Select(w => w.Is + " " + Bones.Names[w.Bone]).ToArray();
            var lost = sTold.Where((w, i) => !(places[i] is WoundPlace there) || !dead.Pieces.Any(p => p.Figure == there.Body && p.Plan.Limb[there.Bone] >= 0)).Select(w => w.Is + " " + Bones.Names[w.Bone] + On(dead, w)).ToArray();
            sSay("SPLITSAW on a body: cuts " + dead.Cuts + ", pieces after each " + string.Join(" ", pieces) + (made ? " (the player's own saw did nothing, so the test swung it)" : "") + "; the longest frame " + slowest.ToString("F0") + " ms, joints open by at most " + (apart * 1000).ToString("F0") + " mm, the fastest limb at the end " + speeds.ToString("F1") + " m/s; told: " + string.Join(", ", sTold.Select(w => w.Is + " " + Bones.Names[w.Bone])) + "; of these no piece has " + (lost.Length == 0 ? "none" : string.Join(", ", lost)) + ", and on the shorter end of a limb: " + (ends.Length == 0 ? "none" : string.Join(", ", ends)) +
                Hoped(slowest) + Passed(!made && lost.Length == 0 && dead.Cuts == Dials.Bodies.Cuts.Whole && pieces[0] > 1 && pieces.Last() == pieces[2] && apart < 0.08f && speeds < 5 && sTold.Count(w => w.Is == WoundKind.Hole) == 2 && sTold.Count >= 5 && sTold.All(w => w.Dead && Fits(w))));
            Insides("of a body that was sawn three times", dead.Pieces.Select(p => p.Figure.Look));
            // The three heaviest pieces from close by, from where the strongest light comes, or they are black against the sky.
            var sun = UnityEngine.Object.FindObjectsOfType<Light>().Where(l => l.type == LightType.Directional && l.isActiveAndEnabled).OrderByDescending(l => l.intensity).FirstOrDefault(); var shines = sun == null ? Eyes.forward : sun.transform.forward; var near = 0;
            foreach (var piece in dead.Pieces.OrderByDescending(p => p.Mass).Take(3).ToArray()) { for (var end = Time.time + 0.5f; Time.time < end; ) { var m = piece.Middle(); BeamTest.Aim(sMe, m - shines * 1.2f, m); yield return null; } yield return Shot("dead-near-" + ++near); }
            sCoop.Dead.Remove(dead); yield return Back(eyes, looks); yield return Meanwhile(eyes); yield return Back(eyes, looks); sMe.position = from;
        }

        // Where a wound is on its bone, and how much of that bone each piece has.
        static string On(DeadBody dead, FreshWound w)
        {
            if (w.Bone + 1 >= Bones.All) return ""; var body = sCoop.Kit.Body; var way = body.SkinTurned[w.Bone].Back * Wound.Axis(body, w.Bone, out var length); var share = P3.Dot(BodyMeshes.P(w.Asked ?? w.At), way) / length;
            return " (at " + (share * 100).ToString("F0") + "% of the bone, and the pieces have " + string.Join(" and ", dead.Pieces.Select(p => p.Figure.Look.Is).Where(p => p.Has(w.Bone)).Select(p => (p.From(w.Bone) * 100).ToString("F0") + " to " + (p.To(w.Bone) * 100).ToString("F0") + "%")) + ")";
        }

        // One slow swing across, with a body at the end of its way. Meanwhile somebody falls in the middle of it, in two, as if this swing had killed them. It cuts the one that lay there, and leaves the other one alone: it cut that one
        // again, and a thin slice of them was left over (the owner, 2026-12-25).
        static IEnumerator Meanwhile(Vector3 eyes)
        {
            const float Takes = 2, Falls = 0.2f, Aside = 0.9f; var right = Eyes.right; var ahead = eyes + Eyes.forward * 3 + Eyes.up * 0.6f; var facing = Quaternion.LookRotation(-Eyes.forward, Eyes.up);
            var lay = Die(1, ahead + right * Aside, facing); if (lay == null) { sSay("CUT MEANWHILE: no body. RESULT FAIL"); yield break; }
            for (var end = Time.time + 0.5f; Time.time < end; ) { BeamTest.Aim(sMe, eyes, ahead); yield return null; }
            var m = lay.Pieces[0].Middle() - right * Aside; sCoop.Wounds.Swung(new CutFlash { Seconds = Takes, FromA = V(m), ToA = V(m - right * 1.2f), FromB = V(m), ToB = V(m + right * 1.2f) });
            DeadBody fell = null; var start = Time.time;
            while (Time.time < start + Takes + 0.3f)
            {
                BeamTest.Aim(sMe, eyes, m); yield return null; if (fell != null || Time.time < start + Falls) continue;
                fell = Die(2, ahead, facing); if (fell == null) { sSay("CUT MEANWHILE: nobody falls. RESULT FAIL"); break; }
                AtWaist(fell, fell.Pieces[0]); fell.Cuts = 0;   // what killed them isn't one of the cuts, as in Bodies.Killed
            }
            yield return Cutting(); yield return Shot("dead-meanwhile"); int cuts = fell == null ? -1 : fell.Cuts, pieces = fell == null ? 0 : fell.Pieces.Count;
            sSay("CUT MEANWHILE: the body that lay there has " + lay.Cuts + " cut and " + lay.Pieces.Count + " pieces, the one that fell in two " + Falls + " s into a swing of " + Takes + " s has " + cuts + " more and " + pieces + " pieces" + (lay.Cuts > 0 ? "" : ". Between the saw and the one that lay there: " + Between(lay.Pieces[0].Middle())) + Passed(lay.Cuts == 1 && lay.Pieces.Count > 1 && cuts == 0 && pieces == 2));
            sCoop.Dead.Remove(lay); if (fell != null) sCoop.Dead.Remove(fell);
        }

        // One shot of the player's own saw through a part of the ship and through a dead body in front of that: sparks on the body, and ends that glow for as long as the game's own cuts do. The pictures have both side by side.
        // Where somebody's eyes are, so far before these, for a splitsaw aimed straight ahead to go through his trunk. The cut goes only 0.09 of that far to either side. When he stood 0.15 of it aside, a forearm was all
        // that was ever in it, for as long as the idle held one there.
        static Vector3 Before(Vector3 from, float far) => from + Eyes.forward * far + Eyes.right * (far * 0.05f) + Eyes.up * 0.6f;

        // What a body can't be in. And whether one that looks at the player has room there, with the pack behind it.
        static int Solid() { var solid = 0; for (var layer = 0; layer < 32; layer++) if (!Physics.GetIgnoreLayerCollision(LimpBody.Layer, layer)) solid |= 1 << layer; return solid; }
        static bool Fits(Vector3 at) { var back = at + Eyes.forward * 0.1f; return !Physics.CheckCapsule(back + Eyes.up * 0.1f, back - Eyes.up * 1.25f, 0.45f, Solid(), QueryTriggerInteraction.Ignore); }

        // A place around the player where one has room, straight ahead if there is. Whoever looks into it from half a metre away stands in the same room then: in a wall there is only the wall to be seen (run 133, 30 December).
        static Vector3 Free()
        {
            foreach (var far in new[] { 3, 2.3f, 1.7f }) foreach (var turn in new[] { 0, 40, -40, 80, -80, 130, -130, 180 })
                { var at = Eyes.position + Quaternion.AngleAxis(turn, Eyes.up) * Eyes.forward * far + Eyes.up * 0.6f; if (Fits(at)) return at; }
            return Eyes.position + Eyes.forward * 3 + Eyes.up * 0.6f;
        }

        // How far before the eyes he has room, or 0. The part that they look at says little: glass lies deep in its frame, and whoever is put into that is pushed out of the shot before it comes.
        static float Room(Vector3 from, Vector3 at)
        {
            foreach (var far in new[] { 2.3f, 2, 1.7f, 1.4f }) if (Vector3.Distance(from, at) > far + 0.5f && Fits(Before(from, far))) return far;
            return 0;
        }

        static IEnumerator Marks()
        {
            var tool = UnityEngine.Object.FindObjectOfType<CuttingToolController>(); var saw = UnityEngine.Object.FindObjectOfType<CuttingController>(); if (tool == null || saw == null) { sSay("SPARKS: no saw. RESULT FAIL"); yield break; }
            tool.SetCutterMode(CuttingToolController.CutterMode.Cutter); yield return Steps.Seconds(1); var stood = sMe.position; var mask = saw.RaycastLayerMask.value; StructurePart part = null; Vector3 at = Vector3.zero, from = Vector3.zero; var tried = 0; var takes = 0; var far = 0f;
            foreach (var one in ShipCoop.Cutting.All().Select(p => p.Value).Where(p => p != null && p.CuttingTargetable != null && p.CuttingTargetable.IsCuttable).OrderBy(p => (p.transform.position - stood).sqrMagnitude).ToArray())
            {
                var spot = BeamTest.Spot(one, mask, out at, 3); if (spot == null) continue; if (++tried > 20) break;
                from = spot.Value; for (var end = Time.time + 0.4f; Time.time < end; ) { BeamTest.Aim(sMe, from, at); yield return null; }
                if (!saw.AnyValidTargetables) continue; takes++; far = Room(from, at); if (far > 0) { part = one; break; }
            }
            if (part == null) { sSay("SPARKS: of " + tried + " parts in view the saw takes " + takes + ", and somebody has room before none of them. RESULT FAIL"); sMe.position = stood; yield break; }
            Vector3 up = Eyes.up, way = Eyes.forward, place = Before(from, far);
            var dead = Die(1, place, Quaternion.LookRotation(-way, up)); if (dead == null) { sSay("SPARKS: no body. RESULT FAIL"); sMe.position = stood; yield break; }
            var put = dead.Pieces[0].Middle(); for (var end = Time.time + 0.4f; Time.time < end; ) { BeamTest.Aim(sMe, from, at); yield return null; }
            var stands = dead.Pieces[0].Middle(); Snap("marks-before"); BeamTest.Aim(sMe, from, at); yield return null;

            SawMarks.Sprays = 0; SawMarks.Met = SawMarks.Burnt = 0; var parts = ShipCoop.Cutting.All().Count(); var shown = false; var start = Time.time; BeamTest.Press(380);
            while (Time.time < start + 2 && (dead.Cuts == 0 || Time.time < start + 1)) { if (!shown && SawMarks.Met > 0.05f) { shown = true; Snap("marks-sparks"); } BeamTest.Aim(sMe, from, at); yield return null; if (Time.time > start + 0.3f) BeamTest.LetGo(); }
            BeamTest.LetGo(); sSay("SPARKS on a body: " + SawMarks.Sprays + " times, on for " + SawMarks.Burnt.ToString("F2") + " s of the " + SawMarks.Met.ToString("F2") + " s in which a beam met it, wanted " + Dials.SawMarks.Sparks.Now.ToString("F0") + "%; the same shot made " + (ShipCoop.Cutting.All().Count() - parts) + " more parts of the ship. The body was put " + far.ToString("F1") + " m before the eyes; at the shot its middle was " + Vector3.Distance(stands, put).ToString("F2") + " m from there, and " + Vector3.ProjectOnPlane(stands - from, way).magnitude.ToString("F2") + " m from the line of the beam" + Passed(shown && SawMarks.Burnt > 0 && SawMarks.Burnt < SawMarks.Met));

            // From above, as the ends of a cut that goes across can't be seen from the same height.
            yield return Cutting(); var ends = SawMarks.Ends.Count; var beside = ends == 0 ? 99 : SawMarks.Ends.Max(e => dead.Pieces.Min(p => Vector3.Distance(p.Middle(), e.Place))); var above = from + up * 1.2f + way * (far - 1.5f); if (Physics.CheckSphere(above, 0.5f, mask)) above = from; var middle = place - up * 0.6f;
            var since = dead.Pieces.SelectMany(p => p.Figure.Look.Shape.Parts).Max(p => p.Since); var lasts = SawMarks.Lasts; var next = 0; var most = 0; int sizzles = 0, cuts = 0, told = 0; var last = 0f; var names = new[] { "marks-hot", "marks-half", "marks-cooled" }; var when = new[] { 0.8f, lasts / 2, lasts + 0.4f };
            void Aim() { Still(dead); BeamTest.Aim(sMe, above, middle); }
            while (since > 0 && next < names.Length)
            {
                Aim(); yield return null; if (SawMarks.Glowing > 0) { last = Time.time; most = Mathf.Max(most, SawMarks.Glowing); sizzles = Mathf.Max(sizzles, OurSounds.Sizzling); told = Mathf.Max(told, SawMarks.Ends.Count); cuts = Mathf.Max(cuts, SawMarks.Ends.Select(e => e.Left).Distinct().Count()); }
                if (Time.time - since >= when[next]) { Snap(names[next]); if (next++ == 0) yield return Strengths("marks-hot", Aim, sGlows); }
            }
            sSay("GLOW: " + most + " ends of " + dead.Pieces.Count + " pieces, for " + (last - since).ToString("F1") + " s. The game's own cuts glow for " + lasts.ToString("F1") + " s. Told of for sounds: " + ends + " ends, at most " + beside.ToString("F2") + " m from the middle of a piece, and " + SawMarks.Ends.Count + " in the end" + (dead.Cuts > 0 ? "" : ". The body wasn't cut. Between the saw and it: " + Between(dead.Pieces[0].Middle())) + Passed(lasts > 0 && since > 0 && most >= 2 && ends >= 2 && beside < Farthest && SawMarks.Ends.Count == 0 && Mathf.Abs(last - since - lasts) < 0.3f));
            for (var end = Time.time + 0.5f; Time.time < end; ) { Still(dead); yield return null; }
            sSay("SIZZLE: " + sizzles + " at once for the " + told + " ends of " + cuts + " cuts, wanted one for each cut, and " + OurSounds.Sizzling + " half a second after the glow" + Passed(sizzles > 0 && sizzles <= cuts && cuts < told && OurSounds.Sizzling == 0));
            yield return null; yield return null; sCoop.Dead.Remove(dead); sMe.position = stood;
        }

        static Vec V(Vector3 v) { return new Vec(v.x, v.y, v.z); }

        static IEnumerator Dead()
        {
            // Cut while a hand has it: what is held stays in it. By the upper arm: a forearm that hangs down is below the waist, and goes with the hips.
            var facing = Quaternion.LookRotation(-Eyes.forward, Eyes.up); var cuts = sCoop.Wounds.Cuts; var held = Die(2, Free(), facing); if (held == null) { sSay("HELD: no body. RESULT FAIL"); yield break; }
            yield return new WaitForFixedUpdate(); yield return null; var piece = held.Pieces[0]; var arm = piece.Limb(Limbs.LeftArm); Sharing.TestHold = arm; yield return null; AtWaist(held, piece); yield return Cutting(); yield return null;
            sSay("CUT WHILE HELD: " + held.Pieces.Count + " pieces, the hand still has the same arm " + (arm != null && piece.Limb(Limbs.LeftArm) == arm && piece.Held) + ", on the piece with the head " + piece.HasHead + Passed(held.Pieces.Count == 2 && arm != null && piece.Limb(Limbs.LeftArm) == arm && piece.Held && piece.HasHead));
            Sharing.TestHold = null; Insides("of a waist", held.Pieces.Select(p => p.Figure.Look));
            // Hot, at each strength, and what is inside only once it has cooled.
            var lower = held.Pieces.FirstOrDefault(p => !p.HasHead); yield return Into(held, lower, Bones.Pelvis, 1, "inside-waist-hot", sGlows); for (var end = Time.time + SawMarks.Lasts + 1; Time.time < end && SawMarks.Glowing > 0; ) { Still(held); yield return null; }
            yield return Into(held, held.Pieces.FirstOrDefault(p => p.HasHead), Bones.Spine2, -1, "inside-waist-up"); yield return Into(held, lower, Bones.Pelvis, 1, "inside-waist-down"); sCoop.Dead.Remove(held);

            // When cutting fails on this PC, the pieces are there all the same.
            var instead = Die(3, Eyes.position + Eyes.forward * 3 + Eyes.up * 0.6f, facing); cuts.Fails = true; AtWaist(instead, instead.Pieces[0]); yield return Cutting(); cuts.Fails = false; yield return Steps.Seconds(0.8f); yield return Shot("dead-instead");
            sSay("WHEN CUTTING FAILS: " + instead.Pieces.Count + " pieces, shown with the uncut suit " + instead.Pieces.All(p => p.Figure.Look.StandsIn) + Passed(instead.Pieces.Count == 2 && instead.Pieces.All(p => p.Figure.Look.StandsIn))); sCoop.Dead.Remove(instead);

            // The player's own death, and then in two: the view stays with the head.
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager; var me = manager.CreateEntityQuery(typeof(SingletonLocalPlayer)).GetSingletonEntity(); var health = manager.GetComponentData<HealthComponent>(me); health.Current = 0; manager.SetComponentData(me, health);
            for (var end = Time.time + 5; !sCoop.Dead.Watching && Time.time < end; ) yield return null; if (!sCoop.Dead.Watching) { sSay("OWN DEATH: no body. RESULT FAIL"); yield break; }
            yield return Steps.Seconds(0.3f); var mine = sCoop.Dead.All.Last(); AtWaist(mine, mine.Pieces[0]); var off = 0f; var start = Time.time; var other = new string[0];
            Action<UnityEngine.Rendering.ScriptableRenderContext, Camera> draws = (context, by) => { if (by.transform != LynxCameraController.MainCameraTransform) return; var head = mine.Pieces.FirstOrDefault(p => p.HasHead); off = head == null ? 99 : Mathf.Max(off, Vector3.Distance(by.transform.position, sCoop.Dead.From(head))); };
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += draws;
            try
            {
                for (var shot = false; Time.time < start + 3; )
                {
                    yield return null; if (shot || Time.time - start < 1.5f) continue;
                    shot = true; other = LimpTest.InPicture(mine.Pieces.Where(p => !p.HasHead), mine.Pieces.FirstOrDefault(p => p.HasHead)); ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-wound-own-halves.png"));
                }
            }
            finally { UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= draws; }
            sSay("OWN DEATH, cut in two: " + mine.Pieces.Count + " pieces, the view at most " + (off * 100).ToString("F1") + " cm from the head's eyes, seen from inside " + mine.Pieces.Count(p => p.Figure.Own) + ", of the other half to be seen after 1.5 s: " + (other.Length == 0 ? "nothing" : string.Join(", ", other)) + Passed(mine.Pieces.Count == 2 && off < 0.02f && mine.Pieces.Count(p => p.Figure.Own) == 1 && other.Length > 0));
            var screen = Resources.FindObjectsOfTypeAll<GameOverMessageController>().OrderByDescending(s => s.isActiveAndEnabled).FirstOrDefault(s => s.gameObject.scene.IsValid()); if (screen != null) AccessTools.Method(typeof(GameOverMessageController), "RespawnPlayer").Invoke(screen, null);
            for (var end = Time.time + 30; Time.time < end && sCoop.Dead.Watching; ) yield return null; yield return Steps.Seconds(2);
            sSay("BACK, with both halves still there " + (mine.Pieces.Count == 2 && sCoop.Dead.All.Contains(mine)) + Passed(!sCoop.Dead.Watching && sCoop.Dead.All.Contains(mine) && mine.Pieces.All(p => !p.Figure.Own))); sCoop.Dead.Remove(mine);
        }

        // A death as the damage work says it (Wounds.Dies): the game knows nothing of it, so it works in Free Play too. A splitsaw through the chest.
        static IEnumerator ByOneCall()
        {
            yield return Steps.Seconds(1); var me = sCoop.MyNumber; var told = 0; var how = new Death(); Action<DeadBody, Death> hears = (d, death) => { told++; how = death; }; var way = new P3(0.2f, 1, 0.1f).Unit; var before = sCoop.Dead.All.Count;
            sCoop.Dead.Fell += hears; bool first = sCoop.Wounds.Dies(me, HurtCause.Splitsaw, Bones.Spine2, new P3(), way), again = sCoop.Wounds.Dies(me, HurtCause.Splitsaw, Bones.Spine2, new P3(), way); sCoop.Dead.Fell -= hears;
            if (!sCoop.Dead.Watching) { sSay("BY ONE CALL: no body, it said " + first + ". RESULT FAIL"); yield break; }
            var dead = sCoop.Dead.All.Last(); yield return Cutting(); yield return Steps.Seconds(1); yield return Shot("one-call"); var pieces = dead.Pieces.Count; var head = dead.Pieces.FirstOrDefault(p => p.HasHead);
            sSay("BY ONE CALL: " + pieces + " pieces, the others hear of it " + told + " times, with a pose " + (how.Pose != null) + ", looking out of the head " + (head != null && Vector3.Distance(Eyes.position, sCoop.Dead.From(head)) < 0.05f) + ", bodies " + before + " then " + sCoop.Dead.All.Count + ", cuts that count " + dead.Cuts +
                Passed(first && again && pieces == 2 && told == 1 && how.Pose != null && head != null && Vector3.Distance(Eyes.position, sCoop.Dead.From(head)) < 0.05f && sCoop.Dead.All.Count == before + 1 && dead.Cuts == 0));
            sCoop.Wounds.NewLife(me); yield return Steps.Seconds(1); var own = sCoop.Own.Body; Look(dead); yield return Steps.Seconds(0.3f); yield return Shot("one-call-back");
            sSay("BACK by one call: looking out of the old body " + sCoop.Dead.Watching + ", a new own body " + (own != null && own.Root.activeSelf) + ", the view " + Vector3.Distance(Eyes.position, sMe.position).ToString("F1") + " m from the player" + Passed(!sCoop.Dead.Watching && own != null && own.Root.activeSelf && Vector3.Distance(Eyes.position, sMe.position) < 1.5f)); sCoop.Dead.Remove(dead);
        }
        static void Look(DeadBody dead) { var turn = Quaternion.LookRotation(dead.Pieces[0].Middle() - Eyes.position, sMe.transform.up); sMe.velocity = sMe.angularVelocity = Vector3.zero; sMe.rotation = turn; sMe.transform.rotation = turn; }

        static void AtWaist(DeadBody dead, LimpBody piece)
        {
            var pose = piece.Pose(out var place, out var facing); var bone = piece.Figure.Bone(Bones.Spine1); var up = BodyMeshes.P(Quaternion.Inverse(facing) * bone.up).Unit; sCoop.Dead.InTwo(dead, piece, pose, up, P3.Dot(up, BodyMeshes.P(Quaternion.Inverse(facing) * (bone.position - place))) + 0.03f);
        }
    }
}
