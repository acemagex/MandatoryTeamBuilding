// How it looks where a splitsaw cuts somebody: SawMarks.cs. For how long a cut glows is the game's own number, as on a part of the ship.
namespace ShipCoop
{
    public static partial class Dials
    {
        public static class SawMarks
        {
            public static readonly Dial Sparks = Dial.Look("Sparks on somebody", 40, 0, 100, "%", "Where a splitsaw meets a player, next to the sparks on a ship: how many, and how much light. 0 shows none.");
            public static readonly Dial Bright = Dial.Look("Cuts through somebody glow", 25, 0, 400, "%", "100 is the light of a cut part of the ship. A whole cut face is far larger than the thin line there: 25 looks alike from some metres, and 10 leaves the view clear from close by. 0 shows none.").By(5);
        }
    }
}
