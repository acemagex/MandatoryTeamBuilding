// What somebody who is hurt utters, when and how loudly: a cry at the wound that goes by what did it, groans for as long as it is bad, weaker and rarer towards the end, choking without air,
// and nothing at all from the moment of death. They have one mouth: a stronger cry cuts off a weaker one, and never the other way round. What it is made of: Voices.cs. Played and sent by src\Cries.cs. No game code here.
using System;
using System.IO;

namespace ShipCoop
{
    public struct Utterance
    {
        public Uttered What; public float Loud;   // Loud: 0 to 1
        public bool Own, Radio;                   // whether this player hears it from us, and whether the others do
        public bool Any => What != Uttered.Nothing && (Own || Radio);
    }

    public sealed class Throat
    {
        const double RadioEvery = 4;              // seconds (the owner)
        const double Together = 1;                // seconds: both beams of a splitsaw, or a limb and then the trunk, are one scream
        const float Small = 0.08f;                // of the whole health: less isn't worth a cry over the radio
        const float LimbPain = 0.6f, HolePain = 0.35f, Notices = 0.12f;

        readonly Random mChance;
        float mPain; bool mOver, mOwn; double mUntil, mNext, mRadio, mSudden, mBegan; Uttered mNow;   // mOwn: this player hears it from us

        public Throat(int seed) { mChance = new Random(seed); Clear(); }

        public float Pain => mPain;               // 0 to 1
        public bool Busy(double now) => now < mUntil;

        // At a blow, or in a fire. Wounds aren't here (Wounded), and radiation, bounds and air hurt in little steps.
        public static Uttered Of(HurtCause cause) => cause switch
        {
            HurtCause.Fire => Uttered.Burnt, HurtCause.OwnCutter => Uttered.Burnt, HurtCause.Current => Uttered.Shocked, HurtCause.Cold => Uttered.Frozen, HurtCause.Crushed => Uttered.Scream,
            HurtCause.Explosion => Uttered.Struck, HurtCause.Reactor => Uttered.Struck, HurtCause.Decompression => Uttered.Struck, HurtCause.Impact => Uttered.Struck, HurtCause.Barge => Uttered.Struck, _ => Uttered.Nothing
        };

        // At once, and not slowly by a wound, without air or by radiation: then they die in the middle of a cry.
        static bool Sudden(HurtCause cause) => Of(cause) != Uttered.Nothing || cause is HurtCause.Splitsaw or HurtCause.StingerHead or HurtCause.Furnace or HurtCause.Processor;

        // Another life, another ship.
        public void Clear() { mPain = 0; mOver = mOwn = false; mUntil = mRadio = mSudden = mBegan = double.MinValue; mNext = double.MaxValue; mNow = Uttered.Nothing; }

        // What is played now takes so long.
        public void Lasts(double now, double seconds) { if (mNext != double.MaxValue) mNext += now + seconds - mUntil; mUntil = now + seconds; }

        // The game is about to play a cry of its own. False: ours is stronger, as after a wound, which costs health as well. Else ours has to end.
        public bool Yields(double now)
        {
            if (mOwn && Busy(now) && Utter.Rank(mNow) > Utter.Rank(Uttered.Groan)) return false;
            mNow = Uttered.Struck; mOwn = false; mUntil = now + 1.2; if (mNext != double.MaxValue) mNext = Math.Max(mNext, mUntil + 1);
            return true;
        }

        // A cutter, or a blast, has made a hole or taken a limb. That is always heard, by everybody.
        public Utterance Wounded(double now, bool limb)
        {
            if (mOver) return default;
            mPain = limb ? 1 : Math.Min(1, Math.Max(mPain, 0.5f) + 0.2f);
            var what = limb ? Uttered.Scream : Uttered.Burnt;
            return Busy(now) && Utter.Rank(what) < Utter.Rank(mNow) ? default : Say(now, what, 1, true, true, 1.5);
        }

