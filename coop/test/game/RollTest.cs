// Test only (at the end of share=8, run 225, after the wounds): how a body goes along with a roll (Rolls.cs). Two figures that this test turns as fast as the game does, one to the left with empty hands and one to the right with a tool.
// Whether it looks right is for a person to see, in bodies-roll-*.png. Run 133 rolls this player for real (HipsTest.cs). There it's about the hips.
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    static class RollTest
    {
        const float Held = 4, After = 4, Before = 1.5f;   // seconds that the key is held, that follow, and that they only float at first
        const float Faster = 17, Slower = 2;              // degrees a second more in each second with the key, and which share of its speed the roll loses in a second without it: the game's own, as run 133 has measured it
        const float Ahead = 3.5f, Apart = 1.3f;           // metres: from this player's eyes, where PastTest.Room has looked for free space, and from head to head. Their feet swing outward
        const float Lean = 8, Rises = 0.1f, Pressed = 0.05f, Straight = 2;   // degrees that the shoulders are ahead of the head at least; metres that the free hand floats up beside the chest at least, 19 cm in the film, and that a forearm or a palm may be in the suit; degrees that the hips may be off at the end
        static readonly float[] sShots = { 0.5f, 1, 2, 3.5f, 4.4f, 5.2f, 7 };   // as in the film
        static readonly int[] sIn = { Bones.Pelvis, Bones.LeftHip, Bones.RightHip };

        sealed class One
        {
            public string Name; public Avatar Figure; public Push Push; public Tool Tool; public Vector3 At; public float Rolled, Spins;
            public float Leans, Calm, Deep, Rests, Up;   // Calm, Deep: how far a forearm or a palm was in the suit before the roll and in it. Rests: how high the free hand hangs before it, against the chest. Up: and in it
            public readonly Stopwatch Floats = new Stopwatch(), Rolls = new Stopwatch(); public int Floated, Rolling;
        }

        // hold: keeps this player in place for so many seconds, and calls the other one in each frame.
        public static IEnumerator Run(Coop coop, string folder, Action<string> say, Camera camera, Light light, Vector3 from, Vector3 look, Func<float, Func<bool>, IEnumerator> hold)
        {
            var up = LynxCameraController.MainCameraTransform.up; camera.fieldOfView = 62; camera.transform.position = from; camera.transform.LookAt(from + look, up); light.transform.position = from + up * 1.5f;
            var facing = Quaternion.LookRotation(-look, up); var side = camera.transform.right * (Apart / 2);
            // Not the numbers of this player or the stand-in: a figure with those would be taken for them.
            var all = new[] { new One { Name = "left, empty hands", Push = Push.RollLeft, Tool = Tool.None, At = from + look * Ahead - side }, new One { Name = "right, with a tool", Push = Push.RollRight, Tool = Tool.Cutter, At = from + look * Ahead + side } };
            for (var i = 0; i < all.Length; i++) all[i].Figure = new Avatar(2 + i);
            try
            {
                yield return hold(10, () => { foreach (var o in all) o.Figure.Dress(coop.Suits, coop.Kit, coop.Moves); return all.All(o => o.Figure.Body != null); });   // nobody in this run wears those two paints, so they are made now
                if (all.Any(o => o.Figure.Body == null)) { say("ROLL: a figure has no body after 10 s. RESULT FAIL"); yield break; }
                var time = -Before; var clock = 20000.0; var shots = 0;
                yield return hold(Before + Held + After, () =>
                {
                    time += Time.deltaTime; clock += Time.deltaTime; foreach (var o in all) if (o.Figure.Body != null) Step(coop, o, facing, time, clock);
                    if (shots < sShots.Length && time >= sShots[shots]) ScreenCapture.CaptureScreenshot(Path.Combine(folder, "bodies-roll-" + ++shots + ".png")); return false;
                });
                foreach (var o in all)
                {
                    if (o.Figure.Body == null) { say("ROLL " + o.Name + ": the body went wrong, the log says how. RESULT FAIL"); continue; }
                    Hips.Split(o.Figure.Body.Motion.Hips.Away, out _, out _, out var off); off = Mathf.Abs(off); var free = o.Tool != Tool.None || o.Up - o.Rests > Rises;
                    say("ROLL " + o.Name + ": turned by " + o.Rolled.ToString("F0") + " degrees. The shoulders are ahead of the head by up to " + o.Leans.ToString("F0") + " degrees" + (o.Tool == Tool.None ? ", the hand on that side floats up by " + Cm(o.Up - o.Rests) : "") + "; a forearm or a palm is at most " + Cm(o.Deep) + " in the suit, and before it " + Cm(o.Calm)
                        + "; at the end the hips are " + off.ToString("F1") + " degrees off. A frame of it takes " + Ms(o.Rolls, o.Rolling) + " ms, and " + Ms(o.Floats, o.Floated) + " without a roll. RESULT " + (o.Leans > Lean && free && o.Deep < Pressed && off < Straight && o.Rolling > 60 ? "PASS" : "FAIL"));
                }
            }
            finally { foreach (var o in all) if (o.Figure != null) UnityEngine.Object.Destroy(o.Figure.Root); }
        }

        static string Cm(float metres) => (metres * 100).ToString("F1") + " cm";
        static string Ms(Stopwatch watch, int frames) => (watch.Elapsed.TotalMilliseconds / Math.Max(1, frames)).ToString("F2");

        static void Step(Coop coop, One o, Quaternion facing, float time, double clock)
        {
            var held = time >= 0 && time < Held; var push = held ? o.Push : Push.None; var right = o.Push == Push.RollRight ? 1 : -1; var a = o.Figure;
            o.Spins = held ? o.Spins + right * Faster * Time.deltaTime : o.Spins / (1 + Slower * Time.deltaTime); o.Rolled += o.Spins * Time.deltaTime; var view = facing * Quaternion.AngleAxis(-o.Rolled, Vector3.forward);
            var watch = held ? o.Rolls : o.Floats; if (held) o.Rolling++; else o.Floated++; a.Root.SetActive(true); a.Root.transform.SetPositionAndRotation(o.At, view);
            watch.Start(); a.Move(new Pose { X = o.At.x, Y = o.At.y, Z = o.At.z, Qx = view.x, Qy = view.y, Qz = view.z, Qw = view.w, Tool = o.Tool, Push = push, Time = clock }, clock, null, 0); watch.Stop(); a.Act(coop.Gear, o.Tool, push);
            if (a.Body == null) return; var j = a.Body.Motion.Joints; var chest = j.Turned(Bones.Spine3); var hand = (chest.Back * (j.At(Bones.LeftHand) - j.At(Bones.Spine3))).Y; var deep = Deep(coop.Kit.Girth, j);
            if (time < 0) { if (time < -0.3f) return; o.Rests = o.Up = hand; o.Calm = Mathf.Max(o.Calm, deep); return; }   // the tool has come up by then
            o.Deep = Mathf.Max(o.Deep, deep); if (time < 2) o.Leans = Mathf.Max(o.Leans, right * -(j.Turned(Bones.Head).Back * chest).AngleAbout(P3.Ahead)); if (held) o.Up = Mathf.Max(o.Up, hand);
        }

        // Straight outwards by the suit's map: the forearms in their sleeves and the palms, in the trunk and the thighs.
        static float Deep(Girth girth, Joints j)
        {
            var deep = 0f; if (girth == null) return 1;
            foreach (var elbow in new[] { Bones.RightElbow, Bones.LeftElbow }) foreach (var part in sIn)
            {
                for (var i = 0; i < Girth.Shares.Length; i++) deep = Mathf.Max(deep, girth.Depth(j, part, P3.Mix(j.At(elbow), j.At(elbow + 1), Girth.Shares[i])) + girth.Sleeve[i]);
                deep = Mathf.Max(deep, girth.Depth(j, part, j.At(elbow + 1) + j.Turned(elbow + 1) * P3.Right * (elbow == Bones.RightElbow ? 0.09f : -0.09f)) + 0.035f);
            }
            return deep;
        }
    }
}
