// The numbers of Blood.cs that can be tuned while playing: docs\design\dev-menu.md, "Blood and debris". Each is also a cost, so the
// limits are where a slow PC would suffer. blood.burning comes with the bodies that burn.
namespace ShipCoop
{
    public static partial class Dials
    {
        public static class Blood
        {
            public static readonly Dial Most = Dial.Look("Globules at one time", 240, 0, 600, "", "When there are more, the oldest go.");
            public static readonly Dial Much = Dial.Look("Blood for one injury", 100, 0, 300, "%", "All the amounts together: 60 globules for a splitsaw, 25 for a limb, 3 to 45 for an impact.").Next();
            public static readonly Dial Life = Dial.Look("A globule stays", 20, 2, 120, "s", "Then it shrinks away.").Next();
            public static readonly Dial Drops = Dial.Look("Drops from a hole", 2, 0, 20, "per s", "At first.");
            public static readonly Dial DropsLate = Dial.Look("Drops from a hole, later", 0.5f, 0, 20, "per s", "Once it has bled for a while.");
            public static readonly Dial DropsAfter = Dial.Look("Later begins after", 20, 0, 120, "s", "From then on a hole bleeds less.");
            public static readonly Dial Beat = Dial.Look("Beats at a stump", 1, 0.2f, 4, "per s", "An open stump bleeds with each beat of the heart.");
            public static readonly Dial BeatMuch = Dial.Look("Globules in each beat", 6, 0, 40, "", "At an open stump.").By(1);
            public static readonly Dial Stains = Dial.Look("Stains at one time", 40, 0, 100, "", "When there are more, the oldest fades.");
            public static readonly Dial StainsEach = Dial.Look("Stains from one injury", 8, 0, 40, "", "After these, one that is there grows.").By(1).Next();
            public static readonly Dial Clouds = Dial.Look("Clouds of mist", 6, 0, 20, "", "When there are so many, no new one is made.").By(1);
            public static readonly Dial Mist = Dial.Look("Mist at the processor", 2, 0, 20, "s", "How long it hangs there.").Next();
            public static readonly Dial Bits = Dial.Look("Bits at one time", 60, 0, 200, "", "Of suit and glass. When there are more, the oldest go.");
            public static readonly Dial BitsEach = Dial.Look("Bits from one wound", 12, 0, 40, "", "Or blast. At most: a small one throws off half of them.").By(1).Next();
            public static readonly Dial BitsBlow = Dial.Look("Bits from one blow", 36, 0, 60, "", "For the hardest. One half as hard throws off half as many.").By(1).Next();
        }

        public static partial class Pairs
        {
            public static readonly DialPair Drops = new DialPair("The hole would bleed more with time.", () => Blood.DropsLate <= (float)Blood.Drops, Blood.DropsLate, Blood.Drops);
        }
    }
}
