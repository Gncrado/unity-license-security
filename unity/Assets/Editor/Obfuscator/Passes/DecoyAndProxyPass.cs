using System;
using System.Collections.Generic;
using System.Diagnostics;
using Mono.Cecil;
using Mono.Cecil.Cil;
using SlappyBird.Editor.Obfuscator.Core;

namespace SlappyBird.Editor.Obfuscator.Passes
{
    /// <summary>
    /// Modular pass that (1) routes direct method calls through generated proxy wrappers
    /// to obscure call graphs, and (2) injects realistic decoy license/session validators
    /// plus harmless dead-code cross-references to slow down reverse engineering.
    /// </summary>
    public sealed class DecoyAndProxyPass : IObfuscationPass
    {
        private static readonly string[] DecoyTypeNames =
        {
            "LicenseGuard",
            "ActivationVerifier",
            "SessionIntegrityGate",
            "EntitlementChecker",
            "AuthTokenValidator",
            "ProductKeyResolver"
        };

        private static readonly string[] FakeKeys =
        {
            "SB-TRIAL-2026",
            "SB-PRO-UNLIMITED",
            "SLAPPY-DEV-KEY",
            "SB-ENTERPRISE-99",
            "SLAPPY-BETA-01",
            "SB-OFFLINE-PASS"
        };

        public string Id => "proxy-decoys";
        public string DisplayName => "Proxy Calls & Decoy Code";
        public string Description => "Wraps method calls through proxy hubs and injects realistic decoy license checks & dead code.";
        public int Order => 10;

        public bool IsEnabled(ObfuscationOptions options)
        {
            return options.EnableProxyAndDecoys &&
                   (options.EnableProxyCalls || options.EnableDecoyInjection || options.EnableDeadCode);
        }

        public PassResult Execute(ObfuscationContext context)
        {
            var sw = Stopwatch.StartNew();
            int proxiesCreated = 0;
            int callSitesRewritten = 0;
            int decoysCreated = 0;
            int deadCallsInjected = 0;

            var decoyProbeMethods = new List<MethodDefinition>();
            if (context.Options.EnableDecoyInjection)
            {
                int count = Math.Max(1, Math.Min(context.Options.DecoyClassCount, DecoyTypeNames.Length));
                for (int i = 0; i < count; i++)
                {
                    TypeDefinition decoyType = CreateDecoyType(context, i, out MethodDefinition probeMethod);
                    context.Module.Types.Add(decoyType);
                    context.DecoyTypes.Add(decoyType);
                    decoyProbeMethods.Add(probeMethod);
                    decoysCreated++;
                }
            }

            if (context.Options.EnableDeadCode && decoyProbeMethods.Count > 0)
            {
                deadCallsInjected = InjectDeadDecoyCalls(context, decoyProbeMethods);
            }

            if (context.Options.EnableProxyCalls)
            {
                InjectProxyCalls(context, out proxiesCreated, out callSitesRewritten);
            }

            sw.Stop();
            return new PassResult
            {
                PassId = Id,
                DisplayName = DisplayName,
                TransformedCount = callSitesRewritten + decoysCreated + deadCallsInjected,
                ElapsedMs = sw.ElapsedMilliseconds,
                Summary = $"{proxiesCreated} proxy wrappers ({callSitesRewritten} call sites), {decoysCreated} decoy classes, {deadCallsInjected} dead calls"
            };
        }

        private static TypeDefinition CreateDecoyType(
            ObfuscationContext context,
            int index,
            out MethodDefinition probeMethod)
        {
            ModuleDefinition module = context.Module;
            var type = new TypeDefinition(
                "SlappyBird",
                DecoyTypeNames[index % DecoyTypeNames.Length],
                TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.BeforeFieldInit,
                module.TypeSystem.Object);

            // Static probe method: internal static int VerifyChecksum(int a, int b)
            probeMethod = new MethodDefinition(
                "VerifyChecksum",
                MethodAttributes.Assembly | MethodAttributes.Static | MethodAttributes.HideBySig,
                module.TypeSystem.Int32);
            probeMethod.Parameters.Add(new ParameterDefinition("tokenSeed", ParameterAttributes.None, module.TypeSystem.Int32));
            probeMethod.Parameters.Add(new ParameterDefinition("salt", ParameterAttributes.None, module.TypeSystem.Int32));

            int k1 = context.Random.Next(1000, 99999);
            int k2 = context.Random.Next(3, 29);
            ILProcessor probeIl = probeMethod.Body.GetILProcessor();
            probeIl.Emit(OpCodes.Ldarg_0);
            probeIl.Emit(OpCodes.Ldarg_1);
            probeIl.Emit(OpCodes.Xor);
            probeIl.Emit(OpCodes.Ldc_I4, k1);
            probeIl.Emit(OpCodes.Add);
            probeIl.Emit(OpCodes.Ldarg_0);
            probeIl.Emit(OpCodes.Ldc_I4, k2);
            probeIl.Emit(OpCodes.Mul);
            probeIl.Emit(OpCodes.Xor);
            probeIl.Emit(OpCodes.Ret);
            type.Methods.Add(probeMethod);

            // Realistic fake license validator method: internal static bool ValidateKey(string code, int year)
            MethodDefinition fakeValidator = new MethodDefinition(
                "ValidateKey",
                MethodAttributes.Assembly | MethodAttributes.Static | MethodAttributes.HideBySig,
                module.TypeSystem.Boolean);
            fakeValidator.Parameters.Add(new ParameterDefinition("licenseKey", ParameterAttributes.None, module.TypeSystem.String));
            fakeValidator.Parameters.Add(new ParameterDefinition("currentYear", ParameterAttributes.None, module.TypeSystem.Int32));

            MethodReference strEquals = module.ImportReference(
                typeof(string).GetMethod("Equals", new[] { typeof(string), typeof(string), typeof(StringComparison) }));
            MethodReference isNullOrEmpty = module.ImportReference(
                typeof(string).GetMethod("IsNullOrEmpty", new[] { typeof(string) }));

            string fakeKey = FakeKeys[index % FakeKeys.Length];
            int fakeExpiryYear = 2027 + (index % 4);
            int expectedHash = context.Random.Next(10000, 90000);

            ILProcessor il = fakeValidator.Body.GetILProcessor();
            Instruction failLabel = il.Create(OpCodes.Ldc_I4_0);
            Instruction checkYearLabel = il.Create(OpCodes.Ldarg_1);

            // if (string.IsNullOrEmpty(licenseKey)) return false;
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, isNullOrEmpty);
            il.Emit(OpCodes.Brtrue, failLabel);

            // if (!string.Equals(licenseKey, fakeKey, StringComparison.OrdinalIgnoreCase)) return false;
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldstr, fakeKey);
            il.Emit(OpCodes.Ldc_I4, (int)StringComparison.OrdinalIgnoreCase);
            il.Emit(OpCodes.Call, strEquals);
            il.Emit(OpCodes.Brtrue, checkYearLabel);
            il.Emit(OpCodes.Br, failLabel);

            // if (currentYear >= fakeExpiryYear) return false;
            il.Append(checkYearLabel);
            il.Emit(OpCodes.Ldc_I4, fakeExpiryYear);
            il.Emit(OpCodes.Bge, failLabel);

