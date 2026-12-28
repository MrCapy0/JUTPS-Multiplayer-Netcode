#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using JU.CharacterSystem.AI.HearSystem;
using JUTPS;
using JUTPS.ArmorSystem;
using JUTPS.FX;
using JUTPS.GameSettings;
using JUTPS.ItemSystem;
using JUTPS.WeaponSystem;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JUTPSEditor
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static partial class JUItemModuleCatalog
    {
        public const string ItemLayerName = "Item";
        public const string DamagerLayerName = "Bullet";

        public const string BulletShellPrefabPath = "Assets/Julhiecio TPS Controller/Prefabs/Effects/Bullet Shell Particle.prefab";
        private const string BulletPrefabPath = "Assets/Julhiecio TPS Controller/Demos/Demo Prefabs/Items/Weapons/Projectiles/Bullet.prefab";
        private const string MuzzleFlashPrefabPath = "Assets/Julhiecio TPS Controller/Prefabs/Effects/MuzzleFlash.prefab";
        private const string ExplosionPrefabPath = "Assets/Julhiecio TPS Controller/Prefabs/Effects/Explosion Particle.prefab";
        private const string SwordTrailMaterialPath = "Assets/Julhiecio TPS Controller/Materials/Particle Materials/SwordTrail 1.mat";
        private const string OutlineShaderPath = "Assets/Julhiecio TPS Controller/Shaders/JU Outline Hull Simple Shader.shadergraph";

        public static readonly string ItemType = typeof(JUItem).FullName;
        public static readonly string ArmorType = typeof(Armor).FullName;
        public static readonly string GeneralHoldableType = typeof(GeneralHoldableObject).FullName;
        public static readonly string WeaponType = typeof(Weapon).FullName;
        public static readonly string MeleeWeaponType = typeof(MeleeWeapon).FullName;
        public static readonly string ThrowableType = typeof(ThrowableItem).FullName;
        public static readonly string GrenadeType = typeof(Granade).FullName;

        public static readonly string PreventGunClippingType = typeof(PreventGunClipping).FullName;
        public static readonly string ReloadAnimationType = typeof(JUWeaponReloadAnimation).FullName;
        public static readonly string WeaponSoundSourceType = typeof(JU_AI_WeaponSoundSource).FullName;
        public static readonly string SoundSourceType = typeof(JU_AI_SoundSource).FullName;
        public static readonly string ShotCameraShakeType = typeof(ShakeOneTime).FullName;
        public static readonly string AudioVolumeType = typeof(JUApplyAudioVolumeSettings).FullName;
        public static readonly string OutlineType = typeof(JUOutlineEffect).FullName;
        public static readonly string DamagerType = typeof(Damager).FullName;
        public static readonly string SwordTrailType = typeof(JUSwordTrail).FullName;

        private static readonly Dictionary<string, string> DisplayNames = new Dictionary<string, string>
        {
            { GeneralHoldableType, "General Holdable Item" },
            { GrenadeType, "Grenade" },
            { ReloadAnimationType, "JU Weapon Reload Animation" },
            { WeaponSoundSourceType, "AI Weapon Sound Source" },
            { SoundSourceType, "AI Sound Source" },
            { ShotCameraShakeType, "Shot Camera Shake" },
            { AudioVolumeType, "Audio Volume Settings" }
        };

        private static readonly Dictionary<string, string> Descriptions = new Dictionary<string, string>
        {
            { ItemType, "simple inventory item" },
            { ArmorType, "protects body parts" },
            { GeneralHoldableType, "holdable item with use events" },
            { WeaponType, "shooting, ammo and recoil" },
            { MeleeWeaponType, "melee attacks with a damager" },
            { ThrowableType, "thrown from the hand" },
            { GrenadeType, "thrown and explodes" },
            { PreventGunClippingType, "raises the gun near walls" },
            { ReloadAnimationType, "procedural magazine and slide" },
            { WeaponSoundSourceType, "AIs hear the shots" },
            { SoundSourceType, "AIs hear the item" },
            { ShotCameraShakeType, "shakes the camera on each shot" },
            { AudioVolumeType, "follows the game volume settings" },
            { OutlineType, "outline when the item can be picked up" },
            { DamagerType, "hit box of the attack, on a child" },
            { SwordTrailType, "trail while attacking, on a child" }
        };

        private static readonly Dictionary<JUItemType, string[]> ModuleTypeNames = new Dictionary<JUItemType, string[]>
        {
            { JUItemType.Weapon, new[] { WeaponType, PreventGunClippingType, ReloadAnimationType, WeaponSoundSourceType, ShotCameraShakeType, AudioVolumeType, OutlineType } },
            { JUItemType.MeleeWeapon, new[] { MeleeWeaponType, DamagerType, SwordTrailType, OutlineType } },
            { JUItemType.Throwable, new[] { ThrowableType, SoundSourceType, OutlineType } },
            { JUItemType.Grenade, new[] { GrenadeType, SoundSourceType, OutlineType } },
            { JUItemType.GeneralHoldable, new[] { GeneralHoldableType, OutlineType } },
            { JUItemType.Armor, new[] { ArmorType, OutlineType } },
            { JUItemType.Item, new[] { ItemType, OutlineType } }
        };

        private static readonly JUItemType[] ItemTypesBySpecificity =
        {
            JUItemType.Grenade, JUItemType.Throwable, JUItemType.MeleeWeapon, JUItemType.Weapon, JUItemType.GeneralHoldable, JUItemType.Armor, JUItemType.Item
        };

        private static HashSet<string> catalogModuleTypeNames;

        #region TYPES
        public static string GetDisplayName(string componentTypeName)
        {
            return DisplayNames.TryGetValue(componentTypeName, out string displayName) ? displayName : null;
        }

        public static string GetDescription(string componentTypeName)
        {
            return Descriptions.TryGetValue(componentTypeName, out string description) ? description : null;
        }

        public static string GetMainComponentTypeName(JUItemType itemType)
        {
            return ModuleTypeNames[itemType][0];
        }

        public static string[] GetModuleTypeNames(JUItemType itemType)
        {
            return ModuleTypeNames[itemType];
        }

        public static bool IsCatalogModule(string componentTypeName)
        {
            if (catalogModuleTypeNames == null)
            {
                catalogModuleTypeNames = new HashSet<string>();
                foreach (string[] typeNames in ModuleTypeNames.Values) catalogModuleTypeNames.UnionWith(typeNames);
            }

            return catalogModuleTypeNames.Contains(componentTypeName);
        }

        public static bool IsChildModule(string componentTypeName)
        {
            return componentTypeName == DamagerType || componentTypeName == SwordTrailType;
        }

        public static JUItemType GetItemType(JUItem item)
        {
            foreach (JUItemType itemType in ItemTypesBySpecificity)
            {
                if (IsMatchingItem(item, itemType)) return itemType;
            }

            return JUItemType.Item;
        }

        public static bool IsMatchingItem(JUItem item, JUItemType itemType)
        {
            Type mainComponentType = JUCharacterProfileSerializer.ResolveComponentType(GetMainComponentTypeName(itemType));
            return mainComponentType != null && mainComponentType.IsInstanceOfType(item);
        }

        public static bool IsHoldable(JUItemType itemType)
        {
            return itemType != JUItemType.Armor && itemType != JUItemType.Item;
        }

        public static T LoadAsset<T>(string assetPath) where T : Object
        {
            return AssetDatabase.LoadAssetAtPath<T>(assetPath);
        }
        #endregion

        #region DEFAULT MODULES
        public static List<JUComponentModule> CreateDefaultModules(JUItemType itemType)
        {
            List<JUComponentModule> modules = new List<JUComponentModule>();

            switch (itemType)
            {
                case JUItemType.Weapon:
                    modules.Add(CreateWeaponModule());
                    modules.Add(CreatePreventGunClippingModule());
                    modules.Add(CreateReloadAnimationModule());
                    modules.Add(Module(typeof(JU_AI_WeaponSoundSource), true, Group("Sound", "MaxSoundDistance", "SoundTag")));
                    modules.Add(CreateShotCameraShakeModule());
                    modules.Add(Module(typeof(JUApplyAudioVolumeSettings), true, Group("Audio", "AudioTag")));
                    break;
                case JUItemType.MeleeWeapon:
                    modules.Add(CreateMeleeWeaponModule());
                    modules.Add(CreateDamagerModule());
                    modules.Add(CreateSwordTrailModule());
                    break;
                case JUItemType.Throwable:
                    modules.Add(CreateThrowableModule(typeof(ThrowableItem)));
                    modules.Add(CreateSoundSourceModule());
                    break;
                case JUItemType.Grenade:
                    modules.Add(CreateThrowableModule(typeof(Granade)));
                    modules.Add(CreateSoundSourceModule());
                    break;
                case JUItemType.GeneralHoldable:
                    modules.Add(MainModule(typeof(GeneralHoldableObject), "General", Group("General", "DisableCharacterFireModeOnStopUsing")));
                    break;
                case JUItemType.Armor:
                    modules.Add(MainModule(typeof(Armor), "Armor", Group("Armor", "EnableArmorHealth", "Health", "EnableArmorProtection", "DamageMultiplier")));
                    break;
                case JUItemType.Item:
                    modules.Add(MainModule(typeof(JUItem), "General", Group("Stack", "CanUseItem", "DropEntireStack")));
                    break;
            }

            modules.Add(CreateOutlineModule());
            return modules;
        }

        private static JUComponentModule CreateOutlineModule()
        {
            JUComponentModule module = Module(typeof(JUOutlineEffect), true, Group("Outline", "OutlineShader", "OutlineRadius", "OutlineColor", "DisableOnStart"));

            Override(module, "OutlineShader", LoadAsset<Shader>(OutlineShaderPath));
            return module;
        }

        private static JUComponentModule CreateWeaponModule()
        {
            JUComponentModule module = MainModule(typeof(Weapon), "Weapon",
                Group("Shooting", "RaycastingLayers", "FireMode", "Fire_Rate", "BulletPrefab", "MuzzleFlashParticlePrefab", "NumberOfShotgunBulletsPerShot"),
                Group("Ammo", "BulletsPerMagazine", "BulletsAmounts", "TotalBullets", "InfiniteAmmo", "ReloadMode", "AmmoItemName"),
                Group("Aim", "AimMode", "CameraAimingPosition", "CameraFOV", "ScopeTexture"),
                Group("Precision", "Precision", "LossOfAccuracyPerShot"),
                Group("Procedural Animation", "GenerateProceduralAnimation", "RecoilDelay", "RecoilForce", "RecoilForceRotation", "RecoilKickSpeed", "RecoilBounce", "RecoilSideAmount", "AimRecoilMultiplier", "CameraRecoilMultiplier", "WeaponPositionSpeed", "WeaponRotationSpeed", "SliderMovementAxis", "SliderMovementOffset", "SliderMovementSpeed"),
                Group("Audio", "ShootAudio", "ReloadAudio", "EmptyMagazineAudio", "WeaponEquipAudio"));

            Override(module, "RaycastingLayers", Mask("Character", "Bones", "Default", "Walls", "Terrain", "Vehicle", "VehicleMeshCollider"));
            Override(module, "AimMode", (int)Weapon.WeaponAimMode.CameraApproach);
            Override(module, "BulletPrefab", LoadAsset<GameObject>(BulletPrefabPath));
            Override(module, "MuzzleFlashParticlePrefab", LoadAsset<GameObject>(MuzzleFlashPrefabPath));

            return module;
        }

        private static JUComponentModule CreatePreventGunClippingModule()
        {
            JUComponentModule module = Module(typeof(PreventGunClipping), true, Group("Prevent Clipping", "ToUpDirectionWieldingID", "RayDistance", "BlockGunFireOnPreventClipping", "WallsLayer"));

            Override(module, "ToUpDirectionWieldingID", 4);
            Override(module, "WallsLayer", Mask("Default", "Terrain", "Walls", "VehicleMeshCollider", "Vehicle"));

            return module;
        }

        private static JUComponentModule CreateReloadAnimationModule()
        {
            return Module(typeof(JUWeaponReloadAnimation), false,
                Group("Magazine", "MagazineHandWeight", "MagazineHandSmoothTime", "DropMagazineTime", "TakeNewMagazineTime", "DroppedMagazineLifetime"),
                Group("Magazine Remove", "EnableMagazineRemoveMovement", "MagazineRemoveOffset", "MagazineRemoveSpeed"),
                Group("Magazine Insert", "EnableMagazineInsertMovement", "MagazineInsertOffset", "MagazineInsertSpeed"),
                Group("Pull Slide", "SlideMovementAxis", "PullSlideDistance", "SlideMovement", "SlideHandWeight"),
                Group("Pull Slide Window", "EnablePullSlideOnReload", "ReloadPullSlideStart", "ReloadPullSlideEnd", "BoltActionPullSlideStart", "BoltActionPullSlideEnd", "ShotgunPullSlideDelay", "ShotgunPullSlideDuration"));
        }

        private static JUComponentModule CreateShotCameraShakeModule()
        {
            JUComponentModule module = Module(typeof(ShakeOneTime), false,
                Group("Shake", "ShakeOnAwake", "IgnoreDistance", "ShakeIntensity", "ShakeStartIntensity", "ShakeEndIntensity", "ShakeSpeed", "MaxAngle", "ShakeDuration", "ShakeRadious"));

            Override(module, "ShakeOnAwake", false);
            return module;
        }

        private static JUComponentModule CreateMeleeWeaponModule()
        {
            return MainModule(typeof(MeleeWeapon), "Melee Weapon",
                Group("Melee", "AttackAnimatorParameterName", "EnableHealthLoss", "MeleeWeaponHealth", "DamagePerUse"));
        }

        private static JUComponentModule CreateDamagerModule()
        {
            JUComponentModule module = Module(typeof(Damager), true,
                Group("Damage", "Damage", "HitMinTime", "ShowHitMarker", "DisableOnStart", "TagsToDamage"),
                Group("Detection", "RaycastingMode", "RaycastDistance", "RaycastLayer", "IgnoreRootColliders", "LockStartPosition"));

            Override(module, "RaycastingMode", false);
            Override(module, "Damage", 30f);
            Override(module, "HitMinTime", 0.1f);

            return module;
        }

        private static JUComponentModule CreateSwordTrailModule()
        {
            JUComponentModule module = Module(typeof(JUSwordTrail), false,
                Group("Trail", "TrailMaterial", "ColorGradient", "WidthCurve", "Lifetime", "MinVertexDistance", "Subdivisions", "TextureMode", "Billboard"));

            Override(module, "TrailMaterial", LoadAsset<Material>(SwordTrailMaterialPath));
            return module;
        }

        private static JUComponentModule CreateThrowableModule(Type throwableType)
        {
            JUComponentModule module = MainModule(throwableType, "General",
                Group("Throw", "ThrowForce", "ThrowUpForce", "RotationForce", "SecondsToDestroy", "PositionToThrow", "DirectionToThrow"),
                Group("Throw Animation", "AnimationTriggerParameterName", "ThrowAnimationLayer", "TransitionLayerSpeed", "EnableDefaultThrowAnimation"),
                Group("Grenade", "ExplosionPrefab", "TimeToExplode", "TimeToDestroyExplosionPrefab"));

            Override(module, "ExplosionPrefab", LoadAsset<GameObject>(ExplosionPrefabPath));
            Override(module, "MaxItemQuantity", 3);

            return module;
        }

        private static JUComponentModule CreateSoundSourceModule()
        {
            JUComponentModule module = Module(typeof(JU_AI_SoundSource), true,
                Group("Sound", "SoundDistance", "SoundTag", "PlayOnCollisionEnter", "PlayOnSpawn", "PlayOnDestroy", "MinRepeatTime"));

            Override(module, "SoundDistance", 7f);
            Override(module, "PlayOnCollisionEnter", true);

            return module;
        }

        private static JUComponentModule MainModule(Type itemComponentType, string filterTag, params JUPropertyOverride[][] itemGroups)
        {
            List<JUPropertyOverride[]> groups = new List<JUPropertyOverride[]>
            {
                Group("Item", "ItemFilterTag", "Unlocked", "ItemQuantity", "MaxItemQuantity"),
                Group("Inventory Grid", "CanBeRotated", "SlotWidth", "SlotHeight")
            };

            if (typeof(JUHoldableItem).IsAssignableFrom(itemComponentType))
            {
                groups.Add(Group("Use", "SingleUseItem", "ContinuousUseItem", "BlockFireMode", "TimeToUse"));
                groups.Add(Group("Wielding", "HoldPose", "PushItemFrom", "ItemWieldPositionID", "IsLeftHandItem", "ForceDualWielding"));
                groups.Add(Group("Hand Poses", "RightHandPose", "LeftHandPose", "FPSAnimations"));
            }

            groups.AddRange(itemGroups);

            JUComponentModule module = Module(itemComponentType, true, groups.ToArray());
            module.IsLocked = true;

            Override(module, "ItemFilterTag", filterTag);
            Override(module, "Unlocked", true);
            Override(module, "ItemQuantity", 1);

            return module;
        }
        #endregion

        #region FACTORY
        private static JUComponentModule Module(Type componentType, bool enabled, params JUPropertyOverride[][] groups)
        {
            JUComponentModule module = new JUComponentModule
            {
                ComponentTypeName = componentType.FullName,
                Category = JUModuleCategory.Item,
                Enabled = enabled
            };

            foreach (JUPropertyOverride[] group in groups)
            {
                foreach (JUPropertyOverride property in group)
                {
                    Type fieldType = JUCharacterProfileSerializer.FindFieldType(componentType, property.PropertyPath);
                    if (JUCharacterProfileSerializer.TryGetPropertyType(fieldType, out property.Type)) module.Properties.Add(property);
                }
            }

            ReadScriptDefaults(componentType, module);
            return module;
        }

        private static void ReadScriptDefaults(Type componentType, JUComponentModule module)
        {
            GameObject temporaryObject = EditorUtility.CreateGameObjectWithHideFlags("Item Defaults", HideFlags.HideAndDontSave);
            bool enabled = module.Enabled;

            try
            {
                temporaryObject.AddComponent(componentType);
                JUCharacterProfileSerializer.CaptureModule(temporaryObject, module, new JUProfileReport());
            }
            finally
            {
                Object.DestroyImmediate(temporaryObject);
                module.Enabled = enabled;
            }
        }

        private static JUPropertyOverride[] Group(string group, params string[] propertyPaths)
        {
            JUPropertyOverride[] properties = new JUPropertyOverride[propertyPaths.Length];

            for (int i = 0; i < propertyPaths.Length; i++)
            {
                properties[i] = new JUPropertyOverride(group, propertyPaths[i], JUPropertyType.Bool);
            }

            return properties;
        }

        private static void Override(JUComponentModule module, string propertyPath, object value)
        {
            JUPropertyOverride property = module.FindProperty(propertyPath);
            if (property == null) return;

            switch (value)
            {
                case bool boolValue:
                    property.BoolValue = boolValue;
                    break;
                case int intValue:
                    property.IntValue = intValue;
                    break;
                case float floatValue:
                    property.FloatValue = floatValue;
                    break;
                case string stringValue:
                    property.StringValue = stringValue;
                    break;
                case Object objectValue:
                    property.ObjectValue = objectValue;
                    break;
            }
        }

        private static int Mask(params string[] layerNames)
        {
            return LayerMask.GetMask(layerNames);
        }
        #endregion
    }

#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static partial class JUItemPresets
    {
        private const string DemoItemsFolder = "Assets/Julhiecio TPS Controller/Demos/Demo Prefabs/Items/";

        public static readonly string[] Names = { "Pistol", "SMG", "Shotgun", "Sniper", "Launcher", "Katana", "Bat", "Grenade", "Flashlight", "Helmet" };

        private static readonly string[] PrefabPaths =
        {
            "Weapons/Guns/P226.prefab",
            "Weapons/Guns/UMP.prefab",
            "Weapons/Guns/Benelli M4.prefab",
            "Weapons/Guns/SNIPER M82.prefab",
            "Weapons/Guns/RPG Launcher.prefab",
            "Melee Weapons/Katana.prefab",
            "Melee Weapons/BaseballBat.prefab",
            "Throwable/Granade.prefab",
            "General/FlashLight.prefab",
            "Armor/Helmet Armor.prefab"
        };

        public static GameObject LoadPresetItem(int presetIndex)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(DemoItemsFolder + PrefabPaths[presetIndex]);
        }
    }
}

#endif
