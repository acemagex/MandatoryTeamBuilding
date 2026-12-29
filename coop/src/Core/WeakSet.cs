// Remembers things without keeping them in memory: one that nobody else holds any more is gone from here too, as nobody can ask about
// it either. No game code.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    public sealed class WeakSet<T> where T : class
    {
        readonly List<WeakReference> mAll = new List<WeakReference>();
        public int Count => mAll.FindAll(one => one.IsAlive).Count;   // for tests
        public void Add(T thing)
        {
            mAll.RemoveAll(one => !one.IsAlive);
            if (thing != null && !Contains(thing)) mAll.Add(new WeakReference(thing));
        }
        public bool Contains(T thing) { return thing != null && mAll.Exists(one => ReferenceEquals(one.Target, thing)); }
    }
}
