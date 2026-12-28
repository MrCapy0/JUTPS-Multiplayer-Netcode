#if UNITY_EDITOR

using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUVehicleCameraShake))]
    public class JUVehicleCameraShakeEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float SectionSpace = 6;
        private const float LabelWidth = 185;

        private bool isInertiaOpen;
        private bool isSpeedShakeOpen;
        private bool isGroundShakeOpen;
        private bool isNoiseOpen;

        private void OnEnable()
        {
            isInertiaOpen = LoadTabState(nameof(isInertiaOpen), true);
            isSpeedShakeOpen = LoadTabState(nameof(isSpeedShakeOpen));
            isGroundShakeOpen = LoadTabState(nameof(isGroundShakeOpen));
            isNoiseOpen = LoadTabState(nameof(isNoiseOpen));
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isInertiaOpen), isInertiaOpen);
            SaveTabState(nameof(isSpeedShakeOpen), isSpeedShakeOpen);
            SaveTabState(nameof(isGroundShakeOpen), isGroundShakeOpen);
            SaveTabState(nameof(isNoiseOpen), isNoiseOpen);
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle tabStyle = CustomEditorStyles.Toolbar();
            CustomEditorUtilities.JUTPSTitle("Vehicle Camera Shake");
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));
            EditorGUIUtility.labelWidth = LabelWidth;

            DrawProperty(nameof(JUVehicleCameraShake.ShakeIntensity), "Shake Intensity");
            GUILayout.Space(SectionSpace);

            isInertiaOpen = GUILayout.Toggle(isInertiaOpen, JUWizardIcons.Content("Rigidbody Icon", "Inertia"), tabStyle);
            DrawInertia();

            isSpeedShakeOpen = GUILayout.Toggle(isSpeedShakeOpen, JUWizardIcons.Content("Camera Icon", "Speed Shake"), tabStyle);
            DrawSpeedShake();

            isGroundShakeOpen = GUILayout.Toggle(isGroundShakeOpen, JUWizardIcons.Content("WheelCollider Icon", "Ground Shake"), tabStyle);
            DrawGroundShake();

            isNoiseOpen = GUILayout.Toggle(isNoiseOpen, JUWizardIcons.Content("SettingsIcon", "Noise"), tabStyle);
            DrawNoise();

            EditorGUIUtility.labelWidth = 0;
            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        #region SHAKE
        private void DrawInertia()
        {
            if (!isInertiaOpen) return;

            DrawProperty(nameof(JUVehicleCameraShake.SpringFrequency), "Spring Frequency (Hz)", "Bounces per second");
            DrawProperty(nameof(JUVehicleCameraShake.SpringDamping), "Spring Damping", "At 1 the camera does not bounce");
            DrawProperty(nameof(JUVehicleCameraShake.MovementIntensity), "Movement Intensity (m)", "Meters for each m/s² of acceleration");
            DrawProperty(nameof(JUVehicleCameraShake.MaxMovement), "Max Movement (m)");
            DrawProperty(nameof(JUVehicleCameraShake.RotationIntensity), "Rotation Intensity (°)", "Degrees for each m/s² of acceleration");
            DrawProperty(nameof(JUVehicleCameraShake.MaxRotationAngle), "Max Rotation Angle (°)");
            GUILayout.Space(SectionSpace);
        }

        private void DrawSpeedShake()
        {
            if (!isSpeedShakeOpen) return;

            SerializedProperty speedShakeStart = DrawProperty(nameof(JUVehicleCameraShake.SpeedShakeStart), "Speed Shake Start (m/s)");
            SerializedProperty speedShakeFull = DrawProperty(nameof(JUVehicleCameraShake.SpeedShakeFull), "Speed Shake Full (m/s)");

            if (speedShakeStart.floatValue >= speedShakeFull.floatValue)
            {
                GUILayout.Label("Speed Shake Start must be lower than Speed Shake Full.", CustomEditorStyles.WarningStyle());
            }

            DrawProperty(nameof(JUVehicleCameraShake.MaxSpeedShakeAngle), "Max Speed Shake Angle (°)");
            GUILayout.Space(SectionSpace);
        }

        private void DrawGroundShake()
        {
            if (!isGroundShakeOpen) return;

            DrawProperty(nameof(JUVehicleCameraShake.GroundShakeThreshold), "Ground Shake Threshold (m/s²)", "Weaker bumps are ignored");
            DrawProperty(nameof(JUVehicleCameraShake.GroundShakeIntensity), "Ground Shake Intensity (°)", "Degrees for each m/s² above the threshold");
            DrawProperty(nameof(JUVehicleCameraShake.MaxGroundShakeAngle), "Max Ground Shake Angle (°)");
            DrawProperty(nameof(JUVehicleCameraShake.GroundShakeDuration), "Ground Shake Duration (s)");
            GUILayout.Space(SectionSpace);
        }

        private void DrawNoise()
        {
            if (!isNoiseOpen) return;

            DrawProperty(nameof(JUVehicleCameraShake.NoiseFrequency), "Noise Frequency");
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region UTILITIES
        private SerializedProperty DrawProperty(string propertyName, string label, string tooltip = null)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            EditorGUILayout.PropertyField(property, new GUIContent(label, tooltip));

            return property;
        }

        private static bool LoadTabState(string tabName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool($"{nameof(JUVehicleCameraShakeEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(JUVehicleCameraShakeEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif
