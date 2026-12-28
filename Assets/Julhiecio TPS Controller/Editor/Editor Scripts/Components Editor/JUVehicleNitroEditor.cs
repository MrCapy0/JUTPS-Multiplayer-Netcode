#if UNITY_EDITOR

using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUVehicleNitro))]
    public class JUVehicleNitroEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float SectionSpace = 6;

        private bool isSettingsOpen;
        private bool isReloadOpen;
        private bool isEventsOpen;
        private bool isStatesOpen;

        private JUVehicleNitro Nitro => (JUVehicleNitro)target;

        private void OnEnable()
        {
            isSettingsOpen = LoadTabState(nameof(isSettingsOpen), true);
            isReloadOpen = LoadTabState(nameof(isReloadOpen));
            isEventsOpen = LoadTabState(nameof(isEventsOpen));
            isStatesOpen = LoadTabState(nameof(isStatesOpen));
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isSettingsOpen), isSettingsOpen);
            SaveTabState(nameof(isReloadOpen), isReloadOpen);
            SaveTabState(nameof(isEventsOpen), isEventsOpen);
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
            CustomEditorUtilities.JUTPSTitle("Nitro");
            DrawMissingReferences();
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            isSettingsOpen = GUILayout.Toggle(isSettingsOpen, JUWizardIcons.Content("SettingsIcon", "Settings"), tabStyle);
            DrawSettings();

            isReloadOpen = GUILayout.Toggle(isReloadOpen, JUWizardIcons.Content("Refresh", "Reload"), tabStyle);
            DrawReload();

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

        private void DrawMissingReferences()
        {
            if (Nitro.GetComponent<JUWheeledVehicle>() == null)
            {
                GUILayout.Label("There is no vehicle on this object, the nitro won't work.", CustomEditorStyles.WarningStyle());
            }
        }

        #region SETTINGS
        private void DrawSettings()
        {
            if (!isSettingsOpen) return;

            DrawProperty(nameof(JUVehicleNitro.NitroEnabled));
            DrawProperty(nameof(JUVehicleNitro.UseOnlyGrounded));
            DrawProperty(nameof(JUVehicleNitro.UseDefaultControls));

            GUILayout.Space(SectionSpace);
            DrawProperty(nameof(JUVehicleNitro.ApplyForceMode));
            DrawNitroSetting(nameof(JUVehicleNitro.NitroSettings.Force));
            DrawNitroSetting(nameof(JUVehicleNitro.NitroSettings.ForceMultiplier));

            GUILayout.Space(SectionSpace);
            DrawNitroSetting(nameof(JUVehicleNitro.NitroSettings.UseSpeed));
            DrawNitroSetting(nameof(JUVehicleNitro.NitroSettings.MinAmountToUse));
            GUILayout.Space(SectionSpace);
        }

        private void DrawReload()
        {
            if (!isReloadOpen) return;

            SerializedProperty automaticReload = DrawNitroSetting(nameof(JUVehicleNitro.NitroSettings.AutomaticReload));

            EditorGUI.BeginDisabledGroup(!automaticReload.boolValue);
            DrawNitroSetting(nameof(JUVehicleNitro.NitroSettings.StartReloadDelay));
            DrawNitroSetting(nameof(JUVehicleNitro.NitroSettings.ReloadTime));
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }

        private void DrawEvents()
        {
            if (!isEventsOpen) return;

            DrawProperty(nameof(JUVehicleNitro.OnSetActiveNitro));
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region STATES
        private void DrawStates()
        {
            if (!isStatesOpen) return;

            EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(), Nitro.CurrentNitroAmount, $"Nitro {Nitro.CurrentNitroAmount * 100:0}%");

            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.Toggle("Is Using Nitro", Nitro.IsUsingNitro);
            EditorGUILayout.Toggle("Is Reloading Nitro", Nitro.IsReloadingNitro);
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

        private SerializedProperty DrawNitroSetting(string settingName)
        {
            return DrawProperty($"{nameof(JUVehicleNitro.Settings)}.{settingName}");
        }

        private static bool LoadTabState(string tabName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool($"{nameof(JUVehicleNitroEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(JUVehicleNitroEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif
