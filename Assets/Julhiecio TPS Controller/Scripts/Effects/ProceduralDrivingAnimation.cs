using UnityEngine;
using JUTPS.ExtendedInverseKinematics;
using JUTPS.VehicleSystem;
using JUTPS.ActionScripts;

namespace JUTPS.FX
{
    [AddComponentMenu("JU TPS/FX/Driver Procedural Animation")]
    [RequireComponent(typeof(DriveVehicles))]
    public class ProceduralDrivingAnimation : JUTPSActions.JUTPSAction
    {
        private DriveVehicles DriveAbility;

        // Needs to be enabled on the JUVehicleCharacterIK of the vehicle too.
        [Header("Settings")]
        public bool Enabled = true;
        [UnityEngine.Serialization.FormerlySerializedAs("HandIK")]
        public bool EnableHandIK = true;
        [UnityEngine.Serialization.FormerlySerializedAs("FootIK")]
        public bool EnableFootIK = true;
        [UnityEngine.Serialization.FormerlySerializedAs("HeadLookAt")]
        public bool EnableHeadLookAt = true;
        [Tooltip("Knees move outwards when steering.")]
        [UnityEngine.Serialization.FormerlySerializedAs("HintMovement")]
        public bool EnableHintMovement = true;
        public bool FootPlacer;
        [UnityEngine.Serialization.FormerlySerializedAs("LeftFootPlacer")]
        public bool EnableLeftFootPlacer = true;
        [UnityEngine.Serialization.FormerlySerializedAs("RightFootPlacer")]
        public bool EnableRightFootPlacer = true;
        [Tooltip("The throttle or Rev() rotates the rev target of the vehicle.")]
        [UnityEngine.Serialization.FormerlySerializedAs("RevAnimation")]
        public bool EnableRevAnimation = true;
        [Tooltip("The vehicle physics moves the hips and the spine.")]
        public bool EnableBodyInertia = true;

        public LayerMask GroundLayer;

        [Header("Spine Lean")]
        [SerializeField] private bool SpineLean = true;
        [SerializeField] private BodyLeanInert.Axis ForwardLeanAxis = BodyLeanInert.Axis.X;
        [SerializeField] private BodyLeanInert.Axis SidesLeanAxis = BodyLeanInert.Axis.Z;
        public bool InvertForwardLean;
        public bool InvertSideLean;

        private class FootState
        {
            public Vector3 Offset;
            public Quaternion RotationDelta = Quaternion.identity;

            public void Reset()
            {
                Offset = Vector3.zero;
                RotationDelta = Quaternion.identity;
            }
        }

        private Transform leftHandProxy;
        private Transform rightHandProxy;
        private readonly FootState leftFoot = new FootState();
        private readonly FootState rightFoot = new FootState();
        private float footBlend;

        private float steer;
        private float forwardLean;
        private float sideLean;
        private float hipsCurve;

        private float revTarget;
        private float revHoldTimer;

        private Transform revPivot;
        private Quaternion revPivotRestLocalRotation = Quaternion.identity;
        private Quaternion revPivotRotation = Quaternion.identity;
        private bool isRevPivotDirty;

        private readonly JUVehicleInertia bodyInertia = new JUVehicleInertia();

        private int lastFrame = -1;

        private bool IsAnimatingDriver => Enabled && DriveAbility && !DriveAbility.DisableCharacterOnEnter && DriveAbility.IsDriving;

        private void Start()
        {
            DriveAbility = GetComponent<DriveVehicles>();

            leftHandProxy = CreateProxy("LeftHandTargetPosition");
            rightHandProxy = CreateProxy("RightHandTargetPosition");
        }

        private void FixedUpdate()
        {
            BodyInertiaSimulation();
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (!IsAnimatingDriver)
            {
                ResetState();
                return;
            }

            DoProceduralDrivingAnimation(DriveAbility.CurrentVehicle, DriveAbility.CurrentVehicleCharacterIK);

            // The hips move only once per frame.
            if (layerIndex == 0)
            {
                HipsInertiaAnimation(DriveAbility.CurrentVehicle, DriveAbility.CurrentVehicleCharacterIK);
                HipsCurveAnimation(DriveAbility.CurrentVehicle, DriveAbility.CurrentVehicleCharacterIK);
            }
        }

