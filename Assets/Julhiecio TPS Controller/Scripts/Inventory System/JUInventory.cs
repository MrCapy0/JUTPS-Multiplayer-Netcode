using System.Collections.Generic;
using JUTPS.ArmorSystem;
using JUTPS.GameSettings;
using JUTPS.ItemSystem;
using JUTPS.JUInputSystem;
using JUTPS.WeaponSystem;
using JUTPSEditor.JUHeader;
using UnityEngine;
using UnityEngine.Events;

namespace JUTPS.InventorySystem
{
    [AddComponentMenu("JU TPS/Third Person System/Additionals/Inventory")]
    public class JUInventory : MonoBehaviour
    {
        private JUTPS.CharacterBrain.JUCharacterBrain JUCharacter;
        public enum SequentialSlotsEnum { first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth }

        [JUHeader("Settings")]
        public bool UpdateOnBodyItemsVisibility = false;
        public bool DisableAllItemsOnStart = true;
        public bool IsALoot;

        [JUHeader("Items")]
        public JUHoldableItem[] HoldableItensRightHand;
        public JUHoldableItem[] HoldableItensLeftHand;
        [HideInInspector] public JUHoldableItem[] AllHoldableItems;
        public JUItem[] AllItems;

        [JUHeader("Sequential Items")]
        public SequentialSlot[] SequenceSlot = new SequentialSlot[]
        { new SequentialSlot(SequentialSlotsEnum.first, null),
      new SequentialSlot(SequentialSlotsEnum.second, null),
      new SequentialSlot(SequentialSlotsEnum.third, null),
      new SequentialSlot(SequentialSlotsEnum.fourth, null),
      new SequentialSlot(SequentialSlotsEnum.fifth, null),
      new SequentialSlot(SequentialSlotsEnum.sixth, null),
      new SequentialSlot(SequentialSlotsEnum.seventh, null),
      new SequentialSlot(SequentialSlotsEnum.eighth, null),
      new SequentialSlot(SequentialSlotsEnum.ninth, null),
      new SequentialSlot(SequentialSlotsEnum.tenth, null)};

        [JUHeader("PickUp System")]
        public bool EnablePickup = true;
        public PickUpSystemMode PickUpMode = PickUpSystemMode.LocalSphereChecker;
        public bool UsePlayerInputs;
        public JUPlayerCharacterInputAsset PlayerInputs;
        public LayerMask ItemLayer;
        public Vector3 CheckerOffset;
        public float CheckerRadius = 1;
        public bool UseDefaultInputToPickUp = true;
        public bool AutoEquipPickedUpItems = true;
        [Range(0, 1)]
        public float HoldTimeToPickUp = 0.1f;
        private float CurrentHoldTimeToPickUp;
        private float CurrentTimeToDisablePickingUpState;

        private bool BlockPickUpUntilInteractRelease;
        [HideInInspector] public JUItem ItemToPickUp;
        [HideInInspector] public Collider[] ItemsAround;

        [HideInInspector] public Weapon[] WeaponsRightHand;
        [HideInInspector] public Weapon[] WeaponsLeftHand;

        [HideInInspector] public JUHoldableItem HoldableItemInUseInRightHand, HoldableItemInUseInLeftHand;
        [HideInInspector] public Weapon WeaponInUseInRightHand, WeaponInUseInLeftHand;
        [HideInInspector] public MeleeWeapon MeleeWeaponInUseInRightHand, MeleeWeaponInUseInLeftHand;

        [HideInInspector] public int CurrentRightHandItemID = -1, CurrentLeftHandItemID = -1; // [-1] = Hand

        [JUHeader("Inventory Capacity")]
        [Tooltip("Only used when there is no Inventory UI Manager targeting this inventory, otherwise the UI grid is the limit.")]
        [UnityEngine.Serialization.FormerlySerializedAs("LimitInventoryCapacity")]
        public bool EnableInventoryCapacityLimit = true;
        [Min(1)] public int InventoryColumns = 6;
        [Min(1)] public int InventoryRows = 8;
        [Tooltip("Left hand items don't take inventory space.")]
        [UnityEngine.Serialization.FormerlySerializedAs("IgnoreLeftHandItemsInCapacity")]
        public bool UseLeftHandItemsFilter = true;
        private float LastPickUpBlockedTime = -999f;

        [JUHeader("PickUp Outline Effect System")]
        public bool EnableOutlineEffect = true;
        [Range(1, 3)]
        private JUTPS.FX.JUOutlineEffect currentItemToOutline;

        [JUHeader("Events ")]
        public UnityEvent<ItemSystem.JUItem> OnPickUpItem;
        public UnityEvent<ItemSystem.JUItem> OnPickUpBlockedInventoryFull;
        public UnityEvent<ItemSystem.JUHoldableItem> OnSwitchItem;
        public UnityEvent<ItemSystem.JUItem> OnEquipItem;
        public UnityEvent<ItemSystem.JUItem> OnUnequipItem;

        // Receives the item created in the world, not the one on the character.
        public UnityEvent<ItemSystem.JUItem> OnDropItem;

        /// <summary>
        /// Return true if the <see cref="JUCharacter"/> is picking a near item.
        /// </summary>
        public bool IsPickingItem { get; private set; }

        public enum PickUpSystemMode { LocalSphereChecker, CameraRaycasting, CameraBoxCasting }
        /// <summary>
        /// Return true if the <see cref="JUCharacter"/> is using a <see cref="JUHoldableItem"/> on any hand (left or right).
        /// </summary>
        public bool IsItemSelected
        {
            get => HoldableItemInUseInLeftHand || HoldableItemInUseInRightHand;
        }

        /// <summary>
        /// Return true if the <see cref="JUCharacter"/> is using a <see cref="JUHoldableItem"/> on left and right hand.
        /// </summary>
        public bool IsDualWielding
        {
            get => HoldableItemInUseInLeftHand && HoldableItemInUseInRightHand;
        }

        public IInventoryCapacityProvider CapacityProvider { get; set; }

        public JUInventoryBridge ExternalInventory { get; set; }

        public bool HasStarted { get; private set; }

        internal Vector3 DropPosition => transform.position + transform.forward * 0.2f + transform.up * 0.5f;

        public JUInventory()
        {
            UsePlayerInputs = true;
        }

        private void Awake()
        {
            SetupWeaponLists();
        }

        private void Start()
        {
            if (ItemLayer.value == 0) ItemLayer = LayerMask.GetMask("Item", "Default", "Walls");
            JUCharacter = GetComponent<JUTPS.CharacterBrain.JUCharacterBrain>();

            SetupItems();
            CorrectSwitchIDs(HoldableItensLeftHand);
            CorrectSwitchIDs(HoldableItensRightHand);

            foreach (JUItem item in AllItems)
            {
                DisableItemPhysics(item.gameObject);
            }
            if (DisableAllItemsOnStart)
            {
                foreach (JUItem item in AllItems)
                {
                    if (item is JUHoldableItem) (item as JUHoldableItem).RefreshItemDependencies();
                    item.gameObject.SetActive(false);
                }
            }

            HasStarted = true;
            LinkAmmoItems();
        }
        private void LateUpdate()
        {
            SyncAmmoItems();
        }
        private void Update()
        {
            //PickUp Items Check
            CheckItemsAround();

            //Outline Effect
            OutlineEffect();

            //Unequip Items
            if (HoldableItemInUseInLeftHand != null)
            {
                if (HoldableItemInUseInLeftHand.ItemQuantity == 0 || HoldableItemInUseInLeftHand.Unlocked == false)
                {
                    UnequipItem(GetGlobalItemSwitchID(HoldableItemInUseInLeftHand, this));
                }
            }
            if (HoldableItemInUseInRightHand != null)
            {
                if (HoldableItemInUseInRightHand.ItemQuantity == 0 || HoldableItemInUseInRightHand.Unlocked == false)
                {
                    UnequipItem(GetGlobalItemSwitchID(HoldableItemInUseInRightHand, this));
                }
            }

            //Loot
            if (JUCharacter != null)
            {
                if (JUCharacter.IsDead && IsALoot == false)
                {
                    IsALoot = true;
                }
            }


        }

