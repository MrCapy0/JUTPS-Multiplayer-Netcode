using JU;
using System.Collections.Generic;
using System.Linq;
using JUTPS.GameSettings;

using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Events;

namespace JUTPS.PhysicsScripts
{

    //This class is made to store the position and rotation parameters of a bone.
    //Mainly used for the transition from Ragdoll to Animator.
    public class BoneTransformInfo
    {
        public Transform Transform;
        public Vector3 StoredPosition;
        public Quaternion StoredRotation;
        public Rigidbody rb;
        public Vector3 AnimatedPosition;
        public Quaternion AnimatedRotation;
        public Vector3 SamplePosition;
        public Quaternion SampleRotation;
        public Vector3 PreviousSamplePosition;
        public Quaternion PreviousSampleRotation;
        public BoneTransformInfo(Transform t)
        {
            Transform = t;
            rb = t.GetComponent<Rigidbody>();
        }
    }

    [AddComponentMenu("JU TPS/Physics/Advanced Ragdoll Controller")]
    public class AdvancedRagdollController : MonoBehaviour, IIsOnRagdoll
    {
        private Vector3 groundNormal;
        private GameObject character;
        private Animator animator;
        private const float BonesMotionSampleInterval = 0.05f;
        private const float RootGroundCheckDistance = 2f;

        private RigidbodyInterpolation[] ragdollBonesInterpolation;
        private LayerMask groundMask;

        private float bonesMotionSampleTime;
        private float previousBonesMotionSampleTime;
        private int bonesMotionSampleCount;

        private bool hasPhysicsStepSinceLastFrame;
        private bool isAnimatorUpdateModeOverridden;
        private bool isRootInterpolationOverridden;
        private RigidbodyInterpolation rootInterpolationBeforeRagdoll;
        private AnimatorUpdateMode animatorUpdateModeBeforeRagdoll;
        private Rigidbody rigidBody;

        /// <inheritdoc/>
        public bool IsOnRagdoll { get; private set; }

        //Ragdoll States
        public enum RagdollState
        {
            /// Animator is fully in control
            Animated,
            /// Animator turned off, but when stable position will be found, the transition to Animated will heppend
            WaitStablePosition,
            /// Animator turned off, physics controls the ragdoll
            Ragdolled,
            /// Animator in control, but LateUpdate() is used to partially blend in the last ragdolled pose
            BlendToAnim,
        }
        public RagdollState State;

        public enum HipsAxis
        {
            Forward,
            Back,
            Up,
            Down,
            Right,
            Left,
        }
        private bool GetUpFromBelly;

        //Human Body Bones
        public Transform[] AllBones;
        public Rigidbody[] RagdollBones;

        public Transform Hips;
        public Transform HipsParent;
        private Transform Head;
        private Rigidbody HipsRigidbody;

        //List of stored bone transformation information
        private List<BoneTransformInfo> bones = new List<BoneTransformInfo>();
        private List<BoneTransformInfo> rigidbodyBones = new List<BoneTransformInfo>();

        //Current transition weight
        public float BlendAmount;

        //>>> Settings
        [Range(1, 5f)]
        public float TimeToGetUp = 3f;

        [Range(1, 5f)]
        public float BlendSpeed = 2f;

        public float RagdollDrag = 0.5f;

        public bool UseRagdollInterpolation = true;

        public HipsAxis FallOrientationAxis = HipsAxis.Forward;

        //Debbuging
        public bool RagdollWhenPressKeyG;
        public bool ViewHumanBodyBones;
        public bool ViewBodyPhysics;
        public bool ViewBodyDirection;
        public bool ViewFallOrientationAxis;

        public bool FilterByBoneLayer = true;

        public UnityAction OnStartRagdoll;