        private void LateUpdate()
        {
            ReapplyRevPivot();
        }

        private void OnDisable()
        {
            RestoreRevPivot();
        }

        private Transform CreateProxy(string proxyName)
        {
            Transform proxy = new GameObject(proxyName).transform;
            proxy.hideFlags = HideFlags.HideInHierarchy;
            proxy.parent = transform;
            proxy.position = transform.position;
            return proxy;
        }

        #region REV
        // Intensity goes from -1 to 1.
        public void Rev(float intensity = 1f, float holdTime = 0.35f)
        {
            revTarget = Mathf.Clamp(intensity, -1f, 1f);
            revHoldTimer = Mathf.Max(0f, holdTime);
        }

        // Use SetRev(0) or StopRev() to release it.
        public void SetRev(float intensity)
        {
            revTarget = Mathf.Clamp(intensity, -1f, 1f);
            revHoldTimer = Mathf.Approximately(revTarget, 0f) ? 0f : float.PositiveInfinity;
        }

        public void StopRev()
        {
            revTarget = 0f;
            revHoldTimer = 0f;
        }

        private void UpdateRev(JUVehicle vehicle, JUVehicleCharacterIK vehicleCharacterIK, float deltaTime)
        {
            var revOptions = vehicleCharacterIK.RevOptions;
            Transform pivot = vehicleCharacterIK.InverseKinematicTargetPositions.RevPivotRotation;

            if (pivot != revPivot)
            {
                RestoreRevPivot();
                revPivot = pivot;
                if (revPivot)
                {
                    revPivotRestLocalRotation = revPivot.localRotation;
                    revPivotRotation = revPivotRestLocalRotation;
                }
            }

            if (!revPivot) return;

            if (revHoldTimer > 0f)
            {
                revHoldTimer -= deltaTime;
            }
            else
            {
                revTarget = Mathf.Max(0f, vehicle.Vertical);
            }

            float intensity = EnableRevAnimation ? revTarget : 0f;

            Vector3 pivotAxis = revOptions.PivotAxis.sqrMagnitude > 0.0001f ? revOptions.PivotAxis.normalized : Vector3.right;
            Quaternion targetRotation = revPivotRestLocalRotation * Quaternion.AngleAxis(revOptions.MaxAngle * intensity, pivotAxis);

            float smoothTime = Mathf.Approximately(intensity, 0f) ? revOptions.ReleaseTime : revOptions.ResponseTime;
            revPivotRotation = Quaternion.Slerp(revPivotRotation, targetRotation, Damp(smoothTime, deltaTime));

            if (Quaternion.Angle(revPivotRotation, revPivotRestLocalRotation) > 0.01f)
            {
                revPivot.localRotation = revPivotRotation;
                isRevPivotDirty = true;
            }
            else if (isRevPivotDirty)
            {
                revPivotRotation = revPivotRestLocalRotation;
                revPivot.localRotation = revPivotRestLocalRotation;
                isRevPivotDirty = false;
            }
        }

        private void ReapplyRevPivot()
        {
            if (!isRevPivotDirty || !revPivot) return;

            revPivot.localRotation = revPivotRotation;
        }

        private void RestoreRevPivot()
        {
            if (revPivot && isRevPivotDirty)
            {
                revPivot.localRotation = revPivotRestLocalRotation;
            }

            revPivotRotation = revPivotRestLocalRotation;
            isRevPivotDirty = false;
        }

