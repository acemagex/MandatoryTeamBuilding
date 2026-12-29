// Test only. Plays another player's tools from known places, with nobody else there, and has the sound engine record what comes
// out, so that loudness and direction can be measured from the files instead of by ear.
using System;
using System.Collections;
using System.IO;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    static class SoundTest
    {
        public static IEnumerator Run(string folder, Action<string> say)
        {
            var into = Path.Combine(folder, "sounds");
            Directory.CreateDirectory(into);
            say("SOUNDS recording into " + into + ": " + AkSoundEngine.AddBasePath(into));   // it only writes to folders it knows
            var sounds = new ToolSounds();
            var hand = Listening.Id("Right_Hand_State").ObjectID;
            uint before, after;
            AkSoundEngine.SetState(hand, Listening.Id("r_hand_out").ObjectID);   // not what these sounds set, or nothing could be seen
            yield return null; yield return null; yield return null;
            AkSoundEngine.GetState(hand, out before);
            yield return Record(into, "nothing", sounds, 0, Vector3.zero, say);
            foreach (var tool in new[] { 1, 2, 3, 4, 5, 6 })
            {
                var name = new[] { "stinger", "splitsaw", "grapple", "jets", "scanner", "tether" }[tool - 1];
                yield return Record(into, name + "-ahead-2", sounds, tool, new Vector3(0, 0, 2), say);
                yield return Record(into, name + "-left-10", sounds, tool, new Vector3(-10, 0, 0), say);
                yield return Record(into, name + "-right-10", sounds, tool, new Vector3(10, 0, 0), say);
                yield return Record(into, name + "-ahead-20", sounds, tool, new Vector3(0, 0, 20), say);
                yield return Record(into, name + "-ahead-60", sounds, tool, new Vector3(0, 0, 60), say);
            }
            var volume = ToolSounds.Volume;
            ToolSounds.Volume = 2;   // the stinger as loud as your own
            yield return Record(into, "stinger-own-level", sounds, 1, new Vector3(0, 0, 2), say);
            ToolSounds.Volume = volume;
            AkSoundEngine.GetState(hand, out after);
            say("SOUNDS right hand state " + before + " before, " + after + " after: " + (before == after && before == Listening.Id("r_hand_out").ObjectID ? "PASS" : "FAIL"));
            say("SOUNDS started " + ToolSounds.Started + " (30 expected: none from 60 m, and none of the jets and the scanner from 20 m)");
        }

        static IEnumerator Record(string into, string name, ToolSounds sounds, int tool, Vector3 away, Action<string> say)
        {
            var file = Path.Combine(into, name + ".wav");
            if (File.Exists(file)) File.Delete(file);
            var began = AkSoundEngine.StartOutputCapture(name + ".wav");
            var most = 0;
            var start = Time.time;
            var shot = false;
            while (Time.time - start < 2)
            {
                var t = Time.time - start;
                var eyes = LynxCameraController.MainCameraTransform;
                var at = eyes.position + eyes.rotation * away;
                var on = t > 0.2f && t < 1.4f;
                if (tool == 2 && on && !shot)
                {
                    shot = true;
                    var to = at + eyes.forward * 5;
                    var end = new Vec(to.x, to.y, to.z);
                    sounds.Shot(new CutFlash { Seconds = 0.4f, FromA = end, ToA = end, FromB = end, ToB = end });
                }
                if (tool > 0) sounds.Update(at, tool == 1 && on ? Beam.Melting : Beam.None, tool == 3 && on ? (t < 0.5f ? Rope.Flying : Rope.Hooked) : Rope.None, at, tool == 4 && on ? Push.Forward : Push.None, tool == 5 && on, tool == 6 && on ? 1 : 0);
                most = Math.Max(most, sounds.Playing);
                yield return null;
            }
            AkSoundEngine.StopOutputCapture();
            // Everything has to come to an end by itself.
            for (var until = Time.time + 1.8f; Time.time < until; )
            {
                var eyes = LynxCameraController.MainCameraTransform;
                if (tool > 0) sounds.Update(eyes.position + eyes.rotation * away, Beam.None, Rope.None, eyes.position + eyes.rotation * away, Push.None, false, 0);
                yield return null;
            }
            say("SOUNDS " + name + ": recording " + began + ", most at once " + most + ", still playing " + sounds.Playing + (sounds.Playing == 0 ? " PASS" : " FAIL") + ", file " + (File.Exists(file) ? new FileInfo(file).Length : 0));
        }
    }
}