        private void Start()
        {
            Invoke(nameof(StartAdvancedRagdollController), 0.001f);
        }
        private void FixedUpdate()
        {
            RegisterPhysicsStep();
        }
        private void Update()
        {
            if (RagdollWhenPressKeyG && Keyboard.current.gKey.isPressed)
            {
                State = RagdollState.Ragdolled;
            }
            RagdollStatesController();
        }
        private void LateUpdate()
        {
            FollowRagdollHips();
            BlendRagdollToAnimator();
            TrackBonesMotion();
        }
        private void OnDisable()
        {
            if (Hips != null) Hips.gameObject.SetActive(false);
        }
        private void OnEnable()
        {
            if (Hips != null) Hips.gameObject.SetActive(true);
        }
        private void OnDestroy()
        {
            if (Hips != null) Destroy(Hips.gameObject);
        }
        public void StartAdvancedRagdollController()
        {
            character = this.gameObject;
            animator = GetComponent<Animator>();
            rigidBody = GetComponent<Rigidbody>();

            //Stores Humanoid hips transform, hips parent and rigidbody of humanoid hips
            if (animator == null || character == null || !gameObject.activeInHierarchy) return;

            groundMask = LayerMask.GetMask("Default", "Terrain", "Walls");
            Hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            HipsParent = Hips.parent;
            HipsRigidbody = Hips.GetComponent<Rigidbody>();
            Head = animator.GetBoneTransform(HumanBodyBones.Head);

            //Stores All bones and Rigidbody Bones used for ragdoll
            RagdollBones = Hips.GetComponentsInChildren<Rigidbody>();
            AllBones = Hips.GetComponentsInChildren<Transform>();

            //Filtering Bones
            if (FilterByBoneLayer == true)
            {
                //Filter All Bones
                List<Transform> AllBonesFiltered = new List<Transform>();
                foreach (Transform bone in AllBones)
                {
                    if (bone.gameObject.layer == JULayerSettings.Bones)
                    {
                        AllBonesFiltered.Add(bone);
                    }
                }
                AllBones = AllBonesFiltered.ToArray();

                //Filter Ragoll Bones
                List<Rigidbody> RagdollBonesFiltered = new List<Rigidbody>();
                foreach (Rigidbody rbBone in RagdollBones)
                {
                    if (rbBone.gameObject.layer == JULayerSettings.Bones)
                    {
                        RagdollBonesFiltered.Add(rbBone);
                    }
                }
                RagdollBones = RagdollBonesFiltered.ToArray();

                List<Transform> humanoidBones = GetHumanoidBones();
                AllBones = AllBones.Union(humanoidBones).ToArray();

                IEnumerable<Rigidbody> humanoidRigidbodies = humanoidBones
                    .Select(bone => bone.GetComponent<Rigidbody>())
                    .Where(boneRigidbody => boneRigidbody != null);
                RagdollBones = RagdollBones.Union(humanoidRigidbodies).ToArray();
            }

            //adds a bone reference to a list of a class that stores
            //the bone information needed for the transition from ragdoll to animator.
            bones.Clear();
            rigidbodyBones.Clear();

            foreach (var bone in AllBones)
            {
                BoneTransformInfo boneInfo = new BoneTransformInfo(bone.transform);
                bones.Add(boneInfo);

                if (boneInfo.rb != null) rigidbodyBones.Add(boneInfo);
            }

            ragdollBonesInterpolation = RagdollBones.Select(boneRigidbody => boneRigidbody.interpolation).ToArray();

            //Disable Ragdoll Physics
            SetActiveRagdoll(false);

        }

        private List<Transform> GetHumanoidBones()
        {
            List<Transform> humanoidBones = new List<Transform>();

            foreach (HumanBodyBones humanBodyBone in System.Enum.GetValues(typeof(HumanBodyBones)))
            {
                if (humanBodyBone == HumanBodyBones.LastBone) continue;

                Transform boneTransform = animator.GetBoneTransform(humanBodyBone);
                if (boneTransform != null)
                {
                    humanoidBones.Add(boneTransform);
                }
            }

            return humanoidBones;
        }

