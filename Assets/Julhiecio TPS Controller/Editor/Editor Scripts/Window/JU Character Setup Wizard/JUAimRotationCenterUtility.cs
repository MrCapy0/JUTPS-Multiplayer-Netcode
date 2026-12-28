#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using JUTPS;
using JUTPS.ItemSystem;
using JUTPS.WeaponSystem;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    public static class JUAimRotationCenterUtility
    {
        #region CAPTURE
        public static bool Capture(GameObject character, JUAimRotationCenterData data, List<string> warnings)
        {
            WeaponAimRotationCenter rotationCenter = character.GetComponentInChildren<WeaponAimRotationCenter>(true);

            if (rotationCenter == null)
            {
                warnings.Add("No Weapon Aim Rotation Center was found on the character.");
                return false;
            }

            Animator animator = character.GetComponent<Animator>();
            Transform parentSpace = FindParentSpace(rotationCenter.transform, character.transform, animator, out bool useCharacterRoot, out HumanBodyBones parentBone);

            data.UseCharacterRoot = useCharacterRoot;
            data.ParentBone = parentBone;
            data.Nodes = new List<JUTransformNode>();

            Dictionary<Transform, int> nodeIndices = new Dictionary<Transform, int>();
            CaptureNode(rotationCenter.transform, -1, parentSpace, data.Nodes, nodeIndices);
            CaptureWeaponPositions(rotationCenter, data, nodeIndices, warnings);

            data.LimitLocalRotations = rotationCenter.LimitLocalRotations;
            data.MinAngles = rotationCenter.MinAngles;
            data.MaxAngles = rotationCenter.MaxAngles;
            data.HasData = true;

            return true;
        }

        private static void CaptureNode(Transform target, int parentIndex, Transform parentSpace, List<JUTransformNode> nodes, Dictionary<Transform, int> nodeIndices)
        {
            bool isRoot = parentIndex < 0;

            JUTransformNode node = new JUTransformNode
            {
                Name = target.name,
                ParentIndex = parentIndex,
                IsActive = target.gameObject.activeSelf,
                LocalPosition = isRoot ? parentSpace.InverseTransformPoint(target.position) : target.localPosition,
                LocalRotation = isRoot ? Quaternion.Inverse(parentSpace.rotation) * target.rotation : target.localRotation,
                LocalScale = target.localScale
            };

            foreach (Component component in target.GetComponents<Component>())
            {
                if (component == null || component is Transform || component is WeaponAimRotationCenter) continue;

                node.ComponentTypeNames.Add(component.GetType().AssemblyQualifiedName);
                node.ComponentJsons.Add(EditorJsonUtility.ToJson(component));
            }

            int nodeIndex = nodes.Count;
            nodes.Add(node);
            nodeIndices.Add(target, nodeIndex);

            foreach (Transform child in target)
            {
                bool isItem = child.GetComponent<JUItem>() != null;
                bool isRuntimeObject = (child.gameObject.hideFlags & HideFlags.DontSave) != 0;

                if (isItem || isRuntimeObject) continue;

                CaptureNode(child, nodeIndex, parentSpace, nodes, nodeIndices);
            }
        }

        private static void CaptureWeaponPositions(WeaponAimRotationCenter rotationCenter, JUAimRotationCenterData data, Dictionary<Transform, int> nodeIndices, List<string> warnings)
        {
            data.WeaponPositionsLength = rotationCenter.WeaponPositionsLengh;
            data.WeaponPositionNames = new List<string>();
            data.WeaponPositionNodeIndices = new List<int>();

            for (int i = 0; i < rotationCenter.WeaponPositionTransform.Count; i++)
            {
                Transform weaponPosition = rotationCenter.WeaponPositionTransform[i];

                if (weaponPosition == null || !nodeIndices.TryGetValue(weaponPosition, out int nodeIndex))
                {
                    warnings.Add($"Weapon position {i} is missing or outside the Weapon Aim Rotation Center and was not saved.");
                    continue;
                }

                string positionName = i < rotationCenter.WeaponPositionName.Count ? rotationCenter.WeaponPositionName[i] : weaponPosition.name;

                data.WeaponPositionNames.Add(positionName);
                data.WeaponPositionNodeIndices.Add(nodeIndex);
            }
        }
        #endregion

        #region REBUILD
        public static bool Rebuild(GameObject character, JUAimRotationCenterData data, List<string> warnings)
        {
            if (!data.HasData || data.Nodes.Count == 0) return false;

            Animator animator = character.GetComponent<Animator>();
            Transform parent = data.UseCharacterRoot || animator == null ? character.transform : animator.GetBoneTransform(data.ParentBone);

            if (parent == null)
            {
                parent = character.transform;
                warnings.Add("The Weapon Aim Rotation Center bone was not found, it was placed on the character root.");
            }

            RemoveExistingRotationCenters(character, warnings);

            List<Transform> createdTransforms = new List<Transform>();

            foreach (JUTransformNode node in data.Nodes)
            {
                Transform nodeParent = node.ParentIndex < 0 ? parent : createdTransforms[node.ParentIndex];
                createdTransforms.Add(CreateNode(node, nodeParent, warnings));
            }

            WeaponAimRotationCenter rotationCenter = Undo.AddComponent<WeaponAimRotationCenter>(createdTransforms[0].gameObject);
            SetupRotationCenter(rotationCenter, data, createdTransforms);
            AssignToCharacter(character, rotationCenter);

            return true;
        }

        private static Transform CreateNode(JUTransformNode node, Transform parent, List<string> warnings)
        {
            GameObject nodeObject = new GameObject(node.Name);
            Undo.RegisterCreatedObjectUndo(nodeObject, "Rebuild Weapon Aim Rotation Center");

            Transform nodeTransform = nodeObject.transform;
            nodeTransform.SetParent(parent, false);
            nodeTransform.localPosition = node.LocalPosition;
            nodeTransform.localRotation = node.LocalRotation;
            nodeTransform.localScale = node.LocalScale;

            for (int i = 0; i < node.ComponentTypeNames.Count; i++)
            {
                Type componentType = Type.GetType(node.ComponentTypeNames[i]);

                if (componentType == null)
                {
                    warnings.Add($"A component on '{node.Name}' was not found in the project and was skipped.");
                    continue;
                }

                Component component = nodeObject.GetComponent(componentType);
                if (component == null) component = nodeObject.AddComponent(componentType);

                if (component != null) EditorJsonUtility.FromJsonOverwrite(node.ComponentJsons[i], component);
            }

            nodeObject.SetActive(node.IsActive);
            return nodeTransform;
        }

        private static void SetupRotationCenter(WeaponAimRotationCenter rotationCenter, JUAimRotationCenterData data, List<Transform> createdTransforms)
        {
            rotationCenter.WeaponPositionName = new List<string>(data.WeaponPositionNames);
            rotationCenter.WeaponPositionTransform = new List<Transform>();
            rotationCenter.ID = new List<int>();

            for (int i = 0; i < data.WeaponPositionNodeIndices.Count; i++)
            {
                rotationCenter.WeaponPositionTransform.Add(createdTransforms[data.WeaponPositionNodeIndices[i]]);
                rotationCenter.ID.Add(i);
            }

            rotationCenter.WeaponPositionsLengh = data.WeaponPositionsLength;
            rotationCenter.LimitLocalRotations = data.LimitLocalRotations;
            rotationCenter.MinAngles = data.MinAngles;
            rotationCenter.MaxAngles = data.MaxAngles;
            rotationCenter.StoreLocalTransform();

            EditorUtility.SetDirty(rotationCenter);
        }

        private static void AssignToCharacter(GameObject character, WeaponAimRotationCenter rotationCenter)
        {
            JUCharacterController controller = character.GetComponent<JUCharacterController>();
            if (controller == null) return;

            Undo.RecordObject(controller, "Rebuild Weapon Aim Rotation Center");
            controller.PivotItemRotation = rotationCenter.gameObject;
            controller.WeaponHoldingPositions = rotationCenter;
            EditorUtility.SetDirty(controller);
        }

        private static void RemoveExistingRotationCenters(GameObject character, List<string> warnings)
        {
            foreach (WeaponAimRotationCenter existingCenter in character.GetComponentsInChildren<WeaponAimRotationCenter>(true))
            {
                GameObject existingObject = existingCenter.gameObject;
                bool isLockedByPrefab = PrefabUtility.IsPartOfPrefabInstance(existingObject) && !PrefabUtility.IsAddedGameObjectOverride(existingObject);

                if (isLockedByPrefab)
                {
                    Undo.RecordObject(existingObject, "Rebuild Weapon Aim Rotation Center");
                    existingObject.SetActive(false);
                    warnings.Add($"'{existingObject.name}' is part of a prefab, so it was disabled instead of deleted.");
                    continue;
                }

                Undo.DestroyObjectImmediate(existingObject);
            }
        }
        #endregion

        private static Transform FindParentSpace(Transform target, Transform characterRoot, Animator animator, out bool useCharacterRoot, out HumanBodyBones parentBone)
        {
            useCharacterRoot = true;
            parentBone = HumanBodyBones.Hips;

            if (!JUItemProfileUtility.IsHumanoid(animator)) return characterRoot;

            for (Transform current = target.parent; current != null && current != characterRoot; current = current.parent)
            {
                for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
                {
                    if (animator.GetBoneTransform((HumanBodyBones)i) != current) continue;

                    useCharacterRoot = false;
                    parentBone = (HumanBodyBones)i;
                    return current;
                }
            }

            return characterRoot;
        }
    }
}

#endif
