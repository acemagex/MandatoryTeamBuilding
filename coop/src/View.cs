// For the log: when the view turns, or the player is moved, without the player asking for it, and what was going on just then.
//
// The game turns the player's body in one place, once a frame: OrientationController.HandleAxisRotation. What changes in there
// is what the mouse, the stick, the roll buttons or the recoil of a cut asked for. Any other turn of the body came from
// somewhere else: physics, or something that put the player in another place. The camera is compared with the body as well.
// At its shop and its message windows (GameState NIS) the game doesn't call that at all. There it puts the player in front of the thing and sets them level by itself, which is told on its own and is no jump.
// Nothing here changes the game.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BBI;
using BBI.Unity.Game;
using InControl;
using UnityEngine;

namespace ShipCoop
{
    // What may have done it. The mod's own code tells View when it does one of these.
    public enum Cause { Bump, Throw, Line, Tether, Blast, Hit, HeldSteered, HeldPlaced, NearPlaced, Recoil, LevelMe, Died, Respawned }

    public static class View
    {
        const float Window = 0.25f;                          // seconds: a jump is what adds up in this time
        const float Turn = 5, Shove = 2, Put = 0.5f, Shift = 0.3f;   // degrees, m/s, metres, metres of the camera against the body
        const float Far = 10, FarTimes = 2, Coasts = 0.5f;   // degrees more than this many times what the mouse was moved for, in this many seconds: a turn goes on a little after the mouse stops
        const float Lag = 0.3f, LagSpeed = 0.05f, LagTime = 0.06f;   // the camera runs up to two physics steps behind the body: this share of the turn, this many seconds of the speed, and what the body did this long before the quarter second
        const float Recent = 0.5f, Longest = 3;              // seconds: causes this long before a jump are told, and a jump that goes on is told after this long
        const int AtMost = 5;                                // lines in 30 seconds
        const float Kept = 10;                               // seconds, for a report

        struct Sample
        {
            public float Time, Frame, Asked, Looked, Mouse;  // Asked: all of the game's own turn. Looked: without the roll
            public Vector3 Own, Moved, Speed, Eyes;          // degrees not asked for; metres the speed doesn't explain; m/s; the camera, seen from the body
            public Quaternion Look;                          // the camera's turn, seen from the body
            public int Causes;
            public bool First;                               // nothing is known from just before it
            public bool Jump;                                // a jump was noticed here
        }

        // What added up in the last quarter of a second.
        struct Sum
        {
            public float Asked, Look, Expected, Own, Camera, Shift, Speed, Moved, Frame, Mouse, Fast;
            public float LateTurn, LateMove;                 // how far the camera may be off for running behind
            public bool Turned { get { return Own >= Turn; } }
            public bool Looked { get { return Camera >= View.Turn + LateTurn || Shift >= View.Shift + LateMove; } }
            public bool TooFar { get { return Expected >= 0 && Look >= Far + FarTimes * Expected; } }   // Expected is below 0 when it isn't known
            public bool Shoved { get { return Speed >= Shove; } }
            public bool Placed { get { return Moved >= Put; } }
            public bool Any { get { return Turned || Looked || TooFar || Shoved || Placed; } }
        }

        static class Its   // filled in by Patch, so a problem here only turns this part off
        {
            public static readonly Private<OrientationController, Rigidbody> Body = new Private<OrientationController, Rigidbody>("mRigidbodyReference");
            public static readonly Private<OrientationController, RigidbodyConstraints> Frozen = new Private<OrientationController, RigidbodyConstraints>("m_RigidbodyConstraints");
            public static readonly Private<OrientationController, bool> Recoils = new Private<OrientationController, bool>("mApplyCutRecoil");
            public static readonly Private<OrientationController, Vector3> Recoil = new Private<OrientationController, Vector3>("mCutRecoilVector");
        }

        static Action<string> mSay;
        static bool mOff = true;                             // until Patch is through, and after an error
        static int mWatched = -10;                           // the last frame in which it was wanted
        static int mSteps;

