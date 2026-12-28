using UnityEngine;

namespace JUTPS.VehicleSystem
{
    // Needs to run after most scripts.
    [AddComponentMenu("JU TPS/Vehicle System/Motorcycle Visual Suspension")]
    [DefaultExecutionOrder(100)]
    public class VisualSuspensionController : MonoBehaviour
    {
        public enum AxisDirection { Forward, Up, Right }
        public enum LocalAxis { X, Y, Z }

        public enum TravelProjectionMode
        {
            // Follows the height of the collider.
            MatchColliderHeight,
            // Moves only along the fork axis.
            Orthogonal
        }

        public enum ForkPartMode
        {
            StretchToWheel,
            FollowWheel,
            None,
            // For rear pieces like the swingarm, only looks at the wheel.
            LookAtOnly
        }

        public enum ForkPartOrientation
        {
            None,
            LookAtWheel,
            AlignToForkAxis
        }

        [Header("Fork Axis")]
        [Tooltip("Usually the handlebar. Not needed on Look At Only.")]
        public Transform ForkAxisReference;
        public AxisDirection ForkAxisDirection = AxisDirection.Forward;

        [Header("Wheel")]
        public Transform WheelVisual;
        public WheelCollider WheelColliderSource;
        [Tooltip("Enable it on only one component per wheel.")]
        [UnityEngine.Serialization.FormerlySerializedAs("MoveWheelVisual")]
        public bool EnableWheelMovement = true;
        [Tooltip("Positive moves the wheel up the fork.")]
        public float WheelAxisOffset = 0f;
        public TravelProjectionMode TravelProjection = TravelProjectionMode.MatchColliderHeight;

        [Header("Wheel Lock")]
        [Tooltip("The wheel only slides along the fork axis.")]
        [UnityEngine.Serialization.FormerlySerializedAs("LockWheelToAxis")]
        public bool EnableWheelAxisLock = true;
        [UnityEngine.Serialization.FormerlySerializedAs("LimitWheelTravel")]
        public bool EnableWheelTravelLimit = false;
        public float MaxCompression = 0.15f;
        public float MaxExtension = 0.1f;
        [Tooltip("0 means no smoothing.")]
        public float WheelTravelSmoothTime = 0f;

        [Header("Fork Part")]
        [Tooltip("Empty uses this object.")]
        public Transform ForkPart;
        public ForkPartMode PartMode = ForkPartMode.StretchToWheel;
        [Tooltip("Local axis of the piece that points along the fork.")]
        public LocalAxis PartLocalAxis = LocalAxis.Z;

        [Header("Fork Part Orientation")]
        public ForkPartOrientation Orientation = ForkPartOrientation.LookAtWheel;
        [UnityEngine.Serialization.FormerlySerializedAs("FlipAimDirection")]
        public bool UseInvertedAim = false;
        [Tooltip("Look At Wheel only.")]
        public float AimHeightOffset = 0f;
        [Tooltip("Rotates only on the parent forward/up plane, the parent X axis must be the lateral one.")]
        [UnityEngine.Serialization.FormerlySerializedAs("ConstrainToParentPlane")]
        public bool UseParentPlaneConstraint = true;
        [Tooltip("Applied after aiming. Also used by Look At Only.")]
        public Vector3 AngleOffset = Vector3.zero;

        [Header("Fork Part Stretch (StretchToWheel)")]
        [Tooltip("Moves the stretch end along the fork axis.")]
        public float StretchEndOffset = 0f;
        [UnityEngine.Serialization.FormerlySerializedAs("ClampStretch")]
        public bool EnableStretchClamp = false;
        public float MinStretchRatio = 0.5f;
        public float MaxStretchRatio = 1.5f;

        [Header("Fork Part Follow (FollowWheel)")]
        [Tooltip("Positive is up the fork.")]
        public float FollowOffset = 0f;

        [Header("Fork Part Lock")]
        [Tooltip("The piece pivot only slides along the fork axis.")]
        [UnityEngine.Serialization.FormerlySerializedAs("LockPartToAxis")]
        public bool EnablePartAxisLock = false;

        private Vector3 ColliderRestLocalPosition;
        private Vector3 WheelRestLocalPosition;
        private Vector3 PartRestLocalPosition;
        private Vector3 PartRestScale;
        private float PartRestLength = 1f;
        private float WheelTravel;
        private float WheelTravelVelocity;
        private bool HasRestPose;

        private Transform Part => ForkPart != null ? ForkPart : transform;

        private void Start()
        {
            SetupSuspension();
        }

        private void OnValidate()
        {
            MaxCompression = Mathf.Max(0f, MaxCompression);
            MaxExtension = Mathf.Max(0f, MaxExtension);
            WheelTravelSmoothTime = Mathf.Max(0f, WheelTravelSmoothTime);
            MinStretchRatio = Mathf.Max(0.001f, MinStretchRatio);

            if (MaxStretchRatio < MinStretchRatio)
            {
                MaxStretchRatio = MinStretchRatio;
            }
        }

