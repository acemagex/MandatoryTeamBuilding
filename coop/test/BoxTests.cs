// Where our names, arrows and boxes go on the helmet display, and when a connection counts as weak or lost, without the game.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        const float BoxWide = 1920, BoxHigh = 1080, HelmetRound = 0.2f, HalfView = 0.767f;   // the tangent of half of 75 degrees

        [Group("boxes")]
        static void BoxTests()
        {
            Test("a name never lies on the visor, however near and however tilted", NameOffVisor);
            Test("a name stays close to its helmet, and in the picture", NameNearHelmet);
            Test("the edges of a helmet are those that are seen, also near and off the middle", HelmetEdges);
            Test("no name lies on another name, or on somebody else's visor", NamesApart);
            Test("a ball around the helmet holds all of it", HelmetBall);
            Test("an arrow points the way to turn, clear of the game's own parts", ArrowRing);
            Test("a slow connection counts as weak after two seconds, and not for one bad moment", LinkWeak);
            Test("who lost their connection is waited for, and who left isn't", LinkLost);
            Test("a suit is open until its last hole is closed", SuitsOpen);
            Test("every kind of key has the game's name", BoxKeys);
        }

        // Points all around a helmet that is a ball, seen by a camera at the origin that looks along z. Whichever way its player hangs, their visor is among them.
        static IEnumerable<(float x, float y)> HelmetPoints(P3 at)
        {
            for (var a = 0; a < 24; a++) for (var b = 0; b <= 12; b++)
            {
                double turn = a * Math.PI / 12, up = b * Math.PI / 12;
                float x = at.X + HelmetRound * (float)(Math.Sin(up) * Math.Cos(turn)), y = at.Y + HelmetRound * (float)Math.Cos(up), z = at.Z + HelmetRound * (float)(Math.Sin(up) * Math.Sin(turn));
                if (z > 0.05f) yield return Drawn(x, y, z);
            }
        }
        static (float x, float y) Drawn(float x, float y, float z) => (BoxWide / 2 + x / z / HalfView * BoxHigh / 2, BoxHigh / 2 - y / z / HalfView * BoxHigh / 2);

        static SeenBox Seen(P3 at) { var middle = Drawn(at.X, at.Y, at.Z); return BoxPlaces.Edges(middle.x, middle.y, HelmetRound, at.Z, HalfView, BoxWide, BoxHigh); }

        static readonly float[] sFars = { 0.3f, 0.45f, 0.6f, 0.8f, 1, 1.5f, 2, 3, 5, 10, 40, 300 };

        static void NameOffVisor()
        {
            int shown = 0, near = 0;
            foreach (var far in sFars) foreach (var aside in new[] { -0.9f, -0.5f, 0, 0.3f, 0.8f }) foreach (var up in new[] { -0.6f, -0.2f, 0, 0.35f, 0.6f, 0.72f }) foreach (var high in new[] { 33f, 53 })
            {
                var at = new P3(aside * far, up * far, far); var middle = Drawn(at.X, at.Y, at.Z); const float wide = 130;
                var name = BoxPlaces.Name(Seen(at), middle.x, wide, high, BoxWide, BoxHigh);
                if (!name.Shows) { near++; Check(far < 1.2f, "somebody " + far + " m away has a name"); continue; }
                shown++;
                Check(name.X - wide / 2 >= 0 && name.X + wide / 2 <= BoxWide && name.Y - high >= 0 && name.Y <= BoxHigh, "in the picture at " + far + " m, " + aside + ", " + up);
                foreach (var p in HelmetPoints(at)) Check(!(p.x > name.X - wide / 2 && p.x < name.X + wide / 2 && p.y > name.Y - high && p.y < name.Y), "the name at " + far + " m, " + aside + ", " + up + " lies on the helmet");
            }
            Check(shown > near * 4, "most have a name: " + shown + " and " + near);
        }

        static void NameNearHelmet()
        {
            foreach (var far in new[] { 2f, 5, 20, 100 })
            {
                var at = new P3(0.1f * far, 0, far); var middle = Drawn(at.X, at.Y, at.Z); var seen = Seen(at);
                var name = BoxPlaces.Name(seen, middle.x, 100, 33, BoxWide, BoxHigh);
                Check(name.Shows && Math.Abs(name.X - middle.x) < 0.01f, "right above it at " + far + " m");
                var gap = seen.Top - name.Y; Check(gap >= 0 && gap < 12, "close to it at " + far + " m: " + gap);
            }
            var near = Seen(new P3(0, 0, 2)); Check(near.Bottom - near.Top > 130 && near.Bottom - near.Top < 150, "a helmet at 2 m is large: " + (near.Bottom - near.Top));
            var inside = Seen(new P3(0, 0, 0.1f)); Check(inside.Left <= 0 && inside.Top <= 0 && inside.Right >= BoxWide && inside.Bottom >= BoxHigh, "with the camera in it, it fills the picture");
        }

        // Its edges are those of what is drawn: no point of the ball is outside of them, and on each side one comes close. Near and off the middle it is no circle.
        static void HelmetEdges()
        {
            foreach (var far in new[] { 0.45f, 0.8f, 2, 20 }) foreach (var aside in new[] { -0.9f, 0, 0.5f }) foreach (var up in new[] { -0.6f, 0, 0.35f })
            {
                var at = new P3(aside * far, up * far, far); var seen = Seen(at); var points = HelmetPoints(at).ToArray(); var where = " at " + far + " m, " + aside + ", " + up; var slack = 1 + (seen.Right - seen.Left) * 0.04f;
                Check(points.All(p => p.x >= seen.Left - 0.1f && p.x <= seen.Right + 0.1f && p.y >= seen.Top - 0.1f && p.y <= seen.Bottom + 0.1f), "all of it is inside" + where);
                Check(points.Min(p => p.x) - seen.Left < slack && seen.Right - points.Max(p => p.x) < slack && points.Min(p => p.y) - seen.Top < slack && seen.Bottom - points.Max(p => p.y) < slack, "and no edge is far off" + where);
            }
        }

        static void NamesApart()
        {
            var taken = new TakenPlaces(); taken.Add(900, 400, 1040, 540, 1);   // a helmet
            var own = taken.Free(new ScreenSpot { X = 970, Y = 394, Shows = true }, 100, 33, true, 1, BoxHigh); Check(own.Y == 394 && own.X == 970, "a name above its own helmet stays there");
            var far = taken.Free(new ScreenSpot { X = 960, Y = 500, Shows = true }, 80, 33, true, 2, BoxHigh); Check(far.Y <= 361, "one behind them goes above the helmet and its name: " + far.Y);
            var third = taken.Free(new ScreenSpot { X = 960, Y = 350, Shows = true }, 80, 33, true, 3, BoxHigh); Check(third.Y <= far.Y - 33, "and the next above that: " + third.Y);
            var ping = taken.Free(new ScreenSpot { X = 1000, Y = 420, Shows = true }, 120, 33, false, TakenPlaces.Nobody, BoxHigh); Check(ping.Y - 33 >= 540, "the words of a ping go below it: " + ping.Y);
            var aside = taken.Free(new ScreenSpot { X = 300, Y = 500, Shows = true }, 80, 33, true, 2, BoxHigh); Check(aside.Y == 500, "what is free stays");
            taken.Clear(); taken.Add(0, 0, BoxWide, BoxHigh, 1); Check(taken.Free(new ScreenSpot { X = 960, Y = 500, Shows = true }, 80, 33, true, 2, BoxHigh).Y == 500, "somebody fills the picture: it stays rather than leave the screen");
        }

        static void HelmetBall()
        {
            var random = new Random(5); var points = Enumerable.Range(0, 300).Select(i => new P3((float)random.NextDouble() * 0.3f - 0.1f, (float)random.NextDouble() * 0.34f, (float)random.NextDouble() * 0.36f - 0.2f)).ToArray();
            BoxPlaces.Ball(points, out var middle, out var round);
            Check(points.All(p => (p - middle).Length <= round + 1e-5f), "all of it is inside");
            Check(round < 0.31f, "no larger than its corners: " + round);
            BoxPlaces.Ball(new P3[0], out _, out var none); Check(none == 0, "nothing has no size");
        }

        static void ArrowRing()
        {
            for (var i = 0; i < 72; i++)
            {
                float right = (float)Math.Cos(i * Math.PI / 36) * 7, down = (float)Math.Sin(i * Math.PI / 36) * 7, wayX = right / 7, wayY = down / 7;
                var tip = BoxPlaces.Edge(ref right, ref down, BoxWide, BoxHigh);
                Check(Math.Abs(right - wayX) < 1e-4f && Math.Abs(down - wayY) < 1e-4f, "the same way, of length 1");
                float x = tip.X - BoxWide / 2, y = tip.Y - BoxHigh / 2;
                Check(Math.Abs(x * wayY - y * wayX) < 0.1f && x * wayX + y * wayY > 0, "it lies that way from the middle: " + i);
                Check(tip.X >= 199 && tip.X <= BoxWide - 199 && tip.Y >= 179 && tip.Y <= BoxHigh - 319, "clear of the edges: " + tip.X + ", " + tip.Y);
                var words = BoxPlaces.Beside(tip, right, down, 120, 33); float left = words.X - 60, top = words.Y - 33;
                Check(!(tip.X > left && tip.X < left + 120 && tip.Y > top && tip.Y < words.Y), "the words aren't on the arrow: " + i);
                Check(left > 0 && left + 120 < BoxWide && top > 0 && words.Y < BoxHigh, "and in the picture");
            }
            float none = 0, straight = 0; BoxPlaces.Edge(ref none, ref straight, BoxWide, BoxHigh); Check(straight == 1, "right behind: some way all the same");
        }

        static void LinkWeak()
        {
            var link = new WeakLink();
            Check(!link.Step(0, 400, 250) && !link.Step(1.9, 400, 250), "not at once"); Check(link.Step(2, 400, 250), "after two seconds");
            Check(link.Step(3, 240, 250) && link.Step(9, 240, 250), "a little better isn't good"); Check(link.Step(10, 90, 250) && !link.Step(12, 90, 250), "good again after two seconds");
            link.Step(20, 400, 250); link.Step(21, 100, 250); Check(!link.Step(22.5, 400, 250), "a good moment in between starts the time anew");
            var other = new WeakLink(); for (var t = 0; t < 10; t++) Check(!other.Step(t, -1, 250), "an unknown ping isn't a slow one");
        }

        static void LinkLost()
        {
            var lost = new LostPlayers();
            foreach (var why in new[] { "left", "reconnected", "ended: the host closed the session" }) { lost.Gone(1, "Kim", why, 0); Check(lost.All.Count == 0, "on purpose: " + why); }
            lost.Gone(1, "Kim", "lost with the host", 0); lost.Gone(2, "Sam", "No answer for 10 seconds", 5); Check(lost.All.Count == 2, "two are lost");
            lost.Gone(1, "Kim", "No answer for 10 seconds", 6); Check(lost.All.Count == 2, "each of them once");
            lost.Back(3, "Sam"); Check(lost.All.Count == 1 && lost.All[0].Name == "Kim", "back under another number");
            lost.Forget(60, 60); Check(lost.All.Count == 1, "still waited for"); lost.Forget(66.5, 60); Check(lost.All.Count == 0, "and no longer after a minute");
        }

        static void SuitsOpen()
        {
            var suits = new OpenSuits(); Check(!suits.Leaks(1), "whole at first");
            suits.Add(1, 4); suits.Add(1, 5); suits.Add(1, 5); Check(suits.Leaks(1) && !suits.Leaks(2), "only that one");
            suits.Close(1, 4); Check(suits.Leaks(1), "one is still open"); suits.Close(1, 5); Check(!suits.Leaks(1), "closed");
            suits.Add(1, 6); suits.Close(1, int.MaxValue); Check(!suits.Leaks(1), "whole in a new life"); suits.Close(3, 1);
            suits.Add(1, 7); suits.Add(1, 8); suits.Add(1, 9); suits.Heal(1, new[] { 7, 9 }); Check(suits.Leaks(1), "a new limb takes only its own wounds"); suits.Heal(1, new[] { 8 }); suits.Heal(3, new[] { 1 }); Check(!suits.Leaks(1), "and the last of them");
        }

        static void BoxKeys()
        {
            Check(KeyNames.OfGame("Return") == "Return" && KeyNames.OfGame("Escape") == "Escape", "the keys of the report's box"); Check(KeyNames.OfGame("Mouse0") == "LeftButton" && KeyNames.OfGame("Alpha3") == "Key3" && KeyNames.OfGame("Keypad7") == "Pad7", "the ones with other names");
        }
    }
}