        public static void Patch(PatchSet patches)
        {
            mSay = text => patches.Log.LogInfo(text);
            patches.Needs(typeof(Its));
            // Around everything else that patches it, so that Level me's turn counts as asked for.
            patches.Add(typeof(OrientationController), "HandleAxisRotation", before: "Before", after: "After", outermost: true);
            patches.Add(typeof(OrientationController), "OnPlayerDeath", after: "Died");
            patches.Add(typeof(OrientationController), "OnRespawned", after: "Respawned");
            patches.Apply();
            mOff = false;
        }

        // Every frame while others are in the ship. Without it nothing is looked at.
        public static void Watch(bool playing)
        {
            if (playing && Time.timeScale > 0) mWatched = Time.frameCount;
            if (GameSession.CurrentGameState == GameSession.GameState.NIS) mWindow = Time.frameCount;
        }
        static bool On { get { return !mOff && Time.frameCount - mWatched <= 1; } }

        public static void FixedUpdate() { mSteps++; }

        // ---- What the mod, and what hits the player, tells

        struct Told { public float At, Strength; public UnityEngine.Object With; public int Who; }
        const float Never = -100;

        static readonly int sKinds = Enum.GetValues(typeof(Cause)).Length;
        const float Slice = 0.1f; const int Slices = 7;      // the strongest of each tenth of a second is kept, for a little longer than Recent
        static readonly Told[,] mLast = new Told[sKinds, Slices];
        static float mLeveled = Never;
        static readonly Told[] mIn = new Told[sKinds];       // the strongest from just before the jump going on now, or during it
        static int mNew;

        // Called often, so it only remembers.
        public static void Did(Cause cause, float strength, UnityEngine.Object with = null, int player = -1)
        {
            if (!On) return;
            var i = (int)cause;
            var told = new Told { At = Time.realtimeSinceStartup, Strength = strength, With = with, Who = player };
            var slice = (int)(told.At / Slice); var s = slice % Slices;
            if ((int)(mLast[i, s].At / Slice) != slice || strength >= mLast[i, s].Strength) mLast[i, s] = told;
            if (cause == Cause.LevelMe) mLeveled = told.At;
            if (mJump && (mIn[i].At == Never || strength > mIn[i].Strength)) mIn[i] = told;
            mNew |= 1 << i;
        }

        // The strongest of the last half second. A slice may hold one from just before that, when a weaker one came after it.
        static Told Latest(int cause, float now)
        {
            var most = new Told { At = Never };
            for (var s = 0; s < Slices; s++) { var told = mLast[cause, s]; if (told.At > 0 && now - told.At <= Recent + Slice && (most.At == Never || told.Strength > most.Strength)) most = told; }
            return most;
        }

        static string Text(Cause cause, float mass)
        {
            var told = mIn[(int)cause]; var much = told.Strength;
            var with = told.With == null ? "" : " (" + told.With.name.Replace("(Clone)", "") + ")";
            var who = told.Who < 0 || Coop.Instance == null ? "" : " " + Coop.Instance.NameOf(told.Who);
            switch (cause)
            {
                case Cause.Bump: return "bumped into" + who + ", " + much.ToString("F1") + " m/s in a step";
                case Cause.Throw: return "thrown or pushed by" + who + " at " + much.ToString("F1") + " m/s";
                case Cause.Line: return "pulled by the grapple of" + who;
                case Cause.Tether: return "pulled by a tether";
                case Cause.Blast: return "a shared explosion, force " + much.ToString("F0");
                case Cause.Hit: return "touched something" + with + ", " + (much / Mathf.Max(0.01f, mass)).ToString("F1") + " m/s";
                case Cause.HeldSteered: return "the mod steered the part in hand" + with + ", spin set to " + much.ToString("F0") + " degrees/s";
                case Cause.HeldPlaced: return "the mod put the part in hand" + with + " " + much.ToString("F1") + " m away";
                case Cause.NearPlaced: return "the mod put a part close by" + with + " " + much.ToString("F1") + " m away";
                case Cause.Recoil: return "recoil of this player's own cut";
                case Cause.LevelMe: return "level me";
                case Cause.Died: return "died";
                default: return "respawned";
            }
        }

        static string Names(int causes)
        {
            var names = new List<string>();
            for (var i = 0; i < sKinds; i++) if ((causes & 1 << i) != 0) names.Add(((Cause)i).ToString());
            return string.Join(", ", names.ToArray());
        }

