// What this PC's own player can't do without an arm (docs\design\damage-and-death.md, D20). Without the tool arm no tool comes out, and the left hand
// presses buttons and takes kits: the game lets it do that only while the right one is busy. Without any hand only the kiosk can be opened (the owner, 27 December 2026).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BBI.Unity.Game;
using HarmonyLib;
using InControl;
using UnityEngine;
using Act = BBI.Unity.Game.GameplayActions.GameplayActionSet;

namespace ShipCoop
{
    static class LostArms
    {
        // The game's list of blocked keys doesn't remember who blocked one, and forgets all of them when a level is left. So it is looked at in every frame.
        static readonly Act[] sTools =
        {
            Act.SelectCutter, Act.SelectGrapple, Act.ActivateScanner, Act.SelectDemoCharge, Act.ToolMenu, Act.GrappleFire, Act.PlaceTether, Act.CutterFire, Act.CutterAltFire,
            Act.DemoChargeFire, Act.DemoChargeAltFire, Act.RightHandGrab
        };
        static readonly Act[] sDead = Catching.sAll.Concat(sTools).Append(Act.Interact).Distinct().ToArray();   // for the short death of Free Play
        static readonly HashSet<Act> sBlocked = new HashSet<Act>();   // by us, to turn on again

        static readonly MethodInfo sSet = AccessTools.Method(typeof(EquipmentController), "SetEquipment"), sRelease = AccessTools.Method(typeof(GrabController), "ReleaseGrabForHand"),
            sRight = AccessTools.PropertyGetter(typeof(GrabController), "RightHand");

        static Coop Coop => Coop.Instance;
        static bool NoTools => OwnWounds.Mine.Lost(OpenWounds.ToolArm);
        static bool NoLeft => OwnWounds.Mine.Lost(OpenWounds.OtherArm);

        // Without these the keys are blocked all the same, but the game can still draw a tool by itself, and nobody presses a button with the left hand.
        public static void Patch(PatchSet patches)
        {
            patches.Add(typeof(EquipmentController), "EquipEquipment", before: "BeforeEquip", optional: true);
            patches.Add(typeof(GrabController), "StartInteractGrab", before: "BeforePress", rewrite: "Presses", optional: true);
        }

        static void BeforeEquip(ref EquipmentController.Equipment __0) { if (NoTools) __0 = EquipmentController.Equipment.None; }

        // What the left hand holds goes first: it can't press with it.
        static void BeforePress(GrabController __instance)
        {
            if (!NoTools || NoLeft) return;
            try { if (__instance.LeftHand.CurrentHandState == HandGrab.HandState.Success) sRelease.Invoke(__instance, new object[] { __instance.LeftHand, true }); }
            catch (Exception e) { Coop.Log.LogWarning("Harm: the left hand keeps what it holds: " + e.GetBaseException().Message); }
        }

        static HandGrab Pressing(GrabController hands) => NoTools && !NoLeft ? hands.LeftHand : hands.RightHand;

        // Another number of places means another version of the game. Then the game chooses the hand.
        static IEnumerable<CodeInstruction> Presses(IEnumerable<CodeInstruction> code)
        {
            var all = code.ToList(); var found = all.Where(c => c.Calls(sRight)).ToArray();
            if (found.Length != 2) throw new Exception("the hand that presses is chosen in " + found.Length + " places, not in 2");
            foreach (var one in found) { one.opcode = OpCodes.Call; one.operand = AccessTools.Method(typeof(LostArms), "Pressing"); }
            return all;
        }

        // A limb of this player has just come off.
        public static void Off(int limb)
        {
            if (limb != OpenWounds.ToolArm && limb != OpenWounds.OtherArm) return;
            try
            {
                var hands = OwnCutter.Own<GrabController>(); if (hands == null) return;
                if (limb == OpenWounds.ToolArm)
                {
                    Main.EventSystem.Post(ForceReleaseEvent.GetEvent(ForceReleaseEvent.ReleaseState.Grapple, null));
                    var tools = OwnCutter.Own<EquipmentController>(); if (tools != null) sSet.Invoke(tools, new object[] { EquipmentController.Equipment.GrappleHook });   // BeforeEquip makes none of it
                }
                sRelease.Invoke(hands, new object[] { limb == OpenWounds.ToolArm ? hands.RightHand : hands.LeftHand, true });
            }
            catch (Exception e) { Coop.Log.LogWarning("Harm: a lost hand still holds something: " + e.GetBaseException()); }
        }

