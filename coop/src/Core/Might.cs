// How hard two things have crushed somebody. The game has no number for it: it kills or it doesn't (docs\design\damage-and-death.md, D14). So it comes from what the two weigh and how fast they meet.
// The least that kills is light, and from there it grows evenly up to hard. Nothing is harder than hard. No game code here.
using System;

namespace ShipCoop
{
    public static class Might
    {
        public const float Least = 500;   // kg m/s: with less than this the game kills nobody. Two things of 750 kg at 0.75 m/s have 560, and two of 100 kg at 5 m/s have this

        // The push between the two, in kg m/s: what the lighter one mostly decides, times how fast they close in on whoever is between them. Each comes towards them with its own speed.
        public static float Push(float heavy, float comes, float otherHeavy, float otherComes)
        {
            var push = heavy > 0 && otherHeavy > 0 ? heavy / (1 + heavy / otherHeavy) * (Math.Max(0, comes) + Math.Max(0, otherComes)) : 0; return push > 0 && !float.IsInfinity(push) ? push : 0;   // "not a number" is no push either
        }

        // As it is said with the death: 0 for the least that kills, 255 for so many times that or more.
        public static byte Of(float push, float hard) => (byte)Math.Round(255 * Math.Max(0, Math.Min(1, (push / Least - 1) / Math.Max(0.01f, hard - 1))));
        public static float Share(byte said) => said / 255f;   // 0 to 1
    }
}