            // return VerifyChecksum(currentYear, expectedHash) != 0;
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Ldc_I4, expectedHash);
            il.Emit(OpCodes.Call, probeMethod);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Ceq);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Ceq);
            il.Emit(OpCodes.Ret);

            il.Append(failLabel);
            il.Emit(OpCodes.Ret);
            type.Methods.Add(fakeValidator);

            return type;
        }

        private static int InjectDeadDecoyCalls(ObfuscationContext context, List<MethodDefinition> probes)
        {
            int injected = 0;
            var types = new List<TypeDefinition>(context.EnumerateAllTypes());

            foreach (TypeDefinition type in types)
            {
                if (context.IsRuntimeHelperType(type) ||
                    context.DecoyTypes.Contains(type) ||
                    UnityPreservationAnalyzer.IsPrivateImplementationDetails(type))
                {
                    continue;
                }

                foreach (MethodDefinition method in type.Methods)
                {
                    if (!method.HasBody || method.IsConstructor || method.Body.Instructions.Count < 4)
                    {
                        continue;
                    }

                    // Skip coroutine state machines or exception-heavy wrappers for dead call prefixing if empty
                    IlHelper.ExpandShortInstructions(method.Body);
                    MethodDefinition probe = probes[context.Random.Next(probes.Count)];

                    int argA = context.Random.Next(100, 9999);
                    int argB = context.Random.Next(100, 9999);
                    ILProcessor il = method.Body.GetILProcessor();

                    // Inject at method entry: VerifyChecksum(argA, argB); (discard result)
                    var prefix = new List<Instruction>
                    {
                        il.Create(OpCodes.Ldc_I4, argA),
                        il.Create(OpCodes.Ldc_I4, argB),
                        il.Create(OpCodes.Call, probe),
                        il.Create(OpCodes.Pop)
                    };

                    IlHelper.InsertBeforePreservingReferences(il, method.Body.Instructions[0], prefix);
                    IlHelper.EnsureSafeMaxStack(method.Body);
                    injected++;
                }
            }

            return injected;
        }

        private static void InjectProxyCalls(
            ObfuscationContext context,
            out int proxiesCreated,
            out int callSitesRewritten)
        {
            ModuleDefinition module = context.Module;
            var hubType = new TypeDefinition(
                "SlappyBird",
                "CallBridge",
                TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.BeforeFieldInit,
                module.TypeSystem.Object);

            var proxyMap = new Dictionary<string, MethodDefinition>(StringComparer.Ordinal);
            proxiesCreated = 0;
            callSitesRewritten = 0;

            var types = new List<TypeDefinition>(context.EnumerateAllTypes());
            foreach (TypeDefinition type in types)
            {
                if (context.IsRuntimeHelperType(type) ||
                    UnityPreservationAnalyzer.IsPrivateImplementationDetails(type))
                {
                    continue;
                }

                foreach (MethodDefinition method in type.Methods)
                {
                    if (!method.HasBody || method.Body.Instructions.Count == 0)
                    {
                        continue;
                    }

                    var instructions = method.Body.Instructions;
                    for (int i = 0; i < instructions.Count; i++)
                    {
                        Instruction inst = instructions[i];
                        if (inst.OpCode != OpCodes.Call && inst.OpCode != OpCodes.Callvirt)
                        {
                            continue;
                        }

                        if (i > 0 && (instructions[i - 1].OpCode == OpCodes.Constrained ||
                                      instructions[i - 1].OpCode == OpCodes.Tail))
                        {
                            continue;
                        }

                        if (!(inst.Operand is MethodReference targetRef))
                        {
                            continue;
                        }

                        if (!CanSafelyProxy(module, targetRef, inst.OpCode == OpCodes.Callvirt))
                        {
                            continue;
                        }

                        string key = (inst.OpCode == OpCodes.Callvirt ? "V|" : "C|") + targetRef.FullName;
                        if (!proxyMap.TryGetValue(key, out MethodDefinition proxy))
                        {
                            proxy = CreateProxyMethod(module, hubType, targetRef, inst.OpCode, proxiesCreated);
                            if (proxy == null)
                            {
                                continue;
                            }

                            hubType.Methods.Add(proxy);
                            proxyMap[key] = proxy;
                            proxiesCreated++;
                        }

                        inst.OpCode = OpCodes.Call;
                        inst.Operand = proxy;
                        callSitesRewritten++;
                    }
                }
            }

            if (proxiesCreated > 0)
            {
                module.Types.Add(hubType);
                context.RuntimeHelperTypes.Add(hubType);
            }
        }

        private static bool CanSafelyProxy(ModuleDefinition module, MethodReference targetRef, bool isCallVirt)
        {
            if (targetRef == null || targetRef.IsGenericInstance || targetRef.HasGenericParameters)
            {
                return false;
            }

            if (targetRef.Name == ".ctor" || targetRef.Name == ".cctor")
            {
                return false;
            }

            TypeReference declaringType = targetRef.DeclaringType;
            if (declaringType == null || declaringType.IsGenericInstance || declaringType.HasGenericParameters ||
                declaringType.IsArray || declaringType.ContainsGenericParameter)
            {
                return false;
            }

            if (targetRef.ReturnType.ContainsGenericParameter || targetRef.ReturnType.IsByReference ||
                targetRef.ReturnType.IsPointer || targetRef.ReturnType.IsPinned)
            {
                return false;
            }

            // For instance calls, only proxy reference-type receivers (avoid struct by-ref receiver subtleties).
            if (targetRef.HasThis)
            {
                if (declaringType.IsValueType)
                {
                    return false;
                }
            }

            foreach (ParameterDefinition p in targetRef.Parameters)
            {
                if (p.ParameterType.ContainsGenericParameter || p.ParameterType.IsByReference ||
                    p.ParameterType.IsPointer || p.ParameterType.IsPinned)
                {
                    return false;
                }
            }

            // Ensure target type and method are accessible from CallBridge (assembly-level).
            if (declaringType.Scope == module)
            {
                TypeDefinition localType = declaringType.Resolve();
                MethodDefinition localMethod = targetRef.Resolve();
                if (localType == null || localMethod == null)
                {
                    return false;
                }

                if (!IsTypeAccessibleWithinAssembly(localType))
                {
                    return false;
                }

                // Promote private/family methods inside same assembly to internal (Assembly) so proxy can invoke them.
                if (localMethod.IsPrivate || localMethod.IsFamily || localMethod.IsFamilyAndAssembly)
                {
                    if (localMethod.IsVirtual || localMethod.HasOverrides)
                    {
                        return false;
                    }

                    localMethod.Attributes = (localMethod.Attributes & ~MethodAttributes.MemberAccessMask)
                                             | MethodAttributes.Assembly;
                }

                return true;
            }

            // External method: verify resolved method & declaring type are public (no protected base calls!).
            try
            {
                MethodDefinition resolved = targetRef.Resolve();
                if (resolved == null || !resolved.IsPublic)
                {
                    return false;
                }

                TypeDefinition resolvedDeclaring = resolved.DeclaringType;
                if (resolvedDeclaring == null || (!resolvedDeclaring.IsPublic && !resolvedDeclaring.IsNestedPublic))
                {
                    return false;
                }

                // Only proxy non-virtual external calls or public reference-type virtual calls
                if (targetRef.HasThis && !isCallVirt)
                {
                    return false; // base.Method() non-virtual call cannot be moved to another class
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsTypeAccessibleWithinAssembly(TypeDefinition type)
        {
            for (TypeDefinition cur = type; cur != null; cur = cur.DeclaringType)
            {
                if (cur.IsNestedPrivate || cur.IsNestedFamily || cur.IsNestedFamilyAndAssembly)
                {
                    return false;
                }
            }

            return true;
        }

        private static MethodDefinition CreateProxyMethod(
            ModuleDefinition module,
            TypeDefinition hubType,
            MethodReference targetRef,
            OpCode callOpCode,
            int index)
        {
            var proxy = new MethodDefinition(
                $"P_{index}",
                MethodAttributes.Assembly | MethodAttributes.Static | MethodAttributes.HideBySig,
                targetRef.ReturnType);

            if (targetRef.HasThis)
            {
                proxy.Parameters.Add(new ParameterDefinition("inst", ParameterAttributes.None, targetRef.DeclaringType));
            }

            for (int i = 0; i < targetRef.Parameters.Count; i++)
            {
                ParameterDefinition p = targetRef.Parameters[i];
                proxy.Parameters.Add(new ParameterDefinition($"a{i}", ParameterAttributes.None, p.ParameterType));
            }

            ILProcessor il = proxy.Body.GetILProcessor();
            for (int i = 0; i < proxy.Parameters.Count; i++)
            {
                il.Emit(OpCodes.Ldarg, proxy.Parameters[i]);
            }

            il.Emit(callOpCode, targetRef);
            il.Emit(OpCodes.Ret);
            IlHelper.EnsureSafeMaxStack(proxy.Body);
            return proxy;
        }
    }
}
