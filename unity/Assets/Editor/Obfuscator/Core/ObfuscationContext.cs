using System;
using System.Collections.Generic;
using Mono.Cecil;

namespace SlappyBird.Editor.Obfuscator.Core
{
    public sealed class ObfuscationContext
    {
        public AssemblyDefinition Assembly { get; }
        public ModuleDefinition Module { get; }
        public ObfuscationOptions Options { get; }
        public Random Random { get; }
        public UnityPreservationAnalyzer Preservation { get; }
        public ObfuscationReport Report { get; }

        /// <summary>
        /// Types generated internally by obfuscator passes (helpers, decryptors, proxies).
        /// Passes like constant encoding / control flow skip runtime helpers to avoid recursion,
        /// while symbol renaming STILL renames them so they blend in with user code.
        /// </summary>
        public HashSet<TypeDefinition> RuntimeHelperTypes { get; } = new HashSet<TypeDefinition>();

        /// <summary>
        /// Decoy types injected intentionally to mislead reverse engineers.
        /// Subsequent passes (string encryption, constant encoding, control flow, renaming)
        /// SHOULD transform these just like real game code.
        /// </summary>
        public HashSet<TypeDefinition> DecoyTypes { get; } = new HashSet<TypeDefinition>();

        public ObfuscationContext(
            AssemblyDefinition assembly,
            ObfuscationOptions options,
            string sourceAssemblyPath,
            string outputAssemblyPath)
        {
            Assembly = assembly ?? throw new ArgumentNullException(nameof(assembly));
            Module = assembly.MainModule;
            Options = options ?? throw new ArgumentNullException(nameof(options));
            Random = new Random(options.Seed);
            Preservation = new UnityPreservationAnalyzer(Module);
            Report = new ObfuscationReport
            {
                VariantName = options.VariantName,
                GameMode = options.GameMode.ToString(),
                TimestampUtc = DateTime.UtcNow.ToString("O"),
                Seed = options.Seed,
                SourceAssemblyPath = sourceAssemblyPath,
                OutputAssemblyPath = outputAssemblyPath
            };
        }

        public bool IsRuntimeHelperType(TypeDefinition type)
        {
            for (TypeDefinition cur = type; cur != null; cur = cur.DeclaringType)
            {
                if (RuntimeHelperTypes.Contains(cur))
                {
                    return true;
                }
            }

            return false;
        }

        public IEnumerable<TypeDefinition> EnumerateAllTypes()
        {
            foreach (TypeDefinition type in Module.Types)
            {
                foreach (TypeDefinition nested in EnumerateTypeRecursive(type))
                {
                    yield return nested;
                }
            }
        }

        private static IEnumerable<TypeDefinition> EnumerateTypeRecursive(TypeDefinition type)
        {
            yield return type;
            if (!type.HasNestedTypes)
            {
                yield break;
            }

            // Snapshot to allow passes to safely add nested types while iterating.
            var nestedCopy = new List<TypeDefinition>(type.NestedTypes);
            foreach (TypeDefinition nested in nestedCopy)
            {
                foreach (TypeDefinition child in EnumerateTypeRecursive(nested))
                {
                    yield return child;
                }
            }
        }
    }
}
