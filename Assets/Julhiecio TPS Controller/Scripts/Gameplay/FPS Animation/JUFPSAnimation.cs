using System.Collections.Generic;
using UnityEngine;

namespace JUTPS.FPSAnimation
{
    public enum JUSupportHandMode { OnItem, FollowItemHand, Free }

    [System.Serializable]
    public struct JUHandKeyframe
    {
        public Vector3 Position;
        public Vector3 Rotation;
        // 0 points the elbow down, 90 points it to the outside of the body.
        [Range(-45, 135)] public float ElbowAngle;
        // Moves the shoulder with the hand, like the body turning in a punch.
        public Vector3 ShoulderOffset;
        public JUHandPose HandPose;

        public JUHandKeyframe(Vector3 position, Vector3 rotation, float elbowAngle = 25, JUHandPose handPose = null, Vector3 shoulderOffset = default)
        {
            Position = position;
            Rotation = rotation;
            ElbowAngle = elbowAngle;
            ShoulderOffset = shoulderOffset;
            HandPose = handPose;
        }
    }

    [System.Serializable]
    public class JUFPSKeyframe
    {
        [Range(0, 1)] public float Time;
        // The hands slow down until they stop on this keyframe.
        public bool StopOnKeyframe;
        public JUHandKeyframe RightHand;
        public JUHandKeyframe LeftHand;

        public JUFPSKeyframe Clone()
        {
            return (JUFPSKeyframe)MemberwiseClone();
        }
    }

    [System.Serializable]
    public struct JUFPSMotion
    {
        public Vector3 BreathingPosition;
        public Vector3 BreathingRotation;
        public Vector3 StepPosition;
        public Vector3 StepRotation;

        public static JUFPSMotion Lerp(JUFPSMotion from, JUFPSMotion to, float amount)
        {
            return new JUFPSMotion
            {
                BreathingPosition = Vector3.Lerp(from.BreathingPosition, to.BreathingPosition, amount),
                BreathingRotation = Vector3.Lerp(from.BreathingRotation, to.BreathingRotation, amount),
                StepPosition = Vector3.Lerp(from.StepPosition, to.StepPosition, amount),
                StepRotation = Vector3.Lerp(from.StepRotation, to.StepRotation, amount)
            };
        }
    }

    public struct JUHandSample
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public float ElbowAngle;
        public Vector3 ShoulderOffset;
        public JUHandPose HandPose;
        public JUHandPose NextHandPose;
        public float HandPoseBlend;
    }

    [CreateAssetMenu(fileName = "FPS Animation", menuName = "JU TPS/FPS Animation/Animation")]
    public class JUFPSAnimation : ScriptableObject
    {
        // Keyframes closer than this are at the same time.
        public const float MinKeyframeInterval = 0.005f;

        [Header("Playback")]
        [Min(0.05f)] public float Duration = 1;
        [Range(0.1f, 2)] public float Speed = 1;
        public bool Loop = true;
        // One loop takes two steps of the character.
        public bool SyncWithSteps;
        [Min(0.02f)] public float BlendTime = 0.25f;

        [Header("Hands")]
        // The hand with the item moves around the item wield position instead of using the keyframe as the final position.
        public bool UseItemWieldPosition = true;
        // On Item uses the Opposite Hand Position of the item. Follow Item Hand uses the keyframe relative to the hand with the item.
        public JUSupportHandMode SupportHand = JUSupportHandMode.OnItem;
        public List<JUFPSKeyframe> Keyframes = new List<JUFPSKeyframe>();

        [Header("Offset")]
        // Moves and rotates both hands together, without changing the keyframes.
        public Vector3 PositionOffset;
        public Vector3 RotationOffset;

        [Header("Procedural Motion")]
        public JUFPSMotion Motion;

        [Header("Melee Attack")]
        [Range(0, 1)] public float DamageStart = 0.35f;
        [Range(0, 1)] public float DamageEnd = 0.6f;
        // The next attack of the combo can start after this point.
        [Range(0, 1)] public float NextAttackTime = 0.65f;
        public bool UseRightHandDamage = true;
        public bool UseLeftHandDamage = true;

        private readonly List<JUFPSKeyframe> UsedKeyframes = new List<JUFPSKeyframe>();

        public float PlayDuration => Duration / Speed;

        public void SortKeyframes()
        {
            Keyframes.Sort((first, second) => first.Time.CompareTo(second.Time));
        }

        public bool IsKeyframeUsed(JUFPSKeyframe keyframe)
        {
            RefreshUsedKeyframes();
            return UsedKeyframes.Contains(keyframe);
        }

        // Two keyframes at the same time would make the hands jump. The end of a loop is the same time as its start.
        private void RefreshUsedKeyframes()
        {
            UsedKeyframes.Clear();

            foreach (JUFPSKeyframe keyframe in Keyframes)
            {
                if (UsedKeyframes.Count > 0)
                {
                    if (keyframe.Time - UsedKeyframes[UsedKeyframes.Count - 1].Time < MinKeyframeInterval) continue;
                    if (Loop && UsedKeyframes[0].Time + 1 - keyframe.Time < MinKeyframeInterval) continue;
                }

                UsedKeyframes.Add(keyframe);
            }
        }

        #region SAMPLING
        public JUHandSample Sample(bool isRightHand, float time)
        {
            if (Keyframes.Count == 0) return new JUHandSample { Rotation = Quaternion.identity };

            RefreshUsedKeyframes();
            time = Loop ? Mathf.Repeat(time, 1) : Mathf.Clamp01(time);

            int nextIndex = UsedKeyframes.FindIndex(keyframe => keyframe.Time > time);
            int currentIndex = nextIndex == -1 ? UsedKeyframes.Count - 1 : nextIndex - 1;

            if (!Loop)
            {
                if (currentIndex < 0) return GetKeyframeSample(isRightHand, 0);
                if (nextIndex == -1) return GetKeyframeSample(isRightHand, currentIndex);
            }

            if (UsedKeyframes.Count == 1) return GetKeyframeSample(isRightHand, 0);

            // Before the first keyframe of a loop, the hands are still coming from the last one.
            if (nextIndex == -1) nextIndex = currentIndex + 1;

            float currentTime = GetKeyframeTime(currentIndex);
            float nextTime = GetKeyframeTime(nextIndex);
            if (time < currentTime) time += 1;

            return Interpolate(isRightHand, currentIndex, nextIndex, nextTime - currentTime, Mathf.InverseLerp(currentTime, nextTime, time));
        }

        private JUHandSample Interpolate(bool isRightHand, int currentIndex, int nextIndex, float interval, float progress)
        {
            JUHandKeyframe current = GetHand(isRightHand, currentIndex);
            JUHandKeyframe next = GetHand(isRightHand, nextIndex);

            Quaternion currentRotation = Quaternion.Euler(current.Rotation);
            Quaternion nextRotation = AlignRotation(currentRotation, Quaternion.Euler(next.Rotation));

            GetTangents(isRightHand, currentIndex, out Vector3 currentPositionTangent, out Vector4 currentRotationTangent, out Vector3 currentShoulderTangent);
            GetTangents(isRightHand, nextIndex, out Vector3 nextPositionTangent, out Vector4 nextRotationTangent, out Vector3 nextShoulderTangent);

            // The tangents of the next keyframe follow the sign of its own rotation.
            if (Quaternion.Dot(nextRotation, Quaternion.Euler(next.Rotation)) < 0) nextRotationTangent = -nextRotationTangent;

            Vector4 rotation = Hermite(ToVector(currentRotation), currentRotationTangent * interval, ToVector(nextRotation), nextRotationTangent * interval, progress);
            float smoothProgress = Mathf.SmoothStep(0, 1, progress);

            return new JUHandSample
            {
                Position = Hermite(current.Position, currentPositionTangent * interval, next.Position, nextPositionTangent * interval, progress),
                Rotation = ToRotation(rotation),
                ElbowAngle = Mathf.Lerp(current.ElbowAngle, next.ElbowAngle, smoothProgress),
                ShoulderOffset = Hermite(current.ShoulderOffset, currentShoulderTangent * interval, next.ShoulderOffset, nextShoulderTangent * interval, progress),
                HandPose = GetHandPose(isRightHand, currentIndex),
                NextHandPose = GetHandPose(isRightHand, nextIndex),
                HandPoseBlend = smoothProgress
            };
        }

        private void GetTangents(bool isRightHand, int index, out Vector3 positionTangent, out Vector4 rotationTangent, out Vector3 shoulderTangent)
        {
            positionTangent = Vector3.zero;
            rotationTangent = Vector4.zero;
            shoulderTangent = Vector3.zero;

            bool isEdge = index <= 0 || index >= UsedKeyframes.Count - 1;
            if (UsedKeyframes[WrapIndex(index)].StopOnKeyframe || (isEdge && !Loop)) return;

            JUHandKeyframe previous = GetHand(isRightHand, index - 1);
            JUHandKeyframe next = GetHand(isRightHand, index + 1);
            float interval = GetKeyframeTime(index + 1) - GetKeyframeTime(index - 1);
            if (interval < 0.0001f) return;

            Quaternion rotation = Quaternion.Euler(GetHand(isRightHand, index).Rotation);
            Quaternion previousRotation = AlignRotation(rotation, Quaternion.Euler(previous.Rotation));
            Quaternion nextRotation = AlignRotation(rotation, Quaternion.Euler(next.Rotation));

            positionTangent = (next.Position - previous.Position) / interval;
            rotationTangent = (ToVector(nextRotation) - ToVector(previousRotation)) / interval;
            shoulderTangent = (next.ShoulderOffset - previous.ShoulderOffset) / interval;
        }

        private JUHandSample GetKeyframeSample(bool isRightHand, int index)
        {
            JUHandKeyframe hand = GetHand(isRightHand, index);
            JUHandPose handPose = GetHandPose(isRightHand, index);

            return new JUHandSample
            {
                Position = hand.Position,
                Rotation = Quaternion.Euler(hand.Rotation),
                ElbowAngle = hand.ElbowAngle,
                ShoulderOffset = hand.ShoulderOffset,
                HandPose = handPose,
                NextHandPose = handPose
            };
        }

        private JUHandKeyframe GetHand(bool isRightHand, int index)
        {
            JUFPSKeyframe keyframe = UsedKeyframes[WrapIndex(index)];
            return isRightHand ? keyframe.RightHand : keyframe.LeftHand;
        }

        // A keyframe without a hand pose keeps the last pose before it.
        private JUHandPose GetHandPose(bool isRightHand, int index)
        {
            int firstIndex = Loop ? index - UsedKeyframes.Count + 1 : 0;

            for (int i = index; i >= firstIndex; i--)
            {
                JUHandPose handPose = GetHand(isRightHand, i).HandPose;
                if (handPose) return handPose;
            }

            return null;
        }

        private float GetKeyframeTime(int index)
        {
            return UsedKeyframes[WrapIndex(index)].Time + Mathf.Floor((float)index / UsedKeyframes.Count);
        }

        private int WrapIndex(int index)
        {
            return (index % UsedKeyframes.Count + UsedKeyframes.Count) % UsedKeyframes.Count;
        }
        #endregion

        #region MATH
        private static Vector4 Hermite(Vector4 from, Vector4 fromTangent, Vector4 to, Vector4 toTangent, float progress)
        {
            float square = progress * progress;
            float cube = square * progress;

            return from * (2 * cube - 3 * square + 1)
                + fromTangent * (cube - 2 * square + progress)
                + to * (3 * square - 2 * cube)
                + toTangent * (cube - square);
        }

        private static Quaternion AlignRotation(Quaternion reference, Quaternion rotation)
        {
            return Quaternion.Dot(reference, rotation) < 0 ? ToQuaternion(-ToVector(rotation)) : rotation;
        }

        private static Vector4 ToVector(Quaternion rotation)
        {
            return new Vector4(rotation.x, rotation.y, rotation.z, rotation.w);
        }

        private static Quaternion ToRotation(Vector4 vector)
        {
            return ToQuaternion(vector.normalized);
        }

        private static Quaternion ToQuaternion(Vector4 vector)
        {
            return new Quaternion(vector.x, vector.y, vector.z, vector.w);
        }
        #endregion
    }
}
