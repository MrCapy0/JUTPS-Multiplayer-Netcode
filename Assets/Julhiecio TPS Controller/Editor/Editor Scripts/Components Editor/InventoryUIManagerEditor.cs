#if UNITY_EDITOR

using JUTPS.InventorySystem;
using JUTPS.InventorySystem.UI;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(InventoryUIManager))]
    public class InventoryUIManagerEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float SectionSpace = 6;

        private bool isSettingsOpen;
        private bool isSlotsOpen;
        private bool isInputsOpen;
        private bool isSoundsOpen;
        private bool isPlacementPreviewOpen;
        private bool isLootViewOpen;
        private bool isStatesOpen;

        private InventoryUIManager Manager => (InventoryUIManager)target;
        private bool IsLootView => serializedObject.FindProperty(nameof(InventoryUIManager.IsLootView)).boolValue;

        private void OnEnable()
        {
            isSettingsOpen = LoadTabState(nameof(isSettingsOpen), true);
            isSlotsOpen = LoadTabState(nameof(isSlotsOpen));
            isInputsOpen = LoadTabState(nameof(isInputsOpen));
            isSoundsOpen = LoadTabState(nameof(isSoundsOpen));
            isPlacementPreviewOpen = LoadTabState(nameof(isPlacementPreviewOpen));
            isLootViewOpen = LoadTabState(nameof(isLootViewOpen));
            isStatesOpen = LoadTabState(nameof(isStatesOpen));
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isSettingsOpen), isSettingsOpen);
            SaveTabState(nameof(isSlotsOpen), isSlotsOpen);
            SaveTabState(nameof(isInputsOpen), isInputsOpen);
            SaveTabState(nameof(isSoundsOpen), isSoundsOpen);
            SaveTabState(nameof(isPlacementPreviewOpen), isPlacementPreviewOpen);
            SaveTabState(nameof(isLootViewOpen), isLootViewOpen);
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
            CustomEditorUtilities.JUTPSTitle("Inventory UI Manager");
            DrawMissingReferences();
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            isSettingsOpen = GUILayout.Toggle(isSettingsOpen, JUWizardIcons.Content("SettingsIcon", "Settings"), tabStyle);
            DrawSettings();

            isSlotsOpen = GUILayout.Toggle(isSlotsOpen, JUWizardIcons.Content("Grid Icon", "Slots"), tabStyle);
            DrawSlots();

            isInputsOpen = GUILayout.Toggle(isInputsOpen, JUWizardIcons.Content("EventSystem Icon", "Inputs"), tabStyle);
            DrawInputs();

            isSoundsOpen = GUILayout.Toggle(isSoundsOpen, JUWizardIcons.Content("AudioSource Icon", "Sounds"), tabStyle);
            DrawSounds();

            isPlacementPreviewOpen = GUILayout.Toggle(isPlacementPreviewOpen, JUWizardIcons.Content("RectTool", "Placement Preview"), tabStyle);
            DrawPlacementPreview();

            if (IsLootView)
            {
                isLootViewOpen = GUILayout.Toggle(isLootViewOpen, JUWizardIcons.Content("Prefab Icon", "Loot View"), tabStyle);
                DrawLootView();
            }

            if (Application.isPlaying)
            {
                isStatesOpen = GUILayout.Toggle(isStatesOpen, JUWizardIcons.Content("PlayButton", "States"), tabStyle);
                DrawStates();
            }

            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        #region WARNINGS
        private void DrawMissingReferences()
        {
            DrawMissingReference(nameof(InventoryUIManager.InventoryScreen), "Inventory Screen is missing, the inventory can't be opened.");
            DrawMissingReference(nameof(InventoryUIManager.SlotPrefab), "Slot Prefab is missing, the grid slots can't be created.");
            DrawMissingReference(nameof(InventoryUIManager.InventoryScrollViewContent), "Inventory Scroll View Content is missing, the inventory doesn't work without it.");
        }

        private void DrawMissingReference(string propertyName, string warning)
        {
            if (serializedObject.FindProperty(propertyName).objectReferenceValue != null) return;

            GUILayout.Label(warning, CustomEditorStyles.WarningStyle());
        }
        #endregion

        #region SETTINGS
        private void DrawSettings()
        {
            if (!isSettingsOpen) return;

            DrawProperty(nameof(InventoryUIManager.IsLootView));
            DrawProperty(nameof(InventoryUIManager.InventoryScreen));
            DrawProperty("_targetInventory");
            DrawTagProperty(nameof(InventoryUIManager.PlayerTag));
            DrawProperty(nameof(InventoryUIManager.SlotPrefab));
            DrawProperty(nameof(InventoryUIManager.ShowCursorWhenOpenInventory));
            DrawProperty(nameof(InventoryUIManager.DisableMoveOnOpenInventory));
            GUILayout.Space(SectionSpace);
        }

        private void DrawSlots()
        {
            if (!isSlotsOpen) return;

            DrawProperty(nameof(InventoryUIManager.FilterLeftHandItems));
            DrawProperty(nameof(InventoryUIManager.GridColumns));

            EditorGUI.BeginDisabledGroup(IsLootView);
            DrawProperty(nameof(InventoryUIManager.GridRows));
            EditorGUI.EndDisabledGroup();

            DrawProperty(nameof(InventoryUIManager.IconRotationSpeed));
            DrawProperty(nameof(InventoryUIManager.InventoryScrollViewContent));

            EditorGUI.BeginDisabledGroup(true);
            DrawProperty(nameof(InventoryUIManager.Slots));
            EditorGUI.EndDisabledGroup();

            DrawProperty(nameof(InventoryUIManager.EquipmentSlots));
            GUILayout.Space(SectionSpace);
        }

        private void DrawInputs()
        {
            if (!isInputsOpen) return;

            DrawProperty(nameof(InventoryUIManager.RotateAction));
            DrawProperty(nameof(InventoryUIManager.EquipAction));
            GUILayout.Space(SectionSpace);
        }

        private void DrawSounds()
        {
            if (!isSoundsOpen) return;

            DrawProperty(nameof(InventoryUIManager.FeedbackAudioSource));
            DrawProperty(nameof(InventoryUIManager.SlotInteractionClip));
            DrawProperty(nameof(InventoryUIManager.MoveFailClip));
            DrawProperty(nameof(InventoryUIManager.RotateClip));
            GUILayout.Space(SectionSpace);
        }

        private void DrawPlacementPreview()
        {
            if (!isPlacementPreviewOpen) return;

            SerializedProperty enablePlacementPreview = DrawProperty(nameof(InventoryUIManager.EnablePlacementPreview));

            EditorGUI.BeginDisabledGroup(!enablePlacementPreview.boolValue);
            DrawProperty(nameof(InventoryUIManager.ValidPlacementColor));
            DrawProperty(nameof(InventoryUIManager.SwapPlacementColor));
            DrawProperty(nameof(InventoryUIManager.InvalidPlacementColor));
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }

        private void DrawLootView()
        {
            if (!isLootViewOpen) return;

            DrawProperty(nameof(InventoryUIManager.Player));
            DrawProperty(nameof(InventoryUIManager.CharacterLayer));
            DrawProperty(nameof(InventoryUIManager.CheckLootRadius));
            DrawProperty(nameof(InventoryUIManager.UseInputToOpenLoot));
            DrawProperty(nameof(InventoryUIManager.EnableLootOutline));
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region STATES
        private void DrawStates()
        {
            if (!isStatesOpen) return;

            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.Toggle("Is Opened", Manager.IsOpened);
            EditorGUILayout.ObjectField("Hovered Slot", Manager.HoveredSlot, typeof(InventorySlotUI), true);
            EditorGUILayout.ObjectField("Dragging Slot", Manager.DraggingSlot, typeof(InventorySlotUI), true);
            EditorGUILayout.ObjectField("Target Inventory", Manager.TargetInventory, typeof(JUInventory), true);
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

        private void DrawTagProperty(string propertyName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            Rect fieldRect = EditorGUILayout.GetControlRect();
            GUIContent label = EditorGUI.BeginProperty(fieldRect, new GUIContent(property.displayName), property);

            EditorGUI.BeginChangeCheck();
            string selectedTag = EditorGUI.TagField(fieldRect, label, property.stringValue);

            if (EditorGUI.EndChangeCheck())
            {
                property.stringValue = selectedTag;
            }

            EditorGUI.EndProperty();
        }

        private static bool LoadTabState(string tabName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool($"{nameof(InventoryUIManagerEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(InventoryUIManagerEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif
