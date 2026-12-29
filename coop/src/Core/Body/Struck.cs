// Whether a cutter's beam goes through a body, and where. When the stinger burns a hole is in Heating.cs. The shapes are those of a limp body (Limbs.cs), which a standing figure has as well. A beam has to come near a shape's
// middle: what only grazes its edge does nothing.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    public static class Struck
    {
        public static float Middle => Dials.Cutters.Through / 100;   // of a shape's radius: this near to its line counts as through

        // The stinger: a straight beam. a, b, radius: the shape's line and how thick it is. far: how much of the beam's way it is to there, from 0 to 1.
        public static bool Beam(P3 from, P3 to, P3 a, P3 b, float radius, out float far)
        {
            P3 way = to - from, line = b - a, off = from - a; float ww = P3.Dot(way, way), ll = P3.Dot(line, line), wl = P3.Dot(way, line), wo = P3.Dot(way, off), lo = P3.Dot(line, off);
            var under = ww * ll - wl * wl; far = ww < 1e-9f ? 0 : under > 1e-6f * ww * ll ? Share((wl * lo - ll * wo) / under) : Share(-wo / ww);
            var along = ll < 1e-9f ? 0 : Share((lo + wl * far) / ll); if (ww > 1e-9f) far = Share((wl * along - wo) / ww);
            return (from + way * far - a - line * along).Length < radius * Middle;
        }

        // Where a beam first touches a shape, at its whole thickness: a graze counts too. way: one metre long. far: metres from there, and 0 for a beam that begins inside.
        public static bool Touches(P3 from, P3 way, P3 a, P3 b, float radius, out float far)
        {
            P3 line = b - a, off = from - a; float ll = P3.Dot(line, line), wl = P3.Dot(way, line), lo = P3.Dot(line, off), wo = P3.Dot(way, off); far = 0;
            var near = off - line * (ll < 1e-9f ? 0 : Share(lo / ll)); if (near.Length <= radius) return true;
            float square = ll - wl * wl, half = ll * wo - lo * wl, rest = ll * P3.Dot(off, off) - lo * lo - radius * radius * ll, under = half * half - square * rest; var end = a;
            if (square > 1e-6f * ll)   // round the line, as if that went on for ever. Beyond one of its ends it is the ball there
            {
                if (under < 0) return false;
                far = (-half - (float)Math.Sqrt(under)) / square; var along = lo + far * wl; if (along > 0 && along < ll) return far >= 0;
                if (along >= ll) end = b;
            }
            else if (wl < 0) end = b;   // lengthways: the ball that it gets to first
            var ball = from - end; wo = P3.Dot(way, ball); under = wo * wo - P3.Dot(ball, ball) + radius * radius; if (under < 0) return false;
            far = -wo - (float)Math.Sqrt(under); return far >= 0;
        }

        // Where a beam goes into the body, for blood and shreds. bone, start, along: as Wound.Seen gives them, and what comes back is in that bone's space too. Good to a few centimetres, as these are
        // the shapes and not the suit itself. A beam beside all of them: where it is nearest to the bone.
        public static P3 Enters(Skeleton body, LimpPlan plan, int bone, P3 start, P3 along)
        {
            bone = Bones.Worked(bone); var turn = body.SkinTurned[bone]; P3 at = body.SkinAt[bone], from = at + turn * start, way = (turn * along).Unit; var length = start.Length + 2; var best = float.MaxValue;
            foreach (var h in plan.Lines)
            {
                if (Bones.Limb(h.Bone) != Bones.Limb(bone)) continue;
                var carries = plan.Bone[h.Limb]; P3 a = body.SkinAt[carries] + body.SkinTurned[carries] * h.From, b = body.SkinAt[carries] + body.SkinTurned[carries] * h.To, line = b - a;
                if (!Beam(from, from + way * length, a, b, h.Radius / Middle, out var far)) continue;   // its whole thickness
                var p = from + way * (far * length); var ll = P3.Dot(line, line); var off = (p - a - line * (ll < 1e-9f ? 0 : Share(P3.Dot(p - a, line) / ll))).Length;
                best = Math.Min(best, far * length - (float)Math.Sqrt(Math.Max(0, h.Radius * h.Radius - off * off)));
            }
            if (best == float.MaxValue) best = P3.Dot(at - from, way);
            return turn.Back * (from + way * best - at);
        }

        // Out of the body from a place on it: away from the middle of whatever is under that. As that bone sees it.
        public static P3 Out(Skeleton body, LimpPlan plan, int bone, P3 at)
        {
            bone = Bones.Worked(bone); var turn = body.SkinTurned[bone]; var p = body.SkinAt[bone] + turn * at; var least = float.MaxValue; var way = turn * at;
            foreach (var h in plan.Lines)
            {
                if (Bones.Limb(h.Bone) != Bones.Limb(bone)) continue;
                var carries = plan.Bone[h.Limb]; P3 a = body.SkinAt[carries] + body.SkinTurned[carries] * h.From, line = body.SkinAt[carries] + body.SkinTurned[carries] * h.To - a; var ll = P3.Dot(line, line);
                var off = p - a - line * (ll < 1e-9f ? 0 : Share(P3.Dot(p - a, line) / ll)); if (off.Length > 1e-4f && off.Length - h.Radius < least) { least = off.Length - h.Radius; way = off; }
            }
            return way.Length < 1e-4f ? P3.Up : turn.Back * way.Unit;
        }

        static float Share(float x) { return x < 0 ? 0 : x > 1 ? 1 : x; }
    }

    // One of the splitsaw's two beams: it swings from one place to another, so it goes over a flat triangle.
    public struct Sweep
    {
        public P3 From, Start, End;   // the tool, and where the beam points at the beginning and at the end, seen from there
        public P3 Normal;             // of the cut. Nothing at all when the beam doesn't swing

        public Sweep(P3 from, P3 start, P3 end) { From = from; Start = start - from; End = end - from; Normal = P3.Cross(Start.Unit, End.Unit); Normal = Normal.Length > 1e-3f ? Normal.Unit : new P3(); }

        // part: when the beam gets there, from 0 to 1 of its way. at: where, on the cut.
        public bool Through(P3 a, P3 b, float radius, float range, out float part, out P3 at)
        {
            part = 2; at = new P3(); if (Normal.Length < 0.5f) return false;
            float da = P3.Dot(a - From, Normal), db = P3.Dot(b - From, Normal); var cross = da > 0 == db > 0 ? 0 : da / (da - db);
            for (var i = 0; i <= 17; i++)   // places on the line, and the one where the cut crosses it: whichever of those that are near enough the beam gets to first
            {
                var t = i == 17 ? cross : i / 16f; var d = da + (db - da) * t; if (Math.Abs(d) >= radius * Struck.Middle) continue;
                // Every place in the cut is so much of the one direction and so much of the other. The beam's end goes straight from one to the other, as in the game.
                var place = P3.Mix(a, b, t) - From - Normal * d; if (place.Length > range) continue;
                float one = P3.Dot(P3.Cross(place, End), Normal), other = P3.Dot(P3.Cross(Start, place), Normal); if (one < 0 || other < 0 || one + other <= 0) continue;
                var when = other / (one + other); if (when < part) { part = when; at = From + place; }
            }
            return part <= 1;
        }
    }

    // One swing on its way through what lies there: the dead, and limbs. It goes through each once, and only through what was there when it began. Whatever comes while it is under way it has made itself: the
    // body of somebody whom it has just killed, as the news of a death takes a moment, or a limb that it took off. The rest of the same swing cut those once more, a little beside the first cut, and a thin slice
    // of them was left over (the owner, 2026-12-25).
    public sealed class Swath<T> where T : class
    {
        readonly HashSet<T> mKnown, mLeft;
        public float Done { get; private set; }   // how much of its way has been looked at, from 0 to 1

        public Swath(IEnumerable<T> there) { mKnown = new HashSet<T>(there); mLeft = new HashSet<T>(mKnown); }

        // Whether it can still go through this one. came: this one wasn't there before, which is said once.
        public bool Left(T one, out bool came) { came = mKnown.Add(one); return mLeft.Contains(one); }

        // The beam has come as far as part. whens: when it gets to each shape of this one. Which of them it is through first, or -1 for none yet. After that it is done with this one, also with its other pieces.
        public int Meets(T one, IList<float> whens, float part)
        {
            var first = -1; if (!mLeft.Contains(one)) return first;
            for (var i = 0; i < whens.Count; i++) if (whens[i] > Done - 0.001f && whens[i] <= part && (first < 0 || whens[i] < whens[first])) first = i;
            if (first >= 0) mLeft.Remove(one); return first;
        }

        // All have been asked. True: it is over.
        public bool Over(float part) { Done = part; return part >= 1; }
    }
}
