using JUTPS.ItemSystem;
using UnityEngine;

namespace JUTPS.FPSAnimation
{
    [AddComponentMenu("JU TPS/Third Person System/Additionals/Character Hand Pose")]
    [RequireComponent(typeof(JUCharacterController))]
    // Needs to run after the animator and the hands IK.
    [DefaultExecutionOrder(110)]
    public class JUCharacterHandPose : MonoBehaviour
    {
        [Range(0.02f, 1)] public float BlendTime = 0.12f;

        private JUCharacterController Character;
        private JUFingerPoser RightFingers;
        private JUFingerPoser LeftFingers;
        private JUHandPoseCache PoseCache;

        private readonly HandPoseRequest RightAnimationPose = new HandPoseRequest();
        private readonly HandPoseRequest LeftAnimationPose = new HandPoseRequest();

        private class HandPoseRequest
        {
            public JUHandPose Pose;
            public JUHandPose NextPose;
            public float Blend;
            public int Frame = -1;
        }

        private void Start()
        {
            Character = GetComponent<JUCharacterController>();
            PoseCache = new JUHandPoseCache(Character.anim);
            RightFingers = new JUFingerPoser(Character.anim, PoseCache, true);
            LeftFingers = new JUFingerPoser(Character.anim, PoseCache, false);
        }

        private void LateUpdate()
        {
            if (Character.IsDead || Character.IsRagdolled || JUPauseGame.IsPaused) return;

            RefreshHand(RightFingers, RightAnimationPose, Character.HoldableItemInUseRightHand, Character.HoldableItemInUseLeftHand, Character.RightHandWeightIK);
            RefreshHand(LeftFingers, LeftAnimationPose, Character.HoldableItemInUseLeftHand, Character.HoldableItemInUseRightHand, Character.LeftHandWeightIK);
        }

        private void OnDestroy()
        {
            PoseCache?.Dispose();
        }

        // The pose is valid for this frame only.
        public void SetAnimationPose(bool isRightHand, JUHandPose pose, JUHandPose nextPose, float blend)
        {
            HandPoseRequest request = isRightHand ? RightAnimationPose : LeftAnimationPose;

            request.Pose = pose;
            request.NextPose = nextPose;
            request.Blend = blend;
            request.Frame = Time.frameCount;
        }

        private void RefreshHand(JUFingerPoser fingers, HandPoseRequest animationPose, JUHoldableItem item, JUHoldableItem oppositeItem, float handWeightIK)
        {
            JUHandPose itemPose = GetItemPose(fingers.IsRightHand, item, oppositeItem, handWeightIK);
            bool hasAnimationPose = animationPose.Frame == Time.frameCount;

            JUHandPose pose = hasAnimationPose && animationPose.Pose ? animationPose.Pose : itemPose;
            JUHandPose nextPose = hasAnimationPose && animationPose.NextPose ? animationPose.NextPose : itemPose;

            fingers.Apply(pose, nextPose, hasAnimationPose ? animationPose.Blend : 0, BlendTime, Time.deltaTime);
        }

        private JUHandPose GetItemPose(bool isRightHand, JUHoldableItem item, JUHoldableItem oppositeItem, float handWeightIK)
        {
            if (item) return isRightHand ? item.RightHandPose : item.LeftHandPose;

            bool isHoldingOppositeItem = oppositeItem && oppositeItem.OppositeHandPosition && handWeightIK > 0.5f;
            if (!isHoldingOppositeItem) return null;

            return isRightHand ? oppositeItem.RightHandPose : oppositeItem.LeftHandPose;
        }
    }
}
