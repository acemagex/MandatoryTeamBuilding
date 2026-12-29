// Whom a tool takes that points at several players, and at which of their spots it points.
// Whom: the nearest one, by the first of their spots that is in the aim and in plain sight, from the head down.
// Which spot: the one closest to the middle of the aim, as it looks from the eyes. It is only for showing, and changes nothing about whom.
namespace ShipCoop
{
    public struct AimPick
    {
        public const float Closest = 0.5f, Wider = 0.01f;   // metres ahead, and metres of width for each metre ahead

        readonly float mWide;
        float mNearest, mLimit, mAside;
        int mAt;   // whose spots come now

        public int Who { get; private set; }    // -1: nobody
        public int Spot { get; private set; }

        public AimPick(float reach, float wide) { mWide = wide; mNearest = mLimit = reach; mAside = 0; mAt = -1; Who = -1; Spot = -1; }

        // For each spot of one player, then of the next. ahead: how far along the aim, aside: how far beside it, in metres.
        // True when it matters whether something is in the way of it: only then is it worth a look.
        public bool Wants(int who, float ahead, float aside)
        {
            if (who != mAt) { mAt = who; mLimit = mNearest; }
            if (ahead < Closest || ahead > mLimit || aside > mWide + ahead * Wider) return false;
            return Who != who || aside / ahead < mAside;
        }

        // Nothing is in the way of that spot.
        public void Take(int who, int spot, float ahead, float aside)
        {
            if (Who != who) { Who = who; mNearest = ahead; }
            Spot = spot; mAside = aside / ahead;
        }
    }
}
