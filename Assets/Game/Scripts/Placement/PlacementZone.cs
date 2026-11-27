using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;


namespace VRCleanupSim
{
    /// <summary>Trigger volume that validates CleanupItems when they are released inside it.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class PlacementZone : MonoBehaviour
    {
        [Header("Validation")]
        [SerializeField] string acceptedCategory;
        [SerializeField] PlacementValidator validator;

        [Header("Feedback")]
        [SerializeField] UnityEvent onCorrectPlacement;
        [SerializeField] UnityEvent onIncorrectPlacement;

        readonly WaitForFixedUpdate waitForFixedUpdate = new WaitForFixedUpdate();
        readonly HashSet<CleanupItem> pendingItems = new HashSet<CleanupItem>();
        readonly HashSet<CleanupItem> enteredItems = new HashSet<CleanupItem>();
        Collider zoneCollider;

        public string AcceptedCategory => acceptedCategory;

        void Awake()
        {
            zoneCollider = GetComponent<Collider>();
            zoneCollider.isTrigger = true;
            if (validator == null)
                validator = FindFirstObjectByType<PlacementValidator>();
        }

        void OnTriggerEnter(Collider other)
        {
            CleanupItem item = other.GetComponentInParent<CleanupItem>();
            if (item == null || item.HasBeenAccepted || !enteredItems.Add(item))
                return;

            UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable grabInteractable = item.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (grabInteractable == null)
                grabInteractable = item.GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();

            if (grabInteractable != null && grabInteractable.isSelected)
            {
                if (pendingItems.Add(item))
                    StartCoroutine(ValidateAfterRelease(item, grabInteractable));
            }
            else
                ValidateItem(item);
        }

        void OnTriggerExit(Collider other)
        {
            CleanupItem item = other.GetComponentInParent<CleanupItem>();
            if (item != null && !IsItemInZone(item))
                enteredItems.Remove(item);
        }

        IEnumerator ValidateAfterRelease(CleanupItem item, UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable grabInteractable)
        {
            while (item != null && grabInteractable != null && grabInteractable.isSelected && IsItemInZone(item))
                yield return waitForFixedUpdate;

            if (item != null)
                pendingItems.Remove(item);

            if (item != null && grabInteractable != null && !grabInteractable.isSelected && IsItemInZone(item))
                ValidateItem(item);
        }

        bool IsItemInZone(CleanupItem item)
        {
            Collider[] colliders = item.GetComponentsInChildren<Collider>();
            foreach (Collider itemCollider in colliders)
            {
                if (itemCollider != zoneCollider && zoneCollider.bounds.Intersects(itemCollider.bounds))
                    return true;
            }
            return false;
        }

        void ValidateItem(CleanupItem item)
        {
            if (validator == null)
            {
                Debug.LogWarning($"PlacementZone '{name}' has no PlacementValidator.", this);
                return;
            }

            if (validator.Validate(item, this))
                onCorrectPlacement?.Invoke();
            else
                onIncorrectPlacement?.Invoke();
        }
    }
}
