// Test only (-ByHand): the version to test, started as it is for the person who plays it (HandPlay.cs), with their saves copied. That start is their
// first, so it must not be the first of all.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    public static class HandTest
    {
        static string Passed(bool yes) { return ". RESULT " + (yes ? "PASS" : "FAIL"); }

        static HandPlay sHand;

        // At the main menu, as for the person.
        public static void Begin(Coop coop, string folder, string[] plan) { sHand = coop.gameObject.AddComponent<HandPlay>(); sHand.Begin(coop, folder, plan); }

        // with: a stand-in player comes too.
        public static IEnumerator Run(Coop coop, string folder, bool with, Action<string> say)
        {
            var saves = SaveFile.SaveFolder; var copied = Directory.Exists(saves) ? Directory.GetFiles(saves, "*", SearchOption.AllDirectories).Length : 0;
            say("BY HAND: the game reads and writes the copies, " + copied + " files" + Passed(saves == CareerTest.Folder && copied > 0));
            var hand = sHand;
            if (with) yield return Comes(coop, say);
            // Ten in a row, as somebody presses who wants to see it. Eight stay, or however many the dial says.
            var most = 0; var before = coop.Dead.All.Count; var start = Time.realtimeSinceStartup;
            for (var i = 0; i < 10; i++)
            {
                hand.Press();
                for (var end = Time.realtimeSinceStartup + 12; hand.Made <= i && Time.realtimeSinceStartup < end; ) yield return null;
                if (i == 0) { yield return Steps.Seconds(1); ScreenCapture.CaptureScreenshot(Path.Combine(folder, "shot-1.png")); }
                yield return Steps.Seconds(0.5f); most = Mathf.Max(most, coop.Dead.All.Count);
            }
            var eyes = LynxCameraController.MainCameraTransform.position; var near = coop.Dead.All.Count(d => Vector3.Distance(d.Pieces[0].Middle(), eyes) < 8);
            say("BY HAND: F10 ten times made " + hand.Made + " bodies in " + (Time.realtimeSinceStartup - start).ToString("F0") + " s, at most " + most + " at a time, " + near + " of them within 8 m" + Passed(hand.Made == 10 && most > 1 && near > 0 && before == 0));
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "shot-2.png")); yield return Steps.Seconds(1);
            if (with) yield return Kills(coop, folder, say);
            UnityEngine.Object.Destroy(hand); coop.Code.ConfigFile.SaveOnConfigSet = false;   // what this test has set isn't theirs
        }

        static PlayerBody Them(Coop coop) => coop.Visible().Select(coop.FigureOf).FirstOrDefault(b => b != null);

        static IEnumerator Comes(Coop coop, Action<string> say)
        {
            var start = Time.realtimeSinceStartup; while (Them(coop) == null && Time.realtimeSinceStartup < start + 60) yield return null;
            var there = Them(coop); var away = there == null ? 0 : Vector3.Distance(there.Bone(Bones.Spine2).position, LynxCameraController.MainCameraTransform.position);
            say("BY HAND: hosting " + (coop.Session != null && coop.Session.IsHost) + ", and the stand-in is there " + (there != null) + ", " + away.ToString("F1") + " m away" + Passed(coop.Session != null && coop.Session.IsHost && there != null && away < 12));
        }

        // The words in the chat, from the person's side: "leg", and then "kill". The rest of what it does to them is in LivingTest.
        static IEnumerator Kills(Coop coop, string folder, Action<string> say)
        {
            while (Hitting.SafeLeft > 0) yield return null;
            int cuts = Harm.Cuts, deaths = ShortDeath.Deaths; var start = Time.realtimeSinceStartup;
            coop.Session.Send(Msg.Chat, new Chat { Text = "leg" }.ToBytes()); while (Harm.Cuts == cuts && Time.realtimeSinceStartup < start + 12) yield return null;
            var took = Time.realtimeSinceStartup - start; yield return Steps.Seconds(1.5f); ScreenCapture.CaptureScreenshot(Path.Combine(folder, "shot-3.png")); var off = coop.Own.Body != null && coop.Own.Body.Lost(Bones.LeftFoot);
            say("BY HAND: \"leg\" in the chat: hit after " + took.ToString("F1") + " s, and the shin is off " + off + Passed(Harm.Cuts > cuts && off));
            start = Time.realtimeSinceStartup; coop.Session.Send(Msg.Chat, new Chat { Text = "kill" }.ToBytes()); while (ShortDeath.Deaths == deaths && Time.realtimeSinceStartup < start + 12) yield return null;
            took = Time.realtimeSinceStartup - start; yield return Steps.Seconds(1); ScreenCapture.CaptureScreenshot(Path.Combine(folder, "shot-4.png")); var watched = coop.Dead.Watching;
            for (var end = Time.realtimeSinceStartup + 15; (ShortDeath.Now || coop.Dead.Watching) && Time.realtimeSinceStartup < end; ) yield return null; yield return Steps.Seconds(1.5f);
            var back = !ShortDeath.Now && !coop.Dead.Watching && coop.Own.Body != null && !coop.Own.Body.Lost(Bones.LeftFoot);
            say("BY HAND: \"kill\": dead after " + took.ToString("F1") + " s, seen from their own body " + watched + ", back and whole " + back + Passed(ShortDeath.Deaths > deaths && watched && back));
        }
    }
}
