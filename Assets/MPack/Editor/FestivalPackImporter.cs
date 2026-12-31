#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MusicFestivalPack.Editor
{
    /// <summary>
    /// Automatically applies Unity WebGL best-practice import settings for MusicFestivalPack
    /// assets and provides 1-click shader conversion between URP Lit and Built-in Standard
    /// so the package works seamlessly across any Unity project.
    /// </summary>
    public class FestivalPackImporter : AssetPostprocessor
    {
        private const string PackFolder = "Assets/MusicFestivalPack/";

        private bool IsPackAsset => assetPath.Replace("\\", "/").StartsWith(PackFolder);

        private void OnPreprocessModel()
        {
            if (!IsPackAsset) return;
            var importer = (ModelImporter)assetImporter;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.isReadable = false; // Cuts WebGL mesh RAM in half
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.optimizeMeshPolygons = true;
            importer.optimizeMeshVertices = true;
            importer.weldVertices = true;
            importer.generateSecondaryUV = true; // Clean Lightmap UVs for WebGL baking
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
        }

        private void OnPreprocessTexture()
        {
            if (!IsPackAsset) return;
            var importer = (TextureImporter)assetImporter;
            string lower = Path.GetFileName(assetPath).ToLowerInvariant();

            importer.mipmapEnabled = true;
            importer.isReadable = false;
            importer.anisoLevel = 4;

            // Hero assets & shared atlases at 1024px; small dressing props at 512px for ultra-low WebGL VRAM
            bool isSmallProp = lower.StartsWith("06_") || lower.StartsWith("07_")
                            || lower.StartsWith("08_") || lower.StartsWith("09_")
                            || lower.StartsWith("10_");
            int maxSize = isSmallProp ? 512 : 1024;

            if (lower.Contains("_normal"))
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
            }
            else if (lower.Contains("_metallicsmoothness"))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
            }

            importer.maxTextureSize = maxSize;
            importer.textureCompression = TextureImporterCompression.Compressed;

            var webgl = new TextureImporterPlatformSettings
            {
                name = "WebGL",
                overridden = true,
                maxTextureSize = maxSize,
                textureCompression = TextureImporterCompression.Compressed,
                crunchedCompression = !lower.Contains("_normal"),
                compressionQuality = 75
            };
            importer.SetPlatformTextureSettings(webgl);
        }

        [MenuItem("Tools/Music Festival Pack/Convert Materials To Current Pipeline (URP or Built-in)")]
        public static void ConvertMaterialsToActivePipeline()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader std = Shader.Find("Standard");
            bool useUrp = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline != null && urpLit != null;
            Shader targetShader = useUrp ? urpLit : std;
            if (targetShader == null)
            {
                Debug.LogError("[MusicFestivalPack] Could not locate URP Lit or Built-in Standard shader.");
                return;
            }

            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/MusicFestivalPack/Materials" });
            int updated = 0;
            foreach (string guid in matGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;

                Texture baseTex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                if (baseTex == null && mat.HasProperty("_MainTex")) baseTex = mat.GetTexture("_MainTex");
                Vector2 tiling = mat.HasProperty("_BaseMap") ? mat.GetTextureScale("_BaseMap")
                               : (mat.HasProperty("_MainTex") ? mat.GetTextureScale("_MainTex") : Vector2.one);
                Texture msTex = mat.HasProperty("_MetallicGlossMap") ? mat.GetTexture("_MetallicGlossMap") : null;
                Texture normTex = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
                Texture emTex = mat.HasProperty("_EmissionMap") ? mat.GetTexture("_EmissionMap") : null;
                Color emCol = mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black;

                mat.shader = targetShader;
                mat.enableInstancing = true;

                if (useUrp)
                {
                    mat.SetTexture("_BaseMap", baseTex);
                    mat.SetTextureScale("_BaseMap", tiling);
                    mat.SetColor("_BaseColor", Color.white);
                    if (msTex != null)
                    {
                        mat.SetTexture("_MetallicGlossMap", msTex);
                        mat.SetFloat("_Metallic", 1f);
                        mat.SetFloat("_Smoothness", 1f);
                        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    }
                    if (normTex != null)
                    {
                        mat.SetTexture("_BumpMap", normTex);
                        mat.SetFloat("_BumpScale", 1f);
                        mat.EnableKeyword("_NORMALMAP");
                    }
                    if (emTex != null)
                    {
                        mat.SetTexture("_EmissionMap", emTex);
                        mat.SetColor("_EmissionColor", emCol);
                        mat.EnableKeyword("_EMISSION");
                    }
                }
                else
                {
                    mat.SetTexture("_MainTex", baseTex);
                    mat.SetTextureScale("_MainTex", tiling);
                    mat.SetColor("_Color", Color.white);
                    if (msTex != null)
                    {
                        mat.SetTexture("_MetallicGlossMap", msTex);
                        mat.SetFloat("_Metallic", 1f);
                        mat.SetFloat("_GlossMapScale", 1f);
                        mat.EnableKeyword("_METALLICGLOSSMAP");
                    }
                    if (normTex != null)
                    {
                        mat.SetTexture("_BumpMap", normTex);
                        mat.SetFloat("_BumpScale", 1f);
                        mat.EnableKeyword("_NORMALMAP");
                    }
                    if (emTex != null)
                    {
                        mat.SetTexture("_EmissionMap", emTex);
                        mat.SetColor("_EmissionColor", emCol);
                        mat.EnableKeyword("_EMISSION");
                    }
                }
                EditorUtility.SetDirty(mat);
                updated++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[MusicFestivalPack] Converted {updated} materials to {targetShader.name}.");
        }
    }
}
#endif
