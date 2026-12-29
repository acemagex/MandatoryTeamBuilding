// A hand of somebody who holds another player: the palm lies flat on that suit, the fingers close round an arm, a leg or the edge of the chest plate when there is one under them, and it stays there while both move. Presses.Grab (Press.cs) finds how, once when the hand comes,
// from how both stand and how the holder leans for it (BodyMotion.Reaching). Later it only looks now and then whether that still does: when one of them has turned away under it, the hand goes over to a better place, as it does from one grip to another.
// Such a search takes longer than a frame has time for, so in the game it runs beside it, on a copy of both bodies, and the hand has its place a few frames later.
// It is in one of the two bodies' looks alone. Who holds whom, and where, comes from Grasping.cs.
using System;

namespace ShipCoop
{
    public sealed class Clasp
    {
        const float Looks = 0.7f, Soon = 0.25f, Tired = 2;   // seconds from one look to the next; when there was no way to lie on it: too far away, mostly, and they are being pulled nearer; and when it no longer does, but nothing better was found
        const float Worse = 16, Better = 8;    // by so much it has to have become worse than it was found, and another way has to be better: as Press.Score. So nobody changes a grip that will do
        const float Sinks = 0.03f;             // or metres deeper in one of the two
        const float Nearer = 0.1f, Rests = 0.02f;   // metres: a hold begins at arm's length, and they are drawn together by it. So many nearer than at its last search, and no nearer any more, it looks once whether there is something better now
        const float Strays = 0.04f, Closer = 0.02f; // metres: a place so far beside the spot was the best that a stretched arm could do. Then this much nearer is enough to look again, and the hand goes over to one at the spot if that is any better at all. In run 225 it stayed on the side of the chest plate
        const int First = int.MinValue / 2;    // the numbers of its grips begin here. Those of parts count up from 1

        public Press Is { get; private set; }  // null: it lies on nobody
        public int Times { get; private set; } // how often it has looked for a place
        public static double Slowest;          // ms that the longest search has taken, for tests
        BodyMotion mHeld; int mOf; float mNext, mFar, mWas; Search mSearch; readonly Action<Action> mRuns;

        // Was, Deep: how good what it had was then, and how deep in. Strayed: that was beside the spot, and they are close enough now for a better one. Ready: the other thread is done with it.
        sealed class Search { public Press Found; public Exception Wrong; public float Was = float.MaxValue, Deep; public double Took; public bool Over, Strayed; public volatile bool Ready; }

        // runs: takes the search to another thread. Null: at once, on this one.
        public Clasp(Action<Action> runs = null) { mRuns = runs; }

        public void Off() { Is = null; mHeld = null; mSearch = null; mNext = 0; }

        // Where the hand has to be in this frame. piece: what is left of the held one, or null for all of them. girth: of the suit. bone, at: the spot that is held, as that bone sees it. of: another number for another hold. other: the same player's other hand. False: there is no way to lie on it, or none yet.
        // Throws when a search went wrong.
        public bool On(Girth girth, BodyMotion held, BodyMotion holder, int bone, P3 at, int of, bool right, Clasp other, float seconds, out Grip grip, BodyPiece piece = null)
        {
            grip = default; mNext -= seconds; if (held != mHeld || of != mOf) { Off(); mHeld = held; mOf = of; }
            if (Is != null && piece != null && piece.Holds(Is.Bone, Is.Palm(right)) == 0) { Is = null; mSearch = null; mNext = 0; }   // what it lay on has been cut off
            if (mSearch == null && mNext <= 0) Look(girth, held, holder, bone, at, right, other, piece);
            if (mSearch != null && mSearch.Ready) Take();
            if (Is == null) return false;
            var turned = held.Turned * held.Joints.Turned(Is.Bone); grip = new Grip { On = true, Number = Is.Number, At = held.At(Is.Bone) + turned * Is.At, Turned = true, Turn = turned * Is.Turn, Elbow = Is.Elbow, Fingers = Is.Fingers, Shuts = Is.Wraps > 0 }; return true;
        }

        // Does it need a place, or another one? By itself, as what it hands over would otherwise be a new object in every frame.
        void Look(Girth girth, BodyMotion held, BodyMotion holder, int bone, P3 at, bool right, Clasp other, BodyPiece piece)
        {
            if (other != null && other.mHeld == held && other.mSearch != null) return;   // first the other hand: this one goes beside it, and has to know its new place for that
            mNext = Looks; var search = new Search(); var far = (held.At(bone) + held.Turned * held.Joints.Turned(bone) * at - holder.Eyes).Length; var rests = Math.Abs(far - mWas) < Rests; mWas = far;
            if (Is != null)
            {
                Presses.Still(girth, held.Joints, From(holder, held), Is, right, out search.Was, out search.Deep); search.Over = search.Was > Is.Score + Worse || search.Deep > Is.Deep + Sinks;
                var strays = Is.Off > Strays; search.Strayed = strays && rests && far < mFar - Closer; if (!search.Over && !search.Strayed && !(rests && far < mFar - Nearer)) return;
            }
            mFar = far; mSearch = search; BodyMotion one = held.Twin(), two = holder.Twin(); var number = First + ++Times; var beside = other != null && other.mHeld == held ? other.Is : null;
            Action work = () =>
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                try { search.Found = Presses.Grab(girth, one.Joints, place => two.Reaching(right, one.Place + one.Turned * place, one), bone, at, right, number, beside, piece); } catch (Exception e) { search.Wrong = e; }
                search.Took = clock.Elapsed.TotalMilliseconds; search.Ready = true;
            };
            if (mRuns == null) work(); else mRuns(work);
        }

        void Take()
        {
            var search = mSearch; mSearch = null; Slowest = Math.Max(Slowest, search.Took); if (search.Wrong != null) throw new InvalidOperationException("The search for a hand's place on another player went wrong.", search.Wrong);
            var next = search.Found;
            if (Is == null) { Is = next; if (next == null) mNext = Soon; }
            else if (next != null && (next.Score < search.Was - (search.Strayed && next.Off < Is.Off - Strays / 2 ? 0 : Better) || (next.Score < search.Was && next.Deep < search.Deep - Sinks))) Is = next;
            else if (search.Over) mNext = Tired;
        }

        // The very first search takes about ten times as long as every other one, as its code has to be made ready. So one is done beforehand, off the game's own thread.
        public static void Prepare(Girth girth, Skeleton body)
        {
            var feel = new BodyFeel(); BodyMotion one = new BodyMotion(body), other = new BodyMotion(body); one.Step(feel, new BodyInput { Seconds = 1 / 60f, View = Q4.None }, body.Standing);
            other.Step(feel, new BodyInput { Seconds = 1 / 60f, Eyes = P3.Ahead * 0.9f, View = Q4.About(P3.Up, 180) }, body.Standing); new Clasp().On(girth, other, one, Bones.Spine3, P3.Ahead * 0.2f, 1, true, null, 0, out _);
        }

        // How one body stands, seen from another one's space.
        public static Joints From(BodyMotion one, BodyMotion other)
        {
            var body = one.Joints.Body; var seen = new Joints(body); seen.Pose.Copy(one.Pose); seen.Pose.Turn[Bones.Pelvis] = (other.Turned.Back * one.Turned * one.Pose.Turn[Bones.Pelvis]).Unit;
            seen.Pose.Move = other.Turned.Back * (one.At(Bones.Pelvis) - other.Place) - body.Rest[Bones.Pelvis]; seen.Update(Bones.Pelvis); return seen;
        }
    }
}