        private void ApplyRev(JUVehicleCharacterIK vehicleCharacterIK, JUVehicleCharacterIK.RevTargetLimb limb, ref Vector3 position, ref Quaternion rotation)
        {
            var revOptions = vehicleCharacterIK.RevOptions;
            var targets = vehicleCharacterIK.InverseKinematicTargetPositions;
            Transform pivot = targets.RevPivotRotation;

            if (!pivot || pivot != revPivot || !isRevPivotDirty || revOptions.Target != limb)
                return;

            Transform limbTarget = null;
            switch (limb)
            {
                case JUVehicleCharacterIK.RevTargetLimb.LeftHand:
                    limbTarget = targets.LeftHandPositionIK;
                    break;
                case JUVehicleCharacterIK.RevTargetLimb.RightHand:
                    limbTarget = targets.RightHandPositionIK;
                    break;
                case JUVehicleCharacterIK.RevTargetLimb.LeftFoot:
                    limbTarget = targets.LeftFootPositionIK;
                    break;
                case JUVehicleCharacterIK.RevTargetLimb.RightFoot:
                    limbTarget = targets.RightFootPositionIK;
                    break;
            }

            if (limbTarget && (limbTarget == pivot || limbTarget.IsChildOf(pivot)))
                return;

            Quaternion restWorldRotation = pivot.parent ? pivot.parent.rotation * revPivotRestLocalRotation : revPivotRestLocalRotation;
            Quaternion revRotation = pivot.rotation * Quaternion.Inverse(restWorldRotation);

            position = pivot.position + revRotation * (position - pivot.position);

            if (revOptions.EnableTargetRotation)
            {
                rotation = revRotation * rotation;
            }
        }
        #endregion

        #region DRIVING ANIMATION
        protected virtual void DoProceduralDrivingAnimation(JUVehicle vehicle, JUVehicleCharacterIK vehicleCharacterIK)
        {
            if (!vehicle || !vehicleCharacterIK || TPSCharacter.IsRagdolled)
                return;

            var weights = vehicleCharacterIK.AnimationWeights;

            // OnAnimatorIK can run more than once per frame.
            float deltaTime = ConsumeDeltaTime();

            float vehicleSpeed = Mathf.Clamp(Mathf.Abs(vehicle.ForwardSpeed), 0f, Mathf.Max(0.01f, weights.SpeedReference));

            steer = Mathf.Lerp(steer, Mathf.Clamp(vehicle.FinalHorizontal, -1f, 1f), Damp(weights.SteeringSmoothTime, deltaTime));
            UpdateRev(vehicle, vehicleCharacterIK, deltaTime);

            if (EnableHeadLookAt && weights.EnableHeadLook)
            {
                HeadLookAtAnimation(vehicle, vehicleCharacterIK);
            }

            if (EnableHandIK && weights.EnableHandIK)
            {
                HandsAnimation(vehicle, vehicleCharacterIK);
            }

            if (EnableFootIK && weights.EnableFootIK)
            {
                FeetAnimation(vehicle, vehicleCharacterIK, vehicleSpeed, deltaTime);
            }

            SpineLeanAnimation(vehicle, vehicleCharacterIK, vehicleSpeed, deltaTime);
            SpineInertiaAnimation(vehicle, vehicleCharacterIK);
        }

        private void HeadLookAtAnimation(JUVehicle vehicle, JUVehicleCharacterIK vehicleCharacterIK)
        {
            if (!vehicle || !vehicleCharacterIK)
                return;

            var weights = vehicleCharacterIK.AnimationWeights;

            // Head look at move direction
            Vector3 lookVehicleDirection = transform.position
                + vehicle.transform.forward * weights.HeadLookDistance
                + vehicle.transform.up * weights.HeadLookHeight
                + vehicle.transform.right * steer * weights.HeadLookSteerAmount;

            anim.NormalLookAt(lookVehicleDirection, weights.LookAtDirectionWeight, 0, 1);
        }

