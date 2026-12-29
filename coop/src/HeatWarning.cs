// For the one whose suit a stinger heats: a sizzle that rises, a glow at the edges of the view, the most on the side that the beam comes from, and a sign that grows. So they can get away before
// it burns through. At every gore level, as it is their suit that burns.
using UnityEngine;
using Set = ShipCoop.Dials.HotSpots;

namespace ShipCoop
{
    static class HeatWarning
    {
        static readonly HeatSign sNow = new HeatSign();
        static float sHeat; static bool sLit; static Vector3 sTo;   // of this frame
        static Texture2D sAside, sUp, sSign; static GUIStyle sTitle;

        public static HeatSign Now => sNow;   // for tests

        // One of this player's own spots, in every frame. The hottest one counts. to: where the beam comes from, in the world; nothing when that isn't known.
        public static void Feel(float heat, bool lit, Vector3 to) { if (heat > sHeat) { sHeat = heat; sLit = lit; sTo = to; } }

        // After all of them.
        public static void Late()
        {
            sNow.Step(sHeat, sLit, Time.deltaTime); sHeat = 0;
            if (sNow.Shows) OurSounds.KeepOwn(Heard.Sizzle, sNow.Loud);   // it ends by itself
        }

        public static void End() { sHeat = 0; sNow.Step(0, false, 0); }

        public static void Draw(float width, float height, GUIStyle label)
        {
            if (!sNow.Shows || Set.Warning <= 0 || Event.current.type != EventType.Repaint) return;
            if (sTitle == null)
            {
                sTitle = new GUIStyle(label) { fontSize = 24, alignment = TextAnchor.UpperCenter }; sAside = Fades(true); sUp = Fades(false);
                sSign = Pings.Shape((x, y) => Mathf.Min(Mathf.Min(y + 24, ((26 - y) * 28 - Mathf.Abs(x) * 50) / 57.3f), Mathf.Max(Mathf.Max(Mathf.Abs(x) - 3, -5 - y), y - 11), Mathf.Max(Mathf.Max(Mathf.Abs(x) - 3, -17 - y), y + 11)));   // as at the grapple
            }
            var strong = sNow.Bright * Set.Warning / 100; var hot = Color.Lerp(new Color(1, 0.25f, 0.05f), new Color(1, 0.6f, 0.2f), sNow.Heat); var eyes = LynxCameraController.MainCameraTransform;
            HeatSign.Edges(eyes == null ? new P3() : BodyMeshes.P(eyes.InverseTransformDirection(sTo)), out var left, out var right, out var top, out var bottom);
            var deep = height * (0.12f + 0.16f * sNow.Heat);
            Edge(new Rect(0, 0, deep, height), sAside, new Rect(0, 0, 1, 1), hot, strong * left); Edge(new Rect(width - deep, 0, deep, height), sAside, new Rect(1, 0, -1, 1), hot, strong * right);
            Edge(new Rect(0, height - deep, width, deep), sUp, new Rect(0, 0, 1, 1), hot, strong * bottom); Edge(new Rect(0, 0, width, deep), sUp, new Rect(0, 1, 1, -1), hot, strong * top);

            var size = 72 * sNow.Size; var y = height * 0.27f;   // above the crosshair, and below what the game shows at the top
            hot.a = Mathf.Clamp01(strong + 0.3f); GUI.color = hot; GUI.DrawTexture(new Rect((width - size) / 2, y - size / 2, size, size), sSign);
            GUI.Label(new Rect(0, y + 50, width, 34), "SUIT BURNING", sTitle); GUI.color = Color.white;
        }

        static void Edge(Rect where, Texture2D fades, Rect part, Color color, float strong) { color.a = Mathf.Clamp01(strong * 0.7f); GUI.color = color; GUI.DrawTextureWithTexCoords(where, fades, part); }

        // From the left to the right, or from the bottom up: full at first, then nothing.
        static Texture2D Fades(bool aside)
        {
            const int many = 64; var made = new Texture2D(aside ? many : 1, aside ? 1 : many, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp }; var all = new Color[many];
            for (var i = 0; i < many; i++) { var left = 1 - i / (many - 1f); all[i] = new Color(1, 1, 1, left * left); }
            made.SetPixels(all); made.Apply(); return made;
        }
    }
}
