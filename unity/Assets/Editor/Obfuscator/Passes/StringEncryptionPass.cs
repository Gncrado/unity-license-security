using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;
using SlappyBird.Editor.Obfuscator.Core;

namespace SlappyBird.Editor.Obfuscator.Passes
{
    /// <summary>
    /// Encrypts string literals (ldstr) into a static byte blob initialized via RuntimeHelpers.InitializeArray,
    /// replacing plaintext literals with calls to an injected cached runtime decoder.
    /// </summary>
    public sealed class StringEncryptionPass : IObfuscationPass
    {
        public string Id => "string-encryption";
        public string DisplayName => "String Encryption";
        public string Description => "Encrypts string literals (license codes, UI messages, endpoints) with a rolling key and runtime decoder.";
        public int Order => 20;

        public bool IsEnabled(ObfuscationOptions options)
        {
            return options.EnableStringEncryption;
        }

        public PassResult Execute(ObfuscationContext context)
        {
            var sw = Stopwatch.StartNew();
            ModuleDefinition module = context.Module;

            var targets = new List<Tuple<MethodDefinition, Instruction, string>>();
            foreach (TypeDefinition type in context.EnumerateAllTypes())
            {
                if (context.IsRuntimeHelperType(type) ||
                    UnityPreservationAnalyzer.IsPrivateImplementationDetails(type))
                {
                    continue;
                }

                foreach (MethodDefinition method in type.Methods)
                {
                    if (!method.HasBody)
                    {
                        continue;
                    }

                    foreach (Instruction inst in method.Body.Instructions)
                    {
                        if (inst.OpCode == OpCodes.Ldstr && inst.Operand is string literal && literal.Length > 0)
                        {
                            targets.Add(Tuple.Create(method, inst, literal));
                        }
                    }
                }
            }

            if (targets.Count == 0)
            {
                sw.Stop();
                return new PassResult
                {
                    PassId = Id,
                    DisplayName = DisplayName,
                    TransformedCount = 0,
                    ElapsedMs = sw.ElapsedMilliseconds,
                    Summary = "No non-empty string literals found"
                };
            }

            // Deduplicate strings so each unique literal gets one slot and one encrypted slice.
            var pool = new List<byte>();
            var entryMap = new Dictionary<string, EncryptedEntry>(StringComparer.Ordinal);
            int slotCounter = 0;

            foreach (var item in targets)
            {
                string literal = item.Item3;
                if (entryMap.ContainsKey(literal))
                {
                    continue;
                }

                byte[] plainBytes = Encoding.UTF8.GetBytes(literal);
                int offset = pool.Count;
                int key = context.Random.Next(1, 0x7FFFFFFF);

                for (int i = 0; i < plainBytes.Length; i++)
                {
                    byte shifted = unchecked((byte)(plainBytes[i] + i * 7));
                    byte mask = unchecked((byte)(key + i * 31));
                    pool.Add((byte)(shifted ^ mask));
                }

                entryMap[literal] = new EncryptedEntry
                {
                    Slot = slotCounter++,
                    Offset = offset,
                    Length = plainBytes.Length,
                    Key = key
                };
            }

            MethodDefinition decodeMethod = InjectStringVault(context, pool.ToArray(), slotCounter);

            var modifiedMethods = new HashSet<MethodDefinition>();
            foreach (var item in targets)
            {
                MethodDefinition method = item.Item1;
                Instruction inst = item.Item2;
                EncryptedEntry entry = entryMap[item.Item3];

                if (modifiedMethods.Add(method))
                {
                    IlHelper.ExpandShortInstructions(method.Body);
                }

                ILProcessor il = method.Body.GetILProcessor();
                var replacement = new List<Instruction>
                {
                    il.Create(OpCodes.Ldc_I4, entry.Slot),
                    il.Create(OpCodes.Ldc_I4, entry.Offset),
                    il.Create(OpCodes.Ldc_I4, entry.Length),
                    il.Create(OpCodes.Ldc_I4, entry.Key),
                    il.Create(OpCodes.Call, decodeMethod)
                };

                IlHelper.ReplaceInstruction(il, inst, replacement);
            }

            foreach (MethodDefinition method in modifiedMethods)
            {
                IlHelper.EnsureSafeMaxStack(method.Body);
            }

            sw.Stop();
            return new PassResult
            {
                PassId = Id,
                DisplayName = DisplayName,
                TransformedCount = targets.Count,
                ElapsedMs = sw.ElapsedMilliseconds,
                Summary = $"{targets.Count} string sites encrypted ({slotCounter} unique strings, {pool.Count} bytes)"
            };
        }

