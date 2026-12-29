// What players who are hurt can be heard to utter, and which of the game's own recordings it is made of. When they utter what: Throat.cs. No game code here.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    // The numbers go over the network: only ever add at the end. The last three aren't heard: they end what is.
    public enum Uttered : byte { Nothing, Scream, Burnt, Struck, Shocked, Frozen, Groan, Moan, Faint, Choke, Quiet, Cut, Gone }   // Quiet: they are better. Cut: dead, in the middle of a cry. Gone: dead without one

    public static class Utter
    {
        // Which of the game's recordings: what they are called there. Choking takes turns, in and out. A scream has recordings of any kind, by their number (CryCuts.Screams), and this kind only while a voice has none there.
        static readonly Dictionary<Uttered, string[]> sKinds = new Dictionary<Uttered, string[]>
        {
            { Uttered.Scream, new[] { "grunt_flame_major" } }, { Uttered.Burnt, new[] { "grunt_flame_major" } }, { Uttered.Struck, new[] { "grunt_gen_major", "grunt_impact_major" } },
            { Uttered.Shocked, new[] { "grunt_elec_major" } }, { Uttered.Frozen, new[] { "grunt_cryo_major" } }, { Uttered.Groan, new[] { "grunt_flame_medium", "grunt_gen_medium" } },
            { Uttered.Moan, new[] { "grunt_gen_minor", "grunt_flame_minor" } }, { Uttered.Faint, new[] { "breath_heavy_out" } }, { Uttered.Choke, new[] { "breath_panic_in", "breath_panic_out" } }
        };
        public const int Breaths = 4;   // of one choking

        // How much softer than recorded, in dB: to oneself, and over the radio. The recordings are nearly as loud as a sample can be, and the game turns each kind down where our bank can't ask for it. Without
        // this they were cut off flat, and a groan was as loud as a scream. The radio's are that much higher because they were set while BankTest.exe still made the radio about 10 dB too loud (docs\dying.md). So the others' cries are 11 to 13 dB softer than one's own, in the game as well. The second voice is about 4 dB louder than the others. What is left is a little louder than the game's own grunts: BankTest.exe with "compare" has both side by side.
        // It goes by the kind of the recording, and not by what it is uttered for, as one recording can serve two.
        static readonly Dictionary<string, (float Own, float Radio)> sSofter = new Dictionary<string, (float, float)>
        {
            { "grunt_flame_major", (8, 29) }, { "grunt_gen_major", (8, 27) }, { "grunt_impact_major", (8, 27) }, { "grunt_elec_major", (8, 31) }, { "grunt_cryo_major", (7, 28) }, { "grunt_flame_medium", (11, 29) }, { "grunt_gen_medium", (11, 29) },
            { "grunt_gen_minor", (9, 28) }, { "grunt_flame_minor", (9, 28) }, { "breath_heavy_out", (0, 18) }, { "breath_panic_in", (8, 25) }, { "breath_panic_out", (8, 25) }
        };
        static readonly (float Own, float Radio) sOthers = (8, 29);   // any other kind that a scream is chosen from
        // The radio's filters press a cry before its loudness is set, and so lift what is recorded softly: by so many dB more than a scream. Measured for the usual one with BankTest.exe and "levels".
        static readonly Dictionary<string, float> sLifted = new Dictionary<string, float>
        {
            { "grunt_gen_major", 4 }, { "grunt_impact_major", 4 }, { "grunt_elec_major", 4 }, { "grunt_cryo_major", 6 }, { "grunt_flame_medium", 3 }, { "grunt_gen_medium", 3 },
            { "grunt_gen_minor", 7 }, { "grunt_flame_minor", 7 }, { "breath_heavy_out", 17 }, { "breath_panic_in", 7 }, { "breath_panic_out", 7 }
        };
        public static float Lifted(string kind) => sLifted.TryGetValue(kind, out var by) ? by : 0;
        public static float Softer(string kind, bool own) { var softer = sSofter.TryGetValue(kind, out var known) ? known : sOthers; return own ? softer.Own : softer.Radio; }

        // One hit is one cry, and not a whole recording, which often has several with breaths between them (CryCuts.cs). Only somebody who goes on burning or freezing cries like that. Breaths come one by one anyway.
        public static bool Single(Uttered what) => what is Uttered.Scream or Uttered.Burnt or Uttered.Struck or Uttered.Shocked or Uttered.Frozen or Uttered.Groan;
        public static bool Lasts(Uttered what) => what is Uttered.Burnt or Uttered.Frozen;
        // Whether that is so, for whoever hears them over the radio: they cried the same a moment ago. since: seconds. loud: 1 for a wound, which is a new hit each time. A fire takes less at a time.
        public static bool GoesOn(Uttered what, Uttered before, double since, float loud) => Lasts(what) && what == before && since < 8 && loud < 1;

        public static bool Heard(Uttered what) => sKinds.ContainsKey(what);
        public static IEnumerable<Uttered> All => sKinds.Keys;
        public static string[] Kinds(Uttered what) => sKinds[what];
        public static string[] Kinds() => sKinds.Values.SelectMany(k => k).Distinct().ToArray();

        // When the line of somebody who has died goes dead. screams: they began to at that very cut, and it has to be long enough to be heard as a scream. ends: when the recording does. It breaks off before that: a scream that has faded out by itself isn't cut off.
        const double Fades = 0.1;   // seconds
        public static double CutAt(double now, bool screams, double began, double ends, float last) => screams ? Math.Max(now, Math.Min(began + last, ends - Fades)) : now;

        public static int Rank(Uttered what) => what switch { Uttered.Scream => 4, Uttered.Burnt => 3, Uttered.Struck => 3, Uttered.Shocked => 3, Uttered.Frozen => 3, Uttered.Groan => 2, Uttered.Moan => 1, Uttered.Faint => 1, Uttered.Choke => 1, _ => 0 };
    }

    // Every recording that can be used, by voice and by what it is for, and how the bank plays them.
    public sealed class VoiceTakes
    {
        public const string Bank = "ShipCoopCries";
        readonly Dictionary<int, GameTake[]> mAll = new Dictionary<int, GameTake[]>(), mLong = new Dictionary<int, GameTake[]>();   // mLong: whole recordings, for somebody who goes on burning

        // Never played, by the game's own number: the owner has listened to every recording, and these sound like a machine. Of a recording with two numbers one is enough. BankTest.cs looks whether each voice has enough left for every cry.
        public static readonly HashSet<uint> Never = new HashSet<uint> { };

        public const float LongEnough = 0.6f;   // seconds, for a scream. A shorter one is a yelp

        public static Dictionary<uint, GameTake> Named(TextReader list) => GameTakes.Named(list, Utter.Kinds(), new HashSet<uint>(CryCuts.Screams.Select(c => c.Id)));

        // Each recording is in here once, also when the game has it twice: or it could come twice in a row. One of the voices without a single recording for something is an error: then this isn't the game that we know.
        // screams, single: CryCuts.cs. A recording with two numbers can stand there under either.
        public VoiceTakes(IEnumerable<GameTake> takes, ICollection<uint> never = null, CryCut[] screams = null, CryCut[] single = null)
        {
            var all = GameTakes.Recordings(takes).Where(same => !same.Any(t => (never ?? Never).Contains(t.Id))).ToArray();
            var by = all.Select(same => same[0]).ToLookup(t => t.Voice + t.Kind); var known = all.SelectMany(same => same.Select(t => (t.Id, First: same[0]))).ToDictionary(t => t.Id, t => t.First);
            GameTake[] cut(CryCut[] cuts) => cuts.Where(c => known.ContainsKey(c.Id)).Select(c => known[c.Id].Only(c)).Where(t => t != null).ToArray();
            var chosen = cut(screams ?? CryCuts.Screams).ToLookup(t => t.Voice); var cries = cut(single ?? CryCuts.Single).ToLookup(t => t.Id);
            for (var voice = 0; voice < 4; voice++)
                foreach (var what in Utter.All)
                    for (var half = 0; half < (what == Uttered.Choke ? 2 : 1); half++)
                    {
                        var kinds = what == Uttered.Choke ? new[] { Utter.Kinds(what)[half] } : Utter.Kinds(what);
                        var whole = kinds.SelectMany(k => by[voice + k]).OrderBy(t => t.Id).ToArray(); var some = Utter.Single(what) ? whole.SelectMany(t => cries.Contains(t.Id) ? cries[t.Id] : new[] { t }).ToArray() : whole;
                        if (what == Uttered.Scream) some = chosen[voice].Any() ? chosen[voice].ToArray() : Long(some);
                        if (some.Length == 0) throw new InvalidDataException("the game's voice " + (voice + 1) + " has no " + string.Join(" or ", kinds));
                        mAll.Add(Key(voice, what, half), some); if (Utter.Lasts(what)) { var many = whole.Where(t => cries.Contains(t.Id)).ToArray(); mLong.Add(Key(voice, what, half), many.Length > 1 ? many : whole); }
                    }
        }

        static GameTake[] Long(GameTake[] some)
        {
            var enough = some.Where(t => t.Seconds >= LongEnough).ToArray();
            return enough.Length > 1 ? enough : some.OrderByDescending(t => t.Seconds).Take(2).OrderBy(t => t.Id).ToArray();
        }

        // One of these. next: a number from 1 to so many, never twice the same in a row for the same cry. last: what that player uttered before, as the same recording can be both a scream and a burn.
        public static GameTake Choose(GameTake[] some, uint last, Func<int, int> next)
        {
            var take = some[next(some.Length) - 1];
            return take.Id == last && some.Length > 1 ? some[next(some.Length) - 1] : take;
        }

        static int Key(int voice, Uttered what, int half) => voice * 100 + (int)what * 2 + half;
        public GameTake[] Of(int voice, Uttered what, int breath, bool goesOn = false) => (goesOn && Utter.Lasts(what) ? mLong : mAll)[Key(voice, what, what == Uttered.Choke ? breath % 2 : 0)];

        // radio: how strong the filter is (RadioFilter.cs).
        public static string Event(GameTake take, bool own, int radio = RadioFilter.Usual) => "shipcoop_cry_" + Name(take) + (own ? "_own" : "_radio" + radio);
        public static string Name(GameTake take) => take.Cut == null ? "" + take.Id : take.Id + "_" + take.Cut;   // "231044546_4-66"
        public IEnumerable<BankVoice> Voices() => mAll.Values.Concat(mLong.Values).SelectMany(some => some).GroupBy(Name).SelectMany(same => Ways(same.First()));   // once, also when it serves two

        static IEnumerable<BankVoice> Ways(GameTake take)
        {
            float from = take.Cut?.From ?? 0, lasts = take.Cut == null ? 0 : take.Seconds, own = take.Cut?.Own ?? 0, radio = take.Cut?.Radio ?? 0;
            yield return new BankVoice { Event = Event(take, true), Theirs = take, Bus = SoundBank.PlayerBus, Louder = own - Utter.Softer(take.Kind, true), From = from, Long = lasts };
            for (var strong = 0; strong < RadioFilter.Many; strong++)
                yield return new BankVoice
                {
                    Event = Event(take, false, strong), Theirs = take, Bus = RadioFilter.Bus(strong), Louder = RadioFilter.Louder(strong) - Utter.Softer(take.Kind, false) + (strong == RadioFilter.Clear ? own : radio - Utter.Lifted(take.Kind)), From = from, Long = lasts,
                    Effects = RadioFilter.Effects(strong), NoHighs = RadioFilter.NoHighs(strong), NoLows = RadioFilter.NoLows(strong)
                };
        }
    }
}
