#if UNITY_EDITOR

using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(MotorcycleSuspensionScaler))]
    public class MotorcycleSuspensionScalerEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float SectionSpace = 6;

        private bool isTargetOpen;
        private bool isStretchOpen;
        private bool isDirectionOpen;
        private bool isWheelPositionOpen;
        private bool isAxisLockOpen;

        private MotorcycleSuspensionScaler SuspensionScaler => (MotorcycleSuspensionScaler)target;

        private void OnEnable()
        {
            isTargetOpen = LoadTabState(nameof(isTargetOpen), true);
            isStretchOpen = LoadTabState(nameof(isStretchOpen));
            isDirectionOpen = LoadTabState(nameof(isDirectionOpen));
            isWheelPositionOpen = LoadTabState(nameof(isWheelPositionOpen));
            isAxisLockOpen = LoadTabState(nameof(isAxisLockOpen));
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isTargetOpen), isTargetOpen);
            SaveTabState(nameof(isStretchOpen), isStretchOpen);
            SaveTabState(nameof(isDirectionOpen), isDirectionOpen);
            SaveTabState(nameof(isWheelPositionOpen), isWheelPositionOpen);
            SaveTabState(nameof(isAxisLockOpen), isAxisLockOpen);
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle tabStyle = CustomEditorStyles.Toolbar();
            CustomEditorUtilities.JUTPSTitle("Suspension Scaler");
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            isTargetOpen = GUILayout.Toggle(isTargetOpen, JUWizardIcons.Content("Transform Icon", "Target"), tabStyle);
            DrawTarget();

            isStretchOpen = GUILayout.Toggle(isStretchOpen, JUWizardIcons.Content("ScaleTool", "Stretch"), tabStyle);
            DrawStretch();

            isDirectionOpen = GUILayout.Toggle(isDirectionOpen, JUWizardIcons.Content("RotateTool", "Direction"), tabStyle);
            DrawDirection();

            isWheelPositionOpen = GUILayout.Toggle(isWheelPositionOpen, JUWizardIcons.Content("WheelCollider Icon", "Wheel Position"), tabStyle);
            DrawWheelPosition();

            isAxisLockOpen = GUILayout.Toggle(isAxisLockOpen, JUWizardIcons.Content("MoveTool", "Axis Lock"), tabStyle);
            DrawAxisLock();

            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        #region SUSPENSION
        private void DrawTarget()
        {
            if (!isTargetOpen) return;

            SerializedProperty wheelTarget = DrawProperty(nameof(MotorcycleSuspensionScaler.WheelTarget));

            if (wheelTarget.objectReferenceValue == null)
            {
                GUILayout.Label("Wheel Target is missing, the suspension will not work.", CustomEditorStyles.WarningStyle());
            }

            GUILayout.Space(SectionSpace);
        }

        private void DrawStretch()
        {
            if (!isStretchOpen) return;

            SerializedProperty scale = DrawProperty(nameof(MotorcycleSuspensionScaler.Scale));

            EditorGUI.BeginDisabledGroup(!scale.boolValue);
            DrawProperty(nameof(MotorcycleSuspensionScaler.LenghtOffset), "Length Offset");
            DrawProperty(nameof(MotorcycleSuspensionScaler.MaxDistance));
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }

        private void DrawDirection()
        {
            if (!isDirectionOpen) return;

            SerializedProperty lookAt = DrawProperty(nameof(MotorcycleSuspensionScaler.LookAt));
            bool isAlignedToAxis = IsAxisAlignmentActive();

            EditorGUI.BeginDisabledGroup(!lookAt.boolValue && !isAlignedToAxis);
            DrawProperty(nameof(MotorcycleSuspensionScaler.InvertLookAt));
            EditorGUI.EndDisabledGroup();

            EditorGUI.BeginDisabledGroup(!lookAt.boolValue || isAlignedToAxis);
            DrawProperty(nameof(MotorcycleSuspensionScaler.HeightOffset));
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }

        private void DrawWheelPosition()
        {
            if (!isWheelPositionOpen) return;

            DrawProperty(nameof(MotorcycleSuspensionScaler.WheelColliderTarget));
            DrawProperty(nameof(MotorcycleSuspensionScaler.HandleBarForwardDirection));
            DrawProperty(nameof(MotorcycleSuspensionScaler.Offset));

            SerializedProperty moveSuspension = DrawProperty(nameof(MotorcycleSuspensionScaler.MoveSuspension));

            EditorGUI.BeginDisabledGroup(!moveSuspension.boolValue);
            DrawProperty(nameof(MotorcycleSuspensionScaler.SuspensionOfsset), "Suspension Offset");
            DrawProperty(nameof(MotorcycleSuspensionScaler.Lenght), "Length");
            DrawProperty(nameof(MotorcycleSuspensionScaler.UseInvertedForward));
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }

        private bool IsAxisAlignmentActive()
        {
            SerializedProperty axisAlignment = serializedObject.FindProperty(nameof(MotorcycleSuspensionScaler.EnableSuspensionAxisAlignment));
            return axisAlignment.boolValue && HasHandleBar();
        }

        private bool HasHandleBar()
        {
            return serializedObject.FindProperty(nameof(MotorcycleSuspensionScaler.HandleBarForwardDirection)).objectReferenceValue != null;
        }
        #endregion

        #region AXIS LOCK
        private void DrawAxisLock()
        {
            if (!isAxisLockOpen) return;

            DrawProperty(nameof(MotorcycleSuspensionScaler.Axis));
            SerializedProperty wheelAxisLock = DrawProperty(nameof(MotorcycleSuspensionScaler.EnableWheelAxisLock));
            SerializedProperty suspensionAxisLock = DrawProperty(nameof(MotorcycleSuspensionScaler.EnableSuspensionAxisLock));
            SerializedProperty suspensionAxisAlignment = DrawProperty(nameof(MotorcycleSuspensionScaler.EnableSuspensionAxisAlignment));

            EditorGUI.BeginDisabledGroup(!wheelAxisLock.boolValue);
            SerializedProperty wheelTravelLimit = DrawProperty(nameof(MotorcycleSuspensionScaler.EnableWheelTravelLimit));

            EditorGUI.BeginDisabledGroup(!wheelTravelLimit.boolValue);
            DrawProperty(nameof(MotorcycleSuspensionScaler.MinTravel));
            DrawProperty(nameof(MotorcycleSuspensionScaler.MaxTravel));
            EditorGUI.EndDisabledGroup();
            EditorGUI.EndDisabledGroup();

            bool isAxisInUse = wheelAxisLock.boolValue || suspensionAxisLock.boolValue || suspensionAxisAlignment.boolValue;

            if (isAxisInUse && !HasHandleBar())
            {
                GUILayout.Label("Axis Lock needs the Handle Bar Forward Direction (Wheel Position tab).", CustomEditorStyles.WarningStyle());
            }

            DrawCaptureOriginsButton();
            GUILayout.Space(SectionSpace);
        }

        private void DrawCaptureOriginsButton()
        {
            GUILayout.Space(SectionSpace);
            EditorGUI.BeginDisabledGroup(!Application.isPlaying);

            if (GUILayout.Button(new GUIContent("Capture Axis Origins", "Available in Play mode. The origins are captured automatically on Start.")))
            {
                serializedObject.ApplyModifiedProperties();
                SuspensionScaler.CaptureAxisOrigins();
            }

            EditorGUI.EndDisabledGroup();
        }
        #endregion

        #region UTILITIES
        private SerializedProperty DrawProperty(string propertyName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            EditorGUILayout.PropertyField(property);

            return property;
        }

        private void DrawProperty(string propertyName, string label)
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty(propertyName), new GUIContent(label));
        }

        private static bool LoadTabState(string tabName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool($"{nameof(MotorcycleSuspensionScalerEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(MotorcycleSuspensionScalerEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif
