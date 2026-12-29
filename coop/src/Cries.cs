// Cries of pain. Whoever is wounded screams, groans for as long as it is bad, chokes without air, and falls silent at death: what and when is in Core\Throat.cs. They hear themselves in
// their helmet, and the others hear them over the radio, in the voice that they have chosen (CryNews): through its filter (Core\RadioFilter.cs), with the click and the hiss of an open line.
// All of it is the game's own recordings. We play them ourselves, by a small bank that only points at them, as the game lets just one of its own cries be heard at a time, in the
// listener's voice, and restarts the music's effects with each. Without that bank the game's own grunt is heard at a wound, as before (OwnWounds.cs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using BBI.Unity.Game;
using UnityEngine;
using Set = ShipCoop.Dials.Cries;

namespace ShipCoop
{
    static class Cries
    {
        const string LineOpens = "speFX_weaver_startTalking", LineCloses = "speFX_weaver_stopTalking", LineDead = "speFX_callDisconnect";   // the game's own, as at a call of Weaver's
        const double Opens = 0.12;           // seconds from the click until the voice comes
        const float LineLoud = 1;            // next to the cry: its click is about 21 dB under it, and its hiss 22 to 33 (BankTest.exe)
        const float Whole = 100;             // health
        const float LastCry = 0.45f;         // seconds of it, until the line is dead. For a scream: Set.LastScream
        static readonly string[] sGrunts = { "gen", "flame", "electric", "cryo", "impact", "explosion", "radiation" };

        static Coop Coop => Coop.Instance;
        static readonly Throat sThroat = new Throat(Environment.TickCount);
        static readonly TakeChooser sChoose = new TakeChooser(Environment.TickCount + 1);
        static readonly Mouth sMine = new Mouth { Own = true };
        static readonly Mouth[] sOthers = Enumerable.Range(0, Session.MaxPlayers).Select(i => new Mouth()).ToArray();
        static readonly HashSet<uint> sTheirs = new HashSet<uint>(sGrunts.SelectMany(g => new[] { "minor", "medium", "major" }, (g, much) => SoundBank.Hash("vo_player_grunt_" + g + "_" + much)));
        static VoiceTakes sTakes; static Task sLoading; static bool sOn, sReady; static string sFolder;
        internal static Action<Exception> Broken = e => { };

        // For tests
        public static int Cried, HeardOf, LinesOpened, LinesCut, Yielded; public static string Last = ""; public static Uttered LastCried; public static double LastLine;   // how long the voice was heard whose line went dead
        public static bool Ready => sOn && sReady;
        public static float Pain => sThroat.Pain;

        // One at a time comes out of it.
        sealed class Mouth
        {
            public bool Own, Goes; public GameObject Source, Wire; public uint Id, Line; public double Began, Until, Ends, CutAt = double.MaxValue; public uint Said; public float Loud; public Uttered What;   // Line: the open line's hiss, which comes from Wire
            public readonly Queue<GameTake> Next = new Queue<GameTake>();   // the cry while its line opens, and the breaths that follow
            public bool Speaks(double now) => Goes && (now < Until || Next.Count > 0);
        }

        // ---- What happens to this player

        // At a new wound, before it costs health. OwnWounds asks this while it can be answered, and has the game's own grunt otherwise.
        static void Wounded(bool limb, HurtCause cause)
        {
            try { Say(sThroat.Wounded(Session.Now, limb)); }
            catch (Exception e) { Broken(e); }
        }

        // Every hurt of this player comes here.
        public static void Take(Hurt hurt) { if (Ready) Say(sThroat.Hurt(Session.Now, hurt.Last == HurtCause.Impact ? hurt.Last : hurt.Cause, hurt.Lost / Whole, hurt.Deadly)); }

        static void Step()
        {
            if (!Harm.Here) { sThroat.Clear(); return; }
            if (GameSession.CurrentGameState != GameSession.GameState.Gameplay && !Dying.Now.Dead) return;   // in the menu nothing goes on
            Say(sThroat.Step(Session.Now, Time.deltaTime, Dying.Now, OwnWounds.Mine.Bleeds > 0, OwnWounds.Mine.Open, !Harm.FreePlay, Set.Pause / 100));
        }

        static void Say(Utterance said)
        {
            if (!said.Any) return;
            var now = Session.Now; var voice = MyVoice();
            if (said.Own)
            {
                if (!Utter.Heard(said.What)) Stop(sMine, 60);
                else if (Set.Own > 0) { sThroat.Lasts(now, Play(sMine, said.What, voice, said.Loud * Set.Own / 100, now)); Cried++; }
            }
            if (said.Radio && Coop.Visit != 0) Coop.SendToOthers(Msg.Cry, new CryNews { Visit = Coop.Visit, What = said.What, Voice = (byte)voice, Loud = (byte)Mathf.RoundToInt(100 * Mathf.Clamp01(said.Loud)) }.ToBytes());
        }

