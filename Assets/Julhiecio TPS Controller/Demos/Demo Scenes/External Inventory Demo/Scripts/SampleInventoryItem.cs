using UnityEngine;

namespace SampleInventorySystem
{
    [CreateAssetMenu(fileName = "Sample Inventory Item", menuName = "JU TPS/Samples/Sample Inventory Item")]
    public class SampleInventoryItem : ScriptableObject
    {
        public string ID;
        public Sprite Icon;
        public int MaxQuantity = 1;
        public bool IsEquippable;

        // Created on the ground when the item is dropped and the character has no copy of it.
        public GameObject WorldPrefab;
    }
}
