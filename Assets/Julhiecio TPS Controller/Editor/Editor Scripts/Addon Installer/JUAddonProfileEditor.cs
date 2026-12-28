#if UNITY_EDITOR

using UnityEditor;
using UnityEngine;

namespace JUTPSEditor.JUAddonInstallationWizard
{
    [CustomEditor(typeof(JUAddonProfile))]
    public class JUAddonProfileEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            DrawPropertiesExcluding(serializedObject, "m_Script", nameof(JUAddonProfile.InstalledMarkerGuid));
            DrawInstalledMarkerField();

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawInstalledMarkerField()
        {
            SerializedProperty markerGuidProperty = serializedObject.FindProperty(nameof(JUAddonProfile.InstalledMarkerGuid));
            Object marker = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(markerGuidProperty.stringValue));

            GUIContent markerLabel = new GUIContent("Installed Marker", "Any asset that comes inside the package. While it exists in the project, the addon shows as installed.");

            EditorGUI.BeginChangeCheck();
            Object selectedMarker = EditorGUILayout.ObjectField(markerLabel, marker, typeof(Object), false);

            if (EditorGUI.EndChangeCheck())
            {
                markerGuidProperty.stringValue = selectedMarker ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(selectedMarker)) : string.Empty;
            }

            if (!marker && !string.IsNullOrEmpty(markerGuidProperty.stringValue))
            {
                EditorGUILayout.LabelField(" ", "Not in this project (" + markerGuidProperty.stringValue + ")", EditorStyles.miniLabel);
            }
        }
    }
}

#endif
