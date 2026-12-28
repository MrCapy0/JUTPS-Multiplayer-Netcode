#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using JUTPS;
using JUTPS.ItemSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JUTPSEditor
{
    public class JUCharacterSetupWizard : EditorWindow
    {
        private enum Tab { CharacterSetup, SetupRagdoll, ItemLoader, ItemAlignment, AINPCSetup }
        private enum Hand { Right, Left }

        private const string WizardTitle = "Character Setup Wizard";
        private const string WizardDescription = "Set up JU TPS characters and save their settings, items and weapon positions in reusable profiles.";
        private const string RagdollSetupDescription = "Opens Unity's Ragdoll Wizard with every humanoid bone already assigned, to add ragdoll physics to characters that don't have one yet. The character doesn't need to be set up first.";
        private const float MinSidebarWidth = 120;
        private const float MaxSidebarWidth = 160;

        private static readonly string[] TabNames = { "Character Setup", "Setup Ragdoll", "Item Loader", "Item Alignment", "AI NPC Setup" };
        private static readonly string[] TabIcons = { JUWizardIcons.CharacterSetupTab, JUWizardIcons.SetupRagdollTab, JUWizardIcons.ItemLoaderTab, JUWizardIcons.ItemAlignmentTab, JUWizardIcons.AINPCSetupTab };
        private static readonly Vector2 IconSize = new Vector2(16, 16);
        private static readonly string[] HandNames = { "Right Hand", "Left Hand" };

        [SerializeField] private Tab currentTab;
        [SerializeField] private GameObject character;
        [SerializeField] private JUCharacterSetupProfile loadedProfile;
        [SerializeField] private JUCharacterSetupProfile workingProfile;
        [SerializeField] private string savedProfileJson;
        [SerializeField] private bool hasUnsavedProfileChanges;

        [SerializeField] private bool isPresetsExpanded;
        [SerializeField] private bool isHitboxSetupExpanded;
        [SerializeField] private bool isAimRotationCenterExpanded;
        [SerializeField] private bool isEditingVariables;

        [SerializeField] private Hand alignmentHand;
        [SerializeField] private bool hasAlignmentChanges;
        [SerializeField] private JUItemAdjustSession adjustSession = new JUItemAdjustSession();
        [SerializeField] private JUHandItemsEditSession handEditSession = new JUHandItemsEditSession();

        [SerializeField] private List<string> rootItemNames = new List<string>();
        [SerializeField] private string resultMessage;
        [SerializeField] private MessageType resultMessageType;

        private Vector2 scrollPosition;
        private SerializedObject serializedProfile;

        private JUCharacterSetupProfile ActiveProfile
        {
            get
            {
                if (workingProfile == null) LoadWorkingProfile();
                return workingProfile;
            }
        }

        private SerializedObject SerializedProfile
        {
            get
            {
                if (serializedProfile == null || serializedProfile.targetObject != ActiveProfile) serializedProfile = new SerializedObject(ActiveProfile);
                return serializedProfile;
            }
        }

        private bool HasController => character != null && character.GetComponent<JUCharacterController>() != null;
        private bool IsHumanoidCharacter => character != null && JUItemProfileUtility.IsHumanoid(character.GetComponent<Animator>());
        private Animator CharacterAnimator => character != null ? character.GetComponent<Animator>() : null;

        [MenuItem("Window/JUTPS Tools/Character Setup Wizard")]
        public static void Open()
        {
            JUCharacterSetupWizard window = GetWindow<JUCharacterSetupWizard>("Character Wizard");
            window.minSize = new Vector2(460, 520);
        }

        private void OnEnable()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorSceneManager.sceneSaving += OnSceneSaving;
            Undo.undoRedoPerformed += OnUndoRedoPerformed;
            SceneView.duringSceneGui += OnSceneGUI;
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorSceneManager.sceneSaving -= OnSceneSaving;
            Undo.undoRedoPerformed -= OnUndoRedoPerformed;
            SceneView.duringSceneGui -= OnSceneGUI;
        }

        private void OnDestroy()
        {
            FinishAlignmentSessions();
            AskToSaveBeforeClosing();

            if (workingProfile != null) DestroyImmediate(workingProfile);
        }

        private void OnFocus()
        {
            ReloadProfileIfChangedOutside();
        }

        private void OnInspectorUpdate()
        {
            if (adjustSession.IsItemMissing) adjustSession.Finish();

            if (adjustSession.IsAdjusting || handEditSession.IsEditing)
            {
                handEditSession.SyncItemsWithPivot();
                Repaint();
            }
        }

        private void OnGUI()
        {
            EditorGUIUtility.SetIconSize(IconSize);

            try
            {
                DrawWindow();
            }
            catch (ExitGUIException)
            {
                RefreshUnsavedState();
                throw;
            }
            finally
            {
                EditorGUIUtility.SetIconSize(Vector2.zero);
            }
        }

        #region LAYOUT
        private void DrawWindow()
        {
            float sidebarWidth = Mathf.Clamp(position.width * 0.27f, MinSidebarWidth, MaxSidebarWidth);
            EditorGUIUtility.labelWidth = Mathf.Clamp((position.width - sidebarWidth) * 0.38f, 110, 170);

            JUWizardStyles.DrawHeader(WizardTitle, WizardDescription, useCharacterBanner: true);

            EditorGUILayout.BeginHorizontal();
            DrawSidebar(sidebarWidth);

            EditorGUILayout.BeginVertical();
            GUILayout.Space(6);
            DrawSelection();
            GUILayout.Space(6);

            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none, GUILayout.ExpandHeight(true));
            EditorGUILayout.BeginVertical(JUWizardStyles.Panel);
            EditorGUI.BeginChangeCheck();

            switch (currentTab)
            {
                case Tab.CharacterSetup:
                    DrawCharacterSetupTab();
                    break;
                case Tab.SetupRagdoll:
                    DrawSetupRagdollTab();
                    break;
                case Tab.ItemLoader:
                    DrawItemLoaderTab();
                    break;
                case Tab.ItemAlignment:
                    DrawItemAlignmentTab();
                    break;
                case Tab.AINPCSetup:
                    DrawAINPCSetupTab();
                    break;
            }

            if (EditorGUI.EndChangeCheck()) RefreshUnsavedState();

            EditorGUILayout.EndVertical();
            EditorGUILayout.EndScrollView();

            DrawFooter();

            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawSidebar(float sidebarWidth)
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(sidebarWidth));
            GUILayout.Space(6);

            for (int i = 0; i < TabNames.Length; i++)
            {
                Tab tab = (Tab)i;
                bool isSelected = GUILayout.Toggle(currentTab == tab, JUWizardIcons.Content(TabIcons[i], TabNames[i]), JUWizardStyles.SideTab);

                if (isSelected && currentTab != tab) RunAndExitGUI(() => SelectTab(tab));
            }

            EditorGUILayout.EndVertical();
        }

        private void SelectTab(Tab tab)
        {
            FinishAlignmentSessions();
            resultMessage = null;
            currentTab = tab;
        }

        private void DrawSelection()
        {
            EditorGUI.BeginChangeCheck();
            character = (GameObject)EditorGUILayout.ObjectField("Character", character, typeof(GameObject), true, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck()) RunAndExitGUI(OnCharacterChanged);

            EditorGUI.BeginChangeCheck();
            JUCharacterSetupProfile selectedProfile = (JUCharacterSetupProfile)EditorGUILayout.ObjectField("Profile", loadedProfile, typeof(JUCharacterSetupProfile), false, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck()) RunAndExitGUI(() => SwitchProfile(selectedProfile));
        }

        private void OnCharacterChanged()
        {
            FinishAlignmentSessions();
            hasAlignmentChanges = false;
            rootItemNames.Clear();
            resultMessage = null;
        }

        private void DrawFooter()
        {
            JUWizardStyles.DrawSeparator();
            EditorGUILayout.BeginVertical(JUWizardStyles.Footer);

            if (!string.IsNullOrEmpty(resultMessage))
            {
                JUWizardStyles.DrawNotice(resultMessage, resultMessageType);
            }

            if (currentTab != Tab.ItemAlignment && character != null && !IsHumanoidCharacter)
            {
                JUWizardStyles.DrawNotice($"'{character.name}' has no humanoid Animator. Set its Avatar to Humanoid first.", MessageType.Error);
            }

            switch (currentTab)
            {
                case Tab.CharacterSetup:
                    DrawFooterButton(HasController ? "Apply Profile To Character" : "Setup Character", GetCharacterWaitingLabel(), OnSetupButtonClicked);
                    break;
                case Tab.SetupRagdoll:
                    DrawFooterButton("Open Ragdoll Wizard", GetCharacterWaitingLabel(), OpenRagdollWizard);
                    break;
                case Tab.ItemLoader:
                    DrawFooterButton("Load Items Into Character", GetCharacterWaitingLabel() ?? (ActiveProfile.Items.Count > 0 ? null : "No Items In The Profile"), LoadItemsIntoCharacter);
                    break;
                case Tab.AINPCSetup:
                    DrawFooterButton("Apply AI To Character", GetCharacterWaitingLabel() ?? (HasController ? null : "Set Up the Character First"), () => ApplyProfileToCharacter(JUModuleCategory.AI));
                    break;
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawFooterButton(string label, string waitingLabel, Action onClick)
        {
            bool isReady = waitingLabel == null;

            EditorGUI.BeginDisabledGroup(!isReady);

            if (GUILayout.Button(isReady ? label : waitingLabel, GUILayout.Height(30), GUILayout.MinWidth(0)))
            {
                RunAndExitGUI(onClick);
            }

            EditorGUI.EndDisabledGroup();
        }

        private void RunAndExitGUI(Action action)
        {
            action();
            Repaint();
            GUIUtility.ExitGUI();
        }

        private string GetCharacterWaitingLabel()
        {
            if (character == null) return "Select a Character";
            if (!IsHumanoidCharacter) return "Humanoid Character Required";

            return null;
        }

        private void OnSetupButtonClicked()
        {
            if (HasController)
            {
                ApplyProfileToCharacter(category: null);
            }
            else
            {
                ExecuteSetup();
            }
        }

        private void DrawModuleList(JUModuleCategory category)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            bool isEditing = GUILayout.Toggle(isEditingVariables, JUWizardIcons.Content(JUWizardIcons.EditVariables, "Edit Variables", "Add or remove scripts and variables."), EditorStyles.miniButton);
            EditorGUILayout.EndHorizontal();

            if (isEditing != isEditingVariables) RunAndExitGUI(() => isEditingVariables = isEditing);

            JUModuleDrawer.DrawModules(ActiveProfile, category, isEditingVariables);

            if (isEditingVariables)
            {
                JUModuleDrawer.DrawAddScript(ActiveProfile, category);
            }

            JUModuleDrawer.DrawMissingDefaultScripts(ActiveProfile, category);
        }
        #endregion

        #region CHARACTER SETUP TAB
        private void DrawCharacterSetupTab()
        {
            JUWizardStyles.DrawSectionHeader(hasUnsavedProfileChanges ? "Profile Options  (unsaved changes)" : "Profile Options");
            DrawProfileOptions();

            isPresetsExpanded = JUWizardStyles.DrawFoldoutSection("Load Default Presets", isPresetsExpanded);
            if (isPresetsExpanded) DrawPresets();

            isHitboxSetupExpanded = JUWizardStyles.DrawFoldoutSection("Hit Box Setup", isHitboxSetupExpanded);
            if (isHitboxSetupExpanded) DrawHitboxSetup();

            isAimRotationCenterExpanded = JUWizardStyles.DrawFoldoutSection("Weapon Aim Rotation Center", isAimRotationCenterExpanded);
            if (isAimRotationCenterExpanded) DrawAimRotationCenter();

            JUWizardStyles.DrawSectionHeader("Profile Settings");
            DrawModuleList(JUModuleCategory.Character);

            GUILayout.Space(4);
            JUModuleDrawer.DrawFootstepSounds(ActiveProfile, SerializedProfile);
        }

        private void DrawProfileOptions()
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(!HasController);

            GUIContent readContent = JUWizardIcons.Content(JUWizardIcons.ReadSettingsFromCharacter, "Read Settings From Character", "Copies the settings, items and Weapon Aim Rotation Center of the selected character into the profile.");
            if (GUILayout.Button(readContent, JUWizardStyles.Flexible)) RunAndExitGUI(ReadSettingsFromCharacter);

            EditorGUI.EndDisabledGroup();

            GUIContent resetContent = JUWizardIcons.Content(JUWizardIcons.ResetToDefaults, "Reset To Defaults", "Restores the default scripts and values and removes the saved items and weapon positions.");
            if (GUILayout.Button(resetContent, JUWizardStyles.Flexible)) RunAndExitGUI(ResetActiveProfile);

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(loadedProfile == null || !hasUnsavedProfileChanges);

            GUIContent saveContent = JUWizardIcons.Content(JUWizardIcons.SaveProfile, "Save Profile", "Writes the changes into the selected profile.");
            if (GUILayout.Button(saveContent, JUWizardStyles.Flexible)) RunAndExitGUI(() => SaveProfile());

            EditorGUI.EndDisabledGroup();

            GUIContent saveAsNewContent = JUWizardIcons.Content(JUWizardIcons.SaveAsNewProfile, "Save as New Profile", "Creates a new profile file with the current settings.");
            if (GUILayout.Button(saveAsNewContent, JUWizardStyles.Flexible)) RunAndExitGUI(() => SaveProfileAsNew());

            EditorGUILayout.EndHorizontal();
        }

        private void DrawPresets()
        {
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Advanced", JUWizardStyles.Flexible)) RunAndExitGUI(() => ApplyPreset(JUWizardPresets.ApplyAdvanced));
            if (GUILayout.Button("Simple", JUWizardStyles.Flexible)) RunAndExitGUI(() => ApplyPreset(JUWizardPresets.ApplySimple));
            if (GUILayout.Button("Sidescroller", JUWizardStyles.Flexible)) RunAndExitGUI(() => ApplyPreset(JUWizardPresets.ApplySidescroller));
            if (GUILayout.Button("TopDown", JUWizardStyles.Flexible)) RunAndExitGUI(() => ApplyPreset(JUWizardPresets.ApplyTopDown));

            EditorGUILayout.EndHorizontal();
        }

        private void DrawHitboxSetup()
        {
            JUModuleDrawer.DrawHitboxSetup(ActiveProfile);

            if (!HasController) return;

            GUIContent setupHitboxesContent = JUWizardIcons.Content(JUWizardIcons.SetupHitboxes, "Setup Hitboxes On Character", "Adds the hitboxes to the selected character now.");
            if (GUILayout.Button(setupHitboxesContent, JUWizardStyles.Flexible)) RunAndExitGUI(SetupHitboxesOnCharacter);
        }

        private void DrawAimRotationCenter()
        {
            JUModuleDrawer.DrawAimRotationCenterState(ActiveProfile);

            bool hasAimRotationCenter = ActiveProfile.AimRotationCenter.HasData;

            if (loadedProfile != null && !hasAimRotationCenter)
            {
                JUWizardStyles.DrawNotice("This profile has no Weapon Aim Rotation Center. Select a set up character and use Read Settings From Character to add it.", MessageType.Info);
            }

            if (!HasController || !hasAimRotationCenter) return;

            GUIContent rebuildContent = JUWizardIcons.Content(JUWizardIcons.RebuildAimRotationCenter, "Rebuild On Character", "Replaces the Weapon Aim Rotation Center of the selected character with the one saved in the profile.");
            if (GUILayout.Button(rebuildContent, JUWizardStyles.Flexible)) RunAndExitGUI(RebuildAimRotationCenter);
        }
        #endregion

        #region SETUP RAGDOLL TAB
        private void DrawSetupRagdollTab()
        {
            JUWizardStyles.DrawSectionHeader("Setup Ragdoll");
            EditorGUILayout.LabelField(RagdollSetupDescription, EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);

            if (JURagdollWizardUtility.HasRagdoll(character))
            {
                GUILayout.Space(4);
                JUWizardStyles.DrawNotice($"'{character.name}' already has a ragdoll. Creating a new one replaces its current ragdoll colliders and joints.", MessageType.Warning);
            }
        }

        private void OpenRagdollWizard()
        {
            JUProfileReport report = new JUProfileReport();
            JURagdollWizardUtility.Open(character, report.Warnings);

            if (report.Warnings.Count > 0) ShowReport("Ragdoll Wizard", report);
        }
        #endregion

        #region ITEM LOADER TAB
        private void DrawItemLoaderTab()
        {
            JUWizardStyles.DrawSectionHeader("Add Items");
            DrawItemDropArea();

            JUWizardStyles.DrawSectionHeader($"Profile Items ({ActiveProfile.Items.Count})");
            JUModuleDrawer.DrawItems(ActiveProfile, allowRemove: true);

            GUILayout.Space(6);
            EditorGUI.BeginDisabledGroup(!IsHumanoidCharacter);

            GUIContent readItemsContent = JUWizardIcons.Content(JUWizardIcons.ReadItemsFromCharacter, "Read Items From Character", "Replaces the profile items with the items of the selected character.");
            if (GUILayout.Button(readItemsContent, JUWizardStyles.Flexible)) RunAndExitGUI(ReadItemsFromCharacter);

            EditorGUI.EndDisabledGroup();

            DrawRootItemsNotice();
        }

        private void DrawItemDropArea()
        {
            List<string> warnings = new List<string>();
            List<GameObject> addedItems = JUItemDropArea.Draw(character, warnings);

            if (addedItems.Count == 0 && warnings.Count == 0) return;

            RunAndExitGUI(() => AddDroppedItemsToProfile(addedItems, warnings));
        }

        private void AddDroppedItemsToProfile(List<GameObject> addedItems, List<string> warnings)
        {
            JUProfileReport report = new JUProfileReport();
            report.Warnings.AddRange(warnings);

            Undo.RecordObject(ActiveProfile, "Add Items To Profile");

            foreach (GameObject itemInstance in addedItems)
            {
                JUItemEntry entry = JUItemProfileUtility.CreateEntryFromInstance(character, itemInstance);
                if (entry == null) continue;

                ActiveProfile.Items.RemoveAll(existingEntry => existingEntry.Prefab == entry.Prefab);
                ActiveProfile.Items.Add(entry);
                report.ItemCount++;
            }

            RefreshUnsavedState();
            ShowReport("Items added", report);
        }

        private void DrawRootItemsNotice()
        {
            if (rootItemNames.Count > 0)
            {
                GUILayout.Space(6);
                JUWizardStyles.DrawNotice("No matching bone was found for these items, so they were placed on the character root:\n" + string.Join("\n", rootItemNames), MessageType.Warning);
            }
        }
        #endregion

        #region ITEM ALIGNMENT TAB
        private void DrawItemAlignmentTab()
        {
            Animator animator = CharacterAnimator;

            if (!JUItemProfileUtility.IsHumanoid(animator))
            {
                JUWizardStyles.DrawNotice("Select a humanoid character to align its items.", MessageType.Info);
                return;
            }

            if (adjustSession.IsAdjusting)
            {
                DrawAdjustingItem();
                return;
            }

            if (!handEditSession.IsEditing)
            {
                Hand selectedHand = (Hand)GUILayout.Toolbar((int)alignmentHand, HandNames);
                if (selectedHand != alignmentHand) RunAndExitGUI(() => alignmentHand = selectedHand);
            }

            bool isRightHand = alignmentHand == Hand.Right;
            List<JUHoldableItem> handItems = JUItemAdjustUtility.GetHandItems(animator, isRightHand);

            JUWizardStyles.DrawSectionHeader("Hand Items");

            if (handEditSession.IsEditing)
            {
                DrawHandItemsEdit();
            }
            else
            {
                DrawHandItemsEditButton(animator, isRightHand, handItems);
            }

            JUWizardStyles.DrawSectionHeader("Items");
            DrawHandItems(handItems);

            if (hasAlignmentChanges && !handEditSession.IsEditing)
            {
                DrawAlignmentSaveOptions();
            }
        }

        private void DrawHandItemsEditButton(Animator animator, bool isRightHand, List<JUHoldableItem> handItems)
        {
            EditorGUI.BeginDisabledGroup(handItems.Count == 0);

            GUIContent editContent = JUWizardIcons.Content(JUWizardIcons.EditHandItems, $"Edit {HandNames[(int)alignmentHand]} Items", "Moves, rotates and scales every item of this hand together.");

            if (GUILayout.Button(editContent, JUWizardStyles.Flexible))
            {
                RunAndExitGUI(() => handEditSession.Begin(JUItemAdjustUtility.GetHand(animator, isRightHand), handItems));
            }

            EditorGUI.EndDisabledGroup();
        }

        private void DrawHandItemsEdit()
        {
            Transform pivot = handEditSession.Pivot;

            EditorGUILayout.LabelField("Move, rotate or scale the pivot with the Scene view tools, or type exact values.", EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);

            EditorGUI.BeginChangeCheck();
            Vector3 localPosition = EditorGUILayout.Vector3Field("Position", pivot.localPosition, JUWizardStyles.Flexible);
            Vector3 localEulerAngles = EditorGUILayout.Vector3Field("Rotation", pivot.localEulerAngles, JUWizardStyles.Flexible);
            Vector3 localScale = EditorGUILayout.Vector3Field("Scale", pivot.localScale, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck())
            {
                handEditSession.SetPivotLocalPose(localPosition, localEulerAngles, localScale);
            }

            GUILayout.Space(4);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel("Align All Items With Axis");

            if (GUILayout.Button("X", EditorStyles.miniButtonLeft, JUWizardStyles.Flexible)) RunAndExitGUI(() => handEditSession.AlignItems(0));
            if (GUILayout.Button("Y", EditorStyles.miniButtonMid, JUWizardStyles.Flexible)) RunAndExitGUI(() => handEditSession.AlignItems(1));
            if (GUILayout.Button("Z", EditorStyles.miniButtonRight, JUWizardStyles.Flexible)) RunAndExitGUI(() => handEditSession.AlignItems(2));

            EditorGUILayout.EndHorizontal();
            GUILayout.Space(6);
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Apply", JUWizardStyles.Flexible)) RunAndExitGUI(ApplyHandItemsEdit);
            if (GUILayout.Button("Cancel", JUWizardStyles.Flexible)) RunAndExitGUI(handEditSession.Cancel);

            EditorGUILayout.EndHorizontal();
        }

        private void DrawHandItems(List<JUHoldableItem> handItems)
        {
            if (handItems.Count == 0)
            {
                JUWizardStyles.DrawNotice("No holdable items in this hand.", MessageType.Info);
                return;
            }

            EditorGUI.BeginDisabledGroup(handEditSession.IsEditing);

            foreach (JUHoldableItem item in handItems)
            {
                EditorGUILayout.BeginHorizontal();

                EditorGUI.BeginDisabledGroup(true);
                EditorGUILayout.ObjectField(item, typeof(JUHoldableItem), true, JUWizardStyles.Flexible);
                EditorGUI.EndDisabledGroup();

                if (GUILayout.Button("Adjust", GUILayout.Width(60)))
                {
                    RunAndExitGUI(() => adjustSession.Begin(character, item));
                }

                EditorGUILayout.EndHorizontal();
            }

            EditorGUI.EndDisabledGroup();
        }

        private void DrawAdjustingItem()
        {
            Transform itemTransform = adjustSession.AdjustingItem.transform;

            JUWizardStyles.DrawSectionHeader($"Adjusting {itemTransform.name}");
            EditorGUILayout.LabelField("Other items are hidden until you finish.", EditorStyles.wordWrappedMiniLabel, JUWizardStyles.Flexible);

            EditorGUI.BeginChangeCheck();
            Vector3 localPosition = EditorGUILayout.Vector3Field("Local Position", itemTransform.localPosition, JUWizardStyles.Flexible);
            Vector3 localEulerAngles = EditorGUILayout.Vector3Field("Local Rotation", itemTransform.localEulerAngles, JUWizardStyles.Flexible);
            Vector3 localScale = EditorGUILayout.Vector3Field("Local Scale", itemTransform.localScale, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(itemTransform, "Adjust Item");
                itemTransform.localPosition = localPosition;
                itemTransform.localEulerAngles = localEulerAngles;
                itemTransform.localScale = localScale;
            }

            GUILayout.Space(8);
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Finish", JUWizardStyles.Flexible)) RunAndExitGUI(FinishItemAdjust);
            if (GUILayout.Button("Cancel", JUWizardStyles.Flexible)) RunAndExitGUI(adjustSession.Cancel);

            EditorGUILayout.EndHorizontal();
        }

        private void DrawAlignmentSaveOptions()
        {
            JUWizardStyles.DrawSectionHeader("Save Alignment");
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(loadedProfile == null);

            GUIContent saveContent = JUWizardIcons.Content(JUWizardIcons.SaveProfile, "Save in Profile", "Writes the new item positions into the selected profile.");
            if (GUILayout.Button(saveContent, JUWizardStyles.Flexible)) RunAndExitGUI(() => SaveAlignmentToProfile(isNewProfile: false));

            EditorGUI.EndDisabledGroup();

            GUIContent saveAsNewContent = JUWizardIcons.Content(JUWizardIcons.SaveAsNewProfile, "Save as New Profile", "Creates a new profile with the new item positions.");
            if (GUILayout.Button(saveAsNewContent, JUWizardStyles.Flexible)) RunAndExitGUI(() => SaveAlignmentToProfile(isNewProfile: true));

            EditorGUILayout.EndHorizontal();
        }

        private void SaveAlignmentToProfile(bool isNewProfile)
        {
            FinishAlignmentSessions();

            JUProfileReport report = new JUProfileReport();
            List<JUItemEntry> items = JUItemProfileUtility.CaptureItems(character, report.Warnings);

            if (items.Count == 0)
            {
                report.Warnings.Add($"No items were found on '{character.name}'.");
                ShowReport("Alignment not saved", report);
                return;
            }

            Undo.RecordObject(ActiveProfile, "Save Item Alignment");
            ActiveProfile.Items = items;
            RefreshUnsavedState();

            bool isSaved = isNewProfile ? SaveProfileAsNew() : SaveProfile();
            if (isSaved) hasAlignmentChanges = false;
        }

        private void ApplyHandItemsEdit()
        {
            if (handEditSession.Apply()) hasAlignmentChanges = true;
        }

        private void FinishItemAdjust()
        {
            if (adjustSession.Finish()) hasAlignmentChanges = true;
        }

        private void FinishAlignmentSessions()
        {
            if (handEditSession.Apply()) hasAlignmentChanges = true;
            if (adjustSession.Finish()) hasAlignmentChanges = true;
        }
        #endregion

        #region AI NPC SETUP TAB
        private void DrawAINPCSetupTab()
        {
            JUWizardStyles.DrawSectionHeader("AI Profile Settings");
            DrawModuleList(JUModuleCategory.AI);
        }
        #endregion

        #region PROFILE MANAGEMENT
        private void LoadWorkingProfile()
        {
            if (workingProfile != null) DestroyImmediate(workingProfile);

            if (loadedProfile != null)
            {
                workingProfile = Instantiate(loadedProfile);
                workingProfile.name = loadedProfile.name;
                savedProfileJson = JsonUtility.ToJson(loadedProfile);
            }
            else
            {
                workingProfile = CreateInstance<JUCharacterSetupProfile>();
                workingProfile.ResetToDefaults();
                savedProfileJson = null;
            }

            // Not Editable would lock the property fields.
            workingProfile.hideFlags = HideFlags.HideAndDontSave & ~HideFlags.NotEditable;

            int updatedVariableCount = workingProfile.UpdateDefaultVariables();
            RefreshUnsavedState();

            if (updatedVariableCount > 0 && loadedProfile != null)
            {
                resultMessage = $"{updatedVariableCount} variable(s) of '{loadedProfile.name}' were updated to match the current scripts. Save the profile to keep them.";
                resultMessageType = MessageType.Info;
            }
        }

        private void SwitchProfile(JUCharacterSetupProfile selectedProfile)
        {
            if (selectedProfile == loadedProfile) return;

            RefreshUnsavedState();

            if (hasUnsavedProfileChanges)
            {
                string message = $"The unsaved changes of '{loadedProfile.name}' will be lost. Do you want to continue?";
                if (!EditorUtility.DisplayDialog("Unsaved Profile Changes", message, "Continue", "Cancel")) return;
            }

            loadedProfile = selectedProfile;
            resultMessage = null;
            LoadWorkingProfile();
        }

        private void ReloadProfileIfChangedOutside()
        {
            if (loadedProfile == null || hasUnsavedProfileChanges || workingProfile == null) return;

            if (JsonUtility.ToJson(loadedProfile) != savedProfileJson) LoadWorkingProfile();
        }

        private void RefreshUnsavedState()
        {
            hasUnsavedProfileChanges = loadedProfile != null && workingProfile != null && JsonUtility.ToJson(workingProfile) != savedProfileJson;
        }

        private void ApplyPreset(Action<JUCharacterSetupProfile> applyPreset)
        {
            Undo.RecordObject(ActiveProfile, "Apply Preset");
            applyPreset(ActiveProfile);
            RefreshUnsavedState();
        }

        private void ResetActiveProfile()
        {
            if (!EditorUtility.DisplayDialog("Reset To Defaults", "Reset every module and remove the saved items and weapon positions from this profile?", "Reset", "Cancel")) return;

            Undo.RecordObject(ActiveProfile, "Reset Character Setup Profile");
            ActiveProfile.ResetToDefaults();
            RefreshUnsavedState();
        }

        private void ReadSettingsFromCharacter()
        {
            Undo.RecordObject(ActiveProfile, "Read Settings From Character");
            JUProfileReport report = CaptureCharacter(ActiveProfile);
            RefreshUnsavedState();

            ShowReport("Settings read from character", report);
        }

        private bool SaveProfile()
        {
            if (loadedProfile == null) return false;

            string message = $"The previous configuration of '{loadedProfile.name}' will be lost and replaced by the new one. Do you want to continue?";
            if (!EditorUtility.DisplayDialog("Save Profile", message, "Save", "Cancel")) return false;

            WriteWorkingProfileInto(loadedProfile);
            ShowMessage($"'{loadedProfile.name}' saved.", MessageType.Info);

            return true;
        }

        private bool SaveProfileAsNew()
        {
            string defaultName = character != null ? character.name + " Profile" : "Character Setup Profile";
            string profilesFolder = JUWizardProfileSession.GetProfilesFolder(ActiveProfile, "Default Profiles");
            string assetPath = EditorUtility.SaveFilePanelInProject("Save as New Profile", defaultName, "asset", "Choose where to save the profile.", profilesFolder);

            if (string.IsNullOrEmpty(assetPath)) return false;

            JUCharacterSetupProfile newProfile = Instantiate(ActiveProfile);
            newProfile.hideFlags = HideFlags.None;

            AssetDatabase.CreateAsset(newProfile, assetPath);
            AssetDatabase.SaveAssets();

            loadedProfile = newProfile;
            workingProfile.name = newProfile.name;
            savedProfileJson = JsonUtility.ToJson(newProfile);
            RefreshUnsavedState();

            EditorGUIUtility.PingObject(newProfile);
            ShowMessage($"'{newProfile.name}' created.", MessageType.Info);

            return true;
        }

        private void WriteWorkingProfileInto(JUCharacterSetupProfile targetProfile)
        {
            string targetName = targetProfile.name;
            HideFlags targetHideFlags = targetProfile.hideFlags;

            Undo.RecordObject(targetProfile, "Save Profile");
            EditorUtility.CopySerialized(workingProfile, targetProfile);

            targetProfile.name = targetName;
            targetProfile.hideFlags = targetHideFlags;

            EditorUtility.SetDirty(targetProfile);
            AssetDatabase.SaveAssets();

            savedProfileJson = JsonUtility.ToJson(targetProfile);
            RefreshUnsavedState();
        }

        private void AskToSaveBeforeClosing()
        {
            if (!hasUnsavedProfileChanges || loadedProfile == null || workingProfile == null) return;

            string message = $"Save the changes made to '{loadedProfile.name}'?";
            if (EditorUtility.DisplayDialog("Unsaved Profile Changes", message, "Save", "Discard")) WriteWorkingProfileInto(loadedProfile);
        }

        private JUProfileReport CaptureCharacter(JUCharacterSetupProfile profile)
        {
            JUProfileReport report = CaptureCharacterStructure(profile);
            JUProfileReport settingsReport = JUCharacterProfileSerializer.CaptureProfile(character, profile);

            report.CapturedComponentCount = settingsReport.CapturedComponentCount;
            report.Warnings.AddRange(settingsReport.Warnings);

            return report;
        }

        private JUProfileReport CaptureCharacterStructure(JUCharacterSetupProfile profile)
        {
            JUProfileReport report = new JUProfileReport();

            profile.Items = JUItemProfileUtility.CaptureItems(character, report.Warnings);
            report.ItemCount = profile.Items.Count;
            JUAimRotationCenterUtility.Capture(character, profile.AimRotationCenter, report.Warnings);

            return report;
        }
        #endregion

        #region CHARACTER ACTIONS
        private void ExecuteSetup()
        {
            JUCharacterSetupProfile profile = ActiveProfile;
            string controllerType = JUModuleCatalog.CharacterControllerType;

            float moveSpeed = profile.GetFloat(controllerType, "Speed", 3);
            float rotationSpeed = profile.GetFloat(controllerType, "RotationSpeed", 3);
            float stoppingSpeed = profile.GetFloat(controllerType, "StoppingSpeed", 2);
            bool useCurvedMovement = profile.GetBool(controllerType, "CurvedMovement", true);
            bool useLerpRotation = profile.GetBool(controllerType, "LerpRotation", true);
            bool useRootMotion = profile.GetBool(controllerType, "RootMotion", false);

            int undoGroup = BeginUndoGroup("Setup Character");
            Selection.activeGameObject = character;

            JUTPSQuickSetup.SetupCharacterController(
                character,
                moveSpeed,
                rotationSpeed,
                stoppingSpeed,
                useCurvedMovement,
                useLerpRotation,
                useRootMotion,
                profile.IsModuleEnabled(JUModuleCatalog.FootPlacementType),
                profile.IsModuleEnabled(JUModuleCatalog.FootstepType),
                profile.IsModuleEnabled(JUModuleCatalog.DrivingAnimationType),
                profile.IsModuleEnabled(JUModuleCatalog.BodyLeanType),
                profile.IsModuleEnabled(JUModuleCatalog.RagdollType),
                profile.IsModuleEnabled(JUModuleCatalog.InventoryType)
            );

            if (profile.SetupHitboxes) JUTPSQuickSetup.SetupHitBoxes();

            AddAIControllers(profile);
            JUProfileReport report = JUCharacterProfileSerializer.ApplyProfile(character, profile);
            LinkAimControllSwitcher();
            JUAimRotationCenterUtility.Rebuild(character, profile.AimRotationCenter, report.Warnings);

            Undo.CollapseUndoOperations(undoGroup);

            if (profile.IsModuleEnabled(JUModuleCatalog.RagdollType))
            {
                JURagdollWizardUtility.Open(character, report.Warnings);
            }

            ShowReport("Character set up", report);
        }

        private void ApplyProfileToCharacter(JUModuleCategory? category)
        {
            int undoGroup = BeginUndoGroup("Apply Character Setup Profile");
            Selection.activeGameObject = character;

            AddAIControllers(ActiveProfile);
            JUProfileReport report = JUCharacterProfileSerializer.ApplyProfile(character, ActiveProfile, category);
            LinkAimControllSwitcher();

            Undo.CollapseUndoOperations(undoGroup);
            ShowReport("Profile applied", report);
        }

        private void SetupHitboxesOnCharacter()
        {
            int undoGroup = BeginUndoGroup("Setup Hitboxes");
            Selection.activeGameObject = character;

            JUTPSQuickSetup.SetupHitBoxes();

            Undo.CollapseUndoOperations(undoGroup);
            ShowReport("Hitboxes set up", new JUProfileReport());
        }

        private void RebuildAimRotationCenter()
        {
            int undoGroup = BeginUndoGroup("Rebuild Weapon Aim Rotation Center");

            JUProfileReport report = new JUProfileReport();
            JUAimRotationCenterUtility.Rebuild(character, ActiveProfile.AimRotationCenter, report.Warnings);

            Undo.CollapseUndoOperations(undoGroup);
            ShowReport("Weapon Aim Rotation Center rebuilt", report);
        }

        private void AddAIControllers(JUCharacterSetupProfile profile)
        {
            if (profile.IsModuleEnabled(JUModuleCatalog.ZombieAIType) && !JUCharacterProfileSerializer.HasComponent(character, JUModuleCatalog.ZombieAIType))
            {
                JUTPSQuickSetup.AddZombieAI();
            }

            if (profile.IsModuleEnabled(JUModuleCatalog.PatrolAIType) && !JUCharacterProfileSerializer.HasComponent(character, JUModuleCatalog.PatrolAIType))
            {
                JUTPSQuickSetup.AddPatrolAI();
            }
        }

        private void LinkAimControllSwitcher()
        {
            Component switcher = GetCharacterComponent(JUModuleCatalog.AimControllSwitcherType);
            if (switcher == null) return;

            SerializedObject serializedSwitcher = new SerializedObject(switcher);
            LinkReference(serializedSwitcher, "MouseLooker", GetCharacterComponent(JUModuleCatalog.AimOnMousePositionType));
            LinkReference(serializedSwitcher, "JoystickLooker", GetCharacterComponent(JUModuleCatalog.AimOnRightJoystickType));
            serializedSwitcher.ApplyModifiedProperties();
        }

        private static void LinkReference(SerializedObject serializedObject, string propertyPath, Component reference)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyPath);
            if (property != null && property.objectReferenceValue == null) property.objectReferenceValue = reference;
        }

        private Component GetCharacterComponent(string componentTypeName)
        {
            Type componentType = JUCharacterProfileSerializer.ResolveComponentType(componentTypeName);
            return componentType != null ? character.GetComponent(componentType) : null;
        }

        private void ReadItemsFromCharacter()
        {
            JUProfileReport report = new JUProfileReport();
            List<JUItemEntry> items = JUItemProfileUtility.CaptureItems(character, report.Warnings);

            if (items.Count == 0)
            {
                report.Warnings.Add($"No items were found on '{character.name}', so the profile items were kept.");
                ShowReport("Items not read", report);
                return;
            }

            Undo.RecordObject(ActiveProfile, "Read Items From Character");
            ActiveProfile.Items = items;
            report.ItemCount = items.Count;
            RefreshUnsavedState();

            ShowReport("Items read from character", report);
        }

        private void LoadItemsIntoCharacter()
        {
            int undoGroup = BeginUndoGroup("Load Items");

            if (!HasController) ExecuteSetup();

            JUProfileReport report = new JUProfileReport();
            rootItemNames.Clear();
            report.ItemCount = JUItemProfileUtility.LoadItems(character, ActiveProfile, rootItemNames, report.Warnings);

            Undo.CollapseUndoOperations(undoGroup);
            ShowReport("Items loaded", report);
        }
        #endregion

        #region UTILITIES
        private static int BeginUndoGroup(string groupName)
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(groupName);
            return Undo.GetCurrentGroup();
        }

        private void ShowMessage(string message, MessageType type)
        {
            resultMessage = message;
            resultMessageType = type;
        }

        private void ShowReport(string action, JUProfileReport report)
        {
            List<string> summary = new List<string>();

            if (report.AppliedComponentCount > 0) summary.Add($"{report.AppliedComponentCount} component(s) applied");
            if (report.AddedComponentCount > 0) summary.Add($"{report.AddedComponentCount} added");
            if (report.CapturedComponentCount > 0) summary.Add($"{report.CapturedComponentCount} component(s) read");
            if (report.ItemCount > 0) summary.Add($"{report.ItemCount} item(s)");

            resultMessage = summary.Count > 0 ? $"{action}: {string.Join(", ", summary)}." : $"{action}.";

            if (report.Warnings.Count > 0)
            {
                resultMessage += "\n" + string.Join("\n", report.Warnings);
            }

            resultMessageType = report.Warnings.Count > 0 ? MessageType.Warning : MessageType.Info;
            Debug.Log($"[JU Wizard] {resultMessage}");
        }

        private void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) FinishAlignmentSessions();
        }

        private void OnSceneSaving(Scene scene, string path)
        {
            FinishAlignmentSessions();
        }

        private void OnUndoRedoPerformed()
        {
            RefreshUnsavedState();
            Repaint();
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            handEditSession.SyncItemsWithPivot();
        }
        #endregion
    }
}

#endif
