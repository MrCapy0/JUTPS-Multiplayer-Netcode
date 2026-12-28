using JUTPS.ArmorSystem;
using JUTPS.ItemSystem;
using UnityEngine;

namespace JUTPS.InventorySystem.UI
{
    [AddComponentMenu("JU TPS/Third Person System/Additionals/Backpack")]
    [DisallowMultipleComponent]
    public class JUBackpack : MonoBehaviour
    {
        [Header("Extra Slots")]
        [Min(0)] public int ExtraColumns = 0;
        [Min(0)] public int ExtraRows = 2;

        private JUItem BackpackItem;
        private JUInventory OwnerInventory;
        private InventoryUIManager OwnerInventoryUI;
        private int AddedColumns;
        private int AddedRows;
        private float NextInventoryUISearchTime;

        public bool IsAddingSlots { get; private set; }

        private void OnEnable()
        {
            FindOwner();
        }

        private void Update()
        {
            RefreshExtraSlots();
        }

        private void OnDisable()
        {
            RemoveExtraSlots();
        }

        private void OnTransformParentChanged()
        {
            FindOwner();
        }

        #region BACKPACK STATE
        private void FindOwner()
        {
            BackpackItem = GetComponentInParent<JUItem>();

            JUInventory ownerInventory = GetComponentInParent<JUInventory>();
            if (ownerInventory == OwnerInventory) return;

            if (ownerInventory == null && IsStoredIn(OwnerInventory)) return;

            RemoveExtraSlots();
            OwnerInventory = ownerInventory;
            OwnerInventoryUI = null;
            NextInventoryUISearchTime = 0;
        }

        private bool IsStoredIn(JUInventory inventory)
        {
            if (inventory == null || inventory.AllItems == null || BackpackItem == null) return false;

            return System.Array.IndexOf(inventory.AllItems, BackpackItem) >= 0;
        }

        private bool IsEquippedOnCharacter()
        {
            if (OwnerInventory == null) return false;
            if (BackpackItem == null) return true;
            if (BackpackItem.Unlocked == false || BackpackItem.ItemQuantity <= 0) return false;

            if (BackpackItem is Armor backpackArmor) return backpackArmor.Equiped;

            return true;
        }
        #endregion

        #region EXTRA SLOTS
        private void RefreshExtraSlots()
        {
            bool shouldAddSlots = IsEquippedOnCharacter();
            if (shouldAddSlots == IsAddingSlots) return;

            if (shouldAddSlots)
            {
                AddExtraSlots();
            }
            else
            {
                RemoveExtraSlots();
            }
        }

        private void AddExtraSlots()
        {
            if (OwnerInventoryUI == null)
            {
                if (Time.time < NextInventoryUISearchTime) return;
                NextInventoryUISearchTime = Time.time + 1f;

                OwnerInventoryUI = FindInventoryUI(OwnerInventory);
                if (OwnerInventoryUI == null) return;
            }

            AddedColumns = ExtraColumns;
            AddedRows = ExtraRows;
            ResizeGrid(OwnerInventoryUI, AddedColumns, AddedRows);
            IsAddingSlots = true;
        }

        private void RemoveExtraSlots()
        {
            if (!IsAddingSlots) return;
            IsAddingSlots = false;

            if (OwnerInventoryUI == null || !gameObject.scene.isLoaded) return;

            ResizeGrid(OwnerInventoryUI, -AddedColumns, -AddedRows);
        }

        private static void ResizeGrid(InventoryUIManager inventoryUI, int columns, int rows)
        {
            if (columns == 0 && rows == 0) return;

            if (inventoryUI.Grid != null)
            {
                inventoryUI.ExpandGrid(columns, rows);
                return;
            }

            inventoryUI.GridColumns += columns;
            inventoryUI.GridRows += rows;
        }

        private static InventoryUIManager FindInventoryUI(JUInventory inventory)
        {
#if UNITY_2022_2_OR_NEWER
            InventoryUIManager[] inventoryUIs = FindObjectsByType<InventoryUIManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
            InventoryUIManager[] inventoryUIs = FindObjectsOfType<InventoryUIManager>(true);
#endif
            foreach (InventoryUIManager inventoryUI in inventoryUIs)
            {
                if (inventoryUI.IsLootView) continue;

                if (inventoryUI.TargetInventory == inventory) return inventoryUI;
            }
            return null;
        }
        #endregion
    }
}
