// The ship builder, another mod by the first author, beside ours (run-local.ps1 -Builder). It is a plugin of its own, so its methods are called by
// their names: what its key F6 and the buttons of its list on the main menu call. When one of them is gone, the run fails and says which.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using UnityEngine;

namespace ShipCoop
{
    static class BuilderTest
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        static string Saved { get { return Path.Combine(Path.Combine(Paths.BepInExRootPath, "ShipBuilder"), "my ships"); } }
        static string[] Ships { get { return Directory.Exists(Saved) ? Directory.GetFiles(Saved, "*.ship.txt") : new string[0]; } }

        static BaseUnityPlugin Find()
        {
            PluginInfo info;
            if (!Chainloader.PluginInfos.TryGetValue("drag0.shipbuilder", out info) || info.Instance == null) throw new InvalidOperationException("The ship builder isn't in the game");
            return info.Instance;
        }

        static FieldInfo Field(object of, string name) { var f = of.GetType().GetField(name, Any); if (f == null) throw new MissingFieldException("The ship builder has no " + name + " any more"); return f; }

        static object Call(Type type, object on, string name, params object[] with)
        {
            var m = type.GetMethod(name, Any);
            if (m == null) throw new MissingMethodException("The ship builder has no " + name + " any more");
            return m.Invoke(on, with);
        }

        static string Trouble { get { var said = Field(Find(), "mTrouble").GetValue(Find()) as string; return string.IsNullOrEmpty(said) ? "" : " It says: " + said; } }
        // The names as they are in its list.
        static string[] Listed { get { var plugin = Find(); return (string[])Call(plugin.GetType().Assembly.GetType("ShipBuilder.ShipFile", true), null, "List", Saved); } }

        static string Verdict(bool good) { return ". RESULT " + (good ? "PASS" : "FAIL"); }
        static void Shot(string folder, string name) { ScreenCapture.CaptureScreenshot(Path.Combine(folder, "builder-" + name + ".png")); }

        public static void Say(Action<string> say) { var info = Find().Info.Metadata; say("BUILDER in the game: " + info.Name + " " + info.Version + ", " + Ships.Length + " saved ships" + Verdict(true)); }

        // F6 in Free Play.
        public static IEnumerator Save(string folder, Action<string> say)
        {
            var plugin = Find(); var before = Ships.Length;
            Call(plugin.GetType(), plugin, "SaveKey");
            yield return Steps.Seconds(1);
            Shot(folder, "saved");
            yield return Steps.Seconds(0.5f);
            var ships = Ships;
            say("BUILDER saved this ship: " + string.Join(", ", ships.Select(s => Path.GetFileName(s) + " with " + new FileInfo(s).Length + " bytes").ToArray()) + "." + Trouble + Verdict(ships.Length == before + 1));
        }

        // The button with a ship's name in its list: the ship loads in Free Play, and whoever hosts shares it.
        public static IEnumerator Play(Coop coop, Action<string> say)
        {
            var plugin = Find(); var names = Listed;
            if (names.Length == 0) throw new InvalidOperationException("The ship builder has no saved ship");
            var play = Field(plugin, "mPlay");
            play.SetValue(plugin, Activator.CreateInstance(play.FieldType, Any, null, new[] { Call(plugin.GetType(), plugin, "FindAndPlay", names[0]) }, null));
            for (var until = Time.realtimeSinceStartup + 180; !coop.ShipReady || Game.Loading; )
            {
                if (Trouble != "" || Time.realtimeSinceStartup > until) throw new TimeoutException("The builder's ship \"" + names[0] + "\" didn't load." + Trouble);
                yield return null;
            }
            say("BUILDER loaded \"" + names[0] + "\". Shared with the others: " + (coop.Level != null) + "." + Trouble + Verdict(coop.Level != null));
        }

        // On the main menu, with a ship in its list: our menu and our list over it, and then its own window.
        public static IEnumerator Menu(Coop coop, string folder, Action<string> say)
        {
            var plugin = Find(); var names = Listed;
            Shot(folder, "menu");
            yield return Steps.Seconds(0.5f);
            coop.PanelOpen = true;
            yield return Steps.Seconds(1);
            var menu = coop.MenuShown;
            Shot(folder, "menu-f8");
            yield return Steps.Seconds(0.5f);
            coop.PanelOpen = false; coop.List.Open = true;
            yield return Steps.Seconds(1);
            var list = coop.List.Open;
            Shot(folder, "menu-f7");
            yield return Steps.Seconds(0.5f);
            coop.List.Open = false;
            yield return Steps.Seconds(0.5f);
            say("BUILDER on the main menu: " + names.Length + " ships in its list, F8 comes " + menu + ", F7 comes " + list + "." + Trouble + Verdict(names.Length > 0 && menu && list));
            if (names.Length == 0) yield break;

            // It closes our menu as long as its own window is open, on purpose. After that ours has to come again.
            Call(plugin.GetType(), plugin, "OpenBuilder", names[0], false);
            yield return Steps.Seconds(8);
            var builder = Field(plugin, "mBuilder").GetValue(plugin);
            Shot(folder, "window");
            yield return Steps.Seconds(0.5f);
            coop.PanelOpen = true;
            yield return Steps.Seconds(0.5f);
            var over = coop.MenuShown;
            if (builder != null) Call(builder.GetType(), builder, "Close", true);
            yield return Steps.Seconds(2);
            var gone = Field(plugin, "mBuilder").GetValue(plugin) == null;
            coop.PanelOpen = true;
            yield return Steps.Seconds(1);
            var again = coop.MenuShown;
            Shot(folder, "menu-after");
            yield return Steps.Seconds(0.5f);
            coop.PanelOpen = false;
            say("BUILDER window: opened " + (builder != null) + ", our menu over it " + over + ", closed " + gone + ", and then F8 comes " + again + ", at the main menu " + Game.AtMainMenu + "." + Trouble + Verdict(builder != null && gone && again && Game.AtMainMenu));
        }
    }
}
