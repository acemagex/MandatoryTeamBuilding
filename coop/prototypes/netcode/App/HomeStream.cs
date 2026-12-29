// DRAFT for N5, compiled, its offline tests pass, never run in the game. Written against cbe5249 of claude/refactor-frame-1-3e24cb.
// Goes into src\App\, next to NetworkDoor. No game code here, so the offline tests can use it over this PC's own network.
//
// On a home network everything went through one stream. One lost packet on Wi-Fi held up all that came behind it, 0.2 to 0.3 s.
// So what may get lost goes by UDP, at the same port. Where that doesn't get through, such as past a firewall that only lets
// the stream in, it goes through the stream as before. Each side finds that out by itself, for its own direction.
//
// ILoose changes: SendLoose(frame, midway). midway: the writer is halfway through a long message (App\Writing.cs), so this one can't go
// into the same stream now. SteamStream sends them apart always. And int Ahead, see there.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace ShipCoop
{
    public sealed class HomeStream : Stream, ILoose
    {
        public const int KeySize = 8;                      // bytes in front of every packet: they say whose it is, and strangers don't know them
        const int Front = KeySize + 1;                     // and one: whether I hear yours
        const double Deaf = 2, Knock = 0.2, Lately = 0.5;  // seconds without a word until the stream is used again; between two packets while they don't hear us; and for how long "I hear you" is true after the last one

        readonly NetworkStream mStream; readonly TcpClient mClient; readonly HomeLane mLane;
        byte[] mKey; volatile EndPoint mTo;
        double mHeard = double.MinValue, mHeardUs = double.MinValue, mKnocked;
        int mClosed;

        public Action<byte[], double> Arrived { get; set; }
        public double CameIn { get; private set; }

        // to: joining: where the host is. Hosting: null until they have said something.
        public HomeStream(TcpClient client, HomeLane lane, EndPoint to) { mClient = client; mStream = client.GetStream(); mLane = lane; mTo = to; }

        // Both sides know the same key after the login, and nobody else does: Login.Proof(code, "loose", host's nonce, joiner's nonce, ""), its first eight bytes.
        public void Use(byte[] key) { var mine = new byte[KeySize]; Buffer.BlockCopy(key, 0, mine, 0, KeySize); mKey = mine; mLane.Add(Name(mine, 0), this); }

        public static ulong Name(byte[] bytes, int at) { return BitConverter.ToUInt64(bytes, at); }

        public int Ahead { get { return 0; } }             // the stream itself waits until there is room
        public bool Apart { get { var heard = Volatile.Read(ref mHeardUs); return Session.Now - heard < Deaf; } }

        // From the thread that writes to the stream, never from two at once.
        public void SendLoose(byte[] frame, bool midway)
        {
            var apart = Apart; var now = Session.Now;
            if (mKey != null && mTo != null && (apart || now - mKnocked > Knock)) { mKnocked = now; Packet(apart ? frame : null, now); }
            if (!apart && !midway) mStream.Write(frame, 0, frame.Length);   // midway: it gets lost. That is what it is for
        }

        void Packet(byte[] frame, double now)
        {
            var bytes = new byte[Front + (frame == null ? 0 : frame.Length)];
            Buffer.BlockCopy(mKey, 0, bytes, 0, KeySize);
            bytes[KeySize] = (byte)(now - Volatile.Read(ref mHeard) < Lately ? 1 : 0);
            if (frame != null) Buffer.BlockCopy(frame, 0, bytes, Front, frame.Length);
            mLane.Send(bytes, mTo);
        }

        // From the lane's own thread.
        internal void Came(byte[] bytes, int count, EndPoint from, double now)
        {
            if (count < Front || mClosed != 0) return;
            Volatile.Write(ref mHeard, now);
            if ((bytes[KeySize] & 1) != 0) Volatile.Write(ref mHeardUs, now);
            if (!from.Equals(mTo)) mTo = from;             // hosting: now we know. Joining: always the host
            var arrived = Arrived;
            if (count == Front || arrived == null) return;
            var frame = new byte[count - Front];
            Buffer.BlockCopy(bytes, Front, frame, 0, frame.Length);
            arrived(frame, now);
        }

        public override int Read(byte[] buffer, int offset, int count) { var n = mStream.Read(buffer, offset, count); CameIn = Session.Now; return n; }
        public override void Write(byte[] buffer, int offset, int count) { mStream.Write(buffer, offset, count); }
        public override void Flush() { mStream.Flush(); }
        public override bool CanRead { get { return true; } }
        public override bool CanWrite { get { return true; } }
        public override bool CanSeek { get { return false; } }
        public override bool CanTimeout { get { return true; } }
        public override int ReadTimeout { get { return mStream.ReadTimeout; } set { mStream.ReadTimeout = value; } }
        public override int WriteTimeout { get { return mStream.WriteTimeout; } set { mStream.WriteTimeout = value; } }
        public override long Length { get { throw new NotSupportedException(); } }
        public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
        public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
        public override void SetLength(long value) { throw new NotSupportedException(); }

        protected override void Dispose(bool disposing)
        {
            if (Interlocked.Exchange(ref mClosed, 1) == 0 && disposing) { if (mKey != null) mLane.Remove(Name(mKey, 0)); mStream.Dispose(); mClient.Close(); }
            base.Dispose(disposing);
        }
    }

    // One UDP socket: the host has one for everybody, at the port of its stream. A joining player has one of their own.
    public sealed class HomeLane : IDisposable
    {
        const int Biggest = 2048, NoResets = -1744830452;  // Windows reports "nobody listens there" as an error of the next Receive, unless it is told not to (SIO_UDP_CONNRESET)

        readonly Socket mSocket;
        readonly Dictionary<ulong, HomeStream> mStreams = new Dictionary<ulong, HomeStream>();   // by key. Guarded by itself
        volatile bool mClosed;
        public int Strange;                                // packets that nobody has the key of, for the log

        // at: where to listen. Port 0 takes any that is free. Throws if it is taken: then there is no lane, and everything goes through the stream.
        public HomeLane(IPEndPoint at)
        {
            mSocket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            try { mSocket.IOControl(NoResets, new byte[] { 0, 0, 0, 0 }, null); } catch (Exception) { }   // then Receive has to put up with them
            try { mSocket.Bind(at); } catch { mSocket.Close(); throw; }
            new Thread(Listen) { IsBackground = true, Name = "ShipCoop loose" }.Start();
        }

        public int Port { get { return ((IPEndPoint)mSocket.LocalEndPoint).Port; } }
        public void Add(ulong key, HomeStream stream) { lock (mStreams) mStreams[key] = stream; }
        public void Remove(ulong key) { lock (mStreams) mStreams.Remove(key); }

        public void Send(byte[] bytes, EndPoint to) { try { mSocket.SendTo(bytes, to); } catch (SocketException) { } catch (ObjectDisposedException) { } }   // it may get lost, also here

        void Listen()
        {
            var bytes = new byte[Biggest];
            while (!mClosed)
            {
                try
                {
                    EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    var count = mSocket.ReceiveFrom(bytes, ref from); var now = Session.Now;
                    if (count < HomeStream.KeySize || !Session.IsPrivate(((IPEndPoint)from).Address)) continue;
                    HomeStream stream;
                    lock (mStreams) mStreams.TryGetValue(HomeStream.Name(bytes, 0), out stream);
                    if (stream == null) Strange++; else stream.Came(bytes, count, from, now);
                }
                catch (ObjectDisposedException) { return; }
                catch (InvalidDataException) { Strange++; }   // what was in it made no sense. Unlike in the stream, the next one can
                catch (SocketException) { if (mClosed) return; Thread.Sleep(1); }
            }
        }

        public void Dispose() { mClosed = true; mSocket.Close(); }
    }

    // NetworkDoor. Hosting: Accept makes one HomeLane(address, port) next to its listener, and returns new HomeStream(client, lane, null).
    // Joining: new HomeLane(new IPEndPoint(IPAddress.Any, 0)) for each attempt, and new HomeStream(client, lane, new IPEndPoint(host, port)); closed with the stream.
    // When a HomeLane can't be made, client.GetStream() as now, and a line in the log.
    // Session, after LoginAsHost and LoginAsJoiner:   var rough = stream as RoughStream; var home = (rough == null ? stream : rough.Inner) as HomeStream; if (home != null) home.Use(Login.Proof(code, "loose", nonce, hello.Nonce, ""));

    // Rough (the made-up bad network, Rough.cs). It sorts loose messages out of the stream only when what is inside isn't ILoose, and counts on whole messages
    // in one Write. Both end here:
    //     public Stream Inner { get { return mInner; } }
    //     Write collects until a message is whole, as Sort does on the way in, and only then hands it to its lane. So its Sender never stops in the middle
    //     of one, and gives everything loose to the inner stream with midway: false.
    //     Receiver: Sort(data, CameIn of the inner stream), always. What the inner stream had to send through the stream gets its delay and loss that way too.
    // The two stand-ins for a stream in the tests get midway and Ahead as well: Mute (Tests.cs) and LateLook (TimelineTests.cs).
}
