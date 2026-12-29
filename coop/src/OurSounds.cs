// Plays our own sounds: bones, flesh, blood and torn suits. The takes are in the DLL (sounds\). The game's sound engine gets them
// as a bank, which is made here, beside the main thread, when the first ship has loaded. They follow the game's own volume
// settings, as they play on its buses. What can be heard when: Core\SoundList.cs, and docs\sounds.md.
//
//   OurSounds.Own(Heard.Break);                         on this player's own body
//   OurSounds.At(place, air, Heard.Cut, Heard.Spurt);   somebody else's. air: whether there is some at that place
//   OurSounds.Keep(who, Heard.Burning, place, air);     in every frame for as long as it goes on. KeepOwn: one's own
//   OurSounds.KeepHiss(who, place, own, strong);        the same for the air that leaves a suit: the game's own hiss
//
// Where a splitsaw went through somebody it sizzles by itself, as long as the ends glow (SawMarks.Ends).
// What belongs to one thing that happens goes into one call: at a lower gore level two of them can be the same sound.
// Anybody may call these at any time, from the main thread. They do nothing while this is off, and an error in here turns only this off.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;
using Set = ShipCoop.Dials.Sounds;

namespace ShipCoop
{
    public static class OurSounds
    {
        const int Most = 12, MostGoing = 6;   // at once, from others: single ones, and ones that go on
        const float Lingers = 0.2f;           // seconds after the last call, until one that goes on ends. And a whole frame without one: some take longer
        const int Fade = 200;                 // ms

        public static int Played;             // for tests
        public static string Last = "";
        public static bool Ready => sOn && sReady;

        static readonly uint sAir = SoundBank.Hash("In_Pressurised_Area"), sNoAir = SoundBank.Hash("false");
        static readonly TakeChooser sChoose = new TakeChooser(Environment.TickCount);
        static readonly SoundPlaces sPlaces = new SoundPlaces(Most);
        static readonly GameObject[] sSources = new GameObject[Most];
        static readonly uint[] sIds = new uint[Most];
        static readonly List<Going> sGoing = new List<Going>();
        static readonly Dictionary<string, float> sSeconds = new Dictionary<string, float>();
        static Func<Heard, bool, int> sCount;
        static GameObject sOwn, sSoft;
        static Task sLoading;
        static bool sOn, sReady;
        internal static Action<Exception> Broken = e => { };

        // ---- What others call

        public static void Own(params Heard[] what)
        {
            if (!Ready) return;
            try { foreach (var one in SoundList.At(Ends.Level, what)) if (Pick(one, true, Here, out var take)) Post(take, true, Body()); }
            catch (Exception e) { Broken(e); }
        }

        // One of one's own that isn't always as loud, 0 to 1.5: the heart. It has a source of its own, as the loudness counts for all that comes from one.
        public static void Own(Heard what, float loud)
        {
            if (!Ready || loud <= 0) return;
            try
            {
                if (!SoundList.At(Ends.Level, what).HasValue || !Pick(what, true, Here, out var take)) return;
                if (sSoft == null) sSoft = Source("own softer sounds");
                Post(take, true, sSoft); LookSound.Loud(sSoft, loud);   // after it: Post makes it as loud as the rest. Nothing is heard before the frame is over
            }
            catch (Exception e) { Broken(e); }
        }

        public static void At(Vector3 place, bool air, params Heard[] what)
        {
            if (!Ready) return;
            try
            {
                var away = Away(place);
                foreach (var one in SoundList.At(Ends.Level, what))
                {
                    if (!Pick(one, false, air && Here, out var take) || away >= Reach(take) || Loudness(take) <= 0) continue;
                    var group = SoundList.Of(one).Group;
                    var i = sPlaces.Take(Time.realtimeSinceStartup, sSeconds[take], group == HeardGroup.Blood);
                    if (i < 0) continue;
                    if (sSources[i] == null) sSources[i] = Source("sound " + i); else if (sIds[i] != 0) AkSoundEngine.StopPlayingID(sIds[i], 50);
                    Put(sSources[i], place, take);
                    sIds[i] = Post(take, false, sSources[i]);
                }
            }
            catch (Exception e) { Broken(e); }
        }

        public static void KeepOwn(Heard what, float loud = 1) { Keep(-1, true, what, Vector3.zero, true, loud); }   // loud: 0 to 1, and it may change while it goes on
        public static void Keep(int who, Heard what, Vector3 place, bool air, float loud = 1) { Keep(who, false, what, place, air, loud); }

