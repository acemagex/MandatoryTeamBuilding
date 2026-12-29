using System.Collections.Generic;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    // Words of ours on the game's own labels, and the game's own back on them afterwards. The game writes its own again whenever such a
    // label comes on, so Write has its turn in every frame.
    sealed class GameLabels
    {
        readonly List<LocalizedTextMeshProUGUI> mOurs = new List<LocalizedTextMeshProUGUI>();

        public static LocalizedTextMeshProUGUI In(GameObject part) { return part == null ? null : part.GetComponentInChildren<LocalizedTextMeshProUGUI>(true); }

        // Null: the game's own.
        public void Write(LocalizedTextMeshProUGUI label, string text)
        {
            if (label == null || label.TMProText == null) return;
            if (text == null) { if (mOurs.Remove(label)) label.RefreshText(); return; }
            if (label.TMProText.text == text) return;
            if (!mOurs.Contains(label)) mOurs.Add(label);
            label.TMProText.text = text;
        }

        public void GiveBack()
        {
            foreach (var label in mOurs) if (label != null) label.RefreshText();
            mOurs.Clear();
        }
    }
}
