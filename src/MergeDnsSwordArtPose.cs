using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class MergeDnsSwordArtPose
{
    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static IEnumerable<TypeDefinition> Types(IEnumerable<TypeDefinition> roots)
    {
        foreach (var t in roots)
        {
            yield return t;
            foreach (var n in Types(t.NestedTypes)) yield return n;
        }
    }

    private static string BodyStamp(MethodDefinition method, Func<Instruction, bool> keep)
    {
        var body = method.Body;
        var list = body.Instructions.Where(keep).ToList();
        Func<Instruction, int> index = i => i == null ? -1 : list.IndexOf(i);
        var ops = list.Select(i => {
            var value = i.Operand;
            var opcode = i.OpCode.OperandType == OperandType.ShortInlineBrTarget ? i.OpCode.Name.Substring(0, i.OpCode.Name.Length - 2) : i.OpCode.Name;
            return opcode + "|" + (value is Instruction ? index((Instruction)value).ToString() :
                value is Instruction[] ? string.Join(",", ((Instruction[])value).Select(index)) : Convert.ToString(value));
        });
        var handlers = body.ExceptionHandlers.Select(h => string.Join("|", h.HandlerType, h.CatchType,
            index(h.TryStart), index(h.TryEnd), index(h.HandlerStart), index(h.HandlerEnd), index(h.FilterStart)));
        return string.Join("\n", ops.Concat(handlers));
    }

    private static TypeDefinition Merge(ModuleDefinition mod, TypeDefinition source)
    {
        Require(source.NestedTypes.Count == 0 && source.Properties.Count == 0 && source.Events.Count == 0, "Unsupported helper shape");
        var target = new TypeDefinition(source.Namespace, source.Name, source.Attributes, mod.TypeSystem.Object);
        mod.Types.Add(target);
        var fields = source.Fields.ToDictionary(f => f.FullName, f => {
            Require(f.IsStatic && f.InitialValue.Length == 0, "Unsupported helper field");
            var added = new FieldDefinition(f.Name, f.Attributes, mod.ImportReference(f.FieldType));
            target.Fields.Add(added);
            return added;
        });
        var methods = source.Methods.ToDictionary(m => m.FullName, m => {
            Require(m.IsStatic && !m.HasGenericParameters, "Unsupported helper method");
            var added = new MethodDefinition(m.Name, m.Attributes, mod.ImportReference(m.ReturnType));
            foreach (var p in m.Parameters) added.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, mod.ImportReference(p.ParameterType)));
            target.Methods.Add(added);
            return added;
        });
        foreach (var m in source.Methods)
        {
            var added = methods[m.FullName];
            var src = m.Body;
            var dst = added.Body;
            dst.InitLocals = src.InitLocals;
            foreach (var v in src.Variables) dst.Variables.Add(new VariableDefinition(mod.ImportReference(v.VariableType)));
            var map = src.Instructions.ToDictionary(i => i, i => Instruction.Create(OpCodes.Nop));
            Func<Instruction, Instruction> at = i => i == null ? null : map[i];
            foreach (var i in src.Instructions)
            {
                var o = i.Operand;
                var method = o as MethodReference;
                var field = o as FieldReference;
                if (o is Instruction) o = at((Instruction)o);
                else if (o is Instruction[]) o = ((Instruction[])o).Select(at).ToArray();
                else if (o is VariableDefinition) o = dst.Variables[((VariableDefinition)o).Index];
                else if (o is ParameterDefinition) o = added.Parameters[((ParameterDefinition)o).Index];
                else if (method != null) o = method.DeclaringType.FullName == source.FullName ? methods[method.FullName] : mod.ImportReference(method);
                else if (field != null) o = field.DeclaringType.FullName == source.FullName ? fields[field.FullName] : mod.ImportReference(field);
                else if (o is TypeReference) o = mod.ImportReference((TypeReference)o);
                map[i].OpCode = i.OpCode;
                map[i].Operand = o;
                dst.Instructions.Add(map[i]);
            }
            foreach (var h in src.ExceptionHandlers)
                dst.ExceptionHandlers.Add(new ExceptionHandler(h.HandlerType) {
                    TryStart = at(h.TryStart), TryEnd = at(h.TryEnd), HandlerStart = at(h.HandlerStart),
                    HandlerEnd = at(h.HandlerEnd), FilterStart = at(h.FilterStart),
                    CatchType = h.CatchType == null ? null : mod.ImportReference(h.CatchType)
                });
        }
        return target;
    }

    private static OpCode LongBranch(OpCode code)
    {
        string name = code.Name.Substring(0, code.Name.Length - 2);
        return typeof(OpCodes).GetFields().Where(f => f.FieldType == typeof(OpCode))
            .Select(f => (OpCode)f.GetValue(null)).Single(o => o.Name == name);
    }

    public static void Main(string[] args)
    {
        Require(args.Length >= 5, "Usage: merge BASE HELPER OUTPUT MANAGED BEPINEX_CORE");
        using (var resolver = new DefaultAssemblyResolver())
        {
            foreach (var p in args.Skip(3)) resolver.AddSearchDirectory(p);
            var reader = new ReaderParameters { AssemblyResolver = resolver };
            using (var baseline = AssemblyDefinition.ReadAssembly(args[0], reader))
            using (var mod = AssemblyDefinition.ReadAssembly(args[0], reader))
            using (var helper = AssemblyDefinition.ReadAssembly(args[1], reader))
            {
                var main = mod.MainModule;
                var plugin = main.GetType("DirectionalNeedleStrike.DirectionalNeedleStrikePlugin");
                var visual = Merge(main, helper.MainModule.GetType("DirectionalNeedleStrike.DnsSwordArtPose"));
                Func<string, MethodDefinition> pose = name => visual.Methods.Single(m => m.Name == name);
                Func<string, MethodDefinition> entry = name => plugin.Methods.Single(m => m.Name == name);
                Func<string, string, MethodDefinition> nested = (type, method) => plugin.NestedTypes.Single(t => t.Name == type).Methods.Single(m => m.Name == method);
                var edits = new Dictionary<string, int>();
                Action<MethodDefinition, Instruction, Instruction[]> insert = (m, anchor, ops) => {
                    Require(!edits.ContainsKey(m.FullName), "Duplicate hook");
                    Require(!m.Body.Instructions.Any(i => i.Operand == anchor || (i.Operand is Instruction[] && ((Instruction[])i.Operand).Contains(anchor))), "Hook anchor is a jump target: " + m.FullName);
                    int start = m.Body.Instructions.IndexOf(anchor);
                    foreach (var op in ops) m.Body.GetILProcessor().InsertBefore(anchor, op);
                    edits.Add(m.FullName, start * 100 + ops.Length);
                };
                var record = nested("RecordDirectionAction", "OnEnter");
                var clear = nested("ClearDirectionAction", "OnEnter");
                foreach (var action in new[] { record, clear })
                    insert(action, action.Body.Instructions[0], new[] { Instruction.Create(OpCodes.Call, pose("End")) });

                var get = nested("GetHeroAttackObject_GetGameObject_Patch", "Postfix");
                var redirect = nested("ChargeSlashRedirectAction", "OnEnter");
                var getFsm = (MethodReference)redirect.Body.Instructions.First(i => i.Operand is MethodReference && ((MethodReference)i.Operand).Name == "get_Fsm").Operand;
                foreach (var m in new[] { get, redirect })
                {
                    bool fetch = m == get;
                    var anchor = (fetch ? m.Body.Instructions.Single(i => i.OpCode == OpCodes.Stind_Ref) : m.Body.Instructions.Single(i => i.Operand is MethodReference && ((MethodReference)i.Operand).FullName == "System.Void HutongGames.PlayMaker.FsmGameObject::set_Value(UnityEngine.GameObject)")).Next;
                    var direction = m.Body.Variables[fetch ? 2 : 3];
                    Require(direction.VariableType.FullName == "System.String", "Missing selected direction");
                    insert(m, anchor, new[] { Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Call, getFsm),
                        Instruction.Create(OpCodes.Ldloc_S, direction), Instruction.Create(OpCodes.Call, pose("Begin")) });
                }

                var enabled = plugin.Fields.Single(f => f.Name == "Enabled");
                var enabledValue = (MethodReference)get.Body.Instructions.First(i => i.OpCode == OpCodes.Ldsfld && (i.Operand as FieldReference).Name == enabled.Name).Next.Operand;
                var late = entry("LateUpdate");
                insert(late, late.Body.Instructions[0], new[] { Instruction.Create(OpCodes.Ldsfld, enabled),
                    Instruction.Create(OpCodes.Callvirt, enabledValue), Instruction.Create(OpCodes.Call, pose("Tick")) });
                var destroy = entry("OnDestroy");
                insert(destroy, destroy.Body.Instructions[0], new[] { Instruction.Create(OpCodes.Call, pose("Dispose")) });
                foreach (var m in new[] { get, redirect })
                    foreach (var i in m.Body.Instructions)
                        if (i.OpCode.OperandType == OperandType.ShortInlineBrTarget)
                            i.OpCode = LongBranch(i.OpCode);
                mod.Write(args[2]);

                using (var saved = AssemblyDefinition.ReadAssembly(args[2], reader))
                {
                    Require(saved.Name.FullName == baseline.Name.FullName, "Assembly identity changed");
                    Require(!saved.MainModule.AssemblyReferences.Any(r => r.Name == helper.Name.Name), "Helper assembly dependency leaked");
                    var originals = Types(baseline.MainModule.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).ToArray();
                    var output = Types(saved.MainModule.Types).SelectMany(t => t.Methods).Where(m => m.HasBody).ToDictionary(m => m.FullName);
                    foreach (var m in originals)
                    {
                        var n = output[m.FullName];
                        int encoded;
                        var removed = new HashSet<Instruction>();
                        if (edits.TryGetValue(m.FullName, out encoded))
                            removed.UnionWith(n.Body.Instructions.Skip(encoded / 100).Take(encoded % 100));
                        Require(BodyStamp(m, _ => true) == BodyStamp(n, i => !removed.Contains(i)), "Unintended IL change: " + m.FullName);
                    }
                    foreach (var method in output.Values)
                        foreach (var i in method.Body.Instructions)
                        {
                            if (i.OpCode.OperandType == OperandType.ShortInlineBrTarget)
                            {
                                var distance = ((Instruction)i.Operand).Offset - i.Next.Offset;
                                Require(distance >= -128 && distance <= 127, "Short jump overflow: " + method.FullName);
                            }
                            if (i.Operand is MethodReference && (((MethodReference)i.Operand).DeclaringType.FullName == visual.FullName || method.DeclaringType.FullName == visual.FullName))
                                Require(((MethodReference)i.Operand).Resolve() != null, "Unresolved pose call: " + i.Operand);
                        }
                    Console.WriteLine("PASS: {0} original method bodies compared; only {1} pose hooks added. No extra DLL needed.", originals.Length, edits.Count);
                }
            }
        }
    }
}
