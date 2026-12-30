// Plays clips on a body: fading from one to the next, one for the upper body over any other, blows on top of all, and saying what happens in them.
// BodyClips picks them, from what a player's thrusters and tool are doing, and from what lasts on them: choking, burning, a stump.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    // Clips one after the other. The newest fades in over what was there; the ones below it end when it is fully there.
    public sealed class ClipLayer
    {
        const int Most = 4;   // that fade at the same time; when somebody hammers a key, one goes at once. Not the oldest, which holds the pose that the others fade from
        sealed class Voice { public IBodyMove Move; public float At, Much, Speed; public bool Leaves, Started, Met; public readonly Q4[] Way = new Q4[Bones.Count]; }   // Met: it knows how far it has to go

        readonly List<Voice> mVoices = new List<Voice>();
        readonly BodyPose mOne = new BodyPose(), mUnder = new BodyPose();
        readonly BodyPose mFirst, mSum;   // only for a layer of changes
        readonly bool mUpper;
        float mTurn = float.MaxValue;   // degrees a second that a fade may turn a joint
        bool mEnds;                     // it has been told to stop, and doesn't know yet how far that is

        // added: its clips are changes, and go on top of what is there instead of taking its place.
        public ClipLayer(bool upper, bool added = false) { mUpper = upper; if (added) { mFirst = new BodyPose(); mSum = new BodyPose(); } }

        Voice Last { get { var v = mVoices.Count == 0 ? null : mVoices[mVoices.Count - 1]; return v == null || v.Leaves ? null : v; } }
        public IBodyMove Now => Last?.Move;
        public float At => Last == null ? 0 : Last.At;
        public bool Done { get { var v = Last; return v == null || (!v.Move.Loops && v.At >= v.Move.Seconds); } }

        // How far the clips that play keep this to themselves, 0 to 1. but: a move that isn't counted, or null.
        public float Keeps(ClipKeeps what, IBodyMove but = null)
        {
            var much = 0f; foreach (var v in mVoices) much += ((v.Move.Keeps & what) != 0 && v.Move != but ? 1 - much : -much) * Eased(v.Much);
            return much;
        }

        // How much of what lies below them they hide, 0 to 1.
        public float Hides { get { var much = 0f; foreach (var v in mVoices) much += (1 - much) * Eased(v.Much); return much; } }

        static float Eased(float t) { return t * t * (3 - 2 * t); }

        public void Play(IBodyMove move, float fade, float from = 0)
        {
            mEnds = false; if (mVoices.Count == Most) mVoices.RemoveAt(1);
            mVoices.Add(new Voice { Move = move, At = from, Much = fade <= 0 ? 1 : 0, Speed = fade <= 0 ? 0 : 1 / fade });
        }

        public void Stop(float fade) { mEnds = true; foreach (var v in mVoices) { v.Leaves = true; v.Speed = fade <= 0 ? float.MaxValue : 1 / fade; } }

        // happened: gets the events that were passed. turn: how many degrees a second a fade may turn a joint, on average.
        public void Step(float seconds, List<string> happened, float turn = float.MaxValue)
        {
            mTurn = turn;
            for (var i = 0; i < mVoices.Count; i++)
            {
                var v = mVoices[i]; var was = v.At; v.At += seconds;
                if (i == mVoices.Count - 1 && !v.Leaves) Tell(v, was, happened);
                if (v.Move.Loops && v.Move.Seconds > 0) v.At -= v.Move.Seconds * (float)Math.Floor(v.At / v.Move.Seconds);
                v.Much = v.Leaves ? Math.Max(0, v.Much - v.Speed * seconds) : v.Speed <= 0 ? 1 : Math.Min(1, v.Much + v.Speed * seconds);
            }
            for (var i = mVoices.Count - 1; i > 0; i--) if (mVoices[i].Much >= 1) { mVoices.RemoveRange(0, i); break; }
            mVoices.RemoveAll(v => v.Leaves && v.Much <= 0);
        }

        static void Tell(Voice v, float was, List<string> happened)
        {
            var length = v.Move.Seconds; var first = !v.Started; v.Started = true;
            if (v.Move.Events.Count == 0) return;
            for (var round = 0; round == 0 || (v.Move.Loops && length > 0 && round * length <= v.At); round++)
                for (var i = 0; i < v.Move.Events.Count; i++) { var e = v.Move.Events[i]; var at = e.Seconds + round * length; if ((at > was || (first && at >= was)) && at <= v.At) happened.Add(e.Name); }
        }

        // arms: how much of a change the arms take.
        public void Put(BodyPose onto, float arms = 1)
        {
            if (mSum != null) { Change(onto, arms); return; }
            mUnder.Copy(onto);   // a bone that a clip leaves out goes back to this, not to where the clip before it had it
            foreach (var v in mVoices)
            {
                if (v.Much <= 0) continue;
                mOne.Copy(mUnder); v.Move.At(v.At, mOne); var upper = mUpper || (v.Move.Keeps & ClipKeeps.UpperBody) != 0;
                if (!v.Met && !v.Leaves && v.Much < 1) { var speed = mTurn / Math.Max(1, mOne.Far(onto, upper)); if (speed < v.Speed) { v.Much *= speed / v.Speed; v.Speed = speed; } }   // as far as it would be by now
                v.Met = true;
                onto.Fade(mOne, Eased(v.Much), upper, v.Way);
            }
            if (!mEnds) return;
            mEnds = false; var ends = mTurn / Math.Max(1, onto.Far(mUnder, mUpper)); foreach (var v in mVoices) v.Speed = Math.Min(v.Speed, ends);
        }

        // Counted from how each clip begins. One that comes while another plays fades in over it, or two blows at once would fold the body twice.
        void Change(BodyPose onto, float arms)
        {
            if (mVoices.Count == 0) return;
            mSum.Clear();
            foreach (var v in mVoices)
            {
                if (v.Much <= 0) continue;
                mFirst.Clear(); v.Move.At(0, mFirst); mOne.Clear(); v.Move.At(v.At, mOne);
                mOne.Since(mFirst); mSum.Fade(mOne, Eased(v.Much));
            }
            if (arms < 1) for (var i = 0; i < mSum.Turn.Length; i++) if (Bones.IsArm(i)) mSum.Turn[i] = mSum.Turn[i].Part(arms);
            onto.Add(mSum);
        }
    }

    // One layer, and moves of three parts in it: <name>_start, <name>_hold (a loop) and <name>_stop, for as long as somebody wants them. Only the hold has to be there.
    // What plays once, an act, goes before them.
    public sealed class ClipLine
    {
        public readonly ClipLayer Layer;
        readonly ClipStore mStore;
        string mMove, mWant; float mWantFor;
        bool mStops, mBegun;

        public ClipLine(ClipStore store, bool upper) { mStore = store; Layer = new ClipLayer(upper); }

        public bool Acts { get; private set; }
        public string Move => mMove;   // the one of three parts, from its beginning until it isn't wanted any more
        public string Now => Layer.Now?.Name;
        public bool Keeps(ClipKeeps what) { var now = Layer.Now; return now != null && (now.Keeps & what) != 0; }

        public void Act(IBodyMove move, float fade, float from = 0) { Layer.Play(move, fade, from); Acts = true; mStops = false; mMove = null; }
        public void End() { Acts = false; }

        // want: a move of three parts, or null. sure: it isn't a key that somebody may only have tapped; when it begins, it ends an act. rest: what plays when there
        // is nothing else, or null; offset: seconds into it, the first time.
        public void Step(BodyFeel feel, float seconds, string want, bool sure, IBodyMove rest, float offset, List<string> happened)
        {
            if (Acts && Layer.Done) Acts = false;
            // Also while an act plays, so that the right move is known when that ends.
            if (want == mWant) mWantFor += seconds; else { mWant = want; mWantFor = 0; if (sure) Acts = false; }
            if (!Acts) Choose(feel, sure || mWantFor >= feel.ThrustAfter, rest, offset);   // a tap doesn't stretch the body out, and a gap in the news doesn't end it
            mBegun = true;
            Layer.Step(seconds, happened, feel.FadeTurn);
        }

        void Choose(BodyFeel feel, bool sure, IBodyMove rest, float offset)
        {
            var want = mWant;
            if (sure && want != mMove)
            {
                var stop = mMove == null || want != null ? null : mStore[mMove + "_stop"];
                mMove = want; mStops = stop != null;
                var next = want != null ? mStore[want + "_start"] ?? mStore[want + "_hold"] : stop ?? rest;
                if (next != null) Layer.Play(next, feel.Fade); else Layer.Stop(feel.Fade);
                return;
            }
            if (mMove != null) { if (Layer.Done) Layer.Play(mStore[mMove + "_hold"], feel.FadeFast); return; }
            if (mStops && !Layer.Done) return;
            if (mStops || Layer.Now == null || Layer.Now != rest)
            {
                mStops = false;
                if (rest != null) Layer.Play(rest, mBegun ? feel.Fade : 0, Layer.Now == null ? offset : 0); else if (Layer.Now != null) Layer.Stop(feel.Fade);
            }
        }
    }

    // What lasts on a body. Its move is held for as long as somebody says it is so.
    [Flags]
    public enum BodyState
    {
        Nothing = 0,
        RightArmOff = 1, LeftArmOff = 2, RightLegOff = 4, LeftLegOff = 8,   // and no patch kit has closed it yet
        Choking = 16, Burning = 32,
        Bracing = 64,        // a hand holds something that doesn't move
        Pulled = 128,        // by air that rushes out
        NoToolArm = 256      // the right arm is gone, patched or not: no move for it any more
    }

    // Which clip a player's body plays. A clip that isn't there is left out, so new ones only have to be added by the right name.
    public sealed class BodyClips
    {
        sealed class Rule
        {
            public readonly int When; public readonly string Move, Hold;
            Rule(int when, string move) { When = when; Move = move; Hold = move + "_hold"; }
            public Rule(BodyState when, string move) : this((int)when, move) { }
            public Rule(Push when, string move) : this((int)when, move) { }
        }

        // The first that fits and has a clip counts. What lasts goes before every push. The animation page has the order of the first six.
        static readonly Rule[] sLasting =
        {
            new Rule(BodyState.RightArmOff, "stump_arm_right"), new Rule(BodyState.LeftArmOff, "stump_arm_left"), new Rule(BodyState.RightLegOff, "stump_leg_right"), new Rule(BodyState.LeftLegOff, "stump_leg_left"),
            new Rule(BodyState.Choking, "choke"), new Rule(BodyState.Burning, OtherFire), new Rule(BodyState.Burning, "burn"),
            new Rule(BodyState.Pulled, "air_pull"), new Rule(BodyState.Bracing, "brace")   // somebody who holds on while air pulls shows the pull: the owner, 2026-12-24. The hands stay on the wall, as neither clip needs them
        };
        // Braking isn't here: BodyMotion.Against says which push it looks like.
        static readonly Rule[] sPushes =
        {
            new Rule(Push.Forward, "thrust"), new Rule(Push.Back, "thrust_back"), new Rule(Push.Up, "thrust_up"), new Rule(Push.Down, "thrust_down"),
            new Rule(Push.Left, "thrust_left"), new Rule(Push.Right, "thrust_right"), new Rule(Push.RollLeft, "roll_left"), new Rule(Push.RollRight, "roll_right")
        };
        static readonly string[] sHits = { "hit_belly", "hit_leg_left", "hit_leg_right", "hit_arm_left", "hit_arm_right", null };   // by Bones.Limb. None for the head
        // Those of them that the owner has said yes to: only these play when somebody is hit. A name goes in here with that yes, as in { "hit_belly" }.
        public static readonly HashSet<string> Approved = new HashSet<string>();
        static readonly string[] sParts = { "_start", "_hold", "_stop" };
        const string OtherFire = "burn_b";   // the second of the two moves for a fire
        public const string Drift = "drift", SwitchTool = "switch_tool", ToolReady = "tool_ready", PatOut = "fire_pat_out", PushOff = "push_off";
        public const string Swap = "swap", Up = "up", Hit = "hit", LetGo = "let_go";   // events: the tool changes in the hand; the hand comes up with it; a glove hits the suit; the hands leave the wall

        public readonly BodyPose Pose = new BodyPose();
        public readonly List<string> Happened = new List<string>();   // in the last step
        public BodyState Is;                                          // to be set before a step
        public bool Second;                                           // the same: a fire has two moves, and this one gets the second. FireMoves chooses
        public BodyState Lasts { get; private set; }                  // the one of these whose move plays
        public Tool Shown { get; private set; }                       // the tool to show in the hand: it changes in the middle of the move for it
        public float Hands { get; private set; }                      // how far the clips keep these to themselves
        public float LeftFree { get; private set; }                   // how much of that is only for changing the tool: a left hand that holds something goes on holding it
        public float Head { get; private set; }
        public float Legs { get; private set; }

        readonly ClipStore mStore;
        readonly ClipLine mBody, mOver;
        readonly ClipLayer mHits = new ClipLayer(false, true);
        readonly BodyPose mRest = new BodyPose();
        readonly Joints mCalm, mStruck;   // without a blow, and with it
        readonly float mOffset;
        bool mKnown;
        Tool mTool;

        // offset: seconds into the idle at which it begins, so that players don't drift in step.
        public BodyClips(ClipStore store, Skeleton body, float offset = 0)
        {
            mStore = store; mOffset = offset; mBody = new ClipLine(store, false); mOver = new ClipLine(store, true);
            var hangs = new Joints(body); hangs.Set(body.Standing);
            foreach (var elbow in new[] { Bones.RightElbow, Bones.LeftElbow }) hangs.Turn(elbow, Q4.About(P3.Right, -20));
            mRest.Copy(hangs.Pose); mCalm = new Joints(body); mStruck = new Joints(body);
        }

        // What clips from before "MORE" can't say about themselves. Each only where the file doesn't say it. Frames: at 30 a second, as the animation page counts them.
        public static void Known(Clip clip)
        {
            var events = new List<ClipEvent>(clip.Events);
            if (events.Count == 0)
            {
                Action<string, int[]> at = (name, frames) => { foreach (var f in frames) events.Add(new ClipEvent { Name = name, Seconds = f / 30f }); };
                if (clip.Name == SwitchTool) at(Swap, new[] { 22 });
                if (clip.Name == PatOut) at(Hit, new[] { 18, 28, 37, 55, 61, 67, 73, 79, 86 });
            }
            clip.Tell(clip.Keeps == ClipKeeps.Nothing ? Kept(clip.Name) : clip.Keeps, events.ToArray());
        }

        static ClipKeeps Kept(string name)
        {
            Func<string, bool> begins = with => name.StartsWith(with, StringComparison.Ordinal);
            if (name == SwitchTool) return ClipKeeps.UpperBody | ClipKeeps.Hands;
            if (name == ToolReady || begins("stump_arm_")) return ClipKeeps.UpperBody;      // the other hand is led to the stump, so it isn't kept
            if (name == PatOut || begins("burn_") || begins("choke_")) return ClipKeeps.Hands | ClipKeeps.Head;   // the hands have to meet the legs, or the collar
            if (begins("hit_")) return ClipKeeps.Added;
            return name == PushOff || begins("thrust_") || begins("roll_") || begins("air_pull_") || begins("brace_") || begins("stump_leg_") ? ClipKeeps.Legs : ClipKeeps.Nothing;
        }

        // Clips that nothing plays by itself: a name that no rule here knows, or a beginning or end without the loop between them.
        public static List<string> Unused(ClipStore store)
        {
            var known = new HashSet<string> { Drift, SwitchTool, ToolReady, PatOut, PushOff };
            foreach (var h in sHits) if (h != null) known.Add(h);
            foreach (var rules in new[] { sLasting, sPushes }) foreach (var r in rules) if (store[r.Hold] != null) foreach (var part in sParts) known.Add(r.Move + part);
            var left = new List<string>(); foreach (var name in store.Names) if (!known.Contains(name)) left.Add(name);
            return left;
        }

        // Plays something once, over whatever the thrusters do. False when there is no such clip.
        public bool Act(string name) { return Act(mStore[name]); }
        public bool Act(IBodyMove move, float fade = 0.2f)
        {
            if (move == null) return false;
            if ((move.Keeps & ClipKeeps.Added) != 0) mHits.Play(move, mHits.Now == null ? 0 : fade);   // it begins without any change, and a blow comes at once
            else (((move.Keeps & ClipKeeps.UpperBody) != 0) ? mOver : mBody).Act(move, fade);
            return true;
        }

        // They push off from what they held. The others hear of it when the hands have let go, so the clip begins there. Not while anything else lasts: air that pulls tears them off as fast, and that is no push.
        public bool PushesOff() { var move = mStore[PushOff]; if (move == null || (Is & ~(BodyState.Bracing | BodyState.NoToolArm)) != 0) return false; mBody.Act(move, 0.2f, When(move, LetGo)); return true; }

        // Something has hit that bone. False when no clip shows it.
        public bool Struck(int bone) { return bone >= 0 && bone < Bones.All && Act(mStore[sHits[Bones.Limb(bone)]]); }

        // A player was hit there. False when the owner hasn't approved a clip for it yet: then nothing moves.
        public bool Reacts(int bone) { return bone >= 0 && bone < Bones.All && Approved.Contains(sHits[Bones.Limb(bone)]) && Struck(bone); }

        public bool Acts => mBody.Acts;
        public string Playing => mBody.Now;             // on the whole body, for logs and tests
        public string Over => mOver.Now;                // on the upper body above it
        public string Added => mHits.Now?.Name;         // and on top of both
        public void EndAct() { mBody.End(); if (Over != SwitchTool) mOver.End(); }

        // busy: the tool is in use, or the right hand holds something else. Then nobody sees a move for changing it.
        public void Step(BodyFeel feel, float seconds, Push push, Tool tool, bool busy = false)
        {
            Happened.Clear();
            Switch(feel, tool, busy);

            // One thing that lasts plays, on the whole body or on the upper one. Under the second the thrusters still have the legs.
            var lasting = First(sLasting, (int)Is); var pushed = First(sPushes, (int)push);
            var upper = lasting != null && (mStore[lasting.Hold].Keeps & ClipKeeps.UpperBody) != 0; var whole = lasting != null && !upper;
            mBody.Step(feel, seconds, whole ? lasting.Move : pushed?.Move, whole, mStore[Drift], mOffset, Happened);
            // A tool is held ready over any move but one that needs the hands, or that lasts on the whole body: bent over a leg, the chest is that one's, and code has the hand on the tool.
            mOver.Step(feel, seconds, upper ? lasting.Move : null, upper, mTool == Tool.None || whole || mBody.Keeps(ClipKeeps.Hands) ? null : mStore[ToolReady], mOffset, Happened);
            mHits.Step(seconds, Happened); if (mHits.Now != null && mHits.Done) mHits.Stop(0);

            Lasts = lasting != null && (upper ? mOver : mBody).Move == lasting.Move ? (BodyState)lasting.When : BodyState.Nothing;
            if (Happened.Contains(Swap) || Over != SwitchTool) Shown = mTool;

            // Under every clip lies the plain hanging body, for the bones and the moments that no clip has.
            ShipCoop.Legs.Hang(feel, mRest);
            Pose.Copy(mRest); mBody.Layer.Put(Pose); mOver.Layer.Put(Pose);
            var over = mOver.Layer; var body = mBody.Layer; Hands = over.Keeps(ClipKeeps.Hands) + body.Keeps(ClipKeeps.Hands) * (1 - over.Hides);   // arms that something else has now
            LeftFree = over.Keeps(ClipKeeps.Hands) - over.Keeps(ClipKeeps.Hands, mStore[SwitchTool]);
            if (mHits.Now != null)
            {
                mCalm.Set(Pose); mHits.Put(Pose, 1 - (1 - feel.BusyArms) * Hands); mStruck.Set(Pose);
                Trunk.Along(mCalm, mStruck, Bones.RightShoulder, Hands); Trunk.Along(mCalm, mStruck, Bones.LeftShoulder, Hands);
                Trunk.Spare(mCalm, mStruck, Bones.RightShoulder); Trunk.Spare(mCalm, mStruck, Bones.LeftShoulder); Pose.Copy(mStruck.Pose);
            }
            Head = over.Keeps(ClipKeeps.Head) + body.Keeps(ClipKeeps.Head) * (1 - over.Keeps(ClipKeeps.Head)); Legs = body.Keeps(ClipKeeps.Legs);
        }

        Rule First(Rule[] rules, int now) { foreach (var r in rules) if ((now & r.When) != 0 && (Second || r.Move != OtherFire) && mStore[r.Hold] != null) return r; return null; }

        void Switch(BodyFeel feel, Tool tool, bool busy)
        {
            if ((Is & BodyState.NoToolArm) != 0) { mKnown = true; mTool = Tool.None; if (Over == SwitchTool) mOver.End(); return; }
            if (!mKnown) { mKnown = true; mTool = Shown = tool; return; }
            if (busy) { mTool = tool; if (Over == SwitchTool) mOver.End(); return; }   // Step shows the tool then
            // Put away: the hand has nothing to come up with, and would hold up a fist as if it did.
            if (tool == mTool) { if (tool == Tool.None && Over == SwitchTool && mOver.Layer.At >= When(mStore[SwitchTool], Swap)) mOver.End(); return; }
            mTool = tool;
            var move = mStore[SwitchTool]; if (move == null) { Shown = tool; return; }
            // Until the hand comes up it stays down, and comes with the newest tool. Beginning again would pull it up and down within a moment.
            if (Over == SwitchTool && mOver.Layer.At < Math.Max(When(move, Swap), When(move, Up))) { if (mOver.Layer.At >= When(move, Swap)) Shown = tool; return; }
            mOver.Act(move, feel.FadeFast);
        }

        static float When(IBodyMove move, string happens) { foreach (var e in move.Events) if (e.Name == happens) return e.Seconds; return 0; }
    }

    // Whether another player holds on to something that doesn't move, and pushes off from it. No message says so: it comes from the weight of what is in their hands, and from how they fly when they let go.
    public sealed class HoldsOn
    {
        public const float Heavy = 2000;   // kg: what weighs more stays where it is when a player pulls at it
        const float Pushed = 1.2f;         // m/s faster than before, and it was a push. A player drifts away slower than this
        const float Follows = 3;           // a second. The news that they let go can come a moment after the push has begun
        const double Soon = 0.6;           // seconds after that

        P3 mBefore; double mAt = double.MinValue; bool mKnown;

        public bool Holds { get; private set; }

        // speed: how they fly. thrusts: that would make them faster as well. True once, when they push off.
        public bool Step(bool holds, P3 speed, bool thrusts, double time)
        {
            var seconds = mKnown ? (float)Math.Max(0, Math.Min(1, time - mAt)) : 0; var held = Holds; Holds = holds;
            if (holds) { mBefore = held && mKnown ? mBefore + (speed - mBefore) * Math.Min(1, Follows * seconds) : speed; mAt = time; mKnown = true; return false; }
            if (!mKnown) return false;
            if (thrusts || time - mAt > Soon) { mKnown = false; return false; }
            if ((speed - mBefore).Length < Pushed) return false;
            mKnown = false; return true;
        }

        public void Reset() { Holds = mKnown = false; }
    }
}
