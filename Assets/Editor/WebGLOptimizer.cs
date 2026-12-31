using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public static class WebGLOptimizer
{
    [MenuItem("Paramotor/WebGL/Apply All WebGL Optimizations")]
    public static void ApplyAllOptimizations()
    {
        ApplyPlayerSettings();
        OptimizeTexturesForWebGL();
        OptimizeAudioForWebGL();
        OptimizeMeshesForWebGL();
        Debug.Log("[WebGLOptimizer] All WebGL optimizations applied cleanly.");
    }

    [MenuItem("Paramotor/WebGL/1. Apply WebGL PlayerSettings")]
    public static void ApplyPlayerSettings()
    {
        PlayerSettings.companyName = "TopVision";
        PlayerSettings.productName = "Paramotor Flight";
        PlayerSettings.bundleVersion = "1.0.0";

        // Stripping & IL2CPP Master optimization for WebGL size & FPS
        PlayerSettings.stripEngineCode = true;
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Medium);
        PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.WebGL, Il2CppCompilerConfiguration.Master);

        // WebGL Settings (matches Ghayegh_Tondro proven fast-load local/web deployment)
        PlayerSettings.WebGL.template = "PROJECT:ParamotorLocal";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.decompressionFallback = false;
        PlayerSettings.WebGL.nameFilesAsHashes = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;
        PlayerSettings.WebGL.memorySize = 256;
        PlayerSettings.runInBackground = true;

        Debug.Log("[WebGLOptimizer] WebGL PlayerSettings configured (Template: ParamotorLocal, Master IL2CPP, 256MB).");
    }

    [MenuItem("Paramotor/WebGL/2. Apply WebGL Texture Overrides")]
    public static void OptimizeTexturesForWebGL()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture", new[] { "Assets" });
        int count = 0;

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) continue;
                if (path.Contains("/WebGLTemplates/") || path.Contains("/Font/") || path.Contains("/TextMesh Pro/"))
                    continue;

                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                // Ensure normal maps are properly tagged as NormalMap for crisp URP lighting!
                if (path.EndsWith("_Normal.png", System.StringComparison.OrdinalIgnoreCase) ||
                    path.EndsWith("_normal.png", System.StringComparison.OrdinalIgnoreCase))
                {
                    if (importer.textureType != TextureImporterType.NormalMap)
                    {
                        importer.textureType = TextureImporterType.NormalMap;
                    }
                }

                // Preserve alpha transparency on foliage leaves, smoke VFX, and UI icons
                bool isLeaf = path.IndexOf("Chinar_Leaves", System.StringComparison.OrdinalIgnoreCase) >= 0
                           || path.IndexOf("DatePalm", System.StringComparison.OrdinalIgnoreCase) >= 0
                           || path.IndexOf("Foliage", System.StringComparison.OrdinalIgnoreCase) >= 0;
                bool isVfx = path.Contains("/VFX/") || path.IndexOf("Vignette", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (isLeaf || isVfx)
                {
                    importer.alphaIsTransparency = true;
                    if (isLeaf)
                    {
                        importer.mipMapsPreserveCoverage = true;
                        importer.alphaTestReferenceValue = 0.36f;
                        importer.wrapMode = TextureWrapMode.Clamp;
                    }
                }

                // Seamless tiling on steppe plain, dirt roads, rocks, bark, asphalt, sidewalks, masonry & sandstone
                if (path.IndexOf("Asphalt", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf("Sidewalk", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf("Sandstone", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf("CityBackdrop", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf("Steppe_Plain", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf("Steppe_DirtTrack", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf("Steppe_AridRock", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf("Bark", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    importer.wrapMode = TextureWrapMode.Repeat;
                }

                bool isPlayerTrike = path.Contains("/Paramotor/") && path.Contains("Trike");
                bool isSkybox = path.IndexOf("CombatSky", System.StringComparison.OrdinalIgnoreCase) >= 0
                             || path.IndexOf("SteppeDaylight", System.StringComparison.OrdinalIgnoreCase) >= 0
                             || path.IndexOf("GoldenSteppe", System.StringComparison.OrdinalIgnoreCase) >= 0;
                bool isUI = path.Contains("/UI/") || importer.textureType == TextureImporterType.Sprite;

                if (isSkybox)
                {
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.mipmapEnabled = false;
                }

                var webgl = importer.GetPlatformTextureSettings("WebGL");
                webgl.overridden = true;

                if (isPlayerTrike || isSkybox)
                {
                    webgl.maxTextureSize = 2048;
                    webgl.textureCompression = TextureImporterCompression.CompressedHQ;
                }
                else if (isUI)
                {
                    webgl.maxTextureSize = 512;
                    webgl.textureCompression = TextureImporterCompression.CompressedHQ;
                    webgl.crunchedCompression = true;
                    webgl.compressionQuality = 90;
                }
                else
                {
                    // Wing, Aerial Props, Air Defense, Environment: 1024px crisp & ultra-lean for WebGL!
                    webgl.maxTextureSize = 1024;
                    webgl.textureCompression = TextureImporterCompression.CompressedHQ;
                    if (importer.textureType != TextureImporterType.NormalMap)
                    {
                        webgl.crunchedCompression = true;
                        webgl.compressionQuality = 80;
                    }
                }

                importer.SetPlatformTextureSettings(webgl);
                importer.SaveAndReimport();
                count++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[WebGLOptimizer] Applied WebGL texture overrides to {count} textures.");
    }

    [MenuItem("Paramotor/WebGL/3. Apply WebGL Audio Overrides")]
    public static void OptimizeAudioForWebGL()
    {
        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" });
        int count = 0;

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) continue;

                AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null) continue;

                var def = importer.defaultSampleSettings;
                def.preloadAudioData = true;
                importer.defaultSampleSettings = def;

                var settings = importer.GetOverrideSampleSettings("WebGL");
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.65f;
                settings.preloadAudioData = true;
                importer.SetOverrideSampleSettings("WebGL", settings);
                importer.SaveAndReimport();
                count++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[WebGLOptimizer] Applied WebGL Vorbis audio overrides to {count} clips.");
    }

    [MenuItem("Paramotor/WebGL/4. Apply WebGL Mesh Compression")]
    public static void OptimizeMeshesForWebGL()
    {
        string[] guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets" });
        int count = 0;

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) continue;

                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;

                bool isPlayer = path.Contains("/Paramotor/");
                bool isCustomNormalTree = path.Contains("Hunyuan_Oak") || path.Contains("Hunyuan_Eucalyptus") || path.Contains("Steppe_Scrub");
                bool isTerrain = path.Contains("Steppe_Terrain_Chunk");
                importer.isReadable = false;
                importer.importAnimation = false;
                importer.importCameras = false;
                importer.importLights = false;
                if (isCustomNormalTree)
                {
                    importer.importNormals = ModelImporterNormals.Import;
                }
                importer.meshCompression = (isPlayer || isTerrain)
                    ? ModelImporterMeshCompression.Low
                    : ModelImporterMeshCompression.Medium;
                importer.SaveAndReimport();
                count++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[WebGLOptimizer] Optimized {count} 3D models for WebGL.");
    }
}
