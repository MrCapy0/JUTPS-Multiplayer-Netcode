#if UNITY_EDITOR

using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    [CustomEditor(typeof(JUCharacterSetupProfile))]
    public class JUCharacterSetupProfileEditor : Editor
    {
        private enum Tab { Character, AI, Items }

        private static readonly string[] TabNames = { "Character", "AI", "Items" };

        private Tab currentTab;

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            EditorGUIUtility.SetIconSize(new Vector2(16, 16));

            try
            {
                DrawProfile((JUCharacterSetupProfile)target);
            }
            finally
            {
                EditorGUIUtility.SetIconSize(Vector2.zero);
            }
        }

        private void DrawProfile(JUCharacterSetupProfile profile)
        {
            currentTab = (Tab)GUILayout.Toolbar((int)currentTab, TabNames, CustomEditorStyles.Toolbar());
            GUILayout.Space(4);

            EditorGUILayout.BeginVertical(JUWizardStyles.Panel);

            switch (currentTab)
            {
                case Tab.Character:
                    JUModuleDrawer.DrawAimRotationCenterState(profile);
                    JUModuleDrawer.DrawHitboxSetup(profile);
                    GUILayout.Space(4);
                    JUModuleDrawer.DrawModules(profile, JUModuleCategory.Character, isEditing: true);
                    JUModuleDrawer.DrawFootstepSounds(profile, serializedObject);
                    JUModuleDrawer.DrawAddScript(profile, JUModuleCategory.Character);
                    JUModuleDrawer.DrawMissingDefaultScripts(profile, JUModuleCategory.Character);
                    break;
                case Tab.AI:
                    JUModuleDrawer.DrawModules(profile, JUModuleCategory.AI, isEditing: true);
                    JUModuleDrawer.DrawAddScript(profile, JUModuleCategory.AI);
                    JUModuleDrawer.DrawMissingDefaultScripts(profile, JUModuleCategory.AI);
                    break;
                case Tab.Items:
                    JUModuleDrawer.DrawItems(profile, allowRemove: true);
                    break;
            }

            EditorGUILayout.EndVertical();
        }
    }
}

#endif
