// Which features there are, in the order of their turn, and what they ask of the rest.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;

namespace ShipCoop
{
    public sealed partial class Coop
    {
        public Features Features;

        // Once, at the start, before the first patch.
        public void MakeFeatures()
        {
            Features = new Features(mReceivers, (text, e) => Log.LogError(text + ": " + e), FeatureOff) { Dropped = Trouble };   // Trouble logs the first in full, then now and then
            Features.Add(new AlertsFeature(this));
            Features.Add(new PingsFeature(this));
            Features.Add(new BumpingFeature(this));     // before grappling: that is the order in a physics step
            Features.Add(new GrapplingFeature(this));
            Features.Add(new GraspingFeature(this));    // after grappling, which says whether a hold counts
            Features.Add(new StickersFeature(this));
            Features.Add(new LookSoundFeature());
            Features.Add(new OurSoundsFeature());
            Features.Add(new BleedingFeature(this));    // before the blood, which draws in the same frame what this makes
            Features.Add(new OurBloodFeature(this));    // after the sounds: a drop that lands is heard
            Features.Add(new HotSpotsFeature(this));
            Features.Add(new SawMarksFeature(this));
            Features.Add(new RedAimFeature(this));      // nobody waits for it: it does its work after all of them, late in the frame
            Features.Add(new CriesFeature(this));
            Features.Add(new DyingScreenFeature());
            Features.Add(new SkipDialogFeature(this));
            Features.Add(new SkipHintFeature(this));    // after the skipping, which it shows
            Features.Add(new StoryFeature(this));
            Features.Add(new StoryAskFeature(this));    // after it, which finds out what was missed
            Features.Add(new LevelMeFeature(this));     // its box goes above that of grappling
            Features.Add(new ReadyUpFeature());         // before pay, which starts the shift
            Features.Add(new ShipBoardFeature());       // after the ready-up, which looks at the host's board and takes the votes
            Features.Add(new CrewScreensFeature());     // after both of those, which it shows
            Features.Add(new CoopScreensFeature());
            Features.Add(new SiteLeadFeature());
            Features.Add(new PayFeature(this));         // before sharing: the end of a shift looks at what is still waiting
            Features.Add(new SharingFeature(this));
            Features.Add(new TeamScreenFeature(this));
            Features.Add(new HarmFeature(this));
            Features.Add(new LimbShopFeature());        // after the cutters: what is lost there is sold here
            Features.Add(SharedDead = new SharedBodiesFeature(this));
            Features.Add(new ChatFeature(this));
        }

        public bool Connected { get { return Session != null && Session.State == Link.Connected; } }
        public bool WithOthers { get { return Connected && mOthers.Count > 0; } }
        public bool InShipNow { get { return ShipReady && Visit != 0 && !Game.Loading && !Campaign.InHab; } }

        public bool Playing { get { return GameSession.CurrentGameState == GameSession.GameState.Gameplay && !PanelOpen && !RunsOn.Away; } }   // with the hands on the game: whoever leaves its window lets go of whom they hold
        public bool Knows(int player) { return mOthers.ContainsKey(player); }
        public int Me { get { return Connected ? Session.Me : 0; } }
        public int[] HeldBy { get { return mHeldBy.ToArray(); } }   // who holds this player, as the others were last seen

        public void Send(Msg type, byte[] body) { if (Session != null) Session.Send(type, body); }
        public void SendToOthers(Msg type, byte[] body) { if (WithOthers) Session.Send(type, body); }

        void RunFeatures()
        {
            if (Connected) LastMe = Session.Me;   // before pay, which asks for it
            Features.Guest = Session != null && !Session.IsHost;
            Features.Update(Visit, InShipNow, WithOthers);
            if (Game.Loading && Ends.Level == Gore.Full) BloodLook.Start();   // a second thread makes its shapes while the ship loads
            RestAtHome();
        }

        // Hosting without pay, the others' shifts don't end with this player's. At home time stands still, so whoever works on would wait
        // for this PC: what they move would go back, and what they salvage wouldn't count. From then on everyone has their own copy.
        void RestAtHome()
        {
            if (Share == null || !WithOthers || !Session.IsHost || Features.May(FeatureId.Pay, Visit)) return;
            if (!Campaign.InHab && GameSession.CurrentGameState != GameSession.GameState.GameComplete) return;
            if (!InShip(2).Any()) return;
            Log.LogInfo("This player is at home, without the pay to end the others' shift, so the ship isn't shared any more");
            Features.Rest(FeatureId.Sharing, Visit);
        }

        static string HowLong(bool forGood) { return forGood ? "until you restart the game, after a second error" : "until the next ship, because of an error"; }

        void FeatureOff(FeatureId id, bool forGood)
        {
            Tell("Off " + HowLong(forGood) + ": " + FeatureNames.Of(id) + ".", 15);
            SendToOthers(Msg.TurnedOff, new TurnedOff { Visit = Visit, Which = id, ForGood = forGood }.ToBytes());
        }

        // For small parts without a beginning and an end.
        public void Blew(Fuse fuse, Exception e)
        {
            if (!fuse.Blow()) return;
            mBlew.Add(fuse);
            Log.LogError("Off " + (fuse.ForGood ? "until the game restarts" : "until the next ship") + ": " + fuse.Name + ": " + e);
            FeatureOff(fuse.Is, fuse.ForGood);
        }

        readonly HashSet<Fuse> mBlew = new HashSet<Fuse>();
        readonly OthersOff mOthersOff = new OthersOff();

        // Joining: whether the host's PC does without it in this ship. Then this player waits for nothing that only comes from there.
        public bool HostIsWithout(FeatureId id) { return HostIsWithout(id, Visit); }
        public bool HostIsWithout(FeatureId id, int visit) { return mOthersOff.Host(id, visit); }   // in one that this player isn't in

        // For someone who has just come. A guest can only tell all; the others have heard it already.
        void TellWhatIsOff(int player)
        {
            foreach (var off in Features.Off.Concat(mBlew.Where(f => f.Blown).Select(f => new KeyValuePair<FeatureId, bool>(f.Is, f.ForGood))))
            {
                var body = new TurnedOff { Visit = Visit, Which = off.Key, ForGood = off.Value }.ToBytes();
                if (Session.IsHost) Session.SendTo(player, Msg.TurnedOff, body); else Session.Send(Msg.TurnedOff, body);
            }
        }

        void OtherOff(int from, TurnedOff off)
        {
            var isNew = mOthersOff.Hear(from, off);
            Obey();
            if (!isNew) return;
            Log.LogWarning("Off on the PC of " + NameOf(from) + (off.ForGood ? " until their game restarts: " : " for this ship: ") + FeatureNames.Of(off.Which));
            var says = TurnedOff.Says(off.Which, NameOf(from), from == 0, off.ForGood);
            if (says != null) Tell(says, 15);
            // They are still in the ship, but say nothing more about what they had in their hands or on a tether.
            if (off.Which == FeatureId.Sharing && Session.IsHost) Features.Do(FeatureId.Sharing, f => Share.Left(from));
        }

        // Without the host's answers this PC decides about its copy of the ship by itself, as when the host has gone: a guest's cuts
        // and burns would wait for ever. The news can come before the ship is loaded, so this is asked then too.
        internal void Obey()
        {
            if (!HostIsWithout(FeatureId.Sharing) || Share == null || !Share.Follows) return;
            Log.LogInfo("The host's PC shares nothing in this ship, so this one goes on with its own copy");
            Flow.Decide();
        }
    }
}
