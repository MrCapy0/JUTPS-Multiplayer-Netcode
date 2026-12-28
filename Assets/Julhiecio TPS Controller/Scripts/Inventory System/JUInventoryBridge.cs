using System.Collections.Generic;
using JUTPS.InventorySystem.UI;
using JUTPS.ItemSystem;
using JUTPS.WeaponSystem;
using UnityEngine;

namespace JUTPS.InventorySystem
{
    // The external inventory decides what the player has, the JU Inventory only shows and equips it on the character.
    [RequireComponent(typeof(JUInventory))]
    [DisallowMultipleComponent]
    public abstract class JUInventoryBridge : MonoBehaviour
    {
        [Header("Settings")]
        public bool HideDefaultInventoryUI = true;

        private readonly Dictionary<JUItem, int> SyncedQuantities = new Dictionary<JUItem, int>();
        private readonly Dictionary<Weapon, int> SyncedBullets = new Dictionary<Weapon, int>();

        public JUInventory Inventory { get; private set; }
        public bool HasStarted { get; private set; }

        protected virtual void Awake()
        {
            Inventory = GetComponent<JUInventory>();
        }

        protected virtual void OnEnable()
        {
            Inventory.ExternalInventory = this;
            Inventory.LinkAmmoItems();
            Inventory.OnDropItem.AddListener(RemoveBulletsFromDroppedWeapon);
        }

        protected virtual void OnDisable()
        {
            Inventory.ExternalInventory = null;
            Inventory.LinkAmmoItems();
            Inventory.OnDropItem.RemoveListener(RemoveBulletsFromDroppedWeapon);

            foreach (Weapon weapon in SyncedBullets.Keys)
            {
                if (weapon != null)
                {
                    weapon.OnReload.RemoveListener(SendCharacterChanges);
                }
            }

            HasStarted = false;
            SyncedQuantities.Clear();
            SyncedBullets.Clear();
        }

        protected virtual void LateUpdate()
        {
            if (Inventory.HasStarted == false) return;

            StartBridge();
            SendCharacterChanges();
        }

        #region EXTERNAL INVENTORY FUNCTIONS
        // Items and ammo use the same functions, both are just an ID and a quantity.
        public abstract int GetQuantity(string itemID);

        // Returns how many were added, zero when the inventory is full.
        protected abstract int AddItem(string itemID, int quantity);

        protected abstract void RemoveItem(string itemID, int quantity);

        // Return null to let the JU Inventory control the item.
        public virtual string GetItemID(JUItem item)
        {
            return item.ItemName;
        }

        // Return null to let the weapon control its own bullets.
        public virtual string GetAmmoID(Weapon weapon)
        {
            return weapon.AmmoItemName;
        }

        private bool UsesExternalAmmo(Weapon weapon)
        {
            return string.IsNullOrEmpty(GetAmmoID(weapon)) == false;
        }
        #endregion

        #region CHARACTER FUNCTIONS
        // Call it every time the external inventory changes.
        public void Refresh()
        {
            if (HasStarted == false) return;

            SendCharacterChanges();
            ReceiveQuantities();
        }

        public void EquipItem(string itemID)
        {
            Refresh();
            Inventory.EquipItem(FindItemID(itemID));
        }

        public void UnequipItem(string itemID)
        {
            if (IsEquipped(itemID) == false) return;

            Inventory.UnequipItem(FindItemID(itemID));
        }

        public void DropItem(string itemID)
        {
            Inventory.DropItem(FindItemID(itemID));
            Refresh();
        }

        // For items that are not on the character, like ammo and potions.
        public JUItem DropWorldItem(JUItem itemPrefab, int quantity)
        {
            string itemID = GetItemID(itemPrefab);
            int droppedQuantity = Mathf.Min(quantity, GetQuantity(itemID));
            if (droppedQuantity <= 0) return null;

            JUItem worldItem = Instantiate(itemPrefab, Inventory.DropPosition, Quaternion.identity);
            worldItem.ItemQuantity = droppedQuantity;
            JUInventory.EnableItemPhysic(worldItem.gameObject);

            RemoveItem(itemID, droppedQuantity);
            Refresh();

            Inventory.OnDropItem.Invoke(worldItem);
            return worldItem;
        }

        // Only items that exist on the character can be equipped or dropped by the JU Inventory.
        public bool IsOnCharacter(string itemID)
        {
            return FindItemID(itemID) >= 0;
        }

        public bool IsEquipped(string itemID)
        {
            int id = FindItemID(itemID);
            return id >= 0 && Inventory.AllItems[id].gameObject.activeSelf;
        }

        public bool IsManagedItem(JUItem item)
        {
            return string.IsNullOrEmpty(GetItemID(item)) == false;
        }

        public int FindItemID(string itemID)
        {
            return Inventory.FindItemID(item => GetItemID(item) == itemID);
        }
        #endregion

