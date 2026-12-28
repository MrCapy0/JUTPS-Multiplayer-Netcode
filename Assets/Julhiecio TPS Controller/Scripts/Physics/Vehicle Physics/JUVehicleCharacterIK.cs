using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JUTPS.VehicleSystem
{
    public class JUVehicleCharacterIK : MonoBehaviour
    {
        /// <summary>
        /// Stores the pilot character IK positions on the vehicle.
        /// </summary>
        [System.Serializable]
        public class IKTargetPositions
        {
            /// <summary>
            /// The character position inside the vehicle.
            /// </summary>
            public Transform CharacterPosition;

            /// <summary>
            /// The character left hand position inside the vehicle.
            /// </summary>
            public Transform LeftHandPositionIK;

            /// <summary>
            /// The character right hand position inside the vehicle.
            /// </summary>
            public Transform RightHandPositionIK;

            /// <summary>
            /// The character left foot position inside the vehicle.
            /// </summary>
            public Transform LeftFootPositionIK;

            /// <summary>
            /// The character right foot position inside the vehicle.
            /// </summary>
            public Transform RightFootPositionIK;

            [Tooltip("Rotated by the rev, like the throttle grip. IK targets inside it follow it.")]
            public Transform RevPivotRotation;
        }

        public enum RevTargetLimb
        {
            RightHand,
            LeftHand,
            RightFoot,
            LeftFoot
        }

        /// <summary>
        /// Stores drive character humanoid animation settings.
        /// </summary>
        [System.Serializable]
        public class DrivingProceduralAnimationWeights
        {
            [Header("Enabled Animations (per vehicle)")]
            public bool EnableHandIK;
            public bool EnableFootIK;
            public bool EnableHeadLook;
            [Tooltip("Knees move outwards when steering.")]
            public bool EnableHintMovement;
            public bool EnableForwardLean;
            public bool EnableSideLean;
            /// <summary>
            /// Use foot placement.
            /// </summary>
            [Tooltip("Also needs Foot Placer enabled on the character.")]
            public bool FootPlacement;

            [Header("Weights")]
            /// <summary>
            /// The spine inclination on high speeds.
            /// </summary>
            [Min(0)] public float FrontalLeanWeight;

            /// <summary>
            /// The spine inclination on curves.
            /// </summary>
            [Min(0)] public float SideLeanWeight;

            /// <summary>
            /// The influence to head look direction to the vehicle steering direction.
            /// </summary>
            [Min(0)] public float LookAtDirectionWeight;

            /// <summary>
            /// The hint movement influence .
            /// </summary>
            [Min(0)] public float HintMovementWeight;

            [Header("General")]
            [Tooltip("Speed where the speed effects reach their maximum.")]
            [Min(0.01f)] public float SpeedReference;
            [Tooltip("0 means instant.")]
            [Min(0)] public float SteeringSmoothTime;

            [Header("Spine Lean")]
            [Min(0)] public float LeanSmoothTime;
            [Min(0)] public float MaxForwardLean;
            [Min(0)] public float MaxBackwardLean;
            [Min(0)] public float MaxSideLean;
            [Tooltip("Higher values lean less at the same speed.")]
            [Min(0.01f)] public float ForwardLeanSpeedDivisor;
            [Tooltip("Higher values lean less at the same speed.")]
            [Min(0.01f)] public float SideLeanSpeedDivisor;
            [Tooltip("0 tilts the spine to the sides, 1 twists it.")]
            [Range(0, 1)] public float SideLeanTwist;
            [Tooltip("Combined with Invert Forward Lean of the character.")]
            [UnityEngine.Serialization.FormerlySerializedAs("InvertForwardLean")]
            public bool UseInvertedForwardLean;
            [Tooltip("Combined with Invert Side Lean of the character.")]
            [UnityEngine.Serialization.FormerlySerializedAs("InvertSideLean")]
            public bool UseInvertedSideLean;

            [Header("Head Look")]
            public float HeadLookDistance;
            public float HeadLookHeight;
            public float HeadLookSteerAmount;

            [Header("Knee Turn Movement")]
            public float TurnKneeAmount;
            [Min(0.01f)] public float TurnKneeSpeedReference;

            /// <summary>
            /// Create a class that contains all character IK settings to drive a <see cref="JUVehicle"/>.
            /// </summary>
            public DrivingProceduralAnimationWeights()
            {
                EnableHandIK = true;
                EnableFootIK = true;
                EnableHeadLook = true;
                EnableHintMovement = true;
                EnableForwardLean = true;
                EnableSideLean = true;
                FootPlacement = false;

                FrontalLeanWeight = 1;
                SideLeanWeight = 1;
                LookAtDirectionWeight = 1;
                HintMovementWeight = 1;

                SpeedReference = 15f;
                SteeringSmoothTime = 0.12f;

                LeanSmoothTime = 0.15f;
                MaxForwardLean = 15f;
                MaxBackwardLean = 15f;
                MaxSideLean = 15f;
                ForwardLeanSpeedDivisor = 4f;
                SideLeanSpeedDivisor = 5f;
                SideLeanTwist = 0f;

                HeadLookDistance = 10f;
                HeadLookHeight = 0.6f;
                HeadLookSteerAmount = 8f;

                TurnKneeAmount = 6f;
                TurnKneeSpeedReference = 20f;
            }
        }

        [System.Serializable]
        public class DrivingLimbOffsets
        {
            [Header("Feet")]
            public Vector3 LeftFootOffset;
            public Vector3 RightFootOffset;
            public Vector3 LeftFootRotationOffset;
            public Vector3 RightFootRotationOffset;

            [Header("Knees")]
            [Tooltip("Sideways distance of the knee hints.")]
            public float KneeSpacing;
            public float KneeForwardDistance;
            [Tooltip("In the character local space.")]
            public Vector3 LeftKneeOffset;
            [Tooltip("In the character local space.")]
            public Vector3 RightKneeOffset;

            [Header("Hands")]
            public Vector3 LeftHandOffset;
            public Vector3 RightHandOffset;
            public Vector3 LeftHandRotationOffset;
            public Vector3 RightHandRotationOffset;

            public DrivingLimbOffsets()
            {
                KneeSpacing = 3f;
                KneeForwardDistance = 10f;
            }
        }

        [System.Serializable]
        public class DrivingFootPlacementSettings
        {
            [Header("Enabled Feet")]
            public bool EnableLeftFootPlacer;
            public bool EnableRightFootPlacer;

            [Header("Raycast")]
            [Tooltip("Height above the foot target.")]
            public float RaycastStartHeight;
            [Tooltip("Added to the start height.")]
            [Min(0)] public float RaycastDistance;
            [Tooltip("Each foot moves to its own side.")]
            public float RaycastSideOffset;
            [Tooltip("Moves the raycast forward with the speed.")]
            public float SpeedForwardRaycastFactor;

            [Header("Placement")]
            [Tooltip("Along the ground normal.")]
            public float FootGroundOffset;
            [Tooltip("The foot only moves up and down.")]
            [UnityEngine.Serialization.FormerlySerializedAs("KeepHorizontalPosition")]
            public bool BlockHorizontalMovement;
            [UnityEngine.Serialization.FormerlySerializedAs("AlignToSlope")]
            public bool EnableSlopeAlignment;
            [Tooltip("Above this speed the feet go back to the vehicle.")]
            [Min(0.01f)] public float SpeedThreshold;

            [Header("Smoothing")]
            [Tooltip("Time to reach the ground.")]
            [Min(0)] public float AcquireSmoothTime;
            [Tooltip("Time to go back to the vehicle.")]
            [Min(0)] public float ReleaseSmoothTime;
            [Min(0)] public float RotationSmoothTime;
            [Min(0)] public float BlendSmoothTime;

            public DrivingFootPlacementSettings()
            {
                EnableLeftFootPlacer = true;
                EnableRightFootPlacer = true;

                RaycastStartHeight = 0f;
                RaycastDistance = 0.8f;
                RaycastSideOffset = 0.2f;
                SpeedForwardRaycastFactor = 0.2f;

                FootGroundOffset = 0.15f;
                BlockHorizontalMovement = false;
                EnableSlopeAlignment = true;
                SpeedThreshold = 5f;

                AcquireSmoothTime = 0.06f;
                ReleaseSmoothTime = 0.25f;
                RotationSmoothTime = 0.1f;
                BlendSmoothTime = 0.15f;
            }
        }

        [System.Serializable]
        public class DrivingRevSettings
        {
            [Tooltip("Only needed when the target is not inside the Rev Pivot Rotation.")]
            public RevTargetLimb Target;
            [Tooltip("In the Rev Pivot Rotation local space.")]
            public Vector3 PivotAxis;
            [Tooltip("A negative value inverts it.")]
            public float MaxAngle;
            [Tooltip("Also rotates a target that is not inside the pivot.")]
            [UnityEngine.Serialization.FormerlySerializedAs("RotateTargetOrientation")]
            public bool EnableTargetRotation;
            [Min(0)] public float ResponseTime;
            [Min(0)] public float ReleaseTime;

            public DrivingRevSettings()
            {
                Target = RevTargetLimb.RightHand;
                PivotAxis = Vector3.right;
                MaxAngle = 35f;
                EnableTargetRotation = true;
                ResponseTime = 0.06f;
                ReleaseTime = 0.15f;
            }
        }

        [System.Serializable]
        public class DrivingBodyInertiaSettings
        {
            public bool EnableSpineLean;
            public bool EnableHipsLean;
            public bool EnableHipsMovement;

            [Header("Spring")]
            [Tooltip("Bounces per second. Higher values follow the vehicle faster.")]
            [Min(0.1f)] public float SpringFrequency;
            [Tooltip("At 1 the body does not bounce.")]
            [Range(0, 1)] public float SpringDamping;

            [Header("Spine Lean")]
            [Tooltip("Degrees for each m/s² of acceleration.")]
            [Min(0)] public float SpineForwardLeanIntensity;
            [Tooltip("Degrees for each m/s² of acceleration.")]
            [Min(0)] public float SpineSideLeanIntensity;
            [Range(0, 60)] public float MaxSpineForwardLean;
            [Range(0, 60)] public float MaxSpineBackwardLean;
            [Range(0, 60)] public float MaxSpineSideLean;

            [Header("Hips Lean")]
            [Tooltip("Degrees for each m/s² of acceleration.")]
            [Min(0)] public float HipsForwardLeanIntensity;
            [Tooltip("Degrees for each m/s² of acceleration.")]
            [Min(0)] public float HipsSideLeanIntensity;
            [Range(0, 60)] public float MaxHipsForwardLean;
            [Range(0, 60)] public float MaxHipsBackwardLean;
            [Range(0, 60)] public float MaxHipsSideLean;

            [Header("Hips Movement")]
            [Tooltip("Meters for each m/s² of acceleration.")]
            [Min(0)] public float HipsVerticalIntensity;
            [Tooltip("Meters for each m/s² of acceleration.")]
            [Min(0)] public float HipsForwardIntensity;
            [Min(0)] public float MaxHipsUpDistance;
            [Min(0)] public float MaxHipsDownDistance;
            [Min(0)] public float MaxHipsForwardDistance;
            [Min(0)] public float MaxHipsBackwardDistance;

            public DrivingBodyInertiaSettings()
            {
                EnableSpineLean = true;
                EnableHipsLean = true;
                EnableHipsMovement = true;

                SpringFrequency = 2.5f;
                SpringDamping = 0.5f;

                SpineForwardLeanIntensity = 0.8f;
                SpineSideLeanIntensity = 0.8f;
                MaxSpineForwardLean = 12f;
                MaxSpineBackwardLean = 10f;
                MaxSpineSideLean = 10f;

                HipsForwardLeanIntensity = 0.4f;
                HipsSideLeanIntensity = 0.4f;
                MaxHipsForwardLean = 6f;
                MaxHipsBackwardLean = 6f;
                MaxHipsSideLean = 6f;

                HipsVerticalIntensity = 0.006f;
                HipsForwardIntensity = 0.006f;
                MaxHipsUpDistance = 0.1f;
                MaxHipsDownDistance = 0.04f;
                MaxHipsForwardDistance = 0.06f;
                MaxHipsBackwardDistance = 0.08f;
            }
        }

        [System.Serializable]
        public class DrivingHipsCurveSettings
        {
            [Tooltip("The driver moves the hips to the inner side of the curve, like a motorcycle racer.")]
            public bool EnableHipsCurveMovement;
            [Tooltip("When disabled, the hips movement replaces the side lean of the spine.")]
            public bool EnableSpineSideLean;

            [Min(0)] public float SideDistance;
            [Min(0)] public float DownDistance;
            [Tooltip("Tilts the whole body to the inner side of the curve.")]
            [Range(0, 45)] public float LeanAngle;
            [Tooltip("The knees stay at least this far from the middle of the vehicle, so they do not go inside it.")]
            [Min(0)] public float MinKneeDistance;
            [Tooltip("Speed where the movement reaches its maximum.")]
            [Min(0.01f)] public float SpeedReference;
            [Min(0)] public float SmoothTime;

            public DrivingHipsCurveSettings()
            {
                EnableHipsCurveMovement = false;
                EnableSpineSideLean = false;

                SideDistance = 0.18f;
                DownDistance = 0.04f;
                LeanAngle = 10f;
                MinKneeDistance = 0.22f;
                SpeedReference = 15f;
                SmoothTime = 0.2f;
            }
        }

        [System.Serializable]
        public class DrivingFirstPersonCameraSettings
        {
            [Tooltip("When empty, the camera stays on the driver head.")]
            public Transform CameraPosition;
            [Tooltip("Only used with a Camera Position.")]
            [Range(1, 179)] public float FieldOfView;
            [Tooltip("Adds the driver head movement to the Camera Position.")]
            public bool EnableHeadFollow;

            [Header("Free Look")]
            public bool EnableFreeLook;
            [Range(0, 180)] public float MaxHorizontalAngle;
            [Range(0, 89)] public float MaxUpAngle;
            [Range(0, 89)] public float MaxDownAngle;
            [Tooltip("Seconds the camera takes to follow the look input. 0 means instant.")]
            [Min(0)] public float LookSmoothTime;
            [Tooltip("Seconds without look input before looking forward again.")]
            [Min(0)] public float ReturnDelay;
            [Min(0)] public float ReturnSpeed;

            public DrivingFirstPersonCameraSettings()
            {
                FieldOfView = 70f;
                EnableHeadFollow = false;

                EnableFreeLook = true;
                MaxHorizontalAngle = 100f;
                MaxUpAngle = 30f;
                MaxDownAngle = 40f;
                LookSmoothTime = 0.1f;
                ReturnDelay = 2f;
                ReturnSpeed = 4f;
            }
        }

        /// <summary>
        /// The position to exit from the vehicle.
        /// </summary>
        [Header("Vehicle Locomotion Settings")]
        public Vector3 CharacterExitingPosition;

        /// <summary>
        /// The IK position to the humanoid character that will control the vehicle.
        /// </summary>
        [Header("Driver Inverse Kinematics")]
        public IKTargetPositions InverseKinematicTargetPositions;

        /// <summary>
        /// The humanoid pilot character animations.
        /// </summary>
        [Header("Driver Procedural Animation Weights")]
        public DrivingProceduralAnimationWeights AnimationWeights;

        [Header("Driver Limb Offsets")]
        public DrivingLimbOffsets LimbOffsets;

        [Header("Driver Foot Placement")]
        public DrivingFootPlacementSettings FootPlacementOptions;

        [Header("Driver Rev Animation")]
        public DrivingRevSettings RevOptions;

        [Header("Driver Body Inertia")]
        public DrivingBodyInertiaSettings BodyInertiaOptions;

        [Header("Driver Hips Curve Movement")]
        public DrivingHipsCurveSettings HipsCurveOptions;

        [Header("Driver First Person Camera")]
        public DrivingFirstPersonCameraSettings FirstPersonCameraOptions;

        /// <summary>
        /// Create an instance of the <seealso cref="JUVehicleCharacterIK"/> component.
        /// </summary>
        public JUVehicleCharacterIK()
        {
            CharacterExitingPosition = Vector3.left;
            InverseKinematicTargetPositions = new IKTargetPositions();
            AnimationWeights = new DrivingProceduralAnimationWeights();
            LimbOffsets = new DrivingLimbOffsets();
            FootPlacementOptions = new DrivingFootPlacementSettings();
            RevOptions = new DrivingRevSettings();
            BodyInertiaOptions = new DrivingBodyInertiaSettings();
            HipsCurveOptions = new DrivingHipsCurveSettings();
            FirstPersonCameraOptions = new DrivingFirstPersonCameraSettings();
        }

        private void OnDrawGizmos()
        {
            JUVehicle.VehicleGizmo.DrawVector3Position(CharacterExitingPosition, transform, "Exit Position", Color.green);

            Transform revPivot = InverseKinematicTargetPositions != null ? InverseKinematicTargetPositions.RevPivotRotation : null;
            if (revPivot && RevOptions != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(revPivot.position, 0.02f);
                Gizmos.DrawRay(revPivot.position, revPivot.TransformDirection(RevOptions.PivotAxis.normalized) * 0.15f);
            }

            Transform cameraPosition = FirstPersonCameraOptions != null ? FirstPersonCameraOptions.CameraPosition : null;
            if (cameraPosition)
            {
                Gizmos.color = Color.white;
                Gizmos.matrix = Matrix4x4.TRS(cameraPosition.position, cameraPosition.rotation, Vector3.one);
                Gizmos.DrawWireSphere(Vector3.zero, 0.02f);
                Gizmos.DrawFrustum(Vector3.zero, FirstPersonCameraOptions.FieldOfView, 0.3f, 0.03f, 16f / 9f);
                Gizmos.matrix = Matrix4x4.identity;
            }
        }

        /// <summary>
        /// Return the character exit position from the <see cref="JUVehicle"/>.
        /// </summary>
        /// <param name="groundLayer"></param>
        /// <returns></returns>
        public Vector3 GetExitPosition(LayerMask groundLayer)
        {
            Vector3 exitPosition = CharacterExitingPosition;
            Vector3 oppositeExitPosition = CharacterExitingPosition;
            oppositeExitPosition.x = -CharacterExitingPosition.x;

            Vector3 raycastOriginPosition = transform.position + transform.forward * CharacterExitingPosition.z + transform.up * CharacterExitingPosition.y;

            bool exitPositionAvaliable = !Physics.Raycast(raycastOriginPosition, -transform.right, Mathf.Abs(CharacterExitingPosition.x), groundLayer);
            bool oppositeExitPositionAvaliable = !Physics.Raycast(raycastOriginPosition, transform.right, Mathf.Abs(CharacterExitingPosition.x), groundLayer);

            Vector3 finalExitPosition = Vector3.zero;

            if (exitPositionAvaliable) finalExitPosition = exitPosition;
            if (oppositeExitPositionAvaliable && !exitPositionAvaliable) finalExitPosition = oppositeExitPosition;
            if (!oppositeExitPositionAvaliable && !exitPositionAvaliable) finalExitPosition = Vector3.zero;

            if (finalExitPosition != Vector3.zero)
                return transform.TransformPoint(finalExitPosition);

            return Vector3.zero;
        }
    }
}
