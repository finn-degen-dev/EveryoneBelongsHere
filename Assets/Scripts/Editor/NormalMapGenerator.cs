using System.IO;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace EveryoneBelongsHere.Editor
{
    public static class NormalMapGenerator
    {
        private static readonly string[] TargetTextures =
        {
            "Assets/Resources/Art/Classroom/room.png",
            "Assets/Resources/Art/Classroom/chairs_and_tables.png",
            "Assets/Resources/Art/Office/office_room.png",
            "Assets/Resources/Art/Office/office_right_row.png",
            "Assets/Resources/Art/Office/office_desk_l1.png",
            "Assets/Resources/Art/Office/office_desk_l2.png",
            "Assets/Resources/Art/Office/office_desk_l3.png",
            "Assets/Resources/Art/People/students_seated_left.png",
            "Assets/Resources/Art/People/students_seated_right.png"
        };

        [CliCommand("art", "generate_normals", "Generate smooth fake 2D normal maps for classroom sprites, attach as _NormalMap, and enable a normal-lit window Light2D", MainThreadRequired = true)]
        public static string GenerateNormals()
        {
            int count = 0;
            foreach (string assetPath in TargetTextures)
            {
                if (!File.Exists(assetPath)) continue;

                string dir = Path.GetDirectoryName(assetPath);
                string stem = Path.GetFileNameWithoutExtension(assetPath);
                string normalPath = Path.Combine(dir, stem + "_n.png").Replace('\\', '/');

                bool isRoom = stem == "room" || stem == "office_room";
                float strength = isRoom ? 1.8f : 2.6f;
                GenerateNormalPng(assetPath, normalPath, strength, isRoom);

                AssetDatabase.ImportAsset(normalPath, ImportAssetOptions.ForceUpdate);
                var normImporter = AssetImporter.GetAtPath(normalPath) as TextureImporter;
                if (normImporter != null)
                {
                    normImporter.textureType = TextureImporterType.NormalMap;
                    normImporter.sRGBTexture = false;
                    normImporter.alphaIsTransparency = false;
                    normImporter.filterMode = FilterMode.Bilinear;
                    normImporter.mipmapEnabled = false;
                    normImporter.SaveAndReimport();
                }

                var normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                var srcImporter = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (srcImporter != null && normalTex != null)
                {
                    srcImporter.secondarySpriteTextures = new[]
                    {
                        new SecondarySpriteTexture
                        {
                            name = "_NormalMap",
                            texture = normalTex
                        }
                    };
                    srcImporter.SaveAndReimport();
                    count++;
                }
            }

            EnsureNormalMapLight2D();
            AssetDatabase.SaveAssets();
            return $"Generated and wired {count} normal maps + configured WindowNormalLight2D.";
        }

        private static void GenerateNormalPng(string srcPath, string dstPath, float strength, bool isRoom)
        {
            byte[] bytes = File.ReadAllBytes(srcPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(bytes);

            int w = tex.width;
            int h = tex.height;
            Color32[] pixels = tex.GetPixels32();
            float[] lum = new float[w * h];

            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 c = pixels[i];
                float a = c.a / 255f;
                float l = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
                // Weight by alpha so transparent silhouettes create smooth outer bevels
                lum[i] = l * a;
            }

            // Two-pass separable box blur (radius 3) to suppress paper-grain noise while keeping structural edges
            float[] blur = BoxBlur(lum, w, h, 3);
            blur = BoxBlur(blur, w, h, 2);

            Color32[] outPx = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                int ym1 = Mathf.Max(0, y - 1);
                int yp1 = Mathf.Min(h - 1, y + 1);
                float ny = (float)y / h;

                for (int x = 0; x < w; x++)
                {
                    int xm1 = Mathf.Max(0, x - 1);
                    int xp1 = Mathf.Min(w - 1, x + 1);

                    // Sobel X and Y
                    float tl = blur[yp1 * w + xm1];
                    float t  = blur[yp1 * w + x];
                    float tr = blur[yp1 * w + xp1];
                    float l  = blur[y * w + xm1];
                    float r  = blur[y * w + xp1];
                    float bl = blur[ym1 * w + xm1];
                    float b  = blur[ym1 * w + x];
                    float br = blur[ym1 * w + xp1];

                    float dX = (tr + 2f * r + br) - (tl + 2f * l + bl);
                    float dY = (tl + 2f * t + tr) - (bl + 2f * b + br);

                    Vector3 n = new Vector3(-dX * strength, -dY * strength, 1f);

                    if (isRoom)
                    {
                        float nx = (float)x / w;
                        // Subtle isometric room plane bias: left wall faces right, right wall faces left
                        if (ny > 0.42f && pixels[y * w + x].a > 20)
                        {
                            if (nx < 0.50f) n += new Vector3(0.22f, -0.06f, 0f);
                            else n += new Vector3(-0.22f, -0.06f, 0f);
                        }
                    }

                    n.Normalize();
                    byte nr = (byte)Mathf.Clamp((n.x * 0.5f + 0.5f) * 255f, 0f, 255f);
                    byte ng = (byte)Mathf.Clamp((n.y * 0.5f + 0.5f) * 255f, 0f, 255f);
                    byte nb = (byte)Mathf.Clamp((n.z * 0.5f + 0.5f) * 255f, 0f, 255f);
                    outPx[y * w + x] = new Color32(nr, ng, nb, 255);
                }
            }

            var outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            outTex.SetPixels32(outPx);
            outTex.Apply();
            File.WriteAllBytes(dstPath, outTex.EncodeToPNG());

            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(outTex);
        }

        private static float[] BoxBlur(float[] src, int w, int h, int radius)
        {
            float[] tmp = new float[w * h];
            float[] dst = new float[w * h];
            int win = radius * 2 + 1;

            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    float sum = 0f;
                    for (int k = -radius; k <= radius; k++)
                        sum += src[row + Mathf.Clamp(x + k, 0, w - 1)];
                    tmp[row + x] = sum / win;
                }
            }

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float sum = 0f;
                    for (int k = -radius; k <= radius; k++)
                        sum += tmp[Mathf.Clamp(y + k, 0, h - 1) * w + x];
                    dst[y * w + x] = sum / win;
                }
            }
            return dst;
        }

        private static void EnsureNormalMapLight2D()
        {
            var existing = GameObject.Find("WindowNormalLight2D");
            if (existing == null)
            {
                existing = new GameObject("WindowNormalLight2D");
                var classroom = GameObject.Find("Classroom");
                if (classroom != null)
                    existing.transform.SetParent(classroom.transform, false);
                existing.transform.position = new Vector3(-3.2f, 2.4f, 0f);
            }

            var light = existing.GetComponent<Light2D>();
            if (light == null) light = existing.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = new Color(1.0f, 0.96f, 0.86f, 1f);
            light.intensity = 0.42f;
            light.pointLightInnerRadius = 2.0f;
            light.pointLightOuterRadius = 14.0f;
            light.falloffIntensity = 0.65f;

            var so = new SerializedObject(light);
            var qProp = so.FindProperty("m_NormalMapQuality");
            if (qProp != null) qProp.intValue = (int)Light2D.NormalMapQuality.Accurate;
            var dProp = so.FindProperty("m_NormalMapDistance");
            if (dProp != null) dProp.floatValue = 3.5f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var global = Object.FindAnyObjectByType<Light2D>();
            if (global != null && global.lightType == Light2D.LightType.Global)
                global.intensity = 0.72f;

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
        }
    }
}
