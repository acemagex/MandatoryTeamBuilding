// Every message between the PCs, one line each: which way it goes, what it is about, how it may travel and how to read it.
// The session checks, passes on and refuses by this list (Session.cs), and the game's side is handed what counts for it
// (Inbox.cs). The tests and the stand-in player go through the same one. No game code here.
//
// A new message: its number in Msg, a line here, its class, and somebody who receives it. test\MessageTests.cs says what is missing.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    [Flags]
    public enum Way
    {
        ToHost = 1, FromHost = 2, PassedOn = 4, Answered = 8,
        Asks = ToHost | Answered,                // a guest asks, and the host's game tells the others what came of it
        Both = Asks | FromHost,                  // the same, with one kind of message for the question and the answer
        EachWay = ToHost | FromHost,             // to the host or from it, and nobody else hears of it
        ToAll = ToHost | FromHost | PassedOn     // what players do themselves: a guest tells the host, and the host tells the others
    }

    public enum About
    {
        Session,   // the session itself, or a ship that isn't loaded yet
        Ship,      // one ship, and it begins with that ship's number. Doesn't count for a player in another one
        Changes    // what becomes of that ship: made in turn (Sharing.cs), and kept for a player who is still loading (Early.cs)
    }

    // The loosest way that is allowed. Whoever sends it can always send it for certain.
    public enum Travels
    {
        Certain,   // it arrives, and in its order
        Loose,     // it may get lost, and each one counts by itself
        Newest     // it may get lost, and only the last one counts
    }

    // When the others see it. InTime: when they get to the moment at which it happened (Agenda.cs). That moment is in front of
    // the message on its way. The session puts it there and takes it off, so nobody else has to think of it.
    public enum Shown { AtOnce, InTime }

    public class Message
    {
        public readonly Msg Type;
        public readonly Way Way;
        public readonly About About;
        public readonly Travels Travels;
        public bool InTime { get; internal set; }
        readonly Action<byte[]> mCheck;

        internal Message(Msg type, Way way, About about, Travels travels, Action<byte[]> check) { Type = type; Way = way; About = about; Travels = travels; mCheck = check; }

        public bool Goes(Way way) => (Way & way) != 0;

        // One from a guest makes the host send to the others, so a flood of them would fill the queues there. Of what is Newest, only one is ever kept.
        public bool Spreads => Goes(Way.PassedOn | Way.Answered) && Travels != Travels.Newest;

        // Throws when it can't be read. One without a body isn't looked at.
        public void Check(byte[] body) => mCheck?.Invoke(body);
    }

    public sealed class Message<T> : Message
    {
        public readonly Func<byte[], T> Read;
        internal Message(Msg type, Way way, About about, Travels travels, Func<byte[], T> read) : base(type, way, about, travels, body => read(body)) { Read = read; }
    }

    public static class Messages
    {
        static readonly Message[] sByType = new Message[256];   // has to be the first field: the lines below fill it, from top to bottom

        // The host's ship: which one, and whether everyone has the same.
        public static readonly Message<LevelInfo>    Level      = Line(Msg.Level,      Way.FromHost, About.Session, LevelInfo.From);
        public static readonly Message               LeftBay    = Line(Msg.LeftBay,    Way.FromHost, About.Session);
        public static readonly Message<ShipParts>    ShipParts  = Line(Msg.ShipParts,  Way.FromHost, About.Session, ShipCoop.ShipParts.From);
        public static readonly Message<ShipResult>   ShipResult = Line(Msg.ShipResult, Way.ToHost,   About.Ship,    ShipCoop.ShipResult.From);
        public static readonly Message<DialSet>      Rules      = Line(Msg.Rules,      Way.FromHost, About.Session, body => DialSet.From(body, Dials.List));

        // What becomes of the ship. A guest asks, and the host says what happened.
        public static readonly Message<CutRequest>   Cut        = Line(Msg.Cut,        Way.Asks,     About.Changes, CutRequest.From, shown: Shown.InTime);   // the answer is in Cuts
        public static readonly Message<CutsDone>     Cuts       = Line(Msg.Cuts,       Way.FromHost, About.Changes, CutsDone.From, shown: Shown.InTime);
        public static readonly Message<PartsGone>    Gone       = Line(Msg.Gone,       Way.FromHost, About.Changes, PartsGone.From, shown: Shown.InTime);
        public static readonly Message<JointsBroken> Joints     = Line(Msg.Joints,     Way.Both,     About.Changes, JointsBroken.From, shown: Shown.InTime);
        public static readonly Message<Burning>      Burn       = Line(Msg.Burn,       Way.Both,     About.Changes, Burning.From, shown: Shown.InTime);
        public static readonly Message<Travel>       Moves      = Line(Msg.Moves,      Way.Both,     About.Changes, Travel.From, Travels.Loose);
        public static readonly Message<PartsGone>    Where      = Line(Msg.Where,      Way.ToHost,   About.Changes, PartsGone.From);
        public static readonly Message<Together>     Together   = Line(Msg.Together,   Way.Both,     About.Changes, ShipCoop.Together.From);
        public static readonly Message<Use>          Use        = Line(Msg.Use,        Way.Both,     About.Changes, ShipCoop.Use.From, shown: Shown.InTime);
        public static readonly Message<Switched>     Switched   = Line(Msg.Switched,   Way.FromHost, About.Changes, ShipCoop.Switched.From, shown: Shown.InTime);
        public static readonly Message<HazardsNow>   Hazards    = Line(Msg.Hazards,    Way.FromHost, About.Changes, HazardsNow.From, shown: Shown.InTime);
        public static readonly Message<ColdNow>      Cold       = Line(Msg.Cold,       Way.FromHost, About.Changes, ColdNow.From, shown: Shown.InTime);
        public static readonly Message<RoomsNow>     Rooms      = Line(Msg.Rooms,      Way.FromHost, About.Changes, RoomsNow.From, shown: Shown.InTime);
        public static readonly Message<Salvaged>     Salvage    = Line(Msg.Salvage,    Way.FromHost, About.Changes, Salvaged.From, shown: Shown.InTime);
        public static readonly Message<PartsGone>    Safe       = Line(Msg.Safe,       Way.FromHost, About.Changes, PartsGone.From);
        public static readonly Message<Blast>        Blast      = Line(Msg.Blast,      Way.FromHost, About.Ship,    ShipCoop.Blast.From, shown: Shown.InTime);   // only counts at that moment

        // Who moves what. A guest says how they grip a part, and the host who moves it.
        public static readonly Message<Gripped>      Gripped    = Line(Msg.Gripped,    Way.Asks,     About.Changes, ShipCoop.Gripped.From);
        public static readonly Message<Owners>       Owners     = Line(Msg.Owners,     Way.FromHost, About.Changes, ShipCoop.Owners.From);
        public static readonly Message<Pulled>       Pulled     = Line(Msg.Pulled,     Way.ToHost,   About.Changes, ShipCoop.Pulled.From, Travels.Loose);   // only while two or more pull at one part
        public static readonly Message<Shove>        Shove      = Line(Msg.Shove,      Way.Both,     About.Changes, ShipCoop.Shove.From, shown: Shown.InTime);
        public static readonly Message<Knock>        Knock      = Line(Msg.Knock,      Way.Asks,     About.Changes, ShipCoop.Knock.From);

        // Joining: a change to the ship is missing here.
        public static readonly Message<Again>        Again      = Line(Msg.Again,      Way.ToHost,   About.Ship,    ShipCoop.Again.Read);

        // The Hab and the shift
        public static readonly Message<Sign>         Ready      = Line(Msg.Ready,      Way.ToHost,   About.Session, Sign.From);
        public static readonly Message<Crew>         Crew       = Line(Msg.Crew,       Way.FromHost, About.Session, ShipCoop.Crew.From);
        public static readonly Message<HostBoard>    Board      = Line(Msg.Board,      Way.FromHost, About.Session, HostBoard.From);
        public static readonly Message<StepOver>     Step       = Line(Msg.Step,       Way.FromHost, About.Session, StepOver.From);
        public static readonly Message<HostStory>    Story      = Line(Msg.Story,      Way.FromHost, About.Session, HostStory.From);
        public static readonly Message<HabAgain>     HabAgain   = Line(Msg.HabAgain,   Way.FromHost, About.Session, ShipCoop.HabAgain.From);
        public static readonly Message<ShiftNews>    Shift      = Line(Msg.Shift,      Way.FromHost, About.Session, ShiftNews.From);        // begins with a ship's number, and is for someone who isn't in that one yet too
        public static readonly Message<Died>         Died       = Line(Msg.Died,       Way.ToHost,   About.Ship,    ShipCoop.Died.From);

        // What players do
        public static readonly Message<Posed>        Pose       = Line(Msg.Pose,       Way.ToAll,    About.Ship,    Posed.From, Travels.Newest);
        public static readonly Message<CutFlash>     Flash      = Line(Msg.Flash,      Way.ToAll,    About.Ship,    CutFlash.From, shown: Shown.InTime);
        public static readonly Message<Ropes>        Ropes      = Line(Msg.Ropes,      Way.ToAll,    About.Ship,    ShipCoop.Ropes.Read);
        public static readonly Message<Sound>        Sound      = Line(Msg.Sound,      Way.ToAll,    About.Ship,    ShipCoop.Sound.From, shown: Shown.InTime);
        public static readonly Message<Mark>         Mark       = Line(Msg.Mark,       Way.ToAll,    About.Ship,    ShipCoop.Mark.From);
        public static readonly Message<Launch>       Launch     = Line(Msg.Launch,     Way.ToAll,    About.Ship,    ShipCoop.Launch.From);
        public static readonly Message<Leash>        Leash      = Line(Msg.Leash,      Way.ToAll,    About.Ship,    ShipCoop.Leash.From);
        public static readonly Message<Freed>        Freed      = Line(Msg.Freed,      Way.ToAll,    About.Ship,    ShipCoop.Freed.From);
        public static readonly Message<HandHold>     HandHold   = Line(Msg.HandHold,   Way.ToAll,    About.Ship,    ShipCoop.HandHold.From);
        public static readonly Message<Killed>       Killed     = Line(Msg.Killed,     Way.ToAll,    About.Ship,    ShipCoop.Killed.From);   // at once: it says who pays, and nobody may leave before it counts
        public static readonly Message<Stickers>     Stickers   = Line(Msg.Stickers,   Way.ToAll,    About.Session, ShipCoop.Stickers.From);
        public static readonly Message<Checks>       Checks     = Line(Msg.Checks,     Way.ToAll,    About.Session, ShipCoop.Checks.From);
        public static readonly Message<Chat>         Chat       = Line(Msg.Chat,       Way.ToAll,    About.Session, ShipCoop.Chat.From);
        public static readonly Message<TurnedOff>    TurnedOff  = Line(Msg.TurnedOff,  Way.ToAll,    About.Session, ShipCoop.TurnedOff.From);        // with a ship's number inside, and for someone who is still loading that one too

        // Hits and wounds
        public static readonly Message<HitClaim>     HitClaim   = Line(Msg.HitClaim,   Way.ToHost,   About.Ship,    ShipCoop.HitClaim.From);     // the answer is in Wound
        public static readonly Message<WoundNews>    Wound      = Line(Msg.Wound,      Way.FromHost, About.Ship,    WoundNews.From);
        public static readonly Message<Patched>      Patched    = Line(Msg.Patched,    Way.ToAll,    About.Ship,    ShipCoop.Patched.From);
        public static readonly Message<Alive>        Alive      = Line(Msg.Alive,      Way.ToAll,    About.Ship,    ShipCoop.Alive.From);
        public static readonly Message<HurtNews>     Hurt       = Line(Msg.Hurt,       Way.ToAll,    About.Ship,    HurtNews.From);
        public static readonly Message<LimbAsk>      LimbAsk    = Line(Msg.LimbAsk,    Way.ToHost,   About.Ship,    ShipCoop.LimbAsk.From);      // the answer is LimbBack, or nothing
        public static readonly Message<LimbBack>     LimbBack   = Line(Msg.LimbBack,   Way.FromHost, About.Ship,    ShipCoop.LimbBack.From);
        public static readonly Message<CryNews>      Cry        = Line(Msg.Cry,        Way.ToAll,    About.Ship,    CryNews.From, shown: Shown.InTime);

        // The dead: how a body begins, what is done to it in the host's order, and where its pieces are
        public static readonly Message<Fallen>       Fallen     = Line(Msg.Fallen,     Way.ToAll,    About.Ship,    ShipCoop.Fallen.From, shown: Shown.InTime);
        public static readonly Message<BodyCut>      BodyCut    = Line(Msg.BodyCut,    Way.Both,     About.Ship,    ShipCoop.BodyCut.From);
        public static readonly Message<BodyMoves>    BodyMoves  = Line(Msg.BodyMoves,  Way.ToAll,    About.Ship,    ShipCoop.BodyMoves.From, Travels.Loose);   // the last one, at rest, for certain

        public static readonly Message<BodiesHere>   Bodies     = Line(Msg.Bodies,     Way.EachWay,  About.Ship,    BodiesHere.From);   // from a guest, without any, it asks for them

        // Problem reports
        public static readonly Message<Problem>      Problem    = Line(Msg.Problem,    Way.EachWay,  About.Session, ShipCoop.Problem.From);
        public static readonly Message<string>       Report     = Line(Msg.Report,     Way.ToHost,   About.Session, Reports.Unpack);

        // Null for the session's own, the local ones, and numbers that nobody has.
        public static Message Of(Msg type) => sByType[(byte)type];
        public static IEnumerable<Message> All => sByType.Where(m => m != null);

        static Message Line(Msg type, Way way, About about) => Keep(new Message(type, way, about, Travels.Certain, null));
        static Message<T> Line<T>(Msg type, Way way, About about, Func<byte[], T> read, Travels travels = Travels.Certain, Shown shown = Shown.AtOnce) => Keep(new Message<T>(type, way, about, travels, read) { InTime = shown == Shown.InTime });

        static T Keep<T>(T line) where T : Message
        {
            if (sByType[(byte)line.Type] != null) throw new InvalidOperationException(line.Type + " has two lines");
            sByType[(byte)line.Type] = line;
            return line;
        }
    }
}
