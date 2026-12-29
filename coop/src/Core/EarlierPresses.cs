// Presses that somebody who joins later has to hear of: of switches whose state no message tells, such as a fuel line's. They have to be
// done again among the changes to the ship at which they were done, as the thing pressed can be on a part that is cut later, or that a cut
// made. No game code.
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public sealed class EarlierPresses
    {
        struct One { public int At; public Use Use; }
        readonly List<One> mAll = new List<One>();
        public int Count => mAll.Count;

        static bool Same(Use a, Use b) => a.Part == b.Part && a.Which == b.Which && a.Step == b.Step;

        // at: how many changes to the ship there were before it. The same press once more turns it back, so there is nothing left to tell.
        // once: it works only once, and a second press does nothing.
        public void Add(int at, Use use, bool once)
        {
            if (once && Has(use)) return;
            if (mAll.RemoveAll(one => Same(one.Use, use)) == 0) mAll.Add(new One { At = at, Use = use });
        }

        // Whether it is as this press leaves it already: somebody who comes back to a ship they still have hears the whole story again.
        public bool Has(Use use) => mAll.Any(one => Same(one.Use, use));

        // Those that came after so many changes, and before the next one, in their order.
        public Use[] After(int changes) => mAll.Where(one => one.At == changes).Select(one => one.Use).ToArray();
    }
}
