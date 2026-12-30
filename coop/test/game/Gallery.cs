// Test only (role=looks): photographs the four suits from the front, side and back in a real bay.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    public static class Gallery
    {
        // What ShowOthers does for each player: the body first, as the tool hangs on its hand. A still picture gets a second's worth of it.
        static void Act(Coop coop, Avatar suit, Tool tool, Push push, bool saw = false, float sawTurn = 0, int steps = 1)
        {
            var p = suit.Root.transform.position; var q = suit.Root.transform.rotation;
            for (var i = 0; i < steps; i++)
            {
                sTime += steps > 1 ? 1 / 30f : Time.deltaTime / 4;   // four suits a frame
                suit.Move(new Pose { X = p.x, Y = p.y, Z = p.z, Qx = q.x, Qy = q.y, Qz = q.z, Qw = q.w, Tool = tool, Push = push }, sTime, null, 0);
                suit.Act(coop.Gear, tool, push, saw, sawTurn);
            }
        }
        const int Settle = 90;   // three seconds: the move for another tool (2.5 s) is over, and the hips are under the view
        static double sTime;

        // Every place on both tools filled, with ordinary stickers and with shiny ones, from the side they are on.
        static IEnumerator Stickers(Coop coop, string folder, Camera camera, Light light, Avatar suit, Vector3 stage, Action<string> say)
        {
            var all = ToolStickers.All();
            say("Stickers in the game: " + all.Count + ", shiny " + all.Values.Count(s => s.IsShiny) + ", with a material of their own " + all.Values.Count(s => s.MaterialOverride != null) + ", without a picture " + all.Values.Count(s => s.StickerImage == null));
            var place = camera.transform.position;
            var turn = camera.transform.rotation;
            var lit = light.transform.position;
            var view = camera.fieldOfView;
            suit.Root.transform.SetPositionAndRotation(stage + new Vector3(0, 0, 3), Quaternion.identity);
            foreach (var tool in new[] { Tool.Cutter, Tool.Grapple })
                foreach (var shiny in new[] { false, true })
                {
                    var names = all.Where(s => s.Value.IsShiny == shiny).Select(s => s.Key).OrderBy(n => n, StringComparer.Ordinal).ToArray();
                    var spots = coop.Gear.Spots(tool);
                    if (names.Length == 0) { say("No " + (shiny ? "shiny" : "ordinary") + " stickers"); continue; }
                    suit.Wear(spots.Select((s, i) => new { s.Place, Name = names[i % names.Length] }).ToDictionary(p => p.Place, p => p.Name));
                    Act(coop, suit, tool, Push.None, steps: Settle);
                    say(tool + ", " + (shiny ? "shiny" : "ordinary") + " stickers: " + suit.Stickers + " of " + spots.Length + (spots.Length > 0 && suit.Stickers == spots.Length ? " PASS" : " FAIL"));
                    if (suit.Held == null) continue;
                    var middle = suit.Held.GetComponent<Renderer>().bounds.center;
                    camera.fieldOfView = 40;
                    camera.transform.position = middle + new Vector3(-0.75f, 0.15f, 0.55f);
                    camera.transform.LookAt(middle);
                    light.transform.position = camera.transform.position + new Vector3(-0.5f, 1, 0.5f);
                    yield return Steps.Seconds(0.7f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, "suits-stickers" + tool + (shiny ? "Shiny" : "") + ".png"));
                    yield return Steps.Seconds(0.3f);
                }
            suit.Wear(null);
            Act(coop, suit, Tool.Cutter, Push.None, steps: Settle);
            say("Stickers taken off again: " + (suit.Stickers == 0 ? "PASS" : "FAIL"));
            camera.transform.SetPositionAndRotation(place, turn);
            camera.fieldOfView = view;
            light.transform.position = lit;
        }

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            var eyes = LynxCameraController.MainCamera;
            var stage = eyes.transform.position + new Vector3(0, 12, 0);
            var camera = new GameObject("ShipCoop gallery camera").AddComponent<Camera>();
            camera.CopyFrom(eyes);
            camera.depth = eyes.depth + 10;
            camera.fieldOfView = 45;
            camera.transform.position = stage + new Vector3(0, -0.75f, -4.2f);
            camera.transform.rotation = Quaternion.identity;
            var light = new GameObject("ShipCoop gallery light").AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 30;
            light.intensity = 150;
            light.transform.position = camera.transform.position + new Vector3(-2, 2.5f, 0);
            foreach (var canvas in Resources.FindObjectsOfTypeAll<Canvas>().Where(c => c.gameObject.scene.IsValid())) canvas.enabled = false;

            var suits = Enumerable.Range(0, Session.MaxPlayers).Select(i => new Avatar(i)).ToArray();
            var names = new[] { "front", "side", "back" };
            for (var i = 0; i < suits.Length; i++) suits[i].Root.transform.position = stage + new Vector3((i - 1.5f) * 1.25f, 0, 0);
            yield return Steps.Seconds(0.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "suits-plain.png"));
            yield return Steps.Seconds(0.5f);
            var end = Time.realtimeSinceStartup + 30;
            var slowest = 0f;
            while ((suits.Any(s => !s.Dressed) || (!coop.Kit.Failed && suits.Any(s => s.Body == null))) && !coop.Suits.Failed && Time.realtimeSinceStartup < end)
            {
                foreach (var s in suits) s.Dress(coop.Suits, coop.Kit, coop.Moves);
                yield return null;
                slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
            }
            say("Suits dressed: " + suits.Count(s => s.Dressed) + " of 4, of which " + suits.Count(s => s.Body != null) + " bend, slowest frame meanwhile " + (slowest * 1000).ToString("F0") + " ms");
            while (!coop.Gear.Ready && Time.realtimeSinceStartup < end + 30) { coop.Gear.Update(coop.Suits.Prefab); yield return null; }
            say("Tools and jets ready: " + coop.Gear.Ready);
            var tools = new[] { Tool.Cutter, Tool.Cutter, Tool.Cutter, Tool.Grapple };   // splitsaw, splitsaw turned, stinger
            var sawTurns = new[] { 0f, 90f, 0f, 0f };
            for (var turn = 0; turn < 4; turn++)
            {
                if (turn == 3) camera.transform.position = stage + new Vector3(0, -0.55f, -2.6f);
                for (var i = 0; i < 4; i++)
                {
                    suits[i].Root.transform.rotation = Quaternion.Euler(0, turn == 3 ? 215 : 180 - 90 * turn, 0);
                    if (turn == 3) suits[i].Root.transform.position = stage + new Vector3((i - 1.5f) * 0.95f, 0, 0);
                    Act(coop, suits[i], tools[i], Push.None, i < 2, sawTurns[i], Settle);
                }
                yield return Steps.Seconds(0.7f);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "suits-" + new[] { "front", "side", "back", "close" }[turn] + ".png"));
                yield return Steps.Seconds(0.3f);
            }
            yield return Stickers(coop, folder, camera, light, suits[0], stage, say);
            camera.transform.position = stage + new Vector3(0, -0.6f, -4.2f);
            for (var i = 0; i < 4; i++) suits[i].Root.transform.SetPositionAndRotation(stage + new Vector3((i - 1.5f) * 1.6f, 0, 0), Quaternion.Euler(0, 25, 0));
            // Every push, four at a time.
            var pushes = new[] { Push.Forward, Push.Back, Push.Up, Push.Down, Push.Left, Push.Right, Push.RollLeft, Push.RollRight, Push.LookUp, Push.LookDown, Push.LookLeft, Push.LookRight };
            for (var page = 0; page < 3; page++)
            {
                var until = Time.realtimeSinceStartup + 1.2f;
                var shot = false;
                while (Time.realtimeSinceStartup < until)
                {
                    for (var i = 0; i < 4; i++) Act(coop, suits[i], tools[i], pushes[page * 4 + i], i < 2, sawTurns[i]);
                    if (!shot && until - Time.realtimeSinceStartup < 0.3f) { shot = true; ScreenCapture.CaptureScreenshot(Path.Combine(folder, "suits-jets" + (page + 1) + ".png")); }
                    yield return null;
                }
            }
            // Other smoke to choose from.
            var keys = new[] { "SmokeTrail_01", "Smoke_12", "Smoke_17", "Smoke_20", "Smoke_24", "Smoke_30", "Smoke_46", "Dust_01", "Smoke_13", "Smoke_22", "Smoke_50", "Smoke_58" };
            for (var page = 0; page < 3; page++)
            {
                var jets = new Jets[4];
                for (var i = 0; i < 4; i++)
                {
                    var load = UnityEngine.AddressableAssets.Addressables.LoadAssetAsync<Material>("Assets/Content/Art/FX/Materials/M_FX_" + keys[page * 4 + i] + ".mat");
                    while (!load.IsDone) yield return null;
                    if (load.Result == null) { say(keys[page * 4 + i] + " not found"); continue; }
                    say(keys[page * 4 + i] + ": " + load.Result.shader.name);
                    Act(coop, suits[i], Tool.None, Push.None, steps: Settle);
                    jets[i] = new Jets(suits[i].Root.transform, suits[i].Body != null ? suits[i].Body.PackPlace : suits[i].Root.transform.Find("suit"), load.Result);
                }
                var until = Time.realtimeSinceStartup + 1.2f;
                var shot = false;
                while (Time.realtimeSinceStartup < until)
                {
                    foreach (var jet in jets) if (jet != null) jet.Fire(Push.Forward);
                    if (!shot && until - Time.realtimeSinceStartup < 0.3f) { shot = true; ScreenCapture.CaptureScreenshot(Path.Combine(folder, "suits-smoke" + (page + 1) + ".png")); }
                    yield return null;
                }
                yield return Steps.Seconds(0.6f);
            }
            var odd = suits.SelectMany(s => s.Root.GetComponentsInChildren<Component>(true)).Where(c => !(c is Transform || c is MeshFilter || c is Renderer || c is ParticleSystem)).Select(c => c.GetType().Name).Distinct().ToArray();
            say("Anything besides shapes on the suits: " + (odd.Length == 0 ? "no" : string.Join(", ", odd)));
        }
    }
}