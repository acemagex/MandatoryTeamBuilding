// How fast a run was drawn, from the main menu to its end. Every run says it, so that a hidden one can be compared with one that is seen.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    sealed class FrameCount
    {
        readonly List<float> mTimes = new List<float>(100000);
        bool mBegun;

        public void Frame() { if (mBegun) mTimes.Add(Time.unscaledDeltaTime); else mBegun = Game.AtMainMenu; }

        public string Line()
        {
            if (mTimes.Count == 0) return "FRAMES: none, as the main menu never came";
            var sorted = mTimes.OrderBy(t => t).ToArray(); var all = mTimes.Sum(t => (double)t);
            return "FRAMES: " + (sorted.Length / all).ToString("F0") + " a second, " + sorted.Length + " in " + all.ToString("F1") + " s. Half of them took up to " + (sorted[sorted.Length / 2] * 1000).ToString("F1") + " ms, 99 of 100 up to " +
                (sorted[(int)(sorted.Length * 0.99f)] * 1000).ToString("F1") + " ms, the longest " + (sorted[sorted.Length - 1] * 1000).ToString("F0") + " ms. The run is " + (HiddenRun.On ? "hidden" : "seen");
        }
    }
}
