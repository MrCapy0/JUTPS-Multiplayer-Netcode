using UnityEngine;
using JUTPSEditor.JUHeader;

namespace JUTPS.VehicleSystem
{
    [AddComponentMenu("JU TPS/Vehicle System/Motorcycle Suspension")]
    public class MotorcycleSuspensionScaler : MonoBehaviour
    {
        public enum AxisSource { Forward, Up, Right }

        [JUHeader("Target")]
        public Transform WheelTarget;

        [JUHeader("Scaling/Stretching Suspension")]
        [Space(10)]
        public bool Scale = true;
        public float LenghtOffset;
        public float MaxDistance;

        [JUHeader("Suspension Direction Options")]
        [Space(10)]
        public bool LookAt = true;
        public bool InvertLookAt;
        public float HeightOffset;

        [JUHeader("Fix Wheel VISUAL Position")]
        [Space(10)]
        public WheelCollider WheelColliderTarget;
        public Transform HandleBarForwardDirection;

        public float Offset = 0.1f;
        public bool MoveSuspension;
        public float SuspensionOfsset;
        public float Lenght;
        [UnityEngine.Serialization.FormerlySerializedAs("InvertForward")]
        public bool UseInvertedForward;

        [JUHeader("Axis Lock (uses Handle Bar Forward Direction)")]
        [Space(10)]
        [Tooltip("Local axis of the Handle Bar used as the fork axis.")]
        public AxisSource Axis = AxisSource.Forward;
        [Tooltip("The wheel only slides along the axis.")]
        [UnityEngine.Serialization.FormerlySerializedAs("LockWheelToAxis")]
        public bool EnableWheelAxisLock;
        [Tooltip("The suspension pivot only slides along the axis.")]
        [UnityEngine.Serialization.FormerlySerializedAs("LockSuspensionToAxis")]
        public bool EnableSuspensionAxisLock;
        [Tooltip("The suspension follows the axis instead of looking at the wheel.")]
        [UnityEngine.Serialization.FormerlySerializedAs("AlignSuspensionToAxis")]
        public bool EnableSuspensionAxisAlignment;
        [UnityEngine.Serialization.FormerlySerializedAs("ClampWheelTravel")]
        public bool EnableWheelTravelLimit;
        public float MinTravel = -0.3f;
        public float MaxTravel = 0.3f;

        private Vector3 WheelOriginLocalPosition;
        private Vector3 SuspensionOriginLocalPosition;
        private bool HasCapturedOrigins;

        private void Start()
        {
            CaptureAxisOrigins();
        }

        private void OnValidate()
        {
            if (MaxTravel < MinTravel)
            {
                MaxTravel = MinTravel;
            }
        }

        private void LateUpdate()
        {
            if (WheelTarget == null) return;

            if (!HasCapturedOrigins)
            {
                CaptureAxisOrigins();
            }

            UpdateWheelPosition();
            UpdateSuspensionRotation();
            UpdateSuspensionScale();
            UpdateSuspensionPosition();
        }

        [ContextMenu("Capture Axis Origins")]
        public void CaptureAxisOrigins()
        {
            if (HandleBarForwardDirection == null || WheelTarget == null) return;

            WheelOriginLocalPosition = HandleBarForwardDirection.InverseTransformPoint(WheelTarget.position);
            SuspensionOriginLocalPosition = HandleBarForwardDirection.InverseTransformPoint(transform.position);
            HasCapturedOrigins = true;
        }

        #region WHEEL
        private void UpdateWheelPosition()
        {
            bool hasHandleBar = HandleBarForwardDirection != null;
            Vector3 wheelPosition = WheelTarget.position;

            if (WheelColliderTarget != null && hasHandleBar)
            {
                Vector3 forward = HandleBarForwardDirection.forward;
                float handleBarDistance = Vector3.Distance(HandleBarForwardDirection.position, WheelTarget.position);

                WheelColliderTarget.GetWorldPose(out Vector3 colliderPosition, out _);

                if (MoveSuspension)
                {
                    wheelPosition = colliderPosition - forward * (handleBarDistance * Lenght) + forward * Offset;
                }
                else
                {
                    wheelPosition = colliderPosition - forward * Offset * transform.localScale.z + forward * Offset;
                }
            }

            if (EnableWheelAxisLock && hasHandleBar && HasCapturedOrigins)
            {
                wheelPosition = ProjectOnAxis(wheelPosition, WheelOriginLocalPosition, EnableWheelTravelLimit);
            }

            WheelTarget.position = wheelPosition;
        }
        #endregion

