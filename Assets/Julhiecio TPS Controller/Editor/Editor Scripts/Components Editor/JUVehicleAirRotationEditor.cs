#if UNITY_EDITOR

using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUVehicleAirRotation))]
    public class JUVehicleAirRotationEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float SectionSpace = 6;
        private const float AxisLabelWidth = 16;

        private bool isRotationOpen;
        private bool isInputsOpen;

        private JUVehicleAirRotation AirRotation => (JUVehicleAirRotation)target;

        private void OnEnable()
        {
            isRotationOpen = LoadTabState(nameof(isRotationOpen), true);
            isInputsOpen = LoadTabState(nameof(isInputsOpen));
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isRotationOpen), isRotationOpen);
            SaveTabState(nameof(isInputsOpen), isInputsOpen);
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle tabStyle = CustomEditorStyles.Toolbar();
            CustomEditorUtilities.JUTPSTitle("Air Rotation");
            DrawMissingReferences();
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            isRotationOpen = GUILayout.Toggle(isRotationOpen, JUWizardIcons.Content("Transform Icon", "Rotation"), tabStyle);
            DrawRotation();

            isInputsOpen = GUILayout.Toggle(isInputsOpen, JUWizardIcons.Content("SettingsIcon", "Inputs"), tabStyle);
            DrawInputs();

            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        private void DrawMissingReferences()
        {
            if (AirRotation.GetComponent<JUWheeledVehicle>() == null)
            {
                GUILayout.Label("There is no vehicle on this object, the air rotation won't work.", CustomEditorStyles.WarningStyle());
            }
        }

        #region SETTINGS
        private void DrawRotation()
        {
            if (!isRotationOpen) return;

            DrawProperty(nameof(JUVehicleAirRotation.Force));
            DrawAxes();
            GUILayout.Space(SectionSpace);
        }

        private void DrawAxes()
        {
            SerializedProperty xAxis = serializedObject.FindProperty(nameof(JUVehicleAirRotation.X));

            // The X field is taller because of its header.
            Rect axisRect = EditorGUILayout.GetControlRect(true, EditorGUI.GetPropertyHeight(xAxis));
            axisRect.width /= 3;

            float defaultLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = AxisLabelWidth;

            EditorGUI.PropertyField(axisRect, xAxis);

            axisRect.yMin = axisRect.yMax - EditorGUIUtility.singleLineHeight;
            axisRect.x += axisRect.width;
            EditorGUI.PropertyField(axisRect, serializedObject.FindProperty(nameof(JUVehicleAirRotation.Y)));

            axisRect.x += axisRect.width;
            EditorGUI.PropertyField(axisRect, serializedObject.FindProperty(nameof(JUVehicleAirRotation.Z)));

            EditorGUIUtility.labelWidth = defaultLabelWidth;
        }

        private void DrawInputs()
        {
            if (!isInputsOpen) return;

            SerializedProperty useInputs = DrawProperty(nameof(JUVehicleAirRotation.UseInputs));

            EditorGUI.BeginDisabledGroup(!useInputs.boolValue);
            DrawProperty(nameof(JUVehicleAirRotation.VerticalAction));
            DrawProperty(nameof(JUVehicleAirRotation.HorizontalAction));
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
            return EditorPrefs.GetBool($"{nameof(JUVehicleAirRotationEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(JUVehicleAirRotationEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif
