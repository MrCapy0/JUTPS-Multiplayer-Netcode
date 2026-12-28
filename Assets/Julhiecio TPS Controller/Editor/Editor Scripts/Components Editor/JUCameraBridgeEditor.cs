#if UNITY_EDITOR

using JUTPS.CameraSystems;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUCameraBridge))]
    public class JUCameraBridgeEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            CustomEditorUtilities.JUTPSTitle("Camera Bridge");

            SerializedProperty playerCamera = DrawProperty(nameof(JUCameraBridge.PlayerCamera));
            if (playerCamera.objectReferenceValue == null)
            {
                GUILayout.Label("The camera with the MainCamera tag will be used.", EditorStyles.wordWrappedMiniLabel);
            }

            DrawProperty(nameof(JUCameraBridge.CrosshairRaycastLayerMask));
            DrawProperty(nameof(JUCameraBridge.LockCursor));
            DrawProperty(nameof(JUCameraBridge.HideCursor));

            SerializedProperty recoilReaction = DrawProperty(nameof(JUCameraBridge.CameraRecoilReaction));

            EditorGUI.BeginDisabledGroup(!recoilReaction.boolValue);
            DrawProperty(nameof(JUCameraBridge.CameraRecoilSensibility));
            DrawProperty(nameof(JUCameraBridge.OnRecoil));
            EditorGUI.EndDisabledGroup();

            serializedObject.ApplyModifiedProperties();
        }

        private SerializedProperty DrawProperty(string propertyName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            EditorGUILayout.PropertyField(property);

            return property;
        }
    }
}

#endif
