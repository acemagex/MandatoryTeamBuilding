// A stand-in host's stay in the Hab, for a guest who waits for them in the Hab of their own career: run-local.ps1 -Role join -Career -Resume -Kept fromhab
// (test\game\FromHabTest.cs). At first the host is at work in the ship that they share. Three words in the chat move them: "home", and there "ready", or "anyway" for a start without the others. What the
// crew hears is worked out by the same rules as on a real host's PC (ReadyUp.cs), with the ships that one had on their board when this was recorded. Once the
// countdown is over they go on with the same ship, and its shift begins a while later, as a real host has to load it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    public sealed class HostsHab
    {
        public const double Loads = 6;   // seconds from the end of the countdown to the first news of the shift

        readonly ReadyUp mUp = new ReadyUp();
        readonly int mVisit;
        readonly byte[] mBoard;          // the last of the recorded ones, or null
        readonly Crew mCrew;             // the recorded one with the most ships on the board
        readonly ShiftNews[] mNews;      // of the first recorded shift, while they worked
        readonly Action<Msg, byte[]> mSend;
        int mStays, mShift; bool mAnyway; double mWorksAt, mNextCrew, mNextNews; string mSaid;

        public HostsHab(int visit, IEnumerable<Frame> recorded, Action<Msg, byte[]> send)
        {
            mVisit = visit; mSend = send;
            var all = recorded.ToArray();
            mBoard = all.Where(f => f.Type == Msg.Board && HostBoard.From(f.Body).There).Select(f => f.Body).LastOrDefault();
            mCrew = all.Where(f => f.Type == Msg.Crew).Select(f => Crew.From(f.Body)).OrderByDescending(c => c.Offers.Length).FirstOrDefault() ?? new Crew();
            var works = all.Where(f => f.Type == Msg.Shift).Select(f => ShiftNews.From(f.Body)).Where(n => n.State == ShiftState.Working && n.Visit == visit).ToArray();
            mNews = works.TakeWhile(n => n.Number == works[0].Number).ToArray();
        }

        public bool Home => mUp.Round != 0;
        public bool Whole => mBoard != null && mCrew.Offers.Length > 0 && mNews.Length > 0;   // the recording had all that this needs

        // What was said in the chat. False: it wasn't one of these words.
        public bool Said(string word)
        {
            if (word == "home" && !Home) { mUp.Begin(++mStays); if (mBoard != null) mSend(Msg.Board, mBoard); }
            else if (word == "ready" && Home) mUp.Set(0, true);
            else if (word == "anyway" && Home) mAnyway = true;
            else return false;
            return true;
        }

        public void Take(int from, Sign sign) { mUp.Take(from, sign); }

        // Somebody has joined again. As with a real host, what they said before doesn't count any more, and they hear of the ships on the board (HabCrew.Left,
        // ShipBoard.Joined). This host is still where it was, at home or at work.
        public void Back(int player) { mUp.Forget(player); if (mStays > 0 && mBoard != null) mSend(Msg.Board, mBoard); }

        // In every round of the stand-in, once the others know the ship. True: the countdown is over, and they leave the Hab.
        public bool Look(double now, int[] others, int real, string name)
        {
            var goes = mUp.Update(now, others, true);
            if (mAnyway) { mAnyway = false; mUp.Press(now); if (mUp.Asking) mUp.Press(now); }   // the second is the yes to the question
            if (goes) { mUp.Begin(0); mShift++; mWorksAt = now + Loads; }
            var crew = new Crew { Round = mUp.Round, Left = mUp.Counting ? 0 : -1, Auto = mUp.Auto, Ready = mUp.Ready, Away = mUp.Away, Calls = mUp.Calls, Votes = mUp.Votes };
            if (Home) { crew.Ship = mCrew.Ship; crew.Offers = mCrew.Offers; }
            var said = Convert.ToBase64String(crew.ToBytes());
            if (said != mSaid || now >= mNextCrew)
            {
                mSaid = said; mNextCrew = now + (mUp.Counting ? 1 : 2); crew.Left = (float)mUp.Left(now);
                mSend(Msg.Crew, crew.ToBytes());
            }
            if (mNews.Length == 0 || now < mNextNews || now < mWorksAt) return goes;   // while a real host loads, nothing is heard of a shift
            mNextNews = now + 1;
            var news = ShiftNews.From(mNews[Math.Min(mNews.Length - 1, (int)Math.Max(0, now - mWorksAt))].ToBytes());
            news.Number = mNews[0].Number + mShift; news.State = Home ? ShiftState.Hab : ShiftState.Working;
            foreach (var share in news.Players) if (share.Player == real) share.Name = name;   // recorded with the name that the stand-in had then
            mSend(Msg.Shift, news.ToBytes());
            return goes;
        }

        // What was recorded with that ship.
        public static IEnumerable<Frame> Recorded(string changes)
        {
            using (var read = new BinaryReader(File.OpenRead(changes)))
                while (read.BaseStream.Position < read.BaseStream.Length) { read.ReadDouble(); yield return new Frame { Type = (Msg)read.ReadByte(), Body = read.ReadBytes(read.ReadInt32()) }; }
        }
    }
}
