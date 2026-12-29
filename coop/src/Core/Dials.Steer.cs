// How a thing that somebody else's PC moves gets past what is in its way on this one. No game code here.
// The numbers beside these that are no dials yet: Follower in Steering.cs, and docs\design\dev-menu.md, "Movement on one timeline".
namespace ShipCoop
{
    public static partial class Dials
    {
        public static class Steer
        {
            public static readonly Dial
                Patience = Dial.Rule("Stuck part waits", 0.5f, 0.1f, 5, "s", "For so long a part stays stuck on something that isn't in its way for whoever moves it. Then it goes through.").By(0.05f),
                AtOnce = Dial.Rule("No wait from", 1, 0.3f, 50, "m", "The further it is off by then, the shorter it waits. This far off it goes through at once. With a player, what they hold or a body near its way it always waits the whole time. At 50 the wait is always nearly the same.").By(0.1f);
        }
    }
}
