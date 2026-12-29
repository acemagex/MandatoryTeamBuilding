// This player's own suit while a wound is open in it (docs\design\damage-and-death.md, "How the air is made to go"). What is left to breathe is what still shoots out, and both end in the same moment (the owner, 27 December 2026: "both
// breathing and gas discharge should be linked"). The suit's pips and the bar of its air, as the game shows them, go down with it. OwnWounds.cs takes both from the game and puts them back, and the jets of this player's own suit go by the
// same air (Gusts.cs). No game code here, so it can be tested on its own.
using System;

namespace ShipCoop
{
    public sealed class TornSuit
    {
        const float Breathes = 1;                                    // of the game's air in a second, as with a whole suit. A hole never makes it last longer
        const float Given = 0.5f;                                    // the game itself takes less than this in a frame. Anything more that comes is air that somebody bought or took

        int mHad, mPips; float mAir;

        public SuitAir Air { get; private set; } = new SuitAir();    // a new one each time that a whole suit is torn: the one before may still blow out of a body
        public bool Empty => Air.Left <= 0;
        public float Until(float lasts) => Math.Min(Air.Left * lasts, mAir / Breathes);   // seconds, outside, until there is nothing to breathe

        // The first wound. A second one empties the same suit no faster, so it isn't told. pips, air: what the game has.
        public void Tear(int pips, float air) { Air = new SuitAir(); mHad = mPips = pips; mAir = air; }

        // A kit or an upgrade: only those give a pip while a wound is open.
        public bool Filled(int pips) => pips > mPips;

        // In every frame while a wound is open. pips, air: what the game has now, and then what it has to have. outside: there is no air around. lasts: seconds until a full suit is empty.
        // True once something has filled the suit, a kit or an upgrade: then it is whole, and keeps what is left of the air.
        public bool Step(ref int pips, ref float air, bool outside, float seconds, float lasts)
        {
            if (Filled(pips)) return true;
            if (outside)
            {
                var before = Air.Left; Air.Step(seconds, lasts);
                if (air < mAir + Given) air = mAir;                  // the game takes some too, and more of it at the last pip: that is counted here
                air = pips <= 0 || before <= 0 ? 0 : Math.Max(0, Math.Min(air - Breathes * seconds, air * Air.Left / before));
            }
            mPips = pips = Math.Min(pips, Now); mAir = air;
            return false;
        }

        // One pip is gone at once, or nobody could put on a kit: the game has none for a full suit. The last one stays until the air is gone, as the game takes all of it at 0.
        int Now => mHad <= 0 || Empty ? 0 : Math.Max(1, (int)Math.Ceiling((mHad - 1) * Air.Left));
    }
}
