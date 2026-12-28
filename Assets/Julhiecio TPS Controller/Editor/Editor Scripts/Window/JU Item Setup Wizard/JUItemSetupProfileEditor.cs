#if UNITY_EDITOR

using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    [CustomEditor(typeof(JUItemSetupProfile))]
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public partial class JUItemSetupProfileEditor : Editor
    {
        private static readonly string[] HiddenProperties = { "m_Script", "ItemType", "ItemLayer", "Modules", "Points" };

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            EditorGUIUtility.SetIconSize(new Vector2(16, 16));

            try
            {
                DrawProfile((JUItemSetupProfile)target);
            }
            finally
            {
                EditorGUIUtility.SetIconSize(Vector2.zero);
            }
        }

        private void DrawProfile(JUItemSetupProfile profile)
        {
            EditorGUILayout.BeginVertical(JUWizardStyles.Panel);

            DrawItemType(profile);
            DrawSettings();

            GUILayout.Space(4);
            JUModuleDrawer.DrawModules(profile, profile.Modules, JUModuleCategory.Item, isEditing: true);
            JUModuleDrawer.DrawAddScript(profile, profile.Modules, JUModuleCategory.Item);
            DrawMissingDefaultScripts(profile);

            EditorGUILayout.EndVertical();
        }

        private static void DrawItemType(JUItemSetupProfile profile)
        {
            EditorGUILayout.LabelField("Item", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            JUItemType itemType = (JUItemType)EditorGUILayout.EnumPopup("Item Type", profile.ItemType);

            if (!EditorGUI.EndChangeCheck()) return;

            Undo.RecordObject(profile, "Change Item Type");
            profile.SetItemType(itemType);
            EditorUtility.SetDirty(profile);
            GUIUtility.ExitGUI();
        }

        private void DrawSettings()
        {
            serializedObject.Update();

            SerializedProperty layerProperty = serializedObject.FindProperty("ItemLayer");

            if (layerProperty != null)
            {
                EditorGUI.BeginChangeCheck();
                int layer = EditorGUILayout.LayerField("Item Layer", layerProperty.intValue);

                if (EditorGUI.EndChangeCheck()) layerProperty.intValue = layer;
            }

            DrawPropertiesExcluding(serializedObject, HiddenProperties);
            serializedObject.ApplyModifiedProperties();
        }

        public static void DrawMissingDefaultScripts(JUItemSetupProfile profile)
        {
            int missingModuleCount = profile.CountMissingDefaultModules();
            if (missingModuleCount == 0) return;

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            if (GUILayout.Button($"Add Missing Default Scripts [{missingModuleCount}]", EditorStyles.miniButton))
            {
                Undo.RecordObject(profile, "Add Missing Default Scripts");
                profile.AddMissingDefaultModules();
                EditorUtility.SetDirty(profile);
                GUI.changed = true;
                GUIUtility.ExitGUI();
            }

            EditorGUILayout.EndHorizontal();
        }
    }
}

#endif
