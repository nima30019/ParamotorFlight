using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class WebGLBuilder
{
    private const string OutputDir = "Builds/WebGL";

    [MenuItem("Paramotor/WebGL/Rebuild Scene + Build Production WebGL")]
    public static void BuildSceneAndWebGL()
    {
        ParamotorSceneBuilder.BuildCompleteScene();
        BuildProductionWebGL();
    }

    [MenuItem("Paramotor/WebGL/Build Production WebGL")]
    public static void BuildProductionWebGL()
    {
        Debug.Log("[WebGLBuilder] Starting ParamotorFlight Production WebGL Build...");

        // Ensure PlayerSettings & WebGL optimizations are applied cleanly
        WebGLOptimizer.ApplyPlayerSettings();

        // Use Gzip + Decompression Fallback so static HTTPS hosts (GitHub Pages / Cloudflare / Nginx)
        // serve 65-70% smaller .unityweb payloads reliably without requiring custom Content-Encoding headers!
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.nameFilesAsHashes = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.template = "PROJECT:ParamotorLocal";
        PlayerSettings.bundleVersion = "1.0.3";

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
        }

        if (Directory.Exists(OutputDir))
            Directory.Delete(OutputDir, recursive: true);
        Directory.CreateDirectory(OutputDir);

        string[] scenes = { "Assets/Scenes/ParamotorGame.unity" };
        BuildPlayerOptions opts = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = OutputDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(opts);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            // Add .nojekyll so GitHub Pages serves every asset cleanly without Jekyll filtering
            File.WriteAllText(Path.Combine(OutputDir, ".nojekyll"), "");
            Debug.Log($"[WebGLBuilder] SUCCEEDED! Output={Path.GetFullPath(OutputDir)}, TotalSize={summary.totalSize / (1024f * 1024f):F2} MB, Time={summary.totalTime.TotalSeconds:F1}s");
        }
        else
        {
            Debug.LogError($"[WebGLBuilder] FAILED! Result={summary.result}, Errors={summary.totalErrors}");
            EditorApplication.Exit(1);
        }
    }
}
