using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Mono.Cecil;
using SlappyBird.Editor.Obfuscator.Core;

namespace SlappyBird.Editor.Obfuscator.Passes
{
    /// <summary>
    /// Renames types, namespaces, methods, fields, properties, and parameters while preserving
    /// Unity MonoBehaviour bindings, lifecycle messages, JsonUtility DTO fields, and CLR overrides.
    /// Runs last so injected helper/proxy/decoy types are uniformly renamed too.
    /// </summary>
    public sealed class SymbolRenamingPass : IObfuscationPass
    {
        private static readonly char[] ConfusingStartChars = { 'I', 'l', 'O' };
        private static readonly char[] ConfusingBodyChars = { 'I', 'l', '1', 'O', '0' };

        public string Id => "symbol-renaming";
        public string DisplayName => "Symbol Renaming";
        public string Description => "Renames non-preserved types, methods, fields, properties, parameters, and strips namespaces.";
        public int Order => 50;

        public bool IsEnabled(ObfuscationOptions options)
        {
            return options.EnableSymbolRenaming;
        }

        public PassResult Execute(ObfuscationContext context)
        {
            var sw = Stopwatch.StartNew();
            var generator = new NameGenerator(context.Options.NamingStyle, context.Random);
            UnityPreservationAnalyzer preservation = context.Preservation;

            int renamedTypes = 0;
            int renamedMethods = 0;
            int renamedFields = 0;
            int renamedProperties = 0;
            int renamedParams = 0;

            var allTypes = new List<TypeDefinition>(context.EnumerateAllTypes());

            // 1. Rename members first while original full type names are still readable for mapping logs.
            foreach (TypeDefinition type in allTypes)
            {
                if (type.Name == "<Module>" || UnityPreservationAnalyzer.IsPrivateImplementationDetails(type))
                {
                    continue;
                }

                string originalTypeName = type.FullName;

                foreach (FieldDefinition field in type.Fields)
                {
                    if (preservation.ShouldPreserveFieldName(field))
                    {
                        continue;
                    }

                    string oldName = field.Name;
                    string newName = generator.NextName();
                    field.Name = newName;
                    renamedFields++;

                    context.Report.SymbolMappings.Add(new SymbolMappingEntry
                    {
                        Kind = "Field",
                        Original = $"{originalTypeName}::{oldName}",
                        Obfuscated = newName
                    });
                }

                foreach (PropertyDefinition prop in type.Properties)
                {
                    bool canRenameProp =
                        (prop.GetMethod == null || !preservation.ShouldPreserveMethodName(prop.GetMethod)) &&
                        (prop.SetMethod == null || !preservation.ShouldPreserveMethodName(prop.SetMethod));

                    if (!canRenameProp)
                    {
                        continue;
                    }

                    string oldPropName = prop.Name;
                    string newPropName = generator.NextName();
                    prop.Name = newPropName;
                    renamedProperties++;

                    context.Report.SymbolMappings.Add(new SymbolMappingEntry
                    {
                        Kind = "Property",
                        Original = $"{originalTypeName}::{oldPropName}",
                        Obfuscated = newPropName
                    });
                }

                foreach (MethodDefinition method in type.Methods)
                {
                    if (context.Options.RenameParameters && method.HasParameters)
                    {
                        for (int i = 0; i < method.Parameters.Count; i++)
                        {
                            ParameterDefinition p = method.Parameters[i];
                            if (!string.IsNullOrEmpty(p.Name))
                            {
                                p.Name = generator.NextShortParam(i);
                                renamedParams++;
                            }
                        }
                    }

                    if (preservation.ShouldPreserveMethodName(method))
                    {
                        continue;
                    }

                    string oldSig = $"{originalTypeName}::{method.Name}";
                    string newName = generator.NextName();
                    method.Name = newName;
                    renamedMethods++;

                    context.Report.SymbolMappings.Add(new SymbolMappingEntry
                    {
                        Kind = "Method",
                        Original = oldSig,
                        Obfuscated = newName
                    });
                }
            }

            // 2. Rename non-preserved types & strip namespaces
            foreach (TypeDefinition type in allTypes)
            {
                if (preservation.ShouldPreserveTypeName(type))
                {
                    continue;
                }

                string oldFullName = type.FullName;
                string newTypeName = generator.NextName();

                // Preserve generic arity suffix (e.g. `1) if the type has generic parameters
                if (type.HasGenericParameters)
                {
                    newTypeName += "`" + type.GenericParameters.Count;
                }

                type.Name = newTypeName;
                if (context.Options.StripNamespaces && !preservation.ShouldPreserveNamespace(type))
                {
                    type.Namespace = string.Empty;
                }

                renamedTypes++;
                context.Report.SymbolMappings.Add(new SymbolMappingEntry
                {
                    Kind = "Type",
                    Original = oldFullName,
                    Obfuscated = type.FullName
                });
            }

            sw.Stop();
            int total = renamedTypes + renamedMethods + renamedFields + renamedProperties;
            return new PassResult
            {
                PassId = Id,
                DisplayName = DisplayName,
                TransformedCount = total,
                ElapsedMs = sw.ElapsedMilliseconds,
                Summary = $"{renamedTypes} types, {renamedMethods} methods, {renamedFields} fields, {renamedProperties} properties, {renamedParams} params"
            };
        }

        private sealed class NameGenerator
        {
            private readonly NamingStyle style;
            private readonly Random rng;
            private readonly HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
            private int counter;

            public NameGenerator(NamingStyle style, Random rng)
            {
                this.style = style;
                this.rng = rng;
            }

            public string NextName()
            {
                while (true)
                {
                    string candidate;
                    switch (style)
                    {
                        case NamingStyle.ShortAlpha:
                            candidate = EncodeBase26(counter++);
                            break;

                        case NamingStyle.HashedHex:
                            candidate = $"_x{rng.Next(0x1000, 0xFFFF):x4}{rng.Next(0x1000, 0xFFFF):x4}";
                            break;

                        case NamingStyle.ConfusingIl0O:
                        default:
                            candidate = GenerateConfusingIdentifier();
                            break;
                    }

                    if (used.Add(candidate))
                    {
                        return candidate;
                    }
                }
            }

            public string NextShortParam(int index)
            {
                return style == NamingStyle.ConfusingIl0O
                    ? GenerateConfusingIdentifier(6)
                    : "p" + index;
            }

            private string GenerateConfusingIdentifier(int length = 10)
            {
                var sb = new StringBuilder(length);
                sb.Append(ConfusingStartChars[rng.Next(ConfusingStartChars.Length)]);
                for (int i = 1; i < length; i++)
                {
                    sb.Append(ConfusingBodyChars[rng.Next(ConfusingBodyChars.Length)]);
                }
                return sb.ToString();
            }

            private static string EncodeBase26(int index)
            {
                var sb = new StringBuilder();
                int n = index;
                do
                {
                    sb.Insert(0, (char)('a' + (n % 26)));
                    n = (n / 26) - 1;
                } while (n >= 0);

                // Prefix with underscore if it collides with C# reserved words like "in", "as", "do", "if", "is"
                string result = sb.ToString();
                if (result.Length <= 2)
                {
                    return "_" + result;
                }
                return result;
            }
        }
    }
}
