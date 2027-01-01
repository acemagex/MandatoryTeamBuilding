// Test only (solo, share=9): bodies against the ship's real hull, for what the tests without the game can't know: whether the looks along the way (BodySenses.Ahead) and behind the pack (Rear) find it.
// Another player's figure flies into a flat piece of the hull at 5, 10 and 20 m/s, back first and chest first, and leans against it with its back, straight and slanted. The test moves its eyes, a sixtieth of
// a second for each frame that the PC shows, so a slow PC changes nothing. How deep the suit is in the hull is measured at every point of it, by a ray to the hull itself.
// Then the player themself flies into the same place: how near the game lets the eyes come, and that the knock is told and bends the body.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    static class HullTest
    {
        const float Frame = 1 / 60f, Ball = 0.3f, Comes = 0.4f;   // seconds; metres from the hull at which the game stops the eyes; seconds of the way there
        const float Most = 0.03f;                                 // metres that a point may be in the hull. Without the game it was 1.8 cm at most, a boot
        const float Touches = 0.001f;                             // metres that the ball is in the hull at contact, so that it surely touches it: the look ahead leaves that out, and until 1 January 2027 it was a matter of a hair whether it did
        const float Room = 8.5f, Little = 4.5f;                   // metres in front of the hull that have to be free: at 20 m/s they are gone in 0.4 s. With little room there is no flight at 20
        const float Free = -9;

        static Coop sCoop; static string sFolder; static Action<string> sSay; static Camera sCamera; static Light sLight; static int sWalls; static double sTime; static Avatar sFigure;

        // The place on the hull, in the space of the part that it is on: a ship can drift.
        static Transform sOn; static Vector3 sAt, sOut, sUp;
        static Vector3 At => sOn.TransformPoint(sAt); static Vector3 Out => sOn.TransformDirection(sOut); static Vector3 Up => sOn.TransformDirection(sUp); static Vector3 Side => Vector3.Cross(Up, Out);
        static float sSide;   // on which side the camera has a clear view, and how far away
        static float sRoom, sHigh;   // how much is free in front of it, and how high the highest rib or pipe on it stands out: a point that touches that one is no deeper in the hull than that

        static string Cm(float metres) => metres <= Free ? "nothing near it" : metres > 0 ? (metres * 100).ToString("F1") + " cm in it" : (-metres * 100).ToString("F1") + " cm free";
        static void Check(string what, bool yes, string how) => sSay("HULL " + what + ": " + how + ". RESULT " + (yes ? "PASS" : "FAIL"));

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            sCoop = coop; sFolder = folder; sSay = say; sTime = 100;
            for (var end = Time.realtimeSinceStartup + 60; (!coop.Kit.Ready && !coop.Kit.Failed || sWalls == 0) && Time.realtimeSinceStartup < end; ) { OwnCutter.SawLooks(out _, out sWalls); yield return null; }
            var figures = new List<Avatar>(); yield return BodyTest.Dressed(coop, figures, say); sFigure = figures[0];
            if (sFigure.Body == null || sWalls == 0) { Check("a body and the hull's layers", false, "a body " + (sFigure.Body != null) + ", layers " + sWalls); yield break; }
            var found = Find(out var ship, out var why); Check("a flat place on the ship's hull", found && ship, why); if (!found) yield break;

            var eyes = LynxCameraController.MainCamera; sCamera = new GameObject("ShipCoop hull camera").AddComponent<Camera>(); sCamera.CopyFrom(eyes); sCamera.depth = eyes.depth + 10; sCamera.fieldOfView = 45;
            sLight = new GameObject("ShipCoop hull light").AddComponent<Light>(); sLight.type = LightType.Point; sLight.range = 30; sLight.intensity = 150;
            var hidden = Resources.FindObjectsOfTypeAll<Canvas>().Where(c => c.gameObject.scene.IsValid() && c.enabled).ToArray(); foreach (var c in hidden) c.enabled = false;

            foreach (var back in new[] { true, false }) foreach (var speed in new[] { 5f, 10f, 20f }) if (speed * Comes < sRoom) yield return Flies(back, speed);
            yield return Leans("straight", 0, true, true); yield return Leans("straight, without looking", 0, false, true);
            yield return Leans("feet nearer, 15 degrees", -15, true, true); yield return Leans("head nearer, 15 degrees", 15, true, true); yield return Leans("feet nearer, 35 degrees", -35, true, false);

            yield return Dies();

            foreach (var a in figures) UnityEngine.Object.Destroy(a.Root); UnityEngine.Object.Destroy(sCamera.gameObject); UnityEngine.Object.Destroy(sLight.gameObject); foreach (var c in hidden) if (c != null) c.enabled = true;
            yield return Myself();
        }

        // ---- The place

        // A flat piece, 1 m wide and as high as a player, with room in front of it. A part of the ship, or else a wall of the bay, which is said. Always in the same order, so the same ship from the same place gives the same one.
        static bool Find(out bool ship, out string why)
        {
            ship = false; int hits = 0, bay = 0, uneven = 0, full = 0, ribs = 0; bool found = false; var eyes = LynxCameraController.MainCameraTransform; Vector3 bestAt = default, bestOut = default, bestUp = default; Transform bestOn = null; float bestSide = 0, flatTo = 0;
            var from = new List<Vector3> { eyes.position }; foreach (var way in new[] { Vector3.up, Vector3.down, eyes.right, -eyes.right, eyes.forward, -eyes.forward }) if (!Physics.SphereCast(eyes.position, 0.5f, way, out _, 10, ~0, QueryTriggerInteraction.Ignore)) from.Add(eyes.position + way * 10);
            // The barge has walls that only stop parts, not the eye. Further off than this player comes themself they don't matter.
            var open = ~0; for (var i = 0; i < 32; i++) if (LayerMask.LayerToName(i).Contains("Blocker")) open &= ~(1 << i);
            // Metres that are free, that it may be uneven, and that something on it may stand out: rather an even one, but hardly any hull is.
            foreach (var (room, within, high) in new[] { (Room, 0.02f, 0.02f), (Room, 0.05f, 0.05f), (Little, 0.02f, 0.02f), (Little, 0.05f, 0.05f), (Little, 0.05f, 0.1f) }) foreach (var start in from)
                for (var i = 0; i < 3000 && !ship; i++)
                {
                    // Evenly over all directions, in a spiral
                    var y = 1 - (i + 0.5f) / 1500; var wide = Mathf.Sqrt(1 - y * y); var turn = i * 2.3999632f;
                    if (!Physics.Raycast(start, new Vector3(Mathf.Cos(turn) * wide, y, Mathf.Sin(turn) * wide), out var hit, 100, sWalls, QueryTriggerInteraction.Ignore)) continue;
                    hits++; var part = hit.collider.GetComponentInParent<StructurePart>() != null; if (!part) { bay++; if (found) continue; }
                    var side = Vector3.Cross(hit.normal, Mathf.Abs(hit.normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var flat = false; var up = side;
                    for (var k = 0; k < 8 && !flat; k++) { up = Quaternion.AngleAxis(k * 45, hit.normal) * side; flat = Flat(hit.point, hit.normal, up, within); }
                    if (!flat) { uneven++; continue; }
                    var middle = hit.point - up * 0.6f; if (Physics.CheckSphere(middle + hit.normal * 1.3f, 1.1f, ~0, QueryTriggerInteraction.Ignore) || Physics.SphereCast(middle + hit.normal * 1.3f, 1.1f, hit.normal, out _, 2.5f, ~0, QueryTriggerInteraction.Ignore) || Physics.SphereCast(middle + hit.normal * 1.3f, 1.1f, hit.normal, out _, room, open, QueryTriggerInteraction.Ignore)) { full++; continue; }
                    var across = Vector3.Cross(up, hit.normal); var sees = 0f; foreach (var s in new[] { 3.4f, -3.4f }) if (sees == 0 && !Physics.SphereCast(middle + hit.normal * 0.9f, 0.3f, across * s, out _, 3.6f, ~0, QueryTriggerInteraction.Ignore)) sees = s;
                    if (sees == 0) { full++; continue; }
                    var stands = High(hit.point, hit.normal, up); if (stands > high) { ribs++; continue; }
                    found = true; ship = part; bestAt = hit.point; bestOut = hit.normal; bestUp = up; bestOn = hit.collider.transform; bestSide = sees; flatTo = within; sRoom = room; sHigh = stands;
                }
            why = (found ? "on " + bestOn.name + (ship ? "" : ", which is no part of the ship") + ", " + Vector3.Distance(eyes.position, bestAt).ToString("F0") + " m away, flat to " + (flatTo * 100).ToString("F0") + " cm, and nothing on it stands out by more than " + (sHigh * 100).ToString("F1") + " cm" + (sRoom < Room ? ", with too little room for 20 m/s" : "") : "none") + ", after " + hits + " rays that hit something: " + bay + " on the bay, " + uneven + " uneven, " + full + " with something in front, " + ribs + " with something on it";
            if (found) { sOn = bestOn; sAt = sOn.InverseTransformPoint(bestAt); sOut = sOn.InverseTransformDirection(bestOut); sUp = sOn.InverseTransformDirection(bestUp); sSide = bestSide; }
            return found;
        }

        static bool Flat(Vector3 at, Vector3 out_, Vector3 up, float within)
        {
            var side = Vector3.Cross(up, out_);
            foreach (var u in new[] { 0.5f, 0, -0.6f, -1.2f, -1.9f }) foreach (var s in new[] { -0.5f, 0, 0.5f })
                if (!Physics.Raycast(at + up * u + side * s + out_, -out_, out var hit, 1.5f, sWalls, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.distance - 1) > within) return false;
            return true;
        }

        // The 15 rays of Flat leave room for a rib between them. These are 10 cm apart, all over the place where a body comes.
        static float High(Vector3 at, Vector3 out_, Vector3 up)
        {
            var side = Vector3.Cross(up, out_); var high = 0f;
            for (var u = 0; u < 25; u++) for (var s = -5; s <= 5; s++) if (Physics.Raycast(at + up * (0.5f - u * 0.1f) + side * (s * 0.1f) + out_, -out_, out var hit, 1.5f, sWalls, QueryTriggerInteraction.Ignore)) high = Mathf.Max(high, 1 - hit.distance);
            return high;
        }

        // ---- The suit, point by point

        sealed class Depth
        {
            public float Pack = Free, Rest = Free; public string Which = "";
            public void Add(Depth one) { Pack = Mathf.Max(Pack, one.Pack); if (one.Rest > Rest) { Rest = one.Rest; Which = one.Which; } }
            public string Says => "the pack " + Cm(Pack) + ", the rest " + Cm(Rest) + (Which == "" ? "" : " (" + Which + ")");
        }

        static BodyShape sShape; static bool[] sPack;
        static Depth Deep()
        {
            var body = sFigure.Body; var shape = body.Look.Shape; var all = new Depth();
            if (sShape != shape) { sShape = shape; sPack = new bool[shape.At.Length]; foreach (var p in shape.Parts) if (p.Kind == SuitPart.Pack) for (var t = p.First; t < p.First + p.Count; t++) sPack[shape.Tri[t]] = true; }
            new Bend(body.Motion.Joints).Skin(shape, out var at, out _); Vector3 hull = At, away = Out, place = BodyMeshes.V(body.Motion.Place); var turned = BodyMeshes.V(body.Motion.Turned); var slid = body.Motion.Joints.Turned(Bones.Spine3) * body.Motion.Slid;
            for (var i = 0; i < at.Length; i++)
            {
                var p = place + turned * BodyMeshes.V(sPack[i] ? at[i] + slid : at[i]); if (Vector3.Dot(p - hull, away) > 0.05f || !Physics.Raycast(p + away * 0.8f, -away, out var hit, 1.2f, sWalls, QueryTriggerInteraction.Ignore)) continue;
                var deep = 0.8f - hit.distance; if (sPack[i]) all.Pack = Mathf.Max(all.Pack, deep); else if (deep > all.Rest) { all.Rest = deep; all.Which = Bones.Names[Bones.Worked(shape.Skin.Bone[i * 4])]; }
            }
            return all;
        }

        // ---- The figure

        static void Step(float far, Quaternion view, bool looks = true)
        {
            sTime += Frame; var eyes = At + Out * far; sFigure.Root.SetActive(true); sFigure.Root.transform.SetPositionAndRotation(eyes, view);
            sFigure.Move(new Pose { X = eyes.x, Y = eyes.y, Z = eyes.z, Qx = view.x, Qy = view.y, Qz = view.z, Qw = view.w, Tool = Tool.None, Push = Push.None, Time = sTime }, sTime, null, looks ? sWalls : 0); sFigure.Act(sCoop.Gear, Tool.None, Push.None);
        }

        // It stands still for some frames first: the game blurs what moves, and the picture shows this very moment.
        static IEnumerator Shot(string name)
        {
            var middle = At + Out * 0.6f - Up * 0.6f; sCamera.transform.position = middle + Side * sSide; sCamera.transform.LookAt(middle, Up); sLight.transform.position = middle + Side * sSide * 0.8f + Up * 1.2f + Out;
            for (var f = 0; f < 5; f++) yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-hull-" + name + ".png")); yield return null; yield return null;
        }

        // What the look ahead can see there instead of the hull, as it leaves out what the ball touches. And whether Unity says at all that it touches something, as BodySenses takes its word for it.
        static string Next()
        {
            var next = 99f; var touches = false; foreach (var hit in Physics.SphereCastAll(At + Out * (Ball - Touches), Ball, -Out, 3, sWalls, QueryTriggerInteraction.Ignore)) if (hit.distance > 0) next = Mathf.Min(next, hit.distance); else touches = true;
            return (touches ? "" : "NOT TOLD THAT HE TOUCHES IT, ") + "with " + (next > 9 ? "nothing" : "the next thing " + (next * 100).ToString("F0") + " cm");
        }

        static IEnumerator Flies(bool back, float speed)
        {
            string what = (back ? "back" : "chest") + " first at " + speed.ToString("F0") + " m/s", name = (back ? "back-" : "chest-") + speed.ToString("F0"); Depth before = new Depth(), after = new Depth(), contact = null; var steps = Mathf.RoundToInt(Comes / Frame); sFigure.Hide(); yield return null;
            for (var i = steps; i >= 0; i--) { Step(Ball + speed * Frame * i - (i == 0 ? Touches : 0), Quaternion.LookRotation(back ? Out : -Out, Up)); contact = Deep(); before.Add(contact); if (i > 0) yield return null; }
            yield return Shot(name);
            // As Debris.Show does it on every PC. The hull gives back a twentieth of the speed.
            sFigure.Body.GivesWay(-Out, speed, At, Ball); var bent = 0f; float slid = 0, leaps = 0, was = 0; var calm = Chest();
            for (var i = 1; i <= 72; i++) { Step(Ball + speed * 0.05f * Frame * i, Quaternion.LookRotation(back ? Out : -Out, Up)); after.Add(Deep()); bent = Mathf.Max(bent, Vector3.Angle(calm, Chest())); var down = sFigure.Body.PackSlid; slid = Mathf.Max(slid, down); leaps = Mathf.Max(leaps, Mathf.Abs(down - was)); was = down; if (i == 12) yield return Shot(name + "-folds"); else yield return null; }
            var most = new Depth(); most.Add(before); most.Add(after);
            Check(what, most.Pack <= Most + sHigh && most.Rest <= Most + sHigh && bent > (speed < 10 ? 2 : 3) && (back ? slid < 0.001f : speed < 20 || slid > 0.035f) && leaps < 0.015f, "at contact " + contact.Says + ", " + Next() + " behind the hull; on the way there " + before.Says + "; afterwards " + after.Says + "; the chest folds by " + bent.ToString("F0") + " degrees, and the pack slides down by " + (slid * 100).ToString("F1") + " cm, at most " + (leaps * 1000).ToString("F0") + " mm in a frame");
        }

        // Whoever dies while the pack is down: it is still there in the first frame of the limp body, and goes back little by little. In the open, as nothing else matters here.
        static IEnumerator Dies()
        {
            sFigure.Hide(); yield return null; for (var i = 0; i < 40; i++) Step(3, Quaternion.LookRotation(-Out, Up)); sFigure.Body.GivesWay(-Out, 20, At + Out * 2.7f, Ball); for (var i = 0; i < 20; i++) { Step(3, Quaternion.LookRotation(-Out, Up)); yield return null; }
            var figure = sFigure.Release(); if (figure == null) { Check("who dies while the pack is down", false, "there is no figure to take"); yield break; }
            float before = figure.PackSlid, leaps = 0, was = before; var dead = sCoop.Dead.Add(figure, 1, Vector3.zero, Vector3.zero, false); float first = figure.PackSlid, back = -1; var start = Time.time;
            while (Time.time < start + 3 && back < 0) { yield return null; var now = figure.PackSlid; leaps = Mathf.Max(leaps, Mathf.Abs(now - was) / Mathf.Max(1, Time.deltaTime / Frame)); was = now; if (now == 0) back = Time.time - start; }
            Check("who dies while the pack is down", before > 0.03f && first == before && leaps < 0.005f && back > 0.3f, "it is " + (before * 100).ToString("F1") + " cm down, " + (first * 100).ToString("F1") + " on the limp body, and back " + (back < 0 ? "NEVER" : "after " + back.ToString("F1") + " s") + ", at most " + (leaps * 1000).ToString("F1") + " mm in a frame");
            sCoop.Dead.Remove(dead);
        }

        static Vector3 Chest() => sFigure.Body.Bone(Bones.Pelvis).InverseTransformDirection(sFigure.Body.Bone(Bones.Spine3).up);

        // slant: degrees that it is turned about its own side, so the hull lies slanted behind it. judged: that much is inside what the design promises.
        static IEnumerator Leans(string what, float slant, bool looks, bool judged)
        {
            const float Slow = 0.5f, Way = 0.6f; Depth drifts = new Depth(), rests = new Depth(); float jumps = 0, moved = 0, lies = 0; var was = new P3(); sFigure.Hide(); yield return null; var there = Mathf.RoundToInt(Way / Slow / Frame);
            Quaternion View() => Quaternion.LookRotation(Out, Up) * Quaternion.Euler(-slant, 0, 0);
            for (var i = -there; i <= 120; i++)
            {
                Step(Ball + Mathf.Max(0, -i) * Slow * Frame, View(), looks); (i < 0 ? drifts : rests).Add(Deep()); var kept = sFigure.Body.Motion.Place - new P3(At.x, At.y, At.z);
                if (i > 45) { jumps = Mathf.Max(jumps, (kept - was).Length); } was = kept; if (i == 120) { moved = Vector3.Distance(sFigure.Body.Eyes, At + Out * Ball); lies = Vector3.Angle(sFigure.Body.Bone(Bones.Pelvis).up, Up); } yield return null;
            }
            yield return Shot("leans-" + (slant == 0 ? looks ? "straight" : "blind" : (slant < 0 ? "feet-" : "head-") + Mathf.Abs(slant).ToString("F0")));
            var says = "its hips slant by " + lies.ToString("F0") + " degrees; drifting there " + drifts.Says + "; at rest " + rests.Says + "; the body is " + (moved * 100).ToString("F0") + " cm from its eyes, and moves by up to " + (jumps * 1000).ToString("F1") + " mm in a frame";
            if (!judged) sSay("HULL leaning, " + what + ": " + says + ". Beyond what it can do, only told");
            else if (!looks) Check("leaning, " + what, rests.Pack > 0.08f, says + ". The pack has to be in the hull here, or the others prove nothing");
            else Check("leaning, " + what, drifts.Pack <= Most + sHigh && rests.Pack <= Most + sHigh && (slant != 0 || rests.Rest <= Most + sHigh) && jumps < 0.002f, says);
        }

        // ---- The player themself: what the figures above take for granted

        // The figures take it for a ball of 30 cm round the eyes. In this run the eyes stop at 34 or 35.
        static string Round(Collider c)
        {
            var eyes = LynxCameraController.MainCameraTransform; var off = Quaternion.Inverse(eyes.rotation) * (c.bounds.center - eyes.position); return c.GetType().Name + " of " + (c.bounds.extents.x * 100).ToString("F0") + " cm, its middle " + (off.x * 100).ToString("F0") + " right, " + (off.y * 100).ToString("F0") + " up and " + (off.z * 100).ToString("F0") + " ahead of the eyes";
        }

        static IEnumerator Myself()
        {
            BeamTest.Ready(); var me = BeamTest.Body(); if (me != null) sSay("HULL the layers that count as a wall: " + System.Convert.ToString(sWalls, 2) + ", and the player's own are " + string.Join(", ", me.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).Select(c => c.gameObject.layer).Distinct()) + ". What strikes the hull: " + string.Join(", ", me.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).Select(Round))); var eyes = LynxCameraController.MainCameraTransform; var body = sCoop.Own.Body; if (me == null || body == null) { Check("the player's own knock", false, "a body " + (me != null) + ", drawn " + (body != null)); yield break; }
            foreach (var speed in new[] { 5f, 10f })
            {
                var from = At + Out * 3; for (var f = 0; f < 20; f++) { BeamTest.Aim(me, from, At); yield return null; }
                // Nothing of the blow before. Then the first moment of this one: where Debris.Show has put the wall that this body bends at.
                body.Thud.End(); var shown = Debris.Shown; var near = 99f; var number = body.Thud.Number; var stop = new Stop(); var off = 99f; me.velocity = -Out * speed;
                for (var end = Time.time + 1.5f; Time.time < end; ) { yield return null; near = Mathf.Min(near, Vector3.Dot(eyes.position - At, Out)); if (stop.Much <= 0 && body.Thud.Number != number) { stop = body.Thud.Stop; off = Vector3.Dot(BodyMeshes.V(stop.At) - At, Out); } }
                me.velocity = Vector3.zero;
                Check("the player's own knock at " + speed.ToString("F0") + " m/s", Debris.Shown > shown && stop.Much > 0 && !stop.Along && Mathf.Abs(near - Ball) < 0.08f + sHigh && Mathf.Abs(stop.Far - Ball) < 0.08f && Mathf.Abs(off) < 0.05f + sHigh, "told " + (Debris.Shown - shown) + " times, the body gives way " + (stop.Much > 0) + ", to a thing that goes along " + stop.Along + ", " + (stop.Far * 100).ToString("F0") + " cm from the eyes and " + (off * 100).ToString("F1") + " cm in front of the hull. " + (Debris.Deep < 0 ? "No surface was found at the game's own place" : "The game's own place lay " + (Debris.Deep * 100).ToString("F1") + " cm behind the surface") + ". The eyes came to " + (near * 100).ToString("F0") + " cm from the hull (the figures take " + (Ball * 100).ToString("F0") + ")");
            }
        }
    }
}