        // ---- Every frame, around the game's own turning

        static OrientationController mPlayer;
        static bool mKnown, mDead;
        static Quaternion mBefore, mAfter;
        static Vector3 mWas, mSpeed;                         // where the body was, and how fast it went
        static RigidbodyConstraints mFrozen;
        static Vector3 mOwn, mMoved;
        static float mDegrees, mMouse;                       // how far the view goes for how much mouse, learned along the way
        static int mWindow = -1, mCalled;                    // the last frame at the game's shop or a message window, and the last one in which the game turned the player as they asked
        static float mTurnedAt;                              // when that was

        static readonly Sample[] mSamples = new Sample[4096];
        static int mNext, mCount;

        static void Before(OrientationController __instance)
        {
            if (!On) { mKnown = false; return; }
            try
            {
                var body = Its.Body.Of(__instance);
                if (body == null) { mKnown = false; return; }
                if (__instance != mPlayer) Meet(__instance, body);
                else if (body.constraints != mFrozen) { mFrozen = body.constraints; if (!mDead) mSay("View: the player's constraints are now " + mFrozen); }
                if (mKnown && mWindow > mCalled) Back(body);
                mBefore = body.rotation;
                mOwn = mKnown ? Degrees(mBefore * Quaternion.Inverse(mAfter)) : Vector3.zero;
                mMoved = mKnown ? body.position - mWas - (mSpeed + body.velocity) * (0.5f * mSteps * Time.fixedDeltaTime) : Vector3.zero;
                mWas = body.position; mSpeed = body.velocity; mSteps = 0;
                if (Its.Recoils.Of(__instance)) Did(Cause.Recoil, Its.Recoil.Of(__instance).magnitude);
            }
            catch (Exception e) { Break(e); }
        }

        static void After(OrientationController __instance)
        {
            if (!On) return;
            try
            {
                var body = Its.Body.Of(__instance); var eyes = LynxCameraController.MainCameraTransform;
                if (body == null || eyes == null) { mKnown = false; return; }
                mAfter = body.rotation;
                if (LevelMe.Now == LevelMe.Step.Turning) Did(Cause.LevelMe, 0);
                var back = Quaternion.Inverse(mBefore);
                var turned = Degrees(back * mAfter);         // as the player sees it: up and down, left and right, roll
                mSamples[mNext] = new Sample
                {
                    Time = Time.realtimeSinceStartup, Frame = Time.unscaledDeltaTime, Asked = turned.magnitude, Looked = new Vector2(turned.x, turned.y).magnitude, Own = mOwn, Moved = mMoved, Speed = mSpeed,
                    Look = back * eyes.rotation, Eyes = back * (eyes.position - mWas), Causes = mNew, First = !mKnown,
                    Mouse = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")).magnitude
                };
                var last = mNext;
                mNext = (mNext + 1) % mSamples.Length; mCount = Mathf.Min(mCount + 1, mSamples.Length);
                mNew = 0; mKnown = true; mCalled = Time.frameCount; mTurnedAt = Time.realtimeSinceStartup;
                if (mDead) { mJump = false; return; }        // the game spins the player then
                var going = mJump;
                Judge(body, mSamples[last]);
                if (mJump && !going) mSamples[last].Jump = true;
            }
            catch (Exception e) { Break(e); }
        }

        // Back from the shop or a message window. What the player's place and view are now is a new beginning.
        static void Back(Rigidbody body)
        {
            var turned = Degrees(body.rotation * Quaternion.Inverse(mAfter)).magnitude; var moved = (body.position - mWas).magnitude; var now = Time.realtimeSinceStartup; mKnown = false;
            if (mDead || (turned < Turn && moved < Put)) return;
            Windows++;
            if (MaySay(now)) mSay("View: back from " + (now - mTurnedAt).ToString("F1") + " s at the game's shop or a message window, where the game turned the player by " + turned.ToString("F1") + " degrees and moved them by " + moved.ToString("F2") + " m");
        }

        static void Died() { Did(Cause.Died, 0); mDead = true; }
        static void Respawned() { Did(Cause.Respawned, 0); mDead = false; }

