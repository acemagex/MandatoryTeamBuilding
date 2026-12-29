// The way out of a shift while others are in the session (docs\design\co-op-menu.md). The host is asked first, as it is the end for the whole crew,
// or they go on without the host. For a guest the way home in the bay is grey: only the host ends the shift.
//
// The host's questions are the game's own, with other words, in the box in which the game has its Yes held. All that a Yes does there stays the game's.
// Grey is a state that the game has for whatever can't be used: it draws that and takes no key. We only say why, and make the sound for it.
// Whoever gets past either of them is still stopped by Campaign.MayEnd.
using System;
using System.Linq;
using System.Reflection;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;
using Act = BBI.Unity.Game.GameplayActions.GameplayActionSet;

namespace ShipCoop
{
    static class SiteLead
    {
        const string HoldBox = "Prefabs/UI/Common Elements/Prompts/PRF_UI_Prompt_Default_PressAndHold.prefab";   // the game's only box with a picture that fills. In the bay nothing else loads it
        const string Blocked = "sfx_fuel_vent_console_interact_fail";
        const float Every = 0.25f, Settles = 0.25f;   // seconds. Settles: so long a new question takes no key, or the press that opened it would go on in it
        const int Looks = 20;                         // for the way home, one a second, before the log says that there is none

        static class Its   // filled in by Patch
        {
            public static readonly Private<ProcessMasterJackEntry, TriggerableComponent> Home = new Private<ProcessMasterJackEntry, TriggerableComponent>("EnterHabTrigger");       // in a career
            public static readonly Private<ProcessMasterJackEntry, TriggerableComponent> Menu = new Private<ProcessMasterJackEntry, TriggerableComponent>("GoToMainMenuTrigger");   // in Free Play
            public static readonly Private<PauseMenuController, GameObject> Abandon = new Private<PauseMenuController, GameObject>("m_AbandonShiftButton");
            public static readonly Private<ShowPromptPopup, PromptPopupSender> Sender = new Private<ShowPromptPopup, PromptPopupSender>("m_PromptPopup");
            public static readonly Private<PromptPopupSender, PromptPopup> Box = new Private<PromptPopupSender, PromptPopup>("m_PopupPrefab");
            public static readonly Private<PromptPopupSender, PromptPopupData> Asks = new Private<PromptPopupSender, PromptPopupData>("m_PopupActions");
            public static readonly Private<PromptPopupData, string> Yes = new Private<PromptPopupData, string>("m_ConfirmLabel"), No = new Private<PromptPopupData, string>("m_DeclineLabel");
            public static readonly Private<PromptPopupData, bool> Hold = new Private<PromptPopupData, bool>("m_UsePressAndHoldConfirmation");
            public static readonly Private<PromptPopup, Image> Fill = new Private<PromptPopup, Image>("m_PressAndHoldFillImage");
            public static readonly Private<PromptPopup, int> Waits = new Private<PromptPopup, int>("mFrameInputLock");   // for so many frames it takes no key
            public static readonly Private<LynxPopup, IPopupData> Data = new Private<LynxPopup, IPopupData>("mData");
            public static readonly Private<InteractableObject, EntityBlueprintComponent> Entity = new Private<InteractableObject, EntityBlueprintComponent>("mEBC");
            public static readonly Private<InteractionUIController, LocalizedTextMeshProUGUI> About = new Private<InteractionUIController, LocalizedTextMeshProUGUI>("m_DescriptionLabel");
            public static readonly MethodInfo Held = AccessTools.PropertyGetter(typeof(PromptPopup), "ConfirmIsPressed");
        }

        public static Action<Exception> Broke = e => { };   // the feature's
        static bool sOn;

        // The host's question
        static bool sLoads;
        static AsyncOperationHandle<GameObject> sLoad;      // kept until the game closes: its boxes are used again
        static PromptPopup sBox;                            // ours, while it may take no key yet
        static PromptPopupData sData;                       // what our last one asks
        static float sFrom;                                 // when it takes one

        // The guest's way home
        static InteractableObject sDoor, sShown;            // sShown: what the game's prompt on the screen is about
        static bool sGrey;
        static float sNext; static int sLooks;

        public static bool Grey => sGrey && sDoor != null && !sDoor.IsInteractable;   // for tests, as all of these
        public static InteractableObject Door => sDoor != null ? sDoor : Find();
        public static bool Shown => sShown != null && sShown == Door;
        public static int Refused;                          // so often a guest heard that it is blocked
        public static PromptPopup Asking => sData == null ? null : Resources.FindObjectsOfTypeAll<PromptPopup>().FirstOrDefault(p => p.IsSpawned && Its.Data.Of(p) == sData);
        public static float Filled(PromptPopup box) { var fill = Its.Fill.Of(box); return fill == null ? -1 : fill.fillAmount; }

        static Coop Coop => Coop.Instance;

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            patches.Add(typeof(ShowPromptPopup), "ShowPrompt", before: "BeforeAsk");
            patches.Add(typeof(InteractionUIController), "SetContent", after: "AfterContent");
        }

        public static void Begin()
        {
            sOn = true;
            if (sLoads) return;
            sLoads = true;
            sLoad = Addressables.LoadAssetAsync<GameObject>(HoldBox);
        }

        public static void Update()
        {
            LetSettle();
            if (Time.unscaledTime >= sNext) { Turn(Campaign.HostEnds); sNext = Time.unscaledTime + (sDoor == null ? 1 : Every); }
            if (!sGrey || !Shown || !Coop.Playing || Talk.Typing || !LynxControlExtensions.GetInputWasPressed(LynxControls.Instance, Act.Interact)) return;
            Refused++;
            Main.EventSystem.Post(MasterSFXEvent.GetEvent(Listening.Id(Blocked)));
        }

