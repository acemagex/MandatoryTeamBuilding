using System;
using HarmonyLib;

namespace ShipCoop
{
    // One of the game's private fields. Checked at the start, so a changed game version is noticed at once.
    // Not for a struct: Set would change a copy. The other form takes the struct in its box.
    sealed class Private<TOwner, T> where TOwner : class
    {
        readonly System.Reflection.FieldInfo mField;
        public Private(string name)
        {
            mField = AccessTools.Field(typeof(TOwner), name);
            if (mField == null || mField.FieldType != typeof(T)) throw new MissingFieldException(typeof(TOwner).Name, name);
        }
        public T Of(TOwner owner) { return (T)mField.GetValue(owner); }
        public void Set(TOwner owner, T value) { mField.SetValue(owner, value); }
    }

    // The same for a struct, or a type that the game keeps to itself, so that it can't be named here: the owner comes as a Type,
    // and T is something that the field can be read as, such as object.
    sealed class Private<T>
    {
        readonly System.Reflection.FieldInfo mField;
        public Private(Type owner, string name)
        {
            mField = AccessTools.Field(owner, name);
            if (mField == null || !typeof(T).IsAssignableFrom(mField.FieldType)) throw new MissingFieldException(owner == null ? "a class that is gone" : owner.Name, name);
        }
        public T Of(object owner) { return (T)mField.GetValue(owner); }
        public void Set(object owner, T value) { mField.SetValue(owner, value); }
    }
}
