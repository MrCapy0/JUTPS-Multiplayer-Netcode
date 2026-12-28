using JUTPS.ItemSystem;
using JUTPS.WeaponSystem;
using UnityEngine;

namespace JUTPS.FPSAnimation
{
    public class JUFPSArms
    {
        // Where the hands usually stay on the view, the rotation offset turns them around this point.
        private readonly Vector3 HandsCenter = new Vector3(0.1f, 0.15f, 0.4f);

        private readonly JUArmIK RightArm;
        private readonly JUArmIK LeftArm;

        // The animations use the space of the item wield positions: the spine as the center and the camera rotation.
        public Vector3 ViewPosition { get; set; }
        public Quaternion ViewRotation { get; set; } = Quaternion.identity;

        // Position of the shoulders on the view, they do not follow the body animation.
        public Vector3 ShoulderOffset { get; set; }
        public float ShoulderWeight { get; set; } = 1;

        public WeaponAimRotationCenter WieldCenter { get; set; }
        public JUHoldableItem RightItem { get; set; }
        public JUHoldableItem LeftItem { get; set; }

        public JUFPSArms(Animator animator)
        {
            JUHumanoidMuscles muscles = new JUHumanoidMuscles(animator);

            muscles.StoreBones();
            JUHumanoidHandGoal.Read(animator, out Quaternion rightHandToGoal, out Quaternion leftHandToGoal);
            muscles.SetNeutralPose();

            RightArm = new JUArmIK(animator, true, rightHandToGoal);
            LeftArm = new JUArmIK(animator, false, leftHandToGoal);

            muscles.RestoreBones();
            muscles.Dispose();
        }

        public JUArmIK GetArm(bool isRightHand)
        {
            return isRightHand ? RightArm : LeftArm;
        }

        public JUHoldableItem GetItem(bool isRightHand)
        {
            return isRightHand ? RightItem : LeftItem;
        }

        // The hand without an item, moving with the item of the other hand.
        public bool IsSupportHand(JUFPSAnimation animation, bool isRightHand)
        {
            JUHoldableItem oppositeItem = GetItem(!isRightHand);
            if (GetItem(isRightHand) || !oppositeItem) return false;
            if (animation.SupportHand == JUSupportHandMode.FollowItemHand) return true;

            return animation.SupportHand == JUSupportHandMode.OnItem && oppositeItem.OppositeHandPosition;
        }

        public JUHandSample GetHandTarget(JUFPSAnimation animation, float time, bool isRightHand, float itemOffsetWeight = 1)
        {
            JUHandSample sample = animation.Sample(isRightHand, time);

            if (IsSupportHand(animation, isRightHand))
            {
                GetSupportHandPosition(animation, isRightHand, ref sample);
                return sample;
            }

            JUHoldableItem item = GetItem(isRightHand);
            if (item && animation.UseItemWieldPosition && WieldCenter)
            {
                GetWieldPosition(isRightHand, out Vector3 wieldPosition, out Quaternion wieldRotation);
                sample.Position = wieldPosition + sample.Position * itemOffsetWeight;
                sample.Rotation = Quaternion.Slerp(Quaternion.identity, sample.Rotation, itemOffsetWeight) * wieldRotation;
            }

            AddOffset(animation, itemOffsetWeight, ref sample);
            return sample;
        }

        private void AddOffset(JUFPSAnimation animation, float weight, ref JUHandSample sample)
        {
            Quaternion rotationOffset = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(animation.RotationOffset), weight);

            sample.Position = HandsCenter + rotationOffset * (sample.Position - HandsCenter) + animation.PositionOffset * weight;
            sample.Rotation = rotationOffset * sample.Rotation;
        }

        public void RemoveOffset(JUFPSAnimation animation, ref Vector3 position, ref Quaternion rotation)
        {
            Quaternion removeRotation = Quaternion.Inverse(Quaternion.Euler(animation.RotationOffset));

            position = HandsCenter + removeRotation * (position - animation.PositionOffset - HandsCenter);
            rotation = removeRotation * rotation;
        }

        private void GetSupportHandPosition(JUFPSAnimation animation, bool isRightHand, ref JUHandSample sample)
        {
            Quaternion toView = Quaternion.Inverse(ViewRotation);

            if (animation.SupportHand == JUSupportHandMode.FollowItemHand)
            {
                JUArmIK itemArm = GetArm(!isRightHand);
                sample.Position = toView * (itemArm.HandPosition + itemArm.HandRotation * sample.Position - ViewPosition);
                sample.Rotation = toView * itemArm.HandRotation * sample.Rotation;
                return;
            }

            Transform supportHandPosition = GetItem(!isRightHand).OppositeHandPosition;
            sample.Position = toView * (supportHandPosition.position - ViewPosition);
            sample.Rotation = toView * supportHandPosition.rotation;
        }

        public void MoveHand(JUFPSAnimation animation, bool isRightHand, JUHandSample target, float weight = 1)
        {
            JUArmIK arm = GetArm(isRightHand);
            float shoulderWeight = ShoulderWeight * weight;

            arm.MoveShoulder(ViewPosition + ViewRotation * (arm.NeutralShoulder + ShoulderOffset + target.ShoulderOffset), shoulderWeight);

            // Without this the hand slides on long weapons, the grip can be farther than the arm.
            if (IsSupportHand(animation, isRightHand)) arm.ReachWithShoulder(target.Position, weight);

            arm.Solve(target.Position, target.Rotation, target.ElbowAngle, ViewRotation * Vector3.down, weight, shoulderWeight);
        }

        public void ResetShoulders()
        {
            RightArm.ResetShoulder();
            LeftArm.ResetShoulder();
        }

        public void GetWieldPosition(bool isRightHand, out Vector3 position, out Quaternion rotation)
        {
            JUHoldableItem item = GetItem(isRightHand);
            Transform wieldPosition = WieldCenter.WeaponPositionTransform[item.ItemWieldPositionID];
            Quaternion toCenter = Quaternion.Inverse(WieldCenter.transform.rotation);

            position = toCenter * (wieldPosition.position - WieldCenter.transform.position);
            rotation = toCenter * wieldPosition.rotation;

            // Dual items with the same wield position would stay in the same place.
            bool isSharedPosition = RightItem && LeftItem && RightItem.ItemWieldPositionID == LeftItem.ItemWieldPositionID;
            if (isRightHand || !isSharedPosition) return;

            position.x = ShoulderOffset.x * 2 - position.x;
            rotation = new Quaternion(rotation.x, -rotation.y, -rotation.z, rotation.w);
        }
    }
}
