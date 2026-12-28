using UnityEngine;

namespace JUTPS.VehicleSystem
{
    // Needs to run after the motorcycle controller.
    [DefaultExecutionOrder(1000)]
    public class JUVehicleWheelieAbility : MonoBehaviour
    {
        [Header("Wheelie Settings")]
        public Inputs.JUVehicleInputAsset InputAsset;
        public float MaxWheelieAngle = 89;
        public float WheelieIncreaseSpeed = 60;
        public float WheelieDecreaseSpeed = 180;

        // At 0 the wheelie holds itself when balanced.
        [Range(0, 1)] public float MinWheelieDecay = 0.15f;

        // At 1 the wheelie stops rising at the max angle.
        [Range(0, 1)] public float WheelieDamper = 0.7f;
        public float RotationAffectWheelie = 0;

        [Header("Start And Cancel")]
        public float StartGroundDistance = 0.3f;

        // Backward speed that cancels the wheelie.
        public float ReverseCancelSpeed = 0.5f;

        [Header("Point Of No Return")]
        public bool EnablePointOfNoReturn = true;

        // Past this angle only the brake brings the motorcycle down.
        public float PointOfNoReturnAngle = 80;
        public float TipBackStartSpeed = 5;
        public float TipBackSpeedGain = 3;

        [Header("Wheelie Rotation")]
        // Lower values let impacts move the motorcycle more.
        public float WheelieRotationStiffness = 7;
        public float WheelieLeanSpeed = 3;
        public float MaxWheelieLeanAngle = 30;
        public float MaxWheelieTurnSpeed = 60;

        // At 1 it turns like a real motorcycle.
        public float LeanTurnSpeedMultiplier = 1;

        [Header("Extra Wheelie Angle")]
        public Transform VisualPivot;
        public float ExtraWheelieAngle = 15;
        public float ExtraAngleBlendRange = 15;
        public float ExtraAngleSmoothSpeed = 6;
        public float RagdollAngle = 100;

        [Header("Rear Wheel")]
        public WheelCollider RearWheel;

        [Header("Rear Wheel Support")]
        public float SupportActivationAngle = 10;
        public float SupportSphereRadius = 0.32f;
        public Vector3 SupportPositionOffset = Vector3.zero;
        public bool DisableJUWheelColliderHelper = true;

        [Header("Support Physics")]
        public float SupportAcceleration = 20;
        public float SupportMaxSpeed = 45;
        public bool UseSupportLateralGrip = true;
        public float SupportLateralGrip = 8;
        public float GroundCheckExtraDistance = 0.2f;

        [Header("Rear Wheel Sync")]
        public bool SyncRearWheelWithSpeed = true;
        public float WheelSyncSteps = 2;
        public float WheelSyncMaxTorque = 500;

        [Header("Steering")]
        public bool WheelieInvertSteer = true;

        [Header("State")]
        public float CurrentWheelieAngle;

        private JUWheeledVehicle Vehicle;
        private Rigidbody VehicleRigidbody;

        private GameObject SupportObject;
        private SphereCollider SupportCollider;
        private readonly RaycastHit[] GroundHits = new RaycastHit[8];

#if UNITY_6000_0_OR_NEWER
        private PhysicsMaterial SupportMaterial;
#else
        private PhysicMaterial SupportMaterial;
#endif

        private JUWheelColliderHelper RearWheelHelper;
        private float RearWheelInitialRadius;
        private bool IsRearWheelHelperDisabled;

        private bool IsSupportActive;
        private bool IsSupportGrounded;
        private bool IsWheelieCanceled;
        private float WheelieLeanAngle;

        private Vector3 VisualPivotInitialPosition;
        private Quaternion VisualPivotInitialRotation;
        private float CurrentExtraVisualAngle;

        public float WheelieAngleSpeed { get; private set; }
        public bool IsRotatingVehicle => CurrentWheelieAngle >= 10;

        private float ThrottleInput => Vehicle.ControlsEnabled ? Vehicle.Vertical : 0;
        private float SteerInput => Vehicle.ControlsEnabled ? Vehicle.Horizontal : 0;
        private float BrakeInput => Vehicle.ControlsEnabled ? Vehicle.Brake : 0;

        private bool IsPressingWheelieStart => Vehicle.UsePlayerInputs && InputAsset && InputAsset.NitroAction.IsPressed() && ThrottleInput > 0.5f;

