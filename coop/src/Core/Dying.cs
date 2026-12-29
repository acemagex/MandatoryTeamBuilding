// How near this PC's own player is to death, from what, and how long they have left (docs\design\damage-and-death.md, "How near death is").
// OwnDying.cs works it out in every frame, and whoever shows or plays something of it only reads Dying.Now. No game code here.
using System;

namespace ShipCoop
{
    public enum DyingOf : byte { Nothing, Air, Blood, Health }   // Health: some is gone, but nothing takes more of it

    public struct Dying
    {
        public const float Gasps = 4, Recovers = 1f / 3;         // seconds until somebody without air is wholly out of breath, and until they have it back: as the game's own panic

        public DyingOf Of;          // what takes the life right now, or took it
        public float Near;          // how much of the life is gone, from 0 to 1. 1 only for the dead
        public float Left;          // seconds until death if nothing changes. Infinite when nothing takes the life
        public float Breathless;    // how short of air, from 0 to 1. In Free Play a hole does that too, though it doesn't kill
        public bool Dead;           // from a death until the next life

        public bool Any => Dead || Near > 0 || Breathless > 0;   // something is wrong

        public static readonly Dying Well = new Dying { Left = float.PositiveInfinity };
        public static Dying Now = Well;

        // Where the game takes health. chokes, bleeds: health per second, 0 when that isn't so now. soon: seconds until a torn suit is empty and the choking comes on top, so that the time that is left doesn't jump then.
        public static Dying InCareer(float health, float most, float chokes, float bleeds, float breathless, float soon = float.PositiveInfinity)
        {
            var it = Well; it.Breathless = breathless; it.Near = most > 0 ? Alive(1 - health / most) : 0;
            var takes = chokes + bleeds;
            if (takes > 0) { it.Of = bleeds > chokes ? DyingOf.Blood : DyingOf.Air; it.Left = Math.Max(0, health) / takes; if (chokes <= 0 && soon < it.Left) it.Left = soon + (health - bleeds * soon) / (bleeds + OpenWounds.Choking); }
            else if (it.Near > 0.005f) it.Of = DyingOf.Health;
            return it;
        }

        // In Free Play, where it takes none: only a lost limb kills, by the clock. since: seconds since the first one came off, below 0 when none did.
        public static Dying InFreePlay(double since, float lasts, float breathless)
        {
            var it = Well; it.Breathless = breathless; if (since < 0 || lasts <= 0) return it;
            it.Of = DyingOf.Blood; it.Near = Alive((float)(since / lasts)); it.Left = Math.Max(0, lasts - (float)since);
            return it;
        }

        // Of the same as in the last moment before.
        public Dying Dies() => new Dying { Of = Of, Near = 1, Left = 0, Breathless = Breathless, Dead = true };

        // Air and blood don't change places within a second of the last time, as on the threshold of a room.
        public static DyingOf Steady(DyingOf now, DyingOf was, float since) => since < 1 && Takes(now) && Takes(was) ? was : now;
        static bool Takes(DyingOf of) => of == DyingOf.Air || of == DyingOf.Blood;

        public static float Breath(float now, bool chokes, float seconds) => Math.Max(0, Math.Min(1, now + (chokes ? seconds / Gasps : -seconds / Recovers)));

        static float Alive(float near) => near > 0 ? Math.Min(near, 0.999f) : 0;   // 0 for NaN
    }
}
