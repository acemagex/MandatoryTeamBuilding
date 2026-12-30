// Test only (part of role=suffering): the rim of somebody's visor lights up when they write or ping (src\Core\RimLight.cs).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    static class SpeakingTest
    {
        static readonly PlayerState Well = new PlayerState(), Cracked = new PlayerState { Visor = HelmetState.Cracked }, Open = new PlayerState { Visor = HelmetState.Gone }, Dead = new PlayerState { Dead = true };

        // The four stand close by already. All colors there, one of them behind a crack. Then from 7 m, as in play: the first one writes and the second one pings.
        public static IEnumerator Run(Coop coop, List<Avatar> figures, Func<string, IEnumerator> shot, Action<string> say)
        {
            const float Soon = 0.3f; float lasts = Dials.VisorLight.Lasts; var eyes = LynxCameraController.MainCameraTransform;
            string[] Lit() => Enumerable.Range(0, 4).Select(Suffering.OnVisor).ToArray();
            void All() { for (var i = 0; i < 4; i++) RimLight.Speaks(i, Time.timeAsDouble); }

            All(); yield return SufferingTest.Stand(figures, Soon, Well, Cracked, Well, Well); yield return shot("visors-speaking");
            yield return SufferingTest.Stand(figures, lasts, Well, Well, Well, Well); var after = Lit();
            All(); yield return SufferingTest.Stand(figures, Soon, Well, Cracked, Open, Dead); var lit = Lit(); yield return SufferingTest.Stand(figures, lasts, Well, Well, Well, Well);
            say("SPEAKING: well, cracked, without glass and dead: " + string.Join(" | ", lit) + ", and " + lasts + " s later " + string.Join(" | ", after) +
                Passed(lit[0] == "light 4" && lit[1] == "Cracked, light 4" && lit[2] == "Open, Edge" && lit[3] == "" && after.All(o => o == "")));

            for (var i = 0; i < 4; i++) figures[i].Root.transform.position = eyes.position + eyes.forward * 7 + eyes.right * ((i - 1.5f) * 1.6f);
            yield return SufferingTest.Stand(figures, 1, Well, Well, Well, Well);
            var place = figures[1].Root.transform.position; Talk.Show(0, "Test-1", "Which part do we cut first?");
            coop.Marks.Receive(1, new Mark { Visit = coop.Visit, On = true, At = new RopeEnd { Point = new Vec(place.x, place.y + 2, place.z) } });
            yield return SufferingTest.Stand(figures, Soon, Well, Well, Well, Well); lit = Lit(); yield return shot("visors-in-play");
            say("SPEAKING: one writes and one pings: " + string.Join(" | ", lit) + Passed(lit[0] == "light 4" && lit[1] == "light 4" && lit[2] == "" && lit[3] == ""));
            coop.Marks.Receive(1, new Mark { Visit = coop.Visit }); yield return SufferingTest.Stand(figures, lasts, Well, Well, Well, Well);
        }

        static string Passed(bool yes) => ". RESULT " + (yes ? "PASS" : "FAIL");
    }
}
