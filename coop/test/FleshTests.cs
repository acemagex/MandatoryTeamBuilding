// Tests what the ends of a cut show, without the game.
using System;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("flesh")]
        static void FleshTests()
        {
            Test("the plain end has a bone in the middle, red around it and a dark rim, and muscle is only red", FleshPicture);
            Test("an end lies on the picture with its bone in the middle, however it is divided", FleshOnEnd);
            Test("a cut suit shows ends, and a hole shows muscle", FleshOnSuit);
        }

        // Where on the plain end a place of the picture lies: 0 to 1, or outside of that when it isn't on it.
        static (float X, float Y) OnPlain(float u, float v) { Tissues.Plain(0, 0, out var left, out var low); Tissues.Plain(1, 1, out var right, out var high); return ((u - left) / (right - left), (v - low) / (high - low)); }

        static void FleshPicture()
        {
            var painted = Tissues.Paint(); Func<float, float, int> dot = (u, v) => (int)(v * Tissues.High) * Tissues.Wide + (int)(u * Tissues.Wide);
            Func<float, float, int> end = (x, y) => { Tissues.Plain(x, y, out var u, out var v); return dot(u, v); }, meat = (x, y) => { Tissues.Place(Tissue.Muscle, x, y, out var u, out var v); return dot(u, v); };
            Func<int, int[]> at = i => Enumerable.Range(0, 3).Select(k => (int)painted.Color[i * 3 + k]).ToArray(); Func<int, bool> red = i => { var c = at(i); return c[0] > 1.4f * c[1] && c[0] > 1.4f * c[2]; };
            var b = at(end(0.58f, 0.5f)); Check(b[0] > 170 && b[1] > 130, "bone: " + string.Join(" ", b)); Check(at(end(0.01f, 0.01f)).All(c => c < 40), "the lining");
            for (var i = 0; i < 40; i++) { var turn = i * Math.PI / 20; Check(red(end(0.5f + 0.25f * (float)Math.Cos(turn), 0.5f + 0.25f * (float)Math.Sin(turn))), "red all around, " + i); }
            for (var y = 0.01f; y < 1; y += 0.015f) for (var x = 0.01f; x < 1; x += 0.015f) Check(red(meat(x, y)), "muscle at " + x + " " + y);
            // Wet flesh glints here and there: it leans every way, no way more than others, and never lies flat all over.
            foreach (var on in new[] { end, meat })
            {
                var leans = new double[3]; var n = 0;
                for (var y = 0.004f; y < 1; y += 0.006f) for (var x = 0.004f; x < 1; x += 0.006f) { var i = on(x, y) * 4; double p = painted.Bumps[i] / 127.5 - 1, q = painted.Bumps[i + 1] / 127.5 - 1, z = painted.Bumps[i + 2] / 127.5 - 1; leans[0] += p; leans[1] += q; leans[2] += Math.Acos(Math.Min(1, z)) * 180 / Math.PI; n++; }
                Check(Math.Abs(leans[0] / n) < 0.02 && Math.Abs(leans[1] / n) < 0.02 && leans[2] / n > 5 && leans[2] / n < 25, "it leans by " + (leans[2] / n).ToString("F1") + " degrees on average");
            }
            for (var i = 0; i < Tissues.Wide * Tissues.High; i++) Check(painted.Wet[i * 4] == 0 && painted.Wet[i * 4 + 1] == 255, "no metal and no shade"); Check(painted.Wet[meat(0.5f, 0.5f) * 4 + 3] > 200, "muscle is wet");
        }

        static void FleshOnEnd()
        {
            var random = new Random(8);
            for (var n = 0; n < 50; n++)
            {
                P3 normal = Any(random).Unit, u = P3.Cross(normal, Math.Abs(normal.X) < 0.8f ? P3.Right : P3.Up).Unit, v = P3.Cross(normal, u), c = Any(random); var wide = 0.03f + 0.1f * (float)random.NextDouble();
                var lid = Enumerable.Range(0, 24).Select(i => c + u * (wide * (float)Math.Cos(i * Math.PI / 12)) + v * (0.05f * (float)Math.Sin(i * Math.PI / 12))).ToList(); var middle = c + u * (wide * 0.2f); lid.Add(middle); lid.Add(P3.Mix(lid[3], lid[17], 0.3f));
                var uv = new float[lid.Count * 2]; Flesh.OnEnd(lid, normal, middle, uv, Enumerable.Range(0, lid.Count).ToArray());
                for (var i = 0; i < lid.Count; i++) { var on = OnPlain(uv[i * 2], uv[i * 2 + 1]); Check(on.X >= 0 && on.X <= 1 && on.Y >= 0 && on.Y <= 1, "inside its tile"); }
                var hub = OnPlain(uv[24 * 2], uv[24 * 2 + 1]); Near(hub.X, 0.5, 2e-3, "the bone"); Near(hub.Y, 0.5, 1e-3, "the bone's height"); for (var k = 0; k < 2; k++) Near(uv[25 * 2 + k], uv[3 * 2 + k] + (uv[17 * 2 + k] - uv[3 * 2 + k]) * 0.3f, 1e-3, "a straight rule");
            }
            var few = new float[2]; Flesh.OnEnd(new[] { P3.Up }, P3.Up, null, few, new[] { 0 }); Check(!float.IsNaN(few[0]) && !float.IsInfinity(few[1]), "a single point");
        }

        static void FleshOnSuit()
        {
            var body = Person(); var suit = Handed(); int bone = Bones.RightElbow; P3 a = body.SkinAt[bone], b = body.SkinAt[Bones.RightHand]; var normal = body.SkinTurned[bone].Back * (b - a).Unit; var middle = body.SkinTurned[bone].Back * ((b - a) * 0.5f);
            foreach (var hole in new[] { false, true })
            {
                var made = hole ? new[] { Wound.Hole(body, suit, bone, middle + body.SkinTurned[bone].Back * P3.Ahead, body.SkinTurned[bone].Back * -P3.Ahead, 0.015f) } : Wound.Off(body, suit, bone, normal, P3.Dot(middle, normal)); Check(made != null && made.All(m => m != null), "made, hole " + hole);
                foreach (var m in made)
                {
                    var s = m.Shape; var ends = Enumerable.Range(0, s.At.Length).Where(i => s.Piece[i] == suit.Pieces).ToArray(); Check(ends.Length > 3, "an end, hole " + hole); var flat = ends.Where(i => s.Under[i] < 0).ToArray();
                    if (hole) { Check(ends.All(i => Tissues.At(s.Uv[i * 2], s.Uv[i * 2 + 1]) == Tissue.Muscle), "a hole shows muscle"); continue; }
                    var on = flat.Select(i => OnPlain(s.Uv[i * 2], s.Uv[i * 2 + 1])).ToArray(); Check(on.All(o => o.X >= -1e-4f && o.X <= 1.0001f && o.Y >= -1e-4f && o.Y <= 1.0001f), "an end shows an end"); float wide = on.Max(o => o.X) - on.Min(o => o.X), high = on.Max(o => o.Y) - on.Min(o => o.Y);
                    Check(wide > 0.7f && high > 0.7f, "out to the rim: " + wide.ToString("F2") + " " + high.ToString("F2"));
                }
            }
        }
    }
}
