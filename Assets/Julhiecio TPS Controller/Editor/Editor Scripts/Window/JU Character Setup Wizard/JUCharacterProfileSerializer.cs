#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using System.Reflection;
using JUTPS.FX;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JUTPSEditor
{
    public class JUProfileReport
    {
        public int AppliedComponentCount;
        public int AddedComponentCount;
        public int RemovedComponentCount;
        public int CapturedComponentCount;
        public int ItemCount;
        public readonly List<string> Warnings = new List<string>();
    }

    public static class JUCharacterProfileSerializer
    {
        private const BindingFlags FieldBindingFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        private static Dictionary<string, Type> componentTypesByName;

        #region TYPES
        public static Type ResolveComponentType(string componentTypeName)
        {
            if (string.IsNullOrEmpty(componentTypeName)) return null;

            if (componentTypesByName == null)
            {
                componentTypesByName = new Dictionary<string, Type>();

                foreach (Type type in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
                {
                    if (type.FullName != null && !componentTypesByName.ContainsKey(type.FullName))
                    {
                        componentTypesByName.Add(type.FullName, type);
                    }
                }
            }

            componentTypesByName.TryGetValue(componentTypeName, out Type componentType);
            return componentType;
        }

        public static Type FindFieldType(Type componentType, string propertyPath)
        {
            FieldInfo field = FindFieldInfo(componentType, propertyPath);
            return field != null ? field.FieldType : null;
        }

        public static FieldInfo FindFieldInfo(Type componentType, string propertyPath)
        {
            if (componentType == null || string.IsNullOrEmpty(propertyPath)) return null;

            Type currentType = componentType;
            FieldInfo field = null;

            foreach (string fieldName in propertyPath.Split('.'))
            {
                field = FindField(currentType, fieldName);
                if (field == null) return null;

                currentType = field.FieldType;
            }

            return field;
        }

        public static bool TryGetPropertyType(Type fieldType, out JUPropertyType propertyType)
        {
            propertyType = JUPropertyType.Bool;

            if (fieldType == null) return false;

            if (fieldType == typeof(bool)) propertyType = JUPropertyType.Bool;
            else if (fieldType == typeof(int)) propertyType = JUPropertyType.Integer;
            else if (fieldType == typeof(float)) propertyType = JUPropertyType.Float;
            else if (fieldType == typeof(string)) propertyType = JUPropertyType.String;
            else if (fieldType.IsEnum) propertyType = JUPropertyType.Enum;
            else if (fieldType == typeof(LayerMask)) propertyType = JUPropertyType.LayerMask;
            else if (fieldType == typeof(Vector2)) propertyType = JUPropertyType.Vector2;
            else if (fieldType == typeof(Vector3)) propertyType = JUPropertyType.Vector3;
            else if (fieldType == typeof(Color)) propertyType = JUPropertyType.Color;
            else if (fieldType == typeof(AnimationCurve)) propertyType = JUPropertyType.AnimationCurve;
            else if (fieldType == typeof(Gradient)) propertyType = JUPropertyType.Gradient;
            else if (typeof(Object).IsAssignableFrom(fieldType)) propertyType = JUPropertyType.ObjectReference;
            else if (fieldType == typeof(string[]) || fieldType == typeof(List<string>)) propertyType = JUPropertyType.StringArray;
            else if (GetObjectArrayElementType(fieldType) != null) propertyType = JUPropertyType.ObjectArray;
            else return false;

            return true;
        }

        public static Type GetObjectArrayElementType(Type fieldType)
        {
            if (fieldType == null) return null;

            Type elementType = null;

            if (fieldType.IsArray)
            {
                elementType = fieldType.GetElementType();
            }
            else if (fieldType.IsGenericType && fieldType.GetGenericTypeDefinition() == typeof(List<>))
            {
                elementType = fieldType.GetGenericArguments()[0];
            }

            return typeof(Object).IsAssignableFrom(elementType) ? elementType : null;
        }

        public static bool TryCreateModule(List<JUComponentModule> modules, Type componentType, JUModuleCategory category, out string error)
        {
            error = null;

            if (componentType == null)
            {
                error = "The selected file has no class with the same name as the file.";
            }
            else if (!typeof(MonoBehaviour).IsAssignableFrom(componentType) || componentType.IsAbstract)
            {
                error = $"{componentType.Name} must be a non abstract MonoBehaviour.";
            }
            else if (modules.Exists(module => module.ComponentTypeName == componentType.FullName))
            {
                error = $"{componentType.Name} is already in the profile.";
            }
            else
            {
                foreach (JUComponentModule module in modules)
                {
                    Type moduleType = ResolveComponentType(module.ComponentTypeName);

                    if (moduleType != null && moduleType.IsSubclassOf(componentType))
                    {
                        error = $"{componentType.Name} is a base class of {moduleType.Name}. Configure its variables through {module.DisplayName}.";
                        break;
                    }
                }
            }

            if (error != null) return false;

            modules.Add(new JUComponentModule
            {
                ComponentTypeName = componentType.FullName,
                Category = category,
                Enabled = true
            });

            return true;
        }

        private static FieldInfo FindField(Type type, string fieldName)
        {
            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, FieldBindingFlags);
                if (field != null) return field;

                type = type.BaseType;
            }

            return null;
        }
        #endregion

        #region APPLY
        public static JUProfileReport ApplyProfile(GameObject character, JUCharacterSetupProfile profile, JUModuleCategory? category = null)
        {
            JUProfileReport report = new JUProfileReport();

            if (!category.HasValue || category.Value == JUModuleCategory.AI)
            {
                RemoveOtherAIControllers(character, profile, report);
            }

            foreach (JUComponentModule module in profile.Modules)
            {
                if (!module.Enabled) continue;
                if (category.HasValue && module.Category != category.Value) continue;

                ApplyModule(character, module, report);
                if (module.ComponentTypeName == JUModuleCatalog.FootstepType) ApplyFootstepSounds(character, profile);
            }

            return report;
        }

        public static bool IsAIController(JUComponentModule module)
        {
            Type aiBaseType = ResolveComponentType(JUModuleCatalog.AIBaseType);
            Type moduleType = ResolveComponentType(module.ComponentTypeName);

            return aiBaseType != null && moduleType != null && aiBaseType.IsAssignableFrom(moduleType);
        }

        public static bool HasComponent(GameObject character, string componentTypeName)
        {
            Type componentType = ResolveComponentType(componentTypeName);
            return componentType != null && character.GetComponent(componentType) != null;
        }

        public static void ApplyModule(GameObject character, JUComponentModule module, JUProfileReport report)
        {
            Type componentType = ResolveComponentType(module.ComponentTypeName);

            if (componentType == null)
            {
                report.Warnings.Add($"Script '{module.DisplayName}' was not found and was skipped.");
                return;
            }

            Component component = character.GetComponent(componentType);

            if (component == null)
            {
                component = Undo.AddComponent(character, componentType);

                if (component == null)
                {
                    report.Warnings.Add($"{module.DisplayName} could not be added to the character.");
                    return;
                }

                report.AddedComponentCount++;
            }

            SerializedObject serializedObject = new SerializedObject(component);

            foreach (JUPropertyOverride property in module.Properties)
            {
                SerializedProperty serializedProperty = serializedObject.FindProperty(property.PropertyPath);

                if (serializedProperty == null || !TryWriteValue(serializedProperty, property))
                {
                    report.Warnings.Add($"{module.DisplayName}: '{property.PropertyPath}' could not be applied.");
                }
            }

            serializedObject.ApplyModifiedProperties();
            report.AppliedComponentCount++;

            if (module.Category == JUModuleCategory.AI)
            {
                ApplyCharacterTag(character, module, report);
            }
        }

        // Without saved sounds the character keeps its own ones.
        private static void ApplyFootstepSounds(GameObject character, JUCharacterSetupProfile profile)
        {
            if (profile.FootstepSounds.Count == 0) return;

            JUFootstep footstep = character.GetComponent<JUFootstep>();

            Undo.RecordObject(footstep, "Apply Footstep Sounds");
            footstep.FootstepAudioClips = profile.FootstepSounds.ConvertAll(JUItemPointUtility.CopyHitEffect).ToArray();
            PrefabUtility.RecordPrefabInstancePropertyModifications(footstep);
        }

        private static void ApplyCharacterTag(GameObject character, JUComponentModule module, JUProfileReport report)
        {
            if (string.IsNullOrEmpty(module.CharacterTag) || character.CompareTag(module.CharacterTag)) return;

            if (Array.IndexOf(InternalEditorUtility.tags, module.CharacterTag) < 0)
            {
                report.Warnings.Add($"The tag '{module.CharacterTag}' does not exist, so the character tag was not changed.");
                return;
            }

            Undo.RecordObject(character, "Change Character Tag");
            character.tag = module.CharacterTag;
        }

        private static void RemoveOtherAIControllers(GameObject character, JUCharacterSetupProfile profile, JUProfileReport report)
        {
            JUComponentModule enabledAIModule = profile.Modules.Find(module => module.Enabled && IsAIController(module));
            Type aiBaseType = ResolveComponentType(JUModuleCatalog.AIBaseType);

            if (enabledAIModule == null || aiBaseType == null) return;

            Type enabledAIType = ResolveComponentType(enabledAIModule.ComponentTypeName);

            foreach (Component component in character.GetComponents(aiBaseType))
            {
                if (component == null || component.GetType() == enabledAIType) continue;

                report.Warnings.Add($"{component.GetType().Name} was removed because {enabledAIModule.DisplayName} is the selected AI.");
                Undo.DestroyObjectImmediate(component);
            }
        }

        public static bool TryWriteValue(SerializedProperty serializedProperty, JUPropertyOverride property)
        {
            if (!IsCompatible(serializedProperty, property.Type)) return false;

            switch (property.Type)
            {
                case JUPropertyType.Bool:
                    serializedProperty.boolValue = property.BoolValue;
                    break;
                case JUPropertyType.Integer:
                case JUPropertyType.LayerMask:
                    serializedProperty.intValue = property.IntValue;
                    break;
                case JUPropertyType.Float:
                    serializedProperty.floatValue = property.FloatValue;
                    break;
                case JUPropertyType.String:
                    serializedProperty.stringValue = property.StringValue ?? string.Empty;
                    break;
                case JUPropertyType.Enum:
                    if (property.IntValue < 0 || property.IntValue >= serializedProperty.enumNames.Length) return false;
                    serializedProperty.enumValueIndex = property.IntValue;
                    break;
                case JUPropertyType.Vector2:
                    serializedProperty.vector2Value = property.VectorValue;
                    break;
                case JUPropertyType.Vector3:
                    serializedProperty.vector3Value = property.VectorValue;
                    break;
                case JUPropertyType.Color:
                    serializedProperty.colorValue = property.ColorValue;
                    break;
                case JUPropertyType.ObjectReference:
                    if (property.ObjectValue == null) return true;

                    serializedProperty.objectReferenceValue = property.ObjectValue;
                    return serializedProperty.objectReferenceValue == property.ObjectValue;
                case JUPropertyType.ObjectArray:
                    if (property.ObjectListValue.Count == 0) return true;

                    serializedProperty.arraySize = property.ObjectListValue.Count;

                    for (int i = 0; i < property.ObjectListValue.Count; i++)
                    {
                        serializedProperty.GetArrayElementAtIndex(i).objectReferenceValue = property.ObjectListValue[i];
                    }
                    break;
                case JUPropertyType.StringArray:
                    serializedProperty.arraySize = property.StringListValue.Count;

                    for (int i = 0; i < property.StringListValue.Count; i++)
                    {
                        serializedProperty.GetArrayElementAtIndex(i).stringValue = property.StringListValue[i] ?? string.Empty;
                    }
                    break;
                case JUPropertyType.AnimationCurve:
                    serializedProperty.animationCurveValue = property.CurveValue ?? new AnimationCurve();
                    break;
                case JUPropertyType.Gradient:
                    serializedProperty.gradientValue = property.GradientValue ?? new Gradient();
                    break;
            }

            return true;
        }
        #endregion

        #region CAPTURE
        public static JUProfileReport CaptureProfile(GameObject character, JUCharacterSetupProfile profile)
        {
            JUProfileReport report = new JUProfileReport();

            foreach (JUComponentModule module in profile.Modules)
            {
                CaptureModule(character, module, report);
            }

            CaptureFootstepSounds(character, profile);

            return report;
        }

        private static void CaptureFootstepSounds(GameObject character, JUCharacterSetupProfile profile)
        {
            JUFootstep footstep = character.GetComponent<JUFootstep>();
            if (footstep == null || footstep.FootstepAudioClips == null) return;

            profile.FootstepSounds = new List<SurfaceAudiosWithFX>(Array.ConvertAll(footstep.FootstepAudioClips, JUItemPointUtility.CopyHitEffect));
        }

        public static void CaptureModule(GameObject character, JUComponentModule module, JUProfileReport report)
        {
            Type componentType = ResolveComponentType(module.ComponentTypeName);
            Component component = componentType != null ? character.GetComponent(componentType) : null;

            if (!module.IsLocked)
            {
                module.Enabled = component != null;
            }

            if (component == null) return;

            SerializedObject serializedObject = new SerializedObject(component);

            foreach (JUPropertyOverride property in module.Properties)
            {
                SerializedProperty serializedProperty = serializedObject.FindProperty(property.PropertyPath);

                if (serializedProperty == null || !TryReadValue(serializedProperty, property))
                {
                    report.Warnings.Add($"{module.DisplayName}: '{property.PropertyPath}' could not be read.");
                }
            }

            report.CapturedComponentCount++;
        }

        public static bool TryReadValue(SerializedProperty serializedProperty, JUPropertyOverride property)
        {
            if (!IsCompatible(serializedProperty, property.Type)) return false;

            switch (property.Type)
            {
                case JUPropertyType.Bool:
                    property.BoolValue = serializedProperty.boolValue;
                    break;
                case JUPropertyType.Integer:
                case JUPropertyType.LayerMask:
                    property.IntValue = serializedProperty.intValue;
                    break;
                case JUPropertyType.Float:
                    property.FloatValue = serializedProperty.floatValue;
                    break;
                case JUPropertyType.String:
                    property.StringValue = serializedProperty.stringValue;
                    break;
                case JUPropertyType.Enum:
                    property.IntValue = serializedProperty.enumValueIndex;
                    break;
                case JUPropertyType.Vector2:
                    property.VectorValue = serializedProperty.vector2Value;
                    break;
                case JUPropertyType.Vector3:
                    property.VectorValue = serializedProperty.vector3Value;
                    break;
                case JUPropertyType.Color:
                    property.ColorValue = serializedProperty.colorValue;
                    break;
                case JUPropertyType.ObjectReference:
                    property.ObjectValue = GetAssetReference(serializedProperty);
                    break;
                case JUPropertyType.ObjectArray:
                    property.ObjectListValue = new List<Object>();

                    for (int i = 0; i < serializedProperty.arraySize; i++)
                    {
                        property.ObjectListValue.Add(GetAssetReference(serializedProperty.GetArrayElementAtIndex(i)));
                    }
                    break;
                case JUPropertyType.StringArray:
                    property.StringListValue = new List<string>();

                    for (int i = 0; i < serializedProperty.arraySize; i++)
                    {
                        property.StringListValue.Add(serializedProperty.GetArrayElementAtIndex(i).stringValue);
                    }
                    break;
                case JUPropertyType.AnimationCurve:
                    property.CurveValue = serializedProperty.animationCurveValue;
                    break;
                case JUPropertyType.Gradient:
                    property.GradientValue = serializedProperty.gradientValue;
                    break;
            }

            return true;
        }

        private static Object GetAssetReference(SerializedProperty serializedProperty)
        {
            Object reference = serializedProperty.objectReferenceValue;
            return reference != null && EditorUtility.IsPersistent(reference) ? reference : null;
        }
        #endregion

        private static bool IsCompatible(SerializedProperty serializedProperty, JUPropertyType propertyType)
        {
            SerializedPropertyType serializedType = serializedProperty.propertyType;

            switch (propertyType)
            {
                case JUPropertyType.Bool: return serializedType == SerializedPropertyType.Boolean;
                case JUPropertyType.Integer: return serializedType == SerializedPropertyType.Integer;
                case JUPropertyType.Float: return serializedType == SerializedPropertyType.Float;
                case JUPropertyType.String: return serializedType == SerializedPropertyType.String;
                case JUPropertyType.Enum: return serializedType == SerializedPropertyType.Enum;
                case JUPropertyType.LayerMask: return serializedType == SerializedPropertyType.LayerMask;
                case JUPropertyType.Vector2: return serializedType == SerializedPropertyType.Vector2;
                case JUPropertyType.Vector3: return serializedType == SerializedPropertyType.Vector3;
                case JUPropertyType.Color: return serializedType == SerializedPropertyType.Color;
                case JUPropertyType.ObjectReference: return serializedType == SerializedPropertyType.ObjectReference;
                case JUPropertyType.StringArray: return serializedType == SerializedPropertyType.Generic && serializedProperty.isArray && serializedProperty.arrayElementType == "string";
                case JUPropertyType.ObjectArray: return serializedType == SerializedPropertyType.Generic && serializedProperty.isArray && serializedProperty.arrayElementType.StartsWith("PPtr<");
                case JUPropertyType.AnimationCurve: return serializedType == SerializedPropertyType.AnimationCurve;
                case JUPropertyType.Gradient: return serializedType == SerializedPropertyType.Gradient;
                default: return false;
            }
        }
    }
}

#endif