        private void HandsAnimation(JUVehicle vehicle, JUVehicleCharacterIK vehicleCharacterIK)
        {
            var targets = vehicleCharacterIK.InverseKinematicTargetPositions;
            var offsets = vehicleCharacterIK.LimbOffsets;

            if (targets.LeftHandPositionIK && leftHandProxy)
            {
                UpdateProxy(proxy: leftHandProxy, source: targets.LeftHandPositionIK, positionOffset: offsets.LeftHandOffset, rotationOffset: offsets.LeftHandRotationOffset,
                    vehicle: vehicle, vehicleCharacterIK: vehicleCharacterIK, limb: JUVehicleCharacterIK.RevTargetLimb.LeftHand);
                anim.SetLeftHandOn(leftHandProxy, 1);
            }

            if (targets.RightHandPositionIK && rightHandProxy)
            {
                UpdateProxy(proxy: rightHandProxy, source: targets.RightHandPositionIK, positionOffset: offsets.RightHandOffset, rotationOffset: offsets.RightHandRotationOffset,
                    vehicle: vehicle, vehicleCharacterIK: vehicleCharacterIK, limb: JUVehicleCharacterIK.RevTargetLimb.RightHand);
                anim.SetRightHandOn(rightHandProxy, 1);
            }
        }

        private void UpdateProxy(Transform proxy, Transform source, Vector3 positionOffset, Vector3 rotationOffset,
            JUVehicle vehicle, JUVehicleCharacterIK vehicleCharacterIK, JUVehicleCharacterIK.RevTargetLimb limb)
        {
            Vector3 position = source.position + vehicle.transform.TransformDirection(positionOffset);
            Quaternion rotation = source.rotation * Quaternion.Euler(rotationOffset);

            ApplyRev(vehicleCharacterIK, limb, ref position, ref rotation);

            proxy.SetPositionAndRotation(position, rotation);
        }

        private void FeetAnimation(JUVehicle vehicle, JUVehicleCharacterIK vehicleCharacterIK, float vehicleSpeed, float deltaTime)
        {
            var targets = vehicleCharacterIK.InverseKinematicTargetPositions;
            if (!targets.LeftFootPositionIK || !targets.RightFootPositionIK)
                return;

            var weights = vehicleCharacterIK.AnimationWeights;
            var offsets = vehicleCharacterIK.LimbOffsets;
            var placement = vehicleCharacterIK.FootPlacementOptions;
            var curveOptions = vehicleCharacterIK.HipsCurveOptions;

            // Base pose + offsets
            Vector3 leftFootPosition = targets.LeftFootPositionIK.position + vehicle.transform.TransformDirection(offsets.LeftFootOffset);
            Quaternion leftFootRotation = targets.LeftFootPositionIK.rotation * Quaternion.Euler(offsets.LeftFootRotationOffset);
            Vector3 rightFootPosition = targets.RightFootPositionIK.position + vehicle.transform.TransformDirection(offsets.RightFootOffset);
            Quaternion rightFootRotation = targets.RightFootPositionIK.rotation * Quaternion.Euler(offsets.RightFootRotationOffset);

            ApplyRev(vehicleCharacterIK, JUVehicleCharacterIK.RevTargetLimb.LeftFoot, ref leftFootPosition, ref leftFootRotation);
            ApplyRev(vehicleCharacterIK, JUVehicleCharacterIK.RevTargetLimb.RightFoot, ref rightFootPosition, ref rightFootRotation);

            // Foot placement
            bool isPlacingFeet = FootPlacer && weights.FootPlacement;
            float targetBlend = isPlacingFeet ? 1f - Mathf.Clamp01(vehicleSpeed / Mathf.Max(0.01f, placement.SpeedThreshold)) : 0f;
            footBlend = Mathf.Lerp(footBlend, targetBlend, Damp(placement.BlendSmoothTime, deltaTime));

            if (footBlend > 0.001f)
            {
                bool isLeftFootEnabled = EnableLeftFootPlacer && placement.EnableLeftFootPlacer;
                bool isRightFootEnabled = EnableRightFootPlacer && placement.EnableRightFootPlacer;

                ApplyFootPlacement(state: leftFoot, isLeft: true, isFootEnabled: isLeftFootEnabled, position: ref leftFootPosition, rotation: ref leftFootRotation,
                    vehicle: vehicle, placement: placement, vehicleSpeed: vehicleSpeed, deltaTime: deltaTime);
                ApplyFootPlacement(state: rightFoot, isLeft: false, isFootEnabled: isRightFootEnabled, position: ref rightFootPosition, rotation: ref rightFootRotation,
                    vehicle: vehicle, placement: placement, vehicleSpeed: vehicleSpeed, deltaTime: deltaTime);
            }
            else
            {
                leftFoot.Reset();
                rightFoot.Reset();
            }

            // Knee hints
            float leftHint = 0f;
            float rightHint = 0f;
            if (EnableHintMovement && weights.EnableHintMovement)
            {
                float speedFactor = vehicleSpeed / Mathf.Max(0.01f, weights.TurnKneeSpeedReference);
                leftHint = weights.TurnKneeAmount * Mathf.Clamp(steer, -1f, 0f) * speedFactor;
                rightHint = weights.TurnKneeAmount * Mathf.Clamp(steer, 0f, 1f) * speedFactor;
            }

            float hintSpace = offsets.KneeSpacing * weights.HintMovementWeight;
            Vector3 forwardHint = Vector3.forward * offsets.KneeForwardDistance;
            Vector3 leftHintLocalPosition = -Vector3.right * (hintSpace - leftHint) + forwardHint + offsets.LeftKneeOffset;
            Vector3 rightHintLocalPosition = Vector3.right * (hintSpace + rightHint) + forwardHint + offsets.RightKneeOffset;

            float hintWeight = weights.HintMovementWeight;
            if (curveOptions.EnableHipsCurveMovement)
            {
                hintWeight = Mathf.Lerp(hintWeight, 1f, Mathf.Abs(hipsCurve));

                leftHintLocalPosition = LimitKneeHint(hintLocalPosition: leftHintLocalPosition, footPosition: leftFootPosition, outerDirection: -vehicle.transform.right, minKneeDistance: curveOptions.MinKneeDistance,
                    upperLegBone: HumanBodyBones.LeftUpperLeg, lowerLegBone: HumanBodyBones.LeftLowerLeg, footBone: HumanBodyBones.LeftFoot);
                rightHintLocalPosition = LimitKneeHint(hintLocalPosition: rightHintLocalPosition, footPosition: rightFootPosition, outerDirection: vehicle.transform.right, minKneeDistance: curveOptions.MinKneeDistance,
                    upperLegBone: HumanBodyBones.RightUpperLeg, lowerLegBone: HumanBodyBones.RightLowerLeg, footBone: HumanBodyBones.RightFoot);
            }

            anim.SetLeftFootOn(leftFootPosition, leftFootRotation, 1, leftHintLocalPosition, hintWeight);
            anim.SetRightFootOn(rightFootPosition, rightFootRotation, 1, rightHintLocalPosition, hintWeight);
        }

        // The knee can only turn around the line between the hips and the foot, so the hint is turned outwards until the knee reaches the minimum distance.
        private Vector3 LimitKneeHint(Vector3 hintLocalPosition, Vector3 footPosition, Vector3 outerDirection, float minKneeDistance,
            HumanBodyBones upperLegBone, HumanBodyBones lowerLegBone, HumanBodyBones footBone)
        {
            Vector3 upperLegPosition = anim.GetBoneTransform(upperLegBone).position;
            Vector3 lowerLegPosition = anim.GetBoneTransform(lowerLegBone).position;
            float upperLegLength = Vector3.Distance(upperLegPosition, lowerLegPosition);
            float lowerLegLength = Vector3.Distance(lowerLegPosition, anim.GetBoneTransform(footBone).position);

            Vector3 legDirection = (footPosition - upperLegPosition).normalized;
            float legDistance = Mathf.Clamp(Vector3.Distance(upperLegPosition, footPosition), 0.01f, upperLegLength + lowerLegLength);
            float kneeAxisDistance = (upperLegLength * upperLegLength - lowerLegLength * lowerLegLength + legDistance * legDistance) / (2f * legDistance);
            float kneeTurnRadius = Mathf.Sqrt(Mathf.Max(0f, upperLegLength * upperLegLength - kneeAxisDistance * kneeAxisDistance));
            Vector3 kneeTurnCenter = upperLegPosition + legDirection * kneeAxisDistance;

            Vector3 hintOffset = transform.position + transform.rotation * hintLocalPosition - kneeTurnCenter;
            Vector3 kneeDirection = Vector3.ProjectOnPlane(hintOffset, legDirection).normalized;
            Vector3 sideDirection = Vector3.ProjectOnPlane(outerDirection, legDirection);

            float centerDistance = Vector3.Dot(kneeTurnCenter - transform.position, outerDirection);
            float maxSideDistance = kneeTurnRadius * sideDirection.magnitude;
            float kneeDistance = centerDistance + kneeTurnRadius * Vector3.Dot(kneeDirection, outerDirection);

            if (kneeDistance >= minKneeDistance || maxSideDistance < 0.001f) return hintLocalPosition;

            sideDirection.Normalize();
            Vector3 forwardDirection = Vector3.ProjectOnPlane(kneeDirection, sideDirection).normalized;
            float sideAmount = Mathf.Clamp((minKneeDistance - centerDistance) / maxSideDistance, -1f, 1f);
            Vector3 limitedDirection = sideDirection * sideAmount + forwardDirection * Mathf.Sqrt(1f - sideAmount * sideAmount);

            return Quaternion.Inverse(transform.rotation) * (kneeTurnCenter + limitedDirection * hintOffset.magnitude - transform.position);
        }

