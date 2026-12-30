// New limbs at the kiosk (docs\design\replacement-limb.md): one more line in its list, which is there only while this player misses a limb, and the bill. The host decides each sale and who pays (Hitting.Buys, HitJudge.Sells).
// The line is made like the game's own, from a copy of the med kit's data. But a press on it is ours alone: the game reports each of its sales to its maker, by name, and nothing of a mod may turn up there.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BBI.Unity.Game;
using Carbon.Audio.Unity;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    static class LimbShop
    {
        const float LookAgain = 0.25f;   // seconds between two looks for an open kiosk

        static class Its
        {
            public static readonly Private<VendingMachineUIController, List<VendingMachineItemUI>> Lines = new Private<VendingMachineUIController, List<VendingMachineItemUI>>("mItems");
            public static readonly Private<VendingMachineUIController, LocalizedTextMeshProUGUI> About = new Private<VendingMachineUIController, LocalizedTextMeshProUGUI>("m_DescriptionValue");
            public static readonly Private<VendingMachineItemUI, VendingMachineItemData> Data = new Private<VendingMachineItemUI, VendingMachineItemData>("mData");
            public static readonly Private<VendingMachineItemUI, VendingMachinePurchaseBase> Does = new Private<VendingMachineItemUI, VendingMachinePurchaseBase>("mPurchaseAction");
            public static readonly Private<VendingMachineItemUI, LocalizedTextMeshProUGUI> Called = new Private<VendingMachineItemUI, LocalizedTextMeshProUGUI>("m_NameLabel");
            public static readonly Private<VendingMachineItemUI, UnityWwiseObjectIDWrapper> Sold = new Private<VendingMachineItemUI, UnityWwiseObjectIDWrapper>("m_OnPurchaseAudio");
            public static readonly Private<VendingMachineItemUI, UnityWwiseObjectIDWrapper> Denied = new Private<VendingMachineItemUI, UnityWwiseObjectIDWrapper>("m_OnPurchaseDeniedAudio");
            public static readonly Private<VendingMachineItemData, float> Cost = new Private<VendingMachineItemData, float>("m_Cost");
            public static readonly Private<VendingMachineItemData, ScriptableConditionAsset> Only = new Private<VendingMachineItemData, ScriptableConditionAsset>("m_ScriptableCondition");   // the med kit isn't sold to the healthy
            public static readonly Private<VendingMachineItemData, InventoryItemAsset> Kept = new Private<VendingMachineItemData, InventoryItemAsset>("m_ItemAsset");
            public static readonly Private<VendingMachineItemData, VendingMachinePurchaseBase> Then = new Private<VendingMachineItemData, VendingMachinePurchaseBase>("m_OnPurchaseAction");
            public static readonly MethodInfo Add = AccessTools.Method(typeof(VendingMachineUIController), "AddItem");
        }

        static Coop Coop => Coop.Instance;
        static VendingMachineUIController sShop; static VendingMachineItemUI sLine; static VendingMachineItemData sData; static bool sNone;   // sNone: this kiosk sells no med kit, so there is nothing to copy
        static readonly GameLabels sLabels = new GameLabels();
        static float sLook; static double sAsked = -1;   // when the host was asked, and hasn't answered yet

        public static bool Able;                         // the feature is on
        public static VendingMachineItemUI Line => sLine != null && sLine.gameObject.activeSelf ? sLine : null;   // for tests
        public static int Sold, Paid;                    // for tests: limbs that this player got, and what they paid for some, in $

        public static void Patch(PatchSet patches) { patches.Needs(typeof(Its)); patches.Add(typeof(VendingMachineItemUI), "OnClick", before: "BeforeClick"); }

        // Every frame.
        public static void Update()
        {
            var limb = Harm.Here && !Harm.FreePlay ? NewLimbs.Next(OwnWounds.Mine) : 0;
            if (sAsked >= 0 && Session.Now - sAsked > Dials.Wounds.Sale) { sAsked = -1; if (limb > 0) { Sounds(false); Coop.Tell(NewLimbs.None, 5); } }
            if (limb == 0) { if (Line != null) Hide(); return; }
            if (!Opened()) return;
            if (sLine == null && (sNone || !Make())) return;
            var price = (float)Dials.Wounds.NewLimb; if (sData.Cost != price) { Its.Cost.Set(sData, price); sLine.SetData(sData, null, sShop); sLine.UpdateState(); }
            if (!sLine.gameObject.activeSelf) { sLine.gameObject.SetActive(true); sShop.Initialize(false); sShop.UpdateButtonStates(); }   // the kiosk reads its list again, and what is chosen stays so
            sLabels.Write(Its.Called.Of(sLine), NewLimbs.Line(limb));
            if (sLine.IsSelected) sLabels.Write(Its.About.Of(sShop), NewLimbs.About(limb));
        }

        // The kiosk that is open now. Nothing is looked for before this player misses a limb.
        static bool Opened()
        {
            if (GameSession.CurrentGameState != GameSession.GameState.NIS) return false;
            if (sShop != null && sShop.IsVendingMachineUIControllerActive) return true;
            if (Time.unscaledTime < sLook) return false;
            sLook = Time.unscaledTime + LookAgain;
            var open = Resources.FindObjectsOfTypeAll<VendingMachineUIController>().FirstOrDefault(s => s.IsVendingMachineUIControllerActive && s.gameObject.scene.IsValid()); if (open == null) return false;
            if (open != sShop) { Remove(); sShop = open; sNone = false; }
            return true;
        }

        static bool Make()
        {
            var lines = Its.Lines.Of(sShop); var kit = lines.FirstOrDefault(l => l != null && Its.Does.Of(l) is PurchaseHealth);
            if (kit == null) { sNone = true; Coop.Log.LogWarning("New limbs: this kiosk sells no med kit, so it sells no limbs either"); return false; }
            var from = Its.Data.Of(kit); sData = new VendingMachineItemData();
            foreach (var field in typeof(VendingMachineItemData).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)) field.SetValue(sData, field.GetValue(from));
            Its.Cost.Set(sData, Dials.Wounds.NewLimb); Its.Only.Set(sData, null); Its.Kept.Set(sData, null); Its.Then.Set(sData, null);
            Its.Add.Invoke(sShop, new object[] { sData, kit.transform.parent }); sLine = lines[lines.Count - 1]; sLine.gameObject.SetActive(false);
            return true;
        }

        // Whoever has it chosen right now gets the first line instead, or keys and gamepad would hang on a line that isn't there.
        static void Hide()
        {
            var open = sShop != null && sShop.IsVendingMachineUIControllerActive;
            if (open && sLine.IsSelected) sShop.Initialize(true);
            sLine.gameObject.SetActive(false); if (open) sShop.Initialize(false);
        }

        static void Remove()
        {
            if (sLine != null)
            {
                Hide(); if (sShop != null) Its.Lines.Of(sShop).Remove(sLine);
                sLine.transform.SetParent(null, false); UnityEngine.Object.Destroy(sLine.gameObject);   // out of the list at once, and not only at the end of the frame
            }
            sLabels.GiveBack(); sLine = null; sData = null; sShop = null; sNone = false;
        }

        static bool BeforeClick(VendingMachineItemUI __instance)
        {
            if (sLine == null || __instance != sLine) return true;
            try { Press(); } catch (Exception e) { sAsked = -1; Coop.Log.LogWarning("New limbs: a press on the line did nothing: " + e); }
            return false;
        }

        static void Press()
        {
            var limb = NewLimbs.Next(OwnWounds.Mine);
            if (limb == 0 || sAsked >= 0 || Coop.Session == null) { Sounds(false); if (limb > 0 && Coop.Session == null) Coop.Tell(NewLimbs.Alone, 6); return; }
            sAsked = Session.Now; Hitting.Buys(limb);
        }

        // On every PC: one gets the limb, and one pays. Often it is the same one. No window plays a part in it. A sale that is said again costs nothing, and whoever knows of it does nothing.
        public static void Sells(LimbBack back)
        {
            var me = Coop.Session.Me; string who = Coop.NameOf(back.Player), pays = Coop.NameOf(back.Payer);
            Coop.Log.LogInfo("New limbs: " + (back.Player == me ? "this player" : who) + " has limb " + back.Limb + " again, without the wounds up to " + back.Last + " in it. " + (back.Payer == me ? "This player" : pays) + " pays $" + back.Price);
            var then = back.Player == me && back.Life == Noticing.Past.Life ? OwnWounds.NewLimb(back.Limb, back.Last) : null; if (then == null && back.Price == 0) return;
            if (NewLimbs.Pays(back, me, then != null)) Pay(back.Price);
            if (back.Player == me && then == null)   // they have died meanwhile, or a new host hasn't heard of all their wounds
            {
                sAsked = -1; Coop.Log.LogInfo("New limbs: this player doesn't get it" + (back.Payer == me ? ", and doesn't pay" : ""));
                if (OwnWounds.Mine.Lost(back.Limb)) { Sounds(false); Coop.Tell(NewLimbs.None, 5); }
            }
            else if (back.Player == me)
            {
                sAsked = -1; Sold++; if (Line != null) Sounds(true);
                Coop.Tell(NewLimbs.Bought(back.Limb, back.Price, back.Payer == me ? null : pays) + then, 8);
            }
            else if (back.Payer == me && back.Price > 0) Coop.Tell(NewLimbs.Billed(who, back.Price), 8, true);
        }

        // As the kiosk does it, but without its report. The game lets the credits go below zero.
        static void Pay(int price)
        {
            if (price <= 0) return;
            try { Main.EventSystem.Post(CurrencyChangedEvent.Subtract(Main.Instance.MainSettings.PlayerSettings.CreditsCurrencyAsset.ID, price)); Paid += price; }
            catch (Exception e) { Coop.Log.LogWarning("New limbs: $" + price + " weren't taken from this player: " + e); }
        }

        static void Sounds(bool sold)
        {
            if (sLine == null) return;
            try { Main.EventSystem.Post(MasterSFXEvent.GetEvent((sold ? Its.Sold : Its.Denied).Of(sLine).WwiseObjectIDWrapper)); }
            catch (Exception e) { Coop.Log.LogWarning("New limbs: the kiosk makes no sound: " + e.Message); }
        }

        public static void End() { Able = false; sAsked = -1; Remove(); }
    }

    sealed class LimbShopFeature : Feature
    {
        public override FeatureId Is => FeatureId.LimbShop;
        public override When Runs => When.InShip;
        public override string WithoutPatches => "The kiosk sells no new limbs";
        public override void Patch(PatchSet patches) { LimbShop.Patch(patches.Of(typeof(LimbShop))); }
        public override void Begin(int visit) { LimbShop.Able = true; }
        public override void Update() { LimbShop.Update(); }
        public override void End() { LimbShop.End(); }
    }
}
