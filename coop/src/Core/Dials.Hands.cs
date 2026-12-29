// Holding on to another player by hand (Grasping.cs): docs\design\dev-menu.md. Whether anybody may at all, and how long somebody who broke free is safe, is the grapple's rule: Dials.Grapple. No game code here.
namespace ShipCoop
{
    public static partial class Dials
    {
        public static class Hands
        {
            public static readonly Dial
                Aim = Dial.Rule("Aim", 35, 5, 100, "cm", "How near the view has to pass a player for a hand to go to them. How far a hand reaches is the game's."),
                Arm = Dial.Rule("Arm's length", 0.8f, 0.5f, 1.5f, "m", "No nearer than this is the spot that is held, from the eyes of whoever holds it."),
                Stiff = Dial.Rule("Stiffness", 16, 2, 60, "per s²", "How hard an arm pulls for each metre that the spot is away from the hand. Each of the two feels half of it."),
                Play = Dial.Rule("Play", 8, 0, 30, "cm", "So far away from the hand the spot can be before the arm pulls."),
                Pull = Dial.Rule("Pull", 10, 1, 30, "m/s²", "How hard it pulls at each of the two, at most."),
                Slips = Dial.Rule("Slips off at", 1, 0.2f, 5, "m", "So much further away than the hand reaches, it lets go.");
        }
    }
}
