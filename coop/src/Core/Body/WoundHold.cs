// What a living player's body does about its wounds, from the news of one until it is over: it bends round a hole or over what is left of a limb (Flinch.cs), and a hand goes there (Press.cs, StumpHold.cs).
// To find where the hand goes takes longer than a frame has time for. So in the game that runs beside it: the body reacts at once, and the hand follows a moment later.
// All of it comes from the wounds and from which hands are free, so there is nothing to send, and every PC shows the same.
using System;

namespace ShipCoop
{
    public sealed class WoundHold
    {
        const float Settles = 0.5f;   // seconds that a tool has to be in the hand, or gone from it, before the hold goes by that: a tool that is only changed is away for less
        const float Stale = 1;        // after a longer pause than this nobody flinches any more at a hole that came meanwhile
        const float Gives = 0.5f;     // seconds in which a clip gives up the hands that hold a stump, and gets them back

        public readonly Flinch Flinch;
        public static double Slowest;   // ms that the longest search has taken, for tests
        public int Searches { get; private set; }

        readonly Girth mGirth; readonly Action<Action> mRuns; readonly Action<Exception> mWrong; bool mNoHands;
        Blow? mHole; int mFresh, mHeld; bool mTool, mLeg; float mOther, mGiven; Search mSearch;
        sealed class Search { public int Of; public Press[] Hands; public StumpHold Held; public Exception Wrong; public double Took; public volatile bool Ready; }

        // poses: the clip named Flinch.Poses. stomach: the one named StomachHit.Name; without it a hole in the belly gets the poses, too. girth: of the whole suit. Without the poses or the girth nothing here ever moves. runs: takes a search to another thread; null: at once, on this one. wrong: is told once when a search goes wrong. From then on he only bends.
        public WoundHold(Skeleton body, IBodyMove poses, Girth girth, Action<Action> runs = null, Action<Exception> wrong = null, IBodyMove stomach = null) { Flinch = new Flinch(body, poses, stomach, girth); mGirth = girth; mRuns = runs; mWrong = wrong; }

        public bool Can => mGirth != null && Flinch.Knows;

        // A stinger has just made a hole. at: where it went in, on the suit; along: the beam's way. Both as that bone sees them.
        public void Hole(int bone, P3 at, P3 along) { if (Can) mHole = new Blow { Bone = bone, At = at, Out = mGirth.Surface(bone, at, out _, out var faces) ? faces : -along.Unit, Way = along.Unit }; }

        // The wound with this number has just taken a limb. One that he only still has, as on a figure that is new, isn't said here: he holds it without a jolt.
        public void Lost(int number) { mFresh = number; }

        // The figure wasn't shown for a while. A hole is forgotten; a stump he still holds.
        public void Anew() { mHole = null; if (!Flinch.Holds) Flinch.End(); }

        // Another life: whole again, and somewhere else.
        public void End() { mHole = null; Flinch.End(); }

        // In every frame, with the pose that plays: it is changed. tool: one that points where he looks is in the right hand. stumps: as they are now. motion: his. hands, leftFree: as BodyClips.Hands and LeftFree, how far that pose has the hands to itself, and how much of it is only for changing the tool.
        public void Step(BodyFeel feel, float seconds, bool used, Q4 view, bool tool, Stumps stumps, BodyMotion motion, BodyPose pose, float hands = 0, float leftFree = 0)
        {
            if (!Can) return; if (seconds > Stale) mHole = null; seconds = Math.Min(seconds, 1); tool &= !stumps.Lost(Bones.RightHand); mOther = tool == mTool ? 0 : mOther + seconds;
            // The last stump that is open is the one to hold, whatever made it that: a cut, a patch kit that closed a later one, a new limb from the kiosk, or a figure that is new. The right hand holds one only without a tool.
            var number = stumps.LastNumber; if (number == 0) { if (Flinch.Holds) Flinch.Closed(); }
            else if (number != mHeld || !Flinch.Holds || (mOther > Settles && stumps.Last.Right)) Holds(feel, tool, stumps, motion, pose);
            if (mHole is Blow hole) { mHole = null; Bends(feel, hole, tool, stumps, motion, pose); }
            if (mSearch != null && mSearch.Ready) Take();
            float gets = 1 - mGiven, right = mLeg ? 1 : gets; Flinch.Step(feel, seconds, used, view, pose, hands * right, (hands - leftFree) * gets, leftFree * right);   // as Into says it
            if (Flinch.Holds) mLeg = Bones.IsLeg(stumps.Last.Bone); mGiven = Math.Max(0, Math.Min(1, mGiven + (Flinch.Holds ? seconds : -seconds) / Gives));
        }

