#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using JUTPS.FX;
using UnityEngine;

namespace JUTPSEditor
{
    public enum JUItemType { Weapon, MeleeWeapon, Throwable, Grenade, GeneralHoldable, Armor, Item }

    public enum JUItemPoint { None, ShootPosition, OppositeHand, BulletShell, MagazineHand, SlideHand, Damager, SwordTrailStart, SwordTrailEnd }

    public enum JUItemPointMode { Auto, Custom }

    public enum JUItemColliderType { None, Box, Capsule }

    [Serializable]
    public class JUItemPointData
    {
        public JUItemPoint Point;
        public JUItemPointMode Mode;
        public Vector3 LocalPosition;
        public Quaternion LocalRotation = Quaternion.identity;
    }

    [CreateAssetMenu(fileName = "Item Setup Profile", menuName = "JU TPS/Item Setup Profile")]
    public class JUItemSetupProfile : ScriptableObject
    {
        [Header("Item")]
        public JUItemType ItemType;
        public int ItemLayer;
        public JUItemColliderType ColliderType = JUItemColliderType.Box;
        public bool AddRigidbody = true;
        public bool IsKinematic = true;

        [Header("Holdable")]
        public bool UseOppositeHandIK = true;

        [Header("Weapon")]
        public GameObject BulletShellPrefab;

        // Paths from the item root.
        public string MagazinePath;
        public string SlidePath;

        [Header("Melee Weapon")]
        public Vector3 DamagerSize = new Vector3(0.12f, 0.17f, 1);

        // Used only when the Damager position is Custom.
        public Vector3 DamagerCenter;
        public List<AudioClip> DamagerSwingSounds = new List<AudioClip>();
        public List<SurfaceAudiosWithFX> DamagerHitEffects = new List<SurfaceAudiosWithFX>();

        public List<JUComponentModule> Modules = new List<JUComponentModule>();
        public List<JUItemPointData> Points = new List<JUItemPointData>();

        public string MainComponentTypeName => JUItemModuleCatalog.GetMainComponentTypeName(ItemType);

        private void Reset()
        {
            ResetToDefaults();
        }

        #region MODULES
        public void ResetToDefaults()
        {
            ItemLayer = Mathf.Max(0, LayerMask.NameToLayer(JUItemModuleCatalog.ItemLayerName));
            ColliderType = JUItemColliderType.Box;
            AddRigidbody = true;
            IsKinematic = true;
            UseOppositeHandIK = true;

            BulletShellPrefab = JUItemModuleCatalog.LoadAsset<GameObject>(JUItemModuleCatalog.BulletShellPrefabPath);
            MagazinePath = string.Empty;
            SlidePath = string.Empty;

            DamagerSize = new Vector3(0.12f, 0.17f, 1);
            DamagerSwingSounds = new List<AudioClip>();
            DamagerHitEffects = new List<SurfaceAudiosWithFX>();

            Modules = JUItemModuleCatalog.CreateDefaultModules(ItemType);
            ResetPoints();
        }

        public void SetItemType(JUItemType itemType)
        {
            if (itemType == ItemType && FindModule(MainComponentTypeName) != null) return;

            List<JUComponentModule> customModules = Modules.FindAll(module => !JUItemModuleCatalog.IsCatalogModule(module.ComponentTypeName));

            ItemType = itemType;
            Modules = JUItemModuleCatalog.CreateDefaultModules(itemType);
            Modules.AddRange(customModules);
        }

        public int CountMissingDefaultModules()
        {
            int missingModuleCount = 0;

            foreach (string componentTypeName in JUItemModuleCatalog.GetModuleTypeNames(ItemType))
            {
                if (FindModule(componentTypeName) == null) missingModuleCount++;
            }

            return missingModuleCount;
        }

        public int AddMissingDefaultModules()
        {
            int addedModuleCount = 0;

            foreach (JUComponentModule defaultModule in JUItemModuleCatalog.CreateDefaultModules(ItemType))
            {
                if (FindModule(defaultModule.ComponentTypeName) != null) continue;

                Modules.Add(defaultModule);
                addedModuleCount++;
            }

            return addedModuleCount;
        }

        public int UpdateDefaultVariables()
        {
            int changedVariableCount = 0;

            foreach (JUComponentModule defaultModule in JUItemModuleCatalog.CreateDefaultModules(ItemType))
            {
                JUComponentModule module = FindModule(defaultModule.ComponentTypeName);
                if (module != null) changedVariableCount += JUCharacterSetupProfile.MergeDefaultProperties(module, defaultModule);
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
        #endregion

        #region POINTS
        public JUItemPointData GetPoint(JUItemPoint point)
        {
            JUItemPointData pointData = Points.Find(data => data.Point == point);
            if (pointData != null) return pointData;

            pointData = new JUItemPointData { Point = point };
            Points.Add(pointData);

            return pointData;
        }

        public void ResetPoints()
        {
            DamagerCenter = Vector3.zero;
            Points = new List<JUItemPointData>();

            foreach (JUItemPoint point in Enum.GetValues(typeof(JUItemPoint)))
            {
                if (point != JUItemPoint.None) Points.Add(new JUItemPointData { Point = point });
            }
        }
        #endregion
    }
}

#endif
