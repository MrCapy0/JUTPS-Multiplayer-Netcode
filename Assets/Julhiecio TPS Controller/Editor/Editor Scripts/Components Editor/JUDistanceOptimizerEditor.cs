#if UNITY_EDITOR

using UnityEditor;
using UnityEngine;
using JUTPS.Optimization;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUDistanceOptimizer))]
    public class JUDistanceOptimizerEditor : Editor
    {
        private bool _isGeneralSettingsOpen;
        private bool _isEventsSettingsOpen;

        private void OnEnable()
        {
            _isGeneralSettingsOpen = EditorPrefs.GetBool($"{nameof(JUDistanceOptimizerEditor)}.{nameof(_isGeneralSettingsOpen)}", true);
            _isEventsSettingsOpen = EditorPrefs.GetBool($"{nameof(JUDistanceOptimizerEditor)}.{nameof(_isEventsSettingsOpen)}", true);
        }

        private void OnDestroy()
        {
            EditorPrefs.SetBool($"{nameof(JUDistanceOptimizerEditor)}.{nameof(_isGeneralSettingsOpen)}", _isGeneralSettingsOpen);
            EditorPrefs.SetBool($"{nameof(JUDistanceOptimizerEditor)}.{nameof(_isEventsSettingsOpen)}", _isEventsSettingsOpen);
        }

        private static GUIContent Icon(string name, string text)
        {
            var content = EditorGUIUtility.IconContent(name);
            content.text = " " + text;
            return content;
        }

        public override void OnInspectorGUI()
        {
            using JUTPSEditor.JUInspectorScope inspectorScope = new JUTPSEditor.JUInspectorScope();

            serializedObject.Update();

            var toolbarStyle = JUTPSEditor.CustomEditorStyles.Toolbar();
            JUTPSEditor.CustomEditorUtilities.JUTPSTitle("Distance Optimizer");

            EditorGUIUtility.SetIconSize(new Vector2(16, 16));

            _isGeneralSettingsOpen = GUILayout.Toggle(_isGeneralSettingsOpen, Icon("SettingsIcon", "General Settings"), toolbarStyle);
            GeneralSettings();

            _isEventsSettingsOpen = GUILayout.Toggle(_isEventsSettingsOpen, Icon("EventSystem Icon", "Distance Events"), toolbarStyle);
            EventsSettings();

            EditorGUIUtility.SetIconSize(Vector2.zero);

            serializedObject.ApplyModifiedProperties();
        }

        private void GeneralSettings()
        {
            if (!_isGeneralSettingsOpen) return;

            EditorGUI.indentLevel++;

            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(JUDistanceOptimizer.ReferenceCamera)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(JUDistanceOptimizer.CheckInterval)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(JUDistanceOptimizer.MaxAnimatorUpdatesPerFrame)));

            EditorGUI.indentLevel--;
            EditorGUILayout.Space();
        }

        private void EventsSettings()
        {
            if (!_isEventsSettingsOpen) return;

            EditorGUI.indentLevel++;

            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(JUDistanceOptimizer.Events)), new GUIContent("Optimization Events"), true);

            EditorGUI.indentLevel--;
            EditorGUILayout.Space();
        }
    }
}

#endif