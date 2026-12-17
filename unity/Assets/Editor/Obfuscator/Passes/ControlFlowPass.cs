using System;
using System.Collections.Generic;
using System.Diagnostics;
using Mono.Cecil;
using Mono.Cecil.Cil;
using SlappyBird.Editor.Obfuscator.Core;

namespace SlappyBird.Editor.Obfuscator.Passes
{
    /// <summary>
    /// Applies (1) switch-based Control Flow Flattening with XOR-encoded shuffled state IDs
    /// on 0-stack segments, and (2) mathematically invariant Opaque Predicates backed by a runtime seed.
    /// </summary>
    public sealed class ControlFlowPass : IObfuscationPass
    {
        public string Id => "control-flow";
        public string DisplayName => "Control Flow Obfuscation";
        public string Description => "Flattens method CFG into an XOR-dispatched switch state machine and injects opaque predicates.";
        public int Order => 40;

        public bool IsEnabled(ObfuscationOptions options)
        {
            return options.EnableControlFlowObfuscation &&
                   (options.EnableControlFlowFlattening || options.EnableOpaquePredicates);
        }

        public PassResult Execute(ObfuscationContext context)
        {
            var sw = Stopwatch.StartNew();
            int flattenedMethods = 0;
            int totalFlattenedBlocks = 0;
            int opaquePredicatesAdded = 0;

            FieldDefinition seedField = null;
            FieldDefinition scratchField = null;
            if (context.Options.EnableOpaquePredicates)
            {
                InjectFlowSeedType(context, out seedField, out scratchField);
            }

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
                    if (!method.HasBody || method.Body.Instructions.Count < 5)
                    {
                        continue;
                    }

                    if (context.Options.EnableControlFlowFlattening &&
                        TryFlattenMethod(method, context.Random, out int blockCount))
                    {
                        flattenedMethods++;
                        totalFlattenedBlocks += blockCount;
                    }

                    if (context.Options.EnableOpaquePredicates && seedField != null)
                    {
                        opaquePredicatesAdded += InjectOpaquePredicates(method, seedField, scratchField, context.Random);
                    }
                }
            }

