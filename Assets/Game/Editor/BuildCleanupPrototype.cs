using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRCleanupSim.Editor
{
    /// <summary>Retired sorting-scene generator retained only as source history.</summary>
    [Obsolete("Use BuildSpatialReturnPrototype.Run; the sorting-only builder is no longer exposed in the Unity menu.")]
    public static class BuildCleanupPrototype
    {
        const string SourceScene = "Assets/Scenes/SampleScene.unity";
        const string ScenePath = "Assets/Game/Scenes/CleanupPrototype.unity";
        const string BackupPath = "Assets/Game/Backups/SampleScene.pre-cleanup.unity";
        const string AssetRoot = "Assets/Game";

        public static void Run()
        {
            EnsureFolders();
            if (!File.Exists(BackupPath))
            {
                File.Copy(SourceScene, BackupPath);
                Debug.Log($"Backed up source scene to {BackupPath}");
            }

            ItemDefinition plastic = CreateDefinition("Plastic Bottle", "plastic-bottle", "Plastic");
            ItemDefinition paper = CreateDefinition("Paper Waste", "paper-waste", "Paper");
            ItemDefinition metal = CreateDefinition("Metal Can", "metal-can", "Metal");

            Material plasticMaterial = CreateMaterial("Item_Plastic", new Color(0.12f, 0.55f, 0.9f));
            Material paperMaterial = CreateMaterial("Item_Paper", new Color(0.92f, 0.78f, 0.42f));
            Material metalMaterial = CreateMaterial("Item_Metal", new Color(0.62f, 0.68f, 0.74f));
            Material binMaterial = CreateMaterial("Placement_Bin", new Color(0.12f, 0.35f, 0.7f));

            GameObject plasticPrefab = CreateItemPrefab("Plastic Bottle", PrimitiveType.Cylinder, plastic, plasticMaterial, new Vector3(0.12f, 0.2f, 0.12f));
            GameObject paperPrefab = CreateItemPrefab("Paper Waste", PrimitiveType.Cube, paper, paperMaterial, new Vector3(0.2f, 0.035f, 0.2f));
            GameObject metalPrefab = CreateItemPrefab("Metal Can", PrimitiveType.Cylinder, metal, metalMaterial, new Vector3(0.12f, 0.16f, 0.12f));

            foreach (string oldPrefab in new[]
            {
                "Assets/Game/Prefabs/PlacementZones/Plastic-Bin.prefab",
                "Assets/Game/Prefabs/PlacementZones/Paper-Bin.prefab",
                "Assets/Game/Prefabs/PlacementZones/Metal-Bin.prefab"
            })
                AssetDatabase.DeleteAsset(oldPrefab);

            GameObject[] binPrefabs =
            {
                CreateZonePrefab("Plastic Bin", "Plastic", binMaterial),
                CreateZonePrefab("Paper Bin", "Paper", binMaterial),
                CreateZonePrefab("Metal Bin", "Metal", binMaterial)
            };

            Scene scene = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
            GameObject root = new GameObject("Cleanup Gameplay");
            SceneManager.MoveGameObjectToScene(root, scene);

            GameObject validatorObject = new GameObject("Placement Validator");
            SceneManager.MoveGameObjectToScene(validatorObject, scene);
            validatorObject.transform.SetParent(root.transform, false);
            PlacementValidator validator = validatorObject.AddComponent<PlacementValidator>();

            GameObject station = new GameObject("Cleanup Sorting Station");
            SceneManager.MoveGameObjectToScene(station, scene);
            station.transform.SetParent(root.transform, false);
            CreateStationVisuals(station.transform);

            PlacePrefab(plasticPrefab, scene, station.transform, new Vector3(-0.7f, 0.96f, 0.2f));
            PlacePrefab(paperPrefab, scene, station.transform, new Vector3(0f, 0.96f, 0.2f));
            PlacePrefab(metalPrefab, scene, station.transform, new Vector3(0.7f, 0.96f, 0.2f));

            GameObject plasticBin = PlacePrefab(binPrefabs[0], scene, station.transform, new Vector3(-0.72f, 0.38f, 1.25f));
            GameObject paperBin = PlacePrefab(binPrefabs[1], scene, station.transform, new Vector3(0f, 0.38f, 1.25f));
            GameObject metalBin = PlacePrefab(binPrefabs[2], scene, station.transform, new Vector3(0.72f, 0.38f, 1.25f));
            SetObject(plasticBin.GetComponent<PlacementZone>(), "validator", validator);
            SetObject(paperBin.GetComponent<PlacementZone>(), "validator", validator);
            SetObject(metalBin.GetComponent<PlacementZone>(), "validator", validator);

            EnsureInteractionManager(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save CleanupPrototype scene.");

            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            ValidateScene(ScenePath);
            Debug.Log($"CLEANUP_PROTOTYPE_COMPLETE scene={ScenePath} backup={BackupPath} items=3 zones=3 validatorCount={UnityEngine.Object.FindObjectsByType<PlacementValidator>(FindObjectsSortMode.None).Length}");
        }

        static void EnsureFolders()
        {
            foreach (string folder in new[] { "Assets/Game", "Assets/Game/Editor", "Assets/Game/Scenes", "Assets/Game/Backups", "Assets/Game/Data", "Assets/Game/Materials", "Assets/Game/Prefabs", "Assets/Game/Prefabs/Items", "Assets/Game/Prefabs/PlacementZones" })
            {
                if (!AssetDatabase.IsValidFolder(folder))
                {
                    string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
                    string name = Path.GetFileName(folder);
                    AssetDatabase.CreateFolder(parent, name);
                }
            }
        }

        static ItemDefinition CreateDefinition(string title, string id, string category)
        {
            string path = $"Assets/Game/Data/{id}.asset";
            ItemDefinition definition = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<ItemDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            }
            SetString(definition, "itemId", id);
            SetString(definition, "displayName", title);
            SetString(definition, "category", category);
            EditorUtility.SetDirty(definition);
            return definition;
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
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        static GameObject CreateItemPrefab(string title, PrimitiveType shape, ItemDefinition definition, Material material, Vector3 scale)
        {
            string path = $"Assets/Game/Prefabs/Items/{title.Replace(' ', '-')}.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null) return prefab;

            GameObject item = GameObject.CreatePrimitive(shape);
            item.name = title;
            item.transform.localScale = scale;
            item.GetComponent<Renderer>().sharedMaterial = material;
            Rigidbody body = item.AddComponent<Rigidbody>();
            body.mass = 0.25f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            CleanupItem cleanupItem = item.AddComponent<CleanupItem>();
            SetObject(cleanupItem, "definition", definition);
            item.AddComponent<XRGrabInteractable>();
            prefab = PrefabUtility.SaveAsPrefabAsset(item, path);
            UnityEngine.Object.DestroyImmediate(item);
            return prefab;
        }

        static GameObject CreateZonePrefab(string title, string category, Material material)
        {
            string path = $"Assets/Game/Prefabs/PlacementZones/{title.Replace(' ', '-')}.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            GameObject zone = new GameObject(title);
            BoxCollider trigger = zone.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(0.58f, 0.65f, 0.58f);
            PlacementZone placementZone = zone.AddComponent<PlacementZone>();
            SetString(placementZone, "acceptedCategory", category);

            Transform visuals = new GameObject("Visuals").transform;
            visuals.SetParent(zone.transform, false);
            GameObject basePanel = CreatePanel("Bottom", visuals, material, new Vector3(0f, -0.29f, 0f), new Vector3(0.62f, 0.06f, 0.62f));
            CreatePanel("Front", visuals, material, new Vector3(0f, 0f, -0.27f), new Vector3(0.62f, 0.58f, 0.06f));
            CreatePanel("Back", visuals, material, new Vector3(0f, 0f, 0.27f), new Vector3(0.62f, 0.58f, 0.06f));
            CreatePanel("Left", visuals, material, new Vector3(-0.27f, 0f, 0f), new Vector3(0.06f, 0.58f, 0.48f));
            CreatePanel("Right", visuals, material, new Vector3(0.27f, 0f, 0f), new Vector3(0.06f, 0.58f, 0.48f));

            TextMesh label = new GameObject("Category Label").AddComponent<TextMesh>();
            label.transform.SetParent(zone.transform, false);
            label.transform.localPosition = new Vector3(0f, 0.39f, 0f);
            label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            label.transform.localScale = Vector3.one * 0.07f;
            label.text = category.ToUpperInvariant();
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = Color.white;

            PlacementFeedback feedback = zone.AddComponent<PlacementFeedback>();
            SetObjectArray(feedback, "targetRenderers", zone.GetComponentsInChildren<Renderer>(true));
            UnityEventTools.AddPersistentListener(GetEvent(placementZone, "onCorrectPlacement"), feedback.ShowSuccess);
            UnityEventTools.AddPersistentListener(GetEvent(placementZone, "onIncorrectPlacement"), feedback.ShowError);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(zone, path);
            UnityEngine.Object.DestroyImmediate(zone);
            return prefab;
        }

        static GameObject CreatePanel(string name, Transform parent, Material material, Vector3 position, Vector3 scale)
        {
            GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = name;
            panel.transform.SetParent(parent, false);
            panel.transform.localPosition = position;
            panel.transform.localScale = scale;
            panel.GetComponent<Renderer>().sharedMaterial = material;
            return panel;
        }

        static void CreateStationVisuals(Transform parent)
        {
            GameObject table = GameObject.CreatePrimitive(PrimitiveType.Cube);
            table.name = "Sorting Table";
            table.transform.SetParent(parent, false);
            table.transform.localPosition = new Vector3(0f, 0.72f, 0.2f);
            table.transform.localScale = new Vector3(2.45f, 0.12f, 0.75f);
            table.GetComponent<Renderer>().sharedMaterial = CreateMaterial("Station_Table", new Color(0.28f, 0.3f, 0.34f));

            AddWorldLabel(parent, "CLEANUP SORTING", new Vector3(0f, 1.55f, 1.05f), 0.09f);
            AddWorldLabel(parent, "Pick up each item and drop it into the matching category bin", new Vector3(0f, 1.38f, 1.05f), 0.035f);
        }

        static void AddWorldLabel(Transform parent, string text, Vector3 position, float scale)
        {
            TextMesh label = new GameObject(text).AddComponent<TextMesh>();
            label.transform.SetParent(parent, false);
            label.transform.localPosition = position;
            label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            label.transform.localScale = Vector3.one * scale;
            label.text = text;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = Color.white;
            label.fontSize = 48;
        }

        static GameObject PlacePrefab(GameObject prefab, Scene scene, Transform parent, Vector3 position)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = position;
            instance.transform.localRotation = Quaternion.identity;
            return instance;
        }

        static void EnsureInteractionManager(Scene scene)
        {
            if (scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<XRInteractionManager>(true)).Any())
                return;
            GameObject manager = new GameObject("XR Interaction Manager");
            SceneManager.MoveGameObjectToScene(manager, scene);
            manager.AddComponent<XRInteractionManager>();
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
            int validators = roots.SelectMany(go => go.GetComponentsInChildren<PlacementValidator>(true)).Count();
            CleanupItem[] cleanupItems = roots.SelectMany(go => go.GetComponentsInChildren<CleanupItem>(true)).ToArray();
            int items = cleanupItems.Length;
            PlacementZone[] zones = roots.SelectMany(go => go.GetComponentsInChildren<PlacementZone>(true)).ToArray();
            int managers = roots.SelectMany(go => go.GetComponentsInChildren<XRInteractionManager>(true)).Count();
            int origins = roots.SelectMany(go => go.GetComponentsInChildren<Unity.XR.CoreUtils.XROrigin>(true)).Count();
            int missingScripts = roots.SelectMany(go => go.GetComponentsInChildren<Transform>(true)).Count(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0);
            bool itemReferencesValid = cleanupItems.All(item => item.Definition != null &&
                (item.GetComponent<XRGrabInteractable>() != null || item.GetComponentInParent<XRGrabInteractable>() != null) &&
                (item.GetComponent<Rigidbody>() != null || item.GetComponentInParent<Rigidbody>() != null));
            bool zoneReferencesValid = zones.All(zone =>
            {
                SerializedObject serialized = new SerializedObject(zone);
                bool hasValidator = serialized.FindProperty("validator").objectReferenceValue is PlacementValidator;
                UnityEngine.Events.UnityEvent success = GetEvent(zone, "onCorrectPlacement");
                UnityEngine.Events.UnityEvent error = GetEvent(zone, "onIncorrectPlacement");
                PlacementFeedback feedback = zone.GetComponent<PlacementFeedback>();
                return hasValidator && feedback != null && success.GetPersistentEventCount() > 0 && error.GetPersistentEventCount() > 0;
            });
            bool allZonesTrigger = zones.All(zone => zone.GetComponent<Collider>() != null && zone.GetComponent<Collider>().isTrigger);
            bool valid = validators == 1 && items == 3 && zones.Length == 3 && managers == 1 && origins == 1 && missingScripts == 0 && allZonesTrigger && itemReferencesValid && zoneReferencesValid;
            Debug.Log($"CLEANUP_VALIDATION valid={valid} validators={validators} items={items} zones={zones.Length} managers={managers} origins={origins} missingScripts={missingScripts} allZonesTrigger={allZonesTrigger} itemReferencesValid={itemReferencesValid} zoneReferencesValid={zoneReferencesValid}");
            if (!valid) throw new InvalidOperationException("Cleanup prototype validation failed. Review the preceding CLEANUP_VALIDATION log.");
        }

        static void SetString(UnityEngine.Object target, string propertyName, string value)
        {
            SerializedObject serialized = new SerializedObject(target);
            serialized.FindProperty(propertyName).stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetObject(UnityEngine.Object target, string propertyName, UnityEngine.Object value)
        {
            SerializedObject serialized = new SerializedObject(target);
            serialized.FindProperty(propertyName).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetObjectArray(UnityEngine.Object target, string propertyName, UnityEngine.Object[] values)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty array = serialized.FindProperty(propertyName);
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static UnityEngine.Events.UnityEvent GetEvent(PlacementZone target, string fieldName)
        {
            FieldInfo field = typeof(PlacementZone).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            return (UnityEngine.Events.UnityEvent)field.GetValue(target);
        }
    }
}
