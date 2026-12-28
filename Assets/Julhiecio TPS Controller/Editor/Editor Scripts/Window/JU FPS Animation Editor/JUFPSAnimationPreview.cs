#if UNITY_EDITOR

using System.Linq;
using JUTPS.FPSAnimation;
using JUTPS.ItemSystem;
using JUTPS.WeaponSystem;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    // Plays the FPS animations in a temporary copy of the character, the original character is never changed.
    public class JUFPSAnimationPreview
    {
        private const string DefaultBodyClipName = "Fire Mode Idle";

        private readonly GameObject Character;
        private readonly Vector3 CharacterPosition;
        private readonly Quaternion CharacterRotation;
        private readonly Transform Spine;
        private readonly JUFPSArms Arms;
        private readonly JUHandPoseCache PoseCache;
        private readonly JUFingerPoser RightFingers;
        private readonly JUFingerPoser LeftFingers;
        private readonly Camera Camera;

        public JUHoldableItem[] RightItems { get; private set; }
        public JUHoldableItem[] LeftItems { get; private set; }
        public AnimationClip[] BodyClips { get; private set; }

        public AnimationClip BodyClip { get; set; }
        public float BodyClipTime { get; set; }

        // Shows this pose instead of the poses of the item and the keyframes.
        public JUHandPose RightPoseOverride { get; set; }
        public JUHandPose LeftPoseOverride { get; set; }

        public JUHoldableItem RightItem => Arms.RightItem;
        public JUHoldableItem LeftItem => Arms.LeftItem;
        public Vector3 ViewPosition => Arms.ViewPosition;
        public Quaternion ViewRotation => Arms.ViewRotation;
        public bool IsValid => Character;

        public JUFPSAnimationPreview(GameObject character, Vector3 position, Quaternion rotation)
        {
            CharacterPosition = position;
            CharacterRotation = rotation;

            Character = Object.Instantiate(character, position, rotation);
            Character.name = "FPS Animation Preview";
            Character.SetActive(true);
            SetHideFlags(Character.transform);
            DisableTrails();
            EnableSkinningPerRender();

            Animator animator = Character.GetComponent<Animator>();
            Spine = GetSpine(animator);
            Arms = new JUFPSArms(animator);
            Arms.WieldCenter = Character.GetComponentInChildren<WeaponAimRotationCenter>(true);

            JUFPSProceduralAnimation proceduralAnimation = Character.GetComponent<JUFPSProceduralAnimation>();
            if (proceduralAnimation) Arms.ShoulderOffset = proceduralAnimation.ShoulderOffset;

            PoseCache = new JUHandPoseCache(animator);
            RightFingers = new JUFingerPoser(animator, PoseCache, true);
            LeftFingers = new JUFingerPoser(animator, PoseCache, false);

            RightItems = GetItems(animator.GetBoneTransform(HumanBodyBones.RightHand));
            LeftItems = GetItems(animator.GetBoneTransform(HumanBodyBones.LeftHand));

            BodyClips = GetBodyClips(animator);
            BodyClip = BodyClips.FirstOrDefault(clip => clip.name.Contains(DefaultBodyClipName));

            Camera = CreateCamera();
            SetItems(null, null);
        }

        public static bool IsValidCharacter(GameObject character)
        {
            if (!character) return false;

            Animator animator = character.GetComponent<Animator>();
            return animator && animator.avatar && animator.avatar.isHuman;
        }

        // The selected object can be a mesh, a bone or an item of the character.
        public static GameObject FindCharacter(GameObject selectedObject)
        {
            Animator characterAnimator = selectedObject.GetComponentsInParent<Animator>(true).FirstOrDefault(animator => IsValidCharacter(animator.gameObject));
            return characterAnimator ? characterAnimator.gameObject : null;
        }

        public void Dispose()
        {
            PoseCache.Dispose();

            if (Camera) Object.DestroyImmediate(Camera.gameObject);
            if (Character) Object.DestroyImmediate(Character);
        }

        public void SetItems(JUHoldableItem rightItem, JUHoldableItem leftItem)
        {
            Arms.RightItem = rightItem;
            Arms.LeftItem = leftItem;

            foreach (JUHoldableItem item in RightItems) item.gameObject.SetActive(item == rightItem);
            foreach (JUHoldableItem item in LeftItems) item.gameObject.SetActive(item == leftItem);
        }

        #region SAMPLING
        public void Sample(JUFPSAnimation animation, float time)
        {
            SampleBody(BodyClip, BodyClipTime);

            // The other hand needs the item in the final position.
            bool isRightHandFirst = RightItem || !LeftItem;
            SampleHand(animation, time, isRightHandFirst);
            SampleHand(animation, time, !isRightHandFirst);
        }

        public void SampleBody(AnimationClip clip, float time)
        {
            if (clip) clip.SampleAnimation(Character, time * clip.length);

            Character.transform.SetPositionAndRotation(CharacterPosition, CharacterRotation);

            Arms.ViewPosition = Spine.position;
            Arms.ViewRotation = CharacterRotation;
            if (Arms.WieldCenter) Arms.WieldCenter.transform.SetPositionAndRotation(Spine.position, CharacterRotation);
        }

        private void SampleHand(JUFPSAnimation animation, float time, bool isRightHand)
        {
            JUHandSample target = Arms.GetHandTarget(animation, time, isRightHand);

            target.Position = ViewPosition + ViewRotation * target.Position;
            target.Rotation = ViewRotation * target.Rotation;
            Arms.MoveHand(animation, isRightHand, target);

            JUHandPose itemPose = GetItemPose(animation, isRightHand);
            JUHandPose pose = target.HandPose ? target.HandPose : itemPose;
            JUHandPose nextPose = target.NextHandPose ? target.NextHandPose : itemPose;

            JUHandPose poseOverride = isRightHand ? RightPoseOverride : LeftPoseOverride;
            if (poseOverride)
            {
                pose = poseOverride;
                nextPose = poseOverride;
            }

            JUFingerPoser fingers = isRightHand ? RightFingers : LeftFingers;
            fingers.Apply(pose, nextPose, target.HandPoseBlend, 0.01f, 1);
        }

        private JUHandPose GetItemPose(JUFPSAnimation animation, bool isRightHand)
        {
            JUHoldableItem item = GetHandItem(animation, isRightHand);
            if (!item) return null;

            return isRightHand ? item.RightHandPose : item.LeftHandPose;
        }

        // The item that stores the pose of this hand, the support hand uses the item of the other hand.
        public JUHoldableItem GetHandItem(JUFPSAnimation animation, bool isRightHand)
        {
            JUHoldableItem item = Arms.GetItem(isRightHand);
            if (!item && Arms.IsSupportHand(animation, isRightHand)) item = Arms.GetItem(!isRightHand);

            return item;
        }
        #endregion

        #region HANDS
        public JUArmIK GetArm(bool isRightHand)
        {
            return Arms.GetArm(isRightHand);
        }

        public Vector3 GetShoulderPosition(bool isRightHand)
        {
            return Arms.GetArm(isRightHand).ShoulderPosition;
        }

        public bool CanEditHand(JUFPSAnimation animation, bool isRightHand)
        {
            return !Arms.IsSupportHand(animation, isRightHand) || animation.SupportHand == JUSupportHandMode.FollowItemHand;
        }

        // Does the opposite of the sampling: finds the keyframe values that put the hand in this position.
        public void SetHandPosition(JUFPSAnimation animation, bool isRightHand, Vector3 position, Quaternion rotation, ref JUHandKeyframe keyframe)
        {
            Quaternion newRotation;

            if (Arms.IsSupportHand(animation, isRightHand))
            {
                JUArmIK itemArm = Arms.GetArm(!isRightHand);
                keyframe.Position = Quaternion.Inverse(itemArm.HandRotation) * (position - itemArm.HandPosition);
                newRotation = Quaternion.Inverse(itemArm.HandRotation) * rotation;
            }
            else
            {
                keyframe.Position = Quaternion.Inverse(ViewRotation) * (position - ViewPosition);
                newRotation = Quaternion.Inverse(ViewRotation) * rotation;
                Arms.RemoveOffset(animation, ref keyframe.Position, ref newRotation);

                JUHoldableItem item = Arms.GetItem(isRightHand);
                if (item && animation.UseItemWieldPosition && Arms.WieldCenter)
                {
                    Arms.GetWieldPosition(isRightHand, out Vector3 wieldPosition, out Quaternion wieldRotation);
                    keyframe.Position -= wieldPosition;
                    newRotation *= Quaternion.Inverse(wieldRotation);
                }
            }

            if (Quaternion.Angle(newRotation, Quaternion.Euler(keyframe.Rotation)) > 0.01f) keyframe.Rotation = ToSignedAngles(newRotation);
        }

        public JUHandKeyframe GetHandKeyframe(bool isRightHand)
        {
            JUArmIK arm = Arms.GetArm(isRightHand);
            Quaternion toView = Quaternion.Inverse(ViewRotation);

            return new JUHandKeyframe
            {
                Position = toView * (arm.HandPosition - ViewPosition),
                Rotation = ToSignedAngles(toView * arm.HandRotation),
                ElbowAngle = Mathf.Clamp(arm.GetElbowAngle(ViewRotation * Vector3.down), -45, 135)
            };
        }

        public void ReadHandPose(JUHandPose pose, bool isRightHand)
        {
            PoseCache.ReadPose(pose, isRightHand);
        }

        public static Vector3 ToSignedAngles(Quaternion rotation)
        {
            Vector3 angles = rotation.eulerAngles;
            return new Vector3(Mathf.DeltaAngle(0, angles.x), Mathf.DeltaAngle(0, angles.y), Mathf.DeltaAngle(0, angles.z));
        }
        #endregion

        #region CAMERA
        public void Render(RenderTexture texture, Vector3 cameraOffset, float fieldOfView)
        {
            Camera.transform.SetPositionAndRotation(ViewPosition + ViewRotation * cameraOffset, ViewRotation);
            Camera.fieldOfView = fieldOfView;
            Camera.aspect = (float)texture.width / texture.height;
            Camera.targetTexture = texture;
            Camera.Render();
            Camera.targetTexture = null;
        }

        public Vector3 GetViewportPoint(Vector3 position)
        {
            return Camera.WorldToViewportPoint(position);
        }

        private Camera CreateCamera()
        {
            GameObject cameraObject = EditorUtility.CreateGameObjectWithHideFlags("FPS Animation Preview Camera", HideFlags.HideAndDontSave, typeof(Camera));

            Camera camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            camera.nearClipPlane = 0.03f;
            return camera;
        }
        #endregion

        #region CHARACTER
        private static Transform GetSpine(Animator animator)
        {
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            return head.parent.parent;
        }

        // The same item in the character that was copied.
        public JUHoldableItem GetOriginalItem(GameObject originalCharacter, JUHoldableItem previewItem)
        {
            int itemIndex = System.Array.IndexOf(Character.GetComponentsInChildren<JUHoldableItem>(true), previewItem);
            JUHoldableItem[] originalItems = originalCharacter.GetComponentsInChildren<JUHoldableItem>(true);

            return itemIndex >= 0 && itemIndex < originalItems.Length ? originalItems[itemIndex] : null;
        }

        private static JUHoldableItem[] GetItems(Transform hand)
        {
            return hand.GetComponentsInChildren<JUHoldableItem>(true);
        }

        private static AnimationClip[] GetBodyClips(Animator animator)
        {
            if (!animator.runtimeAnimatorController) return new AnimationClip[0];

            return animator.runtimeAnimatorController.animationClips.Distinct().OrderBy(clip => clip.name).ToArray();
        }

        // The trails draw a line each time the preview moves the hands.
        private void DisableTrails()
        {
            foreach (TrailRenderer trail in Character.GetComponentsInChildren<TrailRenderer>(true))
            {
                trail.enabled = false;
            }
        }

        // Outside of Play Mode the frame count is stopped, and the skinned meshes only follow the bones once per frame.
        private void EnableSkinningPerRender()
        {
            foreach (SkinnedMeshRenderer skinnedMesh in Character.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skinnedMesh.forceMatrixRecalculationPerRender = true;
            }
        }

        private static void SetHideFlags(Transform parent)
        {
            parent.gameObject.hideFlags = HideFlags.HideAndDontSave;

            foreach (Transform child in parent)
            {
                SetHideFlags(child);
            }
        }
        #endregion
    }
}

#endif
