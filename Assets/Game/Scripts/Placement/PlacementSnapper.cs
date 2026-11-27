using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRCleanupSim
{
    /// <summary>Validates release distance and smoothly returns an item to its assigned pose.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XRGrabInteractable))]
    public sealed class PlacementSnapper : MonoBehaviour
    {
        [SerializeField] CleanupItem item;
        [SerializeField] XRGrabInteractable grabInteractable;
        [SerializeField] Rigidbody body;
        [SerializeField, Min(0.05f)] float snapDuration = 0.35f;
        [SerializeField] bool validateOrientation;
        [SerializeField, Range(0f, 180f)] float maxOrientationErrorDegrees = 25f;
        [SerializeField] UnityEvent onPlacedSuccessfully;
        bool snapping;

        public bool IsPlacementPoseValid(Vector3 position, Quaternion rotation)
        {
            if (item == null || item.CorrectDestination == null)
                return false;
            if (Vector3.Distance(position, item.CorrectDestination.position) > item.PlacementTolerance)
                return false;
            return !validateOrientation ||
                   Quaternion.Angle(rotation, item.CorrectDestination.rotation) <= maxOrientationErrorDegrees;
        }

        void Awake()
        {
            if (item == null) item = GetComponent<CleanupItem>();
            if (grabInteractable == null) grabInteractable = GetComponent<XRGrabInteractable>();
            if (body == null) body = GetComponent<Rigidbody>();
        }

        void OnEnable()
        {
            if (grabInteractable == null) grabInteractable = GetComponent<XRGrabInteractable>();
            grabInteractable.selectExited.AddListener(OnSelectExited);
        }

        void OnDisable()
        {
            if (grabInteractable != null) grabInteractable.selectExited.RemoveListener(OnSelectExited);
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            if (args.isCanceled || snapping || item == null || item.IsCorrectlyPlaced || item.CorrectDestination == null) return;
            // XRI dispatches selectExited before it clears the exiting interactor from
            // interactorsSelecting. Capture the actual release pose, then validate once
            // the interaction manager has completed its bookkeeping.
            Vector3 releasedPosition = transform.position;
            Quaternion releasedRotation = transform.rotation;
            StartCoroutine(ValidateRelease(releasedPosition, releasedRotation));
        }

        IEnumerator ValidateRelease(Vector3 releasedPosition, Quaternion releasedRotation)
        {
            yield return null;
            if (snapping || item == null || item.IsCorrectlyPlaced || item.CorrectDestination == null ||
                grabInteractable == null || grabInteractable.isSelected)
                yield break;

            if (!IsPlacementPoseValid(releasedPosition, releasedRotation))
                yield break;

            StartCoroutine(SnapToDestination());
        }

        IEnumerator SnapToDestination()
        {
            snapping = true;
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
            }
            grabInteractable.enabled = false;
            Transform destination = item.CorrectDestination;
            Vector3 startPosition = transform.position;
            Quaternion startRotation = transform.rotation;
            Vector3 startScale = transform.localScale;
            float elapsed = 0f;
            while (elapsed < snapDuration)
            {
                if (destination == null) yield break;
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / snapDuration);
                float eased = t * t * (3f - 2f * t);
                transform.position = Vector3.Lerp(startPosition, destination.position, eased);
                transform.rotation = Quaternion.Slerp(startRotation, destination.rotation, eased);
                transform.localScale = Vector3.Lerp(startScale, item.DestinationScale, eased);
                yield return null;
            }
            transform.SetPositionAndRotation(destination.position, destination.rotation);
            transform.localScale = item.DestinationScale;
            item.MarkCorrectlyPlaced();
            onPlacedSuccessfully?.Invoke();
            snapping = false;
        }
    }
}