        private void ApplyFootPlacement(FootState state, bool isLeft, bool isFootEnabled, ref Vector3 position, ref Quaternion rotation,
            JUVehicle vehicle, JUVehicleCharacterIK.DrivingFootPlacementSettings placement, float vehicleSpeed, float deltaTime)
        {
            float side = isLeft ? -1f : 1f;

            Vector3 flatForward = Vector3.Cross(vehicle.transform.right, Vector3.up).normalized;
            Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward);

            Vector3 raycastOrigin = position
                + Vector3.up * placement.RaycastStartHeight
                + flatForward * (vehicleSpeed * placement.SpeedForwardRaycastFactor)
                + flatRight * (side * placement.RaycastSideOffset);

            RaycastHit hitInfo = default;
            bool hasGroundHit = isFootEnabled && Physics.Raycast(raycastOrigin, Vector3.down, out hitInfo,
                placement.RaycastStartHeight + placement.RaycastDistance, GroundLayer, QueryTriggerInteraction.Ignore);

            Vector3 targetOffset = Vector3.zero;
            Quaternion targetRotationDelta = Quaternion.identity;

            if (hasGroundHit)
            {
                Vector3 groundPosition = hitInfo.point + hitInfo.normal * placement.FootGroundOffset;

                if (placement.BlockHorizontalMovement)
                {
                    groundPosition.x = position.x;
                    groundPosition.z = position.z;
                }

                targetOffset = groundPosition - position;

                if (placement.EnableSlopeAlignment)
                {
                    Vector3 footForward = Vector3.Cross(rotation * Vector3.right, hitInfo.normal);
                    targetRotationDelta = Quaternion.LookRotation(footForward, hitInfo.normal) * Quaternion.Inverse(rotation);
                }
            }

            float moveSmoothing = Damp(hasGroundHit ? placement.AcquireSmoothTime : placement.ReleaseSmoothTime, deltaTime);
            state.Offset = Vector3.Lerp(state.Offset, targetOffset, moveSmoothing);
            state.RotationDelta = Quaternion.Slerp(state.RotationDelta, targetRotationDelta, Damp(placement.RotationSmoothTime, deltaTime));

            position += state.Offset * footBlend;
            rotation = Quaternion.Slerp(Quaternion.identity, state.RotationDelta, footBlend) * rotation;
        }

