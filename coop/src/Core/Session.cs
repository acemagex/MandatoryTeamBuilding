// Keeps the players connected, on background threads. No game code here.
// Everyone connects to the host only. The host is player 0 and passes on what the others do.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace ShipCoop
{
    public sealed class Settings
    {
        public bool Host;
        public string Address = "";      // joining: the host's address. Hosting: the address to listen on.
        public int Port = 27123;
        public string Code = "", Name = "", ModVersion = "", ModBuild = "", GameId = "";
        public Door Door;               // how to reach the other players; home network if not set
        public Rough Rough;             // for testing: make every connection this bad
        public byte[] Key;              // what the host knows this player by when they come back. Drawn by lot for this session if not set
        public PlayerNames Names;       // hosting: the names given so far. This session's own if not set
        public Session After;           // the one this player has just left, if any. This one begins when that is gone: its port is free then, and the others have read its goodbye
    }

    // A way to get connections to other players. Open blocks until there is one, or throws.
    public abstract class Door
    {
        public abstract Stream Open(Action<string> status);
        public abstract void Close();   // from any thread; also makes a waiting Open give up
    }

    // A connection that can also send messages that may get lost or overtake others, but never hold anything up.
    // What arrives that way is handed to Arrived, on the thread that reads, between or in the middle of other messages, with
    // when it came in. CameIn is when the rest did that was read last. Both by Session.Now, and both can be earlier than now:
    // it may have waited until we got round to reading it.
    public interface ILoose
    {
        void SendLoose(byte[] frame); Action<byte[], double> Arrived { get; set; } double CameIn { get; }
        bool Apart { get; }                                // what may get lost has a way of its own, and doesn't go among the rest
        int Ahead { get; }                                 // bytes that have to arrive, and that the other side doesn't have yet
    }

    // Something retrying cannot fix.
    public sealed class GiveUpException : Exception { public GiveUpException(string why) : base(why) { } }

    public enum Link { Off, Waiting, Connected, Failed }

    public sealed class PlayerInfo
    {
        public int Id;
        public string Name = "";
        public volatile int LooseIn, LooseLost;   // messages that may get lost: how many came, and how many didn't
        public volatile int PingMs = -1;   // the quickest of the last few. -1: not measured, as only the host talks to everyone
        public volatile int Busiest;       // the most they came to of what one player may have passed on
        internal int Waiting;              // messages from them that the game hasn't taken in yet
        double mHeard;
        public double Heard { get { return Volatile.Read(ref mHeard); } internal set { Volatile.Write(ref mHeard, value); } }   // when anything at all last came straight from them, by Session.Now. 0: nothing yet
    }

    public sealed class Session : IDisposable
    {
        public const int MaxPlayers = 4;
        const int LoginTimeout = 5000, SilenceTimeout = 10000, RetryDelay = 2000, MaxQueue = 100000;
        const double PingEvery = 0.2, BeatEvery = 1;
        // How much one player may send that the others hear of too: passed on, or answered to everyone. A game sends some 125
        // a second if everything peaks together, briefly more for a big cut or pull; what a stalled connection held back for 10 s comes at once.
        const double PassedPerSecond = 200, PassedAtOnce = 3000;
        const int MaxFromPlayer = 64 * 1024;   // a real game sends 27 KB at most, apart from reports

        static readonly Stopwatch sWatch = Stopwatch.StartNew();
        public static double Now { get { return sWatch.Elapsed.TotalSeconds; } }

        sealed class Refused : Exception { public Refused(string why) : base(why) { } }
        sealed class Left : Exception { public Left() : base("left") { } }

        // One direct connection. The host has one per joined player; a joined player only has the host.
        sealed class Peer
        {
            public PlayerInfo Info;
            public Stream Stream;
            public byte[] Key;
            public volatile string Why;       // set when we closed it ourselves
            public readonly SessionClock Clock = new SessionClock();   // the other's stopwatch, by our pings to them
            public readonly AutoResetEvent Wake = new AutoResetEvent(false);
            public readonly ConcurrentQueue<byte[]> Queue = new ConcurrentQueue<byte[]>();
            public readonly ConcurrentQueue<byte[]> Loose = new ConcurrentQueue<byte[]>();
            public uint LooseSent, LooseSeen;
            double mPassed, mPassedAt;        // only used by the thread that reads from this player
            public readonly byte[][] Poses = new byte[MaxPlayers][];   // only each player's newest position is worth sending

            public void Send(byte[] bytes)
            {
                if (Queue.Count >= MaxQueue) { Close("too far behind"); return; }
                Queue.Enqueue(bytes);
                Wake.Set();
            }

            public void SendLoose(byte[] bytes) { if (Loose.Count < 1000) Loose.Enqueue(bytes); Wake.Set(); }
            public void SendPose(int player, byte[] bytes) { Interlocked.Exchange(ref Poses[player], bytes); Wake.Set(); }

            // Large messages count for more. Without this, a flood fills the queues to the others, and they get dropped for it.
            public void CountPassed(int length)
            {
                var now = Now;
                mPassed = Math.Max(0, mPassed - (now - mPassedAt) * PassedPerSecond) + 1 + length / 1024;
                mPassedAt = now;
                Info.Busiest = Math.Max(Info.Busiest, (int)mPassed);
                if (mPassed > PassedAtOnce) throw new InvalidDataException("Too many messages for the others");
            }

            public void Close(string why) { if (Why == null) Why = why; Stream.Dispose(); }
        }

        readonly Settings mSettings;
        readonly Door mDoor;
        readonly Thread mThread;
        readonly byte[] mKey;                      // lets the host recognise us when we reconnect, or join again
        readonly PlayerNames mNames;               // hosting
        readonly ManualResetEvent mStop = new ManualResetEvent(false);
        readonly SemaphoreSlim mLogins = new SemaphoreSlim(MaxPlayers);
        readonly ConcurrentQueue<Frame> mInbox = new ConcurrentQueue<Frame>();
        readonly ConcurrentQueue<Frame> mMoving = new ConcurrentQueue<Frame>();   // what came loosely: movement, and it doesn't wait behind the rest

        readonly object mGate = new object();      // guards the three below
        readonly List<Peer> mPeers = new List<Peer>();
        readonly Dictionary<int, PlayerInfo> mOthers = new Dictionary<int, PlayerInfo>();
        readonly HashSet<Stream> mStreams = new HashSet<Stream>();

        volatile bool mClosed;
        volatile SessionClock mClock = new SessionClock();   // joining: the host's

        public volatile Link State = Link.Waiting;
        public volatile string Status = "Starting";
        public volatile int Me;                    // our player number; the host is 0
        public volatile string MyName;             // as the others know us. Joining, the host decides (PlayerNames)

        public bool IsHost { get { return mSettings.Host; } }
        public Rough Rough { get { return mSettings.Rough; } }

        // Session time is the host's stopwatch: the same moment has the same number on every PC. now is by Session.Now.
        public double At(double now) { return IsHost ? Mine(now) : mClock.At(Mine(now)); }
        public double Time { get { return At(Now); } }
        public SessionClock HostClock { get { return IsHost ? null : mClock; } }   // for the log
        public readonly Spread Unread = new Spread(0.0005, 400);   // for the log: how long messages lay there before we read them
        double Mine(double now) { var rough = mSettings.Rough; return rough == null ? now : now + rough.Ahead(now); }   // our own stopwatch, which a test can make run fast

        public Session(Settings settings)
        {
            mSettings = settings;
            mSettings.Name = Wire.Text(settings.Name, Wire.MaxName);
            if (mSettings.Name == "") mSettings.Name = "Cutter";
            mKey = settings.Key ?? Login.Random(16);
            mNames = settings.Names ?? new PlayerNames();
            MyName = KeptPay.Clean(mSettings.Name);
            if (settings.Host) MyName = mSettings.Name = mNames.Give(mKey, mSettings.Name);
            mDoor = settings.Door ?? new NetworkDoor(settings.Host, settings.Address, settings.Port);
            mThread = new Thread(Run) { IsBackground = true, Name = "ShipCoop" };
            mThread.Start();
        }

        void Run()
        {
            var before = mSettings.After; mSettings.After = null;
            if (before != null) before.WaitGone(2000);
            if (IsHost) RunHost(); else RunJoiner();
        }

        // ---- Used by the game's main thread

        public PlayerInfo[] Others() { lock (mGate) return mOthers.Values.OrderBy(p => p.Id).ToArray(); }

        public bool TryReceive(out Frame frame) { return TryReceiveMoving(out frame) || Next(mInbox, out frame); }

        // Only what came loosely. The game wants that before the physics steps of a frame, and everything else after them. What has to
        // arrive stays in its order, movement too: it can be about a ship that is only told of before it.
        public bool TryReceiveMoving(out Frame frame) { return Next(mMoving, out frame); }

        static bool Next(ConcurrentQueue<Frame> from, out Frame frame)
        {
            if (!from.TryDequeue(out frame)) return false;
            if (frame.Sender != null) Interlocked.Decrement(ref frame.Sender.Waiting);
            return true;
        }

        // The moment that goes with what is sent, for a message that is shown in time and comes without one of its own. The game's side says of
        // which frame it is, and is only asked on the thread that sends.
        public Func<Happened> Moment;

        byte[] InTime(Msg type, byte[] body, Happened? when)
        {
            var line = Messages.Of(type);
            if (line == null || !line.InTime) return body;
            var at = when ?? (Moment != null ? Moment() : new Happened { Time = Time, By = (byte)Me });
            return Happened.Pack(at.Time, at.By, body);
        }

        // To the host, or from the host to everyone. when: of something that belongs to another player's moment than this one's now.
        public void Send(Msg type, byte[] body, Happened? when = null)
        {
            var bytes = Wire.Pack(type, InTime(type, body, when));
            lock (mGate) foreach (var peer in mPeers) peer.Send(bytes);
        }

        // The same, for what is soon told again anyway: it may get lost, and then nothing waits for it. No moment goes in front of the message,
        // here and in SendExcept, so nothing may go this way that has one (Shown.InTime).
        public void SendLoose(Msg type, byte[] body)
        {
            var bytes = Wire.Pack(type, body);
            lock (mGate) foreach (var peer in mPeers) peer.SendLoose(bytes);
        }

        // Host only: to everyone but this player, as it is about what they do.
        public void SendExcept(int player, Msg type, byte[] body, bool loose)
        {
            var bytes = Wire.Pack(type, body);
            lock (mGate) foreach (var peer in mPeers) if (peer.Info.Id == player) continue; else if (loose) peer.SendLoose(bytes); else peer.Send(bytes);
        }

        // Without a moment it is what happened before they came, so they don't wait for it.
        public void SendTo(int player, Msg type, byte[] body, Happened? when = null)
        {
            var bytes = Wire.Pack(type, InTime(type, body, when ?? Happened.LongAgo));
            lock (mGate) foreach (var peer in mPeers) if (peer.Info.Id == player) peer.Send(bytes);
        }

        public void SendPose(Posed pose)
        {
            var bytes = Wire.Pack(Msg.Pose, pose.ToBytes());
            lock (mGate) foreach (var peer in mPeers) peer.SendPose(Me, bytes);
        }

        // Host only: drops whoever sent this and leaves the rest alone. Not by number: someone else may have that one by now.
        public void Kick(Frame sent, string why)
        {
            lock (mGate) foreach (var peer in mPeers) if (peer.Info == sent.Sender) peer.Close(why);
        }

        // Host only: ends the session and tells everyone why. Unlike after a goodbye, they don't wait for the host to come back.
        // They leave as soon as they have read it, so this waits for that: closing earlier can lose the message on a slow connection.
        // atMost: for so many seconds, for those who don't hang up.
        public void End(string why, double atMost = 1.5)
        {
            lock (mGate) { mEnding = why; Send(Msg.Reject, Wire.Write(w => w.Write(why))); }
            for (var until = Now + atMost; Now < until; Thread.Sleep(10)) lock (mGate) if (mStreams.Count == 0) break;   // also those logging in
            Leave(0.1);
            Dispose();
        }

        string mEnding;   // guarded by mGate: set once the host is ending the session, for whoever is still logging in

        public bool Joined { get; private set; }  // joining: has been with the host at least once
        public bool Ended { get; private set; }   // joining: the host ended the session and said why, see Status

        int mLeft;
        readonly ManualResetEvent mGone = new ManualResetEvent(false);

        // Says goodbye and comes back at once: nobody waits for this in the game. The connections are closed on a thread of their own, once the
        // others have hung up, which they do when they have read the goodbye. Closing earlier can throw it away: when something comes in after
        // that, Windows breaks the connection off, and a PC that was too busy to read the goodbye by then takes it for a lost connection.
        // atMost: for so many seconds, for those who don't hang up.
        public void Leave(double atMost = 0.5)
        {
            if (Interlocked.Exchange(ref mLeft, 1) != 0) return;
            Peer[] told;
            lock (mGate) { told = mPeers.ToArray(); Send(Msg.Bye, null); }
            new Thread(() => Close(told, atMost)) { IsBackground = true, Name = "ShipCoop goodbye" }.Start();
        }

        // Whether everything is closed, after so many milliseconds at most.
        public bool WaitGone(int atMost) { return mGone.WaitOne(atMost); }

        // Leaves, and waits until everything is closed.
        public void Dispose() { Leave(); WaitGone(1600); }

        void Close(Peer[] told, double atMost)
        {
            try
            {
                for (var until = Now + atMost; Now < until; Thread.Sleep(5)) lock (mGate) if (!told.Any(p => mPeers.Contains(p))) break;
                mClosed = true;
                mStop.Set();
                Stream[] open;
                lock (mGate) open = mStreams.ToArray();
                foreach (var stream in open) stream.Dispose();
                mDoor.Close();
                mThread.Join(1000);
                Status = "Off";
            }
            catch (Exception e) { Status = "Off, after an error: " + e.Message; }   // nobody else would hear of it on this thread
            finally { State = Link.Off; mGone.Set(); }
        }

        // ---- Hosting: one thread waits for connections, and each connection gets its own.

        void RunHost()
        {
            while (!mClosed)
            {
                if (!mLogins.Wait(100)) continue;   // enough people are logging in already
                var handedOver = false;
                try
                {
                    var stream = Open();
                    if (!Track(stream)) return;
                    new Thread(() => Serve(stream)) { IsBackground = true, Name = "ShipCoop player" }.Start();
                    handedOver = true;
                }
                catch (GiveUpException e) { Status = e.Message; State = Link.Failed; return; }
                catch (Exception e)
                {
                    if (mClosed) return;
                    Status = "Trouble accepting connections, retrying (" + e.Message + ")";
                    if (mStop.WaitOne(1000)) return;
                }
                finally { if (!handedOver) mLogins.Release(); }
            }
        }

        void Serve(Stream stream)
        {
            Peer peer = null;
            var why = "connection lost";
            var loggingIn = true;
            try
            {
                stream.ReadTimeout = stream.WriteTimeout = LoginTimeout;
                LoginAsHost(stream, ref peer);
                loggingIn = false;
                mLogins.Release();
                stream.ReadTimeout = stream.WriteTimeout = SilenceTimeout;
                Talk(peer);
            }
            catch (Refused e) { Deliver(new Frame { Type = Msg.Notice, Text = e.Message }); }
            catch (Exception e) { why = Reason(e); }
            finally
            {
                stream.Dispose();
                Untrack(stream);
                if (peer != null) lock (mGate) RemovePeer(peer, peer.Why ?? why);
                if (loggingIn) { mStop.WaitOne(1000); mLogins.Release(); }   // also slows down anyone guessing codes
            }
        }

        // Both of these are called with mGate held, so everyone hears about comings and goings in the same order.

        int AddPeer(Peer peer, string name)
        {
            var old = mPeers.FirstOrDefault(p => Login.Same(p.Key, peer.Key));
            if (old != null) { old.Close("reconnected"); RemovePeer(old, "reconnected"); }
            var id = Enumerable.Range(1, MaxPlayers - 1).FirstOrDefault(i => !mOthers.ContainsKey(i));
            if (id == 0) return 0;
            name = mNames.Give(peer.Key, name);
            peer.Info = new PlayerInfo { Id = id, Name = name };
            foreach (var p in mPeers)
            {
                peer.Send(Wire.Pack(Msg.PlayerJoined, Wire.Write(w => { w.Write((byte)p.Info.Id); w.Write(p.Info.Name); })));
                p.Send(Wire.Pack(Msg.PlayerJoined, Wire.Write(w => { w.Write((byte)id); w.Write(name); })));
            }
            mPeers.Add(peer);
            mOthers[id] = peer.Info;
            State = Link.Connected;
            Deliver(new Frame { Type = Msg.Connected, From = id, Text = name });
            return id;
        }

        void RemovePeer(Peer peer, string why)
        {
            if (!mPeers.Remove(peer)) return;
            var id = peer.Info.Id;
            mOthers.Remove(id);
            foreach (var p in mPeers)
            {
                Interlocked.Exchange(ref p.Poses[id], null);
                p.Send(Wire.Pack(Msg.PlayerLeft, Wire.Write(w => { w.Write((byte)id); w.Write(Wire.Text(why, 200)); })));
            }
            if (mPeers.Count == 0 && !mClosed) State = Link.Waiting;
            Deliver(new Frame { Type = Msg.Disconnected, From = id, Text = why });
        }

        void LoginAsHost(Stream stream, ref Peer peer)
        {
            var nonce = Login.Random(16);
            Write(stream, Msg.Challenge, nonce);
            var frame = Wire.Read(stream, Wire.MaxBeforeLogin);
            if (frame.Type != Msg.Hello) throw new InvalidDataException("Expected a hello");
            var hello = Hello.From(frame.Body);
            if (hello.Protocol != Wire.Protocol) Refuse(stream, "You and the host have different versions of the co-op mod");
            if (!Login.Same(hello.Proof, Login.Proof(mSettings.Code, "join", nonce, hello.Nonce, hello.Name))) Refuse(stream, "Wrong session code");
            if (hello.ModVersion != mSettings.ModVersion)
                Refuse(stream, "You and the host have different versions of the co-op mod (" + Wire.Text(hello.ModVersion, 20) + ", and the host has " + mSettings.ModVersion + ")");
            if (hello.ModBuild != mSettings.ModBuild) Refuse(stream, "You and the host have different builds of co-op mod " + mSettings.ModVersion + ". Copy the same file to both PCs");
            if (hello.GameId != mSettings.GameId) Refuse(stream, "You and the host have different versions of the game");

            var name = Wire.Text(hello.Name, Wire.MaxName);
            if (name == "") name = "Cutter";
            var candidate = new Peer { Stream = stream, Key = hello.Key };
            var id = 0; string ending;
            lock (mGate) { ending = mEnding; if (ending == null) id = AddPeer(candidate, name); if (id != 0) peer = candidate; }
            if (ending != null) Refuse(stream, ending);
            if (id == 0) Refuse(stream, "The session is full (" + MaxPlayers + " players)");
            Write(stream, Msg.Welcome, Wire.Write(w =>
            {
                w.Write((byte)id);
                w.Write(mSettings.Name);
                w.Write(Login.Proof(mSettings.Code, "host", nonce, hello.Nonce, mSettings.Name));
                w.Write(Mine(Now));   // a first idea of session time, until the pings have it better
                w.Write(candidate.Info.Name);
            }));
        }

        static void Refuse(Stream stream, string why)
        {
            Write(stream, Msg.Reject, Wire.Write(w => w.Write(why)));
            throw new Refused("Refused a connection: " + why);
        }

        // ---- Joining

        void RunJoiner()
        {
            while (!mClosed)
            {
                try
                {
                    State = Link.Waiting;
                    var stream = Open();
                    if (!Track(stream)) return;
                    try
                    {
                        stream.ReadTimeout = stream.WriteTimeout = LoginTimeout;
                        var host = LoginAsJoiner(stream);
                        stream.ReadTimeout = stream.WriteTimeout = SilenceTimeout;
                        TalkToHost(host);
                    }
                    finally { stream.Dispose(); Untrack(stream); }
                }
                catch (GiveUpException e) { Status = e.Message; State = Link.Failed; return; }
                catch (Refused e) { Status = e.Message; State = Link.Failed; return; }   // retrying can't help
                catch (Left) { Status = "The host left. Waiting in case they come back"; }
                catch (Exception e)
                {
                    if (mClosed) return;
                    Status = (e is SocketException ? "Not reachable yet" : "Connection lost") + ", retrying (" + e.Message + ")";
                }
                if (mStop.WaitOne(RetryDelay)) return;
            }
        }

        void TalkToHost(Peer host)
        {
            lock (mGate)
            {
                mPeers.Add(host);
                mOthers[0] = host.Info;
                Status = "Connected to " + host.Info.Name;
                Joined = true;
                State = Link.Connected;
                Deliver(new Frame { Type = Msg.Connected, From = 0, Text = host.Info.Name });
            }
            var why = "connection lost";
            try { Talk(host); }
            catch (Exception e) { why = Reason(e); throw; }
            finally
            {
                lock (mGate)
                {
                    mPeers.Clear();
                    if (!mClosed) State = Link.Waiting;
                    foreach (var player in mOthers.Keys.OrderByDescending(i => i))
                        Deliver(new Frame { Type = Msg.Disconnected, From = player, Text = player == 0 ? why : "lost with the host" });
                    mOthers.Clear();
                }
            }
        }

        Peer LoginAsJoiner(Stream stream)
        {
            var frame = Wire.Read(stream, Wire.MaxBeforeLogin);
            if (frame.Type != Msg.Challenge || frame.Body.Length != 16) throw new InvalidDataException("Not a co-op host");
            var hello = new Hello
            {
                Protocol = Wire.Protocol, ModVersion = mSettings.ModVersion, ModBuild = mSettings.ModBuild, GameId = mSettings.GameId,
                Name = mSettings.Name, Key = mKey, Nonce = Login.Random(16)
            };
            hello.Proof = Login.Proof(mSettings.Code, "join", frame.Body, hello.Nonce, hello.Name);
            var asked = Mine(Now);
            Write(stream, Msg.Hello, hello.ToBytes());

            var answer = Wire.Read(stream, Wire.MaxBeforeLogin);
            if (answer.Type == Msg.Reject) throw new Refused(Wire.Text(Wire.Parse(answer.Body, r => r.ReadString()), 200));
            if (answer.Type != Msg.Welcome) throw new InvalidDataException("Expected a welcome");
            return Wire.Parse(answer.Body, r =>
            {
                var id = r.ReadByte();
                var name = r.ReadString();
                if (!Login.Same(r.ReadBytes(32), Login.Proof(mSettings.Code, "host", frame.Body, hello.Nonce, name))) throw new Refused("The host doesn't know the session code");
                if (id < 1 || id >= MaxPlayers) throw new InvalidDataException("Bad player number");
                var hosts = r.ReadDouble();
                Me = id;
                MyName = Wire.Text(r.ReadString(), Wire.MaxName);
                var host = new Peer { Stream = stream, Info = new PlayerInfo { Id = 0, Name = Wire.Text(name, Wire.MaxName) } };
                host.Clock.Heard(asked, hosts, hosts, Mine(Now));
                mClock = host.Clock;
                return host;
            });
        }

        // ---- Both sides

        Stream Open()
        {
            var stream = mDoor.Open(s => Status = s);
            return mSettings.Rough == null ? stream : new RoughStream(stream, mSettings.Rough);
        }

        bool Track(Stream stream)
        {
            lock (mGate) if (!mClosed) { mStreams.Add(stream); return true; }
            stream.Dispose();
            return false;
        }

        void Untrack(Stream stream) { lock (mGate) mStreams.Remove(stream); }

        static string Reason(Exception e)
        {
            if (e is Left) return "left";
            if (e is Refused) return "ended: " + e.Message;
            if (e is InvalidDataException) return "sent something unexpected: " + e.Message;
            return "connection lost: " + e.Message;
        }

        // Home networks, this PC, and private VPNs. Anything from the open internet is refused.
        public static bool IsPrivate(IPAddress address)
        {
            if (IPAddress.IsLoopback(address)) return true;
            var b = address.GetAddressBytes();
            if (b.Length != 4) return false;
            return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] < 32) || (b[0] == 192 && b[1] == 168) ||
                   (b[0] == 169 && b[1] == 254) || (b[0] == 100 && b[1] >= 64 && b[1] < 128);
        }

        static void Write(Stream stream, Msg type, byte[] body)
        {
            var bytes = Wire.Pack(type, body);
            stream.Write(bytes, 0, bytes.Length);
        }

        // sender: whose connection it came over; none for local messages. Everyone has their own limit, so nobody is dropped for another's flood.
        void Deliver(Frame frame, PlayerInfo sender = null)
        {
            if (frame.At == 0) frame.At = Now; else Unread.Add(Now - frame.At);
            var local = frame.Type >= Msg.Connected;
            if (!local && (frame.Loose || Messages.Of(frame.Type).Travels == Travels.Newest) && sender.Waiting > 500) return;   // the game is busy loading
            // Someone joining late gets everything that has happened to the ship at once.
            if (!local && sender.Waiting > (IsHost ? 5000 : 100000)) throw new InvalidDataException("Too many messages");
            if (!local) { frame.Sender = sender; Interlocked.Increment(ref sender.Waiting); }
            (frame.Loose && !local ? mMoving : mInbox).Enqueue(frame);
        }

        void Talk(Peer peer)
        {
            var done = new ManualResetEvent(false);
            var writer = new Thread(() => WriteLoop(peer, done)) { IsBackground = true, Name = "ShipCoop send" };
            writer.Start();
            var loose = peer.Stream as ILoose;
            if (loose != null) loose.Arrived = (bytes, at) => { var frame = Wire.Read(new MemoryStream(bytes), Wire.MaxFrame); frame.At = at; TakeLoose(peer, frame); };
            try
            {
                while (true)
                {
                    var frame = Wire.Read(peer.Stream, Wire.MaxFrame);
                    peer.Info.Heard = Now;
                    frame.From = peer.Info.Id;
                    frame.At = loose != null ? loose.CameIn : Now;
                    if (frame.Type == Msg.Ping || frame.Type == Msg.Pong) Pinged(peer, frame);
                    else if (frame.Type == Msg.Loose) TakeLoose(peer, frame);   // a connection that only has one way
                    else if (frame.Type == Msg.Bye) throw new Left();
                    else if (frame.Type == Msg.Reject && !IsHost)
                    {
                        var because = Wire.Text(Wire.Parse(frame.Body, r => r.ReadString()), 200);
                        Ended = true;
                        throw new Refused(because);
                    }
                    else if (IsHost) FromPlayer(peer, frame);
                    else FromHost(peer, frame);
                }
            }
            finally
            {
                done.Set();
                peer.Wake.Set();
                peer.Stream.Dispose();
                writer.Join(1000);
            }
        }

        // A ping has when it left. The answer adds when it came in here and when the answer left, all by the clock of whoever says it.
        void Pinged(Peer peer, Frame frame)
        {
            if (frame.Type == Msg.Ping)
            {
                if (frame.Body.Length != 8) throw new InvalidDataException("Bad ping");
                var body = new byte[24];
                frame.Body.CopyTo(body, 0);
                BitConverter.GetBytes(Mine(frame.At)).CopyTo(body, 8);
                BitConverter.GetBytes(Mine(Now)).CopyTo(body, 16);
                var answer = Wire.Pack(Msg.Pong, body);
                if (frame.Loose) peer.SendLoose(answer); else peer.Send(answer);
                return;
            }
            if (frame.Body.Length != 24) throw new InvalidDataException("Bad pong");
            peer.Clock.Heard(BitConverter.ToDouble(frame.Body, 0), BitConverter.ToDouble(frame.Body, 8), BitConverter.ToDouble(frame.Body, 16), Mine(frame.At));
            if (peer.Clock.Trip >= 0) peer.Info.PingMs = (int)Math.Round(peer.Clock.Trip * 1000);
        }

        // Inside: a number that counts up, then the message.
        void TakeLoose(Peer peer, Frame outer)
        {
            if (outer.Type != Msg.Loose || outer.Body.Length < 5) throw new InvalidDataException("Bad loose message");
            peer.Info.Heard = Now;
            var number = BitConverter.ToUInt32(outer.Body, 0);
            var frame = new Frame { Type = (Msg)outer.Body[4], From = peer.Info.Id, Loose = true, At = outer.At, Body = outer.Body.Skip(5).ToArray() };
            var line = Messages.Of(frame.Type);
            var may = frame.Type == Msg.Ping || frame.Type == Msg.Pong || frame.Type == Msg.Relayed || (line != null && line.Goes(Comes) && line.Travels != Travels.Certain);
            if (!may) throw new InvalidDataException("message " + frame.Type + " can't be sent loosely");
            if (frame.Type == Msg.Relayed && (Inside(frame.Body) == null || Inside(frame.Body).Travels == Travels.Certain)) throw new InvalidDataException("Bad loose message");
            peer.Info.LooseIn++;
            if (number > peer.LooseSeen) { peer.Info.LooseLost += (int)Math.Min(1000000, number - peer.LooseSeen - 1); peer.LooseSeen = number; }
            else if (peer.Info.LooseLost > 0) peer.Info.LooseLost--;   // only late
            if (frame.Type == Msg.Ping || frame.Type == Msg.Pong) Pinged(peer, frame);
            else if (IsHost) FromPlayer(peer, frame); else FromHost(peer, frame);
        }

        static void WriteLoose(Peer peer, byte[] bytes)
        {
            var body = new byte[bytes.Length];   // 4 bytes of length go, 4 bytes of number come
            BitConverter.GetBytes(++peer.LooseSent).CopyTo(body, 0);
            Buffer.BlockCopy(bytes, 4, body, 4, bytes.Length - 4);
            var packed = Wire.Pack(Msg.Loose, body);
            var loose = peer.Stream as ILoose;
            if (loose != null) loose.SendLoose(packed); else peer.Stream.Write(packed, 0, packed.Length);
        }

        Way Comes => IsHost ? Way.ToHost : Way.FromHost;   // to us

        // The line of what is inside one that the host passes on: the player's number, the kind, and then the message. Null when it can't be one.
        static Message Inside(byte[] body)
        {
            var line = body.Length < 2 ? null : Messages.Of((Msg)body[1]);
            return line != null && line.Goes(Way.PassedOn) ? line : null;
        }

        void FromPlayer(Peer peer, Frame frame)
        {
            if (frame.Body.Length > MaxFromPlayer && frame.Type != Msg.Report) throw new InvalidDataException("Message too large");
            var line = Messages.Of(frame.Type);
            if (line == null || !line.Goes(Comes)) throw new InvalidDataException("message " + frame.Type + " is only for hosts");
            var passed = line.Goes(Way.PassedOn);
            if (line.InTime) { TakeMoment(frame); frame.When.By = (byte)peer.Info.Id; }   // whoever they say it was: nobody does things in another player's name
            if (passed) line.Check(frame.Body);   // refuse bad ones before passing them on
            if (line.Spreads) peer.CountPassed(frame.Body.Length);
            if (passed)
            {
                var bytes = Wire.Pack(Msg.Relayed, Wire.Write(w => { w.Write((byte)peer.Info.Id); w.Write((byte)frame.Type); w.Write(line.InTime ? Happened.Pack(frame.When.Time, frame.When.By, frame.Body) : frame.Body); }));
                lock (mGate)
                    if (mPeers.Contains(peer))
                        foreach (var p in mPeers)
                            if (p == peer) continue;
                            else if (line.Travels == Travels.Newest) p.SendPose(peer.Info.Id, bytes);
                            else p.Send(bytes);
            }
            Deliver(frame, peer.Info);
        }

        static void TakeMoment(Frame frame) { byte[] body; frame.When = Happened.Unpack(frame.Body, MaxPlayers, out body); frame.Body = body; }

        void FromHost(Peer host, Frame frame)
        {
            switch (frame.Type)
            {
                case Msg.PlayerJoined:
                    var info = Wire.Parse(frame.Body, r => new PlayerInfo { Id = r.ReadByte(), Name = Wire.Text(r.ReadString(), Wire.MaxName) });
                    lock (mGate)
                    {
                        if (info.Id < 1 || info.Id >= MaxPlayers || info.Id == Me || mOthers.ContainsKey(info.Id)) throw new InvalidDataException("Bad player number");
                        mOthers[info.Id] = info;
                    }
                    Deliver(new Frame { Type = Msg.Connected, From = info.Id, Text = info.Name });
                    break;
                case Msg.PlayerLeft:
                    var who = 0;
                    var why = Wire.Parse(frame.Body, r => { who = r.ReadByte(); return Wire.Text(r.ReadString(), 200); });
                    lock (mGate) if (who == 0 || !mOthers.Remove(who)) throw new InvalidDataException("Unknown player left");
                    Deliver(new Frame { Type = Msg.Disconnected, From = who, Text = why });
                    break;
                case Msg.Relayed:
                    if (Inside(frame.Body) == null) throw new InvalidDataException("Bad relayed message");
                    var from = frame.Body[0];
                    // Positions can overtake the news that someone joined or left.
                    lock (mGate) if (from == 0 || !mOthers.ContainsKey(from)) return;
                    var inside = new Frame { Type = (Msg)frame.Body[1], From = from, Loose = frame.Loose, At = frame.At, Body = frame.Body.Skip(2).ToArray() };
                    var its = Messages.Of(inside.Type);
                    if (its == null) throw new InvalidDataException("Bad relayed message");
                    if (its.InTime) TakeMoment(inside);
                    Deliver(inside, host.Info);
                    break;
                default:
                    var line = Messages.Of(frame.Type);
                    if (line == null || !line.Goes(Comes)) throw new InvalidDataException("message " + frame.Type + " isn't expected from a host");
                    if (line.InTime) TakeMoment(frame);
                    Deliver(frame, host.Info);
                    break;
            }
        }

        void WriteLoop(Peer peer, ManualResetEvent done)
        {
            try
            {
                double nextPing = 0, nextBeat = 0; var pieces = new Pieces(peer.Stream, peer.Queue, SilenceTimeout / 1000.0);
                while (!done.WaitOne(0))
                {
                    // Once a second one that has to arrive: a connection on which nothing does for ten seconds counts as lost.
                    if (Now >= nextBeat && !pieces.Midway) { nextBeat = Now + BeatEvery; Write(peer.Stream, Msg.Ping, BitConverter.GetBytes(Mine(Now))); }
                    byte[] bytes;
                    var more = pieces.Write(Now);
                    for (var i = 0; i < MaxPlayers; i++)
                    {
                        bytes = Interlocked.Exchange(ref peer.Poses[i], null);
                        if (bytes != null) WriteLoose(peer, bytes);
                    }
                    while (peer.Loose.TryDequeue(out bytes)) WriteLoose(peer, bytes);
                    // Last, so that it isn't held up by what goes before it.
                    if (Now >= nextPing) { nextPing = Now + PingEvery; WriteLoose(peer, Wire.Pack(Msg.Ping, BitConverter.GetBytes(Mine(Now)))); }
                    if (!more) peer.Wake.WaitOne((int)Math.Max(1, Math.Min(pieces.Full ? 5 : 250, (nextPing - Now) * 1000)));
                }
            }
            catch (Exception) { peer.Stream.Dispose(); }   // the reading side then reports the loss
        }
    }

    // Home network: the host listens, the other players connect to its address.
    public sealed class NetworkDoor : Door
    {
        readonly bool mHost;
        readonly string mAddress;
        readonly int mPort;
        readonly object mGate = new object();
        TcpListener mListener;
        TcpClient mConnecting;
        bool mClosed;

        public NetworkDoor(bool host, string address, int port) { mHost = host; mAddress = address; mPort = port; }

        public override Stream Open(Action<string> status)
        {
            if (mHost) return Accept(status);
            status("Connecting to " + mAddress);
            var client = new TcpClient(AddressFamily.InterNetwork);
            try
            {
                lock (mGate) { mConnecting = client; if (mClosed) throw new ObjectDisposedException("door"); }
                client.Connect(mAddress, mPort);
                client.NoDelay = true;
                return client.GetStream();   // closing the stream closes the connection
            }
            catch { client.Close(); throw; }
        }

        Stream Accept(Action<string> status)
        {
            if (mListener == null)
            {
                var listener = new TcpListener(IPAddress.Parse(mAddress), mPort);
                try { listener.Start(4); }
                catch (SocketException e) { throw new GiveUpException("Can't host on port " + mPort + ": " + e.Message); }
                lock (mGate)
                {
                    mListener = listener;
                    if (mClosed) listener.Stop();
                }
            }
            while (true)
            {
                status("Waiting for players");
                var client = mListener.AcceptTcpClient();
                if (Session.IsPrivate(((IPEndPoint)client.Client.RemoteEndPoint).Address)) { client.NoDelay = true; return client.GetStream(); }
                client.Close();
            }
        }

        public override void Close()
        {
            lock (mGate)
            {
                mClosed = true;
                if (mListener != null) mListener.Stop();
                if (mConnecting != null) mConnecting.Close();
            }
        }
    }
}
