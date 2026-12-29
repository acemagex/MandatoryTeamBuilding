// Tests that View.cs sees the player being turned, shoved and put elsewhere, and stays quiet about turns the game was asked for.
using System;
using System.Collections;
using System.Linq;
using BBI;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    static class ViewTest
    {
        static int mGood, mBad;

        static void Check(Action<string> say, string what, bool good, string seen)
        {
            if (good) mGood++; else mBad++;
            say("View, " + what + ": " + (good ? "PASS" : "FAIL") + ". " + seen);
        }

        static string Counts(int[] had) { return "Turned " + (View.Turns - had[0]) + ", camera alone " + (View.Looks - had[1]) + ", too far for the mouse " + (View.Fars - had[4]) + ", shoved " + (View.Shoves - had[2]) + ", put elsewhere " + (View.Places - had[3]); }
        static int[] Now() { return new[] { View.Turns, View.Looks, View.Shoves, View.Places, View.Fars }; }

        static void Still(Rigidbody body) { body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero; }

        // The camera alone, as a shake does it. Set once a frame is drawn, so the next look at it sees this, before the game puts it right again.
        static IEnumerator Tilt(float seconds)
        {
            for (var until = Time.time + seconds; Time.time < until; )
            {
                yield return new WaitForEndOfFrame();
                var eyes = LynxCameraController.MainCameraTransform;
                if (eyes != null) eyes.rotation = eyes.rotation * Quaternion.AngleAxis(12, Vector3.right);
            }
        }

        public static IEnumerator Run(Coop coop, Action<string> say)
        {
            mGood = mBad = 0;
            var body = BeamTest.Body();
            var turner = UnityEngine.Object.FindObjectOfType<OrientationController>();
            if (body == null || turner == null) { say("VIEW RESULT FAIL: no player"); yield break; }
            var spin = new Private<OrientationController, Vector3>("mAxisVelocityX");
            Still(body);
            yield return Steps.Seconds(2);

            var had = Now();
            yield return Steps.Seconds(5);
            Check(say, "five calm seconds say nothing", View.Turns == had[0] && View.Looks == had[1] && View.Shoves == had[2] && View.Places == had[3] && View.Fars == had[4], Counts(had));

            // The game's own turn, a degree in every frame. Nobody moves the mouse, so it is too far, but it isn't a turn by itself.
            had = Now();
            var start = body.rotation; var most = 0f;
            for (var until = Time.time + 1; Time.time < until; ) { spin.Set(turner, new Vector3(0, 1, 0)); most = Mathf.Max(most, Quaternion.Angle(start, body.rotation)); yield return null; }
            spin.Set(turner, Vector3.zero);
            yield return Steps.Seconds(1);
            Check(say, "the game's own turn is told apart", most > 30 && View.Turns == had[0] && View.Looks == had[1] && View.Fars > had[4], "It turned " + most.ToString("F0") + " degrees. " + Counts(had));

            // Something else turns the body at once.
            had = Now();
            body.rotation = Quaternion.AngleAxis(20, Vector3.up) * body.rotation;
            yield return Steps.Seconds(1);
            Check(say, "20 degrees at once is a turn by itself", View.Turns == had[0] + 1 && View.Looks == had[1] && View.Fars == had[4], Counts(had));

            // Whether physics can turn this player at all. No pass or fail: this is the question.
            had = Now(); start = body.rotation;
            body.angularVelocity = new Vector3(0, 2, 0);
            yield return Steps.Seconds(0.5f);
            say("View, physics: a spin of 115 degrees/s for half a second turned the player " + Quaternion.Angle(start, body.rotation).ToString("F1") + " degrees, constraints " + body.constraints + ". " + Counts(had));
            Still(body);
            yield return Steps.Seconds(1);

            had = Now();
            View.Did(Cause.Blast, 1); View.Did(Cause.Tether, 9);
            yield return Steps.Seconds(0.35f);
            View.Did(Cause.Tether, 1);
            yield return Steps.Seconds(0.3f);
            View.Did(Cause.Throw, 4, null, 1);
            body.AddForce(Vector3.up * 4, ForceMode.VelocityChange);
            yield return Steps.Seconds(0.4f);
            body.AddForce(-Vector3.up * 4, ForceMode.VelocityChange);
            yield return Steps.Seconds(1);
            Check(say, "a cause that fades before the jump is kept, an old one isn't", View.LastCauses.Contains("thrown or pushed") && View.LastCauses.Contains("tether") && !View.LastCauses.Contains("explosion"), View.LastCauses);
            Check(say, "4 m/s at once is a shove", View.Shoves > had[2] && View.Turns == had[0] && View.Looks == had[1] && View.Places == had[3], Counts(had));
            Still(body);
            yield return Steps.Seconds(1);

            had = Now();
            body.position += Vector3.up;
            yield return Steps.Seconds(0.6f);
            body.position -= Vector3.up;
            yield return Steps.Seconds(1);
            Check(say, "a metre at once is being put elsewhere", View.Places > had[3] && View.Looks == had[1] && View.Shoves == had[2], Counts(had));
            Still(body);

            yield return Steps.Seconds(1);

            had = Now();
            coop.StartCoroutine(Tilt(0.15f));
            yield return Steps.Seconds(1);
            Check(say, "the camera alone is told apart", View.Looks > had[1] && View.Turns == had[0] && View.Shoves == had[2] && View.Places == had[3] && View.Fars == had[4], Counts(had));

            // As in the shop: there the game sets the player level by itself. The player looks 40 degrees up before that, so that there is something to turn.
            body.rotation = Quaternion.AngleAxis(-40, body.rotation * Vector3.right) * Quaternion.Euler(0, body.rotation.eulerAngles.y, 0); yield return Steps.Seconds(1);
            had = Now(); start = body.rotation; var windows = View.Windows;
            Main.EventSystem.Post(TriggerGameStateChangeEvent.GetEvent(GameSession.GameState.NIS, false, GameSession.GameState.None));
            for (var until = Time.realtimeSinceStartup + 2; Time.realtimeSinceStartup < until; ) yield return null;
            var shop = GameSession.CurrentGameState; Main.EventSystem.Post(TriggerGameStateChangeEvent.GetEvent(GameSession.GameState.Gameplay, false, GameSession.GameState.None));
            yield return Steps.Seconds(1);
            Check(say, "what the game does at its shop is no jump, and is told on its own", shop == GameSession.GameState.NIS && View.Windows == windows + 1 && View.Turns == had[0] && View.Places == had[3], "The state was " + shop + ", turned by " + Quaternion.Angle(start, body.rotation).ToString("F0") + " degrees. " + Counts(had));

            var history = View.History();
            Check(say, "the report's history shows all of it, the camera too", history.Split('\n').Count(l => l.Contains(" JUMP")) >= 4 && history.Split('\n').Any(l => l.Contains(" JUMP") && l.Contains("camera 12.")), history.Length + " characters\r\n" + history);
            say("VIEW RESULT " + (mBad == 0 ? "PASS" : "FAIL") + ": " + mGood + " good, " + mBad + " not. " + View.Overview());
        }
    }
}
