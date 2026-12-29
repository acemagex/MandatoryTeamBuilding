// The game's own pictures of keys, mouse buttons and gamepad buttons, for our prompts. What the player has changed in the game's settings shows as they set it.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using InControl;
using UnityEngine;

namespace ShipCoop
{
    public struct KeyPicture
    {
        public Sprite Sprite;      // null: the game has none for this key, or it isn't loaded yet
        public string Letters;     // for that: the name in brackets
    }

    static class KeyPictures
    {
        static readonly Dictionary<BindingSource, KeyPicture> sBound = new Dictionary<BindingSource, KeyPicture>();
        static readonly Dictionary<KeyCode, KeyPicture> sKeys = new Dictionary<KeyCode, KeyPicture>();
        static string sPad;        // the kind of gamepad that they were looked up for

        // The one of an action for what the player holds now: the keyboard and mouse, or a gamepad. otherwise: when nothing is bound to it.
        public static KeyPicture Of(LynxControls.ActionSetAndId act, string otherwise)
        {
            var binding = Binding(act);
            if (binding == null) return new KeyPicture { Letters = "[" + otherwise + "]" };
            var pad = InputManager.ActiveDevice.DeviceStyle.ToString();
            if (pad != sPad) { sPad = pad; sBound.Clear(); }
            if (sBound.TryGetValue(binding, out var known)) return known;
            var name = binding is KeyBindingSource key ? key.Control.GetInclude(0).ToString() : binding is MouseBindingSource mouse ? mouse.Control.ToString() : binding is DeviceBindingSource button ? button.Control.ToString() : "";
            var made = new KeyPicture { Sprite = Find(name, OnPad(binding)), Letters = "[" + (string.IsNullOrEmpty(binding.Name) ? otherwise : binding.Name) + "]" };
            if (made.Sprite != null) sBound[binding] = made;
            return made;
        }

        // One of the keys that are ours, from the settings file.
        public static KeyPicture Of(KeyCode key)
        {
            if (sKeys.TryGetValue(key, out var known)) return known;
            var made = new KeyPicture { Sprite = Find(KeyNames.OfGame(key.ToString()), false), Letters = "[" + key + "]" };
            if (made.Sprite != null) sKeys[key] = made;
            return made;
        }

        static bool OnPad(BindingSource binding) => binding.BindingSourceType == BindingSourceType.DeviceBindingSource || binding.BindingSourceType == BindingSourceType.UnknownDeviceBindingSource;

        static BindingSource Binding(LynxControls.ActionSetAndId act)
        {
            var controls = LynxControls.Instance; var action = controls == null ? null : controls.TryGetLoadedPlayerAction(act);
            if (action == null || action.Bindings.Count == 0) return null;
            var last = controls.LastInputType; var pad = last == BindingSourceType.DeviceBindingSource || last == BindingSourceType.UnknownDeviceBindingSource;
            return action.Bindings.FirstOrDefault(b => OnPad(b) == pad) ?? action.Bindings[0];
        }

        // The game's list goes by the same names as InControl, which reads the keys for it.
        static Sprite Find(string name, bool pad)
        {
            var all = Main.Instance == null || Main.Instance.MainSettings == null ? null : Main.Instance.MainSettings.ControlSpriteListAsset;
            if (all == null || !Enum.TryParse(name, true, out LynxConfigurableControlOptions.ConfigKey key)) return null;
            var from = !pad ? all.MKB_ControlSprites : sPad.StartsWith("PlayStation", StringComparison.Ordinal) ? all.PS4_ControlSprites : sPad == "Xbox360" ? all.X360_ControlSprites : all.XboxOne_ControlSprites;
            return from != null && from.TryGetValue(key, out var asset) && asset != null ? asset.Data.Sprite : null;
        }
    }
}