        // A question that is open stays: it is the game's.
        public static void LetGo()
        {
            sOn = false; sBox = null; sNext = 0; sLooks = 0;
            try { Turn(false); } finally { sDoor = sShown = null; sGrey = false; }
        }

        // ---- The host is asked

        static bool BeforeAsk(ShowPromptPopup __instance)
        {
            if (!sOn) return true;
            try { return !Ask(__instance); }
            catch (Exception e) { Broke(e); return true; }   // then the game asks as it always does
        }

        // False: the game asks its own.
        static bool Ask(ShowPromptPopup from)
        {
            var home = false; var leaves = false;
            var entry = HabCrew.InScene<ProcessMasterJackEntry>();
            if (entry != null) { home = Under(from, Its.Home.Of(entry)); leaves = Under(from, Its.Menu.Of(entry)); }
            var menu = PauseMenuController.Instance; var abandon = menu == null ? null : Its.Abandon.Of(menu);
            leaves |= abandon != null && from.transform.IsChildOf(abandon.transform);
            if (!home && !leaves) return false;
            var asks = CoopWords.BeforeGoing(home, Coop.Session != null && Coop.Session.IsHost, Campaign.Able, Coop.CoopNow().Others);
            if (asks == null) return false;

            var sender = Its.Sender.Of(from); var hold = Holds();
            var data = new PromptPopupData(); var like = Its.Asks.Of(sender);
            foreach (var field in AccessTools.GetDeclaredFields(typeof(PromptPopupData))) if (!field.IsStatic) field.SetValue(data, field.GetValue(like));
            data.Title = asks.Title; data.Message = asks.Text;
            Its.No.Set(data, asks.No); Its.Yes.Set(data, asks.Yes); Its.Hold.Set(data, hold != null && asks.Hold);
            Main.EventSystem.Post(ShowLynxPopupEvent.GetEvent(hold != null ? hold : Its.Box.Of(sender), data));
            sData = data; sBox = Asking; sFrom = Time.unscaledTime + Settles;
            if (sBox == null) Coop.Log.LogWarning("SiteLead: the game didn't show \"" + asks.Title + "\", so it asks its own question");
            return sBox != null;
        }

        static bool Under(Component part, Component top) { return top != null && part.transform.IsChildOf(top.transform); }

        // The box in which Yes is held. Null: it isn't there, or no longer as we know it, and in any other box a Yes that is held would count at once.
        static PromptPopup Holds()
        {
            if (!sLoads || !sLoad.IsDone || sLoad.Status != AsyncOperationStatus.Succeeded || sLoad.Result == null) return null;
            var box = sLoad.Result.GetComponent<PromptPopup>();
            return box == null || Its.Fill.Of(box) == null ? null : box;
        }

        // The key that opened it is often the one for Yes, and still down. It has to be let go first. The game forgets for a frame that a key is down, so that isn't enough.
        static void LetSettle()
        {
            if (sBox == null) return;
            if (Its.Data.Of(sBox) != sData) { sBox = null; return; }
            if ((bool)Its.Held.Invoke(sBox, null)) sFrom = Mathf.Max(sFrom, Time.unscaledTime + 0.1f);
            if (Time.unscaledTime >= sFrom) sBox = null; else Its.Waits.Set(sBox, 2);
        }

        // ---- The guest's way home

        static void Turn(bool grey)
        {
            if (sDoor == null)
            {
                sGrey = false;   // it went with its scene
                if (!grey || sLooks >= Looks) return;
                sDoor = Find();
                if (sDoor == null && ++sLooks == Looks) Coop.Log.LogWarning("SiteLead: no way home in this bay, so it isn't grey. The shift is the host's all the same");
                if (sDoor == null) return;
            }
            if (!EntityBlueprintComponent.IsValid(Its.Entity.Of(sDoor))) return;
            if (grey ? !sDoor.IsInteractable : !sGrey) return;   // it is so already, or the game has it off by itself
            sGrey = grey;
            sDoor.SetInteractable(!grey);
        }

        // Beside the script that the game runs on it.
        static InteractableObject Find()
        {
            var entry = HabCrew.InScene<ProcessMasterJackEntry>();
            for (var at = entry == null ? null : entry.transform; at != null; at = at.parent)
            {
                var things = at.GetComponentsInChildren<InteractableObject>(true);
                if (things.Length > 0) return things.Length == 1 ? things[0] : null;
            }
            return null;
        }

        // What the prompt is about has changed, or whether it can be used. Null: the prompt has gone.
        static void AfterContent(InteractionUIController __instance, InteractableObject __0)
        {
            sShown = __0;
            if (!sOn || !sGrey || __0 == null || __0 != sDoor) return;
            try { Its.About.Of(__instance).ClearLocalizedID(CoopWords.LeadOnly); }
            catch (Exception e) { Broke(e); }
        }
    }

    // When it breaks, or alone, the game asks its own questions, and a guest who says Yes is told that only the host can end the shift.
    sealed class SiteLeadFeature : Feature
    {
        public SiteLeadFeature() { SiteLead.Broke = Broke; }
        public override FeatureId Is => FeatureId.SiteLead;
        public override When Runs => When.Together;
        public override string WithoutPatches => "The host isn't asked before the shift ends for everybody, and a guest's way home isn't grey";
        public override void Patch(PatchSet patches) { SiteLead.Patch(patches.Of(typeof(SiteLead))); }
        public override void Begin(int visit) { SiteLead.Begin(); }
        public override void Update() { SiteLead.Update(); }
        public override void End() { SiteLead.LetGo(); }
    }
}
