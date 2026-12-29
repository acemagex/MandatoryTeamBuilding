// Does every name in the game's code that the mod patches or reads exist in the game that is installed here?
//
//   NameCheck.exe <ShipCoop.dll> <the game's Managed folder> <BepInEx\core> [-list]
//
// build.ps1 runs it on every build. A name that the game doesn't have, one that is there more than once, or a patch whose
// arguments don't fit stops the build here, and not a player's evening. -list also prints what it found, sorted, to compare
// two builds with each other.
//
// It reads the DLL that was built, not the source, so it sees every call there is. For each one it works out which type and
// which name arrive there: through variables, lists, loops, helpers that get the name as an argument, and small functions.
// A name that it can't work out is an error too, or the check would have holes that nobody knows of.
// It also stops a patch that would break the game's start: see Early.
// What it doesn't look at: names of things that aren't code, such as materials, shader properties and addresses of models.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class NameCheck
{
    static int Main(string[] a)
    {
        // Loaded from its bytes: BepInEx from a downloaded zip can keep the mark "from the internet", and by its path .NET refuses it then.
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            var file = Path.Combine(a[2], new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(file) ? Assembly.Load(File.ReadAllBytes(file)) : null;
        };
        try { return new Checker(a[0], a[1], a[2]).Run(a.Contains("-list")); }
        catch (Exception e) { Console.WriteLine("The check of the names failed itself: " + e); return 2; }
    }
}

// What is known about something while a method is read. Unknown things may still have a type.
sealed class Value
{
    public enum Is { Unknown, Null, Text, Number, Type, Member, List, OneOf, Thing, Function }
    public Is Kind;
    public string Text;
    public int Number;
    public TypeReference Type;                                   // Type: the type itself. Unknown: what it is declared as
    public IMemberDefinition Member;                             // a field, method or property of the game
    public Value[] Items;                                        // List, OneOf
    public MethodReference Method;                               // Function: which. Thing: its constructor
    public Dictionary<string, Value> Fields;                     // Thing
    public Instruction Made;                                     // Thing: where
    public bool FromCaller;                                      // it came in as an argument, so only the callers know

    public static readonly Value Nothing = new Value { Kind = Is.Null };
    public static Value Of(string text) { return new Value { Kind = Is.Text, Text = text }; }
    public static Value Of(int number) { return new Value { Kind = Is.Number, Number = number }; }
    public static Value TypeOf(TypeReference type) { return new Value { Kind = Is.Type, Type = type }; }
    public static Value Of(IMemberDefinition member) { return new Value { Kind = Is.Member, Member = member }; }
    public static Value Some(TypeReference type, bool fromCaller = false) { return new Value { Type = type, FromCaller = fromCaller }; }

    public IEnumerable<Value> Each() { return Kind == Is.OneOf ? Items.SelectMany(i => i.Each()) : new[] { this }; }
    public static Value AnyOf(IEnumerable<Value> all) { var items = all.SelectMany(v => v.Each()).ToArray(); return items.Length == 1 ? items[0] : new Value { Kind = Is.OneOf, Items = items }; }

    public bool Same(Value o, int depth = 0)
    {
        if (ReferenceEquals(this, o)) return true;
        if (o == null || depth > 4 || Kind != o.Kind || Text != o.Text || Number != o.Number || FromCaller != o.FromCaller || Member != o.Member) return false;
        if ((Type == null ? null : Type.FullName) != (o.Type == null ? null : o.Type.FullName)) return false;
        if ((Method == null ? null : Method.FullName) != (o.Method == null ? null : o.Method.FullName)) return false;
        if ((Items == null ? 0 : Items.Length) != (o.Items == null ? 0 : o.Items.Length)) return false;
        if (Items != null) for (var i = 0; i < Items.Length; i++) if (!Items[i].Same(o.Items[i], depth + 1)) return false;
        if (Kind != Is.Thing) return true;
        return Made == o.Made && Fields.Count == o.Fields.Count && Fields.All(f => o.Fields.ContainsKey(f.Key) && (f.Value == null ? o.Fields[f.Key] == null : f.Value.Same(o.Fields[f.Key], depth + 1)));
    }
}

sealed class Checker
{
    const string Lookups = "HarmonyLib.AccessTools", Patcher = "HarmonyLib.Harmony", With = "HarmonyLib.HarmonyMethod";

    // Written so that nobody can tell beforehand, and why that is all right.
    static readonly Dictionary<string, string> sExcused = new Dictionary<string, string>
    {
        { "CareerTest.Protect", "a test: it patches whatever in SaveFile begins with \"Cloud\", counts that, and stops the test when there is nothing" },
        { "BuilderTest.Call", "nothing of the game's: it looks into the ship builder, a mod of its own, and stops the test when a name is gone there" },
        { "BuilderTest.Field", "nothing of the game's: it looks into the ship builder, a mod of its own, and stops the test when a name is gone there" },
        { "BuilderTest.get_Listed", "nothing of the game's: it looks into the ship builder, a mod of its own, and stops the test when a name is gone there" },
        { "ClipStore.Own", "nothing of the game's: it reads our own clips, by the names that our DLL itself lists" },
        { "SoundList.Read", "nothing of the game's: it reads our own recordings, by the names that our DLL itself lists" },
    };

    readonly ModuleDefinition mOurs;
    readonly string mFile;
    readonly Dictionary<string, Value> mStatics = new Dictionary<string, Value>();      // what the only assignment gave
    Dictionary<string, Value> mAssigned = new Dictionary<string, Value>();
    readonly HashSet<string> mDepends = new HashSet<string>();                          // methods that look up what they are told to
    readonly HashSet<string> mCalled = new HashSet<string>();                           // and those of them that somebody calls
    readonly SortedSet<string> mProblems = new SortedSet<string>(StringComparer.Ordinal), mNames = new SortedSet<string>(StringComparer.Ordinal), mPatches = new SortedSet<string>(StringComparer.Ordinal), mUsed = new SortedSet<string>(StringComparer.Ordinal);
    bool mReport;

