// A body that was pressed flat between two things: where its bones, its suit and its shapes to touch are then. All of it is worked out once, from the pose and the Fate alone, so every PC gets the same.
// From then on it is one stiff piece on one bone. The suit gets points of its own, and no parent that is scaled: Unity turns what faces outward as it moves the points, so its flat sides would be lit like round ones.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public sealed class Pressed
    {
        public readonly int Limb, On;     // the one limb that is left, the lowest that this piece had, and the bone that carries it
        public readonly float Share;      // how much of its thickness is left. More than was asked for where that would be thinner than Fate.Thinnest
        public readonly float Thick;      // metres, afterwards. With a dent: that of the trunk
        public readonly float Dent;       // metres. So far around the middle of the trunk it is flat, and farther out it keeps its thickness. 0: all of it is flat
        public readonly P3 Way;           // along which it was pressed, in the space of the pose
        public readonly Joints Stood;     // how it stood
        public readonly LimpPlan Whole;   // what it was before
        public readonly float Mass;       // kg, and where the middle of all that weight is, as the bone sees it that carries it
        public readonly P3 Middle;
        const float Slope = 0.15f;        // metres from the edge of the dent to where nothing is pressed any more
        readonly float mMiddle; readonly P3 mHit; readonly P3[] mAt; readonly Q4[] mTurned;

        // dent: for tests. Otherwise the host's rule.
        public Pressed(Skeleton body, BodyPiece piece, BodyPose pose, Fate fate, float? dent = null)
        {
            if (!(fate.Flat > 0)) throw new ArgumentException("that body isn't flat");
            Whole = new LimpPlan(body, piece); Limb = Array.FindIndex(Whole.Bone, b => b >= 0); On = Whole.Bone[Limb]; Way = fate.Press.Unit;
            Stood = new Joints(body); Stood.Set(pose); Stood.All(out mAt, out mTurned);
            Dent = dent ?? Dials.Deaths.Dent / 100; var struck = Whole.Hulls.Where(h => Dent > 0 && (h.Limb == Limbs.Pelvis || h.Limb == Limbs.Chest)).ToList(); if (struck.Count == 0) struck = Whole.Hulls;
            float low = float.MaxValue, high = float.MinValue; foreach (var h in struck) mHit += P3.Mix(Stands(h, h.From), Stands(h, h.To), 0.5f) * (1f / struck.Count);
            foreach (var h in struck) foreach (var end in new[] { h.From, h.To }) { var off = P3.Dot(Stands(h, end), Way); low = Math.Min(low, off - h.Radius); high = Math.Max(high, off + h.Radius); }
            mMiddle = (low + high) / 2; Share = Math.Min(1, Math.Max(fate.Flat, Fate.Thinnest / (high - low))); Thick = (high - low) * Share;
            var sum = new P3(); for (var i = 0; i < Limbs.Count; i++) if (Whole.Bone[i] >= 0) { sum += (mAt[Whole.Bone[i]] + mTurned[Whole.Bone[i]] * Whole.Middle[i]) * Whole.Mass[i]; Mass += Whole.Mass[i]; }
            Middle = Seen(At(sum * (1 / Mass)));
        }

        // Where a point of the body goes, in the space of the pose. What faces outward turns the other way: more of it lies along the line.
        public P3 At(P3 was) => was - Way * (Deep(was) * (1 - Keeps(Off(was))));
        public P3 Out(P3 was, P3 at)
        {
            var off = Off(at); var keeps = Keeps(off); var leans = P3.Dot(was, Way) / keeps; var now = was + Way * (leans * (1 - keeps)); if (off <= Dent || off >= Dent + Slope) return now.Unit;
            var t = (off - Dent) / Slope; return (now - (at - mHit).Across(Way).Unit * (leans * Deep(at) * (1 - Share) * 6 * t * (1 - t) / Slope)).Unit;   // on the slope of the dent
        }

        // How far a point is from the middle along the line, and from the hit to the side; and how much of the thickness is left there.
        float Deep(P3 at) => P3.Dot(at, Way) - mMiddle;
        float Off(P3 at) => Dent <= 0 ? 0 : (at - mHit).Across(Way).Length;
        float Keeps(float off) { if (Dent <= 0) return Share; var t = Math.Min(1, Math.Max(0, (off - Dent) / Slope)); return Share + (1 - Share) * t * t * (3 - 2 * t); }

        // The bones afterwards, in that space. They keep how they are turned, so the pose can still be read from them.
        public P3 Bone(int bone) => At(mAt[bone]);
        public Q4 Turned(int bone) => mTurned[bone];

        // As the bone sees it that carries all of it.
        public P3 Seen(P3 at) => mTurned[On].Back * (at - Bone(On));
        public P3 Along(P3 way) => mTurned[On].Back * way;

        // A place of one of the shapes before, in the space of the pose. By the bone whose shape it is: a hand can be bent against the forearm that it hangs on.
        public P3 Stands(LimpHull h, P3 at)
        {
            var body = Stood.Body; var carries = Whole.Bone[h.Limb]; var rests = body.SkinAt[carries] + body.SkinTurned[carries] * at;
            return mAt[h.Bone] + mTurned[h.Bone] * (body.SkinTurned[h.Bone].Back * (rests - body.SkinAt[h.Bone]));
        }

        const float Least = 0.01f;   // metres to each side, for a hand or a foot of somebody who was pressed from head to foot: the physics lose anything thinner

        // What is touched there: a box that lies flat, as Unity's round shapes stay round. Its Y is the line along which it was pressed. What a dent doesn't reach stays round.
        public LimpHull Box(LimpHull h)
        {
            P3 a = At(Stands(h, h.From)), b = At(Stands(h, h.To)); float low = 0, high = 0;
            if (Dent > 0)
            {
                if (!Reach(h, out low, out high)) return new LimpHull { Limb = Limb, Bone = h.Bone, From = Seen(a), To = Seen(b), Radius = h.Radius };
                var rests = Way * (mMiddle + (low + high) / 2); a = a.Across(Way) + rests; b = b.Across(Way) + rests;
            }
            P3 line = b - a, along = line.Across(Way); var far = along.Length;
            var ahead = far > 1e-4f ? along.Unit : P3.Cross(Way, Math.Abs(Way.Y) < 0.9f ? P3.Up : P3.Right).Unit; var half = new P3(h.Radius, Math.Max(Least, Dent > 0 ? (high - low) / 2 : h.Radius * Share + Math.Abs(P3.Dot(line, Way)) / 2), h.Radius + far / 2); var stands = Q4.Between(P3.Up, Way);
            return new LimpHull { Limb = Limb, Bone = h.Bone, From = Seen(a), To = Seen(b), Radius = half.Y, Half = half, Turn = (mTurned[On].Back * Q4.Between(stands * P3.Ahead, ahead) * stands).Unit };
        }

        // From where to where a shape goes along the line once it is dented. False: the dent doesn't reach it.
        bool Reach(LimpHull h, out float low, out float high)
        {
            const int steps = 8; P3 from = Stands(h, h.From), to = Stands(h, h.To); low = float.MaxValue; high = float.MinValue; var near = float.MaxValue;
            for (var k = 0; k <= steps; k++)
            {
                var at = P3.Mix(from, to, (float)k / steps); float off = Off(at), under = Deep(at) - h.Radius, over = Deep(at) + h.Radius, least = Keeps(off - h.Radius), most = Keeps(off + h.Radius);
                low = Math.Min(low, under * (under < 0 ? most : least)); high = Math.Max(high, over * (over > 0 ? most : least)); near = Math.Min(near, off - h.Radius);
            }
            return near < Dent + Slope;
        }

        // What a beam meets there. It asks for lines (Struck.cs), so a box is a row of them, next to each other.
        public IEnumerable<LimpHull> Beams(LimpHull h)
        {
            var box = Box(h); if (!box.IsBox) { yield return box; yield break; }
            var aside = box.Turn * P3.Right; var room = Math.Max(0, box.Half.X - box.Half.Y); var steps = (int)Math.Ceiling(room / (box.Half.Y * 1.6f));
            for (var k = -steps; k <= steps; k++) { var off = aside * (steps == 0 ? 0 : room * k / steps); yield return new LimpHull { Limb = Limb, Bone = h.Bone, From = box.From + off, To = box.To + off, Radius = box.Radius }; }
        }

        // The suit, resting: the bone that carries all puts it where the pressed one has to be. All parts are other ones than before.
        public Wounded Suit(BodyShape was)
        {
            var body = Stood.Body; new Bend(Stood).Skin(was, out var at, out var outward); var n = at.Length;
            for (var i = 0; i < n; i++) { outward[i] = body.SkinTurned[On] * Along(Out(outward[i], at[i])); at[i] = body.SkinAt[On] + body.SkinTurned[On] * Seen(At(at[i])); }
            // Its ends stay as they are: their insides would be looked for where the cut was before (Section.Fill).
            var parts = was.Parts.Select(p => { var same = p.At(p.First, p.Count); same.Plane = null; return same; }).ToArray(); var side = new float[n * 4]; Relief.Find(at, outward, was.Uv, was.Tri, side);
            return new Wounded { Shape = new BodyShape { At = at, Out = outward, Side = side, Uv = was.Uv, Skin = Skin.Stiff(n, On), Tri = was.Tri, Parts = parts, Piece = was.Piece, Under = was.Under, Pieces = was.Pieces, Lump = was.Lump }, Same = new bool[parts.Length] };
        }
    }
}
