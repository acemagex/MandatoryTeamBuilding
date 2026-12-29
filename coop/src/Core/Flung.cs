// No game code here, and no clock. docs/design/netcode/n4-owners.md has the reasons.
//
// Players who are pulled and thrown by other players. Each one's own PC moves them, so the others see it a moment later.
using System;

namespace ShipCoop
{
    // On the PC of the player who throws: the other one flies off at once, and not when the news of it comes back. One for each player that is shown.
    public sealed class Flung
    {
        public const double Lead = 0.15;                   // seconds: a rope pulls towards where a player is by now, if that isn't longer than this after what is shown
        public const double Most = 1.5, Patience = 1, Back = 0.3;   // metres ahead of where they are shown, at most; seconds until it is clear that they didn't fly; seconds that it takes to fade, at least

        Vec mWay, mLeft; double mLeftAt = double.MinValue;   // mLeft: what was still there of the throw before
        double mSpeed, mAt, mOver, mFar, mFor; byte mName; bool mOn, mSeen;

        // The next number after the last throw of ours that this player's position names, or after our own last one: somebody who joins
        // again begins to count at 1, while the others still have the numbers from before.
        public static int Next(int by, int number, byte took) { return took >> 6 == by && number == 0 ? (took & 63) + 1 : number + 1; }

        // Which throw it was, in the byte that a player's position names it with (Posed.Took): two bits for who, six that count up. 0: none yet.
        public static byte Name(int by, int number) { return (byte)(by << 6 | (number - 1) % 63 + 1); }

        public void Throw(byte name, Vec way, double speed, double now)
        {
            mLeft = Off(mName, now); mLeftAt = now;        // thrown again before that has faded: they don't jump back
            mOn = speed > 0.01; mSeen = false;
            mName = name; mWay = way; mSpeed = speed; mAt = now;
        }

        // How far from where they are shown they have to be drawn. took: the last throw in the position that is shown right now.
        public Vec Off(byte took, double now)
        {
            var left = mLeft.Times(Math.Max(0, Math.Min(1, 1 - (now - mLeftAt) / Back)));
            if (!mOn) return left;
            var far = Math.Min(Most, mSpeed * Math.Max(0, now - mAt));
            if (!mSeen && (Includes(took) || now - mAt > Patience))
            {
                mSeen = true; mOver = now; mFar = far;
                mFor = Math.Max(Back, 1.5 * far / mSpeed);  // they never seem to fly backwards: two thirds of their speed at most goes into it
            }
            if (mSeen) far = mFar * (1 - (now - mOver) / mFor);
            if (mSeen && far <= 0) { mOn = false; return left; }
            var ahead = left.Add(mWay.Times(far));
            return ahead.AtMost(Most);
        }

        bool Includes(byte took) { return took >> 6 == mName >> 6 && (took & 63) != 0 && ((took & 63) - (mName & 63) + 63) % 63 < 32; }

        // Where another player is by now, for a rope that pulls towards them. Not for drawing.
        public static Vec Ahead(Vec shown, Vec speed, double behind) { return shown.Add(speed.Times(Math.Max(0, Math.Min(Lead, behind)))); }
    }
}
