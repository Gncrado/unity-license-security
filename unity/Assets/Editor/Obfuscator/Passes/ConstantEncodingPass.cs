using System.Collections.Generic;
using System.Diagnostics;
using Mono.Cecil;
using Mono.Cecil.Cil;
using SlappyBird.Editor.Obfuscator.Core;

namespace SlappyBird.Editor.Obfuscator.Passes
{
    /// <summary>
    /// Obfuscates integer (int32 / int64) constants in IL using mathematically exact
    /// two's-complement bitwise and arithmetic identities.
    /// </summary>
    public sealed class ConstantEncodingPass : IObfuscationPass
    {
        public string Id => "constant-encoding";
        public string DisplayName => "Constant Encoding";
        public string Description => "Replaces integer constants (expiry dates, HTTP codes, enum values) with arithmetic/XOR expressions.";
        public int Order => 30;

        public bool IsEnabled(ObfuscationOptions options)
        {
            return options.EnableConstantEncoding && (options.EncodeInt32 || options.EncodeInt64);
        }

        public PassResult Execute(ObfuscationContext context)
        {
            var sw = Stopwatch.StartNew();
            int int32Count = 0;
            int int64Count = 0;

            foreach (TypeDefinition type in context.EnumerateAllTypes())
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

                    // Snapshot existing instructions before mutating
                    var int32Targets = new List<KeyValuePair<Instruction, int>>();
                    var int64Targets = new List<KeyValuePair<Instruction, long>>();

                    foreach (Instruction inst in method.Body.Instructions)
                    {
                        if (context.Options.EncodeInt32 && IlHelper.TryGetInt32Constant(inst, out int intVal))
                        {
                            int32Targets.Add(new KeyValuePair<Instruction, int>(inst, intVal));
                        }
                        else if (context.Options.EncodeInt64 && inst.OpCode == OpCodes.Ldc_I8 && inst.Operand is long longVal)
                        {
                            int64Targets.Add(new KeyValuePair<Instruction, long>(inst, longVal));
                        }
                    }

                    if (int32Targets.Count == 0 && int64Targets.Count == 0)
                    {
                        continue;
                    }

                    IlHelper.ExpandShortInstructions(method.Body);
                    ILProcessor il = method.Body.GetILProcessor();

                    foreach (var pair in int32Targets)
                    {
                        IList<Instruction> replacement = BuildInt32Expression(il, pair.Value, context.Random);
                        IlHelper.ReplaceInstruction(il, pair.Key, replacement);
                        int32Count++;
                    }

                    foreach (var pair in int64Targets)
                    {
                        IList<Instruction> replacement = BuildInt64Expression(il, pair.Value, context.Random);
                        IlHelper.ReplaceInstruction(il, pair.Key, replacement);
                        int64Count++;
                    }

                    IlHelper.EnsureSafeMaxStack(method.Body);
                }
            }

            sw.Stop();
            return new PassResult
            {
                PassId = Id,
                DisplayName = DisplayName,
                TransformedCount = int32Count + int64Count,
                ElapsedMs = sw.ElapsedMilliseconds,
                Summary = $"{int32Count} int32 and {int64Count} int64 constants encoded"
            };
        }

        private static IList<Instruction> BuildInt32Expression(ILProcessor il, int value, System.Random rng)
        {
            // Keep arithmetic strictly within signed int32 bounds (no wraparound overflow) and avoid
            // OpCodes.Not so Unity's x86-64 Mono 6.13 JIT constant folder never leaves dirty upper 32 bits.
            const int safeArithmeticLimit = 500_000_000;
            bool canUseArithmetic = value >= -safeArithmeticLimit && value <= safeArithmeticLimit;
            int pattern = canUseArithmetic ? rng.Next(4) : 3;

            int k1 = rng.Next(0x1000, 0x0FFFFFFF);
            int k2 = rng.Next(0x1000, 0x0FFFFFFF);

            if (pattern == 0)
            {
                // ((encoded ^ k1) + k2) == value
                int encoded = (value - k2) ^ k1;
                return new[]
                {
                    il.Create(OpCodes.Ldc_I4, encoded),
                    il.Create(OpCodes.Ldc_I4, k1),
                    il.Create(OpCodes.Xor),
                    il.Create(OpCodes.Ldc_I4, k2),
                    il.Create(OpCodes.Add),
                    il.Create(OpCodes.Conv_I4)
                };
            }

            if (pattern == 1)
            {
                // ((encoded - k2) ^ k1) == value
                int encoded = (value ^ k1) + k2;
                return new[]
                {
                    il.Create(OpCodes.Ldc_I4, encoded),
                    il.Create(OpCodes.Ldc_I4, k2),
                    il.Create(OpCodes.Sub),
                    il.Create(OpCodes.Ldc_I4, k1),
                    il.Create(OpCodes.Xor),
                    il.Create(OpCodes.Conv_I4)
                };
            }

            if (pattern == 2)
            {
                // ((encoded + k2) ^ k1) == value
                int encoded = (value ^ k1) - k2;
                return new[]
                {
                    il.Create(OpCodes.Ldc_I4, encoded),
                    il.Create(OpCodes.Ldc_I4, k2),
                    il.Create(OpCodes.Add),
                    il.Create(OpCodes.Ldc_I4, k1),
                    il.Create(OpCodes.Xor),
                    il.Create(OpCodes.Conv_I4)
                };
            }

            // Pure 2-key XOR: ((encoded ^ k1) ^ k2) == value — zero overflow for any int32
            int x1 = rng.Next(0x1000, 0x3FFFFFFF);
            int x2 = rng.Next(0x1000, 0x3FFFFFFF);
            int xorEncoded = (value ^ x1) ^ x2;
            return new[]
            {
                il.Create(OpCodes.Ldc_I4, xorEncoded),
                il.Create(OpCodes.Ldc_I4, x1),
                il.Create(OpCodes.Xor),
                il.Create(OpCodes.Ldc_I4, x2),
                il.Create(OpCodes.Xor),
                il.Create(OpCodes.Conv_I4)
            };
        }

        private static IList<Instruction> BuildInt64Expression(ILProcessor il, long value, System.Random rng)
        {
            long k1 = ((long)rng.Next(0x1000, 0x3FFFFFFF) << 31) | (uint)rng.Next(0x1000, 0x3FFFFFFF);
            long k2 = ((long)rng.Next(0x1000, 0x3FFFFFFF) << 31) | (uint)rng.Next(0x1000, 0x3FFFFFFF);
            long encoded = (value ^ k1) ^ k2;

            return new[]
            {
                il.Create(OpCodes.Ldc_I8, encoded),
                il.Create(OpCodes.Ldc_I8, k1),
                il.Create(OpCodes.Xor),
                il.Create(OpCodes.Ldc_I8, k2),
                il.Create(OpCodes.Xor)
            };
        }
    }
}
