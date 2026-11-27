using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRCleanupSim
{
    /// <summary>Range-gated, collider-free mesh preview at the item's exact destination pose.</summary>
    [DisallowMultipleComponent]
    public sealed class GhostPlacementPreview : MonoBehaviour
    {
        [SerializeField] CleanupItem item;
        [SerializeField] Transform previewObject;
        [SerializeField] Camera playerCamera;
        [SerializeField] XRGrabInteractable grabInteractable;
        [SerializeField] PlacementSnapper snapper;
        [SerializeField] Material validGhostMaterial;
        [SerializeField] Material invalidGhostMaterial;
        [SerializeField] Color validGhostColor = new Color(0.62f, 0.65f, 0.68f, 0.3f);
        [SerializeField] Color invalidGhostColor = new Color(0.98f, 0.035f, 0.02f, 0.58f);
        float nextRangeCheck;
        Renderer previewRenderer;
        MaterialPropertyBlock propertyBlock;
        Color displayedColor;
        bool hasDisplayedColor;

        void Awake()
        {
            if (item == null) item = GetComponent<CleanupItem>();
            if (playerCamera == null) playerCamera = Camera.main;
            if (grabInteractable == null) grabInteractable = GetComponent<XRGrabInteractable>();
            if (snapper == null) snapper = GetComponent<PlacementSnapper>();
            if (previewObject != null) previewRenderer = previewObject.GetComponent<Renderer>();
            propertyBlock = new MaterialPropertyBlock();
            SetVisible(false);
        }

        void OnEnable()
        {
            if (item == null) item = GetComponent<CleanupItem>();
            if (item != null) item.PlacementCompleted += OnPlacementCompleted;
        }

        void OnDisable()
        {
            if (item != null) item.PlacementCompleted -= OnPlacementCompleted;
            SetVisible(false);
        }

        void Update()
        {
            if (item == null || item.IsCorrectlyPlaced || item.CorrectDestination == null || previewObject == null)
            {
                SetVisible(false);
                return;
            }
            if (playerCamera == null) playerCamera = Camera.main;
            if (playerCamera == null) return;
            if (Time.unscaledTime >= nextRangeCheck)
            {
                bool inRange = Vector3.Distance(playerCamera.transform.position, item.CorrectDestination.position) <= item.PreviewActivationDistance;
                SetVisible(inRange);
                nextRangeCheck = Time.unscaledTime + 0.12f;
            }
            if (previewObject.gameObject.activeSelf)
            {
                previewObject.SetPositionAndRotation(item.CorrectDestination.position, item.CorrectDestination.rotation);
                previewObject.localScale = item.DestinationScale;
                bool poseValid = grabInteractable == null || !grabInteractable.isSelected ||
                                 (snapper != null && snapper.IsPlacementPoseValid(transform.position, transform.rotation));
                SetPreviewColor(poseValid);
            }
        }

        void OnPlacementCompleted(CleanupItem completedItem) => SetVisible(false);
        void SetVisible(bool visible)
        {
            if (previewObject != null && previewObject.gameObject.activeSelf != visible)
                previewObject.gameObject.SetActive(visible);
        }

        void SetPreviewColor(bool valid)
        {
            if (previewRenderer == null)
                return;

            Material targetMaterial = valid ? validGhostMaterial : invalidGhostMaterial;
            if (targetMaterial != null)
            {
                if (previewRenderer.sharedMaterial != targetMaterial)
                    previewRenderer.sharedMaterial = targetMaterial;
                return;
            }

            Color color = valid ? validGhostColor : invalidGhostColor;
            if (hasDisplayedColor && displayedColor == color)
                return;

            previewRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor("_BaseColor", color);
            propertyBlock.SetColor("_Color", color);
            previewRenderer.SetPropertyBlock(propertyBlock);
            displayedColor = color;
            hasDisplayedColor = true;
        }

    }
}