        [ContextMenu(" >>> Setup Items", false, 100)]
        public void SetupItems()
        {
            if (IsALoot)
            {
                RefreshItemLists();
                return;
            }

            if (JUCharacter == null)
            {
                JUCharacter = GetComponent<JUTPS.CharacterBrain.JUCharacterBrain>();
            }
            if (JUCharacter == null)
            {
                Debug.LogError("No JU Character Controller/Brain");
                return;
            }

            if (JUCharacter.anim != null)
            {
                if (JUCharacter.anim.GetBoneTransform(HumanBodyBones.RightHand) == null || JUCharacter.anim.GetBoneTransform(HumanBodyBones.RightHand) == null)
                {
                    if (IsInvoking(nameof(SetupItems)))
                    {
                        Debug.LogWarning("Unable to setup items on this character on game start as there was a problem with the character's rig, inventory will try again soon");
                        Invoke(nameof(SetupItems), 0.1f);
                    }
                    return;
                }

                RefreshItemLists();
            }
        }
        private void RefreshItemLists()
        {
            AllHoldableItems = AddNewItems(AllHoldableItems, GetComponentsInChildren<JUHoldableItem>(), transform);
            HoldableItensLeftHand = GetHandItems(HoldableItensLeftHand, false);
            HoldableItensRightHand = GetHandItems(HoldableItensRightHand, true);
            AllItems = AddNewItems(AllItems, GetComponentsInChildren<JUItem>(), transform);
            SetupWeaponLists();

            if (HasStarted)
            {
                RefreshSwitchIDs();
                LinkAmmoItems();
            }
        }

        // Stored items are disabled, so in Play Mode the registered ones are kept and the new ones go to the end of the list.
        private T[] AddNewItems<T>(T[] registeredItems, T[] activeItems, Transform parent) where T : JUItem
        {
            if (HasStarted == false || registeredItems == null) return activeItems;

            List<T> items = new List<T>();
            foreach (T item in registeredItems)
            {
                if (item != null && item.transform.IsChildOf(parent))
                {
                    items.Add(item);
                }
            }
            foreach (T item in activeItems)
            {
                if (items.Contains(item) == false)
                {
                    items.Add(item);
                }
            }

            return items.ToArray();
        }

