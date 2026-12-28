using System.Collections.Generic;
using UnityEngine;

#if UNITY_6000_0_OR_NEWER
using RagdollPhysicsMaterial = UnityEngine.PhysicsMaterial;
using RagdollPhysicsMaterialCombine = UnityEngine.PhysicsMaterialCombine;
#else
using RagdollPhysicsMaterial = UnityEngine.PhysicMaterial;
using RagdollPhysicsMaterialCombine = UnityEngine.PhysicMaterialCombine;
#endif

namespace JUTPS.PhysicsScripts
{
    public class SoftMuscle
    {
        public ConfigurableJoint Joint;
        public Rigidbody Body;
        public Rigidbody ParentBody;
        public Quaternion StartRotationInParent;
        public Quaternion TargetRotationInParent;
        public float RangeOfMotion;
        public float ChainInertia;
        public float Tension;
        public bool IsDriveActive;

        public readonly List<Transform> IntermediateBones = new List<Transform>();
        public readonly List<Vector3> IntermediateLocalPositions = new List<Vector3>();
        public readonly List<Quaternion> IntermediateLocalRotations = new List<Quaternion>();

        public ConfigurableJointMotion AngularXMotion;
        public ConfigurableJointMotion AngularYMotion;
        public ConfigurableJointMotion AngularZMotion;

        public SoftMuscle(ConfigurableJoint joint, float rangeOfMotion)
        {
            Joint = joint;
            Body = joint.GetComponent<Rigidbody>();
            ParentBody = joint.connectedBody;
            RangeOfMotion = rangeOfMotion;
            StartRotationInParent = Quaternion.Inverse(ParentBody.transform.rotation) * Body.transform.rotation;

            AngularXMotion = joint.angularXMotion;
            AngularYMotion = joint.angularYMotion;
            AngularZMotion = joint.angularZMotion;

            StoreIntermediateBones();
        }
        private void StoreIntermediateBones()
        {
            Transform intermediateBone = Body.transform.parent;
            while (intermediateBone != null && intermediateBone != ParentBody.transform)
            {
                IntermediateBones.Add(intermediateBone);
                IntermediateLocalPositions.Add(intermediateBone.localPosition);
                IntermediateLocalRotations.Add(intermediateBone.localRotation);
                intermediateBone = intermediateBone.parent;
            }

            if (intermediateBone == null)
            {
                IntermediateBones.Clear();
                IntermediateLocalPositions.Clear();
                IntermediateLocalRotations.Clear();
            }
        }
        public void ResetIntermediateBones()
        {
            for (int i = 0; i < IntermediateBones.Count; i++)
            {
                IntermediateBones[i].localPosition = IntermediateLocalPositions[i];
                IntermediateBones[i].localRotation = IntermediateLocalRotations[i];
            }
        }
    }

    public class RestPoseBone
    {
        public Transform Bone;
        public Vector3 PositionInHips;
        public int ParentIndex = -1;

        public RestPoseBone(Transform bone, Vector3 positionInHips)
        {
            Bone = bone;
            PositionInHips = positionInHips;
        }
    }

    [AddComponentMenu("JU TPS/Physics/JU Ragdoll Muscles Simulation")]
    [RequireComponent(typeof(Animator))]
    public class RagdollSoftMuscles : MonoBehaviour
    {
        private const float RagdollMaxAngularVelocity = 30f;
        private const int RagdollSolverIterations = 16;
        private const int RagdollSolverVelocityIterations = 8;
        private const float SoftLimitStartTension = 0.5f;
        private const float SoftLimitMultiplier = 10f;
        private const float JointProjectionDistance = 0.02f;

        [Header("Soft Muscles")]
        public bool EnableSoftMuscles = true;
        [Min(0)] public float MuscleStiffness = 40f;
        [Min(0)] public float DistanceStiffnessMultiplier = 60f;
        [Range(0, 2)] public float MuscleDamping = 0.3f;
        public bool UseUnlimitedJoints = true;

        [Header("Physics Material")]
        public bool UseRagdollPhysicsMaterial;
        [Range(0, 1)] public float RagdollBounciness = 0.1f;
        [Range(0, 1)] public float RagdollSlipperiness = 0.4f;

        [Header("Debug")]
        public bool BlockRagdollGravity;
        public bool DrawRestPose;
        public bool DrawMuscleTension;

