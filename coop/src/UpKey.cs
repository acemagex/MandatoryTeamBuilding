// The player's own "thrust up" key, mouse button or gamepad button, for breaking free. While a player is held the mod turns
// that action off, so that tapping it doesn't also move them, and the game then reports no presses of it. What it is bound
// to can still be read.
using System.Linq;
using BBI.Unity.Game;
using InControl;
using UnityEngine;
using Act = BBI.Unity.Game.GameplayActions.GameplayActionSet;

namespace ShipCoop
{
    static class UpKey
    {
        static PlayerAction Action { get { return LynxControls.Instance == null ? null : LynxControls.Instance.TryGetLoadedPlayerAction(Act.ThrustMoveUp); } }

        public static bool Down
        {
            get
            {
                var action = Action;
                if (action == null || action.Bindings.Count == 0) return Input.GetKey(KeyCode.Space);   // nobody may get stuck because they have no such key
                var pad = InputManager.ActiveDevice;
                foreach (var binding in action.Bindings) if (binding.GetState(pad)) return true;
                return false;
            }
        }

        static bool OnPad(BindingSource binding) { return binding.BindingSourceType == BindingSourceType.DeviceBindingSource || binding.BindingSourceType == BindingSourceType.UnknownDeviceBindingSource; }

        // What to tell the player: the one for what they are playing with now, if there is one.
        public static string Name
        {
            get
            {
                var action = Action;
                if (action == null || action.Bindings.Count == 0) return "Space";
                var last = LynxControls.Instance.LastInputType;
                var pad = last == BindingSourceType.DeviceBindingSource || last == BindingSourceType.UnknownDeviceBindingSource;
                var name = (action.Bindings.FirstOrDefault(b => OnPad(b) == pad) ?? action.Bindings[0]).Name;
                return string.IsNullOrEmpty(name) ? "thrust up" : name;
            }
        }
    }
}