        private static MethodDefinition InjectStringVault(
            ObfuscationContext context,
            byte[] encryptedPool,
            int slotCount)
        {
            ModuleDefinition module = context.Module;

            var vaultType = new TypeDefinition(
                "SlappyBird",
                "StringVault",
                TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.BeforeFieldInit,
                module.TypeSystem.Object);

            // Nested fixed-size value type for static RVA blob storage
            var blobStruct = new TypeDefinition(
                "",
                "BlobData",
                TypeAttributes.NestedPrivate | TypeAttributes.ExplicitLayout | TypeAttributes.AnsiClass | TypeAttributes.Sealed,
                module.ImportReference(typeof(ValueType)))
            {
                PackingSize = 1,
                ClassSize = encryptedPool.Length
            };
            vaultType.NestedTypes.Add(blobStruct);

            var rawBlobField = new FieldDefinition(
                "RawBlob",
                FieldAttributes.Assembly | FieldAttributes.Static | FieldAttributes.InitOnly | FieldAttributes.HasFieldRVA,
                blobStruct)
            {
                InitialValue = encryptedPool
            };
            vaultType.Fields.Add(rawBlobField);

            var dataField = new FieldDefinition(
                "Data",
                FieldAttributes.Private | FieldAttributes.Static | FieldAttributes.InitOnly,
                new ArrayType(module.TypeSystem.Byte));
            vaultType.Fields.Add(dataField);

            var cacheField = new FieldDefinition(
                "Cache",
                FieldAttributes.Private | FieldAttributes.Static | FieldAttributes.InitOnly,
                new ArrayType(module.TypeSystem.String));
            vaultType.Fields.Add(cacheField);

            // Static constructor: initializes Data from RVA blob and allocates Cache
            MethodReference initArrayRef = module.ImportReference(
                typeof(System.Runtime.CompilerServices.RuntimeHelpers).GetMethod(
                    "InitializeArray",
                    new[] { typeof(Array), typeof(RuntimeFieldHandle) }));

            var cctor = new MethodDefinition(
                ".cctor",
                MethodAttributes.Private | MethodAttributes.HideBySig | MethodAttributes.SpecialName |
                MethodAttributes.RTSpecialName | MethodAttributes.Static,
                module.TypeSystem.Void);

            ILProcessor ccIl = cctor.Body.GetILProcessor();
            ccIl.Emit(OpCodes.Ldc_I4, encryptedPool.Length);
            ccIl.Emit(OpCodes.Newarr, module.TypeSystem.Byte);
            ccIl.Emit(OpCodes.Dup);
            ccIl.Emit(OpCodes.Ldtoken, rawBlobField);
            ccIl.Emit(OpCodes.Call, initArrayRef);
            ccIl.Emit(OpCodes.Stsfld, dataField);
            ccIl.Emit(OpCodes.Ldc_I4, slotCount);
            ccIl.Emit(OpCodes.Newarr, module.TypeSystem.String);
            ccIl.Emit(OpCodes.Stsfld, cacheField);
            ccIl.Emit(OpCodes.Ret);
            IlHelper.EnsureSafeMaxStack(cctor.Body);
            vaultType.Methods.Add(cctor);

            // internal static string Decode(int slot, int offset, int length, int key)
            var decode = new MethodDefinition(
                "Decode",
                MethodAttributes.Assembly | MethodAttributes.Static | MethodAttributes.HideBySig,
                module.TypeSystem.String);
            decode.Parameters.Add(new ParameterDefinition("slot", ParameterAttributes.None, module.TypeSystem.Int32));
            decode.Parameters.Add(new ParameterDefinition("offset", ParameterAttributes.None, module.TypeSystem.Int32));
            decode.Parameters.Add(new ParameterDefinition("length", ParameterAttributes.None, module.TypeSystem.Int32));
            decode.Parameters.Add(new ParameterDefinition("key", ParameterAttributes.None, module.TypeSystem.Int32));

            decode.Body.InitLocals = true;
            var cachedVar = new VariableDefinition(module.TypeSystem.String);
            var bufferVar = new VariableDefinition(new ArrayType(module.TypeSystem.Byte));
            var indexVar = new VariableDefinition(module.TypeSystem.Int32);
            decode.Body.Variables.Add(cachedVar);
            decode.Body.Variables.Add(bufferVar);
            decode.Body.Variables.Add(indexVar);

            MethodReference getUtf8Ref = module.ImportReference(
                typeof(Encoding).GetProperty("UTF8").GetGetMethod());
            MethodReference getStringRef = module.ImportReference(
                typeof(Encoding).GetMethod("GetString", new[] { typeof(byte[]) }));

            ILProcessor il = decode.Body.GetILProcessor();
            Instruction decodeStart = il.Create(OpCodes.Ldarg_2); // length
            Instruction loopCheck = il.Create(OpCodes.Ldloc, indexVar);
            Instruction loopBody = il.Create(OpCodes.Ldloc, bufferVar);

            // cached = Cache[slot]; if (cached != null) return cached;
            il.Emit(OpCodes.Ldsfld, cacheField);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldelem_Ref);
            il.Emit(OpCodes.Stloc, cachedVar);
            il.Emit(OpCodes.Ldloc, cachedVar);
            il.Emit(OpCodes.Brfalse, decodeStart);
            il.Emit(OpCodes.Ldloc, cachedVar);
            il.Emit(OpCodes.Ret);

