// What a guest's PC does next about the ship that the host is in. No game code: ShipFlow.Follow collects the facts and does what comes
// out, and the tests go through all of them.
namespace ShipCoop
{
    public enum NextStep   // not Next: the tests have a method of that name
    {
        Nothing,      // all is well, or this isn't the moment
        AskForMenu,   // they are somewhere of their own, and only they decide to leave it
        AskForReady,  // the same in the Hab of a career of their own. READY on the job board there is their yes
        OpenMenu,     // the way to this ship leads over the main menu
        SayStuck,     // it was tried and failed, or they left it. ShipFlow.Stuck says what they can do
        SayWhyNot,    // the host's career doesn't go together with this player's
        FinishFirst,  // nobody would pay them for the shift that they are in
        Load
    }

    // All that the answer depends on.
    public struct Whereabouts
    {
        public bool Connected;
        public bool Moving;       // the game loads something, or the screen of our last load is still looked after
        public bool StayOut;      // a test says so
        public int Host;          // the ship that the host is in, 0 for none
        public bool Career;       // it is one of their career
        public int Here;          // the shared ship that this PC is in, 0 for none
        public bool Ready;        // and all its parts are there
        public bool Again;        // it was changed while the connection was away, so it has to be loaded again
        public int Tried;         // the last one that a load was started for, or that they left
        public bool AtMenu;
        public float MenuFor;     // for how many seconds, -1 when they aren't there
        public bool Pay;          // the screen with the pay is up
        public bool LastLife;     // on the screen that their career is over, or about to see it. Its button leads to the main menu
        public bool OwnShift;     // at work in a career shift that doesn't end with the host's: since an error on that PC, in a copy that was never shared, or one that began without the host
        public bool KnowsShips;   // the game's list of Free Play ships has been read
        public bool InCareer;
        public bool CanJoin;      // their own career goes together with the host's. Only asked for a career
        public bool OwnHab;       // in the Hab of a career of their own, where the job board shows the crew
        public bool CrewSoon;     // the same Hab right after joining: the host's first word about the crew is still on its way
        public bool Comes;        // and they said READY there
        public bool Begun;        // the host's shift is on in that ship (Following.Begun)
        public bool Asked;        // the host was just asked to tell all that has happened in it, as they have been in it before
    }

    // The host's last word about a shift, for somebody who waits for it in their own Hab.
    public sealed class ShiftHeard
    {
        int mVisit; bool mOn;

        public void Said(int visit, bool on) { mVisit = visit; mOn = on; }
        public void Anew() { mVisit = 0; }   // another host, or after a while

        // The connection broke, so the shift may be over by now. The host says it again within a second of being back, and nobody goes before that.
        // Which ship it was about is kept: without any word, Following.Begun takes the shift in a newly claimed ship for one that is on.
        public void Broken() { mOn = false; }

        // Whether it was about this ship, and on: the shift there is on.
        public bool About(int visit, out bool on) { on = mOn; return visit != 0 && visit == mVisit; }
    }

    public static class Following
    {
        // Whether somebody who goes into another ship, or to the main menu, turns their back on the host's. was: the ship they come from.
        // Not when it had to be loaded again anyway: then its whole history has just come.
        public static bool Left(int host, int was, int tried, bool again) { return host != 0 && !again && (was == host || tried == host); }

        // Whether the host's shift is on in the ship that they have, for somebody who waits for it in their own Hab. crew: the host has said
        // whether they are in the Hab, home: and they are. told: their last news of a shift was about this ship, working: and it is on.
        // fromHab: the ship was loaded with the host in the Hab. silent: something broke on their PC, so no news of a shift comes from there.
        // When the host claims another ship, they are out of the Hab a moment before anybody hears of it. Nobody may load the old one then.
        public static bool Begun(bool crew, bool home, bool told, bool working, bool fromHab, bool silent) { return crew && !home && (silent || (told ? working : !fromHab)); }

        public const float MenuSeconds = 3;   // the main menu needs a moment before it can load anything

        public static NextStep Decide(Whereabouts w)
        {
            if (w.StayOut || !w.Connected || w.Moving || w.Host == 0 || w.LastLife) return NextStep.Nothing;
            if (w.Host == w.Here && !w.Again) return NextStep.Nothing;   // in it
            if (w.OwnHab)
            {
                // Without their yes nobody is taken out of their own career. They go when the host's shift is on, and can take it back until then.
                if (w.Career && !w.CanJoin) return NextStep.SayWhyNot;
                if (!w.Comes) return NextStep.AskForReady;
                if (w.Host == w.Tried) return w.Asked ? NextStep.Nothing : NextStep.SayStuck;
                if (!w.Begun) return NextStep.Nothing;
                return w.Career ? NextStep.Load : NextStep.OpenMenu;   // to Free Play as below
            }
            if (w.Host == w.Tried) return NextStep.SayStuck;             // not again by itself: a load that throws halfway would do so for ever

            // Never pull someone out of their career or a ship they chose themselves.
            var free = w.Here != 0 ? w.Ready : w.MenuFor > MenuSeconds;
            if (!free) return w.AtMenu || w.CrewSoon ? NextStep.Nothing : NextStep.AskForMenu;
            if (w.Pay && !w.AtMenu) return NextStep.Nothing;             // let them see their pay first
            if (w.OwnShift && w.Host != w.Here) return NextStep.FinishFirst;

            // From a career to Free Play the way leads over the main menu, as in the game. The list of ships is there too.
            // From Free Play to a career as well, when their own career isn't loaded: the menu brings it back.
            if (w.Career ? !w.CanJoin : w.InCareer || !w.KnowsShips) if (!w.AtMenu) return NextStep.OpenMenu;
            return w.Career && !w.CanJoin ? NextStep.SayWhyNot : NextStep.Load;
        }
    }
}
