// When something breaks on one PC, the others are told what they go without, and nobody waits for that PC any more. What breaks
// and when it is tried again is in Features.cs. No game code here, so the tests can check it.
using System.Collections.Generic;

namespace ShipCoop
{
    // To everyone: this doesn't work on the sender's PC any more.
    public sealed class TurnedOff
    {
        public int Visit;        // the ship the sender is in, 0 for none
        public FeatureId Which;
        public bool ForGood;     // until they restart the game, and not only in that ship

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write((byte)Which); w.Write(ForGood); }); }
        // Any number will do: a part that only the sender's version has is no reason to end the connection.
        public static TurnedOff From(byte[] body) { return Wire.Parse(body, r => new TurnedOff { Visit = r.ReadInt32(), Which = (FeatureId)r.ReadByte(), ForGood = r.ReadBoolean() }); }

        const string Everyone = "";   // the same words for the host's PC and a guest's
        // {0}: the player on whose PC it broke. {1}: until when. First for the host's PC, then for a guest's.
        // Null: only that player notices, so the others aren't bothered with it.
        static readonly Dictionary<FeatureId, string[]> sSays = new Dictionary<FeatureId, string[]>
        {
            { FeatureId.Sharing, new[] { "cuts and moved parts aren't shared {1}: everyone works on their own copy of the ship", "cuts and moved parts aren't shared with {0} {1}" } },
            { FeatureId.Pay, new[] { "the pay isn't split {1}, and everyone starts and ends their own shift", "{0}'s shift and pay aren't shared {1}" } },
            { FeatureId.ReadyUp, new[] { "there is no countdown in the Hab {1}, and the shift starts as soon as {0} presses Start", "{0} can't say whether they are ready {1}" } },
            { FeatureId.ShipBoard, new[] { "everyone has their own ships on the job board {1}, and votes from the list in the Hab", "{0} has their own ships on the job board {1}, and votes from the list in the Hab" } },
            { FeatureId.Alerts, new[] { "alerts and dialog aren't shared {1}", "alerts and dialog aren't shared with {0} {1}" } },
            { FeatureId.Grappling, new[] { "grappling and tethering players doesn't work with {0} {1}", Everyone } },
            { FeatureId.Grasping, new[] { "holding on by hand doesn't work with {0} {1}", Everyone } },
            { FeatureId.Harm, new[] { "cutters can't hurt {0} {1}", Everyone } },
            { FeatureId.Pings, new[] { "{0} can't see or place pings {1}", Everyone } },
            { FeatureId.Chat, new[] { "{0} can't read or write in the chat {1}", Everyone } },
            { FeatureId.Bumping, new[] { "{0} passes through other players {1}", Everyone } },
            { FeatureId.Stickers, new[] { "{0}'s stickers don't show {1}", Everyone } },
            { FeatureId.OwnBeams, new[] { "{0}'s cutter beams don't show {1}", Everyone } },
            { FeatureId.OwnLines, new[] { "{0}'s grapple line and tethers don't show {1}", Everyone } },
            { FeatureId.Tool, new[] { "{0}'s tool and jets don't show {1}", Everyone } },
            { FeatureId.Suffering, new[] { "nobody sees {0} burn, freeze or choke {1}", Everyone } },
            { FeatureId.LookSound, null }, { FeatureId.LevelMe, null }, { FeatureId.CrewScreens, null }, { FeatureId.CoopMenu, null }, { FeatureId.SiteLead, null }, { FeatureId.TeamScreen, null }, { FeatureId.SkipDialog, null }, { FeatureId.SkipHint, null }, { FeatureId.Story, null }, { FeatureId.StoryAsk, null }, { FeatureId.Beams, null },
            { FeatureId.Lines, null }, { FeatureId.ToolSounds, null }, { FeatureId.Preview, null }, { FeatureId.Comms, null }, { FeatureId.Nudges, null },
            { FeatureId.Cries, new[] { "nobody hears {0} when they are hurt {1}", Everyone } }, { FeatureId.DyingScreen, null },
            { FeatureId.OurSounds, null }, { FeatureId.OurBlood, null }, { FeatureId.Bleeding, null }, { FeatureId.HotSpots, null }, { FeatureId.SawMarks, null }, { FeatureId.RedAim, null }, { FeatureId.LimbShop, null }, { FeatureId.Bodies, new[] { "the dead lie elsewhere for {0} {1}", Everyone } }
        };

        // For the tests: whether it was thought about what the others go without.
        public static bool Decided(FeatureId id) => sSays.ContainsKey(id);

        // One sentence for another player: what doesn't work now, and when it is tried again. Null when that changes nothing for them.
        public static string Says(FeatureId id, string who, bool host, bool forGood)
        {
            if (!sSays.TryGetValue(id, out var says) || says == null) return null;
            var what = host || says[1] == Everyone ? says[0] : says[1];
            return "Because of an error on " + who + "'s PC, " + string.Format(what, who, forGood ? "until " + who + " restarts the game" : "until the next ship") + ".";
        }
    }

    // What the other PCs said that they do without.
    public sealed class OthersOff
    {
        readonly TurnedOff[] mHost = new TurnedOff[256];             // by number. An array, as it is asked in every frame
        readonly HashSet<string> mHeard = new HashSet<string>();     // who, what, and which ship

        // Joining: whether the host's PC does without it in this ship. Then nobody may wait for it.
        public bool Host(FeatureId id, int visit)
        {
            var off = mHost[(byte)id];
            return off != null && (off.ForGood || (visit != 0 && off.Visit == visit));
        }

        // True when it is news: everybody says it again whenever somebody joins.
        public bool Hear(int from, TurnedOff off)
        {
            var had = mHost[(byte)off.Which];
            if (from == 0 && (had == null || !had.ForGood)) mHost[(byte)off.Which] = off;
            return mHeard.Add(from + " " + (byte)off.Which + " " + (off.ForGood ? "for good" : off.Visit.ToString()));
        }

        // Their number may be given to somebody else, and a host who comes back may have restarted the game.
        public void Gone(int player)
        {
            if (player == 0) System.Array.Clear(mHost, 0, mHost.Length);
            mHeard.RemoveWhere(k => k.StartsWith(player + " ", System.StringComparison.Ordinal));
        }

        public void Clear() { System.Array.Clear(mHost, 0, mHost.Length); mHeard.Clear(); }
    }
}
