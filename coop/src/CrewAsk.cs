// START ANYWAY? The host is asked in the game's own question box, over the job board, while somebody can't get ready yet. It is the box
// with which the board asks its own questions, with other words, so it looks, sounds and is answered like those. It doesn't stop time.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;

namespace ShipCoop
{
    sealed class CrewAsk : CrewPlace
    {
        static class Its   // filled in by Patch
        {
            public static readonly Private<JobBoardScreenController, PromptPopupSender> Sender = new Private<JobBoardScreenController, PromptPopupSender>("m_ContinueShipPopup");
            public static readonly Private<PromptPopupSender, PromptPopup> Box = new Private<PromptPopupSender, PromptPopup>("m_PopupPrefab");
            public static readonly Private<PromptPopupSender, PromptPopupData> Asks = new Private<PromptPopupSender, PromptPopupData>("m_PopupActions");
            public static readonly Private<PromptPopupData, string> Yes = new Private<PromptPopupData, string>("m_ConfirmLabel"), No = new Private<PromptPopupData, string>("m_DeclineLabel");
            public static readonly Private<PromptPopupData, UnityEvent> OnYes = new Private<PromptPopupData, UnityEvent>("m_OnConfirm"), OnNo = new Private<PromptPopupData, UnityEvent>("m_OnDecline"), OnShow = new Private<PromptPopupData, UnityEvent>("m_OnShow"), OnHide = new Private<PromptPopupData, UnityEvent>("m_OnHide");
            public static readonly Private<LynxPopup, IPopupData> Data = new Private<LynxPopup, IPopupData>("mData");
        }

        static readonly MethodInfo sOpens = AccessTools.Method(typeof(JobBoardScreenController), "PopupButtonClicked");   // the board waits until its question is answered

        JobBoardScreenController mBoard;
        PromptPopupSender mSender;
        PromptPopupData mData;
        LynxPopup mBox, mGone;   // mGone: still fading out. The game doesn't show a second one of that name meanwhile
        string mText;

        public override string Name => "question box";
        public bool Up => mBox != null && Its.Data.Of(mBox) == mData;   // the game uses its boxes again for other questions

        public static void Patch(PatchSet patches) { patches.Needs(typeof(Its)); }

        protected override bool Found => mBoard != null;

        protected override bool Look()
        {
            var board = HabCrew.InScene<JobBoardScreenController>();
            if (board == null) return false;
            mSender = There(Its.Sender.Of(board), "question before a ship is continued");
            There(Its.Box.Of(mSender), "question box"); There(Its.Asks.Of(mSender), "words for its question box");
            There(sOpens, "way to keep the job board waiting");
            mBox = mGone = null;
            mBoard = board;
            return true;
        }

        protected override void Keep(CrewSeen seen, bool news)
        {
            if (mGone != null && (!mGone.IsSpawned || Its.Data.Of(mGone) != mData)) mGone = null;
            if (!HabCrew.Asking) { Close(); return; }
            if (mBox != null && !Up) { mBox = null; HabCrew.CloseLater(mBoard); HabCrew.Do(CrewDoes.Stop, 0); return; }   // the screen it was on is gone, and nobody said yes
            var text = string.Join("\n", CrewWords.Ask(HabCrew.Missing, HabCrew.MissingInCall));
            if (mBox != null && text != mText) Close();   // one of them came home, or their call is over
            if (mBox == null && mGone == null && CrewScreens.Board.Open) Show(text);   // its place is on that screen. Elsewhere in the Hab the sentence at the top asks (HabCrew.Press)
        }

        void Show(string text)
        {
            // A copy of the board's own, for the sound, the place and what it locks meanwhile.
            var data = new PromptPopupData(); var like = Its.Asks.Of(mSender);
            foreach (var field in AccessTools.GetDeclaredFields(typeof(PromptPopupData))) if (!field.IsStatic) field.SetValue(data, field.GetValue(like));
            data.Title = CrewWords.Question; data.Message = text;
            Its.Yes.Set(data, "START"); Its.No.Set(data, "WAIT");
            Its.OnShow.Set(data, new UnityEvent()); Its.OnHide.Set(data, new UnityEvent());
            Its.OnYes.Set(data, Answer(CrewDoes.Start)); Its.OnNo.Set(data, Answer(CrewDoes.Stop));
            mData = data; mText = text;
            Main.EventSystem.Post(ShowLynxPopupEvent.GetEvent(Its.Box.Of(mSender), data));
            mBox = Resources.FindObjectsOfTypeAll<LynxPopup>().FirstOrDefault(p => Its.Data.Of(p) == data);
            if (mBox == null) throw new InvalidOperationException("the game didn't show the question whether to start");
            sOpens.Invoke(mBoard, null);
        }

        // The box closes by itself after an answer.
        UnityEvent Answer(CrewDoes does)
        {
            var answered = new UnityEvent();
            answered.AddListener(() =>
            {
                try
                {
                    if (!Up || !HabCrew.Asking) return;
                    mGone = mBox; mBox = null;
                    HabCrew.CloseLater(mBoard);
                    HabCrew.Do(does, 0);
                    CrewScreens.Again();
                }
                catch (Exception e) { CrewScreens.Broke(e); }
            });
            return answered;
        }

        void Close()
        {
            if (mBox == null) return;
            var box = mBox; var up = Up;
            mBox = null;
            if (!up) return;
            mGone = box;
            HabCrew.CloseLater(mBoard);
            box.Hide();
        }

        protected override void GiveBack() { Close(); mGone = null; }
    }
}
