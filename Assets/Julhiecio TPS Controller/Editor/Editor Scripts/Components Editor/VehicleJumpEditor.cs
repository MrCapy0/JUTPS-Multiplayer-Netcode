#if UNITY_EDITOR

using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(VehicleJump))]
    public class VehicleJumpEditor : Editor
    {
        private VehicleJump Jump => (VehicleJump)target;

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            CustomEditorUtilities.JUTPSTitle("Vehicle Jump");
            DrawMissingReferences();

            DrawProperty(nameof(VehicleJump.JumpForce));
            SerializedProperty useDefaultInput = DrawProperty(nameof(VehicleJump.UseDefaultInput));

            EditorGUI.BeginDisabledGroup(!useDefaultInput.boolValue);
            DrawProperty(nameof(VehicleJump.JumpAction));
            EditorGUI.EndDisabledGroup();

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawMissingReferences()
        {
            if (Jump.GetComponent<JUWheeledVehicle>() == null)
            {
                GUILayout.Label("There is no vehicle on this object, the jump won't work.", CustomEditorStyles.WarningStyle());
            }
        }

        private SerializedProperty DrawProperty(string propertyName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            EditorGUILayout.PropertyField(property);

            return property;
        }
    }
}

#endif
