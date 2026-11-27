using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Unity.XR.CoreUtils;

namespace VRCleanupSim
{
    /// <summary>Shows a small billboarded navigation widget only while its object is grabbed.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XRGrabInteractable))]
    public sealed class SpatialGuidance : MonoBehaviour
    {
        [SerializeField] CleanupItem item;
        [SerializeField] XRGrabInteractable grabInteractable;
        [SerializeField] Transform widgetRoot;
        [SerializeField] Transform arrow;
        [SerializeField] TextMesh distanceLabel;
        [SerializeField] TextMesh destinationLabel;
        [SerializeField] Camera playerCamera;
        float nextTextUpdate;

        void Awake()
        {
            if (item == null) item = GetComponent<CleanupItem>();
            if (grabInteractable == null) grabInteractable = GetComponent<XRGrabInteractable>();
            if (playerCamera == null) playerCamera = Camera.main;
            if (widgetRoot != null) widgetRoot.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            if (grabInteractable == null) grabInteractable = GetComponent<XRGrabInteractable>();
            grabInteractable.selectEntered.AddListener(OnSelectEntered);
            grabInteractable.selectExited.AddListener(OnSelectExited);
            if (item == null) item = GetComponent<CleanupItem>();
            if (item != null) item.PlacementCompleted += OnPlacementCompleted;
        }

        void OnDisable()
        {
            if (grabInteractable != null)
            {
                grabInteractable.selectEntered.RemoveListener(OnSelectEntered);
                grabInteractable.selectExited.RemoveListener(OnSelectExited);
            }
            if (item != null) item.PlacementCompleted -= OnPlacementCompleted;
            SetVisible(false);
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (item != null && !item.IsCorrectlyPlaced && item.CorrectDestination != null)
            {
                nextTextUpdate = 0f;
                SetVisible(true);
            }
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            if (!args.isCanceled)
                StartCoroutine(HideWhenFullyReleased());
        }

        System.Collections.IEnumerator HideWhenFullyReleased()
        {
            // XRI raises selectExited before it clears the departing selector.
            yield return null;
            if (grabInteractable == null || !grabInteractable.isSelected)
                SetVisible(false);
        }

        void OnPlacementCompleted(CleanupItem completedItem) => SetVisible(false);

        void LateUpdate()
        {
            if (widgetRoot == null || item == null || item.IsCorrectlyPlaced || !grabInteractable.isSelected || item.CorrectDestination == null)
                return;
            if (playerCamera == null)
            {
                XROrigin origin = FindFirstObjectByType<XROrigin>();
                playerCamera = origin != null ? origin.Camera : Camera.main;
            }
            if (playerCamera == null) return;

            Transform destination = item.CorrectDestination;
            Vector3 anchor = transform.position + Vector3.up * 0.22f;
            widgetRoot.position = anchor;
            Vector3 facing = playerCamera.transform.position - anchor;
            if (facing.sqrMagnitude < 0.0001f)
                facing = -playerCamera.transform.forward;
            facing.Normalize();

            // Keep the panel upright in world space while still facing the tracked camera.
            // Fall back to camera up only when the view direction is nearly vertical.
            Vector3 upright = Vector3.ProjectOnPlane(Vector3.up, facing);
            if (upright.sqrMagnitude < 0.001f)
                upright = Vector3.ProjectOnPlane(playerCamera.transform.up, facing);
            if (upright.sqrMagnitude < 0.001f)
                upright = Vector3.ProjectOnPlane(Vector3.forward, facing);
            if (upright.sqrMagnitude < 0.001f)
                upright = Vector3.ProjectOnPlane(Vector3.right, facing);
            Quaternion facingRotation = Quaternion.LookRotation(facing, upright.normalized);
            if (Quaternion.Angle(widgetRoot.rotation, facingRotation) > 0.05f)
                widgetRoot.rotation = facingRotation;

            Vector3 toTarget = destination.position - transform.position;
            Vector3 onPanel = Vector3.ProjectOnPlane(toTarget, widgetRoot.forward);
            Vector3 localDirection = widgetRoot.InverseTransformDirection(onPanel).normalized;
            if (arrow != null && localDirection.sqrMagnitude > 0.001f)
                arrow.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(localDirection.x, localDirection.y) * Mathf.Rad2Deg);
            if (Time.unscaledTime >= nextTextUpdate)
            {
                if (distanceLabel != null) distanceLabel.text = $"{toTarget.magnitude:0.0} m";
                if (destinationLabel != null) destinationLabel.text = destination.name;
                nextTextUpdate = Time.unscaledTime + 0.12f;
            }
        }

        void SetVisible(bool visible)
        {
            if (widgetRoot != null && widgetRoot.gameObject.activeSelf != visible)
                widgetRoot.gameObject.SetActive(visible);
        }
    }
}
