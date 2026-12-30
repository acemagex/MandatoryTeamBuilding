// The numbers of hurt players that can be tuned while playing: docs\design\dev-menu.md, "Cutters on players, and wounds". Those of the bodies
// themselves are in Dials.Body.cs, in the same groups.
namespace ShipCoop
{
    public static partial class Dials
    {
        public static partial class Wounds
        {
            public static readonly Dial HoleCost = Dial.Rule("A hole costs", 25, 0, 90, "health", "At once. Once the air of the suit is gone, the game takes 2.5 a second. With the usual 15 s of air, 25 is 45 s to live, 0 is 55 s.").Next();
            public static readonly Dial Bleed = Dial.Rule("A stump bleeds", 4, 1, 30, "health per s", "From the first moment, until a kit. With the usual 15 s of air, 4 is 21 s to live.");
            public static readonly Dial NewLimb = Dial.Rule("A new limb costs", 100000, 0, 1000000, "$", "At the kiosk, for whoever has lost one. It goes on the bill of whoever cut it off, else on their own. A new clone costs 150,000.").By(5000);
            public static readonly Dial HoleCloses = Dial.Look("A hole closes in Free Play", 30, 1, 300, "s", "It costs nothing there. No more air leaks out of it then.");
            public static readonly Dial Gust = Dial.Look("Air that leaves through a hole", 100, 0, 300, "%", "How thick the leaking gas is. 0 is none. It is heard and pushes all the same.");
            public static readonly Dial Nudge = Dial.Rule("A hole pushes a player", 0.1f, 0, 2, "m/s", "Once for each hole, along the beam. The hit is meant to feel weak, like a gunshot.");
            public static readonly Dial AirHole = Dial.Rule("Air leaking from a hole pushes", 0.7f, 0, 10, "m/s\u00b2", "The gas of a perforated suit. It gets weaker: 0.7 for 15 s comes to a velocity of 4.5 m/s. From 1.75 on, thrusters can't hold against it at first.").By(0.1f);
            public static readonly Dial AirStump = Dial.Rule("Air leaking from a stump pushes", 1.2f, 0, 10, "m/s\u00b2", "The same gas where a limb came off, or a body was cut in two. From 1.75 on, thrusters can't hold against it at first.").By(0.1f);
            public static readonly Dial AirMost = Dial.Rule("All leaks together push", 1.6f, 0, 10, "m/s\u00b2", "The gas of several holes adds up to no more than this. One alone isn't held back. From 1.75 on, thrusters can't hold against it at first.").By(0.1f);
            public static readonly Dial AirLasts = Dial.Rule("A torn suit leaks air for", 15, 0.5f, 120, "s", "So long the gas of a perforated suit shoots out and pushes, and so long one can breathe, whatever the number of holes. Twice as long makes one twice as fast.").By(0.5f);
            public static readonly Dial Push = Dial.Rule("A hole pushes a body", 10, 0, 100, "Ns", "Of the dead, where the beam goes in. A rifle's bullet has about 8. The whole body weighs 112 kg.");
            public static readonly Dial PushMost = Dial.Rule("A limb that is hit, at most", 1, 0, 10, "m/s", "The place that is hit starts no faster. Without this, a light forearm would fly off.");
            public static readonly Dial Claim = Dial.Look("Host's answer to a hit", 2, 1, 10, "s", "Without one after this long, the one you hit is whole again on your screen.");   // sooner, it would come while the answer is on its way
            public static readonly Dial Sale = Dial.Look("Host's answer to a new limb", 2, 1, 10, "s", "The line in the kiosk waits for so long. Without an answer you can press it again.");
            public static readonly Dial Safe = Dial.Rule("Safe after coming back", 5, 0, 30, "s", "Nobody can be hurt by another player for this long.");
        }

        public static partial class Deaths
        {
            public static readonly Dial Drawn = Dial.Rule("Furnace and processor pull bodies", 100, 0, 1000, "%", "How fast they bring in a body, next to a part of the ship. A part gets 0.6 m/s from them.");
            public static readonly Dial Furnace = Dial.Rule("A body lasts in the furnace", 1.5f, 0, 5, "s", "Until nothing is left of it. Shorter for one that is thrown in.");
            public static readonly Dial Processor = Dial.Rule("A body lasts in the processor", 1, 0, 5, "s", "The same there.");
            public static readonly Dial Scrap = Dial.Rule("A body in the furnace is worth", 5, 0, 1000, "$", "For the whole team together, once more than half of it is in there. Nothing in Free Play.").By(1);
            public static readonly Dial Burns = Dial.Look("The dead burn on", 5, 0, 30, "s", "Whoever was on fire when they died.");
            public static readonly Dial Smokes = Dial.Look("The dead smoke", 20, 0, 120, "s", "The same ones, and whoever a blast has killed, from their death on.");
            public static readonly Dial Breaks = Dial.Rule("A blow bends a joint by", 4, 0, 15, "\u00b0 per m/s", "Past what the joint can do. 20\u00b0 from 8.5 m/s on, where the first one breaks, and so much more for each m/s.");
            public static readonly Dial BreaksMost = Dial.Rule("A broken joint, at most", 70, 0, 120, "\u00b0", "No blow bends it further past what it can do.");
            public static readonly Dial BreaksHold = Dial.Rule("A broken joint holds", 40, 0, 100, "%", "How strongly it stays where the blow has bent it, next to a whole suit's stiffness. 0: it dangles.");
            public static readonly Dial CrushHard = Dial.Rule("Crushed the hardest from", 20, 2, 100, "times", "The least push that kills between two things leaves the least of it on the suit, and so many times that push the most.").By(1).Next();
            public static readonly Dial CrushAir = Dial.Rule("Air leaves a crushed suit for", 6, 0, 30, "s", "At both places, weaker and weaker.");
            public static readonly Dial Cramps = Dial.Rule("Cramps last", 4, 0, 15, "s", "Of whoever died from current. 0: they are limp at once.");
            public static readonly Dial Tense = Dial.Rule("A cramp holds", 0.6f, 0.1f, 2, "s", "So long the joints lock before they let go. The first one a third longer, the last ones shorter.");
            public static readonly Dial Trembles = Dial.Rule("A cramp trembles by", 5, 0, 20, "\u00b0", "To all sides, while the joints are locked. About half of it can be seen.");
            public static readonly Dial Pulls = Dial.Rule("A cramp bends", 100, 0, 150, "%", "How far it pulls arms, legs, back and neck.");
            public static readonly Dial Gone = Dial.Rule("A reactor leaves nothing within", 0, 0, 10, "m", "Of whoever dies of its blast: only soot and a few burning bits of suit. 0: a burnt body is always left.");
        }

        public static partial class FreePlay
        {
            public static readonly Dial View = Dial.Rule("Dead in Free Play for", 3, 1, 10, "s", "You look out of your body for this long, and then you are back at the start.");
            public static readonly Dial Limb = Dial.Rule("A lost limb in Free Play", 15, 1, 60, "s", "So long until it kills. Kits do nothing there.");
        }
    }
}
