// The player's own body, seen when they look down: our suit in their colours in place of the game's grey one. The game's arms and tools stay.
// It moves by the same rules as everyone else's, so the others see these legs where the player sees them. Any trouble, and the game's body is back.
using System;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    // What the player does in this frame: the same that is sent to the others. Show: they are alive and look through their own eyes. Without it the game's own
    // body is back at once, but ours is kept for when they do again. Away: they look out of their dead body, which is somewhere else by now, so nothing is to be seen here at all.
    public struct OwnDoing { public bool Show, Away; public Push Push; public Tool Tool; public Beam Beam; public Rope Rope; public int Walls; }

    // Late in the frame, so that whatever moves the camera is done with it.
    [DefaultExecutionOrder(10000)]
    public sealed class LateInFrame : MonoBehaviour
    {
        public Action Then;
        void LateUpdate() { if (Then != null) Then(); }
    }

    public sealed class OwnBody
    {
        const float Beside = 1.5f;     // metres between camera and player: further than this the picture isn't from their eyes

        readonly BodyKit mKit; readonly ClipStore mClips; readonly Journal mLog; readonly Func<int, Func<Material, Material>> mPaint;
        readonly BodySenses mSenses = new BodySenses();
        PlayerBody mBody; int mPlayer; LateInFrame mLate;
        GrabController mGame; Renderer[] mOff, mArms; float mNextLook;   // mArms: the rest of the game's figure, while that is away
        OwnDoing mDoing; bool mBroken; int mAsked;

        // paint: as for the others, from a player's own colours.
        public OwnBody(BodyKit kit, ClipStore clips, Func<int, Func<Material, Material>> paint, Journal log) { mKit = kit; mClips = clips; mPaint = paint; mLog = log; }

        // Null while the game's own body is shown.
        public PlayerBody Body => mBody;
        public int Player => mPlayer;

        // In every frame, or the game's body comes back. wanted: the player's setting is on, and they are in a ship.
        public void Update(bool wanted, int player, OwnDoing doing)
        {
            mDoing = doing; mAsked = Time.frameCount;
            if (!wanted || !mKit.Ready || mBroken) { if (mBody != null) End(); if (!wanted) mBroken = false; return; }   // the next ship gets another try
            if (mBody != null && (mBody.Root == null || mPlayer != player || mGame == null)) End();
            if (mBody != null || Time.time < mNextLook) return;
            mNextLook = Time.time + 0.5f;
            try { Begin(player); } catch (Exception e) { Broken(e); }
        }

        void Begin(int player)
        {
            mGame = UnityEngine.Object.FindObjectOfType<GrabController>(); if (mGame == null) return;
            // Not switched off as such: the game does that itself now and then, and must find them as it left them.
            var off = mGame.GetComponentsInChildren<Renderer>(true).Where(r => r.name == "geo_suit" || r.name.IndexOf("ThrusterPack", StringComparison.Ordinal) >= 0).ToArray();
            if (!off.Any(r => r.name == "geo_suit")) throw new InvalidOperationException("the game's own body wasn't found, so it can't be taken away");
            mPlayer = player; mBody = new PlayerBody(mKit, mKit.Look, mClips, player, null, mPaint(player), true);
            mBody.Root.SetActive(false);
            mOff = off;
            var o = new GameObject("ShipCoop own body late") { hideFlags = HideFlags.HideAndDontSave }; mLate = o.AddComponent<LateInFrame>(); mLate.Then = Late;
        }

        // They died: the figure as it stands, for whoever makes a limp body of it. A new one for the next life takes its place here at once, or the game's body would show up for a frame.
        // Null when there is none, or when it isn't what the player sees.
        public PlayerBody Give()
        {
            if (mBody == null || mBody.Root == null || !mBody.Root.activeSelf || !mBody.Motion.Known) return null;
            var next = new PlayerBody(mKit, mKit.Look, mClips, mPlayer, null, mPaint(mPlayer), true); next.Root.SetActive(false);
            var body = mBody; mBody = next; mDoing.Show = false; mDoing.Away = true; return body;   // or the new one would show for a frame, when they die after this frame's Update
        }

        void Leave(bool away)
        {
            if (away == (mArms != null)) return;
            if (away) mArms = mGame.GetComponentsInChildren<Renderer>(true).Where(r => !r.forceRenderingOff && !mOff.Contains(r)).ToArray();
            foreach (var r in mArms) if (r != null) r.forceRenderingOff = away;
            if (!away) mArms = null;
        }

        // A part in the player's hands. What the grapple has counts as its rope.
        bool Holds => (mGame.LeftHand != null && mGame.LeftHand.GrabbedRigidbody != null) || (mGame.RightHand != null && mGame.RightHand.GrabbedRigidbody != null);

        void Late()
        {
            var start = Timing.Start();
            try
            {
                if (mBody == null || mBody.Root == null || mGame == null) return;
                if (Time.frameCount != mAsked) { End(); return; }   // whoever asked for it is gone or in trouble
                var eyes = LynxCameraController.MainCameraTransform;
                var own = mDoing.Show && eyes != null && (eyes.position - mGame.transform.position).sqrMagnitude < Beside * Beside;
                foreach (var r in mOff) if (r != null) r.forceRenderingOff = own || mDoing.Away;
                Leave(mDoing.Away);
                if (mBody.Root.activeSelf != own) { mBody.Root.SetActive(own); mBody.Anew(); mSenses.Reset(); }
                if (!own) return;
                var now = new BodyInput
                {
                    Seconds = Time.deltaTime, Eyes = BodyMeshes.P(eyes.position), View = BodyMeshes.P(eyes.rotation), Exact = true,
                    Used = BodyInput.Uses(mDoing.Push), Busy = Holds || BodyInput.Aims(mDoing.Tool, mDoing.Beam, mDoing.Rope)
                };
                mSenses.Walls(ref now, mBody, mDoing.Walls);
                mBody.Step(now, mDoing.Push, mDoing.Tool, mDoing.Beam != Beam.None || mDoing.Rope != Rope.None);
            }
            catch (Exception e) { Broken(e); }
            finally { Timing.Stop("mod: posing your own body", start); }
        }

        // Off until the next ship.
        public void Broken(Exception e)
        {
            if (!mBroken) mLog.LogWarning("Couldn't show the own body, so the game's is back: " + e);
            mBroken = true;
            End();
        }

        // Puts everything back as the game has it.
        public void End()
        {
            if (mOff != null) foreach (var r in mOff) if (r != null) r.forceRenderingOff = false;
            Leave(false);
            if (mLate != null) { mLate.Then = null; UnityEngine.Object.Destroy(mLate.gameObject); }
            if (mBody != null) mBody.Destroy();
            mOff = null; mLate = null; mBody = null; mGame = null;
        }
    }
}
