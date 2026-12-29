// What a cut lays open, as pictures for the owner: the plain end that shows at once beside the true section of a skeleton, at eight places, straight and at 45 degrees. build.ps1 -Bench -Inside.
// It also says how long that takes and how many points it makes. The light is that of a lamp at the eye, with the same maps as the game's shader gets; the game's own light will differ.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Bench
    {
        const int CellSize = 480, Finer = 2, Margin = 34;   // Finer: dots drawn for each one that is kept, along each side

        static void Sections(BodyShape suit)
        {
            var clock = Stopwatch.StartNew(); var fresh = Tissues.Paint(); Say("the picture with a tile for each tissue", clock);
            clock.Restart(); var body = new Anatomy(sBody); Say("the skeleton, " + body.Forms.Count + " shapes", clock); Atlas(fresh);
            var standing = Pose("standing"); standing.All(out var at, out var turned); var bend = new Bend(standing); P3 up = P3.Up, slanted = new P3(0, 1, 1).Unit;
            Func<Section> stand = () => new Section(body, at, turned), lie = () => new Section(body, sBody.SkinAt, sBody.SkinTurned); Section stood = stand(), bare = new Section(body, at, turned, false), rest = lie();   // a new one for each time, as one remembers the last ends
            Console.WriteLine("ends of cuts, on one thread (the cut itself; the section of both halves; points of the largest end before and after):");

            var trunk = new Sheet(4, "at once", "straight", "at 45 degrees", "straight, without organs");
            // A cut above the eyes takes nothing off, so the head's lies just below them.
            foreach (var (name, place, near) in new[] { ("waist", at[Bones.Spine1] + up * 0.035f, 0.23f), ("chest", at[Bones.Spine2] + up * 0.05f, 0.27f), ("neck", at[Bones.Neck1], 0.19f), ("head", standing.Eyes - up * 0.004f, 0.17f) })
            {
                Func<P3, Wounded[]> cut = normal => Wound.InTwo(sBody, suit, standing.Pose, normal, P3.Dot(place, normal)); Func<P3, P3> from = normal => (normal * 0.85f + P3.Ahead * 0.5f).Unit;
                trunk.Row(name); trunk.Near = near; trunk.Show(cut(up), 1, null, up, place, bend, fresh, from(up), 1);
                trunk.Show(Timed(name, () => cut(up), up, P3.Dot(place, up), stand, bend), 1, stood, up, place, bend, fresh, from(up), 1); trunk.Show(Timed(name + ", 45 degrees", () => cut(slanted), slanted, P3.Dot(place, slanted), stand, bend), 1, stood, slanted, place, bend, fresh, from(slanted), 1);
                trunk.Show(cut(up), 1, bare, up, place, bend, fresh, from(up), 1);
            }
            trunk.Save("inside-trunk.png");

            // A limb comes off the resting suit, and is drawn on somebody who stands.
            var limbs = new Sheet(4, "at once", "straight", "at 45 degrees", "straight, from further away");
            foreach (var (name, bone, part) in new[] { ("upper arm", Bones.RightShoulder, 0.55f), ("forearm", Bones.RightElbow, 0.5f), ("thigh", Bones.RightHip, 0.5f), ("shin", Bones.RightKnee, 0.45f) })
            {
                P3 joint = sBody.SkinAt[bone], along = (sBody.SkinAt[bone + 1] - joint).Unit, place = P3.Mix(joint, sBody.SkinAt[bone + 1], part), lean = Q4.About(P3.Cross(along, P3.Ahead).Unit, 45) * along; var back = sBody.SkinTurned[bone].Back;
                Func<P3, Wounded[]> cut = normal => Wound.Off(sBody, suit, bone, back * normal, P3.Dot(place - joint, normal)); Func<P3, P3> from = normal => { var way = turned[bone] * (back * normal); return (way * 0.85f + P3.Ahead * 0.35f + P3.Right * 0.25f).Unit; };
                limbs.Row(name); limbs.Show(cut(along), 1, null, along, place, bend, fresh, from(along), 1);
                limbs.Show(Timed(name, () => cut(along), along, P3.Dot(place, along), lie, null), 1, rest, along, place, bend, fresh, from(along), 1, true); limbs.Show(Timed(name + ", 45 degrees", () => cut(lean), lean, P3.Dot(place, lean), lie, null), 1, rest, lean, place, bend, fresh, from(lean), 1, true);
                limbs.Show(cut(along), 1, rest, along, place, bend, fresh, from(along), 3.2f, true);
            }
            limbs.Save("inside-limbs.png");
        }

        // The second time counts: the first one also compiles the code.
        static Wounded[] Timed(string what, Func<Wounded[]> cut, P3 normal, float away, Func<Section> make, Bend bend)
        {
            Wounded[] made = null; double first = 0, second = 0; int before = 0, after = 0; var clock = new Stopwatch();
            for (var turn = 0; turn < 2; turn++)
            {
                clock.Restart(); made = cut(); first = clock.Elapsed.TotalMilliseconds; if (made == null) { Console.WriteLine("  " + what + ": MISSED"); return null; }
                clock.Restart(); var by = make(); before = after = 0; foreach (var one in made) { var part = End(one.Shape); if (part < 0) continue; before = Math.Max(before, one.Shape.Take(part, null).At.Length); after = Math.Max(after, by.Into(one.Shape, part, normal, away, bend).Take(part, null).At.Length); } second = clock.Elapsed.TotalMilliseconds;
            }
            Console.WriteLine("  " + what + ": " + first.ToString("F0") + " ms, " + second.ToString("F0") + " ms, " + before + " to " + after); return made;
        }

        // The part that the last cut has laid open.
        static int End(BodyShape s) { for (var p = s.Parts.Length - 1; p >= 0; p--) if (s.Parts[p].Kind == SuitPart.Flesh) return p; return -1; }

        static void Atlas(Flesh.Picture painted)
        {
            var into = new Picture(Tissues.Wide, Tissues.High); for (var y = 0; y < Tissues.High; y++) for (var x = 0; x < Tissues.Wide; x++) { var i = ((Tissues.High - 1 - y) * Tissues.Wide + x) * 3; into.Put(x, y, painted.Color[i], painted.Color[i + 1], painted.Color[i + 2]); }
            into.Save(Path.Combine(sOut, "tissues.png"));
        }

        // Rows of pictures with words above and beside them.
        sealed class Sheet
        {
            readonly string[] mColumns; readonly List<string> mRows = new List<string>(); readonly Picture mAll; int mColumn;
            public float Near;                       // metres: how far the picture reaches around the place, or 0 for the whole end
            public Sheet(int rows, params string[] columns) { mColumns = columns; mAll = new Picture(Margin + columns.Length * CellSize, Margin + rows * CellSize); }
            public void Row(string name) { mRows.Add(name); mColumn = 0; }

            // which: the half that is looked at. by: null for the plain look. normal, place: the cut, as Into wants it. from: which way the eye lies from there. atRest: the cut is in the resting suit
            public void Show(Wounded[] made, int which, Section by, P3 normal, P3 place, Bend stands, Flesh.Picture painted, P3 from, float far, bool atRest = false)
            {
                var column = mColumn++; if (made == null) return; var shape = made[which].Shape; var end = End(shape); if (end < 0) return;
                if (by != null) shape = by.Into(shape, end, normal, P3.Dot(place, normal), atRest ? null : stands);
                var meshes = shape.Whole(); var posed = meshes.Select(m => { stands.Skin(new BodyShape { At = m.At, Out = m.Out, Skin = m.Skin }, out var at, out var o); return (Mesh: m, At: at, Out: o); }).ToArray();
                var flesh = posed.First(p => p.Mesh.Part == end).At; var low = new P3(9, 9, 9); var high = -low; foreach (var p in flesh) { low = new P3(Math.Min(low.X, p.X), Math.Min(low.Y, p.Y), Math.Min(low.Z, p.Z)); high = new P3(Math.Max(high.X, p.X), Math.Max(high.Y, p.Y), Math.Max(high.Z, p.Z)); }
                var middle = Near > 0 ? place : (low + high) * 0.5f; var reach = Near > 0 ? Near : flesh.Max(p => (p - middle).Length); const float Fov = 30; var eye = middle + from * (reach * 1.04f * far / (float)Math.Sin(Fov / 2 / Q4.Degrees));
                var photo = new Photo(CellSize * Finer, eye, LookAt(eye, middle), Fov);
                foreach (var p in posed)
                {
                    var side = new P3[p.At.Length]; for (var i = 0; i < side.Length; i++) side[i] = stands.Turned(p.Mesh.Skin, i, new P3(p.Mesh.Side[i * 4], p.Mesh.Side[i * 4 + 1], p.Mesh.Side[i * 4 + 2]));
                    photo.Draw(p.Mesh, p.At, p.Out, side, p.Mesh.Kind == SuitPart.Flesh ? painted : null, Tissues.Wide, Tissues.High);
                }
                photo.Into(mAll, Margin + column * CellSize, Margin + (mRows.Count - 1) * CellSize);
            }

            public void Save(string name)
            {
                var file = Path.Combine(sOut, name); mAll.Save(file);
                using (var read = new MemoryStream(File.ReadAllBytes(file))) using (var image = new System.Drawing.Bitmap(read)) using (var g = System.Drawing.Graphics.FromImage(image)) using (var font = new System.Drawing.Font("Segoe UI", 18, System.Drawing.GraphicsUnit.Pixel))
                {
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; var white = System.Drawing.Brushes.Gainsboro;
                    for (var c = 0; c < mColumns.Length; c++) g.DrawString(mColumns[c], font, white, Margin + c * CellSize + 6, 5);
                    for (var r = 0; r < mRows.Count; r++) { var state = g.Save(); g.TranslateTransform(5, Margin + (r + 1) * CellSize - 6); g.RotateTransform(-90); g.DrawString(mRows[r], font, white, 0, 0); g.Restore(state); }
                    image.Save(file, System.Drawing.Imaging.ImageFormat.Png);
                }
            }
        }

        // One view with colour, relief and gloss from a picture, lit about as Unity's standard shader does it.
        sealed class Photo
        {
            readonly int mSize; readonly P3 mEye; readonly Q4 mView; readonly float mScale; readonly float[] mColor, mDepth; readonly P3 mLight;
            static readonly float[] sLinear = Enumerable.Range(0, 256).Select(i => (float)Math.Pow(i / 255.0, 2.2)).ToArray();
            public Photo(int size, P3 eye, Q4 view, float fov)
            {
                mSize = size; mEye = eye; mView = view; mScale = size / 2f / (float)Math.Tan(fov / 2 / Q4.Degrees); mColor = Enumerable.Repeat(0.012f, size * size * 3).ToArray(); mDepth = Enumerable.Repeat(float.MaxValue, size * size).ToArray(); mLight = view * new P3(-0.45f, 0.55f, -0.75f).Unit;
            }

            // painted: null for the suit, which is drawn plain, as its pictures are the game's.
            public void Draw(PartMesh m, P3[] at, P3[] outward, P3[] side, Flesh.Picture painted, int wide, int high)
            {
                var p = at.Select(a => mView.Back * (a - mEye)).ToArray(); var plain = Plain(m.Kind);
                for (var t = 0; t < m.Tri.Length; t += 3)
                {
                    int i = m.Tri[t], j = m.Tri[t + 1], k = m.Tri[t + 2]; if (p[i].Z < 0.02f || p[j].Z < 0.02f || p[k].Z < 0.02f) continue; var h = mSize / 2f;
                    float x0 = h + p[i].X / p[i].Z * mScale, y0 = h - p[i].Y / p[i].Z * mScale, x1 = h + p[j].X / p[j].Z * mScale, y1 = h - p[j].Y / p[j].Z * mScale, x2 = h + p[k].X / p[k].Z * mScale, y2 = h - p[k].Y / p[k].Z * mScale, area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0); if (area <= 1e-6f) continue;
                    int w = wide, tall = high; var seen = painted;
                    if (painted != null) { float du = m.Uv[j * 2] - m.Uv[i * 2], dv = m.Uv[j * 2 + 1] - m.Uv[i * 2 + 1], eu = m.Uv[k * 2] - m.Uv[i * 2], ev = m.Uv[k * 2 + 1] - m.Uv[i * 2 + 1], dots = Math.Abs(du * ev - dv * eu) * wide * high / area; var level = Math.Max(0, Math.Min(3, (int)Math.Round(0.5 * Math.Log(Math.Max(1, dots), 2)))); seen = Smaller(painted, wide, high)[level]; w >>= level; tall >>= level; }
                    int top = Math.Max(0, (int)Math.Min(y0, Math.Min(y1, y2))), bottom = Math.Min(mSize - 1, (int)Math.Max(y0, Math.Max(y1, y2)) + 1), left = Math.Max(0, (int)Math.Min(x0, Math.Min(x1, x2))), right = Math.Min(mSize - 1, (int)Math.Max(x0, Math.Max(x1, x2)) + 1);
                    for (var y = top; y <= bottom; y++) for (var x = left; x <= right; x++)
                    {
                        float a = ((x1 - x) * (y2 - y) - (x2 - x) * (y1 - y)) / area, b = ((x2 - x) * (y0 - y) - (x0 - x) * (y2 - y)) / area, c = 1 - a - b; if (a < -1e-3f || b < -1e-3f || c < -1e-3f) continue;
                        a /= p[i].Z; b /= p[j].Z; c /= p[k].Z; var depth = 1 / (a + b + c); var o = y * mSize + x; if (depth >= mDepth[o]) continue; mDepth[o] = depth; a *= depth; b *= depth; c *= depth;
                        var n = (outward[i] * a + outward[j] * b + outward[k] * c).Unit; var color = plain; var smooth = 0.35f;
                        if (painted != null)
                        {
                            float u = m.Uv[i * 2] * a + m.Uv[j * 2] * b + m.Uv[k * 2] * c, v = m.Uv[i * 2 + 1] * a + m.Uv[j * 2 + 1] * b + m.Uv[k * 2 + 1] * c;
                            color = new P3(Read(seen.Color, 3, 0, u, v, w, tall, true), Read(seen.Color, 3, 1, u, v, w, tall, true), Read(seen.Color, 3, 2, u, v, w, tall, true)); smooth = Read(seen.Wet, 4, 3, u, v, w, tall, false);
                            float bx = Read(seen.Bumps, 4, 0, u, v, w, tall, false) * 2 - 1, by = Read(seen.Bumps, 4, 1, u, v, w, tall, false) * 2 - 1, bz = Read(seen.Bumps, 4, 2, u, v, w, tall, false) * 2 - 1; var s = (side[i] * a + side[j] * b + side[k] * c).Across(n).Unit; n = (s * bx + P3.Cross(n, s) * by + n * bz).Unit;
                        }
                        var spot = mEye + mView * new P3((x - h) / mScale * depth, (h - y) / mScale * depth, depth); var lit = Shade(color, smooth, n, (mEye - spot).Unit); mColor[o * 3] = lit.X; mColor[o * 3 + 1] = lit.Y; mColor[o * 3 + 2] = lit.Z;
                    }
                }
            }

            // The picture itself, then half as large, and half of that, as a graphics card has them for what is far away.
            static readonly Dictionary<Flesh.Picture, List<Flesh.Picture>> sSmaller = new Dictionary<Flesh.Picture, List<Flesh.Picture>>();
            static List<Flesh.Picture> Smaller(Flesh.Picture painted, int wide, int high)
            {
                if (sSmaller.TryGetValue(painted, out var row)) return row;
                sSmaller[painted] = row = new List<Flesh.Picture> { painted }; while (row.Count < 4) { var was = row[row.Count - 1]; wide /= 2; high /= 2; var now = new Flesh.Picture(wide, high); Half(was.Color, now.Color, 3, wide, high); Half(was.Bumps, now.Bumps, 4, wide, high); Half(was.Wet, now.Wet, 4, wide, high); row.Add(now); }
                return row;
            }
            static void Half(byte[] from, byte[] into, int each, int wide, int high)
            {
                for (var y = 0; y < high; y++) for (var x = 0; x < wide; x++) for (var k = 0; k < each; k++) { int a = (y * 2 * wide * 2 + x * 2) * each + k, b = a + wide * 2 * each; into[(y * wide + x) * each + k] = (byte)((from[a] + from[a + each] + from[b] + from[b + each] + 2) / 4); }
            }

            static P3 Plain(SuitPart kind) { switch (kind) { case SuitPart.Cloth: return new P3(0.10f, 0.12f, 0.16f); case SuitPart.Pads: return new P3(0.32f, 0.20f, 0.06f); case SuitPart.Gloves: return new P3(0.07f, 0.07f, 0.08f); default: return new P3(0.22f, 0.23f, 0.25f); } }

            // Between the four nearest dots. light: from what a screen shows to how much light that is.
            static float Read(byte[] all, int each, int which, float u, float v, int wide, int high, bool light)
            {
                float x = u * wide - 0.5f, y = v * high - 0.5f; int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y); float fx = x - ix, fy = y - iy; Func<int, int, float> dot = (i, j) => { var one = all[(Math.Max(0, Math.Min(high - 1, j)) * wide + Math.Max(0, Math.Min(wide - 1, i))) * each + which]; return light ? sLinear[one] : one / 255f; };
                return (dot(ix, iy) * (1 - fx) + dot(ix + 1, iy) * fx) * (1 - fy) + (dot(ix, iy + 1) * (1 - fx) + dot(ix + 1, iy + 1) * fx) * fy;
            }

            P3 Shade(P3 color, float smooth, P3 n, P3 eye)
            {
                var half = (mLight + eye).Unit; float nl = Math.Max(0, P3.Dot(n, mLight)), nh = Math.Max(0, P3.Dot(n, half)), nv = Math.Max(0.05f, P3.Dot(n, eye)), lh = Math.Max(0.1f, P3.Dot(mLight, half)), rough = Math.Max(0.045f, (1 - smooth) * (1 - smooth)), a2 = rough * rough, d = nh * nh * (a2 - 1) + 1;
                var shine = Math.Min(6, a2 / (4 * lh * lh * (rough + 0.5f) * d * d) * 0.04f); return color * (0.10f + 0.08f * nv + 1.25f * nl) + new P3(1, 1, 1) * (shine * nl);
            }

            public void Into(Picture all, int left, int top)
            {
                for (var y = 0; y < CellSize; y++) for (var x = 0; x < CellSize; x++)
                {
                    var sum = new float[3]; for (var j = 0; j < Finer; j++) for (var i = 0; i < Finer; i++) for (var k = 0; k < 3; k++) sum[k] += Math.Min(1, mColor[((y * Finer + j) * mSize + x * Finer + i) * 3 + k]);
                    var dot = sum.Select(s => (byte)(255 * Math.Pow(s / (Finer * Finer), 1 / 2.2))).ToArray(); all.Put(left + x, top + y, dot[0], dot[1], dot[2]);
                }
            }
        }
    }
}