        private Animator animator;
        private Transform hips;
        private Rigidbody hipsBody;
        private readonly List<SoftMuscle> muscles = new List<SoftMuscle>();
        private readonly List<Rigidbody> ragdollBodies = new List<Rigidbody>();
        private readonly List<RestPoseBone> restPoseBones = new List<RestPoseBone>();
        private bool isGravityBlocked;
        private bool isJointLimitsUnlocked;
        private bool wasRagdollActive;

        private RagdollPhysicsMaterial ragdollPhysicsMaterial;
        private readonly List<Collider> ragdollColliders = new List<Collider>();
        private readonly List<RagdollPhysicsMaterial> originalPhysicsMaterials = new List<RagdollPhysicsMaterial>();
        private bool isPhysicsMaterialApplied;

        private void Start()
        {
            animator = GetComponent<Animator>();
            CreateSoftMuscles();
            ConfigureRagdollBodies();
            CreateRagdollPhysicsMaterial();
        }
        private void FixedUpdate()
        {
            UpdateRagdollState();
            UpdateRagdollGravity();
            UpdateRagdollPhysicsMaterial();
            UpdateJointLimits();
            UpdateSoftMuscles();
        }
        private void OnValidate()
        {
            UpdateRagdollPhysicsMaterialProperties();
        }
        private void OnDestroy()
        {
            if (ragdollPhysicsMaterial != null)
            {
                Destroy(ragdollPhysicsMaterial);
            }
        }

