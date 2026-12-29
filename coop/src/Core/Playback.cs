// Which moment is shown. Everything that this PC doesn't move itself is shown as it was a little while ago, and all of it at
// the same moment. No game code here, and no clock.
using System;

namespace ShipCoop
{
    // One row of packets from one PC, each with a number and the moment that it is about.
    public sealed class Source
    {
        public const int Keep = 500, Few = 25, Fair = 200; // packets to judge by: 20 seconds of them, how many make a start, and how many a fair picture
        public const double Between = 0.04;                // seconds between two packets: two physics steps
        public const double SetBack = 0.05;                // a later packet about a moment this much earlier: their clock was put back
        public const double SetAhead = 0.2;                // the moments went on by this much more than the time between two packets: their clock was put right again
        public const double Silent = 2;                    // seconds

        public enum News { Old, Late, Next, Again }        // of no use; overtaken by a later one, but what it says may still be the newest about something; the next one; the next one, after their clock was put back

        readonly double[] mLate = new double[Keep], mSorted = new double[Keep];
        int mNext, mCount, mNumber = -1, mRow;             // mRow: how many packets of this look came in a row
        double mStamp, mCame;

        public double Known { get; private set; }          // until when this PC has said everything there was to say
        public double KnownBefore { get; private set; }    // and until when it had, before the look that the last packet belongs to
        public int Lost, Overtaken;                        // for the log
        public bool Enough { get { return mCount >= Few; } }
        public bool Many { get { return mCount >= Fair; } }

        // nth: its place among the packets about the same moment, from 0. whole: it is the last of those, and they have everything
        // there was to say. arrived: when it came in, in session time, not when it was looked at.
        public News Heard(ushort number, double stamp, int nth, bool whole, double arrived)
        {
            var again = false;
            if (mNumber >= 0)
            {
                var ahead = (short)(ushort)(number - mNumber);
                if (arrived - mCame > Silent) again = stamp < mStamp - SetBack;
                else if (ahead <= 0) { Overtaken++; return stamp > mStamp ? News.Old : News.Late; }
                else
                {
                    Lost += ahead - 1;
                    again = stamp < mStamp - SetBack;
                }
            }
            var first = mNumber < 0 || again || stamp > mStamp;
            mRow = nth == 0 ? 1 : !first && mRow == nth && (ushort)(mNumber + 1) == number ? mRow + 1 : 0;
            if (first)
            {
                if (again) { Forget(); Known = stamp; }
                else if (mNumber >= 0 && stamp - mStamp - (arrived - mCame) > SetAhead) Forget();   // what was late by the wrong clock says nothing about the way
                // How old the news usually is when the next comes: that is what the delay has to make up for. Not how old it really was, after a slow
                // frame or a lost packet. To carry on for 20 ms is 2 mm off. A delay that goes up and down by 20 ms, as one in fifty is like that, is 110.
                mLate[mNext] = arrived - stamp + Between;
                mNext = (mNext + 1) % Keep; mCount = Math.Min(Keep, mCount + 1);
                mStamp = stamp; KnownBefore = Known;
            }
            mNumber = number; mCame = arrived;
            if (whole && mRow == nth + 1) Known = Math.Max(Known, stamp);
            return again ? News.Again : News.Next;
        }

        void Forget() { mNext = mCount = 0; }
        public void Clear() { Forget(); mNumber = -1; mRow = 0; mStamp = mCame = Known = KnownBefore = 0; Lost = Overtaken = 0; }
        public bool Alive(double session) { return mNumber >= 0 && session - mCame < Silent; }

        // What this share of the packets stayed under.
        public double Under(double share)
        {
            if (mCount == 0) return 0;
            Array.Copy(mLate, mSorted, mCount);
            Array.Sort(mSorted, 0, mCount);
            return mSorted[Math.Min(mCount - 1, (int)(share * mCount))];
        }
    }

    // A moment that goes on with the game's own time, and gets to where it should be so slowly that nobody sees it. Not read
    // off a stopwatch: a frame is noticed a little late or early, and then everything would shake.
    public sealed class Playback
    {
        public const double Slower = 0.04, Faster = 0.02, Far = 0.25;

        double mApart, mLast;
        bool mKnown;
        public int Jumps { get; private set; }

        // Once in every frame. should: which moment ought to be shown at this time of the game.
        public void Frame(double game, double should)
        {
            var off = should - (game + mApart);
            if (!mKnown || Math.Abs(off) > Far) { if (mKnown) Jumps++; mApart += off; mKnown = true; }
            else { var went = Math.Max(0, game - mLast); mApart += Math.Max(-went * Slower, Math.Min(went * Faster, off)); }
            mLast = game;
        }

        public double At(double game) { return game + mApart; }
        public void Like(Playback other) { mApart = other.mApart; mLast = other.mLast; mKnown = other.mKnown; }
        public void Restart() { mKnown = false; mApart = 0; Jumps = 0; }
    }

    // The moment that is shown of everyone, and of what they move.
    public sealed class Timeline
    {
        public const double Least = 0.06, Longest = 0.3, Worst = 0.5, First = 0.15;   // seconds
        public const double Share = 0.98, Spare = 0.005;   // one packet in fifty may be later. On top: a physics step, as that is how far ahead a body is steered
        public const double Calm = 0.01;                   // the delay rises at once, and falls only when it is this much too long: every millisecond shifts what is carried by 5 mm
        public const double Bad = 0.24, Good = 0.2;        // someone whose packets take this long doesn't hold up the others. 0.24 is 200 ms on the way and 40 between two packets
        const double Every = 0.5;

        sealed class Player { public readonly Source Poses = new Source(), Moves = new Source(); public double Needs = First; public bool Known, Alone, Back; public readonly Playback Own = new Playback(); }

        readonly Player[] mPlayers;
        readonly Playback mAll = new Playback();
        double mLook = double.MinValue;

        public double Delay { get; private set; }
        public int Jumps { get { return mAll.Jumps; } }

        public Timeline(int players) { mPlayers = new Player[players]; for (var i = 0; i < players; i++) mPlayers[i] = new Player(); Delay = First; }

        public Source Poses(int player) { return mPlayers[player].Poses; }
        public Source Moves(int player) { return mPlayers[player].Moves; }
        public bool Alone(int player) { return mPlayers[player].Alone; }

        // Once in every frame, after its messages: the game's time, and the session time that goes with it.
        public void Frame(double game, double session)
        {
            if (Math.Abs(game - mLook) >= Every) { mLook = game; Look(session); }
            mAll.Frame(game, session - Delay);
            foreach (var p in mPlayers)
            {
                if (!p.Alone) continue;
                p.Own.Frame(game, session - (p.Back ? Delay : p.Needs));
                if (p.Back && Math.Abs(p.Own.At(game) - mAll.At(game)) < 0.002) p.Alone = p.Back = false;
            }
        }

        void Look(double session)
        {
            double most = Least; var any = false;
            foreach (var p in mPlayers)
            {
                double late = 0;
                bool poses = p.Poses.Alive(session), moves = p.Moves.Alive(session);
                if (!poses && !moves) continue;
                if (poses && p.Poses.Enough) late = p.Poses.Under(Share);
                if (moves && (p.Moves.Many || late <= 0 && p.Moves.Enough)) late = Math.Max(late, p.Moves.Under(Share));   // of a few packets, one slow frame would set the delay for good
                if (late > 0)
                {
                    var needs = Math.Max(Least, Math.Min(Worst, late + Stance.Step + Spare));
                    if (needs > p.Needs || needs < p.Needs - Calm || !p.Known || !p.Poses.Many && !p.Moves.Many) p.Needs = needs;
                    if (late > Bad) { if (!p.Alone) p.Own.Like(mAll); p.Alone = true; p.Back = false; }
                    else if (p.Alone && late < Good) p.Back = true;
                }
                else if (!p.Known) continue;               // nothing to go by yet. Later, what it needed counts until there is enough again
                p.Known = true;
                if (p.Alone && !p.Back) continue;
                most = Math.Max(most, p.Needs); any = true;
            }
            if (any) Delay = Math.Min(Longest, most);
        }

        // The moment that is shown of what this player's PC moves, at this time of the game: of a frame, or of a physics step.
        public double At(double game, int player) { return (mPlayers[player].Alone ? mPlayers[player].Own : mAll).At(game); }

        public void Left(int player) { var p = mPlayers[player]; p.Poses.Clear(); p.Moves.Clear(); p.Known = p.Alone = p.Back = false; p.Needs = First; }

        // Another session, so another clock.
        public void Restart()
        {
            for (var i = 0; i < mPlayers.Length; i++) Left(i);
            mAll.Restart(); mLook = double.MinValue; Delay = First;
        }
    }
}
