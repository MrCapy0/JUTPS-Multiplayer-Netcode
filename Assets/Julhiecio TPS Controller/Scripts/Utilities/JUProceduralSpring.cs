using UnityEngine;

namespace JUTPS.Utilities
{
    public class JUProceduralSpring
    {
        private const float MaxStackedKicks = 2;

        private Vector3 Kick;
        private Vector3 Velocity;

        public Vector3 Value { get; private set; }

        public void AddKick(Vector3 kickToAdd)
        {
            float maxMagnitude = Mathf.Max(Kick.magnitude, kickToAdd.magnitude * MaxStackedKicks);
            Kick = Vector3.ClampMagnitude(Kick + kickToAdd, maxMagnitude);
        }

        // The kick fades at the return speed while the value chases it like a damped spring.
        // Uses the exact solution of the spring, the movement is the same at any frame rate.
        public void Simulate(float kickSpeed, float returnSpeed, float bounce, float deltaTime)
        {
            float dampingRatio = Mathf.Clamp(1 - bounce, 0.1f, 0.99f);
            float damping = dampingRatio * kickSpeed;
            float frequency = kickSpeed * Mathf.Sqrt(1 - dampingRatio * dampingRatio);
            float stiffness = kickSpeed * kickSpeed;

            float followAmount = stiffness / (stiffness - 2 * damping * returnSpeed + returnSpeed * returnSpeed);

            Vector3 distance = Value - Kick * followAmount;
            Vector3 relativeVelocity = Velocity + Kick * followAmount * returnSpeed;

            float fade = Mathf.Exp(-damping * deltaTime);
            float cosine = Mathf.Cos(frequency * deltaTime) * fade;
            float sine = Mathf.Sin(frequency * deltaTime) * fade / frequency;

            Kick *= Mathf.Exp(-returnSpeed * deltaTime);

            Value = Kick * followAmount + distance * cosine + (relativeVelocity + distance * damping) * sine;
            Velocity = -Kick * followAmount * returnSpeed + relativeVelocity * cosine - (relativeVelocity * damping + distance * stiffness) * sine;
        }

        public void Reset()
        {
            Kick = Vector3.zero;
            Velocity = Vector3.zero;
            Value = Vector3.zero;
        }
    }
}
