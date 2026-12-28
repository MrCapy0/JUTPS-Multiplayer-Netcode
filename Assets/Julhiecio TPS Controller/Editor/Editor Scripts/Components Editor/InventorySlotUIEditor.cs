#if UNITY_EDITOR

using JUTPS.InventorySystem.UI;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(InventorySlotUI))]
    [CanEditMultipleObjects]
    public class InventorySlotUIEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float SmallButtonWidth = 24;
        private const float SectionSpace = 6;

        private static readonly string[] CommonTags =
        {
            "General", "Weapon", "Melee Weapon", "Primary Weapon", "Secundary Weapon", "Tertiary Weapon",
            "Hand Gun", "Hat", "TShirt", "Pants", "Shoes", "Backpack"
        };

        private bool isSettingsOpen;
        private bool isAllowedItemsOpen;
        private bool isVisualOpen;
        private bool isOptionsPanelOpen;
        private bool isStatesOpen;

        private InventorySlotUI Slot => (InventorySlotUI)target;

        private void OnEnable()
        {
            isSettingsOpen = LoadTabState(nameof(isSettingsOpen), true);
            isAllowedItemsOpen = LoadTabState(nameof(isAllowedItemsOpen));
            isVisualOpen = LoadTabState(nameof(isVisualOpen));
            isOptionsPanelOpen = LoadTabState(nameof(isOptionsPanelOpen));
            isStatesOpen = LoadTabState(nameof(isStatesOpen));
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isSettingsOpen), isSettingsOpen);
            SaveTabState(nameof(isAllowedItemsOpen), isAllowedItemsOpen);
            SaveTabState(nameof(isVisualOpen), isVisualOpen);
            SaveTabState(nameof(isOptionsPanelOpen), isOptionsPanelOpen);
            SaveTabState(nameof(isStatesOpen), isStatesOpen);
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
            CustomEditorUtilities.JUTPSTitle("Inventory Slot");
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            isSettingsOpen = GUILayout.Toggle(isSettingsOpen, JUWizardIcons.Content("SettingsIcon", "Settings"), tabStyle);
            DrawSettings();

            isAllowedItemsOpen = GUILayout.Toggle(isAllowedItemsOpen, JUWizardIcons.Content("Prefab Icon", "Allowed Items"), tabStyle);
            DrawAllowedItems();

            isVisualOpen = GUILayout.Toggle(isVisualOpen, JUWizardIcons.Content("Image Icon", "Visual"), tabStyle);
            DrawVisual();

            isOptionsPanelOpen = GUILayout.Toggle(isOptionsPanelOpen, JUWizardIcons.Content("Button Icon", "Options Panel"), tabStyle);
            DrawOptionsPanel();

            isStatesOpen = GUILayout.Toggle(isStatesOpen, JUWizardIcons.Content("PlayButton", "States"), tabStyle);
            DrawStates();

            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        #region SETTINGS
        private void DrawSettings()
        {
            if (!isSettingsOpen) return;

            DrawProperty("inventory");
            DrawProperty(nameof(InventorySlotUI.AutoEquipOnDrop));

            SerializedProperty drawSequentialItem = DrawProperty(nameof(InventorySlotUI.DrawSequentialItem));
            SerializedProperty setSequentialOnDrop = DrawProperty(nameof(InventorySlotUI.SetSequentialOnDrop));

            EditorGUI.BeginDisabledGroup(!IsOnInAnySlot(drawSequentialItem) && !IsOnInAnySlot(setSequentialOnDrop));
            DrawProperty(nameof(InventorySlotUI.SequentialToDraw));
            EditorGUI.EndDisabledGroup();

            if (!IsOnInAllSlots(drawSequentialItem))
            {
                SerializedProperty itemIDToDraw = serializedObject.FindProperty(nameof(InventorySlotUI.ItemIDToDraw));
                EditorGUILayout.PropertyField(itemIDToDraw, new GUIContent("Item ID To Draw", "Index of the item in the inventory. A negative value is an empty slot."));
            }

            GUILayout.Space(SectionSpace);
        }

        private void DrawVisual()
        {
            if (!isVisualOpen) return;

            SerializedProperty slotItemImage = DrawProperty(nameof(InventorySlotUI.SlotItemImage));

            if (slotItemImage.objectReferenceValue == null && !slotItemImage.hasMultipleDifferentValues)
            {
                GUILayout.Label("Slot Item Image is missing, the slot can't show items.", CustomEditorStyles.WarningStyle());
            }

            DrawProperty(nameof(InventorySlotUI.SlotHealthBar));
            DrawProperty(nameof(InventorySlotUI.ItemQuantityText));
            DrawProperty(nameof(InventorySlotUI.Outline));

            GUILayout.Space(SectionSpace);
            DrawProperty(nameof(InventorySlotUI.EmptySlotSprite));
            DrawProperty(nameof(InventorySlotUI.ItemWithoutIconSprite));
            DrawProperty(nameof(InventorySlotUI.UseStretchedIcon));
            GUILayout.Space(SectionSpace);
        }

        private void DrawOptionsPanel()
        {
            if (!isOptionsPanelOpen) return;

            SerializedProperty enableOptionsPanel = DrawProperty(nameof(InventorySlotUI.EnableOptionsPanel));

            EditorGUI.BeginDisabledGroup(!IsOnInAnySlot(enableOptionsPanel));
            DrawProperty(nameof(InventorySlotUI.OptionsPanel));
            DrawProperty(nameof(InventorySlotUI.EquipButton));
            DrawProperty(nameof(InventorySlotUI.UnequipButton));
            DrawProperty(nameof(InventorySlotUI.UseButton));
            DrawProperty(nameof(InventorySlotUI.DropButton));
            DrawProperty(nameof(InventorySlotUI.RotateButton));
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region ALLOWED ITEMS
        private void DrawAllowedItems()
        {
            if (!isAllowedItemsOpen) return;

            SerializedProperty allowAnyItem = DrawProperty(nameof(InventorySlotUI.AllowAnyItem));
            SerializedProperty allowedTags = serializedObject.FindProperty(nameof(InventorySlotUI.AllowItemsWithTags));

            EditorGUI.BeginDisabledGroup(IsOnInAllSlots(allowAnyItem));

            if (HasDifferentTags(allowedTags))
            {
                EditorGUILayout.PropertyField(allowedTags, true);
            }
            else
            {
                DrawTagList(allowedTags);
            }

            EditorGUI.EndDisabledGroup();
            GUILayout.Space(SectionSpace);
        }

        private void DrawTagList(SerializedProperty allowedTags)
        {
            JUWizardStyles.DrawSectionHeader($"Allowed Tags ({allowedTags.arraySize})");

            if (allowedTags.arraySize == 0)
            {
                EditorGUILayout.LabelField("No tags", EditorStyles.centeredGreyMiniLabel);
            }

            int tagToRemove = -1;

            for (int i = 0; i < allowedTags.arraySize; i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.PropertyField(allowedTags.GetArrayElementAtIndex(i), GUIContent.none, JUWizardStyles.Flexible);

                if (GUILayout.Button(new GUIContent(JUWizardIcons.Load("Toolbar Minus"), "Remove Tag"), EditorStyles.miniButton, GUILayout.Width(SmallButtonWidth)))
                {
                    tagToRemove = i;
                }

                EditorGUILayout.EndHorizontal();
            }

            if (tagToRemove >= 0)
            {
                GUI.FocusControl(null);
                allowedTags.DeleteArrayElementAtIndex(tagToRemove);
            }

            if (GUILayout.Button(JUWizardIcons.Content("Toolbar Plus", "Add")))
            {
                ShowAddTagMenu(allowedTags);
            }
        }

        private void ShowAddTagMenu(SerializedProperty allowedTags)
        {
            GenericMenu tagMenu = new GenericMenu();

            foreach (string commonTag in CommonTags)
            {
                if (HasTag(allowedTags, commonTag)) continue;

                tagMenu.AddItem(new GUIContent(commonTag), false, () => AddTag(commonTag));
            }

            if (tagMenu.GetItemCount() > 0)
            {
                tagMenu.AddSeparator("");
            }

            tagMenu.AddItem(new GUIContent("Custom Tag"), false, () => AddTag("New Tag"));
            tagMenu.ShowAsContext();
        }

        private void AddTag(string newTag)
        {
            serializedObject.Update();

            SerializedProperty allowedTags = serializedObject.FindProperty(nameof(InventorySlotUI.AllowItemsWithTags));
            allowedTags.arraySize++;
            allowedTags.GetArrayElementAtIndex(allowedTags.arraySize - 1).stringValue = newTag;

            serializedObject.ApplyModifiedProperties();
        }

        private static bool HasTag(SerializedProperty allowedTags, string searchedTag)
        {
            for (int i = 0; i < allowedTags.arraySize; i++)
            {
                if (allowedTags.GetArrayElementAtIndex(i).stringValue == searchedTag) return true;
            }

            return false;
        }

        private static bool HasDifferentTags(SerializedProperty allowedTags)
        {
            if (allowedTags.FindPropertyRelative("Array.size").hasMultipleDifferentValues) return true;

            for (int i = 0; i < allowedTags.arraySize; i++)
            {
                if (allowedTags.GetArrayElementAtIndex(i).hasMultipleDifferentValues) return true;
            }

            return false;
        }
        #endregion

        #region STATES
        private void DrawStates()
        {
            if (!isStatesOpen) return;

            EditorGUI.BeginDisabledGroup(true);
            DrawProperty(nameof(InventorySlotUI.IsEmpty));
            DrawProperty(nameof(InventorySlotUI.IsDragging));
            EditorGUI.EndDisabledGroup();

            DrawProperty(nameof(InventorySlotUI.PlacedIn));

            EditorGUI.BeginDisabledGroup(true);
            DrawProperty(nameof(InventorySlotUI.RespectiveItemList));

            if (Application.isPlaying && !serializedObject.isEditingMultipleObjects)
            {
                EditorGUILayout.Toggle("Is Grid Slot", Slot.IsGridSlot);
                EditorGUILayout.IntField("Grid X", Slot.GridX);
                EditorGUILayout.IntField("Grid Y", Slot.GridY);
                EditorGUILayout.Toggle("Is Covered", Slot.IsCovered);
            }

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

        private static bool IsOnInAnySlot(SerializedProperty toggle)
        {
            return toggle.boolValue || toggle.hasMultipleDifferentValues;
        }

        private static bool IsOnInAllSlots(SerializedProperty toggle)
        {
            return toggle.boolValue && !toggle.hasMultipleDifferentValues;
        }

        private static bool LoadTabState(string tabName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool($"{nameof(InventorySlotUIEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(InventorySlotUIEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif
