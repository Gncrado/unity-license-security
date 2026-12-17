using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Mono.Cecil;
using SlappyBird.Editor.Obfuscator.Passes;
using UnityEngine;

namespace SlappyBird.Editor.Obfuscator.Core
{
    /// <summary>
    /// Orchestrates modular IObfuscationPass instances on a Unity Mono Assembly-CSharp.dll.
    /// </summary>
    public sealed class ObfuscationPipeline
    {
        private readonly List<IObfuscationPass> passes = new List<IObfuscationPass>();

        public IReadOnlyList<IObfuscationPass> Passes => passes;

        public ObfuscationPipeline()
        {
            RegisterPass(new DecoyAndProxyPass());
            RegisterPass(new StringEncryptionPass());
            RegisterPass(new ConstantEncodingPass());
            RegisterPass(new ControlFlowPass());
            RegisterPass(new SymbolRenamingPass());
        }

        public void RegisterPass(IObfuscationPass pass)
        {
            if (pass == null)
            {
                throw new ArgumentNullException(nameof(pass));
            }

            passes.Add(pass);
            passes.Sort((a, b) => a.Order.CompareTo(b.Order));
        }

        public ObfuscationReport Run(string assemblyPath, ObfuscationOptions options, string reportDirectory = null)
        {
            if (string.IsNullOrWhiteSpace(assemblyPath) || !File.Exists(assemblyPath))
            {
                throw new FileNotFoundException("Target Assembly-CSharp.dll not found.", assemblyPath);
            }

            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            string fullAssemblyPath = Path.GetFullPath(assemblyPath);
            string managedDir = Path.GetDirectoryName(fullAssemblyPath);
            var totalSw = Stopwatch.StartNew();

            var resolver = new DefaultAssemblyResolver();
            if (!string.IsNullOrEmpty(managedDir) && Directory.Exists(managedDir))
            {
                resolver.AddSearchDirectory(managedDir);
            }

            var readerParams = new ReaderParameters
            {
                AssemblyResolver = resolver,
                ReadSymbols = false,
                InMemory = true
            };

            ObfuscationReport report;
            using (AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(fullAssemblyPath, readerParams))
            {
                var context = new ObfuscationContext(assembly, options, fullAssemblyPath, fullAssemblyPath);
                report = context.Report;

                if (options.HasAnyPassEnabled())
                {
                    foreach (IObfuscationPass pass in passes)
                    {
                        if (!pass.IsEnabled(options))
                        {
                            continue;
                        }

                        PassResult result = pass.Execute(context);
                        report.Passes.Add(new PassReportEntry
                        {
                            PassId = result.PassId,
                            DisplayName = result.DisplayName,
                            TransformedCount = result.TransformedCount,
                            ElapsedMs = result.ElapsedMs,
                            Summary = result.Summary
                        });
                    }

                    // Final safety pass: expand any remaining short branch opcodes across all modified methods.
                    foreach (TypeDefinition type in context.EnumerateAllTypes())
                    {
                        foreach (MethodDefinition method in type.Methods)
                        {
                            if (method.HasBody)
                            {
                                IlHelper.ExpandShortInstructions(method.Body);
                            }
                        }
                    }

                    string tempOutput = fullAssemblyPath + ".obf.tmp";
                    assembly.Write(tempOutput, new WriterParameters { WriteSymbols = false });
                    File.Copy(tempOutput, fullAssemblyPath, overwrite: true);
                    File.Delete(tempOutput);
                }
                else
                {
                    report.Notes.Add("Plain baseline: no obfuscation passes were applied.");
                }
            }

            if (options.StripPdbFiles && !string.IsNullOrEmpty(managedDir) && Directory.Exists(managedDir))
            {
                report.RemovedPdbFiles = StripPdbFiles(managedDir);
            }

            totalSw.Stop();
            report.TotalElapsedMs = totalSw.ElapsedMilliseconds;

            if (options.WriteMappingReport && !string.IsNullOrEmpty(reportDirectory))
            {
                SaveReport(report, reportDirectory);
            }

            return report;
        }

        private static int StripPdbFiles(string managedDir)
        {
            int removed = 0;
            foreach (string pdb in Directory.GetFiles(managedDir, "*.pdb", SearchOption.TopDirectoryOnly))
            {
                // Always remove Assembly-CSharp PDBs (and game assembly PDBs) so symbols don't leak.
                string name = Path.GetFileName(pdb);
                if (name.StartsWith("Assembly-CSharp", StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(pdb);
                    removed++;
                }
            }

            // Also remove Burst/debug PDBs next to the executable if present.
            string dataDir = Directory.GetParent(managedDir)?.FullName;
            string buildRoot = dataDir != null ? Directory.GetParent(dataDir)?.FullName : null;
            if (!string.IsNullOrEmpty(buildRoot))
            {
                string burstDebugDir = Path.Combine(buildRoot, "SlappyBird_BurstDebugInformation_DoNotShip");
                if (Directory.Exists(burstDebugDir))
                {
                    Directory.Delete(burstDebugDir, recursive: true);
                    removed++;
                }
            }

            return removed;
        }

        private static void SaveReport(ObfuscationReport report, string reportDirectory)
        {
            Directory.CreateDirectory(reportDirectory);
            string jsonPath = Path.Combine(reportDirectory, "report.json");
            string textPath = Path.Combine(reportDirectory, "mapping.txt");

            File.WriteAllText(jsonPath, JsonUtility.ToJson(report, prettyPrint: true));
            File.WriteAllText(textPath, report.ToReadableText());
        }
    }
}
