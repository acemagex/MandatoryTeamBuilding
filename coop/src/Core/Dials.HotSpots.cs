// How a spot looks that a stinger heats on a suit: HotSpots.cs. How long it takes is with the cutters' dials.
namespace ShipCoop
{
    public static partial class Dials
    {
        public static class HotSpots
        {
            public static readonly Dial Wide = Dial.Look("A hot spot is", 7, 2, 20, "cm", "How wide the glow on the suit gets.").Next();
            public static readonly Dial Bright = Dial.Look("Hot spots glow", 100, 0, 400, "%", "Next to the usual. 0 shows none.");
            public static readonly Dial Cools = Dial.Look("A hole's edge glows for", 3, 0, 20, "s", "After the stinger has burned through.");
            public static readonly Dial Warning = Dial.Look("Warning of a hot suit", 100, 0, 150, "%", "The glow at the edges of the view and the sign, while a stinger heats one's own suit.");
        }
    }
}
