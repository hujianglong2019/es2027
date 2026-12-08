using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningWindowsBuild
    {
        private const string OpeningScene = "Assets/Scenes/LegacyOpeningLeaguePreview.unity";
        private const string DefaultOutput = "Builds/Win64/ESportsClub.exe";

        [MenuItem("Tools/ESports Club/Build Windows x64")]
        public static void Run()
        {
            string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0 || scenes[0] != OpeningScene)
                throw new BuildFailedException("Set the original club opening as the first enabled build scene.");

            string configuredOutput = Environment.GetEnvironmentVariable("ES2027_WIN64_OUTPUT");
            string output = Path.GetFullPath(string.IsNullOrWhiteSpace(configuredOutput) ? DefaultOutput : configuredOutput);
            if (!string.Equals(Path.GetExtension(output), ".exe", StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("The Windows build output must be an .exe file.");

            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Windows x64 build {report.summary.result}: {report.summary.totalErrors} errors.");

            Debug.Log($"Windows x64 club build succeeded: {output}");
        }
    }
}
