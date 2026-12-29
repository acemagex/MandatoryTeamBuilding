// Our boxes on the helmet display: App\Boxes.cs.
namespace ShipCoop
{
    public static partial class Dials
    {
        public static class Boxes
        {
            public static readonly Dial Weak = Dial.Look("Weak signal from", 250, 50, 2000, "ms", "A ping above this for two seconds shows as a weak signal.");
            public static readonly Dial Quiet = Dial.Look("No signal after", 3, 2, 10, "s", "Nothing at all has come from a player for this long. After 10 s the connection counts as lost.");
            public static readonly Dial Waits = Dial.Look("Waits for a lost player", 60, 5, 600, "s", "How long the host's display says that somebody's connection was lost.");
        }
    }
}
