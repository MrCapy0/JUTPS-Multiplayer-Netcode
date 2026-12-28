#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JUTPSEditor
{
    public static class JUModuleDrawer
    {
        private class PendingProperty
        {
            public string PropertyPath = string.Empty;
            public JUPropertyType Type;
        }

        private const string CustomGroupName = "Custom";
        private const float RemoveButtonWidth = 22;
        private const string DescriptionColorHex = "#8C8C8C80";

        private static readonly Dictionary<JUComponentModule, PendingProperty> pendingProperties = new Dictionary<JUComponentModule, PendingProperty>();
        private static readonly Dictionary<JUModuleCategory, MonoScript> pendingScripts = new Dictionary<JUModuleCategory, MonoScript>();
        private static readonly Dictionary<JUModuleCategory, string> expandedModuleTypeNames = new Dictionary<JUModuleCategory, string>();

        private static bool isLayoutChanged;
        private static GUIStyle moduleTabStyle;
        private static GUIContent removeContent;
        private static Texture warningIcon;

        #region PROFILE
        public static void DrawHitboxSetup(JUCharacterSetupProfile profile)
        {
            EditorGUI.BeginChangeCheck();
            bool setupHitboxes = EditorGUILayout.Toggle("Setup Hitboxes", profile.SetupHitboxes, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(profile, "Edit Character Setup Profile");
                profile.SetupHitboxes = setupHitboxes;
                EditorUtility.SetDirty(profile);
            }
        }

        public static void DrawFootstepSounds(JUCharacterSetupProfile profile, SerializedObject serializedProfile)
        {
            if (!profile.IsModuleEnabled(JUModuleCatalog.FootstepType)) return;

            serializedProfile.Update();
            EditorGUILayout.PropertyField(serializedProfile.FindProperty("FootstepSounds"), true, JUWizardStyles.Flexible);
            serializedProfile.ApplyModifiedProperties();
        }

        public static void DrawAimRotationCenterState(JUCharacterSetupProfile profile)
        {
            JUAimRotationCenterData aimRotationCenter = profile.AimRotationCenter;
            string aimRotationCenterState = aimRotationCenter.HasData
                ? $"{aimRotationCenter.WeaponPositionNames.Count} weapon position(s), {aimRotationCenter.Nodes.Count} transform(s)"
                : "Not saved, the default one is created";

            EditorGUILayout.LabelField("Weapon Aim Rotation Center", aimRotationCenterState, JUWizardStyles.Flexible);
        }

        public static void DrawModules(JUCharacterSetupProfile profile, JUModuleCategory category, bool isEditing)
        {
            DrawModules(profile, profile.Modules, category, isEditing);
        }

        public static void DrawModules(Object owner, List<JUComponentModule> modules, JUModuleCategory category, bool isEditing)
        {
            InitializeResources();
            Undo.RecordObject(owner, "Edit Setup Profile");

            isLayoutChanged = false;
            EditorGUI.BeginChangeCheck();
            JUComponentModule moduleToRemove = null;

            JUComponentModule selectedAIModule = null;

            foreach (JUComponentModule module in modules)
            {
                if (module.Category != category) continue;

                bool wasEnabled = module.Enabled;
                if (DrawModule(module, isEditing)) moduleToRemove = module;

                if (module.Enabled && !wasEnabled && JUCharacterProfileSerializer.IsAIController(module))
                {
                    selectedAIModule = module;
                }
            }

            if (selectedAIModule != null)
            {
                DisableOtherAIControllers(modules, selectedAIModule);
            }

            if (moduleToRemove != null)
            {
                modules.Remove(moduleToRemove);
                GUI.changed = true;
                isLayoutChanged = true;
            }

            if (EditorGUI.EndChangeCheck())
            {
                EditorUtility.SetDirty(owner);
            }

            if (isLayoutChanged)
            {
                isLayoutChanged = false;
                GUIUtility.ExitGUI();
            }
        }

        private static void DisableOtherAIControllers(List<JUComponentModule> modules, JUComponentModule selectedAIModule)
        {
            foreach (JUComponentModule module in modules)
            {
                if (module != selectedAIModule && JUCharacterProfileSerializer.IsAIController(module))
                {
                    module.Enabled = false;
                }
            }
        }

        public static void DrawAddScript(JUCharacterSetupProfile profile, JUModuleCategory category)
        {
            DrawAddScript(profile, profile.Modules, category);
        }

        public static void DrawAddScript(Object owner, List<JUComponentModule> modules, JUModuleCategory category)
        {
            pendingScripts.TryGetValue(category, out MonoScript pendingScript);

            EditorGUILayout.BeginHorizontal();
            pendingScript = (MonoScript)EditorGUILayout.ObjectField("Add Script", pendingScript, typeof(MonoScript), false, JUWizardStyles.Flexible);

            EditorGUI.BeginDisabledGroup(pendingScript == null);

            pendingScripts[category] = pendingScript;

            if (GUILayout.Button("Add", EditorStyles.miniButton, GUILayout.Width(40)))
            {
                AddScript(owner, modules, pendingScript, category);
            }

            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
        }

        private static void AddScript(Object owner, List<JUComponentModule> modules, MonoScript script, JUModuleCategory category)
        {
            Undo.RecordObject(owner, "Add Script To Profile");

            if (JUCharacterProfileSerializer.TryCreateModule(modules, script.GetClass(), category, out string error))
            {
                EditorUtility.SetDirty(owner);
                pendingScripts[category] = null;
                GUI.changed = true;
            }
            else
            {
                EditorUtility.DisplayDialog("Add Script", error, "OK");
            }

            GUIUtility.ExitGUI();
        }

        public static void DrawMissingDefaultScripts(JUCharacterSetupProfile profile, JUModuleCategory category)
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

        public static void DrawItems(JUCharacterSetupProfile profile, bool allowRemove)
        {
            InitializeResources();

            if (profile.Items.Count == 0)
            {
                JUWizardStyles.DrawNotice("No items saved in this profile.", MessageType.Info);
                return;
            }

            JUItemEntry entryToRemove = null;

            foreach (JUItemEntry entry in profile.Items)
            {
                EditorGUILayout.BeginHorizontal();

                EditorGUI.BeginDisabledGroup(true);
                EditorGUILayout.ObjectField(entry.Prefab, typeof(GameObject), false, JUWizardStyles.Flexible);
                EditorGUI.EndDisabledGroup();

                GUILayout.Label(GetBoneContent(entry), GUILayout.Width(130));

                if (allowRemove && GUILayout.Button(removeContent, EditorStyles.miniButton, GUILayout.Width(RemoveButtonWidth)))
                {
                    entryToRemove = entry;
                }

                EditorGUILayout.EndHorizontal();
            }

            if (entryToRemove != null)
            {
                Undo.RecordObject(profile, "Remove Profile Item");
                profile.Items.Remove(entryToRemove);
                EditorUtility.SetDirty(profile);
                GUI.changed = true;
                GUIUtility.ExitGUI();
            }
        }
        #endregion

        #region MODULE
        private static bool DrawModule(JUComponentModule module, bool isEditing)
        {
            Type componentType = JUCharacterProfileSerializer.ResolveComponentType(module.ComponentTypeName);
            bool isRemoveRequested = false;

            expandedModuleTypeNames.TryGetValue(module.Category, out string expandedModuleTypeName);
            bool isExpanded = expandedModuleTypeName == module.ComponentTypeName;

            EditorGUILayout.BeginHorizontal();

            EditorGUI.BeginDisabledGroup(module.IsLocked);
            module.Enabled = EditorGUILayout.Toggle(module.Enabled, GUILayout.Width(16));
            EditorGUI.EndDisabledGroup();

            bool shouldExpand = GUILayout.Toggle(isExpanded, GetModuleTitle(module, componentType), moduleTabStyle, GUILayout.MinWidth(0), GUILayout.ExpandWidth(true));

            if (shouldExpand != isExpanded)
            {
                expandedModuleTypeNames[module.Category] = shouldExpand ? module.ComponentTypeName : null;
                isExpanded = shouldExpand;
                isLayoutChanged = true;
            }

            if (isEditing && !module.IsLocked && GUILayout.Button(removeContent, EditorStyles.miniButton, GUILayout.Width(RemoveButtonWidth)))
            {
                isRemoveRequested = true;
            }

            EditorGUILayout.EndHorizontal();

            if (isExpanded)
            {
                DrawModuleBody(module, componentType, isEditing);
            }

            return isRemoveRequested;
        }

        private static void DrawModuleBody(JUComponentModule module, Type componentType, bool isEditing)
        {
            EditorGUI.indentLevel++;
            EditorGUI.BeginDisabledGroup(!module.Enabled);

            if (module.Category == JUModuleCategory.AI)
            {
                string currentTag = string.IsNullOrEmpty(module.CharacterTag) ? "Untagged" : module.CharacterTag;
                module.CharacterTag = EditorGUILayout.TagField("Character Tag", currentTag, JUWizardStyles.Flexible);
            }

            string currentGroup = null;
            JUPropertyOverride propertyToRemove = null;

            foreach (JUPropertyOverride property in module.Properties)
            {
                if (property.Group != currentGroup)
                {
                    currentGroup = property.Group;
                    if (!string.IsNullOrEmpty(currentGroup)) EditorGUILayout.LabelField(currentGroup, EditorStyles.miniBoldLabel);
                }

                if (DrawProperty(property, componentType, isEditing)) propertyToRemove = property;
            }

            if (propertyToRemove != null)
            {
                module.Properties.Remove(propertyToRemove);
                GUI.changed = true;
                isLayoutChanged = true;
            }

            if (module.Properties.Count == 0)
            {
                EditorGUILayout.LabelField("No variables configured.", EditorStyles.miniLabel);
            }

            if (isEditing)
            {
                GUILayout.Space(2);
                DrawAddProperty(module, componentType);
            }

            EditorGUI.EndDisabledGroup();
            EditorGUI.indentLevel--;
            GUILayout.Space(6);
        }

        private static GUIContent GetModuleTitle(JUComponentModule module, Type componentType)
        {
            if (componentType == null)
            {
                return new GUIContent($"{module.DisplayName} (script not found)", $"{module.ComponentTypeName} does not exist in the project.");
            }

            string description = JUModuleCatalog.GetDescription(module.ComponentTypeName);
            if (string.IsNullOrEmpty(description)) return new GUIContent(module.DisplayName, componentType.FullName);

            return new GUIContent($"{module.DisplayName}  <size=10><color={DescriptionColorHex}>{description}</color></size>", componentType.FullName);
        }
        #endregion

        #region PROPERTIES
        private static bool DrawProperty(JUPropertyOverride property, Type componentType, bool isEditing)
        {
            FieldInfo fieldInfo = JUCharacterProfileSerializer.FindFieldInfo(componentType, property.PropertyPath);
            Type fieldType = fieldInfo != null ? fieldInfo.FieldType : null;
            RangeAttribute range = fieldInfo != null ? fieldInfo.GetCustomAttribute<RangeAttribute>() : null;
            GUIContent label = new GUIContent(GetPropertyLabel(property.PropertyPath), property.PropertyPath);

            if (componentType != null && !IsValidProperty(property, fieldType))
            {
                label.image = warningIcon;
                label.tooltip = $"'{property.PropertyPath}' was not found as {property.Type} on {componentType.Name}.";
            }

            EditorGUILayout.BeginHorizontal();
            DrawValueField(property, label, fieldType, range);
            bool isRemoveRequested = isEditing && GUILayout.Button(removeContent, EditorStyles.miniButton, GUILayout.Width(RemoveButtonWidth));
            EditorGUILayout.EndHorizontal();

            return isRemoveRequested;
        }

        private static void DrawValueField(JUPropertyOverride property, GUIContent label, Type fieldType, RangeAttribute range)
        {
            switch (property.Type)
            {
                case JUPropertyType.Bool:
                    property.BoolValue = EditorGUILayout.Toggle(label, property.BoolValue, JUWizardStyles.Flexible);
                    break;
                case JUPropertyType.Integer:
                    property.IntValue = range != null
                        ? EditorGUILayout.IntSlider(label, property.IntValue, (int)range.min, (int)range.max, JUWizardStyles.Flexible)
                        : EditorGUILayout.IntField(label, property.IntValue, JUWizardStyles.Flexible);
                    break;
                case JUPropertyType.Float:
                    property.FloatValue = range != null
                        ? EditorGUILayout.Slider(label, property.FloatValue, range.min, range.max, JUWizardStyles.Flexible)
                        : EditorGUILayout.FloatField(label, property.FloatValue, JUWizardStyles.Flexible);
                    break;
                case JUPropertyType.String:
                    property.StringValue = EditorGUILayout.TextField(label, property.StringValue, JUWizardStyles.Flexible);
                    break;
                case JUPropertyType.Enum:
                    DrawEnumField(property, label, fieldType);
                    break;
                case JUPropertyType.LayerMask:
                    int concatenatedMask = InternalEditorUtility.LayerMaskToConcatenatedLayersMask(property.IntValue);
                    concatenatedMask = EditorGUILayout.MaskField(label, concatenatedMask, InternalEditorUtility.layers, JUWizardStyles.Flexible);
                    property.IntValue = InternalEditorUtility.ConcatenatedLayersMaskToLayerMask(concatenatedMask);
                    break;
                case JUPropertyType.Vector2:
                    property.VectorValue = EditorGUILayout.Vector2Field(label, property.VectorValue, JUWizardStyles.Flexible);
                    break;
                case JUPropertyType.Vector3:
                    property.VectorValue = EditorGUILayout.Vector3Field(label, property.VectorValue, JUWizardStyles.Flexible);
                    break;
                case JUPropertyType.Color:
                    property.ColorValue = EditorGUILayout.ColorField(label, property.ColorValue, JUWizardStyles.Flexible);
                    break;
                case JUPropertyType.ObjectReference:
                    Type objectType = fieldType != null && typeof(Object).IsAssignableFrom(fieldType) ? fieldType : typeof(Object);
                    property.ObjectValue = EditorGUILayout.ObjectField(label, property.ObjectValue, objectType, false, JUWizardStyles.Flexible);
                    break;
                case JUPropertyType.StringArray:
                    DrawStringList(property, label);
                    break;
                case JUPropertyType.ObjectArray:
                    DrawObjectList(property, label, fieldType);
                    break;
                case JUPropertyType.AnimationCurve:
                    property.CurveValue = EditorGUILayout.CurveField(label, property.CurveValue ?? new AnimationCurve(), JUWizardStyles.Flexible);
                    break;
                case JUPropertyType.Gradient:
                    property.GradientValue = EditorGUILayout.GradientField(label, property.GradientValue ?? new Gradient(), JUWizardStyles.Flexible);
                    break;
            }
        }

        private static void DrawStringList(JUPropertyOverride property, GUIContent label)
        {
            List<string> values = property.StringListValue;

            EditorGUILayout.BeginVertical();
            DrawListSize(values, label, string.Empty);
            EditorGUI.indentLevel++;

            for (int i = 0; i < values.Count; i++)
            {
                values[i] = EditorGUILayout.TextField($"Element {i}", values[i], JUWizardStyles.Flexible);
            }

            EditorGUI.indentLevel--;
            EditorGUILayout.EndVertical();
        }

        private static void DrawObjectList(JUPropertyOverride property, GUIContent label, Type fieldType)
        {
            List<Object> values = property.ObjectListValue;
            Type elementType = JUCharacterProfileSerializer.GetObjectArrayElementType(fieldType) ?? typeof(Object);

            EditorGUILayout.BeginVertical();
            DrawListSize(values, label, null);
            EditorGUI.indentLevel++;

            for (int i = 0; i < values.Count; i++)
            {
                values[i] = EditorGUILayout.ObjectField($"Element {i}", values[i], elementType, false, JUWizardStyles.Flexible);
            }

            EditorGUI.indentLevel--;
            EditorGUILayout.EndVertical();
        }

        private static void DrawListSize<T>(List<T> values, GUIContent label, T emptyValue)
        {
            int size = Mathf.Max(0, EditorGUILayout.DelayedIntField(label, values.Count, JUWizardStyles.Flexible));
            if (size != values.Count) isLayoutChanged = true;

            while (values.Count < size) values.Add(emptyValue);
            while (values.Count > size) values.RemoveAt(values.Count - 1);
        }

        private static void DrawEnumField(JUPropertyOverride property, GUIContent label, Type fieldType)
        {
            if (fieldType == null || !fieldType.IsEnum)
            {
                property.IntValue = EditorGUILayout.IntField(label, property.IntValue, JUWizardStyles.Flexible);
                return;
            }

            string[] enumNames = Enum.GetNames(fieldType);
            GUIContent[] options = new GUIContent[enumNames.Length];

            for (int i = 0; i < enumNames.Length; i++)
            {
                options[i] = new GUIContent(ObjectNames.NicifyVariableName(enumNames[i]));
            }

            property.IntValue = EditorGUILayout.Popup(label, Mathf.Clamp(property.IntValue, 0, enumNames.Length - 1), options, JUWizardStyles.Flexible);
        }

        private static void DrawAddProperty(JUComponentModule module, Type componentType)
        {
            if (!pendingProperties.TryGetValue(module, out PendingProperty pending))
            {
                pending = new PendingProperty();
                pendingProperties.Add(module, pending);
            }

            EditorGUILayout.BeginHorizontal();

            EditorGUI.BeginChangeCheck();
            pending.PropertyPath = EditorGUILayout.TextField("Add Variable", pending.PropertyPath, JUWizardStyles.Flexible);

            if (EditorGUI.EndChangeCheck())
            {
                Type fieldType = JUCharacterProfileSerializer.FindFieldType(componentType, pending.PropertyPath.Trim());
                if (JUCharacterProfileSerializer.TryGetPropertyType(fieldType, out JUPropertyType detectedType)) pending.Type = detectedType;
            }

            int indentLevel = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            pending.Type = (JUPropertyType)EditorGUILayout.EnumPopup(pending.Type, GUILayout.Width(110));
            EditorGUI.indentLevel = indentLevel;

            string propertyPath = pending.PropertyPath.Trim();
            EditorGUI.BeginDisabledGroup(propertyPath.Length == 0 || module.FindProperty(propertyPath) != null);

            if (GUILayout.Button("Add", EditorStyles.miniButton, GUILayout.Width(40)))
            {
                module.Properties.Add(new JUPropertyOverride(CustomGroupName, propertyPath, pending.Type));
                pending.PropertyPath = string.Empty;
                GUI.changed = true;
                isLayoutChanged = true;
            }

            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
        }

        private static bool IsValidProperty(JUPropertyOverride property, Type fieldType)
        {
            return JUCharacterProfileSerializer.TryGetPropertyType(fieldType, out JUPropertyType fieldPropertyType) && fieldPropertyType == property.Type;
        }

        private static string GetPropertyLabel(string propertyPath)
        {
            string[] segments = propertyPath.Split('.');
            string fieldLabel = ObjectNames.NicifyVariableName(segments[segments.Length - 1]);

            if (segments.Length == 1) return fieldLabel;

            return ObjectNames.NicifyVariableName(segments[segments.Length - 2]) + " / " + fieldLabel;
        }
        #endregion

        #region RESOURCES
        private static void InitializeResources()
        {
            if (moduleTabStyle == null) moduleTabStyle = new GUIStyle(CustomEditorStyles.Toolbar()) { richText = true, clipping = TextClipping.Clip };
            if (removeContent == null) removeContent = new GUIContent("-", "Remove");
            if (warningIcon == null) warningIcon = EditorGUIUtility.IconContent("console.warnicon.sml").image;
        }

        private static GUIContent GetBoneContent(JUItemEntry entry)
        {
            if (entry.UseCharacterRoot)
            {
                return new GUIContent("Character Root", warningIcon, "No humanoid bone was found above this item.");
            }

            return new GUIContent(ObjectNames.NicifyVariableName(entry.ParentBone.ToString()));
        }
        #endregion
    }
}

#endif
