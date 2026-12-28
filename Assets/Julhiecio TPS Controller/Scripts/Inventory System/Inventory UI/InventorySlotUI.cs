using JUTPS.ArmorSystem;
using JUTPS.ItemSystem;
using JUTPS.WeaponSystem;
using JUTPSEditor.JUHeader;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JUTPS.InventorySystem.UI
{

    public class InventorySlotUI : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler, IDragHandler, IBeginDragHandler, IEndDragHandler, IDropHandler
    {
        [JUHeader("Settings")]
        [SerializeField] private JUInventory inventory;
        public int ItemIDToDraw = -2;

        [JUHeader("Sequential Item Switch")]
        public bool DrawSequentialItem = false;
        public JUInventory.SequentialSlotsEnum SequentialToDraw = JUInventory.SequentialSlotsEnum.first;
        public bool SetSequentialOnDrop = false;

        [JUHeader("Visual and FX Settings")]
        public Image SlotItemImage;
        public Image SlotHealthBar;

        public Sprite ItemWithoutIconSprite;
        public Sprite EmptySlotSprite;

        public Text ItemQuantityText;
        public GameObject Outline;

        [JUHeader("Options Settings")]
        public bool EnableOptionsPanel = true;
        public bool AutoEquipOnDrop = false;

        public string[] AllowItemsWithTags = new[] { "General", "Weapon", "Melee Weapon", "Primary Weapon", "Secundary Weapon", "Tertiary Weapon", "Hand Gun", "Hat", "TShirt", "Pants", "Shoes", "Backpack" };
        public bool AllowAnyItem = false;

        public GameObject OptionsPanel;
        public Button EquipButton, UnequipButton, UseButton, DropButton;
        public Button RotateButton;
        [Tooltip("Grid items stretch the icon to fill all the cells they use.")]
        [UnityEngine.Serialization.FormerlySerializedAs("StretchIconToFootprint")]
        public bool UseStretchedIcon = true;

        [JUHeader("States")]
        public bool IsEmpty = true;
        public bool IsDragging = false;
        public ItemArePlacedIn PlacedIn;
        public enum ItemArePlacedIn { AllBody, RightHand, LeftHand }

        public JUItem[] RespectiveItemList;

        // Original layout of the prefab elements.
        private struct RectDefaults
        {
            public bool IsCached;
            public Vector2 AnchorMin;
            public Vector2 AnchorMax;
            public Vector2 Pivot;
            public Vector2 OffsetMin;
            public Vector2 OffsetMax;

            public void Capture(RectTransform rectTransform)
            {
                AnchorMin = rectTransform.anchorMin;
                AnchorMax = rectTransform.anchorMax;
                Pivot = rectTransform.pivot;
                OffsetMin = rectTransform.offsetMin;
                OffsetMax = rectTransform.offsetMax;
                IsCached = true;
            }
            public void Restore(RectTransform rectTransform)
            {
                if (!IsCached) return;

                rectTransform.anchorMin = AnchorMin;
                rectTransform.anchorMax = AnchorMax;
                rectTransform.pivot = Pivot;
                rectTransform.offsetMin = OffsetMin;
                rectTransform.offsetMax = OffsetMax;
            }
        }

        private Canvas canvas;
        private CanvasGroup slotGroup;
        private InventoryUIManager inventoryManager;
        private JUItem slotItem;

        private InventoryGridPlacement currentPlacement;
        private bool isShowingGridItem;
        private bool isDropHandled;
        private Vector2 dragOffset;

        private RectDefaults iconDefaults;
        private RectDefaults healthBarDefaults;
        private RectDefaults quantityTextDefaults;
        private RectDefaults outlineDefaults;
        private bool defaultRaycastTarget = true;
        private bool defaultPreserveAspect;

        public bool IsGridSlot { get; private set; }
        public int GridX { get; private set; }
        public int GridY { get; private set; }

        // A covered cell is used by an item from another slot.
        public bool IsCovered { get; private set; }

        public JUInventory Inventory
        {
            get
            {
                if (!inventory)
                    GetDependences();

                return inventory;
            }
        }

        public bool CanRotate
        {
            get
            {
                if (!IsGridSlot || inventoryManager == null || inventoryManager.Grid == null || ItemIDToDraw < 0) return false;

                JUItem item = CurrentSlotItem();
                if (item == null || !item.CanBeRotated || !item.Unlocked || item.ItemQuantity <= 0) return false;

                return inventoryManager.Grid.CanRotate(ItemIDToDraw, aroundMiddle: !IsDragging);
            }
        }

        private bool HasLargeIcon => isShowingGridItem && currentPlacement != null && (currentPlacement.Width > 1 || currentPlacement.Height > 1);

        private int RootSortingOrder => canvas != null && canvas.rootCanvas != null ? canvas.rootCanvas.sortingOrder : 0;

        private void Awake()
        {
            if (EquipButton != null) EquipButton.onClick.AddListener(Equip);

            if (UnequipButton != null) UnequipButton.onClick.AddListener(Unequip);

            if (UseButton != null) UseButton.onClick.AddListener(Use);

            if (DropButton != null) DropButton.onClick.AddListener(Drop);

            if (RotateButton != null) RotateButton.onClick.AddListener(() => RotateItem());

            EnsureInitialized();
        }
        private void Start()
        {
            EnsureInitialized();
            if (Inventory != null) RespectiveItemList = Inventory.AllItems;
            RefreshSlot();
            ApplyRestingSorting();
        }
        private void OnDisable()
        {
            SetOutline(false);
            CancelDrag();
        }
        private void OnEnable() => RefreshSlot();

        private void GetDependences()
        {
            if (!inventoryManager)
                inventoryManager = gameObject.GetComponentInParent<InventoryUIManager>(true);

            if (!inventory && inventoryManager)
                inventory = inventoryManager.TargetInventory;

            if (!canvas)
            {
                canvas = GetComponent<Canvas>();
                if (!canvas)
                {
                    canvas = gameObject.AddComponent<Canvas>();
                    if (!GetComponent<GraphicRaycaster>())
                    {
                        gameObject.AddComponent<GraphicRaycaster>();
                    }
                }
            }
        }

        private void EnsureInitialized()
        {
            GetDependences();

            if (!iconDefaults.IsCached && SlotItemImage != null)
            {
                iconDefaults.Capture(SlotItemImage.rectTransform);
                defaultRaycastTarget = SlotItemImage.raycastTarget;
                defaultPreserveAspect = SlotItemImage.preserveAspect;
            }
        }

        private void CancelDrag()
        {
            if (IsDragging)
            {
                IsDragging = false;
                dragOffset = Vector2.zero;
                if (SlotItemImage != null)
                {
                    SlotItemImage.raycastTarget = defaultRaycastTarget;
                    SlotItemImage.rectTransform.localScale = Vector3.one;
                }
                InventoryUIManager.HideAllPlacementPreviews();
            }

            if (inventoryManager != null)
            {
                if (inventoryManager.HoveredSlot == this) inventoryManager.HoveredSlot = null;
                if (inventoryManager.DraggingSlot == this) inventoryManager.DraggingSlot = null;
            }
        }

        #region GRID
        public void InitializeAsGridSlot(InventoryUIManager manager, JUInventory targetInventory, int x, int y)
        {
            inventoryManager = manager;
            inventory = targetInventory;
            IsGridSlot = true;
            GridX = x;
            GridY = y;
            PlacedIn = ItemArePlacedIn.AllBody;
            DrawSequentialItem = false;
            RespectiveItemList = targetInventory != null ? targetInventory.AllItems : null;
            ClearGridState();
        }

        public void ChangeInventory(JUInventory targetInventory)
        {
            inventory = targetInventory;
            RespectiveItemList = targetInventory != null ? targetInventory.AllItems : null;

            // The ID belongs to the item list of the previous inventory.
            ItemIDToDraw = -1;
        }

        public void ClearGridState()
        {
            ItemIDToDraw = -1;
            IsCovered = false;
        }
        public void SetGridItem(int itemID)
        {
            ItemIDToDraw = itemID;
            IsCovered = false;
        }
        public void SetCovered(bool covered)
        {
            IsCovered = covered;
            if (covered)
            {
                ItemIDToDraw = -1;
            }
        }

        public Vector2Int GetFootprint()
        {
            if (IsGridSlot && inventoryManager != null && inventoryManager.Grid != null)
            {
                InventoryGridPlacement placement = inventoryManager.Grid.GetPlacement(ItemIDToDraw);
                if (placement != null) return new Vector2Int(placement.Width, placement.Height);
            }

            JUItem item = CurrentSlotItem();
            return item != null ? item.GetSlotSize(false) : Vector2Int.one;
        }

        public bool RotateItem()
        {
            if (inventoryManager == null || ItemIDToDraw < 0 || CurrentSlotItem() == null) return false;

            int itemID = ItemIDToDraw;
            if (!CanRotate || !inventoryManager.RotateGridItem(itemID, aroundMiddle: !IsDragging))
            {
                inventoryManager.PlaySound(inventoryManager.MoveFailClip);
                return false;
            }

            inventoryManager.PlaySound(inventoryManager.RotateClip);

            bool isShowingOptions = OptionsPanel != null && OptionsPanel.activeSelf;
            inventoryManager.RefreshAllSlots();

            InventoryGridPlacement placement = inventoryManager.Grid.GetPlacement(itemID);
            InventorySlotUI originSlot = placement != null ? inventoryManager.GetSlotAt(placement.X, placement.Y) : null;
            if (originSlot != null && originSlot != this)
            {
                if (inventoryManager.HoveredSlot == this) inventoryManager.HoveredSlot = originSlot;

                if (isShowingOptions)
                {
                    HideOptions();
                    originSlot.ShowOptions();
                }
            }
            else if (isShowingOptions)
            {
                ShowOptions();
            }

            if (IsDragging)
            {
                InventoryUIManager.UpdateAllPlacementPreviews(this);
            }
            return true;
        }
        #endregion

        #region ITEM
        public JUItem CurrentSlotItem()
        {
            JUInventory targetInventory = Inventory;
            if (targetInventory == null || targetInventory.AllItems == null) return null;

            if (DrawSequentialItem == false)
            {
                if (ItemIDToDraw > -1 && ItemIDToDraw < targetInventory.AllItems.Length)
                {
                    return targetInventory.AllItems[ItemIDToDraw];
                }
                return null;
            }

            JUItem item = targetInventory.GetSequentialSlotItem(SequentialToDraw);
            ItemIDToDraw = JUInventory.GetGlobalItemSwitchID(item, targetInventory);
            return item;
        }

        public void ShowOptions()
        {
            RefreshSlot();
            if (OptionsPanel == null) return;

            if (ItemIDToDraw < 0 || EnableOptionsPanel == false || slotItem == null || slotItem.Unlocked == false || slotItem.ItemQuantity <= 0)
            {
                OptionsPanel.SetActive(false);
                return;
            }

            OptionsPanel.SetActive(true);

            bool isEquippable = IsEquippable(slotItem);
            bool isEquipped = slotItem.gameObject.activeInHierarchy;

            SetButtonActive(UseButton, !isEquippable && slotItem.CanUseItem);
            SetButtonActive(EquipButton, isEquippable && !isEquipped);
            SetButtonActive(UnequipButton, isEquippable && isEquipped);
            SetButtonActive(RotateButton, CanRotate);
        }
        public void HideOptions()
        {
            if (OptionsPanel != null)
            {
                OptionsPanel.SetActive(false);
            }
        }
        public static bool IsEquippable(JUItem item)
        {
            return item is JUHoldableItem || item is Armor;
        }
        private static void SetButtonActive(Button button, bool active)
        {
            if (button != null)
            {
                button.gameObject.SetActive(active);
            }
        }
        private void SetOutline(bool active)
        {
            if (Outline != null)
            {
                Outline.SetActive(active);
            }
        }

        public void Equip()
        {
            HideOptions();

            if (IsGridSlot && TryMoveToEquipmentSlot()) return;

            Inventory.EquipItem(ItemIDToDraw);
        }

        private InventorySlotUI FindEquipmentSlotFor(JUItem item)
        {
            if (inventoryManager == null || item == null) return null;

            InventorySlotUI firstMatch = null;

            foreach (InventorySlotUI slot in inventoryManager.EquipmentSlots)
            {
                if (slot == null || slot == this || slot.IsGridSlot || slot.Inventory != Inventory) continue;
                if (slot.AllowItemsWithTags == null || System.Array.IndexOf(slot.AllowItemsWithTags, item.ItemFilterTag) < 0) continue;

                if (slot.CurrentSlotItem() == null) return slot;

                if (firstMatch == null)
                {
                    firstMatch = slot;
                }
            }
            return firstMatch;
        }

        private bool TryMoveToEquipmentSlot()
        {
            JUItem item = CurrentSlotItem();
            if (item == null || !item.Unlocked || item.ItemQuantity <= 0) return false;

            InventorySlotUI targetSlot = FindEquipmentSlotFor(item);
            if (targetSlot == null) return false;

            int itemID = ItemIDToDraw;

            JUItem previousItem = targetSlot.CurrentSlotItem();
            int previousID = previousItem != null ? targetSlot.ItemIDToDraw : -1;

            if (targetSlot.SetSequentialOnDrop)
            {
                targetSlot.Inventory.SetSequentialSlotItem(targetSlot.SequentialToDraw, item);
            }

            inventoryManager.TakeItemFromGrid(itemID, out int originX, out int originY);
            targetSlot.ItemIDToDraw = itemID;

            if (previousID >= 0 && previousID != itemID)
            {
                Inventory.UnequipItem(previousID);
                inventoryManager.TryPlacePreferred(previousID, originX, originY);
            }

            inventoryManager.RefreshAllSlots();
            Inventory.EquipItem(itemID);
            targetSlot.RefreshSlot();
            return true;
        }
        public void Unequip()
        {
            HideOptions();
            Inventory.UnequipItem(ItemIDToDraw);
            RefreshSlot();
        }
        public void Use()
        {
            HideOptions();
            if (slotItem == null) return;

            slotItem.UseItem();

            if (inventoryManager != null)
            {
                inventoryManager.RefreshAllSlots();
            }
        }
        public void Drop()
        {
            HideOptions();

            int droppedID = ItemIDToDraw;
            if (droppedID < 0) return;

            Inventory.DropItem(droppedID);

            if (!IsGridSlot)
            {
                ItemIDToDraw = -1;
            }

            RefreshSlot();
            if (inventoryManager != null)
            {
                inventoryManager.RefreshAllSlots();
            }
        }
        #endregion

        #region DRAW
        public void RefreshSlot()
        {
            EnsureInitialized();
            if (SlotItemImage == null) return;

            //Get empty slot sprite
            if (EmptySlotSprite == null) EmptySlotSprite = SlotItemImage.sprite;

            //get current item
            slotItem = CurrentSlotItem();
            if (slotItem != null && IsItemAllowedOnThisSlot(slotItem) == false)
            {
                ClearSlot(this);
                slotItem = null;
            }

            IsEmpty = true;
            isShowingGridItem = false;
            currentPlacement = null;
            SlotItemImage.sprite = EmptySlotSprite;
            if (ItemQuantityText != null)
            {
                ItemQuantityText.gameObject.SetActive(false);
            }
            if (SlotHealthBar != null)
            {
                SlotHealthBar.gameObject.SetActive(false);
            }

            bool hasItem = slotItem != null && ItemIDToDraw >= 0 && slotItem.Unlocked && slotItem.ItemQuantity > 0;

            // Only the origin cell draws the item.
            if (hasItem && IsGridSlot)
            {
                currentPlacement = inventoryManager != null && inventoryManager.Grid != null ? inventoryManager.Grid.GetPlacement(ItemIDToDraw) : null;
                if (currentPlacement == null || currentPlacement.X != GridX || currentPlacement.Y != GridY)
                {
                    currentPlacement = null;
                    hasItem = false;
                }
            }

            if (hasItem)
            {
                IsEmpty = false;
                isShowingGridItem = IsGridSlot;

                if (SlotHealthBar != null)
                {
                    SlotHealthBar.gameObject.SetActive(true);
                    DoHealthBarFillAmout(slotItem, SlotHealthBar, true);
                }

                if (ItemQuantityText != null)
                {
                    ItemQuantityText.gameObject.SetActive(true);
                    ItemQuantityText.text = slotItem.ItemQuantity.ToString() + "/" + slotItem.MaxItemQuantity;
                }

                if (slotItem.ItemIcon != null)
                {
                    SlotItemImage.sprite = slotItem.ItemIcon;
                }
                else if (ItemWithoutIconSprite != null)
                {
                    SlotItemImage.sprite = ItemWithoutIconSprite;
                }
            }

            SlotItemImage.enabled = !IsCovered;
            SetBlocksRaycasts(!IsCovered);

            ApplyIconLayout();
            ApplyRestingSorting();
        }

        private void SetBlocksRaycasts(bool blocks)
        {
            if (slotGroup == null)
            {
                slotGroup = GetComponent<CanvasGroup>();
                if (slotGroup == null)
                {
                    if (blocks) return;
                    slotGroup = gameObject.AddComponent<CanvasGroup>();
                }
            }
            slotGroup.blocksRaycasts = blocks;
        }

        private void ApplyIconLayout()
        {
            if (SlotItemImage == null) return;
            EnsureInitialized();

            RectTransform iconRect = SlotItemImage.rectTransform;

            if (isShowingGridItem && currentPlacement != null && inventoryManager != null)
            {
                Vector2 footprintSize = inventoryManager.GetFootprintSize(currentPlacement.Width, currentPlacement.Height);

                iconRect.anchorMin = new Vector2(0f, 1f);
                iconRect.anchorMax = new Vector2(0f, 1f);
                iconRect.pivot = new Vector2(0.5f, 0.5f);

                iconRect.sizeDelta = currentPlacement.Rotated ? new Vector2(footprintSize.y, footprintSize.x) : footprintSize;
                iconRect.localRotation = Quaternion.Euler(0f, 0f, inventoryManager.GetIconAngle(currentPlacement));

                iconRect.anchoredPosition = new Vector2(footprintSize.x * 0.5f, -footprintSize.y * 0.5f);
            }
            else if (iconDefaults.IsCached)
            {
                iconDefaults.Restore(iconRect);
                iconRect.localRotation = Quaternion.identity;
            }

            if (IsDragging)
            {
                iconRect.anchoredPosition += dragOffset;
            }

            SlotItemImage.preserveAspect = (isShowingGridItem && UseStretchedIcon) ? false : defaultPreserveAspect;

            if (IsDragging)
            {
                SlotItemImage.raycastTarget = false;
            }
            else
            {
                SlotItemImage.raycastTarget = isShowingGridItem ? true : defaultRaycastTarget;
            }

            ApplyFootprintToExtras();
        }

        public void ApplyIconAngle(float angle)
        {
            if (!isShowingGridItem || SlotItemImage == null) return;

            SlotItemImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void ApplyFootprintToExtras()
        {
            bool fitToFootprint = isShowingGridItem && currentPlacement != null && inventoryManager != null
                       && (currentPlacement.Width > 1 || currentPlacement.Height > 1);
            Vector2 footprintSize = fitToFootprint ? inventoryManager.GetFootprintSize(currentPlacement.Width, currentPlacement.Height) : Vector2.zero;

            FitToFootprint(rectTransform: SlotHealthBar != null ? SlotHealthBar.rectTransform : null, defaults: ref healthBarDefaults,
                fitToFootprint: fitToFootprint, footprintSize: footprintSize, forceStretchX: true, forceStretchY: false);

            FitToFootprint(rectTransform: ItemQuantityText != null ? ItemQuantityText.rectTransform : null, defaults: ref quantityTextDefaults,
                fitToFootprint: fitToFootprint, footprintSize: footprintSize, forceStretchX: false, forceStretchY: false);

            FitToFootprint(rectTransform: Outline != null ? Outline.transform as RectTransform : null, defaults: ref outlineDefaults,
                fitToFootprint: fitToFootprint, footprintSize: footprintSize, forceStretchX: true, forceStretchY: true);
        }

        private void FitToFootprint(RectTransform rectTransform, ref RectDefaults defaults, bool fitToFootprint, Vector2 footprintSize, bool forceStretchX, bool forceStretchY)
        {
            if (rectTransform == null) return;

            if (!defaults.IsCached)
            {
                defaults.Capture(rectTransform);
            }

            if (!fitToFootprint)
            {
                defaults.Restore(rectTransform);
                return;
            }

            float cellWidth = inventoryManager.CellSize.x;
            float cellHeight = inventoryManager.CellSize.y;

            float left = defaults.AnchorMin.x * cellWidth + defaults.OffsetMin.x;
            float right = defaults.AnchorMax.x * cellWidth + defaults.OffsetMax.x;
            float bottom = defaults.AnchorMin.y * cellHeight + defaults.OffsetMin.y;
            float top = defaults.AnchorMax.y * cellHeight + defaults.OffsetMax.y;

            bool stretchX = forceStretchX || !Mathf.Approximately(defaults.AnchorMin.x, defaults.AnchorMax.x);
            bool stretchY = forceStretchY || !Mathf.Approximately(defaults.AnchorMin.y, defaults.AnchorMax.y);

            float footprintBottom = cellHeight - footprintSize.y;

            float newLeft;
            float newRight;
            float newBottom;
            float newTop;

            if (stretchX)
            {
                newLeft = left;
                newRight = footprintSize.x - (cellWidth - right);
            }
            else if ((left + right) * 0.5f <= cellWidth * 0.5f)
            {
                newLeft = left;
                newRight = right;
            }
            else
            {
                newRight = footprintSize.x - (cellWidth - right);
                newLeft = newRight - (right - left);
            }

            if (stretchY)
            {
                newTop = top;
                newBottom = footprintBottom + bottom;
            }
            else if ((bottom + top) * 0.5f <= cellHeight * 0.5f)
            {
                newBottom = footprintBottom + bottom;
                newTop = newBottom + (top - bottom);
            }
            else
            {
                newBottom = bottom;
                newTop = top;
            }

            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.zero;
            rectTransform.pivot = Vector2.zero;
            rectTransform.anchoredPosition = new Vector2(newLeft, newBottom);
            rectTransform.sizeDelta = new Vector2(newRight - newLeft, newTop - newBottom);
        }

        public void DoHealthBarFillAmout(JUItem item, Image healthBarImage, bool ChangeColor = true, Color FullHPColor = default(Color), Color NoHPColor = default(Color))
        {
            if (item == null) return;

            float health = 0;
            float maxHealth = 1;

            // >>> Get fill amount value
            health = item.ItemQuantity;
            maxHealth = item.MaxItemQuantity;

            if (item is Armor)
            {
                health = (item as Armor).Health;
                maxHealth = (item as Armor).MaxHealth;
            }

            if (item is MeleeWeapon)
            {
                health = (item as MeleeWeapon).MeleeWeaponHealth;
                maxHealth = 100;
            }

            if (item is Weapon)
            {
                health = (item as Weapon).BulletsAmounts;
                maxHealth = (item as Weapon).BulletsPerMagazine;
            }

            float normalizedHealth = maxHealth > 0 ? Mathf.Clamp01(health / maxHealth) : 0f;

            //Set health bar value
            healthBarImage.fillAmount = normalizedHealth;

            // >>> Change Color
            if (!ChangeColor) return;

            //Set colors
            if (FullHPColor == Color.clear) FullHPColor = Color.green;
            if (NoHPColor == Color.clear) NoHPColor = Color.red;

            //Set health bar color
            healthBarImage.color = Color.Lerp(NoHPColor, FullHPColor, normalizedHealth);
        }
        #endregion

        #region POINTER AND DRAG
        public void OnPointerDown(PointerEventData eventData)
        {
            EnableOverriding();
            SetOutline(false);
            HideOptions();

            if (inventoryManager != null && !IsEmpty)
            {
                inventoryManager.PlaySound(inventoryManager.SlotInteractionClip);
            }
        }
        public void OnPointerUp(PointerEventData eventData)
        {
            SetOutline(true);
            ShowOptions();
        }
        public void OnPointerEnter(PointerEventData eventData)
        {
            SetOutline(false);
            if (inventoryManager != null)
            {
                inventoryManager.HoveredSlot = this;
            }
        }
        public void OnPointerExit(PointerEventData eventData)
        {
            if (IsDragging) return;

            SetOutline(false);
            ApplyRestingSorting();
            HideOptions();
            if (inventoryManager != null && inventoryManager.HoveredSlot == this)
            {
                inventoryManager.HoveredSlot = null;
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            EnsureInitialized();

            if (slotItem == null || ItemIDToDraw < 0 || slotItem.Unlocked == false || slotItem.ItemQuantity <= 0) return;

            dragOffset = Vector2.zero;
            isDropHandled = false;
            IsDragging = true;

            SlotItemImage.rectTransform.localScale = new Vector3(1.2f, 1.2f, 1.2f);
            SlotItemImage.CrossFadeAlpha(0.7f, 0.3f, true);
            SetOutline(true);
            EnableOverriding();

            ApplyIconLayout();

            if (inventoryManager != null)
            {
                inventoryManager.DraggingSlot = this;
            }
        }
        public void OnDrag(PointerEventData eventData)
        {
            if (!IsDragging) return;

            EnableOverriding();
            dragOffset += eventData.delta / GetCanvasScale();
            ApplyIconLayout();

            InventoryUIManager.UpdateAllPlacementPreviews(this);
        }
        public void OnEndDrag(PointerEventData eventData)
        {
            if (IsDragging && !isDropHandled && inventoryManager != null && slotItem != null)
            {
                Vector2Int footprint = GetFootprint();
                InventorySlotUI nearestSlot = inventoryManager.GetGridSlotNearIcon(SlotItemImage.rectTransform, footprint.x, footprint.y);
                if (nearestSlot != null && nearestSlot != this)
                {
                    PlayDropSound(DropInSameInventory(this, nearestSlot));
                }
            }
            isDropHandled = false;

            IsDragging = false;
            dragOffset = Vector2.zero;

            SlotItemImage.rectTransform.localScale = Vector3.one;
            SlotItemImage.CrossFadeAlpha(1, 0.2f, true);
            ApplyIconLayout();

            SetOutline(false);
            ApplyRestingSorting();
            HideOptions();

            InventoryUIManager.HideAllPlacementPreviews();
            if (inventoryManager != null && inventoryManager.DraggingSlot == this)
            {
                inventoryManager.DraggingSlot = null;
            }
        }

        private float GetCanvasScale()
        {
            if (canvas != null && canvas.rootCanvas != null) return Mathf.Max(0.0001f, canvas.rootCanvas.scaleFactor);
            return 1f;
        }
        #endregion

        #region DROP
        public void OnDrop(PointerEventData eventData)
        {
            HideOptions();
            if (eventData.pointerDrag == null) return;

            InventorySlotUI sourceSlot = eventData.pointerDrag.GetComponentInParent<InventorySlotUI>();
            if (sourceSlot == null) return;
            sourceSlot.isDropHandled = true;

            if (sourceSlot.ItemIDToDraw <= -1 || sourceSlot.slotItem == null) return;
            if (sourceSlot.slotItem.Unlocked == false) return;

            // The target is the cell closest to the top left corner of the icon.
            InventorySlotUI targetSlot = this;
            if (IsGridSlot && inventoryManager != null)
            {
                Vector2Int footprint = sourceSlot.GetFootprint();
                InventorySlotUI nearestSlot = inventoryManager.GetGridSlotNearIcon(sourceSlot.SlotItemImage.rectTransform, footprint.x, footprint.y);
                if (nearestSlot != null)
                {
                    targetSlot = nearestSlot;
                }
            }

            if (sourceSlot == targetSlot) return;

            if (sourceSlot.Inventory != targetSlot.Inventory)
            {
                targetSlot.PlayDropSound(DropFromOtherInventory(sourceSlot, targetSlot));
            }
            else
            {
                targetSlot.PlayDropSound(DropInSameInventory(sourceSlot, targetSlot));
            }
        }

        private void PlayDropSound(bool isMoved)
        {
            if (inventoryManager == null) return;

            inventoryManager.PlaySound(isMoved ? inventoryManager.SlotInteractionClip : inventoryManager.MoveFailClip);
        }

        private static bool DropInSameInventory(InventorySlotUI sourceSlot, InventorySlotUI targetSlot)
        {
            JUItem item = sourceSlot.CurrentSlotItem();
            if (item == null || !targetSlot.IsItemAllowedOnThisSlot(item)) return false;

            int itemID = sourceSlot.ItemIDToDraw;

            if (targetSlot.IsGridSlot)
            {
                bool isMoved;
                if (sourceSlot.IsGridSlot)
                {
                    isMoved = targetSlot.inventoryManager.TryMoveGridItem(itemID, targetSlot.GridX, targetSlot.GridY);
                }
                else
                {
                    if (!targetSlot.inventoryManager.CanPlaceItemAt(itemID, targetSlot.GridX, targetSlot.GridY)) return false;

                    sourceSlot.ReleaseEquipmentSlot();
                    targetSlot.inventoryManager.TryPlacePreferred(itemID, targetSlot.GridX, targetSlot.GridY);
                    isMoved = true;
                }

                targetSlot.inventoryManager.RefreshAllSlots();
                return isMoved;
            }

            JUItem previousItem = targetSlot.CurrentSlotItem();
            int previousID = previousItem != null ? targetSlot.ItemIDToDraw : -1;

            if (targetSlot.SetSequentialOnDrop)
            {
                targetSlot.Inventory.SetSequentialSlotItem(targetSlot.SequentialToDraw, item);
            }

            if (sourceSlot.IsGridSlot)
            {
                targetSlot.inventoryManager.TakeItemFromGrid(itemID, out int originX, out int originY);

                targetSlot.ItemIDToDraw = itemID;

                if (previousID >= 0 && previousID != itemID)
                {
                    if (targetSlot.AutoEquipOnDrop)
                    {
                        targetSlot.Inventory.UnequipItem(previousID);
                    }
                    targetSlot.inventoryManager.TryPlacePreferred(previousID, originX, originY);
                }
            }
            else
            {
                TransferSlotData(sourceSlot, targetSlot);
            }

            targetSlot.inventoryManager.RefreshAllSlots();

            if (targetSlot.AutoEquipOnDrop)
            {
                targetSlot.Equip();
            }
            return true;
        }

        private static bool DropFromOtherInventory(InventorySlotUI sourceSlot, InventorySlotUI targetSlot)
        {
            JUInventory lootInventory = sourceSlot.Inventory;
            if (lootInventory == null || lootInventory.IsALoot == false) return false;

            string itemName = sourceSlot.slotItem.name;

            int newID = targetSlot.FindItemID(itemName);
            if (newID < 0) return false;

            // Equipment slots don't use grid space.
            if (targetSlot.IsGridSlot && !targetSlot.Inventory.HasSpaceForItem(targetSlot.Inventory.AllItems[newID])) return false;

            targetSlot.PickAndUnlockLootItem(itemName, lootInventory);

            JUItem newItem = targetSlot.Inventory.AllItems[newID];

            if (targetSlot.IsGridSlot)
            {
                targetSlot.inventoryManager.TryPlacePreferred(newID, targetSlot.GridX, targetSlot.GridY);
            }
            else if (targetSlot.IsItemAllowedOnThisSlot(newItem))
            {
                if (targetSlot.SetSequentialOnDrop)
                {
                    targetSlot.Inventory.SetSequentialSlotItem(targetSlot.SequentialToDraw, newItem);
                }
                targetSlot.ItemIDToDraw = newID;
            }

            targetSlot.inventoryManager.RefreshAllSlots();
            if (sourceSlot.inventoryManager != null)
            {
                sourceSlot.inventoryManager.RefreshAllSlots();
            }

            if (!targetSlot.IsGridSlot && targetSlot.AutoEquipOnDrop && !targetSlot.EnableOptionsPanel)
            {
                targetSlot.Equip();
            }
            return true;
        }

        private void ReleaseEquipmentSlot()
        {
            if (AutoEquipOnDrop)
            {
                Unequip();
            }
            if (DrawSequentialItem)
            {
                Inventory.SetSequentialSlotItem(SequentialToDraw, null);
            }
            ClearSlot(this);
        }

        public void SetItemOnSlot(JUItem item)
        {
            GetDependences();

            if (!IsItemAllowedOnThisSlot(item))
                return;

            if (SetSequentialOnDrop)
                Inventory.SetSequentialSlotItem(SequentialToDraw, item);

            int itemID = JUInventory.GetGlobalItemSwitchID(item, Inventory);

            if (IsGridSlot)
            {
                inventoryManager.TryPlacePreferred(itemID, GridX, GridY);
            }
            else
            {
                ItemIDToDraw = itemID;
                slotItem = item;
            }

            inventoryManager.RefreshAllSlots();
            if (AutoEquipOnDrop && !EnableOptionsPanel)
                Equip();
        }

        private void PickAndUnlockLootItem(string itemName, JUInventory lootInventory)
        {
            if (itemName == "") return;
            if (this.Inventory == lootInventory) return;
            if (lootInventory.IsALoot == false) return;

            //Get items
            JUItem itemOnThisInventory = null;
            JUItem itemOnLoot = null;

            foreach (JUItem item in Inventory.AllItems) { if (item.name == itemName) { itemOnThisInventory = item; } }
            foreach (JUItem item in lootInventory.AllItems) { if (item.name == itemName) { itemOnLoot = item; } }

            if (itemOnThisInventory == null)
            {
                return;
            }

            Inventory.GetLootItem(itemOnThisInventory, itemOnLoot);
        }

        private int FindItemID(string itemName)
        {
            JUItem[] items = Inventory.AllItems;
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] != null && items[i].name == itemName) return i;
            }
            return -1;
        }
        #endregion

        #region SORTING
        private void ApplyRestingSorting()
        {
            if (canvas == null) return;

            if (IsDragging)
            {
                EnableOverriding();
                return;
            }

            if (HasLargeIcon)
            {
                canvas.overrideSorting = true;
                canvas.sortingOrder = RootSortingOrder + InventoryUIManager.LargeIconSortingOffset;
            }
            else
            {
                canvas.overrideSorting = false;
                canvas.sortingOrder = 0;
            }
        }
        private void EnableOverriding()
        {
            if (canvas == null) return;

            canvas.overrideSorting = true;
            canvas.sortingOrder = RootSortingOrder + InventoryUIManager.DraggedSlotSortingOffset;
        }
        #endregion

        #region HELPERS
        public bool IsItemAllowedOnThisSlot(JUItem itemSlot)
        {
            if (itemSlot == null) return AllowAnyItem;
            if (AllowAnyItem) return true;

            foreach (string filterTag in AllowItemsWithTags)
            {
                if (itemSlot.ItemFilterTag == filterTag) return true;
            }
            return false;
        }

        public static void TransferSlotData(InventorySlotUI SlotA, InventorySlotUI SlotB, List<InventorySlotUI> slotList = null)
        {
            if (SlotA.RespectiveItemList != SlotB.RespectiveItemList || SlotA.PlacedIn != SlotB.PlacedIn)
            {
                SlotB.PlacedIn = SlotA.PlacedIn;
                SlotB.RespectiveItemList = SlotA.RespectiveItemList;
            }
            //Unequip Old Slot Item
            if (SlotA.AutoEquipOnDrop)
            {
                SlotA.Unequip();
            }

            //Update Image IDs
            int DropedSlotID = SlotA.ItemIDToDraw;
            SlotA.ItemIDToDraw = SlotB.ItemIDToDraw;
            SlotB.ItemIDToDraw = DropedSlotID;

            //Clear Old Slot
            if (SlotA.ItemIDToDraw == SlotB.ItemIDToDraw)
            {
                ClearSlot(SlotA);
            }

            //Update Sequential
            if (SlotA.DrawSequentialItem == true)
            {
                SlotA.Inventory.SetSequentialSlotItem(SlotA.SequentialToDraw, null);
            }

            //Refresh
            SlotB.RefreshSlot();
            SlotA.RefreshSlot();
        }
        public static void ClearSlot(InventorySlotUI slotToClear)
        {
            slotToClear.ItemIDToDraw = -1;
            slotToClear.IsEmpty = true;
        }
        #endregion
    }

}
