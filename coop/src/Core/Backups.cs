// Copies the game's saves to a folder beside them whenever the game starts, so a bad session can't cost anyone their progress.
// Only ever reads the saves themselves.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace ShipCoop
{
    public static class Backups
    {
        public const string Folder = "Ship Co-op save copies";   // beside the game's own for the saves
        public const int Keep = 15;
        const string Half = ".unfinished";

        // Makes a copy unless nothing changed since the newest one. Returns its folder, or null if there was nothing new.
        public static string Make(string saves, string backups, DateTime now)
        {
            if (!Directory.Exists(saves)) return null;
            var files = Files(saves);
            if (files.Count == 0) return null;
            Directory.CreateDirectory(backups);
            foreach (var half in Directory.GetDirectories(backups, "*" + Half)) Directory.Delete(half, true);
            var old = Finished(backups);
            if (old.Length > 0 && Same(files, Files(old[old.Length - 1]))) return null;
            var name = Path.Combine(backups, now.ToString("yyyy-MM-dd HH.mm.ss"));
            if (Directory.Exists(name)) return null;
            foreach (var file in files)
            {
                var to = Path.Combine(name + Half, file.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.WriteAllBytes(to, file.Value);
            }
            Directory.Move(name + Half, name);   // only a complete copy gets its real name
            old = Finished(backups);
            for (var i = 0; i < old.Length - Keep; i++) Directory.Delete(old[i], true);
            return name;
        }

        // One file that is about to be written over. It is copied into a folder of its own, which is never cleaned up. When that can't be
        // done, the file itself moves to beside the folder of copies. That needs no room, but makes none either: on a full disk, writing
        // the new file fails as well. So look at how that ended, and call Back if it failed.
        // Returns where it is now. Throws when neither works, and then the file is still in its place.
        // moves: told before the file itself is moved. If the PC goes down right after, the log says where it went.
        public static string Put(string file, string backups, string what, DateTime now, Action<string> moves = null)
        {
            try { return Copy(file, backups, what, now); }
            catch (Exception e)
            {
                var to = Path.Combine(Path.GetDirectoryName(backups), what + " " + now.ToString("yyyy-MM-dd HH.mm.ss") + " " + Path.GetFileName(file));
                if (moves != null) moves("Couldn't copy \"" + Path.GetFileName(file) + "\" (" + e.Message + "), so the file itself goes to \"" + Path.GetFileName(to) + "\"");
                try { File.Move(file, to); }
                catch (Exception also) { throw new IOException("Couldn't copy " + Path.GetFileName(file) + " (" + e.Message + ") or move it (" + also.Message + ")", e); }
                return to;
            }
        }

        // Puts back what Put has kept, over whatever a failed save left there. It moves, as that needs no room. When this throws, it is still kept.
        public static void Back(string kept, string file)
        {
            var folder = Directory.Exists(kept);
            var from = Inside(kept, file);
            if (!File.Exists(from)) throw new FileNotFoundException("The file that was kept is gone", from);
            if (Same(from, file))   // it never left its place, as the game couldn't even open the file. Whoever has it open may keep it from being moved, too
            {
                try { Patiently(() => File.Delete(from)); if (folder) Directory.Delete(kept); } catch (Exception) { }   // one copy too many does no harm
                return;
            }
            Patiently(() => { File.Delete(file); File.Move(from, file); });
            if (folder) try { Directory.Delete(kept); } catch (Exception) { }   // empty now
        }

        // Whether what Put has kept is still there.
        public static bool Has(string kept, string file) { return File.Exists(Inside(kept, file)); }

        static string Inside(string kept, string file) { return Directory.Exists(kept) ? Path.Combine(kept, Path.GetFileName(file)) : kept; }

        static bool Same(string one, string other)
        {
            try { return File.Exists(other) && File.ReadAllBytes(one).SequenceEqual(File.ReadAllBytes(other)); }
            catch (Exception) { return false; }   // nobody can say while another program holds one of them
        }

        static string Copy(string file, string backups, string what, DateTime now)
        {
            var bytes = File.ReadAllBytes(file);
            Directory.CreateDirectory(backups);
            var name = Path.Combine(backups, what + " " + now.ToString("yyyy-MM-dd HH.mm.ss"));
            for (var i = 2; Directory.Exists(name); i++) name = Path.Combine(backups, what + " " + now.ToString("yyyy-MM-dd HH.mm.ss") + " " + i);
            try
            {
                Directory.CreateDirectory(name + Half);
                var to = Path.Combine(name + Half, Path.GetFileName(file));
                using (var stream = File.Create(to)) { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }   // onto the disk itself, before the other one is written over
                if (!File.ReadAllBytes(to).SequenceEqual(bytes)) throw new IOException("The copy of " + Path.GetFileName(file) + " isn't the same");
                Patiently(() => Directory.Move(name + Half, name));
            }
            catch (Exception)
            {
                try { Directory.Delete(name + Half, true); } catch (Exception) { }   // it may be the last room on the disk. Otherwise Make does it
                throw;
            }
            return name;
        }

        // A virus scanner may be looking at the new file just then. That can't be moved or deleted, nor can the folder it is in.
        static void Patiently(Action move)
        {
            for (var left = 5; ; left--)
            {
                try { move(); return; }
                catch (Exception) { if (left == 0) throw; }
                Thread.Sleep(100);
            }
        }

        // Oldest first. Anything else someone keeps there is left alone.
        static string[] Finished(string backups)
        {
            DateTime when;
            return Directory.GetDirectories(backups).Where(d => DateTime.TryParseExact(Path.GetFileName(d), "yyyy-MM-dd HH.mm.ss", null, System.Globalization.DateTimeStyles.None, out when)).OrderBy(d => Path.GetFileName(d), StringComparer.Ordinal).ToArray();
        }

        static Dictionary<string, byte[]> Files(string folder)
        {
            return Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".vdf") && !f.EndsWith(".tmp")).ToDictionary(f => f.Substring(folder.Length).TrimStart('\\', '/'), f => File.ReadAllBytes(f));
        }

        static bool Same(Dictionary<string, byte[]> a, Dictionary<string, byte[]> b)
        {
            byte[] other;
            return a.Count == b.Count && a.All(f => b.TryGetValue(f.Key, out other) && f.Value.SequenceEqual(other));
        }
    }

    // The game keeps one ship for each career, in one file, and writes whatever is in the bay over it after each shift. It asks first
    // when someone claims a new one, but only about the ship in the bay. With a host's in there, nobody asks about the one in the file.
    // So once this player has followed a host, a ship goes over that file only if the file holds this very ship, or once it is copied.
    // Every state that this can be in, and what leads from one to the next: docs\design\own-ship.md. Change that table first.
    public sealed class OwnShip
    {
        object mSaved;                   // the ship that was written to the file last, or should have been. The game keeps the same object from shift to shift
        string mFile, mKept;             // until it is settled that it took the place of another one: the file, and where that other one is kept
        public bool Writing { get { return mKept != null; } }   // for tests
        public bool Followed { get; private set; }

        public Action<string> Moves;     // see Backups.Put
        public void Follow() { Followed = true; }

        // Before that, the game's own question is enough.
        public void Saved(object ship) { mSaved = ship; }

        // The game is about to write this ship over the file. from: the file it was loaded from, or null. Returns where the one before it
        // is kept, or null when there was nothing to lose. If it is kept, Ended has to be told how the writing went. When this throws, the file
        // has to stay as it is, and the next time it is tried again.
        public string Replace(object ship, string file, string from, string backups, DateTime now)
        {
            if (mKept != null)
            {
                // The one from before couldn't go back. In its place is what a failed save left, or that same one: nothing to keep, whichever
                // ship comes now. A ship that was loaded from there is another matter, and so are another career and a kept one that someone took.
                if (Same(file, mFile) && Backups.Has(mKept, mFile) && (ReferenceEquals(ship, mSaved) || !Same(file, from))) { mSaved = ship; return mKept; }
                mFile = mKept = null;
                mSaved = null;
            }
            string copy = null;
            if (Followed && !ReferenceEquals(ship, mSaved) && File.Exists(file) && !Same(file, from)) copy = Backups.Put(file, backups, "Own ship", now, Moves);
            if (copy != null) { mFile = file; mKept = copy; }
            mSaved = ship;
            return copy;
        }

        // The game is done with writing. If that failed, the ship from before goes back to its place, and the next save tries it all again.
        // Throws when it can't go back. It stays where it is kept then, and nothing is settled: the end of the next save decides about it.
        public void Ended(bool saved)
        {
            if (mKept == null) return;
            if (!saved) { Backups.Back(mKept, mFile); mSaved = null; }
            mFile = mKept = null;
        }

        static bool Same(string file, string from) { return !string.IsNullOrEmpty(from) && string.Equals(Path.GetFullPath(file), Path.GetFullPath(from), StringComparison.OrdinalIgnoreCase); }
    }
}