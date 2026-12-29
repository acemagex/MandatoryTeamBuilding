// A question of ours in the game's own question box, over the job board. It is a copy of the one with which the board asks whether to go on
// with a ship, with other words, so it looks, sounds and is answered like those. It stops no time.
using System;
using System.Linq;
using System.Reflection;
using BBI.Unity.Game;
using Doozy.Engine.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;

namespace ShipCoop
{
    sealed class BoardBox
    {
        static class Its   // filled in by Patch
        {
            public static readonly Private<JobBoardScreenController, PromptPopupSender> Sender = new Private<JobBoardScreenController, PromptPopupSender>("m_ContinueShipPopup");
            public static readonly Private<PromptPopupSender, PromptPopup> Box = new Private<PromptPopupSender, PromptPopup>("m_PopupPrefab");
            public static readonly Private<PromptPopupSender, PromptPopupData> Asks = new Private<PromptPopupSender, PromptPopupData>("m_PopupActions");
            public static readonly Private<PromptPopupData, string> Yes = new Private<PromptPopupData, string>("m_ConfirmLabel"), No = new Private<PromptPopupData, string>("m_DeclineLabel");
            public static readonly Private<PromptPopupData, UnityEvent> OnYes = new Private<PromptPopupData, UnityEvent>("m_OnConfirm"), OnNo = new Private<PromptPopupData, UnityEvent>("m_OnDecline"), OnShow = new Private<PromptPopupData, UnityEvent>("m_OnShow"), OnHide = new Private<PromptPopupData, UnityEvent>("m_OnHide");
            public static readonly Private<LynxPopup, IPopupData> Data = new Private<LynxPopup, IPopupData>("mData");
            public static readonly Private<object> State = new Private<object>(typeof(JobBoardScreenController), "mJobBoardScreenState");   // 0: no question is open
        }

        // The board takes no key while a question is open.
        static readonly MethodInfo sOpens = AccessTools.Method(typeof(JobBoardScreenController), "PopupButtonClicked"), sCloses = AccessTools.Method(typeof(JobBoardScreenController), "PopupCancelButtonClicked");

        public static void Patch(PatchSet patches) { patches.Needs(typeof(Its)); }

        readonly Action<Exception> mBroken;
        JobBoardScreenController mBoard;
        UIView mView;
        PromptPopupData mData;
        LynxPopup mBox;
        int mAnswered = -1;   // in which frame. The board mustn't see that key any more, so it goes on a frame later
        float mNextLook;

        public BoardBox(Action<Exception> broken) { mBroken = broken; }

        public bool Open => mBox != null && mBox.IsSpawned && Its.Data.Of(mBox) == mData;   // the game uses its boxes again for other questions

        // The job board is on the screen, and asks nothing itself.
        public bool Free
        {
            get
            {
                if (mBoard == null)
                {
                    if (Time.unscaledTime < mNextLook) return false;
                    mNextLook = Time.unscaledTime + 1;   // it goes through everything that is loaded
                    mBoard = HabCrew.InScene<JobBoardScreenController>();
                    if (mBoard == null) return false;
                    mView = mBoard.GetComponentsInParent<UIView>(true).FirstOrDefault();
                    if (mView == null || sOpens == null || sCloses == null) throw new InvalidOperationException("the job board isn't as it was");
                }
                return mView.IsVisible && mView.gameObject.activeInHierarchy && Convert.ToInt32(Its.State.Of(mBoard)) == 0;
            }
        }

        // Only while the board is free. answered: true for the button that confirms.
        public void Show(string title, string text, string yes, string no, Action<bool> answered)
        {
            var sender = Its.Sender.Of(mBoard);
            var like = sender == null ? null : Its.Asks.Of(sender);
            if (like == null || Its.Box.Of(sender) == null) throw new InvalidOperationException("the job board has no question box any more");
            var data = new PromptPopupData();
            foreach (var field in AccessTools.GetDeclaredFields(typeof(PromptPopupData))) if (!field.IsStatic) field.SetValue(data, field.GetValue(like));
            data.Title = title; data.Message = text;
            Its.Yes.Set(data, yes); Its.No.Set(data, no);
            Its.OnShow.Set(data, new UnityEvent()); Its.OnHide.Set(data, new UnityEvent());
            Its.OnYes.Set(data, Answer(() => answered(true))); Its.OnNo.Set(data, Answer(() => answered(false)));
            mData = data;
            Main.EventSystem.Post(ShowLynxPopupEvent.GetEvent(Its.Box.Of(sender), data));
            mBox = Resources.FindObjectsOfTypeAll<LynxPopup>().FirstOrDefault(p => Its.Data.Of(p) == data);
            if (mBox == null) throw new InvalidOperationException("the game didn't show the question " + title);
            sOpens.Invoke(mBoard, null);
        }

        // The box closes by itself after an answer.
        UnityEvent Answer(Action does)
        {
            var answered = new UnityEvent();
            answered.AddListener(() =>
            {
                try
                {
                    if (!Open) return;
                    mBox = null; mAnswered = Time.frameCount;
                    does();
                }
                catch (Exception e) { mBroken(e); }
            });
            return answered;
        }

        // In every frame.
        public void Update()
        {
            if (mBox != null && !Open) { mBox = null; mAnswered = Time.frameCount; }   // backed out of, or its screen is gone, and nobody has answered
            if (mAnswered < 0 || Time.frameCount <= mAnswered) return;
            mAnswered = -1;
            if (mBoard != null) sCloses.Invoke(mBoard, null);
        }

        // Without an answer.
        public void Close()
        {
            var box = mBox; var open = Open;
            mBox = null;
            if (open) box.Hide();
            if (mBoard != null && (open || mAnswered >= 0)) sCloses.Invoke(mBoard, null);
            mAnswered = -1;
        }
    }
}
