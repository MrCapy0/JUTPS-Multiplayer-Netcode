using JU.Editor;
using JUTPS.ArmorSystem;
using JUTPS.CameraSystems;
using JUTPS.ItemSystem;
using JUTPSEditor.JUHeader;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;


namespace JUTPS.InventorySystem.UI
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
#endif
    public partial class InventoryUIManager : MonoBehaviour, IInventoryCapacityProvider
    {
        // Sorting order added to the root canvas.
        public const int LargeIconSortingOffset = 1;
        public const int PlacementPreviewSortingOffset = 15;
        public const int DraggedSlotSortingOffset = 20;

        private bool _defaultMouseVisible;
        private bool _defaultMouseLock;

        private JUCharacterController _character;

        [JUHeader("Inventory Settings")]
        public GameObject InventoryScreen;
        [SerializeField] private JUInventory _targetInventory;
        public InventorySlotUI SlotPrefab;

        public bool ShowCursorWhenOpenInventory = true;
        public bool DisableMoveOnOpenInventory = false;

        [JUHeader("Slots Settings")]
        public bool FilterLeftHandItems = true;
        [Min(1), Tooltip("Changing it at runtime rebuilds the grid.")]
        public int GridColumns = 6;
        [Min(1), Tooltip("Changing it at runtime rebuilds the grid. The loot view calculates its own rows.")]
        public int GridRows = 8;
        public float IconRotationSpeed = 15f;
        public GridLayoutGroup InventoryScrollViewContent;
        public List<InventorySlotUI> Slots = new List<InventorySlotUI>();
        public List<InventorySlotUI> EquipmentSlots = new List<InventorySlotUI>();
        private RectTransform inventoryScrollViewRectTransform;

        [JUHeader("Inputs")]
        public InputAction RotateAction = new InputAction("Rotate", InputActionType.Button, "<Keyboard>/r");
        public InputAction EquipAction = new InputAction("Equip", InputActionType.Button, "<Keyboard>/e");

        [JUHeader("Sounds")]
        public AudioSource FeedbackAudioSource;
        public AudioClip SlotInteractionClip;
        public AudioClip MoveFailClip;
        public AudioClip RotateClip;

        [JUHeader("Placement Preview")]
        [UnityEngine.Serialization.FormerlySerializedAs("ShowPlacementPreview")]
        public bool EnablePlacementPreview = true;
        public Color ValidPlacementColor = new Color(0.25f, 0.85f, 0.35f, 0.55f);
        public Color SwapPlacementColor = new Color(1f, 0.8f, 0.2f, 0.55f);
        public Color InvalidPlacementColor = new Color(0.9f, 0.25f, 0.25f, 0.55f);

        [JUHeader("Loot View Settings")]
        public bool IsLootView = false;
        public Transform Player;
        public string PlayerTag = "Player";
        public LayerMask CharacterLayer;
        public float CheckLootRadius = 1f;

        // The loot also closes with the player inventory.
        public bool UseInputToOpenLoot = false;

        // Needs a JU Outline Effect on the loot.
        public bool EnableLootOutline = true;

        private JUInventory LootToGetItems;
        private FX.JUOutlineEffect lootOutline;
        private Transform foundPlayer;
        private JUInventory foundInventory;

        private static List<InventoryUIManager> activeManagers;

        private bool isGridDirty;
        private readonly HashSet<int> equippedBuffer = new HashSet<int>();
        private JUInventory registeredInventory;

        private readonly Dictionary<int, float> iconAngles = new Dictionary<int, float>();
        private readonly HashSet<int> upsideDownItemIDs = new HashSet<int>();

        private RectTransform previewLayer;
        private Canvas previewCanvas;
        private readonly List<Image> previewCells = new List<Image>();

        public bool IsOpened { get; private set; }
        public InventoryGrid Grid { get; private set; }
        public InventorySlotUI HoveredSlot { get; set; }
        public InventorySlotUI DraggingSlot { get; set; }

        public Vector2 CellSize => InventoryScrollViewContent != null ? InventoryScrollViewContent.cellSize : new Vector2(64f, 64f);
        public Vector2 CellSpacing => InventoryScrollViewContent != null ? InventoryScrollViewContent.spacing : Vector2.zero;

        private static List<InventoryUIManager> ActiveManagers
        {
            get
            {
                if (activeManagers == null)
                {
                    activeManagers = new List<InventoryUIManager>();
                }
                return activeManagers;
            }
        }

        public JUInventory TargetInventory
        {
            get => _targetInventory;
            set
            {
                _targetInventory = value;
                _character = null;

                if (_targetInventory)
                {
                    _character = _targetInventory.GetComponent<JUCharacterController>();
                }

                RegisterCapacityProvider();
            }
        }

        private void OnEnable()
        {
            RegisterActiveManager();
            RegisterCapacityProvider();
            EnableInputs();
        }
        private void OnDisable()
        {
            UnregisterActiveManager();
            HidePlacementPreview();
            UnregisterCapacityProvider();
            DisableInputs();
            RefreshLootOutline(null);
        }

        void Awake()
        {
            if (InventoryScrollViewContent != null) inventoryScrollViewRectTransform = InventoryScrollViewContent.GetComponent<RectTransform>();

            if (IsLootView) return;

            if (_targetInventory == null)
            {
                RefreshPlayerInventory();
            }
            else
            {
                SetupInventory(_targetInventory);
            }

            InvokeRepeating(nameof(RefreshInventory), 0.25f, 0.25f);

            // Can't do it during the OnPause because the editor shows the cursor on press Escape, this break the logic.
            InvokeRepeating(nameof(CheckCursorVisibility), 0.1f, 0.1f);
        }
        private void Update()
        {
            if (InventoryScreen == null || InventoryScrollViewContent == null) return;

            HandleRotateInput();
            HandleEquipInput();
            AnimateIconRotation();

            if (IsLootView == true)
            {
                UpdateLootView();
                return;
            }

            RefreshPlayerInventory();

            if (TargetInventory && TargetInventory.PlayerInputs && TargetInventory.PlayerInputs.IsOpenInventoryTriggered && !JUPauseGame.IsPaused)
            {
                if (!InventoryScreen.activeInHierarchy) { OpenInventory(); } else { ExitInventory(); }
            }
            else if (TargetInventory && !TargetInventory.PlayerInputs)
                Debug.LogError($"The player inventory {TargetInventory.name} doesn't have an input asset.");
        }

        private void LateUpdate()
        {
            ApplyGridLimit();
        }

        #region PLAYER
        private Transform FindPlayer()
        {
            GameObject playerObject = PlayerTag == "Player" ? JUGameManager.PlayerObject : GameObject.FindGameObjectWithTag(PlayerTag);
            return playerObject != null ? playerObject.transform : null;
        }

        // Only follows the player when no other inventory was assigned.
        private void RefreshPlayerInventory()
        {
            if (TargetInventory != foundInventory) return;

            Transform player = FindPlayer();
            if (player == null || (foundInventory != null && foundInventory.transform == player)) return;

            JUInventory playerInventory = player.GetComponent<JUInventory>();
            if (playerInventory == null) return;

            if (IsOpened) ExitInventory();

            foundInventory = playerInventory;

            // There was already a player before this one.
            if (Grid != null) ClearPreviousInventory();

            SetupInventory(playerInventory);
        }

        private void ClearPreviousInventory()
        {
            iconAngles.Clear();
            upsideDownItemIDs.Clear();

            foreach (InventorySlotUI slot in EquipmentSlots)
            {
                if (slot != null)
                {
                    slot.ChangeInventory(foundInventory);
                }
            }
        }

        private void SetupInventory(JUInventory inventory)
        {
            TargetInventory = inventory;
            BuildGrid(inventory: TargetInventory, columns: GridColumns, rows: GridRows, writeBackSize: true, previousPlacements: null);
        }

        // Only follows the player when no other Player was assigned.
        private void RefreshLootPlayer()
        {
            if (Player != foundPlayer) return;

            foundPlayer = FindPlayer();
            Player = foundPlayer;
        }
        #endregion

        #region INPUTS
        private void EnableInputs()
        {
            RotateAction.Enable();
            EquipAction.Enable();
        }

        private void DisableInputs()
        {
            RotateAction.Disable();
            EquipAction.Disable();
        }

        private void HandleRotateInput()
        {
            if (!InventoryScreen.activeInHierarchy || !RotateAction.WasPressedThisFrame()) return;

            InventorySlotUI slotToRotate = DraggingSlot != null ? DraggingSlot : HoveredSlot;
            if (slotToRotate != null)
            {
                slotToRotate.RotateItem();
            }
        }

        private void HandleEquipInput()
        {
            if (IsLootView || !InventoryScreen.activeInHierarchy || !EquipAction.WasPressedThisFrame()) return;
            if (DraggingSlot != null || HoveredSlot == null || !HoveredSlot.IsGridSlot) return;

            if (InventorySlotUI.IsEquippable(HoveredSlot.CurrentSlotItem()))
            {
                HoveredSlot.Equip();
            }
        }
        #endregion

        public void OpenInventory()
        {
            if (InventoryScreen == null) return;

            if (!JUEditor.IsGameFocused)
                return;

            InventoryScreen.SetActive(true);
            IsOpened = true;

            if (IsLootView) return;

            RefreshAllSlots();

            if (ShowCursorWhenOpenInventory)
            {
                JUCameraController.LockMouse(false, false);
            }

            JUPauseGame.AllowSetPaused = false;

            if (_character && DisableMoveOnOpenInventory)
            {
                _character.DisableLocomotion();
            }

        }
        public void ExitInventory()
        {
            if (InventoryScreen == null || !InventoryScreen.activeInHierarchy)
                return;

            if (!JUEditor.IsGameFocused)
                return;

            InventoryScreen.SetActive(false);
            IsOpened = false;
            HoveredSlot = null;
            DraggingSlot = null;
            HidePlacementPreview();

            if (IsLootView) return;
            JUCameraController.LockMouse(Lock: _defaultMouseLock, Hide: !_defaultMouseVisible);
            JUPauseGame.AllowSetPaused = true;

            if (_character && DisableMoveOnOpenInventory)
            {
                _character.enableMove();
            }


        }

        #region CAPACITY PROVIDER
        private void RegisterCapacityProvider()
        {
            JUInventory inventoryToRegister = (!IsLootView && isActiveAndEnabled) ? _targetInventory : null;
            if (registeredInventory == inventoryToRegister) return;

            UnregisterCapacityProvider();

            registeredInventory = inventoryToRegister;
            if (registeredInventory != null)
            {
                registeredInventory.CapacityProvider = this;
            }
        }

        private void UnregisterCapacityProvider()
        {
            if (registeredInventory != null && ReferenceEquals(registeredInventory.CapacityProvider, this))
            {
                registeredInventory.CapacityProvider = null;
            }
            registeredInventory = null;
        }

        public bool HasSpaceFor(JUItem item)
        {
            if (item == null) return false;

            if (Grid == null || TargetInventory == null || TargetInventory.AllItems == null) return true;

            JUItem[] items = TargetInventory.AllItems;
            int itemID = System.Array.IndexOf(items, item);
            if (itemID < 0) return true;

            if (Grid.Contains(itemID) || GetEquippedItemIDs().Contains(itemID)) return true;
            if (!WouldOccupyGrid(item)) return true;

            Vector2Int size = item.GetSlotSize(false);
            if (Grid.TryFindFirstFit(size.x, size.y, item.CanBeRotated, out _, out _, out _)) return true;

            return BuildRepackedGrid(itemID, items) != null;
        }

        private bool WouldOccupyGrid(JUItem item)
        {
            JUHoldableItem holdableItem = item as JUHoldableItem;
            if (FilterLeftHandItems && holdableItem != null && holdableItem.IsLeftHandItem) return false;

            return IsItemAllowedInGrid(item);
        }
        #endregion

        #region GRID CREATION
        // What doesn't fit is dropped.
        public void SetGridSize(int columns, int rows)
        {
            if (IsLootView) return;

            GridColumns = Mathf.Max(1, columns);
            GridRows = Mathf.Max(1, rows);
            RebuildGrid();
        }

        public void ExpandGrid(int extraColumns, int extraRows)
        {
            SetGridSize(GridColumns + extraColumns, GridRows + extraRows);
        }

        private void RebuildGrid()
        {
            if (IsLootView || TargetInventory == null) return;

            if (SlotPrefab == null || InventoryScrollViewContent == null)
            {
                Debug.LogError("Inventory UI Manager needs a Slot Prefab and an Inventory Scroll View Content to rebuild the grid.", this);
                if (Grid != null)
                {
                    GridColumns = Grid.Columns;
                    GridRows = Grid.Rows;
                }
                return;
            }

            List<InventoryGridPlacement> previousPlacements = new List<InventoryGridPlacement>();
            if (Grid != null)
            {
                foreach (InventoryGridPlacement placement in Grid.Placements)
                {
                    previousPlacements.Add(new InventoryGridPlacement { ItemID = placement.ItemID, X = placement.X, Y = placement.Y, Width = placement.Width, Height = placement.Height, Rotated = placement.Rotated });
                }
            }

            HidePlacementPreview();
            ClearAllSlots();
            BuildGrid(inventory: TargetInventory, columns: GridColumns, rows: GridRows, writeBackSize: true, previousPlacements: previousPlacements);
        }

        private void BuildGrid(JUInventory inventory, int columns, int rows, bool writeBackSize, List<InventoryGridPlacement> previousPlacements)
        {
            columns = Mathf.Max(1, columns);
            rows = Mathf.Max(1, rows);

            if (inventory.AllItems == null) inventory.SetupItems();

            if (Slots.Count > columns * rows) rows = Mathf.CeilToInt(Slots.Count / (float)columns);

            if (InventoryScrollViewContent != null)
            {
                InventoryScrollViewContent.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                InventoryScrollViewContent.constraintCount = columns;
            }

            int neededSlots = columns * rows;
            while (Slots.Count < neededSlots && SlotPrefab != null && InventoryScrollViewContent != null)
            {
                Slots.Add(InstantiateSlot());
            }

            if (Slots.Count < neededSlots)
            {
                rows = Slots.Count / columns;
                if (rows < 1)
                {
                    Debug.LogError("Inventory UI Manager doesn't have enough slots and there is no Slot Prefab or Grid Layout Group to create them.", this);
                    return;
                }
            }

            if (writeBackSize)
            {
                GridColumns = columns;
                GridRows = rows;
            }

            Grid = new InventoryGrid(columns, rows);

            int gridSlotCount = columns * rows;
            for (int i = 0; i < Slots.Count; i++)
            {
                if (i < gridSlotCount)
                {
                    Slots[i].InitializeAsGridSlot(this, inventory, i % columns, i / columns);
                }
                else
                {
                    Slots[i].gameObject.SetActive(false);
                }
            }

            RenameAllSlotWithIndex(Slots);
            ResizeContent(rows);

            if (previousPlacements != null && inventory.AllItems != null)
            {
                JUItem[] items = inventory.AllItems;
                HashSet<int> equippedItemIDs = GetEquippedItemIDs();
                foreach (InventoryGridPlacement placement in previousPlacements)
                {
                    if (placement.ItemID < 0 || placement.ItemID >= items.Length) continue;
                    if (!ShouldBeInGrid(placement.ItemID, items, equippedItemIDs)) continue;

                    Grid.Place(placement.ItemID, placement.X, placement.Y, placement.Width, placement.Height, placement.Rotated);
                }
            }

            isGridDirty = true;
            SyncGrid();
            FlushGridToSlots();
            RefreshEachSlot();
        }

        private InventorySlotUI InstantiateSlot()
        {
            InventorySlotUI slot = Instantiate(SlotPrefab, InventoryScrollViewContent.transform);
            slot.PlacedIn = InventorySlotUI.ItemArePlacedIn.AllBody;
            slot.ItemIDToDraw = -1;
            return slot;
        }

        private void ResizeContent(int rows)
        {
            if (inventoryScrollViewRectTransform == null || InventoryScrollViewContent == null) return;

            GridLayoutGroup gridLayout = InventoryScrollViewContent;
            float height = gridLayout.padding.top + gridLayout.padding.bottom + rows * gridLayout.cellSize.y + Mathf.Max(0, rows - 1) * gridLayout.spacing.y;
            inventoryScrollViewRectTransform.sizeDelta = new Vector2(inventoryScrollViewRectTransform.sizeDelta.x, height);
        }

        private static void RenameAllSlotWithIndex(List<InventorySlotUI> SlotsList)
        {
            int i = 0;
            foreach (InventorySlotUI slot in SlotsList)
            {
                slot.gameObject.name = "Slot " + i;
                i++;
            }
        }

        public Vector2 GetFootprintSize(int width, int height)
        {
            Vector2 cellSize = CellSize;
            Vector2 cellSpacing = CellSpacing;
            return new Vector2(width * cellSize.x + Mathf.Max(0, width - 1) * cellSpacing.x,
                               height * cellSize.y + Mathf.Max(0, height - 1) * cellSpacing.y);
        }
        #endregion

        #region LOOT
        private void UpdateLootView()
        {
            RefreshLootPlayer();

            JUCharacterController playerController = JUGameManager.PlayerController;
            bool canLoot = Player != null && playerController != null && playerController.IsDriving == false && playerController.IsGrounded == true && playerController.IsRagdolled == false;

            JUInventory nearbyLoot = canLoot ? FindNearbyLoot() : null;

            RefreshLootOutline(nearbyLoot);

            if (nearbyLoot == null)
            {
                if (LootToGetItems != null || InventoryScreen.activeInHierarchy)
                {
                    CloseLoot();
                }
                return;
            }

            if (UseInputToOpenLoot)
            {
                UpdateLootInputs(nearbyLoot);
                return;
            }

            if (nearbyLoot != LootToGetItems)
            {
                OpenLoot(nearbyLoot);
            }
        }

        private void UpdateLootInputs(JUInventory nearbyLoot)
        {
            InventoryUIManager playerInventoryUI = FindPlayerInventoryUI();
            bool isPlayerInventoryOpened = playerInventoryUI != null && playerInventoryUI.IsOpened;

            if (LootToGetItems != null)
            {
                bool hasClosedPlayerInventory = playerInventoryUI != null && !isPlayerInventoryOpened;
                if (nearbyLoot != LootToGetItems || hasClosedPlayerInventory)
                {
                    CloseLoot();
                }
                return;
            }

            if (isPlayerInventoryOpened)
            {
                OpenLoot(nearbyLoot);
                return;
            }

            JUInventory playerInventory = Player.GetComponent<JUInventory>();
            if (playerInventory == null || playerInventory.PlayerInputs == null || !playerInventory.PlayerInputs.IsInteractTriggered) return;

            OpenLoot(nearbyLoot);
            if (playerInventoryUI != null)
            {
                playerInventoryUI.OpenInventory();
            }
        }

        private InventoryUIManager FindPlayerInventoryUI()
        {
            foreach (InventoryUIManager manager in ActiveManagers)
            {
                if (!manager.IsLootView && manager.TargetInventory != null && manager.TargetInventory.transform == Player) return manager;
            }
            return null;
        }

        private void OpenLoot(JUInventory loot)
        {
            LootToGetItems = loot;
            TargetInventory = loot;

            OpenInventory();
            OpenLootGrid(loot);
        }

        private void RefreshLootOutline(JUInventory nearbyLoot)
        {
            FX.JUOutlineEffect nearbyLootOutline = EnableLootOutline && nearbyLoot != null ? nearbyLoot.GetComponent<FX.JUOutlineEffect>() : null;
            if (nearbyLootOutline == lootOutline) return;

            if (lootOutline != null)
            {
                lootOutline.DisableOutline();
            }
            if (nearbyLootOutline != null)
            {
                nearbyLootOutline.EnableOutline();
            }
            lootOutline = nearbyLootOutline;
        }

        private JUInventory FindNearbyLoot()
        {
            Collider[] colliders = Physics.OverlapBox(Player.position, new Vector3(CheckLootRadius, CheckLootRadius, CheckLootRadius), Quaternion.identity, CharacterLayer);
            JUInventory firstLootFound = null;

            foreach (Collider col in colliders)
            {
                if (col.transform.IsChildOf(Player)) continue;

                JUInventory lootInventory = col.GetComponentInParent<JUInventory>();
                if (lootInventory == null || lootInventory.IsALoot == false) continue;

                if (lootInventory == LootToGetItems) return lootInventory;

                if (firstLootFound == null)
                {
                    firstLootFound = lootInventory;
                }
            }

            return firstLootFound;
        }

        private void OpenLootGrid(JUInventory loot)
        {
            ClearAllSlots();

            if (loot.AllItems == null) loot.SetupItems();
            int rows = CalculateRowsNeeded(loot, GridColumns);
            BuildGrid(inventory: loot, columns: GridColumns, rows: rows, writeBackSize: false, previousPlacements: null);
            SetActiveSlotsOptions(false);

            CancelInvoke(nameof(RefreshInventory));
            InvokeRepeating(nameof(RefreshInventory), 0.25f, 0.25f);
        }

        private void CloseLoot()
        {
            CancelInvoke(nameof(RefreshInventory));
            ClearAllSlots();
            LootToGetItems = null;
            TargetInventory = null;
            ExitInventory();
        }

        private int CalculateRowsNeeded(JUInventory inventory, int columns)
        {
            columns = Mathf.Max(1, columns);
            JUItem[] items = inventory.AllItems;
            List<JUItem> itemsToShow = new List<JUItem>();
            int totalArea = 0;

            HashSet<int> equippedItemIDs = GetEquippedItemIDs();
            for (int i = 0; i < items.Length; i++)
            {
                if (!ShouldBeInGrid(i, items, equippedItemIDs)) continue;

                itemsToShow.Add(items[i]);
                totalArea += items[i].GetSlotArea();
            }

            const int maxRows = 64;
            int rows = Mathf.Max(1, Mathf.CeilToInt(totalArea / (float)columns));

            for (; rows < maxRows; rows++)
            {
                if (InventoryGrid.CanFitItems(items: itemsToShow, columns: columns, rows: rows)) return rows;
            }
            return rows;
        }
        #endregion

        #region GRID SYNC
        private bool ShouldBeInGrid(int itemID, JUItem[] items, HashSet<int> equippedItemIDs)
        {
            JUItem item = items[itemID];

            if (item == null || !item.Unlocked || item.ItemQuantity <= 0) return false;
            if (equippedItemIDs.Contains(itemID)) return false;

            JUHoldableItem holdableItem = item as JUHoldableItem;
            if (FilterLeftHandItems && holdableItem != null && holdableItem.IsLeftHandItem) return false;

            return IsItemAllowedInGrid(item);
        }

        private bool IsItemAllowedInGrid(JUItem item)
        {
            InventorySlotUI filterSlot = SlotPrefab != null ? SlotPrefab : (Slots.Count > 0 ? Slots[0] : null);
            return filterSlot == null || filterSlot.IsItemAllowedOnThisSlot(item);
        }

        private HashSet<int> GetEquippedItemIDs()
        {
            equippedBuffer.Clear();
            foreach (InventorySlotUI slot in EquipmentSlots)
            {
                if (slot == null) continue;

                JUItem item = slot.CurrentSlotItem();
                if (item != null && slot.ItemIDToDraw >= 0)
                {
                    equippedBuffer.Add(slot.ItemIDToDraw);
                }
            }
            return equippedBuffer;
        }

        private void ApplyGridLimit()
        {
            if (IsLootView || Grid == null || TargetInventory == null) return;

            if (SyncGrid() && (InventoryScreen == null || InventoryScreen.activeInHierarchy))
            {
                FlushGridToSlots();
                RefreshEachSlot();
            }
        }

        // When an item doesn't fit, the whole grid is packed again. What still doesn't fit is dropped.
        public bool SyncGrid()
        {
            if (Grid == null || TargetInventory == null || TargetInventory.HasStarted == false || TargetInventory.AllItems == null) return false;

            JUItem[] items = TargetInventory.AllItems;
            HashSet<int> equippedItemIDs = GetEquippedItemIDs();
            bool hasChanged = false;

            for (int i = Grid.Placements.Count - 1; i >= 0; i--)
            {
                int placedItemID = Grid.Placements[i].ItemID;
                if (placedItemID >= items.Length || !ShouldBeInGrid(placedItemID, items, equippedItemIDs))
                {
                    Grid.Remove(placedItemID);
                    hasChanged = true;
                }
            }

            List<int> pendingItemIDs = null;
            for (int itemID = 0; itemID < items.Length; itemID++)
            {
                if (Grid.Contains(itemID)) continue;
                if (!ShouldBeInGrid(itemID, items, equippedItemIDs)) continue;

                if (pendingItemIDs == null)
                {
                    pendingItemIDs = new List<int>();
                }
                pendingItemIDs.Add(itemID);
            }

            if (pendingItemIDs != null)
            {
                SortByAreaDescending(pendingItemIDs, items);

                foreach (int newItemID in pendingItemIDs)
                {
                    if (TryAutoPlace(newItemID, items[newItemID]) || TryRepackToFit(newItemID, items))
                    {
                        hasChanged = true;
                    }
                    else if (!IsLootView)
                    {
                        DropOverflowingItem(newItemID, items[newItemID]);
                        hasChanged = true;
                    }
                }
            }

            if (hasChanged)
            {
                isGridDirty = true;
            }
            return hasChanged;
        }

        private static void SortByAreaDescending(List<int> itemIDs, JUItem[] items)
        {
            itemIDs.Sort((firstID, secondID) =>
            {
                int firstArea = items[firstID].GetSlotArea();
                int secondArea = items[secondID].GetSlotArea();
                return firstArea != secondArea ? secondArea.CompareTo(firstArea) : firstID.CompareTo(secondID);
            });
        }

        private bool TryAutoPlace(int itemID, JUItem item)
        {
            Vector2Int size = item.GetSlotSize(false);

            if (!Grid.TryFindFirstFit(size.x, size.y, item.CanBeRotated, out int x, out int y, out bool rotated)) return false;

            int footprintWidth = rotated ? size.y : size.x;
            int footprintHeight = rotated ? size.x : size.y;
            return Grid.Place(itemID, x, y, footprintWidth, footprintHeight, rotated);
        }

        // Returns null when something doesn't fit.
        private InventoryGrid BuildRepackedGrid(int newItemID, JUItem[] items)
        {
            List<int> itemIDs = new List<int>();
            foreach (InventoryGridPlacement placement in Grid.Placements)
            {
                itemIDs.Add(placement.ItemID);
            }
            if (!itemIDs.Contains(newItemID))
            {
                itemIDs.Add(newItemID);
            }

            SortByAreaDescending(itemIDs, items);

            InventoryGrid repackedGrid = new InventoryGrid(Grid.Columns, Grid.Rows);
            foreach (int itemID in itemIDs)
            {
                JUItem item = items[itemID];
                InventoryGridPlacement oldPlacement = Grid.GetPlacement(itemID);
                bool wasRotated = oldPlacement != null && oldPlacement.Rotated;

                Vector2Int size = item.GetSlotSize(false);
                if (!repackedGrid.TryFindFirstFit(size.x, size.y, item.CanBeRotated, out int x, out int y, out bool rotated, wasRotated)) return null;

                bool visualRotation = size.x == size.y ? wasRotated : rotated;
                repackedGrid.Place(itemID: itemID, x: x, y: y, width: rotated ? size.y : size.x, height: rotated ? size.x : size.y, rotated: visualRotation);
            }
            return repackedGrid;
        }

        private bool TryRepackToFit(int newItemID, JUItem[] items)
        {
            InventoryGrid repackedGrid = BuildRepackedGrid(newItemID, items);
            if (repackedGrid == null) return false;

            Grid.Clear();
            foreach (InventoryGridPlacement placement in repackedGrid.Placements)
            {
                Grid.Place(placement.ItemID, placement.X, placement.Y, placement.Width, placement.Height, placement.Rotated);
            }
            return true;
        }

        private void DropOverflowingItem(int itemID, JUItem item)
        {
            JUInventory inventory = TargetInventory;
            if (inventory == null || item == null) return;

            if (item is JUHoldableItem || item is Armor)
            {
                inventory.UnequipItem(itemID);
            }

            int quantityToDrop = item.ItemQuantity;
            for (int i = 0; i < quantityToDrop; i++)
            {
                inventory.DropItem(itemID);
            }
        }

        private void FlushGridToSlots()
        {
            if (!isGridDirty || Grid == null) return;
            isGridDirty = false;

            int gridSlotCount = Mathf.Min(Slots.Count, Grid.CellCount);
            for (int i = 0; i < gridSlotCount; i++)
            {
                Slots[i].ClearGridState();
            }

            foreach (InventoryGridPlacement placement in Grid.Placements)
            {
                for (int y = placement.Y; y < placement.Y + placement.Height; y++)
                {
                    for (int x = placement.X; x < placement.X + placement.Width; x++)
                    {
                        InventorySlotUI slot = GetSlotAt(x, y);
                        if (slot == null) continue;

                        if (x == placement.X && y == placement.Y)
                        {
                            slot.SetGridItem(placement.ItemID);
                        }
                        else
                        {
                            slot.SetCovered(true);
                        }
                    }
                }
            }
        }

        public InventorySlotUI GetSlotAt(int x, int y)
        {
            if (Grid == null || x < 0 || y < 0 || x >= Grid.Columns || y >= Grid.Rows) return null;

            int slotIndex = y * Grid.Columns + x;
            return slotIndex < Slots.Count ? Slots[slotIndex] : null;
        }

        private void RefreshEachSlot()
        {
            foreach (InventorySlotUI slot in Slots)
            {
                if (slot != null)
                {
                    slot.RefreshSlot();
                }
            }
            foreach (InventorySlotUI slot in EquipmentSlots)
            {
                if (slot != null)
                {
                    slot.RefreshSlot();
                }
            }
        }

        public void RefreshAllSlots()
        {
            if (TargetInventory == null || Grid == null) return;

            SyncGrid();
            FlushGridToSlots();
            RefreshEachSlot();
        }

        public void RefreshInventory()
        {
            if (TargetInventory == null || Grid == null) return;

            if (!IsLootView)
            {
                GridColumns = Mathf.Max(1, GridColumns);
                GridRows = Mathf.Max(1, GridRows);

                if (GridColumns != Grid.Columns || GridRows != Grid.Rows)
                {
                    RebuildGrid();
                    return;
                }
            }

            SyncGrid();

            bool isVisible = InventoryScreen == null || InventoryScreen.activeInHierarchy;
            if (isGridDirty || isVisible)
            {
                FlushGridToSlots();
                RefreshEachSlot();
            }
        }
        #endregion

        #region ICON ROTATION
        private float GetTargetIconAngle(InventoryGridPlacement placement)
        {
            float angle = placement.Rotated ? -90f : 0f;
            if (upsideDownItemIDs.Contains(placement.ItemID))
            {
                angle -= 180f;
            }
            return angle;
        }

        public float GetIconAngle(InventoryGridPlacement placement)
        {
            if (!iconAngles.TryGetValue(placement.ItemID, out float angle))
            {
                angle = GetTargetIconAngle(placement);
                iconAngles[placement.ItemID] = angle;
            }
            return angle;
        }

        private void AnimateIconRotation()
        {
            if (Grid == null) return;

            bool isVisible = InventoryScreen.activeInHierarchy;
            foreach (InventoryGridPlacement placement in Grid.Placements)
            {
                float targetAngle = GetTargetIconAngle(placement);
                float currentAngle = GetIconAngle(placement);
                if (Mathf.Approximately(Mathf.DeltaAngle(currentAngle, targetAngle), 0f)) continue;

                float newAngle = isVisible ? Mathf.LerpAngle(currentAngle, targetAngle, IconRotationSpeed * Time.unscaledDeltaTime) : targetAngle;
                if (Mathf.Abs(Mathf.DeltaAngle(newAngle, targetAngle)) < 0.5f)
                {
                    newAngle = targetAngle;
                }
                iconAngles[placement.ItemID] = newAngle;

                InventorySlotUI originSlot = GetSlotAt(placement.X, placement.Y);
                if (originSlot != null)
                {
                    originSlot.ApplyIconAngle(newAngle);
                }
            }
        }
        #endregion

        #region SOUNDS
        public void PlaySound(AudioClip clip)
        {
            if (clip == null) return;

            if (FeedbackAudioSource == null)
            {
                FeedbackAudioSource = gameObject.AddComponent<AudioSource>();
                FeedbackAudioSource.playOnAwake = false;
                FeedbackAudioSource.spatialBlend = 0f;
            }
            FeedbackAudioSource.PlayOneShot(clip);
        }
        #endregion

        #region GRID OPERATIONS
        public bool TryMoveGridItem(int itemID, int targetX, int targetY)
        {
            if (Grid == null) return false;

            if (!Grid.TryMoveOrSwap(itemID, targetX, targetY, out _)) return false;

            isGridDirty = true;
            return true;
        }

        public bool RotateGridItem(int itemID, bool aroundMiddle = true)
        {
            if (Grid == null || !Grid.Rotate(itemID, aroundMiddle)) return false;

            if (Grid.GetPlacement(itemID).Rotated == false)
            {
                if (upsideDownItemIDs.Contains(itemID))
                {
                    upsideDownItemIDs.Remove(itemID);
                }
                else
                {
                    upsideDownItemIDs.Add(itemID);
                }
            }

            isGridDirty = true;
            return true;
        }

        public bool TryPlacePreferred(int itemID, int x, int y)
        {
            if (Grid == null || TargetInventory == null || TargetInventory.AllItems == null) return false;

            JUItem[] items = TargetInventory.AllItems;
            if (itemID < 0 || itemID >= items.Length || Grid.Contains(itemID)) return false;
            if (!ShouldBeInGrid(itemID, items, GetEquippedItemIDs())) return false;

            Vector2Int size = items[itemID].GetSlotSize(false);
            if (!Grid.Place(itemID, x, y, size.x, size.y, false)) return false;

            isGridDirty = true;
            return true;
        }

        public bool CanPlaceItemAt(int itemID, int x, int y)
        {
            if (Grid == null || TargetInventory == null || TargetInventory.AllItems == null) return false;
            if (itemID < 0 || itemID >= TargetInventory.AllItems.Length || TargetInventory.AllItems[itemID] == null) return false;

            Vector2Int size = TargetInventory.AllItems[itemID].GetSlotSize(false);
            return Grid.CanPlace(x, y, size.x, size.y);
        }

        public bool TakeItemFromGrid(int itemID, out int originX, out int originY)
        {
            originX = 0;
            originY = 0;

            InventoryGridPlacement placement = Grid != null ? Grid.GetPlacement(itemID) : null;
            if (placement == null) return false;

            originX = placement.X;
            originY = placement.Y;
            Grid.Remove(itemID);
            isGridDirty = true;
            return true;
        }

        // Null when the icon is too far from the grid.
        public InventorySlotUI GetGridSlotNearIcon(RectTransform icon, int footprintWidth, int footprintHeight)
        {
            if (Grid == null || Slots.Count == 0 || inventoryScrollViewRectTransform == null || icon == null) return null;

            Vector2 cellSize = CellSize;
            Vector2 cellSpacing = CellSpacing;
            Vector2 footprintSize = GetFootprintSize(footprintWidth, footprintHeight);

            Vector3 iconCenter = inventoryScrollViewRectTransform.InverseTransformPoint(icon.position);
            Vector2 wantedCellCenter = new Vector2(iconCenter.x - footprintSize.x * 0.5f + cellSize.x * 0.5f,
                                                   iconCenter.y + footprintSize.y * 0.5f - cellSize.y * 0.5f);

            int gridSlotCount = Mathf.Min(Slots.Count, Grid.CellCount);
            InventorySlotUI nearestSlot = null;
            float nearestDistance = float.MaxValue;

            for (int i = 0; i < gridSlotCount; i++)
            {
                RectTransform slotRect = Slots[i].transform as RectTransform;
                if (slotRect == null) continue;

                Vector3 slotCenter = inventoryScrollViewRectTransform.InverseTransformPoint(slotRect.TransformPoint(slotRect.rect.center));
                float distance = (new Vector2(slotCenter.x, slotCenter.y) - wantedCellCenter).sqrMagnitude;

                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearestSlot = Slots[i];
                }
            }

            float tolerance = Mathf.Max(cellSize.x + cellSpacing.x, cellSize.y + cellSpacing.y);
            return nearestDistance <= tolerance * tolerance ? nearestSlot : null;
        }
        #endregion

        #region PLACEMENT PREVIEW
        private void RegisterActiveManager()
        {
            if (!ActiveManagers.Contains(this))
            {
                ActiveManagers.Add(this);
            }
        }

        private void UnregisterActiveManager()
        {
            ActiveManagers.Remove(this);
        }

        public static void UpdateAllPlacementPreviews(InventorySlotUI sourceSlot)
        {
            for (int i = 0; i < ActiveManagers.Count; i++)
            {
                ActiveManagers[i].UpdatePlacementPreview(sourceSlot);
            }
        }
        public static void HideAllPlacementPreviews()
        {
            for (int i = 0; i < ActiveManagers.Count; i++)
            {
                ActiveManagers[i].HidePlacementPreview();
            }
        }

        public void UpdatePlacementPreview(InventorySlotUI sourceSlot)
        {
            if (!EnablePlacementPreview || sourceSlot == null || Grid == null || TargetInventory == null)
            {
                HidePlacementPreview();
                return;
            }
            if (InventoryScreen != null && !InventoryScreen.activeInHierarchy)
            {
                HidePlacementPreview();
                return;
            }

            JUItem item = sourceSlot.CurrentSlotItem();
            if (item == null)
            {
                HidePlacementPreview();
                return;
            }

            Vector2Int iconFootprint = sourceSlot.GetFootprint();
            InventorySlotUI targetSlot = GetGridSlotNearIcon(sourceSlot.SlotItemImage.rectTransform, iconFootprint.x, iconFootprint.y);
            if (targetSlot == null)
            {
                HidePlacementPreview();
                return;
            }

            bool isSameInventory = sourceSlot.Inventory == TargetInventory;
            Vector2Int placeFootprint = isSameInventory ? iconFootprint : item.GetSlotSize(false);
            Color previewColor = InvalidPlacementColor;

            if (targetSlot.IsItemAllowedOnThisSlot(item))
            {
                if (isSameInventory && sourceSlot.IsGridSlot)
                {
                    InventoryGrid simulationGrid = Grid.Clone();
                    if (simulationGrid.TryMoveOrSwap(sourceSlot.ItemIDToDraw, targetSlot.GridX, targetSlot.GridY, out bool swapped))
                    {
                        previewColor = swapped ? SwapPlacementColor : ValidPlacementColor;
                    }
                }
                else if (isSameInventory)
                {
                    // Equipment slot to grid.
                    if (Grid.CanPlace(targetSlot.GridX, targetSlot.GridY, placeFootprint.x, placeFootprint.y))
                    {
                        previewColor = ValidPlacementColor;
                    }
                }
                else if (sourceSlot.Inventory != null && sourceSlot.Inventory.IsALoot)
                {
                    if (Grid.CanPlace(targetSlot.GridX, targetSlot.GridY, placeFootprint.x, placeFootprint.y))
                    {
                        previewColor = ValidPlacementColor;
                    }
                    else if (Grid.TryFindFirstFit(placeFootprint.x, placeFootprint.y, item.CanBeRotated, out _, out _, out _))
                    {
                        previewColor = SwapPlacementColor;
                    }
                }
            }

            ShowPreviewCells(originX: targetSlot.GridX, originY: targetSlot.GridY, width: placeFootprint.x, height: placeFootprint.y, color: previewColor);
        }

        public void HidePlacementPreview()
        {
            for (int i = 0; i < previewCells.Count; i++)
            {
                if (previewCells[i] != null)
                {
                    previewCells[i].gameObject.SetActive(false);
                }
            }
        }

        private bool EnsurePreviewLayer()
        {
            if (previewLayer != null) return true;
            if (inventoryScrollViewRectTransform == null) return false;

            GameObject layerObject = new GameObject("PlacementPreview", typeof(RectTransform));
            previewLayer = layerObject.GetComponent<RectTransform>();
            previewLayer.SetParent(inventoryScrollViewRectTransform, false);
            previewLayer.anchorMin = Vector2.zero;
            previewLayer.anchorMax = Vector2.one;
            previewLayer.offsetMin = Vector2.zero;
            previewLayer.offsetMax = Vector2.zero;

            LayoutElement layoutElement = layerObject.AddComponent<LayoutElement>();
            layoutElement.ignoreLayout = true;

            previewCanvas = layerObject.AddComponent<Canvas>();
            previewCanvas.overrideSorting = true;
            return true;
        }

        private Image GetPreviewCell(int index)
        {
            while (previewCells.Count <= index)
            {
                GameObject cellObject = new GameObject("PreviewCell", typeof(RectTransform), typeof(Image));
                cellObject.transform.SetParent(previewLayer, false);
                Image cellImage = cellObject.GetComponent<Image>();
                cellImage.raycastTarget = false;
                previewCells.Add(cellImage);
            }
            return previewCells[index];
        }

        private void ShowPreviewCells(int originX, int originY, int width, int height, Color color)
        {
            if (!EnsurePreviewLayer()) return;

            previewCanvas.sortingOrder = previewCanvas.rootCanvas.sortingOrder + PlacementPreviewSortingOffset;

            int usedCells = 0;
            for (int y = originY; y < originY + height; y++)
            {
                for (int x = originX; x < originX + width; x++)
                {
                    InventorySlotUI slot = GetSlotAt(x, y);
                    if (slot == null) continue;

                    RectTransform slotRect = slot.transform as RectTransform;
                    Rect slotBounds = slotRect.rect;
                    Vector3 topLeft = previewLayer.InverseTransformPoint(slotRect.TransformPoint(new Vector3(slotBounds.xMin, slotBounds.yMax, 0f)));
                    Vector3 bottomRight = previewLayer.InverseTransformPoint(slotRect.TransformPoint(new Vector3(slotBounds.xMax, slotBounds.yMin, 0f)));

                    Image cellImage = GetPreviewCell(usedCells++);
                    RectTransform cellRect = cellImage.rectTransform;
                    cellRect.anchorMin = new Vector2(0f, 1f);
                    cellRect.anchorMax = new Vector2(0f, 1f);
                    cellRect.pivot = new Vector2(0f, 1f);
                    cellRect.anchoredPosition = new Vector2(topLeft.x - previewLayer.rect.xMin, topLeft.y - previewLayer.rect.yMax);
                    cellRect.sizeDelta = new Vector2(bottomRight.x - topLeft.x, topLeft.y - bottomRight.y);

                    cellImage.color = color;
                    cellImage.gameObject.SetActive(true);
                }
            }

            for (int i = usedCells; i < previewCells.Count; i++)
            {
                previewCells[i].gameObject.SetActive(false);
            }
        }
        #endregion

        #region UTILS
        public void SetActiveSlotsOptions(bool enabled)
        {
            foreach (InventorySlotUI slot in Slots)
            {
                slot.HideOptions();
                slot.EnableOptionsPanel = enabled;
            }
        }

        public List<InventorySlotUI> GetSlots()
        {
            List<InventorySlotUI> slots = new List<InventorySlotUI>();
            slots = gameObject.GetComponentsInChildren<InventorySlotUI>().ToList();
            return slots;
        }
        public void ClearAllSlots()
        {
            foreach (InventorySlotUI slot in Slots)
            {
                if (slot == null) continue;

                // Destroy only happens at the end of the frame.
                slot.gameObject.SetActive(false);
                Destroy(slot.gameObject);
            }
            Slots.Clear();
            Grid = null;
            HoveredSlot = null;
            DraggingSlot = null;
        }
        public static void EmptyAllSlots(List<InventorySlotUI> SlotList)
        {
            foreach (InventorySlotUI slot in SlotList)
            {
                slot.ItemIDToDraw = -2;
                slot.RefreshSlot();
            }
        }

        private void CheckCursorVisibility()
        {
            if (JUPauseGame.IsPaused || IsOpened)
                return;

#if UNITY_EDITOR
            if (!JUEditor.IsGameFocused)
                return;
#endif

            _defaultMouseVisible = Cursor.visible;
            _defaultMouseLock = Cursor.lockState != CursorLockMode.None;
        }
        #endregion
    }

}
