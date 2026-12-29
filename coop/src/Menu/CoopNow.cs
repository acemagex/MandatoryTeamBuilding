// What the co-op menu knows and what its rows need of the session: the part of Coop that the F8 menu has in itself.
using System;
using System.Collections.Generic;
using System.Linq;
using Steamworks;

namespace ShipCoop
{
    public sealed partial class Coop
    {
        readonly HashSet<ulong> mInvited = new HashSet<ulong>();   // for this session
        bool mSteamHosts;                                          // while Steam is busy: with a session of our own, and not with joining one
        CSteamID mWanted; string mWantedName = "";                 // joining: whose session, by Steam

        internal CoopSeen CoopNow()
        {
            var seen = new CoopSeen
            {
                Steam = mSteam != null, AtWork = !Game.AtMainMenu, CantHost = Training.Here ? Training.Refused : "",
                Friends = mFriends.Select(f => new CoopFriend { Id = f.Id.m_SteamID, Name = f.Name, Hosts = f.Lobby.IsValid(), Invited = mInvited.Contains(f.Id.m_SteamID) }).ToArray(),
                LevelMe = LevelMeOn.Value, Chat = Talk.On.Value, Gore = (int)GoreLevel.Value, Tools = ToolVolume.Value
            };
            if (Session == null) { seen.Link = !mSteamBusy ? CoopLink.None : mSteamHosts ? CoopLink.Asking : CoopLink.Joining; return seen; }
            if (!Session.IsHost && Session.State != Link.Connected)
            {
                seen.Link = !Session.Joined ? CoopLink.Joining : Session.State == Link.Failed ? CoopLink.Over : CoopLink.Lost;   // Over: in a shift of the host's career WatchLink keeps it, for the pay
                if (seen.Link == CoopLink.Over) seen.Why = Session.Status;
                return seen;
            }
            seen.Link = Session.IsHost ? CoopLink.Hosting : CoopLink.Guest;
            seen.HomeNetwork = mSteam == null || !mSteam.InLobby;
            seen.Me = Session.Me;
            seen.Astray = !Session.IsHost && Flow.Astray;
            seen.Why = seen.Astray ? CoopWords.WithoutWay(Flow.Stuck) : "";
            var me = new CoopPlayer { Id = Session.Me, Name = MyName, Where = Campaign.InHab ? CoopWhere.InHab : Level == null ? CoopWhere.NoShip : ShipReady && Visit == Level.Visit ? CoopWhere.InShip : seen.Astray ? CoopWhere.Out : CoopWhere.Coming };
            if (!Session.IsHost && Result != null && !Result.Match) me.Different = Result.ToString();
            seen.Players = mOthers.Values.Select(Player).Concat(new[] { me }).ToArray();
            return seen;
        }

        CoopPlayer Player(Other other) => new CoopPlayer
        {
            Id = other.Id, Name = other.Name, Ping = PingOf(other.Id), Where = WhereIs(other),
            Different = Session.IsHost && other.Result != null && !other.Result.Match ? other.Result.ToString() : ""
        };

        CoopWhere WhereIs(Other other) => HabCrew.Now != null && HabCrew.Now.Round != 0 ? CoopPlayer.WhileHome(HabCrew.Now, other.Id)
            : CoopPlayer.AtWork(other.Id, Level != null, Level != null && Visit == Level.Visit, Session.Now - other.LastPose < 2);

        // For another mod whose own window opens in the main menu, such as the ship builder's: F8 and our page go.
        public void CloseMenu() { PanelOpen = false; CoopScreens.Close(); }

        internal void InviteFriend(ulong id) { mSteam.Invite(new CSteamID(id)); mInvited.Add(id); }

        internal void JoinFriend(ulong id)
        {
            var friend = mFriends.FirstOrDefault(f => f.Id.m_SteamID == id);
            if (friend.Lobby.IsValid()) JoinSteam(friend.Lobby);   // they can have stopped a moment ago
        }

        // A guest who left the host's ship: out and in again, by the way they came, and the ship is loaded as it is now.
        internal void JoinAgain()
        {
            if (Session == null || Session.IsHost) return;
            if (mSteam != null && mSteam.InLobby) JoinSteam(mWanted); else Connect(false, null);
        }

        // Hosting or joining through Steam came to nothing. In the main menu a question box says so. At work it is one of our messages, and nothing opens by itself.
        void SteamFailed(string why)
        {
            mSteamBusy = false; Untell(Joining); Note = why;
            var wanted = mWanted;
            if (CoopScreens.Failed(why, mSteamHosts ? "" : mWantedName, mSteamHosts ? CoopDoes.Host : CoopDoes.Join, mSteamHosts ? HostSteam : (Action)(() => JoinSteam(wanted)))) return;
            if (!CoopScreens.Works) PanelOpen = true; else if (!PanelOpen) Tell(why, 15);   // F8 has the note
        }

        // The connection is over. False: one of our messages has to say it.
        bool SaidInMenu(string why, bool wasIn)
        {
            if (wasIn) return CoopScreens.Gone(why);
            var wanted = mWanted; var steam = mSteam != null && mSteam.InLobby;
            return CoopScreens.Failed(why, steam ? mWantedName : "", CoopDoes.Join, steam ? (Action)(() => JoinSteam(wanted)) : () => Connect(false, null));
        }
    }
}
