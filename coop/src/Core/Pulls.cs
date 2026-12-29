// No game code here, and no clock. docs/design/netcode/n4-owners.md has the reasons.
//
// Two players pull at one part. The host moves it then. Each player's PC says where it wants the part, how hard it pulls and how
// it brakes, and the host works that out against where the part really is. So nobody sends a force: a force that was right for
// where the part was a moment ago makes it swing.
using System;
using System.Collections.Generic;
using System.IO;

namespace ShipCoop
{
    // One hand or rope on one part. The numbers are for a speed-up and not a force, so what the part weighs is in them already.
    public struct Pull
    {
        public const int Size = 53, WithTurn = 36;         // bytes, and as many more when it turns the part too

        public ulong Part;
        public Vec Point;                                  // where it pulls, seen from the part
        public Vec Want, Speed;                            // where that point should be, in the bay, and how fast that place moves
        public float Spring, Damper;                       // m/s2 for each metre that it is away; and for each m/s that it goes otherwise
        public bool Middle;                                // it pulls at the part's middle, as the game's hands do, though it looks at the point
        public bool Turns;                                 // hands: and it should be turned like this
        public Rot Turn; public Vec Spin; public float TurnSpring, TurnDamper;
    }

    // From a joining player, 25 times a second while the host moves something that they pull at. It may get lost.
    public sealed class Pulled
    {
        public const int Header = 13, Most = 8;            // pulls in one message

        public int Visit;
        public double Time;                                // the end of the physics step that it was like this after, in session time
        public Pull[] Pulls = new Pull[0];

        public byte[] ToBytes()
        {
            return Wire.Write(w =>
            {
                w.Write(Visit); w.Write(Time); w.Write((byte)Pulls.Length);
                foreach (var p in Pulls)
                {
                    w.Write(p.Part); p.Point.Write(w); p.Want.Write(w); p.Speed.Write(w); w.Write(p.Spring); w.Write(p.Damper); w.Write((byte)((p.Middle ? 1 : 0) | (p.Turns ? 2 : 0)));
                    if (!p.Turns) continue;
                    w.Write((float)p.Turn.X); w.Write((float)p.Turn.Y); w.Write((float)p.Turn.Z); w.Write((float)p.Turn.W); p.Spin.Write(w); w.Write(p.TurnSpring); w.Write(p.TurnDamper);
                }
            });
        }

