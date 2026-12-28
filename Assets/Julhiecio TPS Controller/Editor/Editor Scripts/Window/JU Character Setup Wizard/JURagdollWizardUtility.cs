#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using System.Reflection;
using JUTPS;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    public static class JURagdollWizardUtility
    {
        private const string RagdollBuilderTypeName = "UnityEditor.RagdollBuilder";
        private const string BonesLayerName = "Bones";
        private const BindingFlags MemberBindingFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static ScriptableWizard openWizard;
        private static GameObject ragdollCharacter;
        private static List<GameObject> hiddenHitboxes = new List<GameObject>();

        public static bool HasRagdoll(GameObject character)
        {
            Animator animator = character != null ? character.GetComponent<Animator>() : null;
            if (!JUItemProfileUtility.IsHumanoid(animator)) return false;

            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            return hips != null && (hips.GetComponent<Rigidbody>() != null || hips.GetComponentInChildren<CharacterJoint>(true) != null);
        }

        public static void Open(GameObject character, List<string> warnings)
        {
            Animator animator = character.GetComponent<Animator>();

            if (!JUItemProfileUtility.IsHumanoid(animator))
            {
                warnings.Add("The Ragdoll Wizard needs a humanoid Animator.");
                return;
            }

            Type ragdollBuilderType = typeof(Editor).Assembly.GetType(RagdollBuilderTypeName);

            if (ragdollBuilderType == null)
            {
                warnings.Add("Unity's Ragdoll Wizard was not found in this Unity version.");
                return;
            }

            ScriptableWizard wizard = ScriptableWizard.DisplayWizard("Create Ragdoll", ragdollBuilderType, "Create");

            SetBone(wizard, "pelvis", animator, HumanBodyBones.Hips);
            SetBone(wizard, "leftHips", animator, HumanBodyBones.LeftUpperLeg);
            SetBone(wizard, "leftKnee", animator, HumanBodyBones.LeftLowerLeg);
            SetBone(wizard, "leftFoot", animator, HumanBodyBones.LeftFoot);
            SetBone(wizard, "rightHips", animator, HumanBodyBones.RightUpperLeg);
            SetBone(wizard, "rightKnee", animator, HumanBodyBones.RightLowerLeg);
            SetBone(wizard, "rightFoot", animator, HumanBodyBones.RightFoot);
            SetBone(wizard, "leftArm", animator, HumanBodyBones.LeftUpperArm);
            SetBone(wizard, "leftElbow", animator, HumanBodyBones.LeftLowerArm);
            SetBone(wizard, "rightArm", animator, HumanBodyBones.RightUpperArm);
            SetBone(wizard, "rightElbow", animator, HumanBodyBones.RightLowerArm);
            SetBone(wizard, "middleSpine", animator, HumanBodyBones.Spine);
            SetBone(wizard, "head", animator, HumanBodyBones.Head);

            MethodInfo onWizardUpdate = ragdollBuilderType.GetMethod("OnWizardUpdate", MemberBindingFlags);
            if (onWizardUpdate != null) onWizardUpdate.Invoke(wizard, null);

            ShowHitboxes();
            HideHitboxes(character);

            openWizard = wizard;
            ragdollCharacter = character;

            EditorApplication.update -= WaitForWizardToClose;
            EditorApplication.update += WaitForWizardToClose;

            AssemblyReloadEvents.beforeAssemblyReload -= ShowHitboxes;
            AssemblyReloadEvents.beforeAssemblyReload += ShowHitboxes;

            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void SetBone(ScriptableWizard wizard, string fieldName, Animator animator, HumanBodyBones bone)
        {
            FieldInfo field = wizard.GetType().GetField(fieldName, MemberBindingFlags);
            if (field != null) field.SetValue(wizard, animator.GetBoneTransform(bone));
        }

        private static void WaitForWizardToClose()
        {
            if (openWizard != null) return;

            EditorApplication.update -= WaitForWizardToClose;
            AssignBonesLayer(ragdollCharacter);
            ShowHitboxes();
            ragdollCharacter = null;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) ShowHitboxes();
        }

        // The Ragdoll Wizard deletes every active collider under the bones.
        private static void HideHitboxes(GameObject character)
        {
            foreach (Damager hitbox in character.GetComponentsInChildren<Damager>())
            {
                hitbox.gameObject.SetActive(false);
                hiddenHitboxes.Add(hitbox.gameObject);
            }
        }

        private static void ShowHitboxes()
        {
            foreach (GameObject hitbox in hiddenHitboxes)
            {
                if (hitbox == null) continue;

                hitbox.SetActive(true);
                EditorUtility.SetDirty(hitbox);
            }

            hiddenHitboxes.Clear();
        }

        private static void AssignBonesLayer(GameObject character)
        {
            int bonesLayer = LayerMask.NameToLayer(BonesLayerName);
            Animator animator = character != null ? character.GetComponent<Animator>() : null;

            if (bonesLayer < 0 || animator == null) return;

            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) return;

            foreach (Rigidbody boneBody in hips.GetComponentsInChildren<Rigidbody>())
            {
                Undo.RecordObject(boneBody.gameObject, "Assign Ragdoll Bones Layer");
                boneBody.gameObject.layer = bonesLayer;
            }
        }
    }
}

#endif
