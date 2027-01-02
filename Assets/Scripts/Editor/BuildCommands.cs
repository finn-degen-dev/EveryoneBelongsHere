using System;
using System.IO;
using System.Linq;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EveryoneBelongsHere.Editor
{
    public static class BuildCommands
    {
        public static void BuildWebGL()
        {
            string res = BuildPlayer("webgl");
            Debug.Log("[BuildCommands] " + res);
            if (!res.Contains("result=Succeeded"))
                EditorApplication.Exit(1);
        }

        [CliCommand("build", "player", "Build player for linux|windows|macos|webgl into Builds/<target>", MainThreadRequired = true)]
        public static string BuildPlayer(string target = "webgl")
        {
            if (EditorApplication.isPlaying)
                return "error: Cannot build while in Play Mode.";

            string key = (target ?? "webgl").Trim().ToLowerInvariant();
            BuildTarget buildTarget;
            BuildTargetGroup targetGroup;
            string outDir;
            string locationPathName;

            switch (key)
            {
                case "linux":
                    buildTarget = BuildTarget.StandaloneLinux64;
                    targetGroup = BuildTargetGroup.Standalone;
                    outDir = Path.Combine("Builds", "linux");
                    locationPathName = Path.Combine(outDir, "ThatSameClassroom.x86_64");
                    break;
                case "windows":
                    buildTarget = BuildTarget.StandaloneWindows64;
                    targetGroup = BuildTargetGroup.Standalone;
                    outDir = Path.Combine("Builds", "windows");
                    locationPathName = Path.Combine(outDir, "ThatSameClassroom.exe");
                    break;
                case "macos":
                    buildTarget = BuildTarget.StandaloneOSX;
                    targetGroup = BuildTargetGroup.Standalone;
                    outDir = Path.Combine("Builds", "macos");
                    locationPathName = Path.Combine(outDir, "ThatSameClassroom.app");
                    break;
                case "webgl":
                    buildTarget = BuildTarget.WebGL;
                    targetGroup = BuildTargetGroup.WebGL;
                    outDir = Path.Combine("Builds", "webgl");
                    locationPathName = outDir;
                    break;
                default:
                    return $"error: Unknown target '{target}'. Expected linux, windows, macos, or webgl.";
            }

            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => s.path)
                .ToArray();

            if (scenes.Length == 0)
                return "error: No enabled scenes in EditorBuildSettings.";

            if (Directory.Exists(outDir))
                Directory.Delete(outDir, recursive: true);
            Directory.CreateDirectory(outDir);

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = locationPathName,
                target = buildTarget,
                targetGroup = targetGroup,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            return $"target={key} result={summary.result} errors={summary.totalErrors} warnings={summary.totalWarnings} sizeBytes={summary.totalSize} timeSec={summary.totalTime.TotalSeconds:F1} output={locationPathName}";
        }
    }
}