        private bool CanStartWheelie => IsPressingWheelieStart && (RearWheel.isGrounded || GroundCheck(RearWheelPosition, RearWheelRadius + StartGroundDistance));

        // 0 at the point of no return and 1 at the max angle.
        private float PointOfNoReturnBlend => EnablePointOfNoReturn ? Mathf.InverseLerp(PointOfNoReturnAngle, MaxWheelieAngle, CurrentWheelieAngle) : 0;

        private float TipBackSpeed => EnablePointOfNoReturn && CurrentWheelieAngle >= PointOfNoReturnAngle ? TipBackStartSpeed + (CurrentWheelieAngle - PointOfNoReturnAngle) * TipBackSpeedGain : 0;

        // 1 with the motorcycle flat and 0 at the max angle.
        private float WheelieBalance => Mathf.Cos(Mathf.Clamp01(CurrentWheelieAngle / MaxWheelieAngle) * 90 * Mathf.Deg2Rad);

        private float PhysicalWheelieAngle
        {
            get
            {
                float blendStartAngle = MaxWheelieAngle - ExtraAngleBlendRange;
                if (ExtraAngleBlendRange <= 0 || CurrentWheelieAngle <= blendStartAngle) return Mathf.Min(CurrentWheelieAngle, MaxWheelieAngle);

                return blendStartAngle + ExtraAngleBlendRange * (1 - Mathf.Exp((blendStartAngle - CurrentWheelieAngle) / ExtraAngleBlendRange));
            }
        }

        private Vector3 FlatForward => Vector3.Cross(transform.right, Vector3.up).normalized;

        // Rigidbody pitch plus the extra angle of the visual pivot.
        private float RealWheelieAngle => Vector3.SignedAngle(FlatForward, transform.forward, -transform.right) + CurrentExtraVisualAngle;

        private float MaxLeanAngleForSpeed => Mathf.Atan(Mathf.Max(Vector3.Dot(VehicleRigidbody.linearVelocity, FlatForward), 0) * MaxWheelieTurnSpeed * Mathf.Deg2Rad / Physics.gravity.magnitude) * Mathf.Rad2Deg;

        private Vector3 RearWheelPosition
        {
            get
            {
                RearWheel.GetWorldPose(out Vector3 position, out _);
                return position;
            }
        }

        private float RearWheelRadius => RearWheel.radius * Mathf.Abs(RearWheel.transform.lossyScale.y);

        private float RearWheelGroundRpm => Vector3.Dot(VehicleRigidbody.linearVelocity, FlatForward) / (2 * Mathf.PI * RearWheelRadius) * 60;

        private void Awake()
        {
            Vehicle = GetComponent<JUWheeledVehicle>();
            VehicleRigidbody = GetComponent<Rigidbody>();

            if (VisualPivot != null)
            {
                VisualPivotInitialPosition = VisualPivot.localPosition;
                VisualPivotInitialRotation = VisualPivot.localRotation;
            }

            if (RearWheel != null)
            {
                RearWheelHelper = RearWheel.GetComponent<JUWheelColliderHelper>();
                RearWheelInitialRadius = RearWheel.radius;
            }

            CreateSupportObject();
            IgnoreVehicleCollisions();
        }

        private void FixedUpdate()
        {
            if (Vehicle == null || RearWheel == null) return;

            if (Vehicle.IsOn == false)
            {
                if (CurrentWheelieAngle > 0) ResetWheelie();
                return;
            }

            UpdateWheelieCancel();
            UpdateWheelieAngle();

            if (IsRotatingVehicle && RealWheelieAngle >= RagdollAngle)
            {
                FallFromWheelie();
                return;
            }

            UpdateRearWheelSupport();
            UpdateWheelieRotation();
            UpdateWheelieSteer();
            UpdateSupportPhysics();
        }

        private void LateUpdate()
        {
            UpdateVisualPivot();
        }

        #region WHEELIE ANGLE
        private void UpdateWheelieCancel()
        {
            if (CurrentWheelieAngle <= 0)
            {
                IsWheelieCanceled = false;
                return;
            }

            if (Vector3.Dot(VehicleRigidbody.linearVelocity, FlatForward) < -ReverseCancelSpeed)
            {
                IsWheelieCanceled = true;
            }
        }

