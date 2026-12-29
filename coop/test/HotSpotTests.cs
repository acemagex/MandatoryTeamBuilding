// Offline tests of the spot that a stinger heats: which part of the suit glows, and how.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("glow")]
        static void GlowGroup()
        {
            Test("the glow is on the surface where the beam goes in, and as wide as it should be", HotSpotTests.OnSurface);
            Test("it goes around a bend, and never comes out on the other side of an arm", HotSpotTests.Bends);
            Test("the outermost layer of the suit has it, as nobody sees what is under that", HotSpotTests.Layers);
            Test("the layer that the beam met has it, whatever lies over that, and never the lining", HotSpotTests.Exactly);
            Test("the limb that is hit has it, and not the one beside it", HotSpotTests.Neighbours);
            Test("a beam that passes by the suit's edge lights what is nearest, and none lights nothing", HotSpotTests.Beside);
            Test("around a hole the edge glows, and nothing behind it", HotSpotTests.Edge);
            Test("a spot that creeps lies on the same piece of the suit as one that is made there", HotSpotTests.Creeps);
            Test("the quick search of a suit finds what a slow one finds", HotSpotTests.Quick);
            Test("the hotter it is, the brighter and the less red", HotSpotTests.Colors);
            Test("whoever is heated is warned at once, more and more, and less as soon as the beam is off", HotSpotTests.Warns);
            Test("the view glows the most on the side that the beam comes from", HotSpotTests.Sides);
        }
    }

    static class HotSpotTests
    {
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

        // An arm along Y, open at both ends: 40 cm long, with a corner about every 7 mm.
        const float Thick = 0.05f; const int Rings = 60, Corners = 44;
        sealed class Surface { public List<P3> At = new List<P3>(), Out = new List<P3>(); public List<int> Tri = new List<int>(); }

        static Surface Arm(float thick = Thick, float aside = 0, Surface into = null)
        {
            var s = into ?? new Surface(); var first = s.At.Count;
            for (var j = 0; j <= Rings; j++) for (var i = 0; i < Corners; i++) { var a = 2 * Math.PI * i / Corners; var way = new P3((float)Math.Cos(a), 0, (float)Math.Sin(a)); s.At.Add(way * thick + new P3(aside, 0.4f * j / Rings - 0.2f, 0)); s.Out.Add(way); }
            for (var j = 0; j < Rings; j++) for (var i = 0; i < Corners; i++) { int a = first + j * Corners + i, b = first + j * Corners + (i + 1) % Corners; s.Tri.AddRange(new[] { a, a + Corners, b, b, a + Corners, b + Corners }); }
            return s;
        }

        static SpotMap Map(Surface s) => new SpotMap(s.At.ToArray(), s.Out.ToArray(), s.Tri.ToArray());
        static SpotShape On(Surface s, P3 place, P3 way, float radius) => SpotShape.On(Map(s), place, way, radius);
        static float Off(SpotShape spot, P3 place) { spot.InPicture(place, out var x, out var y); x -= 0.5f; y -= 0.5f; return (float)Math.Sqrt(x * x + y * y) * 2; }   // 1 at the edge
        static IEnumerable<int> Kept(Surface s, SpotShape spot) => spot.Keep.SelectMany(t => new[] { s.Tri[t], s.Tri[t + 1], s.Tri[t + 2] }).Distinct();

        public static void Quick()
        {
            var s = Arm(); Arm(0.09f, 0.3f, s); var map = Map(s); var random = new Random(5); Func<P3> any = () => new P3((float)random.NextDouble() * 0.6f - 0.1f, (float)random.NextDouble() * 0.5f - 0.25f, (float)random.NextDouble() * 0.3f - 0.15f);
            for (var n = 0; n < 200; n++)
            {
                P3 one = any(), other = any(); var found = map.Between(one, other); var has = new HashSet<int>(found); Check(has.Count == found.Count && found.SequenceEqual(found.OrderBy(t => t)), "a triangle comes twice, or out of its order");
                for (var t = 0; t < s.Tri.Count; t += 3)
                {
                    var c = new[] { s.At[s.Tri[t]], s.At[s.Tri[t + 1]], s.At[s.Tri[t + 2]] }; Func<Func<P3, float>, float, bool> beside = (of, more) => c.Max(of) < Math.Min(of(one), of(other)) - more || c.Min(of) > Math.Max(of(one), of(other)) + more;
                    if (has.Contains(t)) Check(!beside(a => a.X, 0.002f) && !beside(a => a.Y, 0.002f) && !beside(a => a.Z, 0.002f), "a triangle beside the box was found");
                    else Check(beside(a => a.X, 0) || beside(a => a.Y, 0) || beside(a => a.Z, 0), "a triangle in the box wasn't found");
                }
            }
        }

        public static void OnSurface()
        {
            var s = Arm(); var way = new P3(1, 0.3f, 0.2f).Unit;
            foreach (var deep in new[] { -0.03f, 0, 0.02f })   // the shapes that a beam meets don't lie on the suit exactly
            {
                var spot = On(s, new P3(Thick, 0.04f, 0) + way * deep, way, 0.035f); Check(spot != null, "nothing glows");
                Check(Math.Abs(new P3(spot.Middle.X, 0, spot.Middle.Z).Length - Thick) < 0.001f, "it isn't on the surface: " + spot.Middle);
                Check((spot.Middle - new P3(Thick, 0.04f, 0)).Length < 0.02f, "it is somewhere else: " + spot.Middle);
                for (var i = 0; i < s.At.Count; i++) if ((s.At[i] - spot.Middle).Length < 0.034f && P3.Dot(s.Out[i], spot.Facing) > 0) Check(Kept(s, spot).Contains(i), "a point within the spot is left out");
                foreach (var i in Kept(s, spot)) { var far = (s.At[i] - spot.Middle).Length; Check(far < 0.06f, "it reaches too far"); Check(Math.Abs(Off(spot, s.At[i]) - far / 0.035f) < 0.01f, "the picture lies wrong: " + Off(spot, s.At[i]) + " at " + far); }
            }
        }

        public static void Bends()
        {
            var thin = Arm(0.012f);   // a finger, thinner than the spot is wide
            var spot = On(thin, new P3(0.012f, 0, 0), P3.Right, 0.035f); Check(spot != null && spot.Keep.Count > 20, "nothing glows");
            foreach (var i in Kept(thin, spot)) Check(thin.Out[i].X > -0.45f, "it comes out on the other side");
        }

        public static void Layers()
        {
            foreach (var plate in new[] { 0.06f, 0.1f, 0.14f })   // a plate in front of the cloth. A beam's place is on neither: 3 cm inside the cloth, as on the chest
            {
                var s = Arm(); var cloth = s.At.Count; Arm(plate, 0, s); var spot = On(s, new P3(Thick - 0.03f, 0.002f, 0.001f), P3.Right, 0.035f);   // beside a corner of the surface: rounding could miss all that meets there
                Check(Math.Abs(spot.Middle.X - plate) < 0.001f, "it is under the plate: " + spot.Middle);
                if (plate > 0.09f) Check(Kept(s, spot).All(i => i >= cloth), "the cloth behind the plate glows as well");
            }
            var far = Arm(); Arm(0.25f, 0, far); Check(Math.Abs(On(far, new P3(Thick, 0.002f, 0.001f), P3.Right, 0.035f).Middle.X - Thick) < 0.001f, "something 20 cm away has it");
        }

        public static void Exactly()
        {
            foreach (var plate in new[] { 0.06f, 0.1f, 0.14f }) foreach (var on in new[] { Thick, plate })   // a beam's place is right on one of the two, or a little under it
            {
                var s = Arm(); Arm(plate, 0, s); foreach (var under in new[] { 0, 0.004f }) { var spot = On(s, new P3(on - under, 0.002f, 0.001f), P3.Right, 0.035f); Check(Math.Abs(spot.Middle.X - on) < 0.001f, "the beam met the surface at " + on + ", and it glows at " + spot.Middle); }
            }
            // The same cloth once more 1.5 mm further in, facing inwards.
            var lined = Arm(); var cloth = lined.At.Count; Arm(Thick - 0.0015f, 0, lined); for (var i = cloth; i < lined.At.Count; i++) lined.Out[i] = -lined.Out[i];
            foreach (var under in new[] { 0, 0.0015f, 0.004f }) { var spot = On(lined, new P3(Thick - under, 0.002f, 0.001f), P3.Right, 0.035f); Check(spot.Facing.X > 0.9f && Math.Abs(spot.Middle.X - Thick) < 0.001f, under + " m under the cloth the lining has it: " + spot.Middle); }
        }

        public static void Neighbours()
        {
            var s = Arm(); var other = Arm(Thick, 0.13f, s);   // another arm beside it, 3 cm away: the beam comes through both
            var map = Map(other); Func<int, bool> first = t => map.Tri[t] < map.At.Length / 2;
            var spot = SpotShape.On(map, new P3(Thick, 0.002f, 0.001f), P3.Right, 0.025f, 0, null, first); Check(Math.Abs(spot.Middle.X - Thick) < 0.002f, "on the wrong arm: " + spot.Middle);
            spot = SpotShape.On(map, new P3(0.13f + Thick, 0.002f, 0.001f), P3.Right, 0.025f, 0, null, t => !first(t)); Check(Math.Abs(spot.Middle.X - 0.13f - Thick) < 0.002f, "on the wrong arm: " + spot.Middle);
            spot = SpotShape.On(map, new P3(Thick, 0.002f, 0.001f), P3.Right, 0.025f, 0, t => !first(t), first); Check(spot.Middle.X > 0.07f && spot.Keep.All(t => !first(t)), "on an arm that isn't drawn: " + spot.Middle);
        }

        public static void Beside()
        {
            var s = Arm(); var spot = On(s, new P3(0.02f, 0.21f, 0.05f), P3.Right, 0.035f); Check(spot != null && spot.Keep.Count > 0 && spot.Middle.Y < 0.2001f, "nothing glows beside the end");
            Check(On(s, new P3(3, 0, 0), P3.Right, 0.035f) == null, "something glows 3 m away");
            Check(On(new Surface(), new P3(), P3.Right, 0.035f) == null, "something glows without a suit");
        }

        public static void Edge()
        {
            var s = Arm(); var before = On(s, new P3(Thick, 0, 0), P3.Right, 0.04f); var cut = new Surface { At = s.At, Out = s.Out };
            for (var t = 0; t < s.Tri.Count; t += 3) { var a = s.At[s.Tri[t]]; if (Math.Sqrt(a.Y * a.Y + a.Z * a.Z) > 0.022) cut.Tri.AddRange(s.Tri.Skip(t).Take(3)); }   // right through, both sides
            var spot = SpotShape.Around(Map(cut), before.Middle, before.Facing, 0.04f);
            Check(spot.Keep.Count > 20 && spot.Keep.Count < before.Keep.Count, spot.Keep.Count + " of " + before.Keep.Count + " triangles");
            foreach (var i in Kept(cut, spot)) Check(cut.At[i].X > 0, "the other end of the hole glows too");
        }

        public static void Creeps()
        {
            var s = Arm(); const float wide = 0.035f, spare = 0.02f; var spot = SpotShape.On(Map(s), new P3(Thick, 0, 0), P3.Right, wide, spare);
            Check(spot.Keep.Count > On(s, new P3(Thick, 0, 0), P3.Right, wide).Keep.Count, "it has no more of the suit");
            spot.InPicture(spot.Middle, out var x, out var y); Check(Math.Abs(x - 0.5f) < 1e-4f && Math.Abs(y - 0.5f) < 1e-4f, "the middle isn't in the middle");
            var kept = new HashSet<int>(Kept(s, spot));
            foreach (var to in new[] { new P3(Thick, 0.019f, 0), new P3(Thick * (float)Math.Cos(0.38), 0, Thick * (float)Math.Sin(0.38)), new P3(Thick * (float)Math.Cos(-0.25), -0.012f, Thick * (float)Math.Sin(-0.25)) })   // along the arm, around it, and both
            {
                spot.InPicture(to, out x, out y);
                for (var i = 0; i < s.At.Count; i++)
                {
                    var far = (s.At[i] - to).Length; if (far >= wide - 0.001f || P3.Dot(s.Out[i], spot.Facing) <= 0) continue;
                    Check(kept.Contains(i), "a part of it is beside its piece, at " + s.At[i]);
                    spot.InPicture(s.At[i], out var px, out var py); float dx = px - x, dy = py - y; var off = Math.Sqrt(dx * dx + dy * dy) * 2 * wide; Check(Math.Abs(off - far) < 0.004, "the picture says " + off + " m, and it is " + far);
                }
            }
        }

        public static void Warns()
        {
            var sign = new HeatSign(); Check(!sign.Shows && sign.Loud == 0 && sign.Bright == 0, "it warns of nothing");
            sign.Step(0.15f, true, 0.016f); Check(sign.Shows && sign.Loud > 0.1f && sign.Loud < 0.4f && sign.Bright > 0.2f, "the first moment: " + sign.Loud + ", " + sign.Bright);   // the first word of it comes 0.1 to 0.2 s late
            float loud = sign.Loud, bright = sign.Bright, size = sign.Size;
            for (var heat = 0.17f; heat <= 1; heat += 0.016f) { sign.Step(heat, true, 0.016f); Check(sign.Loud > loud && sign.Bright > bright && sign.Size > size, "it doesn't grow at " + heat); loud = sign.Loud; bright = sign.Bright; size = sign.Size; }
            Check(loud > 0.95f && loud <= 1 && bright > 0.95f && bright <= 1, "at the end: " + loud + ", " + bright);
            sign.Step(0.98f, false, 0.016f); Check(sign.Loud > 0.7f * loud, "it breaks off");
            for (var i = 0; i < 12; i++) sign.Step(0.9f, false, 0.016f);
            Check(sign.Loud < 0.4f && sign.Bright < 0.5f && sign.Shows, "out of the beam it is as loud: " + sign.Loud);
            sign.Step(0, false, 0.016f); Check(!sign.Shows && sign.Loud == 0 && sign.Bright == 0, "cold, and it still warns");
            foreach (var odd in new[] { float.NaN, -1, 9 }) { sign.Step(odd, true, float.NaN); Check(sign.Loud >= 0 && sign.Loud <= 1 && sign.Bright >= 0 && sign.Bright <= 1, "at " + odd); }
        }

        public static void Sides()
        {
            HeatSign.Edges(P3.Right * 4, out var left, out var right, out var top, out var bottom); Check(right > 0.99f && left < 0.5f && top < 0.5f && bottom < 0.5f, "from the right");
            HeatSign.Edges(-P3.Up, out left, out right, out top, out bottom); Check(bottom > 0.99f && left < 0.5f && right < 0.5f && top < 0.5f, "from below");
            HeatSign.Edges(-P3.Ahead, out left, out right, out top, out bottom); Check(bottom > 0.99f && left > 0.99f && right > 0.99f && top < 0.5f, "from behind");
            foreach (var none in new[] { new P3(), P3.Ahead }) { HeatSign.Edges(none, out left, out right, out top, out bottom); Check(left == right && right == top && top == bottom && left > 0.3f, "from ahead, or nobody knows"); }
        }

        public static void Colors()
        {
            float red = -1, share = -1, wide = 0;
            for (var heat = 0f; heat <= 1; heat += 0.05f)
            {
                Glow.Color(heat, out var r, out var g, out var b); Check(r > red && g <= r && b <= g, "at " + heat + ": " + r + " " + g + " " + b);
                if (r > 0) { Check(g / r > share, "it doesn't get less red at " + heat); share = g / r; }
                red = r; Check(Glow.Size(heat) > wide && Glow.Size(heat) <= 1, "its size at " + heat); wide = Glow.Size(heat);
            }
            Glow.Color(0, out var none, out _, out _); Check(none == 0, "it glows when it is cold");
            foreach (var odd in new[] { float.NaN, -1, 7, float.PositiveInfinity }) { Glow.Color(odd, out var r, out _, out _); Check(r >= 0 && r <= 1, "at " + odd + ": " + r); }
            float last = 2; for (var off = 0f; off <= 1; off += 0.1f) { Glow.Picture(off, out var r, out var g, out var b); Check(r < last && g <= r && b <= r, "the picture at " + off); last = r; }
            Glow.Picture(1, out var edge, out _, out _); Check(edge == 0, "its edge can be seen");
        }
    }
}
