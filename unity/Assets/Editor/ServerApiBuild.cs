using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SlappyBird.Editor
{
    public static class ServerApiBuild
    {
        [MenuItem("SlappyBird/Build Server API (Windows x64)")]
        public static void BuildWindows()
        {
            if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone) != ScriptingImplementation.Mono2x)
            {
                throw new BuildFailedException("Select the Mono scripting backend for Windows before building.");
            }

            string output = Environment.GetEnvironmentVariable("SLAPPYBIRD_BUILD_OUTPUT");
            output = Path.GetFullPath(string.IsNullOrWhiteSpace(output)
                ? Path.Combine(Application.dataPath, "..", "..", "builds", "server-api")
                : output);
            Directory.CreateDirectory(output);
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                target = BuildTarget.StandaloneWindows64,
                locationPathName = Path.Combine(output, "SlappyBird.exe"),
                extraScriptingDefines = new[] { "SLAPPYBIRD_SERVER_API" }
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new BuildFailedException($"Server API build ended with {report.summary.result}.");
            }

            Debug.Log($"Server API build saved to {report.summary.outputPath}");
        }
    }
}
