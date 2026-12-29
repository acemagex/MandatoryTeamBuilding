// On a guest's PC: how often the host's scenes have counted something here, since the Hab or the ship loaded. It stays out of the guest's career.
// But the game reacts to what is counted: with a sound or a speech, and with whatever waits for it in a scene. So it is counted here instead.
// No game code here, so it can be tested on its own.
using System.Collections.Generic;

namespace ShipCoop
{
    public sealed class StoryHeard
    {
        readonly Dictionary<string, int> mTimes = new Dictionary<string, int>();

        public void Forget() => mTimes.Clear();
        public bool Has(string counter, out int times) => mTimes.TryGetValue(counter, out times);
        public void Put(string counter, int times) => mTimes[counter] = times;

        // One counter of a condition: whether it is there with this number. any: it only has to be there. more: or a higher one.
        public static bool Meets(int counted, bool any, int times, bool more) => any || counted == times || (more && counted > times);
        public bool Met(string counter, bool any, int times, bool more) => Has(counter, out var counted) && Meets(counted, any, times, more);

        // Whether something that waits for a counter starts now, by the game's rule. again: also each time after that.
        public static bool Starts(int times, int needed, bool again) => times == needed || (again && times > needed);

        // Which of a counter's own sounds and speeches comes now, by the game's rule, or -1. needed: from which time on. once: only at that time.
        public static int Sounds(int times, int[] needed, bool[] once)
        {
            var best = -1;
            for (var i = 0; i < needed.Length; i++) if (times >= needed[i] && !(once[i] && times != needed[i]) && (best < 0 || needed[i] >= needed[best])) best = i;
            return best;
        }
    }
}