        private void LateUpdate()
        {
            if (PartMode == ForkPartMode.LookAtOnly)
            {
                if (WheelVisual != null)
                {
                    ApplyLookAtOnly(Part);
                }
                return;
            }

            if (!HasRestPose) return;

            if (EnableWheelMovement)
            {
                UpdateWheel();
            }
            UpdatePart();
        }

        #region SETUP
        private void SetupSuspension()
        {
            if (!HasRequiredReferences())
            {
                enabled = false;
                return;
            }

            if (PartMode == ForkPartMode.LookAtOnly) return;

            if (EnableWheelMovement && WheelColliderSource == null)
            {
                Debug.LogWarning("Visual Suspension Controller: Enable Wheel Movement needs a Wheel Collider Source, the wheel movement was disabled.", this);
                EnableWheelMovement = false;
            }

            CaptureRestPose();
        }

        private bool HasRequiredReferences()
        {
            if (PartMode == ForkPartMode.LookAtOnly)
            {
                if (WheelVisual == null)
                {
                    Debug.LogWarning("Visual Suspension Controller: Wheel Visual is required, the component was disabled.", this);
                    return false;
                }
                return true;
            }

            if (ForkAxisReference == null || WheelVisual == null)
            {
                Debug.LogWarning("Visual Suspension Controller: Fork Axis Reference and Wheel Visual are required, the component was disabled.", this);
                return false;
            }
            return true;
        }

        [ContextMenu("Capture Rest Pose")]
        public void CaptureRestPose()
        {
            if (ForkAxisReference == null || WheelVisual == null) return;

            if (WheelColliderSource != null)
            {
                WheelColliderSource.GetWorldPose(out Vector3 colliderPosition, out _);
                ColliderRestLocalPosition = WheelColliderSource.transform.InverseTransformPoint(colliderPosition);
            }

            WheelRestLocalPosition = ForkAxisReference.InverseTransformPoint(WheelVisual.position);
            PartRestLocalPosition = ForkAxisReference.InverseTransformPoint(Part.position);
            PartRestScale = Part.localScale;

            WheelTravel = 0f;
            WheelTravelVelocity = 0f;

            Vector3 forkUp = GetForkUp(GetBodyUp());
            PartRestLength = Mathf.Max(MeasurePartLength(Part, WheelVisual.position, forkUp), 0.0001f);

            HasRestPose = true;
        }
        #endregion

        #region WHEEL
        private void UpdateWheel()
        {
            if (WheelColliderSource == null) return;

            Transform colliderTransform = WheelColliderSource.transform;
            Vector3 bodyUp = colliderTransform.up;
            Vector3 forkUp = GetForkUp(bodyUp);
            Vector3 wheelOrigin = ForkAxisReference.TransformPoint(WheelRestLocalPosition);

            WheelColliderSource.GetWorldPose(out Vector3 colliderPosition, out _);
            Vector3 colliderLocalPosition = colliderTransform.InverseTransformPoint(colliderPosition);
            Vector3 colliderMovement = colliderTransform.TransformVector(colliderLocalPosition - ColliderRestLocalPosition);

            if (EnableWheelAxisLock)
            {
                float targetTravel = ComputeTravel(colliderMovement, forkUp, bodyUp);
                if (EnableWheelTravelLimit)
                {
                    targetTravel = Mathf.Clamp(targetTravel, -MaxExtension, MaxCompression);
                }

                if (WheelTravelSmoothTime > 0f)
                {
                    WheelTravel = Mathf.SmoothDamp(WheelTravel, targetTravel, ref WheelTravelVelocity, WheelTravelSmoothTime);
                }
                else
                {
                    WheelTravel = targetTravel;
                }

                WheelVisual.position = wheelOrigin + forkUp * (WheelTravel + WheelAxisOffset);
            }
            else
            {
                WheelVisual.position = wheelOrigin + colliderMovement + forkUp * WheelAxisOffset;
            }
        }

        private float ComputeTravel(Vector3 colliderMovement, Vector3 forkUp, Vector3 bodyUp)
        {
            if (TravelProjection == TravelProjectionMode.MatchColliderHeight)
            {
                float forkRise = Vector3.Dot(forkUp, bodyUp);
                if (forkRise > 0.05f) return Vector3.Dot(colliderMovement, bodyUp) / forkRise;
            }
            return Vector3.Dot(colliderMovement, forkUp);
        }
        #endregion

        #region FORK PART
        private void UpdatePart()
        {
            Transform part = Part;
            Vector3 wheelPosition = WheelVisual.position;
            Vector3 forkUp = GetForkUp(GetBodyUp());

            ApplyOrientation(part, wheelPosition, forkUp);

            switch (PartMode)
            {
                case ForkPartMode.StretchToWheel:
                    ApplyStretch(part, wheelPosition, forkUp);
                    break;
                case ForkPartMode.FollowWheel:
                    part.position = wheelPosition + forkUp * FollowOffset;
                    break;
            }

            if (EnablePartAxisLock)
            {
                Vector3 partOrigin = ForkAxisReference.TransformPoint(PartRestLocalPosition);
                part.position = ProjectOnLine(part.position, partOrigin, forkUp);
            }
        }

