// Offline tests of what leaving the game's window does (src\Core\PauseHeld.cs).
using System;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("window")]
        static void WindowTests()
        {
            Test("leaving the window pauses alone, and never with others in the ship", PauseTests.Window);
            Test("the shift's clock is known to be at its end, counting down or up", PauseTests.Clock);
            Test("the clock runs on for the dead, and waits only when it would run out before their screen is up", PauseTests.Dead);
            Test("a message says that the game goes on only where the pause menu doesn't, and once", PauseTests.Said);
        }
    }

    static class PauseTests
    {
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

        // Leaving the window: alone it pauses as ever, and with others in the ship it never does.
        public static void Window()
        {
            var p = new PauseHeld();
            Check(!p.Keeps(false) && p.Next(true, false, true, false, true) == PauseStep.Nothing, "alone, and it didn't pause, or came out of it by itself");
            Check(p.Next(true, true, false, false, true) == PauseStep.Leave && p.Held, "somebody came, and it stayed paused");
            Check(p.Next(true, true, false, true, false) == PauseStep.Nothing, "left twice");
            Check(p.Next(true, false, true, true, false) == PauseStep.Enter && !p.Held, "they left again, and it runs on for nobody");
            Check(p.Next(true, false, true, true, false) == PauseStep.Nothing, "paused twice");

            Check(p.Keeps(true) && p.Held, "it paused with somebody in the ship");
            for (var i = 0; i < 5; i++) Check(p.Next(true, true, false, true, false) == PauseStep.Nothing, "something happened while the player was away");
            Check(p.Next(true, false, false, true, false) == PauseStep.Nothing, "paused while a ship was loading, though others are there");
            Check(p.Next(false, true, false, true, false) == PauseStep.Nothing && !p.Held, "coming back did something");
            Check(p.Next(false, false, true, true, false) == PauseStep.Nothing, "paused for somebody who is back, as the others went");
            // The end screen or the Hab, with nobody left: there it has nothing to pause. In the next ship it does.
            Check(p.Keeps(true) && p.Next(true, false, true, false, false) == PauseStep.Nothing && p.Next(true, false, true, true, false) == PauseStep.Enter, "alone outside of the ship");
        }

        public static void Clock()
        {
            Check(!PauseHeld.Ends(false, 0.6f, 900, 0.5f) && PauseHeld.Ends(false, 0.5f, 900, 0.5f) && PauseHeld.Ends(false, 0, 900, 0.5f), "down");
            Check(!PauseHeld.Ends(true, 0, 900, 0.5f) && !PauseHeld.Ends(true, 899, 900, 0.5f) && PauseHeld.Ends(true, 899.6f, 900, 0.5f), "up");
        }

        // For each way that the menu can go: the line comes within a moment, late, or never. Said before is said for good.
        public static void Said()
        {
            Func<float, bool, float> told = (comes, said) => { for (var open = 0f; open < 20; open += 0.1f) if (PauseHeld.Says(open, open >= comes, said)) return open; return -1; };
            Check(told(0, false) < 0 && told(1.4f, false) < 0, "said although the line stands there");
            Check(told(100, false) >= PauseHeld.LineComes && told(100, false) < PauseHeld.LineComes + 0.2f, "without the line it was said after " + told(100, false) + " s");
            Check(told(100, true) < 0, "said twice");
        }

        public static void Dead()
        {
            Check(!PauseHeld.Waits(0, false, 600, 900, 0.5f) && !PauseHeld.Waits(0, true, 600, 900, 0.5f), "it stands still with time left");
            Check(PauseHeld.Waits(0, false, 0.2f, 900, 0.5f) && PauseHeld.Waits(0.9f, false, 1.4f, 900, 0.5f) && PauseHeld.Waits(0, true, 899, 900, 0.5f), "it runs out before the screen is up");
            Check(!PauseHeld.Waits(1, false, 0.2f, 900, 0.5f), "it never runs out");
            // From any time left: once it runs, the screen has been up for a second when it has to be closed.
            for (var left = 0.05f; left < 4; left += 0.05f)
            {
                float now = left, dead = 0; var runs = false;   // once started, it runs whatever is said afterwards
                for (var steps = 0; ; steps++)
                {
                    Check(steps < 1000, "it never ends, with " + left + " s left");
                    if (!PauseHeld.Waits(dead, false, now, 900, 0.5f)) { runs = true; if (PauseHeld.Ends(false, now, 900, 0.5f)) break; }
                    if (runs) now -= 0.02f;
                    dead += 0.02f;
                }
                Check(dead > 0.97f && now > 0, "closed after " + dead + " s with " + now + " s to go, from " + left + " s");
            }
        }
    }
}
