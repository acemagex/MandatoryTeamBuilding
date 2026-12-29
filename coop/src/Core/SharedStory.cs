// On a guest's PC: which scene of the host's story may start here now, and how its conditions are answered.
//
// The two PCs don't get to a list of scenes at the same moment. When the guest is first, the host has said beforehand where their story stands.
// When the host is first, a scene may be over there already, and the guest's list would skip it. So for a while it still counts as due here.
// No game code here, so it can be tested on its own. The time comes from outside, in seconds.
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public sealed class SharedStory
    {
        public const double Late = 90;   // so much later than the host's a scene may still begin, for a PC that loads more slowly. Whoever joins later doesn't get it

        HostStory mNews;
        double mWorks;                   // since when the host's shift is on
        readonly Dictionary<StoryStep, double> mOver = new Dictionary<StoryStep, double>();   // over for the host before the list that has it was gone through here, and since when
        readonly HashSet<StoryPlace> mGone = new HashSet<StoryPlace>();                       // the lists that were gone through in this Hab, or in this ship

        public bool Known => mNews != null;
        public HostStory News => mNews;
        public void Forget() { mNews = null; mOver.Clear(); mGone.Clear(); }

        public void Take(HostStory news, double now)
        {
            if (!news.Work || mNews == null) mWorks = double.NegativeInfinity;   // whoever joins during a shift doesn't know for how long it has been on
            else if (!mNews.Work) mWorks = now;
            if (mNews != null)
            {
                // A scene ends alone. Several at once: the host has skipped some, or opened another career, and then nothing has played there.
                var over = news.Counts.Select(c => StoryBook.OverWith(c.Key, c.Value)).Where(s => s != null && !Has(mNews, s)).ToArray();
                if (over.Length == 1 && over[0].Shared && !mGone.Contains(over[0].Place) && !Asked(over[0])) mOver[over[0]] = now;
            }
            mNews = news;
        }

        static bool Has(HostStory story, StoryStep step) => story.Counts.TryGetValue(step.Mark, out var times) && times >= step.Marks;
        bool Asked(StoryStep step) => mNews.Held.Contains((byte)System.Array.IndexOf(StoryBook.Steps, step));

        // The same Hab loads once more, so its lists are gone through anew.
        public void HabAgain() { mGone.Remove(StoryPlace.Evening); mGone.Remove(StoryPlace.Morning); }

        // Whether this Hab has already gone through its list for the evening. That happens as it loads.
        public bool HadEvening => mGone.Contains(StoryPlace.Evening);

        // Where this player is. Called again and again, but not while a list is being gone through.
        public void Here(bool hab, bool work, double now)
        {
            if (work) { mGone.Remove(StoryPlace.Evening); mGone.Remove(StoryPlace.Morning); }
            else if (hab) mGone.Remove(StoryPlace.Bay);
            if (mOver.Count > 0) foreach (var step in mOver.Where(o => mGone.Contains(o.Key.Place) || now - o.Value > Late).Select(o => o.Key).ToArray()) mOver.Remove(step);
        }

        // The game goes through the list that has this step. True: it may start here, if its conditions say so.
        public bool Plays(StoryStep step, double now)
        {
            mGone.Add(step.Place);
            if (mNews == null) return false;
            return step.Place == StoryPlace.Bay ? !mNews.Work || now - mWorks <= Late : !Asked(step);
        }

        // One counter of a condition, as the host's game would have it. any: it only has to be there. more: or more often than that.
        public bool Met(string condition, string counter, bool any, int times, bool more)
        {
            if (mNews == null || !mNews.Counts.TryGetValue(counter, out var counted)) return false;
            if (mNews.Back && StoryBook.Hides(condition, counter, mNews.Rank)) return false;
            if (mOver.Keys.Any(s => s.Mark == counter)) return false;
            return StoryHeard.Meets(counted, any, times, more);
        }
    }
}