        #region PICK UP
        // Also works with the items of a dead character, call it for each one of them.
        public virtual bool TryPickUp(JUItem worldItem)
        {
            Refresh();

            string itemID = GetItemID(worldItem);
            int characterItemID = FindItemID(itemID);
            bool isNewItem = GetQuantity(itemID) <= 0;

            Weapon worldWeapon = worldItem as Weapon;
            int worldBullets = worldWeapon != null ? worldWeapon.TotalBullets : 0;
            Weapon ammoWeapon = characterItemID >= 0 ? Inventory.AllItems[characterItemID] as Weapon : worldWeapon;
            bool isUsingExternalAmmo = ammoWeapon != null && UsesExternalAmmo(ammoWeapon);
            bool isSharingOwnBullets = worldWeapon != null && isNewItem == false && isUsingExternalAmmo == false;

            if (worldWeapon != null && isUsingExternalAmmo && worldBullets > 0)
            {
                worldWeapon.TotalBullets -= AddItem(GetAmmoID(ammoWeapon), worldBullets);
            }

            int worldQuantity = Mathf.Max(1, worldItem.ItemQuantity);
            int addedQuantity = AddItem(itemID, worldQuantity);
            worldItem.ItemQuantity = worldQuantity - addedQuantity;

            bool isAddingNewItem = isNewItem && addedQuantity > 0;
            if (characterItemID >= 0 && (isAddingNewItem || isSharingOwnBullets))
            {
                JUInventory.GetLootItemData(Inventory.AllItems[characterItemID], worldItem, isNewItem);
            }

            ReceiveQuantities();

            bool hasPickedUpBullets = worldWeapon != null && worldWeapon.TotalBullets < worldBullets;
            return addedQuantity > 0 || hasPickedUpBullets;
        }

        // The bullets stay in the external inventory, only the loaded magazine goes with the weapon.
        private void RemoveBulletsFromDroppedWeapon(JUItem droppedItem)
        {
            if (droppedItem is Weapon weapon && UsesExternalAmmo(weapon))
            {
                weapon.TotalBullets = 0;
            }
        }
        #endregion

        #region SYNC
        private void StartBridge()
        {
            if (HasStarted) return;

            HasStarted = true;
            ReceiveQuantities();

            if (HideDefaultInventoryUI)
            {
                HideInventoryUI();
            }
        }

        // External inventory to character.
        private void ReceiveQuantities()
        {
            foreach (JUItem item in Inventory.AllItems)
            {
                if (item == null || IsManagedItem(item) == false) continue;

                Inventory.SetItemQuantity(item, GetQuantity(GetItemID(item)));
                SyncedQuantities[item] = item.ItemQuantity;

                if (item is Weapon weapon && UsesExternalAmmo(weapon))
                {
                    // Two weapons can share the same ammo, so the reload of one must be sent before the other reloads.
                    if (SyncedBullets.ContainsKey(weapon) == false)
                    {
                        weapon.OnReload.AddListener(SendCharacterChanges);
                    }

                    weapon.TotalBullets = GetQuantity(GetAmmoID(weapon));
                    SyncedBullets[weapon] = weapon.TotalBullets;
                }
            }
        }

        // Character to external inventory: thrown grenades, broken weapons, reloads, dropped items and ammo boxes.
        private void SendCharacterChanges()
        {
            bool hasChanged = false;

            foreach (JUItem item in Inventory.AllItems)
            {
                if (item == null || IsManagedItem(item) == false) continue;

                if (SyncedQuantities.TryGetValue(item, out int syncedQuantity) == false)
                {
                    hasChanged = true;
                    continue;
                }

                int quantity = item.Unlocked ? item.ItemQuantity : 0;
                if (quantity != syncedQuantity)
                {
                    SyncedQuantities[item] = quantity;
                    SendDifference(GetItemID(item), quantity - syncedQuantity);
                    hasChanged = true;
                }

                if (item is Weapon weapon && SyncedBullets.TryGetValue(weapon, out int syncedBullets) && weapon.TotalBullets != syncedBullets)
                {
                    SyncedBullets[weapon] = weapon.TotalBullets;
                    SendDifference(GetAmmoID(weapon), weapon.TotalBullets - syncedBullets);
                    hasChanged = true;
                }
            }

            if (hasChanged)
            {
                ReceiveQuantities();
            }
        }

        private void SendDifference(string itemID, int difference)
        {
            if (difference > 0)
            {
                AddItem(itemID, difference);
            }
            else
            {
                RemoveItem(itemID, Mathf.Min(-difference, GetQuantity(itemID)));
            }
        }

        private void HideInventoryUI()
        {
#if UNITY_2022_2_OR_NEWER
            InventoryUIManager[] inventoryUIs = FindObjectsByType<InventoryUIManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
            InventoryUIManager[] inventoryUIs = FindObjectsOfType<InventoryUIManager>(true);
#endif
            foreach (InventoryUIManager inventoryUI in inventoryUIs)
            {
                if (inventoryUI.TargetInventory == Inventory || (inventoryUI.IsLootView && inventoryUI.Player == transform))
                {
                    // Its repeating functions keep running while it's disabled and would drop the items that don't fit in the grid.
                    inventoryUI.CancelInvoke();
                    inventoryUI.gameObject.SetActive(false);
                }
            }
        }
        #endregion
    }
}
