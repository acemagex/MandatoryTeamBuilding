// What has become of a dead body: charred, frozen stiff, or with joints that are broken. A Fate says how a body is and never why, so whoever shows it needs to know no causes (LimpBody.Become).
// It never changes, and the halves of a cut share theirs.
// Which death does what to a body is in Fates, by docs\design\damage-and-death.md, sections 5 and 6. The PC of whoever died works it out and says it with the death, so all have the same. No game code here.
using System;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    public enum Coat : byte { None, Charred, Frosted }   // what lies on the whole suit

    public sealed class Fate
    {
        public readonly Coat Coat;
        public readonly bool Stiff;       // frozen in the pose that comes with it: nothing bends any more
        public readonly int Broken;       // a bit for each limb whose joint to the one that it hangs on is broken (Limbs.Up): it has lost its spring and bends further than a joint can

        public static readonly Fate Whole = new Fate();

        public readonly bool Gone;        // nothing is left of it but soot: a reactor blew up beside them. Then the rest of this says nothing

        public Fate(Coat coat = Coat.None, bool stiff = false, int broken = 0, bool gone = false)
        {
            if (gone) { Gone = true; return; }
            Coat = coat; Stiff = stiff; Broken = broken;
        }

        public bool Any => Coat != Coat.None || Stiff || Broken != 0 || Gone;

        // ---- In a message: one byte, and two more for one with broken joints

        const int CoatBits = 3, StiffBit = 4, BrokenBit = 8, GoneBit = 32;   // 16 was a flat one, until 0.54.0

        public void Write(BinaryWriter w)
        {
            w.Write((byte)((int)Coat | (Stiff ? StiffBit : 0) | (Broken != 0 ? BrokenBit : 0) | (Gone ? GoneBit : 0)));
            if (Broken != 0) w.Write((ushort)Broken);
        }

        public static Fate Read(BinaryReader r)
        {
            var bits = r.ReadByte(); var coat = (Coat)(bits & CoatBits); if ((bits & ~(CoatBits | StiffBit | BrokenBit)) != 0 && bits != GoneBit || coat > Coat.Frosted) throw new InvalidDataException("Bad fate");   // of a body that is gone there is nothing more to say
            if (bits == GoneBit) return new Fate(gone: true);
            var broken = 0; if ((bits & BrokenBit) != 0) { broken = r.ReadUInt16(); if (broken == 0 || (broken & ~Fates.AllJoints) != 0) throw new InvalidDataException("Bad joints"); }
            return new Fate(coat, (bits & StiffBit) != 0, broken);
        }

        public override string ToString() => !Any ? "whole" : Gone ? "gone" : string.Join(", ", new[] { Coat == Coat.None ? null : Coat.ToString().ToLowerInvariant(), Stiff ? "stiff" : null, Broken == 0 ? null : "broken at " + string.Join(" and ", Enumerable.Range(0, Limbs.Count).Where(i => Limbs.Has(Broken, i)).Select(i => Bones.Names[Limbs.Bone[i]])) }.Where(s => s != null));
    }

    public static class Fates
    {
        public const int AllJoints = Limbs.All & ~1;             // all but the pelvis hang on something
        const float OneBreaks = 8.5f, TwoBreak = 13, ThreeBreak = 18;   // m/s, against something heavy: from the first on a knock costs health

        // cause: of the death. on: what was on them just then. speed: of the knock that killed them, in m/s, and where it was, in the space of the pose.
        // beside: right beside the blast. Nothing here for the furnace and the processor, as they leave no body.
        public static Fate Of(HurtCause cause, Element on, float speed, P3? hit, Joints pose, bool beside = false)
        {
            if (cause == HurtCause.Reactor && beside) return new Fate(gone: true);
            var burnt = cause == HurtCause.Fire || cause == HurtCause.OwnCutter || cause == HurtCause.Explosion || cause == HurtCause.Reactor || on == Element.Fire; var frozen = !burnt && (cause == HurtCause.Cold || cause == HurtCause.Decompression || on == Element.Cold);   // with decompression the air freezes as it leaves
            var coat = burnt ? Coat.Charred : frozen ? Coat.Frosted : Coat.None;   // whoever wears frost is stiff all over (the owner, 2026-12-28)
            var broken = cause == HurtCause.Impact && !frozen && hit != null ? Breaks(pose, hit.Value, Many(speed)) : 0;
            return new Fate(coat, frozen, broken);
        }

        public static int Many(float speed) => speed >= ThreeBreak ? 3 : speed >= TwoBreak ? 2 : speed >= OneBreaks ? 1 : 0;

        // So many joints, those nearest to the hit first. The one of the chest is the last to go, as that would fold somebody in two.
        public static int Breaks(Joints pose, P3 hit, int many)
        {
            var broken = 0;
            foreach (var limb in Enumerable.Range(1, Limbs.Count - 1).OrderBy(i => i == Limbs.Chest).ThenBy(i => (pose.At(Limbs.Bone[i]) - hit).Length).Take(Math.Max(0, many))) broken |= 1 << limb;
            return broken;
        }
    }
}
