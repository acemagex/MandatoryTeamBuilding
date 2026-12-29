// Loading a ship without the "press a key" screen leaves two things to put right afterwards: that key, and the
// player's setting. This does it, and not the steps of the load itself, as those end when this player leaves,
// when the host is lost or when something goes wrong, while the game goes on loading.
using System;
using System.Collections;
using BBI.Unity.Game;

namespace ShipCoop
{
    public sealed class Cover
    {
        readonly Coop mCoop;
        public Cover(Coop coop) { mCoop = coop; }

        Steps mUncover;
        bool mKeyPress;                  // the player's own setting
        public bool On { get { return mUncover != null; } }

        public void Begin()
        {
            if (mUncover == null) mKeyPress = SceneLoader.Instance.LoadScreenToggleEnabled;
            SceneLoader.Instance.LoadScreenToggleEnabled = false;
            mUncover = new Steps(AfterLoad());
        }

        IEnumerator AfterLoad()
        {
            yield return Steps.Seconds(1);   // it takes a moment to start
            while (Game.Loading) yield return null;
            yield return Game.Uncover(mCoop.Log);
        }

        // Every frame, also without a session.
        public void Run()
        {
            if (mUncover == null) return;
            try { if (mUncover.Run()) return; }
            catch (Exception e) { mCoop.Log.LogError("The loading screen may still be up: " + e); }
            mUncover = null;
            if (SceneLoader.Instance != null) SceneLoader.Instance.LoadScreenToggleEnabled = mKeyPress;
        }
    }
}
