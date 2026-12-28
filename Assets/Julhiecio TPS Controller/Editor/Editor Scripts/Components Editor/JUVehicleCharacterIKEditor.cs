#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;
using BodyInertiaSettings = JUTPS.VehicleSystem.JUVehicleCharacterIK.DrivingBodyInertiaSettings;
using FirstPersonCameraSettings = JUTPS.VehicleSystem.JUVehicleCharacterIK.DrivingFirstPersonCameraSettings;
using HipsCurveSettings = JUTPS.VehicleSystem.JUVehicleCharacterIK.DrivingHipsCurveSettings;
using ProceduralAnimationWeights = JUTPS.VehicleSystem.JUVehicleCharacterIK.DrivingProceduralAnimationWeights;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUVehicleCharacterIK))]
    public class JUVehicleCharacterIKEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float CreateButtonWidth = 60;
        private const float TargetButtonSize = 0.05f;
        private const float SectionSpace = 6;

        private bool isIKTargetsOpen;
        private bool isProceduralAnimationOpen;
        private bool isLimbOffsetsOpen;
        private bool isFootPlacementOpen;
        private bool isRevOpen;
        private bool isBodyInertiaOpen;
        private bool isHipsCurveOpen;
        private bool isFirstPersonCameraOpen;

        private string selectedTargetName;

        private JUVehicleCharacterIK CharacterIK => (JUVehicleCharacterIK)target;

        private void OnEnable()
        {
            isIKTargetsOpen = LoadTabState(nameof(isIKTargetsOpen), true);
            isProceduralAnimationOpen = LoadTabState(nameof(isProceduralAnimationOpen));
            isLimbOffsetsOpen = LoadTabState(nameof(isLimbOffsetsOpen));
            isFootPlacementOpen = LoadTabState(nameof(isFootPlacementOpen));
            isRevOpen = LoadTabState(nameof(isRevOpen));
            isBodyInertiaOpen = LoadTabState(nameof(isBodyInertiaOpen));
            isHipsCurveOpen = LoadTabState(nameof(isHipsCurveOpen));
            isFirstPersonCameraOpen = LoadTabState(nameof(isFirstPersonCameraOpen));
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isIKTargetsOpen), isIKTargetsOpen);
            SaveTabState(nameof(isProceduralAnimationOpen), isProceduralAnimationOpen);
            SaveTabState(nameof(isLimbOffsetsOpen), isLimbOffsetsOpen);
            SaveTabState(nameof(isFootPlacementOpen), isFootPlacementOpen);
            SaveTabState(nameof(isRevOpen), isRevOpen);
            SaveTabState(nameof(isBodyInertiaOpen), isBodyInertiaOpen);
            SaveTabState(nameof(isHipsCurveOpen), isHipsCurveOpen);
            SaveTabState(nameof(isFirstPersonCameraOpen), isFirstPersonCameraOpen);
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle tabStyle = CustomEditorStyles.Toolbar();
            CustomEditorUtilities.JUTPSTitle("Vehicle Character IK");
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            EditorGUI.BeginChangeCheck();
            isIKTargetsOpen = GUILayout.Toggle(isIKTargetsOpen, JUWizardIcons.Content("AvatarMask Icon", "IK Targets"), tabStyle);

            if (EditorGUI.EndChangeCheck())
            {
                SceneView.RepaintAll();
            }

            DrawIKTargets();

            isProceduralAnimationOpen = GUILayout.Toggle(isProceduralAnimationOpen, JUWizardIcons.Content("AnimationClip Icon", "Procedural Animation"), tabStyle);
            DrawProceduralAnimation();

            isLimbOffsetsOpen = GUILayout.Toggle(isLimbOffsetsOpen, JUWizardIcons.Content("Transform Icon", "Limb Offsets"), tabStyle);
            DrawLimbOffsets();

            isFootPlacementOpen = GUILayout.Toggle(isFootPlacementOpen, JUWizardIcons.Content("BoxCollider Icon", "Foot Placement"), tabStyle);
            DrawFootPlacement();

            isRevOpen = GUILayout.Toggle(isRevOpen, JUWizardIcons.Content("RotateTool", "Rev"), tabStyle);
            DrawRev();

            isBodyInertiaOpen = GUILayout.Toggle(isBodyInertiaOpen, JUWizardIcons.Content("Rigidbody Icon", "Body Inertia"), tabStyle);
            DrawBodyInertia();

            isHipsCurveOpen = GUILayout.Toggle(isHipsCurveOpen, JUWizardIcons.Content("Avatar Icon", "Hips Curve"), tabStyle);
            DrawHipsCurve();

            isFirstPersonCameraOpen = GUILayout.Toggle(isFirstPersonCameraOpen, JUWizardIcons.Content("Camera Icon", "First Person Camera"), tabStyle);
            DrawFirstPersonCamera();

            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        private void OnSceneGUI()
        {
            if (!isIKTargetsOpen) return;

            DrawExitPositionHandle();
            DrawIKTargetHandles();
        }

        #region IK TARGETS
        private void DrawIKTargets()
        {
            if (!isIKTargetsOpen) return;

            if (GetIKTarget(nameof(JUVehicleCharacterIK.IKTargetPositions.CharacterPosition)).objectReferenceValue == null)
            {
                GUILayout.Label("Character Position is empty, the driver will stay on the vehicle pivot", CustomEditorStyles.WarningStyle());
            }

            foreach (SerializedProperty ikTarget in GetChildren(nameof(JUVehicleCharacterIK.InverseKinematicTargetPositions)))
            {
                DrawIKTargetField(ikTarget);
            }

            DrawProperty(nameof(JUVehicleCharacterIK.CharacterExitingPosition));
            GUILayout.Space(SectionSpace);
        }

        private void DrawIKTargetField(SerializedProperty ikTarget)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(ikTarget);

            if (ikTarget.objectReferenceValue == null)
            {
                // Objects can not be parented to a prefab selected in the Project window.
                EditorGUI.BeginDisabledGroup(EditorUtility.IsPersistent(CharacterIK));

                if (GUILayout.Button("Create", GUILayout.Width(CreateButtonWidth)))
                {
                    CreateIKTarget(ikTarget);
                }

                EditorGUI.EndDisabledGroup();
            }

            EditorGUILayout.EndHorizontal();
        }

        private void CreateIKTarget(SerializedProperty ikTarget)
        {
            GameObject targetObject = new GameObject(ikTarget.displayName);
            targetObject.transform.SetParent(CharacterIK.transform, false);
            Undo.RegisterCreatedObjectUndo(targetObject, $"Create {ikTarget.displayName}");

            ikTarget.objectReferenceValue = targetObject.transform;
            selectedTargetName = ikTarget.name;
            SceneView.RepaintAll();
        }

        private SerializedProperty GetIKTarget(string targetName)
        {
            return serializedObject.FindProperty(nameof(JUVehicleCharacterIK.InverseKinematicTargetPositions)).FindPropertyRelative(targetName);
        }
        #endregion

        #region DRIVER ANIMATION
        private void DrawProceduralAnimation()
        {
            if (!isProceduralAnimationOpen) return;

            DrawChildren(nameof(JUVehicleCharacterIK.AnimationWeights), IsAnimationWeightEnabled);
            GUILayout.Space(SectionSpace);
        }

        private static bool IsAnimationWeightEnabled(SerializedProperty weights, string fieldName)
        {
            switch (fieldName)
            {
                case nameof(ProceduralAnimationWeights.EnableHintMovement):
                case nameof(ProceduralAnimationWeights.FootPlacement):
                case nameof(ProceduralAnimationWeights.HintMovementWeight):
                    return IsOn(weights, nameof(ProceduralAnimationWeights.EnableFootIK));

                case nameof(ProceduralAnimationWeights.TurnKneeAmount):
                case nameof(ProceduralAnimationWeights.TurnKneeSpeedReference):
                    return IsOn(weights, nameof(ProceduralAnimationWeights.EnableFootIK)) && IsOn(weights, nameof(ProceduralAnimationWeights.EnableHintMovement));

                case nameof(ProceduralAnimationWeights.LookAtDirectionWeight):
                case nameof(ProceduralAnimationWeights.HeadLookDistance):
                case nameof(ProceduralAnimationWeights.HeadLookHeight):
                case nameof(ProceduralAnimationWeights.HeadLookSteerAmount):
                    return IsOn(weights, nameof(ProceduralAnimationWeights.EnableHeadLook));

                case nameof(ProceduralAnimationWeights.FrontalLeanWeight):
                case nameof(ProceduralAnimationWeights.MaxForwardLean):
                case nameof(ProceduralAnimationWeights.MaxBackwardLean):
                case nameof(ProceduralAnimationWeights.ForwardLeanSpeedDivisor):
                case nameof(ProceduralAnimationWeights.UseInvertedForwardLean):
                    return IsOn(weights, nameof(ProceduralAnimationWeights.EnableForwardLean));

                case nameof(ProceduralAnimationWeights.SideLeanWeight):
                case nameof(ProceduralAnimationWeights.MaxSideLean):
                case nameof(ProceduralAnimationWeights.SideLeanSpeedDivisor):
                case nameof(ProceduralAnimationWeights.SideLeanTwist):
                case nameof(ProceduralAnimationWeights.UseInvertedSideLean):
                    return IsOn(weights, nameof(ProceduralAnimationWeights.EnableSideLean));

                case nameof(ProceduralAnimationWeights.LeanSmoothTime):
                    return IsOn(weights, nameof(ProceduralAnimationWeights.EnableForwardLean)) || IsOn(weights, nameof(ProceduralAnimationWeights.EnableSideLean));

                default:
                    return true;
            }
        }

        private void DrawLimbOffsets()
        {
            if (!isLimbOffsetsOpen) return;

            DrawChildren(nameof(JUVehicleCharacterIK.LimbOffsets));
            GUILayout.Space(SectionSpace);
        }

        private void DrawFootPlacement()
        {
            if (!isFootPlacementOpen) return;

            SerializedProperty weights = serializedObject.FindProperty(nameof(JUVehicleCharacterIK.AnimationWeights));
            bool isFootIKEnabled = IsOn(weights, nameof(ProceduralAnimationWeights.EnableFootIK));
            bool isFootPlacementEnabled = IsOn(weights, nameof(ProceduralAnimationWeights.FootPlacement));

            if (!isFootIKEnabled || !isFootPlacementEnabled)
            {
                string disabledToggle = isFootIKEnabled ? "Foot Placement" : "Enable Foot IK";
                JUWizardStyles.DrawNotice($"{disabledToggle} is off in the Procedural Animation tab.", MessageType.Info);
            }

            EditorGUI.BeginDisabledGroup(!isFootIKEnabled || !isFootPlacementEnabled);
            DrawChildren(nameof(JUVehicleCharacterIK.FootPlacementOptions));
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }

        private void DrawRev()
        {
            if (!isRevOpen) return;

            if (GetIKTarget(nameof(JUVehicleCharacterIK.IKTargetPositions.RevPivotRotation)).objectReferenceValue == null)
            {
                JUWizardStyles.DrawNotice("The rev needs a Rev Pivot Rotation, assign it in the IK Targets tab.", MessageType.Info);
            }

            DrawChildren(nameof(JUVehicleCharacterIK.RevOptions));
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region DRIVER BODY
        private void DrawBodyInertia()
        {
            if (!isBodyInertiaOpen) return;

            DrawChildren(nameof(JUVehicleCharacterIK.BodyInertiaOptions), IsBodyInertiaFieldEnabled);
            GUILayout.Space(SectionSpace);
        }

        private static bool IsBodyInertiaFieldEnabled(SerializedProperty options, string fieldName)
        {
            switch (fieldName)
            {
                case nameof(BodyInertiaSettings.SpringFrequency):
                case nameof(BodyInertiaSettings.SpringDamping):
                    return IsOn(options, nameof(BodyInertiaSettings.EnableSpineLean))
                        || IsOn(options, nameof(BodyInertiaSettings.EnableHipsLean))
                        || IsOn(options, nameof(BodyInertiaSettings.EnableHipsMovement));

                case nameof(BodyInertiaSettings.SpineForwardLeanIntensity):
                case nameof(BodyInertiaSettings.SpineSideLeanIntensity):
                case nameof(BodyInertiaSettings.MaxSpineForwardLean):
                case nameof(BodyInertiaSettings.MaxSpineBackwardLean):
                case nameof(BodyInertiaSettings.MaxSpineSideLean):
                    return IsOn(options, nameof(BodyInertiaSettings.EnableSpineLean));

                case nameof(BodyInertiaSettings.HipsForwardLeanIntensity):
                case nameof(BodyInertiaSettings.HipsSideLeanIntensity):
                case nameof(BodyInertiaSettings.MaxHipsForwardLean):
                case nameof(BodyInertiaSettings.MaxHipsBackwardLean):
                case nameof(BodyInertiaSettings.MaxHipsSideLean):
                    return IsOn(options, nameof(BodyInertiaSettings.EnableHipsLean));

                case nameof(BodyInertiaSettings.HipsVerticalIntensity):
                case nameof(BodyInertiaSettings.HipsForwardIntensity):
                case nameof(BodyInertiaSettings.MaxHipsUpDistance):
                case nameof(BodyInertiaSettings.MaxHipsDownDistance):
                case nameof(BodyInertiaSettings.MaxHipsForwardDistance):
                case nameof(BodyInertiaSettings.MaxHipsBackwardDistance):
                    return IsOn(options, nameof(BodyInertiaSettings.EnableHipsMovement));

                default:
                    return true;
            }
        }

        private void DrawHipsCurve()
        {
            if (!isHipsCurveOpen) return;

            DrawChildren(nameof(JUVehicleCharacterIK.HipsCurveOptions), IsHipsCurveFieldEnabled);
            GUILayout.Space(SectionSpace);
        }

        private static bool IsHipsCurveFieldEnabled(SerializedProperty options, string fieldName)
        {
            return fieldName == nameof(HipsCurveSettings.EnableHipsCurveMovement) || IsOn(options, nameof(HipsCurveSettings.EnableHipsCurveMovement));
        }
        #endregion

        #region FIRST PERSON CAMERA
        private void DrawFirstPersonCamera()
        {
            if (!isFirstPersonCameraOpen) return;

            DrawChildren(nameof(JUVehicleCharacterIK.FirstPersonCameraOptions), IsFirstPersonCameraFieldEnabled);
            GUILayout.Space(SectionSpace);
        }

        private static bool IsFirstPersonCameraFieldEnabled(SerializedProperty options, string fieldName)
        {
            switch (fieldName)
            {
                case nameof(FirstPersonCameraSettings.CameraPosition):
                case nameof(FirstPersonCameraSettings.EnableFreeLook):
                    return true;

                case nameof(FirstPersonCameraSettings.FieldOfView):
                case nameof(FirstPersonCameraSettings.EnableHeadFollow):
                    return options.FindPropertyRelative(nameof(FirstPersonCameraSettings.CameraPosition)).objectReferenceValue != null;

                default:
                    return IsOn(options, nameof(FirstPersonCameraSettings.EnableFreeLook));
            }
        }
        #endregion

        #region SCENE HANDLES
        private void DrawExitPositionHandle()
        {
            Transform vehicle = CharacterIK.transform;
            Quaternion handleRotation = Tools.pivotRotation == PivotRotation.Local ? vehicle.rotation : Quaternion.identity;

            EditorGUI.BeginChangeCheck();
            Vector3 exitPosition = Handles.PositionHandle(vehicle.TransformPoint(CharacterIK.CharacterExitingPosition), handleRotation);

            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.Update();
                serializedObject.FindProperty(nameof(JUVehicleCharacterIK.CharacterExitingPosition)).vector3Value = vehicle.InverseTransformPoint(exitPosition);
                serializedObject.ApplyModifiedProperties();
            }
        }

        private void DrawIKTargetHandles()
        {
            serializedObject.Update();

            foreach (SerializedProperty ikTarget in GetChildren(nameof(JUVehicleCharacterIK.InverseKinematicTargetPositions)))
            {
                Transform targetTransform = ikTarget.objectReferenceValue as Transform;
                if (targetTransform == null) continue;

                Handles.Label(targetTransform.position, ikTarget.displayName);

                if (ikTarget.name == selectedTargetName)
                {
                    DrawTransformHandle(targetTransform);
                    continue;
                }

                float buttonSize = HandleUtility.GetHandleSize(targetTransform.position) * TargetButtonSize;

                if (Handles.Button(targetTransform.position, Quaternion.identity, buttonSize, buttonSize * 2, Handles.DotHandleCap))
                {
                    selectedTargetName = ikTarget.name;
                }
            }
        }

        private static void DrawTransformHandle(Transform targetTransform)
        {
            Vector3 position = targetTransform.position;
            Quaternion rotation = targetTransform.rotation;

            EditorGUI.BeginChangeCheck();
            Handles.TransformHandle(ref position, ref rotation);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(targetTransform, $"Move {targetTransform.name}");
                targetTransform.SetPositionAndRotation(position, rotation);
                PrefabUtility.RecordPrefabInstancePropertyModifications(targetTransform);
            }
        }
        #endregion

        #region UTILITIES
        private void DrawProperty(string propertyName)
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty(propertyName));
        }

        private void DrawChildren(string propertyName, Func<SerializedProperty, string, bool> isFieldEnabled = null)
        {
            SerializedProperty parent = serializedObject.FindProperty(propertyName);

            foreach (SerializedProperty child in GetChildren(propertyName))
            {
                EditorGUI.BeginDisabledGroup(isFieldEnabled != null && !isFieldEnabled(parent, child.name));
                EditorGUILayout.PropertyField(child, true);
                EditorGUI.EndDisabledGroup();
            }
        }

        private IEnumerable<SerializedProperty> GetChildren(string propertyName)
        {
            SerializedProperty child = serializedObject.FindProperty(propertyName);
            SerializedProperty endProperty = child.GetEndProperty();
            bool enterChildren = true;

            while (child.NextVisible(enterChildren) && !SerializedProperty.EqualContents(child, endProperty))
            {
                enterChildren = false;
                yield return child.Copy();
            }
        }

        private static bool IsOn(SerializedProperty parent, string toggleName)
        {
            return parent.FindPropertyRelative(toggleName).boolValue;
        }

        private static bool LoadTabState(string tabName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool($"{nameof(JUVehicleCharacterIKEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(JUVehicleCharacterIKEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif
