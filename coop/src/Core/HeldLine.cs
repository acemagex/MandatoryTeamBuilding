// The line of a grapple with a player on its end, as the held player's own PC reckons it: that one does the pulling (Catching.cs). It does what the game's
// does with a part: it reels in while the holder has the key for it down, and keeps its length otherwise. No game code here.
using System;

namespace ShipCoop
{
    public sealed class HeldLine
    {
        public float Length { get; private set; }   // metres: how far they can go while it isn't reeled in. 0: just caught
        bool mComes;                                // it was reeled in, and they still come

        // Whether the holder's line comes in. always: the grapple reels in by itself, and the key stops that. The game has both kinds, but gives players only the other one.
        public static bool Reels(bool always, bool key) => always != key;

        // What it does to the held player in one physics step, in m/s2 toward the holder. far: metres to the holder. toward: how fast the held player goes to them.
        // away: how fast the holder goes, in the same direction. Below 0 it slows them down: when the reeling stops, until they come no nearer, and on the way back from its end, so that
        // they don't bounce. It never sends anybody away.
        public float Pull(float far, float toward, float away, bool reels, float step)
        {
            float slack = Dials.Grapple.Slack, eager = Dials.Grapple.Eager, fastest = Dials.Grapple.Fastest;
            if (Length <= 0) Length = Math.Max(slack, far);
            if (reels)
            {
                mComes = true; Length = Math.Max(slack, Math.Min(Length, far));
                return far <= slack ? 0 : Most(Math.Min(fastest, (far - slack) * eager) - toward, step);
            }
            var still = Math.Max(0, away);
            if (mComes && toward > still + 0.05f) { Length = Math.Max(slack, Math.Min(Length, far)); return -Most(toward - still, step); }
            mComes = false;
            if (far <= Length) return 0;
            var missing = Math.Min(fastest, (far - Length) * eager + away) - toward;
            return missing >= 0 ? Most(missing, step) : -Most(Math.Min(-missing, toward), step);
        }

        static float Most(float missing, float step) => missing <= 0 ? 0 : Math.Min(missing / step, Dials.Grapple.Pull);
    }
}
