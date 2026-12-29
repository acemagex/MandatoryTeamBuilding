// DRAFT for N6, compiled, its offline tests pass, never run in the game. Written against cbe5249 of claude/refactor-frame-1-3e24cb.
// Goes into src\Core\. No game code here, and no clock.
//
// A limp body over the network: which limbs hang together, how they are bent, and what of that has to be said. A piece of a body is
// a group like any other (N2, N4, N5): its middle goes along a path, one PC moves it, a number stands for it. Only the bending is new.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    // The eleven limbs, by fixed numbers that go into messages. One further up always has the lower number.
    public static class Limbs
    {
        public const int Pelvis = 0, Chest = 1, Head = 2, LeftArm = 3, LeftForearm = 4, RightArm = 5, RightForearm = 6, LeftThigh = 7, LeftShin = 8, RightThigh = 9, RightShin = 10;
        public const int Count = 11, All = (1 << Count) - 1;
        public const float LateDrag = 1;                   // once nothing has touched it for a while. Until then it is Stance.PartDrag
        public static readonly int[] Up = { -1, Pelvis, Chest, Chest, LeftArm, Chest, RightArm, Pelvis, LeftThigh, Pelvis, RightThigh };   // what it hangs on
        public static readonly int[] Bone = { 0, 10, 33, 13, 14, 35, 36, 1, 2, 5, 6 };   // the same limbs in the figure's own numbers (Bones.cs of the player's body)

        // ---- Names. A limb has one like a part of the ship, so grips, pulls and throws needn't know the difference

        const ulong Mark = 0xB0D7C0DE51A4;                 // 48 bits: the names of 1,200 parts, which are anything, hit that once in 200 billion ships
        public const int MostBodies = 4095;                // numbers in one ship. After that they begin again, at 1

        public static ulong Name(int body, int limb) { return Mark << 16 | (ulong)(uint)(body & 4095) << 4 | (uint)limb; }
        public static bool Is(ulong name) { return name >> 16 == Mark && (name & 15) < Count; }
        public static int Body(ulong name) { return (int)(name >> 4 & 4095); }
        public static int Limb(ulong name) { return (int)(name & 15); }

        // ---- Pieces. Which limbs: a bit for each. joined: a bit for each limb that still hangs on the one above it

        public static bool Has(int limbs, int limb) { return (limbs >> limb & 1) != 0; }

        // The uppermost of them. The piece has its name, for as long as there is something of it: a joint never heals.
        public static int First(int limbs) { for (var i = 0; i < Count; i++) if (Has(limbs, i)) return i; return -1; }

        // Everything that hangs together with this limb.
        public static int With(int limb, int joined)
        {
            var all = 1 << limb;
            for (;;)
            {
                var before = all;
                for (var i = 1; i < Count; i++) if (Has(joined, i)) { var both = 1 << i | 1 << Up[i]; if ((all & both) != 0) all |= both; }
                if (all == before) return all;
            }
        }

        // The joints of a body that has only these limbs: somebody lost an arm and lived on, or it is that arm. A limb whose upper one isn't there hangs on nothing.
        public static int Joints(int limbs) { var joints = 0; for (var i = 1; i < Count; i++) if (Has(limbs, i) && Has(limbs, Up[i])) joints |= 1 << i; return joints; }

        public static int HowMany(int limbs) { var n = 0; for (var i = 0; i < Count; i++) if (Has(limbs, i)) n++; return n; }

        // ---- How a limb is turned against the one above it, in 4 bytes: the three smaller of its four numbers, and which one is missing

        const double Half = 0.70710678118654752; const int Steps = 1022;   // an even number of steps, so that 0 is one of them

        public static uint Pack(Rot turn)
        {
            var r = turn.Unit(); double x = Math.Abs(r.X), y = Math.Abs(r.Y), z = Math.Abs(r.Z), w = Math.Abs(r.W);
            var which = x > y && x > z && x > w ? 0 : y > z && y > w ? 1 : z > w ? 2 : 3;
            var sign = Pick(r, which) < 0 ? -1 : 1; uint bits = 0; var at = 0;
            for (var i = 0; i < 4; i++) if (i != which) { bits |= (uint)Math.Round(Math.Max(0, Math.Min(1, Pick(r, i) * sign / Half / 2 + 0.5)) * Steps) << at; at += 10; }
            return bits | (uint)which << 30;
        }

        // Whatever the bits are, it is a turn.
        public static Rot Unpack(uint bits)
        {
            var which = (int)(bits >> 30); double a = Value(bits), b = Value(bits >> 10), c = Value(bits >> 20), most = Math.Sqrt(Math.Max(0, 1 - a * a - b * b - c * c));
            return (which == 0 ? new Rot(most, a, b, c) : which == 1 ? new Rot(a, most, b, c) : which == 2 ? new Rot(a, b, most, c) : new Rot(a, b, c, most)).Unit();
        }

        static double Value(uint bits) { return ((double)(bits & 1023) / Steps - 0.5) * 2 * Half; }
        static double Pick(Rot r, int i) { return i == 0 ? r.X : i == 1 ? r.Y : i == 2 ? r.Z : r.W; }
    }

    // What a body is made of. From the figure's own bones, so the same on every PC.
    public sealed class Build
    {
        public readonly Vec[] Joint = new Vec[Limbs.Count];   // where a limb hangs, seen from the one above it
        public readonly Vec[] Middle = new Vec[Limbs.Count];  // where its weight is, seen from its own joint
        public readonly float[] Mass = { 16, 30, 8, 4, 4, 4, 4, 12, 9, 12, 9 };   // kg, from player-rig.md
    }

    // From the bends to where every limb is. The joints are always closed that way, whatever got lost on the way here.
    public sealed class Limp
    {
        public readonly Vec[] At = new Vec[Limbs.Count];   // of each limb's joint, seen from the uppermost limb
        public readonly Rot[] Turn = new Rot[Limbs.Count];

        public void Bend(Build build, int limbs, Rot[] bends)
        {
            var first = Limbs.First(limbs);
            if (first < 0) return;
            At[first] = new Vec(); Turn[first] = Sums.Straight;
            for (var i = first + 1; i < Limbs.Count; i++)
            {
                if (!Limbs.Has(limbs, i)) continue;
                var up = Limbs.Up[i];
                At[i] = At[up].Add(Turn[up].Of(build.Joint[i])); Turn[i] = (Turn[up] * bends[i]).Unit();
            }
        }

        // The middle of the weight of these limbs, seen from the uppermost limb. After Bend, of those or of more. The messages are about this
        // point: while nothing touches a body it flies straight, however much the limbs swing around it.
        public Vec Middle(Build build, int limbs)
        {
            var sum = new Vec(); double mass = 0;
            for (var i = 0; i < Limbs.Count; i++) if (Limbs.Has(limbs, i)) { sum = sum.Add(At[i].Add(Turn[i].Of(build.Middle[i])).Times(build.Mass[i])); mass += build.Mass[i]; }
            return mass > 0 ? sum.Times(1 / mass) : sum;
        }

        // A limb that another PC moves stays an ordinary body, and is given a speed in every physics step, as a part is (Follower, N2). from, to: where
        // its weight should be now, and one step later. at: where it is.
        public static void Steer(Vec from, Rot fromTurn, Vec to, Rot toTurn, Vec at, Rot turn, out Vec speed, out Vec spin, double most = Follower.Fastest)
        {
            speed = to.Minus(from).Times(1 / Stance.Step).Add(from.Minus(at).Times(Follower.Pull).AtMost(most));
            spin = fromTurn.To(toTurn).Times(1 / Stance.Step).Add(turn.To(fromTurn).Times(Follower.Pull).AtMost(most));
        }

        // What a blast adds to the speed of one limb. speed: right where it is, less further away, nothing at reach. Speeds and not the game's
        // forces: those are for things of any weight, and a forearm would fly off at 28 times the speed of a whole body.
        public static Vec Blown(Vec limb, Vec at, double speed, double reach)
        {
            var away = limb.Minus(at); var far = away.Size();
            return far >= reach ? new Vec() : far < 0.01 ? new Vec(0, (float)speed, 0) : away.Times(speed * (1 - far / reach) / far);
        }
    }

    // On the PC that moves it: what one other PC knows of how a piece is bent.
    public sealed class Bending
    {
        public const double Off = 0.035, Often = 0.5;      // radians: 2 degrees, 2 cm at a boot. And seconds: less than that is only said this often
        public const double Again = 2;                     // seconds: and all of it this often in any case, until the body rests. Somebody may have missed the last word twice
        const int Repeats = 1;                             // more packets that say it too

        readonly uint[] mTold = new uint[Limbs.Count];
        int mLimbs, mRepeat;
        public double Time { get; private set; }           // when it was last told

        public bool Look(int limbs, uint[] now, double time)
        {
            if ((limbs & (limbs - 1)) == 0) return false;  // a single limb has nothing to bend
            var same = true; double most = 0;
            for (var i = Limbs.First(limbs) + 1; i < Limbs.Count; i++)
                if (Limbs.Has(limbs, i) && now[i] != mTold[i]) { same = false; most = Math.Max(most, Limbs.Unpack(mTold[i]).To(Limbs.Unpack(now[i])).Size()); }
            if (limbs != mLimbs || most > Off) mRepeat = Repeats + 1;
            return mRepeat > 0 || time - Time > (same ? Again : Often);
        }

        public void Tell(int limbs, uint[] now, double time)
        {
            Array.Copy(now, mTold, mTold.Length); mLimbs = limbs; Time = time;
            if (mRepeat > 0) mRepeat--;
        }

        public void Forget() { mLimbs = mRepeat = 0; }
    }

    // On the others: how each limb was bent at any moment a little while ago. One for a whole body. A cut changes nothing in here: how a
    // forearm is bent against its arm stays true, and what has come off just isn't asked about any more.
    public sealed class Bends
    {
        public const double Blend = 0.08;                  // seconds: from one bend to the next. The PC that moves it looks every 0.04 s, so until then it was as before
        const int Most = 16;                               // 0.6 s of swinging: somebody with a bad connection is shown up to 0.5 s late (Timeline.Worst)

        struct Set { public double Time; public Rot Turn; }

        readonly Set[] mSets = new Set[Limbs.Count * Most];
        readonly int[] mCount = new int[Limbs.Count];

        public void Add(int limb, double time, Rot turn)
        {
            var at = limb * Most; var count = mCount[limb];
            if (count > 0 && time <= mSets[at + count - 1].Time) return;
            if (count == Most) { Array.Copy(mSets, at + 1, mSets, at, Most - 1); count--; }
            mSets[at + count] = new Set { Time = time, Turn = turn };
            mCount[limb] = count + 1;
        }

        // This PC moves it, and it is bent like this. First when it takes it over: what the others said about it is over. And again when it gives
        // it away: the next one's word about it can be here by then, and stays.
        public void Here(int limb, double time, Rot turn, bool takes)
        {
            var at = limb * Most; var count = mCount[limb];
            if (takes || count == 0) mCount[limb] = 1;
            else if (count > 1 && mSets[at + 1].Time <= time) { Array.Copy(mSets, at + 1, mSets, at, count - 1); mCount[limb] = count - 1; return; }
            mSets[at] = new Set { Time = time, Turn = turn };
        }

        // The clock of the PC that says it was put back to this moment, or somebody with an earlier one says it from now on (Course.Again).
        public void Again(int limb, double time)
        {
            var at = limb * Most; var count = mCount[limb]; if (count == 0) return;
            var last = mSets[at + count - 1]; last.Time = Math.Min(last.Time, time - Stance.Step); mSets[at] = last; mCount[limb] = 1;
        }

        public double Newest(int limb) { return mCount[limb] > 0 ? mSets[limb * Most + mCount[limb] - 1].Time : double.MinValue; }

        // How it was bent when somebody died. What the PC that moves it says can be here already, for a later moment.
        public void Before(int limb, double time, Rot turn)
        {
            var at = limb * Most; var count = mCount[limb];
            if (count == Most || (count > 0 && mSets[at].Time <= time)) return;
            Array.Copy(mSets, at, mSets, at + 1, count);
            mSets[at] = new Set { Time = time, Turn = turn }; mCount[limb] = count + 1;
        }

        public Rot At(int limb, double time)
        {
            var at = limb * Most; var i = mCount[limb] - 1;
            if (i < 0) return Sums.Straight;
            while (i > 0 && mSets[at + i].Time > time) i--;
            var a = mSets[at + i];
            if (time <= a.Time || i + 1 == mCount[limb]) return a.Turn;
            var b = mSets[at + i + 1]; var from = Math.Max(a.Time, b.Time - Blend);
            return time <= from ? a.Turn : a.Turn.Turned(a.Turn.To(b.Turn).Times((time - from) / (b.Time - from)));
        }

        public void At(double time, Rot[] bends) { for (var i = 0; i < Limbs.Count; i++) bends[i] = At(i, time); }
    }

    // When a drifting body calms down, and when it lies still. On the PC that moves it, for each piece.
    public sealed class Calming
    {
        public const double Untouched = 5, Still = 0.2;    // seconds. And 0.3 more until it is said for certain (Telling.Settles): half a second in all, as in the design
        public const double SlowMove = 0.02, SlowTurn = 0.1, Knock = 0.1;   // m/s, rad/s; and m/s that its middle is off in one look from what the drag leaves of it: limbs can't do that, so something touched it

        double mTouched = double.MinValue, mMoved, mLast; Vec mSpeed; bool mLooked;
        public bool Calm { get; private set; }             // the drag is LateDrag
        public bool Rests { get; private set; }

        // speed: of its middle. fastest, turns: of whichever limb moves most.
        public void Look(double now, Vec speed, double fastest, double turns, bool gripped)
        {
            var kept = Math.Pow(1 - (Calm ? Limbs.LateDrag : Stance.PartDrag) * Stance.Step, (now - mLast) / Stance.Step);   // or the higher drag itself would look like a touch, above 2.5 m/s
            if (!mLooked || gripped || speed.Minus(mSpeed.Times(kept)).Size() > Knock) mTouched = now;
            if (!mLooked || gripped || fastest > SlowMove || turns > SlowTurn) mMoved = now;
            mSpeed = speed; mLast = now; mLooked = true;
            Calm = now - mTouched > Untouched; Rests = now - mMoved > Still;
        }

        public void Again() { mLooked = Calm = Rests = false; }   // it is this PC's from here on
    }

    // On the others: makes the limbs of one piece go where it is shown. As Follower (N2) does it with one body, and with its numbers. But these
    // hang together. So what is still shown differently is kept as bends as well, and the joints stay closed while it fades.
    public sealed class LimpFollower
    {
        public const double Held = 1;                      // seconds that it has been lying still by now: a limb that isn't there yet is held by something, such as a joint at its limit, and stays as it is

        // One limb. At: of its joint. Speed, Spin: of its middle.
        public struct Limb { public Vec At; public Rot Turn; public Vec Speed, Spin; }

        public readonly Course Course = new Course();
        public readonly Limb[] Given = new Limb[Limbs.Count];   // the answer. At and Turn: only for Put
        public bool Fresh;                                 // the figure is new and nobody has seen it: it is put where it belongs, and not steered there
        public double Missing { get; private set; }        // metres from where it should be, of whichever limb that is most. For the log
        public bool Ghost { get { return mBlocked.Ghost; } }    // it should go through this player now. It touches nothing else
        public int Ghosts { get { return mBlocked.Ghosts; } }
        public int Puts, Hits;

        readonly Build mBuild; readonly Bends mBends; readonly List<int> mJoined; readonly int mFirst;
        readonly Limp mLimp = new Limp(); readonly Blocked mBlocked = new Blocked();
        readonly Rot[] mOff = new Rot[Limbs.Count];        // how far each limb is shown from how it should be bent
        readonly Rot[] mPath = new Rot[Limbs.Count], mSum = new Rot[Limbs.Count], mOther = new Rot[Limbs.Count];
        readonly Vec[] mFrom = new Vec[Limbs.Count], mTo = new Vec[Limbs.Count]; readonly Rot[] mFromTurn = new Rot[Limbs.Count], mToTurn = new Rot[Limbs.Count];
        bool mStarted, mGave; double mAt, mSoft, mStill = -1;   // mAt: the moment that was shown last, and mPath is of that

        // bends, joined: the whole body's: which joints held when it died, and after each cut. first: the uppermost limb of this piece.
        public LimpFollower(Build build, Bends bends, List<int> joined, int first)
        {
            mBuild = build; mBends = bends; mJoined = joined; mFirst = first; Course.MiddleOf = Middle;
            Straighten();
        }

        void Straighten() { for (var i = 0; i < Limbs.Count; i++) mOff[i] = Sums.Straight; }

        // The path is about the middle of the limbs that hung together at that moment. For a moment after a cut that is more than here.
        Vec Middle(Stance state)
        {
            var limbs = mJoined.Count == 0 ? Limbs.All : Limbs.With(mFirst, mJoined[Math.Max(0, Math.Min(mJoined.Count - 1, state.Shape))]);
            mBends.At(state.Time, mOther); mLimp.Bend(mBuild, limbs, mOther); return mLimp.Middle(mBuild, limbs);
        }

        // What is known about the bends has changed: call it right then. What is shown stays, and the difference fades.
        public void Bent()
        {
            if (!mStarted) return;
            Bent(mAt); Course.Bent();
        }

        void Bent(double time) { for (var i = mFirst + 1; i < Limbs.Count; i++) { var now = mBends.At(i, time); mOff[i] = (mOff[i] * mPath[i] * now.Back).Unit(); mPath[i] = now; } }

        // Before each physics step. limbs: which hang together here. now: how physics has them. The others: as in Follower.Step.
        public Follower.What Step(int limbs, Limb[] now, double playback, double heard, double game, bool player)
        {
            var made = mJoined.Count - 1; Stance here, next;
            Course.Follows(playback);
            if (!Course.At(playback, heard, made, out here)) { Stop(); return Follower.What.Free; }
            if (mStarted && Math.Abs(playback - mAt) > Course.Skip) Bent(playback);
            if (!mStarted)                                 // it goes on from how it is here
            {
                Straighten(); mBends.At(playback, mPath); mStarted = true; mGave = false; mStill = -1; mBlocked.Start(game);
                if (!Fresh)
                {
                    Course.From(now[mFirst].At, now[mFirst].Turn, here);
                    for (var i = mFirst + 1; i < Limbs.Count; i++) if (Limbs.Has(limbs, i)) mOff[i] = (now[Limbs.Up[i]].Turn.Back * now[i].Turn * mPath[i].Back).Unit();
                }
            }
            var put = Fresh || now[mFirst].At.Minus(here.Named).Size() > Follower.Put;
            if (put) { Course.NoFade(); Straighten(); mGave = false; mBlocked.Start(game); Fresh = false; Puts++; }

            Pose(limbs, here, mFrom, mFromTurn);
            var fastest = player ? Follower.NextToPlayer : Course.FadeFastest; var bent = 0.0;
            Course.Fade(Stance.Step, fastest);
            for (var i = mFirst + 1; i < Limbs.Count; i++) if (Limbs.Has(limbs, i)) { mOff[i] = Course.Less(mOff[i], Stance.Step, fastest); bent = Math.Max(bent, Sums.Straight.To(mOff[i]).Size()); }
            if (!Course.At(playback + Stance.Step, heard, made, out next) || next.Named.Minus(here.Named).Size() > Follower.Put) next = here;   // put elsewhere on its own PC: the next step puts it here too
            Pose(limbs, next, mTo, mToTurn);

            var hit = false; if (mGave) for (var i = mFirst; i < Limbs.Count; i++) if (Limbs.Has(limbs, i) && now[i].Speed.Minus(Given[i].Speed).Size() > Follower.Hit) hit = true;
            if (hit) { mSoft = game + Follower.SoftFor; Hits++; }
            var most = player && !Ghost ? Follower.NextToPlayer : Follower.Fastest; var turned = 0.0; Missing = 0;
            for (var i = mFirst; i < Limbs.Count; i++)
            {
                if (!Limbs.Has(limbs, i)) continue;
                var limb = now[i]; if (put) { limb.At = mFrom[i]; limb.Turn = mFromTurn[i]; }
                Vec middle = mBuild.Middle[i], from = mFrom[i].Add(mFromTurn[i].Of(middle)), to = mTo[i].Add(mToTurn[i].Of(middle)), at = limb.At.Add(limb.Turn.Of(middle)), speed, spin;
                Limp.Steer(from, mFromTurn[i], to, mToTurn[i], at, limb.Turn, out speed, out spin, most);
                Missing = Math.Max(Missing, from.Minus(at).Size()); turned = Math.Max(turned, limb.Turn.To(mFromTurn[i]).Size());
                if (game < mSoft && !Ghost && !put) { speed = limb.Speed.Add(speed.Minus(limb.Speed).AtMost(Follower.SoftSpeed)); spin = limb.Spin.Add(spin.Minus(limb.Spin).AtMost(Follower.SoftSpin)); }
                limb.Speed = speed; limb.Spin = spin; Given[i] = limb;
            }
            mGave = true; mBlocked.Look(Missing, game);
            if (put) return Follower.What.Put;

            // It lies still, and everything that is known has been shown. A knock that came in for a little later wakes nobody any more once it sleeps.
            var still = here.Still && next.Still && Course.Newest.Time <= playback && Course.Off.Size() < Follower.Near && Sums.Straight.To(Course.OffTurn).Size() < Follower.NearTurn && bent < Follower.NearTurn;
            for (var i = mFirst + 1; still && i < Limbs.Count; i++) if (Limbs.Has(limbs, i) && mBends.Newest(i) > playback) still = false;
            if (!still) { mStill = -1; return Follower.What.Steer; }
            if (mStill < 0) mStill = game;
            if ((Missing > Follower.Near || turned > Follower.NearTurn) && game - mStill < Held) return Follower.What.Steer;
            mGave = false; mStill = -1; mBlocked.Start(game); return Follower.What.Rest;   // whatever moves it after this: it goes back
        }

        // Where each limb's joint is shown at that moment. From the uppermost down, so that every joint is closed.
        void Pose(int limbs, Stance state, Vec[] places, Rot[] turns)
        {
            mAt = state.Time; mBends.At(mAt, mPath);
            for (var i = mFirst + 1; i < Limbs.Count; i++) mSum[i] = (mOff[i] * mPath[i]).Unit();
            mLimp.Bend(mBuild, limbs, mSum); var at = state.Named.Add(Course.Off); var turn = (Course.OffTurn * state.Turn).Unit();
            for (var i = mFirst; i < Limbs.Count; i++) if (Limbs.Has(limbs, i)) { places[i] = at.Add(turn.Of(mLimp.At[i])); turns[i] = (turn * mLimp.Turn[i]).Unit(); }
        }

        // It isn't followed any more. The next time, it starts from how it is then.
        public void Stop() { mStarted = mGave = false; mSoft = 0; mStill = -1; mBlocked.Stop(); }
    }
}
