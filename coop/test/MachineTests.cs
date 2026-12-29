// The furnace and the processor, as they are for the dead: src\Core\Body\Machine.cs. What the PCs tell each other of it is in DeadTests.cs, and the money in LedgerTests.cs.
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("machines")]
        static void MachinesGroup()
        {
            Test("a machine pulls until a limb goes as fast as a part does", MachinePulls);
            Test("half a body, once for each life and each machine", MachineHalf);
            Test("cut in two at the waist, the half with the legs is more than half", MachineHalves);
            Test("whatever flies in is gone before it comes out behind", MachineLasts);
        }

        static void MachinePulls()
        {
            var way = new P3(0, 0, -0.6f);
            Check((Machine.Pull(way, 6, new P3()) - new P3(0, 0, -6)).Length < 1e-4f, "one that lies still gets all of it");
            Check((Machine.Pull(way, 6, new P3(3, 0, 1)) - new P3(0, 0, -6)).Length < 1e-4f, "one that drifts away is brought back, and not slowed down to the side");
            Check(Machine.Pull(way, 6, new P3(0, 0, -0.6f)).Length == 0 && Machine.Pull(way, 6, new P3(0, 0, -5)).Length == 0, "as fast as a part, or thrown in: nothing more");
            Check(Machine.Pull(new P3(), 6, new P3(1, 1, 1)).Length == 0, "no way, no pull");
            var askew = Machine.Pull(new P3(0.3f, 0, 0.4f), 10, new P3(0.35f, 0, 0)); Check((askew - new P3(0, 0, 10)).Length < 1e-4f, "each axis by itself, and what is left gets all of the strength: " + askew);
            var speed = new P3(0.2f, 0, 0.5f); for (var i = 0; i < 500; i++) speed += Machine.Pull(way, 1, speed) * 0.02f;
            Near(speed.Z, -0.6, 0.021, "after 10 s in the gentle one"); Near(speed.X, 0.2, 1e-6, "to the side");
        }

        static void MachineHalf()
        {
            var one = new Remains();
            Check(!one.Takes(CutKind.Furnace, 0.25f) && !one.Takes(CutKind.Furnace, 0.25f), "just half isn't more than half"); Check(one.Takes(CutKind.Furnace, 0.01f), "more than half");
            Check(!one.Takes(CutKind.Furnace, 0.49f), "paid only once"); Near(one.Gone(CutKind.Furnace), 1, 1e-5, "all of it");
            var two = new Remains(); Check(!two.Takes(CutKind.Furnace, 0.4f) && !two.Takes(CutKind.Processor, 0.4f), "neither has half"); Check(two.Takes(CutKind.Processor, 0.2f) && two.Gone(CutKind.Furnace) == 0.4f, "each by itself");
            Check(new Remains().Takes(CutKind.Furnace, 1), "whole at once"); Check(!new Remains().Takes(CutKind.Furnace, -1) && !new Remains().Takes(CutKind.Furnace, float.NaN), "nonsense");
        }

        static float PartOf(params int[] limbs) => limbs.Sum(l => Limbs.Mass[l]) / Machine.Whole;   // a body

        static void MachineHalves()
        {
            Near(Machine.Whole, 112, 1e-3, "kg of a person in a suit");
            float arms = PartOf(Limbs.LeftArm, Limbs.LeftForearm, Limbs.RightArm, Limbs.RightForearm), legs = PartOf(Limbs.LeftThigh, Limbs.LeftShin, Limbs.RightThigh, Limbs.RightShin);
            Check(!new Remains().Takes(CutKind.Furnace, arms), "both arms"); Check(!new Remains().Takes(CutKind.Furnace, legs), "both legs");
            Check(new Remains().Takes(CutKind.Furnace, legs + PartOf(Limbs.Pelvis)), "the legs with the hips"); Check(!new Remains().Takes(CutKind.Furnace, arms + PartOf(Limbs.Chest, Limbs.Head)), "the chest with the arms and the head");
            var parts = new Remains(); var paid = Enumerable.Range(0, Limbs.Count).Count(l => parts.Takes(CutKind.Furnace, PartOf(l))); Check(paid == 1, "limb by limb: paid " + paid + " times"); Near(parts.Gone(CutKind.Furnace), 1, 1e-4, "limb by limb");
        }

        static void MachineLasts()
        {
            foreach (var speed in new[] { 0f, 0.6f, 2, 10, 40 })
            {
                float counted = 0, seconds = 0; while (counted < 1.5f) { counted += Machine.Counts(0.02f, speed); seconds += 0.02f; }
                Check(seconds <= 1.53f && speed * seconds <= 1.5f + speed * 0.02f, "at " + speed + " m/s: gone after " + seconds + " s and " + speed * seconds + " m");
            }
        }
    }
}
