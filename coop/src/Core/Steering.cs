// Both ends of a thing that moves: whether the others have to be told something new about it (Telling), and how to make a
// body go along the path that came of that (Follower). No game code here.
using System;

namespace ShipCoop
{
    // What the others believe about one thing that this PC moves. They carry it on by themselves (Stance.Carried), so there is
    // only news when that has gone wrong.
    public sealed class Telling
    {
        public const double Off = 0.005, Turned = 0.00175, Edge = 0.02;   // metres, radians (0.1 degrees), and metres at its far end
        public const double Again = 1;                     // seconds: whatever moves is told about this often, in case something got lost
        public const double Settles = 0.3;                 // seconds that it has to be still before that is said in a way that arrives
        public const double Steady = 0.02;                 // m/s and rad/s in one look: less, and nothing pushes it
        public const double StillSpeed = 0.005;            // m/s and rad/s: slower counts as not moving
        public const int Repeats = 2;                      // more packets that say it too, as the first of them may get lost
        public const double Sight = 0.001;                 // N5: radians that one step on a screen is. What is 40 m away may be 4 cm off

        Stance mTold, mLast;
        bool mKnown, mLooked, mSettled, mBent;
        int mRepeat;
        double mMoved;                                     // when it last did

        public double Waits { get; private set; }          // since when it has news that didn't fit. 0: it doesn't
        public bool News { get; private set; }             // the others have it wrong. False: they are only told once more
        public double Weight { get; private set; }         // N5: how much it matters: 1 to 20 for news, by how far off they have it; half for saying it once more
        public bool Quiet { get { return mKnown && mSettled; } }   // told for certain that it lies still: not even worth looking at while its body sleeps
        public Stance Told { get { return mTold; } }
        public double Reach { get; private set; }          // metres from its middle to its furthest part, by the last look

        // Every other physics step. reach: how far its furthest part is from its middle. pushed: someone holds it, or it hangs
        // on a rope: it is told about once a second even when it lies still, as silence would look like letting go. Rounds what
        // hardly moves, and says whether it coasts. away: metres from the eyes of whoever is told (N5). 0: as if they stood next to it.
        public bool Look(ref Stance now, double reach, bool pushed, out bool certain, double away = 0)
        {
            Reach = reach; if (now.Speed.Size() < StillSpeed && now.Spin.Size() < StillSpeed) now.Speed = now.Spin = new Vec();
            var bent = 1.0;
            if (mLooked) { var went = mLast.Carried(now.Time - mLast.Time); bent = Math.Max(now.Speed.Minus(went.Speed).Size(), now.Spin.Minus(went.Spin).Size()); }
            // N5: a single knock isn't a push. Told as pushed, it would stop in the air at the others while news about it waits for its turn.
            now.Coasts = !pushed && (bent < Steady || !mBent); mBent = bent >= Steady;
            mLast = now; mLooked = true;
            certain = false;
            if (!now.Still || !mKnown) { mMoved = now.Time; mSettled = false; }

            var news = !mKnown || !now.Goes(mTold) || now.Middle.Minus(mTold.Middle).Size() > 0.001;
            Weight = news ? 20 : 1;
            if (!news)
            {
                var believed = mTold.Carried(now.Time - mTold.Time);
                // Never finer than what rounding does to it: telling it again wouldn't help, and what lies still would be told about for ever.
                var off = now.Named.Minus(believed.Named).Size() / Math.Max(Math.Max(Off, Brief.Blur(now.At, now.Middle)), away * Sight);
                var turned = believed.Turn.To(now.Turn).Size() / Math.Max(Brief.BlurTurn, Math.Max(Math.Min(Turned, Edge / Math.Max(1, reach)), Math.Min(0.05, away * Sight / Math.Max(1, reach))));
                news = off > 1 || turned > 1 || (now.Still && !mTold.Still);
                Weight = news ? Math.Max(1, Math.Min(20, Math.Max(off, turned))) : mRepeat > 0 ? 0.5 : 1;
            }
            News = news;
            // It lies where they were told: then in the same words. Rounded anew it could go to and fro by a step while it only trembles.
            if (!news && now.Still && mTold.Still) { var same = mTold; same.Time = now.Time; same.Coasts = now.Coasts; now = same; }
            if (news) { mRepeat = Repeats + 1; mSettled = false; }
            if (!news && mRepeat == 0)
            {
                if (now.Still && !pushed) { if (mSettled || now.Time - mMoved < Settles) { Waits = 0; return false; } certain = true; }
                else if (now.Time - mTold.Time < Again) { Waits = 0; return false; }
            }
            if (Waits == 0) Waits = now.Time;
            return true;
        }

        // It was put in a packet.
        public void Tell(Stance now, bool certain)
        {
            mTold = now; mKnown = true; Waits = 0;
            if (mRepeat > 0) mRepeat--;
            if (certain) mSettled = true;
        }

        public void Forget() { mKnown = mLooked = mSettled = mBent = false; mRepeat = 0; Waits = 0; }
    }

    // Makes one body go along its path. It stays an ordinary body that is given a speed at every physics step, so it still
    // bumps into things, and gives way.
    public sealed class Follower
    {
        public const double Pull = 15;                     // the share of what is missing that is made up for in a second
        public const double Fastest = 10, NextToPlayer = 2;         // m/s and rad/s of that, and right next to this player
        public const double Hit = 1, SoftFor = 0.15, SoftSpeed = 0.5, SoftSpin = 1;   // a hit: this much m/s that we didn't give it. For this long its speed then changes by at most so much in a step, or it would push with endless force
        public const double Near = 0.003, NearTurn = 0.0035;        // metres and radians (0.2 degrees) at which it is left alone, so that it can sleep
        public const double Stuck = 0.2, Clear = 0.05, Through = 1;   // this far off and no closer for a while (Dials.Steer): it goes through things until it is this close, for a second at most
        public const double Against = 0.25; public const int Tries = 3;   // m/s: a step in which it lacks this much of the speed that it was given, something held it. The game's machines pull with 0.18 at most. So many of those make it stuck, as what only bounced off something has one
        public const double Held = Stuck + Clear;          // metres: nearer than this, something can hold it back for good, turned by any angle. So whoever asks whether it has arrived takes this as yes
        public const double Put = 5;                       // metres: further than this it is put there

        public enum What { Free, Rest, Steer, Put }        // it isn't known where it should be; it lies where it should, and nothing else is known to come; Speed and Spin are for it; At, Turn, Speed and Spin are

        // How the body is now. At and Turn: of the part that it is named after. Middle: its own, seen from that part. Another PC's
        // may differ, when the game there has other parts in this group.
        public struct Body { public Vec At; public Rot Turn; public Vec Speed, Spin, Middle; }

        public readonly Course Course = new Course();
        public Vec At, Speed, Spin; public Rot Turn;       // the answer
        public bool Ghost { get { return mBlocked.Ghost; } }        // it should go through things now
        public bool Early { get { return mBlocked.Early; } }        // it may go through them now if nobody is in the way: then Pass
        public Vec From { get; private set; }              // its own middle, and where that should be: a group is named after any of its parts, and that one can be at its end
        public Vec To { get; private set; }
        public double Missing { get; private set; }        // metres that the part it is named after is off, for the log
        public int Ghosts { get { return mBlocked.Ghosts; } }
        public double Waited { get { return mBlocked.Waited; } }    // seconds, the last time that it was stuck
        public int Puts, Hits;                             // for the log

        readonly Blocked mBlocked = new Blocked();
        bool mStarted, mGave;
        Vec mGiven, mGoes;                                 // the speed that it was given, and that of its path
        double mSoft;

        // Before each physics step. playback: the moment that is shown until then; the body has to be a step further after it.
        // game: the game's time, for how long things last. player: this PC's player is right next to it.
        public What Step(Body body, double playback, double heard, int made, double game, bool player)
        {
            Stance now, next;
            Course.Follows(playback);
            if (!Course.At(playback, heard, made, out now)) { Stop(); return What.Free; }
            if (!mStarted) { Course.From(body.At, body.Turn, now); mStarted = true; mGave = false; mBlocked.Start(game); }

            var put = body.At.Minus(now.Named).Size() > Put;
            if (put)                                       // and from there it goes on in this same step
            {
                Course.NoFade();
                body.At = now.Named; body.Turn = now.Turn;
                mGave = false; mBlocked.Start(game); Puts++;
            }

            Vec wasAt = now.Named.Add(Course.Off); var wasTurn = Course.OffTurn * now.Turn;
            Course.Fade(Stance.Step, player ? NextToPlayer : Course.FadeFastest);
            if (!Course.At(playback + Stance.Step, heard, made, out next)) next = now;
            if (next.Named.Minus(now.Named).Size() > Put) next = now;   // it was put elsewhere. It doesn't fly there: the next step puts it
            Vec toAt = next.Named.Add(Course.Off); var toTurn = Course.OffTurn * next.Turn;

            Missing = wasAt.Minus(body.At).Size();
            var turned = body.Turn.To(wasTurn);
            mBlocked.Look(Missing, game, playback <= heard && Course.Newest.Shape <= made && Course.Off.Size() < Stuck, mGave && body.Speed.Minus(mGiven).Size() > Against);
            if (!put && now.Still && next.Still && Course.Newest.Time <= playback && Missing < Near && turned.Size() < NearTurn && Course.Off.Size() < Near) { mGave = false; return What.Rest; }

            // For its own middle: what turns, turns around that.
            Vec from = wasAt.Add(wasTurn.Of(body.Middle)), to = toAt.Add(toTurn.Of(body.Middle)), at = body.At.Add(body.Turn.Of(body.Middle));
            From = at; To = from; mGoes = to.Minus(from).Times(1 / Stance.Step);
            double most = player && !Ghost ? NextToPlayer : Fastest;
            var speed = mGoes.Add(from.Minus(at).Times(Pull).AtMost(most));
            var spin = wasTurn.To(toTurn).Times(1 / Stance.Step).Add(turned.Times(Pull).AtMost(most));

            if (mGave && body.Speed.Minus(mGiven).Size() > Hit) { mSoft = game + SoftFor; Hits++; }
            if (game < mSoft && !Ghost)
            {
                speed = body.Speed.Add(speed.Minus(body.Speed).AtMost(SoftSpeed));
                spin = body.Spin.Add(spin.Minus(body.Spin).AtMost(SoftSpin));
            }
            At = body.At; Turn = body.Turn; Speed = speed; Spin = spin;
            mGiven = speed; mGave = true;
            return put ? What.Put : What.Steer;
        }

        public void Pass(double game) { mBlocked.Pass(game); }

        // Seconds until it is where it should be, once nothing is in its way any more.
        public double Takes { get { const double Slows = Fastest / Pull; return Missing <= Clear ? 0 : Math.Max(0, Missing - Slows) / Fastest + Math.Log(Math.Min(Missing, Slows) / Clear) / Pull; } }

        // Whether it could hit somebody on the way that it still has to go. reach: metres from its own middle to its furthest corner, so that it may turn as well.
        public bool Meets(Someone who, double reach) { var takes = Takes; return Blocked.Beside(who.At, From, To.Add(mGoes.Times(takes)), reach + who.Reach + who.Speed * takes); }

        // It isn't followed any more: this PC moves it now, or its parts are gone. The next time, it starts from where it is then.
        public void Stop() { mStarted = false; mGave = false; mBlocked.Stop(); mSoft = 0; }
    }

    // Whom a part must not go through any sooner because it is stuck: this player and what they hold, and the dead. Reach: metres of them around that place. Speed: m/s, any way.
    public struct Someone { public const double Person = 2; public Vec At; public double Reach, Speed; }

    // Whether something has been in the way of a thing that is steered for so long that it should go through it.
    public sealed class Blocked
    {
        double mBest = double.MaxValue, mBestAt, mSure = double.MaxValue, mSureAt, mThrough;   // how near it came, and when. mSure: only while its path was known
        int mHeld;                                         // steps since then in which something held it
        bool mVain;                                        // it went through things and still didn't get there: something else holds it, so there is no hurry
        public bool Ghost { get; private set; }
        public int Ghosts { get; private set; }            // for the log
        public double Waited { get; private set; }

        // Something holds it, and it has waited for as long as it should when it is this far off, but not yet for the whole Patience. Whoever has looked that nobody is in its way lets it through
        // now (Pass). A player or a body has to be hit on this PC too.
        public bool Early { get; private set; }

        // Seconds. What is stuck here flies on where it is moved: at 5.2 m/s it was 2.6 m off after the whole wait (2026-12-26).
        public static double Wait(double missing) { return Dials.Steer.Patience * Math.Max(0, Math.Min(1, (Dials.Steer.AtOnce - missing) / (Dials.Steer.AtOnce - Follower.Stuck))); }

        public void Start(double game) { Ghost = Early = mVain = false; mBest = mSure = double.MaxValue; mBestAt = mSureAt = game; mHeld = 0; }
        public void Stop() { Ghost = Early = false; }

        // sure: its path is known for this moment and not guessed. While it is guessed, a part can rightly bounce off a wall here before the news of that has come. And while what was guessed wrong
        // still fades, it should still be somewhat beyond that wall.
        // held: it didn't get the speed that it was given. What was only knocked away is far off too, but it comes back by itself. Steps since it last came closer are counted, not steps in a row.
        public void Look(double missing, double game, bool sure = false, bool held = false)
        {
            Early = false;
            if (Ghost)
            {
                if (missing > Follower.Clear && game < mThrough) return;
                Ghost = false; mBest = mSure = missing; mBestAt = mSureAt = game; mHeld = 0; mVain = missing > Follower.Stuck;
                return;
            }
            if (!sure || missing < Follower.Stuck || missing < mSure - 0.01) { mSure = missing; mSureAt = game; mHeld = 0; } else if (held) mHeld++;
            if (missing < Follower.Stuck) mVain = false;
            if (missing < Follower.Stuck || missing < mBest - 0.01) { mBest = missing; mBestAt = game; }
            else if (game - mBestAt > Dials.Steer.Patience) Pass(game);
            else Early = !mVain && mHeld >= Follower.Tries && game - mSureAt > Wait(missing);
        }

        public void Pass(double game) { Waited = game - (Early ? mSureAt : mBestAt); Ghost = true; Early = false; mThrough = game + Follower.Through; Ghosts++; }

        // Whether somebody is nearer than this to the straight way from here to there.
        public static bool Beside(Vec who, Vec from, Vec to, double within)
        {
            Vec way = to.Minus(from), at = who.Minus(from); var length = way.Dot(way);
            return at.Minus(way.Times(length < 1e-9 ? 0 : Math.Max(0, Math.Min(1, at.Dot(way) / length)))).Size() < within;
        }
    }
}
