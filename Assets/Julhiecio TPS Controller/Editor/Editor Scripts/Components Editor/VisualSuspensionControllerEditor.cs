#if UNITY_EDITOR

using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(VisualSuspensionController))]
    public class VisualSuspensionControllerEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float SectionSpace = 6;

        private bool isForkPartOpen;
        private bool isForkAxisOpen;
        private bool isWheelOpen;

        private VisualSuspensionController duplicatedWheelController;

        private VisualSuspensionController Suspension => (VisualSuspensionController)target;
        private bool IsLookAtOnly => GetPartMode() == VisualSuspensionController.ForkPartMode.LookAtOnly;

        private void OnEnable()
        {
            isForkPartOpen = LoadTabState(nameof(isForkPartOpen), true);
            isForkAxisOpen = LoadTabState(nameof(isForkAxisOpen));
            isWheelOpen = LoadTabState(nameof(isWheelOpen));

            Undo.undoRedoPerformed += FindDuplicatedWheelController;
            FindDuplicatedWheelController();
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isForkPartOpen), isForkPartOpen);
            SaveTabState(nameof(isForkAxisOpen), isForkAxisOpen);
            SaveTabState(nameof(isWheelOpen), isWheelOpen);

            Undo.undoRedoPerformed -= FindDuplicatedWheelController;
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle tabStyle = CustomEditorStyles.Toolbar();
            CustomEditorUtilities.JUTPSTitle("Visual Suspension");
            DrawWarnings();

            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            isForkPartOpen = GUILayout.Toggle(isForkPartOpen, JUWizardIcons.Content("Prefab Icon", "Fork Part"), tabStyle);
            DrawForkPart();

            if (!IsLookAtOnly)
            {
                isForkAxisOpen = GUILayout.Toggle(isForkAxisOpen, JUWizardIcons.Content("Transform Icon", "Fork Axis"), tabStyle);
                DrawForkAxis();
            }

            isWheelOpen = GUILayout.Toggle(isWheelOpen, JUWizardIcons.Content("WheelCollider Icon", "Wheel"), tabStyle);
            DrawWheel();

            EditorGUIUtility.SetIconSize(Vector2.zero);

            if (serializedObject.ApplyModifiedProperties())
            {
                FindDuplicatedWheelController();
            }
        }

        #region WARNINGS
        private void DrawWarnings()
        {
            if (IsReferenceMissing(nameof(VisualSuspensionController.WheelVisual)))
            {
                GUILayout.Label("Wheel Visual is missing, the suspension will not work.", CustomEditorStyles.WarningStyle());
            }

            if (IsLookAtOnly) return;

            if (IsReferenceMissing(nameof(VisualSuspensionController.ForkAxisReference)))
            {
                GUILayout.Label("Fork Axis Reference is missing, the suspension will not work.", CustomEditorStyles.WarningStyle());
            }

            SerializedProperty enableWheelMovement = serializedObject.FindProperty(nameof(VisualSuspensionController.EnableWheelMovement));

            if (enableWheelMovement.boolValue && IsReferenceMissing(nameof(VisualSuspensionController.WheelColliderSource)))
            {
                GUILayout.Label("Wheel Collider Source is missing, the wheel will not move.", CustomEditorStyles.WarningStyle());
            }

            if (duplicatedWheelController != null)
            {
                GUILayout.Label($"{duplicatedWheelController.name} already moves this wheel. Keep Enable Wheel Movement on only one of them.", CustomEditorStyles.WarningStyle());
            }
        }

        private bool IsReferenceMissing(string propertyName)
        {
            return serializedObject.FindProperty(propertyName).objectReferenceValue == null;
        }

        private void FindDuplicatedWheelController()
        {
            duplicatedWheelController = null;
            if (target == null || !IsMovingWheel(Suspension)) return;

            foreach (VisualSuspensionController otherSuspension in Suspension.transform.root.GetComponentsInChildren<VisualSuspensionController>(true))
            {
                if (otherSuspension == Suspension || !IsMovingWheel(otherSuspension)) continue;
                if (otherSuspension.WheelVisual != Suspension.WheelVisual) continue;

                duplicatedWheelController = otherSuspension;
                return;
            }
        }

        private static bool IsMovingWheel(VisualSuspensionController suspension)
        {
            if (suspension.PartMode == VisualSuspensionController.ForkPartMode.LookAtOnly) return false;

            return suspension.EnableWheelMovement && suspension.WheelVisual != null;
        }
        #endregion

        #region FORK PART
        private void DrawForkPart()
        {
            if (!isForkPartOpen) return;

            DrawProperty(nameof(VisualSuspensionController.ForkPart));
            DrawProperty(nameof(VisualSuspensionController.PartMode));

            VisualSuspensionController.ForkPartMode partMode = GetPartMode();
            GUILayout.Label(GetPartModeDescription(partMode), EditorStyles.wordWrappedMiniLabel);

            bool isStretchToWheel = partMode == VisualSuspensionController.ForkPartMode.StretchToWheel;

            if (IsLookAtOnly || isStretchToWheel || GetOrientation() != VisualSuspensionController.ForkPartOrientation.None)
            {
                DrawProperty(nameof(VisualSuspensionController.PartLocalAxis));
            }

            DrawOrientation();

            if (isStretchToWheel)
            {
                DrawStretch();
            }

            if (partMode == VisualSuspensionController.ForkPartMode.FollowWheel)
            {
                DrawProperty(nameof(VisualSuspensionController.FollowOffset));
            }

            if (!IsLookAtOnly)
            {
                DrawProperty(nameof(VisualSuspensionController.EnablePartAxisLock));
            }

            GUILayout.Space(SectionSpace);
        }

        private void DrawOrientation()
        {
            if (!IsLookAtOnly)
            {
                DrawProperty(nameof(VisualSuspensionController.Orientation));
                if (GetOrientation() == VisualSuspensionController.ForkPartOrientation.None) return;
            }

            DrawProperty(nameof(VisualSuspensionController.UseInvertedAim));

            if (!IsLookAtOnly && GetOrientation() == VisualSuspensionController.ForkPartOrientation.LookAtWheel)
            {
                DrawProperty(nameof(VisualSuspensionController.AimHeightOffset));
            }

            DrawProperty(nameof(VisualSuspensionController.UseParentPlaneConstraint));
            DrawProperty(nameof(VisualSuspensionController.AngleOffset));
        }

        private void DrawStretch()
        {
            DrawProperty(nameof(VisualSuspensionController.StretchEndOffset));
            SerializedProperty enableStretchClamp = DrawProperty(nameof(VisualSuspensionController.EnableStretchClamp));

            EditorGUI.BeginDisabledGroup(!enableStretchClamp.boolValue);
            DrawProperty(nameof(VisualSuspensionController.MinStretchRatio));
            DrawProperty(nameof(VisualSuspensionController.MaxStretchRatio));
            EditorGUI.EndDisabledGroup();
        }

        private static string GetPartModeDescription(VisualSuspensionController.ForkPartMode partMode)
        {
            switch (partMode)
            {
                case VisualSuspensionController.ForkPartMode.StretchToWheel:
                    return "Scales the piece so it always reaches the wheel.";
                case VisualSuspensionController.ForkPartMode.FollowWheel:
                    return "Moves the piece together with the wheel.";
                case VisualSuspensionController.ForkPartMode.LookAtOnly:
                    return "Only rotates the piece to the wheel, for rear pieces like the swingarm.";
                default:
                    return "Does not stretch or follow, only the orientation and the axis lock are applied.";
            }
        }
        #endregion

        #region FORK AXIS
        private void DrawForkAxis()
        {
            if (!isForkAxisOpen) return;

            DrawProperty(nameof(VisualSuspensionController.ForkAxisReference));
            DrawProperty(nameof(VisualSuspensionController.ForkAxisDirection));
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region WHEEL
        private void DrawWheel()
        {
            if (!isWheelOpen) return;

            DrawProperty(nameof(VisualSuspensionController.WheelVisual));

            if (!IsLookAtOnly)
            {
                DrawProperty(nameof(VisualSuspensionController.WheelColliderSource));
                DrawWheelMovement();
            }

            GUILayout.Space(SectionSpace);
        }

        private void DrawWheelMovement()
        {
            SerializedProperty enableWheelMovement = DrawProperty(nameof(VisualSuspensionController.EnableWheelMovement));
            EditorGUI.BeginDisabledGroup(!enableWheelMovement.boolValue);

            DrawProperty(nameof(VisualSuspensionController.WheelAxisOffset));
            SerializedProperty enableWheelAxisLock = DrawProperty(nameof(VisualSuspensionController.EnableWheelAxisLock));

            EditorGUI.BeginDisabledGroup(!enableWheelAxisLock.boolValue);
            DrawProperty(nameof(VisualSuspensionController.TravelProjection));
            SerializedProperty enableWheelTravelLimit = DrawProperty(nameof(VisualSuspensionController.EnableWheelTravelLimit));

            EditorGUI.BeginDisabledGroup(!enableWheelTravelLimit.boolValue);
            DrawProperty(nameof(VisualSuspensionController.MaxCompression));
            DrawProperty(nameof(VisualSuspensionController.MaxExtension));
            EditorGUI.EndDisabledGroup();

            DrawProperty(nameof(VisualSuspensionController.WheelTravelSmoothTime));
            EditorGUI.EndDisabledGroup();

            EditorGUI.EndDisabledGroup();
        }
        #endregion

        #region UTILITIES
        private VisualSuspensionController.ForkPartMode GetPartMode()
        {
            return (VisualSuspensionController.ForkPartMode)serializedObject.FindProperty(nameof(VisualSuspensionController.PartMode)).enumValueIndex;
        }

        private VisualSuspensionController.ForkPartOrientation GetOrientation()
        {
            return (VisualSuspensionController.ForkPartOrientation)serializedObject.FindProperty(nameof(VisualSuspensionController.Orientation)).enumValueIndex;
        }

        private SerializedProperty DrawProperty(string propertyName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            EditorGUILayout.PropertyField(property);

            return property;
        }

        private static bool LoadTabState(string tabName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool($"{nameof(VisualSuspensionControllerEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(VisualSuspensionControllerEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif
