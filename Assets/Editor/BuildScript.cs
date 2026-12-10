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
    }
}
