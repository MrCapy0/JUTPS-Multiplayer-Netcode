using UnityEngine;

using JUTPSEditor.JUHeader;

namespace JUTPS.ItemSystem
{
    public class JUItem : MonoBehaviour
    {
        [JUHeader("Item Setting")]
        public string ItemFilterTag = "General";
        public Sprite ItemIcon;
        public bool Unlocked;
        public int ItemQuantity;
        public int MaxItemQuantity = 1;
        public string ItemName;
        public int ItemSwitchID;

        public bool CanUseItem = true;

        // For ammo and other items that make no sense to drop one by one.
        public bool DropEntireStack;

        [JUHeader("Inventory Grid Settings")]
        public bool CanBeRotated = true;
        [Min(1)] public int SlotWidth = 1;
        [Min(1)] public int SlotHeight = 1;

        public Vector2Int GetSlotSize(bool rotated = false)
        {
            int width = Mathf.Max(1, SlotWidth);
            int height = Mathf.Max(1, SlotHeight);
            return rotated ? new Vector2Int(height, width) : new Vector2Int(width, height);
        }

        public int GetSlotArea()
        {
            Vector2Int size = GetSlotSize(false);
            return size.x * size.y;
        }

        public virtual void UseItem()
        {
            if (CanUseItem == false)
                return;

            if (ItemQuantity > 0)
            {
                RemoveItem();
            }
            else
            {
                return;
            }
        }
        public virtual void RemoveItem()
        {
            ItemQuantity--;
            ItemQuantity = Mathf.Clamp(ItemQuantity, 0, MaxItemQuantity);
        }
        public virtual void AddItem()
        {
            ItemQuantity++;
            ItemQuantity = Mathf.Clamp(ItemQuantity, 0, MaxItemQuantity);

            if (ItemQuantity > 0) Unlocked = true;
        }
    }
}
