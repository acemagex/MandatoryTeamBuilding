// The furnace and the processor take the dead as they take salvage, whole or in pieces: they pull every limb in, and then nothing is left of it. More than half of somebody in the furnace is worth a few
// dollars to the team. docs\design\damage-and-death.md, D15 and D16. What can be worked out without the game is in Core\Body\Machine.cs.
//
// The game leaves bodies out: what pulls and what takes parts looks for the layers and the marks of its salvage. So we take the places, ways and strengths from there and do the same for bodies. The PC that
// moves a piece pulls it, and says when it is gone. That goes through the host like a cut (BodyCut), so it is gone for everybody, once, and in the same order as the cuts. Each PC shows it by itself, and
// only the host books the money (Campaign.Burnt).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BBI.Unity.Game;
using Carbon.Core.Unity;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;

namespace ShipCoop
{
    static class Machines
    {
        const int Parts = 15;            // the game's layer of loose parts: whatever pulls those pulls bodies
        const float Again = 2;           // seconds until a piece that is still here is asked for once more
        const float Looks = 10;          // seconds between two looks for machines in a ship that has none
        const float Reach = 2.5f;        // metres: from any limb of a piece to every other one
        const float Processed = 8.14f;   // $, as the game's report of a processed player has it. A joke, and not paid
        const string Said = "REMAINS OF ";

        static class Flow
        {
            public static readonly Private<ForceVolume, Vector3> Way = new Private<ForceVolume, Vector3>("m_Velocity");
            public static readonly Private<ForceVolume, Space> Seen = new Private<ForceVolume, Space>("m_TransformSpace");
            public static readonly Private<ForceVolume, float> Strength = new Private<ForceVolume, float>("m_Strength");
            public static readonly Private<ForceVolume, LayerMask> Layers = new Private<ForceVolume, LayerMask>("m_AffectedLayers");
        }
        static class Signs
        {
            public static readonly Private<object> Good = new Private<object>(typeof(SalvageAcceptorVolumeBase), "m_OnPositiveEvent");   // a UnityEvent<GameObject>, of a type that the game keeps to itself
            public static readonly Private<object> Bad = new Private<object>(typeof(SalvageAcceptorVolumeBase), "m_OnNegativeEvent");
            public static readonly Private<SalvageNotificationUIController, bool> Salvaged = new Private<SalvageNotificationUIController, bool>("m_IsProcessNotification");   // the other one tells what was destroyed
            public static readonly Private<SalvageNotification, TMPro.TextMeshProUGUI> Value = new Private<SalvageNotification, TMPro.TextMeshProUGUI>("m_ValueLabel");
        }
        static readonly System.Reflection.MethodInfo sPane = AccessTools.Method(typeof(ProcessorVolume), "SetRendererColor"), sLamps = AccessTools.Method(typeof(ProcessorVolume), "SetLightColor"),
            sNeutral = AccessTools.Method(typeof(ProcessorVolume), "SetToNeutralState");

        // A box of the game's in the bay. Those never move, so where it is is worked out once.
        sealed class Room
        {
            readonly BoxCollider mBox; readonly Matrix4x4 mIn; readonly Vector3 mHalf, mMetre;

            public Room(BoxCollider box)
            {
                mBox = box; mIn = box.transform.worldToLocalMatrix; mHalf = box.size * 0.5f; var size = box.transform.lossyScale;
                mMetre = new Vector3(1 / Mathf.Max(0.001f, Mathf.Abs(size.x)), 1 / Mathf.Max(0.001f, Mathf.Abs(size.y)), 1 / Mathf.Max(0.001f, Mathf.Abs(size.z)));
            }

            public bool Here => mBox != null;
            public bool On => mBox != null && mBox.enabled && mBox.gameObject.activeInHierarchy;
            public Vector3 Middle => mBox.bounds.center;

            // aside: how many metres beside it count too.
            public bool Holds(Vector3 at, float aside = 0)
            {
                var off = mIn.MultiplyPoint3x4(at) - mBox.center;
                return Mathf.Abs(off.x) <= mHalf.x + aside * mMetre.x && Mathf.Abs(off.y) <= mHalf.y + aside * mMetre.y && Mathf.Abs(off.z) <= mHalf.z + aside * mMetre.z;
            }
        }

        sealed class Pulls { public Room At; public P3 Way; public float Strength; }
        sealed class Mouth { public Room At; public SalvageAcceptorVolumeBase Is; public CutKind Does; }
        sealed class Inside { public float For, Asked; public int Step; }   // For: seconds as Machine.Counts has them. Asked: when, or 0
        struct Asks { public DeadBody Dead; public BodyCut Cut; }

        static Coop Coop => Coop.Instance;
        static readonly List<Pulls> sPulls = new List<Pulls>();
        static readonly List<Mouth> sMouths = new List<Mouth>();
        static readonly Dictionary<LimpBody, Inside> sIn = new Dictionary<LimpBody, Inside>();
        static readonly List<Asks> sAsks = new List<Asks>();
        static readonly Fuse sFuse = new Fuse(FeatureId.Harm);
        static float sNext; static int sStep; static bool sFlows, sSigns;

        public static int Took, Whole;   // for tests: pieces that a machine has had, and bodies that were more than half in there
        public static string LastNotice = "";

        public static void Patch(PatchSet patches)
        {
            sFlows = patches.Has(typeof(Flow)); sSigns = patches.Has(typeof(Signs));
            if (sSigns) patches.Add(typeof(SalvageNotification), "SetData", after: "AfterNotice", takes: new[] { typeof(SalvageUIData) }, optional: true);
        }

        public static void Begin() { LetGo(); Coop.Dead.Went += Went; }
        public static void LetGo() { if (Coop != null && Coop.Dead != null) Coop.Dead.Went -= Went; sPulls.Clear(); sMouths.Clear(); sIn.Clear(); sNext = 0; }

        // ---- Into the machine. In every physics step

        public static void Step()
        {
            var bodies = Coop.Dead; if (sFuse.Blown || bodies == null || bodies.All.Count == 0 || !Harm.Here || !Found()) return;
            var start = Timing.Start();
            try
            {
                sAsks.Clear(); sStep++;
                foreach (var dead in bodies.All) foreach (var piece in dead.Pieces)
                {
                    if (piece.Figure.Gone || (bodies.Moves != null && !bodies.Moves(piece))) continue;
                    foreach (var pulls in sPulls) if (pulls.At.On) Pull(piece, pulls);
                    foreach (var mouth in sMouths) if (mouth.At.On && Eaten(piece, mouth)) sAsks.Add(new Asks { Dead = dead, Cut = Gone(piece, mouth.Does) });
                }
                foreach (var ask in sAsks) if (ask.Cut != null) bodies.Ask(ask.Dead, ask.Cut);   // only now, so that nothing changes the lists while they are walked
                if (sIn.Count > 0 && sStep % 50 == 0) foreach (var old in sIn.Where(i => sStep - i.Value.Step > 50).Select(i => i.Key).ToArray()) sIn.Remove(old);
            }
            catch (Exception e) { if (sFuse.Blow()) Coop.Log.LogWarning("Harm: the furnace and the processor leave bodies alone, until the next ship: " + e); }
            Timing.Stop("mod: bodies at the machines", start);
        }

