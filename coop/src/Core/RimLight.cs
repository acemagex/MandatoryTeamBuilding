// Who is speaking: the rim of somebody's visor lights up for a moment when they write or ping. When, and how bright. How it is drawn: Damage\VisorLook.cs.
// No game code here.
using System;
using System.Linq;

namespace ShipCoop
{
    public static class RimLight
    {
        const double Rises = 0.1;   // seconds until all of it is there

        static readonly double[] sSince = Enumerable.Repeat(double.MinValue, Session.MaxPlayers).ToArray();

        // now: any clock in seconds, the same for both. Whoever speaks again while it is on keeps it, and it doesn't begin anew.
        public static void Speaks(int player, double now)
        {
            if (player < 0 || player >= sSince.Length) return;
            sSince[player] = Of(player, now) > 0 ? now - Rises : now;
        }

        public static float Of(int player, double now) => player < 0 || player >= sSince.Length ? 0 : At(now - sSince[player], Dials.VisorLight.Lasts);

        // 0 to 1: up at once, all of it for half of the time, and then gone little by little.
        public static float At(double ago, double lasts)
        {
            if (ago < 0 || ago >= lasts) return 0;
            var comes = Math.Min(1, ago / Math.Min(Rises, lasts / 4)); var goes = Math.Max(0, ago / lasts * 2 - 1);
            return (float)(comes * (1 - goes * goes * (3 - 2 * goes)));
        }
    }
}
