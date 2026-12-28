#if UNITY_EDITOR

using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    public abstract class JUVehicleDashboardCoreEditor : Editor
    {
        protected const float SectionSpace = 6;

        private const float TabIconSize = 16;

        private bool isDashboardOpen;
        private bool isRPMBarOpen;

        protected abstract string Title { get; }

        protected virtual void OnEnable()
        {
            isDashboardOpen = LoadTabState(nameof(isDashboardOpen), true);
            isRPMBarOpen = LoadTabState(nameof(isRPMBarOpen));
        }

        protected virtual void OnDisable()
        {
            SaveTabState(nameof(isDashboardOpen), isDashboardOpen);
            SaveTabState(nameof(isRPMBarOpen), isRPMBarOpen);
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle tabStyle = CustomEditorStyles.Toolbar();
            CustomEditorUtilities.JUTPSTitle(Title);
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            DrawMissingReferences();

            isDashboardOpen = GUILayout.Toggle(isDashboardOpen, JUWizardIcons.Content("Canvas Icon", "Dashboard"), tabStyle);
            DrawDashboard();

            DrawSpeedTabs(tabStyle);

            isRPMBarOpen = GUILayout.Toggle(isRPMBarOpen, JUWizardIcons.Content("Image Icon", "RPM Bar"), tabStyle);
            DrawRPMBar();

            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        protected abstract void DrawSpeedTabs(GUIStyle tabStyle);

        #region DASHBOARD
        protected virtual void DrawMissingReferences()
        {
            DrawMissingReference(nameof(JUVehicleDashboardCore.DashboardPanel), "Dashboard Panel is missing.");
            DrawMissingReference(nameof(JUVehicleDashboardCore.GearText), "Gear Text is missing.");
            DrawMissingReference(nameof(JUVehicleDashboardCore.RPMBarImage), "RPM Bar Image is missing.");
        }

        private void DrawDashboard()
        {
            if (!isDashboardOpen) return;

            DrawProperty(nameof(JUVehicleDashboardCore.DashboardPanel));
            DrawProperty(nameof(JUVehicleDashboardCore.GearText));
            GUILayout.Space(SectionSpace);
        }

        private void DrawRPMBar()
        {
            if (!isRPMBarOpen) return;

            DrawProperty(nameof(JUVehicleDashboardCore.RPMBarImage));
            DrawProperty(nameof(JUVehicleDashboardCore.RPMBarMaxValue));
            DrawProperty(nameof(JUVehicleDashboardCore.RPMBarSegments));
            DrawProperty(nameof(JUVehicleDashboardCore.HighRPMColor));
            DrawProperty(nameof(JUVehicleDashboardCore.HighRPMStart));
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region UTILITIES
        protected void DrawProperty(string propertyName)
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty(propertyName));
        }

        protected void DrawProperty(string propertyName, string label)
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty(propertyName), new GUIContent(label));
        }

        protected void DrawMissingReference(string propertyName, string message)
        {
            if (serializedObject.FindProperty(propertyName).objectReferenceValue != null) return;

            GUILayout.Label(message, CustomEditorStyles.WarningStyle());
        }

        protected bool LoadTabState(string tabName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool($"{GetType().Name}.{tabName}", defaultValue);
        }

        protected void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{GetType().Name}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif
