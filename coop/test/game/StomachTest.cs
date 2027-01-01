// Test only (at the end of share=8, run 225, after the roll): the whole move for a hole in the front of the belly (StomachHit.cs). Two figures side by side, one with empty hands and one with a tool, are hit at the same moment.
// Whether it looks right is for a person to see, in bodies-stomach-*.png. That the claim, the message and the figure of a real player lead there, too, is WoundHoldTest.cs's.
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    static class StomachTest
    {
        const float Before = 1.5f, Lasts = 5.5f;          // seconds that they only float at first, and that follow the hit
        const float Ahead = 3, Apart = 1.2f;              // metres: from this player's eyes, and from head to head
        const float There = 0.6f, Stays = 2.6f, Off = 0.01f, Over = 5, Gap = 0.065f;   // seconds after the hit from and to which the hands lie still; metres that a wrist may be from its place then; seconds after which all of it is over; and metres between the tips of two fingers beside each other, for a left hand that lies there alone
        static readonly float[] sShots = { 0.1f, 0.3f, 0.9f, 1.9f, 3.1f, 3.6f, 5 };

        sealed class One
        {
            public string Name; public Avatar Figure; public Tool Tool; public Vector3 At; public bool Hit, Whole; public float Rests, Folds, Off, Gap, Ends = -1; public int Hands = 2;
            public readonly Stopwatch Floats = new Stopwatch(), Moves = new Stopwatch(); public int Floated, Moved;
        }

        // hold: keeps this player in place for so many seconds, and calls the other one in each frame.
        public static IEnumerator Run(Coop coop, string folder, Action<string> say, Camera camera, Light light, Vector3 from, Vector3 look, Func<float, Func<bool>, IEnumerator> hold)
        {
            var up = LynxCameraController.MainCameraTransform.up; var side = Vector3.Cross(up, look).normalized * (Apart / 2); var middle = from + look * Ahead - up * 0.6f; camera.fieldOfView = 48; camera.transform.position = from - up * 0.4f; camera.transform.LookAt(middle, up); light.transform.position = from + up * 1.5f;
            // Not the numbers of this player or the stand-in: a figure with those would be taken for them. They are turned a little, as from straight ahead nobody sees how far they fold.
            var all = new[] { new One { Name = "empty hands", Tool = Tool.None, At = from + look * Ahead - side }, new One { Name = "with a tool", Tool = Tool.Cutter, At = from + look * Ahead + side } }; for (var i = 0; i < all.Length; i++) all[i].Figure = new Avatar(2 + i);
            var facing = Quaternion.LookRotation(-look, up) * Quaternion.AngleAxis(35, Vector3.up);
            try
            {
                yield return hold(10, () => { foreach (var o in all) o.Figure.Dress(coop.Suits, coop.Kit, coop.Moves); return all.All(o => o.Figure.Body != null); });
                if (all.Any(o => o.Figure.Body == null)) { say("STOMACH: a figure has no body after 10 s. RESULT FAIL"); yield break; }
                var time = -Before; var clock = 30000.0; var shots = 0;
                yield return hold(Before + Lasts, () =>
                {
                    time += Time.deltaTime; clock += Time.deltaTime; foreach (var o in all) if (o.Figure.Body != null) Step(coop, o, facing, time, clock);
                    if (shots < sShots.Length && time >= sShots[shots]) ScreenCapture.CaptureScreenshot(Path.Combine(folder, "bodies-stomach-" + ++shots + ".png")); return false;
                });
                foreach (var o in all)
                {
                    if (o.Figure.Body == null) { say("STOMACH, " + o.Name + ": the body went wrong, the log says how. RESULT FAIL"); continue; }
                    var wants = o.Tool == Tool.None ? 2 : 1;
                    say("STOMACH, " + o.Name + ": " + (o.Whole ? "the whole move plays" : "the poses play") + ", folded forward by " + o.Folds.ToString("F0") + " degrees, " + o.Hands + " of " + wants + " hands lie there all the time, at most " + (o.Off * 100).ToString("F1") + " cm off, the left hand's fingertips at most " + (o.Gap * 100).ToString("F1") + " cm apart" + (wants == 2 ? " (two lie on the other hand)" : "") + ", over after " + o.Ends.ToString("F1")
                        + " s. A frame of it takes " + Ms(o.Moves, o.Moved) + " ms, and " + Ms(o.Floats, o.Floated) + " before it. RESULT " + (o.Whole && o.Folds > 25 && o.Hands == wants && o.Off < Off && (wants == 2 || o.Gap < Gap) && o.Ends > 0 && o.Ends < Over ? "PASS" : "FAIL"));
                }
            }
            finally { foreach (var o in all) if (o.Figure != null) UnityEngine.Object.Destroy(o.Figure.Root); }
        }

        // The middle of the belly, right above the belt, from straight ahead: as the hips see it. A hole at the lowest joint of the spine is 6 cm higher, on the edge of what gets this move when only one hand is free.
        public const int Bone = Bones.Pelvis; const float High = 1.02f;   // metres in the resting suit
        public static bool Spot(BodyKit kit, out P3 at, out P3 along)
        {
            var back = kit.Body.SkinTurned[Bone].Back; along = back * -P3.Ahead; return kit.Girth.Surface(Bone, back * (new P3(0, High, kit.Body.SkinAt[Bones.Spine1].Z + 0.2f) - kit.Body.SkinAt[Bone]), out at, out _);
        }

        static string Ms(Stopwatch watch, int frames) => (watch.Elapsed.TotalMilliseconds / Math.Max(1, frames)).ToString("F2");

        static void Step(Coop coop, One o, Quaternion facing, float time, double clock)
        {
            var a = o.Figure;
            if (time >= 0 && !o.Hit) { o.Hit = true; if (Spot(coop.Kit, out var spot, out var along)) a.Body.Flinches(Bone, spot, along); }
            var watch = o.Hit ? o.Moves : o.Floats; if (o.Hit) o.Moved++; else o.Floated++; a.Root.SetActive(true); a.Root.transform.SetPositionAndRotation(o.At, facing);
            watch.Start(); a.Move(new Pose { X = o.At.x, Y = o.At.y, Z = o.At.z, Qx = facing.x, Qy = facing.y, Qz = facing.z, Qw = facing.w, Tool = o.Tool, Push = Push.None, Time = clock }, clock, null, 0); watch.Stop(); a.Act(coop.Gear, o.Tool, Push.None);
            if (a.Body == null) return; var flinch = a.Body.Hurts.Flinch; var j = a.Body.Motion.Joints; var up = j.Turned(Bones.Pelvis).Back * (j.Turned(Bones.Spine3) * P3.Up); var folds = Mathf.Atan2(up.Z, up.Y) * Mathf.Rad2Deg;
            if (!o.Hit) { o.Rests = folds; return; } o.Whole |= flinch.Whole; o.Folds = Mathf.Max(o.Folds, folds - o.Rests); if (!flinch.On && o.Ends < 0) o.Ends = time;
            if (time < There || time > Stays) return; var hands = 0;
            foreach (var right in new[] { true, false }) { var press = flinch.Hand(right); if (press == null || press.Lets || (right && o.Tool != Tool.None)) continue; hands++; var hand = right ? Bones.RightHand : Bones.LeftHand; o.Off = Mathf.Max(o.Off, (j.At(hand) - j.At(press.Bone) - j.Turned(press.Bone) * press.At).Length); }
            o.Hands = Mathf.Min(o.Hands, hands); o.Gap = Mathf.Max(o.Gap, Presses.Gap(j.Body, j.Pose, false));
        }
    }
}
