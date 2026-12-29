// What has become of a dead body: charred, frozen stiff, joints that are broken, or pressed flat. A Fate says how a body is and never why, so whoever shows it needs to know no causes (LimpBody.Become).
// It never changes: the halves of a cut share theirs, and one that thaws gets another one.
// Which death does what to a body is in Fates, by docs\design\damage-and-death.md, sections 5 and 6. The PC of whoever died works it out and says it with the death, so all have the same. No game code here.
using System;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    public enum Coat : byte { None, Charred, Frosted }   // what lies on the whole suit

    public sealed class Fate
    {
        public const float Thinnest = 0.08f;   // metres: however flat somebody is pressed, their body stays so thick

        public readonly Coat Coat;
        public readonly bool Stiff;       // frozen in the pose that comes with it: nothing bends until it thaws
        public readonly int Broken;       // a bit for each limb whose joint to the one that it hangs on is broken (Limbs.Up): it has lost its spring and bends further than a joint can
        public readonly float Flat;       // what is left of the body's thickness, as a share. 0: it isn't flat. Whatever is flat never bends again and never gets thicker
        public readonly P3 Press;         // which way it was pressed, one long, in the space of the pose that comes with it

        public static readonly Fate Whole = new Fate();

        public readonly bool Gone;        // nothing is left of it but soot: a reactor blew up beside them. Then the rest of this says nothing

        // Nobody is flat without a side from which they were pressed: every other PC would refuse that message, and with it whoever sent it.
        public Fate(Coat coat = Coat.None, bool stiff = false, int broken = 0, float flat = 0, P3 press = default, bool gone = false)
        {
            if (gone) { Gone = true; return; }
            Coat = coat; Stiff = stiff; Broken = broken; var way = press.Unit;
            if (flat > 0 && Math.Abs(way.Length - 1) < 0.01f) { Flat = Math.Min(1, flat); Press = way; }
        }

        public bool Any => Coat != Coat.None || Stiff || Broken != 0 || Flat > 0 || Gone;

        // It has thawed: it bends again, and the frost is gone. Anything else stays.
        public Fate Thawed() => new Fate(Stiff && Coat == Coat.Frosted ? Coat.None : Coat, false, Broken, Flat, Press, Gone);

        // ---- In a message: one byte for nearly every body, and at most 16

        const int CoatBits = 3, StiffBit = 4, BrokenBit = 8, FlatBit = 16, GoneBit = 32;

        public void Write(BinaryWriter w)
        {
            w.Write((byte)((int)Coat | (Stiff ? StiffBit : 0) | (Broken != 0 ? BrokenBit : 0) | (Flat > 0 ? FlatBit : 0) | (Gone ? GoneBit : 0)));
            if (Broken != 0) w.Write((ushort)Broken);
            if (Flat > 0) { w.Write((byte)Math.Max(1, Math.Min(255, Math.Round(Flat * 255)))); new Vec(Press.X, Press.Y, Press.Z).Write(w); }
        }

        public static Fate Read(BinaryReader r)
        {
            var bits = r.ReadByte(); var coat = (Coat)(bits & CoatBits); if (bits > GoneBit || coat > Coat.Frosted) throw new InvalidDataException("Bad fate");   // of a body that is gone there is nothing more to say
            if (bits == GoneBit) return new Fate(gone: true);
            var broken = 0; if ((bits & BrokenBit) != 0) { broken = r.ReadUInt16(); if (broken == 0 || (broken & ~Fates.AllJoints) != 0) throw new InvalidDataException("Bad joints"); }
            var flat = 0f; var press = new P3(); if ((bits & FlatBit) != 0) { flat = r.ReadByte() / 255f; var way = Vec.ReadDirection(r); press = new P3(way.X, way.Y, way.Z).Unit; if (flat <= 0) throw new InvalidDataException("Too flat"); }
            return new Fate(coat, (bits & StiffBit) != 0, broken, flat, press);
        }

        public override string ToString() => !Any ? "whole" : Gone ? "gone" : string.Join(", ", new[] { Coat == Coat.None ? null : Coat.ToString().ToLowerInvariant(), Stiff ? "stiff" : null, Broken == 0 ? null : "broken at " + string.Join(" and ", Enumerable.Range(0, Limbs.Count).Where(i => Limbs.Has(Broken, i)).Select(i => Bones.Names[Limbs.Bone[i]])), Flat > 0 ? Math.Round(Flat * 100) + "% as thick" : null }.Where(s => s != null));
    }

    public static class Fates
    {
        public const int AllJoints = Limbs.All & ~1;             // all but the pelvis hang on something
        const float OneBreaks = 8.5f, TwoBreak = 13, ThreeBreak = 18;   // m/s, against something heavy: from the first on a knock costs health

        // cause: of the death. on: what was on them just then. speed: of the knock that killed them, in m/s, and where it was, in the space of the pose. pressed: the line between the two things that crushed them, in that space too.
        // flat: the share of the thickness that is left then. beside: right beside the blast. Nothing here for the furnace and the processor, as they leave no body.
        public static Fate Of(HurtCause cause, Element on, float speed, P3? hit, P3 pressed, float flat, Joints pose, bool beside = false)
        {
            if (cause == HurtCause.Reactor && beside) return new Fate(gone: true);
            var burnt = cause == HurtCause.Fire || cause == HurtCause.OwnCutter || cause == HurtCause.Explosion || cause == HurtCause.Reactor || on == Element.Fire; var frozen = !burnt && (cause == HurtCause.Cold || on == Element.Cold);
            var coat = burnt ? Coat.Charred : frozen || cause == HurtCause.Decompression ? Coat.Frosted : Coat.None;   // with decompression the air freezes as it leaves
            if (cause == HurtCause.Crushed && pressed.Length > 0.5f && flat > 0) return new Fate(coat, false, 0, Math.Min(1, flat), pressed.Unit);
            var broken = (cause == HurtCause.Impact || cause == HurtCause.Decompression) && !frozen && hit != null ? Breaks(pose, hit.Value, Many(speed)) : 0;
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
