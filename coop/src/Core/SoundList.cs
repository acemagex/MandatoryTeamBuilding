// Our own sounds: what each is, how far it carries, what is left of it without air, and at which gore level it plays.
// The takes are the files in sounds\, <name>-01.wav and so on, made by tools\sounds.ps1. A name ending in -dull is the
// copy for where there is no air: only what is deep in it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace ShipCoop
{
    public enum Heard : byte
    {
        Break,                  // a bone
        Crack, LastCrack,       // a body in the press: one at a time, and the heavy ones at its end
        Clicks,                 // the same, splintering
        Cut, Stab, SoftCut,     // a tool goes through flesh: the splitsaw, the stinger's first moment, a limb
        Rip,                    // something is torn off
        Burning, Burst,         // flesh burns: as long as the beam stays, and the first moment of a hit
        Spurt, WeakSpurt, Drop, // blood leaves, and lands
        Hit, HardHit,           // a body meets a wall. Goes with the game's own thud, sfx_dirtyAir_impact_m_body
        Boiling,                // one's own blood without air
        Tear, LongTear,         // a suit
        Hook,                   // takes hold of a suit
        Heart,                  // one beat of one's own
        DryCrack,               // for the gore level Reduced
        Sizzle                  // one's suit gets hot. The same recording as Burning, but it is cloth: it plays at every level
    }

    public enum HeardGroup : byte { Body, Blood, Suit, Own }   // each its own volume and reach

    public sealed class SoundKind
    {
        public Heard Is;
        public string File;
        public HeardGroup Group;
        public Heard Dull;       // whose dull copies it takes
        public bool HasDull;     // without: others hear nothing of it where there is no air
        public bool OwnClear;    // on one's own body it stays clear without air: it is the suit
        public bool Again;       // until it is stopped
    }

    public static class SoundList
    {
        public const float BodyReach = 40, BloodReach = 20, SuitReach = 15;   // metres
        public const float DullReach = 15, DullQuieter = 10;                  // without air: metres, dB (docs\goals.md)

        // The game's own hiss of a suit. It hangs on a value that the game only turns up for its airlocks: at 0 there is nothing to hear.
        // Its other one for one's own suit, with _2D at the end, is silent outside a room.
        public const string Hiss = "sfx_player_suit_sprayed", HissValue = "AirlockSoundsVolume";

        static readonly Dictionary<Heard, SoundKind> sAll = new[]
        {
            Kind(Heard.Break, "break", HeardGroup.Body, Heard.Break),
            Kind(Heard.Crack, "crack", HeardGroup.Body, Heard.Crack),
            Kind(Heard.LastCrack, "last-crack", HeardGroup.Body, Heard.LastCrack),
            Kind(Heard.Clicks, "clicks", HeardGroup.Body, Heard.Crack),
            Kind(Heard.Cut, "cut", HeardGroup.Body, Heard.Stab),
            Kind(Heard.Stab, "stab", HeardGroup.Body, Heard.Stab),
            Kind(Heard.SoftCut, "soft-cut", HeardGroup.Body, Heard.Stab),
            Kind(Heard.Rip, "rip", HeardGroup.Body, Heard.Rip),
            Kind(Heard.Burning, "burning", HeardGroup.Blood, Heard.Burning, again: true),
            Kind(Heard.Burst, "burst", HeardGroup.Blood, null),
            Kind(Heard.Spurt, "spurt", HeardGroup.Blood, Heard.Spurt),
            Kind(Heard.WeakSpurt, "weak-spurt", HeardGroup.Blood, Heard.Spurt),
            Kind(Heard.Drop, "drop", HeardGroup.Blood, Heard.Drop),
            Kind(Heard.Hit, "hit", HeardGroup.Body, Heard.Hit),
            Kind(Heard.HardHit, "hard-hit", HeardGroup.Body, Heard.HardHit),
            Kind(Heard.Boiling, "boiling", HeardGroup.Own, null, ownClear: true, again: true),
            Kind(Heard.Tear, "tear", HeardGroup.Suit, Heard.Tear, ownClear: true),
            Kind(Heard.LongTear, "long-tear", HeardGroup.Suit, Heard.LongTear, ownClear: true),
            Kind(Heard.Hook, "hook", HeardGroup.Suit, null, ownClear: true),
            Kind(Heard.Heart, "heart", HeardGroup.Own, null, ownClear: true),
            Kind(Heard.DryCrack, "dry-crack", HeardGroup.Body, Heard.DryCrack),
            Kind(Heard.Sizzle, "burning", HeardGroup.Blood, Heard.Burning, ownClear: true, again: true)   // after Burning, whose takes these are
        }.ToDictionary(k => k.Is);

        static SoundKind Kind(Heard is_, string file, HeardGroup group, Heard? dull, bool ownClear = false, bool again = false) =>
            new SoundKind { Is = is_, File = file, Group = group, Dull = dull ?? is_, HasDull = dull.HasValue, OwnClear = ownClear, Again = again };

        public static IEnumerable<SoundKind> All => sAll.Values;
        public static SoundKind Of(Heard what) => sAll[what];

        public static float Reach(HeardGroup group) => group == HeardGroup.Body ? BodyReach : group == HeardGroup.Blood ? BloodReach : group == HeardGroup.Suit ? SuitReach : 0;
        public static float Reach(string take) => IsDull(take) ? DullReach : Reach(KindOf(take).Group);

        // What plays for somebody who wants to see less. Null: nothing. Cloth, metal and one's own heart play at every level.
        public static Heard? At(Gore level, Heard what)
        {
            if (level == Gore.Full || what >= Heard.Tear && what <= Heard.Heart || what == Heard.Sizzle) return what;
            if (level == Gore.Off) return null;
            switch (what)
            {
                case Heard.Break: case Heard.Crack: case Heard.LastCrack: case Heard.Clicks: return Heard.DryCrack;
                case Heard.Cut: case Heard.Stab: case Heard.SoftCut: return Heard.Tear;
                case Heard.Rip: return Heard.LongTear;
                case Heard.Spurt: case Heard.WeakSpurt: case Heard.Drop: case Heard.Boiling: return null;
                case Heard.HardHit: return Heard.Hit;   // the hard one has a bone in it
                default: return what;
            }
        }

        // The same for all that is heard of one thing that happens. Each once: the tear of the suit also stands in for the flesh.
        public static Heard[] At(Gore level, params Heard[] together) =>
            together.Select(w => At(level, w)).Where(w => w.HasValue).Select(w => w.Value).Distinct().ToArray();

        // ---- The names of takes and events

        public static string Take(Heard what, bool dull, int number) => Of(what).File + (dull ? "-dull-" : "-") + number.ToString("00");

        // own: at one's own body, so it has no place. Without air that is dull as well, as it comes through the bones.
        public static string Event(string take, bool own) => "shipcoop_" + take.Replace('-', '_') + (own ? "_own" : "");

        // Whose takes to choose from, and which of them. False: there is nothing to hear.
        public static bool Source(Heard what, bool own, bool air, out Heard of, out bool dull)
        {
            var kind = Of(what);
            dull = !air && !(own && kind.OwnClear);
            of = dull ? kind.Dull : what;
            return (own || kind.Group != HeardGroup.Own) && (!dull || kind.HasDull);
        }

        // Every way in which the takes can be played.
        public static IEnumerable<BankVoice> Voices(IEnumerable<string> takes)
        {
            foreach (var take in takes)
            {
                var dull = IsDull(take);
                var kind = KindOf(take);
                var quieter = dull ? -DullQuieter : 0;
                yield return new BankVoice { Event = Event(take, true), Of = take, Bus = SoundBank.PlayerBus, Louder = quieter, Again = kind.Again };
                if (kind.Group == HeardGroup.Own) continue;
                // The bus for collisions goes silent without air by itself. The dull copy is for that very case, so it has to go round it.
                yield return new BankVoice { Event = Event(take, false), Of = take, Bus = dull ? SoundBank.PlayerBus : SoundBank.WorldBus, Reach = Reach(take), Louder = quieter, Again = kind.Again };
            }
        }

        public const string Resource = "sounds/";   // where the takes are in ShipCoop.dll

        public static Dictionary<string, Wave> Read(Assembly mod)
        {
            var takes = new Dictionary<string, Wave>();
            foreach (var name in mod.GetManifestResourceNames().Where(n => n.StartsWith(Resource, StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal))
                using (var from = mod.GetManifestResourceStream(name))
                using (var to = new MemoryStream()) { from.CopyTo(to); takes.Add(name.Substring(Resource.Length), Wave.Read(to.ToArray())); }
            return takes;
        }

        // How many takes there are of each: they are numbered from 1.
        public static Func<Heard, bool, int> Count(IEnumerable<string> takes)
        {
            var many = takes.GroupBy(t => t.Substring(0, t.LastIndexOf('-'))).ToDictionary(g => g.Key, g => g.Count());
            return (what, dull) => many.TryGetValue(Of(what).File + (dull ? "-dull" : ""), out var n) ? n : 0;
        }

        public static bool IsDull(string take) => take.Contains("-dull-");

        public static SoundKind KindOf(string take)
        {
            var name = take.Substring(0, take.LastIndexOf('-'));
            if (name.EndsWith("-dull")) name = name.Substring(0, name.Length - 5);
            return sAll.Values.First(k => k.File == name);
        }
    }

    // Chooses a take, never the same twice in a row.
    public sealed class TakeChooser
    {
        readonly Random mChance;
        readonly Dictionary<string, int> mLast = new Dictionary<string, int>();

        public TakeChooser(int seed) { mChance = new Random(seed); }

        // 1 to many
        public int Next(string of, int many)
        {
            if (many < 1) throw new ArgumentOutOfRangeException(nameof(many));
            if (!mLast.TryGetValue(of, out var last) || many == 1 || last > many) return mLast[of] = 1 + mChance.Next(many);
            var next = 1 + mChance.Next(many - 1);
            return mLast[of] = next >= last ? next + 1 : next;
        }
    }
    // A few places that sounds come from. Each plays one at a time, so that many at once can't crowd out the game's own.
    public sealed class SoundPlaces
    {
        readonly double[] mUntil;
        readonly bool[] mSmall;

        public SoundPlaces(int many) { mUntil = new double[many]; mSmall = new bool[many]; }

        // The one to use, or -1. small: it doesn't cut off anything else, so when all are busy it isn't heard.
        public int Take(double now, double seconds, bool small)
        {
            var best = -1;
            for (var i = 0; i < mUntil.Length; i++)
            {
                if (mUntil[i] <= now) { best = i; break; }
                if (!small && (best < 0 || (mSmall[i] && !mSmall[best]) || (mSmall[i] == mSmall[best] && mUntil[i] < mUntil[best]))) best = i;   // a small one first, then whichever ends first
            }
            if (best >= 0) { mUntil[best] = now + seconds; mSmall[best] = small; }
            return best;
        }

        public void Clear() { Array.Clear(mUntil, 0, mUntil.Length); }
    }
}
