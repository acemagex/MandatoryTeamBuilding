// What two PCs that take the same ship apart have to know of each other, before movement can be used: in which order something
// was said about a part, since when a group has the parts that it has, and which changes are finished here. No game code here.
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    // What was said about each part last, and by whom. What may get lost can also overtake what has to arrive, so that a late "I have
    // it" would come after "I let it go".
    public sealed class News
    {
        readonly Dictionary<ulong, double> mHeard = new Dictionary<ulong, double>();   // by part and player, when the last news was from
        public int Late;                                   // for the log

        // Nothing goes back to where it was before. What has to arrive only comes much too late when their clock was put back.
        public bool Newest(ulong part, int player, double time, bool loose)
        {
            double last;
            var key = part ^ ((ulong)player << 56);
            if (mHeard.TryGetValue(key, out last) && time < last && (loose || last - time < 3)) { Late++; return false; }
            mHeard[key] = time;
            return true;
        }

        public void Clear() { mHeard.Clear(); }
    }

    // Since which change to the ship each group has had the parts that it has now.
    public sealed class Shapes
    {
        sealed class Seen { public ulong Sum; public int Count, Step; public double Since; }
        readonly Dictionary<ulong, Seen> mSeen = new Dictionary<ulong, Seen>();

        // step: the last change so far. The game takes groups apart a moment after the change that caused it, so it has to be
        // the last one when the parts turn out to be different.
        // now and since: any clock.
        public int See(ulong name, List<ulong> parts, int step, double now, out double since)
        {
            ulong sum = 0;
            foreach (var part in parts) { var mixed = (part ^ (part >> 31)) * 0x9E3779B97F4A7C15UL; sum += mixed ^ (mixed >> 29); }
            Seen seen;
            if (!mSeen.TryGetValue(name, out seen)) mSeen[name] = seen = new Seen { Sum = sum, Count = parts.Count, Step = step, Since = now };
            else if (seen.Sum != sum || seen.Count != parts.Count) { seen.Sum = sum; seen.Count = parts.Count; seen.Step = step; seen.Since = now; }
            since = seen.Since;
            return seen.Step;
        }
    }

    // What this PC has finished of the changes that the host announced. A cut takes the game a few frames, and so does working
    // out what still hangs together, so a change isn't finished when it has only been started.
    public sealed class Progress
    {
        public const int Frames = 3;

        sealed class Change { public int Step, Shows; }    // Shows: the frame by which it can be seen
        readonly Queue<Change> mStarted = new Queue<Change>();
        Change mLast;
        public int Made { get; private set; }

        public void Start(int step, int frame) { mStarted.Enqueue(mLast = new Change { Step = step, Shows = frame + Frames }); }
        public void Cut(int frame) { if (mLast != null) mLast.Shows = frame + Frames; }   // the pieces of the last one have just come out. The next change may begin in this same frame

        // Every frame. busy: the last change is a cut that hasn't come out yet. True when more is finished than before.
        public bool Look(int frame, bool busy)
        {
            var before = Made;
            while (mStarted.Count > 0 && frame >= mStarted.Peek().Shows && !(mStarted.Count == 1 && busy)) Made = mStarted.Dequeue().Step;
            return Made != before;
        }

        public void Restart(int made) { mStarted.Clear(); mLast = null; Made = made; }
    }

    // Hosting: what is being taken apart right now. Until the game has done that, nothing said about it would be right: it
    // already moves like the piece it will be, under the name of the whole.
    //
    // In an explosion one change follows another, and the others still want to know where it is. Movement is only told every
    // few frames, so a break in the silence may come and go between two tellings. That is why it counts what was missed: once
    // it was left out of a telling and has been quiet for long enough, it is in the next one, whatever happens to it.
    public sealed class Unsettled<T>
    {
        public const int Most = 4 * Progress.Frames;       // frames, once something was missed

        sealed class Span { public int From, Until; public bool Missed, Open; }
        readonly Dictionary<T, Span> mAll = new Dictionary<T, Span>();
        public int Count { get { return mAll.Count; } }

        public void Add(T what, int frame)
        {
            Span span;
            if (!mAll.TryGetValue(what, out span)) mAll[what] = span = new Span { From = frame };
            span.Until = frame + Progress.Frames;
            span.Open = Over(span, frame);
        }

        static bool Over(Span span, int frame) { return frame >= span.Until || (span.Missed && frame >= span.From + Most); }

        public bool Has(T what) { Span span; return mAll.Count > 0 && mAll.TryGetValue(what, out span) && !span.Open; }

        // Every frame. True when something can be told about again.
        public bool Look(int frame)
        {
            if (mAll.Count == 0) return false;
            var over = mAll.Where(s => !s.Value.Open && Over(s.Value, frame)).ToArray();
            foreach (var one in over) if (one.Value.Missed) one.Value.Open = true; else mAll.Remove(one.Key);
            return over.Length > 0;
        }

        // Movement was just told, of everything that isn't quiet.
        public void Told()
        {
            if (mAll.Count == 0) return;
            foreach (var one in mAll.ToArray()) if (one.Value.Open) mAll.Remove(one.Key); else one.Value.Missed = true;
        }

        public void Clear() { mAll.Clear(); }
    }
}
