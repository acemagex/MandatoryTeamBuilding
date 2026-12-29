// What the PCs tell each other about hurt players who live (docs\design\damage-and-death.md, section 8): who is back, what was made in them, what a
// kit has closed, and what threw off debris. Deaths are in Killed (Hits.cs). No game code here, so it can be tested on its own.
using System;
using System.Collections.Generic;
using System.IO;

namespace ShipCoop
{
    // To everyone, on coming into the ship, on coming back from a death, and when somebody joins: which life it is, and since when.
    public sealed class Alive
    {
        public int Visit, Life; public double Since;
        public int Not;                 // the deadly hits up to this number didn't kill them, whatever the host said of them. 0: there was none

        public byte[] ToBytes() => Wire.Write(w => { w.Write(Visit); w.Write(Life); w.Write(Since); w.Write(Not); });
        public static Alive From(byte[] body)
        {
            var a = Wire.Parse(body, r => new Alive { Visit = r.ReadInt32(), Life = r.ReadInt32(), Since = r.ReadDouble(), Not = r.ReadInt32() });
            if (!HitRules.Time(a.Since) || a.Not < 0) throw new InvalidDataException("Bad time, or a hit without a number");
            return a;
        }
    }

    // Host to all: somebody's cutter, or a blast, has hit a player, and the host says that it counts.
    public sealed class WoundNews
    {
        public const byte Thin = 10, Thick = 200;   // mm: how wide a hole can be

        public int Visit, Life, Number, Seed;
        public byte Victim, By = Killed.Nobody;
        public ushort Claim;            // the shooter's number for it
        public HitDoes Does;
        public bool Closed, Old;        // Old: from before one joined, so nothing is heard or sprays
        public HurtCause Cause;
        public byte Bone; public Vec At, Way;
        public byte Wide;               // mm, for a hole
        public double When;

        public WoundNews Copy() => (WoundNews)MemberwiseClone();

        public byte[] ToBytes() => Wire.Write(w =>
        {
            w.Write(Visit); w.Write(Victim); w.Write(Life); w.Write(Number); w.Write(By); w.Write(Claim); w.Write((byte)((int)Does | (Closed ? 4 : 0) | (Old ? 8 : 0)));
            w.Write((byte)Cause); w.Write(Bone); At.Write(w); Way.Write(w); w.Write(Wide); w.Write(Seed); w.Write(When);
        });

        public static WoundNews From(byte[] body)
        {
            var bits = 0;
            var n = Wire.Parse(body, r => new WoundNews { Visit = r.ReadInt32(), Victim = r.ReadByte(), Life = r.ReadInt32(), Number = r.ReadInt32(), By = r.ReadByte(), Claim = r.ReadUInt16(), Does = (HitDoes)((bits = r.ReadByte()) & 3),
                Closed = (bits & 4) != 0, Old = (bits & 8) != 0, Cause = (HurtCause)r.ReadByte(), Bone = r.ReadByte(), At = Vec.Read(r), Way = Vec.ReadDirection(r), Wide = r.ReadByte(), Seed = r.ReadInt32(), When = r.ReadDouble() });
            if (n.Victim >= Session.MaxPlayers || (n.By >= Session.MaxPlayers && n.By != Killed.Nobody) || bits > 15 || n.Does > HitDoes.Limb || n.Cause > HurtCause.LimbOff || !HitRules.Time(n.When) || !HitRules.Near(n.At)) throw new InvalidDataException("Bad wound");
            var burnt = n.Cause == HurtCause.Stinger || n.Cause == HurtCause.StingerHead;
            if (!HitRules.Fits(burnt ? HitTool.Stinger : HitTool.Splitsaw, n.Does, n.Bone) || (burnt && (n.Wide < Thin || n.Wide > Thick))) throw new InvalidDataException("Bad wound");
            return n;
        }
    }

    // The victim's PC to all: a patch kit has closed every wound up to this number. Or a med kit has stopped the stumps among them from bleeding, and closed none.
    public sealed class Patched
    {
        public int Visit, Life, Last; public bool Stops;   // Stops: it was a med kit

