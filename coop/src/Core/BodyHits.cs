// How often a dead body that hits a player counts. Each of its limbs is a rigid body of its own, and the game takes a full hit for each one that touches the player: 88 health at 16 m/s, where a wall takes
// 34. So after a limb that hurt, the others of the same piece don't count for a moment. No game code.
using System.Collections.Generic;

namespace ShipCoop
{
    public sealed class BodyHits
    {
        public const double Once = 0.5;   // seconds

        struct One { public object Piece; public double At; }
        readonly List<One> mAll = new List<One>();

        // Whether a touch of this piece belongs to a hit that has counted already.
        public bool Again(object piece, double now)
        {
            mAll.RemoveAll(one => now - one.At > Once || now < one.At);   // also after the clock went back
            return mAll.Exists(one => ReferenceEquals(one.Piece, piece));
        }

        // The game took health for it. A touch that is too slow or too light for that doesn't keep the hard one after it from counting.
        public void Hurt(object piece, double now)
        {
            if (!mAll.Exists(one => ReferenceEquals(one.Piece, piece))) mAll.Add(new One { Piece = piece, At = now });
        }
    }
}
