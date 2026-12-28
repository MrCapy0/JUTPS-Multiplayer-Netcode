using UnityEngine;

namespace JUTPS.VehicleSystem
{
    // Add this on the tail object of the vehicle.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public class JUVehicleTailStrike : MonoBehaviour
    {
        [Header("Scrape")]
        public GameObject ScrapeEffect;

        // Minimum speed to throw sparks.
        public float ScrapeMinSpeed = 1;
        public float ScrapeEffectHoldTime = 0.15f;

        [Header("Death Wobble")]
        public float WobbleImpactSpeed = 0.5f;
        [Range(0, 1)] public float ContactWobbleIntensity = 0.3f;
        public float WobbleFrequency = 6;
        public float WobbleRollAngle = 6;
        public float WobbleYawAngle = 3;
        public float WobbleDuration = 2;

        // Wobble intensity that throws the rider off.
        [Range(0, 1)] public float WobbleFallIntensity = 0.6f;
        public float WobbleFallTime = 1;

        [Header("Crash")]
        public float CrashImpactSpeed = 2.5f;

        [Header("Wheelie")]
        public float WheelieAngleDropOnHit = 15;
        public float ContactWheelieDropSpeed = 30;
        public float WobbleWheelieDropSpeed = 40;

        [Header("State")]
        public float LastImpactSpeed;

        private JUVehicle Vehicle;
        private JUVehicleWheelieAbility Wheelie;
        private Collider TailCollider;

        private float ScrapeTimer;
        private bool IsTailTouching;

        private float WobbleIntensity;
        private float WobbleTime;
        private float WobblePhaseTime;
        private float WobbleFallTimer;

        public bool IsScraping => ScrapeTimer > 0;
        public bool IsWobbling => WobbleIntensity > 0;

        private float CurrentWobbleIntensity => WobbleIntensity * Mathf.Clamp01(1 - WobbleTime / WobbleDuration);

        private void Awake()
        {
            Vehicle = GetComponentInParent<JUVehicle>();
            Wheelie = GetComponentInParent<JUVehicleWheelieAbility>();
            TailCollider = GetComponent<Collider>();
            TailCollider.isTrigger = true;

            if (ScrapeEffect) ScrapeEffect.SetActive(false);
        }

        private void FixedUpdate()
        {
            UpdateTailContact();
            UpdateDeathWobble();
        }

        private void Update()
        {
            UpdateScrapeEffect();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsTailSurface(other)) return;

            Vector3 surfaceNormal = SurfaceNormal(other);
            Vector3 tailVelocity = TailVelocity(other);

            LastImpactSpeed = Mathf.Max(-Vector3.Dot(tailVelocity, surfaceNormal), WheelieTailSpeed());

            IsTailTouching = true;
            TailImpactCheck(LastImpactSpeed);
            DropWheelie(WheelieAngleDropOnHit);
            TailScrapeCheck(surfaceNormal, tailVelocity);
        }

        private void OnTriggerStay(Collider other)
        {
            if (!IsTailSurface(other)) return;

            IsTailTouching = true;
            TailScrapeCheck(SurfaceNormal(other), TailVelocity(other));
        }

        #region TAIL CONTACT
        private bool IsTailSurface(Collider other)
        {
            if (!Vehicle || other.isTrigger) return false;
            if (other.attachedRigidbody && other.attachedRigidbody == Vehicle.RigidBody) return false;
            if (Vehicle.VehicleDriver != null && other.transform.IsChildOf(Vehicle.VehicleDriver.transform)) return false;

            return true;
        }

        private Vector3 SurfaceNormal(Collider other)
        {
            bool isOverlapping = Physics.ComputePenetration(TailCollider, transform.position, transform.rotation,
                other, other.transform.position, other.transform.rotation, out Vector3 separationDirection, out _);

            return isOverlapping ? separationDirection : Vector3.up;
        }

