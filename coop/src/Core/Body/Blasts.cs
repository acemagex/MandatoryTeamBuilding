// The blasts of the last few frames, for the body of whoever dies from one: the game lets them die a few frames later, and only then is there something to throw. No game code in here.
using System.Collections.Generic;

namespace ShipCoop
{
    public sealed class Blasts
    {
        public const int Frames = 8;           // for so many after it, a blast still throws whoever dies. Later they have long flown off, or hit something
        public const float OfCharge = 100;     // the game's own push on a player: 500 from a demolition charge, and at most 15 from all others
        public const float OfReactor = 100;    // the health that its blast takes. No other takes as much, and a joining PC isn't told what blew up

        public struct One
        {
            public P3 At; public float Speed, Reach; public int Frame; public bool Reactor;   // Speed: right beside it, in m/s. At its reach it throws nothing any more

            public float Much(float far) => far >= Reach ? 0 : Speed * (1 - far / Reach);
        }

        readonly List<One> mAll = new List<One>();

        public void Add(One blast) { mAll.RemoveAll(b => blast.Frame - b.Frame > Frames); mAll.Add(blast); }

        // Whether a reactor has just blown up so near.
        public bool Reactor(P3 place, float within, int frame) { foreach (var blast in mAll) if (blast.Reactor && frame - blast.Frame <= Frames && (place - blast.At).Length <= within) return true; return false; }

        // Somebody dies in this frame, with their middle here, and flies so already. by: the one blast that throws them hardest, only as hard as they still lack, since the game has pushed the player too and nobody is thrown
        // twice. more: how much faster that makes their middle. False: nothing throws them.
        public bool Throws(P3 middle, P3 has, int frame, out One by, out P3 more)
        {
            by = new One(); more = new P3(); var most = 0f;
            foreach (var blast in mAll) { var much = frame - blast.Frame > Frames ? 0 : blast.Much((middle - blast.At).Length); if (much > most) { most = much; by = blast; } }
            if (most <= 0) return false;
            var away = middle - by.At; away = away.Length < 0.01f ? P3.Up : away.Unit;
            var flies = P3.Dot(has, away); var lacks = most - (flies > 0 ? flies : 0); if (lacks <= 0) return false;
            by.Speed *= lacks / most; more = away * lacks; return true;
        }
    }
}
