using UnityEngine;

namespace JUTPS.FPSAnimation
{
    // Stores the bone rotation that came from the animator. With Animate Physics the animator does not update the bones in every frame.
    public class JUAnimatedRotation
    {
        private Quaternion AnimatorRotation = Quaternion.identity;
        private Quaternion LastRotation;
        private bool HasLastRotation;

        public void Refresh(Transform bone)
        {
            if (HasLastRotation && bone.localRotation == LastRotation) return;

            AnimatorRotation = bone.localRotation;
        }

        public void Blend(Transform bone, float weight)
        {
            if (weight < 1) bone.localRotation = Quaternion.Slerp(AnimatorRotation, bone.localRotation, weight);

            LastRotation = bone.localRotation;
            HasLastRotation = true;
        }
    }
}