        private Vector3 TailVelocity(Collider other)
        {
            Vector3 tailVelocity = Vehicle.RigidBody.GetPointVelocity(transform.position);
            if (other.attachedRigidbody) tailVelocity -= other.attachedRigidbody.GetPointVelocity(transform.position);

            return tailVelocity;
        }

        private float WheelieTailSpeed()
        {
            if (!Wheelie || !Wheelie.RearWheel || Wheelie.WheelieAngleSpeed <= 0) return 0;

            Wheelie.RearWheel.GetWorldPose(out Vector3 rearWheelPosition, out _);
            return Wheelie.WheelieAngleSpeed * Mathf.Deg2Rad * Vector3.Distance(rearWheelPosition, transform.position);
        }

        private void TailImpactCheck(float impactSpeed)
        {
            if (!Vehicle.IsOn || Vehicle.VehicleDriver == null) return;

            if (impactSpeed >= CrashImpactSpeed)
            {
                ThrowRider();
            }
            else if (impactSpeed >= WobbleImpactSpeed)
            {
                StartDeathWobble(Mathf.InverseLerp(WobbleImpactSpeed, CrashImpactSpeed, impactSpeed));
            }
        }

        private void UpdateTailContact()
        {
            if (!IsTailTouching) return;

            IsTailTouching = false;
            DropWheelie(ContactWheelieDropSpeed * Time.fixedDeltaTime);

            if (Vehicle.IsOn && Vehicle.VehicleDriver != null)
            {
                StartDeathWobble(ContactWobbleIntensity);
            }
        }

        private void DropWheelie(float angle)
        {
            if (!Wheelie || Wheelie.CurrentWheelieAngle <= 0) return;

            Wheelie.CurrentWheelieAngle = Mathf.Max(Wheelie.CurrentWheelieAngle - angle, 0);
        }

        private void TailScrapeCheck(Vector3 surfaceNormal, Vector3 tailVelocity)
        {
            if (Vector3.ProjectOnPlane(tailVelocity, surfaceNormal).magnitude < ScrapeMinSpeed) return;

            ScrapeTimer = ScrapeEffectHoldTime;
        }

        private void UpdateScrapeEffect()
        {
            if (ScrapeTimer > 0) ScrapeTimer -= Time.deltaTime;
            if (!ScrapeEffect || ScrapeEffect.activeSelf == IsScraping) return;

            ScrapeEffect.SetActive(IsScraping);
        }
        #endregion

        #region DEATH WOBBLE
        private void StartDeathWobble(float intensity)
        {
            if (intensity <= 0 || intensity <= CurrentWobbleIntensity) return;

            if (!IsWobbling)
            {
                WobblePhaseTime = 0;
                WobbleFallTimer = 0;
            }

            WobbleIntensity = intensity;
            WobbleTime = 0;
        }

        private void UpdateDeathWobble()
        {
            if (!IsWobbling) return;

            if (!Vehicle.IsOn || WobbleTime >= WobbleDuration)
            {
                WobbleIntensity = 0;
                return;
            }

            WobbleTime += Time.fixedDeltaTime;
            WobblePhaseTime += Time.fixedDeltaTime;

            float wobbleSpeed = WobbleFrequency * 2 * Mathf.PI;
            float shake = Mathf.Cos(WobblePhaseTime * wobbleSpeed) * wobbleSpeed * wobbleSpeed * Mathf.Deg2Rad * CurrentWobbleIntensity;

            Vehicle.RigidBody.AddTorque(Vehicle.transform.forward * (shake * WobbleRollAngle) + Vehicle.transform.up * (shake * WobbleYawAngle), ForceMode.Acceleration);
            DropWheelie(WobbleWheelieDropSpeed * Time.fixedDeltaTime);

            if (WobbleIntensity < WobbleFallIntensity) return;

            WobbleFallTimer += Time.fixedDeltaTime;

            if (WobbleFallTimer >= WobbleFallTime)
            {
                ThrowRider();
            }
        }

        private void ThrowRider()
        {
            WobbleIntensity = 0;
            Vehicle.RagdollDriver();
        }
        #endregion
    }
}
