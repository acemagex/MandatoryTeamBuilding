// What a suit looks like after two big flat things have met on it. Each of the two is a face that is far larger than the suit, so everything hard that stands out on that side ends in one common level:
// the chest plate, the pack and the helmet (Flat.cs), and the visor in its frame (Pane.cs). The body and the cloth keep their size (the owner, 2026-12-28 to 30). No blood in it, so it shows at every gore level.
// From one resting suit to another one, as with a hole (Wound.cs): the body goes on as any other, and can be cut later. The dice are thrown by the places themselves, so it is the same on every PC. No Unity, any thread.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    // A place on the body where something met it, as the bone there sees it, and which way it pressed, about one long.
    public struct Met
    {
        public int Bone; public P3 At, Way;

        // ---- In a message: 10 bytes. Millimetres, and hundredths of the way
        const float Fine = 1000, Ways = 100;
        public void Write(BinaryWriter w)
        {
            w.Write((byte)Bone); foreach (var x in new[] { At.X, At.Y, At.Z }) w.Write((short)Math.Round(Math.Max(-Far, Math.Min(Far, x)) * Fine));
            foreach (var x in new[] { Way.X, Way.Y, Way.Z }) w.Write((sbyte)Math.Round(Math.Max(-1, Math.Min(1, x)) * Ways));
        }
        public static Met Read(BinaryReader r)
        {
            var met = new Met { Bone = r.ReadByte(), At = new P3(r.ReadInt16() / Fine, r.ReadInt16() / Fine, r.ReadInt16() / Fine), Way = new P3(r.ReadSByte() / Ways, r.ReadSByte() / Ways, r.ReadSByte() / Ways) };
            if (met.Bone >= Bones.Count || met.At.Length > Far * 2 || !(met.Way.Length > 0.5f && met.Way.Length < 1.5f)) throw new InvalidDataException("Bad place");
            return met;   // its way isn't made one long: said once more it has to be the same bytes, as they throw the dice
        }
        const float Far = 2;   // metres from the bone

        // As everybody else will read it: whoever died has to see the same as they do.
        public Met Said { get { using (var s = new MemoryStream()) { var w = new BinaryWriter(s); Write(w); w.Flush(); s.Position = 0; return Read(new BinaryReader(s)); } } }

        public override string ToString() => Bones.Names[Bone];
    }

    public static partial class Crush
    {
        // Whether it was the visor's side of the helmet: then its glass has broken, and none of what we lay on a visor belongs on it any more.
        public static bool Glass(Skeleton body, Met met) => met.Bone == Bones.Head && P3.Dot(body.SkinTurned[Bones.Head] * met.Way.Unit, P3.Ahead) < 0.5f;

        public const int Most = 4;                  // places: two faces, and each may meet the chest and the head
        const int Chest = Bones.Spine3, Head = Bones.Head;   // the pack hangs on the one, the helmet on the other, and the chest plate goes with the pack
        const float Large = 0.16f;                  // metres from corner to corner: smaller things don't say where a front is
        const float Plate = 0.12f, Pack = 0.24f, Helmet = 0.37f;   // of these the shares below are taken: how thick each is from front to back, and the helmet from its top. From the side a pack is far wider, but nothing goes in further for that

        const float Near = 0.03f;                   // a face that stops this close to the glass of a helmet has cracked it: a chest plate gives way a little and comes back

        // The place on a body, as it stands in this pose, that is nearest to a point in the pose's space.
        public static Met? Where(BodyShape suit, Joints pose, P3 point, P3 way)
        {
            if (!(way.Length > 0.5f)) return null; new Bend(pose).Skin(suit, out var at, out _); var best = -1; var least = float.MaxValue;
            foreach (var i in suit.Tri) { if (suit.Under[i] != -1) continue; var off = at[i] - point; var far = P3.Dot(off, off); if (far < least) { least = far; best = i; } }
            if (best < 0) return null;
            var on = 0; for (var k = 1; k < 4; k++) if (suit.Skin.Weight[best * 4 + k] > suit.Skin.Weight[best * 4 + on]) on = k;
            var bone = Bones.Worked(suit.Skin.Bone[best * 4 + on]); return new Met { Bone = bone, At = pose.Turned(bone).Back * (at[best] - pose.At(bone)), Way = (pose.Turned(bone).Back * way).Unit };
        }

        // Where the two faces have stopped. For the PC of whoever died: all the others get these places.
        // way: from the one thing to the other, in the pose's space. might: how hard, from 0 for the least that kills, to 1. The first two are the two sides, as far as each has met something; the chest or the head after them.
        public static Met[] Meets(Skeleton body, BodyShape suit, Joints pose, P3 way, float might)
        {
            if (!(way.Length > 1e-3f)) return new Met[0]; might = Math.Max(0, Math.Min(1, might)); way = way.Unit; var things = Hard(suit); var first = new List<Met>(); var rest = new List<Met>();
            var dice = new Random(unchecked((int)Math.Round(way.X * 90) * 73 + (int)Math.Round(way.Y * 90) * 1291 + (int)Math.Round(way.Z * 90) * 22193) & int.MaxValue);   // not by the strength: a harder one is the same, only further in
            foreach (var side in new[] { way * -1, way })
            {
                // No two things ever lie quite parallel
                var aside = P3.Cross(side, Math.Abs(side.Y) > 0.8f ? P3.Ahead : P3.Up).Unit; var outward = Q4.About(Q4.About(side, Any(dice, 0, 360)) * aside, Any(dice, 1.5f, 3)) * side;
                var all = new List<(SuitPart Kind, int Bone, float High, float Low, float Tipped, P3 Middle)>();   // Tipped: how far out it reaches as the face sees it
                foreach (var kind in new[] { SuitPart.Plate, SuitPart.Pack, SuitPart.Helmet })
                {
                    if (!things.TryGetValue(kind, out var its)) continue; var bone = kind == SuitPart.Helmet ? Head : Chest; P3 Rested(P3 w) => body.SkinTurned[bone] * (pose.Turned(bone).Back * w); P3 straight = Rested(side), tipped = Rested(outward); float off = P3.Dot(pose.At(bone), side) - P3.Dot(body.SkinAt[bone], straight), aslant = P3.Dot(pose.At(bone), outward) - P3.Dot(body.SkinAt[bone], tipped), furthest = float.MinValue;
                    float high = float.MinValue, low = float.MaxValue; P3 least = new P3(9, 9, 9), most = new P3(-9, -9, -9);
                    foreach (var p in its) { var h = P3.Dot(p, straight); furthest = Math.Max(furthest, P3.Dot(p, tipped)); high = Math.Max(high, h); low = Math.Min(low, h); least = new P3(Math.Min(least.X, p.X), Math.Min(least.Y, p.Y), Math.Min(least.Z, p.Z)); most = new P3(Math.Max(most.X, p.X), Math.Max(most.Y, p.Y), Math.Max(most.Z, p.Z)); }
                    all.Add((kind, bone, high + off, low + off, furthest + aslant, pose.At(bone) + pose.Turned(bone) * (body.SkinTurned[bone].Back * ((least + most) * 0.5f - body.SkinAt[bone]))));
                }
                if (all.Count == 0) continue; var meets = all.OrderByDescending(b => b.High).First(); if (meets.Kind == SuitPart.Helmet) foreach (var b in all) if (b.Kind == SuitPart.Plate && b.High > meets.High - 0.06f) meets = b;   // the glass stands out a little further, and that isn't what holds
                var stops = meets.High - Share(meets.Kind, might) * Math.Min(meets.High - meets.Low, meets.Kind == SuitPart.Plate ? Plate : meets.Kind == SuitPart.Pack ? Pack : Helmet);
                var level = P3.Dot(meets.Middle + side * (stops - P3.Dot(meets.Middle, side)), outward);   // so deep in the middle of what it met, and there it is a bit askew
                foreach (var b in all.OrderBy(b => b.Kind != meets.Kind))
                {
                    if (b.Tipped < level + (b.Kind == SuitPart.Helmet ? -Near : 0.003f) || (b.Kind != meets.Kind && b.Bone == meets.Bone)) continue; var on = b.Middle + outward * (level - P3.Dot(b.Middle, outward)); var back = pose.Turned(b.Bone).Back;
                    (b.Kind == meets.Kind ? first : rest).Add(new Met { Bone = b.Bone, At = back * (on - pose.At(b.Bone)), Way = back * (outward * -1) }.Said);
                }
            }
            return first.Concat(rest).ToArray();
        }

        // How much of it goes in (the owner, 2026-12-30: "I like all strengths")
        static float Share(SuitPart kind, float might) => kind == SuitPart.Plate ? Mix(0.3f, 0.55f, might) : kind == SuitPart.Pack ? Mix(0.22f, 0.4f, might) : Mix(0.16f, 0.3f, might);

        static Dictionary<SuitPart, List<P3>> Hard(BodyShape suit)
        {
            var all = new Dictionary<SuitPart, List<P3>>(); var seen = new bool[suit.At.Length];
            foreach (var part in suit.Parts)
            {
                if (part.Kind != SuitPart.Plate && part.Kind != SuitPart.Pack && part.Kind != SuitPart.Helmet) continue; var pieces = new Dictionary<int, List<P3>>();
                for (var t = part.First; t < part.First + part.Count; t++) { var i = suit.Tri[t]; if (seen[i]) continue; seen[i] = true; if (!pieces.TryGetValue(suit.Piece[i], out var its)) pieces[suit.Piece[i]] = its = new List<P3>(); its.Add(suit.At[i]); }
                foreach (var its in pieces.Values) { if (Size(its) < Large) continue; if (!all.TryGetValue(part.Kind, out var list)) all[part.Kind] = list = new List<P3>(); list.AddRange(its); }
            }
            return all;
        }
        static float Size(List<P3> its) { P3 least = its[0], most = its[0]; foreach (var p in its) { least = new P3(Math.Min(least.X, p.X), Math.Min(least.Y, p.Y), Math.Min(least.Z, p.Z)); most = new P3(Math.Max(most.X, p.X), Math.Max(most.Y, p.Y), Math.Max(most.Z, p.Z)); } return (most - least).Length; }

        // The suit after that. might: as for Meets. Null when nothing of it is on this suit, as with a leg that was cut off before.
        public static Wounded Between(Skeleton body, BodyShape suit, IList<Met> places, float might)
        {
            might = Math.Max(0, Math.Min(1, might)); var work = new Work(suit); var did = false;
            foreach (var met in places)
            {
                if (met.Bone != Chest && met.Bone != Head) continue; var turned = body.SkinTurned[met.Bone]; var outward = (turned * met.Way).Unit * -1;
                did |= work.Press(met.Bone == Head, outward, P3.Dot(body.SkinAt[met.Bone] + turned * met.At, outward), might, new Random(Seed(met)));
            }
            return did ? work.Done() : null;
        }

        static int Seed(Met met) { using (var s = new MemoryStream()) using (var w = new BinaryWriter(s)) { met.Write(w); w.Flush(); var seed = 17; foreach (var b in s.ToArray()) seed = unchecked(seed * 31 + b); return seed & int.MaxValue; } }

        // ---- Dice and curves

        static float Any(Random dice, float low, float high) => low + (high - low) * (float)dice.NextDouble();
        static float Mix(float low, float high, float t) => low + (high - low) * t;
        static float Soft01(float t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

        // A jagged line: from -1 to 1 and back, in uneven teeth.
        static float Jags(float at, float tooth, float shift) { float Saw(float x) { x -= (float)Math.Floor(x); return Math.Abs(x * 4 - 2) - 1; } return 0.65f * Saw(at / tooth + shift) + 0.35f * Saw(at / tooth * 2.7f + shift * 3); }

        // How something stiff breaks: straight for a while, then a corner. So many metres to the side, by how far along it is.
        sealed class Ragged
        {
            const float Far = 0.6f, Step = 0.004f; readonly float[] mOff = new float[(int)(2 * Far / Step) + 2];
            public Ragged(Random dice, float much = 0.007f)
            {
                float at = -Far, off = 0; var n = 0; while (n < mOff.Length) { var next = at + (dice.Next(3) == 0 ? Any(dice, 0.008f, 0.02f) : Any(dice, 0.035f, 0.1f)); var to = Any(dice, -much, much); for (; n < mOff.Length && n * Step - Far <= next; n++) mOff[n] = off + (to - off) * Math.Max(0, (n * Step - Far - at) / (next - at)); at = next; off = to; }
            }
            public float At(float along) { var x = (along + Far) / Step; if (x <= 0) return mOff[0]; var i = (int)x; return i >= mOff.Length - 1 ? mOff[mOff.Length - 1] : mOff[i] + (mOff[i + 1] - mOff[i]) * (x - i); }
        }
    }
}
