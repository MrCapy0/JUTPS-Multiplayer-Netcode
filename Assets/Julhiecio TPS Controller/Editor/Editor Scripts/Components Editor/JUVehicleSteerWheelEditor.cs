#if UNITY_EDITOR

using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUVehicleSteerWheel))]
    public class JUVehicleSteerWheelEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            CustomEditorUtilities.JUTPSTitle("Steering Wheel");

            if (DrawProperty(nameof(JUVehicleSteerWheel.SteeringWheel)).objectReferenceValue == null)
            {
                GUILayout.Label("Steering Wheel is missing.", CustomEditorStyles.WarningStyle());
            }

            if (DrawProperty(nameof(JUVehicleSteerWheel.ReferenceWheel)).objectReferenceValue == null)
            {
                GUILayout.Label("Reference Wheel is missing.", CustomEditorStyles.WarningStyle());
            }

            DrawProperty(nameof(JUVehicleSteerWheel.RotationMultiplier));

            serializedObject.ApplyModifiedProperties();
        }

        #region UTILITIES
        private SerializedProperty DrawProperty(string propertyName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            EditorGUILayout.PropertyField(property);

            return property;
        }
        #endregion
    }
}

#endif