        void Bends(BodyFeel feel, Blow hole, bool tool, Stumps stumps, BodyMotion motion, BodyPose pose)
        {
            // A hand that holds a part or a player counts as free: it keeps that, and comes to the hole once it has let go.
            bool right = !tool && !stumps.Lost(Bones.RightHand), left = !stumps.Lost(Bones.LeftHand); if (!Flinch.Hit(feel, hole, tool, right, left)) return; var girth = motion.Girth = stumps.Left(mGirth);
            if (Flinch.Whole) { mSearch = null; return; }   // its clip knows where the hands go
            var stands = Flinch.Stands(pose, motion, tool); Look(s => s.Hands = Presses.Find(girth, stands, hole, s.Of, right, left));
        }

        void Holds(BodyFeel feel, bool tool, Stumps stumps, BodyMotion motion, BodyPose pose)
        {
            var on = stumps.Last; mHeld = stumps.LastNumber; mTool = tool; mOther = 0; var again = mHeld != mFresh; mFresh = 0; if (!Flinch.Lose(feel, on, tool, again)) return;
            var girth = motion.Girth = stumps.Left(mGirth); var stands = Flinch.Stands(pose, motion, tool, out var drawn); var free = !stumps.Lost(on.Right ? Bones.RightHand : Bones.LeftHand) && !(on.Right && tool);
            Look(s => s.Held = Presses.Hold(girth, stands, drawn, on, s.Of, free));
        }

        // Only the newest search counts. One before it goes on, and nobody asks for what it finds.
        void Look(Action<Search> finds)
        {
            mSearch = null; if (mNoHands) return; var search = mSearch = new Search { Of = Flinch.Number }; Searches++;
            Action work = () =>
            {
                var clock = System.Diagnostics.Stopwatch.StartNew(); try { finds(search); } catch (Exception e) { search.Wrong = e; }
                search.Took = clock.Elapsed.TotalMilliseconds; search.Ready = true;
            };
            if (mRuns == null) work(); else mRuns(work);
        }

        void Take()
        {
            var search = mSearch; mSearch = null; Slowest = Math.Max(Slowest, search.Took);
            if (search.Wrong != null) { mNoHands = true; if (mWrong != null) mWrong(search.Wrong); }
            else if (search.Held != null) Flinch.Lead(search.Of, search.Held); else Flinch.Lead(search.Of, search.Hands);
        }

        // What BodyMotion needs of it, after Step and once the clips have said theirs. A clip that wants the hands at the neck or on the flames doesn't get those that hold a stump.
        public void Into(ref BodyInput now)
        {
            now.RightPress = Flinch.Hand(true); now.LeftPress = Flinch.Hand(false); now.Bows = Flinch.Bows; now.ClipLegs = Math.Max(now.ClipLegs, Flinch.LegsStay);
            if (mLeg) now.LeftFree += (now.ClipHands - now.LeftFree) * mGiven; else { now.ClipHands *= 1 - mGiven; now.LeftFree *= 1 - mGiven; }   // on a leg it is the left one alone, and the other goes on with the clip
        }

        // The very first search takes much longer than any other, as its code has to be made ready. So one of each kind is done beforehand, off the game's own thread.
        public static void Prepare(Girth girth, Skeleton body, IBodyMove poses, IBodyMove stomach = null)
        {
            var feel = new BodyFeel(); var motion = new BodyMotion(body); var stumps = new Stumps(); var hold = new WoundHold(body, poses, girth, null, null, stomach); var pose = new BodyPose(); var before = Slowest;
            void Step() { pose.Copy(body.Standing); hold.Step(feel, 1 / 60f, false, Q4.None, false, stumps, motion, pose); var now = new BodyInput { Seconds = 1 / 60f, View = Q4.None }; hold.Into(ref now); motion.Step(feel, now, pose); }
            hold.Hole(Bones.Spine1, body.SkinTurned[Bones.Spine1].Back * new P3(0, 0.05f, 0.2f), body.SkinTurned[Bones.Spine1].Back * -P3.Ahead); Step(); Step();
            hold.Hole(Bones.Spine2, body.SkinTurned[Bones.Spine2].Back * new P3(0, 0.05f, -0.2f), body.SkinTurned[Bones.Spine2].Back * P3.Ahead); Step(); Step();   // that one gets the poses and a search, whatever the first one got
            stumps.Lose(Bones.LeftKnee, body.From[Bones.LeftFoot] * 0.4f, body.From[Bones.LeftFoot].Unit, 1); hold.Lost(1); Step(); Step(); Slowest = before;
        }
    }
}