    public Checker(string file, string managed, string core)
    {
        var resolver = new DefaultAssemblyResolver();
        foreach (var folder in resolver.GetSearchDirectories()) resolver.RemoveSearchDirectory(folder);
        resolver.AddSearchDirectory(managed); resolver.AddSearchDirectory(core);
        resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));   // the tests are built on ShipCoop.dll, which is beside them
        mFile = file;
        mOurs = AssemblyDefinition.ReadAssembly(file, new ReaderParameters { AssemblyResolver = resolver }).MainModule;
    }

    public int Run(bool list)
    {
        // What these do inside is checked where they are used.
        var methods = mOurs.GetTypes().Where(t => !IsOurLookup(Outermost(t))).SelectMany(t => t.Methods).Where(m => m.HasBody && !(IsMade(m.DeclaringType) && m.Name == "MoveNext")).ToArray();
        // First what the static fields hold and which methods look up what they are told to. One can depend on another, so until nothing changes.
        for (var round = 0; ; round++)
        {
            mAssigned = new Dictionary<string, Value>();
            var before = mDepends.Count;
            foreach (var m in methods) if (Read(m, null, 0)) mDepends.Add(m.FullName);
            var changed = mDepends.Count != before || mAssigned.Count != mStatics.Count || mAssigned.Any(p => !mStatics.ContainsKey(p.Key) || !mStatics[p.Key].Same(p.Value));
            mStatics.Clear();
            foreach (var p in mAssigned) mStatics[p.Key] = p.Value;
            if (!changed || round > 8) break;
        }
        mReport = true;
        foreach (var m in methods) if (Read(m, null, 0) && !mCalled.Contains(m.FullName) && !CalledAnywhere(methods, m)) Problem(m, "looks up a name that it gets as an argument, and nobody gives it one");
        foreach (var excuse in sExcused.Keys.Where(k => !mUsed.Contains(k) && mOurs.GetType("ShipCoop." + k.Split('.')[0]) != null)) mProblems.Add(excuse + " is excused in tools\\NameCheck.cs, and doesn't need it any more. Take it out there");

        if (list) { foreach (var p in mPatches) Console.WriteLine("patch  " + p); foreach (var n in mNames) Console.WriteLine("name   " + n); }
        if (mPatches.Count == 0 && mNames.Count == 0) { Console.WriteLine("The check of the names found no patch and no name, so it doesn't see what it should"); return 2; }
        if (mProblems.Count > 0)
        {
            Console.WriteLine("Names in the game's code that " + Path.GetFileName(mFile) + " gets wrong:");
            foreach (var p in mProblems) Console.WriteLine("  " + p);
            return 1;
        }
        Console.WriteLine("Names in the game's code: " + mPatches.Count + " patches and " + mNames.Count + " names, all there");
        return 0;
    }

    // After every round of reading, mCalled has those that were reached with something known.
    bool CalledAnywhere(MethodDefinition[] all, MethodDefinition m) { foreach (var other in all) Read(other, null, 0); return mCalled.Contains(m.FullName); }

    static TypeReference Outermost(TypeReference t) { while (t.DeclaringType != null) t = t.DeclaringType; return t; }
    static TypeReference Written(TypeReference t) { while (t.DeclaringType != null && IsMade(t)) t = t.DeclaringType; return t; }   // the class in the source
    static bool IsOurLookup(TypeReference t) { return t.Namespace == "ShipCoop" && (t.Name == "Private`2" || t.Name == "Private`1" || t.Name == "PatchSet"); }

    // "Campaign.Patch", also for what the compiler makes of loops that wait and of small functions.
    static string Name(MethodReference m)
    {
        var type = m.DeclaringType; var name = m.Name;
        while (type.DeclaringType != null && type.Name.StartsWith("<"))
        {
            var from = Regex.Match(type.Name, "^<(\\w+)>"); if (from.Success) name = from.Groups[1].Value;
            type = type.DeclaringType;
        }
        var inner = Regex.Match(name, "^<(\\.?\\w+)>"); if (inner.Success) name = inner.Groups[1].Value;
        return Name(type) + (name == ".cctor" || name == ".ctor" ? "" : "." + name);
    }
    static string Name(TypeReference t)
    {
        if (t == null) return "?";
        var generic = t as GenericInstanceType;
        var name = Regex.Replace(t.Name, "`\\d+$", "") + (generic == null ? "" : "<" + string.Join(", ", generic.GenericArguments.Select(Name).ToArray()) + ">");
        return t.DeclaringType == null || t.IsGenericParameter ? name : Name(t.DeclaringType) + "." + name;
    }

    void Problem(MethodReference where, string what)
    {
        if (!mReport) return;
        var name = Name(where);
        if (sExcused.ContainsKey(name)) { mUsed.Add(name); return; }
        mProblems.Add(name + ": " + what);
    }

    // ---- Reading a method, from its start to its end, each way through it

    sealed class State { public List<Value> Stack; public Value[] Locals; }

    // What a method with "yield return" becomes: a thing with the arguments and variables as fields, and one method that goes on from
    // where it was. That one is read for each call, with the fields it got there.
    Value mWaits;
    static MethodDefinition Goes(TypeReference made) { var type = made.Resolve(); return type == null ? null : type.Methods.FirstOrDefault(m => m.Name == "MoveNext" && m.HasBody); }

    // args: null when nothing is known about them. Returns whether it looks up something that only its callers know.
    bool Read(MethodDefinition method, Value[] args, int depth)
    {
        var outer = mWaits; mWaits = null;
        var depends = ReadCode(method, args, depth);
        var waits = mWaits; mWaits = outer;
        if (waits == null || depth > 6) return depends;
        // In any order, so first until nothing new comes into the fields, and only then for real.
        var report = mReport; mReport = false;
        var goes = Goes(waits.Method.DeclaringType);
        for (var round = 0; round < 6; round++)
        {
            var before = waits.Fields.ToDictionary(f => f.Key, f => f.Value);
            ReadCode(goes, new[] { waits }, depth + 1);
            if (before.Count == waits.Fields.Count && before.All(f => f.Value.Same(waits.Fields[f.Key]))) break;
        }
        mReport = report;
        return ReadCode(goes, new[] { waits }, depth + 1) || depends;
    }

    bool ReadCode(MethodDefinition method, Value[] args, int depth)
    {
        if (!method.HasBody || depth > 6) return false;
        if (args == null)
        {
            var own = method.Parameters.Select(p => Value.Some(p.ParameterType, true));
            args = (method.HasThis ? new[] { Value.Some(method.DeclaringType, true) } : new Value[0]).Concat(own).ToArray();
        }
        else args = args.ToArray();
        var depends = false;
        var code = method.Body.Instructions;
        var at = new Dictionary<Instruction, int>();
        for (var i = 0; i < code.Count; i++) at[code[i]] = i;
        var known = new State[code.Count];
        var todo = new Stack<int>();
        Action<int, List<Value>, Value[]> go = (to, stack, locals) =>
        {
            var was = known[to];
            if (was == null) { known[to] = new State { Stack = stack.ToList(), Locals = locals.ToArray() }; todo.Push(to); return; }
            var changed = false;
            for (var i = 0; i < was.Locals.Length; i++) if (!was.Locals[i].Same(locals[i])) { var joined = Join(was.Locals[i], locals[i]); if (!joined.Same(was.Locals[i])) { was.Locals[i] = joined; changed = true; } }
            for (var i = 0; i < was.Stack.Count && i < stack.Count; i++) if (!was.Stack[i].Same(stack[i])) { var joined = Join(was.Stack[i], stack[i]); if (!joined.Same(was.Stack[i])) { was.Stack[i] = joined; changed = true; } }
            if (changed) todo.Push(to);
        };
        go(0, new List<Value>(), method.Body.Variables.Select(v => Value.Some(v.VariableType)).ToArray());
        var steps = 0;
        while (todo.Count > 0)
        {
            var i = todo.Pop();
            var stack = known[i].Stack.ToList(); var locals = known[i].Locals.ToArray();
            for (var first = true; ; first = false)
            {
                // Somewhere another way comes in: go on from what both have in common.
                if (!first && known[i] != null) { go(i, stack, locals); break; }
                if (!first) known[i] = new State { Stack = stack.ToList(), Locals = locals.ToArray() };
                if (++steps > 200000) throw new InvalidOperationException(Name(method) + " is too long to read");
                var one = code[i];
                foreach (var h in method.Body.ExceptionHandlers.Where(h => h.TryStart == one))
                {
                    var caught = h.HandlerType == ExceptionHandlerType.Catch || h.HandlerType == ExceptionHandlerType.Filter ? new List<Value> { Value.Some(h.CatchType) } : new List<Value>();
                    if (h.FilterStart != null) go(at[h.FilterStart], caught, locals);
                    go(at[h.HandlerStart], caught, locals);
                }
                if (Step(method, one, stack, locals, args, depth)) depends = true;
                var flow = one.OpCode.FlowControl;
                if (flow == FlowControl.Branch || flow == FlowControl.Cond_Branch)
                {
                    var many = one.Operand as Instruction[];
                    if (many != null) foreach (var to in many) go(at[to], stack, locals); else go(at[(Instruction)one.Operand], stack, locals);
                }
                if (flow == FlowControl.Branch || flow == FlowControl.Return || flow == FlowControl.Throw || i + 1 >= code.Count) break;
                i++;
            }
        }
        return depends;
    }

    static Value Join(Value a, Value b)
    {
        if (a.Kind == Value.Is.Unknown && b.Kind == Value.Is.Unknown) return a.Type != null && b.Type != null && a.Type.FullName == b.Type.FullName ? Value.Some(a.Type, a.FromCaller || b.FromCaller) : Value.Some(null, a.FromCaller || b.FromCaller);
        if (a.Kind == Value.Is.Null && b.Kind == Value.Is.Unknown) return b;   // "nothing, or what it is declared as"
        if (b.Kind == Value.Is.Null && a.Kind == Value.Is.Unknown) return a;
        if (a.Kind == Value.Is.Null && b.Kind != Value.Is.Thing) return b;
        if (b.Kind == Value.Is.Null && a.Kind != Value.Is.Thing) return a;
        // One name or the other: both are looked up.
        var each = new List<Value>();
        foreach (var v in a.Each().Concat(b.Each())) if (v.Kind != Value.Is.Text && v.Kind != Value.Is.Type && v.Kind != Value.Is.Member) return Value.Some(null, a.FromCaller || b.FromCaller); else if (!each.Any(e => e.Same(v))) each.Add(v);
        return Value.AnyOf(each);
    }

    static Value Pop(List<Value> stack) { if (stack.Count == 0) return Value.Some(null); var v = stack[stack.Count - 1]; stack.RemoveAt(stack.Count - 1); return v; }

    // Returns whether this step looks up something that only the callers of this method know.
    bool Step(MethodDefinition method, Instruction one, List<Value> stack, Value[] locals, Value[] args, int depth)
    {
        var code = one.OpCode.Code;
        switch (code)
        {
            case Code.Ldstr: stack.Add(Value.Of((string)one.Operand)); return false;
            case Code.Ldnull: stack.Add(Value.Nothing); return false;
            case Code.Ldtoken: { var type = one.Operand as TypeReference; stack.Add(type == null ? Value.Some(null) : Value.TypeOf(type)); return false; }
            case Code.Dup: { var v = Pop(stack); stack.Add(v); stack.Add(v); return false; }
            case Code.Ldarg_0: case Code.Ldarg_1: case Code.Ldarg_2: case Code.Ldarg_3: stack.Add(args[code - Code.Ldarg_0]); return false;
            case Code.Ldarg: case Code.Ldarg_S: { var p = (ParameterDefinition)one.Operand; stack.Add(args[p.Index + (method.HasThis ? 1 : 0)]); return false; }
            case Code.Starg: case Code.Starg_S: { var p = (ParameterDefinition)one.Operand; args[p.Index + (method.HasThis ? 1 : 0)] = Value.Some(p.ParameterType); Pop(stack); return false; }
            case Code.Ldloc_0: case Code.Ldloc_1: case Code.Ldloc_2: case Code.Ldloc_3: stack.Add(locals[code - Code.Ldloc_0]); return false;
            case Code.Ldloc: case Code.Ldloc_S: stack.Add(locals[((VariableDefinition)one.Operand).Index]); return false;
            case Code.Stloc_0: case Code.Stloc_1: case Code.Stloc_2: case Code.Stloc_3: Store(method, locals, code - Code.Stloc_0, Pop(stack)); return false;
            case Code.Stloc: case Code.Stloc_S: Store(method, locals, ((VariableDefinition)one.Operand).Index, Pop(stack)); return false;
            case Code.Ldloca: case Code.Ldloca_S: { var v = (VariableDefinition)one.Operand; if (locals[v.Index].Kind != Value.Is.Unknown) locals[v.Index] = Value.Some(v.VariableType); stack.Add(Value.Some(v.VariableType)); return false; }   // may change from here on
            case Code.Ldc_I4_M1: case Code.Ldc_I4_0: case Code.Ldc_I4_1: case Code.Ldc_I4_2: case Code.Ldc_I4_3: case Code.Ldc_I4_4: case Code.Ldc_I4_5: case Code.Ldc_I4_6: case Code.Ldc_I4_7: case Code.Ldc_I4_8: stack.Add(Value.Of(code - Code.Ldc_I4_0)); return false;
            case Code.Ldc_I4_S: stack.Add(Value.Of((sbyte)one.Operand)); return false;
            case Code.Ldc_I4: stack.Add(Value.Of((int)one.Operand)); return false;
            case Code.Castclass: { var v = Pop(stack); stack.Add(v.Kind == Value.Is.Unknown ? Value.Some((TypeReference)one.Operand, v.FromCaller) : v); return false; }
            case Code.Isinst: { var v = Pop(stack); stack.Add(Value.Some((TypeReference)one.Operand, v.FromCaller)); return false; }
            case Code.Newarr:
            {
                var size = Pop(stack); var type = new ArrayType((TypeReference)one.Operand);
                stack.Add(size.Kind == Value.Is.Number && size.Number < 200 ? new Value { Kind = Value.Is.List, Type = type, Items = Enumerable.Repeat(Value.Nothing, size.Number).ToArray() } : Value.Some(type));
                return false;
            }
            case Code.Stelem_Ref: case Code.Stelem_Any: { var v = Pop(stack); var n = Pop(stack); var list = Pop(stack); if (list.Kind == Value.Is.List && n.Kind == Value.Is.Number && n.Number >= 0 && n.Number < list.Items.Length) list.Items[n.Number] = v; return false; }
            case Code.Ldelem_Ref: case Code.Ldelem_Any:
            {
                var n = Pop(stack); var list = Pop(stack); var of = list.Type as ArrayType;
                stack.Add(list.Kind != Value.Is.List || list.Items.Length == 0 ? Value.Some(of == null ? null : of.ElementType, list.FromCaller) : n.Kind == Value.Is.Number && n.Number >= 0 && n.Number < list.Items.Length ? list.Items[n.Number] : Value.AnyOf(list.Items));
                return false;
            }
            case Code.Ldsfld: { var f = (FieldReference)one.Operand; Value v; if (f.FullName == "System.Type[] System.Type::EmptyTypes") { stack.Add(new Value { Kind = Value.Is.List, Type = f.FieldType, Items = new Value[0] }); return false; }
                 stack.Add(mStatics.TryGetValue(f.FullName, out v) ? v : Value.Some(f.FieldType)); return false; }
            case Code.Stsfld:
            {
                var f = (FieldReference)one.Operand; var v = Pop(stack); Value was;
                if (v.FromCaller) v = Value.Some(f.FieldType);
                mAssigned[f.FullName] = !mAssigned.TryGetValue(f.FullName, out was) || was.Same(v) ? v : Value.Some(f.FieldType);
                return false;
            }
            case Code.Ldfld:
            {
                var f = (FieldReference)one.Operand; var on = Pop(stack); Value v = null;
                if (on.Kind == Value.Is.Thing && !on.Fields.TryGetValue(f.Name, out v)) on.Fields.TryGetValue("<>3__" + f.Name, out v);   // an argument, kept apart for a second time through
                stack.Add(v ?? Value.Some(Closed(f.FieldType, f.DeclaringType, null), on.FromCaller && IsMade(f.DeclaringType)));
                return false;
            }
            case Code.Stfld:
            {
                var v = Pop(stack); var on = Pop(stack); var f = (FieldReference)one.Operand; Value was;
                if (on.Kind != Value.Is.Thing) return false;
                // In a method that waits, what was in it before can still be read later.
                if (v.Kind == Value.Is.Unknown && v.Type == null) v = Value.Some(f.FieldType, v.FromCaller);
                on.Fields[f.Name] = method.Name != "MoveNext" || !on.Fields.TryGetValue(f.Name, out was) || was.Same(v) ? v : Join(was, v);
                return false;
            }
            case Code.Ldftn: stack.Add(new Value { Kind = Value.Is.Function, Method = (MethodReference)one.Operand }); return false;
            case Code.Ldvirtftn: Pop(stack); stack.Add(new Value { Kind = Value.Is.Function, Method = (MethodReference)one.Operand }); return false;
            case Code.Call: case Code.Callvirt: case Code.Newobj: return Call(method, one, stack, depth);
            case Code.Ret: if (stack.Count > 0) mGives = mGives == null ? stack[stack.Count - 1] : Join(mGives, stack[stack.Count - 1]); stack.Clear(); return false;
            case Code.Endfinally: case Code.Endfilter: case Code.Throw: case Code.Rethrow: stack.Clear(); return false;
        }
        // Everything else: right in number, nothing known.
        if (one.OpCode.StackBehaviourPop == StackBehaviour.PopAll) stack.Clear();
        else for (var n = Pops(one.OpCode.StackBehaviourPop); n > 0; n--) Pop(stack);
        for (var n = Pushes(one.OpCode.StackBehaviourPush); n > 0; n--) stack.Add(Value.Some(null));
        return false;
    }

    // A variable that is only declared as something general keeps what is known better.
    static void Store(MethodDefinition method, Value[] locals, int index, Value v) { locals[index] = v.Kind == Value.Is.Unknown && v.Type == null ? Value.Some(method.Body.Variables[index].VariableType, v.FromCaller) : v; }

    static bool IsMade(TypeReference t) { return t.Name.StartsWith("<"); }   // by the compiler, to hold what a small function uses

    static int Pops(StackBehaviour b)
    {
        switch (b)
        {
            case StackBehaviour.Pop0: return 0;
            case StackBehaviour.Pop1: case StackBehaviour.Popi: case StackBehaviour.Popref: return 1;
            case StackBehaviour.Pop1_pop1: case StackBehaviour.Popi_pop1: case StackBehaviour.Popi_popi: case StackBehaviour.Popi_popi8: case StackBehaviour.Popi_popr4: case StackBehaviour.Popi_popr8: case StackBehaviour.Popref_pop1: case StackBehaviour.Popref_popi: return 2;
            case StackBehaviour.Popi_popi_popi: case StackBehaviour.Popref_popi_popi: case StackBehaviour.Popref_popi_popi8: case StackBehaviour.Popref_popi_popr4: case StackBehaviour.Popref_popi_popr8: case StackBehaviour.Popref_popi_popref: return 3;
            default: throw new InvalidOperationException("Unknown: " + b);
        }
    }
    static int Pushes(StackBehaviour b) { return b == StackBehaviour.Push0 ? 0 : b == StackBehaviour.Push1_push1 ? 2 : 1; }

    // T of the type or the method becomes what it is there.
    static TypeReference Closed(TypeReference type, TypeReference owner, MethodReference method)
    {
        var p = type as GenericParameter;
        if (p == null) return type;
        var of = p.Type == GenericParameterType.Method ? (IGenericInstance)(method as GenericInstanceMethod) : owner as GenericInstanceType;
        return of == null || p.Position >= of.GenericArguments.Count ? null : of.GenericArguments[p.Position];
    }

    bool Call(MethodDefinition method, Instruction one, List<Value> stack, int depth)
    {
        var what = (MethodReference)one.Operand; var make = one.OpCode.Code == Code.Newobj;
        var args = new Value[what.Parameters.Count + (what.HasThis && !make ? 1 : 0)];
        for (var i = args.Length - 1; i >= 0; i--) args[i] = Pop(stack);
        bool depends;
        var gives = Do(method, one, what, make, args, depth, out depends);
        if (make || what.ReturnType.MetadataType != MetadataType.Void) stack.Add(gives ?? Value.Some(make ? what.DeclaringType : Closed(what.ReturnType, what.DeclaringType, what)));
        return depends;
    }

    // ---- What the calls do that matter here

    Value Do(MethodDefinition method, Instruction one, MethodReference what, bool make, Value[] a, int depth, out bool depends)
    {
        depends = false;
        var on = what.DeclaringType; var type = on.FullName; var name = what.Name;
        if (make && IsOurLookup(on) && on.Name != "PatchSet") return Private((GenericInstanceType)on, method, a, ref depends);
        if (IsOurLookup(on) && on.Name == "PatchSet")
        {
            if (make || name == "Of") return new Value { Kind = Value.Is.Thing, Method = what, Made = one, Fields = new Dictionary<string, Value> { { "ours", a[a.Length - 1] } } };
            if (name == "Add") Add(method, what.Resolve(), a, ref depends);
            return null;
        }
        for (var i = 0; i < what.Parameters.Count; i++)
        {
            if (what.Parameters[i].ParameterType.FullName != "ShipCoop.PatchSet") continue;
            var ours = Ours(a[i + a.Length - what.Parameters.Count], method);
            if (ours == null || ours.Kind != Value.Is.Type || ours.Type.FullName != Written(on).FullName) Problem(method, "gives " + Name(what) + " a PatchSet that is for another class. Give it patches.Of(typeof(" + Written(on).Name + "))");
        }
        if (make && type == With) return new Value { Kind = Value.Is.Thing, Method = what, Made = one, Fields = new Dictionary<string, Value> { { "type", a.Length > 0 ? a[0] : null }, { "name", a.Length > 1 ? a[1] : null } } };
        if (make)
        {
            if (a.Length == 2 && a[1].Kind == Value.Is.Function) return new Value { Kind = Value.Is.Function, Method = a[1].Method, Items = new[] { a[0] } };   // with what it belongs to
            if (IsMade(on))
            {
                var thing = new Value { Kind = Value.Is.Thing, Method = what, Made = one, Fields = new Dictionary<string, Value>() };
                if (Goes(on) != null) mWaits = thing;   // read once its fields are filled
                return thing;
            }
            return Follow(method, what, true, a, depth, ref depends);
        }
        if (type == Patcher && name == "Patch") { Patch(method, a, ref depends); return null; }
        if (type == Lookups) return Lookup(method, what, a, ref depends);
        if (type == "System.Type" || type == "System.Reflection.Assembly" || type == "System.Reflection.TypeInfo")
        {
            if (name == "GetTypeFromHandle") return a[0].Kind == Value.Is.Type ? a[0] : null;
            if (what.Parameters.Count > 0 && what.Parameters[0].ParameterType.FullName == "System.String" && name.StartsWith("Get")) return Lookup(method, what, a, ref depends);
            if (name == "MakeByRefType" && a[0].Kind == Value.Is.Type) return Value.TypeOf(new ByReferenceType(a[0].Type));
            return null;
        }
        if (type == "System.Object" && name == "GetType" && a[0].Kind == Value.Is.Unknown) return a[0].Type == null || a[0].Type.IsGenericParameter || a[0].Type.FullName == "System.Object" ? Value.Some(null, a[0].FromCaller) : Value.TypeOf(a[0].Type);
        if (a.Length > 0 && a[0].Kind == Value.Is.Member)
        {
            var f = a[0].Member as FieldDefinition;
            if (f != null && name == "get_FieldType") return Value.TypeOf(f.FieldType);
            if (f != null && name == "GetValue") return Value.Some(f.FieldType);
        }
        if (name == "Invoke" && a.Length > 0 && a[0].Kind == Value.Is.Function) return Follow(method, a[0].Method, false, a[0].Method.HasThis ? new[] { a[0].Items[0] }.Concat(a.Skip(1)).ToArray() : a.Skip(1).ToArray(), depth, ref depends);
        // A small function that gets each thing in a list, as with Select.
        var list = a.FirstOrDefault(v => v.Kind == Value.Is.List || v.Kind == Value.Is.OneOf);
        foreach (var f in a.Where(v => v.Kind == Value.Is.Function && v.Items != null))
        {
            var given = f.Method.Parameters.Select((p, i) => i == 0 && list != null && list.Items.Length > 0 ? Value.AnyOf(list.Items) : Value.Some(p.ParameterType));
            if (list != null) Follow(method, f.Method, false, (f.Method.HasThis ? new[] { f.Items[0] } : new Value[0]).Concat(given).ToArray(), depth, ref depends);
        }
        return Follow(method, what, false, a, depth, ref depends);
    }

    Value mGives;   // what the method that is being read returns

    // Into one of our own methods, but only if it looks up what it is told to.
    Value Follow(MethodDefinition from, MethodReference what, bool make, Value[] a, int depth, ref bool depends)
    {
        var to = what.DeclaringType.Scope == mOurs || what.Module == mOurs && what.DeclaringType.Scope is ModuleDefinition ? what.Resolve() : null;
        if (to == null || !mDepends.Contains(to.FullName) || to == from) return null;
        mCalled.Add(to.FullName);
        var outer = mGives; mGives = null;
        if (Read(to, make ? new[] { Value.Some(to.DeclaringType) }.Concat(a).ToArray() : a, depth + 1)) depends = true;
        var gives = mGives; mGives = outer;
        return make || gives == null || (gives.Kind == Value.Is.Unknown && gives.Type == null) ? null : gives;
    }

    // ---- Looking things up as Harmony and .NET do

    static bool Readable(Value v, Value.Is kind) { return v != null && v.Each().All(e => e.Kind == kind); }

    Value Lookup(MethodDefinition where, MethodReference what, Value[] a, ref bool depends)
    {
        var name = what.Name; var harmony = what.DeclaringType.FullName == Lookups;
        if (harmony && !new[] { "Method", "DeclaredMethod", "Field", "DeclaredField", "Property", "DeclaredProperty", "PropertyGetter", "PropertySetter", "DeclaredPropertyGetter", "DeclaredPropertySetter", "Constructor", "DeclaredConstructor", "Inner", "TypeByName" }.Contains(name))
        {
            if (!what.Parameters.Any(p => p.ParameterType.FullName == "System.String")) return null;   // GetDeclaredMethods and the like
            Problem(where, "uses AccessTools." + name + ", which tools\\NameCheck.cs doesn't know"); return null;
        }
        var constructor = name == "Constructor" || name == "DeclaredConstructor" || name == "GetConstructor";
        var whole = name == "TypeByName" || (name == "GetType" && what.DeclaringType.Name != "Type") || (name == "GetType" && !what.HasThis);   // the name of a type, and nothing to look in
        var text = whole ? a[what.HasThis ? 1 : 0] : constructor ? Value.Of(".ctor") : a.Length > 1 ? a[1] : null;
        if (!Readable(text, Value.Is.Text) || (!whole && !Readable(a[0], Value.Is.Type)))
        {
            if (new[] { text, whole ? null : a[0] }.Any(v => v != null && v.Each().Any(e => e.FromCaller))) depends = true;
            else Problem(where, "nobody can tell which name " + what.DeclaringType.Name + "." + name + " looks up here" + (Readable(text, Value.Is.Text) ? " (\"" + text.Each().First().Text + "\", in a type that isn't known)" : "") + ". Write the type and the name out, or use Private<>");
            return null;
        }
        Value types = null; var said = -1;
        for (var i = 0; i < what.Parameters.Count && said < 0; i++) if (what.Parameters[i].ParameterType.FullName == "System.Type[]") said = i + (what.HasThis ? 1 : 0);
        if (said >= 0) types = a[said];
        if (types != null && types.Kind == Value.Is.Null) types = null;
        if (types != null && (types.Kind != Value.Is.List || types.Items.Any(t => t.Kind != Value.Is.Type))) { Problem(where, "nobody can tell which arguments " + text.Each().First().Text + " has here"); return null; }

        var found = new List<Value>();
        foreach (var n in text.Each())
        {
            if (whole) { var t = ByName(n.Text); if (t == null) Problem(where, "the game has no type " + n.Text); else { Note(Name(t)); found.Add(Value.TypeOf(t)); } continue; }
            foreach (var t in a[0].Each())
            {
                string wrong; var member = Find(t.Type, n.Text, name, types == null ? null : types.Items.Select(i => i.Type).ToArray(), harmony, out wrong);
                if (wrong != null) Problem(where, wrong);
                if (member == null) continue;
                Note(Name(t.Type) + "." + n.Text + (types == null ? "" : "(" + string.Join(", ", types.Items.Select(i => Name(i.Type)).ToArray()) + ")"));
                found.Add(member);
            }
        }
        return found.Count == 0 ? null : Value.AnyOf(found);
    }

    void Note(string name) { if (mReport) mNames.Add(name); }

    TypeDefinition ByName(string name)
    {
        name = name.Replace('+', '/');
        foreach (var reference in mOurs.AssemblyReferences)
        {
            AssemblyDefinition assembly;
            try { assembly = mOurs.AssemblyResolver.Resolve(reference); } catch (AssemblyResolutionException) { continue; }
            var t = assembly.MainModule.GetType(name) ?? assembly.MainModule.Types.FirstOrDefault(x => x.Name == name);
            if (t != null) return t;
        }
        // Not one that the mod is built against: any other DLL of the game.
        foreach (var folder in ((DefaultAssemblyResolver)mOurs.AssemblyResolver).GetSearchDirectories())
            foreach (var file in Directory.GetFiles(folder, "*.dll"))
            {
                try { var t = ModuleDefinition.ReadModule(file, new ReaderParameters { AssemblyResolver = mOurs.AssemblyResolver }).GetType(name); if (t != null) return t; }
                catch (BadImageFormatException) { }   // not a .NET one
            }
        return null;
    }

    static IEnumerable<TypeDefinition> Up(TypeReference type) { for (var t = type.Resolve(); t != null; t = t.BaseType == null ? null : t.BaseType.Resolve()) yield return t; }

    static string Arguments(MethodReference m) { return string.Join(", ", m.Parameters.Select(p => p.ParameterType.FullName).ToArray()); }

    // kind is the name of the method that does the looking. harmony: it also looks for private ones in the classes below.
    Value Find(TypeReference type, string name, string kind, TypeReference[] types, bool harmony, out string wrong)
    {
        wrong = null;
        var full = Name(type) + "." + name;
        if (type.Resolve() == null) { wrong = "the type of " + full + " can't be found"; return null; }
        var up = Up(type).Take(kind.StartsWith("Declared") ? 1 : 100).ToArray();
        if (kind.EndsWith("Field"))
        {
            var f = up.SelectMany((t, i) => t.Fields.Where(x => x.Name == name && (harmony || i == 0 || !x.IsPrivate))).FirstOrDefault();
            if (f == null) { wrong = "the game has no field " + full; return null; }
            return Value.Of(f);
        }
        if (kind.Contains("Property"))
        {
            var p = up.SelectMany(t => t.Properties.Where(x => x.Name == name)).FirstOrDefault();
            if (p == null) { wrong = "the game has no property " + full; return null; }
            if (kind.EndsWith("Getter") || kind.EndsWith("Setter"))
            {
                var m = kind.EndsWith("Getter") ? p.GetMethod : p.SetMethod;
                if (m == null) { wrong = "the property " + full + " can't be " + (kind.EndsWith("Getter") ? "read" : "set"); return null; }
                return Value.Of(m);
            }
            return Value.Of(p);
        }
        if (kind == "Inner" || kind == "GetNestedType")
        {
            var t = up.SelectMany(x => x.NestedTypes.Where(n => n.Name == name)).FirstOrDefault();
            if (t == null) { wrong = "the game has no type " + full; return null; }
            return Value.TypeOf(t);
        }
        // Methods and constructors. The same arguments again further down: that one is hidden by the first.
        var all = new List<MethodDefinition>();
        for (var i = 0; i < up.Length && !(name == ".ctor" && i > 0); i++)
            foreach (var m in up[i].Methods.Where(x => x.Name == name && !(name == ".ctor" && x.IsStatic)))
                if (all.All(x => Arguments(x) != Arguments(m)) && (i == 0 || !m.IsPrivate || (harmony && all.Count == 0))) all.Add(m);
        if (all.Count == 0) { wrong = "the game has no " + (name == ".ctor" ? "constructor of " + Name(type) : "method " + full); return null; }
        if (types == null && name != ".ctor")
        {
            if (all.Count == 1) return Value.Of(all[0]);
            wrong = "the game has " + all.Count + " methods " + full + ": say which one, by the types of its arguments (" + string.Join(" / ", all.Select(Arguments).ToArray()) + ")";
            var plain = all.FirstOrDefault(m => m.Parameters.Count == 0);   // the one that Harmony takes then
            return plain == null ? null : Value.Of(plain);
        }
        var want = string.Join(", ", (types ?? new TypeReference[0]).Select(t => t.FullName).ToArray());
        var fits = all.FirstOrDefault(m => Arguments(m) == want);
        if (fits == null) { wrong = "the game has " + (name == ".ctor" ? "a constructor of " + Name(type) : "a method " + full) + ", but not with (" + want + "). It has: " + string.Join(" / ", all.Select(m => "(" + Arguments(m) + ")").ToArray()); return null; }
        return Value.Of(fits);
    }

    // Private<Player, int>("mField"), and Private<int>(a type that the game keeps to itself, "mField"), whose field may be more than it is read as.
    Value Private(GenericInstanceType our, MethodDefinition where, Value[] a, ref bool depends)
    {
        var name = a[a.Length - 1]; var exact = our.GenericArguments.Count == 2; var type = our.GenericArguments[our.GenericArguments.Count - 1];
        if (!Readable(name, Value.Is.Text) || (!exact && (!Readable(a[0], Value.Is.Type) || a[0].Kind == Value.Is.OneOf))) { if (a.Any(v => v.Each().Any(e => e.FromCaller))) depends = true; else Problem(where, "nobody can tell which name a Private<> looks up here"); return null; }
        var owner = exact ? our.GenericArguments[0] : a[0].Type;
        foreach (var n in name.Each())
        {
            string wrong; var found = Find(owner, n.Text, "Field", null, true, out wrong);
            if (wrong != null) { Problem(where, wrong); continue; }
            var is_ = ((FieldDefinition)found.Member).FieldType;
            if (exact ? !is_.ContainsGenericParameter && is_.FullName != type.FullName : !Holds(type, is_)) { Problem(where, "the field " + Name(owner) + "." + n.Text + " is a " + is_.FullName + ", not a " + type.FullName); continue; }
            Note(Name(owner) + "." + n.Text);
        }
        return null;
    }

    // ---- Patches

    void Patch(MethodDefinition where, Value[] a, ref bool depends)
    {
        // a: harmony, the target, before, after, rewriting, always after, and one that nobody uses.
        if (a[1] == null || a[1].Kind == Value.Is.Unknown || !Readable(a[1], Value.Is.Member)) { if (a.Skip(1).Any(v => v.FromCaller)) depends = true; else if (!Reported(where)) Problem(where, "nobody can tell what is patched here"); return; }
        var kinds = new[] { "before", "after", "rewrites", "always after" };
        foreach (var target in a[1].Each())
            for (var i = 0; i < 4 && i + 2 < a.Length; i++)
            {
                var with = a[i + 2];
                if (with.Kind == Value.Is.Null) continue;
                if (with.Kind != Value.Is.Thing) { if (with.FromCaller) depends = true; else Problem(where, "nobody can tell which of our methods patches " + target.Member.Name); continue; }
                Value priority; with.Fields.TryGetValue("priority", out priority);
                OnePatch(where, (MethodDefinition)target.Member, kinds[i], with.Fields["type"], with.Fields["name"], priority == null ? -1 : priority.Number, ref depends);
            }
    }

    // The class whose patches a PatchSet takes. One that came in as an argument is for the class of the method that got it: Plugin.Hook makes it so, and Do looks at the others.
    static Value Ours(Value set, MethodDefinition where) { return set.Kind == Value.Is.Thing ? set.Fields["ours"] : Value.TypeOf(Written(where.DeclaringType)); }

    // PatchSet.Add
    void Add(MethodDefinition where, MethodDefinition add, Value[] a, ref bool depends)
    {
        Func<string, Value> given = name => { var p = add.Parameters.Single(x => x.Name == name); return a[p.Index + 1]; };
        var type = given("type"); var method = given("method"); var takes = given("takes");
        if (!Readable(type, Value.Is.Type) || !Readable(method, Value.Is.Text)) { if (type.FromCaller || method.FromCaller) depends = true; else Problem(where, "nobody can tell what is patched here"); return; }
        if (takes.Kind == Value.Is.Null) takes = null;
        else if (takes.Kind != Value.Is.List || takes.Items.Any(t => t.Kind != Value.Is.Type)) { Problem(where, "nobody can tell which arguments " + method.Each().First().Text + " has here"); return; }
        var ours = Ours(a[0], where);
        var outermost = given("outermost").Number == 1; var any = false;
        foreach (var t in type.Each()) foreach (var n in method.Each())
        {
            string wrong; var target = Find(t.Type, n.Text, given("declared").Number == 1 ? "DeclaredMethod" : "Method", takes == null ? null : takes.Items.Select(i => i.Type).ToArray(), true, out wrong);
            if (wrong != null) Problem(where, wrong);
            if (target == null) continue;
            Note(Name(t.Type) + "." + n.Text + (takes == null ? "" : "(" + string.Join(", ", takes.Items.Select(i => Name(i.Type)).ToArray()) + ")"));
            foreach (var kind in new[] { new[] { "before", "before" }, new[] { "after", "after" }, new[] { "rewrite", "rewrites" }, new[] { "always", "always after" } })
            {
                var with = given(kind[0]);
                if (with.Kind == Value.Is.Null) continue;
                any = true;
                OnePatch(where, (MethodDefinition)target.Member, kind[1], ours, with, !outermost ? -1 : kind[0] == "before" ? 800 : kind[0] == "rewrite" ? 400 : 0, ref depends);
            }
            if (!any) Problem(where, "adds " + Name(t.Type) + "." + n.Text + ", but nothing to patch it with");
        }
    }

    // A target that isn't there has been named already.
    bool Reported(MethodDefinition where) { return mProblems.Any(p => p.StartsWith(Name(where) + ": the game has")); }

    void OnePatch(MethodDefinition where, MethodDefinition target, string kind, Value type, Value name, int priority, ref bool depends)
    {
        if (type == null || name == null || !Readable(type, Value.Is.Type) || !Readable(name, Value.Is.Text)) { if ((type != null && type.FromCaller) || (name != null && name.FromCaller)) depends = true; else Problem(where, "nobody can tell which of our methods patches " + target.Name); return; }
        foreach (var n in name.Each())
        {
            var full = Name(target.DeclaringType) + "." + target.Name;
            var ours = type.Type.Resolve().Methods.Where(m => m.Name == n.Text).ToArray();
            if (ours.Length != 1) { Problem(where, "the patch " + Name(type.Type) + "." + n.Text + " on " + full + (ours.Length == 0 ? " doesn't exist" : " exists " + ours.Length + " times")); continue; }
            var wrong = Misfit(target, ours[0], kind);
            if (wrong != null) { Problem(where, "the patch " + Name(ours[0]) + " doesn't fit " + full + "(" + Arguments(target) + "): " + wrong); continue; }
            var early = Early(target);
            if (early != null) { Problem(where, "the patch " + Name(ours[0]) + " on " + full + " would stop the game at its start: " + early + ". Patch the methods that call it instead"); continue; }
            if (mReport) mPatches.Add(full + "(" + string.Join(", ", target.Parameters.Select(p => Name(p.ParameterType)).ToArray()) + ")  " + kind + "  " + Name(ours[0]) + (priority >= 0 ? "  priority " + priority : ""));
        }
    }

    // ---- A patch that comes too early

    // To patch a method, Harmony has it compiled, and the game's Mono then runs the static constructor of its class, and those of the classes whose static fields it uses. We patch at the start, when
    // the game hasn't read its options yet. A constructor that asks for them fails, its class is broken until the game is closed, and the main menu never comes (26 December 2026).
    // Not seen: what is only reached through an interface, an override or a delegate.
    const string Options = "BBI.Unity.Game.LynxUserOptions", Asks = "get_ConfigStore";
    MethodDefinition mAsks;
    readonly Dictionary<string, string> mEarly = new Dictionary<string, string>();   // each class, and by which way its static constructor comes to the options

    string Early(MethodDefinition target)
    {
        if (mAsks == null)
        {
            var options = ByName(Options); mAsks = options == null ? null : options.Methods.FirstOrDefault(m => m.Name == Asks);
            if (mAsks == null) return "the game has no " + Options + "." + Asks + " any more, so tools\\NameCheck.cs can't tell what comes too early";
        }
        return new[] { target.DeclaringType }.Concat(Fields(target).Where(t => t.IsBeforeFieldInit)).Select(Way).FirstOrDefault(w => w != null);
    }

    static MethodDefinition Starts(TypeDefinition type) { return type.Methods.FirstOrDefault(m => m.IsConstructor && m.IsStatic && m.HasBody); }

    // The classes whose static fields a method uses.
    static IEnumerable<TypeDefinition> Fields(MethodDefinition m)
    {
        return m.Body.Instructions.Where(i => i.OpCode.Code == Code.Ldsfld || i.OpCode.Code == Code.Stsfld || i.OpCode.Code == Code.Ldsflda).Select(i => ((FieldReference)i.Operand).DeclaringType.Resolve()).Where(t => t != null);
    }

    string Way(TypeDefinition type)
    {
        string known; if (mEarly.TryGetValue(type.FullName, out known)) return known;
        var first = Starts(type); if (first == null) return mEarly[type.FullName] = null;
        var from = new Dictionary<MethodDefinition, MethodDefinition> { { first, null } }; var todo = new Queue<MethodDefinition>(); todo.Enqueue(first);
        while (todo.Count > 0)
        {
            var m = todo.Dequeue();
            if (m == mAsks)
            {
                var way = new List<string>(); for (var at = m; at != null; at = from[at]) way.Insert(0, Name(at.DeclaringType) + (at.Name == ".cctor" ? "'s static constructor" : "." + at.Name));
                return mEarly[type.FullName] = "that runs " + string.Join(", then ", way.ToArray()) + ", and the game has no options yet";
            }
            var called = m.Body.Instructions.Where(i => i.OpCode.Code == Code.Call || i.OpCode.Code == Code.Callvirt || i.OpCode.Code == Code.Newobj).Select(i => (MethodReference)i.Operand).Where(c => Can(c.DeclaringType)).Select(c => c.Resolve()).Where(c => c != null).ToArray();
            var next = called.Concat(called.Select(c => c.DeclaringType).Concat(Fields(m)).Select(Starts));
            foreach (var n in next) if (n != null && n.HasBody && !from.ContainsKey(n)) { from[n] = m; todo.Enqueue(n); }
        }
        return mEarly[type.FullName] = null;
    }

    // Only the DLL that has the options, and those that are built on it, can ask for them.
    bool Can(TypeReference type)
    {
        var there = type.Resolve(); var home = mAsks.Module.Assembly.Name.Name;
        return there != null && (there.Module.Assembly.Name.Name == home || there.Module.AssemblyReferences.Any(r => r.Name == home));
    }

    static TypeReference Plain(TypeReference t) { return t.IsByReference ? ((ByReferenceType)t).ElementType : t; }

    static bool Holds(TypeReference ours, TypeReference theirs)
    {
        ours = Plain(ours); theirs = Plain(theirs);
        if (ours.FullName == theirs.FullName || ours.FullName == "System.Object") return true;
        for (var t = theirs.Resolve(); t != null; t = t.BaseType == null ? null : t.BaseType.Resolve()) if (t.FullName == ours.FullName || t.Interfaces.Any(i => i.InterfaceType.FullName == ours.FullName)) return true;
        return false;
    }

    // What Harmony would only find out in the game: an argument that the game's method doesn't have, or one of another type.
    static string Misfit(MethodDefinition target, MethodDefinition ours, string kind)
    {
        if (!ours.IsStatic) return "it isn't static";
        if (!target.HasBody) return "the game's method has no code of its own to patch";
        if (kind == "rewrites") return null;
        if (kind == "before" && ours.ReturnType.FullName != "System.Boolean" && ours.ReturnType.FullName != "System.Void") return "it returns something else than whether to go on";
        foreach (var p in ours.Parameters)
        {
            TypeReference theirs = null;
            if (p.Name == "__instance") { if (target.IsStatic) return "the game's method is static, so there is no __instance"; theirs = target.DeclaringType; }
            else if (p.Name == "__result") { if (target.ReturnType.FullName == "System.Void") return "the game's method returns nothing, so there is no __result"; theirs = target.ReturnType; }
            else if (p.Name == "__state" || p.Name == "__originalMethod" || p.Name == "__args" || p.Name == "__runOriginal" || p.Name == "__exception") continue;
            else if (p.Name.StartsWith("___")) { var f = Up(target.DeclaringType).SelectMany(t => t.Fields).FirstOrDefault(x => x.Name == p.Name.Substring(3)); if (f == null) return "there is no field " + p.Name.Substring(3); theirs = f.FieldType; }
            else if (Regex.IsMatch(p.Name, "^__\\d+$")) { var n = int.Parse(p.Name.Substring(2)); if (n >= target.Parameters.Count) return "the game's method has only " + target.Parameters.Count + " arguments, so there is no " + p.Name; theirs = target.Parameters[n].ParameterType; }
            else { var t = target.Parameters.FirstOrDefault(x => x.Name == p.Name); if (t == null) return "the game's method has no argument " + p.Name; theirs = t.ParameterType; }
            if (!Holds(p.ParameterType, theirs)) return p.Name + " is a " + theirs.FullName + ", not a " + p.ParameterType.FullName;
        }
        return null;
    }
}
