using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace StandingWave.EditorTools
{
    /// <summary>Repeatable player builds. Run: -executeMethod StandingWave.EditorTools.ReleaseBuild.BuildMac (or the Tools menu).</summary>
    public static class ReleaseBuild
    {
        static string[] Scenes()
        {
            var list = new System.Collections.Generic.List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled) list.Add(s.path);
            return list.ToArray();
        }

        [MenuItem("Tools/StandingWave/Build macOS (Mono)")]
        public static void BuildMac()
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "macOS"));
            Directory.CreateDirectory(dir);
            var opts = new BuildPlayerOptions
            {
                scenes = Scenes(), locationPathName = Path.Combine(dir, "StandingWave.app"),
                target = BuildTarget.StandaloneOSX, options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"StandingWave macOS build: {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalErrors} errors, {report.summary.totalWarnings} warnings, {report.summary.totalTime.TotalSeconds:F0}s");
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Build failed: " + report.summary.result);
        }
    }
}
