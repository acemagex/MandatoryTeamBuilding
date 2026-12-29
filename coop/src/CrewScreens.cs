// The crew before a shift, on the game's own screens in the Hab instead of in a panel of ours (docs\design\native-crew.md). Here is what
// they have in common: when each has its turn, and that all of it is given back when it breaks. Then the panel is there again
// (HabCrew.Native). What they say is in Core\CrewWords.cs, and what a press does in HabCrew.Do.
//
// The job board's button is in CrewBoard.cs, the players' cards in CrewCards.cs, the votes in CrewVotes.cs, the green line in CrewLine.cs, the
// question before a start in CrewAsk.cs and the main menu's card in CrewMenu.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    // One place of the game's with something of ours in it. Whatever it changes there, GiveBack puts back.
    abstract class CrewPlace
    {
        float mNextLook;

        public bool On { get; private set; }
        public abstract string Name { get; }
        public virtual bool InMenu => false;                        // in the main menu, and not in the Hab

        protected abstract bool Found { get; }                      // the game's parts are known, and still there
        protected abstract bool Look();                             // looks for them. False: this Hab hasn't got that far. An error when one is gone
        protected abstract void Keep(CrewSeen seen, bool news);     // in every frame that has something to show. news: it isn't what it was
        protected abstract void GiveBack();

        public void Turn(CrewSeen seen, bool news)
        {
            if (seen == null || !Find()) { LetGo(); return; }
            news |= !On;
            On = true;   // first: whatever goes wrong now, it is given back
            Keep(seen, news);
        }

        public void LetGo()
        {
            if (!On) return;
            On = false;
            GiveBack();
        }

        // For a test: an error when a part that this needs isn't there.
        public bool Find()
        {
            if (Found) return true;
            if (Time.unscaledTime < mNextLook) return false;
            mNextLook = Time.unscaledTime + 1;   // it goes through everything that is loaded
            return Look();
        }

        protected static T There<T>(T part, string what) where T : class
        {
            if (part is UnityEngine.Object thing ? thing == null : part == null) throw new InvalidOperationException("the game has no " + what + " any more");
            return part;
        }
    }

    static class CrewScreens
    {
        const float Patience = 20;   // seconds without one of the screens

        public static bool Able;     // the feature is on, so our panel stays away
        public static Action<Exception> Broke = e => { };

        public static readonly CrewBoard Board = new CrewBoard();
        public static readonly CrewCards Cards = new CrewCards();
        public static readonly CrewVotes Votes = new CrewVotes();
        public static readonly CrewLine Line = new CrewLine();
        public static readonly CrewAsk Ask = new CrewAsk();
        public static readonly CrewMenu Menu = new CrewMenu();
        static readonly CrewPlace[] sPlaces = { Board, Cards, Votes, Line, Ask, Menu };   // the board first, as the others ask it what is open

        static CrewSeen sSeen;
        static string sAll;
        static float sNext, sSince = -1;
        static int sLeft;

        static IEnumerable<CrewPlace> Here { get { var menu = Game.AtMainMenu; return sPlaces.Where(p => p.InMenu == menu); } }

        public static bool Shown { get { return Able && Here.All(p => p.On); } }   // for tests
        public static string Late { get { return string.Join(", ", Here.Where(p => !p.On).Select(p => p.Name).ToArray()); } }   // which of them can't show it yet, for the log
        public static CrewSeen Seen { get { return sSeen; } }                      // the same
        public static CrewSeen TestSeen;                                           // for pictures: this instead of what there is, such as four players with long names

        public static void Update()
        {
            var left = HabCrew.Seconds; var news = false;
            if (Time.unscaledTime >= sNext || left != sLeft)   // ten times a second, and when a second is over
            {
                sNext = Time.unscaledTime + 0.1f; sLeft = left;
                sSeen = TestSeen ?? HabCrew.Look();
                var all = sSeen == null ? null : CrewWords.All(sSeen);
                news = all != sAll; sAll = all;
            }
            var menu = Game.AtMainMenu; var ready = true;
            foreach (var place in sPlaces) { place.Turn(place.InMenu == menu ? sSeen : null, news); ready &= place.On || place.InMenu != menu; }
            if (sSeen == null || ready) sSince = -1;
            else if (sSince < 0) sSince = Time.unscaledTime;
            else if (Time.unscaledTime - sSince > Patience) throw new InvalidOperationException((menu ? "this main menu" : "this Hab") + " has no " + Late);
        }

        // After a press, so that it shows at once.
        public static void Again() { sNext = 0; }

        // All of them, also when one can't.
        public static void LetGo()
        {
            Able = false;
            sSeen = null; sAll = null; sNext = 0; sSince = -1;
            Exception wrong = null;
            foreach (var place in sPlaces) try { place.LetGo(); } catch (Exception e) { wrong = wrong ?? e; }
            if (wrong != null) throw new InvalidOperationException("Not all of the game's screens are as they were", wrong);
        }

        // For a test: what is missing of the parts that these screens need. Empty: nothing.
        public static string Missing()
        {
            return string.Join("; ", Here.Select(p => { try { return p.Find() ? null : p.Name + ": not here"; } catch (Exception e) { return p.Name + ": " + e.Message; } }).Where(m => m != null).ToArray());
        }
    }

    // When it breaks, the crew is in our panel again, and the game's buttons start and vote as they do without this.
    sealed class CrewScreensFeature : Feature
    {
        public CrewScreensFeature() { CrewScreens.Broke = Broke; }
        public override FeatureId Is => FeatureId.CrewScreens;
        public override When Runs => When.Always;
        public override string WithoutPatches => "The crew is in a panel, and not on the game's own screens";
        public override void Patch(PatchSet patches)
        {
            CrewBoard.Patch(patches.Of(typeof(CrewBoard)));
            CrewCards.Patch(patches.Of(typeof(CrewCards)));
            CrewVotes.Patch(patches.Of(typeof(CrewVotes)));
            CrewMenu.Patch(patches.Of(typeof(CrewMenu)));
            CrewLine.Patch(patches.Of(typeof(CrewLine)));
            CrewAsk.Patch(patches.Of(typeof(CrewAsk)));
        }

        public override void Begin(int visit) { CrewScreens.Able = true; }
        public override void Update() { CrewScreens.Update(); }
        public override void End() { CrewScreens.LetGo(); }
    }
}