        private void UpdateWheelieAngle()
        {
            float throttleInput = IsWheelieCanceled || (CurrentWheelieAngle < SupportActivationAngle && !CanStartWheelie) ? 0 : Mathf.Clamp01(ThrottleInput);
            float brakeInput = IsWheelieCanceled ? 1 : Mathf.Max(-ThrottleInput, BrakeInput);

            float balance = WheelieBalance;
            float gravityPull = Mathf.Max(balance, MinWheelieDecay) * WheelieDecreaseSpeed * (1 - PointOfNoReturnBlend);
            float wheelieSpeed = (throttleInput - brakeInput) * (WheelieIncreaseSpeed + WheelieDecreaseSpeed) - gravityPull - RotationAffectWheelie * Mathf.Abs(WheelieLeanAngle);

            if (wheelieSpeed > 0)
            {
                wheelieSpeed *= 1 - WheelieDamper * (1 - balance);
            }

            wheelieSpeed += TipBackSpeed;

            float previousWheelieAngle = CurrentWheelieAngle;
            CurrentWheelieAngle = Mathf.Clamp(CurrentWheelieAngle + wheelieSpeed * Time.fixedDeltaTime, 0, MaxWheelieAngle + ExtraWheelieAngle);
            WheelieAngleSpeed = (CurrentWheelieAngle - previousWheelieAngle) / Time.fixedDeltaTime;
        }

        private void FallFromWheelie()
        {
            TransferExtraAngleToRigidbody();
            Vehicle.RagdollDriver();
            ResetWheelie();
        }

        private void TransferExtraAngleToRigidbody()
        {
            Vector3 rearWheelPosition = RearWheelPosition;
            Quaternion extraRotation = Quaternion.AngleAxis(CurrentExtraVisualAngle, -transform.right);

            VehicleRigidbody.position = rearWheelPosition + extraRotation * (VehicleRigidbody.position - rearWheelPosition);
            VehicleRigidbody.rotation = extraRotation * VehicleRigidbody.rotation;
        }

        private void ResetWheelie()
        {
            CurrentWheelieAngle = 0;
            WheelieAngleSpeed = 0;
            CurrentExtraVisualAngle = 0;
            WheelieLeanAngle = 0;
            IsWheelieCanceled = false;
            Vehicle.InvertSteer = false;

            UpdateRearWheelSupport();
            ApplyExtraVisualAngle();
        }

        private void UpdateWheelieSteer()
        {
            Vehicle.InvertSteer = WheelieInvertSteer && CurrentWheelieAngle > 30;
        }
        #endregion

        #region WHEELIE ROTATION
        private void UpdateWheelieRotation()
        {
            if (!IsRotatingVehicle)
            {
                WheelieLeanAngle = Mathf.Lerp(WheelieLeanAngle, 0, 4 * Time.fixedDeltaTime);
                return;
            }

            float leanSpeed = SteerInput == 0 ? 3 * WheelieLeanSpeed : WheelieLeanSpeed;
            float maxLeanAngle = Mathf.Min(MaxWheelieLeanAngle, MaxLeanAngleForSpeed);
            float targetLeanAngle = Mathf.Clamp01(CurrentWheelieAngle / MaxWheelieAngle) * maxLeanAngle * SteerInput;
            WheelieLeanAngle = Mathf.Lerp(WheelieLeanAngle, targetLeanAngle, leanSpeed * Time.fixedDeltaTime);

            RotateTowardsWheeliePose();
        }

        private void RotateTowardsWheeliePose()
        {
            Vector3 flatForward = FlatForward;
            if (flatForward == Vector3.zero) return;

            Quaternion targetRotation = Quaternion.LookRotation(flatForward, Vector3.up) * Quaternion.Euler(0, 0, -WheelieLeanAngle) * Quaternion.Euler(-PhysicalWheelieAngle, 0, 0);
            Quaternion rotationError = targetRotation * Quaternion.Inverse(VehicleRigidbody.rotation);
            rotationError.ToAngleAxis(out float errorAngle, out Vector3 errorAxis);

            if (errorAngle > 180) errorAngle -= 360;

            Vector3 targetAngularVelocity = Vector3.up * CoordinatedTurnYawRate(flatForward) * LeanTurnSpeedMultiplier;
            Vector3 angularAcceleration = errorAxis * (errorAngle * Mathf.Deg2Rad * WheelieRotationStiffness * WheelieRotationStiffness) + (targetAngularVelocity - VehicleRigidbody.angularVelocity) * (2 * WheelieRotationStiffness);

            VehicleRigidbody.constraints = RigidbodyConstraints.None;
            VehicleRigidbody.AddTorque(angularAcceleration, ForceMode.Acceleration);

            PivotAroundRearWheel(angularAcceleration);
        }