        // ---- Where a splitsaw went through somebody: it sizzles as long as the ends glow. At every gore level, as it is mostly their suit

        const float AskAgain = 2;             // seconds until the air is looked for again, as in OurWounds.cs
        struct AirThere { public bool Is; public float Until; }
        static readonly Dictionary<uint, AirThere> sAirs = new Dictionary<uint, AirThere>();   // by the end's number
        public static int Sizzling { get { var n = 0; foreach (var g in sGoing) if (g.Id != 0 && g.Asked == Heard.Sizzle && g.Who != -1) n++; return n; } }   // for tests. -1: a suit that a stinger heats

        // One sound for one cut. There is one recording only: both ends would play it in step, and that is 6 dB louder. They were laid open at the same time, so they are equally hot in each frame.
        // The first of them is heard. The living come before the dead in that list, so it is the stump and not the limb.
        internal static void Sizzle(IReadOnlyList<HotEnd> ends)
        {
            if (ends.Count == 0) { if (sAirs.Count > 0) sAirs.Clear(); return; }
            if (!Ready || Set.Sizzle <= 0) return;
            var own = 0f;
            for (var i = 0; i < ends.Count; i++)
            {
                var end = ends[i]; var first = true;
                for (var before = 0; before < i && first; before++) first = ends[before].Left != end.Left;
                if (!first) continue;
                if (end.Own) own = Mathf.Max(own, end.Left);   // one's own has no place, so all of one's own cuts are one sound: the hottest
                else if (Away(end.Place) < Set.BloodReach) Keep(unchecked((int)(end.Number | 0x80000000)), false, Heard.Sizzle, end.Place, Here && AirBy(end), end.Left * Set.Sizzle / 100);   // a negative number: no player's
            }
            if (own > 0) Keep(-2, true, Heard.Sizzle, Vector3.zero, true, own * Set.Sizzle / 100);
        }

        static bool AirBy(HotEnd end)
        {
            var now = Time.realtimeSinceStartup;
            if (!sAirs.TryGetValue(end.Number, out var air) || now > air.Until) sAirs[end.Number] = air = new AirThere { Is = AirAt.Is(end.Place), Until = now + AskAgain };
            return air.Is;
        }

        // ---- One that goes on

        sealed class Going
        {
            public int Who;
            public bool Own, Dull;
            public Heard Asked, Of;
            public uint Id;        // 0: it is free
            public float Until;
            public int Frame;      // of the last call
            public float Loud;
            public GameObject Source;
        }

        static void Keep(int who, bool own, Heard asked, Vector3 place, bool air, float loud = 1)
        {
            if (!Ready) return;
            try
            {
                var level = SoundList.At(Ends.Level, asked);
                Heard of = 0; var dull = false;
                var heard = level.HasValue && SoundList.Source(level.Value, own, Here && air, out of, out dull);
                Going one = null, free = null;
                foreach (var g in sGoing) if (g.Id == 0) free = g; else if (g.Who == who && g.Own == own && g.Asked == asked) one = g;
                var like = heard ? SoundList.Take(of, dull, 1) : null;   // any of its takes: they all reach as far
                if (!heard || (!own && (Away(place) >= Reach(like) || Loudness(like) <= 0))) { if (one != null) Stop(one); return; }
                if (one == null)
                {
                    if (!own && Others() >= MostGoing) return;   // one's own always gets a place
                    if (free == null) sGoing.Add(free = new Going());
                    one = free;
                    one.Who = who; one.Own = own; one.Asked = asked;
                }
                one.Until = Time.realtimeSinceStartup + Lingers; one.Frame = Time.frameCount;
                if (one.Source == null) { one.Id = 0; one.Source = Source("going " + sGoing.IndexOf(one)); }
                if (!own) Put(one.Source, place, like);
                if (one.Id == 0 || one.Of != of || one.Dull != dull)
                {
                    Stop(one);   // the air came or went, or the gore level was changed
                    one.Of = of; one.Dull = dull; one.Loud = own ? 1 : Loudness(like);   // Post makes it that loud
                    one.Id = Post(Next(of, dull), own, one.Source);
                }
                if (!own) loud *= Loudness(like);
                if (Mathf.Abs(one.Loud - loud) > 0.02f * Mathf.Max(one.Loud, loud)) { LookSound.Loud(one.Source, loud); one.Loud = loud; }
            }
            catch (Exception e) { Broken(e); }
        }

