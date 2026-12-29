// How strongly somebody is warned while a stinger heats their suit: little at first, and more until it burns through. It says that the beam is on them, never that somebody aims
// (the owner, 23 and 25 December 2026). Drawn and played by HeatWarning.cs.
using System;

namespace ShipCoop
{
    public sealed class HeatSign
    {
        const float Turns = 0.15f;   // seconds from "it is on you" to "you are out of it"

        public float Heat { get; private set; }
        float mLit;                  // 0 to 1: the beam is on them right now

        // heat: of their hottest spot, 0 for none. lit: the beam is on it.
        public void Step(float heat, bool lit, float seconds)
        {
            var begins = Heat <= 0; Heat = heat > 0 ? Math.Min(1, heat) : 0;
            if (Heat <= 0) { mLit = 0; return; }
            if (begins) mLit = lit ? 1 : 0;   // they have little time, and hear of it late already
            else if (seconds > 0) mLit = Math.Max(0, Math.Min(1, mLit + (lit ? seconds : -seconds) / Turns));
        }

        public bool Shows => Heat > 0;

        // Next to the whole. While it only cools it is less, so whoever got away can tell.
        public float Loud => Shows ? (0.15f + 0.85f * Heat) * (0.3f + 0.7f * mLit) : 0;
        public float Bright => Shows ? (0.25f + 0.75f * Heat) * (0.35f + 0.65f * mLit) : 0;
        public float Size => 0.6f + 0.7f * Heat;

        // How much each edge of the view glows: the most on the side that the beam comes from. to: where that is, with X right, Y up and Z ahead. From behind, all but the upper one glow.
        public static void Edges(P3 to, out float left, out float right, out float top, out float bottom)
        {
            const float all = 0.4f; to = to.Unit; var behind = Math.Max(0, -to.Z);
            left = Edge(all, Math.Max(-to.X, behind)); right = Edge(all, Math.Max(to.X, behind)); top = Edge(all, to.Y); bottom = Edge(all, Math.Max(-to.Y, behind));
        }

        static float Edge(float all, float side) => all + (1 - all) * (side > 0 ? Math.Min(1, side) : 0);
    }
}
