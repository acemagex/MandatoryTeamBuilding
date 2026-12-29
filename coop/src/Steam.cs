// Playing with Steam friends: a friends-only lobby to find each other, then a direct or relayed
// Steam connection. Uses the Steam library and sign-in the game already has.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Steamworks;

namespace ShipCoop
{
    // One Steam connection, used like any other stream.
    public sealed class SteamStream : Stream, ILoose
    {
        const int Chunk = 64 * 1024;

        // The wrapper's own Release passes the wrong pointer, so call Steam directly.
        [DllImport("steam_api64", EntryPoint = "SteamAPI_SteamNetworkingMessage_t_Release", CallingConvention = CallingConvention.Cdecl)]
        static extern void ReleaseMessage(IntPtr message);

        readonly HSteamNetConnection mConnection;
        readonly IntPtr[] mMessages = new IntPtr[1];
        byte[] mData = new byte[0];
        int mUsed, mClosed;

        public SteamStream(HSteamNetConnection connection) { mConnection = connection; ReadTimeout = WriteTimeout = 5000; }

        public override int ReadTimeout { get; set; }
        public override int WriteTimeout { get; set; }
        public override bool CanTimeout { get { return true; } }
        public override bool CanRead { get { return true; } }
        public override bool CanWrite { get { return true; } }
        public override bool CanSeek { get { return false; } }
        public override long Length { get { throw new NotSupportedException(); } }
        public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
        public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
        public override void SetLength(long value) { throw new NotSupportedException(); }
        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (count == 0) return 0;
            var end = Session.Now + ReadTimeout / 1000.0;
            var nextCheck = 0.0;
            var cameIn = 0.0;
            while (mUsed == mData.Length)
            {
                ThrowIfClosed();
                if (SteamNetworkingSockets.ReceiveMessagesOnConnection(mConnection, mMessages, 1) > 0)
                {
                    var message = mMessages[0];
                    try
                    {
                        // The message starts with a pointer to its data, then the size.
                        mData = new byte[Marshal.ReadInt32(message, IntPtr.Size)];
                        if (mData.Length > 0) Marshal.Copy(Marshal.ReadIntPtr(message), mData, 0, mData.Length);
                        mUsed = 0;
                        cameIn = Session.Now - Waited(Marshal.ReadInt64(message, ReceivedAt));
                    }
                    finally { ReleaseMessage(message); }
                    // The first byte says which kind it is: part of the stream, or a message of its own that may get lost.
                    if (mData.Length == 0) continue;
                    if (mData[0] == 0) { mUsed = 1; CameIn = cameIn; continue; }
                    var one = new byte[mData.Length - 1];
                    Buffer.BlockCopy(mData, 1, one, 0, one.Length);
                    mUsed = mData.Length;
                    var arrived = Arrived;
                    if (arrived != null) arrived(one, cameIn);   // none until both sides know each other
                    continue;
                }
                if (Session.Now >= nextCheck)
                {
                    nextCheck = Session.Now + 0.1;
                    SteamNetConnectionInfo_t info;
                    if (!SteamNetworkingSockets.GetConnectionInfo(mConnection, out info) ||
                        info.m_eState != ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected)
                        throw new EndOfStreamException("Steam connection closed");
                }
                if (Session.Now > end) throw new IOException("No answer from the other player");
                Thread.Sleep(2);
            }
            var n = Math.Min(count, mData.Length - mUsed);
            Buffer.BlockCopy(mData, mUsed, buffer, offset, n);
            mUsed += n;
            return n;
        }

        public Action<byte[], double> Arrived { get; set; }
        public double CameIn { get; private set; }

        // Steam notes when each message came in, by a clock of its own. We look every few milliseconds, or later when the PC
        // is busy, and that isn't the connection's fault.
        const int ReceivedAt = 160;   // bytes into the message, after its data, size, connection, sender (136 bytes) and a number

        static double Waited(long received)
        {
            var waited = (SteamNetworkingUtils.GetLocalTimestamp().m_SteamNetworkingMicroseconds - received) / 1e6;
            if (waited >= 0 && waited < 60) { Interlocked.Increment(ref Timed); return waited; }
            Interlocked.Increment(ref Untimed);   // it isn't a time at all
            return 0;
        }
        public static int Timed, Untimed;             // for tests

