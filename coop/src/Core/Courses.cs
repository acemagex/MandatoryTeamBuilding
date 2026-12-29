// Where something that another PC moves was at any moment a little while ago, from what came in about it. No game code here,
// and no clock: whoever asks says which moment is meant. The clocks are in Timeline.cs.
using System;

namespace ShipCoop
{
    // Sums with places and turns that Vec and Rot don't have yet.
    public static class Sums
    {
        public static readonly Rot Straight = new Rot(0, 0, 0, 1);

        public static Vec Add(this Vec a, Vec b) { return new Vec(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vec Minus(this Vec a, Vec b) { return new Vec(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vec Times(this Vec a, double f) { return new Vec((float)(a.X * f), (float)(a.Y * f), (float)(a.Z * f)); }
        public static double Size(this Vec a) { return Math.Sqrt((double)a.X * a.X + (double)a.Y * a.Y + (double)a.Z * a.Z); }
        public static double Dot(this Vec a, Vec b) { return (double)a.X * b.X + (double)a.Y * b.Y + (double)a.Z * b.Z; }
        public static Vec Cross(this Vec a, Vec b) { return new Vec(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X); }
        public static Vec AtMost(this Vec a, double most) { var size = a.Size(); return size > most ? a.Times(most / size) : a; }

        // How something has to turn to get from one to the other: around this axis, by as many radians as it is long. The short way.
        public static Vec To(this Rot from, Rot to) { Vec axis; var angle = (to * from.Back).Angle(out axis); return axis.Times(angle); }
        public static Rot Turned(this Rot turn, Vec by) { return Rot.By(by, 1) * turn; }

        public static Rot Unit(this Rot r)
        {
            var size = Math.Sqrt(r.X * r.X + r.Y * r.Y + r.Z * r.Z + r.W * r.W);
            return size < 1e-6 ? Straight : new Rot(r.X / size, r.Y / size, r.Z / size, r.W / size);
        }
    }

    // How a group of parts, or a player, was at the end of one physics step.
    public struct Stance
    {
        public const float PartDrag = 0.1f;                // what the game gives every part, for speed and spin alike: measured, 687 flights
        public const double Step = 0.02;                   // the game's physics step

        public double Time;                                // of that step, in session time
        public Vec At; public Rot Turn;                    // its middle, and how the part that it is named after is turned
        public Vec Speed, Spin;                            // of its middle; radians a second
        public Vec Middle;                                 // where the middle is, seen from the part that it is named after
        public int Shape;                                  // the last change to the ship by when it had these parts
        public float Drag;                                 // the share of its speed that it loses in a second
        public byte By;                                    // the player whose PC moves it
        public bool Coasts;                                // nothing pushes it, so it will go on like this

        public Vec Named { get { return At.Minus(Turn.Of(Middle)); } }   // where the part is that it is named after
        public bool Still { get { return Speed.X == 0 && Speed.Y == 0 && Speed.Z == 0 && Spin.X == 0 && Spin.Y == 0 && Spin.Z == 0; } }   // the sender rounds what is slower than 5 mm/s

        // As it will be if nothing pushes it. The same sum on every PC, so that silence can mean "still like that".
        // The game's physics takes its share of the speed first and moves the body then, 50 times a second. This gives exactly
        // that, also for a part of a step. In between the exponential would be 5 mm off after a second at 5 m/s.
        public Stance Carried(double seconds)
        {
            var to = this;
            to.Time += seconds;
            if (Still) return to;
            double far = seconds, keeps = 1;
            if (Drag > 0)
            {
                var left = 1 - Drag * Step;
                keeps = Math.Pow(left, seconds / Step);
                far = (1 - keeps) * left / Drag;
            }
            to.At = At.Add(Speed.Times(far)); to.Turn = Rot.By(Spin, far) * Turn;
            to.Speed = Speed.Times(keeps); to.Spin = Spin.Times(keeps);
            return to;
        }

        // How a piece of it goes on after a cut, until the PC that moves it says so itself. named, turn: where the part is that the
        // piece is named after. middle: of the piece, seen from that part.
        public Stance Piece(Vec named, Rot turn, Vec middle)
        {
            var to = this;
            to.At = named.Add(turn.Of(middle)); to.Turn = turn; to.Middle = middle;
            to.Speed = Speed.Add(Spin.Cross(to.At.Minus(At)));
            return to;
        }

        public bool Goes(Stance with) { return By == with.By && Shape == with.Shape; }
    }

    // Everything known about how one thing moves. What is shown never jumps: when it turns out to have been elsewhere, the
    // difference stays for a moment and fades.
    public sealed class Course
    {
        public const int Most = 64;                        // states. About five are in use, more only while a cut isn't made here yet
        public const double Coast = 2.5, Guess = 0.25, Slows = 0.1;   // seconds that it is carried on without a word from the PC that moves it: what coasts, and anything else. And how long it takes to stop then
        public const double Sure = 2.5;                    // and with other news from that PC, which would have said so
        public const double Impossible = 5;                // metres further than its speed can have brought it between two states: it was put there
        public const double Gently = 1;                    // metres a second at least, when something that flies freely goes from one PC to another
        public const double FadeTime = 0.12, FadeFastest = 10;      // seconds; metres a second
        public const double Skip = 0.05;                   // seconds: more than this between two physics steps, and time itself has jumped. Steps are 0.02 apart

        Stance[] mStates = new Stance[4];
        int mCount;
        double mSeen = double.MinValue, mHeard;            // the last moment that was asked about, and what was known then
        int mMade;
        Stance mShown; bool mShows, mAgain, mHanded;       // and the answer; the next answer comes from other states, so what is between them has to fade

        public Vec Off;                                    // what is still shown too far off, at the part that it is named after
        public Rot OffTurn = Sums.Straight;
        public Func<Stance, Vec> MiddleOf;                 // N6: for what bends: its Middle is another one at every moment, and nobody sends it
        public int Count { get { return mCount; } }
        public Stance Newest { get { return mCount > 0 ? mStates[mCount - 1] : new Stance(); } }

        public void Clear() { mCount = 0; mShows = mAgain = false; mSeen = double.MinValue; NoFade(); }
        public void NoFade() { Off = new Vec(); OffTurn = Sums.Straight; mHanded = false; }
        public bool Last(out Stance shown) { shown = mShown; return mShows; }   // what was shown last, without what still has to fade

        // The clock of the PC that moves it was put back to this moment. What it says next counts, and what is shown goes there by
        // itself. What lies still isn't told about again, so that stays.
        public void Again(double time)
        {
            mAgain = mShows; mSeen = double.MinValue;
            if (mCount > 0 && mStates[mCount - 1].Still) { mStates[0] = mStates[mCount - 1]; mStates[0].Time = Math.Min(mStates[0].Time, time - Stance.Step); mCount = 1; }
            else mCount = 0;
        }

        // Call it before At in every physics step. If this moment doesn't follow the last one, it is another PC's from now on, one that is shown with a
        // delay of its own (Timeline.Alone), or it has slept. It goes on from where it is shown, and what is between fades.
        public void Follows(double time) { if (mShows && Math.Abs(time - mShown.Time) > Skip) { mAgain = true; mHanded = mShown.Coasts; } }

        // A new state. heard: until when the PC that it comes from had said everything, before this came. That is what makes
        // silence worth something: if it said nothing about this thing then, this thing was still on its way as before.
        public bool Add(Stance state, double heard)
        {
            if (mCount > 0 && state.Time <= mStates[mCount - 1].Time) return false;
            var late = mShows && mCount > 0 && mSeen > mStates[mCount - 1].Time;   // it is being guessed at right now
            Stance before = new Stance(), after;
            if (late) Find(mSeen, mHeard, mMade, out before);
            if (mCount > 0)
            {
                var last = mStates[mCount - 1];
                if (last.By == state.By && heard > last.Time + Stance.Step / 2 && heard < state.Time - Stance.Step / 2) Put(last.Carried(heard - last.Time));
            }
            Put(state);
            if (late && Find(mSeen, Math.Max(mHeard, heard), mMade, out after)) { Jumped(before, after); mShown = after; }
            return true;
        }

        // It was a piece of something else until now, and went on like this. News about it can be here already, for a later moment.
        // False: it has a past of its own.
        public bool Before(Stance state)
        {
            if (mShows || (mCount > 0 && mStates[0].Time <= state.Time)) return false;
            if (mCount == mStates.Length) Array.Resize(ref mStates, mCount * 2);
            Array.Copy(mStates, 0, mStates, 1, mCount);
            mStates[0] = state; mCount++;
            return true;
        }

        // N6: what is known about how it is bent has changed, also for the moment that was shown last. It stays where it is shown.
        public void Bent()
        {
            if (!mShows || MiddleOf == null) return;
            var was = mShown; mShown.Middle = MiddleOf(mShown);
            Off = Off.Add(was.Named.Minus(mShown.Named));
        }

        void Put(Stance state)
        {
            var old = 0;                                   // all but the one that is shown now. The playback may step back a little
            while (old + 1 < mCount && mStates[old + 1].Time <= mSeen - Stance.Step && mStates[old + 1].Shape <= mMade) old++;
            if (mCount - old >= Most) old++;
            if (old > 0) { Array.Copy(mStates, old, mStates, 0, mCount - old); mCount -= old; }
            if (mCount == mStates.Length) Array.Resize(ref mStates, mCount * 2);
            mStates[mCount++] = state;
        }

        // Where it was then, without what still has to fade. heard: until when the PC that moves it has said everything. made:
        // the last change to the ship that is finished here. A state from after a later one is about something that doesn't
        // exist here yet. False: nothing is known about that moment, so it goes its own way for now.
        public bool At(double time, double heard, int made, out Stance state)
        {
            Stance before, after;
            if (mShows && heard > mHeard && mSeen > mHeard && Find(mSeen, mHeard, mMade, out before) && Find(mSeen, heard, mMade, out after))
            {
                Jumped(before, after); mShown = after;     // it was slowing down for want of news, and now it is known that it went on
            }
            var known = Find(time, heard, made, out state);
            if (known && mAgain) { Jumped(mShown, state); mAgain = false; }
            else if (known && mShows && !state.Goes(mShown))
            {
                // from here on someone else's word counts, or it has other parts
                mHanded = state.By != mShown.By && state.Coasts;
                var on = mShown.Carried(time - mShown.Time); if (MiddleOf != null) on.Middle = MiddleOf(on);
                Jumped(on, state);
            }
            mShows = known;
            if (known) { mShown = state; mSeen = time; mHeard = heard; mMade = made; }
            return known;
        }

        bool Find(double time, double heard, int made, out Stance state)
        {
            if (!Look(time, heard, made, out state)) return false;
            if (MiddleOf != null) state.Middle = MiddleOf(state);
            return true;
        }

        bool Look(double time, double heard, int made, out Stance state)
        {
            var i = mCount - 1;
            while (i >= 0 && (mStates[i].Time > time || mStates[i].Shape > made)) i--;
            if (i < 0 && mShows && mCount > 0 && mStates[0].Shape <= made) i = 0;   // the playback was set back: it was on its way here
            if (i < 0) { state = new Stance(); return false; }
            var a = mStates[i];
            var j = i + 1;
            while (j < mCount && mStates[j].Shape > made) j++;
            if (j < mCount && time >= a.Time && a.Goes(mStates[j]) && Curve(a, mStates[j], time, out state)) return true;
            var sure = j < mCount ? Math.Min(mStates[j].Time, a.Time + Guess) : Math.Max(a.Time, Math.Min(heard, a.Time + Sure));
            double keeps = 1, past = time - a.Time;
            if (time > sure) past = sure - a.Time + Guessed(time - sure, a.Coasts ? Coast : Guess, out keeps);
            state = a.Carried(past);
            state.Time = time;
            if (keeps < 1) { state.Speed = state.Speed.Times(keeps); state.Spin = state.Spin.Times(keeps); }
            return true;
        }

        // Seconds of movement to add for this many seconds without a word, and the share of its speed that it has left by then.
        static double Guessed(double seconds, double most, out double keeps)
        {
            keeps = 1;
            var full = most - Slows;
            if (seconds <= full) return seconds;
            var slowing = Math.Min(seconds - full, Slows);
            keeps = 1 - slowing / Slows;
            return full + slowing - slowing * slowing / (2 * Slows);
        }

        // Between two states: through both places, and with both speeds. When those speeds can't have brought it that far, it
        // was knocked in between, and a curve would swing out. It goes straight then.
        static bool Curve(Stance a, Stance b, double time, out Stance state)
        {
            double wide = b.Time - a.Time, f = (time - a.Time) / wide;
            state = a;
            var gone = b.At.Minus(a.At); var turned = a.Turn.To(b.Turn);
            if (gone.Size() > Impossible + Math.Max(a.Speed.Size(), b.Speed.Size()) * wide) return false;   // not measured from where it should have come: after a pause that is anywhere
            Vec at, turn;
            at = Along(gone, a.Speed, b.Speed, wide, f, 0.004, out state.Speed);
            turn = Along(turned, a.Spin, b.Spin, wide, f, 0.01, out state.Spin);
            state.Time = time;
            state.At = a.At.Add(at); state.Turn = a.Turn.Turned(turn);
            state.Coasts = a.Coasts && b.Coasts;
            return true;
        }

        static Vec Along(Vec gone, Vec from, Vec to, double wide, double f, double least, out Vec speed)
        {
            var bent = to.Minus(from).Size() * wide;       // a knock halfway leaves nothing over here, one at either end half of this
            if (gone.Minus(from.Add(to).Times(wide / 2)).Size() > Math.Max(least, bent / 4)) { speed = gone.Times(1 / wide); return gone.Times(f); }
            double g = 1 - f;
            speed = from.Times(g * (1 - 3 * f)).Add(gone.Times(6 * f * g / wide)).Add(to.Times(f * (3 * f - 2)));
            return from.Times(wide * f * g * g).Add(gone.Times(f * f * (3 - 2 * f))).Add(to.Times(-wide * f * f * g));
        }

        // ---- What fades

        void Jumped(Stance from, Stance to)
        {
            Off = Off.Add(from.Named.Minus(to.Named));
            OffTurn = (OffTurn * from.Turn * to.Turn.Back).Unit();
        }

        // What is shown starts from here, wherever it should be.
        public void From(Vec named, Rot turn, Stance should) { Off = named.Minus(should.Named); OffTurn = (turn * should.Turn.Back).Unit(); mHanded = should.Coasts; }

        // It gets smaller. fastest: metres a second. Next to a player that is less, so that nobody gets hit by a correction.
        // What flies freely and only goes to another PC loses a quarter of its speed for that at most: nobody can see that it was off.
        public void Fade(double seconds, double fastest = FadeFastest)
        {
            if (mHanded) { fastest = Math.Min(fastest, Math.Max(Gently, mShown.Speed.Size() / 4)); mHanded = Off.Size() > 0; }
            var goes = 1 - Math.Exp(-seconds / FadeTime); var far = Off.Size();
            if (far > 0) Off = far < 0.0002 ? new Vec() : Off.Times(1 - Math.Min(goes, fastest * seconds / far));
            OffTurn = Less(OffTurn, seconds, fastest);
        }

        // The same for a turn. fastest: radians a second.
        public static Rot Less(Rot off, double seconds, double fastest = FadeFastest)
        {
            var way = Sums.Straight.To(off); var turn = way.Size();
            return turn < 0.0002 ? Sums.Straight : Rot.By(way, 1 - Math.Min(1 - Math.Exp(-seconds / FadeTime), fastest * seconds / turn));
        }
    }
}