        private void ApplyOrientation(Transform part, Vector3 wheelPosition, Vector3 forkUp)
        {
            if (Orientation == ForkPartOrientation.None) return;

            Vector3 aimDirection;
            if (Orientation == ForkPartOrientation.AlignToForkAxis)
            {
                aimDirection = forkUp;
            }
            else
            {
                aimDirection = part.position - wheelPosition - part.up * AimHeightOffset;
            }

            if (UseInvertedAim)
            {
                aimDirection = -aimDirection;
            }

            AimPart(part, aimDirection);
        }

        private void ApplyLookAtOnly(Transform part)
        {
            Vector3 aimDirection = WheelVisual.position - part.position;
            if (UseInvertedAim)
            {
                aimDirection = -aimDirection;
            }

            AimPart(part, aimDirection);
        }

        private void AimPart(Transform part, Vector3 aimDirection)
        {
            Transform parent = part.parent;
            Vector3 upDirection = parent != null ? parent.up : Vector3.up;

            if (UseParentPlaneConstraint)
            {
                Vector3 lateralDirection = parent != null ? parent.right : Vector3.right;
                aimDirection = Vector3.ProjectOnPlane(aimDirection, lateralDirection);
            }

            if (aimDirection.sqrMagnitude < 0.000001f) return;

            Quaternion lookRotation = Quaternion.LookRotation(aimDirection, upDirection);
            part.rotation = lookRotation * Quaternion.FromToRotation(GetLocalAxisVector(PartLocalAxis), Vector3.forward) * Quaternion.Euler(AngleOffset);
        }

        private void ApplyStretch(Transform part, Vector3 wheelPosition, Vector3 forkUp)
        {
            float stretchRatio = MeasurePartLength(part, wheelPosition, forkUp) / PartRestLength;
            if (EnableStretchClamp)
            {
                stretchRatio = Mathf.Clamp(stretchRatio, MinStretchRatio, MaxStretchRatio);
            }

            int axisIndex = (int)PartLocalAxis;
            Vector3 partScale = part.localScale;
            partScale[axisIndex] = PartRestScale[axisIndex] * stretchRatio;
            part.localScale = partScale;
        }

        private float MeasurePartLength(Transform part, Vector3 wheelPosition, Vector3 forkUp)
        {
            Vector3 stretchEnd = wheelPosition + forkUp * StretchEndOffset;
            Vector3 endToPivot = part.position - stretchEnd;

            bool isMeasuredOnAxis = EnablePartAxisLock || Orientation == ForkPartOrientation.AlignToForkAxis;
            return isMeasuredOnAxis ? Mathf.Abs(Vector3.Dot(endToPivot, forkUp)) : endToPivot.magnitude;
        }
        #endregion

        #region HELPERS
        private Vector3 GetForkUp(Vector3 bodyUp)
        {
            Vector3 forkAxis;
            switch (ForkAxisDirection)
            {
                case AxisDirection.Up:
                    forkAxis = ForkAxisReference.up;
                    break;
                case AxisDirection.Right:
                    forkAxis = ForkAxisReference.right;
                    break;
                default:
                    forkAxis = ForkAxisReference.forward;
                    break;
            }
            return Vector3.Dot(forkAxis, bodyUp) < 0f ? -forkAxis : forkAxis;
        }

        private Vector3 GetBodyUp()
        {
            if (WheelColliderSource != null) return WheelColliderSource.transform.up;

            Transform parent = Part.parent;
            return parent != null ? parent.up : Vector3.up;
        }

        private static Vector3 GetLocalAxisVector(LocalAxis axis)
        {
            switch (axis)
            {
                case LocalAxis.X:
                    return Vector3.right;
                case LocalAxis.Y:
                    return Vector3.up;
                default:
                    return Vector3.forward;
            }
        }

        private static Vector3 ProjectOnLine(Vector3 point, Vector3 lineOrigin, Vector3 lineDirection)
        {
            return lineOrigin + lineDirection * Vector3.Dot(point - lineOrigin, lineDirection);
        }
        #endregion

        #region GIZMOS
        private void OnDrawGizmosSelected()
        {
            if (WheelVisual == null) return;

            if (PartMode == ForkPartMode.LookAtOnly)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(Part.position, WheelVisual.position);
                Gizmos.DrawSphere(WheelVisual.position, 0.02f);
                return;
            }

            if (ForkAxisReference == null) return;

            Vector3 forkUp = GetForkUp(GetBodyUp());
            Vector3 wheelOrigin = (Application.isPlaying && HasRestPose)
                ? ForkAxisReference.TransformPoint(WheelRestLocalPosition)
                : WheelVisual.position;

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(wheelOrigin - forkUp * 0.5f, wheelOrigin + forkUp * 0.5f);

            if (EnableWheelTravelLimit)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(wheelOrigin + forkUp * MaxCompression, 0.025f);
                Gizmos.DrawWireSphere(wheelOrigin - forkUp * MaxExtension, 0.025f);
            }

            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(WheelVisual.position, 0.02f);
            Gizmos.color = Color.white;
            Gizmos.DrawLine(WheelVisual.position, Part.position);
        }
        #endregion
    }
}
