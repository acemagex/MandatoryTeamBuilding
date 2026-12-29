// What the player presses on a page of ours in the game's menus. With the keyboard and with a gamepad it is whatever they have set for the
// game's own pages. Each of its menus has its own list of actions, and only the one of the menu that is open is on, so all of them are asked.
using System.Linq;
using BBI.Unity.Game;
using Doozy.Engine.Themes;
using HarmonyLib;
using InControl;
using UnityEngine;
using UnityEngine.UI;
using Id = BBI.Unity.Game.LynxControls.ActionSetAndId;

namespace ShipCoop
{
    struct MenuPress
    {
        public int Down, Across, Tab;      // -1, 0 or 1
        public bool Yes, No, Holds;        // Holds: the key for Yes is down
    }

    static class MenuKeys
    {
        static class Its   // filled in by Patch
        {
            public static readonly Private<Image> Picture = new Private<Image>(AccessTools.TypeByName("BBI.Unity.Game.ContextualButtonPrompt"), "m_PromptImage");   // of a type that the game keeps to itself
            public static readonly Private<SpriteTargetImage> Themed = new Private<SpriteTargetImage>(AccessTools.TypeByName("BBI.Unity.Game.ContextualButtonPrompt"), "m_SpriteTargetImage");
        }

        public static void Patch(PatchSet patches) { patches.Needs(typeof(Its)); }

        sealed class Set { public Id Yes, No, Back, Next, Before, Ways; }

        static readonly Set[] sSets =
        {
            new Set { Yes = FrontEndActions.FrontEndActionSet.Confirm, No = FrontEndActions.FrontEndActionSet.Decline, Back = FrontEndActions.FrontEndActionSet.Back,
                Next = FrontEndActions.FrontEndActionSet.NextTab, Before = FrontEndActions.FrontEndActionSet.PreviousTab, Ways = FrontEndActions.FrontEndActionSet.NavigateComposite },
            new Set { Yes = PausedActions.PausedActionSet.Confirm, No = PausedActions.PausedActionSet.Decline, Back = PausedActions.PausedActionSet.Back,
                Next = PausedActions.PausedActionSet.NextTab, Before = PausedActions.PausedActionSet.PreviousTab, Ways = PausedActions.PausedActionSet.NavigateComposite },
            new Set { Yes = NISActions.NISActionSet.Confirm, No = NISActions.NISActionSet.Decline, Back = NISActions.NISActionSet.Back,
                Next = NISActions.NISActionSet.NextTab, Before = NISActions.NISActionSet.PreviousTab, Ways = NISActions.NISActionSet.NavigateComposite },
        };

        public static readonly System.Type Prompt = AccessTools.TypeByName("BBI.Unity.Game.ContextualButtonPrompt");   // the game's script that shows a key
        public static MenuPress? Test;     // for a test: this, once, instead of what is pressed

        // Once a frame while something of ours is open. What it has seen, the game doesn't see any more. yes: whether a press of that key counts
        // by now. A test's waits until it does.
        public static MenuPress Take(bool yes)
        {
            if (Test != null) { var press = Test.Value; if (press.Yes && !yes) return new MenuPress(); Test = null; return press; }
            var got = new MenuPress(); var keys = LynxControls.Instance;
            if (keys == null) return got;
            foreach (var set in sSets)
            {
                got.Holds |= LynxControlExtensions.GetInputIsPressed(keys, set.Yes);
                got.Yes |= Pressed(keys, set.Yes);
                got.No |= Pressed(keys, set.No) | Pressed(keys, set.Back);
                if (Pressed(keys, set.Next)) got.Tab = 1;
                if (Pressed(keys, set.Before)) got.Tab = -1;
                var ways = keys.TryGetLoadedInputControl<PlayerTwoAxisAction>(set.Ways);
                if (ways == null) continue;
                if (Went(ways.Up)) got.Down = -1;
                if (Went(ways.Down)) got.Down = 1;
                if (Went(ways.Left)) got.Across = -1;
                if (Went(ways.Right)) got.Across = 1;
            }
            got.Yes &= yes;
            return got;
        }

        static bool Pressed(LynxControls keys, Id action)
        {
            if (!LynxControlExtensions.GetInputWasPressed(keys, action)) return false;
            LynxControlExtensions.ClearInputState(keys, action);
            return true;
        }

        static bool Went(OneAxisInputControl way)
        {
            if (!way.WasPressed && !way.WasRepeated) return false;
            way.ClearInputState();
            return true;
        }

        // ---- Their pictures

        public enum Key { Yes, No, Next, Before }

        // The image in which the game shows a key on this part, as long as its script for that is there. Null: it has none.
        public static Image On(Component part)
        {
            var prompt = part.GetComponentInChildren(Prompt, true);
            if (prompt == null) return null;
            var themed = Its.Themed.Of(prompt);
            return themed != null ? themed.GetComponent<Image>() : Its.Picture.Of(prompt);
        }

        // In the menu that is open now. Null: the game has none, or no menu is open.
        public static Sprite Picture(Key key)
        {
            var keys = LynxControls.Instance; var set = keys == null ? null : sSets.FirstOrDefault(s => keys.TryGetLoadedPlayerAction(s.Yes) != null);
            return set == null ? null : KeyPictures.Of(key == Key.Yes ? set.Yes : key == Key.No ? set.No : key == Key.Next ? set.Next : set.Before, "").Sprite;
        }
    }

    // The picture of a key on a copy of something of the game's, whose own script for it is gone. It follows when the player takes a gamepad.
    sealed class MenuKeyPicture
    {
        readonly Image mImage; readonly MenuKeys.Key mKey;
        float mNext;

        public MenuKeyPicture(Image image, MenuKeys.Key key) { mImage = image; mKey = key; }

        public void Update()
        {
            if (Time.unscaledTime < mNext) return;
            mNext = Time.unscaledTime + 0.2f;
            var picture = MenuKeys.Picture(mKey);
            if (picture != null && mImage.sprite != picture) mImage.sprite = picture;
        }
    }
}