        private void SpineLeanAnimation(JUVehicle vehicle, JUVehicleCharacterIK vehicleCharacterIK, float vehicleSpeed, float deltaTime)
        {
            if (!SpineLean)
                return;

            var weights = vehicleCharacterIK.AnimationWeights;
            var curveOptions = vehicleCharacterIK.HipsCurveOptions;

            float forwardTarget = 0f;
            float sideTarget = 0f;

            if (weights.EnableForwardLean)
            {
                forwardTarget = vehicle.FinalVertical * (vehicleSpeed / Mathf.Max(0.01f, weights.ForwardLeanSpeedDivisor));
                forwardTarget = Mathf.Clamp(forwardTarget, -weights.MaxBackwardLean, weights.MaxForwardLean);
            }

            if (weights.EnableSideLean && (!curveOptions.EnableHipsCurveMovement || curveOptions.EnableSpineSideLean))
            {
                sideTarget = -vehicle.FinalHorizontal * (vehicleSpeed / Mathf.Max(0.01f, weights.SideLeanSpeedDivisor));
                sideTarget = Mathf.Clamp(sideTarget, -weights.MaxSideLean, weights.MaxSideLean);
            }

            float leanSmoothing = Damp(weights.LeanSmoothTime, deltaTime);
            forwardLean = Mathf.Lerp(forwardLean, forwardTarget, leanSmoothing);
            sideLean = Mathf.Lerp(sideLean, sideTarget, leanSmoothing);

            if (weights.EnableForwardLean || Mathf.Abs(forwardLean) > 0.001f)
            {
                Vector3 forwardAxis = GetAxis(ForwardLeanAxis, InvertForwardLean ^ weights.UseInvertedForwardLean);
                anim.SpineInclination(forwardAxis, forwardLean, weights.FrontalLeanWeight);
            }

            if (weights.EnableSideLean || Mathf.Abs(sideLean) > 0.001f)
            {
                Vector3 sideAxis = GetAxis(SidesLeanAxis, InvertSideLean ^ weights.UseInvertedSideLean);
                anim.SpineInclination(Vector3.Lerp(sideAxis, Vector3.up, weights.SideLeanTwist), sideLean, weights.SideLeanWeight);
            }
        }
        #endregion

        #region BODY INERTIA
        private void BodyInertiaSimulation()
        {
            if (!IsAnimatingDriver) return;

            JUVehicle vehicle = DriveAbility.CurrentVehicle;
            JUVehicleCharacterIK vehicleCharacterIK = DriveAbility.CurrentVehicleCharacterIK;
            if (!vehicle || !vehicle.RigidBody || !vehicleCharacterIK) return;

            var inertiaOptions = vehicleCharacterIK.BodyInertiaOptions;
            bodyInertia.Simulate(vehicle: vehicle, bodyPosition: transform.position, springFrequency: inertiaOptions.SpringFrequency, springDamping: inertiaOptions.SpringDamping);
        }

        private void SpineInertiaAnimation(JUVehicle vehicle, JUVehicleCharacterIK vehicleCharacterIK)
        {
            var inertiaOptions = vehicleCharacterIK.BodyInertiaOptions;
            if (!EnableBodyInertia || !inertiaOptions.EnableSpineLean) return;

            float forwardAngle = Mathf.Clamp(bodyInertia.Force.z * inertiaOptions.SpineForwardLeanIntensity, -inertiaOptions.MaxSpineBackwardLean, inertiaOptions.MaxSpineForwardLean);
            float sideAngle = Mathf.Clamp(bodyInertia.Force.x * inertiaOptions.SpineSideLeanIntensity, -inertiaOptions.MaxSpineSideLean, inertiaOptions.MaxSpineSideLean);

            Transform spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            spine.rotation = GetInertiaLean(vehicle.transform, forwardAngle, sideAngle) * spine.rotation;
            anim.SetBoneLocalRotation(HumanBodyBones.Spine, spine.localRotation);
        }

