// How players who are hurt sound: Cries.cs.
namespace ShipCoop
{
    public static partial class Dials
    {
        public static class Cries
        {
            public static readonly Dial Own = Dial.Look("Your own cries", 100, 0, 150, "%", "Screams and groans of one's own when wounded. What the game itself plays stays as it is.");
            public static readonly Dial Radio = Dial.Look("Cries over the radio", 100, 0, 150, "%", "Of the others, when they are hurt and when they die.");
            public static readonly Dial Filter = Dial.Look("Radio filter", RadioFilter.Usual, 0, 3, "", "How much those cries sound like a radio. 0: clear, and without clicks and hiss. 1: as the game's own crew. 2: narrower and rougher. 3: a bad line.").By(1);
            public static readonly Dial Line = Dial.Look("Clicks and hiss of the radio", 100, 0, 300, "%", "Heard when somebody's cry begins and ends, and under it. The game's own, as with Weaver.");
            public static readonly Dial LastScream = Dial.Look("The scream at the splitsaw", 1, 0.3f, 3, "s", "How much is heard of the scream of somebody who is cut in two, until their line goes dead.");
            public static readonly Dial Reach = Dial.Look("Cries carry", 100, 0, 300, "m", "How far away somebody can be whose cries come over the radio.");
            public static readonly Dial Pause = Dial.Look("Between two groans", 100, 25, 400, "%", "How long it takes, next to the usual 2 to 8 s.");
        }
    }
}
