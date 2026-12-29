// What a splitsaw leaves on somebody, without the game: how hot a cut still is, and how a spray of sparks is made thinner. SawMarks.cs draws it.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    public static class CutHeat
    {
        // How much of its light a cut has left, from 0 to 1, as the game works it out for a cut part of the ship (CutFaceJob). age, lasts: seconds. falloff: the game's curve over that time, from 0 to 1.
        public static float Left(float age, float lasts, Func<float, float> falloff)
        {
            if (!(age >= 0 && age <= lasts) || lasts <= 0) return 0;   // also what was never hot: that is an age without end
            var left = falloff(age / lasts); return left > 0 ? Math.Min(1, left) : 0;
        }

        // A cut is made: what it has laid open is hot from now on. old: how many parts the suit had before, as the new ones come after those.
        public static void Light(Skeleton body, IList<Wounded> made, int old, float since)
        {
            foreach (var piece in made) for (var p = old; p < piece.Shape.Parts.Length; p++) { var end = piece.Shape.Parts[p]; end.Since = since; if (since > ShapePart.Cold) Place(body, piece.Shape, end); }
        }

        // The middle of its corners, on the bone that the most of it hangs on. Each counts for as much as it hangs on that one: a cut through the waist can go through an arm beside it, and on the resting suit that arm is far away.
        static void Place(Skeleton body, BodyShape suit, ShapePart end)
        {
            if (end.Count == 0) return;
            var skin = suit.Skin; var holds = new float[Bones.All]; var sum = new P3(); var most = 0;
            for (var t = end.First; t < end.First + end.Count; t++) for (var k = 0; k < 4; k++) { var on = suit.Tri[t] * 4 + k; holds[skin.Bone[on]] += skin.Weight[on]; }
            for (var b = 1; b < holds.Length; b++) if (holds[b] > holds[most]) most = b;
            for (var t = end.First; t < end.First + end.Count; t++) for (var k = 0; k < 4; k++) { var on = suit.Tri[t] * 4 + k; if (skin.Bone[on] == most) sum += suit.At[suit.Tri[t]] * skin.Weight[on]; }
            end.Bone = most; end.Middle = body.SkinTurned[most].Back * (sum * (1 / holds[most]) - body.SkinAt[most]);
        }
    }

    // The game's sparks have no number for how many there are. So they are switched on and off, from frame to frame, and are on for this share of the time. The first frame has them, as a beam may be through an arm in two or three.
    public sealed class Thinned
    {
        float mAll, mOn;

        public void Begin() { mAll = mOn = 0; }

        // Whether they are on in this frame, which is so many seconds long.
        public bool Next(float share, float seconds)
        {
            mAll += seconds; if (mOn >= share * mAll) return false;
            mOn += seconds; return true;
        }
    }
}
