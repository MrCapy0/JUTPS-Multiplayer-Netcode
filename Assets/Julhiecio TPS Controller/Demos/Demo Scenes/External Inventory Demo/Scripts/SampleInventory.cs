using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace SampleInventorySystem
{
    // Plays the role of the inventory system you already have, that's why it doesn't know anything about JU TPS.
    public class SampleInventory : MonoBehaviour
    {
        // Items out of this list can't be stored.
        public SampleInventoryItem[] ItemDatabase;

        [Header("Start Items")]
        public List<SampleInventoryStack> Stacks = new List<SampleInventoryStack>();

        public event UnityAction OnChanged;

        public int GetQuantity(string itemID)
        {
            SampleInventoryStack stack = FindStack(itemID);
            return stack != null ? stack.Quantity : 0;
        }

        public int Add(string itemID, int quantity)
        {
            SampleInventoryItem item = FindItem(itemID);
            if (item == null) return 0;

            int addedQuantity = Mathf.Min(quantity, item.MaxQuantity - GetQuantity(itemID));
            if (addedQuantity <= 0) return 0;

            SampleInventoryStack stack = FindStack(itemID);
            if (stack == null)
            {
                stack = new SampleInventoryStack { Item = item };
                Stacks.Add(stack);
            }

            stack.Quantity += addedQuantity;
            OnChanged?.Invoke();
            return addedQuantity;
        }

        public void Remove(string itemID, int quantity)
        {
            SampleInventoryStack stack = FindStack(itemID);
            if (stack == null) return;

            stack.Quantity -= quantity;
            if (stack.Quantity <= 0)
            {
                Stacks.Remove(stack);
            }

            OnChanged?.Invoke();
        }

        public SampleInventoryItem FindItem(string itemID)
        {
            return System.Array.Find(ItemDatabase, item => item.ID == itemID);
        }

        private SampleInventoryStack FindStack(string itemID)
        {
            return Stacks.Find(stack => stack.Item.ID == itemID);
        }
    }

    [System.Serializable]
    public class SampleInventoryStack
    {
        public SampleInventoryItem Item;
        public int Quantity;
    }
}
