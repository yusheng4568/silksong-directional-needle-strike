using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class MergeDnsPanel {
    static readonly string[] Settings = { "Enabled", "EnableUp", "EnableDown", "DownRequiresAir", "VerboseLogging", "ShowOnScreenText" };
    static void Need(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static void Prepend(MethodDefinition m, params Instruction[] prefix) {
        var il = m.Body.GetILProcessor(); var first = m.Body.Instructions[0];
        foreach (var i in prefix) il.InsertBefore(first, i);
    }
    static Instruction[] DebugGuard(MethodDefinition shouldWrite) {
        var proceed = Instruction.Create(OpCodes.Nop);
        return new[] { Instruction.Create(OpCodes.Call, shouldWrite), Instruction.Create(OpCodes.Brtrue, proceed), Instruction.Create(OpCodes.Ret), proceed };
    }
    static int AddHunterAlignment(MethodDefinition clone) {
        var code = clone.Body.Instructions;
        var originalGate = code.Single(i => i.Offset == 0x00fe);
        var rotateOrigin = code.Single(i => i.Offset == 0x013d);
        var compare = originalGate.Next.Next.Operand as MethodReference;
        Need(originalGate.OpCode == OpCodes.Ldarg_2 && (string)originalGate.Next.Operand == "Down" &&
            rotateOrigin.OpCode == OpCodes.Ldarg_2 && (string)rotateOrigin.Next.Operand == "Up" &&
            compare != null && compare.FullName == "System.Boolean System.String::op_Equality(System.String,System.String)" &&
            clone.Body.Variables[3].VariableType.FullName == "System.String", "Hunter offset anchors not found");
        var index = code.IndexOf(originalGate);
        var il = clone.Body.GetILProcessor();
        foreach (var i in new[] {
            Instruction.Create(OpCodes.Ldloc_3), Instruction.Create(OpCodes.Ldstr, "Default"), Instruction.Create(OpCodes.Call, compare), Instruction.Create(OpCodes.Brfalse, originalGate),
            Instruction.Create(OpCodes.Ldarg_2), Instruction.Create(OpCodes.Ldstr, "Up"), Instruction.Create(OpCodes.Call, compare), Instruction.Create(OpCodes.Brtrue, rotateOrigin)
        }) il.InsertBefore(originalGate, i);
        return index;
    }
    static string Stamp(MethodDefinition m, int prefix = 0, string replace = null, int skip = -1, int skipCount = 0) {
        var b = m.Body;
        var kept = b.Instructions.Skip(prefix).Where((i, k) => k < skip || k >= skip + skipCount).ToList();
        Func<Instruction, int> index = i => i == null ? -1 : kept.IndexOf(i);
        var insns = kept.Select(i => {
            var x = i.Operand;
            var operand = x is Instruction ? index((Instruction)x).ToString() :
                x is Instruction[] ? string.Join(",", ((Instruction[])x).Select(index)) : Convert.ToString(x);
            if (replace != null && operand == "Log every charged-slash fetch to LogOutput.log and to DirectionalNeedleStrike-debug.txt.") operand = replace;
            return i.OpCode.Code + "|" + operand;
        });
        var handlers = b.ExceptionHandlers.Select(h => string.Join("|", h.HandlerType, h.CatchType,
            index(h.TryStart), index(h.TryEnd), index(h.HandlerStart), index(h.HandlerEnd), index(h.FilterStart)));
        return string.Join("\n", insns.Concat(handlers));
    }
    static IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> types) {
        foreach (var t in types) { yield return t; foreach (var n in All(t.NestedTypes)) yield return n; }
    }
    static void Main(string[] args) {
        var resolver = new DefaultAssemblyResolver();
        foreach (var dir in args.Skip(3)) resolver.AddSearchDirectory(dir);
        var reader = new ReaderParameters { AssemblyResolver = resolver };
        using (var asm = AssemblyDefinition.ReadAssembly(args[0], reader))
        using (var addon = AssemblyDefinition.ReadAssembly(args[1], reader)) {
            var mod = asm.MainModule;
            var plugin = mod.Types.Single(t => t.FullName == "DirectionalNeedleStrike.DirectionalNeedleStrikePlugin");
            var panel = addon.MainModule.Types.Single(t => t.FullName == "DirectionalNeedleStrike.DnsSettingsPanel");
            Need(panel.NestedTypes.Count == 0 && panel.Properties.Count == 0 && panel.Events.Count == 0, "Unexpected helper structure");
            var copy = new TypeDefinition(panel.Namespace, panel.Name, panel.Attributes, mod.TypeSystem.Object);
            mod.Types.Add(copy);
            var fields = panel.Fields.ToDictionary(f => f.FullName, f => {
                Need(f.InitialValue == null || f.InitialValue.Length == 0, "Unsupported field initializer");
                var n = new FieldDefinition(f.Name, f.Attributes, mod.ImportReference(f.FieldType));
                if (f.HasConstant) n.Constant = f.Constant;
                copy.Fields.Add(n); return n;
            });
            var methods = panel.Methods.ToDictionary(m => m.FullName, m => {
                Need(m.IsStatic && !m.HasGenericParameters && !m.Body.HasExceptionHandlers, "Unexpected helper method shape");
                var n = new MethodDefinition(m.Name, m.Attributes, mod.ImportReference(m.ReturnType));
                foreach (var p in m.Parameters) n.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, mod.ImportReference(p.ParameterType)));
                copy.Methods.Add(n); return n;
            });
            foreach (var m in panel.Methods) {
                var n = methods[m.FullName]; var old = m.Body; var body = n.Body;
                body.InitLocals = old.InitLocals;
                foreach (var v in old.Variables) body.Variables.Add(new VariableDefinition(mod.ImportReference(v.VariableType)));
                var il = body.GetILProcessor();
                var instructions = old.Instructions.ToDictionary(i => i, i => Instruction.Create(OpCodes.Nop));
                foreach (var i in old.Instructions) {
                    var ni = instructions[i]; ni.OpCode = i.OpCode;
                    var o = i.Operand;
                    if (o is Instruction) o = instructions[(Instruction)o];
                    else if (o is Instruction[]) o = ((Instruction[])o).Select(x => instructions[x]).ToArray();
                    else if (o is VariableDefinition) o = body.Variables[((VariableDefinition)o).Index];
                    else if (o is ParameterDefinition) o = n.Parameters[((ParameterDefinition)o).Index];
                    else if (o is MethodReference) {
                        var r = (MethodReference)o;
                        o = r.DeclaringType.FullName == panel.FullName ? methods[r.FullName] : mod.ImportReference(r);
                    } else if (o is FieldReference) {
                        var r = (FieldReference)o;
                        o = r.DeclaringType.FullName == panel.FullName ? fields[r.FullName] : mod.ImportReference(r);
                    } else if (o is TypeReference) o = mod.ImportReference((TypeReference)o);
                    ni.Operand = o; il.Append(ni);
                }
            }
            Func<string, MethodDefinition> original = name => plugin.Methods.Single(m => m.Name == name);
            Func<string, MethodDefinition> helper = name => copy.Methods.Single(m => m.Name == name);
            var awake = original("Awake");
            var write = original("WriteDebug");
            var draw = original("DrawConfigPanel");
            var config = awake.Body.Instructions.Select(i => i.Operand).OfType<MethodReference>().First(r => r.Name == "get_Config");
            Prepend(awake, Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Call, config), Instruction.Create(OpCodes.Call, helper("Bind")));
            const string description = "Log detailed combat diagnostics to BepInEx LogOutput.log. Debug file output has a separate switch.";
            awake.Body.Instructions.Single(i => (i.Operand as string) == "Log every charged-slash fetch to LogOutput.log and to DirectionalNeedleStrike-debug.txt.").Operand = description;
            // Fall through into the original try block; do not branch directly into it.
            var shouldWrite = helper("ShouldWriteDebug");
            Prepend(write, DebugGuard(shouldWrite));
            var checkPatch = original("CheckPatch");
            Prepend(checkPatch, DebugGuard(shouldWrite));
            var update = original("Update");
            var hotkey = update.Body.Instructions[1];
            Need(hotkey.OpCode == OpCodes.Call && ((MethodReference)hotkey.Operand).Name == "CheckConfigHotkey", "Hotkey hook not found");
            var heartbeat = hotkey.Next;
            var updateIl = update.Body.GetILProcessor();
            foreach (var i in DebugGuard(shouldWrite)) updateIl.InsertBefore(heartbeat, i);
            var close = original("CloseConfigPanel");
            Prepend(close, Instruction.Create(OpCodes.Call, helper("SavePosition")));
            draw.Body = new MethodBody(draw);
            var drawIl = draw.Body.GetILProcessor(); var ret = Instruction.Create(OpCodes.Ret);
            drawIl.Emit(OpCodes.Ldarg_0);
            drawIl.Emit(OpCodes.Ldfld, plugin.Fields.Single(f => f.Name == "_showConfig"));
            drawIl.Emit(OpCodes.Brfalse, ret);
            foreach (var name in Settings) drawIl.Emit(OpCodes.Ldsfld, plugin.Fields.Single(f => f.Name == name));
            drawIl.Emit(OpCodes.Call, helper("Draw"));
            drawIl.Emit(OpCodes.Brfalse, ret);
            drawIl.Emit(OpCodes.Ldarg_0);
            drawIl.Emit(OpCodes.Call, original("CloseConfigPanel"));
            drawIl.Append(ret);
            var clone = original("GetDirectionalClone");
            var hunterIndex = AddHunterAlignment(clone);
            asm.Write(args[2]);

            using (var before = AssemblyDefinition.ReadAssembly(args[0], reader))
            using (var after = AssemblyDefinition.ReadAssembly(args[2], reader)) {
                Need(before.Name.FullName == after.Name.FullName, "Assembly identity changed");
                Need(!after.MainModule.AssemblyReferences.Any(r => r.Name == addon.Name.Name), "Helper DLL dependency leaked");
                var originals = All(before.MainModule.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).ToList();
                var updated = All(after.MainModule.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).ToDictionary(m => m.FullName);
                foreach (var m in originals) {
                    var n = updated[m.FullName];
                    if (m.FullName == draw.FullName) continue;
                    if (m.FullName == clone.FullName) {
                        Need(Stamp(m) == Stamp(n, skip: hunterIndex, skipCount: 8), "Unintended clone changes");
                        var body = n.Body.Instructions;
                        Need((string)body[hunterIndex+1].Operand == "Default" && (string)body[hunterIndex+5].Operand == "Up" &&
                            body.IndexOf((Instruction)body[hunterIndex+3].Operand) == hunterIndex+8 &&
                            (string)((Instruction)body[hunterIndex+7].Operand).Next.Operand == "Up", "Hunter gate did not round-trip");
                        continue;
                    }
                    var prefix = m.FullName == awake.FullName ? 3 : m.FullName == write.FullName || m.FullName == checkPatch.FullName ? 4
                        : m.FullName == close.FullName ? 1 : 0;
                    if (m.FullName == update.FullName) {
                        for (var i = 0; i < 2; i++) Need(m.Body.Instructions[i].ToString() == n.Body.Instructions[i].ToString(), "Hotkey prefix changed");
                        Need(Stamp(m, 2) == Stamp(n, 6), "Heartbeat body changed");
                        continue;
                    }
                    Need(Stamp(m, 0, prefix == 3 ? description : null) == Stamp(n, prefix), "Unexpected original IL change in " + m.FullName);
                }
                foreach (var m in updated.Values.Where(m => m.DeclaringType.FullName == copy.FullName || m.FullName == draw.FullName || m.FullName == awake.FullName || m.FullName == write.FullName || m.FullName == update.FullName || m.FullName == checkPatch.FullName || m.FullName == close.FullName || m.FullName == clone.FullName))
                    foreach (var i in m.Body.Instructions) {
                        var r = i.Operand as MethodReference;
                        if (r != null) Need(r.Resolve() != null, "Unresolved method " + r.FullName);
                        var f = i.Operand as FieldReference;
                        if (f != null) Need(f.Resolve() != null, "Unresolved field " + f.FullName);
                        var t = i.Operand as TypeReference;
                        if (t != null) Need(t.Resolve() != null, "Unresolved type " + t.FullName);
                    }
                Console.WriteLine("PASS: {0} method bodies compared; configuration UI, debug safeguards and Hunter upward-origin fix verified. Helper references resolve.", originals.Count);
            }
        }
    }
}
