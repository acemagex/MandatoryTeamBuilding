// How the reticle behaves on another player: it turns red, goes onto them, stays on them however they move, and lets go softly. RedAim.cs asks the tool and paints it. No game code here.
using System;

namespace ShipCoop
{
    public sealed class Latch
    {
        const float Takes = 0.08f;   // seconds until it is all red, and until two thirds of the way to the spot are done
        const float Fades = 0.2f;    // seconds until the wedges around it are gone again

        public int On { get; private set; } = -1;      // the player it is on, or -1
        public int Spot { get; private set; } = -1;    // the place on them that it goes to, or -1 when it stays where the game has it
        public float Red { get; private set; }         // 0 to 1. Nothing at once when it lets go: from there the game's own reticle fades back by itself
        public float Shape { get; private set; }       // 0 to 1, for the wedges. Those are ours, so they fade here
        public bool Moves => On >= 0 && Spot >= 0;

        float mGone;                                   // seconds since the tool was last on them
        bool mNew, mStood; float mX, mY, mAtX, mAtY;   // mX, mY: how far it still is from the spot. mAt: where it stood last, when mStood

        // In every frame. who: whom the tool is on, or -1. spot: which place on them, or -1. sticks: for so many seconds it stays when the tool is on nobody any more.
        public void Step(int who, int spot, float sticks, float seconds)
        {
            if (who >= 0)
            {
                if (who != On || spot != Spot) mNew = true;
                On = who; Spot = spot; mGone = 0; Red = Math.Min(1, Red + seconds / Takes);
            }
            else if (On >= 0 && (mGone += seconds) > sticks) Drop();
            if (!Moves) mStood = false;
            Shape = On >= 0 ? Math.Min(1, Shape + seconds / Takes) : Math.Max(0, Shape - seconds / Fades);
        }

        // Where it stands in this frame, while it Moves. x, y: the spot, and then the place for the reticle. nowX, nowY: where the game has it.
        // What gets smaller is the way that is left, and not the distance to a place that moves on meanwhile: so it doesn't trail behind somebody who drifts past.
        public void Follow(ref float x, ref float y, float nowX, float nowY, float seconds)
        {
            if (mNew) { mX = (mStood ? mAtX : nowX) - x; mY = (mStood ? mAtY : nowY) - y; mNew = false; }
            var left = (float)Math.Exp(-seconds / Takes); mX *= left; mY *= left;
            mAtX = x += mX; mAtY = y += mY; mStood = true;
        }

        void Drop() { On = Spot = -1; Red = 0; mStood = false; }

        // Another tool is in hand, or none: nothing of it is left.
        public void Forget() { Drop(); Shape = 0; }
    }
}
