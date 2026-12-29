// Two questions about the story of a career, on its own job board and in the game's own question box:
//   - Whether the steps come back that it missed in other players' ships (the owner, 27 December 2026). They are asked once. After a no it isn't
//     asked again: the co-op menu has a switch for it, as long as something is missing.
//   - Whether to skip the next steps, when they have played those with a friend. Until there is an answer it is asked in every Hab.
// What they say is in Core\StoryWords.cs, and what they do in Story.cs.
using UnityEngine;

namespace ShipCoop
{
    sealed class StoryAskFeature : Feature
    {
        const float Settle = 1;   // seconds that the board has been on the screen, so that nobody answers with the key that opened it

        enum Topic { None, Missed, Known }

        readonly Coop mCoop;
        readonly BoardBox mBox;
        Topic mTopic;             // what the open box is about
        bool mAsked;              // whether the missed ones come back, in this Hab
        bool mFailed;             // skipping didn't work in this Hab, so it isn't offered there again
        bool mLoad, mPlays;       // the Hab has to load again, once the box is gone. The second: as the next step plays, and not as it was skipped
        float mSince = -1;
        public static bool Shown; // for tests

        public StoryAskFeature(Coop coop) { mCoop = coop; mBox = new BoardBox(Broke); }
        public override FeatureId Is => FeatureId.StoryAsk;
        public override When Runs => When.Always;
        public override string WithoutPatches => "Nobody is asked about the story of their career: steps that they know play again. The co-op menu still has a switch for missed ones";
        public override void Patch(PatchSet patches) { BoardBox.Patch(patches.Of(typeof(BoardBox))); }

        public override void Begin(int visit) { Story.Asking(true); }

        // A guest is about to leave for somebody else's story. And two questions at once would both be answered with one key.
        Topic Now()
        {
            if (!Campaign.InHab || (mCoop.Session != null && !mCoop.Session.IsHost) || HabCrew.Asking || HabCrew.Seconds >= 0) return Topic.None;
            // The missed ones first: whether they come back decides what comes next, and that only holds from the next Hab on.
            if (Story.Missing != null && Story.Wants == null) return mAsked && mTopic != Topic.Missed ? Topic.None : Topic.Missed;
            return Story.Known.Length > 0 && !mAsked && !mFailed ? Topic.Known : Topic.None;
        }

        public override void Update()
        {
            mBox.Update();
            Shown = mBox.Open;
            if (!Campaign.InHab) { mAsked = false; mFailed = false; mLoad = false; }
            if (Shown) { if (Now() != mTopic) mBox.Close(); return; }
            mTopic = Topic.None;
            if (mLoad) { mLoad = false; mSince = -1; Story.LoadHab(mPlays); return; }
            var topic = Now();
            if (topic == Topic.None || !mBox.Free) { mSince = -1; return; }
            if (mSince < 0) mSince = Time.unscaledTime;
            if (Time.unscaledTime - mSince < Settle) return;
            mSince = -1; mTopic = topic;
            if (topic == Topic.Missed)
            {
                mAsked = true;
                mBox.Show(StoryWords.Question, string.Join("\n", StoryWords.Ask(Story.Missing, Story.Done.Keys)), StoryWords.Yes, StoryWords.No, Story.Answer);
            }
            else mBox.Show(StoryWords.Known, string.Join("\n", StoryWords.AskSkip(Story.Known, Story.Done, Story.PlayBrings)), StoryWords.Skip, StoryWords.Play, Answered);
        }

        void Answered(bool skip)
        {
            mPlays = !skip;
            if (!skip) { mLoad = Story.Play(); return; }
            var why = Story.Skip();
            if (why == null) { mLoad = true; return; }
            mFailed = true;
            mCoop.Log.LogWarning("Story: nothing was skipped, as " + why);
            mCoop.Tell("That part of your story couldn't be skipped. Nothing has changed, and you're asked again the next time.", 12);
        }

        public override void End() { Story.Asking(false); mBox.Close(); Shown = false; mTopic = Topic.None; mAsked = false; mFailed = false; mLoad = false; mSince = -1; }
    }
}
