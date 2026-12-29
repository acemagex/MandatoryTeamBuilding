// How the screen shows a player that they are dying: DyingScreen.cs.
namespace ShipCoop
{
    public static partial class Dials
    {
        public static class DyingScreen
        {
            public static readonly Dial Strong = Dial.Look("The dying screen", 100, 0, 150, "%", "How strongly the edges, the ice and the lost colours show that death is near. 0 shows only the trace of the heart.");
            public static readonly Dial Heart = Dial.Look("Your heart at the end", 100, 0, 150, "%", "How loud it is in the last moments.");
        }
    }
}
