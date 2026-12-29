// The half of a feature that needs the game. The other one, and what happens when it breaks, is in Core\Features.cs.
//
// A new feature: a class like this at the end of its own file, its number and its name in Core\Features.cs, a line in
// Coop.MakeFeatures, and a Hook in Plugin.Awake if it has patches.
using UnityEngine;

namespace ShipCoop
{
    public abstract partial class Feature
    {
        // Give another class its patches with patches.Of(typeof(TheClass)): NameCheck stops the build otherwise.
        public virtual void Patch(PatchSet patches) { }
        public virtual string WithoutPatches => Name;        // for the log, when they don't fit this game
        public virtual bool GoesUnpatched => false;          // it is still worth having then

        public virtual void Boxes() { }                      // onto Hud, in every frame: what belongs to the helmet display
        public virtual void DrawHud() { }                    // in OnGUI, over all that, in the same scale
    }

    // What OnGUI draws on now.
    public static class Paper
    {
        public static float Width, Height, Scale;
        public static GUIStyle Label;

        public static void Take(float scale, GUIStyle label)
        {
            Scale = scale; Width = Screen.width / scale; Height = Screen.height / scale; Label = label;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        }
    }
}
