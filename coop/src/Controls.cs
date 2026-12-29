// The game's controls are off while the player types or has the F8 menu open. The game only knows off and on, so the last one to let go turns them on again.
using System;
using System.Collections.Generic;
using BBI.Unity.Game;

namespace ShipCoop
{
    static class Controls
    {
        static readonly HashSet<string> sOff = new HashSet<string>();
        public static bool AreOff { get { return sOff.Count > 0; } }   // for tests
        public static bool Held => AreOff || GameHolds;                // by us or by the game, as in a scene: a key that is pressed now isn't meant for the ship. Whoever reads the keys themselves has to ask

        public static void Off(string who, bool off)
        {
            if (!(off ? sOff.Add(who) : sOff.Remove(who)) || sOff.Count != (off ? 1 : 0)) return;
            try { if (off || !GameHolds) Post(off); } catch (Exception e) { Coop.Instance.Log.LogWarning("Couldn't " + (off ? "stop" : "restart") + " the game's controls: " + e.Message); }
        }

        // The game counts for itself who needs them off, as in a scene, and turns them on when that is over. Ours aren't in its count, so letting go here would turn them on in the middle of it.
        static bool GameHolds { get { var game = ActionBlockerService.Instance; return game != null && game.IsBlockingAnyAndAllActions(); } }

        // In every frame while the player types: the game turns them on by itself now and then, as when the view in the Hab has reached its place.
        public static void Keep() { if (sOff.Count > 0) Post(true); }

        static void Post(bool off) { Main.EventSystem.Post(ActionBlockerAnyAndAllInputEvent.GetEvent(off)); }
    }
}
