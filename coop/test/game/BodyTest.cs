// Test only (role=bodies): the other players' suits that bend, in a real bay. What they cost, how they look from close by, what the hands and feet do, and the clips.
// What each line of it stands for: docs/design/player-body.md, "What a run in the game has to show".
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    public static class BodyTest
    {
        static Coop sCoop; static string sFolder; static Action<string> sSay;
        static Camera sCamera; static Light sLight; static Vector3 sStage;
        static int sWalls; static Material sPaint;   // what the game draws: Unity's own material for a new cube stays invisible in it
        static double sTime;   // of the figures: goes on by itself, so that a slow frame doesn't change what they do

        static string Cm(float metres) { return (metres * 100).ToString("F1") + " cm"; }
        static string Passed(bool yes) { return ". RESULT " + (yes ? "PASS" : "FAIL"); }

        // For times. They are written down and never decide, as other work may run beside this one: then they say more about that than about us. Whoever works on them makes the run on a quiet PC.
        internal static string Hoped(bool yes, string most) { return yes ? "" : ". LOOK, more than " + most; }

        static IEnumerator Shot(string name) { yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-" + name + ".png")); yield return null; yield return null; }
        static void Look(Vector3 from, Vector3 to, float wide = 45) { sCamera.transform.position = from; sCamera.transform.LookAt(to); sCamera.fieldOfView = wide; sLight.transform.position = from + new Vector3(-0.8f, 1.5f, 0); }

        // Four figures with bodies that bend. The paint of a player whom nobody has asked for yet takes some frames, and alone in a ship that is everybody but oneself.
        internal static IEnumerator Dressed(Coop coop, List<Avatar> figures, Action<string> say)
        {
            while (figures.Count < 4) figures.Add(new Avatar(figures.Count));
            for (var end = Time.realtimeSinceStartup + 30; figures.Any(a => a.Body == null) && Time.realtimeSinceStartup < end; )
            {
                if (coop.Suits.Prefab != null) coop.Gear.Update(coop.Suits.Prefab);
                foreach (var a in figures) a.Dress(coop.Suits, coop.Kit, coop.Moves);
                yield return null;
            }
            foreach (var a in figures) a.Hide();
            say("FIGURES that bend: " + figures.Count(a => a.Body != null) + " of 4" + Passed(figures.All(a => a.Body != null)));
        }

        // One frame of a figure, as ShowOthers does it.
        static void Step(Avatar a, Vector3 eyes, Quaternion view, Tool tool = Tool.None, Push push = Push.None, GameObject part = null, Beam beam = Beam.None, int walls = 0)
        {
            a.Root.SetActive(true); a.Root.transform.SetPositionAndRotation(eyes, view);
            a.Move(new Pose { X = eyes.x, Y = eyes.y, Z = eyes.z, Qx = view.x, Qy = view.y, Qz = view.z, Qw = view.w, Tool = tool, Push = push, Beam = beam, Time = sTime }, sTime, part, walls);
            a.Act(sCoop.Gear, tool, push);
        }

        static IEnumerator For(float seconds, Action<float> each)
        {
            var gone = 0f;
            while (gone < seconds) { each(gone); yield return null; gone += Time.deltaTime; sTime += Time.deltaTime; }
        }

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            sCoop = coop; sFolder = folder; sSay = say; sTime = 100;
            yield return Myself(coop);
            coop.OwnBodyOn.Value = false;   // from here on only the figures cost anything

            var eyes = LynxCameraController.MainCamera; sStage = eyes.transform.position + new Vector3(0, 12, 0);
            sCamera = new GameObject("ShipCoop bodies camera").AddComponent<Camera>(); sCamera.CopyFrom(eyes); sCamera.depth = eyes.depth + 10;
            sLight = new GameObject("ShipCoop bodies light").AddComponent<Light>(); sLight.type = LightType.Point; sLight.range = 30; sLight.intensity = 150;
            foreach (var canvas in Resources.FindObjectsOfTypeAll<Canvas>().Where(c => c.gameObject.scene.IsValid())) canvas.enabled = false;
            OwnCutter.SawLooks(out _, out sWalls);
            var end = Time.realtimeSinceStartup + 60;
            while (!(coop.Kit.Ready || coop.Kit.Failed) && Time.realtimeSinceStartup < end) yield return null;
            say("BODIES: kit " + (coop.Kit.Ready ? "ready" : coop.Kit.Failed ? "failed" : "still working") + ", " + coop.Moves.Count + " clips, walls " + sWalls + Passed(coop.Kit.Ready && coop.Moves.Count > 0));
            if (!coop.Kit.Ready) yield break;

            var never = new BodyKit(coop.Log);   // never gets to work, so whoever is dressed with it stays stiff
            Avatar[] stiff = Enumerable.Range(0, 4).Select(i => new Avatar(i)).ToArray(), bent = Enumerable.Range(0, 4).Select(i => new Avatar(i)).ToArray();
            while ((stiff.Any(a => !a.Dressed) || bent.Any(a => a.Body == null) || !coop.Gear.Ready) && !coop.Suits.Failed && Time.realtimeSinceStartup < end)
            {
                if (coop.Suits.Prefab != null) coop.Gear.Update(coop.Suits.Prefab);   // without a session nobody else does
                foreach (var a in stiff) a.Dress(coop.Suits, never, coop.Moves);
                foreach (var a in bent) a.Dress(coop.Suits, coop.Kit, coop.Moves);
                yield return null;
            }
            say("FIGURES: stiff " + stiff.Count(a => a.Dressed && a.Body == null) + " of 4, bending " + bent.Count(a => a.Body != null) + " of 4" + Passed(stiff.All(a => a.Dressed && a.Body == null) && bent.All(a => a.Body != null)));
            if (bent.Any(a => a.Body == null)) yield break;
            foreach (var a in stiff.Concat(bent)) a.Root.SetActive(false);
            sPaint = bent[2].Root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r => r.sharedMaterial).First(m => m != null);

            yield return Making(coop);
            yield return Costs(stiff, bent);
            foreach (var a in stiff) UnityEngine.Object.Destroy(a.Root);
            yield return Poses(bent);
            yield return Tools(bent); foreach (var a in bent) a.Hide();   // or they stand in the next pictures
            yield return Parts(bent[0]);
            yield return Moving(bent[0]);
            yield return Clips(bent[1]);
            yield return Breaks(bent[3]);
        }

        // ---- The player's own body, through their own eyes (B3)

        static IEnumerator Myself(Coop coop)
        {
            var end = Time.realtimeSinceStartup + 30; while (coop.Own.Body == null && Time.realtimeSinceStartup < end) yield return null;
            var game = UnityEngine.Object.FindObjectOfType<GrabController>(); Func<Renderer[]> grey = () => game.GetComponentsInChildren<Renderer>(true).Where(r => r.name == "geo_suit").ToArray();
            yield return Steps.Seconds(1);
            var own = coop.Own.Body; var parts = own == null ? 0 : own.Root.GetComponentsInChildren<Renderer>().Length;
            sSay("OWN BODY: there " + (own != null) + ", shown " + (own != null && own.Root.activeSelf) + ", " + parts + " shapes, the game's own " + (grey().All(r => r.forceRenderingOff) ? "hidden" : "STILL THERE") + Passed(own != null && own.Root.activeSelf && grey().All(r => r.forceRenderingOff)));
            if (own == null) yield break;

            var body = BeamTest.Body(); var hands = UnityEngine.Object.FindObjectOfType<EquipmentController>(); var equip = AccessTools.Method(typeof(EquipmentController), "SetEquipment");
            var level = Quaternion.LookRotation(Vector3.ProjectOnPlane(body.transform.forward, Vector3.up), Vector3.up);
            foreach (var tool in new[] { EquipmentController.Equipment.None, EquipmentController.Equipment.CuttingTool, EquipmentController.Equipment.GrappleHook })
            {
                equip.Invoke(hands, new object[] { tool }); yield return Steps.Seconds(1.5f);
                foreach (var down in new[] { 0, 45, 65, 85 })
                {
                    // As fast as somebody turns: at once, the whole body would count as thrown somewhere else.
                    for (float gone = 0; gone < 0.8f; gone += Time.deltaTime) { var turn = Quaternion.RotateTowards(body.rotation, level * Quaternion.Euler(down, 0, 0), 150 * Time.deltaTime); body.velocity = body.angularVelocity = Vector3.zero; body.rotation = turn; body.transform.rotation = turn; yield return null; }
                    yield return Steps.Seconds(0.5f); yield return Shot("own-" + tool.ToString().ToLowerInvariant() + "-" + down);
                }
            }
            sSay("OWN BODY pictures: nothing in the way at 0 degrees, thighs and knees at 85 (earlier only if the drift clip holds the thighs further forward), no open edges, one shadow. Judged by bodies-own-*.png");

            // Does it stay with the camera while both move? Measured once a frame is drawn, at three frame rates.
            int sync = QualitySettings.vSyncCount, limit = Application.targetFrameRate; QualitySettings.vSyncCount = 0; var said = new List<string>(); var most = 0f;
            foreach (var rate in new[] { 30, 60, 144 })
            {
                Application.targetFrameRate = rate; yield return Steps.Seconds(0.5f);
                var last = Vector3.zero; var jumps = 0f; var frames = 0; var way = 1;
                for (float gone = 0; gone < 2.5f; gone += Time.deltaTime)
                {
                    if (gone > way * 0.6f) way++;
                    body.velocity = body.transform.right * (way % 2 == 0 ? 2 : -2);
                    yield return new WaitForEndOfFrame();
                    var eyes = LynxCameraController.MainCameraTransform; var off = Quaternion.Inverse(eyes.rotation) * (own.Eyes - eyes.position);
                    if (frames++ > 5) jumps = Mathf.Max(jumps, Vector3.Distance(off, last)); last = off;
                }
                body.velocity = Vector3.zero; most = Mathf.Max(most, jumps); said.Add(rate + " a second: " + (jumps * 1000).ToString("F1") + " mm in one of " + frames + " frames");
            }
            Application.targetFrameRate = -1;
            sSay("OWN BODY against the camera while moving to and fro at 2 m/s, the most it jumps: " + string.Join(", ", said) + Passed(most < 0.01f));

            // By turns with and without.
            var times = new[] { new List<float>(), new List<float>() };
            for (var round = 0; round < 8; round++)
            {
                coop.OwnBodyOn.Value = round % 2 == 1; yield return Steps.Seconds(1);
                for (float gone = 0; gone < 1.5f; gone += Time.unscaledDeltaTime) { yield return null; times[round % 2].Add(Time.unscaledDeltaTime * 1000); }
            }
            QualitySettings.vSyncCount = sync; Application.targetFrameRate = limit;
            Func<List<float>, float> middle = l => l.OrderBy(t => t).ElementAt(l.Count / 2); float without = middle(times[0]), with = middle(times[1]);
            sSay("OWN BODY costs " + (with - without).ToString("F2") + " ms a frame (" + without.ToString("F2") + " without, " + with.ToString("F2") + " with it)" + ". RESULT only written down" + Hoped(with - without <= 0.6f, "0.6 ms"));

            // Off, on again, and broken: the game's own is back each time but the second.
            coop.OwnBodyOn.Value = false; yield return Steps.Seconds(0.3f); var off1 = coop.Own.Body == null && grey().All(r => !r.forceRenderingOff);
            coop.OwnBodyOn.Value = true; yield return Steps.Seconds(1); var on = coop.Own.Body != null && grey().All(r => r.forceRenderingOff);
            coop.Own.Broken(new InvalidOperationException("a test asked for this")); yield return Steps.Seconds(1); var broke = coop.Own.Body == null && grey().All(r => !r.forceRenderingOff);
            sSay("OWN BODY switched off: the game's is back " + off1 + "; on again " + on + "; broken on purpose: the game's is back and stays " + broke + Passed(off1 && on && broke));
        }

        // The kit made once more, with everything loaded already: which of its steps takes how long on the game's own thread.
        static IEnumerator Making(Coop coop)
        {
            var kit = new BodyKit(coop.Log); var watch = new Stopwatch(); var steps = new List<double>(); var frames = new List<float>(); var start = Time.realtimeSinceStartup;
            while (!kit.Ready && !kit.Failed && Time.realtimeSinceStartup < start + 60) { watch.Restart(); kit.Update(coop.Suits.Prefab); steps.Add(watch.Elapsed.TotalMilliseconds); yield return null; frames.Add(Time.unscaledDeltaTime * 1000); }
            var most = steps.Count == 0 ? 0 : steps.Max(); var took = Time.realtimeSinceStartup - start;
            sSay("KIT AGAIN: " + took.ToString("F1") + " s, " + steps.Count + " steps, the longest " + most.ToString("F0") + " ms (number " + (steps.IndexOf(most) + 1) + "), longer than 10 ms: " +
                string.Join(" ", steps.Select((s, i) => new { s, i }).Where(p => p.s > 10).Select(p => (p.i + 1) + ":" + p.s.ToString("F0"))) + ", worst frame " + (frames.Count == 0 ? 0 : frames.Max()).ToString("F0") + " ms" + Hoped(took < 4 && most < 25, "4 s, or 25 ms for one step") + Passed(kit.Ready));
        }

        // By turns, so that whatever else happens on the PC meets both.
        static IEnumerator Costs(Avatar[] stiff, Avatar[] bent)
        {
            int sync = QualitySettings.vSyncCount, limit = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            Look(sStage + new Vector3(0, -0.6f, -4.2f), sStage + new Vector3(0, -0.6f, 0));
            var times = new[] { new List<float>(), new List<float>(), new List<float>() }; var posing = new List<double>(); var watch = new Stopwatch();
            for (var round = 0; round < 9; round++)
            {
                var which = round % 3; var show = which == 0 ? null : which == 1 ? stiff : bent;   // 0: nobody
                foreach (var a in stiff.Concat(bent)) a.Hide();
                yield return For(3, gone =>
                {
                    if (gone > 1) times[which].Add(Time.unscaledDeltaTime * 1000);   // the first second is for the change
                    if (show == null) return;
                    watch.Restart();
                    for (var i = 0; i < 4; i++) Step(show[i], sStage + new Vector3((i - 1.5f) * 1.25f, 0, Mathf.Sin(gone * 2 + i) * 0.4f), Quaternion.Euler(Mathf.Sin(gone + i) * 40, 180 + 60 * Mathf.Sin(gone * 0.7f + i), 0), (Tool)(i % 3 + 1), Mathf.Cos(gone * 2 + i) > 0 ? Push.Back : Push.Forward, null, Beam.None, sWalls);
                    if (which == 2 && gone > 1) posing.Add(watch.Elapsed.TotalMilliseconds);
                });
            }
            QualitySettings.vSyncCount = sync; Application.targetFrameRate = limit;
            Func<List<float>, float> middle = l => l.Count == 0 ? 0 : l.OrderBy(t => t).ElementAt(l.Count / 2); float none = middle(times[0]), old = middle(times[1]), now = middle(times[2]);
            sSay("COST of 4 figures, middle of " + times[2].Count + " frames: nobody " + none.ToString("F2") + " ms, stiff " + old.ToString("F2") + " ms, bending " + now.ToString("F2") + " ms, so " + (now - old).ToString("F2") + " ms more; of that posing them " +
                (posing.Count == 0 ? 0 : posing.OrderBy(t => t).ElementAt(posing.Count / 2)).ToString("F2") + " ms, at worst " + (posing.Count == 0 ? 0 : posing.Max()).ToString("F1") + " ms" + ". RESULT only written down" + Hoped(now - old <= 1, "1 ms for all four"));
            foreach (var a in stiff) a.Hide();
        }

        // ---- Poses from close by. The same as in the bench (prototypes/player-body), to compare with its pictures.

        static readonly string[] sPoses = { "standing", "arms up", "arm across", "reach", "knees up", "hanging" };
        static Joints Posed(string name)
        {
            var body = sCoop.Kit.Body; var j = new Joints(body); j.Set(body.Standing); Action<int, P3, P3> to = (first, goal, bend) => j.Reach(first, j.At(first) + goal, bend);
            switch (name)
            {
                case "arms up": to(Bones.RightShoulder, new P3(0.05f, 0.6f, 0), P3.Right); to(Bones.LeftShoulder, new P3(-0.05f, 0.6f, 0), -P3.Right); break;
                case "arm across": to(Bones.RightShoulder, new P3(-0.3f, 0, 0.3f), new P3(0.5f, -1, 0.3f)); break;
                case "reach": to(Bones.RightShoulder, new P3(0, 0.05f, 0.6f), -P3.Up); to(Bones.LeftShoulder, new P3(0, 0.05f, 0.6f), -P3.Up); break;
                case "knees up":
                    foreach (var hip in new[] { Bones.RightHip, Bones.LeftHip }) { var a = hip == Bones.RightHip ? 105 : 80; j.Turn(hip, Q4.About(P3.Right, -a)); j.Turn(hip + 1, Q4.About(P3.Right, a + 10)); }
                    j.Turn(Bones.Spine1, Q4.About(P3.Right, 12)); j.Turn(Bones.Spine2, Q4.About(P3.Right, 12)); break;
                case "hanging": { var p = new BodyPose(); p.Copy(body.Standing); Legs.Hang(new BodyFeel(), p); j.Set(p); break; }
            }
            return j;
        }

        static IEnumerator Poses(Avatar[] bent)
        {
            foreach (var a in bent) a.Hide();
            foreach (var name in sPoses)
            {
                // Four times the same pose: from the front, the side, the back, and half from the front.
                for (var i = 0; i < 4; i++)
                {
                    var a = bent[i]; var turn = Quaternion.Euler(0, new[] { 180, 90, 0, 215 }[i], 0); var ground = sStage + new Vector3((i - 1.5f) * 1.3f, -1.7f, 0);
                    a.Root.SetActive(true); a.Root.transform.SetPositionAndRotation(ground + Vector3.up * 1.7f, turn); a.Act(sCoop.Gear, Tool.None, Push.None);
                    a.Body.Show(Posed(name), BodyMeshes.P(ground), BodyMeshes.P(turn));
                }
                Look(sStage + new Vector3(0, -0.6f, -4.4f), sStage + new Vector3(0, -0.6f, 0)); yield return Steps.Seconds(0.4f); yield return Shot("pose-" + name.Replace(' ', '-'));
                // The chest and shoulder of the last one, from nearby.
                var chest = bent[3].Body.Bone(Bones.Spine3).position; Look(chest + bent[3].Root.transform.rotation * new Vector3(0.5f, 0.2f, 1.05f), chest + Vector3.down * (name == "knees up" ? 0.3f : 0), 42);
                yield return Shot("close-" + name.Replace(' ', '-'));
            }
            // What must not be there: anything that isn't a shape.
            var odd = bent.SelectMany(s => s.Root.GetComponentsInChildren<Component>(true)).Where(c => !(c is Transform || c is MeshFilter || c is Renderer || c is ParticleSystem)).Select(c => c.GetType().Name).Distinct().ToArray();
            sSay("Anything besides shapes on the bodies: " + (odd.Length == 0 ? "no" : string.Join(", ", odd)) + Passed(odd.Length == 0));
        }

        // ---- Each tool in the hand

        static IEnumerator Tools(Avatar[] bent)
        {
            foreach (var a in bent) a.Hide();
            var tools = new[] { Tool.Cutter, Tool.Grapple, Tool.Charge }; var view = Quaternion.Euler(0, 180, 0);
            yield return For(3.2f, gone => { for (var i = 0; i < 3; i++) Step(bent[i], sStage + new Vector3((i - 1) * 1.4f, 0, 0), view, tools[i]); });
            for (var i = 0; i < 3; i++)
            {
                var a = bent[i]; var hand = a.Body.Bone(Bones.RightHand).position; var held = a.Held;
                var off = held == null ? 99 : Vector3.Angle(held.transform.forward, a.Root.transform.forward); if (tools[i] == Tool.Charge) off = Mathf.Abs(180 - off);   // that model lies the other way round
                sSay("TOOL " + tools[i] + ": shown " + (held != null) + ", points " + off.ToString("F0") + " degrees beside the view, the hand " + Cm(held == null ? 9 : Vector3.Distance(hand, held.GetComponent<Renderer>().bounds.ClosestPoint(hand))) + " from its box" + Passed(held != null && off < 12));
                Look(hand + new Vector3(-0.75f, 0.12f, -0.15f), hand, 40); yield return Shot("tool-" + tools[i] + "-right");
                Look(hand + new Vector3(0.6f, 0.15f, -0.55f), hand, 40); yield return Shot("tool-" + tools[i] + "-left");
                for (var f = 0; f < 3; f++) Step(a, a.Root.transform.position, view, tools[i]);
            }
        }

        // ---- A part in the hands: near, at the end of the arms, thrown

        static IEnumerator Parts(Avatar a)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.name = "ShipCoop part"; box.GetComponent<Renderer>().sharedMaterial = sPaint; box.transform.localScale = new Vector3(0.9f, 0.5f, 0.3f); var solid = box.AddComponent<Rigidbody>(); solid.isKinematic = true; var shape = box.GetComponent<Collider>();
            Func<float> right = () => Vector3.Distance(shape.ClosestPoint(a.Body.Bone(Bones.RightHand).position), a.Body.Bone(Bones.RightHand).position), left = () => Vector3.Distance(shape.ClosestPoint(a.Body.Bone(Bones.LeftHand).position), a.Body.Bone(Bones.LeftHand).position);
            // Where the hand is with nothing in it.
            box.transform.position = sStage + Vector3.back * 50; yield return For(2, gone => Step(a, sStage, Quaternion.Euler(0, 180, 0))); var rest = a.Body.Bone(Bones.RightHand).position; Func<float> gone1 = () => Vector3.Distance(a.Body.Bone(Bones.RightHand).position, rest);
            foreach (var away in new[] { 0.6f, 0.9f, 1.2f })
            {
                a.Hide(); yield return null;
                box.transform.position = sStage + new Vector3(0, -0.3f, -away - 0.15f);
                yield return For(2, gone => Step(a, sStage, Quaternion.Euler(0, 180, 0), Tool.None, Push.None, box));
                // The wrist stops a palm's length before the part: 9 cm.
                float r = right(), l = left();
                sSay("PART at " + away.ToString("F1") + " m: right wrist " + Cm(r) + " from it, left " + Cm(l) + (away > 1 ? ", judged by the picture" : Passed(Mathf.Max(r, l) < 0.13f && Mathf.Min(r, l) > 0.03f)));
                Look(sStage + new Vector3(-2.4f, -0.2f, -0.9f), sStage + new Vector3(0, -0.45f, -0.4f)); yield return Shot("part-" + (away * 10).ToString("F0"));
            }
            // It moves along with the part, turned and carried, and lets go of what flies away.
            box.transform.position = sStage + new Vector3(0, -0.3f, -0.85f); var worst = 0f;
            yield return For(3, gone => { box.transform.SetPositionAndRotation(sStage + new Vector3(Mathf.Sin(gone * 2) * 0.15f, -0.3f + Mathf.Sin(gone * 3) * 0.1f, -0.85f), Quaternion.Euler(Mathf.Sin(gone) * 20, Mathf.Sin(gone * 1.5f) * 15, 0)); Step(a, sStage, Quaternion.Euler(0, 180, 0), Tool.None, Push.None, box); if (gone > 1.5f) worst = Mathf.Max(worst, right(), left()); });
            var released = -1f; var reached = gone1();
            yield return For(2, gone => { box.transform.position += Vector3.back * 5 * Time.deltaTime; Step(a, sStage, Quaternion.Euler(0, 180, 0), Tool.None, Push.None, box); if (released < 0 && gone1() < 0.1f) released = gone; });
            sSay("PART carried and turned: a wrist at most " + Cm(worst) + " from it. Thrown at 5 m/s: the right one was " + Cm(reached) + " from where it is with nothing to hold, " + (released < 0 ? "and never came back there" : "and is back after " + released.ToString("F1") + " s") + Passed(worst < 0.2f && reached > 0.15f && released >= 0));
            UnityEngine.Object.Destroy(box); a.Hide();
        }

        // ---- Looking around, thrusting, stopping, a wall

        static IEnumerator Moving(Avatar a)
        {
            a.Hide(); yield return null; var side = new Vector3(-3.4f, -0.5f, 0);
            Func<float> tilt = () => Vector3.Angle(a.Body.Bone(Bones.Pelvis).up, a.Root.transform.up); var feel = BodyFeel.Now;
            var strip = new List<string>();
            foreach (var down in new[] { 0f, 45f, 65f, 85f })
            {
                var from = down == 0 ? 0 : down == 45 ? 0 : down - 20;
                yield return For(1.2f, gone => Step(a, sStage, Quaternion.Euler(Mathf.Lerp(from, down, gone), 0, 0)));
                strip.Add(down + ": " + tilt().ToString("F0")); Look(sStage + side, sStage + new Vector3(0, -0.7f, 0)); yield return Shot("look-down-" + down.ToString("F0"));
            }
            var limit = tilt();
            sSay("LOOKING down by, and how far the hips stay behind: " + string.Join(", ", strip) + " degrees" + Passed(limit <= feel.HipsDown + 2 && limit > 30));
            // A thrust brings them back under the view.
            yield return For(1.5f, gone => Step(a, sStage, Quaternion.Euler(85, 0, 0), Tool.None, Push.Up)); var back = tilt();
            sSay("THRUST while looking down: the hips are " + back.ToString("F0") + " degrees from the view after 1.5 s" + Passed(back < 25));

            // Forward, then a sudden stop: the legs trail and swing on. The camera goes along.
            var at = sStage; var speed = 0f; var most = 0f; var after = 0f; a.Hide(); yield return null;
            Func<float> legs = () => { var pelvis = a.Body.Bone(Bones.Pelvis); var feet = (a.Body.Bone(Bones.LeftFoot).position + a.Body.Bone(Bones.RightFoot).position) / 2; return Vector3.SignedAngle(-pelvis.up, feet - pelvis.position, a.Root.transform.right); };
            yield return For(2, gone => { speed = Mathf.Min(4, speed + 3 * Time.deltaTime); at += Vector3.forward * speed * Time.deltaTime; Step(a, at, Quaternion.identity, Tool.None, Push.Forward); if (Mathf.Abs(legs()) > Mathf.Abs(most)) most = legs(); Look(at + side, at + new Vector3(0, -0.7f, 0)); });
            yield return Shot("thrust");
            var held = legs();
            yield return For(0.25f, gone => { Step(a, at, Quaternion.identity); after = legs(); Look(at + side, at + new Vector3(0, -0.7f, 0)); });
            yield return Shot("stopped"); yield return For(2, gone => Step(a, at, Quaternion.identity)); var rest = legs();
            sSay("LEGS behind the hips: thrusting ahead " + held.ToString("F0") + " degrees, at most " + most.ToString("F0") + ", a quarter second after a sudden stop " + after.ToString("F0") + ", at rest " + rest.ToString("F0") + ". Judged by the pictures");

            // Feet first onto a wall.
            if (sWalls == 0) { sSay("WALL: SKIP, the cutter's layers aren't known"); yield break; }
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.GetComponent<Renderer>().sharedMaterial = sPaint; wall.transform.localScale = new Vector3(4, 0.2f, 4); wall.layer = Enumerable.Range(0, 32).First(l => (sWalls & 1 << l) != 0);
            a.Hide(); yield return null; var least = 9f; var free = 0f;
            foreach (var room in new[] { 2.4f, 1.5f, 1.2f })
            {
                wall.transform.position = sStage + new Vector3(0, -room - 0.1f, 0); Physics.SyncTransforms();
                yield return For(1.5f, gone => Step(a, sStage, Quaternion.identity, Tool.None, Push.None, null, Beam.None, sWalls));
                free = Mathf.Min(a.Body.Bone(Bones.LeftFoot).position.y, a.Body.Bone(Bones.RightFoot).position.y) - (sStage.y - room); least = Mathf.Min(least, free);
                strip.Add(room.ToString("F1") + " m: " + Cm(free)); Look(sStage + side, sStage + new Vector3(0, -0.7f, 0)); yield return Shot("wall-" + (room * 10).ToString("F0"));
            }
            sSay("WALL below the eyes, and how high the ankles are above it: " + string.Join(", ", strip.Skip(4)) + Passed(least > 0.05f));
            UnityEngine.Object.Destroy(wall); a.Hide();
        }

        // ---- Our own animations

        // A row of pictures of a move. every: how many steps of 1/60 s lie between two. While it is taken the game counts each frame as such a step, as writing a picture takes longer.
        static IEnumerator Film(string name, float from, float to, int every, Action step, params (string Side, Vector3 From)[] views)
        {
            Time.captureDeltaTime = 1 / 60f; yield return null;
            try
            {
                for (var n = 0; n <= Mathf.RoundToInt(to * 60); n++)
                {
                    step(); sTime += 1 / 60f;
                    if (n >= Mathf.RoundToInt(from * 60) && n % every == 0) foreach (var (side, at) in views) { Look(sStage + at, sStage + new Vector3(0, -0.75f, 0)); yield return Shot(name + "-" + side + "-" + (n * 1000 / 60).ToString("D4")); }
                    yield return null;
                }
            }
            finally { Time.captureDeltaTime = 0; }
        }

        // How deep the tool in the hand is in each of these, by the suit's map. One number for all of them once said only that the trunk was the deepest, and not whether the leg was free.
        static readonly (string Name, int Bone)[] sBeside = { ("trunk", Bones.Pelvis), ("thigh", Bones.RightHip), ("shin", Bones.RightKnee) };
        static float[] InSuit(Avatar a, Dictionary<Tool, List<Vector3>> faces)
        {
            var most = new float[sBeside.Length]; var held = a.Held; var girth = sCoop.Kit.Girth; var motion = a.Body.Motion; if (held == null || girth == null) return most;
            if (!faces.TryGetValue(a.Holding, out var all)) faces[a.Holding] = all = Faces(held);
            foreach (var p in all)
            {
                var at = motion.Turned.Back * (BodyMeshes.P(held.transform.position + held.transform.rotation * p) - motion.Place);
                for (var i = 0; i < most.Length; i++) most[i] = Mathf.Max(most[i], girth.Depth(motion.Joints, sBeside[i].Bone, at));
            }
            return most;
        }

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

        static IEnumerator Clips(Avatar a)
        {
            a.Hide(); yield return null; var clips = a.Body.Clips; var view = Quaternion.Euler(0, 180, 0); var seen = new List<string>();
            Func<string, string> now = what => what + ": " + (clips.Playing ?? "nothing") + (clips.Over == null ? "" : " + " + clips.Over) + (clips.Added == null ? "" : " + " + clips.Added);
            Look(sStage + new Vector3(-2, -0.4f, -2.8f), sStage + new Vector3(0, -0.7f, 0));
            yield return For(1.5f, gone => Step(a, sStage, view)); seen.Add(now("still")); var drifts = clips.Playing == "drift" && clips.Over == null; yield return Shot("clip-drift");
            yield return For(1, gone => Step(a, sStage + view * Vector3.forward * gone, view, Tool.None, Push.Forward)); seen.Add(now("thrusting")); var thrusts = clips.Playing != null && clips.Playing.StartsWith("thrust_") && !clips.Playing.StartsWith("thrust_back"); yield return Shot("clip-thrust");
            yield return For(1.5f, gone => Step(a, sStage, view));

            // The tool changes in the middle of the move for it: at frame 13 of 30 a second.
            yield return For(2, gone => Step(a, sStage, view, Tool.Cutter)); var before = a.Holding; var changed = -1f;
            yield return For(2, gone => { Step(a, sStage, view, Tool.Grapple); if (changed < 0 && a.Holding == Tool.Grapple) changed = gone; }); seen.Add(now("holding a grapple")); yield return Shot("clip-grapple");
            // On its way each tool hangs beside the right leg: seen from two sides, and how deep it goes into the suit.
            var faces = new Dictionary<Tool, List<Vector3>>(); var depths = new List<string>();
            foreach (var tool in new[] { Tool.Cutter, Tool.Charge, Tool.Grapple })
            {
                var most = new float[sBeside.Length]; var when = new string[sBeside.Length]; Action<float> looks = gone => { Step(a, sStage, view, tool); var deep = InSuit(a, faces); for (var i = 0; i < deep.Length; i++) if (deep[i] > most[i]) { most[i] = deep[i]; when[i] = a.Holding + " after " + gone.ToString("F2") + " s"; } };
                Look(sStage + new Vector3(-2, -0.4f, -2.8f), sStage + new Vector3(0, -0.7f, 0)); yield return For(0.45f, looks); yield return Shot("clip-switch-" + tool);
                Look(sStage + new Vector3(-0.3f, -0.8f, -2.4f), sStage + new Vector3(-0.2f, -0.8f, 0)); yield return Shot("clip-switch-" + tool + "-front"); yield return For(0.8f, gone => looks(gone + 0.45f)); yield return Shot("clip-switch-" + tool + "-up"); yield return For(1.6f, gone => looks(gone + 1.25f));
                depths.Add("to " + tool + " " + string.Join(", ", sBeside.Select((part, i) => part.Name + " " + (when[i] == null ? "not at all" : Cm(most[i]) + " (" + when[i] + ")"))) + (faces.TryGetValue(tool, out var its) && its.Count > 0 ? "" : " (ITS SHAPE CAN'T BE READ)"));
            }
            sSay("SWITCH, how deep a tool goes into the trunk or the right leg: " + string.Join("; ", depths) + ". RESULT only written down");
            // The thumb lets go within one frame, and the tool passes the leg: only a row of pictures shows that. Then back to the grapple.
            yield return Film("switch-film", 0.3f, 0.6f, 2, () => Step(a, sStage, view, Tool.Cutter), ("right", new Vector3(-2.2f, -0.6f, 0)), ("behind", new Vector3(0, -0.6f, 2.2f))); yield return For(2.5f, gone => Step(a, sStage, view, Tool.Grapple));
            // In use, it has to be the right one at once.
            Step(a, sStage, view, Tool.Cutter, Push.None, null, Beam.Air); var atOnce = a.Holding == Tool.Cutter && clips.Over != BodyClips.SwitchTool; yield return For(1.5f, gone => Step(a, sStage, view, Tool.Cutter));

            // Braking looks like the push against the way one goes.
            var at = sStage; var speed = 4f; var brakes = "";
            yield return For(1, gone => { at += view * Vector3.forward * speed * Time.deltaTime; Step(a, at, view, Tool.None); });
            yield return For(0.8f, gone => { speed = Mathf.Max(0.5f, speed - 4 * Time.deltaTime); at += view * Vector3.forward * speed * Time.deltaTime; Step(a, at, view, Tool.None, Push.Brake); if (gone > 0.4f) brakes = clips.Playing; });
            seen.Add("braking: " + brakes);

            yield return For(1, gone => Step(a, sStage, view)); var hit = clips.Struck(Bones.Spine2); yield return For(0.3f, gone => Step(a, sStage, view)); seen.Add(now("hit in the belly")); Look(sStage + new Vector3(-2, -0.4f, -2.8f), sStage + new Vector3(0, -0.7f, 0)); yield return Shot("clip-hit");
            sSay("CLIPS: " + string.Join("; ", seen) + ". The tool was " + before + " and changed after " + changed.ToString("F2") + " s" + (atOnce ? "" : ", BUT NOT AT ONCE when it was used") +
                Passed(drifts && thrusts && hit && atOnce && before == Tool.Cutter && changed > 0.35f && changed < 0.6f && brakes != null && brakes.StartsWith("thrust_back")));

            // What lasts, one after the other.
            foreach (var (lasts, move) in new[] { (BodyState.Choking, "choke"), (BodyState.Burning, "burn"), (BodyState.Bracing, "brace") })
            {
                Func<string, float> takes = part => sCoop.Moves[move + part]?.Seconds ?? 0;
                a.Body.Is = lasts; yield return For(takes("_start") + 1.5f, gone => Step(a, sStage, view)); var plays = clips.Playing; yield return Shot("lasts-" + lasts.ToString().ToLowerInvariant());
                a.Body.Is = BodyState.Nothing; yield return For(takes("_stop") + 1, gone => Step(a, sStage, view));
                sSay("LASTS " + lasts + ": " + plays + ", afterwards " + clips.Playing + Passed(plays != null && plays.EndsWith("_hold") && clips.Playing == "drift"));
            }

            // From the idle into a thrust, and from its last move back into the idle.
            var right = ("right", new Vector3(-2.6f, -0.5f, 0)); var stops = sCoop.Moves["thrust_stop"]?.Seconds ?? 1; yield return For(1, gone => Step(a, sStage, view));
            yield return Film("drift-film-out", 0, 0.6f, 3, () => Step(a, sStage, view, Tool.None, Push.Forward), right); yield return For(1.5f, gone => Step(a, sStage, view, Tool.None, Push.Forward));
            yield return Film("drift-film-back", stops - 0.1f, stops + 0.5f, 3, () => Step(a, sStage, view), right);
            a.Hide();
        }

        // ---- A body that goes wrong in the middle of a ship: that player gets a stiff suit, and nothing else happens

        static IEnumerator Breaks(Avatar a)
        {
            var view = Quaternion.Euler(0, 180, 0); yield return For(1, gone => Step(a, sStage, view, Tool.Cutter));
            UnityEngine.Object.DestroyImmediate(a.Body.Root); var threw = "";
            try { Step(a, sStage, view, Tool.Cutter); } catch (Exception e) { threw = e.GetType().Name; }
            for (var i = 0; i < 5; i++) { a.Dress(sCoop.Suits, sCoop.Kit, sCoop.Moves); Step(a, sStage, view, Tool.Cutter); yield return null; }
            Look(sStage + new Vector3(-1.5f, -0.4f, -3), sStage + new Vector3(0, -0.6f, 0)); yield return Shot("broken");
            sSay("BROKEN on purpose: " + (threw != "" ? "THREW " + threw : a.Body != null ? "still a body" : a.Dressed ? "a stiff suit" : "no suit") + ", tool " + (a.Held != null) + Passed(threw == "" && a.Body == null && a.Dressed && a.Held != null));
        }
    }
}