        static int Others() { var n = 0; foreach (var g in sGoing) if (g.Id != 0 && !g.Own) n++; return n; }

        static void Stop(Going one)
        {
            if (one.Id != 0) AkSoundEngine.StopPlayingID(one.Id, Fade);
            one.Id = 0;
        }

        // ---- The air that leaves a suit. The game's own hiss, which goes on until it is stopped

        sealed class Hiss { public uint Who, Id; public float Until, Loud; public int Frame; public GameObject Source; }   // Id 0: it is free
        static readonly List<Hiss> sHisses = new List<Hiss>();
        static bool sNoHiss;
        public static int Hissed;             // for tests

        // Others' is as quiet as all that is heard of their bodies without air. The game doesn't turn it down by itself, and we can't make its own sounds dull.
        // strong: 0 to 1, and it may change while it goes on, as when the suit runs empty.
        public static void KeepHiss(uint who, Vector3 place, bool own, float strong = 1)
        {
            if (!Ready || sNoHiss) return;
            try
            {
                Hiss one = null, free = null;
                foreach (var h in sHisses) if (h.Id == 0) free = h; else if (h.Who == who) one = h;
                var loud = Mathf.Clamp01(strong) * (own ? 1 : Set.Suit / 100 * Mathf.Pow(10, -Set.DullQuieter / 20));
                if (loud <= 0 || (!own && Away(place) >= Set.DullReach)) { if (one != null) Stop(one); return; }
                var starts = one == null;
                if (starts)
                {
                    if (free == null && sHisses.Count >= MostGoing)   // it gets thinner until the suit is empty, so a clearly louder one takes the place of the softest
                    {
                        free = sHisses[0]; foreach (var h in sHisses) if (h.Loud < free.Loud) free = h;
                        if (free.Loud > loud - 0.05f) return;
                        Stop(free);
                    }
                    if (free == null) sHisses.Add(free = new Hiss());
                    one = free; one.Who = who;
                    if (one.Source == null) { one.Source = Source("hiss " + sHisses.IndexOf(one)); AkSoundEngine.SetRTPCValue(SoundBank.Hash(SoundList.HissValue), 1, one.Source); }   // for this source only
                }
                one.Until = Time.realtimeSinceStartup + Lingers; one.Frame = Time.frameCount;
                one.Source.transform.position = place;
                AkSoundEngine.SetObjectPosition(one.Source, one.Source.transform);
                if (starts || Mathf.Abs(one.Loud - loud) > 0.05f * loud) { LookSound.Loud(one.Source, loud); one.Loud = loud; }
                if (!starts) return;
                one.Id = AkSoundEngine.PostEvent(SoundBank.Hash(SoundList.Hiss), one.Source);
                if (one.Id == 0) throw new Exception("the game wouldn't play it");
                Hissed++;
            }
            catch (Exception e) { sNoHiss = true; Coop.Instance.Log.LogWarning("No hiss from suits that leak: " + e); }   // the rest is heard all the same
        }

        static void Stop(Hiss one) { if (one.Id != 0) AkSoundEngine.StopPlayingID(one.Id, Fade); one.Id = 0; }

        // ---- How

        // The game's bus for the world goes by the same state, so what is chosen here is what that bus lets through.
        static bool Here => AkSoundEngine.GetState(sAir, out var now) != AKRESULT.AK_Success || now != sNoAir;

        static bool Pick(Heard what, bool own, bool air, out string take)
        {
            var some = SoundList.Source(what, own, air, out var of, out var dull);
            take = some ? Next(of, dull) : null;
            return some;
        }

        static string Next(Heard of, bool dull) => SoundList.Take(of, dull, sChoose.Next(SoundList.Of(of).File + dull, sCount(of, dull)));

        internal static float Away(Vector3 place)
        {
            var ears = LynxCameraController.MainCameraTransform;
            return ears == null ? float.MaxValue : Vector3.Distance(ears.position, place);
        }

        static GameObject Body() { if (sOwn == null) sOwn = Source("own sounds"); return sOwn; }

        internal static GameObject Source(string name)
        {
            var source = new GameObject("ShipCoop " + name) { hideFlags = HideFlags.DontSave };
            UnityEngine.Object.DontDestroyOnLoad(source);
            source.AddComponent<AkGameObj>();
            return source;
        }