        static bool Found()
        {
            if (sMouths.Count > 0 && sMouths[0].At.Here) return true;
            if (Time.realtimeSinceStartup < sNext) return false;
            sNext = Time.realtimeSinceStartup + Looks; sPulls.Clear(); sMouths.Clear(); sIn.Clear();
            foreach (var one in UnityEngine.Object.FindObjectsOfType<SalvageAcceptorVolumeBase>())
            {
                var box = one.GetComponent<BoxCollider>(); if (box == null || !(one is FurnaceVolume || one is ProcessorVolume)) continue;
                sMouths.Add(new Mouth { At = new Room(box), Is = one, Does = one is FurnaceVolume ? CutKind.Furnace : CutKind.Processor });
            }
            if (sFlows) foreach (var one in UnityEngine.Object.FindObjectsOfType<ForceVolume>())
            {
                var box = one.GetComponent<BoxCollider>(); if (box == null || (Flow.Layers.Of(one).value >> Parts & 1) == 0) continue;
                var way = Flow.Way.Of(one); if (Flow.Seen.Of(one) == Space.Self) way = one.transform.TransformVector(way);
                sPulls.Add(new Pulls { At = new Room(box), Way = BodyMeshes.P(way), Strength = Flow.Strength.Of(one) });
            }
            Coop.Log.LogInfo("Machines: " + sMouths.Count + " that take bodies, and " + sPulls.Count + " places that pull them");
            return sMouths.Count > 0;
        }

        // For tests: the middle of a machine's mouth, and which way one is pulled in front of it.
        public static bool Front(CutKind by, out Vector3 at, out Vector3 way)
        {
            at = way = Vector3.zero; if (!Found()) return false;
            foreach (var mouth in sMouths) if (mouth.Does == by && mouth.At.On)
            {
                var middle = mouth.At.Middle; var pulls = sPulls.Where(p => p.At.On).OrderBy(p => Vector3.Distance(p.At.Middle, middle)).FirstOrDefault(); if (pulls == null) continue;
                at = middle; way = BodyMeshes.V(pulls.Way).normalized; return true;
            }
            return false;
        }

        static void Pull(LimpBody piece, Pulls pulls)
        {
            var more = Dials.Deaths.Drawn / 100; if (more <= 0) return; var near = false;
            for (var i = 0; i < Limbs.Count; i++)
            {
                var limb = piece.Limb(i); if (limb == null) continue; var at = limb.worldCenterOfMass;
                if (!near) { if (!pulls.At.Holds(at, Reach)) return; near = true; }
                if (!pulls.At.Holds(at)) continue;
                var much = Machine.Pull(pulls.Way * more, pulls.Strength * more, BodyMeshes.P(limb.velocity)); if (much.Length <= 0) continue;
                if (piece.Calming.Rests) piece.Stir();   // it lay still before it came in here, or a dial was turned
                limb.AddForce(BodyMeshes.V(much), ForceMode.Acceleration);
            }
        }

        // Whether this piece has been in there for long enough. Any limb in it counts: a part of the ship goes with its first corner.
        static bool Eaten(LimpBody piece, Mouth mouth)
        {
            var inside = false; var near = false; var fast = 0f;
            for (var i = 0; i < Limbs.Count; i++)
            {
                var limb = piece.Limb(i); if (limb == null) continue; var at = limb.worldCenterOfMass;
                if (!near) { if (!mouth.At.Holds(at, Reach)) return false; near = true; }
                if (mouth.At.Holds(at)) { inside = true; fast = Mathf.Max(fast, limb.velocity.magnitude); }
            }
            if (!inside) return false;
            if (!sIn.TryGetValue(piece, out var it) || sStep - it.Step > 1) sIn[piece] = it = new Inside();   // it was outside meanwhile
            it.Step = sStep; it.For += Machine.Counts(Time.fixedDeltaTime, fast); var now = Time.realtimeSinceStartup;
            if (it.For < (mouth.Does == CutKind.Furnace ? Dials.Deaths.Furnace : Dials.Deaths.Processor) || (it.Asked > 0 && now - it.Asked < Again)) return false;
            it.Asked = now; return true;
        }

        // The order for a whole piece to go, or to thaw (BodyFates.cs), with a place that surely is on it: in its heaviest limb.
        internal static BodyCut Gone(LimpBody piece, CutKind by)
        {
            var limb = -1; for (var i = 0; i < Limbs.Count; i++) if (piece.Plan.Bone[i] >= 0 && (limb < 0 || piece.Plan.Mass[i] > piece.Plan.Mass[limb])) limb = i; if (limb < 0) return null;
            var bone = piece.Plan.Bone[limb]; return new BodyCut { Is = by, Bone = (byte)bone, At = piece.Figure.Look.Is.Within(bone, piece.Plan.Middle[limb]), Way = P3.Up };
        }

