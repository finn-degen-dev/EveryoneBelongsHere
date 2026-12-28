using System;
using System.Collections.Generic;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;
using UnityEngine.U2D.Animation;

namespace EveryoneBelongsHere.Editor
{
    public static class TeacherRigSetup
    {
        private const string TeacherPath = "Assets/Resources/Art/People/teacher_standing.png";
        private const string YumaPath = "Assets/Resources/Art/People/yuma_standing.png";

        [CliCommand("art", "rig_teacher", "Rig teacher_standing with a 5-bone 2D skeleton and wire SpriteSkin on Teacher", MainThreadRequired = true)]
        public static string RigTeacher()
        {
            var bones = RigSpriteAsset(TeacherPath, out int vertCount, out int triCount);

            var teacher = FindInActiveScene("Teacher");
            if (teacher != null)
            {
                AttachSpriteSkinRig(teacher, bones);
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                EditorSceneManager.SaveOpenScenes();
            }

            return $"Rigged teacher_standing with 5 bones, {vertCount} vertices, {triCount} tris, and wired SpriteSkin.";
        }

        [CliCommand("art", "rig_yuma", "Rig yuma_standing with a 5-bone 2D skeleton and wire SpriteSkin on OfficeYuma and ClassroomYumaStanding", MainThreadRequired = true)]
        public static string RigYuma()
        {
            var bones = RigSpriteAsset(YumaPath, out int vertCount, out int triCount);
            int wired = 0;

            foreach (string targetName in new[] { "OfficeYuma", "ClassroomYumaStanding" })
            {
                var go = FindInActiveScene(targetName);
                if (go == null) continue;
                AttachSpriteSkinRig(go, bones);
                wired++;
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            return $"Rigged yuma_standing with 5 bones, {vertCount} vertices, {triCount} tris, wired {wired} GameObjects.";
        }

        public static SpriteBone[] RigSpriteAsset(string assetPath) => RigSpriteAsset(assetPath, out _, out _);

        public static SpriteBone[] RigSpriteAsset(string assetPath, out int vertCount, out int triCount)
        {
            var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) throw new Exception($"TextureImporter not found at {assetPath}");

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dp = factory.GetSpriteEditorDataProviderFromObject(ti);
            dp.InitSpriteEditorDataProvider();

            var rects = dp.GetSpriteRects();
            if (rects == null || rects.Length == 0)
                throw new Exception($"{assetPath} has no SpriteRects.");

            SpriteRect sRect = rects[0];
            GUID spriteId = sRect.spriteID;
            float w = sRect.rect.width;
            float h = sRect.rect.height;

            Vector2 pivotPx = new Vector2(w * sRect.pivot.x, h * sRect.pivot.y);

            var bones = new[]
            {
                new SpriteBone { name = "Hip",   guid = GUID.Generate().ToString(), parentId = -1, position = new Vector3(w * 0.50f - pivotPx.x, h * 0.45f - pivotPx.y, 0f), length = h * 0.12f, rotation = Quaternion.Euler(0, 0, 90f) },
                new SpriteBone { name = "Torso", guid = GUID.Generate().ToString(), parentId = 0,  position = new Vector3(0f, h * 0.05f, 0f),                                   length = h * 0.25f, rotation = Quaternion.identity },
                new SpriteBone { name = "Head",  guid = GUID.Generate().ToString(), parentId = 1,  position = new Vector3(h * 0.26f, 0f, 0f),                                   length = h * 0.18f, rotation = Quaternion.identity },
                new SpriteBone { name = "LegL",  guid = GUID.Generate().ToString(), parentId = 0,  position = new Vector3(0f, h * 0.12f, 0f),                                   length = h * 0.38f, rotation = Quaternion.Euler(0, 0, 180f) },
                new SpriteBone { name = "LegR",  guid = GUID.Generate().ToString(), parentId = 0,  position = new Vector3(0f, -h * 0.12f, 0f),                                  length = h * 0.38f, rotation = Quaternion.Euler(0, 0, 180f) }
            };

            var boneDp = dp.GetDataProvider<ISpriteBoneDataProvider>();
            boneDp.SetBones(spriteId, new List<SpriteBone>(bones));

            const int cols = 6;
            const int rows = 14;
            var verts = new List<Vertex2DMetaData>();
            var indices = new List<int>();

            for (int r = 0; r <= rows; r++)
            {
                float ny = (float)r / rows;
                float py = ny * h;
                for (int c = 0; c <= cols; c++)
                {
                    float nx = (float)c / cols;
                    float px = nx * w;

                    verts.Add(new Vertex2DMetaData
                    {
                        position = new Vector2(px, py),
                        boneWeight = ComputeWeight(nx, ny)
                    });
                }
            }

            int stride = cols + 1;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int i0 = r * stride + c;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    indices.Add(i0); indices.Add(i2); indices.Add(i1);
                    indices.Add(i1); indices.Add(i2); indices.Add(i3);
                }
            }

            var edges = new List<Vector2Int>();
            for (int c = 0; c < cols; c++)
            {
                edges.Add(new Vector2Int(c, c + 1));
                edges.Add(new Vector2Int(rows * stride + c, rows * stride + c + 1));
            }
            for (int r = 0; r < rows; r++)
            {
                edges.Add(new Vector2Int(r * stride, (r + 1) * stride));
                edges.Add(new Vector2Int(r * stride + cols, (r + 1) * stride + cols));
            }

            var meshDp = dp.GetDataProvider<ISpriteMeshDataProvider>();
            meshDp.SetVertices(spriteId, verts.ToArray());
            meshDp.SetIndices(spriteId, indices.ToArray());
            meshDp.SetEdges(spriteId, edges.ToArray());

            dp.Apply();
            ti.SaveAndReimport();

            vertCount = verts.Count;
            triCount = indices.Count / 3;
            return bones;
        }

        public static void AttachSpriteSkinRig(GameObject target, SpriteBone[] bones)
        {
            if (target == null || bones == null || bones.Length < 5) return;

            // Remove only existing Hip skeleton child so any unrelated children stay intact
            var oldHip = target.transform.Find("Hip");
            if (oldHip != null)
                UnityEngine.Object.DestroyImmediate(oldHip.gameObject);

            var skin = target.GetComponent<SpriteSkin>();
            if (skin == null) skin = target.AddComponent<SpriteSkin>();
            skin.autoRebind = false;

            var hip = new GameObject("Hip").transform;
            hip.SetParent(target.transform, false);
            hip.localPosition = bones[0].position / 100f;
            hip.localRotation = bones[0].rotation;

            var torso = new GameObject("Torso").transform;
            torso.SetParent(hip, false);
            torso.localPosition = bones[1].position / 100f;
            torso.localRotation = bones[1].rotation;

            var head = new GameObject("Head").transform;
            head.SetParent(torso, false);
            head.localPosition = bones[2].position / 100f;
            head.localRotation = bones[2].rotation;

            var legL = new GameObject("LegL").transform;
            legL.SetParent(hip, false);
            legL.localPosition = bones[3].position / 100f;
            legL.localRotation = bones[3].rotation;

            var legR = new GameObject("LegR").transform;
            legR.SetParent(hip, false);
            legR.localPosition = bones[4].position / 100f;
            legR.localRotation = bones[4].rotation;

            var so = new SerializedObject(skin);
            var rootProp = so.FindProperty("m_RootBone");
            var bonesProp = so.FindProperty("m_BoneTransforms");
            if (rootProp != null) rootProp.objectReferenceValue = hip;
            if (bonesProp != null)
            {
                bonesProp.arraySize = 5;
                bonesProp.GetArrayElementAtIndex(0).objectReferenceValue = hip;
                bonesProp.GetArrayElementAtIndex(1).objectReferenceValue = torso;
                bonesProp.GetArrayElementAtIndex(2).objectReferenceValue = head;
                bonesProp.GetArrayElementAtIndex(3).objectReferenceValue = legL;
                bonesProp.GetArrayElementAtIndex(4).objectReferenceValue = legR;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject FindInActiveScene(string name)
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return null;
            foreach (var root in scene.GetRootGameObjects())
            {
                var found = FindRecursive(root.transform, name);
                if (found != null) return found.gameObject;
            }
            return null;
        }

        private static Transform FindRecursive(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var found = FindRecursive(t.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        private static BoneWeight ComputeWeight(float nx, float ny)
        {
            // Bone indices: 0=Hip, 1=Torso, 2=Head, 3=LegL, 4=LegR
            if (ny >= 0.76f)
            {
                float t = Mathf.InverseLerp(0.76f, 0.84f, ny);
                return new BoneWeight { boneIndex0 = 2, weight0 = t, boneIndex1 = 1, weight1 = 1f - t };
            }
            if (ny >= 0.48f)
            {
                float t = Mathf.InverseLerp(0.48f, 0.56f, ny);
                return new BoneWeight { boneIndex0 = 1, weight0 = t, boneIndex1 = 0, weight1 = 1f - t };
            }
            if (ny >= 0.40f)
            {
                float legT = Mathf.InverseLerp(0.48f, 0.40f, ny);
                int legIdx = nx < 0.50f ? 3 : 4;
                return new BoneWeight { boneIndex0 = legIdx, weight0 = legT, boneIndex1 = 0, weight1 = 1f - legT };
            }
            int primary = nx < 0.50f ? 3 : 4;
            return new BoneWeight { boneIndex0 = primary, weight0 = 1f };
        }
    }
}
