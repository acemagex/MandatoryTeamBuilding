// Our own animation clips: a small file made from Cascadeur's export by glb2clip.py. No Unity.
//
//   "SCAN", version 1, frames a second, loops (0 or 1), frames (2 bytes), bones, the bones' names (length, letters)
//   for each frame: how far the pelvis moved (3 x 2 bytes, 0.2 mm each), and for each bone its turn (3 x 2 bytes)
//   and after that, if there is anything to say: "MORE", what the clip keeps to itself (ClipKeeps), events, and for each its frame (2 bytes) and name
//
// A turn counts from the T-pose, compared with the bone it hangs on, in the body's own axes. A loop leaves out its last frame, as that is its first.
// Readers from before "MORE" stop where it begins, so they go on working.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ShipCoop
{
    [Flags]
    public enum ClipKeeps : byte
    {
        Nothing = 0,
        UpperBody = 1,   // it leaves hips and legs alone
        Hands = 2,       // code puts neither of them on a tool or a grip
        Head = 4,        // the clip has the whole body, so code neither looks nor trails the legs on top
        Legs = 8,        // they trail in the clip already, so code doesn't do it again
        Added = 16,      // no pose but a change, counted from how it begins: it goes on top of whatever plays
        All = 31
    }

    public struct ClipEvent { public float Seconds; public string Name; }

    // Anything that can say how a body stands at a moment: our clips, and later the game's own.
    public interface IBodyMove
    {
        string Name { get; }
        float Seconds { get; }
        bool Loops { get; }
        ClipKeeps Keeps { get; }
        IList<ClipEvent> Events { get; }
        void At(float seconds, BodyPose into);   // changes only the bones it knows about
    }

    public sealed class Clip : IBodyMove
    {
        const float Step = 0.0002f;   // metres

        public string Name { get; private set; }
        public int Frames { get; private set; }
        public int Rate { get; private set; }
        public bool Loops { get; private set; }
        public ClipKeeps Keeps { get; private set; }
        public IList<ClipEvent> Events { get; private set; }
        public float Seconds => (Loops ? Frames : Frames - 1) / (float)Rate;

        int[] mBones;            // by fixed number; -1 for one that this version doesn't know
        Q4[] mTurn; P3[] mMove;  // the turns, bone after bone in every frame; how far the pelvis has moved

        public static Clip Read(string name, byte[] file)
        {
            try { using (var r = new BinaryReader(new MemoryStream(file), Encoding.ASCII)) return Read(name, r); }
            catch (EndOfStreamException) { throw new InvalidDataException("the clip " + name + " ends too early"); }
        }

        static string Text(BinaryReader r, int length)
        {
            var b = r.ReadBytes(length); if (b.Length < length) throw new EndOfStreamException();
            return Encoding.ASCII.GetString(b);
        }

        static Clip Read(string name, BinaryReader r)
        {
            if (Text(r, 4) != "SCAN" || r.ReadByte() != 1) throw new InvalidDataException(name + " isn't a clip that this version can play");
            var c = new Clip { Name = name, Rate = r.ReadByte(), Loops = r.ReadByte() != 0, Frames = r.ReadUInt16(), Events = new ClipEvent[0] };
            if (c.Rate == 0 || c.Frames == 0) throw new InvalidDataException("the clip " + name + " is empty");
            var n = r.ReadByte(); c.mBones = new int[n];
            for (var i = 0; i < n; i++) { var b = Bones.Of(Text(r, r.ReadByte())); c.mBones[i] = b < Bones.Count ? b : -1; }
            c.mTurn = new Q4[c.Frames * n]; c.mMove = new P3[c.Frames];
            for (var f = 0; f < c.Frames; f++)
            {
                c.mMove[f] = new P3(r.ReadInt16() * Step, r.ReadInt16() * Step, r.ReadInt16() * Step);
                for (var b = 0; b < n; b++) c.mTurn[f * n + b] = Turn(r.ReadUInt16(), r.ReadUInt16(), r.ReadUInt16());
            }
            if (r.BaseStream.Length - r.BaseStream.Position < 4 || Text(r, 4) != "MORE") return c;
            c.Keeps = (ClipKeeps)r.ReadByte() & ClipKeeps.All;
            var events = new ClipEvent[r.ReadByte()];
            for (var i = 0; i < events.Length; i++) events[i] = new ClipEvent { Seconds = r.ReadUInt16() / (float)c.Rate, Name = Text(r, r.ReadByte()) };
            c.Tell(c.Keeps, events);
            return c;
        }

        // For clips made before their file could say it.
        public void Tell(ClipKeeps keeps, params ClipEvent[] events)
        {
            Array.Sort(events, (a, b) => a.Seconds.CompareTo(b.Seconds));
            Keeps = keeps; Events = events;
        }

        // Three numbers of 15 bits; the fourth and largest follows from them. Its place is in the two spare bits. Error under 0.01 degrees.
        static Q4 Turn(ushort a, ushort b, ushort c)
        {
            float x = Small(a), y = Small(b), z = Small(c), w = (float)Math.Sqrt(Math.Max(0, 1 - x * x - y * y - z * z));
            switch (a >> 15 << 1 | b >> 15) { case 0: return new Q4(w, x, y, z); case 1: return new Q4(x, w, y, z); case 2: return new Q4(x, y, w, z); default: return new Q4(x, y, z, w); }
        }
        static float Small(ushort v) { return ((v & 0x7FFF) / 32767f * 2 - 1) * 0.70710678f; }

        public void At(float seconds, BodyPose into)
        {
            var at = seconds * Rate;
            if (Loops) at -= Frames * (float)Math.Floor(at / Frames); else at = Math.Max(0, Math.Min(Frames - 1, at));
            int a = Math.Min((int)at, Frames - 1), b = Loops ? (a + 1) % Frames : Math.Min(a + 1, Frames - 1), n = mBones.Length; var t = at - a;
            for (var i = 0; i < n; i++)
            {
                var bone = mBones[i]; if (bone < 0) continue;
                into.Turn[bone] = Q4.Mix(mTurn[a * n + i], mTurn[b * n + i], t);
                if (bone == Bones.Pelvis) into.Move = P3.Mix(mMove[a], mMove[b], t);
            }
        }
    }

    // The clips by name. They are in the DLL itself, so everyone in a session has the same.
    public sealed class ClipStore
    {
        const string Prefix = "clip.";   // of their names in the DLL
        readonly Dictionary<string, IBodyMove> mClips = new Dictionary<string, IBodyMove>(StringComparer.Ordinal);

        public IBodyMove this[string name] => name != null && mClips.TryGetValue(name, out var c) ? c : null;
        public int Count => mClips.Count;
        public ICollection<string> Names => mClips.Keys;
        public void Add(IBodyMove move) { mClips[move.Name] = move; }

        // wrong: is told about each clip that can't be read or that nothing plays. The others still count.
        public static ClipStore Own(Action<string> wrong)
        {
            var store = new ClipStore(); var from = typeof(ClipStore).Assembly;
            foreach (var name in from.GetManifestResourceNames())
            {
                if (!name.StartsWith(Prefix, StringComparison.Ordinal)) continue;
                try
                {
                    using (var stream = from.GetManifestResourceStream(name)) using (var all = new MemoryStream())
                    {
                        stream.CopyTo(all);
                        var clip = Clip.Read(name.Substring(Prefix.Length), all.ToArray()); BodyClips.Known(clip); store.Add(clip);
                    }
                }
                catch (InvalidDataException e) { wrong(e.Message); }
            }
            foreach (var name in BodyClips.Unused(store)) wrong("Nothing plays the clip " + name + ": is that the right name, and is there a _hold for it?");
            return store;
        }
    }
}
