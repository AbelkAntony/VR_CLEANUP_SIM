using System;
using UnityEngine;

namespace VRCleanupSim
{
    /// <summary>Compares an item's category against a placement zone's accepted category.</summary>
    [DisallowMultipleComponent]
    public sealed class PlacementValidator : MonoBehaviour
    {
        public event Action<CleanupItem, PlacementZone> CorrectPlacement;
        public event Action<CleanupItem, PlacementZone> IncorrectPlacement;

        public bool Validate(CleanupItem item, PlacementZone zone)
        {
            if (item == null || zone == null || item.HasBeenAccepted)
                return false;

            string expectedCategory = zone.AcceptedCategory;
            bool isCorrect = !string.IsNullOrWhiteSpace(item.Category) &&
                             !string.IsNullOrWhiteSpace(expectedCategory) &&
                             string.Equals(item.Category.Trim(), expectedCategory.Trim(),
                                 StringComparison.OrdinalIgnoreCase);

            if (isCorrect)
            {
                if (!item.TryMarkAccepted())
                    return false;
                CorrectPlacement?.Invoke(item, zone);
            }
            else
            {
                IncorrectPlacement?.Invoke(item, zone);
            }

            return isCorrect;
        }
    }
}
