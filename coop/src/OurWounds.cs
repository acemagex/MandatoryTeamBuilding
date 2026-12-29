// Wounds bleed and are heard. The players' part of the mod tells of each one (Wounds.Told, Wounds.Closed), and this gives it to OurBlood and OurSounds in every frame for as long as it is open.
// It only listens: without it wounds are made all the same.
using System;
using UnityEngine;

namespace ShipCoop
{
    sealed class BleedingFeature : Feature
    {
        const float TooFast = 50;        // m/s: then the figure was put somewhere else
        const float AskAgain = 2;        // seconds until the air is looked for again: that waits for a job of the game's
        const float Unseen = 0.5f;       // seconds: a player's figure becomes their dead body, and belongs to nobody for a moment

        sealed class Seen : OpenWound { public FreshWound From; public BodyLook Was; public Transform On; public Vector3 Last, Moving; public bool Began, Air; public float AskAir, Lost; }

        readonly Coop mCoop;
        readonly Bleeding mAll = new Bleeding();

        public BleedingFeature(Coop coop) { mCoop = coop; }

        public override FeatureId Is => FeatureId.Bleeding;
        public override When Runs => When.InShip;
        public override void Begin(int visit) { Wounds.Told += Told; Wounds.Closed += Closed; Wounds.Healed += mAll.Heal; Hitting.Stopped += mAll.Stop; }
        public override void End() { Wounds.Told -= Told; Wounds.Closed -= Closed; Wounds.Healed -= mAll.Heal; Hitting.Stopped -= mAll.Stop; mAll.Clear(); }

        public override void Left(int player, bool onPurpose) { mAll.Close(player, int.MaxValue); }

        void Closed(int player, int number) { mAll.Close(player, number); }

        // A player in the Hab, or one who loads, keeps their figure where they were last seen, switched off.
        static bool Shows(Transform bone) => bone.gameObject.activeInHierarchy;

        void Told(FreshWound fresh)
        {
            try
            {
                if (fresh.On == null) return;
                var place = fresh.On.TransformPoint(fresh.At);
                var wound = new Seen
                {
                    Is = fresh.Is == WoundKind.Hole ? Spill.Hole : fresh.Is == WoundKind.Limb ? Spill.Stump : fresh.Is == WoundKind.InTwo ? Spill.Saw : Spill.Limb,
                    Player = fresh.Player, Number = fresh.Number, Bone = fresh.Bone, Dead = fresh.Dead, From = fresh, Was = fresh.Body.Look, Moving = fresh.Speed, Air = AirAt.Is(place), AskAir = AskAgain
                };
                mAll.Add(wound);
                if (!Shows(fresh.On) || !mAll.IsHeard(fresh.Body, Time.timeAsDouble)) return;
                if (fresh.Own) OurSounds.Own(Bleeding.Sounds(wound)); else OurSounds.At(place, wound.Air, Bleeding.Sounds(wound));
            }
            catch (Exception e) { Broke(e); }
        }

        public override void Late()
        {
            mAll.Step(Time.deltaTime);
            for (var i = mAll.Open.Count - 1; i >= 0; i--)
            {
                var wound = (Seen)mAll.Open[i];
                var on = mCoop.Wounds.Where(wound.From);
                if (on == null) { if ((wound.Lost += Time.deltaTime) > Unseen) mAll.Remove(wound); continue; }
                wound.Lost = 0;
                if (Shows(on)) Bleed(wound, on); else { wound.On = null; wound.Began |= Bleeding.Comes(wound, false); }   // it goes on when they are back, without the first gush: that was long ago
            }
        }

        // The body looks different in the same frame in which the hole or the piece is there. A hole that was made before takes nothing away, so it isn't the piece that a cut waits for.
        static bool Changed(Seen wound) { var now = wound.From.Body.Look; return wound.Is == Spill.Hole ? now != wound.Was : now == null || now.Is != wound.Was.Is; }

        void Bleed(Seen wound, Transform on)
        {
            // It is on something else than the player it was made in: their body, or the limb that came off them.
            var alive = mCoop.FigureOf(wound.Player); wound.Dead |= alive == null || alive.Bone(wound.Bone) != on;
            var place = on.TransformPoint(wound.From.At); var way = on.TransformDirection(wound.From.Out);
            // How fast that place on the body goes is only seen from the second frame on, and without it the blood would stay behind.
            if (wound.On == null) { wound.On = on; wound.Last = place; return; }
            if (wound.On != on) wound.On = on;   // on another piece from now on, which isn't a move: it goes on as fast as before
            else if (Time.deltaTime > 0) { var moving = (place - wound.Last) / Time.deltaTime; if (moving.sqrMagnitude < TooFast * TooFast) wound.Moving = moving; }
            wound.Last = place;
            if ((wound.AskAir -= Time.deltaTime) < 0) { wound.Air = AirAt.Is(place); wound.AskAir = AskAgain; }
            Gusts.Keep(wound.Here, Bleeding.Suit(wound), place, way, wound.Moving, wound.Air, !wound.Dead, wound.From.Own, wound.From, on);   // the air that shoots out, its hiss and its push. In every frame, also while the game stands still: it forgets a wound that it doesn't hear of
            if (!wound.Began)
            {
                if (!Bleeding.Comes(wound, on != wound.From.On || Changed(wound) || !mCoop.Wounds.Cuts.Busy)) return;   // not busy: some cuts make no piece, and with gore off there are no holes
                wound.Began = true; wound.Was = null;
                OurBlood.Make(Bleeding.First(wound), place, way, 1, wound.Air, wound.Seed, wound.Moving);
                OurBlood.Make(Spill.Shreds, place, way, wound.Is == Spill.Hole ? 0 : 1, wound.Air, wound.Seed + 1, wound.Moving, wound.Player);
            }
            if (wound.Dry) return;   // a med kit. The air still comes out
            OurBlood.Bleed(Bleeding.GoesOn(wound), wound.Seed + 2, wound.Here, place, way, wound.Air, wound.Moving, wound.Age, wound.From.Own && !wound.Dead);
        }
    }
}