        private void PivotAroundRearWheel(Vector3 angularAcceleration)
        {
            if (!RearWheel.isGrounded && !IsSupportGrounded) return;

            Vector3 rearWheelPosition = RearWheelPosition;
            Vector3 angularVelocity = VehicleRigidbody.angularVelocity;
            Vector3 pitchAcceleration = Vector3.Project(angularAcceleration, transform.right);
            Vector3 pitchVelocity = Vector3.Project(angularVelocity, transform.right);

            Vector3 pivotAcceleration = PivotAcceleration(pitchAcceleration, pitchVelocity, rearWheelPosition)
                + PivotAcceleration(angularAcceleration - pitchAcceleration, angularVelocity - pitchVelocity, RearTireContactPoint(rearWheelPosition));

            VehicleRigidbody.AddForce(pivotAcceleration, ForceMode.Acceleration);
        }

        private Vector3 PivotAcceleration(Vector3 angularAcceleration, Vector3 angularVelocity, Vector3 pivot)
        {
            Vector3 pivotToCenterOfMass = VehicleRigidbody.worldCenterOfMass - pivot;
            return Vector3.Cross(angularAcceleration, pivotToCenterOfMass) + Vector3.Cross(angularVelocity, Vector3.Cross(angularVelocity, pivotToCenterOfMass));
        }

        private Vector3 RearTireContactPoint(Vector3 rearWheelPosition)
        {
            return rearWheelPosition + Vector3.ProjectOnPlane(Vector3.down, transform.right).normalized * RearWheelRadius;
        }

        private float CoordinatedTurnYawRate(Vector3 flatForward)
        {
            float leanAngle = Mathf.Asin(Mathf.Clamp(-Vector3.Dot(transform.right, Vector3.up), -1, 1));
            float forwardSpeed = Mathf.Max(Vector3.Dot(VehicleRigidbody.linearVelocity, flatForward), 1);
            float maxYawRate = MaxWheelieTurnSpeed * Mathf.Deg2Rad;

            return Mathf.Clamp(Physics.gravity.magnitude * Mathf.Tan(leanAngle) / forwardSpeed, -maxYawRate, maxYawRate);
        }

        private void UpdateVisualPivot()
        {
            CurrentExtraVisualAngle = Mathf.Lerp(CurrentExtraVisualAngle, CurrentWheelieAngle - PhysicalWheelieAngle, ExtraAngleSmoothSpeed * Time.deltaTime);
            if (CurrentExtraVisualAngle < 0.01f) CurrentExtraVisualAngle = 0;

            ApplyExtraVisualAngle();
        }

        private void ApplyExtraVisualAngle()
        {
            if (VisualPivot == null || RearWheel == null) return;
            if (CurrentExtraVisualAngle == 0 && VisualPivot.localRotation == VisualPivotInitialRotation) return;

            VisualPivot.localPosition = VisualPivotInitialPosition;
            VisualPivot.localRotation = VisualPivotInitialRotation;
            VisualPivot.RotateAround(RearWheelPosition, -transform.right, CurrentExtraVisualAngle);
        }
        #endregion

        #region REAR WHEEL SUPPORT
        private void CreateSupportObject()
        {
            SupportObject = new GameObject("JU Wheelie Rear Support");
            SupportObject.transform.parent = transform;
            SupportObject.transform.localScale = Vector3.one;
            SupportObject.layer = LayerMask.NameToLayer("Ignore Raycast");

            SupportCollider = SupportObject.AddComponent<SphereCollider>();
            SupportCollider.radius = SupportSphereRadius;

#if UNITY_6000_0_OR_NEWER
            SupportMaterial = new PhysicsMaterial("JU Wheelie Support");
            SupportMaterial.frictionCombine = PhysicsMaterialCombine.Minimum;
            SupportMaterial.bounceCombine = PhysicsMaterialCombine.Minimum;
#else
            SupportMaterial = new PhysicMaterial("JU Wheelie Support");
            SupportMaterial.frictionCombine = PhysicMaterialCombine.Minimum;
            SupportMaterial.bounceCombine = PhysicMaterialCombine.Minimum;
#endif
            SupportMaterial.dynamicFriction = 0;
            SupportMaterial.staticFriction = 0;
            SupportMaterial.bounciness = 0;
            SupportCollider.sharedMaterial = SupportMaterial;

            SupportObject.SetActive(false);
        }

