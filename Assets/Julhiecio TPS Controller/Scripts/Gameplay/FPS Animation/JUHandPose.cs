using UnityEngine;

namespace JUTPS.FPSAnimation
{
    [System.Serializable]
    public struct JUFingerPose
    {
        // 0 is the open finger, 1 is the closed finger.
        [Range(0, 1)] public float Base;
        [Range(0, 1)] public float Middle;
        [Range(0, 1)] public float Tip;
        [Range(-1, 1)] public float Spread;

        public JUFingerPose(float baseCurl, float middleCurl, float tipCurl, float spread = 0)
        {
            Base = baseCurl;
            Middle = middleCurl;
            Tip = tipCurl;
            Spread = spread;
        }
    }

    [CreateAssetMenu(fileName = "Hand Pose", menuName = "JU TPS/FPS Animation/Hand Pose")]
    public class JUHandPose : ScriptableObject
    {
        public const int MuscleCount = 20;

        public JUFingerPose Thumb = new JUFingerPose(0.35f, 0.3f, 0.3f);
        public JUFingerPose Index = new JUFingerPose(0.35f, 0.35f, 0.3f);
        public JUFingerPose Middle = new JUFingerPose(0.4f, 0.4f, 0.35f);
        public JUFingerPose Ring = new JUFingerPose(0.45f, 0.45f, 0.35f);
        public JUFingerPose Little = new JUFingerPose(0.45f, 0.45f, 0.35f);

        public void GetMuscles(float[] muscles)
        {
            WriteFinger(muscles, 0, Thumb);
            WriteFinger(muscles, 4, Index);
            WriteFinger(muscles, 8, Middle);
            WriteFinger(muscles, 12, Ring);
            WriteFinger(muscles, 16, Little);
        }

        public void SetMuscles(float[] muscles)
        {
            Thumb = ReadFinger(muscles, 0);
            Index = ReadFinger(muscles, 4);
            Middle = ReadFinger(muscles, 8);
            Ring = ReadFinger(muscles, 12);
            Little = ReadFinger(muscles, 16);
        }

        private static void WriteFinger(float[] muscles, int startIndex, JUFingerPose finger)
        {
            muscles[startIndex] = 1 - finger.Base * 2;
            muscles[startIndex + 1] = finger.Spread;
            muscles[startIndex + 2] = 1 - finger.Middle * 2;
            muscles[startIndex + 3] = 1 - finger.Tip * 2;
        }

        private static JUFingerPose ReadFinger(float[] muscles, int startIndex)
        {
            return new JUFingerPose(
                baseCurl: Mathf.Clamp01((1 - muscles[startIndex]) * 0.5f),
                middleCurl: Mathf.Clamp01((1 - muscles[startIndex + 2]) * 0.5f),
                tipCurl: Mathf.Clamp01((1 - muscles[startIndex + 3]) * 0.5f),
                spread: Mathf.Clamp(muscles[startIndex + 1], -1, 1));
        }
    }
}
