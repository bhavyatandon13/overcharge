#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Overcharge.EditorTools
{
    /// <summary>
    /// One-click WebGL build. Run from the command line with:
    ///   Unity -batchmode -quit -projectPath unity -executeMethod Overcharge.EditorTools.BuildScript.BuildWebGL -logFile -
    /// Output goes to /web/public so Vercel can serve it directly.
    /// </summary>
    public static class BuildScript
    {
        [MenuItem("Overcharge/Build WebGL")]
        public static void BuildWebGL()
        {
            // The Unity project lives in /unity, the web project in /web (siblings).
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string outDir = Path.GetFullPath(Path.Combine(projectRoot, "..", "web", "public"));
            Directory.CreateDirectory(outDir);

            // Gzip + decompression fallback works on Vercel without special server headers.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.High);
            PlayerSettings.WebGL.template = "PROJECT:Overcharge";
            // New version string every build: the template adds it to the file URLs so browsers never mix
            // an old cached framework file with a new .wasm file.
            PlayerSettings.bundleVersion = "0.2." + DateTime.UtcNow.ToString("yyyyMMddHHmm");
            // OVERCHARGE_FAST=1 gives much faster (but slower-running) builds for quick iteration; the
            // final deploy leaves it unset so the game is built for runtime speed.
            bool fast = Environment.GetEnvironmentVariable("OVERCHARGE_FAST") == "1";
            UnityEditor.WebGL.UserBuildSettings.codeOptimization = fast
                ? UnityEditor.WebGL.WasmCodeOptimization.BuildTimes
                : UnityEditor.WebGL.WasmCodeOptimization.RuntimeSpeed;

            var options = new BuildPlayerOptions
            {
                scenes = GetEnabledScenes(),
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("WebGL build failed: " + report.summary.result);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            Debug.Log("WebGL build OK -> " + outDir + " (" + report.summary.totalSize / (1024 * 1024) + " MB)");
        }

        /// <summary>Quick Windows build used only to take real screenshots (see AutoShots). Not shipped.</summary>
        public static void BuildWindowsShots()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string exe = Path.GetFullPath(Path.Combine(projectRoot, "..", "builds", "win", "Overcharge.exe"));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = GetEnabledScenes(), locationPathName = exe,
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.None,
            });
            Debug.Log("Windows build: " + report.summary.result + " -> " + exe);
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        private static string[] GetEnabledScenes()
        {
            var scenes = EditorBuildSettings.scenes;
            var list = new System.Collections.Generic.List<string>();
            foreach (var s in scenes) if (s.enabled) list.Add(s.path);
            return list.ToArray();
        }
    }
}
#endif
