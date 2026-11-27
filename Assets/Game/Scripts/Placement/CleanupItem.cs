using System;
using UnityEngine;

namespace VRCleanupSim
{
    /// <summary>Scene instance data for a misplaced object and its exact return pose.</summary>
    [DisallowMultipleComponent]
    public sealed class CleanupItem : MonoBehaviour
    {
        [SerializeField] ItemDefinition definition;
        [SerializeField] Transform correctDestination;
        [SerializeField, Min(0.1f)] float previewActivationDistance = 1.25f;
        [SerializeField, Min(0.01f)] float placementTolerance = 0.3f;
        [SerializeField] Vector3 destinationScale = Vector3.one;

        public ItemDefinition Definition => definition;
        public string Category => definition != null ? definition.Category : string.Empty;
        public string ItemId => definition != null ? definition.ItemId : name;
        public Transform CorrectDestination => correctDestination;
        public float PreviewActivationDistance => previewActivationDistance;
        public float PlacementTolerance => placementTolerance;
        public Vector3 DestinationScale => destinationScale;
        public bool IsCorrectlyPlaced { get; private set; }
        public bool HasBeenAccepted => IsCorrectlyPlaced;
        public event Action<CleanupItem> PlacementCompleted;

        internal bool TryMarkAccepted() => MarkCorrectlyPlaced();

        public bool MarkCorrectlyPlaced()
        {
            if (IsCorrectlyPlaced)
                return false;
            IsCorrectlyPlaced = true;
            PlacementCompleted?.Invoke(this);
            return true;
        }
    }
}