        #region SOFT MUSCLES SETUP
        private void CreateSoftMuscles()
        {
            if (animator.avatar == null || !animator.isHuman) return;

            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            hipsBody = hips.GetComponent<Rigidbody>();
            if (hipsBody == null) return;

            ragdollBodies.Add(hipsBody);
            Dictionary<Transform, float> bonesRangeOfMotion = GetBonesRangeOfMotion();

            foreach (Joint joint in hips.GetComponentsInChildren<Joint>())
            {
                if (joint.GetComponent<Rigidbody>() == null || joint.connectedBody == null) continue;
                if (!bonesRangeOfMotion.TryGetValue(joint.transform, out float rangeOfMotion)) continue;

                ConfigurableJoint configurableJoint = GetOrConvertToConfigurableJoint(joint);
                if (configurableJoint == null) continue;

                muscles.Add(new SoftMuscle(configurableJoint, rangeOfMotion));
                ragdollBodies.Add(configurableJoint.GetComponent<Rigidbody>());
            }

            HumanPoseHandler poseHandler = new HumanPoseHandler(animator.avatar, transform);
            HumanPose humanPose = new HumanPose();
            poseHandler.GetHumanPose(ref humanPose);

            float[] originalMuscles = (float[])humanPose.muscles.Clone();
            Vector3 originalBodyPosition = humanPose.bodyPosition;
            Quaternion originalBodyRotation = humanPose.bodyRotation;

            for (int i = 0; i < humanPose.muscles.Length; i++)
            {
                humanPose.muscles[i] = 0f;
            }
            poseHandler.SetHumanPose(ref humanPose);

            foreach (SoftMuscle muscle in muscles)
            {
                muscle.TargetRotationInParent = Quaternion.Inverse(muscle.ParentBody.transform.rotation) * muscle.Body.transform.rotation;
                muscle.ChainInertia = GetChainInertia(muscle);

                muscle.Joint.rotationDriveMode = RotationDriveMode.Slerp;
                muscle.Joint.targetRotation = GetJointTargetRotation(muscle);
                SetMuscleDrive(muscle, spring: 0f, damper: 0f);
                EnableJointProjection(muscle.Joint);
            }
            StoreRestPose();

            humanPose.muscles = originalMuscles;
            humanPose.bodyPosition = originalBodyPosition;
            humanPose.bodyRotation = originalBodyRotation;
            poseHandler.SetHumanPose(ref humanPose);
            poseHandler.Dispose();
        }
        private ConfigurableJoint GetOrConvertToConfigurableJoint(Joint joint)
        {
            if (joint is ConfigurableJoint existingConfigurableJoint) return existingConfigurableJoint;
            if (!(joint is CharacterJoint characterJoint)) return null;

            ConfigurableJoint configurableJoint = characterJoint.gameObject.AddComponent<ConfigurableJoint>();
            configurableJoint.autoConfigureConnectedAnchor = characterJoint.autoConfigureConnectedAnchor;
            configurableJoint.connectedBody = characterJoint.connectedBody;
            configurableJoint.anchor = characterJoint.anchor;
            configurableJoint.connectedAnchor = characterJoint.connectedAnchor;
            configurableJoint.axis = characterJoint.axis;
            configurableJoint.secondaryAxis = characterJoint.swingAxis;

            configurableJoint.xMotion = ConfigurableJointMotion.Locked;
            configurableJoint.yMotion = ConfigurableJointMotion.Locked;
            configurableJoint.zMotion = ConfigurableJointMotion.Locked;
            configurableJoint.angularXMotion = ConfigurableJointMotion.Limited;
            configurableJoint.angularYMotion = ConfigurableJointMotion.Limited;
            configurableJoint.angularZMotion = ConfigurableJointMotion.Limited;

            configurableJoint.lowAngularXLimit = characterJoint.lowTwistLimit;
            configurableJoint.highAngularXLimit = characterJoint.highTwistLimit;
            configurableJoint.angularYLimit = characterJoint.swing1Limit;
            configurableJoint.angularZLimit = characterJoint.swing2Limit;
            configurableJoint.angularXLimitSpring = characterJoint.twistLimitSpring;
            configurableJoint.angularYZLimitSpring = characterJoint.swingLimitSpring;

            configurableJoint.enableCollision = characterJoint.enableCollision;
            configurableJoint.enablePreprocessing = characterJoint.enablePreprocessing;
            configurableJoint.breakForce = characterJoint.breakForce;
            configurableJoint.breakTorque = characterJoint.breakTorque;
            configurableJoint.massScale = characterJoint.massScale;
            configurableJoint.connectedMassScale = characterJoint.connectedMassScale;

            configurableJoint.projectionMode = characterJoint.enableProjection ? JointProjectionMode.PositionAndRotation : JointProjectionMode.None;
            configurableJoint.projectionDistance = characterJoint.projectionDistance;
            configurableJoint.projectionAngle = characterJoint.projectionAngle;

            Destroy(characterJoint);
            return configurableJoint;
        }
        private void EnableJointProjection(ConfigurableJoint joint)
        {
            if (joint.projectionMode != JointProjectionMode.None) return;

            joint.projectionMode = JointProjectionMode.PositionAndRotation;
            joint.projectionDistance = JointProjectionDistance;
            joint.projectionAngle = 180f;
        }
        private Quaternion GetJointTargetRotation(SoftMuscle muscle)
        {
            Vector3 right = muscle.Joint.axis;
            Vector3 forward = Vector3.Cross(muscle.Joint.axis, muscle.Joint.secondaryAxis).normalized;
            Vector3 up = Vector3.Cross(forward, right).normalized;
            Quaternion jointSpace = Quaternion.LookRotation(forward, up);

            return Quaternion.Inverse(jointSpace) * Quaternion.Inverse(muscle.TargetRotationInParent) * muscle.StartRotationInParent * jointSpace;
        }
        private Dictionary<Transform, float> GetBonesRangeOfMotion()
        {
            Dictionary<Transform, float> bonesRangeOfMotion = new Dictionary<Transform, float>();

            for (int muscleIndex = 0; muscleIndex < HumanTrait.MuscleCount; muscleIndex++)
            {
                int boneIndex = HumanTrait.BoneFromMuscle(muscleIndex);
                if (boneIndex < 0) continue;

                Transform bone = animator.GetBoneTransform((HumanBodyBones)boneIndex);
                if (bone == null) continue;

                float muscleRange = HumanTrait.GetMuscleDefaultMax(muscleIndex) - HumanTrait.GetMuscleDefaultMin(muscleIndex);
                if (!bonesRangeOfMotion.TryGetValue(bone, out float currentRange) || muscleRange > currentRange)
                {
                    bonesRangeOfMotion[bone] = muscleRange;
                }
            }

            return bonesRangeOfMotion;
        }
        private float GetChainInertia(SoftMuscle muscle)
        {
            Vector3 jointPivot = muscle.Body.transform.TransformPoint(muscle.Joint.anchor);
            float chainInertia = 0f;

            foreach (Rigidbody body in ragdollBodies)
            {
                if (!body.transform.IsChildOf(muscle.Body.transform)) continue;

                Vector3 inertiaTensor = body.inertiaTensor;
                float averageInertia = (inertiaTensor.x + inertiaTensor.y + inertiaTensor.z) / 3f;
                Vector3 centerOfMass = body.transform.TransformPoint(body.centerOfMass);

                chainInertia += averageInertia + body.mass * (centerOfMass - jointPivot).sqrMagnitude;
            }

            return chainInertia;
        }
        private void ConfigureRagdollBodies()
        {
            foreach (Rigidbody body in ragdollBodies)
            {
                body.maxAngularVelocity = RagdollMaxAngularVelocity;
                body.solverIterations = RagdollSolverIterations;
                body.solverVelocityIterations = RagdollSolverVelocityIterations;
            }
        }
        private void StoreRestPose()
        {
            Dictionary<Transform, int> restPoseBoneIndices = new Dictionary<Transform, int>();

            foreach (HumanBodyBones humanBodyBone in System.Enum.GetValues(typeof(HumanBodyBones)))
            {
                if (humanBodyBone == HumanBodyBones.LastBone) continue;

                Transform bone = animator.GetBoneTransform(humanBodyBone);
                if (bone == null) continue;

                Vector3 positionInHips = Quaternion.Inverse(hips.rotation) * (bone.position - hips.position);
                restPoseBoneIndices[bone] = restPoseBones.Count;
                restPoseBones.Add(new RestPoseBone(bone, positionInHips));
            }

            foreach (RestPoseBone restPoseBone in restPoseBones)
            {
                Transform parent = restPoseBone.Bone.parent;
                while (parent != null && !restPoseBoneIndices.ContainsKey(parent))
                {
                    parent = parent.parent;
                }

                if (parent != null)
                {
                    restPoseBone.ParentIndex = restPoseBoneIndices[parent];
                }
            }
        }
        #endregion

