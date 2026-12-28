#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using JUTPS;
using JUTPS.FX;
using JUTPS.ItemSystem;
using JUTPS.WeaponSystem;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JUTPSEditor
{
    public static class JUItemSetupUtility
    {
        private const string UndoName = "Setup Item";

        #region SETUP
        public static JUProfileReport SetupItem(GameObject itemObject, JUItemSetupProfile profile, bool isRemovingDisabledScripts)
        {
            JUProfileReport report = new JUProfileReport();
            if (!CanSetupItem(itemObject, profile, report.Warnings)) return report;

            Undo.RecordObject(itemObject, UndoName);
            itemObject.layer = profile.ItemLayer;

            ApplyRootModules(itemObject, profile, report);
            SetupPhysics(itemObject, profile);
            SetupItemName(itemObject);

            JUItemPointUtility.SetupPoints(itemObject, profile, report);
            ApplyChildModules(itemObject, profile, report);
            LinkShotCameraShake(itemObject, profile);

            if (isRemovingDisabledScripts)
            {
                JUModuleRemovalUtility.RemoveDisabledModules(itemObject, profile.Modules, null, report);
            }

            report.ItemCount = 1;
            return report;
        }

        public static bool CanSetupItem(GameObject itemObject, JUItemSetupProfile profile, List<string> warnings)
        {
            JUItem existingItem = itemObject.GetComponent<JUItem>();
            if (existingItem == null || JUItemModuleCatalog.IsMatchingItem(existingItem, profile.ItemType)) return true;

            string profileItemType = ObjectNames.NicifyVariableName(profile.ItemType.ToString());
            warnings.Add($"'{itemObject.name}' is a {existingItem.GetType().Name}, but the profile is set to {profileItemType}. Change the Item Type or remove {existingItem.GetType().Name} first.");

            return false;
        }

        public static JUProfileReport CreatePoint(GameObject itemObject, JUItemPoint point, JUItemSetupProfile profile)
        {
            JUProfileReport report = new JUProfileReport();

            JUItemPointUtility.CreatePoint(itemObject, point, profile);
            if (point == JUItemPoint.Damager) ApplyChildModules(itemObject, profile, report);

            return report;
        }

        public static void AddReloadAnimation(GameObject itemObject, JUItemSetupProfile profile, JUProfileReport report)
        {
            JUComponentModule reloadModule = profile.FindModule(JUItemModuleCatalog.ReloadAnimationType);

            if (reloadModule != null)
            {
                JUCharacterProfileSerializer.ApplyModule(itemObject, reloadModule, report);
            }
            else
            {
                Undo.AddComponent<JUWeaponReloadAnimation>(itemObject);
            }

            JUItemPointUtility.SetupReloadAnimation(itemObject, profile, report);
        }

        public static GameObject ApplyModelForwardAxis(GameObject itemObject, JUModelForwardAxis forwardAxis, List<string> warnings)
        {
            if (forwardAxis == JUModelForwardAxis.PositiveZ) return itemObject;

            Quaternion modelRotation = JUItemBatchUtility.GetModelRotation(forwardAxis);

            if (itemObject.GetComponent<Renderer>() == null && itemObject.transform.childCount > 0)
            {
                foreach (Transform child in itemObject.transform)
                {
                    Undo.RecordObject(child, UndoName);
                    child.localPosition = modelRotation * child.localPosition;
                    child.localRotation = modelRotation * child.localRotation;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(child);
                }

                return itemObject;
            }

            bool isPrefabStageRoot = StageUtility.GetStage(itemObject) is PrefabStage prefabStage && prefabStage.prefabContentsRoot == itemObject;
            bool isInsidePrefabInstance = PrefabUtility.IsPartOfPrefabInstance(itemObject) && !PrefabUtility.IsOutermostPrefabInstanceRoot(itemObject);

            if (isPrefabStageRoot || isInsidePrefabInstance)
            {
                warnings.Add($"'{itemObject.name}' has its mesh on the root and can't get a new parent here, so the model was not turned. Put the mesh inside a child object first.");
                return itemObject;
            }

            Transform itemTransform = itemObject.transform;
            GameObject newRoot = new GameObject(itemObject.name);
            Undo.RegisterCreatedObjectUndo(newRoot, UndoName);

            if (itemTransform.parent == null) SceneManager.MoveGameObjectToScene(newRoot, itemObject.scene);

            newRoot.transform.SetParent(itemTransform.parent, false);
            newRoot.transform.SetSiblingIndex(itemTransform.GetSiblingIndex());
            newRoot.transform.SetPositionAndRotation(itemTransform.position, itemTransform.rotation);

            Undo.SetTransformParent(itemTransform, newRoot.transform, UndoName);
            Undo.RecordObject(itemTransform, UndoName);
            itemTransform.localPosition = Vector3.zero;
            itemTransform.localRotation = modelRotation;

            return newRoot;
        }

        private static void ApplyRootModules(GameObject itemObject, JUItemSetupProfile profile, JUProfileReport report)
        {
            foreach (JUComponentModule module in profile.Modules)
            {
                if (!module.Enabled || JUItemModuleCatalog.IsChildModule(module.ComponentTypeName)) continue;

                JUCharacterProfileSerializer.ApplyModule(itemObject, module, report);
            }
        }

        private static void ApplyChildModules(GameObject itemObject, JUItemSetupProfile profile, JUProfileReport report)
        {
            foreach (JUComponentModule module in profile.Modules)
            {
                if (!module.Enabled || !JUItemModuleCatalog.IsChildModule(module.ComponentTypeName)) continue;

                GameObject moduleObject = GetModuleObject(itemObject, module.ComponentTypeName);
                if (moduleObject != null) JUCharacterProfileSerializer.ApplyModule(moduleObject, module, report);
            }
        }

        private static void SetupPhysics(GameObject itemObject, JUItemSetupProfile profile)
        {
            if (profile.AddRigidbody)
            {
                Rigidbody itemRigidbody = itemObject.GetComponent<Rigidbody>();
                if (itemRigidbody == null) itemRigidbody = Undo.AddComponent<Rigidbody>(itemObject);

                Undo.RecordObject(itemRigidbody, UndoName);
                itemRigidbody.isKinematic = profile.IsKinematic;
                PrefabUtility.RecordPrefabInstancePropertyModifications(itemRigidbody);
            }

            if (profile.ColliderType == JUItemColliderType.None || itemObject.GetComponent<Collider>() != null) return;

            Bounds bounds = JUItemPointUtility.GetLocalBounds(itemObject);

            if (profile.ColliderType == JUItemColliderType.Box)
            {
                BoxCollider boxCollider = Undo.AddComponent<BoxCollider>(itemObject);
                boxCollider.center = bounds.center;
                boxCollider.size = bounds.size;
                return;
            }

            Vector3 size = bounds.size;
            int direction = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;

            CapsuleCollider capsuleCollider = Undo.AddComponent<CapsuleCollider>(itemObject);
            capsuleCollider.direction = direction;
            capsuleCollider.center = bounds.center;
            capsuleCollider.height = size[direction];
            capsuleCollider.radius = Mathf.Max(size[(direction + 1) % 3], size[(direction + 2) % 3]) * 0.5f;
        }

        private static void SetupItemName(GameObject itemObject)
        {
            JUItem item = itemObject.GetComponent<JUItem>();
            if (item == null || !string.IsNullOrEmpty(item.ItemName)) return;

            SerializedObject serializedItem = new SerializedObject(item);
            serializedItem.FindProperty("ItemName").stringValue = itemObject.name;
            serializedItem.ApplyModifiedProperties();
        }

        private static void LinkShotCameraShake(GameObject itemObject, JUItemSetupProfile profile)
        {
            Weapon weapon = itemObject.GetComponent<Weapon>();
            ShakeOneTime shotCameraShake = itemObject.GetComponent<ShakeOneTime>();

            if (weapon == null || shotCameraShake == null || !profile.IsModuleEnabled(JUItemModuleCatalog.ShotCameraShakeType)) return;

            for (int i = 0; i < weapon.OnShot.GetPersistentEventCount(); i++)
            {
                if (weapon.OnShot.GetPersistentTarget(i) == shotCameraShake) return;
            }

            Undo.RecordObject(weapon, "Link Shot Camera Shake");
            UnityEventTools.AddFloatPersistentListener(weapon.OnShot, shotCameraShake.Shake, shotCameraShake.ShakeRadious);
            PrefabUtility.RecordPrefabInstancePropertyModifications(weapon);
        }

        public static GameObject GetModuleObject(GameObject itemObject, string componentTypeName)
        {
            if (componentTypeName == JUItemModuleCatalog.DamagerType)
            {
                Damager damager = JUItemPointUtility.GetDamager(itemObject);
                return damager != null ? damager.gameObject : null;
            }

            if (componentTypeName == JUItemModuleCatalog.SwordTrailType)
            {
                JUSwordTrail swordTrail = JUItemPointUtility.GetSwordTrail(itemObject);
                return swordTrail != null ? swordTrail.gameObject : null;
            }

            return itemObject;
        }
        #endregion

        #region CAPTURE
        public static JUProfileReport CaptureItem(GameObject itemObject, JUItemSetupProfile profile, bool includeItemPoints)
        {
            JUProfileReport report = new JUProfileReport();
            JUItem item = itemObject.GetComponent<JUItem>();

            if (item == null)
            {
                report.Warnings.Add($"'{itemObject.name}' has no JU item script, so there was nothing to read.");
                return report;
            }

            profile.SetItemType(JUItemModuleCatalog.GetItemType(item));
            profile.AddMissingDefaultModules();

            foreach (JUComponentModule module in profile.Modules)
            {
                GameObject moduleObject = GetModuleObject(itemObject, module.ComponentTypeName);

                if (moduleObject != null)
                {
                    JUCharacterProfileSerializer.CaptureModule(moduleObject, module, report);
                }
                else if (!module.IsLocked)
                {
                    module.Enabled = false;
                }
            }

            CapturePhysics(itemObject, profile);
            CaptureItemParts(itemObject, profile);

            if (includeItemPoints)
            {
                JUItemPointUtility.CapturePoints(itemObject, profile);
            }
            else
            {
                profile.ResetPoints();
                profile.MagazinePath = string.Empty;
                profile.SlidePath = string.Empty;
            }

            report.ItemCount = 1;
            return report;
        }

        public static JUProfileReport CapturePositions(GameObject itemObject, JUItemSetupProfile profile)
        {
            JUProfileReport report = new JUProfileReport();

            JUItemPointUtility.CapturePoints(itemObject, profile);
            CaptureItemParts(itemObject, profile);

            JUComponentModule reloadModule = profile.FindModule(JUItemModuleCatalog.ReloadAnimationType);
            if (reloadModule != null) JUCharacterProfileSerializer.CaptureModule(itemObject, reloadModule, report);

            return report;
        }

        public static JUProfileReport ApplyPreset(JUItemSetupProfile profile, int presetIndex)
        {
            GameObject presetItem = JUItemPresets.LoadPresetItem(presetIndex);

            if (presetItem == null)
            {
                JUProfileReport report = new JUProfileReport();
                report.Warnings.Add($"The demo item of the {JUItemPresets.Names[presetIndex]} preset was not found.");
                return report;
            }

            return CaptureItem(presetItem, profile, includeItemPoints: false);
        }

        private static void CapturePhysics(GameObject itemObject, JUItemSetupProfile profile)
        {
            profile.ItemLayer = itemObject.layer;

            Rigidbody itemRigidbody = itemObject.GetComponent<Rigidbody>();
            profile.AddRigidbody = itemRigidbody != null;
            if (itemRigidbody != null) profile.IsKinematic = itemRigidbody.isKinematic;

            Collider itemCollider = itemObject.GetComponent<Collider>();

            if (itemCollider == null)
            {
                profile.ColliderType = JUItemColliderType.None;
            }
            else
            {
                profile.ColliderType = itemCollider is CapsuleCollider ? JUItemColliderType.Capsule : JUItemColliderType.Box;
            }
        }

        private static void CaptureItemParts(GameObject itemObject, JUItemSetupProfile profile)
        {
            JUHoldableItem holdableItem = itemObject.GetComponent<JUHoldableItem>();
            profile.UseOppositeHandIK = holdableItem != null && holdableItem.OppositeHandPosition != null;

            Weapon weapon = itemObject.GetComponent<Weapon>();
            if (weapon != null) profile.BulletShellPrefab = GetBulletShellPrefab(weapon);

            Damager damager = JUItemPointUtility.GetDamager(itemObject);

            if (damager != null)
            {
                profile.DamagerSize = JUItemPointUtility.GetDamagerSize(damager);
                profile.DamagerCenter = JUItemPointUtility.GetDamagerCenter(damager);
                profile.DamagerSwingSounds = new List<AudioClip>(damager.SwingSounds);
                profile.DamagerHitEffects = new List<SurfaceAudiosWithFX>(Array.ConvertAll(damager.HitParticlesList, JUItemPointUtility.CopyHitEffect));
            }
        }

        private static GameObject GetBulletShellPrefab(Weapon weapon)
        {
            GameObject bulletShell = weapon.BulletCasingPrefab;
            if (bulletShell == null || !bulletShell.transform.IsChildOf(weapon.transform)) return bulletShell;

            while (bulletShell != null && (bulletShell.transform.parent != null || !EditorUtility.IsPersistent(bulletShell)))
            {
                bulletShell = PrefabUtility.GetCorrespondingObjectFromSource(bulletShell);
            }

            return bulletShell;
        }
        #endregion
    }
}

#endif