        public static Pulled From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var said = new Pulled { Visit = r.ReadInt32(), Time = r.ReadDouble() };
                var count = r.ReadByte();
                if (double.IsNaN(said.Time) || double.IsInfinity(said.Time) || count > Most) throw new InvalidDataException("Bad pull");
                said.Pulls = new Pull[count];
                for (var i = 0; i < count; i++)
                {
                    var p = new Pull { Part = r.ReadUInt64(), Point = Vec.Read(r), Want = Vec.Read(r), Speed = Vec.Read(r), Spring = Hard(r), Damper = Hard(r) };
                    var how = r.ReadByte();
                    if (how > 3) throw new InvalidDataException("Bad pull");
                    p.Middle = (how & 1) != 0; p.Turns = (how & 2) != 0; p.Turn = Sums.Straight;
                    if (p.Turns)
                    {
                        float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(), w = r.ReadSingle();
                        var length = Math.Sqrt(x * x + y * y + z * z + w * w);
                        if (!(length > 0.9 && length < 1.1)) throw new InvalidDataException("Bad rotation");
                        p.Turn = new Rot(x, y, z, w).Unit(); p.Spin = Vec.Read(r); p.TurnSpring = Hard(r); p.TurnDamper = Hard(r);
                    }
                    said.Pulls[i] = p;
                }
                return said;
            });
        }

        static float Hard(BinaryReader r) { var v = r.ReadSingle(); if (!(v >= 0 && v < 100000)) throw new InvalidDataException("Bad pull"); return v; }
    }

    // Hosting: the last that was heard of each player's pulls.
    public sealed class Pulling
    {
        sealed class Last { public Pull[] Pulls = new Pull[0]; public double Time = double.MinValue, Came; }

        readonly Last[] mLast = new Last[Session.MaxPlayers];

        public Pulling() { for (var i = 0; i < mLast.Length; i++) mLast[i] = new Last(); }

        // now: session time. False: something newer is here already.
        public bool Heard(int player, Pulled said, double now)
        {
            var last = mLast[player];
            if (said.Time <= last.Time && last.Time - said.Time < 1) return false;   // more than a second: their clock was put back
            last.Pulls = said.Pulls; last.Time = said.Time; last.Came = now;
            return true;
        }

        public Pull[] Of(int player) { return mLast[player].Pulls; }

        // How old it is. By its own time, but never less than how long it has been here: that player's clock may be ahead.
        public double Age(int player, double now) { return Math.Max(0, Math.Max(now - mLast[player].Time, now - mLast[player].Came)); }

        public void Left(int player) { mLast[player] = new Last(); }
        public void Clear() { for (var i = 0; i < mLast.Length; i++) Left(i); }
    }

    // How hard it is to move a body: what Unity knows about it.
    public struct Weight
    {
        public Vec Middle, Speed, Spin; public double Mass;
        public Vec Inertia; public Rot Axes;               // around its three main axes, and how those are turned in the bay

        // How many times as easily this point of it moves as its middle, whichever way across the arm it is pushed: never less than the worst of them.
        public double Loosest(Vec arm)
        {
            var size = arm.Size();
            if (size < 1e-3) return 1;
            var one = arm.Cross(Math.Abs(arm.X) < 0.6 * size ? new Vec(1, 0, 0) : new Vec(0, 1, 0)); one = one.Times(1 / one.Size());
            Vec a = arm.Cross(one), b = arm.Cross(arm.Cross(one).Times(1 / size));
            return 1 + Mass * (a.Dot(Gives(a)) + b.Dot(Gives(b)));
        }

        public Vec At(Vec point) { return Speed.Add(Spin.Cross(point.Minus(Middle))); }   // how fast that point of it moves

        public Vec Gives(Vec torque)                       // how it starts to turn under this
        {
            var v = Axes.Back.Of(torque);
            return Axes.Of(new Vec(Inertia.X > 0 ? v.X / Inertia.X : 0, Inertia.Y > 0 ? v.Y / Inertia.Y : 0, Inertia.Z > 0 ? v.Z / Inertia.Z : 0));
        }
    }

    // All pulls at one body in one physics step.
    public sealed class PullSum
    {
        // Seconds since the pull was right. Up to Fresh it counts in full while the host pulls at the part too: the host pulls at where it is now, and that calms it.
        // When only guests pull, nothing does, so then it is Guests. Both are worked out, not seen in the game yet: with Guests at 0.08 two far guests swing up.
        // From Old on it ends, at Gone it is over.
        public const double Fresh = 0.1, Guests = 0.06, Old = 0.15, Gone = 0.3;
        public const double Calm = 1.6;                    // times the root of the spring: the least damping. 2 would be exactly as much as it takes not to swing
        public const double Strongest = 50, StrongestTurn = 100;   // m/s2 and rad/s2, of all pulls together. Each by itself wouldn't do: two strong ones would cancel out, and nothing would brake the part any more
        const double Step = Stance.Step;

        struct One { public Vec At, Force; }

        readonly One[] mOnes = new One[2 * (Session.MaxPlayers * Pulled.Most)];   // two for each: what a rope's end does to the body's middle comes extra
        Weight mBody; Vec mTurn, mAll, mTwist;             // mAll: m/s2. mTwist: the torque of what doesn't pull at the middle
        double mHard, mHardTurn, mFresh;

        public int Count { get; private set; }
        public double Share { get; private set; }          // all of them together would be too much, for one physics step or at all: only this share is used
        public Vec At(int i) { return mOnes[i].At; }
        public Vec Force(int i) { return mOnes[i].Force.Times(Share); }   // newtons, at At(i)
        public Vec Turn { get { return mTurn.Times(1 / Math.Max(Math.Max(1, mHardTurn), mTurn.Size() / StrongestTurn)); } }   // rad/s2

        // host: they pull at it themselves in this step. A slack rope doesn't count.
        public void Begin(Weight body, bool host = false) { mBody = body; mFresh = host ? Fresh : Guests; mTurn = mAll = mTwist = new Vec(); mHard = mHardTurn = 0; Count = 0; Share = 1; }

        // at, turn: where the part is right now, here.
        public void Add(Pull pull, double age, Vec at, Rot turn)
        {
            if (age >= Gone || Count > mOnes.Length - 2) return;
            var fades = age <= Old ? 1 : (Gone - age) / (Gone - Old);
            // What is late swings more the harder it pulls. So a player who is far away pulls more softly. The place they pull towards
            // isn't carried on by its speed to make up for the delay: that would pull harder just where it begins to swing.
            var soft = Math.Min(1, mFresh / Math.Max(age, 1e-6));
            var point = at.Add(turn.Of(pull.Point));
            double spring = pull.Spring * soft * soft, damper = Math.Max(pull.Damper, Calm * Math.Sqrt(pull.Spring)) * soft;
            var gap = pull.Want.Minus(point);
            if (pull.Middle) { Vec all = gap.Times(spring).Add(pull.Speed.Minus(mBody.Speed).Times(damper)); Take(mBody.Middle, all, fades); mHard += fades * (Step * damper + Step * Step * spring); }
            else
            {
                // A rope at the end of a beam. A push there moves that end more than one at the middle would, and how much more depends
                // on the way it goes. So its damping only acts along the rope at that point, where this is known. Across the rope it acts on the
                // middle of the body: at the point, it would throw the beam's end to and fro more in every step, where a pull along the beam seems harmless.
                var arm = point.Minus(mBody.Middle); var long_ = gap.Size(); var way = long_ > 0.02 ? gap.Times(1 / long_) : new Vec();
                var along = pull.Speed.Minus(mBody.At(point)).Dot(way); var middle = pull.Speed.Minus(mBody.Speed); var around = arm.Cross(way);
                Take(point, gap.Times(spring).Add(way.Times(along * damper)), fades);
                Take(mBody.Middle, middle.Minus(way.Times(middle.Dot(way))).Times(damper), fades);
                double easier = 1 + mBody.Mass * around.Dot(mBody.Gives(around)), loosest = mBody.Loosest(arm);
                mHard += fades * Math.Max(easier * (Step * damper + Step * Step * spring), loosest * Step * Step * spring);   // the spring turns the beam towards the rope too
                // And nothing would end that turning: once the end is near, the way of the rope changes from step to step. So the spin that moves
                // this end is braked by itself, as much as it takes for the spring at this lever. A beam may still turn around its own length.
                var swings = mBody.Spin.Minus(arm.Times(mBody.Spin.Dot(arm) / Math.Max(1e-6, arm.Dot(arm)))); var brake = Calm * Math.Sqrt(pull.Spring * (loosest - 1)) * soft;
                mTurn = mTurn.Minus(swings.Times(brake * fades)); mHardTurn += fades * Step * brake;
            }
            Share = 1 / Math.Max(Math.Max(1, mHard), Math.Max(mAll.Size() / Strongest, mBody.Gives(mTwist).Size() / StrongestTurn));
            if (!pull.Turns) return;
            // The game's own sum for its hands: how far two of the three axes are off.
            Vec forward = turn.Of(new Vec(0, 0, 1)), up = turn.Of(new Vec(0, 1, 0));
            var off = forward.Cross(pull.Turn.Of(new Vec(0, 0, 1))).Add(up.Cross(pull.Turn.Of(new Vec(0, 1, 0))));
            double turnSpring = pull.TurnSpring * soft * soft, turnDamper = Math.Max(pull.TurnDamper, Calm * Math.Sqrt(2 * pull.TurnSpring)) * soft;
            mTurn = mTurn.Add(off.Times(turnSpring).Add(pull.Spin.Minus(mBody.Spin).Times(turnDamper)).Times(fades));
            mHardTurn += fades * (Step * turnDamper + 2 * Step * Step * turnSpring);
        }

        // goes: metres a second faster in each second.
        void Take(Vec at, Vec goes, double fades)
        {
            if (goes.Size() < 1e-6) return;
            var force = goes.Times(mBody.Mass * fades); mOnes[Count++] = new One { At = at, Force = force };
            mAll = mAll.Add(goes.Times(fades)); mTwist = mTwist.Add(at.Minus(mBody.Middle).Cross(force));
        }
    }
}
