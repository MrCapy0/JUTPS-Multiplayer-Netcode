#if UNITY_EDITOR

using JUTPS.FX;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CanEditMultipleObjects]
    [CustomEditor(typeof(JUSkidmarkSystem))]
    public class JUSkidmarkSystemEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float SectionSpace = 6;

        private bool isSkidMarkOpen;
        private bool isAudioOpen;
        private bool isEventsOpen;
        private bool isStatesOpen;

        private void OnEnable()
        {
            isSkidMarkOpen = LoadTabState(nameof(isSkidMarkOpen), true);
            isAudioOpen = LoadTabState(nameof(isAudioOpen));
            isEventsOpen = LoadTabState(nameof(isEventsOpen));
            isStatesOpen = LoadTabState(nameof(isStatesOpen));
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isSkidMarkOpen), isSkidMarkOpen);
            SaveTabState(nameof(isAudioOpen), isAudioOpen);
            SaveTabState(nameof(isEventsOpen), isEventsOpen);
            SaveTabState(nameof(isStatesOpen), isStatesOpen);
        }

        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying && isStatesOpen;
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle tabStyle = CustomEditorStyles.Toolbar();
            CustomEditorUtilities.JUTPSTitle("Skidmark System");
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            isSkidMarkOpen = GUILayout.Toggle(isSkidMarkOpen, JUWizardIcons.Content("WheelCollider Icon", "Skid Mark"), tabStyle);
            DrawSkidMark();

            isAudioOpen = GUILayout.Toggle(isAudioOpen, JUWizardIcons.Content("AudioSource Icon", "Audio"), tabStyle);
            DrawAudio();

            isEventsOpen = GUILayout.Toggle(isEventsOpen, JUWizardIcons.Content("EventSystem Icon", "Events"), tabStyle);
            DrawEvents();

            if (Application.isPlaying)
            {
                isStatesOpen = GUILayout.Toggle(isStatesOpen, JUWizardIcons.Content("PlayButton", "States"), tabStyle);
                DrawStates();
            }

            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        #region SETTINGS
        private void DrawSkidMark()
        {
            if (!isSkidMarkOpen) return;

            DrawProperty(nameof(JUSkidmarkSystem.skidmarkPrefab));

            if (System.Array.Exists(targets, IsSkidmarkPrefabMissing))
            {
                GUILayout.Label("Skidmark Prefab is missing.", CustomEditorStyles.WarningStyle());
            }

            DrawProperty(nameof(JUSkidmarkSystem.wheelCollider));

            if (System.Array.Exists(targets, IsWheelColliderMissing))
            {
                GUILayout.Label("Wheel Collider is missing and there is none on the parents.", CustomEditorStyles.WarningStyle());
            }

            DrawProperty(nameof(JUSkidmarkSystem.skidThreshold));
            DrawProperty(nameof(JUSkidmarkSystem.skidSpawnRate));
            DrawProperty(nameof(JUSkidmarkSystem.skidOffset));
            DrawProperty(nameof(JUSkidmarkSystem.driftFactor));
            DrawProperty(nameof(JUSkidmarkSystem.brakeThreshold));
            DrawProperty(nameof(JUSkidmarkSystem.rpmThreshold));
            DrawProperty(nameof(JUSkidmarkSystem.InvertSkidDirection));
            GUILayout.Space(SectionSpace);
        }

        private void DrawAudio()
        {
            if (!isAudioOpen) return;

            DrawProperty(nameof(JUSkidmarkSystem.SkidAudioSource));
            DrawProperty(nameof(JUSkidmarkSystem.SkidAudioClip));
            DrawProperty(nameof(JUSkidmarkSystem.MaxVolume));
            DrawProperty(nameof(JUSkidmarkSystem.AudioSpeed));
            GUILayout.Space(SectionSpace);
        }

        private void DrawEvents()
        {
            if (!isEventsOpen) return;

            DrawProperty(nameof(JUSkidmarkSystem.OnStartSkidmark));
            DrawProperty(nameof(JUSkidmarkSystem.OnPerformSkidmark));
            DrawProperty(nameof(JUSkidmarkSystem.OnStopSkidmark));
            GUILayout.Space(SectionSpace);
        }

        private static bool IsSkidmarkPrefabMissing(Object targetObject)
        {
            return ((JUSkidmarkSystem)targetObject).skidmarkPrefab == null;
        }

        private static bool IsWheelColliderMissing(Object targetObject)
        {
            JUSkidmarkSystem skidmarkSystem = (JUSkidmarkSystem)targetObject;
            return skidmarkSystem.wheelCollider == null && skidmarkSystem.GetComponentInParent<WheelCollider>(true) == null;
        }
        #endregion

        #region STATES
        private void DrawStates()
        {
            if (!isStatesOpen) return;

            EditorGUI.BeginDisabledGroup(true);

            foreach (Object targetObject in targets)
            {
                string label = targets.Length > 1 ? $"{targetObject.name} Is Skidding" : "Is Skidding";
                EditorGUILayout.Toggle(label, ((JUSkidmarkSystem)targetObject).IsSkidding);
            }

            EditorGUI.EndDisabledGroup();
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region UTILITIES
        private void DrawProperty(string propertyName)
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty(propertyName));
        }

        private static bool LoadTabState(string tabName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool($"{nameof(JUSkidmarkSystemEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(JUSkidmarkSystemEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif
