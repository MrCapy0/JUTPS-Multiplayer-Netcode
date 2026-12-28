#if UNITY_EDITOR

using JUTPS.FPSAnimation;

namespace JUTPSEditor
{
    public static class JUFPSKeyframeUtility
    {
        public static JUHandKeyframe GetMirroredHand(JUHandKeyframe hand)
        {
            hand.Position.x = -hand.Position.x;
            hand.ShoulderOffset.x = -hand.ShoulderOffset.x;
            hand.Rotation.y = -hand.Rotation.y;
            hand.Rotation.z = -hand.Rotation.z;

            return hand;
        }

        // The hands change sides, but a single item stays in its hand and only the movement is mirrored.
        public static void Mirror(JUFPSKeyframe keyframe, bool hasRightItem, bool hasLeftItem)
        {
            JUHandKeyframe mirroredRightHand = GetMirroredHand(keyframe.RightHand);
            JUHandKeyframe mirroredLeftHand = GetMirroredHand(keyframe.LeftHand);

            if (hasRightItem == hasLeftItem)
            {
                keyframe.RightHand = mirroredLeftHand;
                keyframe.LeftHand = mirroredRightHand;
            }
            else if (hasRightItem)
            {
                keyframe.RightHand = mirroredRightHand;
            }
            else
            {
                keyframe.LeftHand = mirroredLeftHand;
            }
        }
    }
}

#endif