        public byte[] ToBytes() => Wire.Write(w => { w.Write(Visit); w.Write(Life); w.Write(Last); w.Write(Stops); });
        public static Patched From(byte[] body) => Wire.Parse(body, r => new Patched { Visit = r.ReadInt32(), Life = r.ReadInt32(), Last = r.ReadInt32(), Stops = r.ReadBoolean() });
    }

    // The victim's PC to all: an impact or a blast that hurts, deadly or not. Only looks and sounds follow from it, as bits of suit that fly off.
    public sealed class HurtNews
    {
        const float Near = 3, Most = 1000, Fast = 200;   // metres from their eyes, health, and m/s

        public int Visit, Seed;
        public HurtCause Cause;
        public bool Pushed;             // after a blast, or thrown by somebody
        public Vec At, Way;             // seen from their eyes, in metres to the right, up and ahead, and which way it pushed them, one long or 0 0 0. At 0 0 0 with a speed: another player's push, and nothing solid
        public Vec Moving;              // how fast they are afterwards, in the world, in m/s
        public float Speed, Health;     // m/s at which they met it, or 0, and what it took
        public double When;
        public bool Pushes => Speed > 0 && At.Apart(new Vec()) < 0.01f;

        public byte[] ToBytes() => Wire.Write(w => { w.Write(Visit); w.Write((byte)Cause); w.Write(Pushed); At.Write(w); Way.Write(w); Moving.Write(w); w.Write(Speed); w.Write(Health); w.Write(Seed); w.Write(When); });
        public static HurtNews From(byte[] body)
        {
            var h = Wire.Parse(body, r => new HurtNews { Visit = r.ReadInt32(), Cause = (HurtCause)r.ReadByte(), Pushed = r.ReadBoolean(), At = Vec.Read(r), Way = Vec.Read(r), Moving = Vec.Read(r), Speed = r.ReadSingle(), Health = r.ReadSingle(), Seed = r.ReadInt32(), When = r.ReadDouble() });
            var way = h.Way.X * h.Way.X + h.Way.Y * h.Way.Y + h.Way.Z * h.Way.Z;
            if (h.Cause > HurtCause.LimbOff || h.At.Apart(new Vec()) > Near || !(way == 0 || (way > 0.9f && way < 1.1f)) || h.Moving.Apart(new Vec()) > Fast || !(h.Speed >= 0 && h.Speed <= Fast) || !(h.Health >= 0 && h.Health <= Most) || !HitRules.Time(h.When)) throw new InvalidDataException("Bad hurt");
            return h;
        }
    }

    // One goes out in a quarter second, the strongest. Two kinds don't wait for that, as the body would bend too late: what stops somebody who was just pushed, and a hard blow after a soft touch.
    public sealed class HurtsOut
    {
        const double Each = 0.25; const float Times = 1.5f, More = 2;   // much harder: so many times the last one, and so many m/s on top
        HurtNews mSolid, mPush, mSent; double mSince = double.MinValue;

        public void Add(HurtNews hurt)
        {
            if (hurt.Pushes) { if (mPush == null || hurt.Speed > mPush.Speed) mPush = hurt; }
            else if (mSolid == null || hurt.Health > mSolid.Health || (hurt.Health == mSolid.Health && hurt.Speed > mSolid.Speed)) mSolid = hurt;
        }

        // What a blow has cost is known only some frames after it. For the one that waits, if there still is one: else it has gone out by its speed alone.
        public void Costs(float health) { if (mSolid != null) mSolid.Health = Math.Max(mSolid.Health, health); }

        // In every frame: what to send now, or null. The first one goes at once. When both wait, a push that is harder than the hull sent them there, so it goes first.
        public HurtNews Next(double now)
        {
            var next = mPush != null && (mSolid == null || (mPush.Speed > mSolid.Speed && mPush.When <= mSolid.When)) ? mPush : mSolid;
            if (next == null || (now - mSince < Each && !Hurries(next))) return null;
            if (next == mSolid) mSolid = null; mPush = null; mSent = next; mSince = now; return next;
        }

        bool Hurries(HurtNews next) => mSent != null && ((mSent.Pushes && !next.Pushes) || next.Speed > mSent.Speed * Times + More);

        public void Clear() { mSolid = mPush = null; }
    }
}
