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
        readonly P3[] mGives;             // for each of those, where to the blow has bent it (Limbs.Bent), or null when nobody knows
        public P3 Gives(int limb) => mGives == null ? new P3() : mGives[limb];

        public static readonly Fate Whole = new Fate();

        public readonly bool Gone;        // nothing is left of it but soot: a reactor blew up beside them. Then the rest of this says nothing

        public Fate(Coat coat = Coat.None, bool stiff = false, int broken = 0, bool gone = false, P3[] gives = null)
        {
            if (gone) { Gone = true; return; }
            Coat = coat; Stiff = stiff; Broken = broken; if (broken != 0) mGives = gives;
        }

        public bool Any => Coat != Coat.None || Stiff || Broken != 0 || Gone;

        // ---- In a message: one byte. For one with broken joints two more, and three for each of those

        const int CoatBits = 3, StiffBit = 4, BrokenBit = 8, GoneBit = 32;   // 16 was a flat one, until 0.54.0

        const float Step = 1.5f, Furthest = 180;   // degrees: how finely a turn is said, and at most

        public void Write(BinaryWriter w)
        {
            w.Write((byte)((int)Coat | (Stiff ? StiffBit : 0) | (Broken != 0 ? BrokenBit : 0) | (Gone ? GoneBit : 0)));
            if (Broken == 0) return;
            w.Write((ushort)Broken); for (var i = 0; i < Limbs.Count; i++) if (Limbs.Has(Broken, i)) { var to = Gives(i); foreach (var turn in new[] { to.X, to.Y, to.Z }) w.Write((sbyte)Math.Round(Math.Max(-Furthest, Math.Min(Furthest, turn)) / Step)); }
        }

        public static Fate Read(BinaryReader r)
        {
            var bits = r.ReadByte(); var coat = (Coat)(bits & CoatBits); if ((bits & ~(CoatBits | StiffBit | BrokenBit)) != 0 && bits != GoneBit || coat > Coat.Frosted) throw new InvalidDataException("Bad fate");   // of a body that is gone there is nothing more to say
            if (bits == GoneBit) return new Fate(gone: true);
            var broken = 0; P3[] gives = null; if ((bits & BrokenBit) != 0) { broken = r.ReadUInt16(); if (broken == 0 || (broken & ~Fates.AllJoints) != 0) throw new InvalidDataException("Bad joints"); }
            if (broken != 0) { gives = new P3[Limbs.Count]; for (var i = 0; i < Limbs.Count; i++) if (Limbs.Has(broken, i)) { gives[i] = new P3(r.ReadSByte() * Step, r.ReadSByte() * Step, r.ReadSByte() * Step); if (gives[i].Length > Furthest * 1.01f) throw new InvalidDataException("Bad bend"); } }
            return new Fate(coat, (bits & StiffBit) != 0, broken, gives: gives);
        }

        public override string ToString() => !Any ? "whole" : Gone ? "gone" : string.Join(", ", new[] { Coat == Coat.None ? null : Coat.ToString().ToLowerInvariant(), Stiff ? "stiff" : null, Broken == 0 ? null : "broken at " + string.Join(" and ", Enumerable.Range(0, Limbs.Count).Where(i => Limbs.Has(Broken, i)).Select(i => Bones.Names[Limbs.Bone[i]])) }.Where(s => s != null));
    }

    public static class Fates
    {
        public const int AllJoints = Limbs.All & ~1;             // all but the pelvis hang on something
        const float OneBreaks = 8.5f, TwoBreak = 13, ThreeBreak = 18;   // m/s, against something heavy: from the first on a knock costs health

        // cause: of the death. on: what was on them just then. speed: of the knock that killed them, in m/s, where it was, and which way it pushed them, both in the space of the pose.
        // beside: right beside the blast. Nothing here for the furnace and the processor, as they leave no body.
        public static Fate Of(HurtCause cause, Element on, float speed, P3? hit, P3 way, Joints pose, bool beside = false)
        {
            if (cause == HurtCause.Reactor && beside) return new Fate(gone: true);
            var burnt = cause == HurtCause.Fire || cause == HurtCause.OwnCutter || cause == HurtCause.Explosion || cause == HurtCause.Reactor || on == Element.Fire; var frozen = !burnt && (cause == HurtCause.Cold || cause == HurtCause.Decompression || on == Element.Cold);   // with decompression the air freezes as it leaves
            var coat = burnt ? Coat.Charred : frozen ? Coat.Frosted : Coat.None;   // whoever wears frost is stiff all over (the owner, 2026-12-28)
            var broken = cause == HurtCause.Impact && !frozen && hit != null ? Breaks(pose, hit.Value, Many(speed)) : 0;
            return new Fate(coat, frozen, broken, gives: broken == 0 ? null : Gives(pose, broken, hit.Value, way.Unit, speed));
        }

        public static int Many(float speed) => speed >= ThreeBreak ? 3 : speed >= TwoBreak ? 2 : speed >= OneBreaks ? 1 : 0;

        // So many joints, those nearest to the hit first. The one of the chest is the last to go, as that would fold somebody in two.
        public static int Breaks(Joints pose, P3 hit, int many)
        {
            var broken = 0;
            foreach (var limb in Enumerable.Range(1, Limbs.Count - 1).OrderBy(i => i == Limbs.Chest).ThenBy(i => (pose.At(Limbs.Bone[i]) - hit).Length).Take(Math.Max(0, many))) broken |= 1 << limb;
            return broken;
        }

        const float Least = 20, Free = 60;   // degrees: so far past its limit a joint is bent at least; and what bends further than this by itself isn't broken by bending more that way

        // Where to the blow bends each broken joint. A blow right at a joint takes the joint along, and what hangs on it lags behind: a knee that is hit from the front bends the wrong way. One further out takes the limb along.
        public static P3[] Gives(Joints pose, int broken, P3 hit, P3 way, float speed)
        {
            var all = new P3[Limbs.Count]; if (way.Length < 0.5f) return all;
            var far = Math.Max(0, Math.Min(Dials.Deaths.BreaksMost, Least + (speed - OneBreaks) * Dials.Deaths.Breaks)); var nearest = Enumerable.Range(1, Limbs.Count - 1).Where(i => Limbs.Has(broken, i)).OrderBy(i => (pose.At(Limbs.Bone[i]) - hit).Length).ToArray();
            for (var n = 0; n < nearest.Length; n++) all[nearest[n]] = Swung(pose, nearest[n], hit, way, far * (1 - 0.25f * Math.Min(2, n)));
            return all;
        }

        static P3 Swung(Joints pose, int limb, P3 hit, P3 way, float far)
        {
            var joint = pose.At(Limbs.Bone[limb]); var along = Limbs.End(pose, limb) - joint; var off = hit - joint; var on = Limbs.Turned(pose, Limbs.Up[limb]).Back; var can = Limbs.Bends[limb];
            var about = on * P3.Cross(along.Unit, P3.Dot(off, along.Unit) > along.Length / 2 ? way : -way); float x = about.X, y = about.Z;   // the turn that swings it there, by the joint's own lines
            var side = y != 0 ? Math.Sign(y) : (on * off).X < 0 ? -1 : 1; if (x * x + y * y < 0.05f) { x = 0; y = side; }   // along the limb: it buckles to the side
            var turn = new P3(x, y, 0).Unit;
            if ((turn.X > 0 ? can.High : -can.Low) > Free && Math.Abs(turn.X) > 0.5f) turn = new P3(turn.X * 0.3f, side, 0).Unit;
            var limit = 1 / Math.Max(Math.Abs(turn.X) / Math.Max(1, turn.X > 0 ? can.High : -can.Low), Math.Abs(turn.Y) / can.Side);
            var bent = Math.Max(can.Low, Math.Min(can.High, Limbs.Bent(pose, limb).X)) * (1 - Math.Abs(turn.X));   // a knee that was bent stays so while it gives to the side
            return (turn * (limit + far) + new P3(bent, 0, 0)).AtMost(170);
        }
    }
}
