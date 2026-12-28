#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JUTPSEditor
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public abstract partial class JUSetupWizardCore : EditorWindow
    {
        private const float MinSidebarWidth = 120;
        private const float MaxSidebarWidth = 160;

        private static readonly Vector2 IconSize = new Vector2(16, 16);

        protected static readonly GUIContent RemoveDisabledScriptsContent = new GUIContent("Remove Disabled Scripts", "When the profile is applied, the scripts disabled in it are removed from the object.");

        [SerializeField] private int currentTab;
        [SerializeField] private JUWizardProfileSession profileSession = new JUWizardProfileSession();
        [SerializeField] private bool isEditingVariables;
        [SerializeField] private bool isRemovingDisabledScripts;

        [SerializeField] private string resultMessage;
        [SerializeField] private MessageType resultMessageType;

        private Vector2 scrollPosition;
        private bool isWindowVisible = true;

        protected abstract string WizardTitle { get; }
        protected abstract string WizardDescription { get; }
        protected abstract string[] TabNames { get; }
        protected abstract string[] TabIcons { get; }
        protected abstract string DefaultProfileName { get; }
        protected abstract string ProfilesFolderName { get; }

        protected int CurrentTab => currentTab;
        protected JUWizardProfileSession ProfileSession => profileSession;
        protected bool IsRemovingDisabledScripts
        {
            get => isRemovingDisabledScripts;
            set => isRemovingDisabledScripts = value;
        }

        protected ScriptableObject WorkingProfile
        {
            get
            {
                if (!profileSession.HasWorkingProfile) LoadWorkingProfile();
                return profileSession.GetWorkingProfile<ScriptableObject>();
            }
        }

        protected virtual void OnEnable()
        {
            Undo.undoRedoPerformed += OnUndoRedoPerformed;
            SceneView.duringSceneGui += DrawSceneGUI;
        }

        protected virtual void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedoPerformed;
            SceneView.duringSceneGui -= DrawSceneGUI;
        }

        protected void OnDestroy()
        {
            profileSession.AskToSaveBeforeClosing();
            profileSession.Dispose();
        }

        protected void OnFocus()
        {
            if (profileSession.ReloadIfChangedOutside(CreateDefaultProfile)) OnProfileLoaded();
        }

        protected void OnBecameVisible()
        {
            isWindowVisible = true;
            SceneView.RepaintAll();
        }

        protected void OnBecameInvisible()
        {
            isWindowVisible = false;
            OnWindowHidden();
            SceneView.RepaintAll();
        }

        protected void OnGUI()
        {
            EditorGUIUtility.SetIconSize(IconSize);

            try
            {
                DrawWindow();
            }
            catch (ExitGUIException)
            {
                profileSession.RefreshUnsavedState();
                throw;
            }
            finally
            {
                EditorGUIUtility.SetIconSize(Vector2.zero);
            }
        }

        protected abstract ScriptableObject CreateDefaultProfile();
        protected abstract int UpdateDefaultVariables();
        protected abstract void DrawSelection();
        protected abstract void DrawCurrentTab();
        protected abstract void DrawFooterContent();

        protected virtual void OnWorkingProfileChanged() { }
        protected virtual void OnTabChanged() { }
        protected virtual void OnWindowHidden() { }
        protected virtual void OnSceneGUI(SceneView sceneView) { }

        #region LAYOUT
        private void DrawWindow()
        {
            float sidebarWidth = Mathf.Clamp(position.width * 0.27f, MinSidebarWidth, MaxSidebarWidth);
            EditorGUIUtility.labelWidth = Mathf.Clamp((position.width - sidebarWidth) * 0.38f, 110, 170);

            JUWizardStyles.DrawHeader(WizardTitle, WizardDescription);

            EditorGUILayout.BeginHorizontal();
            DrawSidebar(sidebarWidth);

            EditorGUILayout.BeginVertical();
            GUILayout.Space(6);
            DrawSelection();
            GUILayout.Space(6);

            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none, GUILayout.ExpandHeight(true));
            EditorGUILayout.BeginVertical(JUWizardStyles.Panel);
            EditorGUI.BeginChangeCheck();

            DrawCurrentTab();

            if (EditorGUI.EndChangeCheck()) profileSession.RefreshUnsavedState();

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

            for (int tab = 0; tab < TabNames.Length; tab++)
            {
                bool isSelected = GUILayout.Toggle(currentTab == tab, JUWizardIcons.Content(TabIcons[tab], TabNames[tab]), JUWizardStyles.SideTab);

                if (isSelected && currentTab != tab) RunAndExitGUI(() => SelectTab(tab));
            }

            EditorGUILayout.EndVertical();
        }

        private void SelectTab(int tab)
        {
            resultMessage = null;
            currentTab = tab;

            OnTabChanged();
            SceneView.RepaintAll();
        }

        private void DrawFooter()
        {
            JUWizardStyles.DrawSeparator();
            EditorGUILayout.BeginVertical(JUWizardStyles.Footer);

            if (!string.IsNullOrEmpty(resultMessage))
            {
                JUWizardStyles.DrawNotice(resultMessage, resultMessageType);
            }

            DrawFooterContent();

            EditorGUILayout.EndVertical();
        }

        protected void DrawFooterButton(string label, string waitingLabel, Action onClick)
        {
            bool isReady = waitingLabel == null;

            EditorGUI.BeginDisabledGroup(!isReady);

            if (GUILayout.Button(isReady ? label : waitingLabel, GUILayout.Height(30), GUILayout.MinWidth(0)))
            {
                RunAndExitGUI(onClick);
            }

            EditorGUI.EndDisabledGroup();
        }

        protected void RunAndExitGUI(Action action)
        {
            action();
            Repaint();
            GUIUtility.ExitGUI();
        }
        #endregion

        #region PROFILE OPTIONS
        protected void DrawProfileField<T>() where T : ScriptableObject
        {
            EditorGUI.BeginChangeCheck();
            T selectedProfile = (T)EditorGUILayout.ObjectField("Profile", profileSession.LoadedProfile as T, typeof(T), false, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck()) RunAndExitGUI(() => SwitchProfile(selectedProfile));
        }

        protected void DrawProfileOptions(GUIContent readContent, bool canRead, Action readSettings, string resetTooltip, Action resetProfile)
        {
            JUWizardStyles.DrawSectionHeader(profileSession.HasUnsavedChanges ? "Profile Options  (unsaved changes)" : "Profile Options");

            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(!canRead);

            if (GUILayout.Button(readContent, JUWizardStyles.Flexible)) RunAndExitGUI(readSettings);

            EditorGUI.EndDisabledGroup();

            GUIContent resetContent = JUWizardIcons.Content(JUWizardIcons.ResetToDefaults, "Reset To Defaults", resetTooltip);
            if (GUILayout.Button(resetContent, JUWizardStyles.Flexible)) RunAndExitGUI(resetProfile);

            EditorGUILayout.EndHorizontal();
            DrawSaveButtons("Save Profile", "Writes the changes into the selected profile.", "Creates a new profile file with the current settings.", () => SaveProfile(), () => SaveProfileAsNew(), !profileSession.HasUnsavedChanges);
        }

        protected void DrawSaveButtons(string saveLabel, string saveTooltip, string saveAsNewTooltip, Action save, Action saveAsNew, bool hasNothingToSave)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(profileSession.LoadedProfile == null || hasNothingToSave);

            GUIContent saveContent = JUWizardIcons.Content(JUWizardIcons.SaveProfile, saveLabel, saveTooltip);
            if (GUILayout.Button(saveContent, JUWizardStyles.Flexible)) RunAndExitGUI(save);

            EditorGUI.EndDisabledGroup();

            GUIContent saveAsNewContent = JUWizardIcons.Content(JUWizardIcons.SaveAsNewProfile, "Save as New Profile", saveAsNewTooltip);
            if (GUILayout.Button(saveAsNewContent, JUWizardStyles.Flexible)) RunAndExitGUI(saveAsNew);

            EditorGUILayout.EndHorizontal();
        }

        protected void DrawModuleList(Object profile, List<JUComponentModule> modules, JUModuleCategory category, Action drawMissingDefaultScripts)
        {
            EditorGUILayout.BeginHorizontal();
            isRemovingDisabledScripts = EditorGUILayout.ToggleLeft(RemoveDisabledScriptsContent, isRemovingDisabledScripts, EditorStyles.miniLabel, GUILayout.Width(150));

            GUILayout.FlexibleSpace();
            bool isEditing = GUILayout.Toggle(isEditingVariables, JUWizardIcons.Content(JUWizardIcons.EditVariables, "Edit Variables", "Add or remove scripts and variables."), EditorStyles.miniButton);
            EditorGUILayout.EndHorizontal();

            if (isEditing != isEditingVariables) RunAndExitGUI(() => isEditingVariables = isEditing);

            JUModuleDrawer.DrawModules(profile, modules, category, isEditingVariables);

            if (isEditingVariables)
            {
                JUModuleDrawer.DrawAddScript(profile, modules, category);
            }

            drawMissingDefaultScripts();
        }
        #endregion

        #region PROFILE MANAGEMENT
        private void LoadWorkingProfile()
        {
            profileSession.Load(CreateDefaultProfile);
            OnProfileLoaded();
        }

        private void OnProfileLoaded()
        {
            int updatedVariableCount = UpdateDefaultVariables();
            profileSession.RefreshUnsavedState();
            OnWorkingProfileChanged();

            if (updatedVariableCount > 0 && profileSession.LoadedProfile != null)
            {
                ShowMessage($"{updatedVariableCount} variable(s) of '{profileSession.LoadedProfile.name}' were updated to match the current scripts. Save the profile to keep them.", MessageType.Info);
            }
        }

        private void SwitchProfile(ScriptableObject selectedProfile)
        {
            if (!profileSession.Switch(selectedProfile, CreateDefaultProfile)) return;

            resultMessage = null;
            OnProfileLoaded();
        }

        protected void EditProfile(string undoName, Action edit)
        {
            Undo.RecordObject(WorkingProfile, undoName);
            edit();
            profileSession.RefreshUnsavedState();
        }

        protected bool SaveProfile()
        {
            if (!profileSession.Save()) return false;

            ShowMessage($"'{profileSession.LoadedProfile.name}' saved.", MessageType.Info);
            return true;
        }

        protected bool SaveProfileAsNew()
        {
            if (!profileSession.SaveAsNew(DefaultProfileName, ProfilesFolderName)) return false;

            ShowMessage($"'{profileSession.LoadedProfile.name}' created.", MessageType.Info);
            return true;
        }
        #endregion

        #region SELECTION
        protected GameObject OpenSelectedObject(GameObject selectedObject, string modelHint)
        {
            if (selectedObject == null || !EditorUtility.IsPersistent(selectedObject)) return selectedObject;

            if (PrefabUtility.GetPrefabAssetType(selectedObject) == PrefabAssetType.Model)
            {
                ShowMessage($"'{selectedObject.name}' is a model. Drag it into the scene first.{modelHint}", MessageType.Warning);
                return null;
            }

            PrefabStage prefabStage = PrefabStageUtility.OpenPrefab(AssetDatabase.GetAssetPath(selectedObject));
            return prefabStage != null ? prefabStage.prefabContentsRoot : null;
        }
        #endregion

        #region MESSAGES
        protected void ShowMessage(string message, MessageType type)
        {
            resultMessage = message;
            resultMessageType = type;
        }

        protected void ClearMessage()
        {
            resultMessage = null;
        }

        protected void ShowReport(string action, JUProfileReport report)
        {
            List<string> summary = new List<string>();

            if (report.AppliedComponentCount > 0) summary.Add($"{report.AppliedComponentCount} component(s) applied");
            if (report.AddedComponentCount > 0) summary.Add($"{report.AddedComponentCount} added");
            if (report.RemovedComponentCount > 0) summary.Add($"{report.RemovedComponentCount} removed");
            if (report.CapturedComponentCount > 0) summary.Add($"{report.CapturedComponentCount} component(s) read");
            if (report.ItemCount > 0) summary.Add($"{report.ItemCount} item(s)");

            resultMessage = summary.Count > 0 ? $"{action}: {string.Join(", ", summary)}." : $"{action}.";

            if (report.Warnings.Count > 0)
            {
                resultMessage += "\n" + string.Join("\n", report.Warnings);
            }

            resultMessageType = report.Warnings.Count > 0 ? MessageType.Warning : MessageType.Info;
        }
        #endregion

        #region UTILITIES
        protected static int BeginUndoGroup(string groupName)
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(groupName);
            return Undo.GetCurrentGroup();
        }

        private void DrawSceneGUI(SceneView sceneView)
        {
            if (isWindowVisible) OnSceneGUI(sceneView);
        }

        private void OnUndoRedoPerformed()
        {
            profileSession.RefreshUnsavedState();
            Repaint();
        }
        #endregion
    }
}

#endif
