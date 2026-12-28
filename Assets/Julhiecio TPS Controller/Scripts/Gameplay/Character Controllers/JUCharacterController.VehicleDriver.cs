using System.Collections.Generic;
using JUTPS.VehicleSystem;
using UnityEngine;

namespace JUTPS
{
    public partial class JUCharacterController : IVehicleDriver
    {
        Camera IVehicleDriver.DriverCamera => ViewCamera;

        IEnumerable<Collider> IVehicleDriver.BodyColliders
        {
            get
            {
                if (!anim) yield break;

                foreach (Collider hitBox in HitBoxes)
                {
                    if (!hitBox || IsLimb(hitBox.transform)) continue;

                    yield return hitBox;
                }
            }
        }

        void IVehicleDriver.FallFromVehicle()
        {
            if (IsDead || IsRagdolled || !Ragdoller) return;

            Ragdoller.Fall();
        }

        // The arms and legs easily touch corners and the ground while driving.
        private bool IsLimb(Transform bone)
        {
            return IsChildOfBone(bone, HumanBodyBones.LeftUpperArm) || IsChildOfBone(bone, HumanBodyBones.RightUpperArm)
                || IsChildOfBone(bone, HumanBodyBones.LeftUpperLeg) || IsChildOfBone(bone, HumanBodyBones.RightUpperLeg);
        }

        private bool IsChildOfBone(Transform bone, HumanBodyBones parentBone)
        {
            Transform parentTransform = anim.GetBoneTransform(parentBone);
            return parentTransform && bone.IsChildOf(parentTransform);
        }
    }
}
