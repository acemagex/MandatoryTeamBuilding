// Whether this build can still read what a run recorded: FakePeer reads <folder>. A stand-in host sends the recorded messages again as they
// are, and a guest leaves a host whose messages can't be read. So after a change to a message, the run that records has to come first. The
// protocol number wouldn't tell: it goes up once for a version, and several branches change messages under it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    public static class RecordedMessages
    {
        // Null: all of it. Otherwise what can't be read, in one line.
        public static string Unreadable(string folder)
        {
            var all = new SortedDictionary<string, int>(StringComparer.Ordinal); var bad = new Dictionary<string, int>(); var why = "";
            void Look(string what, Action read)
            {
                all.TryGetValue(what, out var n); all[what] = n + 1;
                try { read(); }
                catch (Exception e) { bad.TryGetValue(what, out n); bad[what] = n + 1; if (why == "") why = e.Message; }
            }
            foreach (var file in Directory.GetFiles(folder, "*.level")) Look("Level", () => Messages.Level.Check(File.ReadAllBytes(file)));
            foreach (var file in Directory.GetFiles(folder, "*.parts")) Look("ShipParts", () => Messages.ShipParts.Check(File.ReadAllBytes(file)));
            foreach (var file in Directory.GetFiles(folder, "*.changes"))
                using (var from = new BinaryReader(File.OpenRead(file)))
                    while (from.BaseStream.Position < from.BaseStream.Length)
                    {
                        var type = default(Msg); byte[] body = null; var size = 0;
                        try { from.ReadDouble(); type = (Msg)from.ReadByte(); size = from.ReadInt32(); body = from.ReadBytes(size); }
                        catch (Exception e) when (e is EndOfStreamException || e is ArgumentException) { }
                        if (body == null || body.Length != size) { Look("the end of " + Path.GetFileName(file), () => throw new InvalidDataException("cut short")); break; }
                        Look(type.ToString(), () => { var line = Messages.Of(type); if (line == null) throw new InvalidDataException("no such message any more"); line.Check(body); });
                    }
            return bad.Count == 0 ? null : string.Join(", ", all.Where(p => bad.ContainsKey(p.Key)).Select(p => bad[p.Key] + " of " + p.Value + " " + p.Key).ToArray()) + " (" + why + ")";
        }
    }
}
