// What somebody who joined a host finds in the Hab: whether the crew is on the game's own screens there, and what the big button of the job
// board does for them. No game code: HabCrew collects the facts, and the tests go through all of them.
//
// Everybody who is connected sees the crew, whoever's career it is and wherever the host is. Only where a shift of their own can't go together
// with the host's, as something that it needs is off on one of the two PCs, the game's own buttons stay. There the crew is in our panel.
namespace ShipCoop
{
    public struct HabGuest
    {
        public bool Own;       // the Hab of a career of their own: this PC has no ship of the host's
        public bool Shared;    // the host has a ship, at work or in the bay
        public bool Follows;   // their shift starts with the host's
        public bool Home;      // the host is in the Hab
        public bool Working;   // the host's shift is on, in the ship that this PC has. Only counts when they follow
        public bool CanCome;   // nothing is in the way from their own career into the host's ship. Only counts in their own
        public bool Call;      // a scene of the story holds them. Until it is over the game opens no screen, so there is no READY to press either

        public bool Screens => Own || Follows || !Shared;

        // Their own start goes through now, so the button is the game's: into the shift that the host is in, or into one of their own.
        public bool Starts => Own ? !CanCome : Follows ? Working : Shared || !Home;

        // What they are told when the host's countdown is over and their own shift doesn't begin with it. Null: they go along. comes: they said READY.
        public string Started(bool comes)
        {
            if ((Follows && !Own) || comes) return null;
            return "The host has started their shift. " + (!Own || !CanCome ? "Start yours when you're ready." : Call ? "When this call is over, get ready on the job board to go along." : "Get ready on the job board to go along.");
        }

        // For the log, each time that something of it changes: which crew this guest has before them, and all that decides about it. So a report
        // answers by itself why somebody saw no cards. where: null for none at all. opened: they have had the job board open in this Hab.
        public string Log(string where, bool heard, bool opened, int round, int visit)
        {
            return "Crew in this guest's Hab: " + (where ?? "none") + (opened ? ", and the job board was open" : "") + ". The host: " + (!heard ? "nothing was heard" : Home ? "in the Hab, stay " + round : Shared ? "at work" : "without a ship")
                + ". This Hab: " + (Own ? "their own career's" : visit != 0 && Shared ? "the host's ship's" : "of a ship that isn't the host's now") + ", visit " + visit + ". Their shift " + (Own ? "is their own until they are ready" : Follows ? "starts with the host's" : "is their own")
                + (Call ? ". A SCENE OF THE STORY HOLDS THEM, so no screen opens" : "");
        }
    }
}
