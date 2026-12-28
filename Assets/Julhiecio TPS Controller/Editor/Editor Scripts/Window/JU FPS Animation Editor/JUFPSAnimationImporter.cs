#if UNITY_EDITOR

using JUTPS.FPSAnimation;
using UnityEngine;

namespace JUTPSEditor
{
    public static class JUFPSAnimationImporter
    {
        // Makes the keyframes from the hands of a normal humanoid animation. The hands keep the distance from the shoulders,
        // because the chest does not rotate with the attacks in first person.
        public static void Import(JUFPSAnimationPreview preview, JUFPSAnimation animation, AnimationClip clip, float startTime, float endTime, int keyframeCount, Vector3 offset)
        {
            Vector3 rightShoulder = GetShoulderInView(preview, preview.BodyClip, preview.BodyClipTime, true);
            Vector3 leftShoulder = GetShoulderInView(preview, preview.BodyClip, preview.BodyClipTime, false);

            animation.Keyframes.Clear();

            for (int i = 0; i < keyframeCount; i++)
            {
                float progress = i / (animation.Loop ? (float)keyframeCount : keyframeCount - 1f);
                float clipTime = Mathf.Lerp(startTime, endTime, progress);

                animation.Keyframes.Add(new JUFPSKeyframe
                {
                    Time = progress,
                    RightHand = GetHand(preview, clip, clipTime, true, rightShoulder + offset),
                    LeftHand = GetHand(preview, clip, clipTime, false, leftShoulder + offset)
                });
            }

            animation.UseItemWieldPosition = false;
            animation.SupportHand = JUSupportHandMode.Free;
            animation.Duration = Mathf.Max(0.05f, (endTime - startTime) * clip.length);
        }

        private static JUHandKeyframe GetHand(JUFPSAnimationPreview preview, AnimationClip clip, float clipTime, bool isRightHand, Vector3 shoulder)
        {
            Vector3 clipShoulder = GetShoulderInView(preview, clip, clipTime, isRightHand);

            JUHandKeyframe hand = preview.GetHandKeyframe(isRightHand);
            hand.Position += shoulder - clipShoulder;
            return hand;
        }

        private static Vector3 GetShoulderInView(JUFPSAnimationPreview preview, AnimationClip clip, float clipTime, bool isRightHand)
        {
            preview.SampleBody(clip, clipTime);
            return Quaternion.Inverse(preview.ViewRotation) * (preview.GetShoulderPosition(isRightHand) - preview.ViewPosition);
        }
    }
}

#endif
