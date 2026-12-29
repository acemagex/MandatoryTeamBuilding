// A stand-in player who can be hurt, dies, comes back, and hurts the real one when told to: run-local.ps1 -Hurts and game-run.ps1 -Play crew. What a
// real player's PC does with its own player is in src\Damage. This is the short version of that, for one person who tries both sides alone. What it
// says and shows is FakePeer's part, so this can be tested without a session.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    public sealed class Dummy
    {
        public const float Whole = 100, HoleCosts = 25, HolesTake = 2.5f, StumpTakes = 6.5f;    // health, and health a second: of all holes together, and of each stump
        public const int MostHoles = 4;                                                          // this one kills, whatever is left
        public const double Away = 8;                                                            // seconds from a death to the next life

        readonly int mMe; int mDeaths;
        int mStumps, mOpen, mHoles, mNewest; double mSeen, mDiedAt;
        HurtCause mCause; byte mBy;                                                              // of what bleeds: the first limb, or else the first hole

        public Dummy(int me, double now) { mMe = me; mSeen = now; }

        public float Health { get; private set; } = Whole;
        public bool Dead { get; private set; }
        public bool Handless { get; private set; }                                               // the arm that holds its tools is gone
        public int Life => mMe * 1000000 + mDeaths + 1;
        public float Loses => mStumps * StumpTakes + (mOpen > 0 ? HolesTake : 0);

        // The host says that a hit counts. A death, or null.
        public Killed Hit(WoundNews news, double now)
        {
            if (Dead || news.Old || news.Victim != mMe || news.Life != Life) return null;
            var late = Step(now); if (late != null) return late;
            if (news.Number > mNewest) mNewest = news.Number;
            if (news.Does == HitDoes.Deadly) return Die(news.Cause, news.By, now);
            if (news.Does == HitDoes.Limb && Bones.Limb(news.Bone) == Bones.Limb(Bones.RightHand)) { Handless = true; mNext = null; }
            if (news.Does == HitDoes.Limb) { if (mStumps++ == 0) { mCause = HurtCause.LimbOff; mBy = news.By; } return null; }
            if (mStumps == 0 && mOpen == 0) { mCause = HurtCause.Stinger; mBy = news.By; }
            mOpen++; Health -= HoleCosts;
            return ++mHoles >= MostHoles || Health <= 0 ? Die(HurtCause.Stinger, news.By, now) : null;
        }

        // Time goes by. A death, or null.
        public Killed Step(double now)
        {
            var gone = Math.Max(0, now - mSeen); mSeen = now;
            if (Dead || Loses == 0) return null;
            Health -= (float)gone * Loses;
            return Health <= 0 ? Die(mCause, mBy, now) : null;
        }

        public Killed Die(HurtCause cause, byte by, double now)
        {
            if (Dead) return null;
            Dead = true; mDiedAt = now; Health = 0; mNext = null;
            return new Killed { Life = Life, Killer = by, Cause = cause, Last = cause };
        }

        // A kit has closed all that is open. What was lost stays lost.
        public Patched Patch() { mStumps = mOpen = 0; return new Patched { Life = Life, Last = mNewest }; }

        // True once, when it is time for the next life.
        public bool Back(double now)
        {
            if (!Dead || now - mDiedAt < Away) return false;
            Anew(now); return true;
        }

        // Another life, and whole again. For a test also without a death before it.
        public void Anew(double now) { Dead = Handless = false; mNext = null; mDeaths++; Health = Whole; mStumps = mOpen = mHoles = mNewest = 0; mSeen = now; }

        // ---- What it does to the real player

        public sealed class Attack
        {
            public string Name; public HitTool Tool; public HitDoes Does; public int Bone;
            // Where that is on somebody who stands straight, seen from their eyes, in metres. Only for how it looks.
            public void Place(out float right, out float up)
            {
                right = Bone == Bones.Spine2 || Bone == Bones.Head ? 0 : (Bones.Limb(Bone) == Bones.Limb(Bones.RightHand) || Bones.Limb(Bone) == Bones.Limb(Bones.RightFoot) ? 1 : -1) * (Bones.IsLeg(Bone) ? 0.12f : 0.25f);
                up = Bone == Bones.Head ? 0 : Bones.IsLeg(Bone) ? -1.2f : -0.45f;
            }
        }

        static Attack Saw(string name, HitDoes does, int bone) => new Attack { Name = name, Tool = HitTool.Splitsaw, Does = does, Bone = bone };
        // The words that they type in the chat.
        public static readonly Dictionary<string, Attack> Words = new Dictionary<string, Attack>
        {
            { "arm", Saw("their left forearm", HitDoes.Limb, Bones.LeftElbow) }, { "tool arm", Saw("their right forearm", HitDoes.Limb, Bones.RightElbow) },
            { "leg", Saw("their left shin", HitDoes.Limb, Bones.LeftKnee) }, { "kill", Saw("their trunk", HitDoes.Deadly, Bones.Spine2) },
            { "shoot", new Attack { Name = "their left upper arm", Tool = HitTool.Stinger, Does = HitDoes.Hole, Bone = Bones.LeftShoulder } },
            { "head", new Attack { Name = "their head", Tool = HitTool.Stinger, Does = HitDoes.Deadly, Bone = Bones.Head } }
        };
        // An order from a test: this limb.
        public static Attack Limb(int bone) => Saw("their " + Bones.Names[bone], HitDoes.Limb, bone);

        // How a bone lies in the game's own skeleton, which only the game knows: along it as far as the place to hit, and which way is ahead. It says so for each ship.
        readonly Dictionary<int, P3> mAlong = new Dictionary<int, P3>(), mAhead = new Dictionary<int, P3>();
        public void Knows(int bone, P3 place, bool ahead) { (ahead ? mAhead : mAlong)[bone] = place; }

        // The claim for it, or null when it doesn't know how that bone lies. A saw's plane lies across the bone. A stinger's line comes from the front, and begins half a metre before it.
        public HitClaim Claim(Attack attack)
        {
            if (!mAlong.TryGetValue(attack.Bone, out var place)) return null;
            P3 at = place, way = place.Unit;
            if (attack.Tool == HitTool.Stinger) { if (!mAhead.TryGetValue(attack.Bone, out var ahead)) return null; way = -ahead.Unit; at = HitRules.Before(place, way); }
            return new HitClaim { Tool = attack.Tool, Does = attack.Does, Bone = (byte)attack.Bone, At = new Vec(at.X, at.Y, at.Z), Way = new Vec(way.X, way.Y, way.Z) };
        }

        // Before it hurts them it comes in front of them, takes its cutter in hand, and gives them a second to see it. Afterwards it keeps it for another second.
        const double Shows = 1, Comes = 4;      // seconds: and it comes for no longer than this, if they fly away from it
        Attack mNext; double mAsked, mReady; bool mFired;

        public void Do(Attack attack, bool comes, double now) { if (Dead || Handless) return; mNext = attack; mAsked = mReady = now; mFired = false; mGoes = comes; }
        public void Stop() { mNext = null; mGoes = false; }
        // What it is about to do or has just done: then the cutter is in its hand.
        public Attack Doing => mNext;
        public bool Fired => mFired;

        // A stinger heats the spot first, for as long as a real one does. How hot it is by now, from 0 to 1; and where, as that bone sees it: about where the suit is.
        static double Takes(Attack attack) => attack.Tool == HitTool.Stinger ? Dials.Cutters.Burn : Shows;
        public bool Heats(double now, out float share, out Vec at)
        {
            share = 0; at = new Vec(); if (mNext == null || mNext.Tool != HitTool.Stinger || !mAlong.TryGetValue(mNext.Bone, out var place) || !mAhead.TryGetValue(mNext.Bone, out var ahead)) return false;
            var on = place + ahead.Unit * 0.06f; at = new Vec(on.X, on.Y, on.Z); if (!mFired) share = (float)Math.Max(0, Math.Min(1, (now - mReady) / Takes(mNext))); return mFired || share > 0;
        }

        // In every frame. True once, when it happens.
        public bool Fires(double now)
        {
            if (mNext == null) return false;
            if (mFired) { if (now - mReady > Shows) mNext = null; return false; }
            if (mGoes && now - mAsked < Comes) mReady = now;
            if (now - mReady < Takes(mNext)) return false;
            mFired = true; mReady = now; return true;
        }

        // ---- Where it floats: 3.5 m in front of them, and there it stays while they look around it. Only when they are far away does it follow, or when they call it.

        const float Ahead = 3.5f, Far = 9, Fast = 2.5f, There = 0.2f;
        P3 mAt; bool mPlaced, mGoes; double mMoved; Q4 mTurned;

        // Drifting past somebody: in a straight line, as fast all the way, and without turning. It waits at the start, so that they see it there first. The path is as long to each side of the middle.
        public const float Past = 2.5f; public const double Waits = 2;     // metres to each side, and seconds
        public static P3 Drift(P3 middle, P3 way, float speed, double since) => middle + way.Unit * (float)(Math.Min(Past, Math.Max(0, since - Waits) * speed - Past));

        public void Come() { mGoes = true; }
        public void Leave() { mPlaced = false; }     // another ship, or another life: it begins right there

        // Changes only the place and how it is turned. they: the real player's own pose.
        public void Float(ref Pose mine, Pose they, double now)
        {
            var view = new Q4(they.Qx, they.Qy, they.Qz, they.Qw); var eyes = new P3((float)they.X, (float)they.Y, (float)they.Z); var to = eyes + view * new P3(0, 0, Ahead);
            var facing = view * Q4.About(P3.Up, 180); var step = (float)Math.Max(0, Math.Min(0.2, now - mMoved)) * Fast; mMoved = now;
            if (!mPlaced) { mPlaced = true; mGoes = false; mAt = to; mTurned = facing; }
            if ((mAt - eyes).Length > Far) mGoes = true;
            if (mGoes) { var left = to - mAt; if (left.Length <= Math.Max(step, There)) mGoes = false; else mAt += left.Unit * step; mTurned = facing; }
            mine.X = mAt.X; mine.Y = mAt.Y; mine.Z = mAt.Z; mine.Qx = mTurned.X; mine.Qy = mTurned.Y; mine.Qz = mTurned.Z; mine.Qw = mTurned.W;
        }
    }
}
