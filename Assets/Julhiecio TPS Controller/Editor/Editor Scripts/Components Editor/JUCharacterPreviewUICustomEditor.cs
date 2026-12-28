
#if UNITY_EDITOR

using UnityEditor;
using UnityEngine;
using JUTPS.UI;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUUICharacterPreview))]
    public class JUUICharacterViewEditor : Editor
    {
        private bool _isCharacterSettingsOpen;
        private bool _isCameraSettingsOpen;
        private bool _isRotationSettingsOpen;
        private bool _isBackgroundSettingsOpen;
        private JUUICharacterPreview CharacterView;

        private void OnEnable()
        {
            _isCharacterSettingsOpen = EditorPrefs.GetBool($"{nameof(JUUICharacterViewEditor)}.{nameof(_isCharacterSettingsOpen)}");
            _isCameraSettingsOpen = EditorPrefs.GetBool($"{nameof(JUUICharacterViewEditor)}.{nameof(_isCameraSettingsOpen)}");
            _isRotationSettingsOpen = EditorPrefs.GetBool($"{nameof(JUUICharacterViewEditor)}.{nameof(_isRotationSettingsOpen)}");
            _isBackgroundSettingsOpen = EditorPrefs.GetBool($"{nameof(JUUICharacterViewEditor)}.{nameof(_isBackgroundSettingsOpen)}");

            CharacterView = (JUUICharacterPreview)target;
        }

        private void OnDisable()
        {
            EditorPrefs.SetBool($"{nameof(JUUICharacterViewEditor)}.{nameof(_isCharacterSettingsOpen)}", _isCharacterSettingsOpen);
            EditorPrefs.SetBool($"{nameof(JUUICharacterViewEditor)}.{nameof(_isCameraSettingsOpen)}", _isCameraSettingsOpen);
            EditorPrefs.SetBool($"{nameof(JUUICharacterViewEditor)}.{nameof(_isRotationSettingsOpen)}", _isRotationSettingsOpen);
            EditorPrefs.SetBool($"{nameof(JUUICharacterViewEditor)}.{nameof(_isBackgroundSettingsOpen)}", _isBackgroundSettingsOpen);
        }

        private static GUIContent Icon(string name, string text)
        {
            GUIContent content = EditorGUIUtility.IconContent(name);
            content.text = " " + text;
            return content;
        }

        public override void OnInspectorGUI()
        {
            using JUTPSEditor.JUInspectorScope inspectorScope = new JUTPSEditor.JUInspectorScope();

            serializedObject.Update();

            var toolbarStyle = JUTPSEditor.CustomEditorStyles.Toolbar();
            JUTPSEditor.CustomEditorUtilities.JUTPSTitle("Character Preview UI");

            EditorGUIUtility.SetIconSize(new Vector2(16, 16));

            _isCharacterSettingsOpen = GUILayout.Toggle(_isCharacterSettingsOpen, Icon("Avatar Icon", "Character"), toolbarStyle);
            CharacterSettings();

            _isCameraSettingsOpen = GUILayout.Toggle(_isCameraSettingsOpen, Icon("Camera Icon", "Camera"), toolbarStyle);
            CameraSettings();

            _isRotationSettingsOpen = GUILayout.Toggle(_isRotationSettingsOpen, Icon("RotateTool", "Rotation"), toolbarStyle);
            RotationSettings();

            _isBackgroundSettingsOpen = GUILayout.Toggle(_isRotationSettingsOpen, Icon("RotateTool", "Background"), toolbarStyle);
            BackgroundSettings();

            EditorGUIUtility.SetIconSize(Vector2.zero);

            serializedObject.ApplyModifiedProperties();
        }

        private void CharacterSettings()
        {
            if (!_isCharacterSettingsOpen)
                return;

            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(CharacterView.PlayerTag)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(CharacterView.CharacterLayer)));

            if (CharacterView.CharacterLayer < 0 || CharacterView.CharacterLayer > 31)
                EditorGUILayout.HelpBox("Character Layer must be between 0 and 31.", MessageType.Warning);
            else if (CharacterView.CharacterLayer == 5)
                EditorGUILayout.HelpBox("Avoid using the UI layer for the character preview.", MessageType.Warning);
        }

        private void CameraSettings()
        {
            if (!_isCameraSettingsOpen)
                return;

            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(CharacterView.CameraOffset)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(CharacterView.CameraDistance)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(CharacterView.CameraFieldOfView)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(CharacterView.AntiAliasing)));

            if (CharacterView.CameraDistance <= 0)
                EditorGUILayout.HelpBox("Camera Distance should be greater than zero.", MessageType.Warning);

            if (CharacterView.CameraFieldOfView <= 0 || CharacterView.CameraFieldOfView >= 180)
                EditorGUILayout.HelpBox("Camera Field Of View must be between 0 and 180 degrees.", MessageType.Warning);
        }

        private void RotationSettings()
        {
            if (!_isRotationSettingsOpen)
                return;

            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(CharacterView.RotationSensitivity)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(CharacterView.RotationSmoothness)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(CharacterView.InvertRotation)));

            if (CharacterView.RotationSensitivity < 0)
                EditorGUILayout.HelpBox("Rotation Sensitivity should not be negative.", MessageType.Warning);
        }

        private void BackgroundSettings()
        {
            if (!_isBackgroundSettingsOpen)
                return;

            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(CharacterView.Background)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(CharacterView.BackgroundRotationIntensity)));

            EditorGUILayout.HelpBox("If you don't want this effect, set the ''Background'' variable to empty.", MessageType.Info);
        }
    }
}

#endif
