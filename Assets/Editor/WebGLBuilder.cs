using System;
using System.IO;
using DroneVision;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class WebGLBuilder
{
    private const string ScenePath = "Assets/Scenes/ParamotorGame.unity";
    private const string OutputDir = "Builds/WebGL";

    /// <summary>
    /// Non-destructively optimizes the EXISTING ParamotorGame.unity scene for high-FPS WebGL
    /// (preserves all manual scene & material edits while eliminating shadow/draw-call/CV bottlenecks!).
    /// </summary>
    [MenuItem("Paramotor/WebGL/Optimize Current Scene (Non-Destructive)")]
    public static void OptimizeCurrentSceneForWebGL()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        int shadowsTrimmed = 0;
        int probesTrimmed = 0;

        // 1. Reduce MediaPipe CPU contention during gameplay (still silky smooth with exponential interpolation)
        foreach (var vision in UnityEngine.Object.FindObjectsByType<DroneVisionInput>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            vision.numPoses = 2;
            vision.maxFps = 12;
            EditorUtility.SetDirty(vision);
        }

        // 2. Trim excessive far clip plane & FXAA full-screen pass on Main Camera
        foreach (var cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (cam.farClipPlane > 440f)
                cam.farClipPlane = 440f;
            var urpCam = cam.GetComponent<UniversalAdditionalCameraData>();
            if (urpCam != null)
            {
                urpCam.antialiasing = AntialiasingMode.None;
                urpCam.requiresColorOption = CameraOverrideOption.Off;
                urpCam.requiresDepthOption = CameraOverrideOption.Off;
                EditorUtility.SetDirty(urpCam);
            }
            EditorUtility.SetDirty(cam);
        }

        // 3. Trim redundant shadow casters & probe lookups on terrain, distant outer trees, rocks, scrub & horizon mountains
        foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string fullName = GetHierarchyPath(mr.transform);
            bool isNonHeroShadow =
                fullName.Contains("DistantSteppeTree") ||
                fullName.Contains("FieldRock") ||
                fullName.Contains("SteppeScrubRoot") ||
                fullName.Contains("RockScrub") ||
                fullName.Contains("SteppeOakMate") ||
                fullName.Contains("Steppe_Terrain") ||
                fullName.Contains("SteppePlain") ||
                fullName.Contains("HorizonSkirt") ||
                fullName.Contains("HorizonMountain") ||
                fullName.Contains("FarHorizon");

            if (isNonHeroShadow && mr.shadowCastingMode != ShadowCastingMode.Off)
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                shadowsTrimmed++;
                EditorUtility.SetDirty(mr);
            }

            if (mr.lightProbeUsage != LightProbeUsage.Off || mr.reflectionProbeUsage != ReflectionProbeUsage.Off)
            {
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                probesTrimmed++;
                EditorUtility.SetDirty(mr);
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[WebGLBuilder] Non-destructive WebGL optimization complete: ShadowsTrimmed={shadowsTrimmed}, ProbesTrimmed={probesTrimmed}");
    }

    private static string GetHierarchyPath(Transform t)
    {
        string path = t.name;
        Transform cur = t.parent;
        int depth = 0;
        while (cur != null && depth < 5)
        {
            path = cur.name + "/" + path;
            cur = cur.parent;
            depth++;
        }
        return path;
    }

    [MenuItem("Paramotor/WebGL/Optimize Scene + Build Production WebGL")]
    public static void OptimizeAndBuildProductionWebGL()
    {
        OptimizeCurrentSceneForWebGL();
        BuildProductionWebGL();
    }

    [MenuItem("Paramotor/WebGL/Rebuild Scene + Build Production WebGL")]
    public static void BuildSceneAndWebGL()
    {
        ParamotorSceneBuilder.BuildCompleteScene();
        OptimizeCurrentSceneForWebGL();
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
        PlayerSettings.bundleVersion = "1.0.5";

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
        }

        if (Directory.Exists(OutputDir))
            Directory.Delete(OutputDir, recursive: true);
        Directory.CreateDirectory(OutputDir);

        string[] scenes = { ScenePath };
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