        // The dials. The bank has its own curve for each: Wwise stretches it, and what is quieter than in there gets less volume.
        static float Reach(string take)
        {
            if (SoundList.IsDull(take)) return Set.DullReach;
            var group = SoundList.KindOf(take).Group;
            return group == HeardGroup.Body ? Set.BodyReach : group == HeardGroup.Blood ? Set.BloodReach : group == HeardGroup.Suit ? Set.SuitReach : SoundList.Reach(group);
        }

        static float Loudness(string take)
        {
            var group = SoundList.KindOf(take).Group;
            var part = group == HeardGroup.Body ? Set.Body / 100 : group == HeardGroup.Blood ? Set.Blood / 100 : group == HeardGroup.Suit ? Set.Suit / 100 : 1;
            return SoundList.IsDull(take) ? part * Mathf.Pow(10, (SoundList.DullQuieter - Set.DullQuieter) / 20) : part;
        }

        static void Put(GameObject source, Vector3 place, string take)
        {
            AkSoundEngine.SetScalingFactor(source, Reach(take) / SoundList.Reach(take));
            source.transform.position = place;
            AkSoundEngine.SetObjectPosition(source, source.transform);   // now, as the game does it only later in the frame
        }

        static uint Post(string take, bool own, GameObject source)
        {
            LookSound.Loud(source, own ? 1 : Loudness(take));   // always: the source may have played the other kind before
            var name = SoundList.Event(take, own);
            var id = AkSoundEngine.PostEvent(SoundBank.Hash(name), source);
            if (id == 0) throw new Exception("the game wouldn't play " + name);
            Played++; Last = name;
            return id;
        }

        // ---- Its beginning and end

        internal static void Begin()
        {
            sOn = true; sNoHiss = false;
            if (!sReady && sLoading == null) sLoading = Task.Run(Load);
        }

        // Beside the main thread: 8 MB. The sound engine takes calls from any.
        static void Load()
        {
            var takes = SoundList.Read(Assembly.GetExecutingAssembly());
            var bank = SoundBank.Make("ShipCoop", takes, SoundList.Voices(takes.Keys));
            foreach (var take in takes) sSeconds[take.Key] = take.Value.Seconds;
            sCount = SoundList.Count(takes.Keys);
            var held = GCHandle.Alloc(bank, GCHandleType.Pinned);
            try
            {
                var result = AkSoundEngine.LoadBankMemoryCopy(held.AddrOfPinnedObject(), (uint)bank.Length, out _);
                if (result != AKRESULT.AK_Success) throw new Exception("the game's sound engine doesn't take our bank: " + result);
            }
            finally { held.Free(); }
        }

        internal static void Update()
        {
            if (sLoading != null && sLoading.IsCompleted)
            {
                var done = sLoading; sLoading = null;
                if (done.IsFaulted) throw done.Exception.GetBaseException();
                sReady = true;
            }
            foreach (var one in sGoing) if (one.Id != 0 && Time.realtimeSinceStartup > one.Until && Time.frameCount > one.Frame + 1) Stop(one);
            foreach (var one in sHisses) if (one.Id != 0 && Time.realtimeSinceStartup > one.Until && Time.frameCount > one.Frame + 1) Stop(one);
        }

        internal static void End()
        {
            sOn = false;
            foreach (var one in sGoing) Stop(one);
            foreach (var one in sHisses) Stop(one);
            for (var i = 0; i < Most; i++) { if (sIds[i] != 0) AkSoundEngine.StopPlayingID(sIds[i], Fade); sIds[i] = 0; }
            sPlaces.Clear();
            if (sOwn != null) AkSoundEngine.StopAll(sOwn);
            if (sSoft != null) AkSoundEngine.StopAll(sSoft);
        }
    }

    sealed class OurSoundsFeature : Feature
    {
        public override FeatureId Is => FeatureId.OurSounds;
        public override When Runs => When.InShip;
        public override void Begin(int visit) { OurSounds.Broken = Broke; OurSounds.Begin(); }
        public override void Update() { OurSounds.Update(); }
        public override void Late() { OurSounds.Sizzle(SawMarks.Ends); }   // those of the frame before: SawMarks makes them anew after this
        public override void End() { OurSounds.End(); }
    }
}