        // Every frame.
        public static void Update()
        {
            var want = ShortDeath.Now ? sDead : !NoTools && !NoLeft ? Array.Empty<Act>() : (NoTools ? sTools : Array.Empty<Act>()).Concat(NoLeft ? new[] { Act.LeftHandGrab } : Array.Empty<Act>()).Concat(NoTools && NoLeft && !AtKiosk() ? new[] { Act.Interact } : Array.Empty<Act>()).ToArray();
            if (want.Length > 0 || sBlocked.Count > 0) Block(want);
            Answer();
        }

        // ---- What tells them that it is gone

        static readonly List<Act> sKeys = new List<Act> { Act.SelectCutter, Act.SelectGrapple, Act.ActivateScanner, Act.SelectDemoCharge, Act.ToolMenu, Act.CutterFire, Act.CutterAltFire, Act.GrappleFire, Act.PlaceTether, Act.DemoChargeFire };
        static readonly Act[] sOther = { Act.LeftHandGrab, Act.Interact, Act.Throw };   // what the other hand still does. A key that is for both isn't one of a tool now
        static bool sDown = true;             // also while it can't be seen, so that a key that was held all along isn't a press
        public static bool? TestDown;         // for tests: as if a tool's key was down, or none was
        public static int Answered;           // for tests: how many of them were told of

        // A key of a tool does nothing any more, and nobody would know why: so each press is answered.
        static void Answer()
        {
            if (!NoTools || ShortDeath.Now || GameSession.CurrentGameState != GameSession.GameState.Gameplay || !Harm.Focused || Controls.Held) { sDown = true; return; }
            var down = TestDown ?? Down(); if (down && !sDown) { Answered++; Coop.Tell("TOOL ARM LOST", 3); }
            sDown = down;
        }

        // The game reports no presses of a key that is blocked. What it is bound to can still be read, as in UpKey.cs.
        static bool Down()
        {
            var keys = LynxControls.Instance; if (keys == null || keys.TryGetLoadedPlayerAction(Act.Interact) == null) return true;   // none of them is loaded right now
            var pad = InputManager.ActiveDevice;
            for (var i = sKeys.Count - 1; i >= 0; i--)
            {
                var action = keys.TryGetLoadedPlayerAction(sKeys[i]); if (action == null) { sKeys.RemoveAt(i); continue; }   // another version of the game: it would write an error into the log each time
                for (var k = 0; k < action.Bindings.Count; k++) if (action.Bindings[k].GetState(pad) && !Shared(keys, action.Bindings[k])) return true;
            }
            return false;
        }

        static bool Shared(LynxControls keys, BindingSource with)
        {
            foreach (var act in sOther) { var action = keys.TryGetLoadedPlayerAction(act); if (action != null && action.Bindings.Any(b => b.Equals(with))) return true; }
            return false;
        }

        // ---- The kiosk

        static InteractionController sLooks; static InteractableObject sAt; static bool sKiosk;

        // What this player looks at now is the button of a kiosk. It takes one press, and the game moves no hand to it. The game finds what one looks at whether the key is blocked or not.
        public static bool AtKiosk()
        {
            if (sLooks == null) sLooks = OwnCutter.Own<InteractionController>();
            var at = sLooks == null ? null : sLooks.CurrentInteractable; if (at == null) return false;
            if (at != sAt) { sAt = at; sKiosk = IsKiosk(at); }
            return sKiosk;
        }

        // The only button beside a shop's window.
        public static bool IsKiosk(InteractableObject button)
        {
            var side = button.transform.parent;
            return side != null && side.GetComponentInChildren<VendingMachineUIController>(true) != null && side.GetComponentsInChildren<InteractableObject>(true).Length == 1;
        }

        // For the short death of Free Play. True when one was open.
        internal static bool Shut()
        {
            var open = false; foreach (var shop in Resources.FindObjectsOfTypeAll<VendingMachineUIController>()) if (shop.IsVendingMachineUIControllerActive && shop.gameObject.scene.IsValid()) { shop.Deactivate(); open = true; }
            return open;
        }

        static void Block(Act[] want)
        {
            var service = ActionBlockerService.Instance; if (service == null) { sBlocked.Clear(); return; }
            foreach (var act in sBlocked.Where(a => Array.IndexOf(want, a) < 0).ToArray()) { sBlocked.Remove(act); if (service.IsActionBlocked(act)) service.UnBlockAction(act, false); }
            foreach (var act in want) if (!service.IsActionBlocked(act)) { service.BlockAction(act); sBlocked.Add(act); }
        }

        public static bool Blocks(Act act) => sBlocked.Contains(act);   // for tests
        public static void LetGo() { if (sBlocked.Count > 0) Block(Array.Empty<Act>()); }
    }
}
