using JUTPS.CameraSystems;
using UnityEngine;

namespace JUTPS.VehicleSystem
{
    // Needs to run after the camera controllers.
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    [AddComponentMenu("JU TPS/Vehicle System/JU Vehicle Camera Shake")]
    public class JUVehicleCameraShake : MonoBehaviour
    {
        [Range(0, 2)] public float ShakeIntensity = 1;

        [Header("Inertia")]
        // Bounces per second.
        [Min(0.1f)] public float SpringFrequency = 3;
        // At 1 the camera does not bounce.
        [Range(0, 1)] public float SpringDamping = 0.35f;
        // Meters for each m/s² of acceleration.
        [Min(0)] public float MovementIntensity = 0.005f;
        [Min(0)] public float MaxMovement = 0.1f;
        // Degrees for each m/s² of acceleration.
        [Min(0)] public float RotationIntensity = 0.15f;
        [Range(0, 45)] public float MaxRotationAngle = 2.5f;

        [Header("Speed Shake")]
        [Min(0)] public float SpeedShakeStart = 15;
        [Min(0)] public float SpeedShakeFull = 50;
        [Range(0, 10)] public float MaxSpeedShakeAngle = 0.4f;

        [Header("Ground Shake")]
        // Bumps weaker than this, in m/s², are ignored.
        [Min(0)] public float GroundShakeThreshold = 3;
        // Degrees for each m/s² above the threshold.
        [Min(0)] public float GroundShakeIntensity = 0.05f;
        [Range(0, 10)] public float MaxGroundShakeAngle = 1.2f;
        [Min(0.01f)] public float GroundShakeDuration = 0.3f;

        [Header("Noise")]
        [Min(0)] public float NoiseFrequency = 12;

        private JUVehicle Vehicle;
        private readonly JUVehicleInertia Inertia = new JUVehicleInertia();
        private float GroundShakeAngle;
        private float NoiseSeed;

        private Transform ShakenCamera;
        private Vector3 OriginalLocalPosition;
        private Quaternion OriginalLocalRotation;
        private Vector3 ShakenLocalPosition;
        private Quaternion ShakenLocalRotation;

        private bool HasPlayerCamera => Vehicle && Vehicle.RigidBody && Vehicle.VehicleDriver != null
            && Vehicle.VehicleDriver.IsPlayer && Vehicle.VehicleDriver.DriverCamera;

        private bool IsFirstPerson => Vehicle.Driver && Vehicle.Driver.MyPivotCamera is FPSCameraController;

        private void Awake()
        {
            Vehicle = GetComponent<JUVehicle>();
            NoiseSeed = Random.Range(0f, 1000f);
        }

        private void FixedUpdate()
        {
            VehicleForcesCheck();
        }

        private void Update()
        {
            RestoreCamera();
        }

        private void LateUpdate()
        {
            ShakeCamera();
        }

        private void OnDisable()
        {
            RestoreCamera();
            ResetForces();
        }

        #region VEHICLE FORCES
        private void VehicleForcesCheck()
        {
            if (!HasPlayerCamera)
            {
                ResetForces();
                return;
            }

            Inertia.Simulate(vehicle: Vehicle, bodyPosition: transform.position, springFrequency: SpringFrequency, springDamping: SpringDamping);

            float bumpForce = Mathf.Abs(Inertia.RawForce.y - Inertia.Force.y);
            float bumpAngle = Mathf.Min(Mathf.Max(0, bumpForce - GroundShakeThreshold) * GroundShakeIntensity, MaxGroundShakeAngle);
            float releasedAngle = GroundShakeAngle - MaxGroundShakeAngle / GroundShakeDuration * Time.fixedDeltaTime;

            GroundShakeAngle = Mathf.Max(0, bumpAngle, releasedAngle);
        }

        private void ResetForces()
        {
            Inertia.Reset();
            GroundShakeAngle = 0;
        }
        #endregion

        #region CAMERA SHAKE
        private void ShakeCamera()
        {
            if (!HasPlayerCamera) return;

            ShakenCamera = Vehicle.VehicleDriver.DriverCamera.transform;
            OriginalLocalPosition = ShakenCamera.localPosition;
            OriginalLocalRotation = ShakenCamera.localRotation;

            Vector3 cameraForce = ShakenCamera.InverseTransformDirection(transform.TransformDirection(Inertia.Force));
            // The first person camera only rotates, moving it so close to the vehicle looks like flickering.
            Vector3 movement = IsFirstPerson ? Vector3.zero : Vector3.ClampMagnitude(cameraForce * MovementIntensity, MaxMovement);
            Vector3 inertiaAngles = new Vector3(cameraForce.z - cameraForce.y, 0, -cameraForce.x) * RotationIntensity;

            float speedShakeAngle = Mathf.InverseLerp(SpeedShakeStart, SpeedShakeFull, Vehicle.Velocity.magnitude) * MaxSpeedShakeAngle;
            Vector3 shakeAngles = Vector3.ClampMagnitude(inertiaAngles, MaxRotationAngle) + GetNoise() * (speedShakeAngle + GroundShakeAngle);

            ShakenCamera.position += ShakenCamera.TransformDirection(movement) * ShakeIntensity;
            ShakenCamera.localRotation = OriginalLocalRotation * Quaternion.Euler(shakeAngles * ShakeIntensity);

            ShakenLocalPosition = ShakenCamera.localPosition;
            ShakenLocalRotation = ShakenCamera.localRotation;
        }

        // Keeps what another script wrote on the camera after the shake.
        private void RestoreCamera()
        {
            if (!ShakenCamera) return;

            if (ShakenCamera.localPosition.Equals(ShakenLocalPosition)) ShakenCamera.localPosition = OriginalLocalPosition;
            if (ShakenCamera.localRotation.Equals(ShakenLocalRotation)) ShakenCamera.localRotation = OriginalLocalRotation;

            ShakenCamera = null;
        }

        private Vector3 GetNoise()
        {
            float noiseTime = Time.time * NoiseFrequency;

            return new Vector3(
                Mathf.PerlinNoise(noiseTime, NoiseSeed) * 2 - 1,
                Mathf.PerlinNoise(noiseTime, NoiseSeed + 100) * 2 - 1,
                Mathf.PerlinNoise(noiseTime, NoiseSeed + 200) * 2 - 1);
        }
        #endregion
    }
}