            sw.Stop();
            return new PassResult
            {
                PassId = Id,
                DisplayName = DisplayName,
                TransformedCount = flattenedMethods + opaquePredicatesAdded,
                ElapsedMs = sw.ElapsedMilliseconds,
                Summary = $"{flattenedMethods} methods flattened ({totalFlattenedBlocks} blocks), {opaquePredicatesAdded} opaque predicates"
            };
        }

        private static void InjectFlowSeedType(
            ObfuscationContext context,
            out FieldDefinition seedField,
            out FieldDefinition scratchField)
        {
            ModuleDefinition module = context.Module;
            var seedType = new TypeDefinition(
                "SlappyBird",
                "FlowSeed",
                TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.BeforeFieldInit,
                module.TypeSystem.Object);

            seedField = new FieldDefinition(
                "Value",
                FieldAttributes.Assembly | FieldAttributes.Static,
                module.TypeSystem.Int32);
            scratchField = new FieldDefinition(
                "Scratch",
                FieldAttributes.Assembly | FieldAttributes.Static,
                module.TypeSystem.Int32);

            seedType.Fields.Add(seedField);
            seedType.Fields.Add(scratchField);

            var cctor = new MethodDefinition(
                ".cctor",
                MethodAttributes.Private | MethodAttributes.HideBySig | MethodAttributes.SpecialName |
                MethodAttributes.RTSpecialName | MethodAttributes.Static,
                module.TypeSystem.Void);

            MethodReference tickCountGetter = module.ImportReference(
                typeof(Environment).GetProperty("TickCount").GetGetMethod());

            ILProcessor il = cctor.Body.GetILProcessor();
            il.Emit(OpCodes.Call, tickCountGetter);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Or);
            il.Emit(OpCodes.Stsfld, seedField);
            il.Emit(OpCodes.Ret);
            IlHelper.EnsureSafeMaxStack(cctor.Body);

            seedType.Methods.Add(cctor);
            module.Types.Add(seedType);
            context.RuntimeHelperTypes.Add(seedType);
        }

        private static bool TryFlattenMethod(MethodDefinition method, Random rng, out int blockCount)
        {
            blockCount = 0;
            MethodBody body = method.Body;

            // Keep constructors, exception-handled bodies (try/catch/finally), and existing switch methods intact
            if (method.IsConstructor || body.HasExceptionHandlers || body.Instructions.Count < 6)
            {
                return false;
            }

            foreach (Instruction inst in body.Instructions)
            {
                if (inst.OpCode == OpCodes.Switch)
                {
                    return false;
                }
            }

            IlHelper.ExpandShortInstructions(body);
            Dictionary<Instruction, int> depths = IlHelper.ComputeStackDepths(method);
            if (depths == null || depths.Count != body.Instructions.Count)
            {
                return false;
            }

            int n = body.Instructions.Count;
            var indexMap = new Dictionary<Instruction, int>(n);
            for (int i = 0; i < n; i++)
            {
                indexMap[body.Instructions[i]] = i;
            }

            // Compute forbidden cut indices: non-zero stack depth OR inside a non-zero-stack branch span.
            var forbidden = new bool[n];
            for (int i = 0; i < n; i++)
            {
                if (depths[body.Instructions[i]] != 0)
                {
                    forbidden[i] = true;
                }
            }

            for (int i = 0; i < n; i++)
            {
                Instruction inst = body.Instructions[i];
                if (inst.Operand is Instruction target && indexMap.TryGetValue(target, out int targetIdx))
                {
                    if (depths[target] > 0)
                    {
                        int lo = Math.Min(i, targetIdx);
                        int hi = Math.Max(i, targetIdx);
                        for (int c = lo + 1; c <= hi; c++)
                        {
                            forbidden[c] = true;
                        }
                    }
                }
            }

            // Identify safe segment start indices (always includes 0).
            var cutSet = new SortedSet<int> { 0 };
            for (int i = 0; i < n; i++)
            {
                Instruction inst = body.Instructions[i];
                FlowControl flow = inst.OpCode.FlowControl;
                if (flow == FlowControl.Branch || flow == FlowControl.Cond_Branch)
                {
                    if (inst.Operand is Instruction target && indexMap.TryGetValue(target, out int targetIdx))
                    {
                        if (!forbidden[targetIdx])
                        {
                            cutSet.Add(targetIdx);
                        }
                    }

                    if (i + 1 < n && !forbidden[i + 1])
                    {
                        cutSet.Add(i + 1);
                    }
                }
                else if (flow == FlowControl.Return || flow == FlowControl.Throw)
                {
                    if (i + 1 < n && !forbidden[i + 1])
                    {
                        cutSet.Add(i + 1);
                    }
                }
            }

            // If there are fewer than 3 blocks, try splitting long linear spans at safe 0-stack points.
            if (cutSet.Count < 3)
            {
                int step = Math.Max(3, n / 4);
                int lastCut = 0;
                for (int i = 2; i < n - 1; i++)
                {
                    if (!forbidden[i] && i - lastCut >= step)
                    {
                        cutSet.Add(i);
                        lastCut = i;
                    }
                }
            }

            if (cutSet.Count < 2)
            {
                return false;
            }

            var cuts = new List<int>(cutSet);
            int segmentCount = cuts.Count;
            var segOfIndex = new int[n];
            for (int s = 0; s < segmentCount; s++)
            {
                int start = cuts[s];
                int end = s + 1 < segmentCount ? cuts[s + 1] : n;
                for (int i = start; i < end; i++)
                {
                    segOfIndex[i] = s;
                }
            }

            // Verify strict Segment Integrity Invariant:
            // Every cross-segment branch must originate at the LAST instruction of its segment
            // and land on the FIRST instruction of the target segment.
            for (int i = 0; i < n; i++)
            {
                Instruction inst = body.Instructions[i];
                if (inst.Operand is Instruction target && indexMap.TryGetValue(target, out int targetIdx))
                {
                    int srcSeg = segOfIndex[i];
                    int dstSeg = segOfIndex[targetIdx];
                    int srcEnd = srcSeg + 1 < segmentCount ? cuts[srcSeg + 1] - 1 : n - 1;

                    if (srcSeg != dstSeg)
                    {
                        if (i != srcEnd || targetIdx != cuts[dstSeg])
                        {
                            return false;
                        }
                    }
                    else if (i == srcEnd && targetIdx == cuts[srcSeg])
                    {
                        // Self-loop back to own segment start is also cleanly dispatchable.
                    }
                }
            }

            // Snapshot segments
            var segments = new List<List<Instruction>>(segmentCount);
            for (int s = 0; s < segmentCount; s++)
            {
                int start = cuts[s];
                int end = s + 1 < segmentCount ? cuts[s + 1] : n;
                var seg = new List<Instruction>(end - start);
                for (int i = start; i < end; i++)
                {
                    seg.Add(body.Instructions[i]);
                }
                segments.Add(seg);
            }

            // Assign a random permutation of switch case indices 0..segmentCount-1 and XOR mask
            var caseForSegment = new int[segmentCount];
            for (int i = 0; i < segmentCount; i++)
            {
                caseForSegment[i] = i;
            }
            Shuffle(caseForSegment, rng);

            int xorKey = rng.Next(0x1000, 0x7FFFFF);
            int StateFor(int segIdx) => caseForSegment[segIdx] ^ xorKey;

            // Prepare local state variable
            body.InitLocals = true;
            var stateVar = new VariableDefinition(method.Module.TypeSystem.Int32);
            body.Variables.Add(stateVar);

            // Build rewritten instructions for each segment
            var switchTargets = new Instruction[segmentCount];
            var emittedBlocks = new List<List<Instruction>>(segmentCount);
            Instruction dispatcher = Instruction.Create(OpCodes.Ldloc, stateVar);

            for (int s = 0; s < segmentCount; s++)
            {
                List<Instruction> orig = segments[s];
                var block = new List<Instruction>(orig.Count + 12);
                Instruction last = orig[orig.Count - 1];
                int lastOrigIdx = cuts[s] + orig.Count - 1;

                // Determine if last instruction is a cross-segment (or segment-start) branch
                bool lastRewritten = false;
                if (last.OpCode == OpCodes.Br && last.Operand is Instruction brTarget)
                {
                    int targetSeg = segOfIndex[indexMap[brTarget]];
                    if (indexMap[brTarget] == cuts[targetSeg])
                    {
                        for (int k = 0; k < orig.Count - 1; k++)
                        {
                            block.Add(orig[k]);
                        }
                        block.Add(Instruction.Create(OpCodes.Ldc_I4, StateFor(targetSeg)));
                        block.Add(Instruction.Create(OpCodes.Stloc, stateVar));
                        block.Add(Instruction.Create(OpCodes.Br, dispatcher));
                        lastRewritten = true;
                    }
                }
                else if (IlHelper.IsConditionalBranch(last.OpCode) && last.Operand is Instruction condTarget)
                {
                    int targetSeg = segOfIndex[indexMap[condTarget]];
                    if (indexMap[condTarget] == cuts[targetSeg] && s + 1 < segmentCount)
                    {
                        for (int k = 0; k < orig.Count - 1; k++)
                        {
                            block.Add(orig[k]);
                        }

                        Instruction takenStub = Instruction.Create(OpCodes.Ldc_I4, StateFor(targetSeg));
                        last.Operand = takenStub;
                        block.Add(last);

                        // Fallthrough -> next segment
                        block.Add(Instruction.Create(OpCodes.Ldc_I4, StateFor(s + 1)));
                        block.Add(Instruction.Create(OpCodes.Stloc, stateVar));
                        block.Add(Instruction.Create(OpCodes.Br, dispatcher));

                        // Taken -> target segment
                        block.Add(takenStub);
                        block.Add(Instruction.Create(OpCodes.Stloc, stateVar));
                        block.Add(Instruction.Create(OpCodes.Br, dispatcher));
                        lastRewritten = true;
                    }
                }

                if (!lastRewritten)
                {
                    block.AddRange(orig);
                    FlowControl lastFlow = last.OpCode.FlowControl;
                    if (lastFlow != FlowControl.Return &&
                        lastFlow != FlowControl.Throw &&
                        lastFlow != FlowControl.Branch &&
                        s + 1 < segmentCount)
                    {
                        block.Add(Instruction.Create(OpCodes.Ldc_I4, StateFor(s + 1)));
                        block.Add(Instruction.Create(OpCodes.Stloc, stateVar));
                        block.Add(Instruction.Create(OpCodes.Br, dispatcher));
                    }
                }

                if (block.Count == 0)
                {
                    block.Add(Instruction.Create(OpCodes.Nop));
                }

                switchTargets[caseForSegment[s]] = block[0];
                emittedBlocks.Add(block);
            }

            // Shuffle physical layout of emitted blocks in IL
            var physicalOrder = new int[segmentCount];
            for (int i = 0; i < segmentCount; i++)
            {
                physicalOrder[i] = i;
            }
            Shuffle(physicalOrder, rng);

            // Rebuild method body
            ILProcessor il = body.GetILProcessor();
            body.Instructions.Clear();

            // Entry: stateVar = StateFor(0);
            il.Emit(OpCodes.Ldc_I4, StateFor(0));
            il.Emit(OpCodes.Stloc, stateVar);

            // Dispatcher: switch (stateVar ^ xorKey)
            il.Append(dispatcher);
            il.Emit(OpCodes.Ldc_I4, xorKey);
            il.Emit(OpCodes.Xor);
            il.Emit(OpCodes.Switch, switchTargets);
            il.Emit(OpCodes.Br, dispatcher);

            foreach (int segIdx in physicalOrder)
            {
                foreach (Instruction inst in emittedBlocks[segIdx])
                {
                    il.Append(inst);
                }
            }

            IlHelper.EnsureSafeMaxStack(body);
            blockCount = segmentCount;
            return true;
        }

        private static int InjectOpaquePredicates(
            MethodDefinition method,
            FieldDefinition seedField,
            FieldDefinition scratchField,
            Random rng)
        {
            MethodBody body = method.Body;
            if (method.IsConstructor || body.Instructions.Count < 4)
            {
                return 0;
            }

            IlHelper.ExpandShortInstructions(body);
            Dictionary<Instruction, int> depths = IlHelper.ComputeStackDepths(method);
            if (depths == null)
            {
                return 0;
            }

            var protectedEndMarkers = new HashSet<Instruction>();
            if (body.HasExceptionHandlers)
            {
                foreach (ExceptionHandler eh in body.ExceptionHandlers)
                {
                    if (eh.TryEnd != null) protectedEndMarkers.Add(eh.TryEnd);
                    if (eh.HandlerEnd != null) protectedEndMarkers.Add(eh.HandlerEnd);
                }
            }

            // Pick up to 2 safe 0-stack insertion targets (entry + one mid-body instruction)
            var candidates = new List<Instruction>();
            for (int i = 0; i < body.Instructions.Count; i++)
            {
                Instruction inst = body.Instructions[i];
                if (depths.TryGetValue(inst, out int depth) && depth == 0 && !protectedEndMarkers.Contains(inst))
                {
                    candidates.Add(inst);
                }
            }

            if (candidates.Count == 0)
            {
                return 0;
            }

            var chosen = new List<Instruction> { candidates[0] };
            if (candidates.Count >= 4)
            {
                chosen.Add(candidates[rng.Next(1, candidates.Count)]);
            }

            ILProcessor il = body.GetILProcessor();
            int added = 0;
            foreach (Instruction target in chosen)
            {
                // Copy original target so opaque predicate branches cleanly to it
                Instruction realTarget = Instruction.Create(OpCodes.Nop);
                realTarget.OpCode = target.OpCode;
                realTarget.Operand = target.Operand;

                // Predicate: ((FlowSeed.Value * (FlowSeed.Value + 1)) & 1) == 0  --> ALWAYS TRUE for all int32!
                int bogusMask = rng.Next(1000, 999999);
                var sequence = new List<Instruction>
                {
                    il.Create(OpCodes.Ldsfld, seedField),
                    il.Create(OpCodes.Dup),
                    il.Create(OpCodes.Ldc_I4_1),
                    il.Create(OpCodes.Add),
                    il.Create(OpCodes.Mul),
                    il.Create(OpCodes.Ldc_I4_1),
                    il.Create(OpCodes.And),
                    il.Create(OpCodes.Brfalse, realTarget),
                    // Never-executed bogus branch
                    il.Create(OpCodes.Ldsfld, seedField),
                    il.Create(OpCodes.Ldc_I4, bogusMask),
                    il.Create(OpCodes.Xor),
                    il.Create(OpCodes.Stsfld, scratchField),
                    realTarget
                };

                IlHelper.ReplaceInstruction(il, target, sequence);
                added++;
            }

            IlHelper.EnsureSafeMaxStack(body);
            return added;
        }

        private static void Shuffle(int[] array, Random rng)
        {
            for (int i = array.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                int tmp = array[i];
                array[i] = array[j];
                array[j] = tmp;
            }
        }
    }
}