        public void RagdollStatesController()
        {
            if (HipsRigidbody == null)
            {
                State = RagdollState.Animated;
                return;
            }
            //Animated
            if (State == RagdollState.Animated && IsOnRagdoll == true)
            {
                animator.enabled = true;
                IsOnRagdoll = false;
                SetActiveRagdoll(false);
                Hips.parent = HipsParent;
            }

            if (State == RagdollState.Animated)
            {
                RestoreAnimatorUpdateMode();
            }

            //Ragdolled
            if (State == RagdollState.Ragdolled)
            {

                if (IsOnRagdoll == false)
                {
                    OverrideAnimatorUpdateMode();
                    SetActiveRagdoll(true, true);
                    Hips.parent = null;
                }

                if (HipsRigidbody.linearVelocity.magnitude < 0.1f && IsInvoking("SetWaitStablePositionInvoked") == false)
                {
                    Invoke("SetWaitStablePositionInvoked", TimeToGetUp);
                }

            }

            //Wait to stable position
            if (State == RagdollState.WaitStablePosition)
            {
                MoveRootUnderHips();
                GetUp();
                State = RagdollState.BlendToAnim;
            }

            if (State == RagdollState.Ragdolled)
            {
                GetUpFromBelly = Physics.Raycast(Hips.position, GetHipsAxisDirection(FallOrientationAxis), 0.5f, groundMask);
            }
        }
        public void BlendRagdollToAnimator()
        {
            if (State == RagdollState.BlendToAnim)
            {
                bool isAnimatorPoseUpdated = animator.updateMode != AnimatorUpdateMode.Fixed || hasPhysicsStepSinceLastFrame;

                foreach (var Bone in bones)
                {
                    if (isAnimatorPoseUpdated)
                    {
                        Bone.AnimatedPosition = Bone.Transform.localPosition;
                        Bone.AnimatedRotation = Bone.Transform.localRotation;
                    }

                    Bone.Transform.localPosition = Vector3.Lerp(Bone.AnimatedPosition, Bone.StoredPosition, BlendAmount);
                    Bone.Transform.localRotation = Quaternion.Slerp(Bone.AnimatedRotation, Bone.StoredRotation, BlendAmount);
                }

                BlendAmount = Mathf.MoveTowards(BlendAmount, 0.0f, BlendSpeed * Time.deltaTime);

                if (BlendAmount <= 0)
                {
                    State = RagdollState.Animated;
                    RestoreAnimatorUpdateMode();
                }

                //Cancel invoke timer
                if (IsInvoking("SetWaitStablePositionInvoked"))
                {
                    CancelInvoke("SetWaitStablePositionInvoked");
                }
            }

            hasPhysicsStepSinceLastFrame = false;
        }

        public void SetActiveRagdoll(bool Enabled, bool Inertia = default)
        {
            for (int i = 0; i < RagdollBones.Length; i++)
            {
                RagdollBones[i].isKinematic = !Enabled;
                RagdollBones[i].interpolation = Enabled && UseRagdollInterpolation ? RigidbodyInterpolation.Interpolate : ragdollBonesInterpolation[i];
            }

            if (Enabled && OnStartRagdoll != null)
            {
                OnStartRagdoll.Invoke();
            }

            IsOnRagdoll = Enabled;
            animator.enabled = !Enabled;

            if (Inertia)
            {
                foreach (Rigidbody rb in RagdollBones)
                {
                    rb.angularDamping = RagdollDrag;
                }
                ApplyBonesInertia();
            }
            if (Enabled == true)
            {
                rigidBody.isKinematic = true;
                rigidBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            }
            else
            {
                rigidBody.isKinematic = false;
                rigidBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            }

            UpdateRootInterpolation(isRagdollEnabled: Enabled);
            character.GetComponent<CapsuleCollider>().enabled = !Enabled;
        }
        private void UpdateRootInterpolation(bool isRagdollEnabled)
        {
            if (isRagdollEnabled)
            {
                if (!isRootInterpolationOverridden)
                {
                    rootInterpolationBeforeRagdoll = rigidBody.interpolation;
                    isRootInterpolationOverridden = true;
                }

                rigidBody.interpolation = RigidbodyInterpolation.None;
            }
            else if (isRootInterpolationOverridden)
            {
                rigidBody.interpolation = rootInterpolationBeforeRagdoll;
                isRootInterpolationOverridden = false;
            }
        }
        private void FollowRagdollHips()
        {
            if (State != RagdollState.Ragdolled || Hips == null || Hips.parent != null) return;

            MoveRootUnderHips();
            SetTransformRotationToBodyDirection();
        }
        private void MoveRootUnderHips()
        {
            Vector3 rootPosition = Hips.position;

            if (Physics.Raycast(Hips.position, Vector3.down, out RaycastHit hipsGroundHit, RootGroundCheckDistance, groundMask))
            {
                rootPosition.y = hipsGroundHit.point.y;
                groundNormal = hipsGroundHit.normal;
            }
            else
            {
                groundNormal = Vector3.up;
            }

            transform.position = rootPosition;
            rigidBody.position = rootPosition;
        }
        private void TrackBonesMotion()
        {
            if (IsOnRagdoll)
            {
                bonesMotionSampleCount = 0;
                return;
            }

            if (bonesMotionSampleCount > 0 && Time.time - bonesMotionSampleTime < BonesMotionSampleInterval) return;

            foreach (var bone in rigidbodyBones)
            {
                bone.PreviousSamplePosition = bone.SamplePosition;
                bone.PreviousSampleRotation = bone.SampleRotation;
                bone.SamplePosition = bone.Transform.position;
                bone.SampleRotation = bone.Transform.rotation;
            }

            previousBonesMotionSampleTime = bonesMotionSampleTime;
            bonesMotionSampleTime = Time.time;
            bonesMotionSampleCount = Mathf.Min(bonesMotionSampleCount + 1, 2);
        }
        private Vector3 GetAngularVelocity(Quaternion previousRotation, Quaternion currentRotation, float deltaTime)
        {
            Quaternion deltaRotation = currentRotation * Quaternion.Inverse(previousRotation);

            if (deltaRotation.w < 0f)
            {
                deltaRotation = new Quaternion(-deltaRotation.x, -deltaRotation.y, -deltaRotation.z, -deltaRotation.w);
            }

            deltaRotation.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle < 0.01f) return Vector3.zero;

