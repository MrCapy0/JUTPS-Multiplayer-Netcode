#if UNITY_EDITOR

using JUTPS.ActionScripts;
using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(DriveVehicles))]
    public class DriveVehiclesEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float SectionSpace = 6;

        private bool isSettingsOpen;
        private bool isEventsOpen;
        private bool isStatesOpen;

        private DriveVehicles DriveAbility => (DriveVehicles)target;

        private void OnEnable()
        {
            isSettingsOpen = LoadTabState(nameof(isSettingsOpen), true);
            isEventsOpen = LoadTabState(nameof(isEventsOpen));
            isStatesOpen = LoadTabState(nameof(isStatesOpen));
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isSettingsOpen), isSettingsOpen);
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
            CustomEditorUtilities.JUTPSTitle("Drive Vehicles");
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            isSettingsOpen = GUILayout.Toggle(isSettingsOpen, JUWizardIcons.Content("SettingsIcon", "Settings"), tabStyle);
            DrawSettings();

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

            DrawProperty("_startVehicle");
            DrawProperty(nameof(DriveVehicles.DisableCharacterOnEnter));
            DrawProperty(nameof(DriveVehicles.DelayToReenableAction));

            GUILayout.Space(SectionSpace);
            SerializedProperty exitVehiclesEnabled = DrawProperty(nameof(DriveVehicles.ExitVehiclesEnabled));

            EditorGUI.BeginDisabledGroup(!exitVehiclesEnabled.boolValue);
            DrawProperty(nameof(DriveVehicles.MaxVehicleSpeedToExit));
            EditorGUI.EndDisabledGroup();

            DrawProperty(nameof(DriveVehicles.GroundLayer));
            GUILayout.Space(SectionSpace);
        }

        private void DrawEvents()
        {
            if (!isEventsOpen) return;

            DrawProperty(nameof(DriveVehicles.OnEnterVehicle));
            DrawProperty(nameof(DriveVehicles.OnExitVehicle));
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region STATES
        private void DrawStates()
        {
            if (!isStatesOpen) return;

            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.Toggle("Is Driving", DriveAbility.IsDriving);
            EditorGUILayout.Toggle("Is Character Entering", DriveAbility.IsCharacterEntering);
            EditorGUILayout.Toggle("Is Character Exiting", DriveAbility.IsCharacterExiting);
            EditorGUILayout.ObjectField("Current Vehicle", DriveAbility.CurrentVehicle, typeof(JUVehicle), true);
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
            return EditorPrefs.GetBool($"{nameof(DriveVehiclesEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(DriveVehiclesEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif
