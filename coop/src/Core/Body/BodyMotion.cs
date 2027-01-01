// How a body moves by itself: hips that stay behind the view, legs that trail, a chest that leans, hands that hold on.
// It needs only what is sent already (the view, the thrusters, the tool), so every PC works out the same body, also for its own player.
// Order in each frame: clip, legs, spine, head, lean, hands and feet. Numbers: BodyFeel.cs.
using System;

namespace ShipCoop
{
    // Something a hand or foot is on, in the world.
    public struct Grip
    {
        public bool On;
        public int Number;      // another one for another place: the hand then goes there. While it stays the same, the hand stays on it, however fast that moves
        public P3 At;           // where the wrist or ankle has to be
        public bool Turned;     // and whether it has to stand in a certain way
        public Q4 Turn;
        public P3 Elbow;        // which way the elbow points from the shoulder, as the hips see it. Nothing: down, and a little out
        public Q4[] Fingers;    // how each finger's joints bend. Null: as they are
        public bool Shuts;      // they close round something, so not before the hand is there
    }

    // What a blow came from (Thud.cs), in the world: a place on it, and which way is away from it. Much: 0 to 1, less when that is long ago. Number: another one for another blow.
    // Far: metres from the eyes to it, at the blow. It never comes nearer. Along: a loose part, which goes on with him, or he behind it, so it stays that far away.
    public struct Stop { public float Much, Far; public int Number; public P3 At, Out; public bool Along; }

    // The hull that the body is about to fly into. In: seconds until it gets there, 0 when there is nothing. Out: in the world, away from it. Far: metres that will then be between it and the eyes. Off: metres that it still has to go, straight towards it. Goes: what his eyes will go until then, in the world. Touches: the ball round them is at something hard already, which isn't this.
    public struct Soon { public float In, Far, Off; public P3 Out, Goes; public bool Touches; }

    // The wall that the pack would be in, if there is one (On). At: a place on it, and Out: which way is away from it, both in the world. Corner: the pack's corner that is the deepest in there, in the resting suit.
    public struct Behind { public bool On; public P3 At, Out, Corner; }

    // Is there anything between two places in the world? The first of it that a line from the one to the other meets.
    public delegate bool LineMeets(P3 from, P3 to, out P3 at, out P3 out_);

    // What is left of a lost limb, and the hand that holds it.
    public struct Stump
    {
        public int Bone;        // the one that was cut. 0: none, as nobody loses the pelvis and lives
        public P3 At, Normal;   // its end, as Wound.Stump gives it, and which way that faces. Both as the bone sees them
        public bool Right;      // the right hand holds it, else the left one
    }

    public struct BodyInput
    {
        public float Seconds;           // since the last time
        public P3 Eyes; public Q4 View; // in the world
        public bool Used;               // the body pushes, brakes, rolls, turns level or pulls itself along
        public bool Busy;               // it aims a tool or holds a part
        public bool Tool;               // the right hand holds a tool that points where the player looks
        public float ToolOut;           // degrees that its arm goes out with the trunk, about the line that the tool points along: Rolls has it
        public P3 Pull;                 // which way air pulls the body, in the world: 1 long, or less for a part of the turn. 0: it doesn't
        public Grip RightHand, LeftHand, RightFoot, LeftFoot;
        public float Room;              // metres from the hips straight to the wall that lies below them, towards the feet; 0 means not looked at
        public P3 Wall;                 // which way that is, in the world: against the wall's normal. Nothing: just where the hips point down
        public bool Exact;              // the own body: the eyes stay exactly where the game has them, so no leaning
        public float ClipHands, ClipHead, ClipLegs;   // 0 to 1: how far the clip that plays keeps to itself the hands; the head, and with it spine and legs; the legs alone
        public float LeftFree;          // how much of ClipHands doesn't count for a left hand that has something to hold
        public Stump Stump;             // what a hand is led to, unless that hand has something else to do
        public Press RightPress, LeftPress;   // and the same for a hole. A stump goes first
        public float Bows;              // degrees that the head hangs down on top of where the player looks: not with Exact
        public P3 Nods;                 // and how far it goes on after a blow, as Thud gives it: not with Exact either
        public float Slides;            // metres that the pack has gone down along the back, as Thud and Rolls give it. When the head leans back against the chest it goes down by itself
        public float Stuck;             // 0 to 1: how far the pack can't, as something goes through it and the back alike
        public Stop Stop;               // no arm or leg goes through this
        public Soon Soon;               // and they are out of the way when this comes
        public Behind Behind;           // the pack stays out of this, however slowly he came there: not with Exact

        // The same rule on every PC, for others and for oneself.
        public static bool Uses(Push push)
        {
            return (push & (Push.Forward | Push.Back | Push.Up | Push.Down | Push.Left | Push.Right | Push.Brake | Push.RollLeft | Push.RollRight | Push.Leveling)) != 0;
        }

        // The grapple and the scanner are nearly always in hand, so only using them counts. A cutter or a charge is out to be aimed.
        public static bool Aims(Tool tool, Beam beam, Rope rope)
        {
            return tool == ShipCoop.Tool.Cutter || tool == ShipCoop.Tool.Charge || beam != Beam.None || rope != Rope.None;
        }
    }

    // Which way the hips point. They stay when the view turns, up to a limit, and get back under it when the body is used.
    public sealed class Hips
    {
        const float Fine = 5;       // degrees of the view's turn that are worked out in one go
        const float Settled = 4.74f;   // a spring that never swings back has 5% left after this many of its time constants

        internal static float RollsOn = 2;   // degrees a second: the view still rolls, though the key is let go. The game's roll runs out by itself, for two seconds. Only the test in the game changes it
        const float Overhead = 0.35f;  // how firmly the boots stay on the side where they are when the pull comes from straight above, and either side is as near

        public Q4 Turned { get; private set; }   // in the world
        public P3 Spin { get; private set; }     // degrees a second, about the hips' own axes
        float mDown, mSide, mRoll;               // how far the view is turned away from them
        float mDownSpeed, mSideSpeed, mRollSpeed;
        float mLimit = 180, mBusy, mCatching;
        float mMostDown, mMostUp, mMostSide, mMostRoll;   // the hips' own limits as they are now
        Q4 mView, mUnder;                        // mUnder: the hips without the pull
        float mPitch, mTip, mPitchSpeed, mTipSpeed;   // what the pull adds: degrees about the view's right and about its line
        float mRight, mAhead = 1;                // where it takes the boots, seen from the view

        public Hips() { Turned = mUnder = mView = Q4.None; }

        // The view, seen from the hips.
        public Q4 Away => Turned.Back * mView;
        public float Down => mDown;
        public float Side => mSide;

        public void Reset(Q4 view)
        {
            Turned = mUnder = mView = view.Unit; Spin = new P3(); mPitch = mTip = mPitchSpeed = mTipSpeed = mRight = 0; mAhead = 1;
            mDown = mSide = mRoll = mDownSpeed = mSideSpeed = mRollSpeed = mBusy = mCatching = 0; mLimit = 180;
        }

        // pull: as in BodyInput. The hips go under the view for it, as when the body is used, and the pull tilts them from there. So it looks the same on every PC,
        // whatever the hips did before.
        public void Step(BodyFeel feel, float seconds, Q4 view, bool used, bool busy, P3 pull = default)
        {
            if (seconds <= 0) return;
            var before = Turned; var from = mView; view = view.Unit;
            // In small steps, or a fast turn would come out differently at 30 and at 144 frames a second.
            var steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Q4.Apart(from, view) / Fine, seconds / 0.02f)));
            for (var i = 1; i <= steps; i++) Small(feel, seconds / steps, i == steps ? view : Q4.Mix(from, view, i / (float)steps), used, busy, pull);
            var turn = before.Back * Turned; var angle = turn.Angle;
            Spin = angle < 0.001f ? new P3() : new P3(turn.X, turn.Y, turn.Z).Unit * ((turn.W < 0 ? -1 : 1) * angle / seconds);
        }

        void Small(BodyFeel feel, float seconds, Q4 view, bool used, bool busy, P3 pull)
        {
            var rolls = Math.Abs((mView.Back * view).AngleAbout(P3.Ahead)) > RollsOn * seconds; mView = view; var pulled = pull.Length > 0.001f;
            Split(mUnder.Back * view, out mDown, out mSide, out mRoll);

            // Once they are on their way they stay on it until the view has stopped rolling, or he would end up bent.
            mCatching = used || pulled ? feel.CatchUp * 1.5f : Math.Max(0, mCatching - (rolls ? 0 : seconds));
            if (mCatching > 0)
            {
                var drag = Settled / Math.Max(0.05f, feel.CatchUp);
                Spring(ref mDown, ref mDownSpeed, drag, seconds); Spring(ref mSide, ref mSideSpeed, drag, seconds); Spring(ref mRoll, ref mRollSpeed, drag, seconds);
            }
            else mDownSpeed = mSideSpeed = mRollSpeed = 0;

            mBusy = busy ? feel.BusyAfter : Math.Max(0, mBusy - seconds);
            // The limit closes in on the hips from where they are, so they start at once and don't jump.
            var most = Math.Max(Math.Abs(mDown), Math.Max(Math.Abs(mSide), Math.Abs(mRoll)));
            mLimit = mBusy > 0 ? Math.Max(feel.BusyLimit, Math.Min(mLimit, most) - feel.LimitSpeed * seconds) : 180;

            // One that somebody turns down while playing closes in as slowly, or the hips would jump. A higher one counts at once.
            var by = feel.LimitSpeed * seconds;
            mMostDown = Math.Max(feel.HipsDown, mMostDown - by); mMostUp = Math.Max(feel.HipsUp, mMostUp - by); mMostSide = Math.Max(feel.HipsSide, mMostSide - by); mMostRoll = Math.Max(feel.HipsRoll, mMostRoll - by);
            mDown = Clamp(mDown, -Math.Min(mMostUp, mLimit), Math.Min(mMostDown, mLimit));
            mSide = Clamp(mSide, -Math.Min(mMostSide, mLimit), Math.Min(mMostSide, mLimit));
            mRoll = Clamp(mRoll, -mMostRoll, mMostRoll);
            mUnder = (view * Join(mDown, mSide, mRoll).Back).Unit;

            float pitch = 0, tip = 0; if (pulled) Tilt(feel, view.Back * pull.Unit, Math.Min(1, pull.Length), out pitch, out tip); else { mRight = 0; mAhead = 1; }
            var ease = Settled / Math.Max(0.05f, feel.PullEase);
            mPitch -= pitch; Spring(ref mPitch, ref mPitchSpeed, ease, seconds); mPitch += pitch;
            mTip -= tip; Spring(ref mTip, ref mTipSpeed, ease, seconds); mTip += tip;
            var tilt = new P3(mPitch, 0, mTip); var angle = tilt.Length;
            Turned = angle < 0.001f ? mUnder : (view * Q4.About(tilt * (1 / angle), angle) * view.Back * mUnder).Unit;
        }

        // The shortest way from boots below the view to boots along the pull, as far as it may go. to: the pull, seen from the view.
        void Tilt(BodyFeel feel, P3 to, float much, out float pitch, out float tip)
        {
            pitch = tip = 0; var stay = Overhead * Math.Max(0, to.Y);
            float right = to.X + stay * mRight, ahead = to.Z + stay * mAhead, far = (float)Math.Sqrt(right * right + ahead * ahead);
            if (far < 0.0001f) return;   // straight down: they are there
            mRight = right / far; mAhead = ahead / far;
            float along = feel.PullAhead * mRight, across = feel.PullAside * mAhead;
            var most = mAhead > 0 ? feel.PullAhead * feel.PullAside / Math.Max(0.001f, (float)Math.Sqrt(along * along + across * across)) : feel.PullAside;
            if (mBusy > 0) most = Math.Min(most, feel.BusyLimit);
            var turn = Math.Min(most, (float)(Math.Acos(Math.Max(-1, Math.Min(1, -to.Y))) * 180 / Math.PI)) * much;
            pitch = -turn * mAhead; tip = turn * mRight;
        }

        static float Clamp(float v, float low, float high) { return v < low ? low : v > high ? high : v; }

        // Back to nothing without swinging past it, worked out exactly, so the length of a frame makes no difference.
        internal static void Spring(ref float at, ref float speed, float pull, float seconds)
        {
            var left = (float)Math.Exp(-pull * seconds); var push = (speed + pull * at) * seconds;
            at = (at + push) * left; speed = (speed - pull * push) * left;
        }

        // Where the view points, as a tilt down and to the right, and a roll about its own line. Unlike the usual two angles this has no
        // trouble with looking straight down, where a small move of the mouse would spin the hips right round.
        public static void Split(Q4 turn, out float down, out float side, out float roll)
        {
            roll = turn.AngleAbout(P3.Ahead);
            var tilt = turn * Q4.About(P3.Ahead, -roll);
            var angle = tilt.Angle * (tilt.W < 0 ? -1 : 1); var axis = new P3(tilt.X, tilt.Y, 0).Unit;
            down = axis.X * angle; side = axis.Y * angle;
        }

        public static Q4 Join(float down, float side, float roll)
        {
            var tilt = new P3(down, side, 0); var angle = tilt.Length;
            return (angle < 1e-5f ? Q4.None : Q4.About(tilt * (1 / angle), angle)) * Q4.About(P3.Ahead, roll);
        }
    }

    // Legs that hang from the hips, and come after them.
    public sealed class Legs
    {
        const float Smooth = 0.08f;      // seconds: positions of others arrive a little unevenly
        const float Fastest = 4;         // m/s that still make a difference
        const float Small = 1 / 120f;
        internal const float Heel = 0.08f, Tip = 0.09f, Clear = 0.02f;   // metres: the boot behind the ankle and before the toes' joint, and what stays free under it
        const float Highest = 115;       // degrees from hanging straight down: a thigh in a suit

        // Per leg: ahead or behind, to the side, about its own length, and how far it is folded.
        const int Behind = 0, Aside = 1, Round = 2, Fold = 3, Ways = 4;
        readonly float[] mAt = new float[Ways * 2], mSpeed = new float[Ways * 2];
        P3 mLast, mFast, mSlow;
        int mKnown;                      // 0: nothing, 1: where it was, 2: also how fast it went

        public P3 Speed => mFast;        // of the body, in the world

        public void Reset() { Array.Clear(mAt, 0, mAt.Length); Array.Clear(mSpeed, 0, mSpeed.Length); mKnown = 0; mFast = mSlow = new P3(); }

        // passed: the time since the last step; seconds: as much of it as is worked out. hips: which way they point; spin: how fast they turn, about their own axes.
        // swings: 0 to 1, less while a clip lets them trail. In front of a wall they come up all the same. body: how the clip has them.
        public void Step(BodyFeel feel, float seconds, float passed, P3 at, Q4 hips, P3 spin, float room, P3 wall, float swings, Joints body)
        {
            if (seconds <= 0) return;
            if (mKnown == 0) mLast = at;
            var speed = (at - mLast) * (1 / Math.Max(seconds, passed)); mLast = at;
            if (mKnown == 1) mFast = mSlow = speed;   // it was already going like this, so the legs don't swing for it
            if (mKnown < 2) mKnown++;
            mFast += (speed - mFast) * (1 - (float)Math.Exp(-seconds / Smooth));
            mSlow += (mFast - mSlow) * (1 - (float)Math.Exp(-seconds / Math.Max(0.01f, feel.LegMemory)));
            var ahead = hips.Back * (mFast - mSlow).AtMost(Fastest);   // how much faster the body goes than its legs know

            var to = wall.Length > 0.5f ? hips.Back * wall.Unit : body.Turned(Bones.Pelvis) * -P3.Up;
            if (room > 0) room = Math.Max(0.01f, room - feel.TuckSoon * Math.Max(0, P3.Dot(hips.Back * mFast, to)));   // the boots have to be up by the time they get there
            var behind = Most(feel.SwingAhead * ahead.Z - feel.SwingTurn * spin.X, feel.SwingMost) * swings;
            var aside = Most(-feel.SwingSide * ahead.X - feel.SwingTurn * spin.Z, feel.SwingMost * 0.7f) * swings;
            var round = Most(-feel.SwingTurn * spin.Y, feel.SwingMost * 0.7f) * swings;
            var fold = Most(-feel.FoldUp * ahead.Y, feel.FoldMost) * swings;

            var steps = Math.Max(1, (int)Math.Ceiling(seconds / Small)); var h = seconds / steps;
            for (var leg = 0; leg < 2; leg++)
            {
                var pull = feel.LegSpeed * (leg == 0 ? 1 : 0.88f);   // not quite together
                var high = room > 0 ? High(feel, body, leg) : 0; var tuck = room > 0 ? Tuck(feel, body, leg, room, to, high) : 0; float thigh = behind + high * tuck, knee = fold + feel.TuckKnee * tuck;
                for (var i = 0; i < steps; i++)
                {
                    Swing(leg * Ways + Behind, thigh, pull, feel.LegDamping, h); Swing(leg * Ways + Aside, aside, pull, feel.LegDamping, h);
                    Swing(leg * Ways + Round, round, pull, feel.LegDamping, h); Swing(leg * Ways + Fold, knee, pull, feel.LegDamping, h);
                }
            }
        }

        // How far a wall may bring a thigh up from where the clip has it, in degrees and below 0, as Put turns it. In a suit it stops before the chest.
        static float High(BodyFeel feel, Joints body, int leg)
        {
            var hip = leg == 0 ? Bones.RightHip : Bones.LeftHip; var thigh = body.Turned(Bones.Pelvis).Back * (body.At(hip + 1) - body.At(hip)); var up = (float)Math.Atan2(thigh.Z, -thigh.Y) * Q4.Degrees;
            return Math.Max(feel.TuckThigh, Math.Min(0, up - Highest));
        }

        // How far a leg has to come up for its boot to fit between hips and wall, 0 to 1. to: which way the wall lies, seen from the body. It depends on how the clip has it: a leg that hangs down needs more than one that is drawn up already.
        static float Tuck(BodyFeel feel, Joints body, int leg, float room, P3 to, float high)
        {
            int hip = leg == 0 ? Bones.RightHip : Bones.LeftHip, knee = hip + 1, foot = hip + 2, toe = hip + 3; P3 at = body.At(hip), bend = body.At(knee), thigh = bend - at;
            var stands = body.Body.Rest; P3 heel = body.On(foot, new P3(stands[foot].X, 0, stands[foot].Z - Heel)) - bend, tip = body.On(foot, new P3(stands[toe].X, 0, stands[toe].Z + Tip)) - bend;
            var turned = body.Turned(hip); var bent = body.Pose.Turn[knee].AngleAbout(P3.Right); room -= P3.Dot(at - body.At(Bones.Pelvis), to) + Clear;
            float less = 0, more = 1;
            for (var i = -2; i < 8; i++)   // first not at all, then all the way, then between them
            {
                var much = i == -2 ? 0 : i == -1 ? 1 : (less + more) / 2;
                Q4 up = Q4.About(P3.Right, high * much), fold = turned * Q4.About(P3.Right, BodyPose.Knee(bent, feel.TuckKnee * much)) * turned.Back;
                var fits = P3.Dot(up * (thigh + fold * heel), to) <= room && P3.Dot(up * (thigh + fold * tip), to) <= room;
                if (fits) { if (i == -2) return 0; more = much; } else if (i == -1) return 1; else less = much;
            }
            return more;
        }

        static float Most(float v, float most) { return Math.Max(-most, Math.Min(most, v)); }

        void Swing(int i, float to, float pull, float damping, float h)
        {
            mSpeed[i] += (pull * pull * (to - mAt[i]) - 2 * damping * pull * mSpeed[i]) * h;
            mAt[i] += mSpeed[i] * h;
        }

        // On top of how the clip has them.
        public void Put(Joints body, float much)
        {
            for (var leg = 0; leg < 2; leg++)
            {
                int hip = leg == 0 ? Bones.RightHip : Bones.LeftHip, knee = hip + 1, o = leg * Ways;
                body.Turn(hip, Q4.About(P3.Ahead, mAt[o + Aside] * much) * Q4.About(P3.Up, mAt[o + Round] * much) * Q4.About(P3.Right, mAt[o + Behind] * much));
                var more = BodyPose.Knee(body.Pose.Turn[knee].AngleAbout(P3.Right), mAt[o + Fold] * much);
                body.Pose.Turn[knee] = (Q4.About(P3.Right, more) * body.Pose.Turn[knee]).Unit; body.Update(knee);
            }
        }

        // How they hang when no clip says so.
        public static void Hang(BodyFeel feel, BodyPose pose)
        {
            pose.Turn[Bones.RightHip] = Q4.About(P3.Right, feel.ThighRight); pose.Turn[Bones.LeftHip] = Q4.About(P3.Right, feel.ThighLeft);
            pose.Turn[Bones.RightKnee] = Q4.About(P3.Right, feel.KneeRight); pose.Turn[Bones.LeftKnee] = Q4.About(P3.Right, feel.KneeLeft);
            pose.Turn[Bones.RightFoot] = pose.Turn[Bones.LeftFoot] = Q4.About(P3.Right, feel.FootDown);
        }
    }

    // One player's whole body. Step it once in each frame, then read Pose, Place and Turned, or ask At for a joint in the world.
    public sealed class BodyMotion
    {
        const float Jump = 3, Fastest = 30;   // further than this many metres, and as many more a second: not a movement, but a new life or another ship
        const float Creeps = 0.2f;         // m/s: slower than this one can't tell which way a body goes
        const float Palm = 0.085f, Press = 0.036f;   // metres from the wrist to the middle of the palm, and from the palm's bones to its skin
        const float InLine = 20;           // degrees, for Enough
        static readonly float sInLine = (float)Math.Cos(InLine / Q4.Degrees), sRunsOut = Q4.Degrees / (float)Math.Sin(InLine / Q4.Degrees);
        static readonly P3 sElbow = new P3(0.26f, 0.09f, 0.36f), sElbowLeg = new P3(0.45f, -0.18f, 0.30f);   // from the upper chest, for the right hand: where its elbow heads for while it lies on the stump of an arm, or of a leg. With the elbow down, as for other grips, the forearm would go through the belly
        static readonly int[] sSpine = { Bones.Spine1, Bones.Spine2, Bones.Spine3 }, sNeck = { Bones.Neck1, Bones.Neck2, Bones.Head };

        public Girth Girth;                       // how far out the suit goes, once somebody has made it: a hand on its way to a hole then goes round the body
        public readonly Joints Joints;
        public readonly Hips Hips = new Hips();
        public BodyPose Pose => Joints.Pose;
        public P3 Place { get; private set; }     // of the body's own space, in the world
        public Q4 Turned => Hips.Turned;

        // The arm that holds a tool, for a view straight ahead: elbow and hand seen from the shoulder, and how the hand stands.
        // The places are those of the clip tool_ready: this takes the arm over from switch_tool, which ends there, and from any other place the tool would slide. A test compares them.
        // 2 cm further in or back, and the grapple or the cutter is in the chest: the lines SWITCH of run 130.
        public static readonly P3 ToolElbow = new P3(0.165f, -0.271f, 0.070f), ToolHand = new P3(0.123f, -0.240f, 0.286f);
        public readonly Q4 ToolTurn;

        readonly Legs mLegs = new Legs();
        readonly Hold[] mHolds = { new Hold(Bones.RightShoulder), new Hold(Bones.LeftShoulder), new Hold(Bones.RightHip), new Hold(Bones.LeftHip) };
        float mTool; Turning mToolRound;
        Push mAgainst;       // the push that braking looks like, while it lasts
        P3 mEyes, mMoved;    // mMoved: how far leaning has moved the whole body in this frame, seen from itself
        bool mKnown;

        // Which way round a hand goes on its two blends in Put, from the last frame.
        struct Turning { public Q4 There, Stands; }

        sealed class Hold
        {
            // On the way from one grip to another: how long that takes and how much of the time is over, how far it was, and from where. Fresh: it has begun in this frame. Turned: how the hand stood then.
            // Leaned: how far it was to a stump once the body had leaned, which takes that along. The body leans by the one, and the hand goes by the other.
            public bool Fresh; public float Takes = 1, Gone = 1; public P3 Way, Leaned, Came; public Q4 Turns = Q4.None; public Q4? Turned;
            public float Left => 1 - Gone * Gone * (3 - 2 * Gone);
            public readonly int First;
            public float Much; public P3 At; public Q4 Turn; public float Stands;   // seen from the body. Stands: how far the hand stands as Turn says; a held part doesn't say how
            public int Number; public bool On; public P3 Off; public Q4 Aside = Q4.None;   // Off, Aside: how far it still is from the grip it goes over to
            public bool Slow;               // it comes from a stump or goes to one: then all of it goes at that pace
            public Turning Round;           // which way round the hand turns as it goes to a grip
            public float Free = 1;          // less while a clip needs the hand
            public float Ease; public readonly Q4[] Fingers = new Q4[Bones.Fingers]; public float Closed, Shut;   // how long it takes to what it lies on and back; how the fingers lie there, and how far they do. Shut: 0 while fingers that will close round something are still straight
            public Q4? Wrist; public Q4 Bends = Q4.None, Began = Q4.None, Lies = Q4.None;   // for a hole: how the hand stands there as its forearm sees it, how it does now, and how it did when it left the last place. Lies: how it stands there as the body sees it
            public bool Hangs;              // it lies on nothing there, so the hand hangs as the clip has it
            public float Wide, Over;        // how far it keeps clear of the body on its way, and of the other arm
            public P3 Bent, Side;           // which way the elbow pointed when it left the last place, and in the last frame, seen from the upper chest
            public Goes Goes; public P3 Elbow; public float Led;   // Elbow: which way it points, seen from the shoulder, for a hand on a stump. Led: how far it does
            public P3 Points;               // the same for a grip in the world, as in Grip.Elbow
            public Hold(int first) { First = first; }
            public Hold Twin() => (Hold)MemberwiseClone();   // nobody changes its fingers
            public float Leans => Goes == Goes.Chest ? 1 - Led : 1;   // a stump that hangs on the chest comes no nearer by leaning
            public bool Right => First == Bones.RightShoulder || First == Bones.RightHip;
            public bool Hand => First == Bones.RightShoulder || First == Bones.LeftShoulder;
            public float Eased => Much * Much * (3 - 2 * Much) * Free;
        }

        // What a hand or foot goes with once it is there: with the world, or with this body itself.
        enum Goes { World, Chest, Hips }
        struct Goal { public bool On; public int Number; public P3 At; public bool Turned; public Q4 Turn; public Goes Goes; public P3 Elbow; public float Ease; public Q4[] Fingers, Alone; public bool Shuts; public Q4? Wrist; public P3 Lifts; }   // seen from the body. Alone: how the fingers bend when the other hand isn't at the same place. Lifts: so far away from the place it is on its way there and back, so that the fingers don't go through what they are round

        public BodyMotion(Skeleton body)
        {
            Joints = new Joints(body); Place = new P3();
            ToolTurn = ToolPose(body).Turned(Bones.RightHand);
        }

        // The tools' places were found in the stiff suit, whose right forearm Gear bends forward by moving the points themselves. These are its numbers, in the
        // suit's own space: the elbow, and how far everything beyond it turns.
        static readonly P3 sGearElbow = new P3(0.375f, 0.215f, 0.010f), sAhead = new P3(-0.12f, 0, 1);
        static readonly Q4 sGearBend = Q4.Between(new P3(0.05f, -0.23f, 0.045f), sAhead);

        // Standing, the right elbow where it is, the forearm ahead and a little inward, and the glove turned as Gear turns it, so that the tool in it points straight ahead. Only that turn is still used:
        // where the hand is, says ToolHand.
        public static Joints ToolPose(Skeleton body)
        {
            var pose = new Joints(body); pose.Set(body.Standing); var hand = pose.Turned(Bones.RightHand);
            pose.Turn(Bones.RightElbow, Q4.Between(pose.At(Bones.RightHand) - pose.At(Bones.RightElbow), sAhead));
            pose.Put(Bones.RightHand, sGearBend * hand);
            return pose;
        }

        // Puts the right arm of a pose where it holds a tool, for a view straight ahead.
        public void HoldTool(Joints body) { body.Reach(Bones.RightShoulder, body.At(Bones.RightShoulder) + ToolHand, ToolElbow); body.Put(Bones.RightHand, ToolTurn); }

        // Where the suit's own space has to hang on the right hand, so that a tool put in it lies in the glove as it does in the stiff suit. suit: where that space begins in the resting body.
        public static void ToolPlace(Skeleton body, P3 suit, out P3 at, out Q4 turned)
        {
            // Back through Gear's bend to where the point would be with the arm hanging, and from there it goes with the hand.
            var hand = body.SkinTurned[Bones.RightHand].Back; turned = hand * sGearBend.Back;
            at = hand * (suit + sGearElbow - sGearBend.Back * sGearElbow - body.SkinAt[Bones.RightHand]);
        }

        public void Reset() { mKnown = false; }
        public bool Known => mKnown;       // false until the first step: no joint is anywhere yet
        public P3 Eyes => mEyes;           // where they were said to be in the last step: leaning doesn't move them
        public P3 Speed => mLegs.Speed;    // m/s in the world, as it is shown
        public P3 Spin => Hips.Turned * Hips.Spin;   // degrees a second about the axes of the world

        // A joint, or a point fixed to a bone, in the world.
        public P3 At(int bone) { return Place + Turned * Joints.At(bone); }
        public P3 On(int bone, P3 inRest) { return Place + Turned * Joints.On(bone, inRest); }

        // Braking has no move of its own: it is a push against the way the body goes, and looks like that one. Which one is settled when it begins, and changes only when
        // another fits much better, or it would flicker between two. Everything else about a push stays as it is.
        public Push Against(Push push, Q4 view)
        {
            if ((push & Push.Brake) == 0) { mAgainst = Push.None; return push; }
            var by = view.Back * -mLegs.Speed; float x = Math.Abs(by.X), y = Math.Abs(by.Y), z = Math.Abs(by.Z), most = Math.Max(x, Math.Max(y, z));
            var now = mAgainst == Push.Right ? by.X : mAgainst == Push.Left ? -by.X : mAgainst == Push.Up ? by.Y : mAgainst == Push.Down ? -by.Y : mAgainst == Push.Forward ? by.Z : mAgainst == Push.Back ? -by.Z : 0;
            if (most > Creeps && now < most * 0.6f) mAgainst = most == z ? by.Z > 0 ? Push.Forward : Push.Back : most == x ? by.X > 0 ? Push.Right : Push.Left : by.Y > 0 ? Push.Up : Push.Down;
            return push & ~(Push.Brake | Push.Forward | Push.Back | Push.Up | Push.Down | Push.Left | Push.Right) | mAgainst;
        }

        // It is somewhere else all at once.
        public bool Jumps(BodyInput now) => mKnown && (now.Eyes - mEyes).Length > Jump + Fastest * Math.Max(0, now.Seconds);

        // clip: how the body is without any of this, already faded together.
        public void Step(BodyFeel feel, BodyInput now, BodyPose clip)
        {
            var seconds = Math.Max(0, Math.Min(0.25f, now.Seconds));
            var anew = !mKnown || Jumps(now); if (anew)
            {
                mKnown = true; mTool = now.Tool ? 1 : 0; Hips.Reset(now.View); mLegs.Reset();
                foreach (var h in mHolds) h.Much = h.Wide = h.Over = 0; mWall = mWallBefore = mComing = null; mTurns = false; mKept = new P3(); mBehind = new Behind(); mRests = new P3(); mRested = now.Eyes;
            }
            mEyes = now.Eyes; Room(now, seconds);

            Hips.Step(feel, seconds, now.View, now.Used, now.Busy, now.Pull * (1 - Between(now.ClipHead)));   // a clip that has the head has it where the hips are, so they stay under the view
            Joints.Set(clip);
            mLegs.Step(feel, seconds, now.Seconds, now.Eyes, Hips.Turned, Hips.Spin, now.Room, now.Wall, 1 - Between(now.ClipLegs), Joints);
            var ours = 1 - Between(now.ClipHead);   // hands that pat a burning leg must find it where the clip has it
            mLegs.Put(Joints, ours);

            // From hips to view: a part in the spine, the rest in the neck, and the head looks exactly where the player does.
            var view = Hips.Away;
            foreach (var b in sSpine) Joints.Turn(b, view.Part(feel.SpineShare * ours / sSpine.Length));
            var head = Q4.Mix(view, Joints.Turned(Bones.Head), Between(now.ClipHead));
            if (!now.Exact && now.Bows != 0) head = head * Q4.About(P3.Right, now.Bows);
            if (!now.Exact) head = Flinch.Exp(now.Nods) * head;
            Face(feel, head);
            Place = now.Eyes - Turned * Joints.Eyes; mMoved = new P3(); Near(now, seconds);

            mHolds[0].Free = 1 - Between(now.ClipHands); mHolds[1].Free = 1 - Between(now.ClipHands - now.LeftFree);
            for (var i = 0; i < 2; i++) Follows(feel, seconds, i, Wants(feel, now, i == 0));
            Follows(feel, seconds, 2, Seen(now.RightFoot)); Follows(feel, seconds, 3, Seen(now.LeftFoot));
            if (!now.Exact)
            {
                mFeel = feel; mHead = head; mUpright.Copy(Joints.Pose); if (Lean(feel)) Face(feel, head);
                for (var i = 0; i < 2; i++)
                {
                    // The chest has moved, and with it the stump or the hole, and the elbow's spot.
                    var h = mHolds[i]; var goal = Wants(feel, now, i == 0); if (goal.Goes == Goes.World || h.Number != goal.Number) continue;
                    Again(feel, h, goal);
                }
            }

            mTool = Toward(mTool, now.Tool ? 1 : 0, seconds / Math.Max(0.01f, feel.GripEase));
            var tool = mTool * mTool * (3 - 2 * mTool) * mHolds[0].Free * (1 - mHolds[0].Eased);
            var held = view * Q4.About(P3.Ahead, now.ToolOut); if (tool > 0) Put(Bones.RightShoulder, Joints.At(Bones.RightShoulder) + held * ToolHand, held * ToolElbow, tool, 1, held * ToolTurn, ref mToolRound); else mToolRound = new Turning();
            // A hand that holds the other arm comes after it.
            var last = Onto(now.RightPress) ? 0 : Onto(now.LeftPress) ? 1 : -1;
            for (var i = 0; i <= mHolds.Length; i++)
            {
                if (i == last || (i == mHolds.Length && last < 0)) continue; var h = mHolds[i < mHolds.Length ? i : last]; if (h.Eased <= 0) continue;
                if (i == mHolds.Length) { var goal = Wants(feel, now, last == 0); if (goal.Goes != Goes.World && h.Number == goal.Number) Again(feel, h, goal); }
                var bend = h.Hand ? h.Points.Length > 0 ? Joints.Turned(Bones.Pelvis) * h.Points : Joints.Turned(Bones.Spine3) * new P3(h.Right ? 0.45f : -0.45f, -1, -0.3f) : Joints.Turned(Bones.Pelvis) * new P3(h.Right ? 0.2f : -0.2f, 0.2f, 1);
                if (h.Led > 0) bend = P3.Mix(bend.Unit, h.Elbow.Unit, h.Led);
                if (h.Closed > 0) bend = Swings(h, h.At - mMoved * (1 - h.Led), bend, seconds); else h.Side = Joints.Turned(Bones.Spine3).Back * bend;   // kept, as from here it goes on to the first place that the hand lies on
                var ways = Ways(h, i == mHolds.Length && !(last == 0 ? now.RightPress : now.LeftPress).Open, seconds); if (ways) Before(h);   // beyond a stump there is no arm to go round
                Put(h.First, h.At - mMoved * (1 - h.Led), bend, h.Eased, h.Wrist != null ? 0 : h.Stands, h.Turn, ref h.Round);   // what is on the body itself has moved along
                if (ways) Around(h); if (h.Hand) Bends(h);
                if (h.Hand && h.Closed > 0) for (var k = 0; k < Bones.Fingers; k++) { var joint = h.First + 3 + k; Joints.Pose.Turn[joint] = Q4.Mix(Joints.Pose.Turn[joint], Q4.Mix(Q4.None, h.Fingers[k], h.Shut), h.Eased * h.Closed); }
            }
            Stops(now, seconds, tool);
            for (var i = 0; i < mArms.Length; i++) { var first = i < 3 ? Bones.RightShoulder : Bones.LeftShoulder; P3 elbow = Joints.At(first + 1), wrist = Joints.At(first + 2); mArms[i] = i % 3 == 0 ? elbow : i % 3 == 1 ? wrist : wrist + (wrist - elbow).Unit * 0.1f; }
            mNeeds = now.Exact ? 0 : Lowest * Math.Max(0, Math.Min(1, (LeansBack() - Leans) / (LeansFar - Leans))); if (anew) { mRoom = mNeeds; mRoomSpeed = 0; Room(now, 0); }   // who comes into view like that has it there already
        }

        // After a blow, a free arm or a leg that would go on through what struck the body stays on this side of it: it swings back about its shoulder or its hip, and no elbow snaps. One that was in there already comes out little by little.
        // What the blow before that came from goes little by little too, or what lay against it would jump.
        // Face: a place on it. For what is still ahead that is where it really is, and Is has it as if he were there already. New: in its first frame. Pack: how far that was in there then.
        sealed class Wall { public Stop Is; public P3 Face; public bool New; public float For, Goes = 1, Pack; public readonly float[] Past = new float[12]; }
        const float Free = 0.02f, Fingers = 0.19f, Leaves = 0.35f, Fades = 0.25f; Wall mWall, mWallBefore;
        // Arms and boots reach further than the game's own shape for a player, so they would be in the hull before he strikes it. Only that much earlier do they make room, in seconds: sooner it would look as if he saw it coming.
        // Waits: seconds that they wait for the blow when he is there. Its message can be a little late, and it may never come.
        public const float MakesRoom = 0.08f; const float Waits = 0.25f; Wall mComing; float mStays; public bool Sees => mComing != null;
        // Between two walls a limb can have to go from one side of the body to the other at once. No wall turns it faster than this, in degrees a second, unless it goes that fast without one; for a moment it may be inside then.
        const float Whips = 700; static readonly int[] sLimbs = { Bones.RightHip, Bones.LeftHip, Bones.RightShoulder, Bones.LeftShoulder }; readonly Q4[] mFree = new Q4[4], mStopped = new Q4[4]; readonly float[] mMay = new float[4]; bool mTurns;   // without the walls and with them, in the last frame, if there was one
        void Stops(BodyInput now, float seconds, float tool)
        {
            for (var i = 0; i < sLimbs.Length; i++) { var turn = Joints.Pose.Turn[sLimbs[i]]; mMay[i] = mTurns ? Math.Max(Whips * seconds, Q4.Apart(mFree[i], turn)) + 0.01f : 360; mFree[i] = turn; }
            if (mWallBefore != null) Holds(mWallBefore, tool); if (mComing != null) Holds(mComing, tool); if (mWall != null) Holds(mWall, tool); mTurns = true;
            for (var i = 0; i < sLimbs.Length; i++)
            {
                var limb = sLimbs[i]; var by = Q4.Apart(mStopped[i], Joints.Pose.Turn[limb]); if (by > mMay[i]) { Joints.Pose.Turn[limb] = Q4.Mix(mStopped[i], Joints.Pose.Turn[limb], mMay[i] / by); Joints.Update(limb); }
                mStopped[i] = Joints.Pose.Turn[limb];
            }
        }

        // Which walls there are in this frame. And the pack: the game stops the eyes 30 cm from what they strike, and the pack reaches up to 48 cm behind them. So for the others the whole body stays where its pack touches, until the eyes are far enough away. It looks like the pack stopping him, so it needs no time beforehand.
        // Never the own body: its eyes are the player's.
        void Near(BodyInput now, float seconds)
        {
            if (now.Stop.Much > 0 && (mWall == null || mWall.Is.Number != now.Stop.Number)) { mWallBefore = mWall; mWall = new Wall { New = true }; }
            if (mWallBefore != null && (mWallBefore.Goes -= seconds / Fades) <= 0) mWallBefore = null;
            var soon = now.Soon; if (mComing != null && soon.In > 0 && soon.Touches)
            {
                // The look ahead leaves out what the ball round his eyes touches. So in the frame in which he gets to the hull it sees what lies behind it instead, if he would be there within MakesRoom. Taken for the wall, that lets his pack go in one frame, and Rests
                // only makes up for what his eyes have come nearer, and 2.5 cm: at 10 m/s that left 7.4 cm of it in the hull (run 226), however far behind it the next thing was.
                // What he would have to go further into the hull for doesn't count, so a rib beside him doesn't either. What he can slide along the hull to does. His eyes can be a good deal further in for a moment, as the game moves a player by 17 cm in a step
                // at 8.6 m/s, so the wall that he was seen coming to only has to be about here.
                var out_ = mComing.Is.Out; if (Math.Abs(P3.Dot(now.Eyes - mComing.Face, out_) - mComing.Is.Far) < mComing.Is.Far && P3.Dot(soon.Goes, out_) < -0.002f) soon = new Soon { In = 0.001f, Far = mComing.Is.Far, Out = out_ };
            }
            if (soon.In > 0 && soon.In < MakesRoom)
            {
                if (mComing == null || mComing.Goes < 1) mComing = new Wall { For = Leaves, Is = new Stop { Much = mComing == null ? 0 : mComing.Is.Much * Flinch.Smooth(mComing.Goes) } }; mStays = Waits;
                mComing.Is = new Stop { Much = Math.Max(mComing.Is.Much, 1 - Flinch.Smooth(soon.In / MakesRoom)), Out = soon.Out, Far = soon.Far, At = now.Eyes - soon.Out * soon.Far }; mComing.Face = mComing.Is.At - soon.Out * soon.Off;
            }
            else if (mComing != null && (mStays -= seconds) <= 0 && (mComing.Goes -= seconds / Fades) <= 0) mComing = null;
            if (now.Stop.Much <= 0) mWall = null; else { mWall.Is = now.Stop; mWall.Face = now.Stop.At; }

            var free = Place; Keeps(mWallBefore, now.Eyes, now.Exact, seconds); Keeps(mComing, now.Eyes, now.Exact, seconds); Keeps(mWall, now.Eyes, now.Exact, seconds);
            if (!now.Exact) Rests(now, seconds);
            // It goes back to the eyes no faster than this: which walls count can change at once.
            var kept = Place - free; if (kept.Length < mKept.Length) kept = mKept + (kept - mKept).AtMost(Returns * seconds); mKept = kept = kept.AtMost(Farthest); Place = free + kept;
        }

        // The pack's outline in the resting suit, in metres. It is stiff and goes with the chest, and slides down where the helmet would be in it.
        internal static readonly P3[] Pack = { new P3(0.19f, 0.97f, -0.32f), new P3(-0.19f, 0.97f, -0.32f), new P3(0.2f, 1.05f, -0.4f), new P3(-0.2f, 1.05f, -0.4f), new P3(0.18f, 1.13f, -0.41f), new P3(-0.18f, 1.13f, -0.41f), new P3(0.18f, 1.5f, -0.41f), new P3(-0.18f, 1.5f, -0.41f), new P3(0.21f, 1.62f, -0.385f), new P3(-0.21f, 1.62f, -0.385f), new P3(0.18f, 1.665f, -0.335f), new P3(-0.18f, 1.665f, -0.335f) };
        public P3 Slid { get; private set; }   // how far it is from there right now, in the chest's axes
        internal P3 Corner(P3 of) => Joints.On(Bones.Spine3, of + Slid);
        // Somebody who flies ahead leans that way with the chest and still looks there, so the back of the helmet comes down onto the pack. It gives way by how far the head leans back, whatever the reason: a thrust, a look up, a fire. The farthest of this, a blow and a roll counts.
        // Leans, LeansFar: degrees from which on it does, and at which it is all the way down, by so many metres (Lowest), as the bench has it (packs). The floating idle leans by up to 21, a thrust ahead by 35. Eases: 1/s. It comes and goes like the clips do, or it would twitch at each tap of a key. The pose is only known at a frame's end, so it is one frame behind.
        const float Leans = 21.5f, LeansFar = 36, Lowest = 0.06f, Eases = 8; float mRoom, mRoomSpeed, mNeeds;
        void Room(BodyInput now, float seconds)
        {
            mRoom -= mNeeds; Hips.Spring(ref mRoom, ref mRoomSpeed, Eases, seconds); mRoom += mNeeds; if (mNeeds == 0 && Math.Abs(mRoom) < 1e-5f) mRoom = mRoomSpeed = 0;
            Slid = Joints.Body.SkinTurned[Bones.Spine3].Back * P3.Up * (-Math.Max(now.Slides, mRoom) * (1 - now.Stuck));
        }
        float LeansBack()
        {
            var stood = Joints.Body.SkinTurned; var up = (Joints.Turned(Bones.Spine3) * stood[Bones.Spine3].Back).Back * (Joints.Turned(Bones.Head) * stood[Bones.Head].Back * P3.Up); return (float)Math.Atan2(-up.Z, up.Y) * Q4.Degrees;
        }
        const float Returns = 1.5f, Farthest = 0.5f; P3 mKept;   // m/s; metres: floating at a wall that slants by 15 degrees towards his feet he needs 43 of these, and folded over after a hard push up to 39; and how far it was kept away from the eyes in the last frame

        void Keeps(Wall wall, P3 eyes, bool own, float seconds)
        {
            if (wall == null) return; if (!wall.New) wall.For += seconds;
            // Who flew into a loose part drifts on behind it, through the place where they met: a wall that stayed there would throw all his limbs back.
            P3 Along(P3 at) { var off = P3.Dot(eyes - at, wall.Is.Out); return wall.Is.Along || off < wall.Is.Far ? at + wall.Is.Out * (off - wall.Is.Far) : at; }
            wall.Is.At = Along(wall.Is.At); wall.Face = Along(wall.Face); if (own) return;
            var deep = 0f; foreach (var p in Pack) deep = Math.Max(deep, P3.Dot(wall.Face - Place - Turned * Corner(p), wall.Is.Out)); if (wall.New) wall.Pack = deep;
            deep -= wall.Pack * (1 - Flinch.Smooth(wall.For / Leaves)); if (deep <= 0) return;   // one that nobody saw coming lets him out little by little
            Place += wall.Is.Out * (deep * Flinch.Smooth(wall.Goes) * (wall == mComing ? 1 : wall.Is.Much) * (1 - Flinch.Smooth(((Turned.Back * wall.Is.Out).Y - 0.3f) / 0.4f)));   // below the feet all of him would have to go up
        }

        // Somebody who only leans against a wall, or touches it slowly, never gets a blow. The wall is remembered as a place in the world: while his eyes shake a little, his body stays where it is.
        // One that is seen in one frame and not in the next, as at an edge, still counts for a moment (Waits), and the nearer of two does. What comes or goes at once moves him no faster than this, in m/s.
        const float Gives = 1.5f, Settles = 0.6f; Behind mBehind; P3 mRested, mRests; float mSeen;
        void Rests(BodyInput now, float seconds)
        {
            float deep = Deep(mBehind, Place, out var way), seen = Deep(now.Behind, Place, out var other); mSeen -= seconds;
            if (seen >= deep - 0.005f || mSeen <= 0) { deep = seen; way = other; mSeen = Waits; mBehind = now.Behind; }
            if (way.Length < 0.5f) way = mRests.Unit;   // no wall any more: back the way he came. What is left from another wall goes back by itself
            var rest = P3.Dot(mRests, way); var aside = mRests - way * rest;
            // What his eyes have moved doesn't count as his body moving.
            var closer = deep > 0 ? P3.Dot(mRested - now.Eyes, mBehind.Out) / P3.Dot(way, mBehind.Out) : 0; mRested = now.Eyes;
            var still = Math.Max(Math.Min(rest, deep), Math.Min(Math.Max(rest, deep), rest + closer)); rest = Toward(still, deep, (deep > still ? Gives : Settles) * seconds);
            mRests = way * rest + aside.Unit * Math.Max(0, aside.Length - Settles * seconds); Place += mRests;
        }

        // How far the body would have to go to have that corner out of it, and which way: straight away from the wall, but level with his hips, as his eyes stay where they are. So turning round at a wall moves him little by little.
        // The more a wall slants under or over him, the further that is, and from 30 degrees on it counts less and less: from 58 on he would only be lifted.
        // By the hips, and not by the chest: that one leans ahead by itself, by 21 degrees while he floats and more when he thrusts or looks down. Seen from there a wall at 15 degrees would be one at 36, and the way out of it 7 cm longer.
        const float Slants = 0.5f, Lies = 0.85f;
        float Deep(Behind it, P3 place, out P3 way)
        {
            way = new P3(); if (!it.On) return 0; var up = Turned * P3.Up; float slants = P3.Dot(it.Out, up); var level = it.Out - up * slants; var across = level.Length; if (across < 0.1f) return 0;
            way = level * (1 / across); return Math.Max(0, P3.Dot(it.At - place - Turned * Corner(it.Corner), it.Out) / across) * (1 - Flinch.Smooth((Math.Abs(slants) - Slants) / (Lies - Slants)));
        }

        // What the pack would be in with the body at these eyes, in the last frame's pose. It looks from the eyes to each corner of the pack: they are never in a wall themselves, and a line that starts in one doesn't see it.
        public Behind Rear(P3 eyes, LineMeets meets)
        {
            var found = new Behind(); var most = 0f; var place = eyes - Turned * Joints.Eyes;
            foreach (var corner in Pack) { if (!meets(eyes, place + Turned * Corner(corner), out var at, out var out_)) continue; var one = new Behind { On = true, At = at, Out = out_, Corner = corner }; var deep = Deep(one, place, out _); if (deep > most) { most = deep; found = one; } }
            return found;
        }

        void Holds(Wall wall, float tool)
        {
            P3 at = Turned.Back * (wall.Is.At - Place), away = (Turned.Back * wall.Is.Out).Unit; var lets = 1 - Flinch.Smooth(wall.For / Leaves); var much = wall.Is.Much * Flinch.Smooth(wall.Goes); var fresh = wall.New; wall.New = false;
            // How far a point is in there, beyond what it still may be. thick: what is round it.
            float Past(int which, P3 spot, float thick) { var deep = P3.Dot(at - spot, away) + thick + Free; if (fresh) wall.Past[which] = Math.Max(0, deep); return Math.Max(0, deep - wall.Past[which] * lets) * much; }
            // Turns a limb about its first joint until that point of it has come back so far. One that points straight at the wall goes down. leans: where it goes besides, for each metre that it comes back.
            void Back(int first, P3 spot, float by, P3 leans = default)
            {
                if (by <= 0) return; var limb = spot - Joints.At(first); float length = limb.Length, far = Math.Min(length * 0.98f, P3.Dot(limb, away) + by);
                Joints.Turn(first, Q4.Between(limb, (limb.Across(away) + (P3.Ahead * 0.3f - P3.Up).Across(away) * 0.02f + leans.Across(away) * by).Unit * (float)Math.Sqrt(Math.Max(0, length * length - far * far)) + away * far));
            }
            for (var i = 0; i < 2; i++)
            {
                int hip = i == 0 ? Bones.RightHip : Bones.LeftHip, shoulder = i == 0 ? Bones.RightShoulder : Bones.LeftShoulder, foot = hip + 2, n = i * 6;
                var leg = (1 - mHolds[i + 2].Eased) * (1 - Flinch.Smooth((away.Y - 0.3f) / 0.4f)); var arm = (1 - mHolds[i].Eased) * (i == 0 ? 1 - tool : 1);   // below the feet it is Tuck that draws the legs up
                Back(hip, Joints.At(hip + 1), Past(n, Joints.At(hip + 1), 0.08f) * leg);
                // A boot by its ankle and by both ends of its sole: with the shin folded back it is the heel that goes in first. Twice, as another one can come in when that one goes out.
                var rest = Joints.Body.Rest;
                for (var time = 0; time < 2; time++)
                {
                    P3 ankle = Joints.At(foot), heel = Joints.On(foot, new P3(rest[foot].X, 0, rest[foot].Z - Legs.Heel)), tip = Joints.On(foot, new P3(rest[foot + 1].X, 0, rest[foot + 1].Z + Legs.Tip)); float a = Past(n + 1, ankle, 0.07f), h = Past(n + 2, heel, 0.02f), t = Past(n + 3, tip, 0.02f);
                    Back(hip, a >= h && a >= t ? ankle : h >= t ? heel : tip, Math.Max(a, Math.Max(h, t)) * leg);
                }
                // With something at his side an elbow would be pressed into the trunk, so it goes ahead as well.
                Back(shoulder, Joints.At(shoulder + 1), Past(n + 4, Joints.At(shoulder + 1), 0.06f) * arm, Joints.Turned(Bones.Spine3) * P3.Ahead * 1.5f);
                P3 wrist = Joints.At(shoulder + 2), tips = wrist + (wrist - Joints.At(shoulder + 1)).Unit * Fingers; Back(shoulder, tips, Past(n + 5, tips, 0) * arm);
            }
        }

        // On its way to a hole, a hand turns as its forearm sees it, from how it was to how it will lie there. A place on a body that bends turns itself, and seen from anywhere else the hand would sometimes go the long way round.
        // Near the hole it lies as it was found.
        void Bends(Hold h)
        {
            var hand = h.First + 2; var arm = Joints.Turned(h.First + 1); if (h.Wrist == null) { h.Bends = h.Stands > 0 ? (arm.Back * h.Turn).Unit : Joints.Pose.Turn[hand]; return; }
            h.Bends = Q4.Mix(Q4.Mix(h.Began, h.Hangs ? Joints.Pose.Turn[hand] : h.Wrist.Value, 1 - h.Left), arm.Back * h.Lies, Flinch.Smooth(h.Eased * (1 - h.Left) * 2 - 1) * h.Stands); h.Turn = (arm * h.Bends).Unit;
            Joints.Put(hand, arm * Q4.Mix(Joints.Pose.Turn[hand], h.Bends, h.Eased));
        }

        // What the hand goes to has moved since Follows looked. So the way there has another length, too.
        void Again(BodyFeel feel, Hold h, Goal goal)
        {
            if (h.Fresh) { h.Leaned = h.Came - Nears(h, goal); if (h.Turned != null) h.Turns = (h.Turned.Value * goal.Turn.Back).Unit; h.Takes = Math.Max(h.Takes, Takes(feel, h.Leaned, h.Turns)); }
            h.Off = h.Leaned * h.Left; h.Aside = h.Turns.Part(h.Left); Stays(h, goal);
        }

        static float Takes(BodyFeel feel, P3 way, Q4 turns) { return 1.5f * Math.Max(way.Length / Math.Max(0.1f, feel.HandSpeed), turns.Angle / Math.Max(1, feel.HandTurn)); }   // in the middle it is half as fast again as on average

        // For a hole: the elbow goes round the line from the shoulder to the hand no faster than this. When it should point along that line, which way round it is could change at once.
        const float Swing = 280, LiftsOff = 0.4f;   // and how far from a stump the hand keeps on its way there and back, in metres, four times over: halfway it is 10 cm
        P3 Swings(Hold h, P3 goal, P3 bend, float seconds)
        {
            var turned = Joints.Turned(Bones.Spine3); var line = (goal - Joints.At(h.First)).Unit; P3 to = bend.Across(line), was = (turned * h.Side).Across(line);
            if (was.Length > 0.01f)
            {
                was = was.Unit; if (to.Length < 0.01f) to = was; to = to.Unit; var by = (float)Math.Atan2(P3.Dot(P3.Cross(was, to), line), P3.Dot(was, to)) * Q4.Degrees; var most = Swing * seconds;
                if (Math.Abs(by) > most) to = Q4.About(line, by > 0 ? most : -most) * was;
            }
            h.Side = turned.Back * to; return to;
        }

        static bool Onto(Press press) { return press != null && Bones.Limb(press.Bone) > 2; }

        // On the way to a place on the body, and back from it, neither hand nor forearm goes further into the trunk or a thigh than the clip has it. Once it is there, it lies as it was found.
        // The other arm it passes in front, when it goes to that one. All of this comes and goes little by little: a second hole can send a hand anywhere at any time.
        static readonly int[] sAround = { Bones.Pelvis, Bones.LeftHip, Bones.RightHip };
        const int Spots = 4; const float Thick = 0.09f, Widens = 0.25f, Beside = 0.2f; static readonly float[] sClear = { 0.03f, 0.03f, 0.045f, 0.045f }; readonly float[] mWas = new float[Spots * 3];
        readonly P3[] mArms = new P3[6];   // elbow, wrist and the hand's end of both arms, the right one first, in the last frame: in this one the other arm may still be on its way
        P3 Spot(Hold h, int i) { P3 wrist = Joints.At(h.First + 2), elbow = Joints.At(h.First + 1); return i == 0 ? wrist + (wrist - elbow).Unit * 0.09f : i == 1 ? wrist : P3.Mix(elbow, wrist, i == 2 ? 0.6f : 0.2f); }
        void Before(Hold h) { for (var i = 0; i < Spots; i++) for (var k = 0; k < 3; k++) mWas[i * 3 + k] = Girth.Depth(Joints, sAround[k], Spot(h, i)); }

        bool Ways(Hold h, bool onto, float seconds)
        {
            if (!h.Hand || h.Led <= 0 || Girth == null) { h.Wide = h.Over = 0; return false; }
            h.Wide = Math.Min(Toward(h.Wide, 1, seconds / Widens), 1 - Flinch.Smooth((h.Eased * (1 - h.Left) - 0.75f) / 0.25f)); h.Over = Toward(h.Over, onto ? 1 : 0, seconds / Widens); return h.Wide > 0;
        }

        void Around(Hold h)
        {
            int elbow = h.First + 1, hand = h.First + 2, other = h.Right ? 3 : 0;
            for (var time = 0; time < 3; time++)
            {
                // All that is too near has a say, the nearest by far the most. If only that one had, the hand would jump when another one is it.
                P3 by = new P3(), aside = new P3(); float all = 0, sides = 0, over = 0;
                for (var i = 0; i < Spots; i++)
                {
                    var spot = Spot(h, i);
                    for (var k = 0; k < 3; k++)
                    {
                        float free = sClear[i], was = Math.Min(free, -mWas[i * 3 + k]); var away = Girth.Away(Joints, sAround[k], spot, was + (free - was) * h.Eased); var says = away.Length; says *= says;
                        if (i == 3) { aside += away * says; sides += says; } else { by += away * says; all += says; }
                    }
                    if (h.Over > 0 && time == 0) over = Math.Max(over, InFront(spot, h.Right ? Bones.LeftShoulder : Bones.RightShoulder, other, Thick + sClear[i]));
                }
                if (all > 1e-9f) by *= 1 / all; if (sides > 1e-9f) aside *= 1 / sides;
                by += Joints.Turned(Bones.Spine3) * P3.Ahead * (over * h.Eased * Flinch.Smooth(h.Over));
                if (by.Length + aside.Length < 1e-5f) return; var turned = Joints.Turned(hand);
                Joints.Reach(h.First, Joints.At(hand) + by * h.Wide, Joints.At(elbow) - Joints.At(h.First) + aside * h.Wide); Joints.Put(hand, turned);
            }
        }

        // How far a point has to go ahead to pass in front of the other arm: all the way right behind it, and less and less beside it. How near it is alone wouldn't do, as behind the arm the way ahead leads into it first.
        float InFront(P3 at, int shoulder, int other, float clear)
        {
            var back = Joints.Turned(Bones.Spine3).Back; at = back * at; P3 from = back * Joints.At(shoulder); var most = 0f;
            for (var part = 0; part < 3; part++)
            {
                var to = back * mArms[other + part];
                for (var i = 1; i <= 4; i++) { var by = P3.Mix(from, to, i * 0.25f) - at; var lacks = Math.Min(clear, by.Z + clear); if (lacks > 0) most = Math.Max(most, lacks * (1 - Flinch.Smooth((float)Math.Sqrt(by.X * by.X + by.Y * by.Y) / Beside))); }
                from = to;
            }
            return most;
        }

        static float Between(float v) { return Math.Max(0, Math.Min(1, v)); }
        static float Toward(float at, float to, float by) { return at < to ? Math.Min(to, at + by) : Math.Max(to, at - by); }

        // stands: how far the hand ends up as turn says, and not as the forearm takes it along.
        void Put(int first, P3 goal, P3 bend, float much, float stands, Q4 turn, ref Turning round)
        {
            var end = first + 2; var was = Joints.Turned(end);
            Joints.Reach(first, goal, bend, much);
            if (stands > 0) Joints.Put(end, Q4.Mix(Joints.Turned(end), Q4.Mix(was, turn, much, ref round.There), stands, ref round.Stands)); else round = new Turning();
        }

        Goal Seen(Grip grip) { return new Goal { On = grip.On, Number = grip.Number, At = Turned.Back * (grip.At - Place), Turned = grip.Turned, Turn = Turned.Back * grip.Turn, Elbow = grip.Elbow, Fingers = grip.Fingers, Shuts = grip.Shuts }; }

        // What a hand has to do. One that holds something in the world lets go of a stump or a hole, and so does the right one with a tool in it.
        Goal Wants(BodyFeel feel, BodyInput now, bool right)
        {
            var grip = right ? now.RightHand : now.LeftHand; if (grip.On || (right && now.Tool)) return Seen(grip);
            if (now.Stump.Bone > 0 && now.Stump.Right == right) { var goal = Lay(now.Stump); goal.Ease = feel.StumpEase; return goal; }
            var press = right ? now.RightPress : now.LeftPress; if (press == null) return Seen(grip);
            // Goes.Chest on a thigh, too: the place was looked for without leaning, so the hand gets there.
            var turned = Joints.Turned(press.Bone); return new Goal { On = !press.Lets, Number = -1000 - press.Number, At = Joints.At(press.Bone) + turned * (press.At + press.Up), Turned = !press.Loose, Turn = turned * press.Turn, Goes = Goes.Chest, Elbow = Joints.Turned(Bones.Spine3) * (press.Elbow + press.Out), Ease = feel.HoleHand * press.Takes, Fingers = press.Eased ?? press.Fingers, Alone = press.Alone, Wrist = press.Wrist, Lifts = press.Open ? turned * press.Turn * P3.Up * LiftsOff : new P3() };
        }

        // The palm lies flat on the stump, the fingers point away from the elbow's spot. From the pose as the clip has it, as no clip can know where a limb was cut.
        // The animation page says how it was found; stump.py there does the same.
        Goal Lay(Stump on)
        {
            int shoulder = on.Right ? Bones.RightShoulder : Bones.LeftShoulder, side = on.Right ? 1 : -1; var leg = Bones.IsLeg(on.Bone); var spot = leg ? sElbowLeg : sElbow;
            var away = (Joints.Turned(on.Bone) * on.Normal).Unit; var end = Joints.At(on.Bone) + Joints.Turned(on.Bone) * on.At;
            var elbow = Joints.At(Bones.Spine3) + Joints.Turned(Bones.Spine3) * new P3(spot.X * side, spot.Y, spot.Z);
            var fingers = (end - elbow).Across(away); if (fingers.Length < 0.001f) fingers = P3.Cross(away, Math.Abs(away.X) < 0.9f ? P3.Right : P3.Up);   // the stump points straight at the spot
            fingers = fingers.Unit;
            // In the T-pose the fingers point to the side and the palm down.
            var turn = Q4.Between(P3.Right * side, fingers); P3 palm = turn * -P3.Up, back = -away;
            turn = Q4.About(fingers, (float)Math.Atan2(P3.Dot(P3.Cross(palm, back), fingers), P3.Dot(palm, back)) * Q4.Degrees) * turn;
            return new Goal { On = true, Number = -1 - on.Bone, At = end + away * Press - fingers * Palm, Turned = true, Turn = turn, Goes = leg ? Goes.Hips : Goes.Chest, Elbow = elbow - Joints.At(shoulder) };
        }

        const float Closes = 0.15f;   // seconds in which fingers close round what they grip
        // The hand goes to the grip and back in a moment, stays on one that moves, and goes over to another one.
        const float Barely = 0.08f;   // of its way: a hand that has set out for a hole no further than that goes straight to the next one, and not by way of the first
        void Follows(BodyFeel feel, float seconds, int which, Goal goal)
        {
            var h = mHolds[which]; h.Fresh = false;
            if (goal.On)
            {
                var led = goal.Goes == Goes.World ? 0 : 1; if (led > 0) h.Ease = goal.Ease; else if (h.Ease <= 0) h.Ease = feel.StumpEase;
                float stands = goal.Turned ? 1 : 0, by = seconds / Math.Max(0.01f, feel.GripEase);
                if (h.Much <= (h.On && led > 0 && h.Goes != Goes.World && h.Number != goal.Number ? Barely : 0)) { h.Gone = 1; h.Way = h.Leaned = h.Bent = new P3(); h.Closed = 0; h.Shut = goal.Shuts ? 0 : 1; h.Began = goal.Wrist ?? Q4.None; h.Round = new Turning(); h.Stands = stands; h.Led = led; h.Slow = led > 0; }
                else if (!h.On || h.Number != goal.Number)
                {
                    h.Fresh = true; h.Bent = h.Goes == Goes.World ? new P3() : Joints.Turned(Bones.Spine3).Back * h.Elbow; h.Slow = led > 0 || h.Goes != Goes.World; h.Gone = 0; h.Came = h.At; h.Way = h.At - Nears(h, goal); h.Began = h.Bends; h.Turned = goal.Turned && goal.Wrist == null && h.Stands > 0 ? h.Turn : (Q4?)null; h.Turns = h.Turned != null ? (h.Turn * goal.Turn.Back).Unit : Q4.None;
                    h.Takes = Math.Max(h.Slow ? h.Ease * (goal.Wrist != null ? 1.35f : 1) : Math.Max(0.01f, feel.HandFollow), Takes(feel, h.Way, h.Turns));   // to a stump and back it goes with the clip, which brings the two together. From one hole to another the whole arm turns round, so that takes longer
                }
                h.Gone = Toward(h.Gone, 1, seconds / h.Takes); h.Off = h.Way * h.Left; h.Aside = h.Turns.Part(h.Left);
                if (h.Slow) by = seconds / Math.Max(0.01f, h.Ease);
                h.Stands = Toward(h.Stands, stands, by); h.Led = Toward(h.Led, led, by);   // not faster than the hand comes, as leaning ends with it
                h.Number = goal.Number; h.Goes = goal.Goes; h.Wrist = goal.Wrist; h.Hangs = !goal.Turned; if (goal.Goes == Goes.World) h.Points = goal.Elbow;
                if (goal.Fingers != null) { var both = goal.Alone == null ? 1 : With(h, mHolds[1 - which], goal.Number); for (var k = 0; k < Bones.Fingers; k++) { var bends = both < 1 ? Q4.Mix(goal.Alone[k], goal.Fingers[k], both) : goal.Fingers[k]; h.Fingers[k] = h.Closed <= 0 ? bends : Q4.Mix(h.Fingers[k], bends, 1 - (float)Math.Exp(-seconds / 0.12f)); } }
                h.Closed = Toward(h.Closed, goal.Fingers != null ? 1 : 0, by); h.Shut = Toward(h.Shut, !goal.Shuts || (h.Much > 0.85f && h.Left < 0.1f) ? 1 : 0, seconds / Closes);
                Stays(h, goal);
            }
            else if (h.Much > 0 && goal.Goes != Goes.World && h.Number == goal.Number) Stays(h, goal);   // it lets go of the own body, which moves on under it
            if (!goal.On && h.Goes == Goes.World) h.Shut = Toward(h.Shut, 0, seconds / Closes);   // first they let go
            h.On = goal.On;
            h.Much = Toward(h.Much, goal.On ? 1 : 0, seconds / Math.Max(0.01f, h.Goes != Goes.World ? h.Ease : feel.GripEase));
        }

        // How far the other hand is there at the same place, 0 to 1. It counts against this one, so two that come together are there together: 1 all the way. 0: it has something else to do.
        static float With(Hold h, Hold other, int number)
        {
            if (other.Number != number) return 0; float own = h.Eased * (1 - h.Left), its = other.Eased * (1 - other.Left); return own <= its ? 1 : its / own;
        }

        // Where the hand would be now if it came from nowhere else. The way from another place is counted from here, or it would jump by all that it lifts.
        static P3 Nears(Hold h, Goal goal) { return goal.At + goal.Lifts * (1 - h.Eased); }

        void Stays(Hold h, Goal goal)
        {
            h.At = Nears(h, goal) + h.Off; if (goal.Turned && goal.Wrist != null) h.Lies = goal.Turn; else if (goal.Turned) h.Turn = h.Aside * goal.Turn; if (goal.Goes == Goes.World) return;
            h.Elbow = goal.Elbow; if (h.Bent.Length > 0.01f && h.Left > 0) h.Elbow = P3.Mix(goal.Elbow.Unit, (Joints.Turned(Bones.Spine3) * h.Bent).Unit, h.Left);
        }

        // An arm is 55 cm long, and the game lets a player hold things that are 1.25 m away. So the spine bends towards them, the chest turns
        // that shoulder forward, and what is still missing the whole body moves. Then the head is no longer exactly at the player's eyes.
        // Each hand asks for its own, and counts by how much it lacks. If only the needier one did, the chest would jump when that changes.
        bool Lean(BodyFeel feel)
        {
            if (Pull(feel, 0) + Pull(feel, 1) < 1e-6f) return false;
            // The spine, about a point low in it: by as much as brings the shoulder within an arm's length, no more. Its upper joints
            // bring the shoulder less far than the lowest would, so again for what that leaves.
            var budget = feel.LeanMost * Math.Max(mHolds[0].Eased * Clear(mHolds[0]), mHolds[1].Eased * Clear(mHolds[1]));
            for (var time = 0; time < 3; time++)
            {
                float right = Pull(feel, 0), left = Pull(feel, 1), all = right + left; if (all < 1e-6f) break;
                var by = Bend(feel, mHolds[0]) * (right / all) + Bend(feel, mHolds[1]) * (left / all); var lean = Math.Min(budget, by.Length); if (lean < 1e-4f) break;
                foreach (var s in sSpine) Joints.Turn(s, Q4.About(by.Unit, lean / sSpine.Length));
                budget -= lean;
            }
            // A chest can't turn towards both.
            for (var i = 0; i < 2; i++)
            {
                var h = mHolds[i]; var need = Need(feel, h); if (need <= 0 || h.Eased <= 0) continue;
                var up = Joints.Turned(Bones.Spine3) * P3.Up; var middle = Joints.At(Bones.Neck1);
                P3 from = (Joints.At(h.First) - middle).Across(up), to = (h.At - middle).Across(up);
                // Less for what is behind, and for what is right above or below: there either way round is as good, and the chest would swing from one to the other.
                var round = Angle(P3.Dot(from.Unit, to.Unit)); var turn = Math.Min(feel.LeanTwist, round) * (P3.Dot(P3.Cross(from, to), up) < 0 ? -1 : 1) * Math.Min(1, (180 - round) / 60) * Math.Min(1, to.Length / 0.2f);
                turn *= Math.Min(1, need / 0.1f) * h.Eased * (1 - mHolds[1 - i].Eased);   // little by little, or it would snap on
                foreach (var s in sSpine) Joints.Turn(s, Q4.About(up, turn / sSpine.Length));
            }
            {
                float right = Pull(feel, 0), left = Pull(feel, 1), all = right + left; if (all < 1e-6f) return true;
                right *= 1 - mHolds[0].Led; left *= 1 - mHolds[1].Led; if (right + left < 1e-6f) return true;   // the own leg would come along
                mMoved = (Towards(mHolds[0]) * (right * right / all) + Towards(mHolds[1]) * (left * left / all)).AtMost(feel.LeanShift);
                Place += Turned * mMoved;   // the grips stay where they are in the world
            }
            return true;
        }

        // How it stands once a hand is at a place in the world, seen from another body's space: it leans towards that. The other hand stays where it is. For Clasp.cs, which looks for such a place. Nothing here changes by it.
        BodyFeel mFeel; Q4 mHead; readonly BodyPose mUpright = new BodyPose(), mStood = new BodyPose();   // as it was before it leaned in the last frame
        public Joints Reaching(bool right, P3 place, BodyMotion other)
        {
            if (mFeel == null) return Clasp.From(this, other);   // the own body doesn't lean
            var which = right ? 0 : 1; var hold = mHolds[which]; P3 moved = mMoved, at = Place; mStood.Copy(Joints.Pose);
            try
            {
                Joints.Set(mUpright); Place = at - Turned * moved; mMoved = new P3(); mHolds[which] = new Hold(hold.First) { Much = 1, At = Turned.Back * (place - Place) }; if (Lean(mFeel)) Face(mFeel, mHead);
                return Clasp.From(this, other);
            }
            finally { mHolds[which] = hold; mMoved = moved; Place = at; Joints.Set(mStood); }
        }

        // As it stands now, with all that Reaching needs, so that another thread can work with it while this one goes on.
        public BodyMotion Twin()
        {
            var twin = new BodyMotion(Joints.Body) { Place = Place, mMoved = mMoved, mFeel = mFeel, mHead = mHead }; twin.Hips.Reset(Turned); twin.Joints.Set(Pose); twin.mUpright.Copy(mUpright);
            for (var i = 0; i < mHolds.Length; i++) twin.mHolds[i] = mHolds[i].Twin(); return twin;
        }

        float Pull(BodyFeel feel, int which) { return Need(feel, mHolds[which]) * mHolds[which].Eased; }
        P3 Towards(Hold h) { return (h.At - Joints.At(h.First)).Unit; }

        // How the chest would have to turn for this hand alone: the axis, as long as the angle.
        P3 Bend(BodyFeel feel, Hold h)
        {
            if (h.Much <= 0) return new P3();
            P3 low = Joints.At(Bones.Spine1), shoulder = Joints.At(h.First) - low, goal = h.At - low; float a = shoulder.Length, b = goal.Length, arm = Arm(feel, h);
            var enough = Enough((a * a + b * b - arm * arm) / Math.Max(1e-4f, 2 * a * b)); var between = Angle(P3.Dot(shoulder, goal) / Math.Max(1e-4f, a * b));
            return P3.Cross(shoulder, goal).Unit * (Math.Max(0, between - enough) * h.Eased * h.Leans);
        }

        // How far off the line to the goal the shoulder may stay with the arm still long enough: the angle with this cosine. Close to the line the last degrees bring the shoulder hardly
        // any nearer, but an arc cosine is steep without end there. As a hold came just within reach the chest jumped by over 5 degrees in a frame, and the arm on it by up to 17.
        // So from InLine on it runs out evenly, and what that leaves, 1.2 cm at most, the whole body moves.
        static float Enough(float cos) { return cos <= sInLine ? Angle(cos) : Math.Max(0, InLine - (cos - sInLine) * sRunsOut); }

        // 0 to 1: less for what lies just the other way than the shoulder, seen from low in the spine. There bending to either side is as good, and the body would swing from one to the other.
        float Clear(Hold h)
        {
            if (h.Much <= 0) return 0;
            P3 low = Joints.At(Bones.Spine1), shoulder = (Joints.At(h.First) - low).Unit, goal = (h.At - low).Unit;
            return Math.Min(1, (180 - Angle(P3.Dot(shoulder, goal))) / 40);
        }

        static float Angle(float cos) { return (float)Math.Acos(Math.Max(-1, Math.Min(1, cos))) * Q4.Degrees; }

        float Arm(BodyFeel feel, Hold h) { return (Joints.Body.From[h.First + 1].Length + Joints.Body.From[h.First + 2].Length) * feel.ArmUse; }
        float Need(BodyFeel feel, Hold h) { return h.Much <= 0 ? 0 : Math.Max(0, (h.At - Joints.At(h.First)).Length - Arm(feel, h)) * h.Leans; }

        // The head looks where the player does, and the chest gives way when that is too far round for a neck.
        void Face(BodyFeel feel, Q4 head)
        {
            var off = Q4.Apart(Joints.Turned(Bones.Spine3), head);
            if (off > feel.TurnedAside)
            {
                var back = (head * Joints.Turned(Bones.Spine3).Back).Part((off - feel.TurnedAside) / off / sSpine.Length);
                foreach (var s in sSpine) Joints.Turn(s, back);
            }
            Joints.Share(sNeck, head);
        }
    }
}