        #region SOFT MUSCLES PHYSICS
        private bool IsRagdollActive()
        {
            return muscles.Count > 0 && !muscles[0].Body.isKinematic;
        }
        private void UpdateRagdollState()
        {
            bool isRagdollActive = IsRagdollActive();

            if (isRagdollActive && !wasRagdollActive)
            {
                foreach (SoftMuscle muscle in muscles)
                {
                    muscle.ResetIntermediateBones();
                }
            }

            wasRagdollActive = isRagdollActive;
        }
        private void UpdateSoftMuscles()
        {
            foreach (SoftMuscle muscle in muscles)
            {
                if (!EnableSoftMuscles || muscle.Body.isKinematic)
                {
                    RelaxMuscle(muscle);
                    continue;
                }

                ContractMuscle(muscle);
            }
        }
        private void ContractMuscle(SoftMuscle muscle)
        {
            Quaternion rotationInParent = Quaternion.Inverse(muscle.ParentBody.rotation) * muscle.Body.rotation;
            float errorAngle = Quaternion.Angle(rotationInParent, muscle.TargetRotationInParent);
            muscle.Tension = errorAngle / muscle.RangeOfMotion;

            float stiffness = GetMuscleStiffness(muscle.Tension);
            float damping = 2f * MuscleDamping * Mathf.Sqrt(stiffness);

            SetMuscleDrive(muscle, spring: stiffness * muscle.ChainInertia, damper: damping * muscle.ChainInertia);
            muscle.IsDriveActive = true;
        }
        private void RelaxMuscle(SoftMuscle muscle)
        {
            muscle.Tension = 0f;
            if (!muscle.IsDriveActive) return;

            SetMuscleDrive(muscle, spring: 0f, damper: 0f);
            muscle.IsDriveActive = false;
        }
        private float GetMuscleStiffness(float tension)
        {
            float stiffness = MuscleStiffness + DistanceStiffnessMultiplier * tension;

            if (isJointLimitsUnlocked)
            {
                float tensionOutOfRange = Mathf.Max(0f, tension - SoftLimitStartTension);
                stiffness += (MuscleStiffness + DistanceStiffnessMultiplier) * SoftLimitMultiplier * tensionOutOfRange;
            }

            return stiffness;
        }
        private void SetMuscleDrive(SoftMuscle muscle, float spring, float damper)
        {
            JointDrive slerpDrive = muscle.Joint.slerpDrive;
            slerpDrive.positionSpring = spring;
            slerpDrive.positionDamper = damper;
            slerpDrive.maximumForce = float.MaxValue;
            muscle.Joint.slerpDrive = slerpDrive;
        }
        #endregion

