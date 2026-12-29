// Copies of the saves.
using System;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("backups")]
        static void BackupTests()
        {
            Test("saves are copied when they changed, and only then", BackupMake);
            Test("only the newest save copies are kept, and nothing else is deleted", BackupOld);
            Test("a file is copied whole before it is written over, or moved away", BackupPut);
            Test("a player's own ship is copied before another one takes its place", BackupShip);
            Test("a player's own ship goes back when the save of the other one fails", BackupFailed);
            Test("a player's own ship that couldn't go back is settled by the next save", BackupStuck);
        }

        static string BackupFolder()
        {
            var top = Path.Combine(Path.GetTempPath(), "shipcoop-backups-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(top, "Saves\\Profiles"));
            File.WriteAllText(Path.Combine(top, "Saves\\Profiles\\a.lpw"), "one");
            return top;
        }

        static void BackupMake()
        {
            var top = BackupFolder();
            try
            {
                string saves = Path.Combine(top, "Saves"), to = Path.Combine(top, "Copies");
                var day = new DateTime(2026, 1, 1);
                Check(Backups.Make(Path.Combine(top, "none"), to, day) == null, "copied saves that aren't there");
                var first = Backups.Make(saves, to, day);
                Check(first != null && File.ReadAllText(Path.Combine(first, "Profiles\\a.lpw")) == "one", "first copy is wrong");
                Check(Backups.Make(saves, to, day.AddHours(1)) == null, "copied again without a change");
                File.WriteAllText(Path.Combine(saves, "Profiles\\a.lpw"), "two");
                Directory.CreateDirectory(Path.Combine(to, "x.unfinished"));
                var second = Backups.Make(saves, to, day.AddHours(2));
                Check(second != null && File.ReadAllText(Path.Combine(second, "Profiles\\a.lpw")) == "two", "second copy is wrong");
                Check(File.ReadAllText(Path.Combine(first, "Profiles\\a.lpw")) == "one", "the first copy changed");
                Check(Directory.GetDirectories(to).Length == 2, "an unfinished copy was left");
                Check(File.ReadAllText(Path.Combine(saves, "Profiles\\a.lpw")) == "two", "the save itself changed");
            }
            finally { Directory.Delete(top, true); }
        }

        static void BackupPut()
        {
            var top = BackupFolder();
            try
            {
                string file = Path.Combine(top, "Saves\\Profiles\\a.ship"), to = Path.Combine(top, "Copies");
                var bytes = Enumerable.Range(0, 200000).Select(i => (byte)(i * 7)).ToArray();
                File.WriteAllBytes(file, bytes);
                var day = new DateTime(2026, 1, 1);
                var first = Backups.Put(file, to, "Own ship", day);
                Check(Path.GetFileName(first) == "Own ship 2026-01-01 00.00.00" && File.ReadAllBytes(Path.Combine(first, "a.ship")).SequenceEqual(bytes), "first copy");
                File.WriteAllText(file, "another");
                var second = Backups.Put(file, to, "Own ship", day);   // in the same second
                Check(second != first && File.ReadAllText(Path.Combine(second, "a.ship")) == "another" && File.ReadAllBytes(Path.Combine(first, "a.ship")).SequenceEqual(bytes), "second copy");
                Check(File.ReadAllText(file) == "another", "the file itself changed");

                // The copy can't be made: something holds the new file. The old one moves away instead.
                var later = day.AddHours(1);
                var half = Path.Combine(to, "Own ship 2026-01-01 01.00.00.unfinished");
                Directory.CreateDirectory(half);
                string moved;
                using (File.Open(Path.Combine(half, "a.ship"), FileMode.Create, FileAccess.ReadWrite, FileShare.None)) moved = Backups.Put(file, to, "Own ship", later);
                Check(moved == Path.Combine(top, "Own ship 2026-01-01 01.00.00 a.ship") && File.ReadAllText(moved) == "another" && !File.Exists(file), "not moved: " + moved);
                File.WriteAllText(file, "next");
                File.WriteAllText(Path.Combine(top, "Blocked"), "a file where the folder should be");
                Check(Refuses(() => Backups.Put(file, Path.Combine(top, "Blocked"), "Own ship", later)) && File.ReadAllText(file) == "next" && File.ReadAllText(moved) == "another", "moved over the one that was kept before");

                for (var i = 0; i < Backups.Keep + 3; i++) { File.WriteAllText(Path.Combine(top, "Saves\\Profiles\\a.lpw"), "v" + i); Backups.Make(Path.Combine(top, "Saves"), to, day.AddDays(i)); }
                Check(Directory.Exists(first) && Directory.Exists(second), "cleaned up with the copies of all saves");
                Check(Directory.GetDirectories(to, "*.unfinished").Length == 0, "an unfinished copy was left");
            }
            finally { Directory.Delete(top, true); }
        }

        static bool Refuses(Action act) { try { act(); return false; } catch (IOException) { return true; } catch (UnauthorizedAccessException) { return true; } }

        // Asked before each save of a ship that isn't a host's. The game's save goes ahead unless this throws.
        static void BackupShip()
        {
            var top = BackupFolder();
            try
            {
                string file = Path.Combine(top, "Saves\\Profiles\\a.ship"), to = Path.Combine(top, "Copies"), blocked = Path.Combine(top, "Blocked");
                File.WriteAllText(blocked, "a file where the folder should be");
                var day = new DateTime(2026, 1, 1);
                object first = new object(), claimed = new object(), loaded = new object(), last = new object();
                var own = new OwnShip();
                Func<int> copies = () => Directory.Exists(to) ? Directory.GetDirectories(to).Length : 0;
                Func<object, string, string, string> save = (ship, from, name) => { var copy = own.Replace(ship, file, from, to, day); File.WriteAllText(file, name); own.Ended(true); return copy; };   // as the mod does: it always says how the save ended

                Check(save(first, null, "first") == null && save(claimed, null, "mine") == null && copies() == 0, "copied for someone who never followed a host");
                own.Follow();
                // The game may still save the ship that is in this player's bay before the host's comes. That is no reason to forget about it.
                Check(save(claimed, null, "mine") == null && copies() == 0, "copied the ship that is in the file already");

                var other = new object();   // the host is gone, and this player claims another ship
                using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    Check(Refuses(() => own.Replace(other, file, null, to, day)), "went ahead though the ship could be neither copied nor moved");
                    Check(Refuses(() => own.Replace(other, file, null, to, day)), "went ahead the second time");
                }
                Check(File.ReadAllText(file) == "mine" && copies() == 0, "the ship changed, or half a copy was left");
                var kept = save(other, Path.Combine(top, "host.ship"), "other");
                Check(kept != null && File.ReadAllText(Path.Combine(kept, "a.ship")) == "mine", "no copy once it works again");
                Check(save(other, null, "other, later") == null && copies() == 1, "copied again after the next shift on the same ship");

                // Back to the main menu, and on with the own ship: the game loads it from that file.
                Check(save(loaded, file.ToUpperInvariant(), "loaded, later") == null && copies() == 1, "copied the ship that goes on");
                kept = save(last, null, "last");
                Check(kept != null && File.ReadAllText(Path.Combine(kept, "a.ship")) == "loaded, later" && copies() == 2, "the second ship left behind isn't kept");
                File.Delete(file);
                var newest = new object();
                Check(save(newest, "", "new") == null && copies() == 2, "nothing was there to copy");

                // No copy can be made at all. The ship they have now still gets saved, and the old one is beside the folder.
                var said = "";
                own.Moves = text => said += text + (File.Exists(file) ? "" : ", too late");
                kept = own.Replace(new object(), file, null, blocked, day);
                Check(kept != null && File.ReadAllText(kept) == "new" && !File.Exists(file), "not kept: " + kept);
                Check(said.EndsWith("goes to \"" + Path.GetFileName(kept) + "\""), "not said before it moved: " + said);
            }
            finally { Directory.Delete(top, true); }
        }

        // The old ship has made way, and then the game's own save of the new one fails, as on a full disk.
        static void BackupFailed()
        {
            var top = BackupFolder();
            try
            {
                string file = Path.Combine(top, "Saves\\Profiles\\a.ship"), to = Path.Combine(top, "Copies"), blocked = Path.Combine(top, "Blocked");
                File.WriteAllText(blocked, "a file where the folder should be");
                File.WriteAllText(file, "mine");
                var day = new DateTime(2026, 1, 1);
                var ship = new object();
                var own = new OwnShip();
                own.Follow();

                // With a copy, and with the file itself moved away. The game leaves half a file, or none.
                foreach (var folder in new[] { to, blocked })
                    foreach (var half in new[] { true, false })
                    {
                        var kept = own.Replace(ship, file, null, folder, day);
                        Check(kept != null && own.Writing && File.Exists(file) == (folder == to), "the next save doesn't try it again");
                        if (half) File.WriteAllText(file, "hal"); else File.Delete(file);
                        own.Ended(false);
                        Check(File.ReadAllText(file) == "mine" && !own.Writing, "the old ship isn't back");
                        Check(!File.Exists(kept) && !Directory.Exists(kept), "something was left: " + kept);
                    }

                // The game couldn't even open the file, as another program reads it. So the old ship never left, and nothing has to move.
                var spare = own.Replace(ship, file, null, to, day);
                using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read)) own.Ended(false);
                Check(File.ReadAllText(file) == "mine" && !own.Writing && !Directory.Exists(spare), "the old ship was moved though it had never left");
                Check(own.Replace(ship, file, null, to, day) != null && own.Writing, "the next save doesn't try it again");
                File.WriteAllText(file, "a ship");
                own.Ended(true);

                // Saved: the old one stays where it is kept. A later save of the same ship that fails changes nothing about it.
                var next = own.Replace(new object(), file, null, to, day);
                File.WriteAllText(file, "new");
                own.Ended(true);
                Check(File.ReadAllText(file) == "new" && Directory.Exists(next) && !own.Writing, "a save that went well was undone");
                own.Ended(false);
                Check(File.ReadAllText(file) == "new" && Directory.Exists(next), "went back though nothing had made way");
            }
            finally { Directory.Delete(top, true); }
        }

        // The save of another ship failed, and the old one couldn't go back, as something held what that save had left. What the player hears
        // after the next save goes by what these methods say, so each way on has to be right. The table is in docs\design\own-ship.md, state 3.
        static void BackupStuck()
        {
            var top = BackupFolder();
            try
            {
                string file = Path.Combine(top, "Saves\\Profiles\\a.ship"), others = Path.Combine(top, "Saves\\Profiles\\b.ship"), to = Path.Combine(top, "Copies"), blocked = Path.Combine(top, "Blocked");
                File.WriteAllText(blocked, "a file where the folder should be");
                var day = new DateTime(2026, 1, 1);
                var ship = new object();
                Func<string, string> holds = kept => File.ReadAllText(Directory.Exists(kept) ? Path.Combine(kept, "a.ship") : kept);
                Func<int> copies = () => Directory.Exists(to) ? Directory.GetDirectories(to).Length : 0;
                string old = null;
                Func<string, string, OwnShip> stuck = (folder, left) =>
                {
                    day = day.AddDays(1);
                    File.WriteAllText(file, "mine");
                    var one = new OwnShip();
                    one.Follow();
                    old = one.Replace(ship, file, null, folder, day);
                    File.WriteAllText(file, left);
                    using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) Check(Refuses(() => one.Ended(false)), "said that the old ship is back");
                    Check(one.Writing && holds(old) == "mine", "the old ship is lost, or forgotten");
                    return one;
                };

                // The same ship is saved again, or another one that was claimed meanwhile. With a copy, and with the file itself moved away.
                foreach (var folder in new[] { to, blocked })
                    foreach (var next in new[] { ship, new object() })
                    {
                        var own = stuck(folder, "hal");
                        var before = copies();
                        Check(own.Replace(next, file, null, folder, day) == old && own.Writing && copies() == before, "kept half a ship as if it were the old one, or the next save isn't watched");
                        File.WriteAllText(file, "new");
                        own.Ended(true);
                        Check(File.ReadAllText(file) == "new" && holds(old) == "mine" && !own.Writing, "the save that went well didn't settle it");
                        Check(own.Replace(next, file, null, folder, day) == null && !own.Writing, "the ship that is in the file made way for itself");

                        own = stuck(folder, "hal");
                        Check(own.Replace(next, file, null, folder, day) == old, "another ship is said to be the old one");
                        File.WriteAllText(file, "ha");
                        own.Ended(false);
                        Check(File.ReadAllText(file) == "mine" && !own.Writing && !File.Exists(old) && !Directory.Exists(old), "the old ship isn't back after the second save that failed");
                        Check(own.Replace(next, file, null, folder, day.AddHours(1)) != null, "the third save doesn't keep the old ship");
                    }

                // The game saves the same ship again before it has answered. The first answer counts, and there is no second copy.
                var twice = new OwnShip();
                twice.Follow();
                File.WriteAllText(file, "mine");
                var only = twice.Replace(ship, file, null, to, day.AddHours(2));
                var so = copies();
                File.WriteAllText(file, "hal");
                Check(only != null && twice.Replace(ship, file, null, to, day.AddHours(2)) == only && copies() == so, "a second copy, of a ship that is being written");
                twice.Ended(false);
                Check(File.ReadAllText(file) == "mine" && !twice.Writing, "the old ship isn't back when the game saved twice");

                // The career is continued from its file: it still had the old ship, and that goes on. Its copy stays.
                var other = stuck(to, "mine");
                var there = copies();
                Check(other.Replace(new object(), file, file.ToUpperInvariant(), to, day) == null && !other.Writing && copies() == there && holds(old) == "mine", "the old ship made way for itself");

                // Another career, with a ship of its own.
                other = stuck(to, "hal");
                File.WriteAllText(others, "theirs");
                var second = other.Replace(new object(), others, null, to, day);
                Check(second != null && second != old && File.ReadAllText(Path.Combine(second, "b.ship")) == "theirs", "the other career's ship isn't kept");
                File.WriteAllText(others, "hal");
                other.Ended(false);
                Check(File.ReadAllText(others) == "theirs" && holds(old) == "mine" && File.ReadAllText(file) == "hal", "the ships of two careers were mixed up");

                // Someone put the old one back by hand while the game was open. It's the only one now.
                other = stuck(to, "hal");
                File.Delete(file);
                File.Move(Path.Combine(old, "a.ship"), file);
                second = other.Replace(ship, file, null, to, day);
                Check(second != null && holds(second) == "mine", "the only one was about to be written over");
            }
            finally { Directory.Delete(top, true); }
        }

        static void BackupOld()
        {
            var top = BackupFolder();
            try
            {
                string saves = Path.Combine(top, "Saves"), to = Path.Combine(top, "Copies");
                Directory.CreateDirectory(Path.Combine(to, "my own copy"));
                var day = new DateTime(2026, 1, 1);
                string last = null;
                for (var i = 0; i < Backups.Keep + 3; i++) { File.WriteAllText(Path.Combine(saves, "Profiles\\a.lpw"), "v" + i); last = Backups.Make(saves, to, day.AddDays(i)); }
                Check(Directory.GetDirectories(to).Length == Backups.Keep + 1, "wrong number kept");
                Check(Directory.Exists(Path.Combine(to, "my own copy")), "someone's own folder was deleted");
                Check(File.ReadAllText(Path.Combine(last, "Profiles\\a.lpw")) == "v" + (Backups.Keep + 2), "the newest is gone");
            }
            finally { Directory.Delete(top, true); }
        }
    }
}