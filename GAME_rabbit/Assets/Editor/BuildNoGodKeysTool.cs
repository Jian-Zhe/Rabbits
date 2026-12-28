using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MiniProject.EditorTools
{
    public static class BuildNoGodKeysTool
    {
        [MenuItem("Tools/Build/Build Windows64 (No GodKeys)")]
        public static void BuildWindows64NoGodKeys()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string workspaceRoot = Directory.GetParent(projectRoot).FullName;
            string outputDir = Path.Combine(workspaceRoot, "GAME_rabbit_Build_NoGodKeys");
            string exePath = Path.Combine(outputDir, "GAME_rabbit.exe");

            if (Directory.Exists(outputDir))
            {
                Directory.Delete(outputDir, true);
            }
            Directory.CreateDirectory(outputDir);

            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => s.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                Debug.LogError("[BuildNoGodKeysTool] No enabled scenes found in EditorBuildSettings!");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
                extraScriptingDefines = new[] { "DISABLE_GOD_KEYS" }
            };

            Debug.Log($"[BuildNoGodKeysTool] Building {scenes.Length} scenes to {exePath} with DISABLE_GOD_KEYS...");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[BuildNoGodKeysTool] Build SUCCEEDED: {summary.totalSize / (1024f * 1024f):F2} MB in {summary.totalTime.TotalSeconds:F1}s -> {exePath}");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError($"[BuildNoGodKeysTool] Build FAILED: {summary.result} (errors: {summary.totalErrors})");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }
    }
}
