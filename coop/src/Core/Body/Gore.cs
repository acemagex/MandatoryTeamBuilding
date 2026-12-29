// What a player wants to see of wounds, on their own PC. It changes only the looks: which pieces there are, which bones each has, what can be touched and how a figure
// stands are the same at every level, or two PCs would disagree about what somebody holds.
namespace ShipCoop
{
    public enum Gore { Full, Reduced, Off }

    // What closes a cut. Cap: what a patch kit leaves, the same at every level. Cloth: in the suit's colour.
    public enum CutEnd { Flesh, Burnt, Cloth, Cap }

    public static class Ends
    {
        // The player's own setting goes in here. Until it has been read nobody sees flesh. After a change: Repaint on every body and piece, and on the own arms.
        public static Gore Level = Gore.Off;

        public static CutEnd Of(Gore level, bool patched)
        {
            if (patched) return CutEnd.Cap;
            return level == Gore.Full ? CutEnd.Flesh : level == Gore.Reduced ? CutEnd.Burnt : CutEnd.Cloth;
        }

        // The one thing that isn't made at all when gore is off. A hole can't be held, so nobody else notices.
        public static bool Holes(Gore level) { return level != Gore.Off; }
    }
}
