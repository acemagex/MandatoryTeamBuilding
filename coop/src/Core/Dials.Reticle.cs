// The red reticle on another player (RedAim.cs): docs\design\dev-menu.md. How near the aim has to pass them is in Grapple.Aim and Tether.Aim. No game code here.
namespace ShipCoop
{
    public static partial class Dials
    {
        public static class Reticle
        {
            public static readonly Dial Size = Dial.Look("Size", 100, 50, 250, "%", "The four red wedges around the reticle while it is on a player.");
            public static readonly Dial Sticks = Dial.Look("Sticks for", 0.12f, 0, 1, "s", "It stays on a player this long after the aim has left them. At 0 it can flicker at the edge of a body.");
        }
    }
}
