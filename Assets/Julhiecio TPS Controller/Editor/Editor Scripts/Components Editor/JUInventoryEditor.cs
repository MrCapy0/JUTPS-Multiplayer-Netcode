#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPS.InventorySystem;
using JUTPS.ItemSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUInventory))]
    public class JUInventoryEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float ItemIconSize = 36;
        private const float ItemCellMinWidth = 200;
        private const float ItemCellSpacing = 6;
        private const float SmallButtonWidth = 24;
        private const float SmallButtonHeight = 16;
        private const float SmallButtonIconSize = 12;
        private const float SlotNameWidth = 90;
        private const float SectionSpace = 6;

        private bool isSettingsOpen;
        private bool isItemsOpen;
        private bool isSequentialSlotsOpen;
        private bool isPickUpOpen;
        private bool isCapacityOpen;
        private bool isEventsOpen;
        private bool isStatesOpen;

        private JUItemIconDrawer itemIconDrawer = new JUItemIconDrawer();
        private List<string> dropWarnings = new List<string>();

        private JUInventory Inventory => (JUInventory)target;

        private void OnEnable()
        {
            isSettingsOpen = LoadTabState(nameof(isSettingsOpen));
            isItemsOpen = LoadTabState(nameof(isItemsOpen), true);
            isSequentialSlotsOpen = LoadTabState(nameof(isSequentialSlotsOpen));
            isPickUpOpen = LoadTabState(nameof(isPickUpOpen));
            isCapacityOpen = LoadTabState(nameof(isCapacityOpen));
            isEventsOpen = LoadTabState(nameof(isEventsOpen));
            isStatesOpen = LoadTabState(nameof(isStatesOpen));
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isSettingsOpen), isSettingsOpen);
            SaveTabState(nameof(isItemsOpen), isItemsOpen);
            SaveTabState(nameof(isSequentialSlotsOpen), isSequentialSlotsOpen);
            SaveTabState(nameof(isPickUpOpen), isPickUpOpen);
            SaveTabState(nameof(isCapacityOpen), isCapacityOpen);
            SaveTabState(nameof(isEventsOpen), isEventsOpen);
            SaveTabState(nameof(isStatesOpen), isStatesOpen);

            itemIconDrawer.Clear();
        }

        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying && isStatesOpen;
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle tabStyle = CustomEditorStyles.Toolbar();
            CustomEditorUtilities.JUTPSTitle("Inventory");
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            isSettingsOpen = GUILayout.Toggle(isSettingsOpen, JUWizardIcons.Content("SettingsIcon", "Settings"), tabStyle);
            DrawSettings();

            isItemsOpen = GUILayout.Toggle(isItemsOpen, JUWizardIcons.Content("Prefab Icon", "Items"), tabStyle);
            DrawItems();

            isSequentialSlotsOpen = GUILayout.Toggle(isSequentialSlotsOpen, JUWizardIcons.Content("UnityEditor.HierarchyWindow", "Sequential Slots"), tabStyle);
            DrawSequentialSlots();

            isPickUpOpen = GUILayout.Toggle(isPickUpOpen, JUWizardIcons.Content("SphereCollider Icon", "Pick Up"), tabStyle);
            DrawPickUp();

            isCapacityOpen = GUILayout.Toggle(isCapacityOpen, JUWizardIcons.Content("Grid Icon", "Inventory Capacity"), tabStyle);
            DrawCapacity();

            isEventsOpen = GUILayout.Toggle(isEventsOpen, JUWizardIcons.Content("EventSystem Icon", "Events"), tabStyle);
            DrawEvents();

            if (Application.isPlaying)
            {
                isStatesOpen = GUILayout.Toggle(isStatesOpen, JUWizardIcons.Content("PlayButton", "States"), tabStyle);
                DrawStates();
            }

            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        #region SETTINGS
        private void DrawSettings()
        {
            if (!isSettingsOpen) return;

            DrawProperty(nameof(JUInventory.UpdateOnBodyItemsVisibility));
            DrawProperty(nameof(JUInventory.DisableAllItemsOnStart));
            DrawProperty(nameof(JUInventory.IsALoot));
            GUILayout.Space(SectionSpace);
        }

        private void DrawSequentialSlots()
        {
            if (!isSequentialSlotsOpen) return;

            SerializedProperty slots = serializedObject.FindProperty(nameof(JUInventory.SequenceSlot));

            for (int i = 0; i < slots.arraySize; i++)
            {
                SerializedProperty slot = slots.GetArrayElementAtIndex(i);

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.PropertyField(slot.FindPropertyRelative(nameof(JUInventory.SequentialSlot.SelectedSlot)), GUIContent.none, GUILayout.Width(SlotNameWidth));
                EditorGUILayout.PropertyField(slot.FindPropertyRelative(nameof(JUInventory.SequentialSlot.ItemInThisSlot)), GUIContent.none, JUWizardStyles.Flexible);
                EditorGUILayout.EndHorizontal();
            }

            GUILayout.Space(SectionSpace);
        }

        private void DrawPickUp()
        {
            if (!isPickUpOpen) return;

            SerializedProperty enablePickup = DrawProperty(nameof(JUInventory.EnablePickup));
            EditorGUI.BeginDisabledGroup(!enablePickup.boolValue);

            DrawProperty(nameof(JUInventory.PickUpMode));
            DrawProperty(nameof(JUInventory.ItemLayer));
            DrawProperty(nameof(JUInventory.CheckerOffset));
            DrawProperty(nameof(JUInventory.CheckerRadius));

            GUILayout.Space(SectionSpace);
            SerializedProperty usePlayerInputs = DrawProperty(nameof(JUInventory.UsePlayerInputs));

            EditorGUI.BeginDisabledGroup(!usePlayerInputs.boolValue);
            DrawProperty(nameof(JUInventory.PlayerInputs));
            EditorGUI.EndDisabledGroup();

            DrawProperty(nameof(JUInventory.UseDefaultInputToPickUp));
            DrawProperty(nameof(JUInventory.AutoEquipPickedUpItems));
            DrawProperty(nameof(JUInventory.HoldTimeToPickUp));

            GUILayout.Space(SectionSpace);
            DrawProperty(nameof(JUInventory.EnableOutlineEffect));

            EditorGUI.EndDisabledGroup();
            GUILayout.Space(SectionSpace);
        }

        private void DrawCapacity()
        {
            if (!isCapacityOpen) return;

            SerializedProperty enableCapacityLimit = DrawProperty(nameof(JUInventory.EnableInventoryCapacityLimit));

            EditorGUI.BeginDisabledGroup(!enableCapacityLimit.boolValue);
            DrawProperty(nameof(JUInventory.InventoryColumns));
            DrawProperty(nameof(JUInventory.InventoryRows));
            EditorGUI.EndDisabledGroup();

            DrawProperty(nameof(JUInventory.UseLeftHandItemsFilter));
            GUILayout.Space(SectionSpace);
        }

        private void DrawEvents()
        {
            if (!isEventsOpen) return;

            DrawProperty(nameof(JUInventory.OnPickUpItem));
            DrawProperty(nameof(JUInventory.OnPickUpBlockedInventoryFull));
            DrawProperty(nameof(JUInventory.OnSwitchItem));
            DrawProperty(nameof(JUInventory.OnEquipItem));
            DrawProperty(nameof(JUInventory.OnUnequipItem));
            DrawProperty(nameof(JUInventory.OnDropItem));
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region ITEMS
        private void DrawItems()
        {
            if (!isItemsOpen) return;

            JUWizardStyles.DrawSectionHeader("Add Items");
            DrawItemDropArea();

            if (dropWarnings.Count > 0)
            {
                GUILayout.Space(4);
                JUWizardStyles.DrawNotice(string.Join("\n", dropWarnings), MessageType.Warning);
            }

            DrawItemGrid("Right Hand", GetValidItems(Inventory.HoldableItensRightHand));
            DrawItemGrid("Left Hand", GetValidItems(Inventory.HoldableItensLeftHand));
            DrawItemGrid("Other Items", GetNonHoldableItems());

            GUILayout.Space(SectionSpace);

            if (GUILayout.Button(JUWizardIcons.Content("Refresh", "Setup Items")))
            {
                SetupItems();
            }

            GUILayout.Space(SectionSpace);
        }

        private void DrawItemDropArea()
        {
            List<string> warnings = new List<string>();
            List<GameObject> addedItems = JUItemDropArea.Draw(Inventory.gameObject, warnings);

            if (addedItems.Count == 0 && warnings.Count == 0) return;

            dropWarnings = warnings;
            GUIUtility.ExitGUI();
        }

        private void DrawItemGrid(string title, JUItem[] items)
        {
            JUWizardStyles.DrawSectionHeader($"{title} ({items.Length})");

            if (items.Length == 0)
            {
                EditorGUILayout.LabelField("No items", EditorStyles.centeredGreyMiniLabel);
                return;
            }

            int columnCount = Mathf.Max(1, Mathf.FloorToInt(EditorGUIUtility.currentViewWidth / ItemCellMinWidth));
            int rowCount = Mathf.CeilToInt(items.Length / (float)columnCount);

            EditorGUILayout.BeginHorizontal();

            for (int column = 0; column < columnCount; column++)
            {
                if (column > 0)
                {
                    GUILayout.Space(ItemCellSpacing);
                }

                EditorGUILayout.BeginVertical(JUWizardStyles.Flexible);

                for (int row = 0; row < rowCount; row++)
                {
                    int itemIndex = column * rowCount + row;
                    if (itemIndex >= items.Length) break;

                    DrawItemCell(items[itemIndex]);
                }

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawItemCell(JUItem item)
        {
            EditorGUILayout.BeginHorizontal();

            Rect iconRect = GUILayoutUtility.GetRect(ItemIconSize, ItemIconSize, GUILayout.Width(ItemIconSize), GUILayout.Height(ItemIconSize));
            itemIconDrawer.Draw(iconRect, item.ItemIcon);

            EditorGUILayout.BeginVertical(JUWizardStyles.Flexible);

            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.ObjectField(item, typeof(JUItem), true, JUWizardStyles.Flexible);
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(ObjectNames.NicifyVariableName(item.GetType().Name), EditorStyles.miniLabel, JUWizardStyles.Flexible);
            GUILayout.FlexibleSpace();
            DrawLockButton(item);
            DrawSelectPrefabButton(item);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();

            GUILayout.Space(2);
        }

        private void DrawLockButton(JUItem item)
        {
            string iconName = item.Unlocked ? "LockIcon" : "LockIcon-On";
            string tooltip = item.Unlocked ? "Unlocked, click to lock" : "Locked, click to unlock";

            if (DrawSmallIconButton(iconName, tooltip))
            {
                ToggleItemLock(item);
            }
        }

        private void ToggleItemLock(JUItem item)
        {
            SerializedObject itemObject = new SerializedObject(item);
            SerializedProperty unlocked = itemObject.FindProperty(nameof(JUItem.Unlocked));
            SerializedProperty itemQuantity = itemObject.FindProperty(nameof(JUItem.ItemQuantity));

            unlocked.boolValue = !unlocked.boolValue;

            if (unlocked.boolValue && itemQuantity.intValue == 0)
            {
                itemQuantity.intValue = 1;
            }

            itemObject.ApplyModifiedProperties();
        }

        private void DrawSelectPrefabButton(JUItem item)
        {
            GameObject itemPrefab = GetItemPrefab(item);

            EditorGUI.BeginDisabledGroup(itemPrefab == null);

            if (DrawSmallIconButton("Prefab Icon", "Select Prefab"))
            {
                Selection.activeObject = itemPrefab;
                EditorGUIUtility.PingObject(itemPrefab);
            }

            EditorGUI.EndDisabledGroup();
        }

        private bool DrawSmallIconButton(string iconName, string tooltip)
        {
            EditorGUIUtility.SetIconSize(new Vector2(SmallButtonIconSize, SmallButtonIconSize));
            bool isClicked = GUILayout.Button(new GUIContent(JUWizardIcons.Load(iconName), tooltip), EditorStyles.miniButton, GUILayout.Width(SmallButtonWidth), GUILayout.Height(SmallButtonHeight));
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            return isClicked;
        }

        private GameObject GetItemPrefab(JUItem item)
        {
            GameObject itemRoot = PrefabUtility.GetNearestPrefabInstanceRoot(item.gameObject);
            if (itemRoot == null || itemRoot == Inventory.gameObject || !itemRoot.transform.IsChildOf(Inventory.transform)) return null;

            GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(itemRoot);

            while (source != null)
            {
                if (source.transform.parent == null && source.GetComponentInChildren<JUItem>(true) != null) return source;

                source = PrefabUtility.GetCorrespondingObjectFromSource(source);
            }

            return null;
        }

        private static JUItem[] GetValidItems(JUItem[] items)
        {
            if (items == null) return new JUItem[0];

            return System.Array.FindAll(items, item => item != null);
        }

        private JUItem[] GetNonHoldableItems()
        {
            return System.Array.FindAll(GetValidItems(Inventory.AllItems), item => !(item is JUHoldableItem));
        }

        private void SetupItems()
        {
            serializedObject.ApplyModifiedProperties();

            Undo.RecordObject(Inventory, "Setup Items");
            Inventory.SetupItems();

            serializedObject.Update();
        }
        #endregion

        #region STATES
        private void DrawStates()
        {
            if (!isStatesOpen) return;

            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.Toggle("Is Picking Item", Inventory.IsPickingItem);
            EditorGUILayout.Toggle("Is Item Selected", Inventory.IsItemSelected);
            EditorGUILayout.Toggle("Is Dual Wielding", Inventory.IsDualWielding);
            EditorGUILayout.ObjectField("Right Hand Item", Inventory.HoldableItemInUseInRightHand, typeof(JUHoldableItem), true);
            EditorGUILayout.ObjectField("Left Hand Item", Inventory.HoldableItemInUseInLeftHand, typeof(JUHoldableItem), true);
            EditorGUILayout.ObjectField("Item To Pick Up", Inventory.ItemToPickUp, typeof(JUItem), true);
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region UTILITIES
        private SerializedProperty DrawProperty(string propertyName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            EditorGUILayout.PropertyField(property);

            return property;
        }

        private static bool LoadTabState(string tabName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool($"{nameof(JUInventoryEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(JUInventoryEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif
