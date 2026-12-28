#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPS.InventorySystem;
using JUTPS.ItemSystem;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    public static class JUItemProfileUtility
    {
        #region CAPTURE
        public static List<JUItemEntry> CaptureItems(GameObject character, List<string> warnings)
        {
            Animator animator = character.GetComponent<Animator>();
            List<JUItemEntry> entries = new List<JUItemEntry>();

            if (!IsHumanoid(animator))
            {
                warnings.Add("Items were not saved because the character has no humanoid Animator.");
                return entries;
            }

            Dictionary<Transform, HumanBodyBones> bonesByTransform = GetBonesByTransform(animator);
            HashSet<GameObject> capturedItemRoots = new HashSet<GameObject>();

            foreach (JUItem item in character.GetComponentsInChildren<JUItem>(true))
            {
                GameObject itemRoot = PrefabUtility.GetNearestPrefabInstanceRoot(item.gameObject);

                if (itemRoot == null || itemRoot == character || !itemRoot.transform.IsChildOf(character.transform))
                {
                    warnings.Add($"{item.name} is not a prefab instance and was not saved.");
                    continue;
                }

                if (!capturedItemRoots.Add(itemRoot)) continue;

                GameObject prefab = GetItemPrefab(itemRoot);

                if (prefab == null)
                {
                    warnings.Add($"The prefab of {item.name} was not found.");
                    continue;
                }

                entries.Add(CreateEntry(item, itemRoot.transform, prefab, animator, bonesByTransform, character.transform));
            }

            return entries;
        }

        private static JUItemEntry CreateEntry(JUItem item, Transform itemRoot, GameObject prefab, Animator animator, Dictionary<Transform, HumanBodyBones> bonesByTransform, Transform characterRoot)
        {
            JUHoldableItem holdableItem = item as JUHoldableItem;
            Transform parentBone = FindParentBone(itemRoot, holdableItem, animator, bonesByTransform, characterRoot, out HumanBodyBones bone);
            Transform space = parentBone != null ? parentBone : characterRoot;

            return new JUItemEntry
            {
                ItemName = string.IsNullOrEmpty(item.ItemName) ? itemRoot.name : item.ItemName,
                Prefab = prefab,
                IsHoldable = holdableItem != null,
                IsLeftHandItem = holdableItem != null && bone == HumanBodyBones.LeftHand,
                UseCharacterRoot = parentBone == null,
                ParentBone = bone,
                LocalPosition = space.InverseTransformPoint(itemRoot.position),
                LocalRotation = Quaternion.Inverse(space.rotation) * itemRoot.rotation,
                LocalScale = DivideScale(itemRoot.lossyScale, space.lossyScale),
                DualItemPrefab = bone == HumanBodyBones.RightHand ? FindDualItemPrefab(holdableItem, characterRoot) : null,
                WieldingSettings = CaptureWieldingSettings(holdableItem, prefab)
            };
        }

        private static GameObject FindDualItemPrefab(JUHoldableItem holdableItem, Transform characterRoot)
        {
            if (holdableItem == null || holdableItem.DualItemToWielding == null) return null;
            if (!holdableItem.DualItemToWielding.transform.IsChildOf(characterRoot)) return null;

            return GetItemPrefab(PrefabUtility.GetNearestPrefabInstanceRoot(holdableItem.DualItemToWielding.gameObject));
        }

        private static List<JUPropertyOverride> CaptureWieldingSettings(JUHoldableItem holdableItem, GameObject prefab)
        {
            List<JUPropertyOverride> wieldingSettings = new List<JUPropertyOverride>();
            JUHoldableItem prefabItem = prefab.GetComponentInChildren<JUHoldableItem>(true);

            if (holdableItem == null || prefabItem == null) return wieldingSettings;

            string[] propertyPaths = { "HoldPose", "PushItemFrom", "ItemWieldPositionID", "ForceDualWielding", "BlockFireMode", "RecoilForceRotation", "AttackAnimatorParameterName" };
            SerializedObject serializedItem = new SerializedObject(holdableItem);
            SerializedObject serializedPrefabItem = new SerializedObject(prefabItem);

            foreach (string propertyPath in propertyPaths)
            {
                SerializedProperty itemProperty = serializedItem.FindProperty(propertyPath);
                SerializedProperty prefabProperty = serializedPrefabItem.FindProperty(propertyPath);

                if (itemProperty == null || prefabProperty == null || SerializedProperty.DataEquals(itemProperty, prefabProperty)) continue;

                System.Type fieldType = JUCharacterProfileSerializer.FindFieldType(holdableItem.GetType(), propertyPath);
                if (!JUCharacterProfileSerializer.TryGetPropertyType(fieldType, out JUPropertyType propertyType)) continue;

                JUPropertyOverride wieldingSetting = new JUPropertyOverride("Wielding", propertyPath, propertyType);
                if (JUCharacterProfileSerializer.TryReadValue(itemProperty, wieldingSetting)) wieldingSettings.Add(wieldingSetting);
            }

            return wieldingSettings;
        }

        private static Transform FindParentBone(Transform itemRoot, JUHoldableItem holdableItem, Animator animator, Dictionary<Transform, HumanBodyBones> bonesByTransform, Transform characterRoot, out HumanBodyBones bone)
        {
            if (holdableItem != null)
            {
                bool isLeftHandItem = holdableItem.IsLeftHandItem || itemRoot.IsChildOf(animator.GetBoneTransform(HumanBodyBones.LeftHand));
                bone = isLeftHandItem ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
                return animator.GetBoneTransform(bone);
            }

            Transform current = itemRoot.parent;

            while (current != null && current != characterRoot)
            {
                if (bonesByTransform.TryGetValue(current, out bone)) return current;

                current = current.parent;
            }

            bone = HumanBodyBones.Hips;
            return null;
        }

        public static JUItemEntry CreateEntryFromInstance(GameObject character, GameObject itemInstance)
        {
            Animator animator = character.GetComponent<Animator>();
            JUItem item = itemInstance.GetComponentInChildren<JUItem>(true);
            GameObject prefab = GetItemPrefab(itemInstance);

            if (!IsHumanoid(animator) || item == null || prefab == null) return null;

            return CreateEntry(item, itemInstance.transform, prefab, animator, GetBonesByTransform(animator), character.transform);
        }
        #endregion

        #region ADD
        public static GameObject InstantiateItemOnCharacter(GameObject character, GameObject prefab, List<string> warnings)
        {
            if (GetItemPrefabsOnCharacter(character).Contains(prefab))
            {
                warnings.Add($"{prefab.name} is already on the character.");
                return null;
            }

            Animator animator = character.GetComponent<Animator>();
            JUHoldableItem holdableItem = prefab.GetComponentInChildren<JUItem>(true) as JUHoldableItem;
            Transform parent = null;

            if (holdableItem != null && IsHumanoid(animator))
            {
                parent = animator.GetBoneTransform(holdableItem.IsLeftHandItem ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            }

            if (parent == null)
            {
                parent = character.transform;
                warnings.Add($"{prefab.name} is not a holdable item, so it was placed on the character root.");
            }

            GameObject itemInstance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(itemInstance, "Add Item");
            itemInstance.transform.SetParent(parent, false);
            itemInstance.transform.localScale = DivideScale(prefab.transform.localScale, parent.lossyScale);

            RefreshInventory(character);
            return itemInstance;
        }
        #endregion

        #region LOAD
        public static int LoadItems(GameObject character, JUCharacterSetupProfile profile, List<string> rootItemNames, List<string> warnings)
        {
            Animator animator = character.GetComponent<Animator>();

            if (!IsHumanoid(animator))
            {
                warnings.Add("Items were not loaded because the character has no humanoid Animator.");
                return 0;
            }

            HashSet<GameObject> existingPrefabs = GetItemPrefabsOnCharacter(character);
            Dictionary<JUHoldableItem, GameObject> dualItemPrefabs = new Dictionary<JUHoldableItem, GameObject>();
            int loadedItemCount = 0;

            foreach (JUItemEntry entry in profile.Items)
            {
                GameObject itemPrefab = GetItemPrefab(entry.Prefab);

                if (itemPrefab == null)
                {
                    warnings.Add($"{entry.ItemName} has no prefab reference.");
                    continue;
                }

                if (existingPrefabs.Contains(itemPrefab))
                {
                    warnings.Add($"{entry.ItemName} is already on the character.");
                    continue;
                }

                Transform parent = entry.UseCharacterRoot ? null : animator.GetBoneTransform(entry.ParentBone);

                if (parent == null)
                {
                    parent = character.transform;
                    rootItemNames.Add(entry.ItemName);
                }

                JUHoldableItem holdableItem = InstantiateItem(entry, itemPrefab, parent).GetComponentInChildren<JUHoldableItem>(true);

                if (holdableItem != null)
                {
                    ApplyWieldingSettings(holdableItem, entry.WieldingSettings, warnings);
                    if (entry.DualItemPrefab != null) dualItemPrefabs.Add(holdableItem, entry.DualItemPrefab);
                }

                loadedItemCount++;
            }

            foreach (KeyValuePair<JUHoldableItem, GameObject> dualItemPrefab in dualItemPrefabs)
            {
                LinkDualItem(dualItemPrefab.Key, dualItemPrefab.Value, animator, warnings);
            }

            RefreshInventory(character);
            return loadedItemCount;
        }

        private static GameObject InstantiateItem(JUItemEntry entry, GameObject itemPrefab, Transform parent)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(itemPrefab);
            Undo.RegisterCreatedObjectUndo(instance, "Load Items");

            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = entry.LocalPosition;
            instance.transform.localRotation = entry.LocalRotation;
            instance.transform.localScale = entry.LocalScale;

            return instance;
        }

        private static void ApplyWieldingSettings(JUHoldableItem holdableItem, List<JUPropertyOverride> wieldingSettings, List<string> warnings)
        {
            SerializedObject serializedItem = new SerializedObject(holdableItem);

            foreach (JUPropertyOverride wieldingSetting in wieldingSettings)
            {
                SerializedProperty itemProperty = serializedItem.FindProperty(wieldingSetting.PropertyPath);

                if (itemProperty == null || !JUCharacterProfileSerializer.TryWriteValue(itemProperty, wieldingSetting))
                {
                    warnings.Add($"{holdableItem.name}: '{wieldingSetting.PropertyPath}' could not be applied.");
                }
            }

            serializedItem.ApplyModifiedProperties();
        }

        private static void LinkDualItem(JUHoldableItem holdableItem, GameObject dualItemPrefab, Animator animator, List<string> warnings)
        {
            Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);

            foreach (JUHoldableItem leftHandItem in leftHand.GetComponentsInChildren<JUHoldableItem>(true))
            {
                if (GetItemPrefab(PrefabUtility.GetNearestPrefabInstanceRoot(leftHandItem.gameObject)) != dualItemPrefab) continue;

                SerializedObject serializedItem = new SerializedObject(holdableItem);
                serializedItem.FindProperty("DualItemToWielding").objectReferenceValue = leftHandItem;
                serializedItem.ApplyModifiedProperties();
                return;
            }

            warnings.Add($"{holdableItem.name}: the dual item {dualItemPrefab.name} was not found in the left hand.");
        }

        private static void RefreshInventory(GameObject character)
        {
            JUInventory inventory = character.GetComponent<JUInventory>();
            if (inventory == null) return;

            Undo.RecordObject(inventory, "Load Items");
            inventory.SetupItems();
        }

        private static HashSet<GameObject> GetItemPrefabsOnCharacter(GameObject character)
        {
            HashSet<GameObject> prefabs = new HashSet<GameObject>();

            foreach (JUItem item in character.GetComponentsInChildren<JUItem>(true))
            {
                GameObject itemRoot = PrefabUtility.GetNearestPrefabInstanceRoot(item.gameObject);
                if (itemRoot == null || itemRoot == character) continue;

                GameObject prefab = GetItemPrefab(itemRoot);
                if (prefab != null) prefabs.Add(prefab);
            }

            return prefabs;
        }
        #endregion

        #region UTILITIES
        public static bool IsHumanoid(Animator animator)
        {
            return animator != null && animator.isHuman && animator.avatar != null;
        }

        // Items nested in a character prefab point to the character asset first, so the source is followed until the root of the item prefab.
        private static GameObject GetItemPrefab(GameObject itemObject)
        {
            while (itemObject != null && itemObject.transform.parent != null)
            {
                itemObject = PrefabUtility.GetCorrespondingObjectFromSource(itemObject);
            }

            return itemObject;
        }

        private static Dictionary<Transform, HumanBodyBones> GetBonesByTransform(Animator animator)
        {
            Dictionary<Transform, HumanBodyBones> bonesByTransform = new Dictionary<Transform, HumanBodyBones>();

            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                HumanBodyBones bone = (HumanBodyBones)i;
                Transform boneTransform = animator.GetBoneTransform(bone);

                if (boneTransform != null && !bonesByTransform.ContainsKey(boneTransform))
                {
                    bonesByTransform.Add(boneTransform, bone);
                }
            }

            return bonesByTransform;
        }

        private static Vector3 DivideScale(Vector3 scale, Vector3 parentScale)
        {
            return new Vector3(
                Mathf.Approximately(parentScale.x, 0) ? scale.x : scale.x / parentScale.x,
                Mathf.Approximately(parentScale.y, 0) ? scale.y : scale.y / parentScale.y,
                Mathf.Approximately(parentScale.z, 0) ? scale.z : scale.z / parentScale.z);
        }
        #endregion
    }
}

#endif
