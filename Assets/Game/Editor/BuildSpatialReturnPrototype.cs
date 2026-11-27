using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRCleanupSim.Editor
{
    /// <summary>Builds a return-to-location VR prototype while reusing the existing SampleScene XR rig.</summary>
    public static class BuildSpatialReturnPrototype
    {
        const string SourceScene = "Assets/Scenes/SampleScene.unity";
        const string ScenePath = "Assets/Game/Scenes/CleanupPrototype.unity";
        const string BackupPath = "Assets/Game/Backups/CleanupPrototype.pre-release-snap.unity";

        [MenuItem("VR Cleanup Sim/Build Spatial Return Prototype")]
        public static void Run()
        {
            EnsureFolders();
            if (!File.Exists(BackupPath))
            {
                File.Copy(ScenePath, BackupPath);
                Debug.Log($"Backed up previous prototype scene to {BackupPath}");
            }

            ItemDefinition plastic = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/Game/Data/plastic-bottle.asset");
            ItemDefinition paper = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/Game/Data/paper-waste.asset");
            ItemDefinition metal = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/Game/Data/metal-can.asset");
            GameObject plasticPrefab = EnsureItemPrefab("Assets/Game/Prefabs/Items/Plastic-Bottle.prefab");
            GameObject paperPrefab = EnsureItemPrefab("Assets/Game/Prefabs/Items/Paper-Waste.prefab");
            GameObject metalPrefab = EnsureItemPrefab("Assets/Game/Prefabs/Items/Metal-Can.prefab");

            Material environmentMaterial = CreateMaterial("Return_Environment", new Color(0.25f, 0.28f, 0.32f));
            Material woodMaterial = CreateMaterial("Return_Wood", new Color(0.38f, 0.23f, 0.12f));
            Material accentMaterial = CreateMaterial("Return_Accent", new Color(0.18f, 0.36f, 0.48f));
            Material labelMaterial = CreateMaterial("Return_Label", new Color(0.82f, 0.9f, 0.95f));
            Material ghostMaterial = CreateGhostMaterial();
            GameObject guidanceWidgetPrefab = CreateGuidanceWidgetPrefab();

            Scene scene = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not create the spatial return scene from SampleScene.");
            scene = SceneManager.GetActiveScene();

            GameObject gameplayRoot = new GameObject("Spatial Return Gameplay");
            SceneManager.MoveGameObjectToScene(gameplayRoot, scene);
            Transform environmentRoot = new GameObject("Environment and Destinations").transform;
            environmentRoot.SetParent(gameplayRoot.transform, false);
            Transform stagingRoot = new GameObject("Misplaced Objects").transform;
            stagingRoot.SetParent(gameplayRoot.transform, false);
            Transform guidanceRoot = new GameObject("Spatial Guidance Widgets").transform;
            guidanceRoot.SetParent(gameplayRoot.transform, false);
            Transform previewRoot = new GameObject("Ghost Placement Previews").transform;
            previewRoot.SetParent(gameplayRoot.transform, false);

            CreateStagingTable(environmentRoot, woodMaterial, labelMaterial);
            Transform paperTarget = CreateBookshelfLocation(environmentRoot, woodMaterial, labelMaterial);
            Transform plasticTarget = CreateKitchenCounterLocation(environmentRoot, environmentMaterial, labelMaterial);
            Transform metalTarget = CreateMediaTableLocation(environmentRoot, accentMaterial, labelMaterial);

            Camera playerCamera = FindPlayerCamera(scene);
            GameObject plasticItem = ConfigureSceneItem(plasticPrefab, "Misplaced Plastic Bottle", plasticTarget, scene, stagingRoot,
                new Vector3(-0.38f, 0.94f, 0.45f), new Vector3(0.12f, 0.2f, 0.12f), guidanceWidgetPrefab, guidanceRoot, previewRoot, ghostMaterial, playerCamera);
            GameObject paperItem = ConfigureSceneItem(paperPrefab, "Misplaced Paper Waste", paperTarget, scene, stagingRoot,
                new Vector3(0f, 0.79f, 0.45f), new Vector3(0.2f, 0.035f, 0.2f), guidanceWidgetPrefab, guidanceRoot, previewRoot, ghostMaterial, playerCamera);
            GameObject metalItem = ConfigureSceneItem(metalPrefab, "Misplaced Metal Can", metalTarget, scene, stagingRoot,
                new Vector3(0.38f, 0.9f, 0.45f), new Vector3(0.12f, 0.16f, 0.12f), guidanceWidgetPrefab, guidanceRoot, previewRoot, ghostMaterial, playerCamera);

            EnsureExistingXrSetup(scene);
            AddSceneToBuildSettings(ScenePath);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save the spatial return scene.");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            ValidateScene(ScenePath);
            Debug.Log($"SPATIAL_RETURN_COMPLETE scene={ScenePath} backup={BackupPath} items=3 destinations=3 guidanceWidgets=3 previews=3");
        }

        static void EnsureFolders()
        {
            foreach (string folder in new[]
            {
                "Assets/Game", "Assets/Game/Scenes", "Assets/Game/Backups", "Assets/Game/Data", "Assets/Game/Materials",
                "Assets/Game/Editor", "Assets/Game/Prefabs", "Assets/Game/Prefabs/Items", "Assets/Game/Prefabs/UI"
            })
            {
                if (AssetDatabase.IsValidFolder(folder)) continue;
                AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));
            }
        }

        static GameObject EnsureItemPrefab(string path)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            if (contents.GetComponent<CleanupItem>() == null)
                contents.AddComponent<CleanupItem>();
            if (contents.GetComponent<XRGrabInteractable>() == null)
                contents.AddComponent<XRGrabInteractable>();
            if (contents.GetComponent<Rigidbody>() == null)
                contents.AddComponent<Rigidbody>();
            if (contents.GetComponent<MisplacedObjectHighlight>() == null)
                contents.AddComponent<MisplacedObjectHighlight>();
            PrefabUtility.SaveAsPrefabAsset(contents, path);
            PrefabUtility.UnloadPrefabContents(contents);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        static Material CreateMaterial(string fileName, Color color)
        {
            string path = $"Assets/Game/Materials/{fileName}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            SetMaterialColor(material, color);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material CreateGhostMaterial()
        {
            return CreateGhostMaterial("Ghost_Grayscale_Transparent", new Color(0.62f, 0.65f, 0.68f, 0.3f));
        }

        public static Material CreateInvalidGhostMaterial()
        {
            return CreateGhostMaterial("Ghost_Invalid_Red_Transparent", new Color(0.98f, 0.035f, 0.02f, 0.58f));
        }

        static Material CreateGhostMaterial(string assetName, Color color)
        {
            string path = $"Assets/Game/Materials/{assetName}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetColor("_BaseColor", color);
            material.renderQueue = (int)RenderQueue.Transparent;
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.EnableKeyword("_ALPHABLEND_ON");
            material.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(material);
            return material;
        }

        static void SetMaterialColor(Material material, Color color)
        {
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        }

        static GameObject CreateGuidanceWidgetPrefab()
        {
            const string path = "Assets/Game/Prefabs/UI/SpatialGuidanceWidget.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                GameObject contents = PrefabUtility.LoadPrefabContents(path);
                Transform existingArrow = contents.transform.Find("Direction Arrow");
                if (existingArrow != null)
                {
                    MeshFilter existingFilter = existingArrow.GetComponent<MeshFilter>();
                    if (existingFilter != null) existingFilter.sharedMesh = GetArrowMesh();
                    existingArrow.localPosition = new Vector3(-0.125f, 0f, 0.03f);
                }
                GameObject refreshed = PrefabUtility.SaveAsPrefabAsset(contents, path);
                PrefabUtility.UnloadPrefabContents(contents);
                return refreshed;
            }

            Material panelMaterial = CreateMaterial("Guidance_Panel", new Color(0.035f, 0.055f, 0.075f, 0.94f));
            Material arrowMaterial = CreateMaterial("Guidance_Arrow", new Color(1f, 0.78f, 0.12f));
            Material textMaterial = CreateMaterial("Guidance_Text", new Color(0.96f, 0.98f, 1f));
            GameObject widget = new GameObject("Spatial Guidance Widget");
            GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
            panel.name = "Panel";
            panel.transform.SetParent(widget.transform, false);
            panel.transform.localScale = new Vector3(0.38f, 0.17f, 1f);
            panel.GetComponent<Renderer>().sharedMaterial = panelMaterial;
            UnityEngine.Object.DestroyImmediate(panel.GetComponent<Collider>());

            GameObject arrow = new GameObject("Direction Arrow");
            arrow.transform.SetParent(widget.transform, false);
            arrow.transform.localPosition = new Vector3(-0.125f, 0f, 0.03f);
            MeshFilter meshFilter = arrow.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = GetArrowMesh();
            MeshRenderer meshRenderer = arrow.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = arrowMaterial;

            TextMesh destinationText = CreateText(widget.transform, "Destination", "DESTINATION", textMaterial, new Vector3(0.055f, 0.025f, 0.009f), 0.021f);
            destinationText.anchor = TextAnchor.MiddleLeft;
            TextMesh distanceText = CreateText(widget.transform, "Distance", "0.0 m", textMaterial, new Vector3(0.055f, -0.035f, 0.009f), 0.026f);
            distanceText.anchor = TextAnchor.MiddleLeft;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(widget, path);
            UnityEngine.Object.DestroyImmediate(widget);
            return prefab;
        }

        static Mesh GetArrowMesh()
        {
            const string path = "Assets/Game/Prefabs/UI/SpatialArrow.mesh";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create = existing == null;
            Mesh mesh = existing != null ? existing : new Mesh { name = "Spatial Direction Arrow" };
            mesh.Clear();
            Vector2[] outline =
            {
                new Vector2(-0.035f, -0.07f), new Vector2(0.035f, -0.07f),
                new Vector2(0.035f, 0.01f), new Vector2(0.09f, 0.01f),
                new Vector2(0f, 0.105f), new Vector2(-0.09f, 0.01f),
                new Vector2(-0.035f, 0.01f)
            };
            const float halfThickness = 0.012f;
            Vector3[] vertices = new Vector3[outline.Length * 2];
            for (int i = 0; i < outline.Length; i++)
            {
                vertices[i] = new Vector3(outline[i].x, outline[i].y, -halfThickness);
                vertices[i + outline.Length] = new Vector3(outline[i].x, outline[i].y, halfThickness);
            }
            int[] triangles = new int[5 * 6 + outline.Length * 6];
            int cursor = 0;
            int[] front = { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 5, 0, 5, 6 };
            for (int i = 0; i < front.Length; i += 3)
            {
                triangles[cursor++] = front[i]; triangles[cursor++] = front[i + 1]; triangles[cursor++] = front[i + 2];
                triangles[cursor++] = front[i + 2] + outline.Length;
                triangles[cursor++] = front[i + 1] + outline.Length;
                triangles[cursor++] = front[i] + outline.Length;
            }
            for (int i = 0; i < outline.Length; i++)
            {
                int next = (i + 1) % outline.Length;
                int back = i + outline.Length;
                int backNext = next + outline.Length;
                triangles[cursor++] = i; triangles[cursor++] = next; triangles[cursor++] = backNext;
                triangles[cursor++] = i; triangles[cursor++] = backNext; triangles[cursor++] = back;
            }
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (create) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        public static void RefreshSpatialGuidanceWidgetPrefab() => CreateGuidanceWidgetPrefab();

        static TextMesh CreateText(Transform parent, string name, string value, Material material, Vector3 position, float scale)
        {
            TextMesh text = new GameObject(name).AddComponent<TextMesh>();
            text.transform.SetParent(parent, false);
            text.transform.localPosition = position;
            text.transform.localScale = Vector3.one * scale;
            text.text = value;
            text.fontSize = 48;
            text.characterSize = 1f;
            text.color = Color.white;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = GetMaterialColor(material);
            return text;
        }

        static Transform CreateStagingTable(Transform parent, Material material, Material labelMaterial)
        {
            GameObject table = CreateCube("Misplaced Object Table", parent, material,
                new Vector3(0f, 0.7f, 0.45f), new Vector3(1.35f, 0.1f, 0.78f), true);
            CreateLabel("RETURN EACH OBJECT TO ITS PLACE", parent, new Vector3(0f, 1.48f, 0.92f), labelMaterial, 0.055f);
            CreateLabel("Grab an item, follow its arrow, then release near the ghost", parent,
                new Vector3(0f, 1.34f, 0.92f), labelMaterial, 0.032f);
            return table.transform;
        }

        static Transform CreateBookshelfLocation(Transform parent, Material wood, Material label)
        {
            Vector3 center = new Vector3(-1.2f, 0f, 2.1f);
            CreateCube("Bookshelf Back", parent, wood, center + new Vector3(0f, 0.65f, 0.16f), new Vector3(0.78f, 1.25f, 0.06f), true);
            CreateCube("Bookshelf Left", parent, wood, center + new Vector3(-0.39f, 0.62f, 0f), new Vector3(0.06f, 1.2f, 0.38f), true);
            CreateCube("Bookshelf Right", parent, wood, center + new Vector3(0.39f, 0.62f, 0f), new Vector3(0.06f, 1.2f, 0.38f), true);
            CreateCube("Bookshelf Lower Shelf", parent, wood, center + new Vector3(0f, 0.24f, 0f), new Vector3(0.78f, 0.07f, 0.38f), true);
            CreateCube("Bookshelf Paper Shelf", parent, wood, center + new Vector3(0f, 0.82f, 0f), new Vector3(0.78f, 0.07f, 0.38f), true);
            CreateCube("Bookshelf Top", parent, wood, center + new Vector3(0f, 1.22f, 0f), new Vector3(0.84f, 0.07f, 0.42f), true);
            Transform target = CreateTarget("Bookshelf • Paper Slot", parent, center + new Vector3(0f, 0.8725f, -0.04f), Quaternion.identity);
            CreateLabel("BOOKSHELF", parent, center + new Vector3(0f, 1.38f, -0.03f), label, 0.055f);
            return target;
        }

        static Transform CreateKitchenCounterLocation(Transform parent, Material material, Material label)
        {
            Vector3 center = new Vector3(0f, 0f, 2.8f);
            CreateCube("Kitchen Counter Cabinet", parent, material, center + new Vector3(0f, 0.38f, 0f), new Vector3(0.95f, 0.76f, 0.55f), true);
            CreateCube("Kitchen Counter Top", parent, material, center + new Vector3(0f, 0.79f, 0f), new Vector3(1.08f, 0.08f, 0.67f), true);
            Transform target = CreateTarget("Kitchen Counter • Bottle Spot", parent, center + new Vector3(0f, 0.93f, -0.05f), Quaternion.Euler(0f, 12f, 0f));
            CreateLabel("KITCHEN COUNTER", parent, center + new Vector3(0f, 1.36f, -0.12f), label, 0.05f);
            return target;
        }

        static Transform CreateMediaTableLocation(Transform parent, Material material, Material label)
        {
            Vector3 center = new Vector3(1.2f, 0f, 2.1f);
            CreateCube("Media Table Top", parent, material, center + new Vector3(0f, 0.76f, 0f), new Vector3(0.88f, 0.09f, 0.55f), true);
            CreateCube("Media Table Leg Left", parent, material, center + new Vector3(-0.35f, 0.37f, 0f), new Vector3(0.07f, 0.72f, 0.48f), true);
            CreateCube("Media Table Leg Right", parent, material, center + new Vector3(0.35f, 0.37f, 0f), new Vector3(0.07f, 0.72f, 0.48f), true);
            Transform target = CreateTarget("TV Table • Can Spot", parent, center + new Vector3(0f, 0.885f, -0.03f), Quaternion.Euler(0f, -8f, 0f));
            CreateLabel("TV TABLE", parent, center + new Vector3(0f, 1.23f, -0.16f), label, 0.055f);
            return target;
        }

        static Transform CreateTarget(string name, Transform parent, Vector3 position, Quaternion rotation)
        {
            Transform target = new GameObject(name).transform;
            target.SetParent(parent, false);
            target.localPosition = position;
            target.localRotation = rotation;
            target.localScale = Vector3.one;
            return target;
        }

        static GameObject CreateCube(string name, Transform parent, Material material, Vector3 position, Vector3 scale, bool collider)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = position;
            cube.transform.localScale = scale;
            cube.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) UnityEngine.Object.DestroyImmediate(cube.GetComponent<Collider>());
            return cube;
        }

        static void CreateLabel(string value, Transform parent, Vector3 position, Material material, float scale)
        {
            TextMesh text = CreateText(parent, value, value, material, position, scale);
            text.transform.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
            text.fontSize = 56;
        }

        static GameObject ConfigureSceneItem(GameObject prefab, string instanceName, Transform destination, Scene scene,
            Transform itemParent, Vector3 startPosition, Vector3 desiredScale, GameObject widgetPrefab, Transform widgetParent,
            Transform previewParent, Material ghostMaterial, Camera playerCamera)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.name = instanceName;
            instance.transform.SetParent(itemParent, false);
            instance.transform.localPosition = startPosition;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = desiredScale;

            CleanupItem item = instance.GetComponent<CleanupItem>();
            SetObject(item, "correctDestination", destination);
            SetFloat(item, "previewActivationDistance", 1.25f);
            SetFloat(item, "placementTolerance", 0.3f);
            SetVector3(item, "destinationScale", desiredScale);

            XRGrabInteractable grab = instance.GetComponent<XRGrabInteractable>();
            Rigidbody body = instance.GetComponent<Rigidbody>();
            PlacementSnapper snapper = instance.GetComponent<PlacementSnapper>() ?? instance.AddComponent<PlacementSnapper>();
            SetObject(snapper, "item", item);
            SetObject(snapper, "grabInteractable", grab);
            SetObject(snapper, "body", body);
            SetBool(snapper, "validateOrientation", false);
            SetFloat(snapper, "maxOrientationErrorDegrees", 25f);
            PlacementFeedback feedback = instance.GetComponent<PlacementFeedback>() ?? instance.AddComponent<PlacementFeedback>();
            Renderer itemRenderer = instance.GetComponent<Renderer>();
            SetObjectArray(feedback, "targetRenderers", new UnityEngine.Object[] { itemRenderer });
            Color idleColor = GetMaterialColor(itemRenderer.sharedMaterial);
            SetColor(feedback, "idleColor", idleColor);
            SetColor(feedback, "successColor", new Color(0.2f, 0.95f, 0.32f, 1f));
            UnityEventTools.AddPersistentListener(GetEvent(snapper, "onPlacedSuccessfully"), feedback.ShowSuccess);

            GameObject widget = (GameObject)PrefabUtility.InstantiatePrefab(widgetPrefab, scene);
            widget.name = $"Guidance – {instanceName}";
            widget.transform.SetParent(widgetParent, false);
            widget.SetActive(false);
            SpatialGuidance guidance = instance.GetComponent<SpatialGuidance>() ?? instance.AddComponent<SpatialGuidance>();
            SetObject(guidance, "item", item);
            SetObject(guidance, "grabInteractable", grab);
            SetObject(guidance, "widgetRoot", widget.transform);
            SetObject(guidance, "arrow", widget.transform.Find("Direction Arrow"));
            SetObject(guidance, "destinationLabel", widget.transform.Find("Destination").GetComponent<TextMesh>());
            SetObject(guidance, "distanceLabel", widget.transform.Find("Distance").GetComponent<TextMesh>());
            SetObject(guidance, "playerCamera", playerCamera);

            GameObject ghost = CreateGhost(instance, destination, previewParent, ghostMaterial);
            GhostPlacementPreview preview = instance.GetComponent<GhostPlacementPreview>() ?? instance.AddComponent<GhostPlacementPreview>();
            SetObject(preview, "item", item);
            SetObject(preview, "previewObject", ghost.transform);
            SetObject(preview, "playerCamera", playerCamera);
            SetObject(preview, "grabInteractable", grab);
            SetObject(preview, "snapper", snapper);
            SetObject(preview, "validGhostMaterial", ghostMaterial);
            SetObject(preview, "invalidGhostMaterial", CreateInvalidGhostMaterial());
            SetColor(preview, "validGhostColor", new Color(0.62f, 0.65f, 0.68f, 0.3f));
            SetColor(preview, "invalidGhostColor", new Color(0.98f, 0.035f, 0.02f, 0.58f));
            return instance;
        }

        static GameObject CreateGhost(GameObject source, Transform destination, Transform parent, Material material)
        {
            MeshFilter sourceMesh = source.GetComponent<MeshFilter>();
            if (sourceMesh == null || source.GetComponent<Renderer>() == null)
                throw new InvalidOperationException($"Item '{source.name}' requires a root MeshFilter and Renderer to create its ghost preview.");
            GameObject ghost = new GameObject($"Ghost – {destination.name}");
            ghost.transform.SetParent(parent, false);
            ghost.transform.SetPositionAndRotation(destination.position, destination.rotation);
            MeshFilter filter = ghost.AddComponent<MeshFilter>();
            filter.sharedMesh = sourceMesh.sharedMesh;
            MeshRenderer renderer = ghost.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ghost.transform.localScale = Vector3.one;
            ghost.SetActive(false);
            return ghost;
        }

        static Color GetMaterialColor(Material material)
        {
            if (material != null && material.HasProperty("_BaseColor")) return material.GetColor("_BaseColor");
            if (material != null && material.HasProperty("_Color")) return material.GetColor("_Color");
            return Color.white;
        }

        static Camera FindPlayerCamera(Scene scene)
        {
            Camera[] cameras = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Camera>(true)).ToArray();
            Unity.XR.CoreUtils.XROrigin origin = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Unity.XR.CoreUtils.XROrigin>(true)).FirstOrDefault();
            Camera camera = origin != null ? origin.Camera : null;
            camera = camera ?? cameras.FirstOrDefault(candidate => candidate.CompareTag("MainCamera")) ?? cameras.FirstOrDefault(candidate => candidate.enabled);
            if (camera == null) throw new InvalidOperationException("The existing XR Origin camera was not found in SampleScene.");
            return camera;
        }

        static void EnsureExistingXrSetup(Scene scene)
        {
            int origins = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Unity.XR.CoreUtils.XROrigin>(true)).Count();
            int managers = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<XRInteractionManager>(true)).Count();
            if (origins != 1 || managers > 1)
                throw new InvalidOperationException($"Expected one existing XR Origin and no more than one Interaction Manager; found origins={origins}, managers={managers}.");
        }

        static void AddSceneToBuildSettings(string path)
        {
            EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
            EditorBuildSettingsScene prototype = existing.FirstOrDefault(scene => scene.path == path) ?? new EditorBuildSettingsScene(path, true);
            prototype.enabled = true;
            EditorBuildSettings.scenes = new[] { prototype }.Concat(existing.Where(scene => scene.path != path)).ToArray();
        }

        static void ValidateScene(string path)
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            GameObject[] roots = scene.GetRootGameObjects();
            CleanupItem[] items = roots.SelectMany(root => root.GetComponentsInChildren<CleanupItem>(true)).ToArray();
            int origins = roots.SelectMany(root => root.GetComponentsInChildren<Unity.XR.CoreUtils.XROrigin>(true)).Count();
            int managers = roots.SelectMany(root => root.GetComponentsInChildren<XRInteractionManager>(true)).Count();
            int rays = roots.SelectMany(root => root.GetComponentsInChildren<XRRayInteractor>(true)).Count();
            int missingScripts = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)).Count(transform => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) > 0);
            bool itemSetup = items.Length == 3 && items.All(item => item.Definition != null && item.CorrectDestination != null &&
                item.GetComponent<XRGrabInteractable>() != null && item.GetComponent<Rigidbody>() != null &&
                item.GetComponent<MisplacedObjectHighlight>() != null && item.GetComponent<SpatialGuidance>() != null &&
                item.GetComponent<GhostPlacementPreview>() != null && item.GetComponent<PlacementSnapper>() != null &&
                item.GetComponent<PlacementFeedback>() != null);
            bool placementSetup = items.Length == 3 && items.All(item =>
            {
                PlacementSnapper snapper = item.GetComponent<PlacementSnapper>();
                SerializedObject config = new SerializedObject(snapper);
                return GetObject(snapper, "item") == item &&
                       GetObject(snapper, "grabInteractable") == item.GetComponent<XRGrabInteractable>() &&
                       GetObject(snapper, "body") == item.GetComponent<Rigidbody>() &&
                       item.PlacementTolerance > 0f && config.FindProperty("snapDuration").floatValue > 0f &&
                       !config.FindProperty("validateOrientation").boolValue &&
                       config.FindProperty("maxOrientationErrorDegrees").floatValue >= 0f &&
                       config.FindProperty("maxOrientationErrorDegrees").floatValue <= 180f &&
                       GetEvent(snapper, "onPlacedSuccessfully").GetPersistentEventCount() > 0;
            });
            bool uniqueTargets = items.Select(item => item.CorrectDestination).Distinct().Count() == items.Length;
            bool previewSetup = items.All(item =>
            {
                Transform ghost = GetObject(item.GetComponent<GhostPlacementPreview>(), "previewObject") as Transform;
                return ghost != null && ghost.GetComponent<Collider>() == null && ghost.GetComponent<XRGrabInteractable>() == null &&
                       ghost.GetComponent<MeshFilter>() != null && ghost.GetComponent<MeshRenderer>() != null;
            });
            bool guidanceSetup = items.All(item =>
            {
                SpatialGuidance guidance = item.GetComponent<SpatialGuidance>();
                return GetObject(guidance, "widgetRoot") != null && GetObject(guidance, "arrow") != null &&
                       GetObject(guidance, "distanceLabel") != null && GetObject(guidance, "destinationLabel") != null &&
                       GetObject(guidance, "playerCamera") != null;
            });
            bool successFeedback = items.All(item => GetEvent(item.GetComponent<PlacementSnapper>(), "onPlacedSuccessfully").GetPersistentEventCount() > 0);
            bool valid = origins == 1 && managers <= 1 && rays > 0 && missingScripts == 0 && itemSetup && placementSetup && uniqueTargets && previewSetup && guidanceSetup && successFeedback;
            Debug.Log($"SPATIAL_RETURN_VALIDATION valid={valid} origins={origins} managers={managers} rayInteractors={rays} items={items.Length} distinctTargets={uniqueTargets} missingScripts={missingScripts} itemSetup={itemSetup} placementSetup={placementSetup} ghostSetup={previewSetup} guidanceSetup={guidanceSetup} successFeedback={successFeedback}");
            if (!valid) throw new InvalidOperationException("Spatial return scene validation failed.");
        }

        static Color GetMaterialColor(Renderer renderer)
        {
            Material material = renderer != null ? renderer.sharedMaterial : null;
            return GetMaterialColor(material);
        }

        static void SetObject(UnityEngine.Object target, string propertyName, UnityEngine.Object value)
        {
            SerializedObject serialized = new SerializedObject(target);
            serialized.FindProperty(propertyName).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static UnityEngine.Object GetObject(UnityEngine.Object target, string propertyName)
        {
            return new SerializedObject(target).FindProperty(propertyName).objectReferenceValue;
        }

        static void SetObjectArray(UnityEngine.Object target, string propertyName, UnityEngine.Object[] values)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty array = serialized.FindProperty(propertyName);
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetString(UnityEngine.Object target, string propertyName, string value)
        {
            SerializedObject serialized = new SerializedObject(target);
            serialized.FindProperty(propertyName).stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetFloat(UnityEngine.Object target, string propertyName, float value)
        {
            SerializedObject serialized = new SerializedObject(target);
            serialized.FindProperty(propertyName).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetBool(UnityEngine.Object target, string propertyName, bool value)
        {
            SerializedObject serialized = new SerializedObject(target);
            serialized.FindProperty(propertyName).boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetVector3(UnityEngine.Object target, string propertyName, Vector3 value)
        {
            SerializedObject serialized = new SerializedObject(target);
            serialized.FindProperty(propertyName).vector3Value = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetColor(UnityEngine.Object target, string propertyName, Color value)
        {
            SerializedObject serialized = new SerializedObject(target);
            serialized.FindProperty(propertyName).colorValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static UnityEngine.Events.UnityEvent GetEvent(UnityEngine.Object target, string propertyName)
        {
            FieldInfo field = target.GetType().GetField(propertyName, BindingFlags.Instance | BindingFlags.NonPublic);
            return (UnityEngine.Events.UnityEvent)field.GetValue(target);
        }

    }
}
