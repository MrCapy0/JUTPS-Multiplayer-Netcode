using UnityEngine;

namespace JUTPS.InventorySystem.UI
{
    public class AddSlots : MonoBehaviour
    {
        public InventoryUIManager UI_Inventory;

        public bool TargetInventoryIsPlayer = true;
        public bool AddSlotsOnEnable = true;
        public bool RemoveSlotsOnDisable = true;
        public int AddColumns = 0;
        public int AddRows = 0;

        private void OnEnable()
        {
            if (TargetInventoryIsPlayer && UI_Inventory == null)
            {
                UI_Inventory = GetPlayerInventoryUI();
            }
            if (AddSlotsOnEnable) ExpandInventory(AddColumns, AddRows);
        }
        private void OnDisable()
        {
            if (TargetInventoryIsPlayer && UI_Inventory == null)
            {
                UI_Inventory = GetPlayerInventoryUI();
            }
            if (RemoveSlotsOnDisable) ExpandInventory(-AddColumns, -AddRows);
        }
        public void ExpandInventory(int ColumnsToAdd, int RowsToAdd)
        {
            if (UI_Inventory == null)
            {
                Debug.LogWarning("The function to expand the inventory was called, but there is no target inventory (UI_Inventory).", this);
                return;
            }
            if (ColumnsToAdd == 0 && RowsToAdd == 0) return;

            ExpandInventory(UI_Inventory, ColumnsToAdd, RowsToAdd);
        }

        public static void ExpandInventory(InventoryUIManager targetUIInventoryManager, int ColumnsToAdd, int RowsToAdd)
        {
            targetUIInventoryManager.GridColumns += ColumnsToAdd;
            targetUIInventoryManager.GridRows += RowsToAdd;
        }
        public static InventoryUIManager GetPlayerInventoryUI()
        {
#if UNITY_2022_2_OR_NEWER
            InventoryUIManager[] managers = FindObjectsByType<InventoryUIManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
            InventoryUIManager[] managers = FindObjectsOfType<InventoryUIManager>(true);
#endif
            foreach (InventoryUIManager InventoryManager in managers)
            {
                if (InventoryManager.TargetInventory != null)
                {
                    if (InventoryManager.TargetInventory.gameObject.CompareTag(InventoryManager.PlayerTag)) return InventoryManager;
                }
            }

            return null;
        }
    }
}
