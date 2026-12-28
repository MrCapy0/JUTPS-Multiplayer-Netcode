#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using JUTPS.FX;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JUTPSEditor
{
    public enum JUModuleCategory { Character, AI, Item, Vehicle, VehicleDriver, VehicleAbility, VehicleAI }

    public enum JUPropertyType { Bool, Integer, Float, String, Enum, LayerMask, Vector2, Vector3, Color, ObjectReference, StringArray, AnimationCurve, Gradient, ObjectArray }

    [Serializable]
    public class JUPropertyOverride
    {
        public string Group;
        public string PropertyPath;
        public JUPropertyType Type;

        public bool BoolValue;
        public int IntValue;
        public float FloatValue;
        public string StringValue;
        public Vector3 VectorValue;
        public Color ColorValue = Color.white;
        public Object ObjectValue;
        public List<Object> ObjectListValue = new List<Object>();
        public List<string> StringListValue = new List<string>();
        public AnimationCurve CurveValue = new AnimationCurve();
        public Gradient GradientValue = new Gradient();

        public JUPropertyOverride(string group, string propertyPath, JUPropertyType type)
        {
            Group = group;
            PropertyPath = propertyPath;
            Type = type;
        }
    }

    [Serializable]
    public class JUComponentModule
    {
        public string ComponentTypeName;
        public JUModuleCategory Category;
        public bool Enabled;
        public bool IsLocked;
        public string CharacterTag;
        public List<JUPropertyOverride> Properties = new List<JUPropertyOverride>();

        public string DisplayName
        {
            get
            {
                if (string.IsNullOrEmpty(ComponentTypeName)) return "Missing Script";

                string catalogDisplayName = JUModuleCatalog.GetDisplayName(ComponentTypeName);
                if (catalogDisplayName != null) return catalogDisplayName;

                string shortTypeName = ComponentTypeName.Substring(ComponentTypeName.LastIndexOf('.') + 1);
                return ObjectNames.NicifyVariableName(shortTypeName.Replace('_', ' '));
            }
        }

        public JUPropertyOverride FindProperty(string propertyPath)
        {
            return Properties.Find(property => property.PropertyPath == propertyPath);
        }
    }

    [Serializable]
    public class JUItemEntry
    {
        public string ItemName;
        public GameObject Prefab;
        public bool IsHoldable;
        public bool IsLeftHandItem;
        public bool UseCharacterRoot;
        public HumanBodyBones ParentBone;
        public Vector3 LocalPosition;
        public Quaternion LocalRotation = Quaternion.identity;
        public Vector3 LocalScale = Vector3.one;
        public GameObject DualItemPrefab;
        public List<JUPropertyOverride> WieldingSettings = new List<JUPropertyOverride>();
    }

    [Serializable]
    public class JUTransformNode
    {
        public string Name;
        public int ParentIndex;
        public bool IsActive = true;
        public Vector3 LocalPosition;
        public Quaternion LocalRotation = Quaternion.identity;
        public Vector3 LocalScale = Vector3.one;
        public List<string> ComponentTypeNames = new List<string>();
        public List<string> ComponentJsons = new List<string>();
    }

    [Serializable]
    public class JUAimRotationCenterData
    {
        public bool HasData;
        public bool UseCharacterRoot = true;
        public HumanBodyBones ParentBone;
        public List<JUTransformNode> Nodes = new List<JUTransformNode>();

        public int WeaponPositionsLength;
        public List<string> WeaponPositionNames = new List<string>();
        public List<int> WeaponPositionNodeIndices = new List<int>();

        public bool LimitLocalRotations = true;
        public Vector3 MinAngles = new Vector3(-75, -20, -20);
        public Vector3 MaxAngles = new Vector3(75, 20, 20);
    }

    [CreateAssetMenu(fileName = "Character Setup Profile", menuName = "JU TPS/Character Setup Profile")]
    public class JUCharacterSetupProfile : ScriptableObject
    {
        [Header("Base Setup")]
        public bool SetupHitboxes;

        public List<JUComponentModule> Modules = new List<JUComponentModule>();
        public List<SurfaceAudiosWithFX> FootstepSounds = new List<SurfaceAudiosWithFX>();
        public List<JUItemEntry> Items = new List<JUItemEntry>();
        public JUAimRotationCenterData AimRotationCenter = new JUAimRotationCenterData();

        private void Reset()
        {
            ResetToDefaults();
        }

        #region MODULES
        public void ResetToDefaults()
        {
            SetupHitboxes = false;
            Modules = JUModuleCatalog.CreateDefaultModules();
            FootstepSounds = new List<SurfaceAudiosWithFX>();
            Items = new List<JUItemEntry>();
            AimRotationCenter = new JUAimRotationCenterData();
        }

        public int CountMissingDefaultModules(JUModuleCategory category)
        {
            int missingModuleCount = 0;

            foreach (KeyValuePair<string, JUModuleCategory> defaultModule in JUModuleCatalog.GetDefaultModuleCategories())
            {
                if (defaultModule.Value == category && FindModule(defaultModule.Key) == null) missingModuleCount++;
            }

            return missingModuleCount;
        }

        public int AddMissingDefaultModules(JUModuleCategory category)
        {
            int addedModuleCount = 0;

            foreach (JUComponentModule defaultModule in JUModuleCatalog.CreateDefaultModules())
            {
                if (defaultModule.Category != category || FindModule(defaultModule.ComponentTypeName) != null) continue;

                Modules.Add(defaultModule);
                addedModuleCount++;
            }

            return addedModuleCount;
        }

        public int UpdateDefaultVariables()
        {
            int changedVariableCount = 0;

            foreach (JUComponentModule defaultModule in JUModuleCatalog.CreateDefaultModules())
            {
                JUComponentModule module = FindModule(defaultModule.ComponentTypeName);
                if (module != null) changedVariableCount += MergeDefaultProperties(module, defaultModule);
            }

            return changedVariableCount;
        }

        public JUComponentModule FindModule(string componentTypeName)
        {
            return Modules.Find(module => module.ComponentTypeName == componentTypeName);
        }

        public bool IsModuleEnabled(string componentTypeName)
        {
            JUComponentModule module = FindModule(componentTypeName);
            return module != null && module.Enabled;
        }

        public void SetModuleEnabled(string componentTypeName, bool enabled)
        {
            JUComponentModule module = FindModule(componentTypeName);
            if (module != null && !module.IsLocked) module.Enabled = enabled;
        }

        public static int MergeDefaultProperties(JUComponentModule module, JUComponentModule defaultModule)
        {
            List<JUPropertyOverride> mergedProperties = new List<JUPropertyOverride>();
            int changedPropertyCount = 0;

            foreach (JUPropertyOverride defaultProperty in defaultModule.Properties)
            {
                JUPropertyOverride existingProperty = module.FindProperty(defaultProperty.PropertyPath);

                if (existingProperty != null)
                {
                    existingProperty.Group = defaultProperty.Group;
                    mergedProperties.Add(existingProperty);
                }
                else
                {
                    mergedProperties.Add(defaultProperty);
                    changedPropertyCount++;
                }
            }

            Type componentType = JUCharacterProfileSerializer.ResolveComponentType(module.ComponentTypeName);

            foreach (JUPropertyOverride customProperty in module.Properties)
            {
                if (mergedProperties.Contains(customProperty)) continue;

                bool isMissingFromScript = componentType != null && JUCharacterProfileSerializer.FindFieldInfo(componentType, customProperty.PropertyPath) == null;

                if (isMissingFromScript)
                {
                    changedPropertyCount++;
                }
                else
                {
                    mergedProperties.Add(customProperty);
                }
            }

            module.Properties = mergedProperties;
            module.IsLocked = defaultModule.IsLocked;

            if (string.IsNullOrEmpty(module.CharacterTag))
            {
                module.CharacterTag = defaultModule.CharacterTag;
            }

            return changedPropertyCount;
        }
        #endregion

        #region VALUES
        public float GetFloat(string componentTypeName, string propertyPath, float fallback)
        {
            JUPropertyOverride property = FindProperty(componentTypeName, propertyPath, JUPropertyType.Float);
            return property != null ? property.FloatValue : fallback;
        }

        public bool GetBool(string componentTypeName, string propertyPath, bool fallback)
        {
            JUPropertyOverride property = FindProperty(componentTypeName, propertyPath, JUPropertyType.Bool);
            return property != null ? property.BoolValue : fallback;
        }

        public void SetFloat(string componentTypeName, string propertyPath, float value)
        {
            JUPropertyOverride property = FindProperty(componentTypeName, propertyPath, JUPropertyType.Float);
            if (property != null) property.FloatValue = value;
        }

        public void SetBool(string componentTypeName, string propertyPath, bool value)
        {
            JUPropertyOverride property = FindProperty(componentTypeName, propertyPath, JUPropertyType.Bool);
            if (property != null) property.BoolValue = value;
        }

        private JUPropertyOverride FindProperty(string componentTypeName, string propertyPath, JUPropertyType type)
        {
            JUComponentModule module = FindModule(componentTypeName);
            JUPropertyOverride property = module != null ? module.FindProperty(propertyPath) : null;

            return property != null && property.Type == type ? property : null;
        }
        #endregion
    }
}

#endif
