#if UNITY_EDITOR

using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CanEditMultipleObjects]
    [CustomEditor(typeof(JUWheelColliderHelper))]
    public class JUWheelColliderHelperEditor : Editor
    {
        private const float SectionSpace = 6;

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            CustomEditorUtilities.JUTPSTitle("Wheel Collider Helper");
            DrawWarnings();
            DrawSettings();

            serializedObject.ApplyModifiedProperties();
        }

        private void OnSceneGUI()
        {
            if (Application.isPlaying) return;

            DrawRays((JUWheelColliderHelper)target);
        }

        #region SETTINGS
        private void DrawWarnings()
        {
            if (System.Array.Exists(targets, IsWheelColliderMissing))
            {
                GUILayout.Label("There is no Wheel Collider on this object.", CustomEditorStyles.WarningStyle());
            }

            if (System.Array.Exists(targets, IsWheelModelMissing))
            {
                GUILayout.Label("Wheel Model is missing, the anti stuck will not work.", CustomEditorStyles.WarningStyle());
            }
        }

        private void DrawSettings()
        {
            SerializedProperty useWheelAntiStuck = DrawProperty(nameof(JUWheelColliderHelper.useWheelAntiStuck));

            EditorGUI.BeginDisabledGroup(!useWheelAntiStuck.boolValue && !useWheelAntiStuck.hasMultipleDifferentValues);
            DrawProperty(nameof(JUWheelColliderHelper.UseRightHit));
            DrawProperty(nameof(JUWheelColliderHelper.UseLeftHit));
            DrawProperty(nameof(JUWheelColliderHelper.Speed));
            DrawProperty(nameof(JUWheelColliderHelper.RaycastLayerMask));
            DrawProperty(nameof(JUWheelColliderHelper.raysNumber));
            DrawProperty(nameof(JUWheelColliderHelper.raysMaxAngle));
            DrawProperty(nameof(JUWheelColliderHelper.wheelWidth));
            DrawProperty(nameof(JUWheelColliderHelper.wheelModel));
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }

        private static bool IsWheelColliderMissing(Object targetObject)
        {
            return ((JUWheelColliderHelper)targetObject).GetComponent<WheelCollider>() == null;
        }

        private static bool IsWheelModelMissing(Object targetObject)
        {
            JUWheelColliderHelper wheelHelper = (JUWheelColliderHelper)targetObject;
            return wheelHelper.useWheelAntiStuck && wheelHelper.wheelModel == null;
        }
        #endregion

        #region SCENE VIEW
        private static void DrawRays(JUWheelColliderHelper wheelHelper)
        {
            WheelCollider wheelCollider = wheelHelper.GetComponent<WheelCollider>();
            if (!wheelHelper.useWheelAntiStuck || wheelCollider == null) return;

            wheelCollider.GetWorldPose(out Vector3 wheelPosition, out Quaternion wheelRotation);

            Transform wheelTransform = wheelHelper.transform;
            Vector3 sideOffset = wheelRotation * Vector3.right * (wheelHelper.wheelWidth * 0.5f);
            Quaternion steerRotation = Quaternion.AngleAxis(wheelCollider.steerAngle, wheelTransform.up);
            float angleStep = wheelHelper.raysMaxAngle / wheelHelper.raysNumber;
            float startAngle = (180f - wheelHelper.raysMaxAngle) / 2;

            Handles.color = Color.green;

            for (int i = 0; i <= wheelHelper.raysNumber; i++)
            {
                Quaternion rayRotation = steerRotation * Quaternion.AngleAxis(startAngle + i * angleStep, wheelTransform.right);
                Vector3 ray = rayRotation * wheelTransform.forward * wheelCollider.radius;

                DrawRay(wheelPosition, ray);
                DrawRay(wheelPosition + sideOffset, ray);
                DrawRay(wheelPosition - sideOffset, ray);
            }
        }

        private static void DrawRay(Vector3 position, Vector3 ray)
        {
            Handles.DrawLine(position, position + ray);
        }
        #endregion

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
