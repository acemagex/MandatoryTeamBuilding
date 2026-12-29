// The game's own recordings of the player's four voices: which there are, what is in them and how long they are. Read from the installed game, on the player's PC:
// its list of sounds has their names, and its banks have the rest. Nothing of them is copied. Our source has only numbers: which one is a scream, and where the single cries are (CryCuts.cs). No game code here.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ShipCoop
{
    public sealed class GameTake
    {
        public uint Id, Size;            // the game's number for it, and its bytes
        public int Voice;                // 0 to 3, as the player's profile counts them
        public string Kind;              // "grunt_flame_major"
        public float Seconds;            // 0 until it was found in a bank
        public string Sound;             // which recording it is: 90 of them are in the game's banks under two numbers
        public CryCut Cut;               // only this stretch of it, and Seconds is how long that one is. null: all of it

        // One cry of several in it. null when it ends before that: then it is another recording than the one that we know.
        public GameTake Only(CryCut cut) => cut.To > Seconds + 0.1f ? null : new GameTake { Id = Id, Size = Size, Voice = Voice, Kind = Kind, Sound = Sound, Cut = cut, Seconds = cut.To - cut.From };
    }

    public static class GameTakes
    {
        public const string List = "SoundbanksInfo.xml";
        public static readonly string[] Banks = { "SFX_Media_Player.bnk", "SFX_Media_Default.bnk" };
        static readonly Regex sFile = new Regex("<File Id=\"(\\d+)\""), sName = new Regex(@"sfx_player_voice0([1-4])_([a-z_]+?)_\d+\w*\.wav<");

        // From the game's list: a line with the number, and after it one with the name. The same recording can stand there several times. also: numbers of recordings that are wanted whatever their kind is.
        public static Dictionary<uint, GameTake> Named(TextReader list, ICollection<string> kinds, ICollection<uint> also = null)
        {
            var found = new Dictionary<uint, GameTake>(); uint id = 0;
            for (string line; (line = list.ReadLine()) != null;)
            {
                if (line.IndexOf("<File Id", StringComparison.Ordinal) >= 0) { var file = sFile.Match(line); id = file.Success && uint.TryParse(file.Groups[1].Value, out var number) ? number : 0; }
                else if (id != 0 && line.IndexOf("<ShortName", StringComparison.Ordinal) >= 0)
                {
                    var name = line.IndexOf("sfx_player_voice", StringComparison.Ordinal) < 0 ? Match.Empty : sName.Match(line);
                    if (name.Success && (kinds.Contains(name.Groups[2].Value) || (also != null && also.Contains(id)))) found[id] = new GameTake { Id = id, Voice = name.Groups[1].Value[0] - '1', Kind = name.Groups[2].Value };
                    id = 0;
                }
            }
            return found;
        }

        // From a bank: how large they are and how long. Only the first bytes of each are read.
        public static void Measure(Stream bank, IDictionary<uint, GameTake> takes)
        {
            var places = new List<KeyValuePair<GameTake, long>>(); var head = new byte[8]; var top = new byte[140]; long data = -1;
            while (Fill(bank, head, 8) == 8)
            {
                var size = BitConverter.ToUInt32(head, 4); var at = bank.Position;
                if (at + size > bank.Length) throw new InvalidDataException("the bank is cut short");
                var name = Encoding.ASCII.GetString(head, 0, 4);
                if (name == "DIDX")
                {
                    var index = new byte[size]; if (Fill(bank, index, index.Length) != index.Length) throw new InvalidDataException("the bank's index is cut short");
                    for (var i = 0; i + 12 <= index.Length; i += 12)
                        if (takes.TryGetValue(BitConverter.ToUInt32(index, i), out var take)) { take.Size = BitConverter.ToUInt32(index, i + 8); places.Add(new KeyValuePair<GameTake, long>(take, BitConverter.ToUInt32(index, i + 4))); }
                }
                if (name == "DATA") data = at;
                bank.Position = at + size;
            }
            if (places.Count > 0 && data < 0) throw new InvalidDataException("the bank has an index and no recordings");
            foreach (var one in places) { bank.Position = data + one.Value; Describe(one.Key, top, Fill(bank, top, (int)Math.Min(top.Length, one.Key.Size))); }
        }

        // All numbers of each recording, the lowest first. A test's own may not say which recording they are: then each is one by itself.
        public static IEnumerable<GameTake[]> Recordings(IEnumerable<GameTake> takes) =>
            takes.Where(t => t.Seconds > 0).GroupBy(t => t.Voice + t.Kind + "/" + (t.Sound ?? "" + t.Id)).Select(same => same.OrderBy(t => t.Id).ToArray());

        // A recording that is packed as the game does it (Vorbis) has a description, and the number of samples stands in there. No two recordings have the same one: that was compared with the sound itself for all 621 numbers.
        static void Describe(GameTake take, byte[] b, int many)
        {
            take.Seconds = 0; if (many < 12 || Encoding.ASCII.GetString(b, 0, 4) != "RIFF") return;
            for (var at = 12; at + 8 + 0x1C <= many;)
            {
                var size = BitConverter.ToInt32(b, at + 4); if (size < 0) return;
                if (Encoding.ASCII.GetString(b, at, 4) == "fmt ")
                {
                    var rate = BitConverter.ToInt32(b, at + 12); if (size < 0x1C || rate <= 0) return;
                    take.Seconds = BitConverter.ToUInt32(b, at + 8 + 0x18) / (float)rate; if (size <= many - at - 8) take.Sound = Convert.ToBase64String(b, at + 8, size); return;
                }
                if (size > many) return;
                at += 8 + size;
            }
        }

        static int Fill(Stream from, byte[] into, int many) { var got = 0; for (int n; got < many && (n = from.Read(into, got, many - got)) > 0;) got += n; return got; }
    }
}
