// What a limp body becomes after some deaths (src\Core\Body\FrostPaint.cs and Limbs.Bend.Broken): the part of it that needs no game.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("become")]
        static void BecomeTests()
        {
            Test("a broken joint bends further than a joint can", BecomeBroken);
            Test("the frost goes on over the edges of its picture", BecomeFrost);
        }

        static void BecomeBroken()
        {
            for (var i = 1; i < Limbs.Count; i++)
            {
                Limbs.Bend was = Limbs.Bends[i], now = was.Broken; var more = (was.High - was.Low) / 2;
                Near(now.High, Math.Min(177, was.High + more), 1e-3, "limb " + i + ", one way"); Near(now.Low, Math.Max(-177, was.Low - more), 1e-3, "limb " + i + ", the other way");
                Check(now.Side >= was.Side * 1.5f && now.Twist >= was.Twist * 1.5f && now.Side <= 177 && now.Twist <= 177 && now.Stiff == was.Stiff, "limb " + i + ": to the side " + now.Side + ", about itself " + now.Twist);
            }
            Check(Limbs.Bends[Limbs.LeftForearm].Broken.High > 60, "an elbow bends " + Limbs.Bends[Limbs.LeftForearm].Broken.High + " degrees the wrong way");
        }

        static void BecomeFrost()
        {
            var all = FrostPaint.Paint(); const int wide = FrostPaint.Wide; Check(all.Length == wide * wide * 3 && all.SequenceEqual(FrostPaint.Paint()), "another one each time"); Func<int, int, int> at = (x, y) => all[(y * wide + x) * 3];
            int inside = 0, over = 0; for (var i = 0; i < wide; i++) { for (var k = 1; k < wide; k += 9) inside = Math.Max(inside, Math.Max(Math.Abs(at(k, i) - at(k - 1, i)), Math.Abs(at(i, k) - at(i, k - 1)))); over = Math.Max(over, Math.Max(Math.Abs(at(0, i) - at(wide - 1, i)), Math.Abs(at(i, 0) - at(i, wide - 1)))); }
            Check(over <= inside + 4, "a seam: " + over + " over the edge, and " + inside + " inside"); Check(all.Min() > 100 && all.Max() - all.Min() > 60, "from " + all.Min() + " to " + all.Max());
        }
    }
}
