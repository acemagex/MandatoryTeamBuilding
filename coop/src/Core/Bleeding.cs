// Which wounds are open and for how long, and what is seen and heard of each. Where they are on the screen: OurWounds.cs.
using System.Collections.Generic;
using Set = ShipCoop.Dials.Blood;

namespace ShipCoop
{
    public class OpenWound
    {
        public Spill Is;             // Hole, Stump, Saw: a body cut in two, Limb: torn off
        public int Player, Number, Bone;
        public bool Dead;            // no heart beats behind it: on a dead body, or on a limb that came off somebody
        public float Age;            // seconds
        public bool Dry;             // a med kit has stopped it: no more blood, but the suit is still open there

        public uint Here;            // its number on this PC. Number starts anew in each life, and this one doesn't

        // The same on every PC, except for wounds that are made to the dead: those are numbered by each PC.
        public uint Seed => (uint)(Player * 100000 + Number * 8);
    }

    public sealed class Bleeding
    {
        public const int Most = 24;          // then the oldest closes
        const float Patience = 3;            // seconds, in case something hangs. A hole takes about 0.2, and a cut in two up to 0.4, or twice that at 30 frames a second
        const float Together = 0.15f;        // seconds: what happens to one body within that is heard once, as both legs in one cut

        readonly List<OpenWound> mOpen = new List<OpenWound>();
        object mHeard; double mHeardAt; uint mCount;

        public IReadOnlyList<OpenWound> Open => mOpen;

        public void Add(OpenWound wound)
        {
            if (mOpen.Count >= Most) mOpen.RemoveAt(0);
            wound.Here = ++mCount;
            mOpen.Add(wound);
        }

        public void Remove(OpenWound wound) { mOpen.Remove(wound); }
        public void Clear() { mOpen.Clear(); mHeard = null; }

        // The first blood comes with the hole or the piece, which take a moment to be made. there: whether it is, or none will come.
        public static bool Comes(OpenWound wound, bool there) => there || wound.Age >= Patience;

        // Whose air comes out of it: all wounds of one suit have the same number here. The living by their number, the dead by that of their body, which is in the number of each wound: 64 for each.
        public static int Suit(OpenWound wound) => wound.Dead ? -1 - wound.Number / 64 : wound.Player;

        // A patch kit closes a living player's wounds up to this number.
        public void Close(int player, int number) { mOpen.RemoveAll(o => !o.Dead && o.Player == player && o.Number <= number); }

        // They have a new limb: these are gone, and no others.
        public void Heal(int player, int[] numbers) { mOpen.RemoveAll(o => !o.Dead && o.Player == player && System.Array.IndexOf(numbers, o.Number) >= 0); }

        // A med kit only stops their stumps from bleeding.
        public void Stop(int player, int number) { foreach (var o in mOpen) if (!o.Dead && o.Is == Spill.Stump && o.Player == player && o.Number <= number) o.Dry = true; }

        public void Step(float seconds)
        {
            foreach (var o in mOpen) o.Age += seconds;
            mOpen.RemoveAll(o => o.Dead && o.Age >= Set.DropsAfter);
        }

        // How it goes on after the first moment. Blood comes in beats only while there is a heart: otherwise it only drips, and not for long.
        public static Spill GoesOn(OpenWound wound) => wound.Is == Spill.Stump && !wound.Dead ? Spill.Stump : Spill.Hole;

        public static Spill First(OpenWound wound) => wound.Is == Spill.Hole && wound.Bone == Bones.Head ? Spill.Head : wound.Is;

        // docs\design\damage-and-death.md, 12. The suit tears each time: at Off that is all there is to hear.
        public static Heard[] Sounds(OpenWound wound)
        {
            switch (wound.Is)
            {
                case Spill.Hole: return wound.Bone == Bones.Head ? new[] { Heard.Stab, Heard.Burst, Heard.Break, Heard.Tear } : new[] { Heard.Stab, Heard.Burst, Heard.Tear };
                case Spill.Stump: return wound.Dead ? new[] { Heard.SoftCut, Heard.Burst, Heard.Break, Heard.Tear } : new[] { Heard.SoftCut, Heard.Burst, Heard.Break, Heard.Tear, Heard.Spurt };
                case Spill.Saw: return new[] { Heard.Cut, Heard.Burst, Heard.Break, Heard.Tear };
                default: return new[] { Heard.Rip, Heard.LongTear };
            }
        }

        public bool IsHeard(object body, double now)
        {
            if (body == mHeard && now < mHeardAt + Together) return false;
            mHeard = body; mHeardAt = now; return true;
        }
    }
}
