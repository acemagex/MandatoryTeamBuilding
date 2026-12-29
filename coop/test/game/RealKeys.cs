// Test only. Holds a key, or a button of a gamepad, one step below everything that the game and the mod decide: whether its keys are loaded, whether it is blocked, and who hears it. BeamTest.Press goes around all of that.
// It isn't pressed in Windows itself: the script that starts a run would take that for the owner, and stop the game.
using System.Collections;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using InControl;
using UnityEngine;

namespace ShipCoop
{
    static class RealKeys
    {
        static BindingSource sHeld; static bool sPatched;
        static readonly Private<LynxControls, bool> sFocus = new Private<LynxControls, bool>("mPendingFocusState");

        static void Value(BindingSource __instance, ref float __result) { if (sHeld != null && sHeld.Equals(__instance)) __result = 1; }
        static void State(BindingSource __instance, ref bool __result) { if (sHeld != null && sHeld.Equals(__instance)) __result = true; }

        static void Ready()
        {
            if (sPatched) return;
            sPatched = true; var harmony = new Harmony("local.shipcoop.realkeys"); HarmonyMethod value = new HarmonyMethod(typeof(RealKeys), "Value"), state = new HarmonyMethod(typeof(RealKeys), "State");
            harmony.Patch(AccessTools.Method(typeof(KeyBindingSource), "GetValue", new[] { typeof(InputDevice) }), null, value);
            harmony.Patch(AccessTools.Method(typeof(KeyBindingSource), "GetState", new[] { typeof(InputDevice) }), null, state);
            harmony.Patch(AccessTools.Method(typeof(DeviceBindingSource), "GetValue", new[] { typeof(InputDevice) }), null, value);
            harmony.Patch(AccessTools.Method(typeof(DeviceBindingSource), "GetState", new[] { typeof(InputDevice) }), null, state);
        }

        // Without focus the game takes all its keys away, so it gets to hear that it has it. LynxControls.Update takes it from there. false: as it really is.
        public static void Focus(bool on) { var keys = LynxControls.Instance; if (keys != null) sFocus.Set(keys, on || Application.isFocused); }

        // What this action is bound to, or null: also when the game has no such keys right now.
        static BindingSource Bound(LynxControls.ActionSetAndId act, bool pad)
        {
            var action = LynxControls.Instance == null ? null : LynxControls.Instance.TryGetLoadedPlayerAction(act);
            return action == null ? null : pad ? action.Bindings.FirstOrDefault(b => b is DeviceBindingSource) : action.Bindings.FirstOrDefault(b => b is KeyBindingSource);
        }

        public static bool Has(LynxControls.ActionSetAndId act, bool pad) => Bound(act, pad) != null;
        public static void Hold(LynxControls.ActionSetAndId act, bool pad) { Ready(); sHeld = Bound(act, pad); }
        public static void LetGo() { sHeld = null; }
        public static IEnumerator Press(LynxControls.ActionSetAndId act, bool pad) { Hold(act, pad); yield return Steps.Seconds(0.1f); LetGo(); yield return Steps.Seconds(0.1f); }
    }
}
