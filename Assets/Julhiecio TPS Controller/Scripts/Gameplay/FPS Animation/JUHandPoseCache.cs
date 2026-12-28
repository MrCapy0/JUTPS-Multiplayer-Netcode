using System.Collections.Generic;
using UnityEngine;

namespace JUTPS.FPSAnimation
{
    public class JUHandPoseCache
    {
        private readonly Animator Animator;
        private readonly JUHumanoidMuscles Muscles;
        private readonly Dictionary<JUHandPose, FingerRotations> Poses = new Dictionary<JUHandPose, FingerRotations>();
        private readonly float[] PoseMuscles = new float[JUHandPose.MuscleCount];

        private class FingerRotations
        {
            public readonly float[] Muscles = new float[JUHandPose.MuscleCount];
            public Quaternion[] RightHand;
            public Quaternion[] LeftHand;
        }

        public JUHandPoseCache(Animator animator)
        {
            Animator = animator;
            Muscles = new JUHumanoidMuscles(animator);
        }

        public Quaternion[] GetRotations(JUHandPose pose, bool isRightHand)
        {
            pose.GetMuscles(PoseMuscles);

            if (!Poses.TryGetValue(pose, out FingerRotations rotations) || !IsSamePose(rotations.Muscles))
            {
                rotations = ReadRotations();
                Poses[pose] = rotations;
            }

            return isRightHand ? rotations.RightHand : rotations.LeftHand;
        }

        // Stores the current fingers of the character in the pose.
        public void ReadPose(JUHandPose pose, bool isRightHand)
        {
            Muscles.GetHandMuscles(isRightHand, PoseMuscles);
            pose.SetMuscles(PoseMuscles);
        }

        public void Dispose()
        {
            Muscles.Dispose();
        }

        // Finds the finger rotations of this rig without changing the current character pose.
        private FingerRotations ReadRotations()
        {
            FingerRotations rotations = new FingerRotations();
            PoseMuscles.CopyTo(rotations.Muscles, 0);

            Muscles.StoreBones();
            Muscles.SetHandMuscles(PoseMuscles);
            rotations.RightHand = JUFingerPoser.GetFingerRotations(Animator, true);
            rotations.LeftHand = JUFingerPoser.GetFingerRotations(Animator, false);
            Muscles.RestoreBones();

            return rotations;
        }

        private bool IsSamePose(float[] muscles)
        {
            for (int i = 0; i < muscles.Length; i++)
            {
                if (muscles[i] != PoseMuscles[i]) return false;
            }

            return true;
        }
    }
}