        #region SUSPENSION
        private void UpdateSuspensionRotation()
        {
            bool isAlignedToAxis = EnableSuspensionAxisAlignment && HandleBarForwardDirection != null;
            if (!LookAt && !isAlignedToAxis) return;

            Transform parent = transform.parent;
            Vector3 upDirection = parent != null ? parent.up : Vector3.up;
            Vector3 forward;

            if (isAlignedToAxis)
            {
                Vector3 axisDirection = GetAxisDirection();
                if (Vector3.Dot(transform.position - WheelTarget.position, axisDirection) < 0f)
                {
                    axisDirection = -axisDirection;
                }
                forward = InvertLookAt ? -axisDirection : axisDirection;
            }
            else if (InvertLookAt)
            {
                forward = WheelTarget.position - transform.position + transform.up * HeightOffset;
            }
            else
            {
                forward = transform.position - WheelTarget.position - transform.up * HeightOffset;
            }

            if (forward.sqrMagnitude < 0.000001f) return;

            transform.rotation = Quaternion.LookRotation(forward, upDirection);

            Vector3 localEuler = transform.localEulerAngles;
            localEuler.y = 0;
            transform.localEulerAngles = localEuler;
        }

        private void UpdateSuspensionScale()
        {
            if (!Scale) return;

            float wheelDistance;
            if ((EnableSuspensionAxisLock || EnableSuspensionAxisAlignment) && HandleBarForwardDirection != null)
            {
                wheelDistance = Mathf.Abs(Vector3.Dot(transform.position - WheelTarget.position, GetAxisDirection()));
            }
            else
            {
                wheelDistance = Vector3.Distance(transform.position, WheelTarget.position);
            }

            float length = wheelDistance * LenghtOffset;
            if (MaxDistance == 0 || length < MaxDistance)
            {
                Vector3 scale = transform.localScale;
                scale.z = length;
                transform.localScale = scale;
            }
        }

        private void UpdateSuspensionPosition()
        {
            bool hasHandleBar = HandleBarForwardDirection != null;

            if (MoveSuspension && WheelColliderTarget != null && hasHandleBar)
            {
                float forwardSign = UseInvertedForward ? -1f : 1f;
                transform.position = WheelTarget.position + transform.forward * (SuspensionOfsset * forwardSign);
            }

            if (EnableSuspensionAxisLock && hasHandleBar && HasCapturedOrigins)
            {
                transform.position = ProjectOnAxis(transform.position, SuspensionOriginLocalPosition, false);
            }
        }
        #endregion

        #region AXIS
        private Vector3 GetAxisDirection()
        {
            switch (Axis)
            {
                case AxisSource.Up:
                    return HandleBarForwardDirection.up;
                case AxisSource.Right:
                    return HandleBarForwardDirection.right;
                default:
                    return HandleBarForwardDirection.forward;
            }
        }

        private Vector3 ProjectOnAxis(Vector3 point, Vector3 originLocalPosition, bool clampTravel)
        {
            Vector3 origin = HandleBarForwardDirection.TransformPoint(originLocalPosition);
            Vector3 axisDirection = GetAxisDirection();

            float travel = Vector3.Dot(point - origin, axisDirection);
            if (clampTravel)
            {
                travel = Mathf.Clamp(travel, MinTravel, MaxTravel);
            }

            return origin + axisDirection * travel;
        }
        #endregion

        #region GIZMOS
        private void OnDrawGizmos()
        {
            if (WheelTarget == null || HandleBarForwardDirection == null) return;

            Vector3 wheelPosition = WheelTarget.position;

            if (WheelColliderTarget != null)
            {
                Vector3 offsetEnd = wheelPosition + HandleBarForwardDirection.forward * Offset * transform.localScale.z;
                Gizmos.color = Color.white;
                Gizmos.DrawLine(wheelPosition, offsetEnd);
                Gizmos.DrawSphere(wheelPosition, 0.02f);
                Gizmos.DrawSphere(offsetEnd, 0.02f);
            }

            if (EnableWheelAxisLock || EnableSuspensionAxisLock || EnableSuspensionAxisAlignment)
            {
                Vector3 axisDirection = GetAxisDirection();

                Vector3 origin = (HasCapturedOrigins && Application.isPlaying)
                    ? HandleBarForwardDirection.TransformPoint(WheelOriginLocalPosition)
                    : wheelPosition;

                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(origin - axisDirection * 0.5f, origin + axisDirection * 0.5f);

                if (EnableWheelTravelLimit)
                {
                    Gizmos.color = Color.red;
                    Gizmos.DrawWireSphere(origin + axisDirection * MinTravel, 0.025f);
                    Gizmos.DrawWireSphere(origin + axisDirection * MaxTravel, 0.025f);
                }
            }
        }
        #endregion
    }
}