        // ---- What one sees and hears of it, and what it is worth

        static void Went(DeadBody dead, LimpBody piece, CutKind by)
        {
            Took++; var share = piece.Mass / Machine.Whole; var whole = dead.Remains.Takes(by, share); if (whole) Whole++;
            Coop.Log.LogInfo("Machines: the " + (by == CutKind.Furnace ? "furnace" : "processor") + " has " + (share * 100).ToString("F0") + "% of player " + dead.Player + ", " + (dead.Remains.Gone(by) * 100).ToString("F0") + "% by now");
            Shows(piece, by, whole); if (!whole || Harm.FreePlay) return;
            var worth = by == CutKind.Furnace ? Dials.Deaths.Scrap.Now : Processed; if (by == CutKind.Furnace) Campaign.Burnt(worth);
            Notice(Said + (dead.Player == Coop.MyNumber ? Coop.MyName : Coop.NameOf(dead.Player)).ToUpperInvariant() + (by == CutKind.Processor ? ": PROCESSED" : ""), worth, piece.Mass);
        }

        // As for a part: the machine's own sound, good or bad, and the processor's own light. And the fire of whatever goes up in the furnace, at every limb.
        static void Shows(LimpBody piece, CutKind by, bool good)
        {
            Mouth its = null; var least = float.MaxValue; var at = piece.Middle();
            if (Found()) foreach (var one in sMouths) { var far = one.Does == by && one.At.Here ? Vector3.Distance(one.At.Middle, at) : float.MaxValue; if (far < least) { least = far; its = one; } }   // there are two of each, one on either side
            if (its != null && sSigns) ((good ? Signs.Good : Signs.Bad).Of(its.Is) as UnityEvent<GameObject>)?.Invoke(its.Is.gameObject);
            if (its != null && by == CutKind.Processor && sPane != null && sLamps != null && sNeutral != null)
            {
                var color = new[] { Enum.Parse(sPane.GetParameters()[0].ParameterType, good ? "Positive" : "Negative") };
                sPane.Invoke(its.Is, color); sLamps.Invoke(its.Is, color); its.Is.StartCoroutine((System.Collections.IEnumerator)sNeutral.Invoke(its.Is, null));
            }
            if (GameSession.SpawnPoolManager == null || !Main.Instance.MainSettings.VaporizationSettings.TryGetVaporizationDefinition(BBI.Unity.VaporizationType.Furnace, out var look) || look.VaporizationFX == null) return;
            for (var i = 0; i < Limbs.Count; i++) { var limb = piece.Limb(i); if (limb != null) GameSession.SpawnPoolManager.SpawnObject<FXElement>(look.VaporizationFX, limb.worldCenterOfMass, limb.rotation, null, null); }
        }

        // The game's own notice for something salvaged, with its sound.
        static void Notice(string name, float worth, float mass)
        {
            LastNotice = name + " $" + Worth(worth);
            var shows = !sSigns ? null : Resources.FindObjectsOfTypeAll<SalvageNotificationUIController>().FirstOrDefault(n => n.gameObject.scene.IsValid() && n.isActiveAndEnabled && Signs.Salvaged.Of(n));
            if (shows != null) shows.AddToQueue(new SalvageUIData(name, worth, mass)); else Coop.Tell(LastNotice, 8);
        }

        static string Worth(float worth) => worth.ToString("0.##", CultureInfo.InvariantCulture);

        // It shows whole dollars only.
        static void AfterNotice(SalvageNotification __instance, SalvageUIData __0)
        {
            if (__0.ObjectName == null || !__0.ObjectName.StartsWith(Said, StringComparison.Ordinal)) return;
            var label = Signs.Value.Of(__instance); if (label != null) label.text = Worth(__0.Value);
        }
    }
}
