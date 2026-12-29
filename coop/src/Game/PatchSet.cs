// Where one feature of the mod hooks into the game's code.
//
// It first collects the places, then looks up all of them, and only then patches. If one that the feature needs is gone, nothing
// of it is patched, as half a feature can do more harm than none: the error names everything that is missing, and the rest of the
// mod works on. tools\NameCheck.cs reads these calls on every build, so this only happens with another version of the game.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace ShipCoop
{
    public sealed class PatchSet
    {
        sealed class Place
        {
            public Type Type;
            public string Method, Before, After, Always, Rewrite;
            public Type[] Takes;
            public bool Declared, Outermost, Optional;
            public Type Ours;
            public MethodBase Target;
            public string Name { get { return Type.Name + "." + Method; } }
            public string Patches { get { return string.Join(" and ", new[] { Before, After, Always, Rewrite }.Where(p => p != null).ToArray()); } }
        }

        readonly Harmony mHarmony;
        readonly Type mOurs;
        readonly List<Place> mPlaces;
        readonly List<string> mMissing;
        public readonly Journal Log;

        public static int Asked, Patched;   // the game's methods, by all sets together, for the log

        // ours: the class that has the patches. For a small function inside a method, a compiler can make a class within that one.
        public PatchSet(Harmony harmony, Journal log, Type ours)
        {
            while (ours.DeclaringType != null && ours.Name.StartsWith("<")) ours = ours.DeclaringType;
            mHarmony = harmony; Log = log; mOurs = ours; mPlaces = new List<Place>(); mMissing = new List<string>();
        }
        PatchSet(PatchSet same, Type ours) { mHarmony = same.mHarmony; Log = same.Log; mOurs = ours; mPlaces = same.mPlaces; mMissing = same.mMissing; }

        // The same set, for patches that are in another class.
        public PatchSet Of(Type ours) { return new PatchSet(this, ours); }

        // before, after, always (also when the game's method throws) and rewrite are names of our own methods.
        // takes: the types of its arguments, when the game has more than one method of that name. declared: not one that it inherits.
        // outermost: around what others patch there. optional: without it the log has a warning, and the rest of the feature works.
        public void Add(Type type, string method, string before = null, string after = null, string always = null, string rewrite = null, Type[] takes = null, bool declared = false, bool outermost = false, bool optional = false)
        {
            mPlaces.Add(new Place { Type = type, Method = method, Before = before, After = after, Always = always, Rewrite = rewrite, Takes = takes, Declared = declared, Outermost = outermost, Optional = optional, Ours = mOurs });
        }

        // A class with nothing but Private<> fields: they are looked up now, and not at the first use in the middle of the game.
        public void Needs(Type names)
        {
            try { RuntimeHelpers.RunClassConstructor(names.TypeHandle); }
            catch (TypeInitializationException e) { mMissing.Add((e.InnerException ?? e).Message); }
        }

        // The same for names that the feature can do without: false, and a warning, when one of them is gone.
        public bool Has(Type names)
        {
            try { RuntimeHelpers.RunClassConstructor(names.TypeHandle); return true; }
            catch (TypeInitializationException e) { Log.LogWarning(mOurs.Name + ": " + (e.InnerException ?? e).Message); return false; }
        }

        // Patches everything that was added since the last time. What an earlier call has patched stays.
        public void Apply()
        {
            var places = mPlaces.ToArray(); mPlaces.Clear();
            var missing = mMissing.ToList(); mMissing.Clear();
            Asked += places.Length;
            foreach (var place in places)
            {
                var why = Find(place);
                if (why == null) continue;
                if (place.Optional) Log.LogWarning(place.Ours.Name + ": " + why + ", so " + place.Patches + " is off");
                else missing.Add(why);
            }
            if (missing.Count > 0) throw new MissingMemberException(string.Join("; ", missing.ToArray()));

            var done = new List<KeyValuePair<MethodBase, MethodInfo>>();
            foreach (var place in places.Where(p => p.Target != null))
            {
                var before = done.Count;
                try
                {
                    done.AddRange(new[] { place.Before, place.After, place.Always, place.Rewrite }.Where(p => p != null).Select(p => new KeyValuePair<MethodBase, MethodInfo>(place.Target, AccessTools.Method(place.Ours, p))).Where(d => d.Value != null));
                    Patch(place);
                }
                catch (Exception e)
                {
                    if (place.Optional)
                    {
                        TakeOff(done, before);
                        place.Target = null;
                        Log.LogWarning(place.Ours.Name + ": couldn't patch " + place.Method + ": " + e);
                        continue;
                    }
                    TakeOff(done, 0);   // or the feature would be half on
                    throw new InvalidOperationException("couldn't patch " + place.Name + ", so " + before + " other patches are off again", e);
                }
            }
            Patched += places.Count(p => p.Target != null);
        }

        // Undoes these patches, beginning with number from. One that doesn't fit stays in Harmony's list, and until it is gone every
        // change to that method fails, whoever makes it. So only the last word on each method counts.
        void TakeOff(List<KeyValuePair<MethodBase, MethodInfo>> done, int from)
        {
            var stuck = new Dictionary<MethodBase, Exception>();
            for (var i = done.Count - 1; i >= from; i--)
                try { mHarmony.Unpatch(done[i].Key, done[i].Value); stuck.Remove(done[i].Key); }
                catch (Exception e) { stuck[done[i].Key] = e; }
            done.RemoveRange(from, done.Count - from);
            foreach (var one in stuck) Log.LogWarning(mOurs.Name + ": a patch on " + one.Key.Name + " couldn't be taken off again: " + one.Value.Message);
        }

        // Finds the game's method, or says what is wrong with it.
        static string Find(Place place)
        {
            if (place.Type == null) return "the game has no class for " + place.Method + " any more";
            try { place.Target = place.Declared ? AccessTools.DeclaredMethod(place.Type, place.Method, place.Takes) : AccessTools.Method(place.Type, place.Method, place.Takes); }
            catch (AmbiguousMatchException) { return "the game has more than one " + place.Name; }
            return place.Target == null ? "the game has no " + place.Name + " any more" : null;
        }

        void Patch(Place place)
        {
            mHarmony.Patch(place.Target, Ours(place, place.Before, Priority.First), Ours(place, place.After, Priority.Last), Ours(place, place.Rewrite, Priority.Normal), Ours(place, place.Always, Priority.Last), null);
        }

        static HarmonyMethod Ours(Place place, string name, int priority)
        {
            if (name == null) return null;
            var ours = new HarmonyMethod(place.Ours, name);
            if (place.Outermost) ours.priority = priority;
            return ours;
        }
    }
}
