using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Foosball.Editor
{
    /// <summary>
    /// WebGL build. Run from the command line (use run-unity.sh — it uses the nochown shim):
    ///   ./run-unity.sh -batchmode -nographics -executeMethod Foosball.Editor.BuildScript.BuildWebGL -quit
    /// Output: ~/workspace/unity-games/Foosball3D-Build/WebGL
    /// </summary>
    public static class BuildScript
    {
        public static void BuildWebGL()
        {
            // Brotli compression (smallest) + Decompression Fallback ON, so
            // the build also loads from a plain static server that does not
            // send Content-Encoding: br (e.g. python -m http.server).
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;

            var scenes = new[] { "Assets/Scenes/Game.unity" };
            string outputPath = System.Environment.GetEnvironmentVariable("HOME")
                + "/workspace/unity-games/Foosball3D-Build/WebGL";

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None,
            };

            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"Foosball WebGL build result: {report.summary.result} " +
                      $"({report.summary.totalSize / 1024 / 1024} MB, " +
                      $"{report.summary.totalTime.TotalSeconds:F1}s)");
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("Foosball WebGL build FAILED.");
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Android APK build (debug-signed with the default debug keystore,
        /// sideloadable; NOT an AAB / release build). Run from the command line:
        ///   ./run-unity.sh -batchmode -nographics -executeMethod Foosball.Editor.BuildScript.BuildAndroid -quit
        /// Output: ~/workspace/unity-games/Foosball3D-Build/Android/Foosball3D.apk
        /// </summary>
        public static void BuildAndroid()
        {
            // Debug keystore so the APK installs directly (sideload).
            PlayerSettings.Android.useCustomKeystore = false;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.development = false;

            var scenes = new[] { "Assets/Scenes/Game.unity" };
            string outputDir = System.Environment.GetEnvironmentVariable("HOME")
                + "/workspace/unity-games/Foosball3D-Build/Android";
            Directory.CreateDirectory(outputDir);
            string outputPath = outputDir + "/Foosball3D.apk";

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };

            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"Foosball Android build result: {report.summary.result} " +
                      $"({report.summary.totalSize / 1024 / 1024} MB, " +
                      $"{report.summary.totalTime.TotalSeconds:F1}s)");
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("Foosball Android build FAILED.");
                EditorApplication.Exit(1);
            }
        }
    }
}
