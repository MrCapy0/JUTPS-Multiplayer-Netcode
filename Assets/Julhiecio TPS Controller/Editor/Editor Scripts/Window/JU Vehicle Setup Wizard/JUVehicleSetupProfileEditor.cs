#if UNITY_EDITOR

using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    [CustomEditor(typeof(JUVehicleSetupProfile))]
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public partial class JUVehicleSetupProfileEditor : Editor
    {
        private static readonly string[] HiddenProperties = { "m_Script", "VehicleType", "Modules" };
        private static readonly JUModuleCategory[] ModuleCategories = { JUModuleCategory.Vehicle, JUModuleCategory.VehicleDriver, JUModuleCategory.VehicleAbility, JUModuleCategory.VehicleAI };
        private static readonly string[] ModuleCategoryNames = { "Vehicle Settings", "Driver Settings", "Vehicle Abilities", "AI Settings" };

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            EditorGUIUtility.SetIconSize(new Vector2(16, 16));

            try
            {
                DrawProfile((JUVehicleSetupProfile)target);
            }
            finally
            {
                EditorGUIUtility.SetIconSize(Vector2.zero);
            }
        }

        private void DrawProfile(JUVehicleSetupProfile profile)
        {
            EditorGUILayout.BeginVertical(JUWizardStyles.Panel);

            DrawVehicleType(profile);
            DrawSettings();

            for (int i = 0; i < ModuleCategories.Length; i++)
            {
                JUWizardStyles.DrawSectionHeader(ModuleCategoryNames[i]);
                JUModuleDrawer.DrawModules(profile, profile.Modules, ModuleCategories[i], isEditing: true);
                JUModuleDrawer.DrawAddScript(profile, profile.Modules, ModuleCategories[i]);
                DrawMissingDefaultScripts(profile, ModuleCategories[i]);
            }

            EditorGUILayout.EndVertical();
        }

        private static void DrawVehicleType(JUVehicleSetupProfile profile)
        {
            EditorGUILayout.LabelField("Vehicle", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            JUVehicleType vehicleType = (JUVehicleType)EditorGUILayout.Popup("Vehicle Type", (int)profile.VehicleType, JUVehicleModuleCatalog.VehicleTypeNames);

            if (!EditorGUI.EndChangeCheck()) return;

            Undo.RecordObject(profile, "Change Vehicle Type");
            profile.ChangeVehicleType(vehicleType);
            EditorUtility.SetDirty(profile);
            GUIUtility.ExitGUI();
        }

        private void DrawSettings()
        {
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, HiddenProperties);
            serializedObject.ApplyModifiedProperties();
        }

        public static void DrawMissingDefaultScripts(JUVehicleSetupProfile profile, JUModuleCategory category)
        {
            int missingModuleCount = profile.CountMissingDefaultModules(category);
            if (missingModuleCount == 0) return;

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            if (GUILayout.Button($"Add Missing Default Scripts [{missingModuleCount}]", EditorStyles.miniButton))
            {
                Undo.RecordObject(profile, "Add Missing Default Scripts");
                profile.AddMissingDefaultModules(category);
                EditorUtility.SetDirty(profile);
                GUI.changed = true;
                GUIUtility.ExitGUI();
            }

            EditorGUILayout.EndHorizontal();
        }
    }
}

#endif
