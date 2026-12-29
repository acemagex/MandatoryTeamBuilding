// "Level me": hold both roll buttons (Q and E) to turn level with the spawn platform, keeping the heading.
// Only starts when you are standing still: the same two buttons are the brake.
// Works in any ship, shared or not. Reads the game's own roll actions, so changed key bindings and gamepads work.
using System;
using BBI;
using BBI.Unity.Game;
using InControl;
using UnityEngine;

namespace ShipCoop
{
    public static class LevelMe
    {
        const float ShowAfter = 0.2f;
        const float Still = 0.15f;             // metres per second
        const float HintAfter = 1.5f;          // still holding this long after braking to a stop: explain
        const float CloseEnough = 0.2f;        // degrees
        const float SameAsWorld = 45;          // the platform is level with the world, though you spawn looking about 14 degrees down at it
        const float LookStops = 3, LookFades = 6;   // how much mouse movement stops it, and how fast small movements are forgotten

        public enum Step { Idle, Holding, Turning }

        public static Journal Log;
        public static Action<string> Tell;     // shows the player a message
        public static float HoldSeconds = 2;   // 0 turns it off

        public static Step Now { get; private set; }
        public static float Progress { get { return HoldSeconds <= 0 ? 0 : Mathf.Clamp01(mHeld / HoldSeconds); } }
        public static float SecondsLeft { get { return Mathf.Max(0, HoldSeconds - mHeld); } }
        public static bool Showing { get { return Now == Step.Turning || (Now == Step.Holding && mHeld > ShowAfter) || Hinting || Time.realtimeSinceStartup < mDoneUntil; } }
        static bool Hinting { get { return Now == Step.Idle && mStopped > HintAfter; } }
        public static int Finished { get; private set; }   // for tests
        public static Vector3 Up { get; private set; }

        static class Its   // filled in by Patch, so a problem here only turns this feature off
        {
            public static readonly Private<OrientationController, Rigidbody> Body = new Private<OrientationController, Rigidbody>("mRigidbodyReference");
            public static readonly Private<OrientationController, GrabController> Hands = new Private<OrientationController, GrabController>("mGrabController");
            public static readonly Private<OrientationController, Vector3> SpinX = new Private<OrientationController, Vector3>("mAxisVelocityX");
            public static readonly Private<OrientationController, Vector3> SpinY = new Private<OrientationController, Vector3>("mAxisVelocityY");
            public static readonly Private<OrientationController, Vector3> SpinZ = new Private<OrientationController, Vector3>("mAxisVelocityZ");
            public static readonly Private<OrientationController, Vector3> Drag = new Private<OrientationController, Vector3>("m_AxisDrag");
            public static readonly Private<OrientationController, Vector3> CurrentDrag = new Private<OrientationController, Vector3>("mCurrentAxisDrag");
            public static readonly Private<OrientationController, bool> Rebooting = new Private<OrientationController, bool>("mRebootShutdown");
            public static readonly Private<Player, Quaternion> Spawned = new Private<Player, Quaternion>("mSpawnedRotation");
        }

        public static bool Able;               // the feature is on
        public static Action<Exception> Broke = e => { };

        static OrientationController mPlayer;
        static bool mNeedsRelease, mWasMoving;
        static float mHeld, mStopped, mDoneUntil, mSpeed, mLooked, mStartAngle;
        static Quaternion mAim, mTarget;

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            patches.Add(typeof(OrientationController), "HandleAxisRotation", after: "AfterTurning");
        }

        // Runs each frame right after the game has turned the player. The last turn asked for in a frame wins.
        static void AfterTurning(OrientationController __instance)
        {
            if (!Able) return;
            try { Run(__instance); } catch (Exception e) { Broke(e); }
        }

        // Also what its box shows, or a hint stays on the screen.
        public static void LetGo() { Able = false; Stop(); mStopped = mDoneUntil = 0; mNeedsRelease = mWasMoving = false; }

        static void Stop() { Now = Step.Idle; mHeld = 0; }

        static bool Pressed(GameplayActions.GameplayActionSet action) { return LynxControls.Instance.GetInputIsPressed(action); }

        static void Run(OrientationController player)
        {
            if (player != mPlayer) Meet(player);
            if (LynxControls.Instance == null || HoldSeconds <= 0) { Stop(); return; }
            if (!Pressed(GameplayActions.GameplayActionSet.RollBodyLeft) || !Pressed(GameplayActions.GameplayActionSet.RollBodyRight))
            {
                Stop();
                mNeedsRelease = mWasMoving = false;
                mStopped = 0;
                return;
            }
            var dead = Its.CurrentDrag.Of(player) == Vector3.zero && Its.Drag.Of(player) != Vector3.zero;   // the game does this until you respawn
            var still = Its.Body.Of(player).velocity.sqrMagnitude < Still * Still;
            if (mWasMoving) mStopped = still && !dead ? mStopped + Time.deltaTime : 0;
            if (mNeedsRelease || dead || Its.Rebooting.Of(player) || GameSession.CurrentGameState != GameSession.GameState.Gameplay) { Stop(); return; }

            var body = Its.Body.Of(player);
            if (Now != Step.Turning)
            {
                if (!still) { Stop(); mNeedsRelease = mWasMoving = true; return; }   // this press is a brake
                Now = Step.Holding;
                mHeld += Time.deltaTime;
                if (mHeld < HoldSeconds) return;
                if (HoldingOn(player)) { Give("Let go of what you're holding, then level again"); return; }
                Begin(body);
            }
            if (HoldingOn(player)) { Give(null); return; }
            if (Looked()) { Give(null); return; }
            Turn(player, body);
        }

        static void Give(string why)
        {
            Stop();
            mNeedsRelease = true;
            if (why != null && Tell != null) Tell(why);
        }

        static void Meet(OrientationController player)
        {
            mPlayer = player;
            Stop();
            var spawned = player.GetComponentInParent<Player>() ?? player.GetComponentInChildren<Player>();
            var up = spawned == null ? Vector3.up : Its.Spawned.Of(spawned) * Vector3.up;
            var tilt = Vector3.Angle(up, Vector3.up);
            Up = tilt < SameAsWorld ? Vector3.up : up;
            Log.LogInfo("Level me: the spawn point is tilted " + tilt.ToString("F1") + " degrees" + (spawned == null ? " (not found)" : "") + ", using " + (Up == Vector3.up ? "the world's up" : "the spawn's up"));
        }

        static bool HoldingOn(OrientationController player)
        {
            var hands = Its.Hands.Of(player);
            return hands != null && (hands.IsGrabbing || (hands.LeftHand != null && hands.LeftHand.ConstraintsEnabled) || (hands.RightHand != null && hands.RightHand.ConstraintsEnabled));
        }

        static void Begin(Rigidbody body)
        {
            Now = Step.Turning;
            mAim = body.rotation;
            mSpeed = mLooked = 0;
            var forward = Vector3.ProjectOnPlane(mAim * Vector3.forward, Up);
            // Looking almost straight up or down there is no heading, so use where the top or bottom of the view points.
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.ProjectOnPlane(mAim * (Vector3.Dot(mAim * Vector3.forward, Up) < 0 ? Vector3.up : Vector3.down), Up);
            mTarget = Quaternion.LookRotation(forward, Up);
            mStartAngle = Quaternion.Angle(mAim, mTarget);
        }

        // Turning the view on purpose takes over. A nudge of the mouse doesn't.
        static bool Looked()
        {
            var look = LynxControls.Instance.GetTwoAxisInputControlVector(GameplayActions.GameplayActionSet.RotateBodyComposite).magnitude;
            var last = LynxControls.Instance.LastInputType;
            if (last != BindingSourceType.KeyBindingSource && last != BindingSourceType.MouseBindingSource) return look > 0.5f;   // a stick
            mLooked = Mathf.Max(0, mLooked + look - LookFades * Time.deltaTime);
            return mLooked > LookStops;
        }

        static void Turn(OrientationController player, Rigidbody body)
        {
            Its.SpinX.Set(player, Vector3.zero);
            Its.SpinY.Set(player, Vector3.zero);
            Its.SpinZ.Set(player, Vector3.zero);
            body.angularVelocity = Vector3.zero;
            if (Quaternion.Angle(body.rotation, mAim) > 20) mAim = body.rotation;   // something knocked us
            var left = Quaternion.Angle(mAim, mTarget);
            mSpeed = Mathf.Min(mSpeed + Dials.Level.SpeedUp * Time.deltaTime, Mathf.Clamp(left * Dials.Level.Ease, Dials.Level.Slowest, Dials.Level.Speed));
            mAim = Quaternion.RotateTowards(mAim, mTarget, mSpeed * Time.deltaTime);
            body.MoveRotation(mAim);
            if (left > CloseEnough) return;
            body.MoveRotation(mTarget);
            Stop();
            mNeedsRelease = true;
            mDoneUntil = Time.realtimeSinceStartup + 1.5f;
            Finished++;
            Log.LogInfo("Level me: turned " + mStartAngle.ToString("F0") + " degrees");
        }

        // The keys to hold, and a bar that fills. above: where the box of a grapple ends.
        static readonly KeyPicture[] sKeys = new KeyPicture[2];
        public static void Show(float above)
        {
            if (!Showing) return;
            var low = HudSpace.Bottom(Mathf.Max(152, above), Hud.PromptHigh);
            if (Now == Step.Idle && Hinting) { Hud.Prompt(low, null, "Stopped. Let go, then hold again to level", -1); return; }
            if (Now == Step.Idle) { Hud.Prompt(low, null, "Level", 1); return; }
            sKeys[0] = KeyPictures.Of(GameplayActions.GameplayActionSet.RollBodyLeft, "Q"); sKeys[1] = KeyPictures.Of(GameplayActions.GameplayActionSet.RollBodyRight, "E");
            Hud.Prompt(low, sKeys, Now == Step.Turning ? "Keep holding" : "Hold to level", Now == Step.Holding ? Progress : 1);
        }
    }

    sealed class LevelMeFeature : Feature
    {
        readonly Coop mCoop;
        public LevelMeFeature(Coop coop) { mCoop = coop; LevelMe.Broke = Broke; }
        public override FeatureId Is => FeatureId.LevelMe;
        public override When Runs => When.Always;
        public override bool Wanted => LevelMe.HoldSeconds > 0;
        public override string WithoutPatches => "Level me is off";
        public override void Patch(PatchSet patches) { LevelMe.Patch(patches.Of(typeof(LevelMe))); }
        public override void Begin(int visit) { LevelMe.Able = true; }
        public override void Boxes() { LevelMe.Show(mCoop.Catch != null && mCoop.Catch.Showing ? mCoop.Catch.Top + 10 : 0); }
        public override void End() { LevelMe.LetGo(); }
    }
}
