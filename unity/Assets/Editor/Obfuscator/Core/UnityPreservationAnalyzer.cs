using System;
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace SlappyBird.Editor.Obfuscator.Core
{
    /// <summary>
    /// Determines which symbols in a Unity Mono assembly must keep their original names
    /// to preserve scene bindings, Unity lifecycle messages, JsonUtility DTOs, and CLR overrides.
    /// </summary>
    public sealed class UnityPreservationAnalyzer
    {
        private static readonly HashSet<string> UnityMagicMethods = new HashSet<string>(StringComparer.Ordinal)
        {
            "Awake", "Start", "Update", "FixedUpdate", "LateUpdate",
            "OnEnable", "OnDisable", "OnDestroy", "OnGUI", "OnValidate", "Reset",
            "OnApplicationFocus", "OnApplicationPause", "OnApplicationQuit",
            "OnBecameVisible", "OnBecameInvisible",
            "OnCollisionEnter", "OnCollisionStay", "OnCollisionExit",
            "OnCollisionEnter2D", "OnCollisionStay2D", "OnCollisionExit2D",
            "OnTriggerEnter", "OnTriggerStay", "OnTriggerExit",
            "OnTriggerEnter2D", "OnTriggerStay2D", "OnTriggerExit2D",
            "OnMouseDown", "OnMouseUp", "OnMouseEnter", "OnMouseExit", "OnMouseDrag",
            "OnDrawGizmos", "OnDrawGizmosSelected", "OnBeforeSerialize", "OnAfterDeserialize"
        };

        private static readonly HashSet<string> StringInvokedMembers = new HashSet<string>(StringComparer.Ordinal)
        {
            "StartCoroutine", "StopCoroutine", "Invoke", "InvokeRepeating", "CancelInvoke",
            "SendMessage", "SendMessageUpwards", "BroadcastMessage"
        };

        private readonly HashSet<string> reflectionReferencedNames = new HashSet<string>(StringComparer.Ordinal);

        public UnityPreservationAnalyzer(ModuleDefinition module)
        {
            CollectStringInvokedTargets(module);
        }

        public bool ShouldPreserveTypeName(TypeDefinition type)
        {
            if (type == null)
            {
                return true;
            }

            if (type.Name == "<Module>" || IsPrivateImplementationDetails(type))
            {
                return true;
            }

            if (DerivesFromUnityObject(type))
            {
                return true;
            }

            if (HasAttribute(type, "UnityEngine.Scripting.PreserveAttribute") ||
                HasAttribute(type, "System.Runtime.InteropServices.ComImportAttribute"))
            {
                return true;
            }

            return false;
        }

        public bool ShouldPreserveNamespace(TypeDefinition type)
        {
            return ShouldPreserveTypeName(type) || type.IsNested;
        }

        public bool ShouldPreserveMethodName(MethodDefinition method)
        {
            if (method == null)
            {
                return true;
            }

            TypeDefinition declaring = method.DeclaringType;
            if (declaring == null || IsPrivateImplementationDetails(declaring))
            {
                return true;
            }

            if (method.IsConstructor || method.IsRuntimeSpecialName || method.IsPInvokeImpl ||
                method.IsAbstract || method.IsVirtual || method.HasOverrides)
            {
                return true;
            }

            if (method.Name == "Finalize" || method.Name == "Main")
            {
                return true;
            }

            if (DerivesFromDelegate(declaring) &&
                (method.Name == "Invoke" || method.Name == "BeginInvoke" || method.Name == "EndInvoke"))
            {
                return true;
            }

            if (DerivesFromUnityObject(declaring) && UnityMagicMethods.Contains(method.Name))
            {
                return true;
            }

            if (reflectionReferencedNames.Contains(method.Name))
            {
                return true;
            }

            if (HasAttribute(method, "UnityEngine.Scripting.PreserveAttribute") ||
                HasAttribute(method, "UnityEngine.RuntimeInitializeOnLoadMethodAttribute"))
            {
                return true;
            }

            return false;
        }

        public bool ShouldPreserveFieldName(FieldDefinition field)
        {
            if (field == null)
            {
                return true;
            }

            TypeDefinition declaring = field.DeclaringType;
            if (declaring == null || IsPrivateImplementationDetails(declaring))
            {
                return true;
            }

            if (field.IsRuntimeSpecialName || (declaring.IsEnum && field.Name == "value__"))
            {
                return true;
            }

            // Preserve instance fields on [Serializable] types (required by JsonUtility and Unity serializer).
            if (!field.IsStatic && !field.IsLiteral && declaring.IsSerializable &&
                !HasAttribute(field, "System.NonSerializedAttribute"))
            {
                return true;
            }

            // Preserve Unity serialized fields on MonoBehaviour / ScriptableObject types.
            if (!field.IsStatic && !field.IsLiteral && !field.IsInitOnly && DerivesFromUnityObject(declaring))
            {
                bool hasSerializeAttr = HasAttribute(field, "UnityEngine.SerializeField") ||
                                        HasAttribute(field, "UnityEngine.SerializeReference");
                bool isPublicSerialized = field.IsPublic && !HasAttribute(field, "System.NonSerializedAttribute");
                if (hasSerializeAttr || isPublicSerialized)
                {
                    return true;
                }
            }

            if (HasAttribute(field, "UnityEngine.Scripting.PreserveAttribute"))
            {
                return true;
            }

            return false;
        }

        public static bool IsPrivateImplementationDetails(TypeDefinition type)
        {
            for (TypeDefinition cur = type; cur != null; cur = cur.DeclaringType)
            {
                if (cur.Name.StartsWith("<PrivateImplementationDetails>", StringComparison.Ordinal) ||
                    cur.Name.StartsWith("UnitySourceGenerated", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool DerivesFromUnityObject(TypeDefinition type)
        {
            return DerivesFrom(type, "UnityEngine.Object", "UnityEngine.MonoBehaviour", "UnityEngine.ScriptableObject");
        }

        public static bool DerivesFromDelegate(TypeDefinition type)
        {
            return DerivesFrom(type, "System.MulticastDelegate", "System.Delegate");
        }

        private static bool DerivesFrom(TypeDefinition type, params string[] baseFullNames)
        {
            TypeReference current = type?.BaseType;
            int guard = 0;
            while (current != null && guard++ < 32)
            {
                string fullName = current.FullName;
                for (int i = 0; i < baseFullNames.Length; i++)
                {
                    if (string.Equals(fullName, baseFullNames[i], StringComparison.Ordinal))
                    {
                        return true;
                    }
                }

                try
                {
                    TypeDefinition resolved = current.Resolve();
                    current = resolved?.BaseType;
                }
                catch
                {
                    break;
                }
            }

            return false;
        }

        private static bool HasAttribute(ICustomAttributeProvider provider, string attributeFullName)
        {
            if (provider == null || !provider.HasCustomAttributes)
            {
                return false;
            }

            foreach (CustomAttribute attr in provider.CustomAttributes)
            {
                if (string.Equals(attr.AttributeType.FullName, attributeFullName, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private void CollectStringInvokedTargets(ModuleDefinition module)
        {
            foreach (TypeDefinition type in module.Types)
            {
                ScanTypeForStringInvocations(type);
            }
        }

        private void ScanTypeForStringInvocations(TypeDefinition type)
        {
            foreach (MethodDefinition method in type.Methods)
            {
                if (!method.HasBody)
                {
                    continue;
                }

                var instructions = method.Body.Instructions;
                for (int i = 1; i < instructions.Count; i++)
                {
                    if ((instructions[i].OpCode == OpCodes.Call || instructions[i].OpCode == OpCodes.Callvirt) &&
                        instructions[i].Operand is MethodReference target &&
                        StringInvokedMembers.Contains(target.Name))
                    {
                        // Look back up to 3 instructions for a string literal target name.
                        for (int back = 1; back <= 3 && i - back >= 0; back++)
                        {
                            if (instructions[i - back].OpCode == OpCodes.Ldstr &&
                                instructions[i - back].Operand is string literal &&
                                !string.IsNullOrWhiteSpace(literal))
                            {
                                reflectionReferencedNames.Add(literal);
                            }
                        }
                    }
                }
            }

            if (type.HasNestedTypes)
            {
                foreach (TypeDefinition nested in type.NestedTypes)
                {
                    ScanTypeForStringInvocations(nested);
                }
            }
        }
    }
}
