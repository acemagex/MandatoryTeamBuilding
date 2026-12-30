// This player's own body: whether it is shown, whose colours it has, and what it does. How it is shown: OwnBody.cs.
using System;
using BBI.Unity.Game;
using BepInEx.Configuration;

namespace ShipCoop
{
    public sealed partial class Coop
    {
        public OwnBody Own;
        public ConfigEntry<bool> OwnBodyOn;
        public Bodies Dead;
        public Wounds Wounds;
        public Burns Burns;
        public ConfigEntry<Gore> GoreLevel;
        int mWears;   // whose colours: they stay while a ship lasts, also when the connection doesn't

        // In every frame, also when playing alone, and after everything that can end the session. Without this call the game's own body is back.
        public int MyNumber => mWears;   // this player's, also when their own body is switched off
        public bool Numbered => Connected || (Session != null && Session.IsHost);   // the session's number for this player counts. A host has theirs before anybody comes

        void ShowMyself()
        {
            try
            {
                if (Numbered) mWears = Session.Me; else if (!InShipNow) mWears = 0;
                // Loaded in the menu or behind the loading screen, as it can stall a slow disk.
                var ready = OwnBodyOn.Value && (Game.AtMainMenu || Game.Loading || ShipReady) && Suits.Ready(mWears);
                Dead.Update(InShipNow); Wounds.Update(InShipNow);
                if (!ready || !InShipNow) { Own.Update(false, mWears, new OwnDoing()); return; }
                var state = GameSession.CurrentGameState;
                // The same that SendPose tells the others, or they would see these hips somewhere else.
                var catching = Catch != null && Catch.Victim >= 0 && mAvatars[Catch.Victim] != null;
                Own.Update(true, mWears, new OwnDoing
                {
                    Show = !Dead.Watching && (state == GameSession.GameState.Gameplay || state == GameSession.GameState.Paused || state == GameSession.GameState.NIS), Away = Dead.Watching,
                    Push = Doing.Push(), Tool = Doing.Tool(), Beam = OwnCutter.Stinger(out _), Rope = catching ? Rope.Hooked : OwnRopes.Grapple(out _), Walls = Walls()
                });
            }
            catch (Exception e) { Own.Broken(e); }
        }
    }
}