        static int MyVoice()
        {
            var service = PlayerProfileService.Instance; var profile = service == null ? null : service.Profile;
            return profile == null ? 0 : Mathf.Clamp(profile.VoiceIndex, 0, 3);
        }

        // The game's own cries, for what costs health. After a wound that is a short grunt in the middle of the scream.
        public static void Patch(PatchSet patches) { patches.Add(typeof(AudioViewSystem), "OnMasterSFXEvent", before: "BeforeTheirs", declared: true, optional: true); }

        static bool BeforeTheirs(MasterSFXEvent __0)
        {
            if (!Ready || Set.Own <= 0 || !sTheirs.Contains(__0.EventID.ObjectID)) return true;   // with ours turned off nothing of ours is in its way
            try { if (!sThroat.Yields(Session.Now)) { Yielded++; return false; } Stop(sMine, 100); }
            catch (Exception e) { Broken(e); }
            return true;
        }

        // ---- The others

        public static void Receive(int from, CryNews news)
        {
            if (!Ready || from < 0 || from >= sOthers.Length) return;
            var m = sOthers[from]; var now = Session.Now;
            if (news.What == Uttered.Quiet) { Stop(m, 150); Close(m, true); return; }
            // The news that they are dead comes a frame after their figure was put away, as the body lies there now. So then it is enough that they were seen. The same with the scream of somebody who is cut in two.
            var seen = Utter.Heard(news.What) ? Coop.Visible().Contains(from) || ((Coop.Dead.Fallen(from) || Hitting.Dead(from)) && Coop.WasSeen(from)) : Coop.WasSeen(from);
            if (Set.Radio <= 0 || !seen || OurSounds.Away(Coop.BodyOf(from).position) > Set.Reach) { Stop(m, 60); Close(m, false); return; }
            HeardOf++;
            if (Utter.Heard(news.What)) { m.CutAt = double.MaxValue; Play(m, news.What, news.Voice, news.Loud / 100f * Set.Radio / 100, now, Utter.GoesOn(news.What, m.What, now - m.Began, news.Loud / 100f)); return; }
            // Dead. In the middle of a cry, when it was sudden and they weren't crying anyway
            if (news.What == Uttered.Cut && !m.Speaks(now)) { Play(m, Uttered.Struck, news.Voice, Set.Radio / 100, now); m.CutAt = Utter.CutAt(now, true, m.Began, m.Ends, LastCry); }
            else m.CutAt = Utter.CutAt(now, news.What == Uttered.Cut && m.What == Uttered.Scream && m.Speaks(now), m.Began, m.Ends, Set.LastScream);
        }

        static void CutLine(Mouth m)
        {
            m.CutAt = double.MaxValue; LastLine = m.Speaks(Session.Now) ? Session.Now - m.Began : 0; Stop(m, 20); Close(m, false); LinesCut++;
            if (m.Source == null) m.Source = OurSounds.Source("cry");
            LookSound.Loud(m.Source, Mathf.Min(1, Set.Radio / 100));
            AkSoundEngine.PostEvent(SoundBank.Hash(LineDead), m.Source);   // the game's own. Without it the cry just ends
        }

        // ---- Playing

        // It gives back how long it takes. goesOn: somebody who is still burning, with several cries in a row.
        static double Play(Mouth m, Uttered what, int voice, float loud, double now, bool goesOn = false)
        {
            Stop(m, 60); m.Loud = loud; m.What = what; m.Goes = true; var takes = 0.0;
            for (var n = 0; n < (what == Uttered.Choke ? Utter.Breaths : 1); n++)
            {
                var cry = voice + "/" + what + n % 2 + (goesOn ? "on" : "") + (m.Own ? "" : "/" + Array.IndexOf(sOthers, m)); var take = VoiceTakes.Choose(sTakes.Of(voice, what, n, goesOn), m.Said, many => sChoose.Next(cry, many));
                m.Said = take.Id; m.Next.Enqueue(take); takes += take.Seconds;
            }
            m.Began = now + Open(m); m.Until = m.Began; m.Ends = m.Began + takes;
            if (m.Began <= now) Go(m, now);
            return m.Began - now + takes;
        }

        // The click with which somebody's line opens, and its hiss until it closes. It gives back how long the voice waits for it. Without it the cry is heard all the same.
        static double Open(Mouth m)
        {
            if (m.Own || m.Line != 0 || Set.Line <= 0 || Set.Filter.Whole == RadioFilter.Clear) return 0;
            if (m.Wire == null) m.Wire = OurSounds.Source("line of a cry");
            LookSound.Loud(m.Wire, m.Loud * LineLoud * Set.Line / 100);
            m.Line = AkSoundEngine.PostEvent(SoundBank.Hash(LineOpens), m.Wire); if (m.Line == 0) return 0;
            LinesOpened++; return Opens;
        }

