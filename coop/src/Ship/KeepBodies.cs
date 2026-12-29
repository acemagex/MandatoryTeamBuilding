// The dead of this player's own half-finished ship are kept with its save: in a file of ours beside the game's Saves folder (Core\Body\KeptBody.cs says what is in it), so the save itself stays exactly as the
// game writes it. Only on the PC whose ship it is: a guest never saves the host's. Free Play has no such save.
// Nothing here may keep a ship from being saved or loaded, so everything called from outside catches its own errors, and the files are only touched beside the game, on another thread. The game opens a ship's
// file for itself alone to write it, and doesn't save the ship when somebody else has it open, even to read it. So before each save it is waited for that nothing here has.
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading.Tasks;
using BBI.Unity.Game;

namespace ShipCoop
{
    static class KeepBodies
    {
        const int Longest = 2000;                              // ms. Reading a ship's file takes a few

        static Coop Coop => Coop.Instance;
        static ShipPreview sShip;                              // the one that Coop.Dead has the bodies of. Null while it has none of any save
        static Task sLast = Task.FromResult(true);             // one after the other: a ship can be loaded again right after it was saved
        static Task<bool> sSaving, sWas;                       // the game's last save, and that of the ship which is about to be saved now
        static Task<KeptBody[]> sLie;                          // for that one: who goes along with it
        static readonly ConcurrentQueue<string> sSaid = new ConcurrentQueue<string>();   // on the other thread

        static string Name => Path.Combine(Keeping.Folder, KeptBodies.FileName);

        public static void Patch(PatchSet patches) { patches.Add(typeof(PlayerProfileSaveLoadManager), "TrySavePlayerProfileShip", before: "BeforeShipSaved", after: "AfterShipSaved"); }

        static bool Own(PlayerProfile profile, ShipPreview ship) => profile != null && ship != null && profile.PlayerProfileType != PlayerProfileType.FreeMode && Coop != null && Coop.Dead != null && !Campaign.IsTheirs(ship);

        // The last moment at which the ship's file from before is there. A ship of their own that isn't shared, as while they are connected to somebody else, has its dead only in the file: those go along too.
        static void BeforeShipSaved(PlayerProfile __0, ShipPreview __1)
        {
            sLie = null; sWas = null;
            try
            {
                if (!Own(__0, __1)) return;
                sWas = __1.currentWriteTask; if (sSaving != null && !sSaving.IsCompleted) { Coop.Log.LogWarning("Bodies: the game is still writing the ship from before"); return; }   // that needs the next frame, so waiting for it here would stop both
                var free = sLast.Wait(Longest);
                if (ReferenceEquals(__1, sShip)) sLie = Task.FromResult(Coop.Dead.ForTheSave()); else { sLie = InFile(__0, __1); free = sLie == null || sLie.Wait(Longest); }
                if (!free) Coop.Log.LogWarning("Bodies: this ship's file from before still isn't read after " + Longest + " ms. If the game can't save the ship now, that is why. And whoever lay in it from before may be gone from the save");
            }
            catch (Exception e) { Coop.Log.LogWarning("Bodies: those that lie in this ship aren't kept with its save: " + e); }
        }

        // Runs also when the game wasn't let (Campaign.BeforeShipSave). Then nothing was written by this call, and what is in the file goes on with the ship's file from before.
        static void AfterShipSaved(PlayerProfile __0, ShipPreview __1)
        {
            var lie = sLie; sLie = null;
            try
            {
                if (!Own(__0, __1)) return; var saving = __1.currentWriteTask; if (saving == null || saving == sWas) return;
                sSaving = saving; string file = Name, career = KeptPay.Clean(__0.ProfileName), ship = __0.ShipInProgressFileName();
                Next(() =>
                {
                    Task.WhenAny(saving).Wait(); if (saving.Status != TaskStatus.RanToCompletion || !saving.Result) return false;   // the file from before is still there, or it is put back, and its bodies with it
                    var bodies = lie == null ? new KeptBody[0] : lie.Result; if (!KeptBodies.Keep(file, career, () => KeptBodies.PrintOf(ship), bodies, sSaid.Enqueue)) return false;
                    if (bodies.Length > 0) sSaid.Enqueue(bodies.Length + " are kept with this ship's save"); return true;
                }, false);
            }
            catch (Exception e) { Coop.Log.LogWarning("Bodies: they aren't kept with this ship's save: " + e); }
        }

        // A ship has been loaded. The dead that lie in it from before, soon. Null when it is a new one, or somebody else's.
        public static Task<KeptBody[]> OfThisShip()
        {
            sShip = null;
            try
            {
                var here = ModuleService.Instance == null ? null : ModuleService.Instance.CurrentShipPreview; var profile = Keeping.Profile; if (here == null || profile == null || Campaign.IsTheirs(here)) return null;
                sShip = here; return InFile(profile, here);
            }
            catch (Exception e) { Coop.Log.LogWarning("Bodies: those of this ship's save aren't here: " + e); return null; }
        }

        // Nobody knows any more who lies in that ship. From here on only the file does.
        public static void Leave() { sShip = null; }

        // Those that were kept with the file that this ship was loaded from. That one has to be read once more for it, but only when there is anybody. Null for a new ship.
        static Task<KeptBody[]> InFile(PlayerProfile profile, ShipPreview of)
        {
            var from = of.LoadedSpawnSaveData; if (!from.IsValid() || !File.Exists(from.SourceFileName)) return null;
            string file = Name, career = KeptPay.Clean(profile.ProfileName), ship = from.SourceFileName;
            return Next(() => KeptBodies.Of(file, career, () => KeptBodies.PrintOf(ship), sSaid.Enqueue), new KeptBody[0]);
        }

        // It never fails: whoever waits for it goes on, and the log says what was wrong.
        static Task<T> Next<T>(Func<T> act, T otherwise)
        {
            var before = sLast;
            var next = Task.Run(() =>
            {
                before.Wait();
                try { return act(); }
                catch (Exception e) { sSaid.Enqueue("something is wrong with \"" + KeptBodies.FileName + "\", and what lies in the ship goes on without it: " + e.GetBaseException()); return otherwise; }
            });
            sLast = next; return next;
        }

        // In every frame.
        public static void Update() { while (sSaid.TryDequeue(out var said)) Coop.Log.LogInfo("Bodies: " + said); }
    }
}
