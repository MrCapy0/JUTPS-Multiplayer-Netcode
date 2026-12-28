using JUTPS.ExtendedInverseKinematics;
using UnityEngine;

namespace JUTPS.FPSAnimation
{
    public class JUArmIK
    {
        // How much of the hand roll goes to the forearm, so the wrist does not twist alone.
        private const float ForearmTwist = 0.6f;
        // Keeps the elbow a bit bent when the shoulder moves to reach the target.
        private const float ReachStretch = 0.97f;

        private readonly Transform UpperArm;
        private readonly Transform LowerArm;
        private readonly Transform Hand;

        private readonly Quaternion UpperArmAxis;
        private readonly Quaternion LowerArmAxis;
        private readonly Quaternion HandOnLowerArm;
        private readonly Quaternion HandToGoal;
        private readonly Vector3 ForearmOnHand;
        private readonly Vector3 ShoulderLocalPosition;
        private readonly float OutwardSign;

        private readonly JUAnimatedRotation UpperArmPose = new JUAnimatedRotation();
        private readonly JUAnimatedRotation LowerArmPose = new JUAnimatedRotation();
        private readonly JUAnimatedRotation HandPose = new JUAnimatedRotation();

        public Transform HandBone => Hand;
        public Vector3 HandPosition => Hand.position;
        public Quaternion HandRotation => Hand.rotation * HandToGoal;
        public Vector3 ShoulderPosition => UpperArm.position;

        // Shoulder position from the spine, with the body looking forward.
        public Vector3 NeutralShoulder { get; private set; }

