#if UNITY_EDITOR

using UnityEngine;
using UnityEditor;
using JUTPS.VehicleSystem;
using JUTPSEditor;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUVehicleWheelieAbility))]
    public class JUVehicleWheelieAbilityEditor : Editor
    {
        private JUVehicleWheelieAbility Wheelie;

        private bool ShowWheelie;
        private bool ShowStartAndCancel;
        private bool ShowPointOfNoReturn;
        private bool ShowRotation;
        private bool ShowExtraAngle;
        private bool ShowRearWheel;
        private bool ShowSupportPhysics;
        private bool ShowRearWheelSync;
        private bool ShowState;

        private void OnEnable()
        {
            Wheelie = (JUVehicleWheelieAbility)target;

            ShowWheelie = LoadFoldout(nameof(ShowWheelie), true);
            ShowStartAndCancel = LoadFoldout(nameof(ShowStartAndCancel));
            ShowPointOfNoReturn = LoadFoldout(nameof(ShowPointOfNoReturn));
            ShowRotation = LoadFoldout(nameof(ShowRotation));
            ShowExtraAngle = LoadFoldout(nameof(ShowExtraAngle));
            ShowRearWheel = LoadFoldout(nameof(ShowRearWheel));
            ShowSupportPhysics = LoadFoldout(nameof(ShowSupportPhysics));
            ShowRearWheelSync = LoadFoldout(nameof(ShowRearWheelSync));
            ShowState = LoadFoldout(nameof(ShowState));
        }

        private void OnDisable()
        {
            SaveFoldout(nameof(ShowWheelie), ShowWheelie);
            SaveFoldout(nameof(ShowStartAndCancel), ShowStartAndCancel);
            SaveFoldout(nameof(ShowPointOfNoReturn), ShowPointOfNoReturn);
            SaveFoldout(nameof(ShowRotation), ShowRotation);
            SaveFoldout(nameof(ShowExtraAngle), ShowExtraAngle);
            SaveFoldout(nameof(ShowRearWheel), ShowRearWheel);
            SaveFoldout(nameof(ShowSupportPhysics), ShowSupportPhysics);
            SaveFoldout(nameof(ShowRearWheelSync), ShowRearWheelSync);
            SaveFoldout(nameof(ShowState), ShowState);
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle toolbarStyle = CustomEditorStyles.Toolbar();

            CustomEditorUtilities.JUTPSTitle("Wheelie");
            DrawMissingReferences();

            ShowWheelie = GUILayout.Toggle(ShowWheelie, "Wheelie", toolbarStyle);
            if (ShowWheelie)
            {
                DrawProperties(nameof(Wheelie.InputAsset), nameof(Wheelie.MaxWheelieAngle), nameof(Wheelie.WheelieIncreaseSpeed), nameof(Wheelie.WheelieDecreaseSpeed),
                    nameof(Wheelie.MinWheelieDecay), nameof(Wheelie.WheelieDamper), nameof(Wheelie.RotationAffectWheelie));
            }

            ShowStartAndCancel = GUILayout.Toggle(ShowStartAndCancel, "Start And Cancel", toolbarStyle);
            if (ShowStartAndCancel)
            {
                DrawProperties(nameof(Wheelie.StartGroundDistance), nameof(Wheelie.ReverseCancelSpeed));
            }

            ShowPointOfNoReturn = GUILayout.Toggle(ShowPointOfNoReturn, "Point Of No Return", toolbarStyle);
            if (ShowPointOfNoReturn)
            {
                DrawOptionalProperties(nameof(Wheelie.EnablePointOfNoReturn), nameof(Wheelie.PointOfNoReturnAngle), nameof(Wheelie.TipBackStartSpeed), nameof(Wheelie.TipBackSpeedGain));
            }

            ShowRotation = GUILayout.Toggle(ShowRotation, "Rotation", toolbarStyle);
            if (ShowRotation)
            {
                DrawProperties(nameof(Wheelie.WheelieRotationStiffness), nameof(Wheelie.WheelieLeanSpeed), nameof(Wheelie.MaxWheelieLeanAngle), nameof(Wheelie.MaxWheelieTurnSpeed),
                    nameof(Wheelie.LeanTurnSpeedMultiplier), nameof(Wheelie.WheelieInvertSteer));
            }

            ShowExtraAngle = GUILayout.Toggle(ShowExtraAngle, "Extra Angle", toolbarStyle);
            if (ShowExtraAngle)
            {
                DrawProperties(nameof(Wheelie.VisualPivot), nameof(Wheelie.ExtraWheelieAngle), nameof(Wheelie.ExtraAngleBlendRange), nameof(Wheelie.ExtraAngleSmoothSpeed),
                    nameof(Wheelie.RagdollAngle));
            }

            ShowRearWheel = GUILayout.Toggle(ShowRearWheel, "Rear Wheel Support", toolbarStyle);
            if (ShowRearWheel)
            {
                DrawProperties(nameof(Wheelie.RearWheel), nameof(Wheelie.SupportActivationAngle), nameof(Wheelie.SupportSphereRadius), nameof(Wheelie.SupportPositionOffset),
                    nameof(Wheelie.DisableJUWheelColliderHelper));
            }

            ShowSupportPhysics = GUILayout.Toggle(ShowSupportPhysics, "Support Physics", toolbarStyle);
            if (ShowSupportPhysics)
            {
                DrawProperties(nameof(Wheelie.SupportAcceleration), nameof(Wheelie.SupportMaxSpeed), nameof(Wheelie.GroundCheckExtraDistance));
                DrawOptionalProperties(nameof(Wheelie.UseSupportLateralGrip), nameof(Wheelie.SupportLateralGrip));
            }

            ShowRearWheelSync = GUILayout.Toggle(ShowRearWheelSync, "Rear Wheel Sync", toolbarStyle);
            if (ShowRearWheelSync)
            {
                DrawOptionalProperties(nameof(Wheelie.SyncRearWheelWithSpeed), nameof(Wheelie.WheelSyncSteps), nameof(Wheelie.WheelSyncMaxTorque));
            }

            ShowState = GUILayout.Toggle(ShowState, "State", toolbarStyle);
            if (ShowState)
            {
                EditorGUI.BeginDisabledGroup(true);
                DrawProperties(nameof(Wheelie.CurrentWheelieAngle));
                EditorGUI.EndDisabledGroup();
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawMissingReferences()
        {
            if (!Wheelie.RearWheel)
            {
                GUILayout.Label("Rear Wheel is missing, the wheelie stays disabled.", CustomEditorStyles.WarningStyle());
            }

            if (!Wheelie.InputAsset)
            {
                GUILayout.Label("Input Asset is missing, the nitro can't start the wheelie.", CustomEditorStyles.WarningStyle());
            }
        }

        #region UTILITIES
        private void DrawProperties(params string[] propertyNames)
        {
            EditorGUI.indentLevel++;

            foreach (string propertyName in propertyNames)
            {
                SerializedProperty property = serializedObject.FindProperty(propertyName);
                if (property != null) EditorGUILayout.PropertyField(property);
            }

            EditorGUI.indentLevel--;
            EditorGUILayout.Space();
        }

        private void DrawOptionalProperties(string togglePropertyName, params string[] propertyNames)
        {
            SerializedProperty toggleProperty = serializedObject.FindProperty(togglePropertyName);
            if (toggleProperty == null) return;

            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(toggleProperty);
            EditorGUI.indentLevel--;

            EditorGUI.BeginDisabledGroup(!toggleProperty.boolValue);
            DrawProperties(propertyNames);
            EditorGUI.EndDisabledGroup();
        }

        private static bool LoadFoldout(string foldoutName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool(nameof(JUVehicleWheelieAbilityEditor) + "." + foldoutName, defaultValue);
        }

        private static void SaveFoldout(string foldoutName, bool isOpen)
        {
            EditorPrefs.SetBool(nameof(JUVehicleWheelieAbilityEditor) + "." + foldoutName, isOpen);
        }
        #endregion
    }
}

#endif
