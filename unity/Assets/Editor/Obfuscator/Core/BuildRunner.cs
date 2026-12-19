using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SlappyBird.Editor.Obfuscator.Core
{
    /// <summary>
    /// Builds Unity Windows x64 Mono standalone players and applies the modular obfuscation pipeline.
    /// Also supports cloning an existing plain build to generate new obfuscated variants in under a second.
    /// </summary>
    public static class BuildRunner
    {
        public const string ExecutableName = "SlappyBird.exe";
        public const string DataFolderName = "SlappyBird_Data";

        public static string GetRepoRoot()
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        }

        public static string GetBuildOutputDirectory(string variantName)
        {
            string safeName = SanitizeFolderName(variantName);
            if (string.Equals(safeName, "server-api", StringComparison.OrdinalIgnoreCase))
            {
                return Path.Combine(GetRepoRoot(), "builds", safeName);
            }

            return Path.Combine(GetRepoRoot(), "builds", "custom", safeName);
        }

        public static string GetReportDirectory(string variantName)
        {
            string safeName = SanitizeFolderName(variantName);
            return Path.Combine(GetRepoRoot(), "obfuscation-reports", safeName);
        }

        public static string GetAssemblyPath(string buildDir)
        {
            return Path.Combine(buildDir, DataFolderName, "Managed", "Assembly-CSharp.dll");
        }

        public static bool HasValidBuild(string buildDir)
        {
            return !string.IsNullOrEmpty(buildDir) &&
                   File.Exists(Path.Combine(buildDir, ExecutableName)) &&
                   File.Exists(GetAssemblyPath(buildDir));
        }

        public static ObfuscationReport BuildFreshAndObfuscate(ObfuscationOptions options)
        {
            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone) != ScriptingImplementation.Mono2x)
            {
                throw new BuildFailedException(
                    "Obfuscator requires the Mono scripting backend for Windows Standalone builds.");
            }

            string outputDir = GetBuildOutputDirectory(options.VariantName);
            PrepareCleanOutputDirectory(outputDir);

            string[] scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                throw new BuildFailedException("No enabled scenes found in EditorBuildSettings.");
            }

            var buildOptions = new BuildPlayerOptions
            {
                scenes = scenes,
                target = BuildTarget.StandaloneWindows64,
                locationPathName = Path.Combine(outputDir, ExecutableName),
                extraScriptingDefines = options.GameMode == TargetGameMode.ServerApi
                    ? new[] { "SLAPPYBIRD_SERVER_API" }
                    : Array.Empty<string>()
            };

            BuildReport buildReport = BuildPipeline.BuildPlayer(buildOptions);
            if (buildReport.summary.result != BuildResult.Succeeded)
            {
                throw new BuildFailedException(
                    $"Unity build for variant '{options.VariantName}' ended with {buildReport.summary.result}.");
            }

            string assemblyPath = GetAssemblyPath(outputDir);
            string reportDir = GetReportDirectory(options.VariantName);
            var pipeline = new ObfuscationPipeline();
            ObfuscationReport report = pipeline.Run(assemblyPath, options, reportDir);

            UnityEngine.Debug.Log(
                $"[Obfuscator] Fresh build '{options.VariantName}' complete -> {outputDir} ({report.TotalElapsedMs} ms)");
            return report;
        }

        public static ObfuscationReport CloneAndObfuscate(string sourceBuildDir, ObfuscationOptions options)
        {
            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            if (!HasValidBuild(sourceBuildDir))
            {
                throw new DirectoryNotFoundException(
                    $"Source plain build not found or incomplete at: {sourceBuildDir}");
            }

            string outputDir = GetBuildOutputDirectory(options.VariantName);
            if (string.Equals(Path.GetFullPath(sourceBuildDir), Path.GetFullPath(outputDir),
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Target variant directory cannot be the same as the source plain build directory.");
            }

            PrepareCleanOutputDirectory(outputDir);
            CopyDirectoryRecursive(sourceBuildDir, outputDir);

            string assemblyPath = GetAssemblyPath(outputDir);
            string reportDir = GetReportDirectory(options.VariantName);
            var pipeline = new ObfuscationPipeline();
            ObfuscationReport report = pipeline.Run(assemblyPath, options, reportDir);

            UnityEngine.Debug.Log(
                $"[Obfuscator] Cloned & obfuscated '{options.VariantName}' -> {outputDir} ({report.TotalElapsedMs} ms)");
            return report;
        }

        public static List<ObfuscationReport> BuildAllPresets(
            TargetGameMode gameMode,
            int seed,
            bool reuseExistingPlainBuild)
        {
            var reports = new List<ObfuscationReport>();

            ObfuscationOptions plainOptions = ObfuscationOptions.CreatePreset(ObfuscationPreset.Plain, gameMode, seed);
            string plainDir = GetBuildOutputDirectory(plainOptions.VariantName);

            ObfuscationReport plainReport;
            if (reuseExistingPlainBuild && HasValidBuild(plainDir))
            {
                var pipeline = new ObfuscationPipeline();
                plainReport = pipeline.Run(GetAssemblyPath(plainDir), plainOptions, GetReportDirectory(plainOptions.VariantName));
            }
            else
            {
                plainReport = BuildFreshAndObfuscate(plainOptions);
            }
            reports.Add(plainReport);

            ObfuscationPreset[] obfuscatedPresets =
            {
                ObfuscationPreset.RenamedOnly,
                ObfuscationPreset.StringsAndConstants,
                ObfuscationPreset.ControlFlow,
                ObfuscationPreset.ProxyAndDecoys,
                ObfuscationPreset.FullProtection
            };

            foreach (ObfuscationPreset preset in obfuscatedPresets)
            {
                ObfuscationOptions opts = ObfuscationOptions.CreatePreset(preset, gameMode, seed);
                reports.Add(CloneAndObfuscate(plainDir, opts));
            }

            WriteBatchSummary(reports, gameMode);
            return reports;
        }

        /// <summary>
        /// Batchmode entrypoint: builds plain local baseline and all 5 obfuscated preset variants.
        /// </summary>
        public static void BuildAllLocalPresetsBatch()
        {
            List<ObfuscationReport> reports = BuildAllPresets(TargetGameMode.LocalLicense, 20261214, reuseExistingPlainBuild: false);
            UnityEngine.Debug.Log($"[Obfuscator] Batch generated {reports.Count} local preset builds.");
            VerifyLocalReports(reports);
        }

        /// <summary>
        /// Batchmode entrypoint: reuses existing plain build to regenerate & verify all 5 obfuscated variants quickly.
        /// </summary>
        public static void RebuildAndVerifyFromPlainBatch()
        {
            List<ObfuscationReport> reports = BuildAllPresets(TargetGameMode.LocalLicense, 20261214, reuseExistingPlainBuild: true);
            UnityEngine.Debug.Log($"[Obfuscator] Batch regenerated {reports.Count} local preset builds from plain.");
            VerifyLocalReports(reports);
        }

        /// <summary>
        /// Batchmode entrypoint: clones existing server-api build and generates obfuscated server presets.
        /// </summary>
        public static void BuildAllServerPresetsBatch()
        {
            string serverPlain = GetBuildOutputDirectory("server-api");
            if (HasValidBuild(serverPlain))
            {
                var reports = new List<ObfuscationReport>();
                ObfuscationPreset[] presets =
                {
                    ObfuscationPreset.RenamedOnly,
                    ObfuscationPreset.StringsAndConstants,
                    ObfuscationPreset.ControlFlow,
                    ObfuscationPreset.ProxyAndDecoys,
                    ObfuscationPreset.FullProtection
                };

                foreach (ObfuscationPreset preset in presets)
                {
                    ObfuscationOptions opts = ObfuscationOptions.CreatePreset(preset, TargetGameMode.ServerApi, 20261214);
                    reports.Add(CloneAndObfuscate(serverPlain, opts));
                }

                WriteBatchSummary(reports, TargetGameMode.ServerApi);
                UnityEngine.Debug.Log($"[Obfuscator] Batch generated {reports.Count} server preset builds.");
            }
            else
            {
                BuildAllPresets(TargetGameMode.ServerApi, 20261214, reuseExistingPlainBuild: false);
            }
        }

        /// <summary>
        /// Dynamically loads each built local Assembly-CSharp.dll and executes DemoLicenses.Validate
        /// (resolved through the mapping report if renamed) to verify behavioral equivalence.
        /// </summary>
        public static void VerifyLocalReports(IEnumerable<ObfuscationReport> reports)
        {
            var utcNow = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
            var failures = new List<string>();

            foreach (ObfuscationReport report in reports)
            {
                try
                {
                    string dllPath = report.OutputAssemblyPath;
                    byte[] rawBytes = File.ReadAllBytes(dllPath);
                    Assembly loaded = Assembly.Load(rawBytes);

                    string demoTypeName = FindMappedSymbol(report, "Type", "SlappyBird.DemoLicenses", "SlappyBird.DemoLicenses");
                    string validateMethodName = FindMappedSymbol(report, "Method", "SlappyBird.DemoLicenses::Validate", "Validate");

                    Type demoType = loaded.GetType(demoTypeName, throwOnError: true);
                    MethodInfo validateMethod = demoType.GetMethod(
                        validateMethodName,
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

                    if (validateMethod == null)
                    {
                        throw new MissingMethodException(demoTypeName, validateMethodName);
                    }

                    int missing = Convert.ToInt32(validateMethod.Invoke(null, new object[] { "", utcNow }));
                    int accepted = Convert.ToInt32(validateMethod.Invoke(null, new object[] { "SB-DEMO", utcNow }));
                    int expired = Convert.ToInt32(validateMethod.Invoke(null, new object[] { "SB-EXPIRED", utcNow }));
                    int other = Convert.ToInt32(validateMethod.Invoke(null, new object[] { "OTHER-DEMO", utcNow }));

                    if (missing != 0 || expired != 1 || other != 1 || accepted != 2)
                    {
                        throw new Exception(
                            $"Wrong outputs: missing={missing}, expired={expired}, other={other}, accepted={accepted}");
                    }

                    // Also verify SlappyBird.SlappyBirdGame MonoBehaviour name & lifecycle methods are preserved!
                    Type gameType = loaded.GetType("SlappyBird.SlappyBirdGame", throwOnError: true);
                    if (gameType.GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) == null ||
                        gameType.GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) == null)
                    {
                        throw new Exception("Unity lifecycle methods missing on SlappyBirdGame!");
                    }

                    UnityEngine.Debug.Log(
                        $"[Obfuscator] VERIFIED '{report.VariantName}': DemoLicenses({demoTypeName}.{validateMethodName}) OK, SlappyBirdGame preserved OK.");
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogError($"[Obfuscator] FAILED '{report.VariantName}': {ex}");
                    failures.Add($"{report.VariantName}: {ex.GetBaseException().Message}");
                }
            }

            if (failures.Count > 0)
            {
                throw new Exception("Verification failed for: " + string.Join("; ", failures));
            }
        }

        private static string FindMappedSymbol(ObfuscationReport report, string kind, string original, string fallback)
        {
            foreach (SymbolMappingEntry entry in report.SymbolMappings)
            {
                if (string.Equals(entry.Kind, kind, StringComparison.Ordinal) &&
                    string.Equals(entry.Original, original, StringComparison.Ordinal))
                {
                    return entry.Obfuscated;
                }
            }

            return fallback;
        }

        private static void WriteBatchSummary(List<ObfuscationReport> reports, TargetGameMode gameMode)
        {
            string summaryRoot = Path.Combine(GetRepoRoot(), "obfuscation-reports");
            Directory.CreateDirectory(summaryRoot);
            string fileName = gameMode == TargetGameMode.ServerApi ? "summary-server.md" : "summary-local.md";
            string path = Path.Combine(summaryRoot, fileName);

            var sb = new StringBuilder();
            sb.AppendLine($"# SlappyBird Obfuscation Batch Summary ({gameMode})");
            sb.AppendLine();
            sb.AppendLine("| Variant | Applied Passes | Time (ms) | PDBs Removed | Output DLL Size (KB) |");
            sb.AppendLine("| --- | --- | ---: | ---: | ---: |");
            foreach (ObfuscationReport r in reports)
            {
                string passList = r.Passes.Count == 0
                    ? "None (Plain)"
                    : string.Join(", ", r.Passes.Select(p => p.PassId));
                long sizeKb = File.Exists(r.OutputAssemblyPath) ? new FileInfo(r.OutputAssemblyPath).Length / 1024 : 0;
                sb.AppendLine($"| `{r.VariantName}` | {passList} | {r.TotalElapsedMs} | {r.RemovedPdbFiles} | {sizeKb} |");
            }

            File.WriteAllText(path, sb.ToString());
        }

        private static void PrepareCleanOutputDirectory(string outputDir)
        {
            if (Directory.Exists(outputDir))
            {
                foreach (string file in Directory.GetFiles(outputDir))
                {
                    if (!string.Equals(Path.GetFileName(file), ".gitkeep", StringComparison.OrdinalIgnoreCase))
                    {
                        File.Delete(file);
                    }
                }

                foreach (string dir in Directory.GetDirectories(outputDir))
                {
                    Directory.Delete(dir, recursive: true);
                }
            }
            else
            {
                Directory.CreateDirectory(outputDir);
            }
        }

        private static void CopyDirectoryRecursive(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);
            foreach (string file in Directory.GetFiles(sourceDir))
            {
                string name = Path.GetFileName(file);
                if (string.Equals(name, ".gitkeep", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                File.Copy(file, Path.Combine(destDir, name), overwrite: true);
            }

            foreach (string subDir in Directory.GetDirectories(sourceDir))
            {
                string name = Path.GetFileName(subDir);
                CopyDirectoryRecursive(subDir, Path.Combine(destDir, name));
            }
        }

        private static string SanitizeFolderName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return "custom";
            }

            char[] invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(raw.Trim().Length);
            foreach (char ch in raw.Trim())
            {
                sb.Append(Array.IndexOf(invalid, ch) >= 0 || ch == ' ' ? '-' : ch);
            }

            string cleaned = sb.ToString().Trim('-', '.');
            return cleaned.Length == 0 ? "custom" : cleaned;
        }
    }
}
