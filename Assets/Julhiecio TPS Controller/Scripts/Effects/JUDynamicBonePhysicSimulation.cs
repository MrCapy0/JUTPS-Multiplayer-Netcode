
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace JUTPS.PhysicsScripts
{
    [DisallowMultipleComponent]
    public class JUDynamicBonePhysicSimulation : MonoBehaviour
    {
        public enum RotationAxis { X, Y, Z }

        [System.Serializable]
        private class BoneState
        {
            public Transform Bone;
            public Quaternion AnimatedRotation;
            public Quaternion LastAppliedRotation;
            public Vector3 AngularOffset;
            public Vector3 PreviousAngularOffset;
            public Vector3 AngularVelocity;
        }

        [Header("Chain")]
        public bool IncludeRootAsBone = true;
        [Min(1)] public int BoneCount = 3;
        public bool IncludeInactiveBones;

        [Header("Physics")]
        [Min(0f)] public float Stiffness = 40f;
        [Min(0f)] public float Damping = 8f;
        [Min(0f)] public float Inertia = 1f;
        [Range(0f, 1f)] public float Elasticity = 0.5f;
        [Min(0f)] public float GravityInfluence;
        [Min(0f)] public float SimulationSpeed = 1f;
        [Range(0f, 1f)] public float Weight = 1f;
        [Min(1)] public int MaxSubsteps = 4;

        [Header("Rotation Limits")]
        public Vector3 MinAngles = new Vector3(-30f, -30f, -30f);
        public Vector3 MaxAngles = new Vector3(30f, 30f, 30f);

        [Header("Gizmos")]
        public bool ShowRotationLimits = true;
        public RotationAxis GizmoAxis = RotationAxis.X;
        [Min(0.01f)] public float GizmoSize = 0.3f;
        [Min(1f)] public float GizmoLineWidth = 2f;
        public Color GizmoColor = Color.cyan;
        public Color GizmoLimitColor = Color.yellow;

        private readonly List<BoneState> bones = new List<BoneState>();
        private Rigidbody cachedRigidbody;
        private Transform physicsRoot;
        private Vector3 previousRootPosition;
        private Vector3 previousRootVelocity;
        private Vector3 previousAverageVelocity;
        private bool initialized;
        private int cachedBoneCount = -1;

        private void OnEnable()
        {
            Initialize();
        }

        private void OnDisable()
        {
            RestoreAnimatedRotations();
            bones.Clear();
            initialized = false;
            cachedBoneCount = -1;
        }

        private void OnValidate()
        {
            BoneCount = Mathf.Max(1, BoneCount);
            MaxSubsteps = Mathf.Max(1, MaxSubsteps);
            GizmoSize = Mathf.Max(0.01f, GizmoSize);
            GizmoLineWidth = Mathf.Max(1f, GizmoLineWidth);

            if (Application.isPlaying)
                Initialize();
        }

        private void Initialize()
        {
            RestoreAnimatedRotations();
            bones.Clear();

            physicsRoot = transform;
            cachedRigidbody = GetComponentInParent<Rigidbody>();

            Transform current = transform;
            int count = IncludeRootAsBone ? 1 : 0;

            if (IncludeRootAsBone)
            {
                bones.Add(new BoneState
                {
                    Bone = transform,
                    AnimatedRotation = transform.localRotation,
                    LastAppliedRotation = transform.localRotation
                });
            }

            while (count < BoneCount)
            {
                Transform next = GetNextBone(current);
                if (next == null) break;

                bones.Add(new BoneState
                {
                    Bone = next,
                    AnimatedRotation = next.localRotation,
                    LastAppliedRotation = next.localRotation
                });

                current = next;
                count++;
            }

            cachedBoneCount = BoneCount;
            previousRootPosition = physicsRoot.position;
            previousRootVelocity = GetRootVelocity();
            initialized = false;
        }

        private Transform GetNextBone(Transform current)
        {
            for (int i = 0; i < current.childCount; i++)
            {
                Transform child = current.GetChild(i);

                if (IncludeInactiveBones || child.gameObject.activeInHierarchy)
                    return child;
            }

            return null;
        }

        private void FixedUpdate()
        {
            if (cachedBoneCount != BoneCount || bones.Count == 0)
                Initialize();

            if (bones.Count == 0 || SimulationSpeed <= 0f)
                return;

            SimulateBones();
        }

        private void LateUpdate()
        {
            ApplyBoneRotations();
        }

        private void SimulateBones()
        {
            float dt = Time.fixedDeltaTime * SimulationSpeed;

            // Average of two physics steps.
            Vector3 rootVelocity = GetRootVelocity();
            Vector3 averageVelocity = (rootVelocity + previousRootVelocity) * 0.5f;
            Vector3 acceleration = (averageVelocity - previousAverageVelocity) / dt;

            previousRootVelocity = rootVelocity;
            previousAverageVelocity = averageVelocity;
            previousRootPosition = physicsRoot.position;

            if (!initialized)
            {
                previousAverageVelocity = rootVelocity;
                initialized = true;
                return;
            }

            Vector3 localAcceleration = physicsRoot.InverseTransformDirection(acceleration);
            Vector3 inertiaForce = new Vector3(localAcceleration.z, -localAcceleration.x, localAcceleration.y) * Inertia;
            Vector3 gravityForce = new Vector3(Physics.gravity.z, -Physics.gravity.x, Physics.gravity.y) * GravityInfluence;
            Vector3 accelerationForce = inertiaForce + gravityForce;

            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.02f), 1, MaxSubsteps);
            float stepDt = dt / steps;

            for (int i = 0; i < bones.Count; i++)
            {
                bones[i].PreviousAngularOffset = bones[i].AngularOffset;
            }

            for (int step = 0; step < steps; step++)
            {
                for (int i = 0; i < bones.Count; i++)
                {
                    BoneState state = bones[i];

                    Vector3 targetOffset = i > 0 ? bones[i - 1].AngularOffset * Elasticity : Vector3.zero;
                    Vector3 springForce = (targetOffset - state.AngularOffset) * Stiffness;

                    state.AngularVelocity += (springForce + accelerationForce - state.AngularVelocity * Damping) * stepDt;
                    state.AngularOffset += state.AngularVelocity * stepDt;

                    state.AngularOffset.x = Mathf.Clamp(state.AngularOffset.x, MinAngles.x, MaxAngles.x);
                    state.AngularOffset.y = Mathf.Clamp(state.AngularOffset.y, MinAngles.y, MaxAngles.y);
                    state.AngularOffset.z = Mathf.Clamp(state.AngularOffset.z, MinAngles.z, MaxAngles.z);
                }
            }
        }

        private void ApplyBoneRotations()
        {
            float interpolation = (Time.time - Time.fixedTime) / Time.fixedDeltaTime;

            for (int i = 0; i < bones.Count; i++)
            {
                BoneState state = bones[i];

                if (Quaternion.Angle(state.Bone.localRotation, state.LastAppliedRotation) >= 0.01f)
                    state.AnimatedRotation = state.Bone.localRotation;

                Vector3 angularOffset = Vector3.Lerp(state.PreviousAngularOffset, state.AngularOffset, interpolation);
                Quaternion simulatedRotation = state.AnimatedRotation * Quaternion.Euler(angularOffset);
                state.Bone.localRotation = Quaternion.Slerp(state.AnimatedRotation, simulatedRotation, Weight);
                state.LastAppliedRotation = state.Bone.localRotation;
            }
        }

        private Vector3 GetRootVelocity()
        {
            if (cachedRigidbody != null)
                return cachedRigidbody.linearVelocity;

            return Time.deltaTime > 0f ? (physicsRoot.position - previousRootPosition) / Time.deltaTime : Vector3.zero;
        }

        private void RestoreAnimatedRotations()
        {
            for (int i = 0; i < bones.Count; i++)
            {
                BoneState state = bones[i];

                if (state.Bone != null)
                    state.Bone.localRotation = state.AnimatedRotation;
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (!ShowRotationLimits) return;

            Transform current = transform;
            int count = 0;

            if (IncludeRootAsBone)
            {
                DrawRotationLimit(transform);
                count++;
            }

            while (count < BoneCount)
            {
                Transform next = GetNextBone(current);
                if (next == null) break;

                DrawRotationLimit(next);
                current = next;
                count++;
            }
        }

        private void DrawRotationLimit(Transform bone)
        {
            Vector3 axis;
            Vector3 reference;
            float minAngle;
            float maxAngle;

            switch (GizmoAxis)
            {
                case RotationAxis.Y:
                    axis = bone.up;
                    reference = bone.forward;
                    minAngle = MinAngles.y;
                    maxAngle = MaxAngles.y;
                    break;

                case RotationAxis.Z:
                    axis = bone.forward;
                    reference = bone.up;
                    minAngle = MinAngles.z;
                    maxAngle = MaxAngles.z;
                    break;

                default:
                    axis = bone.right;
                    reference = bone.up;
                    minAngle = MinAngles.x;
                    maxAngle = MaxAngles.x;
                    break;
            }

            Vector3 startDirection = Quaternion.AngleAxis(minAngle, axis) * reference;
            float range = maxAngle - minAngle;
            Vector3 endDirection = Quaternion.AngleAxis(range, axis) * startDirection;

#if UNITY_EDITOR
            Handles.color = GizmoColor;
            Handles.DrawWireArc(bone.position, axis, startDirection, range, GizmoSize, GizmoLineWidth);

            Handles.color = GizmoLimitColor;
            Handles.DrawLine(bone.position, bone.position + startDirection * GizmoSize);

            Handles.DrawLine(bone.position, bone.position + endDirection * GizmoSize);
#else
            Gizmos.color = GizmoColor;
            Gizmos.DrawRay(bone.position, startDirection * GizmoSize);
            Gizmos.DrawRay(bone.position, endDirection * GizmoSize);
#endif
        }
    }
}
