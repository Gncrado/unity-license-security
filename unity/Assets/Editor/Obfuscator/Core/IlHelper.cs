using System;
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace SlappyBird.Editor.Obfuscator.Core
{
    /// <summary>
    /// Pure Mono.Cecil IL manipulation helpers (no Mono.Cecil.Rocks dependency required).
    /// </summary>
    public static class IlHelper
    {
        /// <summary>
        /// Expands short branch and short variable/arg opcodes to long forms so injecting IL
        /// never overflows 1-byte signed branch offsets or variable indices.
        /// </summary>
        public static void ExpandShortInstructions(MethodBody body)
        {
            if (body == null)
            {
                return;
            }

            var instructions = body.Instructions;
            for (int i = 0; i < instructions.Count; i++)
            {
                Instruction inst = instructions[i];
                Code code = inst.OpCode.Code;
                switch (code)
                {
                    case Code.Br_S: inst.OpCode = OpCodes.Br; break;
                    case Code.Brfalse_S: inst.OpCode = OpCodes.Brfalse; break;
                    case Code.Brtrue_S: inst.OpCode = OpCodes.Brtrue; break;
                    case Code.Beq_S: inst.OpCode = OpCodes.Beq; break;
                    case Code.Bge_S: inst.OpCode = OpCodes.Bge; break;
                    case Code.Bge_Un_S: inst.OpCode = OpCodes.Bge_Un; break;
                    case Code.Bgt_S: inst.OpCode = OpCodes.Bgt; break;
                    case Code.Bgt_Un_S: inst.OpCode = OpCodes.Bgt_Un; break;
                    case Code.Ble_S: inst.OpCode = OpCodes.Ble; break;
                    case Code.Ble_Un_S: inst.OpCode = OpCodes.Ble_Un; break;
                    case Code.Blt_S: inst.OpCode = OpCodes.Blt; break;
                    case Code.Blt_Un_S: inst.OpCode = OpCodes.Blt_Un; break;
                    case Code.Bne_Un_S: inst.OpCode = OpCodes.Bne_Un; break;
                    case Code.Leave_S: inst.OpCode = OpCodes.Leave; break;
                    case Code.Ldloc_S: inst.OpCode = OpCodes.Ldloc; break;
                    case Code.Stloc_S: inst.OpCode = OpCodes.Stloc; break;
                    case Code.Ldloca_S: inst.OpCode = OpCodes.Ldloca; break;
                    case Code.Ldarg_S: inst.OpCode = OpCodes.Ldarg; break;
                    case Code.Starg_S: inst.OpCode = OpCodes.Starg; break;
                    case Code.Ldarga_S: inst.OpCode = OpCodes.Ldarga; break;
                    case Code.Ldc_I4_S:
                        inst.OpCode = OpCodes.Ldc_I4;
                        inst.Operand = (int)(sbyte)inst.Operand;
                        break;
                }
            }
        }

        /// <summary>
        /// Replaces a single instruction in-place with a sequence of instructions.
        /// Mutating the original instruction preserves all branch, switch, and exception handler references.
        /// </summary>
        public static void ReplaceInstruction(ILProcessor il, Instruction target, IList<Instruction> replacement)
        {
            if (replacement == null || replacement.Count == 0)
            {
                throw new ArgumentException("Replacement must contain at least one instruction.", nameof(replacement));
            }

            target.OpCode = replacement[0].OpCode;
            target.Operand = replacement[0].Operand;

            Instruction anchor = target;
            for (int i = 1; i < replacement.Count; i++)
            {
                il.InsertAfter(anchor, replacement[i]);
                anchor = replacement[i];
            }
        }

        /// <summary>
        /// Inserts instructions immediately before target while keeping all branches and exception
        /// handler boundaries aimed at the start of the inserted sequence.
        /// </summary>
        public static void InsertBeforePreservingReferences(
            ILProcessor il,
            Instruction target,
            IList<Instruction> prefix)
        {
            if (prefix == null || prefix.Count == 0)
            {
                return;
            }

            // Copy original target into a new instruction placed after prefix,
            // and mutate original target into prefix[0].
            Instruction movedTarget = Instruction.Create(OpCodes.Nop);
            movedTarget.OpCode = target.OpCode;
            movedTarget.Operand = target.Operand;

            target.OpCode = prefix[0].OpCode;
            target.Operand = prefix[0].Operand;

            Instruction anchor = target;
            for (int i = 1; i < prefix.Count; i++)
            {
                il.InsertAfter(anchor, prefix[i]);
                anchor = prefix[i];
            }

            il.InsertAfter(anchor, movedTarget);
        }

        public static bool TryGetInt32Constant(Instruction inst, out int value)
        {
            switch (inst.OpCode.Code)
            {
                case Code.Ldc_I4_M1: value = -1; return true;
                case Code.Ldc_I4_0: value = 0; return true;
                case Code.Ldc_I4_1: value = 1; return true;
                case Code.Ldc_I4_2: value = 2; return true;
                case Code.Ldc_I4_3: value = 3; return true;
                case Code.Ldc_I4_4: value = 4; return true;
                case Code.Ldc_I4_5: value = 5; return true;
                case Code.Ldc_I4_6: value = 6; return true;
                case Code.Ldc_I4_7: value = 7; return true;
                case Code.Ldc_I4_8: value = 8; return true;
                case Code.Ldc_I4_S: value = (sbyte)inst.Operand; return true;
                case Code.Ldc_I4: value = (int)inst.Operand; return true;
                default:
                    value = 0;
                    return false;
            }
        }

        public static bool IsConditionalBranch(OpCode opCode)
        {
            switch (opCode.Code)
            {
                case Code.Beq:
                case Code.Beq_S:
                case Code.Bge:
                case Code.Bge_S:
                case Code.Bge_Un:
                case Code.Bge_Un_S:
                case Code.Bgt:
                case Code.Bgt_S:
                case Code.Bgt_Un:
                case Code.Bgt_Un_S:
                case Code.Ble:
                case Code.Ble_S:
                case Code.Ble_Un:
                case Code.Ble_Un_S:
                case Code.Blt:
                case Code.Blt_S:
                case Code.Blt_Un:
                case Code.Blt_Un_S:
                case Code.Bne_Un:
                case Code.Bne_Un_S:
                case Code.Brfalse:
                case Code.Brfalse_S:
                case Code.Brtrue:
                case Code.Brtrue_S:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Computes evaluation stack depth BEFORE each instruction in the method body.
        /// Returns null if stack analysis encounters an unsupported/inconsistent instruction.
        /// </summary>
        public static Dictionary<Instruction, int> ComputeStackDepths(MethodDefinition method)
        {
            if (method == null || !method.HasBody || method.Body.Instructions.Count == 0)
            {
                return null;
            }

            MethodBody body = method.Body;
            var depths = new Dictionary<Instruction, int>(body.Instructions.Count);
            var worklist = new Queue<Instruction>();

            void Enqueue(Instruction target, int depth)
            {
                if (target == null || depth < 0)
                {
                    return;
                }

                if (depths.TryGetValue(target, out int existing))
                {
                    if (existing != depth)
                    {
                        depths[target] = -1; // Mark inconsistent
                    }
                    return;
                }

                depths[target] = depth;
                worklist.Enqueue(target);
            }

            Enqueue(body.Instructions[0], 0);

            if (body.HasExceptionHandlers)
            {
                foreach (ExceptionHandler eh in body.ExceptionHandlers)
                {
                    if (eh.HandlerType == ExceptionHandlerType.Catch)
                    {
                        Enqueue(eh.HandlerStart, 1);
                    }
                    else if (eh.HandlerType == ExceptionHandlerType.Filter)
                    {
                        Enqueue(eh.FilterStart, 1);
                        Enqueue(eh.HandlerStart, 1);
                    }
                    else
                    {
                        Enqueue(eh.HandlerStart, 0);
                    }
                }
            }

            while (worklist.Count > 0)
            {
                Instruction inst = worklist.Dequeue();
                int before = depths[inst];
                if (before < 0)
                {
                    return null;
                }

                int delta = ComputeStackDelta(method, inst, before, out bool ok);
                if (!ok)
                {
                    return null;
                }

                int after = before + delta;
                if (after < 0)
                {
                    return null;
                }

                FlowControl flow = inst.OpCode.FlowControl;
                if (flow == FlowControl.Branch)
                {
                    if (inst.Operand is Instruction target)
                    {
                        int targetDepth = inst.OpCode.Code == Code.Leave || inst.OpCode.Code == Code.Leave_S
                            ? 0
                            : after;
                        Enqueue(target, targetDepth);
                    }
                }
                else if (flow == FlowControl.Cond_Branch)
                {
                    if (inst.OpCode.Code == Code.Switch && inst.Operand is Instruction[] targets)
                    {
                        foreach (Instruction target in targets)
                        {
                            Enqueue(target, after);
                        }
                    }
                    else if (inst.Operand is Instruction target)
                    {
                        Enqueue(target, after);
                    }

                    if (inst.Next != null)
                    {
                        Enqueue(inst.Next, after);
                    }
                }
                else if (flow == FlowControl.Return || flow == FlowControl.Throw)
                {
                    // Terminates path
                }
                else
                {
                    if (inst.Next != null)
                    {
                        Enqueue(inst.Next, after);
                    }
                }
            }

            foreach (var kv in depths)
            {
                if (kv.Value < 0)
                {
                    return null;
                }
            }

            return depths;
        }

        private static int ComputeStackDelta(MethodDefinition method, Instruction inst, int currentDepth, out bool ok)
        {
            ok = true;
            if (inst.OpCode.Code == Code.Leave || inst.OpCode.Code == Code.Leave_S)
            {
                return -currentDepth;
            }

            int pop = GetPopCount(method, inst, currentDepth, out bool popOk);
            int push = GetPushCount(inst, out bool pushOk);
            ok = popOk && pushOk;
            return push - pop;
        }

        private static int GetPopCount(MethodDefinition method, Instruction inst, int currentDepth, out bool ok)
        {
            ok = true;
            switch (inst.OpCode.StackBehaviourPop)
            {
                case StackBehaviour.Pop0: return 0;
                case StackBehaviour.Pop1:
                case StackBehaviour.Popi:
                case StackBehaviour.Popref: return 1;
                case StackBehaviour.Pop1_pop1:
                case StackBehaviour.Popi_pop1:
                case StackBehaviour.Popi_popi:
                case StackBehaviour.Popi_popi8:
                case StackBehaviour.Popi_popr4:
                case StackBehaviour.Popi_popr8:
                case StackBehaviour.Popref_pop1:
                case StackBehaviour.Popref_popi: return 2;
                case StackBehaviour.Popi_popi_popi:
                case StackBehaviour.Popref_popi_popi:
                case StackBehaviour.Popref_popi_popi8:
                case StackBehaviour.Popref_popi_popr4:
                case StackBehaviour.Popref_popi_popr8:
                case StackBehaviour.Popref_popi_popref: return 3;
                case StackBehaviour.PopAll: return currentDepth;
                case StackBehaviour.Varpop:
                    if (inst.OpCode.Code == Code.Ret)
                    {
                        return method.ReturnType.MetadataType == MetadataType.Void ? 0 : 1;
                    }

                    if (inst.Operand is IMethodSignature sig)
                    {
                        int count = sig.Parameters.Count;
                        if (sig.HasThis && inst.OpCode.Code != Code.Newobj)
                        {
                            count++;
                        }
                        if (inst.OpCode.Code == Code.Calli)
                        {
                            count++;
                        }
                        return count;
                    }

                    ok = false;
                    return 0;
                default:
                    ok = false;
                    return 0;
            }
        }

        private static int GetPushCount(Instruction inst, out bool ok)
        {
            ok = true;
            switch (inst.OpCode.StackBehaviourPush)
            {
                case StackBehaviour.Push0: return 0;
                case StackBehaviour.Push1:
                case StackBehaviour.Pushi:
                case StackBehaviour.Pushi8:
                case StackBehaviour.Pushr4:
                case StackBehaviour.Pushr8:
                case StackBehaviour.Pushref: return 1;
                case StackBehaviour.Push1_push1: return 2;
                case StackBehaviour.Varpush:
                    if (inst.Operand is IMethodSignature sig)
                    {
                        return sig.ReturnType.MetadataType == MetadataType.Void ? 0 : 1;
                    }
                    ok = false;
                    return 0;
                default:
                    ok = false;
                    return 0;
            }
        }

        public static void EnsureSafeMaxStack(MethodBody body, int extraSlack = 8)
        {
            if (body != null && body.MaxStackSize < 32)
            {
                body.MaxStackSize = Math.Max(body.MaxStackSize + extraSlack, 16);
            }
        }
    }
}
