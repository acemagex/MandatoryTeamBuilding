// What is written about a death, in the game's own style: the notice for the others, and what the report for the one who died says when
// the game itself has no words for it (docs\design\damage-and-death.md, section 11). No game code here, so it can be tested on its own.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    public static class DeathTexts
    {
        public const int Longest = 22;   // letters of a cause, so that it fits beside the longest name
        public const string Unknown = "SPARE REQUESTED";

        static readonly Dictionary<HurtCause, string> sCauses = new Dictionary<HurtCause, string>
        {
            { HurtCause.Splitsaw, "DIVIDED BY EQUIPMENT" }, { HurtCause.StingerHead, "HEAD PERFORATED" }, { HurtCause.Stinger, "SUIT PERFORATED" },
            { HurtCause.Fire, "BURNED" }, { HurtCause.Current, "ELECTROCUTED" }, { HurtCause.Cold, "FROZEN" }, { HurtCause.Radiation, "IRRADIATED" },
            { HurtCause.NoAir, "OUT OF OXYGEN" }, { HurtCause.Helmet, "HELMET FAILURE" }, { HurtCause.Explosion, "EXPLODED ON DUTY" }, { HurtCause.Reactor, "TOO CLOSE TO REACTOR" },
            { HurtCause.Decompression, "LEFT WITH THE AIR" }, { HurtCause.Impact, "STOPPED BY SHIP" }, { HurtCause.Crushed, "CRUSHED BY SALVAGE" }, { HurtCause.Furnace, "INCINERATED" },
            { HurtCause.Processor, "PROCESSED. $8.14" }, { HurtCause.Bounds, "ABANDONED WORK AREA" }, { HurtCause.OwnCutter, "OVERHEATED CUTTER" }, { HurtCause.LimbOff, "PARTS UNACCOUNTED FOR" }
        };

        // came: the part came at them, and not they at it.
        public static string Cause(HurtCause cause, bool came) => cause == HurtCause.Impact && came ? "HIT BY SALVAGE" : sCauses.TryGetValue(cause, out var line) ? line : Unknown;

        static string Big(string name) => name.Replace('<', '(').Replace('>', ')').ToUpperInvariant();   // a name is never a command for the text it stands in

        // For everybody else. by: who is named, or null.
        public static string Notice(string who, Killed killed, string by) => Big(who) + ": " + Cause(killed.Cause, killed.Came) + (by == null ? "" : "\nOPERATOR: " + Big(by));

        // For the one who pays, and when it turned out otherwise.
        public static string Billed(string who) => "SPARE BILLED TO YOU: " + Big(who);
        public static string NotBilled(string who) => "SPARE NOT BILLED TO YOU: " + Big(who);

        // For the one who died: below the reason, if somebody is named.
        public static string Named(string by) => "\nOPERATOR: " + Big(by) + "\nBILLED TO: " + Big(by);

        // ---- Reasons and tips, where the game has none that fit

        // What the report can say about one kind of death. A reason and a tip are picked separately, as the game does with its own, so each reason has to go with each tip. A new line has to fit the page: the tests say when it doesn't.
        public sealed class Kind
        {
            public readonly string About; public readonly string[] Reasons, Tips;
            internal Kind(string about, string[] reasons, string[] tips) { About = about; Reasons = reasons; Tips = tips; }
        }

        public static readonly Kind Splitsaw = new Kind("cut by a splitsaw",
            new[]
            {
                "You were divided into two parts. You will be replaced by one.",
                "You have been downsized.",
                "You were mistaken for a cut point.",
                "Your position has been split. Both openings are now available.",
                "The cut was clean, straight and through you.",
                "You were processed ahead of the salvage.",
            },
            new[]
            {
                "Stay out of your co-worker's cut line.",
                "Company equipment has the right of way.",
                "Do not stand where a line is about to be.",
                "The beam does not check who is behind the part. Neither did you.",
            });

        public static readonly Kind Head = new Kind("a stinger through the head",
            new[]
            {
                "Your helmet was found to have two holes and nothing in between.",
                "Your helmet passed inspection. Your head did not.",
                "Something went through your mind. It was very hot.",
                "Your helmet was given a new opening. You were in the way of it.",
                "You were asked to keep an open mind. This exceeds the request.",
            },
            new[]
            {
                "A stinger is not a pointing device.",
                "A glowing visor is not a feature.",
                "Keep your head out of other people's work.",
                "Do not look into the working end.",
            });

        public static readonly Kind Holes = new Kind("holes in the suit, and no air left",
            new[]
            {
                "The contents of your suit were lost during work hours.",
                "Your suit was ventilated beyond company guidelines.",
                "Your suit was returned with more openings than it was issued with.",
                "You were issued enough air. You did not keep it.",
                "Your oxygen has left the company. You followed.",
                "An opening appeared in your suit. Your position is now open as well.",
            },
            new[]
            {
                "Patch kits are sold at the kiosk. Holes are free.",
                "Your suit has all the openings it needs.",
                "A hiss is a request for maintenance.",
                "Do not wait for the noise to stop by itself. It will.",
            });

        public static readonly Kind Limb = new Kind("bled out after losing a limb",
            new[]
            {
                "You were returned to the company incomplete.",
                "You gave an arm or a leg for this company. It was not requested.",
                "Parts of you finished the shift. The rest did not.",
                "An inventory of your remains came up one item short.",
                "You were unable to hold yourself together at work.",
            },
            new[]
            {
                "Lost limbs are to be reported without delay.",
                "Limbs are not detachable. Disregard if already detached.",
                "Use a patch kit while you still have a hand to do so.",
                "Count your limbs at the start and at the end of each shift.",
            });

        public static readonly Kind Blast = new Kind("thrown into the ship by an explosion",
            new[]
            {
                "You were moved by an explosion and stopped by the ship.",
                "You survived the explosion. The wall was a separate incident.",
                "An explosion gave you momentum. The ship took it back.",
                "You arrived at the hull ahead of schedule.",
                "You left the blast area as instructed. The ship was in the way.",
            },
            new[]
            {
                "Two hazards count as one spare.",
                "Explosions are not approved transport.",
                "When something explodes, be elsewhere beforehand.",
                "Know what is behind you before you cut what is in front of you.",
            });

        public static readonly Kind Reactor = new Kind("next to a reactor",
            new[]
            {
                "You were next to a reactor when it stopped being one.",
                "The reactor ended its shift early. So did you.",
                "You and the reactor reached a critical condition together.",
                "You were present for the reactor's final output.",
                "The reactor was worth more than you. Both have been written off.",
            },
            new[]
            {
                "A reactor announces its end. Listen.",
                "The countdown is not a suggestion.",
                "When the alarm sounds, your work is elsewhere.",
                "Admire reactors from a distance. A larger one.",
            });

        public static readonly Kind Air = new Kind("carried out by the air",
            new[]
            {
                "You left your workplace together with its air.",
                "You were removed from the premises by the premises.",
                "The room was emptied. You were part of the contents.",
                "You left without permission and at considerable speed.",
                "The air wanted out. You did not object in time.",
            },
            new[]
            {
                "Let the air out before you cut.",
                "Depressurize first. Then open. The order matters.",
                "Hold on to something that is not also leaving.",
                "A sealed room is rarely an empty one.",
            });

        public static readonly Kind Thrown = new Kind("thrown into something by a co-worker",
            new[]
            {
                "You were thrown by a co-worker and stopped by company property.",
                "A co-worker let you go. So has the company.",
                "You were delivered by hand. The hull signed for you.",
                "You were forwarded to the ship by a co-worker.",
                "Your co-worker had confidence in you. The ship did not give way.",
            },
            new[]
            {
                "Teamwork does not include throwing the team.",
                "Employees are not to be used as cargo.",
                "Stay on good terms with whoever holds the grapple.",
                "Check where your co-worker is looking before they let go.",
            });

        public static readonly Kind[] Kinds = { Splitsaw, Head, Holes, Limb, Blast, Reactor, Air, Thrown };

        // Null when the game has its own words. guest: on a joining PC, whose own game doesn't know what blew up.
        public static Kind Of(Killed killed, bool guest)
        {
            switch (killed.Cause)
            {
                case HurtCause.Splitsaw: return Splitsaw;
                case HurtCause.StingerHead: return Head;
                case HurtCause.Stinger: return Holes;
                case HurtCause.LimbOff: return Limb;
                case HurtCause.Explosion when killed.Last == HurtCause.Impact: return Blast;
                case HurtCause.Reactor when guest: return Reactor;
                case HurtCause.Decompression: return Air;
                case HurtCause.Impact when killed.By >= 0 && !killed.Came: return Thrown;
                default: return null;
            }
        }

        static readonly TakeChooser sChoose = new TakeChooser(Environment.TickCount);   // never the same one twice in a row

        // One of each for this death. False when the game has its own.
        public static bool Reason(Killed killed, bool guest, out string reason, out string tip)
        {
            var kind = Of(killed, guest); reason = tip = null; if (kind == null) return false;
            reason = kind.Reasons[sChoose.Next("reason: " + kind.About, kind.Reasons.Length) - 1]; tip = kind.Tips[sChoose.Next("tip: " + kind.About, kind.Tips.Length) - 1];
            return true;
        }
    }
}