        static void Break(Exception e) { mOff = true; mSay("View: no longer watched: " + e); }

        static void Meet(OrientationController player, Rigidbody body)
        {
            mPlayer = player; mKnown = mDead = mJump = false;
            mFrozen = body.constraints;
            mSay("View: physics " + (body.freezeRotation || (mFrozen & RigidbodyConstraints.FreezeRotation) == RigidbodyConstraints.FreezeRotation ? "can't turn" : "can turn") + " this player (constraints " + mFrozen + ", the game's own setting " + Its.Frozen.Of(player) +
                "), " + body.mass.ToString("F0") + " kg, " + body.interpolation + ", a physics step is " + (Time.fixedDeltaTime * 1000).ToString("F0") + " ms");
        }

        // As a vector: its length is the angle. Exact for small turns too, unlike Quaternion.Angle.
        static Vector3 Degrees(Quaternion turn)
        {
            var axis = new Vector3(turn.x, turn.y, turn.z);
            var sine = axis.magnitude;
            if (sine < 1e-9f) return Vector3.zero;
            return axis * ((turn.w < 0 ? -2 : 2) * Mathf.Atan2(sine, Mathf.Abs(turn.w)) * Mathf.Rad2Deg / sine);
        }

        // What added up over this long before the sample this many places back.
        static Sum Add(int back, float seconds)
        {
            var sum = new Sum { Expected = -1 };
            if (back >= mCount) return sum;
            var at = (mNext - 1 - back + 2 * mSamples.Length) % mSamples.Length;
            var end = mSamples[at]; var then = end;
            Vector3 own = Vector3.zero, moved = Vector3.zero;
            for (var i = back; i < mCount; i++, at = (at + mSamples.Length - 1) % mSamples.Length)
            {
                then = mSamples[at];
                if (end.Time - then.Time >= seconds) break;
                own += then.Own; moved += then.Moved; sum.Asked += then.Asked; sum.Look += then.Looked; sum.Mouse += then.Mouse;
                sum.Frame = Mathf.Max(sum.Frame, then.Frame); sum.Fast = Mathf.Max(sum.Fast, then.Speed.magnitude);
                if (then.First) break;
            }
            sum.Fast = Mathf.Max(sum.Fast, then.Speed.magnitude);
            sum.LateMove = LagSpeed * sum.Fast;
            at = (mNext - 1 - back + 2 * mSamples.Length) % mSamples.Length;
            for (var i = back; i < mCount; i++, at = (at + mSamples.Length - 1) % mSamples.Length)
            {
                var late = mSamples[at];
                if (end.Time - late.Time >= seconds + LagTime + 2 * sum.Frame) break;
                sum.LateTurn += Lag * late.Asked + 1.2f * late.Own.magnitude; sum.LateMove += 1.2f * late.Moved.magnitude;
                if (late.First) break;
            }
            sum.Own = own.magnitude; sum.Moved = moved.magnitude;
            sum.Camera = Degrees(end.Look * Quaternion.Inverse(then.Look)).magnitude;
            sum.Shift = (end.Eyes - then.Eyes).magnitude;
            sum.Speed = (end.Speed - then.Speed).magnitude;
            return sum;
        }

        // ---- A jump: told once it is over, with the most of everything

        static bool mJump;
        static float mBegan, mUntil;
        static Sum mMost;
        static bool mTurned, mLooked, mTooFar, mShoved, mPlaced;
        static string mHands;
        static int mSaid; static float mSaidFrom;

        // Since the last Overview, and all of them for tests.
        static int mTurns, mLooks, mFars, mShoves, mPlaces;
        static float mMostOwn, mMostSpeed;
        public static int Turns, Looks, Fars, Shoves, Places, Windows;
        public static string LastCauses = "";

        // How far the mouse should have turned the view. How far it goes for how much mouse is learned along the way. Not known with a gamepad or while leveling.
        static float Expected(Sample frame, float now)
        {
            var last = LynxControls.Instance == null ? BindingSourceType.None : LynxControls.Instance.LastInputType;
            if (last == BindingSourceType.DeviceBindingSource || last == BindingSourceType.UnknownDeviceBindingSource || now - mLeveled < Coasts) return -1;
            if (!mJump && !(frame.Mouse > 0.01f && frame.Looked < 0.001f)) { mDegrees = mDegrees * 0.999f + frame.Looked; mMouse = mMouse * 0.999f + frame.Mouse; }   // not in a menu
            return mMouse > 1 ? Add(0, Coasts).Mouse * mDegrees / mMouse : 0;
        }

