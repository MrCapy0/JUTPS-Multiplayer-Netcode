using UnityEngine;

namespace JUTPS.VehicleSystem
{
    public class JUVehicleInertia
    {
        // Crashes can go over 300 m/s².
        private const float MAX_ACCELERATION = 40;

        private Vector3 LastVelocity;
        private Vector3 SpringVelocity;
        private bool HasLastVelocity;

        // What a body over the vehicle feels, in m/s² and in the vehicle local space. Zero when stopped on flat ground.
        public Vector3 RawForce { get; private set; }

        // The raw force after the spring.
        public Vector3 Force { get; private set; }

        // Must be called on FixedUpdate.
        public void Simulate(JUVehicle vehicle, Vector3 bodyPosition, float springFrequency, float springDamping)
        {
            Vector3 velocity = vehicle.RigidBody.GetPointVelocity(bodyPosition);
            Vector3 acceleration = HasLastVelocity ? (velocity - LastVelocity) / Time.fixedDeltaTime : Vector3.zero;

            LastVelocity = velocity;
            HasLastVelocity = true;

            Vector3 worldForce = Physics.gravity - Vector3.ClampMagnitude(acceleration, MAX_ACCELERATION);
            RawForce = vehicle.transform.InverseTransformDirection(worldForce) + Vector3.up * Physics.gravity.magnitude;

            SimulateSpring(springFrequency, springDamping);
        }

        public void Reset()
        {
            LastVelocity = Vector3.zero;
            SpringVelocity = Vector3.zero;
            HasLastVelocity = false;

            RawForce = Vector3.zero;
            Force = Vector3.zero;
        }

        // Implicit integration, stays stable with high frequencies and low physics rates.
        private void SimulateSpring(float springFrequency, float springDamping)
        {
            float springStep = 2 * Mathf.PI * springFrequency * Time.fixedDeltaTime;
            float springResistance = 1 + 2 * springDamping * springStep + springStep * springStep;

            SpringVelocity = (SpringVelocity + (RawForce - Force) * (springStep * springStep / Time.fixedDeltaTime)) / springResistance;
            Force += SpringVelocity * Time.fixedDeltaTime;
        }
    }
}
