// Test only (at the end of role=wounds, run 133): every move of a body once, on four figures beside each other: each thrust and roll, both moves for a fire, choking, the pull of air, holding on and pushing off.
// It looks for errors, for limbs that are nowhere, and whether each move begins, holds and ends with the clips that are there. What it looks like is for the pictures.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    public static class MovesTest
    {
        sealed class One { public string Move; public Push Push; public BodyState Is; public bool Second; }
        static readonly One[] sAll =
        {
            new One { Move = "thrust", Push = Push.Forward }, new One { Move = "thrust_back", Push = Push.Back }, new One { Move = "thrust_up", Push = Push.Up }, new One { Move = "thrust_down", Push = Push.Down },
            new One { Move = "thrust_left", Push = Push.Left }, new One { Move = "thrust_right", Push = Push.Right }, new One { Move = "burn", Is = BodyState.Burning }, new One { Move = "burn_b", Is = BodyState.Burning, Second = true },
            new One { Move = "choke", Is = BodyState.Choking }, new One { Move = "air_pull", Is = BodyState.Pulled }, new One { Move = "brace", Is = BodyState.Bracing }, new One { Move = BodyClips.PushOff },
            new One { Move = "roll_left", Push = Push.RollLeft }, new One { Move = "roll_right", Push = Push.RollRight }
        };
        static double sClock;   // the figures' own: WoundTest has given them times that the game's clock may not have reached yet, and until then they would stand still
        const float More = 0.8f, Far = 1.8f;   // seconds that a fade may take on top. Metres from the eyes: no limb is that long

        public static IEnumerator Run(Coop coop, Avatar[] figures, Vector3 middle, Vector3 side, Quaternion view, string folder, Action<string> say)
        {
            var said = new List<string>(); var wrong = new List<string>(); var busy = figures.Length; var pictures = 0; var ends = new bool[figures.Length];
            var goes = figures.Select((a, i) => Goes(coop, a, middle + side * ((i - (figures.Length - 1) / 2f) * 1.15f), view, sAll.Where((o, n) => n % figures.Length == i), said, wrong)).ToArray();
            sClock = 10000;
            for (var start = Time.time; busy > 0; )
            {
                sClock += Time.deltaTime;
                for (var i = 0; i < goes.Length; i++) if (!ends[i] && !goes[i].MoveNext()) { ends[i] = true; busy--; }
                if (pictures < 9 && Time.time - start > 2.5f + pictures * 4) ScreenCapture.CaptureScreenshot(Path.Combine(folder, "bodies-moves-" + ++pictures + ".png"));
                yield return null;
            }
            foreach (var a in figures) a.Hide();
            say("MOVES, each once: " + string.Join("; ", said) + ". " + (wrong.Count == 0 ? "Nothing went wrong" : "WRONG: " + string.Join("; ", wrong)) + ". RESULT " + (wrong.Count == 0 && said.Count == sAll.Length ? "PASS" : "FAIL"));
        }

        // The player back at that place with that view, and nothing in the hand: after a death they are in front of a hatch, and the tool hides the fourth figure.
        public static IEnumerator Ready(Rigidbody me, Vector3 at, Quaternion view)
        {
            var hands = UnityEngine.Object.FindObjectOfType<EquipmentController>(); for (var end = Time.time + 3; !hands.IsNothingEquipped && !hands.TryUnequipFromGrab() && Time.time < end; ) yield return null;
            for (var end = Time.time + 1.5f; Time.time < end; )   // the camera follows in the same frame, but only after this
            {
                var eyes = LynxCameraController.MainCameraTransform; me.velocity = me.angularVelocity = Vector3.zero;
                me.transform.rotation = view * Quaternion.Inverse(eyes.rotation) * me.rotation; me.transform.position += at - eyes.position; yield return null;
            }
        }

        static IEnumerator Goes(Coop coop, Avatar a, Vector3 at, Quaternion view, IEnumerable<One> moves, List<string> said, List<string> wrong)
        {
            foreach (var one in moves)
            {
                var names = one.Move == BodyClips.PushOff ? new[] { one.Move } : new[] { "_start", "_hold", "_stop" }.Select(p => one.Move + p).Where(n => coop.Moves[n] != null).ToArray(); Func<string, float> takes = n => coop.Moves[n] == null ? 0 : coop.Moves[n].Seconds;
                if (names.Length == 0) { said.Add(one.Move + " has no clip"); continue; }
                var held = names.Length == 1 && one.Move == BodyClips.PushOff ? 0 : takes(one.Move + "_start") + Mathf.Min(4, takes(one.Move + "_hold") * 0.6f) + More; var all = held + (held == 0 ? takes(one.Move) : takes(one.Move + "_stop")) + More; var played = new List<string>();
                if (a.Body == null) { wrong.Add(one.Move + ": no body"); yield break; }
                a.Body.Clips.Second = one.Second; if (held == 0 && !a.Body.Clips.PushesOff()) wrong.Add("no pushing off");
                for (var t = 0f; t < all; t += Time.deltaTime)
                {
                    var on = t < held; a.Body.Is = on ? one.Is : BodyState.Nothing; var push = on ? one.Push : Push.None; a.Root.SetActive(true); a.Root.transform.SetPositionAndRotation(at, view);
                    a.Move(new Pose { X = at.x, Y = at.y, Z = at.z, Qx = view.x, Qy = view.y, Qz = view.z, Qw = view.w, Tool = Tool.None, Push = push, Time = sClock }, sClock, null, 0); a.Act(coop.Gear, Tool.None, push);
                    if (a.Body == null) { wrong.Add(one.Move + ": the body went wrong, the log says how"); yield break; }
                    var now = a.Body.Clips.Playing; if (now != null && now != BodyClips.Drift && (played.Count == 0 || played[played.Count - 1] != now)) played.Add(now);
                    var lost = Enumerable.Range(0, Bones.Count).FirstOrDefault(b => !((a.Body.Bone(b).position - at).magnitude < Far)); if (lost > 0) { wrong.Add(one.Move + ": bone " + lost + " is " + (a.Body.Bone(lost).position - at).magnitude.ToString("F1") + " m away in " + now); break; }
                    yield return null;
                }
                a.Body.Is = BodyState.Nothing; a.Body.Clips.Second = false; said.Add(string.Join(" ", played));
                if (!played.SequenceEqual(names)) wrong.Add(one.Move + " played " + string.Join(" ", played) + " and not " + string.Join(" ", names));
            }
        }
    }
}