        static void Judge(Rigidbody body, Sample frame)
        {
            var sum = Add(0, Window); var now = Time.realtimeSinceStartup;
            sum.Expected = Expected(frame, now);
            mMostOwn = Mathf.Max(mMostOwn, sum.Own); mMostSpeed = Mathf.Max(mMostSpeed, sum.Speed);
            if (sum.Any)
            {
                if (!mJump)
                {
                    mJump = true; mBegan = now; mMost = new Sum { Expected = -1 }; mTurned = mLooked = mTooFar = mShoved = mPlaced = false;
                    for (var i = 0; i < sKinds; i++) mIn[i] = Latest(i, now);
                    mHands = Sharing.Current == null ? "" : Sharing.Current.Hands();
                }
                mUntil = now;
                mTurned |= sum.Turned; mLooked |= sum.Looked; mTooFar |= sum.TooFar; mShoved |= sum.Shoved; mPlaced |= sum.Placed;
            }
            if (mJump)
            {
                mMost.Own = Mathf.Max(mMost.Own, sum.Own); mMost.Camera = Mathf.Max(mMost.Camera, sum.Camera); mMost.Shift = Mathf.Max(mMost.Shift, sum.Shift);
                mMost.Speed = Mathf.Max(mMost.Speed, sum.Speed); mMost.Moved = Mathf.Max(mMost.Moved, sum.Moved); mMost.Asked = Mathf.Max(mMost.Asked, sum.Asked);
                mMost.Frame = Mathf.Max(mMost.Frame, sum.Frame); mMost.Mouse = Mathf.Max(mMost.Mouse, sum.Mouse); mMost.Expected = Mathf.Max(mMost.Expected, sum.Expected);
            }
            if (mJump && (now - mUntil > Window || now - mBegan > Longest)) Tell(body, now);
        }

        static void Tell(Rigidbody body, float now)
        {
            mJump = false;
            // Coming back to life puts the player somewhere else, which is no jump.
            var respawned = mIn[(int)Cause.Respawned].At != Never;
            if (!respawned)
            {
                if (mTurned) { mTurns++; Turns++; }
                if (mLooked) { mLooks++; Looks++; }
                if (mTooFar) { mFars++; Fars++; }
                if (mShoved) { mShoves++; Shoves++; }
                if (mPlaced) { mPlaces++; Places++; }
            }
            var causes = new List<string>();
            for (var i = 0; i < sKinds; i++) if (mIn[i].At != Never) causes.Add(Text((Cause)i, body.mass) + " " + (mIn[i].At <= mBegan ? (mBegan - mIn[i].At).ToString("F2") + " s before" : "during it"));
            LastCauses = causes.Count == 0 ? "none known" : string.Join("; ", causes.ToArray());
            if (!MaySay(now)) return;
            var what = new List<string>();
            if (mTurned) what.Add("turned by itself");
            if (mLooked) what.Add("the camera moved on its own");
            if (mTooFar) what.Add("the game turned it further than the mouse was moved for");
            if (mShoved) what.Add("shoved");
            if (mPlaced) what.Add("put somewhere else");
            mSay("View: " + (respawned ? "a respawn, " : "") + string.Join(", ", what.ToArray()) + ", for " + (mUntil - mBegan).ToString("F2") + " s. Most in a quarter second: by itself " + mMost.Own.ToString("F1") + " degrees, asked for " + mMost.Asked.ToString("F1") +
                " (the mouse accounts for " + (mMost.Expected < 0 ? "an unknown part" : "about " + mMost.Expected.ToString("F1")) + "), camera against the body " + mMost.Camera.ToString("F1") + " degrees and " + mMost.Shift.ToString("F2") + " m, speed changed " + mMost.Speed.ToString("F1") + " m/s, moved " + mMost.Moved.ToString("F2") +
                " m more than the speed explains, slowest frame " + (mMost.Frame * 1000).ToString("F0") + " ms. Now " + body.velocity.magnitude.ToString("F1") + " m/s, spinning " + (body.angularVelocity.magnitude * Mathf.Rad2Deg).ToString("F0") + " degrees/s, " + Doing.Jets() +
                ". Causes: " + LastCauses + ". In hand: " + (string.IsNullOrEmpty(mHands) ? "nothing" : mHands));
        }