        EResult Send(byte kind, byte[] buffer, int offset, int size, int how)
        {
            var bytes = new byte[size + 1];
            bytes[0] = kind;
            Buffer.BlockCopy(buffer, offset, bytes, 1, size);
            var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try { long number; return SteamNetworkingSockets.SendMessageToConnection(mConnection, pinned.AddrOfPinnedObject(), (uint)bytes.Length, how, out number); }
            finally { pinned.Free(); }
        }

        public bool Apart => true;
        public int Ahead
        {
            get
            {
                SteamNetworkingQuickConnectionStatus now;
                return SteamNetworkingSockets.GetQuickConnectionStatus(mConnection, out now) ? now.m_cbPendingReliable + now.m_cbSentUnackedReliable : 0;
            }
        }

        public void SendLoose(byte[] frame)
        {
            ThrowIfClosed();
            Send(1, frame, 0, frame.Length, Constants.k_nSteamNetworkingSend_UnreliableNoNagle);   // when it can't, the next one will do
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            var end = Session.Now + WriteTimeout / 1000.0;
            while (count > 0)
            {
                ThrowIfClosed();
                var size = Math.Min(count, Chunk);
                var result = Send(0, buffer, offset, size, Constants.k_nSteamNetworkingSend_ReliableNoNagle);
                if (result == EResult.k_EResultOK) { offset += size; count -= size; continue; }
                if (result != EResult.k_EResultLimitExceeded) throw new IOException("Steam couldn't send: " + result);
                if (Session.Now > end) throw new IOException("The other player's connection is too slow");   // send queue stayed full
                Thread.Sleep(5);
            }
        }

        void ThrowIfClosed() { if (mClosed != 0) throw new ObjectDisposedException("Steam connection"); }

