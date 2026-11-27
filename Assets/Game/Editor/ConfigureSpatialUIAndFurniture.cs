using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Unity.XR.CoreUtils;

namespace VRCleanupSim.Editor
{
    /// <summary>Configures camera-facing guidance and physical furniture in the playable scene.</summary>
    public static class ConfigureSpatialUIAndFurniture
    {
        const string ScenePath = "Assets/Game/Scenes/CleanupPrototype.unity";
        const string BackupPath = "Assets/Game/Backups/CleanupPrototype.pre-spatial-ui-colliders.unity";
        static readonly string[] FurnitureNames =
        {
            "Misplaced Object Table",
            "Bookshelf Back", "Bookshelf Left", "Bookshelf Right", "Bookshelf Lower Shelf", "Bookshelf Paper Shelf", "Bookshelf Top",
            "Kitchen Counter Cabinet", "Kitchen Counter Top",
            "Media Table Top", "Media Table Leg Left", "Media Table Leg Right"
        };

        [MenuItem("VR Cleanup Sim/Configure Spatial UI, Ghost Feedback and Guidance")]
        public static void Configure()
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
                throw new InvalidOperationException($"Playable scene was not found at {ScenePath}.");

            if (!System.IO.File.Exists(BackupPath))
                AssetDatabase.CopyAsset(ScenePath, BackupPath);

            BuildSpatialReturnPrototype.RefreshSpatialGuidanceWidgetPrefab();

            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    return;
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            GameObject[] allObjects = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Select(transform => transform.gameObject)
                .ToArray();
            GameObject Find(string objectName) => allObjects.FirstOrDefault(go => go.name == objectName);

            XROrigin origin = allObjects.Select(go => go.GetComponent<XROrigin>()).FirstOrDefault(candidate => candidate != null);
            Camera playerCamera = origin != null ? origin.Camera : null;
            if (playerCamera == null)
                throw new InvalidOperationException("The XR Origin Main Camera could not be resolved.");

            Material validGhostMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/Ghost_Grayscale_Transparent.mat");
            Material invalidGhostMaterial = BuildSpatialReturnPrototype.CreateInvalidGhostMaterial();
            if (validGhostMaterial == null || invalidGhostMaterial == null)
                throw new InvalidOperationException("The grayscale and red ghost materials could not be created or found.");

            SpatialGuidance[] guidanceComponents = allObjects.Select(go => go.GetComponent<SpatialGuidance>())
                .Where(component => component != null).ToArray();
            foreach (SpatialGuidance guidance in guidanceComponents)
            {
                SerializedObject serialized = new SerializedObject(guidance);
                serialized.FindProperty("playerCamera").objectReferenceValue = playerCamera;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(guidance);
            }

            foreach (CleanupItem item in allObjects.Select(go => go.GetComponent<CleanupItem>()).Where(item => item != null))
            {
                GhostPlacementPreview preview = item.GetComponent<GhostPlacementPreview>();
                if (preview == null)
                    throw new InvalidOperationException($"Item '{item.name}' has no ghost preview component.");
                SerializedObject serialized = new SerializedObject(preview);
                serialized.FindProperty("grabInteractable").objectReferenceValue = item.GetComponent<XRGrabInteractable>();
                serialized.FindProperty("snapper").objectReferenceValue = item.GetComponent<PlacementSnapper>();
                serialized.FindProperty("validGhostMaterial").objectReferenceValue = validGhostMaterial;
                serialized.FindProperty("invalidGhostMaterial").objectReferenceValue = invalidGhostMaterial;
                serialized.FindProperty("validGhostColor").colorValue = new Color(0.62f, 0.65f, 0.68f, 0.3f);
                serialized.FindProperty("invalidGhostColor").colorValue = new Color(0.98f, 0.035f, 0.02f, 0.58f);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(preview);
            }

            List<GameObject> furniture = new List<GameObject>();
            foreach (string objectName in FurnitureNames)
            {
                GameObject go = Find(objectName);
                if (go == null)
                    throw new InvalidOperationException($"Expected furniture object '{objectName}' was not found.");

                BoxCollider collider = go.GetComponent<BoxCollider>();
                if (collider == null)
                    collider = Undo.AddComponent<BoxCollider>(go);
                collider.center = Vector3.zero;
                collider.size = Vector3.one;
                collider.isTrigger = false;
                collider.enabled = true;
                EditorUtility.SetDirty(collider);

                if (go.GetComponent<Rigidbody>() != null)
                    throw new InvalidOperationException($"Static furniture '{objectName}' unexpectedly has a Rigidbody.");
                furniture.Add(go);
            }

            SetTargetY(Find("Kitchen Counter • Bottle Spot"), 0.93f);
            SetTargetY(Find("TV Table • Can Spot"), 0.885f);

            CleanupItem[] items = allObjects.Select(go => go.GetComponent<CleanupItem>()).Where(item => item != null).ToArray();
            bool cameraRefs = items.Length == 3 && items.All(item =>
                item.GetComponent<SpatialGuidance>() != null &&
                GetObject(item.GetComponent<SpatialGuidance>(), "playerCamera") == playerCamera);
            bool collidersAligned = furniture.All(go =>
            {
                BoxCollider collider = go.GetComponent<BoxCollider>();
                Renderer renderer = go.GetComponent<Renderer>();
                return collider != null && renderer != null && !collider.isTrigger &&
                       (collider.bounds.size - renderer.bounds.size).sqrMagnitude < 0.0001f &&
                       (collider.bounds.center - renderer.bounds.center).sqrMagnitude < 0.0001f;
            });
            bool targetClearance = TargetRestingPose(Find("Bookshelf • Paper Slot"), Find("Bookshelf Paper Shelf"), 0.0175f) &&
                                   TargetRestingPose(Find("Kitchen Counter • Bottle Spot"), Find("Kitchen Counter Top"), 0.1f) &&
                                   TargetRestingPose(Find("TV Table • Can Spot"), Find("Media Table Top"), 0.08f);
            bool uiScale = items.All(item =>
            {
                Transform root = GetObject(item.GetComponent<SpatialGuidance>(), "widgetRoot") as Transform;
                Transform panel = root != null ? root.Find("Panel") : null;
                return root != null && panel != null && Mathf.Abs(root.lossyScale.x - 1f) < 0.001f &&
                       Mathf.Abs(panel.localScale.x - 0.38f) < 0.001f && Mathf.Abs(panel.localScale.y - 0.17f) < 0.001f;
            });
            bool ghostSetup = items.All(item =>
            {
                GhostPlacementPreview preview = item.GetComponent<GhostPlacementPreview>();
                Transform ghost = GetObject(preview, "previewObject") as Transform;
                SerializedObject serialized = new SerializedObject(preview);
                return ghost != null && ghost.GetComponent<MeshRenderer>() != null && ghost.GetComponent<Collider>() == null &&
                       GetObject(preview, "grabInteractable") == item.GetComponent<XRGrabInteractable>() &&
                       GetObject(preview, "snapper") == item.GetComponent<PlacementSnapper>() &&
                       GetObject(preview, "validGhostMaterial") == validGhostMaterial &&
                       GetObject(preview, "invalidGhostMaterial") == invalidGhostMaterial &&
                       serialized.FindProperty("validGhostColor").colorValue == new Color(0.62f, 0.65f, 0.68f, 0.3f) &&
                       serialized.FindProperty("invalidGhostColor").colorValue == new Color(0.98f, 0.035f, 0.02f, 0.58f);
            });
            Mesh arrowMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Game/Prefabs/UI/SpatialArrow.mesh");
            bool directionalArrow = arrowMesh != null && arrowMesh.bounds.size.z >= 0.023f &&
                                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/UI/SpatialGuidanceWidget.prefab") != null;
            bool ghostMaterials = validGhostMaterial.renderQueue >= 3000 && invalidGhostMaterial.renderQueue >= 3000 &&
                                  validGhostMaterial.GetColor("_BaseColor") == new Color(0.62f, 0.65f, 0.68f, 0.3f) &&
                                  invalidGhostMaterial.GetColor("_BaseColor") == new Color(0.98f, 0.035f, 0.02f, 0.58f);
            bool valid = origin != null && cameraRefs && collidersAligned && targetClearance && uiScale && ghostSetup && directionalArrow &&
                         ghostMaterials;
            Debug.Log($"GAMEPLAY_GUIDANCE_VALIDATION valid={valid} camera={playerCamera.name} guidance={guidanceComponents.Length} furnitureBoxColliders={furniture.Count} collidersAligned={collidersAligned} targetClearance={targetClearance} uiScale={uiScale} ghostSetup={ghostSetup} ghostMaterials={ghostMaterials} directionalArrow3D={directionalArrow}");
            if (!valid)
                throw new InvalidOperationException("Ghost feedback or directional guidance setup validation failed.");

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Could not save the configured CleanupPrototype scene.");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"GAMEPLAY_GUIDANCE_COMPLETE scene={ScenePath} backup={BackupPath} camera={playerCamera.name} staticBoxColliders={furniture.Count} arrowMeshDepth={arrowMesh.bounds.size.z}");
        }

        static void SetTargetY(GameObject target, float worldY)
        {
            if (target == null)
                throw new InvalidOperationException("A placement target required for furniture clearance was not found.");
            Undo.RecordObject(target.transform, "Align Placement Target to Furniture Surface");
            Vector3 position = target.transform.position;
            position.y = worldY;
            target.transform.position = position;
            EditorUtility.SetDirty(target.transform);
        }

        static bool TargetRestingPose(GameObject target, GameObject surface, float itemHalfHeight)
        {
            BoxCollider collider = surface != null ? surface.GetComponent<BoxCollider>() : null;
            if (target == null || collider == null || target.GetComponent<Collider>() != null)
                return false;
            float expectedY = collider.bounds.max.y + itemHalfHeight;
            return Mathf.Abs(target.transform.position.y - expectedY) < 0.002f;
        }

        static UnityEngine.Object GetObject(UnityEngine.Object target, string propertyName)
        {
            return new SerializedObject(target).FindProperty(propertyName).objectReferenceValue;
        }
    }
}