        private void IgnoreVehicleCollisions()
        {
            foreach (Collider vehicleCollider in GetComponentsInChildren<Collider>(true))
            {
                if (vehicleCollider == SupportCollider) continue;

                Physics.IgnoreCollision(SupportCollider, vehicleCollider, true);
            }
        }

        private void UpdateRearWheelSupport()
        {
            if (CurrentWheelieAngle >= SupportActivationAngle)
            {
                // The wheel center is too low on a leaned motorcycle, the sphere would start inside the ground.
                SupportObject.transform.position = RearTireContactPoint(RearWheelPosition) + Vector3.up * RearWheelRadius + SupportPositionOffset;
                SupportObject.SetActive(true);
                IsSupportActive = true;
                IsSupportGrounded = GroundCheck(SupportObject.transform.position, SupportSphereRadius + GroundCheckExtraDistance);
                DisableRearWheelHelper();
            }
            else if (IsSupportActive)
            {
                DisableSupport();
            }
        }

        private void DisableSupport()
        {
            SupportObject.SetActive(false);
            IsSupportActive = false;
            IsSupportGrounded = false;

            RearWheel.motorTorque = 0;
            RearWheel.brakeTorque = 0;

            EnableRearWheelHelper();
        }

        private void DisableRearWheelHelper()
        {
            if (!DisableJUWheelColliderHelper || !RearWheelHelper || !RearWheelHelper.enabled) return;

            RearWheelHelper.enabled = false;
            RearWheel.radius = RearWheelInitialRadius;
            IsRearWheelHelperDisabled = true;
        }

        private void EnableRearWheelHelper()
        {
            if (!IsRearWheelHelperDisabled) return;

            RearWheelHelper.enabled = true;
            IsRearWheelHelperDisabled = false;
        }

        private bool GroundCheck(Vector3 origin, float distance)
        {
            int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, GroundHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                if (GroundHits[i].collider.attachedRigidbody != VehicleRigidbody) return true;
            }

            return false;
        }
        #endregion

        #region SUPPORT PHYSICS
        private void UpdateSupportPhysics()
        {
            if (!IsSupportActive) return;

            SyncRearWheel();

            if (!IsSupportGrounded) return;

            ApplySupportDrive();
            ApplySupportLateralGrip();
        }

        private void SyncRearWheel()
        {
            if (!SyncRearWheelWithSpeed) return;

            float wheelInertia = 0.5f * RearWheel.mass * RearWheelRadius * RearWheelRadius;
            float angularSpeedError = (RearWheelGroundRpm - RearWheel.rpm) / 60 * 2 * Mathf.PI;
            float syncTime = Time.fixedDeltaTime * Mathf.Max(WheelSyncSteps, 1);
            float torque = Mathf.Clamp(wheelInertia * angularSpeedError / syncTime, -WheelSyncMaxTorque, WheelSyncMaxTorque);

            RearWheel.motorTorque = Mathf.Max(torque, 0);
            RearWheel.brakeTorque = Mathf.Max(-torque, 0);
        }

        private void ApplySupportDrive()
        {
            Vector3 flatForward = FlatForward;
            if (Vector3.Dot(VehicleRigidbody.linearVelocity, flatForward) >= SupportMaxSpeed) return;

            VehicleRigidbody.AddForce(flatForward * SupportAcceleration * Mathf.Clamp01(ThrottleInput), ForceMode.Acceleration);
        }

        private void ApplySupportLateralGrip()
        {
            if (!UseSupportLateralGrip || SupportLateralGrip <= 0) return;

            Vector3 tireVelocity = Vector3.ProjectOnPlane(VehicleRigidbody.GetPointVelocity(RearTireContactPoint(RearWheelPosition)), Vector3.up);
            Vector3 flatForward = FlatForward;

            if (tireVelocity.magnitude < 0.05f || flatForward == Vector3.zero) return;

            Vector3 targetVelocity = flatForward * Vector3.Dot(tireVelocity, flatForward);
            Vector3 newTireVelocity = Vector3.Lerp(tireVelocity, targetVelocity, 1 - Mathf.Exp(-SupportLateralGrip * Time.fixedDeltaTime));

            VehicleRigidbody.AddForce(newTireVelocity - tireVelocity, ForceMode.VelocityChange);
        }
        #endregion
    }
}