        static void Close(Mouth m, bool click)
        {
            if (m.Line == 0) return;
            if (click) AkSoundEngine.PostEvent(SoundBank.Hash(LineCloses), m.Wire);
            AkSoundEngine.StopPlayingID(m.Line, click ? 60 : 20); m.Line = 0;
        }

        static void Go(Mouth m, double now)
        {
            var take = m.Next.Dequeue();
            if (m.Source == null) m.Source = OurSounds.Source(m.Own ? "own cries" : "cry");
            LookSound.Loud(m.Source, m.Loud); var name = VoiceTakes.Event(take, m.Own, Set.Filter.Whole);
            m.Id = AkSoundEngine.PostEvent(SoundBank.Hash(name), m.Source); m.Until = now + take.Seconds;
            if (m.Id == 0) throw new Exception("the game wouldn't play " + name);
            LastCried = m.What; Last = m.What + ", " + take.Seconds.ToString("F1") + " s of " + take.Kind + " of voice " + (take.Voice + 1) + (m.Own ? "" : ", over the radio");
        }

        static void Stop(Mouth m, int fade) { m.Next.Clear(); if (m.Id != 0) AkSoundEngine.StopPlayingID(m.Id, fade); m.Id = 0; m.Goes = false; }

        static void Run(Mouth m, double now)
        {
            if (now >= m.CutAt) CutLine(m);
            else if (m.Goes && now >= m.Until) { if (m.Next.Count > 0) Go(m, now); else { m.Id = 0; m.Goes = false; Close(m, true); } }   // it has ended by itself
        }

        // For the test that lets the owner hear them.
        internal static double TestPlay(Uttered what, int voice, bool own) => Play(own ? sMine : sOthers[0], what, voice, 1, Session.Now);

        // ---- Its beginning and end

        internal static void Begin()
        {
            sOn = true; sThroat.Clear(); sFolder = Path.Combine(Application.streamingAssetsPath, "Audio", "GeneratedSoundBanks", "Windows");
            if (!sReady && sLoading == null) sLoading = Task.Run(Load);
        }

        // Beside the main thread: the game's list has 70,000 lines.
        static void Load()
        {
            Dictionary<uint, GameTake> takes;
            using (var list = new StreamReader(Path.Combine(sFolder, GameTakes.List))) takes = VoiceTakes.Named(list);
            foreach (var one in GameTakes.Banks) using (var file = new FileStream(Path.Combine(sFolder, one), FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) GameTakes.Measure(file, takes);
            var voices = new VoiceTakes(takes.Values); var bank = SoundBank.Make(VoiceTakes.Bank, new KeyValuePair<string, Wave>[0], voices.Voices());
            var held = GCHandle.Alloc(bank, GCHandleType.Pinned);
            try
            {
                var result = AkSoundEngine.LoadBankMemoryCopy(held.AddrOfPinnedObject(), (uint)bank.Length, out _);
                if (result != AKRESULT.AK_Success) throw new Exception("the game's sound engine doesn't take the bank of cries: " + result);
            }
            finally { held.Free(); }
            sTakes = voices;
        }

        internal static void Update()
        {
            if (sLoading != null && sLoading.IsCompleted)
            {
                var done = sLoading; sLoading = null;
                if (done.IsFaulted) throw done.Exception.GetBaseException();
                sReady = true;
            }
            if (!Ready) return;
            if (OwnWounds.Wounded == null) OwnWounds.Wounded = Wounded;
            Step();
            var now = Session.Now; Run(sMine, now); foreach (var one in sOthers) Run(one, now);
        }

        internal static void Left(int player) { if (player >= 0 && player < sOthers.Length) { Stop(sOthers[player], 60); Close(sOthers[player], false); sOthers[player].CutAt = double.MaxValue; } }

        internal static void End()
        {
            sOn = false; OwnWounds.Wounded = null; sThroat.Clear(); Stop(sMine, 60);
            for (var i = 0; i < sOthers.Length; i++) Left(i);
        }
    }

    sealed class CriesFeature : Feature
    {
        readonly Coop mCoop;
        public CriesFeature(Coop coop) { mCoop = coop; Hurts.Listen(FeatureId.Cries, Cries.Take); }

        public override FeatureId Is => FeatureId.Cries;
        public override When Runs => When.InShip;
        public override string WithoutPatches => "A scream can be cut off by a grunt of the game's";
        public override bool GoesUnpatched => true;
        public override void Patch(PatchSet patches) { Cries.Patch(patches.Of(typeof(Cries))); }
        public override void Receive(Inbox on) { on.Receive(Messages.Cry, (frame, news) => { if (mCoop.Knows(frame.From)) Cries.Receive(frame.From, news); }); }
        public override void Begin(int visit) { Cries.Broken = Broke; Cries.Begin(); }
        public override void Late() { Cries.Update(); }   // after it is known how near death is
        public override void Left(int player, bool onPurpose) { Cries.Left(player); }
        public override void End() { Cries.End(); }
    }
}
