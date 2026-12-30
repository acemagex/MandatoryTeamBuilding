// What happened to this PC's own player lately. From that it says what a hurt was, what a death is called, and whose doing it was
// (docs\design\damage-and-death.md, sections 3 and 7). No game code here, so it can be tested on its own.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public sealed class Past
    {
        public const double Seconds = Reach.BlameSeconds;   // so long after a throw, a cut in the ship, a blast or letting go it is still their doing
        public const double AirSeconds = 3;                 // hitting something so soon after the air pulled is still the air's
        const double Same = 0.25;                           // a knock and what the game takes for it
        const double Soon = 2;                              // a hurt, and the death by it
        const double Drips = 1;                             // choking takes a little in every frame: told once a second
        const int Nobody = Hurt.Nobody;

        public int Me = Nobody;
        public int Life = 1;   // goes up with every death. The game begins with a random one, so that a restart doesn't give the same numbers again

        // One thing the game is about to take, as it stands in its list.
        public struct Loss { public HurtCause Cause; public int By; public ulong With; public float Health; public int Pips; public bool Known; }

        // How the game puts an amount: added, set to a share of the most, a share of the most added, or set. What it takes, never below 0.
        public static float Taken(int way, float amount, float now, float most) => Math.Max(0, way == 1 ? now - amount * most : way == 2 ? -amount * most : way == 3 ? now - amount : -amount);

        // The other way round: what a kit gives, as far as there is room for it.
        public static float Given(int way, float amount, float now, float most) => Math.Max(0, Math.Min(most - now, way == 1 ? amount * most - now : way == 2 ? amount * most : way == 3 ? amount - now : amount));

        int Other(int player) => player == Me ? Nobody : player;

        // ---- What others did to this player

        int mDid = Nobody; double mDidAt = double.MinValue;

        // Hit, threw, pushed or pulled them.
        public void Did(int by, double now) { if (Other(by) < 0) return; mDid = by; mDidAt = now; }
        int LastDid(double now) => now - mDidAt <= Seconds ? mDid : Nobody;

        // Out of the work area. Whoever sent them there keeps the name until they are back.
        bool mOutside; int mOutBy = Nobody;
        public void Outside(bool outside, double now)
        {
            if (outside == mOutside) return;
            mOutside = outside;
            mOutBy = outside ? LastDid(now) : Nobody;
        }

        // Set on fire by a player. Theirs until it is out.
        int mLitBy = Nobody;
        public void Lit(int by) { mLitBy = Other(by); }
        public void Out() { mLitBy = Nobody; }
        public bool IsLit => mLitBy >= 0;

        // ---- What the ship did

        struct Bang { public HurtCause Cause; public int By; public double At; }
        Bang mNear = new Bang { At = double.MinValue }, mAnywhere = new Bang { At = double.MinValue };

        // reached: it pushed or hurt this player. One further off can still open the hull.
        public void Blast(HurtCause cause, int by, bool reached, double now)
        {
            var bang = new Bang { Cause = cause, By = Other(by), At = now };
            mAnywhere = bang;
            if (reached) mNear = bang;
        }

        // Somebody threw, pushed, pulled or hit them, or a blast reached them, not long ago.
        public bool Pushed(double now) => LastDid(now) != Nobody || now - mNear.At <= Seconds;

        Bang mPull = new Bang { At = double.MinValue }; double mPulledAt = double.MinValue;

        // While the air pulls, in every frame. by: who made the hole.
        public void Pulls(int by, double now)
        {
            if (now - mPulledAt > 1)   // a new one
                mPull = now - mAnywhere.At <= Seconds ? mAnywhere : new Bang { Cause = HurtCause.Decompression, By = Other(by), At = now };
            mPulledAt = now;
        }

        public struct Knock { public float Speed, Push; public ulong With; public int By; public Vec At, On, Way, Against; public bool Came; internal double When; }   // as in Hurt
        Knock mKnock = new Knock { When = double.MinValue }, mSqueeze = new Knock { When = double.MinValue };

        // Something hit them, or they hit it. by: who had it last. Of several before the game takes anything, the hardest.
        public void Hit(Knock knock, double now)
        {
            if (now - mKnock.When <= Same && mKnock.Speed >= knock.Speed) return;
            knock.When = now; mKnock = knock;
        }
        public void Squeezed(Knock knock, double now) { knock.When = now; mSqueeze = knock; }

        // ---- Wounds: what empties the suit. The name belongs to the wound and not to a clock

        sealed class Open { public HurtCause Kind, From; public int By, Number, Limb; public bool Patched, Sold; }   // Sold: it went with a limb that they have a new one for
        readonly List<Open> mWounds = new List<Open>();   // the oldest first

        // kind: LimbOff, Stinger (a hole) or Helmet. from: what made it, when that is the name of the death too, as with an arm that a blast took. number: the wound's, limb: the one that it is in (Bones.Limb).
        public void Wound(HurtCause kind, int by, HurtCause from = HurtCause.Unknown, int number = 0, int limb = 0)
        {
            if (kind == HurtCause.Helmet) { var old = mWounds.Find(w => w.Kind == kind); if (old != null && !old.Patched) return; mWounds.Remove(old); }
            mWounds.Add(new Open { Kind = kind, By = Other(by), From = from == HurtCause.Unknown ? kind : from, Number = number, Limb = limb });
        }

        // A new limb from the kiosk, as in OpenWounds.NewLimb. Its wounds aren't forgotten: they have let air out, and whoever chokes on that is still named after them. But only when there is nothing else to name.
        public void NewLimb(int limb, int last) { foreach (var wound in mWounds) if (limb > 0 && wound.Limb == limb && wound.Number <= last) wound.Sold = true; }

        // In every frame: whether the suit holds, with no wound open in it, and whether there is air in it. Only one after the other heals a wound.
        public void Suit(bool holds, bool air)
        {
            if (mWounds.Count == 0) return;
            if (holds) foreach (var wound in mWounds) wound.Patched = true;
            if (air) mWounds.RemoveAll(w => w.Patched);
        }
        public int Wounds => mWounds.Count;

        // Choking and bleeding are called after the wound: a stump before a hole before a helmet, and of two alike the older one. What went with a sold limb comes after all others.
        Open Bleeds() => Bleeds(false) ?? Bleeds(true);
        Open Bleeds(bool sold) { foreach (var kind in new[] { HurtCause.LimbOff, HurtCause.Stinger, HurtCause.Helmet }) { var wound = mWounds.Find(w => w.Kind == kind && w.Sold == sold); if (wound != null) return wound; } return null; }

        // ---- What is taken

        struct Ours { public HurtCause Cause; public int By; public float Health; public double When; }
        readonly List<Ours> mOurs = new List<Ours>();

        // This mod itself is about to take health for a hit that it has told already. The game counts it as an impact.
        public void Take(HurtCause cause, int by, float health, double now) { if (health > 0) mOurs.Add(new Ours { Cause = cause, By = by, Health = health, When = now }); Did(by, now); }

        Hurt mLast;                        // what took health last, while there was some
        float mDripped; double mDripAt = double.MinValue;

        // The game takes these now, all in one go. What comes back is what has to be told: one for each cause, the first in rank first.
        // It keeps no list of it: call Died when the game says that they did.
        public List<Hurt> Took(double now, float health, int pips, IEnumerable<Loss> losses)
        {
            var told = new List<Hurt>();
            if (health <= 0) return told;   // dead already
            mOurs.RemoveAll(o => now - o.When > Soon);   // the game never took those: nobody could be hurt then
            var all = losses.Select(Known).Where(l => l.Health > 0 || l.Pips > 0).ToList();
            Hurt first = null; var left = pips;
            foreach (var some in all.GroupBy(l => l.Cause).OrderBy(g => Causes.Rank(g.Key)))
            {
                var hurt = Make(some.Key, some.ToList(), now);
                if (first == null && hurt.Lost > 0) first = hurt;
                if (left > 0 && hurt.Pips > 0 && (left -= hurt.Pips) <= 0) Wound(HurtCause.Helmet, hurt.By);
                if (some.All(l => l.Known)) continue;
                if (hurt.Cause == HurtCause.NoAir && !Drip(hurt, now)) continue;
                told.Add(hurt);
            }
            if (first != null) mLast = first;
            return told;
        }

        Loss Known(Loss loss)
        {
            var i = loss.Cause != HurtCause.Impact || loss.With != 0 ? -1 : mOurs.FindIndex(o => Math.Abs(o.Health - loss.Health) < 0.01f);
            if (i < 0) return loss;
            loss.Cause = mOurs[i].Cause; loss.By = mOurs[i].By; loss.Known = true;
            mOurs.RemoveAt(i);
            return loss;
        }

        Hurt Make(HurtCause cause, List<Loss> some, double now)
        {
            var with = some.FirstOrDefault(l => l.With != 0).With; var by = some[0].By;
            var hurt = new Hurt { Who = Me, Life = Life, Cause = cause, Last = cause, With = with, Lost = some.Sum(l => l.Health), Pips = some.Sum(l => l.Pips), When = now };
            hurt.Strength = hurt.Lost;
            var knock = cause == HurtCause.Crushed ? mSqueeze : mKnock;
            if ((cause == HurtCause.Impact || cause == HurtCause.Crushed) && now - knock.When <= Same)
            {
                hurt.Placed = true; hurt.At = knock.At; hurt.On = knock.On; hurt.Way = knock.Way; hurt.Against = knock.Against; hurt.Fast = knock.Speed; hurt.Push = knock.Push; by = knock.By;
                if (knock.With != 0) hurt.With = knock.With;
                if (cause == HurtCause.Impact) { hurt.Strength = knock.Speed; hurt.Came = knock.Came; }
            }
            if (cause == HurtCause.Explosion && now - mNear.At <= Seconds) { hurt.Cause = hurt.Last = mNear.Cause; by = mNear.By; }
            if (cause == HurtCause.Fire && with == 0 && mLitBy >= 0) by = mLitBy;
            if (cause == HurtCause.Bounds) by = mOutBy;
            if (cause == HurtCause.NoAir && Bleeds() is Open wound && wound.By >= 0) by = wound.By;   // however long ago, as with the death by it
            hurt.By = Other(by) >= 0 ? by : LastDid(now);
            return hurt;
        }

        bool Drip(Hurt hurt, double now)
        {
            mDripped += hurt.Lost;
            if (now - mDripAt < Drips) return false;
            hurt.Lost = hurt.Strength = mDripped; mDripped = 0; mDripAt = now;
            return true;
        }

        // What it was, when somebody has to know in the moment of the death: Died comes later in that frame. Nothing is forgotten by it.
        public Hurt Dying(double now)
        {
            var death = mLast != null && now - mLast.When <= Soon ? mLast.Copy() : new Hurt { Who = Me, By = LastDid(now), When = now };
            Name(death);
            return death;
        }

        // The game says that they are dead. Everything that led to it is forgotten: the next life begins with nothing.
        public Hurt Died(double now)
        {
            var death = Dying(now);
            death.Life = Life++;
            death.Deadly = true;
            Forget();
            return death;
        }

        // They die although the game takes nothing: in Free Play.
        public Hurt Dies(HurtCause cause, int by, double now)
        {
            var death = new Hurt { Who = Me, By = Other(by), Cause = cause, Last = cause, Life = Life++, Deadly = true, When = now };
            Forget();
            return death;
        }

        // A chain is called after its first link, and by what caused that.
        void Name(Hurt death)
        {
            var at = death.When;
            HurtCause from; int by;
            if (death.Last == HurtCause.NoAir || death.Last == HurtCause.LimbOff)
            {
                var wound = Bleeds();
                if (wound == null) return;
                from = wound.From; by = wound.By;
            }
            else if (death.Last == HurtCause.Impact && at - mNear.At <= Seconds) { from = mNear.Cause; by = mNear.By; }
            else if (death.Last == HurtCause.Impact && at - mPulledAt <= AirSeconds) { from = mPull.Cause; by = mPull.By; }
            else return;
            death.Cause = from;
            death.By = by >= 0 ? by : LastDid(at);
        }

        public void Forget()
        {
            mDid = mOutBy = mLitBy = Nobody; mDidAt = mPulledAt = mDripAt = double.MinValue; mOutside = false;
            mNear = mAnywhere = mPull = new Bang { At = double.MinValue };
            mKnock = mSqueeze = new Knock { When = double.MinValue };
            mWounds.Clear(); mOurs.Clear(); mLast = null; mDripped = 0;
        }

        // Their number belongs to somebody else now.
        public void Forget(int player)
        {
            if (mDid == player) mDid = Nobody;
            if (mOutBy == player) mOutBy = Nobody;
            if (mLitBy == player) mLitBy = Nobody;
            if (mNear.By == player) mNear.By = Nobody;
            if (mAnywhere.By == player) mAnywhere.By = Nobody;
            if (mPull.By == player) mPull.By = Nobody;
            if (mKnock.By == player) mKnock.By = Nobody;
            if (mSqueeze.By == player) mSqueeze.By = Nobody;
            if (mLast != null && mLast.By == player) mLast.By = Nobody;
            foreach (var wound in mWounds) if (wound.By == player) wound.By = Nobody;
        }
    }

    // Who had which part of the ship last, and who cut it.
    public sealed class PartsPast
    {
        const double Longest = 60;    // the design's dial goes no further
        const int Many = 2000;        // then what is older goes

        struct Mark { public int Had, Cut; public double HadAt, CutAt; }
        readonly Dictionary<ulong, Mark> mAll = new Dictionary<ulong, Mark>();

        Mark Of(ulong part) => mAll.TryGetValue(part, out var mark) ? mark : new Mark { Had = Hurt.Nobody, Cut = Hurt.Nobody, HadAt = double.MinValue, CutAt = double.MinValue };

        // Held, grappled, tethered or thrown by them now.
        public void Has(ulong part, int player, double now) { if (part == 0 || player < 0) return; var mark = Of(part); mark.Had = player; mark.HadAt = now; Keep(part, mark, now); }
        public void Cut(ulong part, int player, double now) { if (part == 0 || player < 0) return; var mark = Of(part); mark.Cut = player; mark.CutAt = now; Keep(part, mark, now); }

        public int HadBy(ulong part, double now) { var mark = Of(part); return now - mark.HadAt <= Past.Seconds ? mark.Had : Hurt.Nobody; }
        public int CutBy(ulong part, double now) { var mark = Of(part); return now - mark.CutAt <= Past.Seconds ? mark.Cut : Hurt.Nobody; }

        void Keep(ulong part, Mark mark, double now)
        {
            if (mAll.Count >= Many && !mAll.ContainsKey(part))
                foreach (var old in mAll.Where(m => now - Math.Max(m.Value.HadAt, m.Value.CutAt) > Longest).Select(m => m.Key).ToArray()) mAll.Remove(old);
            mAll[part] = mark;
        }

        public void Forget() { mAll.Clear(); }
        public void Forget(int player)
        {
            foreach (var part in mAll.Keys.ToArray()) { var mark = mAll[part]; if (mark.Had == player) mark.Had = Hurt.Nobody; if (mark.Cut == player) mark.Cut = Hurt.Nobody; mAll[part] = mark; }
        }
    }
}
