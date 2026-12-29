// What of the suit players see of themselves: the body without sleeves, helmet and chest plate, under the game's own arms.
// What is left out for the eyes' sake still throws its shadow. docs/design/player-rig.md, section 9, says how these rules were found.
using System.Collections.Generic;

namespace ShipCoop
{
    public static class OwnView
    {
        public const float Clear = 0.2f;    // metres around the eyes with nothing in it: the camera cuts things open that come nearer than 6 cm, and a lean brings them closer
        const int Main = 4000;              // points. A piece larger than this is the cloth itself, from collar to boots: only that is cut by distance, as its edge lies under other pieces

        // eyes: where they are in the resting suit. seen: what is drawn. cast: what only throws a shadow. skip: parts that need no new mesh, or null.
        public static void Take(BodyShape body, P3 eyes, out List<PartMesh> seen, out List<PartMesh> cast, bool[] skip = null)
        {
            var n = body.At.Length; var size = new int[body.Pieces]; var near = new bool[body.Pieces]; var close = new bool[n]; var gone = new bool[n];
            for (var i = 0; i < n; i++)
            {
                size[body.Piece[i]]++;
                close[i] = (body.At[i] - eyes).Length < Clear; if (close[i]) near[body.Piece[i]] = true;
                // The game's own arms stay, with their shadow. So does its helmet's shadow.
                // A little more than half: the edge of a cut arm follows the arm and the trunk exactly the same, and rounding would leave out single points of it.
                var lost = 0f; for (var k = i * 4; k < i * 4 + 4; k++) if (Bones.IsArm(body.Skin.Bone[k]) || body.Skin.Bone[k] == Bones.Head) lost += body.Skin.Weight[k];
                gone[i] = lost > 0.51f || body.Under[i] == BodyShape.Inner;   // the lining is for who looks in from outside. From up here one would look at it through the collar
            }
            // Which pieces are drawn, so that the cloth is only left out where a pad that is drawn covers it.
            var shown = new bool[body.Pieces]; var dark = new bool[body.Pieces];
            foreach (var p in body.Parts) for (var t = p.First; t < p.First + p.Count && p.Kind != SuitPart.Patch; t++)   // a patch goes with the piece that it is on
            {
                var i = body.Tri[t]; var piece = body.Piece[i];
                if (p.Kind == SuitPart.Plate || p.Kind == SuitPart.Pack) dark[piece] = true;
                else if (p.Kind != SuitPart.Helmet && p.Kind != SuitPart.Gloves && !gone[i]) { if (near[piece] && size[piece] <= Main) dark[piece] = true; else shown[piece] = true; }
            }

            seen = new List<PartMesh>(); cast = new List<PartMesh>();
            for (var p = 0; p < body.Parts.Length; p++)
            {
                var kind = body.Parts[p].Kind; if (kind == SuitPart.Helmet || kind == SuitPart.Gloves || (skip != null && p < skip.Length && skip[p])) continue;
                var m = body.Take(p, t => shown[body.Piece[body.Tri[t]]] && Whole(body, t, gone, close) && !body.Hidden(t, shown)); if (m != null) seen.Add(m);
                // Also the shadow of the collar, which is only left out because it is so near.
                m = body.Take(p, t => Whole(body, t, gone, null) && (dark[body.Piece[body.Tri[t]]] || (shown[body.Piece[body.Tri[t]]] && !Whole(body, t, gone, close)))); if (m != null) cast.Add(m);
            }
        }

        static bool Whole(BodyShape body, int triangle, bool[] gone, bool[] close)
        {
            for (var k = 0; k < 3; k++) { var i = body.Tri[triangle + k]; if (gone[i] || (close != null && close[i])) return false; }
            return true;
        }
    }
}