        #region JOINT LIMITS
        private void UpdateJointLimits()
        {
            bool shouldUnlockJointLimits = EnableSoftMuscles && UseUnlimitedJoints && IsRagdollActive();

            if (shouldUnlockJointLimits == isJointLimitsUnlocked) return;

            isJointLimitsUnlocked = shouldUnlockJointLimits;
            foreach (SoftMuscle muscle in muscles)
            {
                if (isJointLimitsUnlocked)
                {
                    muscle.Joint.angularXMotion = ConfigurableJointMotion.Free;
                    muscle.Joint.angularYMotion = ConfigurableJointMotion.Free;
                    muscle.Joint.angularZMotion = ConfigurableJointMotion.Free;
                }
                else
                {
                    muscle.Joint.angularXMotion = muscle.AngularXMotion;
                    muscle.Joint.angularYMotion = muscle.AngularYMotion;
                    muscle.Joint.angularZMotion = muscle.AngularZMotion;
                }
            }
        }
        #endregion

        #region GRAVITY
        private void UpdateRagdollGravity()
        {
            if (BlockRagdollGravity == isGravityBlocked) return;

            isGravityBlocked = BlockRagdollGravity;
            foreach (Rigidbody body in ragdollBodies)
            {
                body.useGravity = !isGravityBlocked;
            }
        }
        #endregion

        #region PHYSICS MATERIAL
        private void CreateRagdollPhysicsMaterial()
        {
            ragdollPhysicsMaterial = new RagdollPhysicsMaterial("Ragdoll Physics Material");
            UpdateRagdollPhysicsMaterialProperties();

            foreach (Rigidbody body in ragdollBodies)
            {
                foreach (Collider bodyCollider in body.GetComponents<Collider>())
                {
                    ragdollColliders.Add(bodyCollider);
                    originalPhysicsMaterials.Add(bodyCollider.sharedMaterial);
                }
            }
        }
        private void UpdateRagdollPhysicsMaterialProperties()
        {
            if (ragdollPhysicsMaterial == null) return;

            float friction = 1f - RagdollSlipperiness;
            ragdollPhysicsMaterial.dynamicFriction = friction;
            ragdollPhysicsMaterial.staticFriction = friction;
            ragdollPhysicsMaterial.bounciness = RagdollBounciness;
            ragdollPhysicsMaterial.frictionCombine = RagdollPhysicsMaterialCombine.Minimum;
            ragdollPhysicsMaterial.bounceCombine = RagdollPhysicsMaterialCombine.Maximum;
        }
        private void UpdateRagdollPhysicsMaterial()
        {
            if (UseRagdollPhysicsMaterial == isPhysicsMaterialApplied) return;

            isPhysicsMaterialApplied = UseRagdollPhysicsMaterial;
            for (int i = 0; i < ragdollColliders.Count; i++)
            {
                ragdollColliders[i].sharedMaterial = isPhysicsMaterialApplied ? ragdollPhysicsMaterial : originalPhysicsMaterials[i];
            }
        }
        #endregion

        #region GIZMOS
        private void OnDrawGizmos()
        {
            if (!Application.isPlaying || hips == null) return;

            if (DrawRestPose)
            {
                DrawRestPoseGizmos();
            }

            if (DrawMuscleTension)
            {
                DrawMuscleTensionGizmos();
            }
        }
        private void DrawRestPoseGizmos()
        {
            Gizmos.color = Color.cyan;

            foreach (RestPoseBone restPoseBone in restPoseBones)
            {
                Vector3 bonePosition = hips.position + hips.rotation * restPoseBone.PositionInHips;
                Gizmos.DrawSphere(bonePosition, 0.015f);

                if (restPoseBone.ParentIndex < 0) continue;

                Vector3 parentPosition = hips.position + hips.rotation * restPoseBones[restPoseBone.ParentIndex].PositionInHips;
                Gizmos.DrawLine(parentPosition, bonePosition);
            }
        }
        private void DrawMuscleTensionGizmos()
        {
            foreach (SoftMuscle muscle in muscles)
            {
                Gizmos.color = Color.Lerp(Color.green, Color.red, Mathf.Clamp01(muscle.Tension));
                Gizmos.DrawSphere(muscle.Body.worldCenterOfMass, 0.04f);
                Gizmos.DrawLine(muscle.ParentBody.worldCenterOfMass, muscle.Body.worldCenterOfMass);
            }
        }
        #endregion
    }
}