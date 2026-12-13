using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Builds the phone test APK with the shipping player profile. Debug keystore is fine for
    /// sideloading; the store build will need a release keystore later.
    /// </summary>
    public static class AndroidBuild
    {
        private const string OutputFolder = "Builds";
        private const string ApkName = "ClockIdle.apk";

        [MenuItem("StudioClock/Build Android APK")]
        public static void Build()
        {
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.development = false;
            EditorUserBuildSettings.allowDebugging = false;
            PlayerSettings.Android.useCustomKeystore = false;

            string[] scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[AndroidBuild] No enabled scenes in Build Settings.");
                Exit(1);
                return;
            }

            Directory.CreateDirectory(OutputFolder);
            string outputPath = Path.Combine(OutputFolder, ApkName);

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError(
                    $"[AndroidBuild] Failed: {summary.result}, " +
                    $"{summary.totalErrors} error(s).");
                Exit(1);
                return;
            }

            Debug.Log(
                $"[AndroidBuild] APK ready: {Path.GetFullPath(outputPath)} " +
                $"({summary.totalSize / (1024f * 1024f):0.0} MB, {summary.totalTime}).");
            Exit(0);
        }

        private static void Exit(int code)
        {
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(code);
            }
        }
    }
}
