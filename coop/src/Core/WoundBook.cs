// What each player of this ship has lost and what is open on them, as this PC shows it (docs\design\damage-and-death.md, sections 7 and 8). The host's
// messages come here, also twice, late, of an earlier life, or before the figure is there that they are for. No game code here, so it can be tested on its own.
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public sealed class WoundBook
    {
        sealed class One
        {
            public int Life; public bool Known, Dead; public int By, Not;            // By: the hit by which they lie there, until their own PC tells of the death. Not: their own PC says that the hits up to this one didn't kill them
            public readonly List<WoundNews> All = new List<WoundNews>(); public int Closed;
            public readonly Dictionary<int, int> New = new Dictionary<int, int>();   // limbs that they have bought, and up to which number a wound was in the old one
            public object On; public int Shown, Ever;                               // the figure that has them, how many of them, and how many any figure of theirs has had
            public void Whole() { All.Clear(); New.Clear(); Closed = 0; On = null; Shown = Ever = By = Not = 0; Dead = false; }
        }
        readonly Dictionary<int, One> mAll = new Dictionary<int, One>();
        One Of(int player) { if (!mAll.TryGetValue(player, out var one)) mAll[player] = one = new One(); return one; }

        // They say which life it is. True when it is another one than before: whole again.
        public bool Lives(int player, int life)
        {
            var one = Of(player); if (one.Known && one.Life == life) return false;
            one.Known = true; one.Life = life; one.Whole(); return true;
        }

        public bool IsNow(int player, int life) => !mAll.TryGetValue(player, out var one) || !one.Known || one.Life == life;
        public bool Dead(int player) => mAll.TryGetValue(player, out var one) && one.Dead;

        // False when it isn't new, or is about another life. A deadly one isn't kept, as it is shown by the death.
        public bool Add(WoundNews news)
        {
            var one = Of(news.Victim); if (one.Known && one.Life != news.Life) return false;
            one.Known = true; one.Life = news.Life;
            if (one.Dead || one.All.Any(w => w.Number == news.Number) || (news.Does == HitDoes.Deadly && news.Number <= one.Not)) return false;
            if (news.Does != HitDoes.Deadly && one.New.TryGetValue(Bones.Limb(news.Bone), out var old) && news.Number <= old) return false;
            if (news.Does != HitDoes.Deadly) one.All.Add(news);
            return true;
        }

        // They have a new limb. Gives the numbers of the wounds that went with the old one: the figure has to be whole again now, and then gets all others once more. None when it is about another life, or nothing of it is known here.
        public int[] NewLimb(LimbBack back)
        {
            var one = Of(back.Player); if (one.Dead || (one.Known && one.Life != back.Life)) return new int[0];
            one.Known = true; one.Life = back.Life; one.New[back.Limb] = back.Last;
            var gone = one.All.Where(w => Bones.Limb(w.Bone) == back.Limb && w.Number <= back.Last).ToArray(); if (gone.Length == 0) return new int[0];
            one.Ever -= one.All.Take(one.Ever).Count(w => gone.Contains(w)); one.All.RemoveAll(w => gone.Contains(w)); one.On = null; one.Shown = 0;
            return gone.Select(w => w.Number).ToArray();
        }

        // Again: it isn't new, but on a figure that was made anew, or from before this player came. So nothing bleeds or comes off once more.
        public struct Showing { public WoundNews News; public bool Again; }
        static readonly Showing[] sNone = new Showing[0];

        // What isn't on this figure yet, the oldest first. A figure that is made anew gets all of them again, and none that isn't there gets any.
        public Showing[] ToShow(int player, object figure)
        {
            if (figure == null || !mAll.TryGetValue(player, out var one) || one.Dead) return sNone;
            if (!ReferenceEquals(one.On, figure)) { one.On = figure; one.Shown = 0; }
            if (one.Shown == one.All.Count) return sNone;
            var ever = one.Ever; var some = one.All.Select((w, i) => new Showing { News = w, Again = w.Old || i < ever }).Skip(one.Shown).ToArray();
            one.Shown = one.All.Count; if (one.Shown > ever) one.Ever = one.Shown;
            return some;
        }

        public void Patched(int player, int life, int last) { var one = Of(player); if (one.Life != life) return; if (last > one.Closed) one.Closed = last; }
        public bool IsClosed(WoundNews news) => news.Closed || (mAll.TryGetValue(news.Victim, out var one) && news.Number <= one.Closed);

        // They die on this PC now. False when they are dead already, or it is about another life. by: the number of the hit, or 0 when their own PC tells of the death. The host's word for a hit is enough, and
        // there is no time limit: a PC that hangs, or whose player is in a menu, is no reason to take a death back.
        public bool Dies(int player, int life, int by)
        {
            var one = Of(player); if (one.Known && one.Life != life) return false;
            one.Known = true; one.Life = life; if (one.Dead) { if (by == 0) one.By = 0; return false; }
            one.Dead = true; one.By = by; return true;
        }

        // Their own PC says that the hits up to this one didn't kill them, as when the game kept them safe. It can come before the hit does. True when they get up: they go on with the wounds that they had.
        public bool Rises(int player, int life, int hit)
        {
            if (!mAll.TryGetValue(player, out var one) || one.Life != life || hit <= one.Not) return false;
            one.Not = hit; if (!one.Dead || one.By == 0 || one.By > hit) return false;
            one.Dead = false; one.By = 0; one.On = null; return true;
        }

        // This player has another number now: their old one was taken when they came back, or they are the host now. Their wounds go with them, and nobody who gets the old number has them.
        public void Moves(int from, int to)
        {
            if (from == to || !mAll.TryGetValue(from, out var one)) return;
            for (var i = 0; i < one.All.Count; i++) { one.All[i] = one.All[i].Copy(); one.All[i].Victim = (byte)to; }
            mAll.Remove(from); mAll[to] = one;
        }

        public int[] Players => mAll.Keys.ToArray();
        public void Forget(int player) { mAll.Remove(player); }
        public void Clear() { mAll.Clear(); }
    }
}
