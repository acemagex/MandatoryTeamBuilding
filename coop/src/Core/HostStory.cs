// Where the story of the host's career stands. Every guest's game answers its lists of scenes from this, and so starts the scene that the host's
// game starts, by itself (Story.cs, SharedStory.cs). It goes out when it has changed, and to whoever joins. A guest keeps it in memory only: nothing
// of it gets into their own career.
// No game code here, so it can be tested on its own.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    // Hosting: whether the others have to be told.
    public sealed class StoryNews
    {
        byte[] mLast;

        // Somebody has joined, and knows nothing. Whoever was only gone for a moment has their old number again, so the list of players can't say it.
        public void Again() { mLast = null; }

        public bool Tells(byte[] now)
        {
            if (mLast != null && now.SequenceEqual(mLast)) return false;
            mLast = now;
            return true;
        }
    }

    public sealed class HostStory
    {
        const byte AtWork = 1, ComesBack = 2;

        public bool Work;                     // the host's shift is on
        public bool Back;                     // missed steps come back in the host's career, so their scenes ask as if it stood at Rank
        public byte Rank;                     // only with Back: where its story stands, or 0 when that is at its own rank
        public byte[] Held = new byte[0];     // steps that the host is still being asked about, by their place in StoryBook.Steps. They don't play in the Hab
        public readonly Dictionary<string, int> Counts = new Dictionary<string, int>();   // what it has counted, of the names in StoryBook.Told

        public byte[] ToBytes()
        {
            return Wire.Write(w =>
            {
                w.Write((byte)((Work ? AtWork : 0) | (Back ? ComesBack : 0))); w.Write(Rank);
                w.Write((byte)Held.Length); w.Write(Held);
                w.Write((byte)Counts.Count);
                for (var i = 0; i < StoryBook.Told.Length; i++)   // in the list's order, so the same story always gives the same bytes
                    if (Counts.TryGetValue(StoryBook.Told[i], out var times)) { w.Write((byte)i); w.Write(times); }
            });
        }

        public static HostStory From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var flags = r.ReadByte();
                var story = new HostStory { Work = (flags & AtWork) != 0, Back = (flags & ComesBack) != 0, Rank = r.ReadByte() };
                if (flags > (AtWork | ComesBack) || story.Rank > StoryBook.Last || (story.Rank != 0 && !story.Back)) throw new InvalidDataException("No place where a story can stand");
                story.Held = r.ReadBytes(r.ReadByte());
                if (Array.Exists(story.Held, h => h >= StoryBook.Steps.Length)) throw new InvalidDataException("No such step");
                for (var left = r.ReadByte(); left > 0; left--)
                {
                    var name = r.ReadByte(); var times = r.ReadInt32();
                    if (name >= StoryBook.Told.Length || times < 0 || story.Counts.ContainsKey(StoryBook.Told[name])) throw new InvalidDataException("No such counter");
                    story.Counts.Add(StoryBook.Told[name], times);
                }
                return story;
            });
        }
    }
}
