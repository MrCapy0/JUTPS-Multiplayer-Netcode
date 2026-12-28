using System.Collections.Generic;
using UnityEngine;

namespace JUTPS.FPSAnimation
{
    public class JUHumanoidMuscles
    {
        private const int LeftHandFirstMuscle = 55;
        private const int RightHandFirstMuscle = 75;

        private readonly HumanPoseHandler PoseHandler;
        private readonly List<Transform> Bones = new List<Transform>();
        private readonly Vector3[] StoredPositions;
        private readonly Quaternion[] StoredRotations;
        private HumanPose Pose = new HumanPose();

        public JUHumanoidMuscles(Animator animator)
        {
            PoseHandler = new HumanPoseHandler(animator.avatar, animator.transform);
            Bones.Add(animator.transform);

            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                Transform bone = animator.GetBoneTransform((HumanBodyBones)i);
                if (bone) Bones.Add(bone);
            }

            StoredPositions = new Vector3[Bones.Count];
            StoredRotations = new Quaternion[Bones.Count];
        }

        public static int GetFirstHandMuscle(bool isRightHand)
        {
            return isRightHand ? RightHandFirstMuscle : LeftHandFirstMuscle;
        }

        public void StoreBones()
        {
            for (int i = 0; i < Bones.Count; i++)
            {
                StoredPositions[i] = Bones[i].localPosition;
                StoredRotations[i] = Bones[i].localRotation;
            }
        }

        public void RestoreBones()
        {
            for (int i = 0; i < Bones.Count; i++)
            {
                Bones[i].localPosition = StoredPositions[i];
                Bones[i].localRotation = StoredRotations[i];
            }
        }

        public void SetNeutralPose()
        {
            PoseHandler.GetHumanPose(ref Pose);
            System.Array.Clear(Pose.muscles, 0, Pose.muscles.Length);
            PoseHandler.SetHumanPose(ref Pose);
        }

        public void SetHandMuscles(float[] handMuscles)
        {
            PoseHandler.GetHumanPose(ref Pose);
            System.Array.Copy(handMuscles, 0, Pose.muscles, LeftHandFirstMuscle, JUHandPose.MuscleCount);
            System.Array.Copy(handMuscles, 0, Pose.muscles, RightHandFirstMuscle, JUHandPose.MuscleCount);
            PoseHandler.SetHumanPose(ref Pose);
        }

        public void GetHandMuscles(bool isRightHand, float[] handMuscles)
        {
            PoseHandler.GetHumanPose(ref Pose);
            System.Array.Copy(Pose.muscles, GetFirstHandMuscle(isRightHand), handMuscles, 0, JUHandPose.MuscleCount);
        }

        public void Dispose()
        {
            PoseHandler.Dispose();
        }
    }
}
