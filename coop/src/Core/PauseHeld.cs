// Whether the game pauses as its window goes to the back. With others in the ship it doesn't (RunsOn.cs), and alone it does as always. When the shift's clock is at its end. No game code here.
namespace ShipCoop
{
    public enum PauseStep { Nothing, Leave, Enter }

    public sealed class PauseHeld
    {
        public bool Held { get; private set; }   // the player is in another window, and the pause for that was kept back

        // The game is about to pause for it. True: it may not.
        public bool Keeps(bool together) { Held = together; return together; }

        // Once a frame. away: another window is in front. together: others are in this ship, and it is shared. alone: nobody else is there at all, which isn't the opposite, as while a ship is loading.
        // playing: in a state in which the game pauses for that. paused: it has, and not because the player opened the menu.
        public PauseStep Next(bool away, bool together, bool alone, bool playing, bool paused)
        {
            if (!away) Held = false;
            if (together && paused) { Held = away; return PauseStep.Leave; }                  // it had paused before anybody came
            if (Held && alone && playing) { Held = false; return PauseStep.Enter; }           // the others have gone: as if the player had left the window now
            return PauseStep.Nothing;
        }

        // Whether the shift's clock is at its end within so many seconds. up: it counts up to longest, as without a limit.
        public static bool Ends(bool up, float now, float longest, float within) { return (up ? longest - now : now) <= within; }

        public const float Settle = 1;   // seconds until the death screen has surely come up

        // On the death screen, which is closed within so many seconds of the end: whether the clock stands still a moment longer. Otherwise it would run out before there is a screen to close.
        public static bool Waits(float dead, bool up, float now, float longest, float within) => dead < Settle && Ends(up, now, longest, within + Settle);

        public const float LineComes = 3;   // seconds until our line in the pause menu has surely come up. The menu looks for its place once a second

        // Whether a message has to say that the game goes on: the pause menu has been open for so many seconds, and the line that says it there hasn't come.
        public static bool Says(float open, bool line, bool said) => !said && !line && open >= LineComes;
    }
}
