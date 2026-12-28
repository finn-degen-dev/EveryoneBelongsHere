using System;
using System.IO;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EveryoneBelongsHere.Editor
{
    public static class StaticFilmGrainSetup
    {
        private const string ShaderPath = "Assets/Resources/Shaders/StaticFilmGrain.shader";
        private const string MaterialPath = "Assets/Resources/Art/Materials/StaticFilmGrain.mat";
        private const string Renderer2DPath = "Assets/Settings/Renderer2D.asset";
        private const string VolumeProfilePath = "Assets/Scenes/SampleScene/Global Volume Profile.asset";
        private const string FeatureName = "StaticFilmGrain";

        private static readonly string[] SingleSpritePaths =
        {
            "Assets/Resources/Art/People/yuma.png",
            "Assets/Resources/Art/Intro/intro_1.png",
            "Assets/Resources/Art/Intro/intro_2.png",
            "Assets/Resources/Art/Intro/intro_3.png",
            "Assets/Resources/Art/Intro/intro_4.png"
        };

        [CliCommand("art", "setup_static_grain", "Import new intro/portrait sprites, disable animated URP FilmGrain, and wire constant StaticFilmGrain FullScreenPassRendererFeature on Renderer2D", MainThreadRequired = true)]
        public static string SetupStaticGrain()
        {
            if (Application.isPlaying)
                throw new InvalidOperationException("art.setup_static_grain must be run in Edit Mode.");

            // 1. Configure imported sprites (100 PPU, uncompressed Single Sprite)
            int spritesConfigured = 0;
            foreach (string path in SingleSpritePaths)
            {
                if (!File.Exists(path)) continue;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;

                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = 100f;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.mipmapEnabled = false;
                imp.filterMode = FilterMode.Bilinear;
                imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
                spritesConfigured++;
            }

            // 2. Disable animated FilmGrain on Global Volume Profile (preserve Bloom and other overrides)
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            bool disabledVolumeGrain = false;
            if (profile != null && profile.TryGet<FilmGrain>(out var fg))
            {
                fg.active = false;
                EditorUtility.SetDirty(fg);
                EditorUtility.SetDirty(profile);
                disabledVolumeGrain = true;
            }

            // 3. Create/update StaticFilmGrain.mat using URP's Medium01 film grain texture
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null)
                shader = Shader.Find("EveryoneBelongsHere/StaticFilmGrain");
            if (shader == null)
                throw new Exception($"Shader not found at {ShaderPath}");

            string[] grainGuids = AssetDatabase.FindAssets("Medium01 t:Texture2D");
            Texture2D grainTex = null;
            foreach (string guid in grainGuids)
            {
                string gp = AssetDatabase.GUIDToAssetPath(guid);
                if (gp.Contains("FilmGrain/Medium01"))
                {
                    grainTex = AssetDatabase.LoadAssetAtPath<Texture2D>(gp);
                    break;
                }
            }
            if (grainTex == null && grainGuids.Length > 0)
                grainTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(grainGuids[0]));
            if (grainTex == null)
                throw new Exception("Could not locate URP Medium01 film grain texture.");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(MaterialPath));
                mat = new Material(shader) { name = FeatureName };
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetTexture("_GrainTex", grainTex);
            mat.SetFloat("_Intensity", 0.474f);
            mat.SetFloat("_Response", 0.8f);
            mat.SetFloat("_GrainScale", 1.0f);
            EditorUtility.SetDirty(mat);

            // 4. Add/replace FullScreenPassRendererFeature on Renderer2D.asset
            var r2d = AssetDatabase.LoadAssetAtPath<Renderer2DData>(Renderer2DPath);
            if (r2d == null)
                throw new Exception($"Renderer2DData not found at {Renderer2DPath}");

            var so = new SerializedObject(r2d);
            var listProp = so.FindProperty("m_RendererFeatures");
            var mapProp = so.FindProperty("m_RendererFeatureMap");
            if (listProp == null)
                throw new Exception("m_RendererFeatures property not found on Renderer2DData.");

            // Remove existing StaticFilmGrain feature entries and sub-assets for idempotency
            for (int i = listProp.arraySize - 1; i >= 0; i--)
            {
                var elem = listProp.GetArrayElementAtIndex(i).objectReferenceValue;
                if (elem != null && elem.name == FeatureName)
                {
                    listProp.DeleteArrayElementAtIndex(i);
                    if (mapProp != null && i < mapProp.arraySize)
                        mapProp.DeleteArrayElementAtIndex(i);
                    UnityEngine.Object.DestroyImmediate(elem, allowDestroyingAssets: true);
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            var feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
            feature.name = FeatureName;
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
            feature.fetchColorBuffer = true;
            feature.requirements = ScriptableRenderPassInput.None;
            feature.passMaterial = mat;
            feature.passIndex = 0;
            feature.bindDepthStencilAttachment = false;
            feature.SetActive(true);

            AssetDatabase.AddObjectToAsset(feature, r2d);

            so = new SerializedObject(r2d);
            listProp = so.FindProperty("m_RendererFeatures");
            mapProp = so.FindProperty("m_RendererFeatureMap");

            int newIdx = listProp.arraySize;
            listProp.InsertArrayElementAtIndex(newIdx);
            listProp.GetArrayElementAtIndex(newIdx).objectReferenceValue = feature;

            if (mapProp != null)
            {
                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId))
                {
                    mapProp.InsertArrayElementAtIndex(newIdx);
                    mapProp.GetArrayElementAtIndex(newIdx).longValue = localId;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            r2d.SetDirty();
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(r2d);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return $"Configured {spritesConfigured} sprites, disabledVolumeGrain={disabledVolumeGrain}, material={MaterialPath} (tex={grainTex.name}, int=0.474, resp=0.8), wired {FeatureName} on {Renderer2DPath}.";
        }
    }
}
