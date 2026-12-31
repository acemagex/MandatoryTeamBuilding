// What the key that skips dialog does to a story scene in the box of a message (BoxScene.cs). No game code, so the tests can check it.
using System.Collections.Generic;

namespace ShipCoop
{
    public static class BoxSkip
    {
        public const double Patience = 5;   // seconds of the scene after which nobody takes CONTINUE away any more. The game does it in the first one

        // Whether the scene may be ended now. Its end gives CONTINUE back, so not before the game has taken it: else it would stay taken for good.
        public static bool Ready(bool taken, double at) => taken || at >= Patience;

        // The first of its counters that a scene at this time still has ahead of it. They are in order. None left: how many there are.
        public static int Next(IReadOnlyList<double> counters, double at)
        {
            var next = 0;
            while (next < counters.Count && counters[next] <= at) next++;
            return next;
        }

        // Whether it has told the game all that it had to tell: then CONTINUE is back already, and the rest may play.
        public static bool Told(IReadOnlyList<double> counters, double at) => counters.Count > 0 && Next(counters, at) == counters.Count;
    }
}