        protected override void Dispose(bool disposing)
        {
            // "Linger" lets the last messages, such as the goodbye, still go out.
            if (Interlocked.Exchange(ref mClosed, 1) == 0 && disposing) SteamNetworkingSockets.CloseConnection(mConnection, 0, "closed", true);
            base.Dispose(disposing);
        }
    }

    public sealed class SteamDoor : Door
    {
        public const int Channel = 27, NotAllowed = 1001;
        const double ConnectTimeout = 20;

        readonly CSteamID mHost;          // who to connect to, when joining
        readonly bool mHosting;
        readonly Queue<HSteamNetConnection> mArrived = new Queue<HSteamNetConnection>();
        volatile bool mClosed;

        public SteamDoor() { mHosting = true; }
        public SteamDoor(CSteamID host) { mHost = host; }

        public void Arrived(HSteamNetConnection connection) { lock (mArrived) mArrived.Enqueue(connection); }

        public override Stream Open(Action<string> status)
        {
            if (mHosting)
            {
                status("Waiting for friends to join");
                while (!mClosed)
                {
                    lock (mArrived) if (mArrived.Count > 0) return new SteamStream(mArrived.Dequeue());
                    Thread.Sleep(20);
                }
                throw new ObjectDisposedException("door");
            }

            status("Connecting through Steam");
            var who = new SteamNetworkingIdentity();
            who.SetSteamID(mHost);
            var connection = SteamNetworkingSockets.ConnectP2P(ref who, Channel, 0, new SteamNetworkingConfigValue_t[0]);
            var end = Session.Now + ConnectTimeout;
            var why = "Steam took too long";
            while (!mClosed && Session.Now < end)
            {
                SteamNetConnectionInfo_t info;
                if (!SteamNetworkingSockets.GetConnectionInfo(connection, out info)) { why = "Steam couldn't start the connection"; break; }
                if (info.m_eState == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected) return new SteamStream(connection);
                if (info.m_eState == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer ||
                    info.m_eState == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally)
                {
                    if (info.m_eEndReason == NotAllowed) { SteamNetworkingSockets.CloseConnection(connection, 0, "refused", false); throw new GiveUpException("Only Steam friends of the host who are in the session can join"); }
                    why = info.m_szEndDebug + " (" + info.m_eEndReason + ")";
                    break;
                }
                Thread.Sleep(20);
            }
            SteamNetworkingSockets.CloseConnection(connection, 0, "gave up", false);
            throw new IOException(why);
        }

        public override void Close()
        {
            mClosed = true;
            lock (mArrived) while (mArrived.Count > 0) SteamNetworkingSockets.CloseConnection(mArrived.Dequeue(), 0, "closed", false);
        }
    }

    public struct Friend { public CSteamID Id, Lobby; public string Name; }

    // Lobbies and invites. Everything here runs on the game's main thread.
    public sealed class SteamLobby
    {
        const string Key = "shipcoop", HostKey = "host";

        readonly Journal mLog;
        readonly LobbyAsk mAsk = new LobbyAsk();
        readonly List<IDisposable> mKeep = new List<IDisposable>();
        CSteamID mLobby;
        HSteamListenSocket mListener = HSteamListenSocket.Invalid, mOldListener = HSteamListenSocket.Invalid;   // the second: of a session that is just being left
        SteamDoor mDoor;
        Action<string> mFailed;
        Action<SteamDoor, string> mReady;

        public event Action<string> Knocked;           // a friend joined the lobby a departed host left to us
        public event Action<CSteamID> JoinRequested;   // accepted an invite, or chose Join Game, in Steam

        public SteamLobby(Journal log)
        {
            mLog = log;
            mKeep.Add(Callback<GameLobbyJoinRequested_t>.Create(e => { if (JoinRequested != null) JoinRequested(e.m_steamIDLobby); }));
            mKeep.Add(Callback<LobbyChatUpdate_t>.Create(OnMember));
            mKeep.Add(Callback<SteamNetConnectionStatusChangedCallback_t>.Create(OnStatus));
        }

        public static string MyName { get { return SteamFriends.GetPersonaName(); } }

        // Someone in this lobby, by their Steam name, or Nil. Only used to find their picture.
        public CSteamID MemberNamed(string name)
        {
            if (!mLobby.IsValid() || string.IsNullOrEmpty(name)) return CSteamID.Nil;
            var count = SteamMatchmaking.GetNumLobbyMembers(mLobby);
            for (var i = 0; i < count; i++)
            {
                var member = SteamMatchmaking.GetLobbyMemberByIndex(mLobby, i);
                if (SteamFriends.GetFriendPersonaName(member) == name) return member;
            }
            return CSteamID.Nil;
        }

        // Their Steam picture, or null while Steam is still fetching it (ask again later) or if they have none.
        public static UnityEngine.Texture2D Picture(CSteamID who, bool me)
        {
            if (!me) SteamFriends.RequestUserInformation(who, false);   // fetches the picture of someone who isn't a friend
            var image = SteamFriends.GetLargeFriendAvatar(who);
            uint wide, high;
            if (image <= 0 || !SteamUtils.GetImageSize(image, out wide, out high) || wide == 0 || wide > 512 || high > 512) return null;
            var rgba = new byte[wide * high * 4];
            if (!SteamUtils.GetImageRGBA(image, rgba, rgba.Length)) return null;
            var row = (int)wide * 4;
            var flipped = new byte[rgba.Length];   // Steam gives it top row first, Unity bottom first
            for (var y = 0; y < high; y++) Buffer.BlockCopy(rgba, y * row, flipped, ((int)high - 1 - y) * row, row);
            var texture = new UnityEngine.Texture2D((int)wide, (int)high, UnityEngine.TextureFormat.RGBA32, false) { name = "Steam picture", hideFlags = UnityEngine.HideFlags.HideAndDontSave };
            texture.LoadRawTextureData(flipped);
            texture.Apply(false, true);
            return texture;
        }
        public bool InLobby { get { return mLobby.IsValid(); } }
        public string LobbyId { get { return mLobby.m_SteamID.ToString(); } }

        // Steam starts the game with "+connect_lobby <number>" when a friend joins while it's closed.
        public static bool LobbyFromCommandLine(string[] args, out ulong lobby)
        {
            lobby = 0;
            for (var i = 0; i + 1 < args.Length; i++)
                if (args[i] == "+connect_lobby") return ulong.TryParse(args[i + 1], out lobby) && new CSteamID(lobby).IsLobby();
            return false;
        }

        // ready gets the door and a login code that only lobby members know.
        public void Host(Action<SteamDoor, string> ready, Action<string> failed)
        {
            Leave();
            mReady = ready; mFailed = failed;
            var ask = mAsk.New();
            Hear<LobbyCreated_t>(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, Session.MaxPlayers), (e, ioFailure) => OnCreated(ask, e, ioFailure));
        }

        // Each question gets a listener of its own. One that is used again forgets what it was waiting for, and nobody hears that answer.
        // Steam's library holds on to it until the answer has come.
        static void Hear<T>(SteamAPICall_t question, CallResult<T>.APIDispatchDelegate answer) { CallResult<T>.Create().Set(question, answer); }

        // The answer to something that was cancelled meanwhile.
        void TooLate(int ask, CSteamID lobby)
        {
            if (!mAsk.Leaves(ask, lobby.m_SteamID)) return;
            mLog.LogInfo("Left a Steam lobby that was cancelled before it was there");
            SteamMatchmaking.LeaveLobby(lobby);
        }

        void OnCreated(int ask, LobbyCreated_t e, bool ioFailure)
        {
            var lobby = new CSteamID(e.m_ulSteamIDLobby);
            if (!mAsk.Counts(ask)) { if (!ioFailure && e.m_eResult == EResult.k_EResultOK) TooLate(ask, lobby); return; }
            if (ioFailure || e.m_eResult != EResult.k_EResultOK) { Fail("Steam couldn't create a lobby: " + e.m_eResult); return; }
            mLobby = lobby;
            SteamMatchmaking.SetLobbyData(mLobby, Key, Plugin.Version + " " + Plugin.Build);
            SteamMatchmaking.SetLobbyData(mLobby, HostKey, SteamUser.GetSteamID().m_SteamID.ToString());
            CloseDoor();   // there can be only one
            mListener = SteamNetworkingSockets.CreateListenSocketP2P(SteamDoor.Channel, 0, new SteamNetworkingConfigValue_t[0]);
            if (mListener == HSteamListenSocket.Invalid) { Fail("Steam networking isn't available"); return; }
            mDoor = new SteamDoor();
            mLog.LogInfo("Steam lobby ready, friends only");
            mReady(mDoor, Code(mLobby));
        }

        public void Join(CSteamID lobby, Action<SteamDoor, string> ready, Action<string> failed)
        {
            Leave();
            mReady = ready; mFailed = failed;
            var ask = mAsk.New(lobby.m_SteamID);
            Hear<LobbyEnter_t>(SteamMatchmaking.JoinLobby(lobby), (e, ioFailure) => OnEntered(ask, e, ioFailure));
        }

        void OnEntered(int ask, LobbyEnter_t e, bool ioFailure)
        {
            var lobby = new CSteamID(e.m_ulSteamIDLobby);
            var entered = !ioFailure && e.m_EChatRoomEnterResponse == (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
            if (!mAsk.Counts(ask)) { if (entered) TooLate(ask, lobby); return; }
            if (!entered) { Fail("Couldn't join: the session is full, closed or not open to you"); return; }
            mLobby = lobby;
            var version = SteamMatchmaking.GetLobbyData(mLobby, Key);
            var owner = SteamMatchmaking.GetLobbyOwner(mLobby);
            if (version == "") Fail("That isn't a co-op mod session");
            else if (version.Split(' ')[0] != Plugin.Version) Fail("The host has co-op mod " + Wire.Text(version.Split(' ')[0], 20) + ", but this PC has " + Plugin.Version);
            else if (version != Plugin.Version + " " + Plugin.Build) Fail("You and the host have different builds of co-op mod " + Plugin.Version + ". Copy the same file to both PCs");
            else if (owner == SteamUser.GetSteamID()) Fail("Both PCs are signed in to the same Steam account, or the host left");
            // When the host leaves, Steam hands the lobby to someone who is still in it, but nobody answers there.
            else if (SteamMatchmaking.GetLobbyData(mLobby, HostKey) != owner.m_SteamID.ToString()) Fail("That session has ended because its host left. Whoever hosts next should press Host for Steam friends first");
            else if (!IsFriend(owner)) Fail("The host isn't on your Steam friends list");
            else
            {
                mLog.LogInfo("Joined the host's Steam lobby");
                mReady(new SteamDoor(owner), Code(mLobby));
            }
        }

        void Fail(string why)
        {
            var failed = mFailed;
            Leave();
            mLog.LogWarning(why);
            if (failed != null) failed(why);
        }

        // Steam has already proved who everyone is; this ties the login to this one lobby.
        static string Code(CSteamID lobby) { return "STEAM" + lobby.m_SteamID; }

        static bool IsFriend(CSteamID id) { return SteamFriends.HasFriend(id, EFriendFlags.k_EFriendFlagImmediate); }

        bool IsMember(CSteamID id)
        {
            var count = SteamMatchmaking.GetNumLobbyMembers(mLobby);
            for (var i = 0; i < count; i++) if (SteamMatchmaking.GetLobbyMemberByIndex(mLobby, i) == id) return true;
            return false;
        }

        void OnStatus(SteamNetConnectionStatusChangedCallback_t e)
        {
            // Only connections arriving at our own door; the joining side watches its own.
            if (mDoor == null || mListener == HSteamListenSocket.Invalid || e.m_info.m_hListenSocket != mListener) return;
            switch (e.m_info.m_eState)
            {
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting:
                    var who = e.m_info.m_identityRemote.GetSteamID();
                    if (!IsFriend(who) || !IsMember(who))
                    {
                        mLog.LogWarning("Refused a Steam connection from someone who isn't a friend in this lobby");
                        SteamNetworkingSockets.CloseConnection(e.m_hConn, SteamDoor.NotAllowed, "Only friends in the lobby can join", false);
                    }
                    else if (SteamNetworkingSockets.AcceptConnection(e.m_hConn) != EResult.k_EResultOK)
                        SteamNetworkingSockets.CloseConnection(e.m_hConn, 1002, "Couldn't accept", false);
                    break;
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected:
                    mDoor.Arrived(e.m_hConn);
                    break;
                // Closed ones are noticed and cleaned up by whoever is reading them.
            }
        }

        void OnMember(LobbyChatUpdate_t e)
        {
            if (mDoor != null || !mLobby.IsValid() || e.m_ulSteamIDLobby != mLobby.m_SteamID) return;
            if ((e.m_rgfChatMemberStateChange & (uint)EChatMemberStateChange.k_EChatMemberStateChangeEntered) == 0) return;
            var who = new CSteamID(e.m_ulSteamIDUserChanged);
            if (who == SteamUser.GetSteamID() || SteamMatchmaking.GetLobbyOwner(mLobby) != SteamUser.GetSteamID()) return;
            if (Knocked != null) Knocked(IsFriend(who) ? Wire.Text(SteamFriends.GetFriendPersonaName(who), Wire.MaxName) : "Someone");
        }

        public void Invite() { if (InLobby) SteamFriends.ActivateGameOverlayInviteDialog(mLobby); }
        public void Invite(CSteamID friend) { if (InLobby) SteamMatchmaking.InviteUserToLobby(mLobby, friend); }

        // Friends who are in this game now; Lobby is set if they're in a lobby we can join.
        public static List<Friend> FriendsPlaying()
        {
            var found = new List<Friend>();
            var app = SteamUtils.GetAppID();
            var count = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
            for (var i = 0; i < count; i++)
            {
                var id = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
                FriendGameInfo_t game;
                if (!SteamFriends.GetFriendGamePlayed(id, out game) || game.m_gameID.AppID() != app) continue;
                found.Add(new Friend { Id = id, Lobby = game.m_steamIDLobby, Name = Wire.Text(SteamFriends.GetFriendPersonaName(id), Wire.MaxName) });
            }
            return found;
        }

        // Once a session that this player hosted is gone. Steam breaks off every connection that came in by the listener when it is closed,
        // also one on which the goodbye is still on its way.
        public void CloseDoor()
        {
            if (mOldListener != HSteamListenSocket.Invalid) SteamNetworkingSockets.CloseListenSocket(mOldListener);
            mOldListener = HSteamListenSocket.Invalid;
        }

        // Call after Session.Leave, and CloseDoor when that session is gone.
        public void Leave()
        {
            mAsk.Cancel();
            mReady = null; mFailed = null;
            mDoor = null;
            if (mListener != HSteamListenSocket.Invalid) { CloseDoor(); mOldListener = mListener; mListener = HSteamListenSocket.Invalid; }
            if (mLobby.IsValid()) SteamMatchmaking.LeaveLobby(mLobby);
            mLobby = CSteamID.Nil;
        }
    }
}