        // The character needs to be in the neutral humanoid pose.
        public JUArmIK(Animator animator, bool isRightHand, Quaternion handToGoal)
        {
            Transform spine = animator.GetLastSpineBone();
            Transform rightShoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform leftShoulder = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            UpperArm = animator.GetBoneTransform(isRightHand ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
            LowerArm = animator.GetBoneTransform(isRightHand ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            Hand = animator.GetBoneTransform(isRightHand ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);

            Vector3 upperArmDirection = LowerArm.position - UpperArm.position;
            Vector3 lowerArmDirection = Hand.position - LowerArm.position;
            Vector3 elbowAxis = Vector3.Cross(upperArmDirection, lowerArmDirection);

            UpperArmAxis = Quaternion.Inverse(Quaternion.LookRotation(upperArmDirection, elbowAxis)) * UpperArm.rotation;
            LowerArmAxis = Quaternion.Inverse(Quaternion.LookRotation(lowerArmDirection, elbowAxis)) * LowerArm.rotation;
            HandOnLowerArm = Quaternion.Inverse(LowerArm.rotation) * Hand.rotation;

            HandToGoal = handToGoal;
            ForearmOnHand = Quaternion.Inverse(HandRotation) * lowerArmDirection.normalized;
            OutwardSign = isRightHand ? 1 : -1;

            float shoulderDistance = Vector3.Distance(rightShoulder.position, leftShoulder.position) * 0.5f;
            float shoulderHeight = Vector3.Distance(spine.position, (rightShoulder.position + leftShoulder.position) * 0.5f);

            ShoulderLocalPosition = UpperArm.localPosition;
            NeutralShoulder = new Vector3(shoulderDistance * OutwardSign, shoulderHeight, 0);
        }

        public void ResetShoulder()
        {
            // The ragdoll detaches the bones, so a scene change can destroy them before the character.
            if (!UpperArm) return;

            UpperArm.localPosition = ShoulderLocalPosition;
        }

        public void MoveShoulder(Vector3 position, float weight)
        {
            ResetShoulder();
            UpperArm.position = Vector3.Lerp(UpperArm.position, position, weight);
        }

        // Moves the shoulder forward when the arm is too short for the target.
        public void ReachWithShoulder(Vector3 position, float weight)
        {
            float armLength = Vector3.Distance(UpperArm.position, LowerArm.position) + Vector3.Distance(LowerArm.position, Hand.position);
            Vector3 shoulderToHand = position - UpperArm.position;
            float missingDistance = shoulderToHand.magnitude - armLength * ReachStretch;

            if (missingDistance > 0) UpperArm.position += shoulderToHand.normalized * (missingDistance * weight);
        }

        public void Solve(Vector3 position, Quaternion rotation, float elbowAngle, Vector3 downDirection, float weight, float wristRelief)
        {
            if (weight <= 0) return;

            UpperArmPose.Refresh(UpperArm);
            LowerArmPose.Refresh(LowerArm);
            HandPose.Refresh(Hand);

            float upperLength = Vector3.Distance(UpperArm.position, LowerArm.position);
            float lowerLength = Vector3.Distance(LowerArm.position, Hand.position);

            Vector3 shoulderToHand = position - UpperArm.position;
            Vector3 handDirection = shoulderToHand.normalized;
            float distance = Mathf.Clamp(shoulderToHand.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.01f, (upperLength + lowerLength) * 0.999f);

            Vector3 elbowDirection = Quaternion.AngleAxis(elbowAngle * OutwardSign, handDirection) * Vector3.ProjectOnPlane(downDirection, handDirection).normalized;

            // Moves the elbow to the side that keeps the forearm aligned with the hand.
            Vector3 forearmDirection = rotation * ForearmOnHand;
            elbowDirection = (elbowDirection - Vector3.ProjectOnPlane(forearmDirection, handDirection) * wristRelief).normalized;

            float elbowForward = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2 * distance);
            float elbowHeight = Mathf.Sqrt(Mathf.Max(0, upperLength * upperLength - elbowForward * elbowForward));

            Vector3 upperArmDirection = handDirection * elbowForward + elbowDirection * elbowHeight;
            Vector3 lowerArmDirection = handDirection * distance - upperArmDirection;
            Vector3 elbowAxis = Vector3.Cross(elbowDirection, handDirection);

            UpperArm.rotation = Quaternion.LookRotation(upperArmDirection, elbowAxis) * UpperArmAxis;
            LowerArm.rotation = Quaternion.LookRotation(lowerArmDirection, elbowAxis) * LowerArmAxis;

            Quaternion handRotation = rotation * Quaternion.Inverse(HandToGoal);
            TwistForearm(handRotation, lowerArmDirection.normalized);
            Hand.rotation = handRotation;

            UpperArmPose.Blend(UpperArm, weight);
            LowerArmPose.Blend(LowerArm, weight);
            HandPose.Blend(Hand, weight);
        }

        public float GetElbowAngle(Vector3 downDirection)
        {
            Vector3 handDirection = Hand.position - UpperArm.position;
            Vector3 elbowDirection = Vector3.ProjectOnPlane(LowerArm.position - UpperArm.position, handDirection);

            return OutwardSign * Vector3.SignedAngle(Vector3.ProjectOnPlane(downDirection, handDirection), elbowDirection, handDirection);
        }

        private void TwistForearm(Quaternion handRotation, Vector3 forearmDirection)
        {
            Quaternion handBend = handRotation * Quaternion.Inverse(LowerArm.rotation * HandOnLowerArm);
            float twist = 2 * Mathf.Rad2Deg * Mathf.Atan2(Vector3.Dot(new Vector3(handBend.x, handBend.y, handBend.z), forearmDirection), handBend.w);

            twist = Mathf.DeltaAngle(0, twist);

            // The twist changes side at 180 degrees, it fades before that to not flip the forearm.
            float forearmTwist = Mathf.Min(Mathf.Abs(twist) * ForearmTwist, (180 - Mathf.Abs(twist)) * 2);
            LowerArm.rotation = Quaternion.AngleAxis(forearmTwist * Mathf.Sign(twist), forearmDirection) * LowerArm.rotation;
        }
    }
}