            // buffer = new byte[length]; index = 0;
            il.Append(decodeStart);
            il.Emit(OpCodes.Newarr, module.TypeSystem.Byte);
            il.Emit(OpCodes.Stloc, bufferVar);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Stloc, indexVar);
            il.Emit(OpCodes.Br, loopCheck);

            // buffer[i] = (byte)((Data[offset + i] ^ ((key + i * 31) & 0xFF)) - (i * 7));
            il.Append(loopBody);
            il.Emit(OpCodes.Ldloc, indexVar);

            il.Emit(OpCodes.Ldsfld, dataField);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Ldloc, indexVar);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Ldelem_U1);

            il.Emit(OpCodes.Ldarg_3);
            il.Emit(OpCodes.Ldloc, indexVar);
            il.Emit(OpCodes.Ldc_I4, 31);
            il.Emit(OpCodes.Mul);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Ldc_I4, 0xFF);
            il.Emit(OpCodes.And);
            il.Emit(OpCodes.Xor);

            il.Emit(OpCodes.Ldloc, indexVar);
            il.Emit(OpCodes.Ldc_I4, 7);
            il.Emit(OpCodes.Mul);
            il.Emit(OpCodes.Sub);
            il.Emit(OpCodes.Conv_U1);
            il.Emit(OpCodes.Stelem_I1);

            // index++
            il.Emit(OpCodes.Ldloc, indexVar);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Stloc, indexVar);

            // while (index < length)
            il.Append(loopCheck);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Blt, loopBody);

            // cached = Encoding.UTF8.GetString(buffer); Cache[slot] = cached; return cached;
            il.Emit(OpCodes.Call, getUtf8Ref);
            il.Emit(OpCodes.Ldloc, bufferVar);
            il.Emit(OpCodes.Callvirt, getStringRef);
            il.Emit(OpCodes.Stloc, cachedVar);

            il.Emit(OpCodes.Ldsfld, cacheField);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldloc, cachedVar);
            il.Emit(OpCodes.Stelem_Ref);

            il.Emit(OpCodes.Ldloc, cachedVar);
            il.Emit(OpCodes.Ret);

            IlHelper.EnsureSafeMaxStack(decode.Body);
            vaultType.Methods.Add(decode);

            module.Types.Add(vaultType);
            context.RuntimeHelperTypes.Add(vaultType);
            return decode;
        }

        private sealed class EncryptedEntry
        {
            public int Slot;
            public int Offset;
            public int Length;
            public int Key;
        }
    }
}