        private void HipsInertiaAnimation(JUVehicle vehicle, JUVehicleCharacterIK vehicleCharacterIK)
        {
            if (!EnableBodyInertia || !vehicle || !vehicleCharacterIK || TPSCharacter.IsRagdolled) return;

            var inertiaOptions = vehicleCharacterIK.BodyInertiaOptions;
            Vector3 force = bodyInertia.Force;

            if (inertiaOptions.EnableHipsLean)
            {
                float forwardAngle = Mathf.Clamp(force.z * inertiaOptions.HipsForwardLeanIntensity, -inertiaOptions.MaxHipsBackwardLean, inertiaOptions.MaxHipsForwardLean);
                float sideAngle = Mathf.Clamp(force.x * inertiaOptions.HipsSideLeanIntensity, -inertiaOptions.MaxHipsSideLean, inertiaOptions.MaxHipsSideLean);

                anim.bodyRotation = GetInertiaLean(vehicle.transform, forwardAngle, sideAngle) * anim.bodyRotation;
            }

            if (inertiaOptions.EnableHipsMovement)
            {
                float verticalDistance = Mathf.Clamp(force.y * inertiaOptions.HipsVerticalIntensity, -inertiaOptions.MaxHipsDownDistance, inertiaOptions.MaxHipsUpDistance);
                float forwardDistance = Mathf.Clamp(force.z * inertiaOptions.HipsForwardIntensity, -inertiaOptions.MaxHipsBackwardDistance, inertiaOptions.MaxHipsForwardDistance);

                anim.bodyPosition += vehicle.transform.up * verticalDistance + vehicle.transform.forward * forwardDistance;
            }
        }

        private static Quaternion GetInertiaLean(Transform vehicle, float forwardAngle, float sideAngle)
        {
            return Quaternion.AngleAxis(forwardAngle, vehicle.right) * Quaternion.AngleAxis(-sideAngle, vehicle.forward);
        }
        #endregion

        #region HIPS CURVE MOVEMENT
        private void HipsCurveAnimation(JUVehicle vehicle, JUVehicleCharacterIK vehicleCharacterIK)
        {
            if (!vehicle || !vehicleCharacterIK || TPSCharacter.IsRagdolled) return;

            var curveOptions = vehicleCharacterIK.HipsCurveOptions;
            float curveTarget = 0f;

            if (curveOptions.EnableHipsCurveMovement)
            {
                curveTarget = Mathf.Clamp(vehicle.FinalHorizontal, -1f, 1f) * Mathf.Clamp01(vehicle.ForwardSpeed / Mathf.Max(0.01f, curveOptions.SpeedReference));
            }

            hipsCurve = Mathf.Lerp(hipsCurve, curveTarget, Damp(curveOptions.SmoothTime, Time.deltaTime));

            anim.bodyRotation = GetInertiaLean(vehicle.transform, 0, curveOptions.LeanAngle * hipsCurve) * anim.bodyRotation;
            anim.bodyPosition += vehicle.transform.right * (curveOptions.SideDistance * hipsCurve) - vehicle.transform.up * (curveOptions.DownDistance * Mathf.Abs(hipsCurve));
        }
        #endregion

        #region HELPERS
        private static Vector3 GetAxis(BodyLeanInert.Axis axis, bool invert)
        {
            switch (axis)
            {
                case BodyLeanInert.Axis.X:
                    return invert ? Vector3.left : Vector3.right;
                case BodyLeanInert.Axis.Y:
                    return invert ? Vector3.down : Vector3.up;
                case BodyLeanInert.Axis.Z:
                    return invert ? Vector3.back : Vector3.forward;
            }
            return Vector3.zero;
        }

        private float ConsumeDeltaTime()
        {
            if (Time.frameCount == lastFrame)
                return 0f;

            lastFrame = Time.frameCount;
            return Mathf.Min(Time.deltaTime, 0.1f);
        }

        private static float Damp(float smoothTime, float deltaTime)
        {
            if (smoothTime <= 0.0001f) return 1f;
            return 1f - Mathf.Exp(-deltaTime / smoothTime);
        }

        private void ResetState()
        {
            footBlend = 0f;
            leftFoot.Reset();
            rightFoot.Reset();
            steer = 0f;
            forwardLean = 0f;
            sideLean = 0f;
            hipsCurve = 0f;
            revTarget = 0f;
            revHoldTimer = 0f;
            bodyInertia.Reset();
            RestoreRevPivot();
        }
        #endregion
    }
}
