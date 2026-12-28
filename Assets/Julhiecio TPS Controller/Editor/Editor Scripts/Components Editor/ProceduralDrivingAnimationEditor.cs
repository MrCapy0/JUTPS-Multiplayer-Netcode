#if UNITY_EDITOR

using JUTPS.FX;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(ProceduralDrivingAnimation))]
    public class ProceduralDrivingAnimationEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float SectionSpace = 6;

        private bool isAnimationsOpen;
        private bool isFootPlacerOpen;
        private bool isSpineLeanOpen;

        private void OnEnable()
        {
            isAnimationsOpen = LoadTabState(nameof(isAnimationsOpen), true);
            isFootPlacerOpen = LoadTabState(nameof(isFootPlacerOpen));
            isSpineLeanOpen = LoadTabState(nameof(isSpineLeanOpen));
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isAnimationsOpen), isAnimationsOpen);
            SaveTabState(nameof(isFootPlacerOpen), isFootPlacerOpen);
            SaveTabState(nameof(isSpineLeanOpen), isSpineLeanOpen);
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle tabStyle = CustomEditorStyles.Toolbar();
            CustomEditorUtilities.JUTPSTitle("Procedural Driving Animation");
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            SerializedProperty enabledProperty = DrawProperty(nameof(ProceduralDrivingAnimation.Enabled));
            GUILayout.Label("The values of each vehicle are in its JU Vehicle Character IK.", EditorStyles.wordWrappedMiniLabel);
            GUILayout.Space(SectionSpace);

            isAnimationsOpen = GUILayout.Toggle(isAnimationsOpen, JUWizardIcons.Content("AnimationClip Icon", "Animations"), tabStyle);
            DrawAnimations(enabledProperty.boolValue);

            isFootPlacerOpen = GUILayout.Toggle(isFootPlacerOpen, JUWizardIcons.Content("Transform Icon", "Foot Placer"), tabStyle);
            DrawFootPlacer(enabledProperty.boolValue);

            isSpineLeanOpen = GUILayout.Toggle(isSpineLeanOpen, JUWizardIcons.Content("Avatar Icon", "Spine Lean"), tabStyle);
            DrawSpineLean(enabledProperty.boolValue);

            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        #region SETTINGS
        private void DrawAnimations(bool isEnabled)
        {
            if (!isAnimationsOpen) return;

            EditorGUI.BeginDisabledGroup(!isEnabled);
            DrawProperty(nameof(ProceduralDrivingAnimation.EnableHandIK));
            DrawProperty(nameof(ProceduralDrivingAnimation.EnableFootIK));
            DrawProperty(nameof(ProceduralDrivingAnimation.EnableHeadLookAt));
            DrawProperty(nameof(ProceduralDrivingAnimation.EnableHintMovement));
            DrawProperty(nameof(ProceduralDrivingAnimation.EnableRevAnimation));
            DrawProperty(nameof(ProceduralDrivingAnimation.EnableBodyInertia));
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }

        private void DrawFootPlacer(bool isEnabled)
        {
            if (!isFootPlacerOpen) return;

            EditorGUI.BeginDisabledGroup(!isEnabled);
            SerializedProperty footPlacer = DrawProperty(nameof(ProceduralDrivingAnimation.FootPlacer));

            EditorGUI.BeginDisabledGroup(!footPlacer.boolValue);
            DrawProperty(nameof(ProceduralDrivingAnimation.EnableLeftFootPlacer));
            DrawProperty(nameof(ProceduralDrivingAnimation.EnableRightFootPlacer));
            DrawProperty(nameof(ProceduralDrivingAnimation.GroundLayer));
            EditorGUI.EndDisabledGroup();
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }

        private void DrawSpineLean(bool isEnabled)
        {
            if (!isSpineLeanOpen) return;

            EditorGUI.BeginDisabledGroup(!isEnabled);
            SerializedProperty spineLean = DrawProperty("SpineLean");

            EditorGUI.BeginDisabledGroup(!spineLean.boolValue);
            DrawProperty("ForwardLeanAxis");
            DrawProperty("SidesLeanAxis");
            DrawProperty(nameof(ProceduralDrivingAnimation.InvertForwardLean));
            DrawProperty(nameof(ProceduralDrivingAnimation.InvertSideLean));
            EditorGUI.EndDisabledGroup();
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
            return EditorPrefs.GetBool($"{nameof(ProceduralDrivingAnimationEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(ProceduralDrivingAnimationEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif
