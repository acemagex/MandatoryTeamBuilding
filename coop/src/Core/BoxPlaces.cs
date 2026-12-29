// Where our names, arrows and boxes go on the helmet display, and when a connection counts as a bad one. In the display's own units, from the top left corner: 1920 wide and 1080 high on an ordinary screen.
// No game code here, so it can be tested on its own. What draws them is Hud.cs, and what they say is in App\Boxes.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public struct ScreenSpot { public float X, Y; public bool Shows; }
    public struct SeenBox { public float Left, Top, Right, Bottom; }

    public static class BoxPlaces
    {
        public const float Margin = 12;      // that a name keeps from the edges of the screen
        public const float Above = 6;        // and from the helmet

        // The smallest ball around these points, more or less. A helmet as a ball looks the same from every side, so it doesn't matter how its player hangs in space.
        public static void Ball(IEnumerable<P3> points, out P3 middle, out float radius)
        {
            var all = points.ToArray(); middle = new P3(); radius = 0;
            if (all.Length == 0) return;
            middle = new P3((all.Min(p => p.X) + all.Max(p => p.X)) / 2, (all.Min(p => p.Y) + all.Max(p => p.Y)) / 2, (all.Min(p => p.Z) + all.Max(p => p.Z)) / 2);
            foreach (var p in all) radius = Math.Max(radius, (p - middle).Length);
        }

        const float Far = 1e5f;      // an edge that is nowhere near the picture

        // The edges of a ball in the picture. x, y: where its middle is drawn. deep: how far away that is, along the view. half: the tangent of half the angle that the picture is high.
        // Near and off the middle of the view a ball is drawn as a long egg, and x, y isn't the middle of that. So each edge comes from the line of sight that just touches it.
        public static SeenBox Edges(float x, float y, float radius, float deep, float half, float width, float height)
        {
            var one = height / 2 / half; Touch((x - width / 2) / one, radius, deep, out var left, out var right); Touch((y - height / 2) / one, radius, deep, out var top, out var bottom);
            return new SeenBox { Left = Pin(width / 2 + left * one), Right = Pin(width / 2 + right * one), Top = Pin(height / 2 + top * one), Bottom = Pin(height / 2 + bottom * one) };
        }

        // aside: how steep the way to its middle is, seen from above or from the side. least and most: that of the two lines that touch it.
        static void Touch(float aside, float radius, float deep, out float least, out float most)
        {
            var away = deep * Math.Sqrt(1 + aside * aside); least = -Far; most = Far;
            if (deep <= 0 || away <= radius) return;   // the camera is in it
            double way = Math.Atan(aside), wide = Math.Asin(radius / away);
            if (way - wide > -Math.PI / 2) least = (float)Math.Tan(way - wide);
            if (way + wide < Math.PI / 2) most = (float)Math.Tan(way + wide);
        }

        static float Pin(float at) => Math.Max(-Far, Math.Min(Far, at));

        // The middle of the lower edge of a name of this size, for the helmet that is seen there, with its middle drawn at x. It is above the helmet. Without room for that it is beside it, at the top of the
        // screen, where there is more room. It never lies on the visor: rather there is no name, for somebody who fills the picture.
        public static ScreenSpot Name(SeenBox helmet, float x, float wide, float high, float width, float height)
        {
            var half = wide / 2; var above = helmet.Top - Above;
            if (above - high >= Margin) return new ScreenSpot { X = Between(x, half + Margin, width - half - Margin), Y = Math.Min(above, height - Margin), Shows = true };
            var at = x < width / 2 ? helmet.Right + Above + half : helmet.Left - Above - half;
            return new ScreenSpot { X = at, Y = Margin + high, Shows = at - half >= Margin && at + half <= width - Margin };
        }

        static float Between(float at, float least, float most) => least > most ? (least + most) / 2 : Math.Max(least, Math.Min(most, at));

        // Where the arrow to somebody outside the picture stands: on a ring that stays clear of the game's own parts, which lie along the edges and highest in the middle below.
        // right, down: the way to turn, of any length. They come back as long as 1.
        public static ScreenSpot Edge(ref float right, ref float down, float width, float height)
        {
            var size = (float)Math.Sqrt(right * right + down * down);
            if (size < 1e-4f) { right = 0; down = 1; } else { right /= size; down /= size; }
            float wide = width / 2 - 200, high = down < 0 ? height / 2 - 180 : height / 2 - 320;
            var far = 1 / (float)Math.Sqrt(right * right / (wide * wide) + down * down / (high * high));
            return new ScreenSpot { X = width / 2 + right * far, Y = height / 2 + down * far, Shows = true };
        }

        // The words beside that arrow: on the side of the middle, and clear of it.
        public static ScreenSpot Beside(ScreenSpot arrow, float right, float down, float wide, float high)
        {
            const float arrows = 34;
            return new ScreenSpot { X = arrow.X - right * (arrows + wide / 2), Y = arrow.Y - down * (arrows + high / 2) + high / 2, Shows = true };
        }

        static readonly string[] sMetres = new string[2000];
        public static string Metres(float far)      // asked for in every frame, so it is made once for each number
        {
            var m = (int)Math.Round(Math.Max(0, far)); if (m >= sMetres.Length) return m + " m";
            return sMetres[m] ??= m + " m";
        }
    }

    // What of the picture is taken in this frame: by the names that stand there already, and by every helmet, so that the name of somebody far away doesn't lie on the visor of somebody near.
    public sealed class TakenPlaces
    {
        struct One { public float Left, Top, Right, Bottom; public int Owner; }
        readonly List<One> mAll = new List<One>();
        public const int Nobody = -1;

        public void Clear() { mAll.Clear(); }
        public void Add(float left, float top, float right, float bottom, int owner) { mAll.Add(new One { Left = left, Top = top, Right = right, Bottom = bottom, Owner = owner }); }

        // The next free place for words of this size, going up or down from this one, which is the middle of their lower edge. What is the owner's own isn't in their way. Without any they stay where they are.
        public ScreenSpot Free(ScreenSpot spot, float wide, float high, bool up, int owner, float height)
        {
            var left = spot.X - wide / 2; var right = spot.X + wide / 2; var bottom = spot.Y;
            for (var tries = 0; tries <= mAll.Count; tries++)
            {
                var next = bottom; var free = true;
                foreach (var one in mAll)
                {
                    if ((owner != Nobody && one.Owner == owner) || one.Left >= right || one.Right <= left || one.Top >= bottom || one.Bottom <= bottom - high) continue;
                    free = false; next = up ? Math.Min(next, one.Top) : Math.Max(next, one.Bottom + high);
                }
                if (free) break;
                bottom = next;
            }
            if (bottom - high >= BoxPlaces.Margin && bottom <= height - BoxPlaces.Margin) spot.Y = bottom;
            Add(left, spot.Y - high, right, spot.Y, owner);
            return spot;
        }
    }

    // Whether the way to a player is slow. One bad moment doesn't count, nor does a good one between two bad ones.
    public sealed class WeakLink
    {
        public const double Patience = 2;     // seconds
        const double Never = -1;
        double mSince = Never;
        public bool Weak { get; private set; }

        // ping: milliseconds, or less than 0 when it isn't known
        public bool Step(double now, int ping, float limit)
        {
            var turns = Weak ? ping < limit * 0.8f : ping > limit;
            if (!turns) mSince = Never;
            else if (mSince == Never) mSince = now;
            else if (now - mSince >= Patience) { Weak = !Weak; mSince = Never; }
            return Weak;
        }
    }

    // Who lost their connection and isn't back yet. Whoever leaves on purpose isn't one of them.
    public sealed class LostPlayers
    {
        public struct One { public int Player; public string Name; public double Since; }
        readonly List<One> mAll = new List<One>();
        public IReadOnlyList<One> All => mAll;

        public static bool OnPurpose(string why) => why == "left" || why == "reconnected" || why.StartsWith("ended: ", StringComparison.Ordinal);

        public void Gone(int player, string name, string why, double now) { Back(player, name); if (!OnPurpose(why)) mAll.Add(new One { Player = player, Name = name, Since = now }); }
        public void Back(int player, string name) { mAll.RemoveAll(o => o.Player == player || o.Name == name); }   // they may have got another number
        public void Clear() { mAll.Clear(); }

        // Hosting, nobody says whether they will come back, so at some time it is over.
        public void Forget(double now, double after) { if (mAll.Count > 0) mAll.RemoveAll(o => now - o.Since > after); }
    }

    // Whose suit is open, by the wounds that are told and closed (Players\Wounds.cs).
    public sealed class OpenSuits
    {
        readonly Dictionary<int, List<int>> mAll = new Dictionary<int, List<int>>();
        public void Add(int player, int number) { if (!mAll.TryGetValue(player, out var open)) mAll[player] = open = new List<int>(); if (!open.Contains(number)) open.Add(number); }
        public void Close(int player, int upTo) { if (mAll.TryGetValue(player, out var open)) open.RemoveAll(n => n <= upTo); }
        public void Heal(int player, int[] numbers) { if (mAll.TryGetValue(player, out var open)) open.RemoveAll(n => Array.IndexOf(numbers, n) >= 0); }   // these and no others: with a new limb
        public bool Leaks(int player) => mAll.TryGetValue(player, out var open) && open.Count > 0;
        public void Clear() { mAll.Clear(); }
    }
}