            return axis * (angle * Mathf.Deg2Rad / deltaTime);
        }
        private void ApplyBonesInertia()
        {
            if (bonesMotionSampleCount < 2) return;

            float sampleDeltaTime = bonesMotionSampleTime - previousBonesMotionSampleTime;
            if (sampleDeltaTime <= 0f) return;

            foreach (var bone in rigidbodyBones)
            {
                if (bone.rb.isKinematic) continue;

                bone.rb.linearVelocity = (bone.SamplePosition - bone.PreviousSamplePosition) / sampleDeltaTime;
                bone.rb.angularVelocity = GetAngularVelocity(bone.PreviousSampleRotation, bone.SampleRotation, sampleDeltaTime);
            }
        }
        private void SetWaitStablePositionInvoked()
        {
            State = RagdollState.WaitStablePosition;
        }
        public void GetUp()
        {
            SetTransformRotationToBodyDirection();
            Hips.parent = HipsParent;
            StoreRagdollPose();

            //Disable Ragdoll
            SetActiveRagdoll(false);

            //Animation
            BlendAmount = 1f;

            //Play Animation
            if (GetUpFromBelly)
            {
                animator.Play("Get Up From Belly", 0, 0);
            }
            else
            {
                animator.Play("Get Up From Back", 0, 0);
            }
        }
        private void StoreRagdollPose()
        {
            foreach (var bone in bones)
            {
                bone.StoredPosition = bone.Transform.localPosition;
                bone.StoredRotation = bone.Transform.localRotation;
                bone.AnimatedPosition = bone.StoredPosition;
                bone.AnimatedRotation = bone.StoredRotation;
            }
        }
        private void OverrideAnimatorUpdateMode()
        {
            if (!isAnimatorUpdateModeOverridden)
            {
                animatorUpdateModeBeforeRagdoll = animator.updateMode;
                isAnimatorUpdateModeOverridden = true;
            }

            animator.updateMode = AnimatorUpdateMode.Fixed;
        }
        private void RestoreAnimatorUpdateMode()
        {
            if (!isAnimatorUpdateModeOverridden) return;

            animator.updateMode = animatorUpdateModeBeforeRagdoll;
            isAnimatorUpdateModeOverridden = false;
        }
        private void RegisterPhysicsStep()
        {
            hasPhysicsStepSinceLastFrame = true;
        }
        Vector3 UpDirection;
        public void SetTransformRotationToBodyDirection()
        {
            //Smooth Up Direction
            UpDirection = transform.up;
            UpDirection = Vector3.Lerp(UpDirection, groundNormal, 5 * Time.deltaTime);

            //Set Rotation to BodyDirection

            transform.rotation = Quaternion.FromToRotation(transform.forward, BodyDirection()) * transform.rotation;
            transform.rotation = Quaternion.FromToRotation(transform.up, UpDirection) * transform.rotation;
        }
        public Vector3 BodyDirection()
        {
            Vector3 ragdolldirection = Hips.position - Head.position;
            ragdolldirection.y = 0;
            if (GetUpFromBelly)
            {
                return -ragdolldirection.normalized;
            }
            else
            {
                return ragdolldirection.normalized;
            }
        }

