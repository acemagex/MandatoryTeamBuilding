// This player's own visor, in the picture and in the sound. The game shows cracks to everybody whose suit isn't full, and broken glass at 0, and a hole takes the suit down
// bit by bit (OwnWounds.cs). But a hole in the arm breaks no glass (the owner, 2026-12-25), so all of that is held back until the suit is as full again as it was before the wound. Anything else
// that would take something from the suit breaks the glass all the same, and so does a stinger that goes through it.
//
// The game goes through a list of what it shows for the state of the suit, and skips empty places in it. What cracks and breaks the glass is taken out for that long, so it stays as it was.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class OwnVisor
    {
        static class Its
        {
            public static readonly Private<PlayerDamageFXController, List<PlayerFXAsset>> Shows = new Private<PlayerDamageFXController, List<PlayerFXAsset>>("m_VitalitySateFX");
            public static readonly Private<PlayerDamageFXController, PlayerFXActionBase.Context> With = new Private<PlayerDamageFXController, PlayerFXActionBase.Context>("m_ActionContext");
        }

        const string Shatters = "HelmetShatter_PlayerFXAsset";   // the picture and its sound, for a suit at 0
        static readonly string[] sGlassy = { Shatters, "SuitIntegrityHigh_PlayerFXAsset", "SuitIntegrityLow_PlayerFXAsset" };   // and the cracks, with the suit's voice that names them
        const string Knocks = "ImpactDamageAudio_";              // a knock on the helmet, one for each number of pips: the glass is heard, and the suit's voice says so. The game takes what our hits cost for that
        const float Ours = 0.3f;                                 // seconds in which it may look at one of our hits

        static Coop Coop => Coop.Instance;
        static readonly Fuse sFuse = new Fuse(FeatureId.Harm);   // without it the glass breaks as in the game
        static PlayerDamageFXController sOf; static List<PlayerFXAsset> sList; static PlayerFXAsset sShatter;
        static readonly List<int> sGlass = new List<int>(), sKnocks = new List<int>();   // where those are in that list
        static readonly List<KeyValuePair<int, PlayerFXAsset>> sOut = new List<KeyValuePair<int, PlayerFXAsset>>();   // what is out of it right now
        static bool sHolds, sBroken; static int sHad; static float sHitAt = float.MinValue;   // sBroken: by us. sHad: the pips before the wound, which is what the glass shows
        public static int Held;                                  // for tests: how often the game was about to look, and found it gone
        public static bool Holds => sHolds;
        public static bool Broken => sBroken;
        public static int Shows(int pips) => sBroken ? 0 : sHolds ? Math.Max(sHad, pips) : pips;   // what the glass looks like, for a suit with so many

        public static void Patch(PatchSet patches)
        {
            if (patches.Has(typeof(Its))) patches.Add(typeof(PlayerDamageFXController), "UpdateFX", before: "BeforeFX", always: "AfterFX", optional: true);
        }

        // ---- A hole that isn't in the visor

        // A wound is about to take the suit down. Glass that is cracked or broken by then stays so.
        public static void Hold() { sHitAt = Time.realtimeSinceStartup; if (!sHolds) { sHolds = true; sHad = Suit(); } }

        // Something else is about to take this much from the suit, or to set it to 0. The game looks again right after that, and then the glass breaks.
        public static void Takes(int pips, bool all) { if (pips > 0 || all) { sHolds = false; sHitAt = float.MinValue; } }

        public static void LetGo() { sHolds = false; Mend(); }

        static int Suit() { var me = Injury.Me(); var m = World.DefaultGameObjectInjectionWorld.EntityManager; return me == Entity.Null || !m.HasComponent<SuitComponent>(me) ? -1 : m.GetComponentData<SuitComponent>(me).Current; }

        static void Look(PlayerDamageFXController of)
        {
            sOf = of; sList = Its.Shows.Of(of); sGlass.Clear(); sKnocks.Clear(); sShatter = null;
            for (var i = 0; sList != null && i < sList.Count; i++)
            {
                if (sList[i] == null) continue;
                if (sGlassy.Contains(sList[i].name)) sGlass.Add(i); else if (sList[i].name.StartsWith(Knocks, StringComparison.Ordinal)) sKnocks.Add(i);
                if (sList[i].name == Shatters) sShatter = sList[i];
            }
            if (sGlass.Count < sGlassy.Length || sKnocks.Count == 0) Coop.Log.LogWarning("Harm: a hole may crack the visor too, as " + of.name + " lacks some of " + string.Join(", ", sGlassy) + " and " + Knocks + " in this version of the game. It has: " + (sList == null ? "no list" : string.Join(", ", sList.Select(a => a == null ? "nothing" : a.name))));
        }

        static void BeforeFX(PlayerDamageFXController __instance)
        {
            if (sFuse.Blown) return;
            try
            {
                if (sOf != __instance) Look(__instance);
                if (sHolds) { var suit = Suit(); if (suit >= sHad && (!OwnWounds.Mine.Open || OwnWounds.Suit.Filled(suit))) sHolds = false; }   // filled again, or another life. The kit is in it before OwnWounds hears of that
                if (sHolds) { Held++; TakeOut(sGlass); }
                if (Time.realtimeSinceStartup - sHitAt < Ours) TakeOut(sKnocks);
            }
            catch (Exception e) { Failed(e); }
        }

        static void TakeOut(List<int> places) { foreach (var at in places) { sOut.Add(new KeyValuePair<int, PlayerFXAsset>(at, sList[at])); sList[at] = null; } }

        // Also when the game's own method threw.
        static void AfterFX() { if (sOut.Count == 0) return; foreach (var one in sOut) sList[one.Key] = one.Value; sOut.Clear(); }

        static void Failed(Exception e) { if (sFuse.Blow()) Coop.Log.LogWarning("Harm: a hole breaks the visor too, until the next ship: " + e); }

        // ---- One that is

        // A deadly hit. Somebody who dies of a hole in the glass sees it break, also in Free Play, where their suit stays as it is.
        public static void Pierced(WoundNews news)
        {
            if (sFuse.Blown || (news.Cause != HurtCause.StingerHead && news.Cause != HurtCause.Stinger)) return;
            try { if (InGlass(news)) Break(); }
            catch (Exception e) { Failed(e); }
        }

        // Through the glass, on the way in or out. The place and the way are as the head's bone sees them.
        static bool InGlass(WoundNews news)
        {
            var body = Coop.Kit.Body; var look = Coop.FigureOf(Coop.MyNumber)?.Look; if (body == null || look == null || look.Shape == null || news.Bone != Bones.Head) return false;
            var turn = body.SkinTurned[Bones.Head]; return Visor.Hit(look.Shape, body.SkinAt[Bones.Head] + turn * new P3(news.At.X, news.At.Y, news.At.Z), turn * new P3(news.Way.X, news.Way.Y, news.Way.Z));
        }

        static void Break()
        {
            if (sBroken || (sHolds ? sHad : Suit()) == 0) return;   // the game has done it
            if (sOf == null) { var of = OwnCutter.Own<PlayerDamageFXController>(); if (of == null) return; Look(of); }
            Shatter(true); sBroken = true;
        }

        // In the next life.
        public static void Mend()
        {
            if (!sBroken) return; sBroken = false; if (sOf == null) return;
            try { Shatter(false); }
            catch (Exception e) { Failed(e); }
        }

        static void Shatter(bool breaks)
        {
            if (sShatter == null) return;
            var with = Its.With.Of(sOf); if (breaks) sShatter.Data.Actions.Activate(with); else sShatter.Data.Actions.Deactivate(with);
        }
    }
}
