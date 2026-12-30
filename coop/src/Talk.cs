// Text chat between the players. Enter opens it (T is the game's scanner), Enter sends, Escape closes it. Lines show in the game's own comms
// box, where the crew's lines show, with the player's name above. The field to type in stands above those.
// The game's controls are off while typing, so the letters don't move the player.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BBI.Unity.Game;
using BepInEx.Configuration;
using Doozy.Engine.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipCoop
{
    public static class Talk
    {
        public static Coop Coop;
        public static ConfigEntry<bool> On;
        public static readonly List<string> Lines = new List<string>();   // the latest, for the menu
        public static int Sent, Shown, InComms;                            // for tests

        const string Prefix = "ShipCoop";
        static readonly TypeBox sBox = new TypeBox("chat", Chat.Longest) { Yes = "Send", No = "Cancel" };
        public static TypeBox Field => sBox;                               // for tests

        public static bool Typing { get { return TypeBox.Any; } }           // here, or what goes with a problem report: the keys mean nothing else then
        public static bool Able;                                            // the feature is on
        static readonly Fuse sComms = new Fuse(FeatureId.Comms);            // the game's comms box. Without it the lines are messages
        static bool sHasComms;

        static class Its   // the game's comms box. Filled in by Patch, so a problem here only turns this feature off
        {
            public static readonly Private<SubtitleUIController, bool> Visible = new Private<SubtitleUIController, bool>("mSubtitlesVisible");
            public static readonly Private<SubtitleEntry, float> HideTime = new Private<SubtitleEntry, float>("mHideTime");
            public static readonly Private<SubtitleEntry, SubtitleTalkingHeadContainer> Head = new Private<SubtitleEntry, SubtitleTalkingHeadContainer>("m_HeadLeft");
            public static readonly Private<SubtitleEntry, SubtitleHeaderContainer> Header = new Private<SubtitleEntry, SubtitleHeaderContainer>("m_SubtitleHeader");
            public static readonly Private<SubtitleHeaderContainer, LocalizedTextMeshProUGUI> Who = new Private<SubtitleHeaderContainer, LocalizedTextMeshProUGUI>("m_LocCharacterName");
            public static readonly Private<SubtitleHeaderContainer, GameObject> Where = new Private<SubtitleHeaderContainer, GameObject>("m_CharacterLocationBackground");
            public static readonly Private<SubtitleEntry, UIView> View = new Private<SubtitleEntry, UIView>("m_SubtitleView");
            public static readonly Private<SubtitleEntry, LocalizedTextMeshProUGUI> Line = new Private<SubtitleEntry, LocalizedTextMeshProUGUI>("m_LocSubLine");
            public static readonly Private<SubtitleEntry, TalkingHeadsSettings> Settings = new Private<SubtitleEntry, TalkingHeadsSettings>("m_Settings");
        }

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            patches.Add(typeof(SubtitleEntry), "ShowSubtitleSegment", before: "BeforeSegment");
            patches.Add(typeof(SpeechSettings), "GetCharacterSubtitlePriority", before: "BeforeRank", optional: true);
            patches.Apply();
            sHasComms = true;
        }

        // How the game ranks who may speak over whom. It doesn't know the players, and logged an error for each of their lines.
        // Below all of the crew (0 to 4), as before: a player's line waits for theirs.
        static bool BeforeRank(string character, ref int __result)
        {
            if (character == null || !character.StartsWith(Prefix)) return true;
            __result = -1;
            return false;
        }

        public static void Update()
        {
            var can = Coop != null && Coop.Session != null && On.Value && GameSession.CurrentGameState == GameSession.GameState.Gameplay && !Game.Loading && !Coop.PanelOpen;
            if (!can) { if (sBox.Open) Stop(); return; }
            if (!sBox.Open)
            {
                if (!Typing && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) Begin();
                return;
            }
            Place();
            var did = sBox.Update();
            if (did == TypeBox.Did.Enter) Send(); else if (did == TypeBox.Did.Escape) Stop();
        }

        // Also called by the F8 menu. Without Update nobody would give the controls back.
        public static void Begin()
        {
            if (!Able || sBox.Open) return;
            PictureOf(Coop.Session == null ? 0 : Coop.Session.Me, Coop.MyName);   // Steam may need a moment to fetch it, and the line shows it
            Place();
            sBox.Begin("To the crew", "Say something");
        }

        // Above both lines of the comms box, also while nobody speaks, so that it doesn't jump when somebody begins. It goes higher for a warning at a grapple, for the clock of
        // somebody who is dying while the crew speak, as that goes above their lines then, and for lines that reach higher than usual.
        const float AboveCrew = 304;
        static void Place()
        {
            var warning = Coop.Catch != null && Coop.Catch.Showing ? Coop.Catch.Top + 10 : 0;
            var clock = DyingScreen.Shown ? DyingScreen.Top + 16 : 0;
            sBox.Low = Mathf.Max(HudSpace.Bottom(AboveCrew, 0), warning, clock);
        }

        public static void Stop() { sBox.End(); }

        static void Send()
        {
            var text = Wire.Text(sBox.Text, Chat.Longest);
            Stop();
            if (text.Length == 0 || Coop.Session == null) return;
            Coop.Session.Send(Msg.Chat, new Chat { Text = text }.ToBytes());
            Sent++;
            Show(Coop.Session.Me, Coop.MyName, text);
        }

        // A line from a player, this one included.
        public static void Show(int player, string name, string text)
        {
            PictureOf(player, name);   // Steam may need a moment to fetch it
            Lines.Add(name + ": " + text);
            if (Lines.Count > 30) Lines.RemoveAt(0);
            Shown++;
            Coop.Log.LogInfo("Chat: " + name + ": " + text);
            if (!On.Value) return;
            RimLight.Speaks(player, Time.timeAsDouble);
            var comms = false;
            if (sHasComms && !sComms.Blown) try { comms = Comms(player, name, text); } catch (Exception e) { Coop.Blew(sComms, e); }
            if (!comms) Coop.Tell(name + ": " + text, 8);
        }

        // ---- The game's comms box

        static readonly Dictionary<int, string> sNames = new Dictionary<int, string>();

        static bool Comms(int player, string name, string text)
        {
            var ui = UnityEngine.Object.FindObjectsOfType<SubtitleUIController>().FirstOrDefault(u => u.isActiveAndEnabled);
            if (ui == null || !Its.Visible.Of(ui)) return false;   // subtitles turned off: the message line instead
            sNames[player] = name;
            var seconds = Mathf.Clamp(2.5f + text.Length * 0.06f, 3, 10);
            if (sEvent == null) sEvent = AccessTools.Method(AccessTools.TypeByName("BBI.Unity.Game.LynxSubtitleEvent"), "GetEvent");   // the game keeps it to itself
            Main.EventSystem.Post((Carbon.Core.Events.EventBase)sEvent.Invoke(null, new object[] { text, Prefix + player, "TEXTONLY", "", true, seconds }));
            return true;
        }

        // ---- Steam pictures

        public static int Pictured;   // for tests: lines shown with a picture
        static readonly Dictionary<string, Sprite> sPictures = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, float> sAsked = new Dictionary<string, float>();
        static Texture2D sBackdrop;

        // The game draws its portraits through a camera with a flicker; a picture of our own lies over that square.
        static void Overlay(SubtitleEntry entry, Sprite picture)
        {
            var head = Its.Head.Of(entry);
            if (head == null) return;
            var old = head.transform.Find("Ship Co-op picture");
            if (picture == null) { if (old != null) old.gameObject.SetActive(false); return; }
            Image image;
            if (old != null) image = old.GetComponent<Image>();
            else
            {
                image = Ui.Fill(head.transform, "Ship Co-op picture", Color.white);
                var r = image.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(3, 3); r.offsetMax = new Vector2(-3, -3);
            }
            image.sprite = picture; image.preserveAspect = true;
            image.gameObject.SetActive(true);
            image.transform.SetAsLastSibling();
        }

        static Texture Backdrop()
        {
            if (sBackdrop == null)
            {
                sBackdrop = new Texture2D(4, 4) { hideFlags = HideFlags.HideAndDontSave };
                var dark = new Color(0.09f, 0.11f, 0.13f);
                sBackdrop.SetPixels(Enumerable.Repeat(dark, 16).ToArray());
                sBackdrop.Apply();
            }
            return sBackdrop;
        }

        // A player's Steam picture, or null: not through Steam, or Steam still fetching it (asked again in a while).
        public static Sprite PictureOf(int player, string name)
        {
            Sprite sprite;
            var key = player + "/" + name;
            if (sPictures.TryGetValue(key, out sprite)) return sprite;
            float last;
            if (sAsked.TryGetValue(key, out last) && Time.unscaledTime - last < 2) return null;
            sAsked[key] = Time.unscaledTime;
            try
            {
                var steam = Coop.SteamLink;
                if (steam == null || !SteamManager.Initialized) return null;
                var me = Coop.Session != null && player == Coop.Session.Me;
                var id = me ? Steamworks.SteamUser.GetSteamID() : steam.MemberNamed(name);
                if (!id.IsValid()) return null;
                var texture = SteamLobby.Picture(id, me);
                if (texture == null) return null;
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
                sprite.hideFlags = HideFlags.HideAndDontSave;
                sPictures[key] = sprite;
                return sprite;
            }
            catch (Exception e) { Coop.Log.LogInfo("Chat: no Steam picture for a player: " + e.GetBaseException().Message); return null; }
        }

        static MethodInfo sEvent;
        static Color? sNameColor;

        // The game showing a line in its comms box: a player's line has no portrait or character of its own.
        static bool BeforeSegment(SubtitleEntry __instance, SubtitleUIController.SubtitleSegment __0)
        {
            try
            {
                var character = __0.Character;
                var name = Name(__instance);
                if (character == null || !character.StartsWith(Prefix))
                {
                    Overlay(__instance, null);   // a crew line: their own portrait
                    if (name != null && sNameColor.HasValue) name.color = sNameColor.Value;   // as it was, for the crew
                    return true;
                }
                int player; int.TryParse(character.Substring(Prefix.Length), out player);
                string who; if (!sNames.TryGetValue(player, out who)) who = "Player";
                Fill(__instance, who, __0.LocalizedContent, player);
                var duration = __0.Duration; var hide = __0.HideTime;
                AccessTools.Property(typeof(SubtitleEntry), "TimeRemaining").SetValue(__instance, duration + hide, null);
                Its.HideTime.Set(__instance, hide);
                AccessTools.Property(typeof(SubtitleEntry), "Character").SetValue(__instance, character, null);
                InComms++;
                return false;
            }
            catch (Exception e) { Coop.Blew(sComms, e); return true; }
        }

        static TextMeshProUGUI Name(SubtitleEntry entry)
        {
            var header = Its.Header.Of(entry);
            var loc = header == null ? null : Its.Who.Of(header);
            return loc == null ? null : loc.TMProText;
        }

        // The entry's box, line and name, without a portrait.
        static void Fill(SubtitleEntry entry, string who, string text, int player)
        {
            var view = Its.View.Of(entry);
            if (view != null) view.Show(false);
            var line = Its.Line.Of(entry).TMProText;
            line.text = text;
            line.alignment = TextAlignmentOptions.Left;
            Its.Where.Of(Its.Header.Of(entry)).SetActive(false);
            var name = Name(entry);
            if (!sNameColor.HasValue) sNameColor = name.color;
            name.gameObject.SetActive(true);
            name.text = who.ToUpperInvariant();
            name.color = player >= 0 && player < Avatar.Suits.Length ? Color.Lerp(Avatar.Suits[player], Color.white, 0.35f) : sNameColor.Value;
            // Their Steam picture where the crew's portraits go, with the game's frame and flicker; none: text only.
            var picture = PictureOf(player, who);
            object shake = null;
            if (picture != null)
                try { var settings = Its.Settings.Of(entry); shake = settings.GetType().GetMethod("GetPortraitShakeSettings").Invoke(settings, new object[] { "" }); }
                catch (Exception) { shake = null; }
            if (picture != null && shake == null) picture = null;   // the game's portrait needs this; without it, no picture
            AccessTools.Method(typeof(SubtitleEntry), "ShowHeadImage").Invoke(entry, new object[] { picture, shake, true, picture != null, picture == null ? null : Backdrop() });
            AccessTools.Method(typeof(SubtitleEntry), "ShowSubtitleBracket").Invoke(entry, new object[] { true, picture == null });
            Overlay(entry, picture);
            if (picture != null) Pictured++;
        }
    }

    sealed class ChatFeature : Feature
    {
        readonly Coop mCoop;
        public ChatFeature(Coop coop) { mCoop = coop; }
        public override FeatureId Is => FeatureId.Chat;
        public override When Runs => When.Always;       // the setting isn't asked in Wanted: with it off, the menu still lists what was said
        public override string WithoutPatches => "Chat lines won't show in the comms box";
        public override bool GoesUnpatched => true;     // they show as messages then
        public override void Patch(PatchSet patches) { Talk.Patch(patches.Of(typeof(Talk))); }
        public override void Receive(Inbox on) { on.Receive(Messages.Chat, (frame, line) => { if (mCoop.Knows(frame.From) || frame.From == 0) Talk.Show(frame.From, mCoop.NameOf(frame.From), line.Text); }); }
        public override void Begin(int visit) { Talk.Able = true; }
        public override void Late() { Talk.Update(); }
        public override void End() { Talk.Able = false; Talk.Stop(); }
    }
}
