// Test only. Shoot: fires this PC's real cutter at real parts, by pressing the fire button inside the game.
// Watch: photographs another player while their beams are on.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    static class BeamTest
    {
        const GameplayActions.GameplayActionSet Fire = (GameplayActions.GameplayActionSet)380;
        static bool sDown, sPatched;
        static LynxControls.ActionSetAndId sKey = Fire;
        static int sPressed = -1, sReleased = -1, sDropped = -1, sDroppedIn = -1, sAlso = -1;

        static bool IsFire(LynxControls.ActionSetAndId action) { return action.Equals(sKey) || Is(action, sAlso); }
        static bool Is(LynxControls.ActionSetAndId action, int key) { if (key < 0) return false; LynxControls.ActionSetAndId other = (GameplayActions.GameplayActionSet)key; return action.Equals(other); }
        // A key that is let go stays held until the frame in which the game sees that, as a real one does. These steps run before the game's own look at its keys: for one frame the key was neither, and the mod took it for cut off.
        static void Held(LynxControls.ActionSetAndId __1, ref bool __result) { if (((sDown || Time.frameCount < sReleased) && IsFire(__1)) || Is(__1, Beside) || (Time.frameCount < sDroppedIn && Is(__1, sDropped))) __result = true; }
        static void Pressed(LynxControls.ActionSetAndId __1, ref bool __result) { if (sDown && Time.frameCount == sPressed && IsFire(__1)) __result = true; }

        static void Released(LynxControls.ActionSetAndId __1, ref bool __result) { if ((!sDown && Time.frameCount == sReleased && IsFire(__1)) || (Time.frameCount == sDroppedIn && Is(__1, sDropped))) __result = true; }

        public static int Beside = -1;   // another button, which is held all the while. The game doesn't see it let go when this is set back, only with Drop
        public static void Drop() { sDropped = Beside; sDroppedIn = Time.frameCount + 1; Beside = -1; }
        public static void LetGo() { sDown = false; }
        public static void Release() { sDown = false; sReleased = Time.frameCount + 1; }   // for what the game does as the button is let go. The tests from before go by LetGo, which it doesn't see as that
        public static void Press(int key) { Press((GameplayActions.GameplayActionSet)key); }
        public static void Press(int key, int also) { Press(key); sAlso = also; }   // one button that the game has two actions on, as the right mouse button
        public static void Press(LynxControls.ActionSetAndId key) { sKey = key; sAlso = -1; sDown = true; sPressed = Time.frameCount + 1; }   // also one of a menu's
        static void Press() { Press(Fire); }

        public static Rigidbody Body() { return new Private<ThrustController, Rigidbody>("m_Rigidbody").Of(UnityEngine.Object.FindObjectOfType<ThrustController>()); }

        static readonly Vector3[] sWays = (from x in new[] { 0, -1, 1 } from y in new[] { 0, -1, 1 } from z in new[] { 0, -1, 1 } where x != 0 || y != 0 || z != 0 select new Vector3(x, y, z)).ToArray();

        // Somewhere with a clear view of the part, or null.
        static Vector3? Spot(StructurePart part, int mask, out Vector3 point) { return Spot(part, mask, out point, 5, 3, 1.7f); }

        public static Vector3? Spot(StructurePart part, int mask, out Vector3 point, params float[] distances)
        {
            point = Vector3.zero;
            var renderer = part.GetComponentInChildren<Renderer>();
            if (renderer == null) return null;
            var middle = renderer.bounds.center;
            foreach (var away in sWays)
            {
                foreach (var far in distances)
                {
                    var from = middle + away.normalized * far;
                    if (Physics.CheckSphere(from, 0.5f, mask)) continue;
                    RaycastHit hit;
                    if (!Physics.Raycast(from, middle - from, out hit, far + 1, mask) || hit.collider.GetComponentInParent<StructurePart>() != part) continue;
                    point = hit.point;
                    return from;
                }
            }
            return null;
        }

        public static void Aim(Rigidbody body, Vector3 from, Vector3 at)
        {
            var eyes = LynxCameraController.MainCameraTransform;
            var turn = Quaternion.FromToRotation(eyes.forward, at - from) * body.rotation;
            body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero;
            body.transform.rotation = turn;
            body.transform.position += from - eyes.position;
        }

        public static void Ready()
        {
            if (sPatched) return;
            {
                sPatched = true;
                var harmony = new Harmony("local.shipcoop.beamtest");
                harmony.Patch(AccessTools.Method(typeof(LynxControlExtensions), "GetInputIsPressed", new[] { typeof(LynxControls), typeof(LynxControls.ActionSetAndId) }), null, new HarmonyMethod(typeof(BeamTest), "Held"));
                harmony.Patch(AccessTools.Method(typeof(LynxControlExtensions), "GetInputWasPressed", new[] { typeof(LynxControls), typeof(LynxControls.ActionSetAndId) }), null, new HarmonyMethod(typeof(BeamTest), "Pressed"));
                harmony.Patch(AccessTools.Method(typeof(LynxControlExtensions), "GetInputWasReleased", new[] { typeof(LynxControls), typeof(LynxControls.ActionSetAndId) }), null, new HarmonyMethod(typeof(BeamTest), "Released"));
            }
        }

        public static IEnumerator Shoot(Coop coop, int seed, Action<string> say)
        {
            Ready();
            var body = Body();
            var hands = UnityEngine.Object.FindObjectOfType<EquipmentController>();
            AccessTools.Method(typeof(EquipmentController), "SetEquipment").Invoke(hands, new object[] { EquipmentController.Equipment.CuttingTool });
            yield return Steps.Seconds(1);
            var tool = UnityEngine.Object.FindObjectOfType<CuttingToolController>();
            var stinger = UnityEngine.Object.FindObjectOfType<ScalpelController>();
            var saw = UnityEngine.Object.FindObjectOfType<CuttingController>();
            if (tool == null || stinger == null || saw == null) { say("No cutter to fire"); yield break; }
            var mask = saw.RaycastLayerMask.value;

            tool.SetCutterMode(CuttingToolController.CutterMode.Scalpel);
            yield return Steps.Seconds(0.5f);
            var melted = 0; var tried = 0;
            var random = new System.Random(seed);
            var valid = AccessTools.Method(typeof(ScalpelController), "IsValidTargetable");
            var can = Cutting.All().Where(p => coop.Share.GroupSize(p.Key) > 0 && (bool)valid.Invoke(stinger, new object[] { p.Value })).OrderBy(p => random.Next()).OrderBy(p => { var n = coop.Share.GroupSize(p.Key); return n >= 2 && n <= 70 ? 0 : n; }).ToArray();
            say("The stinger can melt " + can.Length + " parts, in groups of " + string.Join(" ", can.GroupBy(p => coop.Share.GroupSize(p.Key)).Select(g => g.Key + " (" + g.Count() + ")").ToArray()));
            int hidden = 0, missed = 0;
            foreach (var pair in can)
            {
                if (melted >= 3 || tried >= 12) break;
                Vector3 at;
                var from = pair.Value == null ? null : Spot(pair.Value, mask, out at);
                if (from == null) { hidden++; continue; }
                Spot(pair.Value, mask, out at);
                var size = coop.Share.GroupSize(pair.Key);
                var offset = pair.Value.transform.InverseTransformPoint(at);
                var relative = from.Value - at;
                var until = Time.time + 0.4f;
                while (Time.time < until && pair.Value != null) { at = pair.Value.transform.TransformPoint(offset); Aim(body, at + relative, at); yield return null; }
                if (pair.Value == null || stinger.Target == null || !stinger.Target.IsValid) { missed++; continue; }
                tried++;
                var before = coop.Share.Summary();
                var start = Time.time;
                Press();
                while (Time.time - start < 12 && pair.Value != null && pair.Value.gameObject.activeInHierarchy) { at = pair.Value.transform.TransformPoint(offset); Aim(body, at + relative, at); yield return null; }
                sDown = false;
                var gone = pair.Value == null || !pair.Value.gameObject.activeInHierarchy;
                if (gone) melted++;
                say("Stinger on " + pair.Key.ToString("x") + " (" + size + " in the group): " + (gone ? "gone" : "still there") + " after " + (Time.time - start).ToString("F2") + " s");
                yield return Steps.Seconds(3);   // let the tool cool, and the others hear of it
            }
            say("Stinger melted " + melted + " of " + tried + " (" + hidden + " not in view, " + missed + " not hit). " + coop.Share.Summary());

            tool.SetCutterMode(CuttingToolController.CutterMode.Cutter);
            yield return Steps.Seconds(1);
            var shots = 0;
            foreach (var pair in Cutting.All().Where(p => p.Value.CuttingTargetable != null && p.Value.CuttingTargetable.IsCuttable).OrderBy(p => random.Next()).ToArray())
            {
                if (shots >= 5) break;
                Vector3 at;
                var from = pair.Value == null ? null : Spot(pair.Value, mask, out at);
                if (from == null) continue;
                Spot(pair.Value, mask, out at);
                var until = Time.time + 0.4f;
                while (Time.time < until) { Aim(body, from.Value, at); yield return null; }
                if (!saw.AnyValidTargetables) continue;
                shots++;
                Press();
                until = Time.time + 2.5f;
                while (Time.time < until) { if (until - Time.time < 2.3f) sDown = false; Aim(body, from.Value, at); yield return null; }
            }
            sDown = false;
            say("Splitsaw shots: " + shots + ". " + coop.Share.Summary());
        }

        public static IEnumerator Watch(Coop coop, string folder, float seconds, Action<string> say)
        {
            var eyes = LynxCameraController.MainCamera;
            var camera = new GameObject("ShipCoop beam camera").AddComponent<Camera>();
            camera.CopyFrom(eyes);
            camera.depth = eyes.depth + 10;
            camera.fieldOfView = 60;
            camera.enabled = false;
            var counts = new Dictionary<string, int> { { "stinger", 0 }, { "saw", 0 }, { "grapple", 0 } };
            var seen = new Dictionary<string, int> { { "stinger", 0 }, { "saw", 0 }, { "grapple", 0 } };
            var tethers = 0;
            var end = Time.realtimeSinceStartup + seconds;
            var since = 0; var last = ""; var next = 0f;
            while (Time.realtimeSinceStartup < end && coop.Session != null)
            {
                string kind;
                Vector3 tip;
                var other = coop.Shining(out kind, out tip);
                tethers = Math.Max(tethers, coop.OthersTethers);
                if (other != null)
                {
                    seen[kind]++;
                    since = kind == last ? since + 1 : 0;
                    last = kind;
                    var t = other.transform;
                    camera.enabled = true;
                    camera.transform.position = t.position + t.right * 2.6f + t.up * 0.9f - t.forward * 1.6f;
                    camera.transform.rotation = Quaternion.LookRotation(t.position + t.forward * 2.2f - t.up * 0.3f - camera.transform.position, t.up);
                    if (counts[kind] % 2 == 1)   // every second picture close up
                    {
                        camera.transform.position = tip + t.right * 0.7f + t.up * 0.35f + t.forward * 0.25f;
                        camera.transform.rotation = Quaternion.LookRotation(tip - camera.transform.position, t.up);
                    }
                    if (since >= (kind == "saw" ? 4 : 25) && counts[kind] < 4 && Time.realtimeSinceStartup > next)
                    {
                        next = Time.realtimeSinceStartup + 1.5f;
                        ScreenCapture.CaptureScreenshot(Path.Combine(folder, "beam-" + kind + "-" + ++counts[kind] + ".png"));
                    }
                }
                else last = "";
                yield return null;
            }
            UnityEngine.Object.Destroy(camera.gameObject);
            say("Frames with the other player's stinger " + seen["stinger"] + ", splitsaw " + seen["saw"] + ", grapple " + seen["grapple"] + ", most tethers at once " + tethers + ". Pictures: " + counts["stinger"] + " and " + counts["saw"] + ". " + (coop.Share == null ? "" : coop.Share.Summary()));
        }
    }
}
