using JUTPS.CameraSystems;
using JUTPS.InventorySystem;
using JUTPS.ItemSystem;
using UnityEngine;

namespace SampleInventorySystem
{
    // The only script that knows both systems. Copy it and replace the Sample Inventory calls with the ones from your inventory.
    public class SampleInventoryBridge : JUInventoryBridge
    {
        [Header("External Inventory")]
        public SampleInventory PlayerInventory;
        public SampleInventoryUI PlayerInventoryUI;

        protected override void OnEnable()
        {
            base.OnEnable();

            PlayerInventory.OnChanged += Refresh;
            PlayerInventoryUI.OnClickEquip += ToggleEquip;
            PlayerInventoryUI.OnClickDrop += Drop;
            PlayerInventoryUI.OnChangeVisibility += ShowCursor;
        }

        protected override void OnDisable()
        {
            base.OnDisable();

            PlayerInventory.OnChanged -= Refresh;
            PlayerInventoryUI.OnClickEquip -= ToggleEquip;
            PlayerInventoryUI.OnClickDrop -= Drop;
            PlayerInventoryUI.OnChangeVisibility -= ShowCursor;
        }

        #region EXTERNAL INVENTORY FUNCTIONS
        public override int GetQuantity(string itemID)
        {
            return PlayerInventory.GetQuantity(itemID);
        }

        protected override int AddItem(string itemID, int quantity)
        {
            return PlayerInventory.Add(itemID, quantity);
        }

        protected override void RemoveItem(string itemID, int quantity)
        {
            PlayerInventory.Remove(itemID, quantity);
        }
        #endregion

        #region INVENTORY UI
        private void ToggleEquip(string itemID)
        {
            if (IsEquipped(itemID))
            {
                UnequipItem(itemID);
            }
            else
            {
                EquipItem(itemID);
            }
        }

        private void Drop(string itemID)
        {
            if (IsOnCharacter(itemID))
            {
                DropItem(itemID);
            }
            else
            {
                GameObject worldPrefab = PlayerInventory.FindItem(itemID).WorldPrefab;
                DropWorldItem(worldPrefab.GetComponent<JUItem>(), GetQuantity(itemID));
            }
        }

        // The JU camera and controller stop reading the mouse while the cursor is free.
        private void ShowCursor(bool isVisible)
        {
            JUCameraController.LockMouse(Lock: !isVisible, Hide: !isVisible);
        }
        #endregion
    }
}
