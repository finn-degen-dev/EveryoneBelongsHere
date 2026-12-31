using System;
using System.Collections.Generic;
using EveryoneBelongsHere.Classroom;
using EveryoneBelongsHere.Lighting;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EveryoneBelongsHere.Editor
{
    public static class OfficeSceneSetup
    {
        private const string YumaStandingAssetPath = "Assets/Resources/Art/People/yuma_standing.png";
        private const string YumaStandingResourcePath = "Art/People/yuma_standing";
        private const string TeacherSittingAssetPath = "Assets/Resources/Art/People/teacher_sitting_office.png";
        private const string TeacherSittingResourcePath = "Art/People/teacher_sitting_office";
        private const string ChalkboardYumaNameAssetPath = "Assets/Resources/Art/Classroom/yumas_name_on_whiteboard.png";
        private const string ChalkboardYumaNameResourcePath = "Art/Classroom/yumas_name_on_whiteboard";
        private const string FoldedPapersAssetPath = "Assets/Resources/Art/Presentation/folded_papers.png";

        // Mirror axis matches Class 7-2 room.png center X (0.37) to office_room.png right-hand windows.
        private const float MirrorAxisX = 0.37f;

        [CliCommand("office", "build_in_scene", "Build and save TeachersOffice (with mirrored Inspector-editable OfficeLighting, sitting Teacher, standing Yuma, OfficeKeyboard on L3, OfficeDoor) and Classroom story props directly into SampleScene.unity", MainThreadRequired = true)]
        public static string BuildInScene()
        {
            if (Application.isPlaying)
                throw new InvalidOperationException("office.build_in_scene must be run in Edit Mode (stop Play Mode first).");

            ConfigureSprite(YumaStandingAssetPath, new Vector2(0.5f, 4f / 192f));
            var yumaBones = TeacherRigSetup.RigSpriteAsset(YumaStandingAssetPath);
            ConfigureSprite(TeacherSittingAssetPath, new Vector2(0.5f, 4f / 168f));
            ConfigureSprite(ChalkboardYumaNameAssetPath, new Vector2(0.5f, 0.5f), isReadable: true);
            ConfigureSprite(FoldedPapersAssetPath, new Vector2(0.5f, 0.5f));

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
                throw new InvalidOperationException("No valid active scene loaded.");

            // Remove any existing TeachersOffice root for idempotency
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "TeachersOffice")
                    UnityEngine.Object.DestroyImmediate(root);
            }

            Material litMaterial = null;
            var roomSr = GameObject.Find("Room")?.GetComponent<SpriteRenderer>();
            if (roomSr != null)
                litMaterial = roomSr.sharedMaterial;

            var officeRoot = new GameObject("TeachersOffice");

            // 1. Room shell
            CreateSpriteObject("OfficeRoom", officeRoot.transform, "Art/Office/office_room", Vector3.zero, -100, litMaterial);

            // 2. Desks (pivot = (0.5, 0.20) at 100 PPU for Y-axis depth sorting)
            var desksGo = new GameObject("OfficeDesks");
            desksGo.transform.SetParent(officeRoot.transform, false);

            var rightRow = CreateSpriteObject("OfficeDesk_RightRow", desksGo.transform, "Art/Office/office_right_row",
                new Vector3(2.425f, -0.902f, 0f), 0, litMaterial);
            AddRotatedBoxCollider(rightRow, new Vector2(0.05f, 0.85f), new Vector2(4.65f, 1.05f), -30f);

            var deskL1 = CreateSpriteObject("OfficeDesk_L1", desksGo.transform, "Art/Office/office_desk_l1",
                new Vector3(-1.525f, -0.428f, 0f), 0, litMaterial);
            AddRotatedBoxCollider(deskL1, new Vector2(0.05f, 0.35f), new Vector2(1.55f, 0.90f), -30f);

            var deskL2 = CreateSpriteObject("OfficeDesk_L2", desksGo.transform, "Art/Office/office_desk_l2",
                new Vector3(-0.090f, -1.244f, 0f), 0, litMaterial);
            AddRotatedBoxCollider(deskL2, new Vector2(0.05f, 0.35f), new Vector2(1.55f, 0.90f), -30f);

            // Teacher's desk (L3 — matches painted teacher_sitting_office.png chair position)
            var deskL3 = CreateSpriteObject("OfficeDesk_L3", desksGo.transform, "Art/Office/office_desk_l3",
                new Vector3(1.465f, -2.110f, 0f), 0, litMaterial);
            AddRotatedBoxCollider(deskL3, new Vector2(0.05f, 0.35f), new Vector2(1.55f, 0.90f), -30f);

            // 3. Isometric wall boundary colliders
            var wallsGo = new GameObject("OfficeWallColliders");
            wallsGo.transform.SetParent(officeRoot.transform, false);
            CreateWallEdge(wallsGo.transform, "Wall_BL", new Vector2(-4.00f, -1.27f), new Vector2(0.65f, -3.93f));
            CreateWallEdge(wallsGo.transform, "Wall_BR", new Vector2(0.65f, -3.93f), new Vector2(5.30f, -1.35f));
            CreateWallEdge(wallsGo.transform, "Wall_TL", new Vector2(-4.00f, -1.27f), new Vector2(0.35f, 1.38f));
            CreateWallEdge(wallsGo.transform, "Wall_TR", new Vector2(0.35f, 1.38f), new Vector2(5.30f, -1.35f));

            // 4. Mirrored Inspector-editable lighting cloned from Class 7-2
            var lightingGo = BuildOfficeLighting(officeRoot.transform);

            // 5. Teacher seated at OfficeDesk_L3 during call / Week 3 conversation
            var teacherSittingGo = CreateSpriteObject(
                "OfficeTeacherSitting",
                officeRoot.transform,
                TeacherSittingResourcePath,
                new Vector3(1.650f, -2.190f, 0f),
                sortingOrder: 0,
                litMaterial);
            teacherSittingGo.SetActive(false);

            // 6. Hotspots
            var hsGo = new GameObject("OfficeHotspots");
            hsGo.transform.SetParent(officeRoot.transform, false);

            // Laptop keyboard on Teacher's desk (OfficeDesk_L3)
            CreateHotspot(hsGo.transform, "OfficeKeyboard", "office_keyboard", "Laptop Keyboard", "office_desk",
                new Vector3(1.47f, -1.43f, 0f), new Vector2(0.72f, 0.56f));

            CreateHotspot(hsGo.transform, "OfficeDoor", "office_door", "Class 7-2 Door", "office_door",
                new Vector3(-2.32f, -1.62f, 0f), new Vector2(0.85f, 1.70f));

            CreateHotspot(hsGo.transform, "OfficeBanner", "office_board", "Exhibition Notice", "office_board",
                new Vector3(-2.55f, 0.95f, 0f), new Vector2(1.85f, 1.25f));

            // 7. Standing Yūma beside Teacher's desk (OfficeDesk_L3), facing right toward Teacher
            var yumaGo = new GameObject("OfficeYuma");
            yumaGo.transform.SetParent(hsGo.transform, false);
            yumaGo.transform.position = new Vector3(0.58f, -2.28f, 0f);
            yumaGo.transform.localScale = new Vector3(-1f, 1f, 1f);

            var yumaSr = yumaGo.AddComponent<SpriteRenderer>();
            yumaSr.sprite = Resources.Load<Sprite>(YumaStandingResourcePath);
            if (litMaterial != null) yumaSr.sharedMaterial = litMaterial;
            yumaSr.sortingOrder = 0;

            TeacherRigSetup.AttachSpriteSkinRig(yumaGo, yumaBones);
            yumaGo.AddComponent<YumaWalkAnimator>();

            var yumaCol = yumaGo.AddComponent<BoxCollider2D>();
            yumaCol.size = new Vector2(0.68f, 1.80f);
            yumaCol.offset = new Vector2(0f, 0.90f);
            yumaCol.isTrigger = true;

            var yumaHs = yumaGo.AddComponent<ClassroomHotspot>();
            yumaHs.Configure("office_yuma", "Yūma", "office_yuma_talk");
            yumaGo.SetActive(false);

            // Start inactive so Class 7-2 is active when opening the scene / Play Mode
            officeRoot.SetActive(false);

            // 8. Classroom story props (Scene 1 transfer: Yūma's name on chalkboard + standing Yūma)
            var classroom = FindInActiveScene("Classroom");
            if (classroom != null)
            {
                DestroyChildIfExists(classroom.transform, "ChalkboardYumaName");
                DestroyChildIfExists(classroom.transform, "ClassroomYumaStanding");

                var boardName = CreateSpriteObject(
                    "ChalkboardYumaName",
                    classroom.transform,
                    ChalkboardYumaNameResourcePath,
                    new Vector3(1.995f, 1.670f, 0f),
                    sortingOrder: -99,
                    litMaterial);
                boardName.AddComponent<ChalkboardWriteAnimator>();
                boardName.SetActive(false);

                var yumaFront = CreateSpriteObject(
                    "ClassroomYumaStanding",
                    classroom.transform,
                    YumaStandingResourcePath,
                    new Vector3(1.320f, -0.460f, 0f),
                    sortingOrder: 0,
                    litMaterial);
                TeacherRigSetup.AttachSpriteSkinRig(yumaFront, yumaBones);
                yumaFront.AddComponent<YumaWalkAnimator>();
                yumaFront.SetActive(false);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveOpenScenes();

            return $"Built and saved TeachersOffice + Classroom props in '{scene.name}' (OfficeLighting children={lightingGo.transform.childCount}, OfficeYuma={(yumaSr.sprite != null ? yumaSr.sprite.name : "null")}, TeacherSitting={(teacherSittingGo.GetComponent<SpriteRenderer>().sprite != null ? "ok" : "null")}).";
        }

        private static void DestroyChildIfExists(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
        }

        private static GameObject BuildOfficeLighting(Transform officeRoot)
        {
            var lightingGo = new GameObject("OfficeLighting");
            lightingGo.transform.SetParent(officeRoot, false);

            CloneMirroredObject("point light", "OfficePointLight", lightingGo.transform, mirrorRotZ: true);
            CloneMirroredObject("WindowNormalLight2D", "OfficeWindowNormalLight2D", lightingGo.transform, mirrorRotZ: true);
            CloneMirroredObject("DustMotes", "OfficeDustMotes", lightingGo.transform, mirrorRotZ: false);
            CloneMirroredObject("Shadow", "OfficeShadow", lightingGo.transform, mirrorRotZ: true);
            CloneMirroredObject("Shadow (1)", "OfficeShadow (1)", lightingGo.transform, mirrorRotZ: true);

            var godraysRoot = new GameObject("OfficeWindowGodrays");
            godraysRoot.transform.SetParent(lightingGo.transform, false);

            CloneMirroredGodray("WindowGodray (1)", "OfficeWindowGodray (1)", godraysRoot.transform);
            CloneMirroredGodray("WindowGodray (2)", "OfficeWindowGodray (2)", godraysRoot.transform);

            return lightingGo;
        }

        private static GameObject CloneMirroredObject(string sourceName, string targetName, Transform parent, bool mirrorRotZ)
        {
            var src = FindInActiveScene(sourceName);
            if (src == null)
            {
                Debug.LogWarning($"[OfficeSceneSetup] Source lighting object '{sourceName}' not found; skipping.");
                return null;
            }

            var clone = UnityEngine.Object.Instantiate(src, parent, false);
            clone.name = targetName;
            clone.SetActive(true);

            Vector3 p = src.transform.position;
            clone.transform.position = new Vector3(MirrorX(p.x), p.y, p.z);

            Vector3 euler = src.transform.eulerAngles;
            clone.transform.rotation = Quaternion.Euler(euler.x, euler.y, mirrorRotZ ? -euler.z : euler.z);
            clone.transform.localScale = src.transform.localScale;
            return clone;
        }

        private static void CloneMirroredGodray(string sourceName, string targetName, Transform parent)
        {
            var src = FindInActiveScene(sourceName);
            if (src == null)
            {
                Debug.LogWarning($"[OfficeSceneSetup] Source godray '{sourceName}' not found; skipping.");
                return;
            }

            var clone = UnityEngine.Object.Instantiate(src, parent, false);
            clone.name = targetName;
            clone.SetActive(true);

            Vector3 p = src.transform.position;
            clone.transform.position = new Vector3(MirrorX(p.x), p.y, p.z);
            clone.transform.rotation = Quaternion.identity;
            clone.transform.localScale = Vector3.one;

            var fe = clone.GetComponent<PerEdgeFreeformLight2D>();
            if (fe != null)
            {
                var so = new SerializedObject(fe);
                var ptsProp = so.FindProperty("points");
                var falloffProp = so.FindProperty("edgeFalloffs");
                if (ptsProp != null && falloffProp != null && ptsProp.arraySize >= 3)
                {
                    int n = ptsProp.arraySize;
                    var oldPts = new List<Vector2>(n);
                    var oldFalloffs = new List<float>(n);
                    for (int i = 0; i < n; i++)
                    {
                        oldPts.Add(ptsProp.GetArrayElementAtIndex(i).vector2Value);
                        oldFalloffs.Add(i < falloffProp.arraySize ? falloffProp.GetArrayElementAtIndex(i).floatValue : 0f);
                    }

                    // Negate X and reverse order to preserve CCW winding without negative scale
                    for (int k = 0; k < n; k++)
                    {
                        Vector2 op = oldPts[n - 1 - k];
                        ptsProp.GetArrayElementAtIndex(k).vector2Value = new Vector2(-op.x, op.y);
                        if (k < falloffProp.arraySize)
                            falloffProp.GetArrayElementAtIndex(k).floatValue = oldFalloffs[(n - 2 - k + n) % n];
                    }
                }

                var gsProp = so.FindProperty("gradientStart");
                if (gsProp != null)
                {
                    Vector2 gs = gsProp.vector2Value;
                    gsProp.vector2Value = new Vector2(-gs.x, gs.y);
                }

                var geProp = so.FindProperty("gradientEnd");
                if (geProp != null)
                {
                    Vector2 ge = geProp.vector2Value;
                    geProp.vector2Value = new Vector2(-ge.x, ge.y);
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                fe.RebuildMesh();
            }
        }

        private static float MirrorX(float x) => 2f * MirrorAxisX - x;

        private static GameObject FindInActiveScene(string name)
        {
            var scene = SceneManager.GetActiveScene();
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

        private static void ConfigureSprite(string assetPath, Vector2 pivot, bool isReadable = false)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = true;
            importer.isReadable = isReadable;

            var tis = new TextureImporterSettings();
            importer.ReadTextureSettings(tis);
            tis.spriteAlignment = (int)SpriteAlignment.Custom;
            tis.spritePivot = pivot;
            importer.SetTextureSettings(tis);
            importer.SaveAndReimport();
        }

        private static GameObject CreateSpriteObject(string name, Transform parent, string resourcePath, Vector3 worldPos, int sortingOrder, Material litMaterial)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Resources.Load<Sprite>(resourcePath);
            if (litMaterial != null) sr.sharedMaterial = litMaterial;
            sr.sortingOrder = sortingOrder;
            return go;
        }

        private static void AddRotatedBoxCollider(GameObject target, Vector2 offset, Vector2 size, float angleDeg)
        {
            var colGo = new GameObject("Collider");
            colGo.transform.SetParent(target.transform, false);
            colGo.transform.localPosition = offset;
            colGo.transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            var box = colGo.AddComponent<BoxCollider2D>();
            box.size = size;
        }

        private static void CreateWallEdge(Transform parent, string name, Vector2 a, Vector2 b)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Vector2 mid = (a + b) * 0.5f;
            Vector2 diff = b - a;
            go.transform.position = new Vector3(mid.x, mid.y, 0f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg);
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(diff.magnitude + 0.4f, 0.25f);
        }

        private static void CreateHotspot(Transform parent, string name, string id, string label, string sequenceId, Vector3 worldPos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = size;
            box.isTrigger = true;
            var hs = go.AddComponent<ClassroomHotspot>();
            hs.Configure(id, label, sequenceId);
        }
    }
}