        public void Fall()
        {
            EnableRagdoll();
        }
        public Vector3 GetHipsAxisDirection(HipsAxis axis)
        {
            switch (axis)
            {
                case HipsAxis.Back:
                    return -Hips.forward;
                case HipsAxis.Up:
                    return Hips.up;
                case HipsAxis.Down:
                    return -Hips.up;
                case HipsAxis.Right:
                    return Hips.right;
                case HipsAxis.Left:
                    return -Hips.right;
                default:
                    return Hips.forward;
            }
        }
        public void EnableRagdoll()
        {
            State = RagdollState.Ragdolled;
        }
        public void DisableRagdoll(bool useTransition = true)
        {
            if (State == RagdollState.Animated) return;

            CancelInvoke(nameof(SetWaitStablePositionInvoked));

            if (useTransition)
            {
                if (State == RagdollState.Ragdolled)
                {
                    State = RagdollState.WaitStablePosition;
                }
                return;
            }

            if (IsOnRagdoll)
            {
                MoveRootUnderHips();
                SetTransformRotationToBodyDirection();
                Hips.parent = HipsParent;
                SetActiveRagdoll(false);
            }

            BlendAmount = 0f;
            State = RagdollState.Animated;
            RestoreAnimatorUpdateMode();
            animator.Update(0f);
        }


#if UNITY_EDITOR
        [HideInInspector] private Camera MainCamera;
        private void OnDrawGizmos()
        {
            if (MainCamera == null)
            {
                MainCamera = Camera.current;
            }

            if (ViewFallOrientationAxis)
            {
                DrawFallOrientationAxis();
            }

            //BODY DIRECTION
            if (State == RagdollState.Ragdolled && ViewBodyDirection)
            {
                Handles.Label(Hips.position + MainCamera.transform.right * 1f, "Ragdoll Body Direction");
                if (GetUpFromBelly)
                {
                    Handles.color = Color.cyan;
                    Handles.ArrowHandleCap(0, Hips.position + MainCamera.transform.right * 1f, Quaternion.LookRotation(BodyDirection()), 0.5f, EventType.Repaint);
                }
                else
                {
                    Handles.color = Color.white;
                    Handles.ArrowHandleCap(0, Hips.position + MainCamera.transform.right * 1f, Quaternion.LookRotation(BodyDirection()), 0.5f, EventType.Repaint);
                }
            }

            if (AllBones != null)
            {
                //DRAW BONES OUTLINE
                if (ViewHumanBodyBones)
                {
                    foreach (var CurrentBone in AllBones)
                    {
                        if (CurrentBone.transform.parent == null)
                            continue;
                        if (CurrentBone.transform.parent == transform)
                            continue;
                        float distparent = Vector3.Distance(CurrentBone.position, CurrentBone.transform.parent.position);
                        Vector3 direction = CurrentBone.transform.parent.position - CurrentBone.position;
                        if (State == RagdollState.Animated)
                        {
                            Handles.color = Color.yellow;
                            Handles.DrawDottedLine(CurrentBone.position, CurrentBone.transform.parent.position, 0.3f);
                            Gizmos.color = Color.red;
                            Gizmos.DrawSphere(CurrentBone.position, 0.02f);
                        }
                        else
                        {
                            Handles.color = Color.grey;
                            Handles.DrawDottedLine(CurrentBone.position, CurrentBone.transform.parent.position, 0.3f);
                        }
                    }
                }



                //DRAW PHYSICS
                if (ViewBodyPhysics)
                {
                    foreach (var CurrentBone in RagdollBones)
                    {
                        if (!CurrentBone)
                            continue;
                        if (CurrentBone.transform.parent == null)
                            continue;
                        if (CurrentBone.transform.parent == transform)
                            continue;
                        if (State == RagdollState.Ragdolled)
                        {
                            Color green = new Color(0, 1, 0, .5f);
                            Gizmos.color = green;
                            Gizmos.DrawSphere(CurrentBone.position + CurrentBone.transform.up * 0.2f, 0.05f);

                            Gizmos.color = green;
                            Gizmos.DrawLine(CurrentBone.position, CurrentBone.position + CurrentBone.transform.up * 0.2f);
                        }
                        else
                        {
                            Gizmos.color = Color.gray;
                            Gizmos.DrawSphere(CurrentBone.position + CurrentBone.transform.up * 0.2f, 0.05f);
                            Gizmos.DrawWireSphere(CurrentBone.position + CurrentBone.transform.up * 0.2f, 0.05f);
                        }
                    }
                }



            }
        }
        private void DrawFallOrientationAxis()
        {
            if (Hips == null) return;

            Vector3 axisDirection = GetHipsAxisDirection(FallOrientationAxis);
            LayerMask groundMask = LayerMask.GetMask("Default", "Terrain", "Walls");
            bool isAxisTouchingGround = Physics.Raycast(Hips.position, axisDirection, 0.5f, groundMask);

            Handles.color = isAxisTouchingGround ? Color.green : Color.yellow;
            Handles.ArrowHandleCap(0, Hips.position, Quaternion.LookRotation(axisDirection), 0.5f, EventType.Repaint);
            Handles.Label(Hips.position + axisDirection * 0.55f, isAxisTouchingGround ? "Belly (Ground)" : "Belly");
        }
#endif


    }

}