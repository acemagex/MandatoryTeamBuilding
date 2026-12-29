// What stingers heat on people before they burn through (docs\design\damage-and-death.md, D3). This player's own beam is timed here, for the living (Hitting.cs) as for the dead (Players\Wounds.cs).
// What the others' beams heat, their PCs say with their pose. Whoever draws it and makes it heard reads Spots.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    // A spot on a body that is hot from a stinger, right now.
    public struct HotSpot
    {
        public int Id;                             // the same for as long as it is hot
        public PlayerBody Body;                    // on whose skin. Null for this player when they have no body of their own here
        public int Bone; public Vector3 At, Out;   // as that bone sees it: the place on the suit, and out of the body from there
        public float Share;                        // how hot: at 1 it is burnt through
        public bool Lit;                           // the beam is on it. Otherwise it cools, as fast as it got hot
        public bool Own, Dead;                     // Own: this player's own living body
        public int Player, By;                     // whose body, and whose beam
    }

    public sealed class Burns
    {
        const float Within = 3;   // metres: a beam that ends further from where its player saw it end isn't on the same thing here

        readonly Coop mCoop; readonly Heating[] mHeats; readonly List<HotSpot> mSpots = new List<HotSpot>(); bool mBroken, mCold;   // mCold: this player's own stinger heats nothing until the next ship, after an error
        int mLooked = -1, mSaidIn = -9; BodySpot mOn; P3 mAt;   // mOn: on whom this player's beam is, and where

        public Burns(Coop coop) { mCoop = coop; mHeats = Enumerable.Range(0, Session.MaxPlayers).Select(i => new Heating(Holes)).ToArray(); }

        public IList<HotSpot> Spots => mSpots;

        // ---- Whose spots these are: a player by their number and one, a dead body by its number on this PC, below nothing

        DeadBody Dead(int on) { foreach (var dead in mCoop.Dead.All) if (dead.Number == -on) return dead; return null; }

        void Holes(int on, List<BodyHole> into)
        {
            if (on > 0) { var body = mCoop.FigureOf(on - 1); if (body != null) into.AddRange(body.Holes); return; }
            var dead = Dead(on); if (dead != null) foreach (var piece in dead.Pieces) into.AddRange(piece.Figure.Holes);
        }

        // On whose figure a place is by now: a limb can have come off, or its player died, while it was still hot. Null when nobody has it.
        PlayerBody Where(int on, int bone, P3 at, out DeadBody lies)
        {
            lies = on > 0 ? null : Dead(on); if (on < 0) return lies == null ? null : mCoop.Dead.With(lies, bone, at)?.Figure;
            var fallen = mCoop.Dead.Fallen(on - 1); var body = fallen ? null : mCoop.FigureOf(on - 1); if (body != null && body.Look.Is.Holds(bone, at) > 0) return body;
            for (var i = mCoop.Dead.All.Count - 1; i >= 0; i--)
            {
                var dead = mCoop.Dead.All[i]; if (dead.Player != on - 1 || dead.Old || (!fallen && !dead.Limb)) continue;
                var piece = mCoop.Dead.With(dead, bone, at); if (piece != null) { lies = dead; return piece.Figure; }
            }
            return null;
        }

        // ---- This player's own beam. The spot when it burns through, here and now, or null: that is where the hole comes, and not where the beam is at that moment. bone, at: the spot that the beam is
        // on, as in Under (UnderAim.cs). heats: a hole can come of it

        public Heating.Spot Living(int player, PlayerBody body, int bone, P3 at, bool heats) => Mine(player + 1, new BodySpot { Player = player, Bone = bone }, body, at, heats);

        public Heating.Spot Lying(DeadBody dead, LimpBody piece, int bone, P3 at, bool heats)
        {
            var spot = new BodySpot { Dead = true, Player = dead.Player, Bone = bone }; var known = mCoop.SharedDead != null && mCoop.SharedDead.Shares(dead, out spot.Player, out spot.Number);
            return Mine(-dead.Number, spot, piece.Figure, at, heats, known);
        }

        Heating.Spot Mine(int on, BodySpot spot, PlayerBody body, P3 at, bool heats, bool tells = true)
        {
            if (mCold) return null;
            try { return Heat(on, spot, body, at, heats, tells); }
            catch (Exception e) { mCold = true; mCoop.Log.LogWarning("This player's stinger hurts nobody until the next ship: " + e); return null; }   // it is called from Harm, which must go on: it knows who pays for a clone
        }

        Heating.Spot Heat(int on, BodySpot spot, PlayerBody body, P3 at, bool heats, bool tells)
        {
            var me = mHeats[mCoop.MyNumber]; mLooked = Time.frameCount; mAt = body.Look.Is.Within(spot.Bone, at);
            var through = me.Look(mCoop.Kit.Body, Session.Now, heats ? on : 0, spot.Bone, mAt);
            foreach (var hot in me.All) if (hot.Lit) spot.Share = hot.Share;
            if (tells) { mOn = spot; mSaidIn = Time.frameCount; }
            return through;
        }

        // For this player's pose: on whom their beam is. False: on nobody.
        public bool Says(ref Pose pose)
        {
            if (Time.frameCount > mSaidIn + 1) return false;
            var at = new Vec(mAt.X, mAt.Y, mAt.Z); if (!BodySpot.Good(mOn.Packed, at)) return false;   // the others would refuse it
            pose.Beam = Beam.Body; pose.On = mOn.Packed; pose.OnAt = at; return true;
        }

        // ---- The others' beams

        // Once in every frame for each of them, as they are shown now. Their beam ends where this PC has that body, which is a little elsewhere than on their screen.
        public void Theirs(int by, ref Pose pose)
        {
            if (mBroken || !mCoop.Kit.Ready) return;
            try { Theirs(by, pose.Beam == Beam.Body, BodySpot.From(pose.On), new P3(pose.OnAt.X, pose.OnAt.Y, pose.OnAt.Z), ref pose.Hit); } catch (Exception e) { Broke(e); }
        }

        void Theirs(int by, bool aims, BodySpot spot, P3 at, ref Vec end)
        {
            var on = 0; PlayerBody body = null;
            if (aims)
            {
                if (spot.Dead) { var dead = mCoop.SharedDead == null ? null : mCoop.SharedDead.Called(spot.Player, spot.Number); if (dead != null) { on = -dead.Number; body = mCoop.Dead.With(dead, spot.Bone, at)?.Figure; } }
                else { on = spot.Player + 1; body = mCoop.FigureOf(spot.Player); }
            }
            if (body != null && !body.Gone)
            {
                var there = UnderAim.Place(mCoop, body, spot.Bone, at);
                if (Vector3.Distance(there, Vectors.V(end)) < Within) end = Vectors.V(there);
            }
            mHeats[by].Told(mCoop.Kit.Body, Session.Now, on, spot.Bone, at, spot.Share);
        }

        // ---- Once everybody is shown: what isn't heated any more cools, and what is hot now. This player's beam on the living comes later in the frame (Harm), so that is from the last one

        public void Update(bool inShip)
        {
            mSpots.Clear();
            if (!inShip || !mCoop.Kit.Ready) { foreach (var heat in mHeats) heat.Clear(); mBroken = mCold = false; return; }
            if (mBroken) return;
            try
            {
                if (Time.frameCount > mLooked + 1) mHeats[mCoop.MyNumber].Look(mCoop.Kit.Body, Session.Now, 0, 0, new P3());
                for (var by = 0; by < mHeats.Length; by++) foreach (var hot in mHeats[by].All) Add(by, hot);
                foreach (var spot in mSpots) Show(spot);
            }
            catch (Exception e) { Broke(e); }
        }

        // The glow (HotSpots.cs), and for the one who is hit the warning (HeatWarning.cs).
        void Show(HotSpot spot)
        {
            HotSpots.Show(spot.Id, spot.Body, spot.Own, spot.Bone, spot.At, spot.Out, spot.Share); if (!spot.Own) return;
            var from = mCoop.MuzzleOf(spot.By); var eyes = LynxCameraController.MainCameraTransform; HeatWarning.Feel(spot.Share, spot.Lit, from == null || eyes == null ? Vector3.zero : from.Value - eyes.position);
        }

        void Broke(Exception e) { mBroken = true; mSpots.Clear(); mCoop.Log.LogWarning("What stingers heat on people isn't shown until the next ship: " + e); }

        void Add(int by, Heating.Spot hot)
        {
            var spot = new HotSpot { Id = hot.Id, Bone = hot.Bone, At = BodyMeshes.V(hot.At), Share = hot.Share, Lit = hot.Lit, By = by, Player = hot.On - 1 };
            spot.Body = Where(hot.On, hot.Bone, hot.At, out var dead); if (dead != null) { spot.Dead = true; spot.Player = dead.Player; }
            else if (hot.On > 0 && spot.Player == mCoop.MyNumber && !mCoop.Dead.Watching) spot.Own = spot.Body != null || mCoop.FigureOf(spot.Player) == null;
            if (spot.Body == null && !spot.Own) return;
            spot.Out = spot.Body == null ? spot.At.normalized : BodyMeshes.V(spot.Body.Outward(hot.Bone, hot.At)); mSpots.Add(spot);
        }
    }
}
