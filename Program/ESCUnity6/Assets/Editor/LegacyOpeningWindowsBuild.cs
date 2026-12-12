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

        // Give each standalone test build its own persistentDataPath and PlayerPrefs.
        // Keep the game's save discovery, locking and title flow identical to the normal build.
        public static void RunIsolated()
        {
            string target = Environment.GetEnvironmentVariable("ES2027_WIN64_OUTPUT");
            if (string.IsNullOrWhiteSpace(target) || Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(target))))
                throw new BuildFailedException("The isolated player requires a new, dedicated output directory.");

            var original = (PlayerSettings.productName, PlayerSettings.fullScreenMode,
                PlayerSettings.defaultIsNativeResolution, PlayerSettings.defaultScreenWidth, PlayerSettings.defaultScreenHeight);
            string product = "ESCUnity6-Test-" + Guid.NewGuid().ToString("N");
            try
            {
                PlayerSettings.productName = product;
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.defaultIsNativeResolution = false;
                PlayerSettings.defaultScreenWidth = 1280;
                PlayerSettings.defaultScreenHeight = 720;
                Build(true);
            }
            finally
            {
                (PlayerSettings.productName, PlayerSettings.fullScreenMode,
                    PlayerSettings.defaultIsNativeResolution, PlayerSettings.defaultScreenWidth, PlayerSettings.defaultScreenHeight) = original;
            }

            string info = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(target)),
                Path.GetFileNameWithoutExtension(target) + "_Data", "app.info");
            if (File.ReadAllLines(info).LastOrDefault() != product)
                throw new BuildFailedException("Cannot verify the test player's isolated product name.");
            Debug.Log("Isolated Win64 product verified: " + product);
        }

        [MenuItem("Tools/ESports Club/Build Windows x64")]
        public static void Run() => Build(false);

        private static void Build(bool isolated)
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
                target = BuildTarget.StandaloneWindows64,
                extraScriptingDefines = isolated ? new[] { "ES2027_STANDALONE_CHECK" } : Array.Empty<string>()
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Windows x64 build {report.summary.result}: {report.summary.totalErrors} errors.");

            Debug.Log($"Windows x64 club build succeeded: {output}");
        }
    }
}
