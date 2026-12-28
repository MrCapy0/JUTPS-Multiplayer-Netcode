using UnityEngine;

namespace JUTPS.FPSAnimation
{
    // Keeps the position and the speed of the hand when the animation changes, then the difference fades like a damped spring.
    public class JUHandTransition
    {
        // Time multiplier to remove 95% of the difference at the end of the blend time.
        private const float SettleSpeed = 4.74f;

        private Vector3 PositionOffset;
        private Vector3 PositionOffsetVelocity;
        private Vector3 RotationOffset;
        private Vector3 RotationOffsetVelocity;
        private float ElbowOffset;
        private float ElbowOffsetVelocity;
        private Vector3 ShoulderOffset;
        private Vector3 ShoulderOffsetVelocity;

        private Vector3 LastPosition;
        private Vector3 LastVelocity;
        private Quaternion LastRotation = Quaternion.identity;
        private Vector3 LastAngularVelocity;
        private float LastElbowAngle;
        private Vector3 LastShoulderOffset;
        private float BlendTime = 0.25f;

        public bool HasLastPose { get; private set; }
        public float AngleToTarget => RotationOffset.magnitude;

        public void Start(JUHandSample target, float blendTime)
        {
            BlendTime = Mathf.Max(0.02f, blendTime);
            if (!HasLastPose) return;

            PositionOffset = LastPosition - target.Position;
            PositionOffsetVelocity = LastVelocity;
            RotationOffset = ToRotationVector(LastRotation * Quaternion.Inverse(target.Rotation));
            RotationOffsetVelocity = LastAngularVelocity;
            ElbowOffset = Mathf.DeltaAngle(target.ElbowAngle, LastElbowAngle);
            ElbowOffsetVelocity = 0;
            ShoulderOffset = LastShoulderOffset - target.ShoulderOffset;
            ShoulderOffsetVelocity = Vector3.zero;
        }

        public void Apply(ref JUHandSample hand, float deltaTime)
        {
            float speed = SettleSpeed / BlendTime;
            float fade = Mathf.Exp(-speed * deltaTime);

            Fade(ref PositionOffset, ref PositionOffsetVelocity, speed, fade, deltaTime);
            Fade(ref RotationOffset, ref RotationOffsetVelocity, speed, fade, deltaTime);
            Fade(ref ShoulderOffset, ref ShoulderOffsetVelocity, speed, fade, deltaTime);

            float elbowChange = ElbowOffsetVelocity + ElbowOffset * speed;
            ElbowOffset = (ElbowOffset + elbowChange * deltaTime) * fade;
            ElbowOffsetVelocity = (ElbowOffsetVelocity - elbowChange * speed * deltaTime) * fade;

            hand.Position += PositionOffset;
            hand.Rotation = ToRotation(RotationOffset) * hand.Rotation;
            hand.ElbowAngle += ElbowOffset;
            hand.ShoulderOffset += ShoulderOffset;

            StorePose(hand, deltaTime);
        }

        public void Reset()
        {
            HasLastPose = false;
            PositionOffset = Vector3.zero;
            PositionOffsetVelocity = Vector3.zero;
            RotationOffset = Vector3.zero;
            RotationOffsetVelocity = Vector3.zero;
            ElbowOffset = 0;
            ElbowOffsetVelocity = 0;
            ShoulderOffset = Vector3.zero;
            ShoulderOffsetVelocity = Vector3.zero;
            LastVelocity = Vector3.zero;
            LastAngularVelocity = Vector3.zero;
        }

        public void StorePose(JUHandSample hand, float deltaTime)
        {
            if (HasLastPose && deltaTime > 0)
            {
                LastVelocity = (hand.Position - LastPosition) / deltaTime;
                LastAngularVelocity = ToRotationVector(hand.Rotation * Quaternion.Inverse(LastRotation)) / deltaTime;
            }

            LastPosition = hand.Position;
            LastRotation = hand.Rotation;
            LastElbowAngle = hand.ElbowAngle;
            LastShoulderOffset = hand.ShoulderOffset;
            HasLastPose = true;
        }

        private static void Fade(ref Vector3 offset, ref Vector3 velocity, float speed, float fade, float deltaTime)
        {
            Vector3 change = velocity + offset * speed;
            offset = (offset + change * deltaTime) * fade;
            velocity = (velocity - change * speed * deltaTime) * fade;
        }

        private static Vector3 ToRotationVector(Quaternion rotation)
        {
            rotation.ToAngleAxis(out float angle, out Vector3 axis);
            return float.IsInfinity(axis.x) ? Vector3.zero : axis * Mathf.DeltaAngle(0, angle);
        }

        private static Quaternion ToRotation(Vector3 rotationVector)
        {
            return Quaternion.AngleAxis(rotationVector.magnitude, rotationVector);
        }
    }
}