        static bool MaySay(float now)
        {
            if (now - mSaidFrom > 30) { mSaidFrom = now; mSaid = 0; }
            return mSaid++ < AtMost;
        }

        // ---- For the log and for a report

        public static string Overview()
        {
            var text = mOff ? "not watched" : mTurns + " turns by itself, " + mLooks + " of the camera alone, " + mFars + " too far for the mouse, " + mShoves + " shoves, " + mPlaces + " times put elsewhere; at most " + mMostOwn.ToString("F1") + " degrees by itself and " + mMostSpeed.ToString("F1") + " m/s in a quarter second";
            mTurns = mLooks = mFars = mShoves = mPlaces = 0; mMostOwn = mMostSpeed = 0;
            return text;
        }

        // The last ten seconds, a quarter of a second to a line. Calm ones are left out.
        public static string History()
        {
            if (mCount == 0) return "The view: not watched yet";
            var now = Time.realtimeSinceStartup;
            var text = new StringBuilder("The view in the last " + Kept.ToString("F0") + " seconds, a quarter of a second to a line (calm ones left out):");
            var lines = new List<string>(); var calm = 0;
            for (var back = 0; back < mCount; )
            {
                var at = (mNext - 1 - back + 2 * mSamples.Length) % mSamples.Length;
                var end = mSamples[at];
                if (now - end.Time > Kept) break;
                var sum = Add(back, Window); var causes = 0; var jump = false; var from = back;
                for (; back < mCount; back++, at = (at + mSamples.Length - 1) % mSamples.Length)
                {
                    if (end.Time - mSamples[at].Time >= Window) break;
                    causes |= mSamples[at].Causes; jump |= mSamples[at].Jump;
                }
                // The most in between, or a shake that is over within a line would look calm.
                // Compared with the sample just before the line, or with the first one after a gap.
                var then = mSamples[back < mCount ? at : (at + 1) % mSamples.Length];
                for (var i = from; i < back; i++) { var one = mSamples[(mNext - 1 - i + 2 * mSamples.Length) % mSamples.Length]; if (one.First) { then = one; break; } }
                for (var i = from; i < back; i++)
                {
                    var one = mSamples[(mNext - 1 - i + 2 * mSamples.Length) % mSamples.Length];
                    sum.Camera = Mathf.Max(sum.Camera, Degrees(one.Look * Quaternion.Inverse(then.Look)).magnitude);
                    sum.Shift = Mathf.Max(sum.Shift, (one.Eyes - then.Eyes).magnitude); sum.Speed = Mathf.Max(sum.Speed, (one.Speed - then.Speed).magnitude);
                    if (one.First) break;
                }
                if (!jump && sum.Own < 1 && sum.Camera < 2 && sum.Shift < 0.1f && sum.Speed < 0.5f && sum.Moved < 0.1f && sum.Asked < 20 && sum.Frame < 0.05f && causes == 0) { calm++; continue; }
                lines.Add("  -" + (now - end.Time).ToString("F2") + " s: by itself " + sum.Own.ToString("F1") + ", asked " + sum.Asked.ToString("F1") + " (mouse " + sum.Mouse.ToString("F1") + "), camera " + sum.Camera.ToString("F1") + " deg " + sum.Shift.ToString("F2") +
                    " m, speed +-" + sum.Speed.ToString("F1") + ", moved " + sum.Moved.ToString("F2") + " m, frame " + (sum.Frame * 1000).ToString("F0") + " ms" + (jump ? " JUMP" : "") + (causes == 0 ? "" : " [" + Names(causes) + "]"));
            }
            lines.Reverse();
            foreach (var line in lines) text.Append("\r\n").Append(line);
            return text.Append("\r\n  ").Append(calm).Append(" calm").ToString();
        }
    }
}
