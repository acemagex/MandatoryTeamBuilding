// Whom the grapple and the tether point at, and at which spot of them.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("aiming")]
        static void AimAtPlayers()
        {
            Test("the spot closest to the aim, not the first from the head down", AimSpot);
            Test("the nearest player, and nobody who is hidden or too far away", AimWhom);
            Test("the same player as by the rule before, whatever stands there", AimAsBefore);
        }

        struct AimedSpot { public int Who, Spot; public float Ahead, Aside; public bool Hidden; }
        static AimedSpot Spotted(int who, int spot, float ahead, float aside, bool hidden = false) => new AimedSpot { Who = who, Spot = spot, Ahead = ahead, Aside = aside, Hidden = hidden };

        static AimPick PickOf(IEnumerable<AimedSpot> spots, float reach = 30, float wide = 0.5f)
        {
            var pick = new AimPick(reach, wide);
            foreach (var s in spots) if (pick.Wants(s.Who, s.Ahead, s.Aside) && !s.Hidden) pick.Take(s.Who, s.Spot, s.Ahead, s.Aside);
            return pick;
        }

        static void AimSpot()
        {
            var body = new[] { Spotted(1, 0, 5, 0.5f), Spotted(1, 1, 5, 0.2f), Spotted(1, 2, 5.1f, 0.05f), Spotted(1, 3, 5, 0.3f) };
            var pick = PickOf(body);
            Check(pick.Who == 1 && pick.Spot == 2, "the belly: " + pick.Who + " " + pick.Spot);
            body[2].Hidden = true;
            pick = PickOf(body);
            Check(pick.Who == 1 && pick.Spot == 1, "with the belly behind something: " + pick.Who + " " + pick.Spot);
            // By how it looks and not by metres: a foot stretched out toward the eyes is further beside the aim than it measures.
            pick = PickOf(new[] { Spotted(1, 0, 4, 0.2f), Spotted(1, 1, 1, 0.15f) });
            Check(pick.Spot == 0, "a foot close to the eyes: " + pick.Spot);
        }

        static void AimWhom()
        {
            Check(PickOf(new AimedSpot[0]).Who == -1 && PickOf(new AimedSpot[0]).Spot == -1, "nobody there");
            var both = new[] { Spotted(1, 0, 9, 0), Spotted(1, 1, 9, 0.1f), Spotted(3, 0, 6, 0.4f), Spotted(3, 1, 6, 0.3f) };
            var pick = PickOf(both);
            Check(pick.Who == 3 && pick.Spot == 1, "the nearer one, though less in the middle: " + pick.Who + " " + pick.Spot);
            pick = PickOf(both.OrderByDescending(s => s.Who).ThenBy(s => s.Spot));
            Check(pick.Who == 3 && pick.Spot == 1, "in the other order: " + pick.Who + " " + pick.Spot);
            pick = PickOf(both.Select(s => { s.Hidden = s.Who == 3; return s; }));
            Check(pick.Who == 1 && pick.Spot == 0, "the nearer one is behind something: " + pick.Who + " " + pick.Spot);
            Check(PickOf(both, reach: 5).Who == -1, "out of reach");
            Check(PickOf(new[] { Spotted(1, 0, 0.4f, 0) }).Who == -1, "too close");
            Check(PickOf(new[] { Spotted(1, 0, 5, 0.56f) }).Who == -1 && PickOf(new[] { Spotted(1, 0, 5, 0.54f) }).Who == 1, "beside the aim");
        }

        // As it stood in Catching and in Tethering until 0.52.0.
        static int AimedBefore(IEnumerable<AimedSpot> spots, float reach, float wide)
        {
            var best = -1; var nearest = reach;
            foreach (var body in spots.GroupBy(s => s.Who))
                foreach (var s in body)
                {
                    if (s.Ahead < 0.5f || s.Ahead > nearest || s.Aside > wide + s.Ahead * 0.01f || s.Hidden) continue;
                    nearest = s.Ahead; best = s.Who;
                    break;
                }
            return best;
        }

        static void AimAsBefore()
        {
            var random = new Random(53); var caught = 0; var moved = 0;
            for (var i = 0; i < 20000; i++)
            {
                var spots = new List<AimedSpot>();
                for (var who = 0; who < 3; who++)
                {
                    var far = random.NextDouble() * 12;
                    for (var spot = 0; spot < 9; spot++) spots.Add(Spotted(who, spot, (float)(far + random.NextDouble() * 2 - 1), (float)random.NextDouble() * 1.5f, random.Next(3) == 0));
                }
                var pick = PickOf(spots, 10); var before = AimedBefore(spots, 10, 0.5f);
                Check(pick.Who == before, "try " + i + ": " + pick.Who + ", before " + before);
                if (before < 0) continue;
                caught++;
                var seen = spots.Where(s => s.Who == before && s.Spot == pick.Spot).Single();
                Check(!seen.Hidden && seen.Ahead <= 10, "try " + i + ": a spot that can't be caught");
                if (spots.First(s => s.Who == before && !s.Hidden && s.Ahead >= 0.5f && s.Ahead <= 10 && s.Aside <= 0.5f + s.Ahead * 0.01f).Spot != pick.Spot) moved++;
            }
            Check(caught > 5000 && moved > 1000, "the tries show too little: " + caught + " caught, " + moved + " at another spot than before");
        }
    }
}
