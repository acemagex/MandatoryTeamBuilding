// Where a living player's hand goes when the stinger has made a hole in them. No clip can know that, and a hand that simply went to the hole would drag its forearm through the chest plate. So when the hit
// lands, many ways to put the palm there are tried once on the map of the suit (Girth.cs), and the one that sinks in least is taken. From then on the hand goes along with the part it lies on.
// The same finds how somebody else's hand lies on this suit when they take hold of it: Grab, for Clasp.cs.
// It may run on any thread. The rule: docs\animation-pipeline.md, "What the mod's code works out".
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    // A hand that is led to a place on the own body.
    public sealed class Press
    {
        public int Number, Bone;         // another number for another place. Bone: what it lies on, or the upper chest for a hand that is held in front of it
        public P3 At; public Q4 Turn;    // where the wrist is and how the hand stands, as that bone sees it
        public bool Loose;               // it doesn't lie on anything, so nothing says how it stands
        public Q4 Wrist = Q4.None;       // how the hand stands then as its forearm sees it: that's how it turns on its way, like any wrist
        public P3 Elbow;                 // which way the elbow points from the shoulder, as the upper chest sees it
        public Q4[] Fingers;             // how each finger's joints bend. Null: as they are
        public Q4[] Alone;               // and how they do while the other hand isn't there with it. Null: just the same
        public float Since = 0.15f, Until;   // seconds after the hit, by the reaction's clock: when the hand goes there, and when it leaves
        public float Takes = 1;          // how much longer its way takes than any other's
        public bool Lets;                // by now the hand is on its way back
        public P3 Up, Out; public Q4[] Eased;   // how far the palm and the elbow are from there right now, and how the fingers bend, as nobody holds quite still (Flinch.Eases)
        public float Deep, Off, Score;   // how deep it still sinks in, how far the palm is from the hole, and how good it is (see Judge)
        public int Sees = Bones.Spine3;   // the bone from which Elbow is seen
        public int Wraps;                // how many of the four fingers have closed round something, a limb or an edge. The others lie flat
        public P3 Palm(bool right) { return At + Turn * new P3(right ? 0.085f : -0.085f, -0.036f, 0); }   // the middle of the palm's skin, as the bone sees it
        public bool Open;                // it lies on a stump: beyond it there is nothing left that the hand has to go round
        public float Costs, Gains; public bool Beside;   // parts of that: for a heel that is up, and what it is better by because the fingers have something to hold. And whether another hand was there first
    }

    public static partial class Presses
    {
        const float Palm = 0.085f, Skin = 0.036f;       // as in BodyMotion: from the wrist to the middle of the palm, and from the palm's bones to its skin
        const float Fore = 0.045f, Upper = 0.055f, Finger = 0.009f;   // how thick a forearm, an upper arm and a finger are, from the middle. The forearm is that of a hand on somebody else, before their own chest: for one's own the suit's map says it (Girth.Sleeve)
        const float Padded = 0.053f;                    // a forearm with its pads and the cuff, when it goes past somebody else's arm
        const float Ball = 0.02f, Gloved = 0.012f;      // and the ball of the thumb, and a finger of somebody else's hand, which lies there for longer
        const float Clips = 500, Soft = 0.012f;         // how much a metre of one's own forearm in the suit counts, and so deep it may lie in the cloth for nothing. An elbow that is up at the shoulder looks odd, but not as odd as an arm in the belly
        const float Aside = 35;                         // how much a metre away from the hole counts, or from the spot that is held
        const float Fits = 0.025f;                      // deeper than this it doesn't go there at all
        const float Joins = 9;                          // and the second hand only goes along when it is no worse than this. At 5 it stayed away from the belly as soon as he breathed deeper, and hung in the thigh that comes up
        const float Awful = 25;                         // no hand goes there at all when the best way is as bad as this: it would be an arm twisted behind the back
        const float First = 6.33f, Second = 4.73f, Leg = 5.2f;      // when the hands leave: the one that has the hole stays longer. They are two of the times in Flinch.cs. And the one on a leg, which goes down again under it. On an arm it leaves with the second, as its forearm lies across the chest, and that comes forward when he straightens up
        static readonly P3[] sElbows = { new P3(0.3f, -1, -0.2f), new P3(0.8f, -0.7f, 0), new P3(1, -0.1f, 0.1f), new P3(0.7f, -0.5f, -0.6f), new P3(0.3f, -0.6f, 0.7f), new P3(0.9f, -0.2f, 0.6f), new P3(0, -0.3f, 1), new P3(-0.2f, -0.7f, 0.7f), new P3(0.3f, 0, 1), new P3(1, -0.45f, 0.25f), new P3(1, -0.3f, -0.4f) };   // for the right one

        // Costs: what is bad about it already before anybody looks what it runs into. Gains: what is good about it, as long as it runs into nothing.
        struct Try { public P3 Wrist, Fingers, Faces, Elbow; public float Score, Deep, Arm, Off, Costs, Gains; public bool Beside; }

        // For somebody else's hand. Their arm is stretched nearly as far as it goes, so three ways for the elbow are enough. And where the suit faces them their wrist would have to bend by 90 degrees and more for a
        // palm that lies flat: so its heel may come up from the knuckles, by so many degrees. The fingers bend back as far as that and still lie on the suit.
        const int Elbows = 3; static readonly float[] sFlat = { 0 }, sHeels = { 0, 14, 28 }; const float Knuckles = 0.125f, Lifting = 0.08f;
        const float Gripped = 8;                        // so much better is a place where their fingers can close round something: a limb, when they go across it, or the edge of the chest plate. Only where nothing is in the suit, or it would pay for 5 cm of that
        const float Hollow = 100, Under = 0.03f;        // and a metre of air under the knuckles, from 2 cm on, and twice that when the suit isn't there so far below them the way the palm faces: a palm beside the edge of the chest plate would hang there over nothing, though the suit is near at its side
        const float Stiff = 300;                        // and a metre that fingers' ends are still in the suit when they bend back as far as they go
        const float Crosses = 60;                       // how much a metre counts that a hand goes over to its other side on the trunk: there the second one has to find room

        // What each hand does: the right one first. stands: how the body will stand while the hand is there. free: which hands are there and have nothing else to do.
        public static Press[] Find(Girth girth, Joints[] stands, Blow blow, int number, bool rightFree, bool leftFree)
        {
            var two = new Press[2]; var limb = Bones.Limb(blow.Bone); if (girth == null || limb == 5 || stands.Length == 0) return two;
            if (limb == 0)
            {
                var body = stands[0].Body; var stood = body.SkinAt[blow.Bone] + body.SkinTurned[blow.Bone] * blow.At; var ahead = stood.Z - body.SkinAt[Bones.Spine1].Z; var round = Math.Atan2(stood.X, ahead) * Q4.Degrees;
                // Nobody reaches the middle of the own back: there a hand goes as far round the side as it can.
                if (Math.Abs(round) > 115)
                {
                    var side = round > 0 || (round > -179 && rightFree && !leftFree) ? 1 : -1; if (side > 0 ? !rightFree : !leftFree) side = -side; if (side > 0 ? !rightFree : !leftFree) return two;
                    var low = Bones.Spine1; var there = body.SkinTurned[low].Back * (new P3(0.12f * side, Math.Min(stood.Y, body.SkinAt[low].Y + 0.12f), body.SkinAt[low].Z - 0.03f) - body.SkinAt[low]);
                    two[side > 0 ? 0 : 1] = Put(girth, stands, low, there, side > 0, number, First, null, null); return two;
                }
                var right = rightFree ? Put(girth, stands, blow.Bone, blow.At, true, number, First, null, null) : null; var left = leftFree ? Put(girth, stands, blow.Bone, blow.At, false, number, First, null, null) : null;
                if (right != null && left != null)
                {
                    // Both reach it: the better one has it, and the other goes beside it, unless the hole is off to one side.
                    var rightHas = right.Deep * 3 + right.Off <= left.Deep * 3 + left.Off; var has = rightHas ? right : left; var other = Math.Abs(round) < 40 ? Put(girth, stands, blow.Bone, blow.At, !rightHas, number, Second, has, null) : null; if (other != null && other.Score > Joins) other = null;
                    right = rightHas ? right : other; left = rightHas ? other : left;
                }
                if (right == null && left == null) Nearest(girth, stands, stood, (float)round, number, rightFree, leftFree, two); else { two[0] = right; two[1] = left; }
                return two;
            }
            if (limb == 3 || limb == 4)
            {
                // The arm that was hit comes forward, or the other one would have to go through the chest to it. Both are looked for together.
                var hurt = limb == 4; var other = hurt ? leftFree : rightFree; var on = Bones.Worked(blow.Bone); if (Girth.Of(on) < 0) { on--; blow.Bone = on; blow.At = stands[0].Body.From[on + 1] * 0.85f; }   // a hole in the hand: he holds the wrist
                if (hurt ? !rightFree : !leftFree) { if (other) two[hurt ? 1 : 0] = Put(girth, stands, on, blow.At, !hurt, number, Second, null, limb); return two; }
                var least = float.MaxValue;
                foreach (var held in InFront(girth, stands[Math.Min(1, stands.Length - 1)], blow, hurt, number))
                {
                    var with = stands.Select(s => { var j = new Joints(s.Body); j.Set(s.Pose); Lead(j, held, hurt); return j; }).ToArray(); var one = other ? Put(girth, with, on, blow.At, !hurt, number, Second, null, limb) : null;
                    var bad = held.Score + (one == null ? 60 : one.Score); if (bad < least) { least = bad; two[hurt ? 0 : 1] = held; two[hurt ? 1 : 0] = one; }
                    if (!other) break;
                }
                if (two[hurt ? 1 : 0] != null) { two[hurt ? 1 : 0].Since += 0.2f; two[hurt ? 0 : 1].Until = Second + 0.4f; }   // or they would cross on their way
                return two;
            }
            {
                // A leg. He has drawn it up, or no hand would get there.
                var hip = limb == 1 ? Bones.LeftHip : Bones.RightHip; var at = blow.At; var bone = Bones.Worked(blow.Bone);
                // For a shin: the hole, or as far down as it gets, right below the knee and else on the thigh, from the outside, as flat on top of the knee it seemed to rest there. Else further up, in front.
                P3 down = stands[0].Body.From[hip + 1], shin = stands[0].Body.From[hip + 2]; var outer = new P3(limb == 2 ? 0.07f : -0.07f, 0, 0.04f); var spots = bone == hip ? new[] { at } : new[] { at, shin * 0.3f + outer, shin * 0.18f + outer, down * 0.75f + outer, down * 0.6f + outer, down * 0.42f + P3.Ahead * 0.08f };
                for (var i = 0; i < spots.Length; i++) foreach (var right in new[] { limb == 2, limb != 2 })   // the hand on that side first
                {
                    if (right ? !rightFree : !leftFree) continue; var one = Put(girth, stands, i == 0 ? bone : i < 3 ? hip + 1 : hip, spots[i], right, number, Leg, null, null);
                    if (one != null && (one.Score < Lies || i == spots.Length - 1)) { if (i < 3 && bone != hip) one.Takes = 1.25f; two[right ? 0 : 1] = one; return two; }   // the knee comes to meet the hand that goes to a shin, and the elbow would snap shut
                }
                return two;
            }
        }

        // Neither hand gets to a hole in the side when the one on that side has a tool in it. Then the other one lies flat on the belly, as near to the hole as it gets. Where it can't lie well, it does nothing.
        const float Lies = 12; static readonly float[] sNearer = { 0.7f, 0.5f, 0.3f, 0.1f, -0.1f, -0.25f };   // on the way from the middle of the belly to the hole, and at last a little beyond it: bent to the right he gets no arm across, but the hand still holds the belly
        static void Nearest(Girth girth, Joints[] stands, P3 stood, float round, int number, bool rightFree, bool leftFree, Press[] two)
        {
            var body = stands[0].Body; var low = Bones.Spine1; var middle = body.SkinAt[low]; var high = Math.Max(middle.Y - 0.02f, Math.Min(middle.Y + 0.1f, stood.Y));
            Press kept = null; var keeps = 0;
            foreach (var part in sNearer) foreach (var right in new[] { round > 0, round <= 0 })
            {
                if (right ? !rightFree : !leftFree) continue; var angle = round * part / Q4.Degrees; var there = new P3((float)Math.Sin(angle) * 0.12f, high, middle.Z + (float)Math.Cos(angle) * 0.12f);
                var one = Put(girth, stands, low, body.SkinTurned[low].Back * (there - middle), right, number, First, null, null); if (one == null || one.Score > Lies) continue;
                if (one.Off < 0.1f) { two[right ? 0 : 1] = one; return; } if (kept == null) { kept = one; keeps = right ? 0 : 1; }   // so far off it is no longer the belly, but the chest plate above it
            }
            if (kept != null) two[keeps] = kept;
        }

        // Where the arm that was hit can be held: in front of the chest with the elbow ahead, so that the other hand gets to it. The best few such places, by how near they bring the hole to that hand and how far both parts of the arm stay out of the chest.
        static IEnumerable<Press> InFront(Girth girth, Joints stands, Blow blow, bool right, int number)
        {
            int s = right ? 1 : -1, first = right ? Bones.RightShoulder : Bones.LeftShoulder, other = right ? Bones.LeftShoulder : Bones.RightShoulder; var j = new Joints(stands.Body); var all = new List<Press>();
            foreach (var x in new[] { 0.12f, 0.04f, -0.05f }) foreach (var y in new[] { -0.24f, -0.16f, -0.08f }) foreach (var z in new[] { 0.26f, 0.33f, 0.4f }) foreach (var e in new[] { new P3(0.75f, -0.7f, 0.25f), new P3(0.4f, -1, 0.4f), new P3(0.2f, -0.8f, 0.8f), new P3(0.6f, -0.3f, 0.8f), new P3(0, -0.3f, 1) })
            {
                var one = new Press { Number = number * 4 + 3, Bone = Bones.Spine3, At = new P3(x * s, y, z), Loose = true, Elbow = new P3(e.X * s, e.Y, e.Z), Until = First }; j.Set(stands.Pose); Lead(j, one, right);
                P3 from = j.At(first), elbow = j.At(first + 1), wrist = j.At(first + 2), hole = j.At(blow.Bone) + j.Turned(blow.Bone) * blow.At; var deep = -1f;
                for (var i = 0; i < Girth.Shares.Length; i++) deep = Math.Max(deep, Math.Max(girth.Depth(j, Bones.Pelvis, P3.Mix(elbow, wrist, Girth.Shares[i])) + girth.Sleeve[i], girth.Depth(j, Bones.Pelvis, P3.Mix(from, elbow, 0.55f + 0.075f * i)) + Upper - 0.02f));
                deep = Math.Max(deep, Folded(girth, j, first));
                one.Deep = deep = Math.Max(deep, girth.Depth(j, Bones.Pelvis, wrist + (wrist - elbow).Unit * 0.12f) + 0.03f); if ((wrist - j.At(Bones.Spine3) - j.Turned(Bones.Spine3) * one.At).Length > 0.01f) continue;
                one.Score = Clips * Math.Max(0, deep) + 30 * Math.Max(0, (hole - j.At(other)).Length - 0.3f) + 15 * Math.Max(0, (j.Turned(Bones.Spine3).Back * (elbow - from).Unit).Y + 0.4f); all.Add(one);
            }
            var few = new List<Press>(); foreach (var one in all.OrderBy(o => o.Score)) if (few.All(f => (f.At - one.At).Length + (f.Elbow.Unit - one.Elbow.Unit).Length * 0.1f > 0.06f)) { few.Add(one); if (few.Count == 6) break; }
            return few;
        }

        // How somebody else's hand lies on this body, at a spot that they hold or as near to it as an arm gets. held: as it stands. reaches: how the other one stands, seen from the held one's space, once their hand is at a place there.
        // beside: what their other hand lies on, if that is on this body too. piece: what is left of this body, or null for all of it. Null when there is no way at all.
        public static Press Grab(Girth girth, Joints held, Func<P3, Joints> reaches, int bone, P3 at, bool right, int number, Press beside, BodyPiece piece = null)
        {
            var body = held.Body; bone = Bones.Worked(bone);
            if (Bones.Limb(bone) == 5 && bone != Bones.Head) { at = held.Turned(Bones.Head).Back * (held.At(bone) + held.Turned(bone) * at - held.At(Bones.Head)); bone = Bones.Head; }   // the helmet goes down over the neck
            if (bone == Bones.LeftToe || bone == Bones.RightToe) bone--;
            if (bone != Bones.Head && Girth.Of(bone) < 0) { bone--; at = body.From[bone + 1] * 0.85f; }   // a hand or a foot is held by the wrist or the ankle
            if (piece != null && !piece.Has(bone)) return null;
            P3 World(int on, P3 place) { return held.At(on) + held.Turned(on) * place; }
            var shoulder = right ? Bones.RightShoulder : Bones.LeftShoulder; var spot = World(bone, at); var from = reaches(spot).At(shoulder);
            // No arm comes round to the far side of a body that has turned away under it. Then it is the near side, at the same height: where that begins, on either way round, or where it faces them most.
            var axis = Bones.Limb(bone) == 0 || bone == Bones.Head ? P3.Up : body.From[bone + 1].Unit; var around = P3.Cross(axis, at); var places = new List<P3>(); var most = float.MinValue; var best = at;
            for (var a = 0; a <= 180 && places.Count < 2; a += 15) for (var i = a % 180 == 0 ? 1 : -1; i <= 1; i += 2)
            {
                if (!Outside(girth, bone, Q4.About(axis, a * i) * at, true, out var there, out var faces)) continue;
                var sees = P3.Dot(held.Turned(bone) * faces, (from - World(bone, there)).Unit); if (sees > most) { most = sees; best = there; }
                if (sees > 0.35f && (places.Count == 0 || P3.Dot(there - at, around) * P3.Dot(places[0] - at, around) < 0)) places.Add(there); if (a == 0 && sees > 0.35f) a = 180;
            }
            places.Add(best); Press press = null; foreach (var place in places) { press = Better(press, On(bone, place)); if (Good(press)) return Closed(press); }
            // Something else of them is before it: the trunk before an arm that is behind it now. Then the hand lies on that.
            return Closed(Before(girth, held, from, spot, bone, piece, out var before, out at) ? Better(press, On(before, at)) : press);

            Press Closed(Press one) { if (one != null) Close(girth, held, one, right, true); return one; }   // only now, as it takes as long as the rest
            bool Good(Press one) { return one != null && one.Deep < 0.02f && one.Score < 25; }
            Press Better(Press one, Press other) { return one == null || (other != null && other.Score < one.Score - 3) ? other : one; }
            // They lean by where the hand goes, and that is known only then. So it is looked at once more from there, and if they stand too differently, all of it is tried again.
            Press On(int which, P3 place)
            {
                var stands = reaches(World(which, place)); Press found = null;
                for (var time = 0; time < 2; time++)
                {
                    var next = Put(girth, new[] { held }, which, place, right, number, First, beside != null && beside.Bone == which ? beside : null, Bones.IsArm(which) ? Bones.Limb(which) : (int?)null, stands, piece); if (next == null) break;
                    var was = next.Score; stands = reaches(World(which, next.At)); Still(girth, held, stands, next, right, out next.Score, out next.Deep); found = Better(found, next); if (next.Score < was + 6) break;
                }
                return found;
            }
        }

        // How good it still is, now that both have moved, and how deep it is in: as Press.Score and Press.Deep.
        public static void Still(Girth girth, Joints held, Joints holder, Press press, bool right, out float score, out float deep)
        {
            var body = held.Body; int shoulder = right ? Bones.RightShoulder : Bones.LeftShoulder, side = right ? 1 : -1; float upper = body.From[shoulder + 1].Length, fore = body.From[shoulder + 2].Length;
            var one = new Try { Wrist = press.At, Fingers = press.Turn * P3.Right * side, Faces = press.Turn * P3.Up, Elbow = press.Elbow, Off = press.Off, Costs = press.Costs, Gains = press.Gains, Beside = press.Beside };
            // Where the arm ends short of it, the hand does too.
            var wrist = held.At(press.Bone) + held.Turned(press.Bone) * press.At; P3 from = holder.At(shoulder), way = wrist - from; var lacks = way.Length - (upper + fore) * 0.97f; if (lacks > 0) one.Wrist = held.Turned(press.Bone).Back * (wrist - way.Unit * (lacks + 0.001f) - held.At(press.Bone));
            Whole(girth, held, holder, new Joints(body), press.Bone, shoulder, upper, fore, (upper + fore) * 0.97f, Around(girth, null, held, press.Bone, press.At), Hurt(press.Bone), true, float.MaxValue, ref one); score = one.Score; deep = one.Deep;
        }

        // The first part of a suit on the way from one place to another, if that isn't the one of this bone.
        static bool Before(Girth girth, Joints held, P3 from, P3 to, int not, BodyPiece piece, out int bone, out P3 at)
        {
            for (var i = 0; i <= 40; i++)
            {
                var p = P3.Mix(from, to, i / 40f); bone = Girth.Parts.Where(part => piece == null || part == Bones.Pelvis || piece.Holds(part, held.Turned(part).Back * (p - held.At(part))) > 0).OrderByDescending(part => girth.Depth(held, part, p)).First(); if (girth.Depth(held, bone, p) <= 0) continue;
                if (bone == Girth.Of(not)) break;
                if (bone == Bones.Pelvis) bone = new[] { Bones.Pelvis, Bones.Spine1, Bones.Spine2, Bones.Spine3 }.Last(b => b == Bones.Pelvis || P3.Dot(held.Turned(b).Back * (p - held.At(b)), P3.Up) > 0);
                at = held.Turned(bone).Back * (p - held.At(bone)); return true;
            }
            bone = -1; at = new P3(); return false;
        }

        // Where the suit's outermost layer is above a place, and which way it faces. Only a hand of somebody else goes to a helmet.
        static bool Outside(Girth girth, int bone, P3 at, bool other, out P3 there, out P3 faces)
        {
            return other && bone == Bones.Head ? girth.Helmet(at, out there, out faces) : girth.Surface(bone, at, out there, out faces);
        }

        // Puts the arm of a pose where the press has it.
        public static void Lead(Joints j, Press press, bool right) { Lead(j, j, press, right); }

        // The same for an arm that goes to another body, which is seen from the same space.
        static void Lead(Joints j, Joints on, Press press, bool right)
        {
            var first = right ? Bones.RightShoulder : Bones.LeftShoulder; j.Reach(first, on.At(press.Bone) + on.Turned(press.Bone) * press.At, j.Turned(press.Sees) * press.Elbow); if (!press.Loose) j.Put(first + 2, on.Turned(press.Bone) * press.Turn);
        }

        // beside: the other hand, which has the hole already. arm: the limb that is held, for a hand that goes to an arm. whose: the body of somebody else, whose hand it is. Null: it is this body's own.
        static Press Put(Girth girth, Joints[] stands, int bone, P3 hole, bool right, int number, float until, Press beside, int? arm, Joints whose = null, BodyPiece piece = null)
        {
            if (until < First) stands = stands.Take(stands.Length - Flinch.Late).ToArray();   // it has left by then
            var other = whose != null; var body = stands[0].Body; int shoulder = right ? Bones.RightShoulder : Bones.LeftShoulder, side = right ? 1 : -1; if (!Outside(girth, bone, hole, other, out var middle, out var facing)) return null;
            float upper = body.From[shoulder + 1].Length, fore = body.From[shoulder + 2].Length, longest = (upper + fore) * 0.97f; var parts = Around(girth, arm, stands[Math.Min(1, stands.Length - 1)], other ? bone : -1, hole); var hurt = arm == null ? -1 : Hurt(bone); var calm = stands[Math.Min(1, stands.Length - 1)];
            P3 along = P3.Up.Across(facing).Unit, across = P3.Cross(facing, along); var taken = beside == null ? new P3() : beside.At + beside.Turn * new P3(-side * Palm, -Skin, 0); var tries = new List<Try>(); var least = 92f;
            var toRight = other ? calm.Turned(bone).Back * (whose.Turned(Bones.Spine3) * P3.Right) : body.SkinTurned[bone].Back * P3.Right;
            for (var ring = 0; ring < (!other ? 7 : beside != null ? 9 : Bones.Limb(bone) == 0 ? 5 : 3); ring++)
                for (var way = 0; way < (ring == 0 ? 1 : 8); way++)
                {
                    var turn = way * Math.PI / 4; var off = ring * 0.03f; if (!Outside(girth, bone, middle + (along * (float)Math.Cos(turn) + across * (float)Math.Sin(turn)) * off, other, out var there, out var faces) || (piece != null && piece.Holds(bone, there) == 0)) continue;
                    if (beside != null && P3.Dot(there - taken, toRight) * side < 0.03f) continue; P3 up = along.Across(faces).Unit, over = P3.Cross(faces, up); off = (there - middle).Length;
                    for (var f = 0; f < 16; f++) foreach (var heel in other ? sHeels : sFlat)
                    {
                        var angle = f * Math.PI / 8; P3 fingers = up * (float)Math.Cos(angle) + over * (float)Math.Sin(angle), knuckles = there + faces * Skin + fingers * (Knuckles - Palm); float Below(P3 way, float far) => girth.Depth(calm, bone == Bones.Head ? bone : Girth.Of(bone), calm.At(bone) + calm.Turned(bone) * (knuckles - way * (Skin + far))); float c = (float)Math.Cos(heel / Q4.Degrees), s = (float)Math.Sin(heel / Q4.Degrees);
                        var one = new Try { Fingers = fingers * c - faces * s, Faces = faces * c + fingers * s, Off = off, Costs = heel * Lifting, Beside = beside != null }; one.Wrist = knuckles - one.Fingers * Knuckles; if (other) { one.Gains = Gripped * Grips(girth, calm, bone, parts, one); one.Costs += Hollow * (Math.Max(0, -0.02f - Below(faces, 0)) + 2 * Math.Max(0, -Below(one.Faces, Under))); if (beside == null && Bones.Limb(bone) == 0) one.Costs += Crosses * Math.Max(0, P3.Dot(middle - there, toRight) * side - 0.01f); } if (beside != null && Apart(one.Wrist, one.Fingers, beside.At, beside.Turn * P3.Right * -side) < 0.085f) continue;
                        for (var e = 0; e < (other ? Elbows : sElbows.Length); e++)
                        {
                            // Somebody else's hand goes there within the frame, so what is far worse than the best isn't looked at any further.
                            one.Elbow = new P3(sElbows[e].X * side, sElbows[e].Y, sElbows[e].Z); var worst = other ? least + 8 : 100; Judge(girth, calm, whose ?? calm, bone, shoulder, upper, fore, longest, parts, hurt, worst, ref one); if (one.Score < worst) { tries.Add(one); least = Math.Min(least, one.Score); }
                        }
                    }
                }
            if (tries.Count == 0) return null;
            if (!Best(girth, stands, whose, bone, shoulder, upper, fore, longest, parts, hurt, tries, other ? 24 : 1500, other ? 100 : Awful, out var best)) return null; var j = new Joints(body);
            var press = new Press { Number = other ? number : number * 4 + (beside == null ? 1 : 2), Bone = bone, At = best.Wrist, Turn = Turned(best.Fingers, best.Faces, side), Elbow = best.Elbow, Sees = Sees(calm, whose ?? calm), Until = until, Deep = best.Deep, Off = best.Off, Score = best.Score, Costs = best.Costs, Gains = best.Gains, Beside = best.Beside };
            j.Set((whose ?? calm).Pose); Lead(j, calm, press, right); press.Wrist = (j.Turned(shoulder + 1).Back * j.Turned(shoulder + 2)).Unit; if (!other) Close(girth, calm, press, right, false); return press;
        }

        // The best of those again in every pose that the hand has to last through, now with the arm really there, so that the forearm's own turn counts too.
        // What would sink in too deep counts for nothing, however near the hole it is: the next one may fit. While none does, it goes on for longer: at the side and at the back most ways would bend the elbow until the two halves of the arm are in each other.
        // many: so many are looked at, at most. limit: what is as bad as that isn't taken at all.
        static bool Best(Girth girth, Joints[] stands, Joints whose, int bone, int shoulder, float upper, float fore, float longest, int[] parts, int hurt, List<Try> tries, int many, float limit, out Try best)
        {
            var other = whose != null; var j = new Joints(stands[0].Body); best = default; best.Score = limit; var looked = 0;
            foreach (var t in tries.OrderBy(t => t.Score).Take(many))
            {
                if (t.Score >= best.Score || (looked++ >= 120 && best.Score < limit)) break;   // all that is looked at now only adds to it
                var worst = t; worst.Score = worst.Deep = 0;
                foreach (var s in stands) { var one = t; Whole(girth, s, whose ?? s, j, bone, shoulder, upper, fore, longest, parts, hurt, other, best.Score, ref one); worst.Score = Math.Max(worst.Score, one.Score); worst.Deep = Math.Max(worst.Deep, one.Deep); if (worst.Score >= best.Score || (!other && worst.Deep > Fits)) break; }
                if (worst.Score < best.Score && (other || worst.Deep <= Fits)) best = worst;
            }
            return best.Score < limit;
        }

        // Judges it with the arm really there. held: the body that it lies on, holder: the one whose arm it is, mostly the same. j: to try it with. What is worse than most isn't looked at to the end.
        static void Whole(Girth girth, Joints held, Joints holder, Joints j, int bone, int shoulder, float upper, float fore, float longest, int[] parts, int hurt, bool other, float most, ref Try t)
        {
            var right = shoulder == Bones.RightShoulder; Judge(girth, held, holder, bone, shoulder, upper, fore, longest, parts, hurt, float.MaxValue, ref t); j.Set(holder.Pose); Lead(j, held, new Press { Bone = bone, At = t.Wrist, Turn = Turned(t.Fingers, t.Faces, right ? 1 : -1), Elbow = t.Elbow, Sees = Sees(held, holder) }, right);
            var roll = Math.Abs((j.Turned(shoulder + 1).Back * j.Turned(shoulder + 2)).AngleAbout(P3.Right)); t.Score += Math.Max(0, roll - 70) * 0.1f + Math.Max(0, roll - 100) * 0.5f; if (!other)
            {
                var folded = Folded(girth, j, shoulder); t.Score += Clips * Math.Max(0, folded - Soft); t.Deep = Math.Max(t.Deep, folded); if (t.Score >= most || hurt != -1) return;
                // All round the sleeve. Not where it holds the other arm: with two arms before the chest the only way left would be an elbow up at the chin, and they would go through each other on their way there.
                var sleeve = girth.Sleeved(j, shoulder + 1, parts); t.Score += Clips * Math.Max(0, sleeve - Math.Max(Soft, t.Arm)); t.Deep = Math.Max(t.Deep, sleeve); return;
            }
            // Close up, their own chest is in the way as well.
            var own = 0f; for (var i = 0; i < 3; i++) own = Math.Max(own, girth.Depth(j, Bones.Pelvis, P3.Mix(j.At(shoulder + 1), j.At(shoulder + 2), 0.4f + 0.3f * i)) + Fore); t.Score += 150 * own;
        }

        // How deep a forearm is in its own upper arm, when the elbow bends very far. Only from the middle on: nearer to the elbow the two always touch.
        static float Folded(Girth girth, Joints j, int shoulder)
        {
            var deep = -1f; for (var i = 4; i < Girth.Shares.Length; i++) deep = Math.Max(deep, girth.Depth(j, shoulder, P3.Mix(j.At(shoulder + 1), j.At(shoulder + 2), Girth.Shares[i])) + girth.Sleeve[i]); return deep;
        }

        // Whoever reaches for somebody else bends their chest towards them, and that much isn't known before. The hips stay as they are.
        static int Sees(Joints held, Joints holder) { return held == holder ? Bones.Spine3 : Bones.Pelvis; }

        // How well fingers can hold on to what the hand lies on, from 0 to 1. A sleeve is 9 cm thick from its middle and a trouser leg more, so no hand closes round them: there the fingers go across the limb and curve along it.
        // On the trunk it is an edge: the suit is there where the fingers begin, and 5 cm further on and 6 cm lower there is nothing any more. On the belly or the back it goes on there, and a helmet is too large and smooth.
        static float Grips(Girth girth, Joints j, int bone, int[] parts, Try t)
        {
            var on = Girth.Of(bone); if (bone == Bones.Head || on < 0) return 0; if (on != Bones.Pelvis) return 1 - Flinch.Smooth((Math.Abs(P3.Dot(t.Fingers, j.Body.From[on + 1].Unit)) - 0.3f) / 0.5f);
            P3 Below(float along, float down) => j.At(bone) + j.Turned(bone) * (t.Wrist + t.Fingers * along - t.Faces * (Skin + down)); var begins = Math.Abs(j.Body.From[Bones.RightHand + 4].X);
            if (girth.Depth(j, on, Below(begins, 0.015f)) < -0.01f) return 0; var under = Below(begins + 0.05f, 0.06f); if (girth.Depth(j, on, under) <= -0.3f || girth.Depth(j, on, Below(begins + 0.09f, 0)) <= -0.3f) return 0;   // there its map has ended, and nobody knows
            var deep = -1f; foreach (var part in parts) deep = Math.Max(deep, girth.Depth(j, part, under)); return Math.Max(0, Math.Min(1, -deep / 0.012f));
        }

        // How near two hands come to each other, from the wrist to the fingers' ends.
        static float Apart(P3 a, P3 along, P3 b, P3 other)
        {
            var least = float.MaxValue; for (var i = 0; i < 5; i++) for (var j = 0; j < 5; j++) least = Math.Min(least, (a + along * (0.02f + 0.036f * i) - b - other * (0.02f + 0.036f * j)).Length); return least;
        }

        // What an arm can run into: the trunk, both thighs, and an arm that is held in front. On another body, where bone is the one it lies on, it is whatever is near that place.
        static int[] Around(Girth girth, int? arm, Joints j, int bone, P3 at)
        {
            if (bone >= 0)
            {
                var spot = j.At(bone) + j.Turned(bone) * at; var near = Girth.Parts.Where(p => { P3 from = j.At(p), along = j.At(p + 1) - from; return p == Bones.Pelvis || (from + along * Math.Max(0, Math.Min(1, P3.Dot(spot - from, along) / P3.Dot(along, along))) - spot).Length < 0.5f; });
                return (girth.HasHelmet && (j.At(Bones.Head) - spot).Length < 0.6f ? near.Append(Bones.Head) : near).ToArray();
            }
            var parts = new List<int> { Bones.Pelvis, Bones.LeftHip, Bones.RightHip }; if (arm != null) { var first = arm == 4 ? Bones.RightShoulder : Bones.LeftShoulder; parts.Add(first); parts.Add(first + 1); } return parts.ToArray();
        }
        // The hand of the arm that is held, or -1. Gone: that arm has none any more.
        const int Gone = -2;
        static int Hurt(int bone) { return !Bones.IsArm(bone) ? -1 : Bones.Limb(bone) == 4 ? Bones.RightHand : Bones.LeftHand; }

        // How good it is, in centimetres of being wrong. 100 and more: it can't be done. j: the body it lies on, whose: the one it belongs to. What is worse than most isn't looked at to the end.
        static void Judge(Girth girth, Joints j, Joints whose, int bone, int shoulder, float upper, float fore, float longest, int[] parts, int hurt, float most, ref Try t)
        {
            t.Score = 1000; var turned = j.Turned(bone); P3 wrist = j.At(bone) + turned * t.Wrist, from = whose.At(shoulder), fingers = turned * t.Fingers, faces = turned * t.Faces, line = wrist - from; var far = line.Length; if (far > longest || far < Math.Abs(upper - fore) + 0.02f) return;
            line = line * (1 / far); var chest = whose.Turned(Sees(j, whose)); var bend = (chest * t.Elbow).Across(line); if (bend.Length < 0.05f) return; bend = bend.Unit;
            var cos = Math.Max(-1, Math.Min(1, (upper * upper + far * far - fore * fore) / (2 * upper * far))); var elbow = from + line * (upper * cos) + bend * (upper * (float)Math.Sqrt(1 - cos * cos)); float arm = -1, above = -1, hand = -1, stuck = 0; var thumb = P3.Cross(fingers, faces);
            // Across a limb the ball of the thumb is what goes in first.
            P3 root = wrist, ball = wrist; if (j != whose) { int side = shoulder == Bones.RightShoulder ? 1 : -1, first = shoulder + 2 + 13; P3 On(P3 from) => fingers * (from.X * side) + faces * from.Y + thumb * (from.Z * side); root += On(j.Body.From[first]); ball = root + On(j.Body.From[first + 1]) * 0.6f; }
            // An elbow above the shoulder, far behind the back or across the chest looks wrong, whatever it holds.
            var bent = (float)Math.Acos(Math.Max(-1, Math.Min(1, P3.Dot((wrist - elbow).Unit, fingers)))) * Q4.Degrees; var u = chest.Back * (elbow - from).Unit; var odd = 25 * Math.Max(0, u.Y + 0.35f) + 16 * Math.Max(0, -0.55f - u.Z) + 12 * Math.Max(0, (shoulder == Bones.RightShoulder ? -u.X : u.X) - 0.55f);
            t.Score = odd + t.Costs - t.Gains + (t.Beside ? Aside * 0.4f : Aside) * t.Off + 0.06f * Math.Max(0, bent - 20) + 0.5f * Math.Max(0, bent - 60); if (t.Score >= most) return;
            var own = j == whose;
            foreach (var part in parts)
            {
                for (var i = 0; i < Girth.Shares.Length; i += own ? 1 : 2) arm = Math.Max(arm, girth.Depth(j, part, P3.Mix(elbow, wrist, Girth.Shares[i])) + (own ? girth.Sleeve[i] : Padded)); if (own) { hand = Math.Max(hand, girth.Depth(j, part, wrist + fingers * 0.035f) + 0.03f); hand = Math.Max(hand, girth.Depth(j, part, wrist + fingers * 0.115f + thumb * (shoulder == Bones.RightShoulder ? 0.07f : -0.07f)) + 0.012f); }
                if (part == Bones.Pelvis) for (var i = 0; i < 2; i++) above = Math.Max(above, girth.Depth(j, part, P3.Mix(from, elbow, 0.65f + 0.3f * i)) + Upper);
                for (var i = -1; i <= 1; i += 2) { hand = Math.Max(hand, girth.Depth(j, part, wrist + fingers * 0.095f + thumb * (0.035f * i)) + 0.02f); hand = Math.Max(hand, girth.Depth(j, part, wrist + fingers * 0.165f + faces * 0.01f + thumb * (0.03f * i))); }
                if (j != whose) hand = Math.Max(hand, Math.Max(girth.Depth(j, part, root), girth.Depth(j, part, ball)) + Ball);
            }
            if (hurt >= 0)
            {
                // The hand of the arm that it holds, too.
                P3 theirs = j.At(hurt), palm = theirs + (theirs - j.At(hurt - 1)).Unit * Palm; for (var i = 0; i < 4; i++) arm = Math.Max(arm, 0.095f - (P3.Mix(elbow, wrist, 0.1f + 0.27f * i) - palm).Length);
                if (j != whose) foreach (var at in new[] { root, ball }) hand = Math.Max(hand, 0.045f + Ball - (theirs + (palm - theirs) * Math.Max(0, Math.Min(1, P3.Dot(at - theirs, palm - theirs) / (Palm * Palm))) - at).Length);
            }
            if (!own)
            {
                // The fingers bend back by 30 degrees at most (Close).
                var ends = -1f; var tips = wrist + fingers * (Knuckles + 0.06f * 0.87f) + faces * (0.06f * 0.5f); foreach (var part in parts) for (var i = -1; i <= 1; i += 2) ends = Math.Max(ends, girth.Depth(j, part, tips + thumb * (0.03f * i), true) + Gloved); t.Score += Stiff * Math.Max(0, ends); stuck = Math.Max(0, ends);
            }
            t.Arm = arm; t.Deep = Math.Max(Math.Max(arm, hand), above - 0.03f); t.Score += (own ? Clips * Math.Max(0, arm - Soft) : 400 * Math.Max(0, arm - 0.005f)) + 150 * Math.Max(0, above - 0.03f) + 150 * Math.Max(0, hand - 0.008f);
            if (t.Gains > 0) t.Score += t.Gains * Math.Max(0, Math.Min(1, Math.Max(stuck, Math.Max(Math.Max(arm - 0.005f, hand - 0.008f), above - 0.03f)) / 0.005f));
        }

        // In the T-pose the fingers point to the side and the palm down.
        static Q4 Turned(P3 fingers, P3 faces, int side)
        {
            var turn = Q4.Between(P3.Right * side, fingers); P3 palm = turn * -P3.Up, back = -faces; return (Q4.About(fingers, (float)Math.Atan2(P3.Dot(P3.Cross(palm, back), fingers), P3.Dot(palm, back)) * Q4.Degrees) * turn).Unit;
        }

        // Each finger bends until it touches the suit, and hangs half open where there is none. The thumb hangs down from a hand at rest, so it is lifted out of the suit.
        // On somebody else the fingers stay out of what is beside it as well, such as an arm before the chest. And the heel of the hand may be up: then they bend back from the knuckles as far as that.
        static void Close(Girth girth, Joints stands, Press press, bool right, bool other)
        {
            var body = stands.Body; int hand = right ? Bones.RightHand : Bones.LeftHand, side = right ? 1 : -1; var axis = P3.Cross(P3.Right * side, -P3.Up); var part = other && press.Bone == Bones.Head ? Bones.Head : Girth.Of(press.Bone); var turned = stands.Turned(press.Bone) * press.Turn; var wrist = stands.At(press.Bone) + stands.Turned(press.Bone) * press.At;
            var palm = wrist + turned * P3.Right * (side * Knuckles); var near = other && part != Bones.Head ? Around(girth, null, stands, press.Bone, press.At).Where(p => p == part || girth.Depth(stands, p, palm) > -0.15f).ToArray() : null; press.Fingers = new Q4[Bones.Fingers]; for (var i = 0; i < Bones.Fingers; i++) press.Fingers[i] = Q4.None;
            float before = 0, beforeMiddle = 0; var flat = new Q4[12];
            for (var f = 0; f < 4; f++)
            {
                float bend = 28, least = float.MaxValue; float widest = part == Bones.Head ? 50 : 78; for (var by = widest; by >= (other ? -30 : -14); by -= 4) { var deep = Deepest(by); if (by == widest && deep < (other ? 0.002f : -0.01f)) break; if (!other || (by <= 28 && deep < least)) { bend = by; least = deep; } if (deep <= 0.002f) { bend = by; least = deep; break; } }   // where none is clear, no fist: that would only go in somewhere else
                if (other && least == float.MaxValue) while (bend < 78 && Deepest(bend) > 0.002f) bend += 4;   // nothing under it, but something beside what the hand lies on
                for (var k = 0; k < 3; k++) flat[f * 3 + k] = press.Fingers[f * 3 + k] = Q4.About(axis, bend * Share(bend, k)); if (near != null) Wrap(f);
                float Deepest(float by)
                {
                    var at = wrist; var turn = turned; var most = -1f; for (var k = 0; k < 4; k++)
                    {
                        var joint = hand + 1 + f * 3 + k; at += turn * (k < 3 ? body.From[joint] : body.From[joint - 1] * 0.8f); if (k < 3) turn = turn * Q4.About(axis, by * Share(by, k)); if (k > 0) most = Math.Max(most, In(at));
                    }
                    return most;
                }
            }
            if (part == Bones.Pelvis && press.Wraps == 1) { flat.CopyTo(press.Fingers, 0); press.Wraps = 0; }   // a single one that is bent looks like a claw
            {
                var thumb = hand + 13; P3 way = body.From[thumb + 1] + body.From[thumb + 2], lifts = P3.Cross(way, P3.Up).Unit;
                for (var by = press.Wraps > 2 ? -45f : 0; by <= 60; by += 5)   // it closes from the other side when the fingers have something to hold
                {
                    press.Fingers[12] = Q4.About(lifts, by * 0.65f); press.Fingers[13] = Q4.About(lifts, by * 0.35f); var at = wrist + turned * body.From[thumb]; var turn = turned * press.Fingers[12]; var deep = -1f;
                    at += turn * body.From[thumb + 1]; turn = turn * press.Fingers[13]; deep = Math.Max(deep, In(at)); at += turn * body.From[thumb + 2]; deep = Math.Max(deep, In(at)); at += turn * body.From[thumb + 2]; if (Math.Max(deep, In(at)) <= 0.002f) break;
                }
            }

            // Round a limb or over an edge a finger bends in the knuckle and in its middle joint for itself, and the last one goes along with the middle one, as in any hand. Of all the ways that stay out of the suit
            // it takes the one that lies on it best, and rather as the finger beside it does. Round a limb the knuckle and the middle joint rather share it, or a straight finger stands off its bent knuckle. On the trunk, one that lies on it nearly as well when it is straight stays that way: there it would be a claw.
            void Wrap(int f)
            {
                var first = hand + 1 + f * 3; var from = wrist + turned * body.From[first]; var best = 0.05f; float knuckle = 0, middle = 0, end = 0; P3 joint = from, tip_ = from; { var turn = turned; for (var k = 0; k < 3; k++) { turn = turn * press.Fingers[f * 3 + k]; joint = tip_; tip_ += turn * (k < 2 ? body.From[first + 1 + k] : body.From[first + 2] * 0.8f); } }
                var off = part == Bones.Pelvis ? -In(tip_) - In(joint) : 1; if (off < Lifts) return; Look(-30, 80, 0, 96, 10); if (best >= Math.Min(0.05f, off - Lifts)) return;
                Look(knuckle - 5, knuckle + 5, Math.Max(0, middle - 5), middle + 5, 2.5f); press.Fingers[f * 3] = Q4.About(axis, knuckle); press.Fingers[f * 3 + 1] = Q4.About(axis, middle); press.Fingers[f * 3 + 2] = Q4.About(axis, middle * end); press.Wraps++; before = knuckle; beforeMiddle = middle;

                void Look(float least, float most, float leastMiddle, float mostMiddle, float step)
                {
                    for (var a = least; a <= most; a += step)
                    {
                        var turn = turned * Q4.About(axis, a); var one = from + turn * body.From[first + 1]; var ends = In(one); if (Math.Max(ends, In(P3.Mix(from, one, 0.5f))) > 0.002f) continue;
                        for (var b = leastMiddle; b <= mostMiddle; b += step)
                        {
                            var bent = turn * Q4.About(axis, b); var two = one + bent * body.From[first + 2]; var second = In(two); if (Math.Max(second, In(P3.Mix(one, two, 0.5f))) > 0.002f) continue;
                            foreach (var c in sFollows)
                            {
                                var tip = two + bent * Q4.About(axis, b * c) * body.From[first + 2] * 0.8f; var third = In(tip); if (Math.Max(third, In(P3.Mix(two, tip, 0.5f))) > 0.002f || third < -0.012f) continue;
                                var stands_ = -third - second - 0.5f * ends + (press.Wraps == 0 ? 0 : 0.0002f * (Math.Abs(a - before) + Math.Abs(b - beforeMiddle))) + (part == Bones.Pelvis ? 0 : 0.00015f * Math.Abs(a - b)); if (stands_ < best) { best = stands_; knuckle = a; middle = b; end = c; }
                            }
                        }
                    }
                }
            }
            float In(P3 at) { if (near == null) return girth.Depth(stands, part, at) + (other ? Gloved : Finger); var most = -1f; foreach (var p in near) most = Math.Max(most, girth.Depth(stands, p, at, true)); return most + Gloved; }
            float Share(float by, int k) { return other && by < 0 ? sBack[k] : sShare[k]; }
        }
        // A hand that lies on the trunk alone, in a pose that was made for two: index and middle finger bend as the ring finger does, and come up at the knuckle until they are no deeper in the suit than that one. Says by how many degrees, the index finger first.
        // girth: null when nobody knows the suit. Then they only lie like the ring finger.
        public const int Ring = 9; const float Steeper = 15;   // the ring finger's first joint among the 15 of a hand. And so many degrees a finger may stand above the one beside it, or their tips would be more than 6 cm apart
        public static float[] Beside(Girth girth, Joints stands, bool right)
        {
            var up = new float[2]; if (girth == null) return up; var hand = right ? Bones.RightHand : Bones.LeftHand; var bends = stands.Pose.Turn; Q4 first = bends[hand + 1 + Ring], second = bends[hand + 2 + Ring], third = bends[hand + 3 + Ring];
            float Deep(int which, float lifted) => Bent(stands.Body, hand, which, Lifted(right, lifted) * first, second, third).Max(p => girth.Depth(stands, Bones.Pelvis, stands.At(hand) + stands.Turned(hand) * p));
            var allowed = Math.Max(-Finger, Deep(Ring / 3, 0)); var beside = 0f; for (var finger = 1; finger >= 0; finger--) { var by = 0f; while (by < beside + Steeper && Deep(finger, by) > allowed) by++; up[finger] = beside = by; }
            return up;
        }
        public static Q4 Lifted(bool right, float by) => Q4.About(P3.Ahead * (right ? 1 : -1), by);

        // How far apart the tips of two fingers are that lie beside each other, at most, and without the thumb. Above 6 cm one of them stands off. For tests.
        public static float Gap(Skeleton body, BodyPose pose, bool right)
        {
            var hand = right ? Bones.RightHand : Bones.LeftHand; P3 Tip(int finger) { var joint = hand + 1 + finger * 3; return Bent(body, hand, finger, pose.Turn[joint], pose.Turn[joint + 1], pose.Turn[joint + 2])[2]; }
            P3 middle = Tip(1), ring = Tip(Ring / 3); return Math.Max((Tip(0) - middle).Length, Math.Max((middle - ring).Length, (ring - Tip(2)).Length));
        }

        // Where a finger's last two joints and its tip are when it bends like this, as the hand sees them. finger: 0 to 3 for index, middle, pinky and ring.
        static P3[] Bent(Skeleton body, int hand, int finger, Q4 first, Q4 second, Q4 third)
        {
            var joint = hand + 1 + finger * 3; var one = body.From[joint] + first * body.From[joint + 1]; var turn = first * second; var two = one + turn * body.From[joint + 2]; return new[] { one, two, two + turn * third * body.From[joint + 2] * 0.8f };
        }

        const float Lifts = 0.015f;   // so many metres, of its last two joints together, a straight finger may stay off the suit
        static readonly float[] sShare = { 0.55f, 0.9f, 0.6f }, sBack = { 1, 0.2f, 0.1f }; static readonly float[] sFollows = { 0.65f, 0.25f };   // the last one: how far a finger's end bends with its middle joint: by itself, and pressed against something
    }
}
