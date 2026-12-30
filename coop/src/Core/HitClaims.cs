// "I hit them": what the shooter's PC saw counts (docs\design\damage-and-death.md, sections 3 and 8). It tells the host, and the host refuses only
// what can't be: a victim who is dead or safe, a rule that is off, a shot after the shooter's own death. No game code here, so it can be
// tested on its own.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    public enum HitTool : byte { Stinger, Splitsaw, Blast }   // Blast: about oneself, as each PC judges its own player there
    public enum HitDoes : byte { Deadly, Hole, Limb }

    // Shooter to host.
    public sealed class HitClaim
    {
        public int Visit;
        public ushort Number;           // the shooter's own count, so that the answer finds its claim
        public byte Victim;
        public HitTool Tool; public HitDoes Does;
        public byte Bone;               // the one that was hit first
        public Vec At, Way;             // in that bone's space: a point of the line and where it goes, or a point of the plane and which way it faces
        public double When;             // session time

        public byte[] ToBytes() => Wire.Write(w => { w.Write(Visit); w.Write(Number); w.Write(Victim); w.Write((byte)Tool); w.Write((byte)Does); w.Write(Bone); At.Write(w); Way.Write(w); w.Write(When); });

        public static HitClaim From(byte[] body)
        {
            var c = Wire.Parse(body, r => new HitClaim { Visit = r.ReadInt32(), Number = r.ReadUInt16(), Victim = r.ReadByte(), Tool = (HitTool)r.ReadByte(), Does = (HitDoes)r.ReadByte(), Bone = r.ReadByte(), At = Vec.Read(r), Way = Vec.ReadDirection(r), When = r.ReadDouble() });
            if (c.Victim >= Session.MaxPlayers || c.Tool > HitTool.Blast || c.Does > HitDoes.Limb || !HitRules.Fits(c.Tool, c.Does, c.Bone) || !HitRules.Near(c.At) || !HitRules.Time(c.When)) throw new InvalidDataException("Bad hit");
            return c;
        }
    }

    public static class HitRules
    {
        public static double Safe => Dials.Wounds.Safe;     // seconds after coming back
        public static double Answer => Dials.Wounds.Claim;  // seconds: without one the shooter shows the figure whole again
        public const int Often = 8;         // claims a second by one player on another, by when they hit. No tool can do more
        public const double Ahead = 0.1;           // seconds: clocks differ a little, but nobody hits from the future

        public static bool Near(Vec at) => at.Apart(new Vec()) <= 1;            // metres from the bone's joint
        public static bool Time(double when) => when > -1e9 && when < 1e9;      // also false for NaN

        // A beam's line, for a claim: the place where it hits, half a metre earlier, so that the way into the body is on it too. All as the bone sees it, which has to be near.
        public static P3 Before(P3 hit, P3 way) { var early = hit - way.Unit * 0.5f; return early.Length < 0.99f ? early : hit; }

        static bool IsLimb(int bone) => Bones.IsArm(bone) || Bones.IsLeg(bone);

        // What a tool can do, and where.
        public static bool Fits(HitTool tool, HitDoes does, int bone)
        {
            if (bone >= Bones.Count) return false;
            if (does == HitDoes.Limb) return tool != HitTool.Stinger && IsLimb(bone);
            if (does == HitDoes.Hole) return tool == HitTool.Stinger;
            return tool == HitTool.Splitsaw || (tool == HitTool.Stinger && Bones.Limb(bone) == Bones.Limb(Bones.Head));
        }
    }

    public enum Refusal { None, Again, TooMany, NobodyThere, Safe, Dead, RuleOff, ShooterDead, NoTool, LimbGone, LimbThere }

    // On the host: who lives, since when, and what they have lost. It says yes or no to each claim, and gives each wound its number.
    public sealed class HitJudge
    {
        readonly bool mLasting;     // a hit leaves a hole or a stump until a kit or the next life. Else it only costs health, and there is nothing to remember
        public HitJudge(bool lasting) { mLasting = lasting; }

        struct Off { public int Bone; public byte By; }   // where it came off, and by whom

        sealed class One
        {
            public int Life; public double Since; public bool Known, Here, Dead; public double DeadAt;   // Known: they have said which life it is
            public readonly Dictionary<int, Off> Lost = new Dictionary<int, Off>(); // limbs, as Bones.Limb counts them
            public readonly Dictionary<int, LimbBack> Sold = new Dictionary<int, LimbBack>();   // new limbs that are still on, as they are said again: for nothing
            public readonly List<WoundNews> Wounds = new List<WoundNews>();         // of this life, for whoever joins
            public WoundNews Deadly;                                                // the hit that kills them, until their own PC tells of the death. It is said again to whoever comes back: their PC may have hung
            public readonly HashSet<ushort> Heard = new HashSet<ushort>();          // their own claims
            public readonly List<KeyValuePair<int, double>> Lately = new List<KeyValuePair<int, double>>();   // whom they hit when
        }
        readonly Dictionary<int, One> mAll = new Dictionary<int, One>();
        int mNumber;                // of the last wound

        // Every PC hears the numbers of all wounds and sales. Whoever becomes the host in the same ship counts on from there: a wound with a number that is known already would count for nothing, and a sale
        // up to a lower number than the lost limb's would give nothing back.
        public void Heard(int number) { if (number > mNumber) mNumber = number; }

        One Of(int player) { if (!mAll.TryGetValue(player, out var one)) mAll[player] = one = new One(); return one; }

        // They are in the ship, with this life since then. The moment can change for the same life: in the next ship, and when another host's clock counts.
        public void Lives(int player, int life, double since, int not = 0)
        {
            var one = Of(player);
            if (one.Known && one.Life == life) { if (!one.Dead) one.Since = since; if (one.Deadly != null && one.Deadly.Number <= not) one.Deadly = null; return; }   // whoever has died since stays dead: it was said before that, and is late
            one.Known = true; one.Dead = false; one.Life = life; one.Since = since; one.Lost.Clear(); one.Sold.Clear(); one.Wounds.Clear(); one.Deadly = null;
        }

        // False when it was known already: two deaths of one life are one, and old ones are said again to whoever comes into the ship.
        public bool Died(int player, int life, double when)
        {
            var one = Of(player);
            if (one.Known && (life < one.Life || (one.Dead && one.Life == life))) return false;
            one.Known = true; one.Life = life; one.Dead = true; one.DeadAt = when;
            return true;
        }

        public void Here(int player, bool here) { Of(player).Here = here; }         // and not loading, or in the Hab
        // Their number is somebody else's now, who doesn't pay for what they cut off.
        public void Gone(int player)
        {
            mAll.Remove(player);
            foreach (var one in mAll.Values) foreach (var lost in one.Lost.Where(l => l.Value.By == player).ToArray()) one.Lost[lost.Key] = new Off { Bone = lost.Value.Bone, By = Killed.Nobody };
        }
        public void Back(int player) { Of(player).Heard.Clear(); }                  // connected anew: a restarted game counts its claims from 1 again, and nothing of before is still on its way
        public int LifeOf(int player) => Of(player).Life;
        public bool Knows(int player, int life) => mAll.TryGetValue(player, out var one) && one.Known && one.Life == life;

        // allowed: the crew rule for cutters. has: whether the shooter has that tool. wound: what to tell everyone.
        public Refusal Judge(int shooter, HitClaim claim, bool allowed, bool has, byte wide, int seed, double now, out WoundNews wound)
        {
            wound = null;
            var when = Math.Min(claim.When, now + HitRules.Ahead);
            var by = Of(shooter); var one = Of(claim.Victim); var own = claim.Tool == HitTool.Blast;
            if (!by.Heard.Add(claim.Number)) return Refusal.Again;
            if (own != (shooter == claim.Victim)) return Refusal.NoTool;            // nobody shoots themselves, and nobody speaks for another one's blast
            by.Lately.RemoveAll(l => Math.Abs(when - l.Value) >= 1);   // not by when they are read: a host whose PC hung reads those of many seconds at once
            if (by.Lately.Count(l => l.Key == claim.Victim) >= HitRules.Often) return Refusal.TooMany;
            by.Lately.Add(new KeyValuePair<int, double>(claim.Victim, when));
            if (!one.Here || !one.Known) return Refusal.NobodyThere;
            if (one.Dead) return Refusal.Dead;
            if (when < one.Since) return Refusal.Dead;                              // it hit the life before this one
            if (!own)
            {
                if (!allowed) return Refusal.RuleOff;
                if (!has) return Refusal.NoTool;
                if (when - one.Since < HitRules.Safe) return Refusal.Safe;
                if (!by.Known || (by.Dead ? when > by.DeadAt : when < by.Since)) return Refusal.ShooterDead;   // a shot before one's own death counts
            }
            var limb = Bones.Limb(claim.Bone);
            if (one.Lost.TryGetValue(limb, out var off) && (claim.Does == HitDoes.Limb || (claim.Does == HitDoes.Hole && claim.Bone >= off.Bone))) return Refusal.LimbGone;   // what is left of it can still be hit, and a cut at the shoulder kills
            if (mLasting && claim.Does == HitDoes.Limb) { one.Lost[limb] = new Off { Bone = claim.Bone, By = own ? Killed.Nobody : (byte)shooter }; one.Sold.Remove(limb); }   // or its old sale would give it back for nothing
            wound = new WoundNews
            {
                Visit = claim.Visit, Victim = claim.Victim, Life = one.Life, Number = ++mNumber, By = own ? Killed.Nobody : (byte)shooter, Claim = claim.Number, Does = claim.Does,
                Cause = own ? HurtCause.Explosion : claim.Tool == HitTool.Stinger ? claim.Does == HitDoes.Deadly ? HurtCause.StingerHead : HurtCause.Stinger : claim.Does == HitDoes.Deadly ? HurtCause.Splitsaw : HurtCause.LimbOff, Bone = claim.Bone, At = claim.At, Way = claim.Way, Wide = wide, Seed = seed, When = when
            };
            if (mLasting) { if (claim.Does == HitDoes.Deadly) one.Deadly = wound; else one.Wounds.Add(wound); }
            return Refusal.None;
        }

        // False when it is about an earlier life, or nothing was open. Nor does a med kit close anything.
        public bool Patched(int player, Patched patched)
        {
            var one = Of(player);
            if (one.Dead || one.Life != patched.Life || patched.Stops) return false;
            var some = false;
            foreach (var wound in one.Wounds) if (!wound.Closed && wound.Number <= patched.Last) { wound.Closed = true; some = true; }
            return some;
        }

        // They buy a new limb for themselves. Whoever cut it off pays, as with a clone, if they are in the ship. Else they do so themselves. Once: the second press finds the limb there. All wounds of the old one go with it.
        // LimbThere with an answer: they have bought it and don't know, as their connection was gone. Then they are told once more, and nobody pays again.
        // Of whoever has come back under another number nothing is known here, and of nobody when another PC has become the host. The kiosk offers only what is missing on the buyer's own PC, so they get it, and pay themselves.
        public Refusal Sells(int player, LimbAsk ask, int price, out LimbBack back)
        {
            back = null; var one = Of(player);
            if (!one.Here || !one.Known) return Refusal.NobodyThere;
            if (one.Dead || one.Deadly != null || one.Life != ask.Life) return Refusal.Dead;
            if (!mLasting) return Refusal.LimbThere;
            if (!one.Lost.TryGetValue(ask.Limb, out var off)) { if (one.Sold.TryGetValue(ask.Limb, out back)) return Refusal.LimbThere; off.By = Killed.Nobody; }
            one.Lost.Remove(ask.Limb); one.Wounds.RemoveAll(w => Bones.Limb(w.Bone) == ask.Limb);
            back = new LimbBack { Visit = ask.Visit, Life = one.Life, Last = mNumber, Price = price, Player = (byte)player, Limb = ask.Limb, Payer = off.By != Killed.Nobody && Of(off.By).Here ? off.By : (byte)player };
            one.Sold[ask.Limb] = new LimbBack { Visit = back.Visit, Life = back.Life, Last = back.Last, Price = 0, Player = back.Player, Limb = back.Limb, Payer = back.Player };
            return Refusal.None;
        }

        // The same for whoever comes back. Those who know it do nothing.
        public LimbBack[] Sales() => mAll.Values.Where(o => !o.Dead).SelectMany(o => o.Sold.Values).OrderBy(b => b.Player * 10 + b.Limb).ToArray();

        // For somebody who joins.
        public WoundNews[] Old() => mAll.Values.Where(o => !o.Dead).SelectMany(o => o.Deadly == null ? o.Wounds : o.Wounds.Concat(new[] { o.Deadly })).OrderBy(w => w.Number).Select(w => { var old = w.Copy(); old.Old = true; return old; }).ToArray();
        public void Whole() { foreach (var one in mAll.Values) { one.Lost.Clear(); one.Sold.Clear(); one.Wounds.Clear(); one.Deadly = null; } }   // in the next ship everybody has all their limbs again
        public void Clear() { mAll.Clear(); }     // the numbers of wounds go on
    }

    // On the host: when each of the others last had the cutter in their hand, by the time in their own positions. A claim has the time of the same clock, so it doesn't matter how late this PC reads the two.
    // After it has hung it reads all of them in one frame, the positions first, and only then draws anybody.
    public sealed class CutterSeen
    {
        const double Puts = 2;   // seconds: it can have been put away just before the claim
        readonly double[] mLast = Enumerable.Repeat(double.MinValue, Session.MaxPlayers).ToArray();

        // Each position, in their order. One from before the last cutter is by the clock of another host.
        public void Shows(int player, Tool tool, double time) { if (tool == Tool.Cutter) mLast[player] = time; else if (time < mLast[player]) Gone(player); }
        public bool Had(int player, double when) => when - mLast[player] < Puts;
        public void Gone(int player) { mLast[player] = double.MinValue; }
    }

    // On the shooter's PC: what it shows already, and the host has not said yet.
    public sealed class HitsShown
    {
        readonly Dictionary<ushort, double> mOpen = new Dictionary<ushort, double>();
        ushort mNext;

        public ushort Claim(double now) { var number = ++mNext; mOpen[number] = now; return number; }
        public bool Answered(ushort number) => mOpen.Remove(number);

        // Those that the host hasn't answered in time: whole again.
        public ushort[] Undo(double now)
        {
            if (mOpen.Count == 0) return Array.Empty<ushort>();   // asked in every frame
            var late = mOpen.Where(o => now - o.Value > HitRules.Answer).Select(o => o.Key).ToArray();
            foreach (var number in late) mOpen.Remove(number);
            return late;
        }
    }
}
