// Copies of parts of the game's screens, for something of ours that has to look like it: nothing of the game runs on them, and nobody can
// click them. The layout and the colours of the game's theme stay.
using System;
using System.Linq;
using Doozy.Engine.Themes;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipCoop
{
    static class GameCopy
    {
        // Made where nothing is on, so that nothing of it runs before it is ours. shape: what of it is needed, while the game's scripts are still on it.
        // Keep the place or the picture of a part, never a script such as its Button: that is gone afterwards, and the field that has it throws when it's used.
        public static GameObject Of(GameObject like, Transform to, string name, Action<GameObject> shape = null)
        {
            var aside = new GameObject("Ship Co-op"); aside.SetActive(false);
            try
            {
                var copy = UnityEngine.Object.Instantiate(like, aside.transform, false);
                copy.name = name;
                shape?.Invoke(copy);
                foreach (var seen in copy.GetComponentsInChildren<Graphic>(true)) seen.raycastTarget = false;
                var going = copy.GetComponentsInChildren<MonoBehaviour>(true).Where(p => p != null && !Stays(p)).ToList();
                while (going.Count > 0)
                {
                    // Unity leaves a script that another one on the same object needs, and only its log says so. Most stand behind what they need, but on the rows of the options one stands before it.
                    var next = Mathf.Max(0, going.FindLastIndex(p => !going.Exists(o => o != p && o.gameObject == p.gameObject && Needs(o, p))));
                    UnityEngine.Object.DestroyImmediate(going[next]);
                    going.RemoveAt(next);
                }
                copy.transform.SetParent(to, false);
                return copy;
            }
            finally { UnityEngine.Object.Destroy(aside); }
        }

        public static bool Stays(MonoBehaviour part) => part is Graphic || part is ILayoutElement || part is ILayoutController || part is ThemeTarget;

        static bool Needs(MonoBehaviour one, MonoBehaviour other) => one.GetType().GetCustomAttributes(typeof(RequireComponent), true).Cast<RequireComponent>().Any(n => Is(n.m_Type0, other) || Is(n.m_Type1, other) || Is(n.m_Type2, other));
        static bool Is(Type type, MonoBehaviour part) => type != null && type.IsInstanceOfType(part);

        // Only these parts of it stay, with what they are in, and all of that is on.
        public static void Only(Transform of, params Transform[] kept)
        {
            for (var i = of.childCount - 1; i >= 0; i--)
            {
                var part = of.GetChild(i);
                if (!Array.Exists(kept, k => k.IsChildOf(part))) { UnityEngine.Object.DestroyImmediate(part.gameObject); continue; }
                part.gameObject.SetActive(true);
                if (Array.IndexOf(kept, part) < 0) Only(part, kept);
            }
        }

        const float Beyond = 16;

        // One line of text that we colour, whatever the theme says. What is too long ends in dots. But a line that is higher than its box isn't shown at all then, and
        // some of ours are lower than the game's. So it may reach beyond its box, on the sides where that doesn't move it.
        public static void Plain(TextMeshProUGUI text, TextAlignmentOptions align)
        {
            foreach (var theme in text.GetComponents<ThemeTarget>()) UnityEngine.Object.DestroyImmediate(theme);
            text.enableAutoSizing = false; text.enableWordWrapping = false; text.overflowMode = TextOverflowModes.Ellipsis;
            text.richText = false; text.alignment = align;
            var room = text.margin;
            if (text.verticalAlignment != VerticalAlignmentOptions.Top) room.y -= Beyond;
            if (text.verticalAlignment != VerticalAlignmentOptions.Bottom) room.w -= Beyond;
            text.margin = room;
        }
    }
}
