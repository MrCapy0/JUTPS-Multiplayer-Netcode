using UnityEngine;

namespace JUTPS.FPSAnimation
{
    public class JUFingerPoser
    {
        private const int BonesPerHand = 15;

        private readonly JUHandPoseCache PoseCache;
        private readonly Transform[] Bones;
        private readonly Quaternion[] Rotations = new Quaternion[BonesPerHand];
        private readonly JUAnimatedRotation[] AnimatedRotations = new JUAnimatedRotation[BonesPerHand];
        private float Weight;

        public bool IsRightHand { get; private set; }

        public JUFingerPoser(Animator animator, JUHandPoseCache poseCache, bool isRightHand)
        {
            PoseCache = poseCache;
            IsRightHand = isRightHand;
            Bones = GetFingerBones(animator, isRightHand);

            for (int i = 0; i < BonesPerHand; i++)
            {
                AnimatedRotations[i] = new JUAnimatedRotation();
            }
        }

        public static Transform[] GetFingerBones(Animator animator, bool isRightHand)
        {
            HumanBodyBones firstBone = isRightHand ? HumanBodyBones.RightThumbProximal : HumanBodyBones.LeftThumbProximal;
            Transform[] bones = new Transform[BonesPerHand];

            for (int i = 0; i < BonesPerHand; i++)
            {
                bones[i] = animator.GetBoneTransform(firstBone + i);
            }

            return bones;
        }

        public static Quaternion[] GetFingerRotations(Animator animator, bool isRightHand)
        {
            Transform[] bones = GetFingerBones(animator, isRightHand);
            Quaternion[] rotations = new Quaternion[BonesPerHand];

            for (int i = 0; i < BonesPerHand; i++)
            {
                rotations[i] = bones[i] ? bones[i].localRotation : Quaternion.identity;
            }

            return rotations;
        }

        public void Apply(JUHandPose pose, JUHandPose nextPose, float blend, float blendTime, float deltaTime)
        {
            Weight = Mathf.MoveTowards(Weight, pose || nextPose ? 1 : 0, deltaTime / blendTime);
            if (Weight <= 0) return;

            if (pose || nextPose)
            {
                Quaternion[] from = PoseCache.GetRotations(pose ? pose : nextPose, IsRightHand);
                Quaternion[] to = PoseCache.GetRotations(nextPose ? nextPose : pose, IsRightHand);

                // 95% of the movement is done at the end of the blend time.
                float follow = Weight <= deltaTime / blendTime ? 1 : 1 - Mathf.Exp(-3 * deltaTime / blendTime);

                for (int i = 0; i < BonesPerHand; i++)
                {
                    Rotations[i] = Quaternion.Slerp(Rotations[i], Quaternion.Slerp(from[i], to[i], blend), follow);
                }
            }

            float smoothWeight = Mathf.SmoothStep(0, 1, Weight);

            for (int i = 0; i < BonesPerHand; i++)
            {
                if (!Bones[i]) continue;

                AnimatedRotations[i].Refresh(Bones[i]);
                Bones[i].localRotation = Rotations[i];
                AnimatedRotations[i].Blend(Bones[i], smoothWeight);
            }
        }
    }
}