        // The game took health. It has cries of its own for that, so only the others hear ours. part: of the whole health.
        public Utterance Hurt(double now, HurtCause cause, float part, bool deadly)
        {
            if (mOver) return default;
            var what = Of(cause);
            if (deadly)   // the cut follows
            {
                var again = now - mSudden < Together || (mNow == Uttered.Scream && now - mBegan < Together); if (Sudden(cause)) mSudden = now;
                return cause == HurtCause.Splitsaw && !again ? Say(now, Uttered.Scream, 1, false, true, 1.5) : default;   // the owner: a scream when somebody is splitsawed. The others hear it for a second (Cries.cs)
            }
            mPain = Math.Min(1, mPain + 1.5f * Math.Max(0, part));
            if (what == Uttered.Nothing || !(part >= Small) || now - mRadio < RadioEvery || (Busy(now) && Utter.Rank(what) <= Utter.Rank(mNow))) return default;
            return Say(now, what, Math.Min(1, 0.5f + 2 * part), false, true, 1.2);
        }

        // In every frame. bleeds: a limb is off, and nothing has stopped the blood. open: any wound is, also a hole, or a stump after a med kit. breathes: the game itself plays this player's panicked breath. longer: how much longer than usual it is between two groans.
        public Utterance Step(double now, float seconds, Dying dying, bool bleeds, bool open, bool breathes, float longer = 1)
        {
            if (dying.Dead)
            {
                if (mOver) return default;
                var sudden = now - mSudden < 1; Clear(); mOver = true;
                return new Utterance { What = sudden ? Uttered.Cut : Uttered.Gone, Loud = 1, Own = true, Radio = true };
            }
            if (mOver) Clear();

            var chokes = dying.Breathless >= 0.5f; var takes = dying.Of == DyingOf.Air || dying.Of == DyingOf.Blood; var end = takes ? dying.Near : 0;
            var least = bleeds ? LimbPain : open ? HolePain : dying.Of == DyingOf.Blood ? HolePain : 0;
            mPain = Math.Max(least, mPain - seconds / (least > 0 ? 40 : 12));

            // Air again: the gasping ends at once, and not with the last breath of four
            if (mNow == Uttered.Choke && !chokes && Busy(now)) { mUntil = now; mNow = Uttered.Nothing; return new Utterance { What = Uttered.Quiet, Loud = 1, Own = true, Radio = true }; }

            var what = chokes ? Uttered.Choke : mPain < Notices ? Uttered.Nothing : end > 0.8f ? Uttered.Faint : mPain * (1 - end) > 0.45f ? Uttered.Groan : Uttered.Moan;
            if (what == Uttered.Nothing) { mNext = double.MaxValue; return default; }
            if (mNext == double.MaxValue) mNext = Math.Max(now, mUntil) + (chokes ? 0.3 : 1);
            if (Busy(now) || now < mNext) return default;

            bool own = !(chokes && breathes), radio = now - mRadio >= RadioEvery;
            if (!own && !radio) { mNext = mRadio + RadioEvery; return default; }
            var said = Say(now, what, 1 - 0.55f * end, own, radio, chokes ? 4 : 1.5);
            mNext = mUntil + (chokes ? 0.2 : (2 + 4 * (1 - mPain) + 2 * end) * (0.75 + 0.5 * mChance.NextDouble())) * longer;
            return said;
        }

        Utterance Say(double now, Uttered what, float loud, bool own, bool radio, double about)
        {
            mNow = what; mBegan = now; mOwn = own; mUntil = now + about; if (radio) mRadio = now; if (mNext != double.MaxValue) mNext = Math.Max(mNext, mUntil + 1);
            return new Utterance { What = what, Loud = loud, Own = own, Radio = radio };
        }
    }

    // The victim's PC to all: what they utter. It goes out every 4 s at the most, except for a wound and a death.
    public sealed class CryNews
    {
        public int Visit; public Uttered What;
        public byte Voice, Loud;        // 0 to 3, as that player has chosen it; and in percent

        public byte[] ToBytes() => Wire.Write(w => { w.Write(Visit); w.Write((byte)What); w.Write(Voice); w.Write(Loud); });
        public static CryNews From(byte[] body)
        {
            var c = Wire.Parse(body, r => new CryNews { Visit = r.ReadInt32(), What = (Uttered)r.ReadByte(), Voice = r.ReadByte(), Loud = r.ReadByte() });
            if (c.What == Uttered.Nothing || c.What > Uttered.Gone || c.Voice > 3 || c.Loud > 100) throw new InvalidDataException("Bad cry");
            return c;
        }
    }
}
