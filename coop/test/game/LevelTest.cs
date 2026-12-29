// Test only (levelme=1): tilts the player, then makes the game believe Q and E are held.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using BBI;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    public static class LevelTest
    {
        static bool sQ, sE, sLook;
        static string sKey = "";

        static void FakeKey(ref InControl.KeyInfo __instance, ref bool __result)
        {
            var key = __instance.Key.ToString();
            if (key == sKey || (sQ && key == "Q") || (sE && key == "E")) __result = true;
        }

        static void FakeLook(LynxControls.ActionSetAndId __1, ref Vector2 __result)
        {
            if (sLook && __1.Equals((LynxControls.ActionSetAndId)GameplayActions.GameplayActionSet.RotateBodyComposite)) __result = new Vector2(1, 0);
        }

        static void Check(bool ok, string what) { if (!ok) throw new Exception("Level test: " + what); }
        static float Tilt(Transform t) { return Vector3.Angle(t.up, LevelMe.Up); }

        public static IEnumerator Run(string folder, Action<string> say)
        {
            var harmony = new Harmony("local.shipcoop.leveltest");
            harmony.Patch(AccessTools.PropertyGetter(typeof(InControl.KeyInfo), "IsPressed"), null, new HarmonyMethod(typeof(LevelTest), "FakeKey"));
            harmony.Patch(AccessTools.Method(typeof(LynxControlExtensions), "GetTwoAxisInputControlVector"), null, new HarmonyMethod(typeof(LevelTest), "FakeLook"));

            var player = UnityEngine.Object.FindObjectOfType<OrientationController>();
            var body = player.GetComponent<Rigidbody>();
            var eyes = LynxCameraController.MainCameraTransform;
            yield return Steps.Seconds(1);
            say("At spawn: body tilted " + Tilt(body.transform).ToString("F1") + ", camera " + Tilt(eyes).ToString("F1") + " degrees, state " + GameSession.CurrentGameState);
            var floor = new System.Collections.Generic.Dictionary<string, int>();
            for (var x = -4f; x <= 4; x++)
                for (var z = -4f; z <= 4; z++)
                    foreach (var hit in Physics.RaycastAll(body.position + new Vector3(x, 0, z), Vector3.down, 20))
                    {
                        var what = hit.collider.name + ", tilted " + Vector3.Angle(hit.normal, Vector3.up).ToString("F0") + ", " + hit.distance.ToString("F0") + " m down";
                        int n;
                        floor.TryGetValue(what, out n);
                        floor[what] = n + 1;
                    }
            foreach (var what in floor.OrderByDescending(w => w.Value).Take(8)) say("Below: " + what.Value + "x " + what.Key);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "level-0.png"));
            yield return null;
            yield return null;
            // A normal brake must not set it off.
            yield return Tip(body, new Vector3(20, 30, 70));
            var tilted = Tilt(eyes);
            sQ = sE = true;
            yield return Steps.Seconds(1.3f);
            Check(LevelMe.Now == LevelMe.Step.Holding, "keys not seen, " + LevelMe.Now);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "level-1.png"));
            yield return null;
            yield return null;
            sQ = sE = false;
            yield return Steps.Seconds(3);
            Check(LevelMe.Finished == 0 && Math.Abs(Tilt(eyes) - tilted) < 3, "a short hold turned the player");
            say("A 1.3 second hold does nothing: still tilted " + Tilt(eyes).ToString("F1") + " degrees");
            sQ = false;
            yield return null;

            foreach (var way in new[] { new Vector3(20, 30, 70), new Vector3(-35, 140, 180), new Vector3(88, 0, 45), new Vector3(-88, 60, 10), new Vector3(0, 200, -120), new Vector3(0, 90, 0) })
            {
                yield return Tip(body, way);
                var before = Tilt(eyes);
                var heading = Vector3.ProjectOnPlane(eyes.forward, LevelMe.Up);
                var finished = LevelMe.Finished;
                var start = Time.time;
                var began = 0f;
                var shot = false;
                var most = 0f;
                var jets = Push.None;
                var last = eyes.rotation;
                sQ = sE = true;
                while (LevelMe.Finished == finished)
                {
                    Check(Time.time - start < 14, "didn't finish, " + LevelMe.Now + ", tilted " + Tilt(eyes));
                    if (began == 0 && LevelMe.Now == LevelMe.Step.Turning) began = Time.time;
                    if (began > 0 && !shot && Time.time - began > 0.5f && way.x == 20) { shot = true; ScreenCapture.CaptureScreenshot(Path.Combine(folder, "level-2.png")); }
                    yield return null;
                    most = Mathf.Max(most, Quaternion.Angle(last, eyes.rotation));
                    last = eyes.rotation;
                    if (LevelMe.Now == LevelMe.Step.Turning) jets |= Doing.Push();
                }
                var took = Time.time - start;
                yield return Steps.Seconds(0.5f);
                if (way.x == 20) ScreenCapture.CaptureScreenshot(Path.Combine(folder, "level-3.png"));
                yield return Steps.Seconds(1);
                var turned = heading.magnitude < 0.15f ? "no heading" : "heading changed " + Vector3.Angle(heading, Vector3.ProjectOnPlane(eyes.forward, LevelMe.Up)).ToString("F1");
                say("From " + way + ": camera tilt " + before.ToString("F1") + " to " + Tilt(eyes).ToString("F2") + ", " + turned + ", turning started after " + (began == 0 ? took : began - start).ToString("F2") + " s, done after " + took.ToString("F2") + " s, biggest step " + most.ToString("F1") + ", jets " + jets);
                Check(before < 5 || jets != Push.None, "no jets while leveling");
                Check(Tilt(eyes) < 1, "not level");
                Check(LevelMe.Finished == finished + 1, "started again without letting go");
                sQ = sE = false;
                yield return Steps.Seconds(0.2f);
            }

            // Letting go, or looking around, stops it half way.
            for (var i = 0; i < 2; i++)
            {
                yield return Tip(body, new Vector3(0, 0, 170));
                var finished = LevelMe.Finished;
                sQ = sE = true;
                while (LevelMe.Now != LevelMe.Step.Turning) yield return null;
                yield return Steps.Seconds(0.5f);
                if (i == 0) sQ = sE = false; else sLook = true;
                yield return Steps.Seconds(0.2f);
                sLook = false;
                yield return Steps.Seconds(2);
                Check(LevelMe.Now == LevelMe.Step.Idle && LevelMe.Finished == finished && Tilt(eyes) > 20, (i == 0 ? "letting go" : "looking") + " didn't stop it");
                say((i == 0 ? "Letting go" : "Looking around") + " stops it, tilted " + Tilt(eyes).ToString("F0") + " degrees");
                sQ = sE = false;
                yield return Steps.Seconds(0.2f);
            }

            // Braking: the same buttons, but moving. Must stop the player without leveling, however long it is held.
            yield return Tip(body, new Vector3(0, 0, 60));
            body.velocity = new Vector3(0, 0, 6);
            var count = LevelMe.Finished;
            var braked = false;
            yield return null;
            sQ = sE = true;
            for (var end = Time.time + 6; Time.time < end;)
            {
                yield return null;
                braked |= (Doing.Push() & Push.Brake) != 0;
                Check(LevelMe.Now == LevelMe.Step.Idle, "started while braking");
            }
            say("Braking for 6 s: speed " + body.velocity.magnitude.ToString("F2") + ", still tilted " + Tilt(eyes).ToString("F0") + ", brake jets seen " + braked + ", brake jets now " + (Doing.Push() & Push.Brake) + ", hint shown " + LevelMe.Showing);
            Check(LevelMe.Finished == count && Tilt(eyes) > 50 && braked && LevelMe.Showing, "braking");
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "level-4.png"));
            yield return null;
            yield return null;
            sQ = sE = false;
            yield return Steps.Seconds(0.3f);
            sQ = sE = true;
            yield return Steps.Seconds(4.5f);
            sQ = sE = false;
            Check(LevelMe.Finished == count + 1 && Tilt(eyes) < 1, "no leveling after a brake");
            say("Holding again after stopping levels the player");

            // What the others would see for each key.
            foreach (var key in new[] { "W", "S", "A", "D", "Space", "LeftControl", "LeftShift", "Q", "E" })
            {
                body.velocity = Vector3.zero;
                yield return Steps.Seconds(0.5f);
                sKey = key;
                yield return Steps.Seconds(0.3f);
                var push = Doing.Push();
                var local = eyes.InverseTransformDirection(body.velocity);
                sKey = "";
                yield return Steps.Seconds(0.2f);
                say("Key " + key + ": " + push + ", moving " + local.ToString("F1") + ", after letting go " + Doing.Push());
            }
            body.velocity = Vector3.zero;
            var looked = Push.None;
            var right = eyes.right;
            var ahead = eyes.forward;
            sLook = true;
            for (var end = Time.time + 0.5f; Time.time < end;) { yield return null; looked |= Doing.Push(); }
            sLook = false;
            say("Looking to the side: " + looked + ", turned right " + Vector3.Dot(eyes.forward, right).ToString("F2") + ", " + Vector3.Angle(ahead, eyes.forward).ToString("F0") + " degrees");
            yield return Steps.Seconds(0.3f);
            say("Just after looking: " + Doing.Push() + ", still turning " + (body.angularVelocity.magnitude * Mathf.Rad2Deg).ToString("F0") + " degrees/s");
            Check((looked & (Push.LookLeft | Push.LookRight | Push.LookUp | Push.LookDown)) != 0 && Doing.Push() == Push.None, "looking jets");
            yield return Loudness(folder, body, say);
            var hands = UnityEngine.Object.FindObjectOfType<EquipmentController>();
            foreach (var key in new[] { "Key1", "Key2", "Key3", "Key4" })
            {
                sKey = key;
                yield return Steps.Seconds(0.2f);
                sKey = "";
                yield return Steps.Seconds(1.2f);
                say("Key " + key + ": tool " + Doing.Tool() + ", the game says " + hands.CurrentEquipment + ", nothing " + hands.IsNothingEquipped);
            }
            say("Level test passed");
        }

        // Records what the game plays while rolling and while looking around, to compare how loud they are.
        static IEnumerator Loudness(string folder, Rigidbody body, Action<string> say)
        {
            AkSoundEngine.SetRTPCValue(Listening.Id("settings_vol_music").ObjectID, 0);
            yield return Steps.Seconds(4);
            var rolling = UnityEngine.Object.FindObjectOfType<OrientationController>();
            var volume = LookSound.Volume;
            foreach (var what in new[] { "quiet", "D", "look", "look", "look 1", "look", "D", "look", "quiet" })
            {
                body.velocity = body.angularVelocity = Vector3.zero;
                yield return Steps.Seconds(1.5f);
                var started = LookSound.Started;
                var words = what.Split(' ');
                if (words.Length > 1) { LookSound.Volume = float.Parse(words[1], System.Globalization.CultureInfo.InvariantCulture); }
                sKey = what == "D" ? what : ""; sLook = what.StartsWith("look");
                yield return Steps.Seconds(1);
                var speed = ((Vector3)AccessTools.Field(typeof(OrientationController), "mAxisVelocityZ").GetValue(rolling)).sqrMagnitude;
                yield return Steps.Seconds(1);
                say("LOUD|" + DateTime.Now.ToString("HH:mm:ss.fff") + "|" + what + "|||roll speed " + speed.ToString("F4") + "|look sounds " + (LookSound.Started - started));
                sKey = ""; sLook = false;
                LookSound.Volume = volume;
            }
            yield return Steps.Seconds(1);
        }
        static IEnumerator Tip(Rigidbody body, Vector3 way)
        {
            body.angularVelocity = Vector3.zero;
            body.rotation = Quaternion.Euler(way);
            body.transform.rotation = Quaternion.Euler(way);
            yield return Steps.Seconds(0.5f);
        }
    }
}