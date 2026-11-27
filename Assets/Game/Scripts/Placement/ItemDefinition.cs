using UnityEngine;

namespace VRCleanupSim
{
    /// <summary>Reusable description of a cleanup item and the category it belongs to.</summary>
    [CreateAssetMenu(fileName = "ItemDefinition", menuName = "VR Cleanup Sim/Item Definition")]
    public sealed class ItemDefinition : ScriptableObject
    {
        [SerializeField] string itemId;
        [SerializeField] string displayName;
        [SerializeField] string category;

        public string ItemId => string.IsNullOrWhiteSpace(itemId) ? name : itemId;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        public string Category => category;
    }
}