        private JUHoldableItem[] GetHandItems(JUHoldableItem[] registeredItems, bool RightHand)
        {
            JUHoldableItem[] activeItems = GetAllItemsOnCharacterHand(gameObject, RightHand);
            if (activeItems == null) return null;

            Transform hand = GetComponent<Animator>().GetBoneTransform(RightHand ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            return AddNewItems(registeredItems, activeItems, hand);
        }

        private void RefreshSwitchIDs()
        {
            CorrectSwitchIDs(HoldableItensLeftHand);
            CorrectSwitchIDs(HoldableItensRightHand);

            CurrentLeftHandItemID = HoldableItemInUseInLeftHand != null ? HoldableItemInUseInLeftHand.ItemSwitchID : -1;
            CurrentRightHandItemID = HoldableItemInUseInRightHand != null ? HoldableItemInUseInRightHand.ItemSwitchID : -1;
        }

        private void SetupWeaponLists()
        {
            WeaponsRightHand = GetWeapons(HoldableItensRightHand);
            WeaponsLeftHand = GetWeapons(HoldableItensLeftHand);
        }
        private static Weapon[] GetWeapons(JUHoldableItem[] items)
        {
            List<Weapon> weapons = new List<Weapon>();
            if (items == null) return weapons.ToArray();

            foreach (JUHoldableItem item in items)
            {
                if (item is Weapon weapon)
                {
                    weapons.Add(weapon);
                }
            }

            return weapons.ToArray();
        }
        public static void CorrectSwitchIDs(JUHoldableItem[] ItemsArray)
        {
            if (ItemsArray == null) return;

            int changeCount = 0;

            for (int i = 0; i < ItemsArray.Length; i++)
            {
                if (ItemsArray[i].ItemSwitchID != i)
                    changeCount++;
            }

            if (changeCount == 0) return;

            string[] changes = new string[changeCount];
            int index = 0;

            UnityEngine.Object context = null;

            for (int i = 0; i < ItemsArray.Length; i++)
            {
                if (ItemsArray[i].ItemSwitchID != i)
                {
                    string leftHandIndicator = ItemsArray[i].IsLeftHandItem ? "     ( Left Hand Item )  " : "    ";
                    changes[index] = leftHandIndicator + ItemsArray[i].name + " [" + ItemsArray[i].ItemSwitchID + "] > [" + i + "]";

                    if (context == null)
                        context = ItemsArray[i].transform.root.gameObject;

                    index++;
                    ItemsArray[i].ItemSwitchID = i;
                }
            }

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine("JU Inventory auto-fixed Switch IDs:");

            for (int i = 0; i < changes.Length; i++)
            {
                sb.AppendLine(changes[i]);
            }

            Debug.Log(sb.ToString(), context);
        }

        RaycastHit[] hits;
        private void CheckItemsAround()
        {
            if (EnablePickup == false || CheckerRadius < 0.0001) return;

            if (JUCharacter != null)
            {
                if (JUCharacter.IsDriving || JUCharacter.IsRagdolled || JUCharacter.IsDead) return;
            }

            switch (PickUpMode)
            {
                case PickUpSystemMode.LocalSphereChecker:
                    ItemsAround = Physics.OverlapSphere(transform.TransformPoint(CheckerOffset), CheckerRadius, ItemLayer);
                    ItemToPickUp = null;
                    if (ItemsAround.Length > 0 && ItemToPickUp == null)
                    {
                        foreach (Collider item in ItemsAround)
                        {
                            if (item.TryGetComponent(out JUItem currentItemToPickup) && CanPickUp(currentItemToPickup))
                            {
                                ItemToPickUp = currentItemToPickup;
                            }
                        }

                    }

                    if (ItemToPickUp != null && ItemsAround.Length == 0) ItemToPickUp = null;
                    break;
                case PickUpSystemMode.CameraRaycasting:
                    Camera cam = JUCharacter.ViewCamera;
                    if (cam != null)
                    {
                        if (Physics.Raycast(cam.transform.position + cam.transform.TransformVector(CheckerOffset), cam.transform.forward, out RaycastHit hit, CheckerRadius, ItemLayer))
                        {
                            if (hit.collider.TryGetComponent(out JUItem item) && CanPickUp(item))
                            {
                                ItemToPickUp = item;
                            }
                            else
                            {
                                ItemToPickUp = null;
                            }
                        }
                        else
                        {
                            ItemToPickUp = null;
                        }
                    }
                    break;
                case PickUpSystemMode.CameraBoxCasting:
                    Camera c = JUCharacter.ViewCamera;
                    if (c != null)
                    {
                        Physics.BoxCast(c.transform.position + c.transform.TransformVector(CheckerOffset), Vector3.one, c.transform.forward, out RaycastHit hitss, c.transform.rotation, CheckerRadius, ItemLayer);

                        if (hitss.collider != null)
                        {
                            if (hitss.collider.TryGetComponent(out JUItem item) && CanPickUp(item))
                            {
                                ItemToPickUp = item;
                            }
                            else
                            {
                                ItemToPickUp = null;
                            }
                        }
                        else
                        {
                            ItemToPickUp = null;
                        }
                    }
                    break;
            }

            bool isInteractPressed = UsePlayerInputs && PlayerInputs && PlayerInputs.IsInteractPressed;
            if (!isInteractPressed)
            {
                BlockPickUpUntilInteractRelease = false;
            }

            if (IsPickingItem)
            {
                CurrentTimeToDisablePickingUpState += Time.deltaTime;
                if (CurrentTimeToDisablePickingUpState >= 0.4f)
                {
                    IsPickingItem = false;
                }
            }
            else { CurrentTimeToDisablePickingUpState = 0; }

            if (ItemToPickUp == null) return;

            if (isInteractPressed && !BlockPickUpUntilInteractRelease)
            {
                CurrentHoldTimeToPickUp += Time.deltaTime;
                if (CurrentHoldTimeToPickUp >= HoldTimeToPickUp)
                {
                    CurrentHoldTimeToPickUp = 0;
                    PickUp();
                }
            }
            else
            {
                CurrentHoldTimeToPickUp = 0;
            }

        }
        private bool CanPickUp(JUItem item)
        {
            return !(item is ThrowableItem throwable && throwable.IsThrowed);
        }
        private void OutlineEffect()
        {
            if (!EnableOutlineEffect) return;

            if (ItemToPickUp != null && currentItemToOutline == null)
            {
                if (ItemToPickUp.TryGetComponent(out FX.JUOutlineEffect outline))
                {
                    currentItemToOutline = outline;
                    outline.EnableOutline();
                }
            }

            if (currentItemToOutline == null) return;

            if ((ItemToPickUp == null && currentItemToOutline != null) || (currentItemToOutline.gameObject != ItemToPickUp.gameObject))
            {
                currentItemToOutline.DisableOutline();
                currentItemToOutline = null;
            }
        }

        public static JUHoldableItem[] GetAllItemsOnCharacterHand(GameObject character, bool RightHand = true)
        {
            JUHoldableItem[] items;

            Animator anim = character.GetComponent<Animator>();

            if (anim == null) { Debug.LogError("Unable to find items in hands because there is no animator"); return null; }
            if (anim.isHuman == false) { Debug.LogError("Unable to find items in hands because the animator is not a humanoid"); return null; }
            if (anim.GetBoneTransform(HumanBodyBones.RightHand) == null) { Debug.LogWarning("Unable to find items in hands because the animator is not a humanoid"); return null; }

            Transform hand = RightHand ? anim.GetBoneTransform(HumanBodyBones.RightHand) : anim.GetBoneTransform(HumanBodyBones.LeftHand);
            items = hand.GetComponentsInChildren<JUHoldableItem>();

            return items;
        }


        public static void DisableItemPhysics(GameObject item)
        {
            Collider[] colliders = item.GetComponentsInChildren<Collider>();
            Rigidbody[] rigidbodies = item.GetComponentsInChildren<Rigidbody>();
            foreach (Collider col in colliders)
            {
                col.enabled = false;
            }
            foreach (Rigidbody rb in rigidbodies)
            {
                rb.isKinematic = true;
            }
        }
        public static void EnableItemPhysic(GameObject item)
        {
            Collider[] colliders = item.GetComponentsInChildren<Collider>();
            Rigidbody[] rigidbodies = item.GetComponentsInChildren<Rigidbody>();
            foreach (Collider col in colliders)
            {
                col.enabled = true;
            }
            foreach (Rigidbody rb in rigidbodies)
            {
                rb.isKinematic = false;
            }
        }

        public static void PickUpNearbyItem(JUInventory InventoryToAddItem)
        {
            if (InventoryToAddItem.ItemToPickUp != null)
            {
                if (InventoryToAddItem.ExternalInventory != null && InventoryToAddItem.ExternalInventory.IsManagedItem(InventoryToAddItem.ItemToPickUp))
                {
                    InventoryToAddItem.PickUpToExternalInventory(InventoryToAddItem.ItemToPickUp);
                    return;
                }

                //Check if item is holdable
                if (InventoryToAddItem.ItemToPickUp is JUHoldableItem)
                {
                    //Get holdable monobehaviour
                    var PickedItemToUnlock = InventoryToAddItem.ItemToPickUp.GetComponent<JUHoldableItem>();

                    foreach (JUHoldableItem ItemInInventoryToUnlock in InventoryToAddItem.AllHoldableItems)
                    {
                        if (ItemInInventoryToUnlock.ItemName == PickedItemToUnlock.ItemName && ItemInInventoryToUnlock.IsLeftHandItem == PickedItemToUnlock.IsLeftHandItem)
                        {
                            //Check if can pickup item
                            // Weapons that reached the limit only give the ammunition.
                            if ((ItemInInventoryToUnlock is Weapon) == false && IsFullStackItem(ItemInInventoryToUnlock))
                            {
                                return;
                            }

                            //Check if there is space in the inventory
                            if (InventoryToAddItem.HasSpaceForItem(ItemInInventoryToUnlock) == false)
                            {
                                InventoryToAddItem.NotifyPickUpBlockedByCapacity(ItemInInventoryToUnlock);
                                return;
                            }

                            InventoryToAddItem.BlockPickUpUntilInteractRelease = IsFullSingleItem(ItemInInventoryToUnlock);

                            //Transfer item data
                            InventoryToAddItem.AddPickedItemData(ItemInInventoryToUnlock, PickedItemToUnlock);
                            InventoryToAddItem.RefreshInBodyItemVisibility();

                            //Destroy Item in scenary
                            if (PickedItemToUnlock.ItemQuantity <= 0)
                            {
                                Destroy(PickedItemToUnlock.gameObject);
                            }

                            // On Pickup Item Event Call
                            InventoryToAddItem.OnPickUpItem.Invoke(ItemInInventoryToUnlock);

                            InventoryToAddItem.IsPickingItem = true;

                            if (InventoryToAddItem.AutoEquipPickedUpItems)
                            {
                                InventoryToAddItem.JUCharacter.SwitchToItem(ItemInInventoryToUnlock.ItemSwitchID, !ItemInInventoryToUnlock.IsLeftHandItem);
                            }
                            return;
                        }
                    }
                }
                else
                {
                    foreach (JUItem ItemInInventoryToAdd in InventoryToAddItem.AllItems)
                    {
                        var PickedToAdd = InventoryToAddItem.ItemToPickUp;

                        if (ItemInInventoryToAdd.ItemSwitchID == PickedToAdd.ItemSwitchID && ItemInInventoryToAdd.ItemName == PickedToAdd.ItemName)
                        {
                            //Check if can pickup item
                            if (IsFullStackItem(ItemInInventoryToAdd))
                            {
                                return;
                            }

                            //Check if there is space in the inventory
                            if (InventoryToAddItem.HasSpaceForItem(ItemInInventoryToAdd) == false)
                            {
                                InventoryToAddItem.NotifyPickUpBlockedByCapacity(ItemInInventoryToAdd);
                                return;
                            }

                            InventoryToAddItem.BlockPickUpUntilInteractRelease = IsFullSingleItem(ItemInInventoryToAdd);

                            //Transfer item data
                            InventoryToAddItem.AddPickedItemData(ItemInInventoryToAdd, PickedToAdd);
                            InventoryToAddItem.RefreshInBodyItemVisibility();

                            //Destroy Item in scenary
                            if (PickedToAdd.ItemQuantity <= 0)
                            {
                                Destroy(PickedToAdd.gameObject);
                            }

                            // On Pickup Item Event Call
                            InventoryToAddItem.OnPickUpItem.Invoke(ItemInInventoryToAdd);

                            InventoryToAddItem.IsPickingItem = true;
                            return;
                        }
                    }
                }
            }
            else
            {
                Debug.LogError("It was not possible to pick up the item because ItemToPickUp variable is null");
            }


        }
        public static JUHoldableItem GetCurrentHoldableItemInUsing(JUInventory inventory, bool RightHand = true)
        {
            JUHoldableItem itemInUse = null;
            if (RightHand)
            {
                foreach (JUHoldableItem item in inventory.HoldableItensRightHand)
                {
                    if (item.ItemSwitchID == inventory.CurrentRightHandItemID) itemInUse = item;
                }
            }
            else
            {
                foreach (JUHoldableItem item in inventory.HoldableItensLeftHand)
                {
                    if (item.ItemSwitchID == inventory.CurrentLeftHandItemID) itemInUse = item;
                }
            }
            return itemInUse;
        }

        /// <summary>
        /// Disable items that are not selected as ItemInUse and enable the selected one
        /// </summary>
        protected virtual void RefreshItemsVisibility()
        {
            for (int i = 0; i < HoldableItensRightHand.Length; i++)
            {
                if (CurrentRightHandItemID > -1)
                {
                    //If its not the item of index, disable it.
                    if (i != CurrentRightHandItemID)
                    {
                        HoldableItensRightHand[i].gameObject.SetActive(false);
                    }
                    else
                    {
                        //If its the weapon of index and its unlocked, enable it
                        if (HoldableItensRightHand[i].Unlocked == true)
                        {
                            //Set holdable item in use
                            HoldableItemInUseInRightHand = HoldableItensRightHand[i];
                            HoldableItensRightHand[i].gameObject.SetActive(true);

                            if (HoldableItemInUseInRightHand is Weapon)
                            {
                                //Set weapon in use
                                WeaponInUseInRightHand = HoldableItemInUseInRightHand.GetComponent<Weapon>();
                            }
                        }
                        else
                        {
                            HoldableItemInUseInRightHand = null;
                            WeaponInUseInRightHand = null;
                        }
                    }
                }
                else
                {
                    HoldableItensRightHand[i].gameObject.SetActive(false);
                }
            }

            for (int i = 0; i < HoldableItensLeftHand.Length; i++)
            {
                if (CurrentLeftHandItemID > -1)
                {
                    //If its not the item of index, disable it.
                    if (i != CurrentLeftHandItemID)
                    {
                        HoldableItensLeftHand[i].gameObject.SetActive(false);
                    }
                    else
                    {
                        //If its the weapon of index and its unlocked, enable it
                        if (HoldableItensLeftHand[i].Unlocked == true)
                        {
                            //Set holdable item in use
                            HoldableItemInUseInLeftHand = HoldableItensLeftHand[i];
                            HoldableItensLeftHand[i].gameObject.SetActive(true);

                            if (HoldableItemInUseInLeftHand is Weapon)
                            {
                                //Set weapon in use
                                WeaponInUseInLeftHand = HoldableItemInUseInLeftHand.GetComponent<Weapon>();
                            }
                        }
                        else
                        {
                            HoldableItemInUseInLeftHand = null;
                            WeaponInUseInLeftHand = null;
                        }
                    }
                }
                else
                {
                    HoldableItensLeftHand[i].gameObject.SetActive(false);
                }
            }
        }
        public void SwitchToItem(int id = -1, bool RightHand = true)
        {
            JUHoldableItem previousItem = RightHand ? HoldableItemInUseInRightHand : HoldableItemInUseInLeftHand;

            //>>> Loop Item Switching
            if (RightHand)
            {
                if (id < -1)
                {
                    CurrentRightHandItemID = HoldableItensRightHand.Length - 1;
                    HoldableItemInUseInRightHand = HoldableItensRightHand[HoldableItensRightHand.Length - 1];
                }
                if (id == HoldableItensRightHand.Length)
                {
                    CurrentRightHandItemID = -1;
                    WeaponInUseInRightHand = null;
                    HoldableItemInUseInRightHand = null;
                }
            }
            else
            {

                if (id < -1)
                {
                    CurrentLeftHandItemID = HoldableItensLeftHand.Length - 1;
                    HoldableItemInUseInLeftHand = HoldableItensLeftHand[HoldableItensLeftHand.Length - 1];
                }
                if (id == HoldableItensLeftHand.Length)
                {
                    CurrentLeftHandItemID = -1;
                    WeaponInUseInLeftHand = null;
                    HoldableItemInUseInLeftHand = null;
                }
            }
            if (RightHand == true)
            {

                //>>> Right Hand Switching
                foreach (JUHoldableItem item in HoldableItensRightHand)
                {
                    //Switch to hand
                    if (id < 0)
                    {
                        CurrentRightHandItemID = -1;
                        WeaponInUseInRightHand = null;
                        HoldableItemInUseInRightHand = null;
                    }
                    else
                    {
                        //Swith to item
                        if (item.ItemSwitchID == id)
                        {
                            //Return if not changed item
                            if (HoldableItemInUseInRightHand == item) return;

                            //Set item in use
                            HoldableItemInUseInRightHand = item;

                            //Set weapon in use if its weapon
                            if (item is Weapon) { WeaponInUseInRightHand = item.GetComponent<Weapon>(); } else { WeaponInUseInRightHand = null; }

                            //Set weapon in use if its weapon
                            if (item is MeleeWeapon) { MeleeWeaponInUseInRightHand = item.GetComponent<MeleeWeapon>(); } else { MeleeWeaponInUseInRightHand = null; }

                            CurrentRightHandItemID = id;

                            // On Switch Item Event Call
                            OnSwitchItem.Invoke(item);
                        }
                    }
                }
            }
            if (RightHand == false)
            {
                //>>> Left Hand Switching
                foreach (JUHoldableItem item in HoldableItensLeftHand)
                {
                    //Switch to hand
                    if (id < 0)
                    {
                        CurrentLeftHandItemID = id;
                        WeaponInUseInLeftHand = null;
                        HoldableItemInUseInLeftHand = null;
                    }
                    else
                    {
                        //Swith to item
                        if (item.ItemSwitchID == id)
                        {
                            //Return if not changed item
                            if (HoldableItemInUseInLeftHand == item) return;

                            //Set item in use
                            HoldableItemInUseInLeftHand = item;

                            //Set weapon in use if its weapon
                            if (item is Weapon) { WeaponInUseInLeftHand = item.GetComponent<Weapon>(); } else { WeaponInUseInLeftHand = null; }

                            //Set weapon in use if its weapon
                            if (item is MeleeWeapon) { MeleeWeaponInUseInLeftHand = item.GetComponent<MeleeWeapon>(); } else { MeleeWeaponInUseInLeftHand = null; }

                            CurrentLeftHandItemID = id;

                            // On Switch Item Event Call
                            OnSwitchItem.Invoke(item);
                        }
                    }
                }
            }


            UpdateItemInUse();
            RefreshItemsVisibility();
            RefreshInBodyItemVisibility();

            JUHoldableItem currentItem = RightHand ? HoldableItemInUseInRightHand : HoldableItemInUseInLeftHand;
            if (currentItem == previousItem) return;

            if (previousItem != null)
            {
                OnUnequipItem.Invoke(previousItem);
            }
            if (currentItem != null)
            {
                OnEquipItem.Invoke(currentItem);
            }
        }
        public static int GetGlobalItemSwitchID(JUItem item, JUInventory inventory)
        {
            int global_id = -3;

            if (item == null) return global_id;

            for (int i = 0; i < inventory.AllItems.Length; i++)
            {
                if (inventory.AllItems[i].ItemName == item.ItemName) global_id = i;
            }
            return global_id;
        }

        public int GetNextUnlockedItemID(int CurrentID, bool LocalID = true, bool RightHand = true)
        {
            int item_id;
            if (LocalID)
            {
                if (RightHand)
                {
                    item_id = NextUnlockedItemLocalIndexRightHand(CurrentID);
                }
                else
                {
                    item_id = NextUnlockedItemLocalIndexLeftHand(CurrentID);
                }
            }
            else
            {
                if (RightHand)
                {
                    item_id = GetGlobalItemSwitchID(item: HoldableItensRightHand[NextUnlockedItemLocalIndexRightHand(CurrentID)], inventory: this);
                }
                else
                {
                    item_id = GetGlobalItemSwitchID(item: HoldableItensLeftHand[NextUnlockedItemLocalIndexLeftHand(CurrentID)], inventory: this);
                }
            }
            return item_id;
        }
        public int GetPreviousUnlockedItemID(int CurrentID, bool LocalID = true, bool RightHand = true)
        {
            int item_id;
            if (LocalID)
            {
                if (RightHand)
                {
                    item_id = PreviousUnlockedItemLocalIndexRightHand(CurrentID);
                }
                else
                {
                    item_id = PreviousUnlockedItemLocalIndexLeftHand(CurrentID);
                }
            }
            else
            {
                if (RightHand)
                {
                    item_id = GetGlobalItemSwitchID(item: HoldableItensRightHand[PreviousUnlockedItemLocalIndexRightHand(CurrentID)], inventory: this);
                }
                else
                {
                    item_id = GetGlobalItemSwitchID(item: HoldableItensLeftHand[PreviousUnlockedItemLocalIndexLeftHand(CurrentID)], inventory: this);
                }
            }
            return item_id;
        }
        public int GetLastUnlockedItemID(int CurrentID, bool LocalID = true, bool RightHand = true)
        {
            int item_id;

            if (LocalID)
            {
                if (RightHand)
                {
                    item_id = LastUnlockedItemLocalIndexRightHand(CurrentID);
                }
                else
                {
                    item_id = LastUnlockedItemLocalIndexLeftHand(CurrentID);
                }
            }
            else
            {
                if (RightHand)
                {
                    item_id = GetGlobalItemSwitchID(
                        item: HoldableItensRightHand[LastUnlockedItemLocalIndexRightHand(CurrentID)],
                        inventory: this
                    );
                }
                else
                {
                    item_id = GetGlobalItemSwitchID(
                        item: HoldableItensLeftHand[LastUnlockedItemLocalIndexLeftHand(CurrentID)],
                        inventory: this
                    );
                }
            }

            return item_id;
        }

        public void SetSequentialSlotItem(SequentialSlotsEnum slot, JUItem item)
        {
            foreach (SequentialSlot s in SequenceSlot)
            {
                if (s.SelectedSlot == slot)
                {
                    s.ItemInThisSlot = item;
                    if (item != null) Debug.Log(slot.ToString() + "Slot now has the item : " + item.ItemName);
                }
            }
        }
        public JUItem GetSequentialSlotItem(SequentialSlotsEnum slot)
        {
            JUItem itemSlotToReturn = null;

            foreach (SequentialSlot s in SequenceSlot)
            {
                if (s.SelectedSlot == slot) itemSlotToReturn = s.ItemInThisSlot;
            }

            return itemSlotToReturn;
        }


        public int NextUnlockedItemLocalIndexRightHand(int CurrentID)
        {
            for (int i = CurrentID + 1; i < HoldableItensRightHand.Length; i++)
            {
                if (HoldableItensRightHand[i].Unlocked && HoldableItensRightHand[i].ItemQuantity > 0)
                {
                    return i;
                }
            }

            if (JUCharacter && !JUCharacter.AllowBareHands)
            {
                for (int i = 0; i <= CurrentID && i < HoldableItensRightHand.Length; i++)
                {
                    if (HoldableItensRightHand[i].Unlocked && HoldableItensRightHand[i].ItemQuantity > 0)
                    {
                        return i;
                    }
                }
            }

            return -1;
        }
        public int NextUnlockedItemLocalIndexLeftHand(int CurrentID)
        {
            int length = HoldableItensLeftHand.Length;
            if (length == 0) return -1;

            for (int i = 1; i <= length; i++)
            {
                int index = (CurrentID + i) % length;

                if (HoldableItensLeftHand[index].Unlocked && HoldableItensLeftHand[index].ItemQuantity > 0)
                {
                    return index;
                }
            }

            return -1;
        }

        protected int PreviousUnlockedItemLocalIndexRightHand(int CurrentID)
        {
            for (int i = Mathf.Min(CurrentID, HoldableItensRightHand.Length) - 1; i >= 0; i--)
            {
                if (HoldableItensRightHand[i].Unlocked && HoldableItensRightHand[i].ItemQuantity > 0)
                {
                    return i;
                }
            }

            if (JUCharacter && !JUCharacter.AllowBareHands)
            {
                for (int i = HoldableItensRightHand.Length - 1; i >= CurrentID && i >= 0; i--)
                {
                    if (HoldableItensRightHand[i].Unlocked && HoldableItensRightHand[i].ItemQuantity > 0)
                    {
                        return i;
                    }
                }
            }

            return -1;
        }
        protected int PreviousUnlockedItemLocalIndexLeftHand(int CurrentID)
        {
            int length = HoldableItensLeftHand.Length;
            if (length == 0) return -1;

            int startID = CurrentID < 0 ? length : CurrentID;
            for (int i = 1; i <= length; i++)
            {
                int index = (startID - i + length) % length;

                if (HoldableItensLeftHand[index].Unlocked && HoldableItensLeftHand[index].ItemQuantity > 0)
                {
                    return index;
                }
            }

            return -1;
        }
        protected int LastUnlockedItemLocalIndexRightHand(int CurrentID)
        {
            int item_id = -1;

            // Force start from a unlocked item if have.
            if (JUCharacter && !JUCharacter.AllowBareHands)
            {
                item_id = Mathf.Min(CurrentID + 1, HoldableItensRightHand.Length - 1);

                var tries = 0; // Used to avoid infinite loop if does not have unlocked items.
                while (tries < HoldableItensRightHand.Length)
                {
                    if (HoldableItensRightHand[item_id].Unlocked && HoldableItensRightHand[item_id].ItemQuantity > 0)
                        break;

                    item_id += 1;
                    if (item_id >= HoldableItensRightHand.Length)
                        item_id = 0;

                    tries += 1;
                }

                // Does not have an unlocked item.
                if (tries >= HoldableItensRightHand.Length)
                    item_id = -1;
            }

            for (int i = HoldableItensRightHand.Length; i > 0; i--)
            {
                if (i < HoldableItensRightHand.Length && i != CurrentID)
                {
                    if (HoldableItensRightHand[i].Unlocked == true)
                    {
                        item_id = HoldableItensRightHand[i].ItemSwitchID;
                        return HoldableItensRightHand[i].ItemSwitchID;
                    }
                }
            }

            return item_id;
        }
        protected int LastUnlockedItemLocalIndexLeftHand(int CurrentID)
        {
            int item_id = -1;

            // Force start from a unlocked item if have.
            if (JUCharacter && !JUCharacter.AllowBareHands)
            {
                item_id = Mathf.Min(CurrentID + 1, HoldableItensLeftHand.Length - 1);

                var tries = 0; // Used to avoid infinite loop if does not have unlocked items.
                while (tries < HoldableItensLeftHand.Length)
                {
                    if (HoldableItensLeftHand[item_id].Unlocked && HoldableItensLeftHand[item_id].ItemQuantity > 0)
                        break;

                    item_id += 1;
                    if (item_id >= HoldableItensLeftHand.Length)
                        item_id = 0;

                    tries += 1;
                }

                // Does not have an unlocked item.
                if (tries >= HoldableItensLeftHand.Length)
                    item_id = -1;
            }

            for (int i = CurrentID; i < HoldableItensLeftHand.Length; i++)
            {
                if (i < HoldableItensLeftHand.Length && i != CurrentID)
                {
                    if (HoldableItensLeftHand[i].Unlocked == true)
                    {
                        item_id = HoldableItensLeftHand[i].ItemSwitchID;
                        return HoldableItensLeftHand[i].ItemSwitchID;
                    }
                }
            }

            return item_id;
        }
        public void RefreshInBodyItemVisibility()
        {
            if (UpdateOnBodyItemsVisibility == false) return;
            for (int i = HoldableItensRightHand.Length - 1; i > -1; i--)
            {
                if (i != CurrentRightHandItemID)
                {
                    if (HoldableItensRightHand[i].Unlocked == true && HoldableItensRightHand[i].ItemModelInBody != null)
                    {
                        HoldableItensRightHand[i].ItemModelInBody.gameObject.SetActive(true);
                    }
                    else if (HoldableItensRightHand[i].ItemModelInBody != null)
                    {
                        HoldableItensRightHand[i].ItemModelInBody.gameObject.SetActive(false);
                    }
                }
                else
                {
                    if (HoldableItensRightHand[i].Unlocked == true && HoldableItensRightHand[i].ItemModelInBody != null)
                    {
                        HoldableItensRightHand[i].ItemModelInBody.gameObject.SetActive(false);
                    }
                }
            }
        }

        #region INVENTORY CAPACITY
        private static void LockItemIfEmpty(JUItem item)
        {
            if (item != null && item.ItemQuantity <= 0)
            {
                item.Unlocked = false;
            }
        }

        public bool HasSpaceForItem(JUItem item)
        {
            if (item == null) return false;

            if (item.Unlocked && item.ItemQuantity > 0) return true;

            if (CapacityProvider != null) return CapacityProvider.HasSpaceFor(item);

            if (EnableInventoryCapacityLimit == false) return true;

            return HasSpaceInInternalGrid(item);
        }

        private void NotifyPickUpBlockedByCapacity(JUItem item)
        {
            if (Time.time - LastPickUpBlockedTime < 1f) return;
            LastPickUpBlockedTime = Time.time;

            if (OnPickUpBlockedInventoryFull != null)
            {
                OnPickUpBlockedInventoryFull.Invoke(item);
            }
        }

        private bool OccupiesInventorySpace(JUItem item)
        {
            if (item == null) return false;

            JUHoldableItem holdableItem = item as JUHoldableItem;
            if (UseLeftHandItemsFilter && holdableItem != null && holdableItem.IsLeftHandItem) return false;

            return true;
        }

        private bool HasSpaceInInternalGrid(JUItem newItem)
        {
            if (OccupiesInventorySpace(newItem) == false) return true;

            List<JUItem> storedItems = new List<JUItem>();
            if (AllItems != null)
            {
                foreach (JUItem item in AllItems)
                {
                    if (item == null || item == newItem) continue;
                    if (item.Unlocked == false || item.ItemQuantity <= 0) continue;
                    if (OccupiesInventorySpace(item) == false) continue;

                    storedItems.Add(item);
                }
            }
            storedItems.Add(newItem);

            return InventoryGrid.CanFitItems(items: storedItems, columns: InventoryColumns, rows: InventoryRows);
        }
        #endregion

        public void PickUp()
        {
            if (ItemToPickUp == null) return;

            PickUpNearbyItem(this);
        }

        /// <summary>
        /// This function copies or adds data according to the item type. Useful for the pickup system.
        /// </summary>
        /// <param name="OnInventoryItem"></param>
        /// <param name="ItemToPickup"></param>
        public void AddPickedItemData(JUItem OnInventoryItem, JUItem ItemToPickup)
        {
            GetLootItem(OnInventoryItem, ItemToPickup);
        }

        /// <summary>
        /// Get Item by Switch ID
        /// </summary>
        /// <param name="globalID">Global Item Switch ID</param>
        /// <returns></returns>
        public JUItem GetItem(int globalID) { return AllItems[globalID]; }

        /// <summary>
        /// Returns an item according to the item name or gameobject name
        /// </summary>
        /// <param name="itemName">item name or gameobject name</param>
        /// <returns></returns>
        public JUItem GetItem(string itemName)
        {
            JUItem itemToReturn = null;
            foreach (JUItem currentItem in AllItems)
            {
                if (currentItem.ItemName == itemName || currentItem.name == itemName)
                {
                    itemToReturn = currentItem;
                }
            }
            return itemToReturn;
        }

        /// <summary>
        /// Returns an item according to the item name or gameobject name
        /// </summary>
        /// <param name="itemName">item name or gameobject name</param>
        /// <param name="inventory"></param>
        /// <returns></returns>
        public static JUItem GetItem(JUInventory inventory, string itemName)
        {
            JUItem itemToReturn = null;
            foreach (JUItem currentItem in inventory.AllItems)
            {
                if (currentItem.ItemName == itemName || currentItem.name == itemName)
                {
                    itemToReturn = currentItem;
                }
            }
            return itemToReturn;
        }

        public void GetLootItem(JUItem itemOnThisInventory, JUItem itemOnLoot)
        {
            if (IsFullSingleItem(itemOnThisInventory))
            {
                SwapItem(itemOnThisInventory);
            }

            bool isNewItem = itemOnThisInventory.Unlocked == false || itemOnThisInventory.ItemQuantity <= 0;
            int currentQuantity = isNewItem ? 0 : itemOnThisInventory.ItemQuantity;

            int lootQuantity = Mathf.Max(1, itemOnLoot.ItemQuantity);
            int takenQuantity = Mathf.Min(lootQuantity, Mathf.Max(0, itemOnThisInventory.MaxItemQuantity - currentQuantity));

            itemOnThisInventory.ItemQuantity = currentQuantity + takenQuantity;
            if (itemOnThisInventory.ItemQuantity > 0)
            {
                itemOnThisInventory.Unlocked = true;
            }

            GetLootItemData(itemOnThisInventory, itemOnLoot, isNewItem);

            itemOnLoot.ItemQuantity = lootQuantity - takenQuantity;
            LockItemIfEmpty(itemOnLoot);
        }

        internal static void GetLootItemData(JUItem itemOnThisInventory, JUItem itemOnLoot, bool isNewItem)
        {
            if (itemOnThisInventory is Weapon localWeapon && itemOnLoot is Weapon lootWeapon)
            {
                // The bullets of an ammo item are looted with the item.
                int lootBullets = lootWeapon.AmmoItem != null ? 0 : lootWeapon.TotalBullets;

                if (isNewItem)
                {
                    localWeapon.TotalBullets = localWeapon.AmmoItem != null ? localWeapon.TotalBullets + lootBullets : lootBullets;
                    localWeapon.BulletsAmounts = lootWeapon.BulletsAmounts;
                }
                else
                {
                    localWeapon.TotalBullets += lootBullets;
                    lootWeapon.TotalBullets -= lootBullets;
                }
            }

            if (!isNewItem) return;

            if (itemOnThisInventory is MeleeWeapon localMeleeWeapon && itemOnLoot is MeleeWeapon lootMeleeWeapon)
            {
                localMeleeWeapon.MeleeWeaponHealth = lootMeleeWeapon.MeleeWeaponHealth;
            }

            if (itemOnThisInventory is Armor localArmor && itemOnLoot is Armor lootArmor)
            {
                localArmor.Health = lootArmor.Health;
            }
        }

        private static bool IsFullSingleItem(JUItem item)
        {
            return item.Unlocked && item.MaxItemQuantity == 1 && item.ItemQuantity >= 1;
        }

        private static bool IsFullStackItem(JUItem item)
        {
            return item.Unlocked && item.MaxItemQuantity > 1 && item.ItemQuantity >= item.MaxItemQuantity;
        }

        private void SwapItem(JUItem itemOnThisInventory)
        {
            JUItem worldItem = InstantiateWorldItem(itemOnThisInventory);
            itemOnThisInventory.ItemQuantity = 0;
            RemoveAmmoItemBullets(itemOnThisInventory, worldItem);
            OnDropItem.Invoke(worldItem);
        }

        private static void TransferToWorldItem(JUItem item, JUItem worldItem)
        {
            if (item.DropEntireStack)
            {
                worldItem.ItemQuantity = item.ItemQuantity;
                item.ItemQuantity = 0;
            }
            else
            {
                worldItem.ItemQuantity = 1;
                item.RemoveItem();
            }

            LockItemIfEmpty(item);
            RemoveAmmoItemBullets(item, worldItem);
        }

        // The bullets stay in the ammo item, only the loaded magazine goes with the weapon.
        private static void RemoveAmmoItemBullets(JUItem item, JUItem worldItem)
        {
            if (item is Weapon weapon && weapon.AmmoItem != null && worldItem is Weapon worldWeapon)
            {
                worldWeapon.TotalBullets = 0;
            }
        }

        public void DropItem(int ID, bool IsRightHandItem = true)
        {
            if (IsRightHandItem)
            {
                if (HoldableItensRightHand[ID].Unlocked == false) return;

                //Get Item World Scale 
                Vector3 worldScale = HoldableItensRightHand[ID].transform.lossyScale;

                //Instantiate Item
                var dropedItem = (GameObject)Instantiate(HoldableItensRightHand[ID].gameObject, DropPosition, Quaternion.identity);
                dropedItem.transform.localScale = worldScale;
                EnableItemPhysic(dropedItem);
                dropedItem.SetActive(true);
                dropedItem.layer = JULayerSettings.Item;

                JUItem worldItem = dropedItem.GetComponent<JUItem>();
                TransferToWorldItem(HoldableItensRightHand[ID], worldItem);

                //Switch Item
                if (JUCharacter == null)
                {
                    SwitchToItem(-1, RightHand: true);
                }
                else
                {
                    JUCharacter.SwitchToItem(-1, RightHand: true);
                }

                OnDropItem.Invoke(worldItem);
            }
            else
            {
                if (HoldableItensLeftHand[ID].Unlocked == false) return;

                //Get Item World Scale
                Vector3 worldScale = HoldableItensLeftHand[ID].transform.lossyScale;

                //Instantiate Item
                var dropedItem = (GameObject)Instantiate(HoldableItensLeftHand[ID].gameObject, DropPosition, Quaternion.identity);
                dropedItem.transform.localScale = worldScale;
                EnableItemPhysic(dropedItem);
                dropedItem.SetActive(true);
                dropedItem.layer = JULayerSettings.Item;

                JUItem worldItem = dropedItem.GetComponent<JUItem>();
                TransferToWorldItem(HoldableItensLeftHand[ID], worldItem);

                //Switch Item
                if (JUCharacter == null)
                {
                    SwitchToItem(-1, RightHand: false);
                }
                else
                {
                    JUCharacter.SwitchToItem(-1, RightHand: false);
                }

                OnDropItem.Invoke(worldItem);
            }
            RefreshInBodyItemVisibility();
        }
        public void DropItem(int ID)
        {
            if (ID < 0) return;
            if (ID >= AllItems.Length) return;
            if (AllItems[ID].Unlocked == false) return;

            JUItem worldItem = InstantiateWorldItem(AllItems[ID]);
            TransferToWorldItem(AllItems[ID], worldItem);
            if (AllItems[ID] is Armor && AllItems[ID].gameObject.activeInHierarchy) { AllItems[ID].gameObject.SetActive(false); }

            //Switch Item
            if (AllItems[ID] is JUHoldableItem)
            {
                if (AllItems[ID].gameObject.activeInHierarchy)
                {
                    if (JUCharacter == null)
                    {
                        SwitchToItem(-1, RightHand: true);
                    }
                    else
                    {
                        JUCharacter.SwitchToItem(-1, RightHand: true);
                    }
                }
            }
            RefreshInBodyItemVisibility();
            OnDropItem.Invoke(worldItem);
        }

        private JUItem InstantiateWorldItem(JUItem item)
        {
            Vector3 worldScale = item.transform.lossyScale;

            if (item is Armor armor && armor.Parts != null)
            {
                foreach (GameObject armorPart in armor.Parts)
                {
                    if (armorPart != null)
                    {
                        armorPart.transform.parent = item.transform;
                    }
                }
            }

            GameObject droppedItem = Instantiate(item.gameObject, DropPosition, item.transform.rotation);
            droppedItem.transform.localScale = worldScale;

            // Convert Skinned Mesh Renderer to Mesh Renderer to avoid bugs
            if (droppedItem.TryGetComponent(out SkinnedMeshRenderer skinnedMesh))
            {
                droppedItem.AddComponent<MeshFilter>().sharedMesh = skinnedMesh.sharedMesh;
                droppedItem.AddComponent<MeshRenderer>().sharedMaterials = skinnedMesh.sharedMaterials;
                Destroy(skinnedMesh);
            }

            if (droppedItem.TryGetComponent(out Armor droppedArmor))
            {
                droppedArmor.DamageablesToProtect = new DamageableBodyPart[0];
            }

            EnableItemPhysic(droppedItem);
            droppedItem.SetActive(true);
            droppedItem.layer = JULayerSettings.Item;

            return droppedItem.GetComponent<JUItem>();
        }

        public void EquipItem(int ID)
        {
            //Out of the bounds
            if (ID < 0 || ID >= AllItems.Length) return;

            if (AllItems[ID].Unlocked == false) return;


            if (AllItems[ID] is Armor armor)
            {
                // Unequip old armors that uses the same place of the new armor to equip.
                foreach (var i in AllItems)
                {
                    if (i is Armor otherArmor && otherArmor.Equiped && i.ItemFilterTag == AllItems[ID].ItemFilterTag)
                    {
                        UnequipItem(GetGlobalItemSwitchID(i, this));
                    }
                }

                armor.Equiped = true;
                AllItems[ID].gameObject.SetActive(true);
                OnEquipItem.Invoke(armor);
                return;
            }
            if ((AllItems[ID].GetType()).IsSubclassOf(typeof(JUHoldableItem)) == false)
            {
                AllItems[ID].gameObject.SetActive(true);
                return;
            }

            //Get Respective Item
            JUHoldableItem holdableItem = AllItems[ID] as JUHoldableItem;

            if (JUCharacter == null)
            {
                //Equip directly to inventory
                SwitchToItem(AllItems[ID].ItemSwitchID, !holdableItem.IsLeftHandItem);
                return;
            }
            else
            {
                //Equip with the controller
                JUCharacter.SwitchToItem(AllItems[ID].ItemSwitchID, !holdableItem.IsLeftHandItem);
            }
        }
        public void UnequipItem(int ID)
        {
            //Out of the bounds
            if (ID < 0 || ID >= AllItems.Length || AllItems[ID] == null) return;

            if (AllItems[ID] is Armor armor)
            {
                armor.Equiped = false;
                AllItems[ID].gameObject.SetActive(false);
                OnUnequipItem.Invoke(armor);
                return;
            }

            if ((AllItems[ID].GetType()).IsSubclassOf(typeof(JUHoldableItem)) == false)
            {
                AllItems[ID].gameObject.SetActive(false);
                if (AllItems[ID] is JUHoldableItem baseHoldableItem)
                {
                    if (baseHoldableItem.IsLeftHandItem == false)
                    {
                        HoldableItemInUseInRightHand = null;
                    }
                    else
                    {
                        HoldableItemInUseInLeftHand = null;
                    }
                }

                return;
            }

            //Get Respective Item
            JUHoldableItem holdableItem = AllItems[ID] as JUHoldableItem;

            if (!holdableItem.IsLeftHandItem)
            {
                //Switch Item
                if (JUCharacter == null)
                {
                    SwitchToItem(-1, RightHand: true);
                }
                else
                {
                    JUCharacter.SwitchToItem(-1, RightHand: true);
                }
            }
            else
            {
                //Switch Item
                if (JUCharacter == null)
                {
                    SwitchToItem(-1, RightHand: false);
                }
                else
                {
                    JUCharacter.SwitchToItem(-1, RightHand: false);
                }
            }
        }

        #region AMMO ITEMS
        // With an external inventory, the bridge takes care of the ammo.
        internal void LinkAmmoItems()
        {
            if (HasStarted == false) return;

            foreach (JUItem item in AllItems)
            {
                if (item is Weapon weapon)
                {
                    weapon.LinkAmmoItem(ExternalInventory == null ? FindAmmoItem(weapon.AmmoItemName) : null);
                }
            }
        }

        private JUItem FindAmmoItem(string ammoItemName)
        {
            if (string.IsNullOrEmpty(ammoItemName)) return null;

            return System.Array.Find(AllItems, item => item != null && !(item is JUHoldableItem) && item.ItemName == ammoItemName);
        }

        private void SyncAmmoItems()
        {
            if (HasStarted == false) return;

            foreach (JUItem item in AllItems)
            {
                if (item is Weapon weapon)
                {
                    weapon.SyncAmmoItem();
                }
            }
        }
        #endregion

        #region EXTERNAL INVENTORY
        // Use these functions when the item is known by name, like in a quest reward or in another inventory system.
        public void EquipItem(string itemName)
        {
            EquipItem(FindItemID(itemName));
        }

        public void UnequipItem(string itemName)
        {
            int id = FindItemID(itemName);
            if (id < 0 || AllItems[id].gameObject.activeSelf == false) return;

            UnequipItem(id);
        }

        public void DropItem(string itemName)
        {
            DropItem(FindItemID(itemName));
        }

        public void SetItemQuantity(string itemName, int quantity)
        {
            foreach (JUItem item in AllItems)
            {
                if (item != null && HasName(item, itemName))
                {
                    SetItemQuantity(item, quantity);
                }
            }
        }

        public void SetItemQuantity(JUItem item, int quantity)
        {
            item.ItemQuantity = Mathf.Clamp(quantity, 0, item.MaxItemQuantity);
            item.Unlocked = item.ItemQuantity > 0;

            // Empty holdable items are unequipped by the Update.
            if (item.Unlocked == false && !(item is JUHoldableItem) && item.gameObject.activeSelf)
            {
                UnequipItem(System.Array.IndexOf(AllItems, item));
            }

            RefreshInBodyItemVisibility();
        }

        // Prefabs don't have the grip pose, so it needs the local position and rotation in the hand.
        public JUHoldableItem AddHoldableItem(JUHoldableItem itemPrefab, Vector3 localPosition, Quaternion localRotation)
        {
            Transform hand = GetComponent<Animator>().GetBoneTransform(itemPrefab.IsLeftHandItem ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Vector3 handScale = hand.lossyScale;
            Vector3 itemScale = itemPrefab.transform.localScale;

            JUHoldableItem newItem = Instantiate(itemPrefab, hand);
            newItem.name = itemPrefab.name;
            newItem.transform.localPosition = localPosition;
            newItem.transform.localRotation = localRotation;
            newItem.transform.localScale = new Vector3(itemScale.x / handScale.x, itemScale.y / handScale.y, itemScale.z / handScale.z);

            DisableItemPhysics(newItem.gameObject);
            SetupItems();
            newItem.gameObject.SetActive(HasStarted == false);

            return newItem;
        }

        private void PickUpToExternalInventory(JUItem pickedItem)
        {
            if (ExternalInventory.TryPickUp(pickedItem) == false)
            {
                NotifyPickUpBlockedByCapacity(pickedItem);
                return;
            }

            BlockPickUpUntilInteractRelease = true;
            IsPickingItem = true;

            int itemID = ExternalInventory.FindItemID(ExternalInventory.GetItemID(pickedItem));
            JUItem characterItem = itemID >= 0 ? AllItems[itemID] : null;

            OnPickUpItem.Invoke(characterItem != null ? characterItem : pickedItem);

            if (pickedItem.ItemQuantity <= 0)
            {
                Destroy(pickedItem.gameObject);
            }

            if (AutoEquipPickedUpItems && characterItem is JUHoldableItem)
            {
                EquipItem(itemID);
            }
        }

        private int FindItemID(string itemName)
        {
            return FindItemID(item => HasName(item, itemName));
        }

        // Dual items can have the same name in both hands, the right hand is the main one.
        internal int FindItemID(System.Predicate<JUItem> match)
        {
            int leftHandItemID = -1;

            for (int i = 0; i < AllItems.Length; i++)
            {
                if (AllItems[i] == null || match(AllItems[i]) == false) continue;

                if (AllItems[i] is JUHoldableItem holdableItem && holdableItem.IsLeftHandItem)
                {
                    leftHandItemID = i;
                    continue;
                }

                return i;
            }

            return leftHandItemID;
        }

        private static bool HasName(JUItem item, string itemName)
        {
            return item.ItemName == itemName || item.name == itemName;
        }
        #endregion

        protected void UpdateItemInUse()
        {
            HoldableItemInUseInLeftHand = GetCurrentHoldableItemInUsing(inventory: this, RightHand: false);
            HoldableItemInUseInRightHand = GetCurrentHoldableItemInUsing(inventory: this, RightHand: true);

            if (HoldableItemInUseInLeftHand is Weapon) WeaponInUseInLeftHand = (Weapon)HoldableItemInUseInLeftHand; else WeaponInUseInLeftHand = null;
            if (HoldableItemInUseInRightHand is Weapon) WeaponInUseInRightHand = (Weapon)HoldableItemInUseInRightHand; else WeaponInUseInRightHand = null;

            if (HoldableItemInUseInLeftHand is MeleeWeapon) MeleeWeaponInUseInLeftHand = (MeleeWeapon)HoldableItemInUseInLeftHand; else MeleeWeaponInUseInLeftHand = null;
            if (HoldableItemInUseInRightHand is MeleeWeapon) MeleeWeaponInUseInRightHand = (MeleeWeapon)HoldableItemInUseInRightHand; else MeleeWeaponInUseInRightHand = null;

        }

        private void OnDrawGizmos()
        {

            //PickUp
            if (!EnablePickup) return;
            Gizmos.DrawWireSphere(transform.TransformPoint(CheckerOffset), CheckerRadius);
        }


        [System.Serializable]
        public class SequentialSlot
        {
            public SequentialSlotsEnum SelectedSlot;
            public JUItem ItemInThisSlot;

            public SequentialSlot(SequentialSlotsEnum slot, JUItem itemToSlot)
            {
                SelectedSlot = slot;
                ItemInThisSlot = itemToSlot;
            }
        }
    }

}
