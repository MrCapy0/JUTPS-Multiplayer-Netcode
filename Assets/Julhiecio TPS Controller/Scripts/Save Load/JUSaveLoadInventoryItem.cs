using JUTPS.ItemSystem;
using UnityEngine;

namespace JU.SaveLoad
{
    // For items that don't go to the hand, like ammo.
    [RequireComponent(typeof(JUItem))]
    [AddComponentMenu("JU TPS/Save Load/JU Save Load Inventory Item")]
    public class JUSaveLoadInventoryItem : JUSaveLoadItem<JUItem>
    {
    }
}
