#if UNITY_EDITOR

using UnityEngine;
using UnityEditor;
using JUTPS.FX;
using JUTPSEditor;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(BodyLeanInert))]
    public class BodyLeanInertEditor : Editor
    {
        private BodyLeanInert BodyLean;

        private bool ShowSpine;
        private bool ShowSpeed;
        private bool ShowAcceleration;
        private bool ShowBrake;
        private bool ShowInput;
        private bool ShowLimits;
        private bool ShowSimulation;
        private bool ShowBodyDrop;
        private bool ShowGizmos;

        private void OnEnable()
        {
            BodyLean = (BodyLeanInert)target;

            ShowSpine = LoadFoldout(nameof(ShowSpine), true);
            ShowSpeed = LoadFoldout(nameof(ShowSpeed));
            ShowAcceleration = LoadFoldout(nameof(ShowAcceleration));
            ShowBrake = LoadFoldout(nameof(ShowBrake));
            ShowInput = LoadFoldout(nameof(ShowInput));
            ShowLimits = LoadFoldout(nameof(ShowLimits));
            ShowSimulation = LoadFoldout(nameof(ShowSimulation));
            ShowBodyDrop = LoadFoldout(nameof(ShowBodyDrop));
            ShowGizmos = LoadFoldout(nameof(ShowGizmos));
        }

        private void OnDisable()
        {
            SaveFoldout(nameof(ShowSpine), ShowSpine);
            SaveFoldout(nameof(ShowSpeed), ShowSpeed);
            SaveFoldout(nameof(ShowAcceleration), ShowAcceleration);
            SaveFoldout(nameof(ShowBrake), ShowBrake);
            SaveFoldout(nameof(ShowInput), ShowInput);
            SaveFoldout(nameof(ShowLimits), ShowLimits);
            SaveFoldout(nameof(ShowSimulation), ShowSimulation);
            SaveFoldout(nameof(ShowBodyDrop), ShowBodyDrop);
            SaveFoldout(nameof(ShowGizmos), ShowGizmos);
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle toolbarStyle = CustomEditorStyles.Toolbar();

            CustomEditorUtilities.JUTPSTitle("Body Lean");
            DrawGetSpineBonesButton();

            ShowSpine = GUILayout.Toggle(ShowSpine, "Spine", toolbarStyle);
            if (ShowSpine) DrawSpineSection();

            ShowSpeed = GUILayout.Toggle(ShowSpeed, "Speed", toolbarStyle);
            if (ShowSpeed)
            {
                DrawProperties(nameof(BodyLean.SpeedLeanIntensity));
            }

            ShowAcceleration = GUILayout.Toggle(ShowAcceleration, "Acceleration", toolbarStyle);
            if (ShowAcceleration)
            {
                DrawProperties(nameof(BodyLean.AccelerationLeanIntensity), nameof(BodyLean.SideLeanIntensity), nameof(BodyLean.AccelerationThreshold),
                    nameof(BodyLean.AccelerationSimulationSpeed));
            }

            ShowBrake = GUILayout.Toggle(ShowBrake, "Brake", toolbarStyle);
            if (ShowBrake)
            {
                DrawProperties(nameof(BodyLean.BrakeLeanIntensity), nameof(BodyLean.BrakeThreshold), nameof(BodyLean.BrakeFullDeceleration),
                    nameof(BodyLean.BrakeWhileInputWeight), nameof(BodyLean.BrakeSimulationSpeed));
            }

            ShowInput = GUILayout.Toggle(ShowInput, "Input", toolbarStyle);
            if (ShowInput) DrawInputSection();

            ShowLimits = GUILayout.Toggle(ShowLimits, "Limits", toolbarStyle);
            if (ShowLimits)
            {
                DrawProperties(nameof(BodyLean.MaxForwardLean), nameof(BodyLean.MaxBackwardLean), nameof(BodyLean.MaxLeftLean), nameof(BodyLean.MaxRightLean));
            }

            ShowSimulation = GUILayout.Toggle(ShowSimulation, "Simulation", toolbarStyle);
            if (ShowSimulation)
            {
                DrawProperties(nameof(BodyLean.SimulationSpeed));
            }

            ShowBodyDrop = GUILayout.Toggle(ShowBodyDrop, "Body Drop", toolbarStyle);
            if (ShowBodyDrop)
            {
                DrawProperties(nameof(BodyLean.JUFootPlacer), nameof(BodyLean.EnableBodyDrop), nameof(BodyLean.BodyDropIntensity));
            }

            ShowGizmos = GUILayout.Toggle(ShowGizmos, "Gizmos", toolbarStyle);
            if (ShowGizmos)
            {
                DrawProperties(nameof(BodyLean.ShowSpineGizmos), nameof(BodyLean.ShowLimitGizmos));
            }

            serializedObject.ApplyModifiedProperties();
        }

        #region SPINE
        private void DrawGetSpineBonesButton()
        {
            if (HasMissingSpineBones() == false) return;

            if (!BodyLean.anim || !BodyLean.anim.isHuman)
            {
                GUILayout.Label("Humanoid Animator not found, add the spine bones by hand.", CustomEditorStyles.ErrorStyle());
                return;
            }

            GUILayout.Label("Spine bones are missing.", CustomEditorStyles.WarningStyle());

            if (GUILayout.Button("Get Spine Bones"))
            {
                Undo.RecordObject(BodyLean, "Get Spine Bones");
                BodyLean.SetupHumanoidSpineBones();
                PrefabUtility.RecordPrefabInstancePropertyModifications(BodyLean);
                serializedObject.Update();
            }

            EditorGUILayout.Space();
        }

        private void DrawSpineSection()
        {
            DrawProperties(nameof(BodyLean.Root));

            SerializedProperty spineBones = serializedObject.FindProperty(nameof(BodyLean.SpineBones));
            int removeIndex = -1;

            for (int i = 0; i < spineBones.arraySize; i++)
            {
                if (DrawSpineBone(spineBones.GetArrayElementAtIndex(i))) removeIndex = i;
            }

            if (removeIndex >= 0) spineBones.DeleteArrayElementAtIndex(removeIndex);

            if (GUILayout.Button("Add Bone")) spineBones.arraySize++;

            DrawTotalWeights();
            EditorGUILayout.Space();
        }

        private bool DrawSpineBone(SerializedProperty spineBone)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(spineBone.FindPropertyRelative(nameof(BodyLeanInert.SpineBone.Bone)), GUIContent.none);
            bool isRemovePressed = GUILayout.Button("Remove", GUILayout.Width(60));
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.PropertyField(spineBone.FindPropertyRelative(nameof(BodyLeanInert.SpineBone.ForwardWeight)));
            EditorGUILayout.PropertyField(spineBone.FindPropertyRelative(nameof(BodyLeanInert.SpineBone.BackwardWeight)));
            EditorGUILayout.PropertyField(spineBone.FindPropertyRelative(nameof(BodyLeanInert.SpineBone.SideWeight)));

            EditorGUILayout.EndVertical();

            return isRemovePressed;
        }

        private void DrawTotalWeights()
        {
            if (BodyLean.SpineBones == null) return;

            float forwardWeight = 0;
            float backwardWeight = 0;
            float sideWeight = 0;

            foreach (BodyLeanInert.SpineBone spineBone in BodyLean.SpineBones)
            {
                forwardWeight += spineBone.ForwardWeight;
                backwardWeight += spineBone.BackwardWeight;
                sideWeight += spineBone.SideWeight;
            }

            EditorGUILayout.LabelField("Total Weights", "Forward " + forwardWeight.ToString("0.00") + "   Backward " + backwardWeight.ToString("0.00") + "   Side " + sideWeight.ToString("0.00"), EditorStyles.miniLabel);
        }

        private bool HasMissingSpineBones()
        {
            if (BodyLean.SpineBones == null || BodyLean.SpineBones.Length == 0) return true;

            foreach (BodyLeanInert.SpineBone spineBone in BodyLean.SpineBones)
            {
                if (!spineBone.Bone) return true;
            }

            return false;
        }
        #endregion

        #region INPUT
        private void DrawInputSection()
        {
            if (BodyLean.UsePlayerInput && BodyLean.TPSCharacter && BodyLean.TPSCharacter.IsPlayer == false)
            {
                GUILayout.Label("This character is not tagged as Player, it leans with the speed only.", CustomEditorStyles.WarningStyle());
            }

            DrawProperties(nameof(BodyLean.UsePlayerInput), nameof(BodyLean.InputLeanIntensity));
        }
        #endregion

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

        private static bool LoadFoldout(string foldoutName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool(nameof(BodyLeanInertEditor) + "." + foldoutName, defaultValue);
        }

        private static void SaveFoldout(string foldoutName, bool isOpen)
        {
            EditorPrefs.SetBool(nameof(BodyLeanInertEditor) + "." + foldoutName, isOpen);
        }
        #endregion
    }
}

#endif
