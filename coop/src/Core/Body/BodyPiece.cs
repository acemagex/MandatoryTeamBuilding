// A piece of a body, worked out from the message about a cut and never from the suit: which bones it has, how much of each, and where it ends. So it is the same on every PC,
// whatever happens to the meshes there. The shapes to touch are to come from it. When cutting the suit fails on a PC, it also says how to show the piece all the same: with the
// suit as it was, and everything that this piece doesn't have drawn in to the place where it ends.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public sealed class BodyPiece
    {
        const float Thin = 0.003f;       // metres: less than this of a limb doesn't come off
        const float Least = 0.001f;      // share: skin isn't pressed flatter than this, or it wouldn't face anywhere any more

        readonly Skeleton mBody;
        readonly bool[] mHas = new bool[Bones.All];
        readonly float[] mFrom = new float[Bones.All], mTo = new float[Bones.All];
        // For a bone that is parted from the one it hangs on: where, as that one sees it, and as it sees it itself.
        readonly P3[] mBelow = new P3[Bones.All], mAbove = new P3[Bones.All];
        // For a bone of an arm or a leg that went with the other half of a cut in two: the shorter end of it, which is here all the same.
        readonly End[] mEnds = new End[Bones.All];
        // On: the bone that its skin goes along with now. From, To: how much of the lost one it is. At, Turned: where that one stood at the moment of the cut, as On sees it.
        sealed class End { public int On; public float From, To; public P3 At; public Q4 Turned; }

        // A whole body.
        public BodyPiece(Skeleton body) { mBody = body; for (var i = 0; i < Bones.All; i++) { mHas[i] = true; mTo[i] = 1; } }

        BodyPiece(BodyPiece from)
        {
            mBody = from.mBody; Array.Copy(from.mHas, mHas, Bones.All); Array.Copy(from.mFrom, mFrom, Bones.All); Array.Copy(from.mTo, mTo, Bones.All); Array.Copy(from.mBelow, mBelow, Bones.All); Array.Copy(from.mAbove, mAbove, Bones.All); Array.Copy(from.mEnds, mEnds, Bones.All);
        }

        public bool Has(int bone) { return mHas[bone]; }

        // How much of a bone there is, from 0 at its joint to 1 at the next one. Only upper and lower arms and legs, hands and feet can be in two pieces; all others are whole.
        public float From(int bone) { return mFrom[bone]; }
        public float To(int bone) { return mTo[bone]; }

        // Whether a place on a bone is on this piece: 0 no, 1 yes, and 2 when the bone above is here as well. A limb can be in two pieces, and then it depends on where along it the place is. On the
        // cut itself both have it, and the one with a 2 is the one that the limb hangs on. at: as the bone sees it.
        public int Holds(int bone, P3 at)
        {
            if (bone < 0 || bone >= Bones.All || !mHas[bone]) return 0;
            if (mFrom[bone] > 0 || mTo[bone] < 1) { var share = Share(bone, at, out var length); if (share < mFrom[bone] - Thin / length || share > mTo[bone] + Thin / length) return 0; }
            return bone > 0 && mHas[Bones.Up[bone]] ? 2 : 1;
        }

        // Whether a wound that was made before is on such a shorter end: this piece has its skin, but not its bone, and Holds says no. on: the bone that it goes along with here. from, turned: where the lost bone
        // is, as that one sees it. Only for what is there already: whoever aims at that skin hits the bone that it goes along with.
        public bool Keeps(int bone, P3 at, out int on, out P3 from, out Q4 turned)
        {
            on = -1; from = new P3(); turned = Q4.None; var end = bone < 0 || bone >= Bones.All ? null : mEnds[bone]; if (end == null) return false;
            var share = Share(bone, at, out var length); if (share < end.From - Thin / length || share > end.To + Thin / length) return false;
            on = end.On; from = end.At; turned = end.Turned; return true;
        }

        // Which of these has that place, or -1. Of two that have it, the one that the limb hangs on, and else the first.
        public static int Which(IList<BodyPiece> all, int bone, P3 at) { int best = -1, most = 0; for (var i = 0; i < all.Count; i++) { var holds = all[i].Holds(bone, at); if (holds > most) { most = holds; best = i; } } return best; }

        // A place on a bone of this piece, moved along the bone until it is surely on what is left of it here. A slanted beam goes into the skin beyond the end of the bone, and then no piece would have
        // the hole. Not right up to the cut, as the other piece has that place too.
        public P3 Within(int bone, P3 at)
        {
            if (!(mFrom[bone] > 0 || mTo[bone] < 1)) return at;
            var way = Way(bone, out var length); var share = P3.Dot(at, way) / length; float edge = 2 * Thin / length, from = mFrom[bone] > 0 ? mFrom[bone] + edge : 0, to = mTo[bone] < 1 ? mTo[bone] - edge : 1;
            return at + way * (((from > to ? (from + to) / 2 : Math.Max(from, Math.Min(to, share))) - share) * length);
        }

        // The bone that a cut in two is right beside, on the piece with the hips, or on the first one if neither has them. One of trunk or head, if there is one within a metre. two: from InTwo. off: how far
        // each joint is from the plane, on either side. Asked of the pieces and not of the joints: a bone goes with its middle, so its joint can lie beyond the cut. -1 for nothing but fingers.
        public static int Beside(IList<BodyPiece> two, Func<int, float> off, out int kept)
        {
            kept = two[1].mHas[Bones.Pelvis] ? 1 : 0; var best = -1; var least = float.MaxValue;
            for (var b = 0; b < Bones.Count; b++)
            {
                if (!two[kept].mHas[b] || Bones.IsFinger(b)) continue;
                var far = Math.Abs(off(b)) + (Bones.Limb(b) == 0 || Bones.Limb(b) == 5 ? 0 : 1); if (far < least) { least = far; best = b; }
            }
            return best;
        }

        // For each bone the first one of those it hangs together with, -1 for one that isn't here. Unlike BodyShape.Lump, skin alone holds nothing together.
        public int[] Lumps()
        {
            var lump = new int[Bones.All]; for (var i = 0; i < Bones.All; i++) lump[i] = !mHas[i] ? -1 : i > 0 && mHas[Bones.Up[i]] ? lump[Bones.Up[i]] : i;
            return lump;
        }

        // ---- The three ways to come apart, each with the same bones in the same pieces as in Wound, and in the same order. Null when nothing does.

        public BodyPiece[] Off(int bone, P3 normal, float away)
        {
            if (!Wound.Stump(mBody, bone, normal, away, out var at) || !mHas[bone]) return null;
            var share = Share(bone, at, out var length);
            // A limb that was cut here before ends or begins at that place.
            if ((!mHas[bone + 1] && share > mTo[bone] - Thin / length) || (!mHas[Bones.Up[bone]] && share < mFrom[bone] + Thin / length)) return null;
            BodyPiece off = new BodyPiece(this), rest = new BodyPiece(this); var goes = Wound.Goes(bone);
            for (var i = 0; i < Bones.All; i++) { off.mHas[i] &= goes[i] >= 0; rest.mHas[i] &= goes[i] <= 0; if (goes[i] > 0 && Bones.Up[i] == bone) rest.mBelow[i] = at; }
            off.mFrom[bone] = rest.mTo[bone] = share; off.mAbove[bone] = at; off.Trim(); rest.Trim();
            return new[] { off, rest };
        }

        public BodyPiece[] InTwo(BodyPose pose, P3 normal, float away, bool[] first = null)
        {
            var size = normal.Length; if (!(size > 0.001f)) return null; normal *= 1 / size; away /= size;
            var joints = new Joints(mBody); joints.Set(pose); first = Wound.Halves(joints, normal, away, first); joints.All(out var at, out var turned); var middle = Wound.Middles(joints);
            BodyPiece one = new BodyPiece(this), other = new BodyPiece(this);
            for (var i = 0; i < Bones.All; i++) { one.mHas[i] &= first[i]; other.mHas[i] &= !first[i]; }
            if (!one.mHas.Contains(true) || !other.mHas.Contains(true)) return null;
            for (var i = 1; i < Bones.All; i++)
            {
                var up = Bones.Up[i]; if (!mHas[i] || !mHas[up] || first[i] == first[up]) continue;
                BodyPiece above = first[up] ? one : other, below = first[i] ? one : other;
                // From the middle of one bone to the middle of the next: somewhere on that way is the plane, as the middles decide who gets them. If somebody else decided, it's the joint.
                var way = Bones.Up[i] == i - 1 ? new[] { middle[up], at[i], middle[i] } : new[] { middle[up], at[up], at[i], middle[i] }; var place = at[i]; var part = -1;
                for (var k = 1; k < way.Length && part < 0; k++)
                {
                    float a = P3.Dot(way[k - 1], normal) - away, b = P3.Dot(way[k], normal) - away; if (a > 0 == b > 0) continue;
                    place = P3.Mix(way[k - 1], way[k], a / (a - b)); part = way.Length - 1 - k;   // 0: on the lower bone, 1: on the upper one
                }
                above.mBelow[i] = turned[up].Back * (place - at[up]); below.mAbove[i] = turned[i].Back * (place - at[i]);
                if (part == 1 && Long(up)) above.mTo[up] = Math.Max(mFrom[up], above.Share(up, above.mBelow[i], out _));
                if (part == 0 && Long(i)) below.mFrom[i] = Math.Min(mTo[i], below.Share(i, below.mAbove[i], out _));
            }
            for (var i = 1; i < Bones.All; i++) if (Long(i)) Shorter(i, one, other, at, turned, normal, away);
            return new[] { one, other };
        }

        // What the plane leaves of a limb's skin on a half that doesn't have its bone. Of the bone itself, or of the end that an earlier cut has left here. Who takes over the skin is decided as in the suit (Wound.Kin).
        void Shorter(int bone, BodyPiece one, BodyPiece other, P3[] at, Q4[] turned, P3 normal, float away)
        {
            var was = mEnds[bone]; if (!mHas[bone] && was == null) return; one.mEnds[bone] = other.mEnds[bone] = null;
            P3 joint = was == null ? at[bone] : at[was.On] + turned[was.On] * was.At; var stands = was == null ? turned[bone] : turned[was.On] * was.Turned; var way = stands * Way(bone, out var length);
            float from = was == null ? mFrom[bone] : was.From, to = was == null ? mTo[bone] : was.To, a = P3.Dot(joint + way * (from * length), normal) - away, b = P3.Dot(joint + way * (to * length), normal) - away;
            var cut = a > 0 == b > 0 ? to : from + (to - from) * a / (a - b);
            foreach (var half in new[] { one, other })
            {
                bool begins = a > 0 == (half == one), ends = b > 0 == (half == one); if (half.mHas[bone] || !(begins || ends)) continue;
                float low = begins ? from : cut, high = ends ? to : cut; var on = was != null && half.mHas[was.On] ? was.On : new Wound.Kin(half.mHas, at).Heir(was == null ? bone : was.On, joint + way * ((low + high) / 2 * length));
                if (on >= 0) half.mEnds[bone] = new End { On = on, From = low, To = high, At = turned[on].Back * (joint - at[on]), Turned = turned[on].Back * stands };   // none: that skin is left out
            }
        }

        // After any other cut: such an end stays with the bone that it goes along with, and with that part of it.
        void Trim() { for (var i = 0; i < Bones.All; i++) if (mEnds[i] != null && Holds(mEnds[i].On, mEnds[i].At) == 0) mEnds[i] = null; }

        public List<BodyPiece> Torn(IEnumerable<int> joints)
        {
            var pieces = new List<BodyPiece> { this };
            foreach (var joint in joints)
            {
                var k = Array.IndexOf(Wound.Tears, joint) < 0 ? -1 : pieces.FindIndex(p => p.mHas[joint] && p.mHas[Bones.Up[joint]]); if (k < 0) continue;
                BodyPiece off = new BodyPiece(pieces[k]), rest = new BodyPiece(pieces[k]); var hangs = new bool[Bones.All];
                for (var i = 0; i < Bones.All; i++) { hangs[i] = i == joint || (i > 0 && hangs[Bones.Up[i]]); off.mHas[i] &= hangs[i]; rest.mHas[i] &= !hangs[i]; }
                rest.mBelow[joint] = mBody.From[joint]; off.mAbove[joint] = new P3(); off.Trim(); rest.Trim();
                pieces[k] = rest; pieces.Add(off);
            }
            return pieces.Count > 1 ? pieces : null;
        }

        // An upper or lower arm or leg: one straight bone between two joints.
        static bool Long(int bone) { return bone == Bones.LeftHip || bone == Bones.LeftKnee || bone == Bones.RightHip || bone == Bones.RightKnee || bone == Bones.LeftShoulder || bone == Bones.LeftElbow || bone == Bones.RightShoulder || bone == Bones.RightElbow; }

        P3 Way(int bone, out float length) { return mBody.SkinTurned[bone].Back * Wound.Axis(mBody, bone, out length); }
        float Share(int bone, P3 at, out float length) { var way = Way(bone, out length); return Math.Max(0, Math.Min(1, P3.Dot(at, way) / length)); }

        // ---- When there is no suit that was cut like this

        // For each bone: where its skin goes, for those bones that hang together with this one. Everything else is drawn in to the place where it was parted from them, so each lump
        // is closed by itself, and the suit has to be shown once for each. cut: the piece that the suit is, which may have lost a limb before.
        public Drawn[] Draw(int lump, BodyPiece cut)
        {
            var lumps = Lumps(); var to = new Drawn[Bones.All];
            for (var i = 0; i < Bones.All; i++) if (lumps[i] == lump) to[i] = Stretched(i, cut);
            for (var more = true; more;)
            {
                more = false;
                for (var i = 1; i < Bones.All; i++)
                {
                    var up = Bones.Up[i]; if (to[i] == null == (to[up] == null)) continue;
                    if (to[i] == null) to[i] = lumps[up] == lump ? new Drawn { On = up, At = mBelow[i], Point = true } : to[up];
                    else to[up] = lumps[i] == lump ? new Drawn { On = i, At = mAbove[i], Point = true } : to[i];
                    more = true;
                }
            }
            return to;
        }

        // A bone of which a part is gone: all of its skin on what is left. So it ends in the right place, and is a little too short in its pattern.
        Drawn Stretched(int bone, BodyPiece cut)
        {
            var to = new Drawn { On = bone, Long = 1 }; var of = bone >= Bones.Count ? Bones.Up[bone] : bone;   // the skin of a forearm hangs on a bone of its own as well
            float had = cut.mTo[of] - cut.mFrom[of], has = mTo[of] - mFrom[of]; if (Math.Abs(had - has) < 1e-4f && Math.Abs(cut.mFrom[of] - mFrom[of]) < 1e-4f) return to;
            to.Way = Way(of, out var length); to.Long = Math.Max(Least, had > 0 ? has / had : 1);
            to.At = to.Way * ((mFrom[of] - cut.mFrom[of] * to.Long) * length + (of == bone ? 0 : P3.Dot(mBody.From[bone], to.Way) * (to.Long - 1)));
            return to;
        }
    }

    // Where the skin of one bone is shown instead: on this bone or another one, moved there, and stretched along one direction, all as that bone sees it.
    public sealed class Drawn
    {
        public const float Small = 0.001f;   // not 0, or that skin wouldn't know which way it faces
        public int On; public P3 At, Way; public float Long;
        public bool Point;                   // all of it in one place

        public bool Same => !Point && Long == 1 && At.Length == 0;
        public P3 Turn(P3 way) { return Point ? way * Small : way + Way * (P3.Dot(way, Way) * (Long - 1)); }
    }
}
