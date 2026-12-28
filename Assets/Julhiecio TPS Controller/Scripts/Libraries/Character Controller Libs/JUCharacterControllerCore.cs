using System.Collections;
using System.Collections.Generic;
using JU;
using JUTPS.ActionScripts;
using JUTPS.CameraSystems;
using JUTPS.ExtendedInverseKinematics;
using JUTPS.InventorySystem;
using JUTPS.ItemSystem;
using JUTPS.PhysicsScripts;
using JUTPS.WeaponSystem;
using UnityEngine;
using UnityEngine.Events;

namespace JUTPS.CharacterBrain
{

    public class JUCharacterBrain : MonoBehaviour
    {
        private Animator _anim;
        private Collider _coll;
        private Rigidbody _rb;
        private IHealth _health;

        private Weapon _leftHandWeaponCache;
        private Weapon _rightHandWeaponCache;
        private MeleeWeapon _leftHandMeleeWeaponCache;
        private MeleeWeapon _rightHandMeleeWeaponCache;
        private DriveVehicles _driveVehicles;

        private Quaternion ForwardOrientation;
        private Quaternion lastDirectionTransformRotation;

        //ESSENTIALS
        public Vector3 UpDirection { get; set; }
        public Quaternion UpOrientation { get; private set; }

        public JUCameraController MyPivotCamera { get; set; }
        public Camera ViewCamera => MyPivotCamera != null ? MyPivotCamera.mCamera : null;
        public bool IsUsingFirstPersonCamera => MyPivotCamera != null && MyPivotCamera is FPSCameraController && MyPivotCamera.isActiveAndEnabled;

        //ADDITIONALS
        public bool AllowBareHands = true;
        public AdvancedRagdollController Ragdoller { get; private set; }
        public JUFootPlacement FootPlacerIK { get; private set; }
        public JUInventory Inventory { get; private set; }
        public Damager LeftHandDamager { get; private set; }
        public Damager RightHandDamager { get; private set; }
        public Damager LeftFootDamager { get; private set; }
        public Damager RightFootDamager { get; private set; }

        public enum MovementMode { Free, AwaysInFireMode, JuTpsClassic }

        //MOVEMENT VARIABLES
        public float VelocityMultiplier { get; set; }
        public float VerticalY { get; set; }
        public float HorizontalX { get; set; }
        public Transform DirectionTransform { get; private set; }

        //ROTATION VARIABLES
        protected float BodyRotation;
        protected float IdleTurn;
        protected Vector3 EulerRotation;
        protected Quaternion DesiredCameraRotation;
        private Vector3 DesiredDirection;
        //JUMP INERT
        protected float LastX, LastY, LastVelMult;

        //STEP CORRECTION VARIABLES
        protected RaycastHit _stepHit;
        protected RaycastHit FootStepHit;
        protected bool AdjustHeight;
        private bool GoToStepPosition;
        private Vector3 StartStepUpCharacterPosition, StepPosition;
        private float GoingToStepTime;

        //COLLIDER SLIPNESS
        // Multiplied by the ground friction.
        private const float GroundedFriction = 5;
        private bool UseColliderSlipness;

        //MOVEMENT
        [Header("Movement Settings")]
        public MovementMode LocomotionMode;
        public bool SetRigidbodyVelocity = true;
        public float FireModeMaxTime = 1;
        public float Speed = 3;

        public float WalkSpeed = 0.5f;
        public float CrouchSpeed = 0.4f;
        public float RunSpeed = 1.5f;

        public float SprintingSpeedMax = 3f;
        public float SprintingAcceleration = 2;
        public float SprintingDeceleration = 0.6f;

        public float RotationSpeed = 2;
        public float JumpForce = 3f;
        public float StoppingSpeed = 2;
        public float AirInfluenceControll = 0.5f;
        public float MaxWalkableAngle = 45;
        public float ColliderSlipness;
        public bool CurvedMovement = true;
        public bool LerpRotation = false;
        public bool BodyInclination = true;
        public float BodyInclinationMultiplier = 1;
        public bool MovementAffectsWeaponAccuracy;
        public float OnMovePrecision = 4;
        public Vector3 LookAtPosition;



        //RUN IMPULSE / SPRINT
        public bool SprintingSkill = true;
        protected bool CanSprint = true;
        protected bool ReachedMaxSprintSpeed = false;
        protected float CurrentSprintSpeedIntensity;
        public bool SprintOnRunButton = true;
        public bool UnlimitedSprintDuration = true;

        //GROUND ANGLE DESACELERATION
        public bool GroundAngleDesaceleration = true;
        public float GroundAngleDesacelerationMultiplier = 1.5f;
        protected float SlidingVelocity;
        public float GroundAngle;
        public Vector3 GroundNormal;
        public Vector3 GroundPoint;
        //ROOT MOTION
        public bool RootMotion = false;
        public float RootMotionSpeed = 1;
        public bool RootMotionRotation = false;
        public Vector3 RootMotionDeltaPosition;

        // Root Motion Turns
        public bool EnableRootMotionTurns = true;
        public float AngleToRootMotionTurns = 90;

        private bool isRMTurning;
        float RM_DesiredAngle;
        Vector3 RM_TargetDirection;

        // Start Motion
        public bool EnableStartAndStopAnimations;
        public string StartMovingAnimationStateName = "Idle To Sprint";
        public string StopMovingAnimationStateName = "Sprint to Idle";

        [Header("Default Event Options")]
        public bool RagdollWhenDie;
        //EVENTS
        public JUCharacterEvents Events;

        // Returns true when the attack was done by another system, the animator attack is not played.
        public System.Func<bool> CustomMeleeAttack { get; set; }

        // Lets another system hold the shot input, like waiting for the weapon to be raised.
        public delegate void ShotInputControl(ref bool shotInput, ref bool shotInputDown);
        public ShotInputControl CustomShotInput { get; set; }

        public Animator anim
        {
            get
            {
                if (!_anim)
                    _anim = GetComponent<Animator>();

                return _anim;
            }
        }

        public Rigidbody rb
        {
            get
            {
                if (!_rb)
                    _rb = GetComponent<Rigidbody>();

                return _rb;
            }
        }

        public Collider coll
        {
            get
            {
                if (!_coll)
                    _coll = GetComponent<Collider>();

                return _coll;
            }
        }

        public IHealth CharacterHealth
        {
            get
            {
                if (_health == null)
                    _health = GetComponent<IHealth>();

                return _health;
            }
        }

        [System.Serializable]
        public struct JUCharacterEvents
        {
            private bool isRunning;

            public UnityEvent OnDeath, OnRessurect, OnRun, OnStartRun, OnEndRun, OnSprinting, OnRoll, OnJump, OnCrouch, OnGetUp, OnStartMoving, OnIdle, OnEnterFireMode, OnExitFireMode, OnPunch;
            private bool calledRun, calledOnSprinting, calledStartMoving, calledStopMoving, calledOnFireMode, calledOnExitFireMode;
            public void UpdateRuntimeEventsCallbacks(JUCharacterBrain juchar)
            {
                if (isRunning != (juchar.IsRunning))
                {
                    isRunning = (juchar.IsRunning);
                    if (isRunning)
                    {
                        OnStartRun.Invoke();
                    }
                    else
                    {
                        OnEndRun.Invoke();
                    }
                }

                //Run Event
                if (juchar.IsRunning && calledRun == false) { OnRun.Invoke(); } else if (calledRun == true) { calledRun = false; }
                //Sprint Event
                if (juchar.IsSprinting && calledOnSprinting == false) { OnSprinting.Invoke(); } else if (calledOnSprinting == true) { calledOnSprinting = false; }
                //Start Move Event
                if (juchar.IsMoving && calledStartMoving == false) { OnStartMoving.Invoke(); } else if (calledStartMoving == true) { calledStartMoving = false; }
                //Stop Move/Idle Event
                if (juchar.IsMoving == false && calledStopMoving == false) { OnIdle.Invoke(); } else if (calledStopMoving == true) { calledStopMoving = false; }
                //Fire Mode Event
                if (juchar.FiringMode && calledOnFireMode == false) { OnEnterFireMode.Invoke(); } else if (calledOnFireMode == true) { calledOnFireMode = false; }
                //Exit Fire Mode Event
                if (juchar.FiringMode == false && calledOnExitFireMode == false) { OnExitFireMode.Invoke(); } else if (calledOnExitFireMode == true) { calledOnExitFireMode = false; }
            }
            public void SetEventListeners(JUCharacterBrain juchar)
            {
                OnRoll.AddListener(juchar._Roll);
                OnJump.AddListener(juchar._Jump);
                OnCrouch.AddListener(juchar._Crouch);
                OnGetUp.AddListener(juchar._GetUp);
                OnPunch.AddListener(juchar._DoPunch);
            }
            public void RemoveEventListeners(JUCharacterBrain juchar)
            {
                OnRoll.RemoveListener(juchar._Roll);
                OnJump.RemoveListener(juchar._Jump);
                OnCrouch.RemoveListener(juchar._Crouch);
                OnGetUp.RemoveListener(juchar._GetUp);
                OnPunch.RemoveListener(juchar._DoPunch);

            }
        }

        [Header("Ground Check Settings")]
        public LayerMask WhatIsGround;
        public float GroundCheckRadius = 0.1f;
        public float GroundCheckHeighOfsset = 0.1f;
        public float GroundCheckSize = 0.5f;

        [Header("Wall Check Settings")]
        public LayerMask WhatIsWall;
        public float WallRayHeight = 1f;
        public float WallRayDistance = 0.6f;

        [Header("Step Settings")]
        public bool EnableStepCorrection = true;
        public float UpStepSpeed = 5;
        public LayerMask StepCorrectionMask;
        public float FootstepHeight = 0.4f;
        public float ForwardStepOffset = 0.6f;
        public float StepHeight = 0.02f;
        public float MaxStepAngle = 10;
        public bool EnableUngroundedStepUp = true;
        public float UngroundedStepUpSpeed = 4;
        public float UngroundedStepUpRayDistance = 0.1f;
        public float StoppingTimeOnStepPosition = 0.5f;

        [Header("Animator Parameters")]
        public JUAnimatorParameters AnimatorParameters;

        [Header("Item Management Settings")]
        public GameObject PivotItemRotation;
        public WeaponAimRotationCenter WeaponHoldingPositions;

        [HideInInspector] public JUHoldableItem HoldableItemInUseRightHand, HoldableItemInUseLeftHand;

        protected int CurrentItemIDRightHand = -1, CurrentItemIDLeftHand = -1; // [-1] = Hand
        [Header("Fire Mode Settings")]
        public PressAimMode AimMode;
        public float FireModeWalkSpeed = 0.5f, FireModeRunSpeed = 1.3f, FireModeCrouchSpeed = 0.5f;
        public enum PressAimMode { HoldToAim, OnePressToAim }

        //Animator Layers Weight
        protected float IsArmedWeight { get; set; }
        protected float LegsLayerWeight { get; set; }
        protected float BothArmsLayerWeight { get; set; }
        protected float RightArmLayerWeight { get; set; }
        protected float LeftArmLayerWeight { get; set; }
        protected float WeaponSwitchLayerWeight { get; set; }
        protected float WeaponSwitchingCurrentTime { get; set; }

        //Hand IK Targets
        public Transform IKPositionRightHand;
        public Transform IKPositionLeftHand;
        public Transform RightHandIKPositionTarget;
        public Transform LeftHandIKPositionTarget;
        //Bones
        public Transform HumanoidSpine;
        public Transform RightFootBone { get; private set; }
        public Transform LeftFootBone { get; private set; }

        public float LookWeightIK { get; set; }
        public float ArmsWeightIK { get; set; }
        public float LeftHandWeightIK { get; set; }
        public float RightHandWeightIK { get; set; }

        //FIRE MODE Timer
        [HideInInspector] public float CurrentTimeToDisableFireMode;
        private float CurrentTimeToDisableThrowStance;
        private int CurrentThrowLayer;

        private Collider[] _hitBoxes;

        public IEnumerable<Collider> HitBoxes
        {
            get => _hitBoxes;
        }

        public bool IsDead { get; private set; }
        private int layerBeforeDeath;
        public bool DisableAllMove { get; set; }
        public bool CanMove { get; set; } = true;
        public bool CanRotate { get; set; } = true;
        public bool IsMoving { get; protected set; }
        public bool IsRunning { get; set; }
        public bool IsSprinting { get; set; }
        public bool IsCrouched { get; set; }
        public bool IsProne { get; protected set; }
        public bool CanJump { get; set; }
        public bool IsJumping { get; set; }
        public bool IsGrounded { get; set; } = true;
        public bool IsSliding { get; set; }
        public bool IsMeleeAttacking { get; set; }
        public bool IsPunching { get; set; }
        public bool IsItemEquiped { get; set; }
        public bool IsDualWielding { get; set; }
        public bool IsAiming { get; set; } = false;
        public bool FiringMode { get; set; } = false;
        public bool FiringModeIK { get; set; } = true;
        public bool IsInThrowStance { get; private set; }
        public bool ToPickupItem { get; set; }
        public bool IsRolling { get; set; }
        public bool IsRagdolled { get; set; }

        public bool UsedItem { get; set; }
        public bool IsReloading { get; set; }
        public bool WallAHead { get; set; }
        public bool IsWeaponSwitching { get; set; }
        public bool InverseKinematics { get; set; } = true;

        // Default root motion usage.
        private bool usesRootmotion;
        private bool usesRootmotionRotation;

        public bool UsesRootmotion { get { return usesRootmotion; } }
        public bool UsesRootmotionRotation { get { return usesRootmotionRotation; } }

        /// <summary>
        /// Return true if is the main player character.
        /// </summary>
        public bool IsPlayer
        {
            get
            {
                return gameObject.CompareTag("Player");
            }
        }

        /// <summary>
        /// The current weapon in use on right hand.
        /// </summary>
        public Weapon RightHandWeapon
        {
            get
            {
                if (_rightHandWeaponCache != HoldableItemInUseRightHand)
                {
                    _rightHandWeaponCache = HoldableItemInUseRightHand ? HoldableItemInUseRightHand as Weapon : null;
                }

                return _rightHandWeaponCache;
            }
        }

        /// <summary>
        /// The current weapon in use on left hand.
        /// </summary>
        public Weapon LeftHandWeapon
        {
            get
            {
                if (_leftHandWeaponCache != HoldableItemInUseLeftHand)
                {
                    _leftHandWeaponCache = HoldableItemInUseLeftHand ? HoldableItemInUseLeftHand as Weapon : null;
                }

                return _leftHandWeaponCache;
            }
        }

        /// <summary>
        /// The current melee weapon in use on right hand.
        /// </summary>
        public MeleeWeapon RightHandMeleeWeapon
        {
            get
            {
                if (_rightHandMeleeWeaponCache != HoldableItemInUseRightHand)
                {
                    _rightHandMeleeWeaponCache = HoldableItemInUseRightHand ? HoldableItemInUseRightHand as MeleeWeapon : null;
                }

                return _rightHandMeleeWeaponCache;
            }
        }

        /// <summary>
        /// The current melee weapon in use on left hand.
        /// </summary>
        public MeleeWeapon LeftHandMeleeWeapon
        {
            get
            {
                if (_leftHandMeleeWeaponCache != HoldableItemInUseLeftHand)
                {
                    _leftHandMeleeWeaponCache = HoldableItemInUseLeftHand ? HoldableItemInUseLeftHand as MeleeWeapon : null;
                }

                return _leftHandMeleeWeaponCache;
            }
        }

        /// Return true if the character is driving a vehicle.
        /// Add a <see cref="DriveVehicles"/> to the character to able drive vehicles.
        /// </summary>
        public bool IsDriving
        {
            get
            {
                if (DriveVehicles)
                {
                    return DriveVehicles.IsDriving;
                }

                return false;
            }
        }

        /// <summary>
        /// The component of the character that allow to drive vehicles.
        /// </summary>
        public DriveVehicles DriveVehicles
        {
            get
            {
                if (!_driveVehicles)
                {
                    _driveVehicles = GetComponent<DriveVehicles>();
                }

                return _driveVehicles;
            }
        }

        #region Unity Standard Functions

        private void OnEnable()
        {
            Events.SetEventListeners(this);
            Events.OnStartRun.AddListener(StartSprintAnimation);
            Events.OnEndRun.AddListener(StopSprintAnimation);
        }
        private void OnDisable()
        {
            Events.RemoveEventListeners(this);
            Events.OnStartRun.RemoveListener(StartSprintAnimation);
            Events.OnEndRun.RemoveListener(StopSprintAnimation);
        }
        private void OnDestroy()
        {
            if (PivotItemRotation != null) Destroy(PivotItemRotation);
        }
        protected virtual void Awake()
        {
            // Change/Reset states
            CanMove = true;
            CanRotate = true;
            UpDirection = Vector3.up;
            UpOrientation = Quaternion.identity;
            ForwardOrientation = Quaternion.identity;
            lastDirectionTransformRotation = Quaternion.identity;

            // Save initial state of rootmotion
            if (RootMotion) usesRootmotion = true;
            if (RootMotionRotation) usesRootmotionRotation = true;


            if (WhatIsGround == 0) WhatIsGround = LayerMask.GetMask("Default", "Terrain", "Walls", "VehicleMeshCollider", "Vehicle");
            if (WhatIsWall == 0) WhatIsWall = LayerMask.GetMask("Default", "Terrain", "Walls", "VehicleMeshCollider", "Vehicle");

            // Generate Direction Transform
            DirectionTransform = CreateEmptyTransform("Direction Transform", transform.position, transform.rotation, transform, false);

            // Generate Inverse Kinematics Transforms
            LeftHandIKPositionTarget = CreateEmptyTransform("Left Hand Target", transform.position, transform.rotation, transform, false);
            RightHandIKPositionTarget = CreateEmptyTransform("Right Hand Target", transform.position, transform.rotation, transform, false);

            IKPositionLeftHand = CreateEmptyTransform("Left Hand IK Position", transform.position, transform.rotation, transform, true);
            IKPositionRightHand = CreateEmptyTransform("Right Hand IK Position", transform.position, transform.rotation, transform, true);

            //Disable IK and Firing Mode
            FiringMode = false; ArmsWeightIK = 0;

            // Get character hitboxes
            _hitBoxes = GetComponentsInChildren<Collider>();

            // Setup hitbox physic collision ignore
            foreach (Collider hitbox in _hitBoxes)
            {
                if (hitbox != coll) Physics.IgnoreCollision(coll, hitbox);
            }

            SetupColliderSlipness();


            // Get Item Aim Rotation Center
            PivotItemRotation = GetComponentInChildren<WeaponAimRotationCenter>().gameObject;
            WeaponHoldingPositions = PivotItemRotation.GetComponentInChildren<WeaponAimRotationCenter>();


            // Start with no item selected
            CurrentItemIDRightHand = -1;
            HoldableItemInUseRightHand = null;

            if (IsPlayer)
            {
#if UNITY_2022_2_OR_NEWER
                MyPivotCamera = FindAnyObjectByType<JUCameraController>();
#else
                MyPivotCamera = FindObjectOfType<JUCameraController>();
#endif
            }

            // Get last character spine bone
            if (HumanoidSpine == null) { HumanoidSpine = anim.GetLastSpineBone(); }

            // Get Foot Bones
            if (LeftFootBone == null || RightFootBone == null)
            {
                LeftFootBone = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                RightFootBone = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            }

            //Get Damagers
            if (LeftHandDamager == null)
            {
                LeftHandDamager = GetLeftHandDamager();
            }
            if (RightHandDamager == null)
            {
                RightHandDamager = GetRightHandDamager();
            }
            if (LeftFootDamager == null)
            {
                LeftFootDamager = GetLeftFootDamager();
            }
            if (RightFootDamager == null)
            {
                RightFootDamager = GetRightFootDamager();
            }

            if (CharacterHealth != null)
            {
                CharacterHealth.OnDeath += DisableDamagers;
                CharacterHealth.OnDeath += KillCharacter;
                CharacterHealth.OnResetHealth += RessurectCharacter;
            }

            // Get Inventory
            if (TryGetComponent(out JUInventory juInventory)) { Inventory = juInventory; }

            // Get Ragdoller
            if (TryGetComponent(out AdvancedRagdollController ragdollerController)) { Ragdoller = ragdollerController; }

            // Get JU Foot Placer
            if (TryGetComponent(out JUFootPlacement footplacer)) { FootPlacerIK = footplacer; }
        }

        protected virtual void Start()
        {

        }

        #endregion



        #region Utilities Functions
        public Vector3 GetLookPosition()
        {
            Vector3 position = LookAtPosition;

            if (MyPivotCamera && MyPivotCamera.mCamera)
            {
                if (position != Vector3.zero)
                {
                    return position;
                }

                position = MyPivotCamera.mCamera.transform.position + (MyPivotCamera.mCamera.transform.forward * 100);
            }

            return position;
        }
        public Vector3 GetLookDirectionEulerAngles()
        {
            if (MyPivotCamera && MyPivotCamera.mCamera && LookAtPosition == Vector3.zero)
            {
                return MyPivotCamera.mCamera.transform.eulerAngles;
            }

            Vector3 direction = LookAtPosition - PivotItemRotation.transform.position;

            if (direction.magnitude < 0.01f)
            {
                return Vector3.zero;
            }

            direction /= direction.magnitude;
            return Quaternion.LookRotation(direction).eulerAngles;
        }
        public Vector3 GetCurrentWeaponLookDirection(bool RightHand = true)
        {
            Vector3 direction = Vector3.up;
            if (RightHand)
            {
                if (RightHandWeapon != null)
                {
                    Vector3 shootDirectionRight = (GetLookPosition() - RightHandWeapon.Shoot_Position.position).normalized;
                    direction = shootDirectionRight;
                }
            }
            else
            {
                if (LeftHandWeapon != null)
                {
                    Vector3 shootDirectionLeft = (GetLookPosition() - LeftHandWeapon.Shoot_Position.position).normalized;
                    direction = shootDirectionLeft;
                }
            }
            return direction;
        }

        public void SetForwardOrientation(Quaternion forwardRotation)
        {
            ForwardOrientation = forwardRotation;
        }
        public Quaternion GetForwardOrientation()
        {
            Quaternion orientation = (!ViewCamera || ForwardOrientation != Quaternion.identity) ? ForwardOrientation : ViewCamera.transform.rotation;

            if (!IsPlayer && MyPivotCamera != null)
            {
                MyPivotCamera = null;
                MyPivotCamera = null;
                orientation = ForwardOrientation;
            }

            return orientation;
        }
        public virtual void ResetDefaultLayersWeight(float Speed = 0, bool LegLayerException = false, bool RightArmLayerException = false, bool LeftArmLayerException = false, bool BothArmsLayerException = false, bool WeaponSwitchLayerException = false)
        {
            if (Speed == 0)
            {
                if (!LegLayerException) LegsLayerWeight = 0;
                if (!RightArmLayerException) RightArmLayerWeight = 0;
                if (!LeftArmLayerException) LeftArmLayerWeight = 0;
                if (!BothArmsLayerException) BothArmsLayerWeight = 0;
                if (!WeaponSwitchLayerException) WeaponSwitchLayerWeight = 0;
            }
            else
            {
                if (!LegLayerException) LegsLayerWeight = Mathf.Lerp(LegsLayerWeight, 0, Speed * Time.deltaTime);
                if (!RightArmLayerException) RightArmLayerWeight = Mathf.Lerp(RightArmLayerWeight, 0, Speed * Time.deltaTime);
                if (!LeftArmLayerException) LeftArmLayerWeight = Mathf.Lerp(LeftArmLayerWeight, 0, Speed * Time.deltaTime);
                if (!BothArmsLayerException) BothArmsLayerWeight = Mathf.Lerp(BothArmsLayerWeight, 0, Speed * Time.deltaTime);
                if (!WeaponSwitchLayerException) WeaponSwitchLayerWeight = Mathf.Lerp(WeaponSwitchLayerWeight, 0, Speed * Time.deltaTime);
            }
        }
        public virtual void SetDefaultAnimatorsLayersWeight(JUAnimatorParameters parameters, float LegsWeight, float RightArmWeight, float LeftArmWeight, float BothArmsWeight, float WeaponSwitchWeight)
        {
            anim.SetLayerWeight(parameters._LegsLayerIndex, LegsWeight);
            anim.SetLayerWeight(parameters._RightArmLayerIndex, RightArmWeight);
            anim.SetLayerWeight(parameters._LeftArmLayerIndex, LeftArmWeight);
            anim.SetLayerWeight(parameters._BothArmsLayerIndex, BothArmsWeight);
            anim.SetLayerWeight(parameters._SwitchWeaponLayerIndex, WeaponSwitchWeight);
        }
        public Transform GetLastSpineBone()
        {
            if (anim == null) return null;
            Transform spine = anim.GetBoneTransform(HumanBodyBones.Head).parent.parent;
            return spine;
        }

        private Damager GetRightHandDamager()
        {
            if (RightHandDamager != null) return RightHandDamager;

            return GetHandDamager(HumanBodyBones.RightLowerArm);
        }

        private Damager GetLeftHandDamager()
        {
            if (LeftHandDamager != null) return LeftHandDamager;

            return GetHandDamager(HumanBodyBones.LeftLowerArm);
        }

        // The melee weapons in the hands have their own damagers.
        private Damager GetHandDamager(HumanBodyBones lowerArm)
        {
            foreach (Damager damager in anim.GetBoneTransform(lowerArm).GetComponentsInChildren<Damager>())
            {
                if (!damager.GetComponentInParent<MeleeWeapon>()) return damager;
            }

            return null;
        }

        private Damager GetLeftFootDamager()
        {
            if (LeftFootDamager != null) return LeftFootDamager;

            Transform leg = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            return leg.GetComponentInChildren<Damager>();
        }

        private Damager GetRightFootDamager()
        {
            if (RightFootDamager != null) return RightFootDamager;

            Transform leg = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            return leg.GetComponentInChildren<Damager>();
        }

        public void DisableDamagers()
        {
            if (LeftFootDamager != null) LeftFootDamager.gameObject.SetActive(false);
            if (RightFootDamager != null) RightFootDamager.gameObject.SetActive(false);
            if (LeftHandDamager != null) LeftHandDamager.gameObject.SetActive(false);
            if (RightHandDamager != null) RightHandDamager.gameObject.SetActive(false);
        }

        public void PhysicalIgnore(GameObject GameObjectToIgnore, bool ignore)
        {
            // Ignore ALL colliders of object
            Collider[] obj_colliders = GameObjectToIgnore.GetComponentsInChildren<Collider>(true);

            //No colliders
            if (obj_colliders.Length == 0) { Debug.Log("There is not colliders in " + GameObjectToIgnore.name + " to ignore"); return; }

            //Simple Ignore
            if (obj_colliders.Length == 1)
            {
                PhysicalIgnore(obj_colliders[0], ignore);
                return;
            }


            foreach (Collider obj_col in obj_colliders)
            {
                foreach (Collider hitbox in _hitBoxes)
                {
                    //Ignore
                    Physics.IgnoreCollision(obj_col, hitbox, ignore);
                }
            }
        }
        public void PhysicalIgnore(Collider col, bool ignore)
        {
            foreach (Collider hitbox in _hitBoxes) Physics.IgnoreCollision(col, hitbox, ignore);
        }

        protected Transform CreateEmptyTransform(string name = "New Transform", Vector3 position = default(Vector3), Quaternion rotation = default(Quaternion), Transform parent = null, bool hide = false)
        {
            Transform newTransform = new GameObject(name).transform;

            newTransform.position = position;
            newTransform.rotation = rotation;
            newTransform.parent = parent;

            if (hide)
            {
                newTransform.hideFlags = HideFlags.HideInHierarchy;
                newTransform.gameObject.hideFlags = HideFlags.HideAndDontSave;
            }

            return newTransform;
        }

        // In first person the body always follows the camera, the items can not disable the fire mode.
        protected bool IsBlockingFireMode(JUHoldableItem item)
        {
            if (item == null || IsUsingFirstPersonCamera) return false;

            return item.BlockFireMode;
        }
        #endregion

        #region Locomotion Functions

        public void SetMoveInput(float HorizontalInput, float VerticalInput, float Smooth = -1)
        {
            if (Smooth <= 0)
            {
                HorizontalX = HorizontalInput;
                VerticalY = VerticalInput;
            }
            else
            {
                HorizontalX = Mathf.Lerp(HorizontalX, HorizontalInput, Smooth * Time.deltaTime);
                VerticalY = Mathf.Lerp(VerticalY, VerticalInput, Smooth * Time.deltaTime);
            }
        }
        public virtual void Rotate(float HorizontalX, float VerticalY)
        {
            if (IsDriving == true || CanRotate == false)
                return;

            //Get the camera forward direction
            DesiredCameraRotation = GetForwardOrientation();

            //Rotation Direction
            DesiredDirection = new Vector3(HorizontalX, 0, VerticalY);

            // ---- BODY ROTATION ----
            Vector3 DesiredEulerAngles = transform.localEulerAngles;

            if (IsMoving)
            {
                // >>> Set Desired Direction

                //Look to desired direction
                if ((Mathf.Abs(HorizontalX) > 0.01f || Mathf.Abs(VerticalY) > 0.01f))
                {
                    DirectionTransform.rotation = DesiredCameraRotation * Quaternion.LookRotation(DesiredDirection.normalized);

                    //Prevent negative Vector.Up glitch
                    if (Vector3.Dot(transform.up, Vector3.up) < -0.989f)
                    {
                        DirectionTransform.rotation = lastDirectionTransformRotation;
                    }
                    else
                    {

                        lastDirectionTransformRotation = DirectionTransform.rotation;
                    }
                }

                if (LerpRotation)
                {
                    DesiredEulerAngles.y = Mathf.LerpAngle(DesiredEulerAngles.y, DirectionTransform.eulerAngles.y, (IsProne || IsCrouched ? 0.5f : 1) * RotationSpeed * Time.deltaTime);
                }
                else
                {
                    DesiredEulerAngles.y = Mathf.MoveTowardsAngle(DesiredEulerAngles.y, DirectionTransform.eulerAngles.y, (IsProne || IsCrouched ? 0.5f : 1) * 100 * RotationSpeed * Time.deltaTime);
                }
            }
            bool BlockFireModeCondition = IsBlockingFireMode(HoldableItemInUseRightHand);
            //Firing Mode Rotation
            if (FiringMode && BlockFireModeCondition == false && IsRolling == false) // >>> Firing Mode Rotation
            {
                if (ViewCamera != null)
                {
                    Vector3 aimPosition = LookAtPosition != Vector3.zero ? LookAtPosition : ViewCamera.transform.position + (ViewCamera.transform.forward * 100);
                    LookRotationToAimPosition(aimPosition, RotationSpeed, UpOrientation * Vector3.up);
                }
                else
                {
                    LookRotationToAimPosition(LookAtPosition, RotationSpeed, UpOrientation * Vector3.up);
                }
            }
            else           // >>> Free Mode Rotation
            {
                // Normal Rotation
                if (RootMotionRotation == false || RootMotion == false)
                {
                    if (CurvedMovement == true)
                    {
                        transform.localEulerAngles = DesiredEulerAngles;
                    }
                    else
                    {
                        if (Mathf.Abs(HorizontalX) > 0.01f || Mathf.Abs(VerticalY) > 0.01f)
                        {
                            //Force transform direction up to transform up
                            DirectionTransform.rotation = Quaternion.FromToRotation(DirectionTransform.up, UpDirection) * DirectionTransform.rotation;

                            transform.rotation = Quaternion.Lerp(transform.rotation, DirectionTransform.rotation, ((IsRolling) ? 1.5f * RotationSpeed : RotationSpeed) * Time.deltaTime);
                        }
                    }
                } //// >>> Force artificial rotation using Root Motion Rotation (Ungrounded and Rolling States can not rotate with only root motion)
                else if ((IsRolling == true || IsGrounded == false) && RootMotionRotation && (Mathf.Abs(HorizontalX) > 0.1f || Mathf.Abs(VerticalY) > 0.1f))
                {
                    transform.rotation = Quaternion.Lerp(transform.rotation, DirectionTransform.rotation, RotationSpeed * Time.deltaTime);
                }

                // >>> Apply Root Motion Artificial Smooth Rotation
                // This will prevent "no rotation" bugs
                if((RootMotionRotation == true && RootMotion == true) && (Mathf.Abs(HorizontalX) > 0.1f || Mathf.Abs(VerticalY) > 0.1f) && Mathf.Abs(DesiredRotationAngle()) < 30)
                {
                    transform.rotation = Quaternion.Lerp(transform.rotation, DirectionTransform.rotation, 1 * Time.deltaTime);
                }
            }

            //Adjust Up Rotation
            Quaternion Up_Direction = Quaternion.FromToRotation(transform.up, IsProne ? GroundNormal : UpDirection);
            UpDirection = (GroundNormal == Vector3.zero) ? Vector3.up : UpDirection;
            UpOrientation = Quaternion.Lerp(transform.rotation, Up_Direction * transform.rotation, IsGrounded ? 8 * Time.deltaTime : 2 * Time.deltaTime);
            transform.rotation = UpOrientation;

            //Force transform direction up to transform up
            DirectionTransform.rotation = Quaternion.FromToRotation(DirectionTransform.up, UpDirection) * DirectionTransform.rotation;
            Debug.DrawRay(DirectionTransform.position, DirectionTransform.forward);
        }
        public virtual void DoLookAt(Vector3 targetPosition = default(Vector3), float RotationSpeedMultiplier = 1, bool FreezeUpDirection = true)
        {
            transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.LookRotation(targetPosition - transform.position), RotationSpeedMultiplier * RotationSpeed * Time.deltaTime);
            if (FreezeUpDirection) transform.rotation = Quaternion.FromToRotation(transform.up, UpDirection) * transform.rotation;

        }
        public virtual void MoveForward(float SpeedMultiplier)
        {
            if (SetRigidbodyVelocity)
            {
                var localVelocity = transform.InverseTransformDirection(rb.linearVelocity);
                rb.linearVelocity = transform.forward * SpeedMultiplier * Speed + transform.up * localVelocity.y;
                rb.linearVelocity = rb.linearVelocity;
            }
            else
            {
                transform.Translate(Vector3.forward * SpeedMultiplier * Speed * Time.deltaTime, Space.Self);
            }
        }
        public virtual void Move(Vector3 Movement, float SpeedMultiplier)
        {
            if (SetRigidbodyVelocity)
            {
                rb.linearVelocity = Movement * SpeedMultiplier * Speed;
            }
            else
            {
                transform.Translate(Movement * SpeedMultiplier * Speed * Time.deltaTime, Space.World);
            }
        }
        public virtual void Move(Transform DirectionMovement, float SpeedMultiplier)
        {
            if (SetRigidbodyVelocity)
            {
                var localVelocity = DirectionMovement.InverseTransformDirection(rb.linearVelocity);
                rb.linearVelocity = DirectionMovement.forward * SpeedMultiplier * Speed + transform.up * localVelocity.y;
            }
            else
            {
                transform.Translate(DirectionMovement.forward * SpeedMultiplier * Speed * Time.deltaTime, Space.World);
            }
        }

        private Vector3 smoothedDesiredDirection;
        public Vector3 SmoothedDesiredDirection(float lerpSpeed = 10)
        {
            smoothedDesiredDirection = Vector3.Lerp(smoothedDesiredDirection, DirectionTransform.forward, lerpSpeed * Time.deltaTime);
            return smoothedDesiredDirection;
        }

        private void SetupColliderSlipness()
        {
            if (coll.sharedMaterial)
            {
                Debug.Log($"Collider Slipness has no effect on \"{name}\": its capsule collider already uses the \"{coll.sharedMaterial.name}\" physic material. Remove it to let Collider Slipness control the friction.", this);
                return;
            }

#if UNITY_6000_0_OR_NEWER
            coll.sharedMaterial = new PhysicsMaterial("Collider Slipness") { frictionCombine = PhysicsMaterialCombine.Multiply };
#else
            coll.sharedMaterial = new PhysicMaterial("Collider Slipness") { frictionCombine = PhysicMaterialCombine.Multiply };
#endif
            UseColliderSlipness = true;
            ColliderSlipnessController();
        }

        protected virtual void ColliderSlipnessController()
        {
            if (UseColliderSlipness == false) return;

            bool isMovingByVelocity = SetRigidbodyVelocity && (IsMoving || IsRolling);
            float maxFriction = IsGrounded && isMovingByVelocity == false ? GroundedFriction : 1;
            float friction = maxFriction * (1 - ColliderSlipness);

            coll.sharedMaterial.dynamicFriction = friction;
            coll.sharedMaterial.staticFriction = friction;
        }

        /// <summary>
        /// This function uses the DirectionTransform variable to apply force.
        /// </summary>
        /// <param name="SpeedMultiplier">Speed Multiplier</param>
        public virtual void MoveDirectional(float SpeedMultiplier)
        {
            if (SetRigidbodyVelocity)
            {
                var localVelocity = transform.InverseTransformDirection(rb.linearVelocity);

                rb.linearVelocity = SmoothedDesiredDirection(10) * SpeedMultiplier * Speed + transform.up * localVelocity.y;
            }
            else
            {
                transform.Translate(DirectionTransform.forward * SpeedMultiplier * Speed * Time.deltaTime, Space.World);
            }
        }
        public void InAirMovementControl(bool JumpInert = true)
        {
            if (IsGrounded)
            {
                if (JumpInert)
                {
                    LastX = HorizontalX;
                    LastY = VerticalY;
                    LastVelMult = VelocityMultiplier;
                    CanMove = true;
                }
            }
            else
            {
                transform.Translate(0, -1f * Time.deltaTime, 0);
                if (IsMoving)
                {
                    transform.Translate(DirectionTransform.forward * AirInfluenceControll / 2 * Time.deltaTime, Space.World);
                }
            }
        }
        protected virtual void LookRotationToAimPosition(Vector3 Position = default(Vector3), float RotationSpeed = 10, Vector3 Up_Direction = default(Vector3))
        {
            if (IsRolling == true) return;

            Vector3 lookAtPosition = Position;
            Vector3 lookingDirection = (lookAtPosition - transform.position).normalized;

            transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.FromToRotation(transform.forward, lookingDirection) * transform.rotation, 3 * RotationSpeed * Time.fixedDeltaTime);
            transform.rotation = Quaternion.FromToRotation(transform.up, (Up_Direction != Vector3.zero) ? Up_Direction : Vector3.up) * transform.rotation;
        }
        protected virtual void FireModeTimer(bool ShotInput, bool AimInput)
        {
            //Fire Mode Timer
            if (CurrentTimeToDisableFireMode < FireModeMaxTime && FiringMode == true && IsMeleeAttacking == false && IsReloading == false && IsAiming == false && ShotInput == false && AimInput == false)
            {
                CurrentTimeToDisableFireMode += Time.deltaTime;
                if (CurrentTimeToDisableFireMode >= FireModeMaxTime)
                {
                    FiringMode = false;
                    FiringModeIK = false;
                    CurrentTimeToDisableFireMode = 0;
                }
                //Aiming Disable FireMode Timer 
                if (IsAiming) CurrentTimeToDisableFireMode = 0;
            }
            else
            {
                CurrentTimeToDisableFireMode = 0;
            }
        }
        protected virtual void DoFireModeMovement(bool FiringMode)
        {
            if (IsDriving == true || FiringMode == false || IsRolling) return;

            //Movement
            if (CanMove && IsGrounded)
            {
                MoveDirectional(VelocityMultiplier);
            }

            IsArmedWeight = Mathf.Lerp(IsArmedWeight, 1, 5 * Time.deltaTime);

            //Running Firing Mode State
            if (IsRunning == true && IsSprinting == false && IsCrouched == false && WallAHead == false && IsGrounded == true && IsMoving == true)
            {
                VelocityMultiplier = Mathf.Lerp(VelocityMultiplier, FireModeRunSpeed - GroundAngleDesacelerationValue(), 5 * Time.deltaTime);
            }
            //Walking Firing Mode State
            if (IsRunning == false && IsSprinting == false && IsCrouched == false && WallAHead == false && IsGrounded == true && IsMoving == true)
            {
                VelocityMultiplier = Mathf.Lerp(VelocityMultiplier, FireModeWalkSpeed - GroundAngleDesacelerationValue(), 5 * Time.deltaTime);
            }
            //Crouch Fire Mode State
            if (IsRunning == false && IsSprinting == false && IsCrouched == true && WallAHead == false && IsGrounded == true && IsMoving == true)
            {
                VelocityMultiplier = Mathf.Lerp(VelocityMultiplier, FireModeCrouchSpeed - GroundAngleDesacelerationValue(), 5 * Time.deltaTime);
            }
            if (IsMoving == false)
            {
                VelocityMultiplier = Mathf.Lerp(VelocityMultiplier, 0f, 5 * Time.deltaTime);
            }

            //Disable Run Impulse / Sprinting
            ReachedMaxSprintSpeed = false;
            CanSprint = true;
            CurrentSprintSpeedIntensity = 0;
            IsSprinting = false;
        }
        protected virtual void DoFreeMovement(bool FiringMode)
        {
            if (IsDriving || FiringMode) return;

            IsArmedWeight = Mathf.Lerp(IsArmedWeight, 0, 3 * Time.deltaTime);

            //>>> Set Rigidbody Movement 
            if (IsGrounded && CanMove && !RootMotion)
            {
                if (CurvedMovement == true)
                {
                    MoveForward(VelocityMultiplier);
                }
                else
                {
                    Move(DirectionTransform, VelocityMultiplier);
                }
            }
            // Run Impulse / Sprinting
            Sprinting();
            // Locomotion Speed Controller
            if (IsMoving && IsMeleeAttacking == false && IsPunching == false)
            {
                // >>> Walk State
                if (IsRunning == false && IsSprinting == false && IsCrouched == false && WallAHead == false)
                {
                    VelocityMultiplier = Mathf.Lerp(VelocityMultiplier, WalkSpeed - GroundAngleDesacelerationValue(), 6 * Time.deltaTime);
                    IsSprinting = false;
                }
                // Crouch State
                if (IsCrouched == true && IsRunning == false && WallAHead == false)
                {
                    VelocityMultiplier = Mathf.Lerp(VelocityMultiplier, CrouchSpeed - GroundAngleDesacelerationValue(), 6 * Time.deltaTime);
                    IsSprinting = false;
                }

                // >>> Fast Run/Sprint State
                if (IsRunning == true && IsSprinting == true && IsCrouched == false && WallAHead == false)
                {
                    VelocityMultiplier = Mathf.Lerp(VelocityMultiplier, RunSpeed - GroundAngleDesacelerationValue(), 6 * Time.deltaTime);
                }

                // >>> Slow Run State
                if (IsRunning == true && IsSprinting == false && IsCrouched == false && WallAHead == false)
                {
                    VelocityMultiplier = Mathf.Lerp(VelocityMultiplier, RunSpeed - GroundAngleDesacelerationValue(), 6 * Time.deltaTime);
                    IsSprinting = false;
                }

            }
            else
            {
                //Idle State
                if (IsGrounded)
                {
                    VelocityMultiplier = Mathf.MoveTowards(VelocityMultiplier, 0f, (StoppingSpeed + Mathf.Lerp(0, 0.5f, VelocityMultiplier)) * Time.deltaTime);
                }
                IsRunning = false;
                IsSprinting = false;
                ReachedMaxSprintSpeed = false;
                CurrentSprintSpeedIntensity = Mathf.MoveTowards(CurrentSprintSpeedIntensity, 0, 3 * Time.deltaTime);
                CanSprint = true;
            }

        }
        protected Vector3 WordSpaceToBlendTreeSpace(Vector3 LookAtPosition, Transform DirectionTransform)
        {
            Vector3 inputaxis = new Vector3();
            inputaxis = DirectionTransform.forward;

            float forwardBackwardsMagnitude = 0;
            float rightLeftMagnitude = 0;

            if (inputaxis.magnitude > 0)
            {
                //Forward Input Value
                Vector3 normalizedLookingAt = LookAtPosition - transform.position;
                normalizedLookingAt.Normalize();

                forwardBackwardsMagnitude = Mathf.Clamp(Vector3.Dot(inputaxis, normalizedLookingAt), -1, 1);

                //Righ Input Value
                Vector3 perpendicularLookingAt = new Vector3(normalizedLookingAt.z, 0, -normalizedLookingAt.x);
                rightLeftMagnitude = Mathf.Clamp(Vector3.Dot(inputaxis, transform.right), -1, 1);

                return new Vector3(rightLeftMagnitude, 0, forwardBackwardsMagnitude).normalized;
            }
            else
            {
                return inputaxis;
            }
        }
        protected virtual void CalculateBodyRotation(ref float bodyRotation)
        {
            if (IsMoving && BodyInclination && CanMove && !WallAHead && IsRolling == false)
            {
                if(isRMTurning == true)
                {
                    RootMotion = true; 
                    RootMotionRotation = true;
                    bodyRotation = Mathf.LerpAngle(bodyRotation, Mathf.Clamp(RM_DesiredAngle / 165, -1, 1), 6f * Time.deltaTime);

                    // Handle RootMotion Turns
                    if (Vector3.Dot(transform.forward, RM_TargetDirection) > 0.8f || IsRolling == true || VelocityMultiplier <= 0.1f)
                    {
                        // Reset RootMotion Default Settings
                        RootMotion = usesRootmotion;
                        RootMotionRotation = usesRootmotionRotation;
                        // End RootMotion Turn
                        isRMTurning = false;
                    }
                    return;
                }
                if (IsGrounded && FiringMode == false)
                {
                    bodyRotation = Mathf.LerpAngle(bodyRotation, BodyInclinationMultiplier * (DesiredRotationAngle() / 140), 4f * Time.deltaTime);

                    // Handle Root Motion Turns
                    if (EnableRootMotionTurns && Mathf.Abs(DesiredRotationAngle()) > AngleToRootMotionTurns && isRMTurning == false && IsRolling == false)
                    {
                        isRMTurning = true;
                        RM_DesiredAngle = DesiredRotationAngle();
                        RM_TargetDirection = DirectionTransform.forward.normalized;
                    }

                    // Artificial Root Motion Rotation
                    if (Mathf.Abs(DesiredRotationAngle()) < AngleToRootMotionTurns && RootMotionRotation == true && isRMTurning == false)
                    {
                        transform.rotation = Quaternion.Slerp(transform.rotation, DirectionTransform.rotation, RotationSpeed * Time.deltaTime);
                    }
                    
                }
                else
                {
                    bodyRotation = Mathf.Lerp(bodyRotation, 0f, 8 * Time.deltaTime);
                    isRMTurning = false;
                }
            }
            else
            {
                bodyRotation = Mathf.Lerp(bodyRotation, 0f, 8 * Time.deltaTime);
                isRMTurning = false;
            }
        }
        private void StartSprintAnimation()
        {
            if (StartMovingAnimationStateName == "" || EnableStartAndStopAnimations == false || Mathf.Abs(DesiredRotationAngle()) > 145) return;
            if (VelocityMultiplier < WalkSpeed+0.1f && (IsRunning || IsSprinting) && IsGrounded && IsRolling == false && IsRagdolled == false && IsDriving == false && FiringMode == false && IsMeleeAttacking == false)
            {
                anim.CrossFadeInFixedTime(StartMovingAnimationStateName, 0.16f, 0);
            }
        }
        private void StopSprintAnimation()
        {
            if (StopMovingAnimationStateName == "" || EnableStartAndStopAnimations == false) return;
            if ((IsMoving == false) && IsGrounded && IsRagdolled == false && IsDriving == false && FiringMode == false && IsRolling == false && IsMeleeAttacking == false)
            {
                // Creates a 0.16 second delay to do stopping animation
                if (IsInvoking(nameof(HandleStopMovingAnimation)) == false) Invoke(nameof(HandleStopMovingAnimation), 0.16f);
            }
        }
        private void HandleStopMovingAnimation()
        {
           if(IsMoving == false) anim.CrossFade(StopMovingAnimationStateName, 0.25f, 0);
        }

        [HideInInspector] private Vector3 oldEulerAngles;
        public void CalculateRotationIntensity(ref float RotationIntensity, float Multiplier = 2)
        {
            float diff = Multiplier * Vector3.SignedAngle(transform.forward, Quaternion.Euler(oldEulerAngles) * Vector3.forward, transform.up);

            RotationIntensity = Mathf.LerpAngle(RotationIntensity, diff, 5 * Time.deltaTime);

            oldEulerAngles = transform.eulerAngles;
        }

        protected float DesiredRotationAngle()
        {
            return Vector3.SignedAngle(transform.forward.normalized, DirectionTransform.forward.normalized, transform.up);
        }

        protected virtual void Sprinting()
        {
            if (SprintingSkill)
            {
                if (FiringMode)
                {
                    CurrentSprintSpeedIntensity = 0;
                    ReachedMaxSprintSpeed = true;
                }

                if (IsRunning && IsSprinting && IsPunching == false)
                {
                    if (CurrentSprintSpeedIntensity >= SprintingSpeedMax && UnlimitedSprintDuration == false)
                    {
                        ReachedMaxSprintSpeed = true;
                    }

                    //Speed Up
                    if (VelocityMultiplier <= SprintingSpeedMax && ReachedMaxSprintSpeed == false)
                    {
                        CurrentSprintSpeedIntensity = Mathf.Lerp(CurrentSprintSpeedIntensity, SprintingSpeedMax + 0.3f, SprintingAcceleration * Time.deltaTime);
                        VelocityMultiplier = Mathf.Lerp(VelocityMultiplier, CurrentSprintSpeedIntensity - GroundAngleDesacelerationValue(), 10 * Time.deltaTime);
                    }


                    //Speed Down
                    if (ReachedMaxSprintSpeed == true)
                    {
                        CurrentSprintSpeedIntensity -= SprintingDeceleration * Time.deltaTime;
                        VelocityMultiplier = CurrentSprintSpeedIntensity;

                        if (VelocityMultiplier < RunSpeed)
                        {
                            CanSprint = false;
                            IsSprinting = false;
                            ReachedMaxSprintSpeed = false;
                            CurrentSprintSpeedIntensity = RunSpeed;
                        }
                    }
                }

                //Run Impulse
                if (IsRunning && CanSprint == true && IsSprinting == false && SprintOnRunButton == false)
                {
                    IsSprinting = true;
                }
                CurrentSprintSpeedIntensity = Mathf.Clamp(CurrentSprintSpeedIntensity, RunSpeed, SprintingSpeedMax);
            }
        }


        protected virtual void GroundCheck()
        {
            //Ground Check
            if (IsDriving == false)
            {
                bool wasGrounded = IsGrounded;
                IsGrounded = false;
                Collider[] groundcheck = Physics.OverlapBox(transform.position + transform.up * GroundCheckHeighOfsset, new Vector3(GroundCheckRadius, GroundCheckSize, GroundCheckRadius), transform.rotation, WhatIsGround);
                if (groundcheck.Length != 0 && IsJumping == false)
                {
                    IsGrounded = true;
                }
                else if (wasGrounded == true)
                {
                    //Simulate Inert
                    if (!SetRigidbodyVelocity)
                    {
                        float missingSpeed = LastVelMult * Speed - Vector3.Dot(rb.linearVelocity, DirectionTransform.forward);

                        if (missingSpeed > 0)
                        {
                            rb.AddForce(DirectionTransform.forward * missingSpeed, ForceMode.VelocityChange);
                            VelocityMultiplier = 0;
                        }
                    }

                    if (AdjustHeight == false) IsGrounded = false;
                }
            }

            //Ground Angle Check
            RaycastHit hit;
            if (Physics.Raycast(transform.position + transform.up * 0.5f, -transform.up, out hit, 2, WhatIsGround))
            {
                GroundAngle = Vector3.Angle(Vector3.up, hit.normal);
                GroundNormal = hit.normal;
                GroundPoint = hit.point;
            }
            else
            {
                GroundNormal = Vector3.zero;
                GroundAngle = 0;
                GroundPoint = Vector3.zero;
            }
        }
        protected Vector3 GetGroundPoint()
        {
            if (Physics.Raycast(transform.position + transform.up * 0.5f, -transform.up, out RaycastHit hit, 1000, WhatIsGround))
            {
                GroundPoint = hit.point;
                return GroundPoint;
            }

            GroundPoint = Vector3.zero;
            return transform.position;
        }
        protected virtual void WallAHeadCheck()
        {
            //Wall in front
            RaycastHit HitFront;
            if (Physics.Raycast(transform.position + transform.up * WallRayHeight, DirectionTransform.forward, out HitFront, WallRayDistance, WhatIsWall))
            {
                WallAHead = true;
            }
            else
            {
                WallAHead = false;
            }
            if (WallAHead == true)
            {
                VelocityMultiplier = Mathf.Lerp(VelocityMultiplier, 0, 10 * Time.deltaTime);
                CurrentSprintSpeedIntensity = 0;
            }
        }
        protected virtual void SlopeSlide()
        {
            if (GroundAngle > MaxWalkableAngle && IsGrounded)
            {
                if (IsSliding == false)
                {
                    IsSliding = true;
                }
                else if (MaxWalkableAngle > 0)
                {
                    SlidingVelocity += Physics.gravity.y * Time.deltaTime;
                    transform.Translate(-GroundNormal * SlidingVelocity * Time.deltaTime, Space.World);
                    transform.Translate(Vector3.up * SlidingVelocity * Time.deltaTime, Space.World);

                }
            }
            else
            {
                SlidingVelocity = 0;
                IsSliding = false;
            }
        }

        protected float StepAngle()
        {
            float angle = 0;
            if (_stepHit.point != Vector3.zero)
            {
                angle = Vector3.Angle(transform.up, _stepHit.normal);
            }
            return angle;
        }
        public float GroundAngleDesacelerationValue()
        {
            if (GroundAngleDesaceleration == true && IsProne == false)
            {
                float value;
                float ClampGroundAngle = Mathf.Clamp(GroundAngle, 0, 60);

                if (IsRunning)
                {
                    value = ClampGroundAngle / 200;
                }
                else
                {
                    value = ClampGroundAngle / 700;
                }

                return value * GroundAngleDesacelerationMultiplier;
            }
            else { return 0f; }
        }

        protected virtual void StepCorrectionCalculation()
        {
            if (IsDriving || !CanMove) return;

            if (IsMoving && EnableUngroundedStepUp && IsGrounded == false && LeftFootBone != null && RightFootBone != null && UngroundedStepUpSpeed > 0 && WallAHead == false)
            {
                // Step detection
                if (Physics.SphereCast(transform.position + transform.up * FootstepHeight + transform.forward * ForwardStepOffset, ((CapsuleCollider)coll).radius / 2, -transform.up, out FootStepHit, UngroundedStepUpRayDistance, WhatIsGround) && GoToStepPosition == false) { if (FootStepHit.point.y > GroundPoint.y + StepHeight && FootStepHit.point.y > transform.position.y + StepHeight && StepAngle() < MaxStepAngle) { StepPosition = FootStepHit.point; GoToStepPosition = true; StartStepUpCharacterPosition = transform.position; } }
            }

            if (IsMoving && EnableStepCorrection && IsGrounded == true && WallAHead == false)
            {
                //Step height Correction
                if (Physics.Raycast(transform.position + transform.up * FootstepHeight + DirectionTransform.forward * ForwardStepOffset, -Vector3.up, out _stepHit, FootstepHeight - StepHeight, WhatIsGround) && AdjustHeight == false)
                {
                    if (_stepHit.point.y > transform.position.y && StepAngle() < MaxStepAngle)
                    {
                        AdjustHeight = true;
                    }
                }
                else
                {
                    _stepHit.point = transform.position;
                    AdjustHeight = false;
                }
            }
            if (!AdjustHeight) _stepHit.point = transform.position;
        }

        protected void ResetStepCorrection()
        {
            AdjustHeight = false;
            GoToStepPosition = false;
            GoingToStepTime = 0;
            StartStepUpCharacterPosition = transform.position;
            _stepHit.point = transform.position;
        }
        protected virtual void StepCorrectionMovement()
        {
            if (GoToStepPosition && EnableUngroundedStepUp)
            {
                GoingToStepTime = Mathf.MoveTowards(GoingToStepTime, (1f + StoppingTimeOnStepPosition), UngroundedStepUpSpeed * Time.deltaTime);
                transform.position = Vector3.Slerp(StartStepUpCharacterPosition, StepPosition, GoingToStepTime);
                if (IsJumping == false)
                {
                    anim.SetBool(AnimatorParameters.Grounded, true);
                    anim.SetFloat(AnimatorParameters.LandingIntensity, 1.5f);
                }
                if (GoingToStepTime >= (1f + StoppingTimeOnStepPosition))
                {
                    GoToStepPosition = false;
                    GoingToStepTime = 0;
                    StartStepUpCharacterPosition = transform.position;
                }
                if (GoingToStepTime < (1f + StoppingTimeOnStepPosition))
                {
                    VelocityMultiplier = 0;
                }

                return;
            }

            if (AdjustHeight && !IsDriving)
            {
                Vector3 playerStepPosition = transform.position;
                if (_stepHit.collider) playerStepPosition.y = _stepHit.point.y;

                transform.position = Vector3.Lerp(transform.position, playerStepPosition, UpStepSpeed * Time.deltaTime);

                if (transform.position.y > playerStepPosition.y + 0.005F)
                {
                    _stepHit.point = transform.position;
                    AdjustHeight = false;
                }
            }
        }

        protected virtual void ApplyRootMotionOnLocomotion()
        {
            if (RootMotion && IsGrounded == true && IsJumping == false && !FiringMode && !IsDriving)
            {
                if (Ragdoller != null) { if (Ragdoller.State != AdvancedRagdollController.RagdollState.Animated) return; }

                anim.updateMode = AnimatorUpdateMode.Fixed;
                RootMotionDeltaPosition = Vector3.Lerp(RootMotionDeltaPosition, anim.deltaPosition, 16 * Time.fixedDeltaTime);
                RootMotionDeltaPosition.y = 0;
                // The Animator does not return the delta position correctly in slow motion, root motion is only used when the Time Scale is 1.
                if (SetRigidbodyVelocity)
                {
                    if (Time.timeScale == 1)
                    {
                        rb.linearVelocity = (RootMotionDeltaPosition * Time.fixedDeltaTime) * 5000 * RootMotionSpeed + Vector3.up * rb.linearVelocity.y;
                    }
                    else
                    {
                        if (CurvedMovement)
                        {
                            rb.linearVelocity = transform.forward * VelocityMultiplier * Speed + Vector3.up * rb.linearVelocity.y;
                        }
                        else
                        {
                            rb.linearVelocity = DirectionTransform.forward * VelocityMultiplier * Speed + Vector3.up * rb.linearVelocity.y;
                        }
                    }
                }
                else
                {
                    transform.position += RootMotionDeltaPosition;
                }
                if (RootMotionRotation)
                {
                    Quaternion deltaRot = anim.deltaRotation; 
                    deltaRot.x = 0; 
                    deltaRot.z = 0;
                    transform.rotation *= deltaRot;
                }
            }
        }

        #endregion

        #region Character Actions Functions
        protected bool IsItemInputBlocked;
        private bool IsItemUsePressed;
        private int LastItemInputFrame;

        protected virtual void UseRightHandItem(bool ShotInput, bool ShotDownInput)
        {
            if (HoldableItemInUseRightHand == null)
            {
                ResetThrowLayerWeight();
                return;
            }

            // >>> If the right hand item is a gun or melee weapon > dont execute the function
            if ((HoldableItemInUseRightHand is Weapon) == true || (HoldableItemInUseRightHand is MeleeWeapon) == true)
            {
                ResetThrowLayerWeight();
                return;
            }


            if (!IsItemEquiped || IsRolling) return;

            //Disable Aiming
            IsAiming = false;
            bool canUseItem = false;


            // Throwable Item System
            if (HoldableItemInUseRightHand is ThrowableItem)
            {
                ThrowableItem throwable = (ThrowableItem)HoldableItemInUseRightHand;
                LineRenderer trajectoryLine = GetComponentInChildren<LineRenderer>(true);

                if (throwable.EnableDefaultThrowAnimation == false) return;

                bool useThrowStance = LocomotionMode == MovementMode.AwaysInFireMode ? IsInThrowStance : FiringMode;

                if (useThrowStance)
                {
                    if (ShotDownInput)
                    {
                        // Call the animation trigger > animation call the function to throw in the right time
                        anim.SetTrigger((HoldableItemInUseRightHand as ThrowableItem).AnimationTriggerParameterName);
                    }

                    SmoothThrowLayerWeight(throwable.ThrowAnimationLayer, 0.85f, throwable.TransitionLayerSpeed);

                    if (trajectoryLine != null)
                    {
                        // Draw Trajectory 
                        trajectoryLine.gameObject.SetActive(true);
                        Vector3 lookDirection = ViewCamera != null ? GetLookPosition() - ViewCamera.transform.position : throwable.GetWorldThrowDirection();
                        Vector3 throwImpulse = lookDirection.normalized * throwable.ThrowForce + transform.up * throwable.ThrowUpForce;
                        JUTrajectoryPredictionSystem.DrawTrajectory(trajectoryLine, throwable.gameObject, transform, throwable.GetWorldThrowPosition(), throwImpulse);
                    }
                }
                else
                {
                    SmoothThrowLayerWeight(throwable.ThrowAnimationLayer, 0, 6);

                    if (trajectoryLine != null)
                    {
                        trajectoryLine.gameObject.SetActive(false);
                    }
                }

                return;
            }

            //Continuous Item Using
            if (HoldableItemInUseRightHand.ContinuousUseItem)
            {
                if (ShotInput)
                {
                    if (IsRolling == false && IsDriving == false && HoldableItemInUseRightHand.CanUseItem)
                    {
                        UseEquipedItem();
                    }
                    else
                    {
                        HoldableItemInUseRightHand.StopUseItem();
                    }
                }
                else
                {
                    HoldableItemInUseRightHand.StopUseItem();
                }
            }
            else
            {
                //Sequencial Item Using
                if (ShotInput && HoldableItemInUseRightHand.IsUsingItem == false)
                {
                    if (IsRolling == false && IsDriving == false && canUseItem)
                    {
                        UseEquipedItem();
                    }
                    else
                    {
                        HoldableItemInUseRightHand.StopUseItem();
                    }
                }
                else
                {
                    HoldableItemInUseRightHand.StopUseItem();
                }

                //Reenable Use item
                HoldableItemInUseRightHand.StopUseItem();
            }
            if (HoldableItemInUseRightHand.ContinuousUseItem == false)
            {
                canUseItem = !ShotInput;
            }
        }
        private void SmoothThrowLayerWeight(int throwLayer, float targetWeight, float speed)
        {
            if (CurrentThrowLayer != throwLayer)
            {
                ResetThrowLayerWeight();
                CurrentThrowLayer = throwLayer;
            }

            float layerWeight = Mathf.Lerp(anim.GetLayerWeight(throwLayer), targetWeight, speed * Time.deltaTime);
            anim.SetLayerWeight(throwLayer, layerWeight);
        }
        private void ResetThrowLayerWeight()
        {
            anim.SetLayerWeight(AnimatorParameters._ThrowSystemLayer, 0);

            if (CurrentThrowLayer > 0)
            {
                anim.SetLayerWeight(CurrentThrowLayer, 0);
                CurrentThrowLayer = 0;
            }
        }
        private void ThrowStanceControl(bool ShotInput, bool AimInput)
        {
            if (LocomotionMode != MovementMode.AwaysInFireMode) return;

            ThrowableItem throwable = HoldableItemInUseRightHand as ThrowableItem;

            if (throwable == null || !throwable.EnableDefaultThrowAnimation || !FiringMode || IsWeaponSwitching || IsRolling)
            {
                IsInThrowStance = false;
                return;
            }

            if (ShotInput || AimInput)
            {
                IsInThrowStance = true;
                CurrentTimeToDisableThrowStance = 0;
            }

            if (!IsInThrowStance) return;

            CurrentTimeToDisableThrowStance += Time.deltaTime;
            IsInThrowStance = CurrentTimeToDisableThrowStance < FireModeMaxTime;
            FiringModeIK = !IsInThrowStance;
        }
        protected virtual void UseLeftHandItem(bool ShotInput, bool ShotDownInput)
        {
            if (HoldableItemInUseLeftHand == null) return;
            if ((HoldableItemInUseLeftHand is Weapon) == true || (HoldableItemInUseLeftHand is MeleeWeapon) == true) { return; }

            if (!FiringMode || !IsItemEquiped || IsRolling) return;

            //Disable Aiming
            IsAiming = false;
            bool canUseItem = false;

            if (HoldableItemInUseLeftHand is ThrowableItem && ShotDownInput)
            {
                anim.SetTrigger((HoldableItemInUseLeftHand as ThrowableItem).AnimationTriggerParameterName);
                return;
            }

            //Continuous Item Using
            if (HoldableItemInUseLeftHand.ContinuousUseItem)
            {
                if (ShotInput)
                {
                    if (IsRolling == false && IsDriving == false && ArmsWeightIK > 0.7f && HoldableItemInUseLeftHand.CanUseItem)
                    {
                        UseEquipedItem();
                    }
                    else
                    {
                        HoldableItemInUseLeftHand.StopUseItem();
                    }
                }
                else
                {
                    HoldableItemInUseLeftHand.StopUseItem();
                }
            }
            else
            {
                //Sequencial Item Using
                if (ShotInput && HoldableItemInUseLeftHand.IsUsingItem == false)
                {
                    if (IsRolling == false && IsDriving == false && ArmsWeightIK > 0.7f && canUseItem)
                    {
                        UseEquipedItem();
                    }
                    else
                    {
                        HoldableItemInUseLeftHand.StopUseItem();
                    }
                }
                else
                {
                    HoldableItemInUseLeftHand.StopUseItem();
                }

                //Reenable Use item
                HoldableItemInUseLeftHand.StopUseItem();
            }
            if (HoldableItemInUseLeftHand.ContinuousUseItem == false)
            {
                canUseItem = !ShotInput;
            }
        }

        public virtual void UseMeleeWeapons(bool AttackInputDown)
        {
            if (HoldableItemInUseRightHand == null && HoldableItemInUseLeftHand == null) { IsMeleeAttacking = false; return; }

            if (HoldableItemInUseRightHand != null) { if ((HoldableItemInUseRightHand is MeleeWeapon) == false) return; }
            if (HoldableItemInUseLeftHand != null) { if ((HoldableItemInUseLeftHand is MeleeWeapon) == false) return; }


            IsMeleeAttacking = (LeftHandMeleeWeapon != null) ? LeftHandMeleeWeapon.IsUsingItem : false;
            IsMeleeAttacking = (RightHandMeleeWeapon != null) ? RightHandMeleeWeapon.IsUsingItem : false;


            if (AttackInputDown)
            {
                if (CustomMeleeAttack != null && CustomMeleeAttack()) return;

                if (LeftHandMeleeWeapon != null && RightHandMeleeWeapon == null)
                {
                    anim.SetTrigger(LeftHandMeleeWeapon.AttackAnimatorParameterName);
                    IsMeleeAttacking = true;
                }
                if (RightHandMeleeWeapon != null)
                {
                    anim.SetTrigger(RightHandMeleeWeapon.AttackAnimatorParameterName);
                    IsMeleeAttacking = true;
                }
            }
        }
        public virtual void UseWeaponRightHand(bool ShotInput, bool ShotInputDown, bool AimInput, bool AimInputDown)
        {
            if ((HoldableItemInUseRightHand is Weapon) == false) { return; }

            if (!FiringMode || IsRolling || IsDead || IsDriving || IsReloading)
            {
                IsAiming = false;
                return;
            }

            if (MovementAffectsWeaponAccuracy) RightHandWeapon.ShotErrorProbability += (VelocityMultiplier * RightHandWeapon.Precision) * Time.fixedDeltaTime / (8 * OnMovePrecision);

            bool canUseItem = false;

            // Weapon Using Control
            if (RightHandWeapon.ContinuousUseItem)
            {
                canUseItem = HoldableItemInUseRightHand.CanUseItem;
            }
            else
            {
                canUseItem = ShotInputDown;
            }


            // Mobile Aiming
            if (JUGameManager.IsMobileControls)
            {
                if (AimInputDown) IsAiming = !IsAiming;
            }
            // Normal Aiming
            else
            {
                if (AimMode == PressAimMode.OnePressToAim && AimInputDown) { IsAiming = !IsAiming; }
                if (AimMode == PressAimMode.HoldToAim) IsAiming = (ArmsWeightIK > 0.8f) ? AimInput : false;
            }
            if (HoldableItemInUseLeftHand != null && HoldableItemInUseRightHand != null) IsAiming = false;


            // >>> Full Auto Shooting (CONTINUOUS Item Use ONLY)
            if (RightHandWeapon.FireMode != Weapon.WeaponFireMode.SemiAuto)
            {
                if (ShotInput && ArmsWeightIK > 0.4f && canUseItem)
                {
                    UseEquipedItem(RightHand: true);
                }
                else
                {
                    RightHandWeapon.StopUseItemDelayed(0.09f);
                }
            }
            else
            {
                // >>> Semi Auto Shooting

                //Shot in normal fire rate
                if (ShotInput && ArmsWeightIK > 0.4f && canUseItem)
                {
                    UseEquipedItem(RightHand: true);
                }
                else
                {
                    RightHandWeapon.StopUseItemDelayed(0.09f);
                }

                //Force shooting out of firerate
                if (ShotInputDown && IsRolling == false && IsDriving == false && ArmsWeightIK > 0.4f && RightHandWeapon.BulletsAmounts > 0 && RightHandWeapon.IsUsingItem == true && RightHandWeapon.CurrentFireRateToShoot > 0.09f)
                {
                    RightHandWeapon.Shot();
                }
            }
        }
        public virtual void UseWeaponLeftHand(bool ShotInput, bool ShotInputDown, bool AimInput, bool AimInputDown)
        {
            if ((HoldableItemInUseLeftHand is Weapon) == false) { return; }

            if (!FiringMode || IsRolling || IsDead || IsDriving || IsReloading)
            {
                IsAiming = false;
                return;
            }

            if (MovementAffectsWeaponAccuracy) LeftHandWeapon.ShotErrorProbability += (VelocityMultiplier * LeftHandWeapon.Precision) * Time.fixedDeltaTime / (8 * OnMovePrecision);

            bool canUseItem = false;

            // Weapon Using Control
            if (LeftHandWeapon.ContinuousUseItem)
            {
                canUseItem = HoldableItemInUseLeftHand.CanUseItem;
            }
            else
            {
                canUseItem = ShotInputDown;
            }

            //Aiming
            if (JUGameManager.IsMobileControls)
            {
                if (AimInput) IsAiming = !IsAiming;
            }
            else
            {
                if (AimMode == PressAimMode.OnePressToAim && AimInputDown) IsAiming = !IsAiming;

                if (ArmsWeightIK > 0.4f)
                {
                    if (AimMode == PressAimMode.HoldToAim) IsAiming = AimInput;
                }
                else
                {
                    IsAiming = false;
                }
            }

            if (HoldableItemInUseLeftHand != null && HoldableItemInUseLeftHand != null) IsAiming = false;

            // >>> Full Auto Shooting (CONTINUOUS Item Use ONLY)
            if (LeftHandWeapon.FireMode != Weapon.WeaponFireMode.SemiAuto)
            {
                if (ShotInput && ArmsWeightIK > 0.4f && canUseItem)
                {
                    UseEquipedItem(RightHand: false);
                }
                else
                {
                    LeftHandWeapon.StopUseItemDelayed(0.09f);
                }
            }
            else
            {
                // >>> Semi Auto Shooting

                //Shot in normal fire rate
                if (ShotInput && ArmsWeightIK > 0.4f && canUseItem)
                {
                    UseEquipedItem(RightHand: false);
                }
                else
                {
                    LeftHandWeapon.StopUseItemDelayed(0.09f);
                }

                //Force shooting out of firerate
                if (ShotInputDown && IsRolling == false && IsDriving == false && ArmsWeightIK > 0.4f && LeftHandWeapon.BulletsAmounts > 0 && LeftHandWeapon.IsUsingItem == true && LeftHandWeapon.CurrentFireRateToShoot > 0.09f)
                {
                    LeftHandWeapon.Shot();
                }
            }

        }


        public virtual void _ThrowCurrentThrowableItem()
        {
            if (HoldableItemInUseRightHand != null)
            {
                if (HoldableItemInUseRightHand is ThrowableItem)
                {
                    if (LookAtPosition == Vector3.zero && ViewCamera != null && FiringMode == true)
                    {
                        ThrowableItem item = (HoldableItemInUseRightHand as ThrowableItem);
                        Vector3 cameraForward = ViewCamera.transform.forward;
                        item.DirectionToThrow = transform.InverseTransformDirection(cameraForward);
                        item.ThrowThis(item.ThrowForce, item.ThrowUpForce, item.PositionToThrow, transform.InverseTransformDirection(cameraForward), item.RotationForce);
                    }
                    else
                    {
                        HoldableItemInUseRightHand.UseItem();
                    }
                }
            }
            if (HoldableItemInUseLeftHand != null)
            {
                if (HoldableItemInUseLeftHand is ThrowableItem)
                {
                    if (LookAtPosition == Vector3.zero && ViewCamera != null && FiringMode == true)
                    {
                        ThrowableItem item = (HoldableItemInUseLeftHand as ThrowableItem);
                        Vector3 cameraForward = ViewCamera.transform.forward;
                        item.DirectionToThrow = transform.InverseTransformDirection(cameraForward);
                        item.ThrowThis(item.ThrowForce, item.ThrowUpForce, item.PositionToThrow, transform.InverseTransformDirection(cameraForward), item.RotationForce);
                    }
                    else
                    {
                        HoldableItemInUseLeftHand.UseItem();
                    }
                }
            }
        }
        public virtual void _ReloadEquipedWeapons(bool ReloadInput)
        {
            if (RightHandWeapon != null)
            {
                //Reload
                if (ReloadInput && RightHandWeapon.BulletsAmounts < RightHandWeapon.BulletsPerMagazine && RightHandWeapon.TotalBullets > 0)
                {
                    _ReloadWeaponRightHandWeapon();
                }
            }
            if (LeftHandWeapon != null)
            {
                if (ReloadInput && LeftHandWeapon.BulletsAmounts < LeftHandWeapon.BulletsPerMagazine && LeftHandWeapon.TotalBullets > 0)
                {
                    _ReloadWeaponLeftHandWeapon();
                }
            }
        }
        public virtual void _ReloadWeaponRightHandWeapon()
        {
            if (RightHandWeapon == null) return;
            if (RightHandWeapon.BulletsAmounts < RightHandWeapon.BulletsPerMagazine && RightHandWeapon.TotalBullets > 0)
            {
                anim.SetTrigger(AnimatorParameters.ReloadRightWeapon);
                IsReloading = true;
            }
        }
        public virtual void _ReloadWeaponLeftHandWeapon()
        {
            if (LeftHandWeapon == null) return;
            if (LeftHandWeapon.BulletsAmounts < LeftHandWeapon.BulletsPerMagazine && LeftHandWeapon.TotalBullets > 0)
            {
                anim.SetTrigger(AnimatorParameters.ReloadLeftWeapon);
                IsReloading = true;
            }
        }

        public virtual void _AutoReload(bool ShotInput = true)
        {
            if (LeftHandWeapon != null && RightHandWeapon != null)
            {
                if (ShotInput && RightHandWeapon.BulletsAmounts <= 0 && RightHandWeapon.TotalBullets > 0 && LeftHandWeapon.BulletsAmounts <= 0 && LeftHandWeapon.TotalBullets > 0)
                {
                    _ReloadWeaponRightHandWeapon();
                    _ReloadWeaponLeftHandWeapon();
                }
            }
            else
            {


                if (RightHandWeapon != null)
                {
                    if (ShotInput && RightHandWeapon.BulletsAmounts == 0 && RightHandWeapon.TotalBullets > 0)
                    {
                        _ReloadWeaponRightHandWeapon();
                    }
                }
                if (LeftHandWeapon != null)
                {
                    if (ShotInput && LeftHandWeapon.BulletsAmounts == 0 && LeftHandWeapon.TotalBullets > 0)
                    {
                        _ReloadWeaponLeftHandWeapon();
                    }
                }
            }
        }
        public virtual void _Move(float HorizontalInput, float VerticalInput, bool Running)
        {
            HorizontalX = HorizontalInput;
            VerticalY = VerticalInput;
            IsRunning = Running;
        }

        public virtual void _Jump()
        {
            if (IsGrounded == false || IsJumping == true || IsRolling == true || IsDriving == true || CanJump == false || IsProne || IsRagdolled)
            {
                _GetUp();

                return;
            }
            if (anim.GetCurrentAnimatorStateInfo(0).IsName("Prone Free Locomotion BlendTree") ||
                anim.GetCurrentAnimatorStateInfo(0).IsName("CrouchToProne") ||
                anim.GetCurrentAnimatorStateInfo(0).IsName("Prone FireMode BlendTree") ||
                anim.GetCurrentAnimatorStateInfo(0).IsName("Prone To Crouch")) return;

            //Change States
            IsGrounded = false;
            IsJumping = true;
            CanJump = false;
            IsCrouched = false;

            //Add Force
            rb.AddForce(transform.up * 200 * JumpForce, ForceMode.Impulse);
            if (SetRigidbodyVelocity == false)
            {
                rb.AddForce(DirectionTransform.forward * LastVelMult * Speed, ForceMode.VelocityChange);
                VelocityMultiplier = 0;
            }

            //Disable IsJumping state in 0.3s
            Invoke(nameof(_disablejump), 0.3f);
        }
        public virtual void _NewJumpDelay(float Delay = 0.3f, bool JumpDecreaseSpeed = false)
        {
            //New Jump Delay
            if (CanJump == false && IsJumping == false && IsGrounded == true && IsInvoking(nameof(_enableCanJump)) == false)
            {
                if (JumpDecreaseSpeed) VelocityMultiplier = 0;
                Invoke(nameof(_enableCanJump), Delay);
            }
        }
        public virtual void _Crouch()
        {
            if (IsGrounded == false || IsDriving == true) return;

            if (IsProne) IsProne = false;
            IsCrouched = true;
        }
        public virtual void _Prone()
        {
            if (IsGrounded == false || IsDriving == true) return;
            IsCrouched = true;
            IsProne = true;
        }
        public virtual void _GetUp()
        {
            if (IsProne)
            {
                IsCrouched = true;
                IsProne = false;
            }
            else
            {
                IsCrouched = false;
                IsProne = false;
            }
        }
        public virtual void _Roll()
        {
            if (IsGrounded == false || IsRolling == true || IsProne || anim.GetBool(AnimatorParameters.Roll)) return;
            anim.SetTrigger(AnimatorParameters.Roll);
            IsRolling = true;
            Invoke(nameof(stopRolling), 1f);
        }
        public virtual void _DoPunch()
        {
            if (CustomMeleeAttack != null && CustomMeleeAttack()) return;

            if (AnimatorParameters.Punch != "")
            {
                anim.SetTrigger(AnimatorParameters.Punch);
                IsPunching = true;
            }
        }

        public virtual void DefaultUseOfAllItems(bool ShotInput, bool MeleeWeaponAttackInputDown, bool ShotInputDown, bool ReloadInput, bool AimInput, bool AimInputDown, bool PunchAttackInput)
        {
            if (HoldableItemInUseLeftHand != null || HoldableItemInUseRightHand != null)
            {
                JUItemInput itemInput = GetItemInput(ShotInput, ShotInputDown, AimInput, AimInputDown, ReloadInput);
                bool isLeftHandItemHandled = HoldableItemInUseLeftHand != null && HoldableItemInUseLeftHand.HandleCharacterInput(itemInput);
                bool isRightHandItemHandled = HoldableItemInUseRightHand != null && HoldableItemInUseRightHand.HandleCharacterInput(itemInput);

                if (isLeftHandItemHandled == false) UseLeftHandItem(ShotInput, ShotInputDown);

                if (isRightHandItemHandled == false)
                {
                    UseRightHandItem(ShotInput, ShotInputDown);
                }
                else
                {
                    ResetThrowLayerWeight();
                    if (RightHandWeapon == null) IsAiming = false;
                }

                if (RightHandWeapon != null)
                {
                    if (RightHandWeapon.AimMode == Weapon.WeaponAimMode.None)
                    {
                        IsAiming = false;
                        AimInput = false;
                        AimInputDown = false;
                    }
                }

                CustomShotInput?.Invoke(ref ShotInput, ref ShotInputDown);

                if (RightHandWeightIK > 0.5f && isLeftHandItemHandled == false) UseWeaponLeftHand(ShotInput, ShotInputDown, AimInput, AimInputDown);
                if (RightHandWeightIK > 0.5f && isRightHandItemHandled == false) UseWeaponRightHand(ShotInput, ShotInputDown, AimInput, AimInputDown);

                if (isLeftHandItemHandled == false && isRightHandItemHandled == false) UseMeleeWeapons(MeleeWeaponAttackInputDown);

                _ReloadEquipedWeapons(ReloadInput);
                _AutoReload();
            }
            else
            {
                ResetThrowLayerWeight();

                if (PunchAttackInput) _DoPunch();
            }

            ThrowStanceControl(ShotInput, AimInput);
            IsItemInputBlocked = false;
        }

        // Losing the input (rolling, driving, paused, cursor visible) is not a release, the item can cancel its use.
        private JUItemInput GetItemInput(bool ShotInput, bool ShotInputDown, bool AimInput, bool AimInputDown, bool ReloadInput)
        {
            bool canUse = !IsItemInputBlocked && !IsDead && !IsRolling && !IsDriving && !IsReloading && !IsWeaponSwitching;
            bool wasUsePressed = IsItemUsePressed && Time.frameCount - LastItemInputFrame <= 1;

            IsItemUsePressed = canUse && ShotInput;
            LastItemInputFrame = Time.frameCount;

            return new JUItemInput()
            {
                CanUse = canUse,
                IsUsePressed = canUse && ShotInput,
                IsUseTriggered = canUse && ShotInputDown,
                IsUseReleased = canUse && wasUsePressed && ShotInput == false,
                IsAimPressed = canUse && AimInput,
                IsAimTriggered = canUse && AimInputDown,
                IsReloadTriggered = canUse && ReloadInput
            };
        }
        public virtual void _AimScope()
        {
            IsAiming = !IsAiming;
        }
        #endregion


        #region Default Animation Events
        public void reloadRightHandWeapon()
        {
            if (RightHandWeapon != null) RightHandWeapon.Reload();

            anim.ResetTrigger(AnimatorParameters.ReloadRightWeapon);
            IsReloading = false;
        }
        public void reloadLeftHandWeapon()
        {
            if (LeftHandWeapon != null) LeftHandWeapon.Reload();

            anim.ResetTrigger(AnimatorParameters.ReloadLeftWeapon);
            IsReloading = false;
        }

        public void emitBulletShell()
        {
            if (RightHandWeapon != null)
            {
                if (RightHandWeapon.BulletCasingPrefab != null)
                {
                    RightHandWeapon.EmitBulletShell();
                }
            }
            if (LeftHandWeapon != null)
            {
                if (LeftHandWeapon.BulletCasingPrefab != null)
                {
                    LeftHandWeapon.EmitBulletShell();
                }
            }
        }

        public void disableMove()
        {
            CanMove = false;
        }
        public void enableMove()
        {
            CanMove = true;
            DisableAllMove = false;
            CanMove = true;
        }
        public void disableRotation()
        {
            CanRotate = false;
        }
        public void enableRotation()
        {
            CanRotate = true;
        }
        public void disableFireModeIK()
        {
            FiringModeIK = false;
        }
        public void enableFireModeIK()
        {
            FiringModeIK = true;
        }
        public void stopRolling()
        {
            CanMove = true;
            IsRolling = false;
            enableFireModeIK();
        }
        public void startRolling()
        {
            IsRolling = true;
            CanMove = false;
            disableFireModeIK();
        }

        #endregion



        #region Invoke(Timed) Functions
        private void _disablejump()
        {
            IsJumping = false;
        }
        private void _disableroll()
        {
            IsRolling = false;
        }
        private void _enableCanJump()
        {
            CanJump = true;
        }
        #endregion


        #region State Functions

        protected void HealthCheck()
        {
            if (CharacterHealth == null) return;

            if (CharacterHealth.Health <= 0 && IsDead == false)
            {
                KillCharacter();
            }

            if (IsDead == false) return;

            CanMove = false;
            IsRunning = false;
            IsCrouched = false;
            IsJumping = false;
            IsGrounded = false;
            IsItemEquiped = false;
            IsRolling = false;
            UsedItem = false;
            WallAHead = false;
            FiringModeIK = false;
            ResetDefaultLayersWeight();

            if (IsDriving) DriveVehicles.ExitVehicle();

            coll.isTrigger = true;
            coll.enabled = true;
            rb.isKinematic = true;
            rb.constraints = RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;

            gameObject.layer = 2;

            bool isRagdollControllingBody = Ragdoller != null && Ragdoller.State != AdvancedRagdollController.RagdollState.Animated;
            if (!isRagdollControllingBody)
            {
                transform.position = GetGroundPoint();
            }
        }
        protected void PickUpCheck()
        {
            if (Inventory == null)
            {
                ToPickupItem = false;
                return;
            }
            else
            {
                if (Inventory.ItemToPickUp != null)
                {
                    ToPickupItem = true;
                }
                else
                {
                    if (ToPickupItem == true && Inventory.ItemToPickUp == null && IsInvoking(nameof(DisableToPickUpItemBoolean)) == false)
                    {
                        Invoke(nameof(DisableToPickUpItemBoolean), 0.3f);
                    }
                }
                ToPickupItem = Inventory.ItemToPickUp == null ? false : true;
            }
        }
        private void DisableToPickUpItemBoolean() => ToPickupItem = false;

        public void TakeDamage(float damage)
        {
            TakeDamage(new IHealth.DamageInfo { Damage = damage });
        }

        public virtual void TakeDamage(IHealth.DamageInfo damageInfo)
        {
            if (CharacterHealth == null)
                return;

            CharacterHealth.DoDamage(damageInfo);
        }
        public virtual void KillCharacter()
        {
            if (CharacterHealth == null)
            {
                Debug.LogWarning("Unable to kill the character as there is no JU Health component attached to it.");
                return;
            }
            if (!IsDead)
            {
                layerBeforeDeath = gameObject.layer;
            }

            //Reset default animator layers
            ResetDefaultLayersWeight();

            //Do ragdoll when Die
            if (RagdollWhenDie == true && Ragdoller != null)
            {
                Ragdoller.State = AdvancedRagdollController.RagdollState.Ragdolled;
                Ragdoller.TimeToGetUp = 900;
            }

            CharacterHealth.Kill();
            IsDead = true;
        }
        protected virtual void RessurectCharacter()
        {
            if (IsDead == false) return;

            //Reset Camera
#if UNITY_2022_2_OR_NEWER
            if (FindAnyObjectByType<TPSCameraController>() != null) { FindAnyObjectByType<TPSCameraController>().mCamera.transform.localEulerAngles = Vector3.zero; }
#else
            if (FindObjectOfType<TPSCameraController>() != null) { FindObjectOfType<TPSCameraController>().mCamera.transform.localEulerAngles = Vector3.zero; }
#endif


            //Get up
            if (Ragdoller != null)
            {
                anim.GetBoneTransform(HumanBodyBones.Hips).SetParent(Ragdoller.HipsParent);
                Ragdoller.State = AdvancedRagdollController.RagdollState.BlendToAnim;
                Ragdoller.TimeToGetUp = 2;
                Ragdoller.BlendAmount = 0;
                Ragdoller.SetActiveRagdoll(false);
            }


            //Reset Health
            if (CharacterHealth != null)
            {
                CharacterHealth.ResetHealth();
            }
            IsDead = false;

            //Reset Punch
            IsPunching = false;

            //Reset Collider
            coll.isTrigger = false;
            gameObject.layer = layerBeforeDeath;

            //Reset Rigidbody
            rb.useGravity = true;
            rb.isKinematic = false;
            rb.linearVelocity = transform.up * rb.linearVelocity.y;
            rb.constraints = RigidbodyConstraints.FreezeRotation;

            //Enable Tps Script
            this.enabled = true;

            //Reset Animator
            anim.enabled = true;
            if (AnimatorParameters.LocomotionStateName != "") anim.Play(AnimatorParameters.LocomotionStateName, 0);
            SetDefaultAnimatorsLayersWeight(AnimatorParameters, 0, 0, 0, 0, 0);

            //Enable Movement
            StartCoroutine(ActiveControls());

            IEnumerator ActiveControls()
            {
                // Wait finish the ressurect process
                yield return new WaitForSeconds(0.3f);

                if (Ragdoller)
                {
                    yield return new WaitUntil(() =>
                    {
                        return Ragdoller.State == AdvancedRagdollController.RagdollState.Animated;
                    });
                }

                if (IsDead)
                {
                    yield break;
                }

                DisableAllMove = false;
                CanMove = true;
            }
        }
        #endregion

        #region Item Management
        private bool UsedRightItem;
        public void UseEquipedItem(bool RightHand = true)
        {
            if (HoldableItemInUseRightHand != null && HoldableItemInUseLeftHand == null && RightHand) HoldableItemInUseRightHand.UseItem();

            if (HoldableItemInUseLeftHand != null)
            {
                if (RightHandWeapon == null)
                {
                    if (RightHand == false) HoldableItemInUseLeftHand.UseItem();
                    if (HoldableItemInUseRightHand != null && RightHand == true) HoldableItemInUseRightHand.UseItem();
                }
                else
                {
                    if (LeftHandWeapon != null)
                    {
                        if (RightHand == true && UsedRightItem == false)
                        {
                            HoldableItemInUseRightHand.UseItem();
                            LeftHandWeapon.CurrentFireRateToShoot = 0;
                            UsedRightItem = true;
                        }
                        if (RightHand == false && UsedRightItem == true)
                        {
                            HoldableItemInUseLeftHand.UseItem();
                            UsedRightItem = false;
                        }
                    }
                    else
                    {
                        HoldableItemInUseLeftHand.UseItem();
                        HoldableItemInUseRightHand.UseItem();
                    }
                }
            }

            if (LeftHandWeapon != null)
            {
                if ((LeftHandWeapon.FireMode == Weapon.WeaponFireMode.BoltAction ||
                     LeftHandWeapon.FireMode == Weapon.WeaponFireMode.Shotgun))
                {
                    Invoke("PullWeaponBolt", 0.3f);
                }
            }

            if (RightHandWeapon != null)
            {
                if ((RightHandWeapon.FireMode == Weapon.WeaponFireMode.BoltAction ||
                     RightHandWeapon.FireMode == Weapon.WeaponFireMode.Shotgun))
                {
                    Invoke("PullWeaponBolt", 0.4f);
                }
            }
        }


        /// <summary>
        ///[0] No Wielding Item     [1] Right Hand Wielding     [2] Left Hand Wielding     [3] Dual Wielding
        /// </summary>
        /// <returns></returns>
        public int GetWieldingID()
        {
            int id = -1;

            if (HoldableItemInUseRightHand == null && HoldableItemInUseLeftHand == null) { id = 0; }

            if (HoldableItemInUseRightHand != null && HoldableItemInUseLeftHand == null) { id = 1; }

            if (HoldableItemInUseRightHand == null && HoldableItemInUseLeftHand != null) { id = 2; }

            if (HoldableItemInUseRightHand != null && HoldableItemInUseLeftHand != null) { id = 3; }

            return id;
        }
        public void SwitchToNextItem(bool RightHand = true)
        {
            SwitchItems(SwitchDirection.Forward, RightHand);
        }
        public void SwitchToPreviousItem(bool RightHand = true)
        {
            SwitchItems(SwitchDirection.Backward, RightHand);
        }
        public virtual void SwitchToItemInSequentialSlot(JUInventory.SequentialSlotsEnum Slot)
        {
            if (!Inventory)
                return;

            JUItem ItemToSwich = Inventory.GetSequentialSlotItem(Slot);
            int GlobalItemID = (ItemToSwich == null) ? -1 : JUInventory.GetGlobalItemSwitchID(ItemToSwich, Inventory);

            if (ItemToSwich == null)
            {
                SwitchToItem(-1);
                return;
            }

            SwitchToItem(ItemToSwich.ItemSwitchID);
        }

        private JUHoldableItem oldDualItem;
        public void SwitchToItem(int id = -1, bool RightHand = true)
        {
            if (Inventory == null) return;

            if (id >= Inventory.HoldableItensRightHand.Length && RightHand == true)
                return;

            // The item was already equiped.
            if (HoldableItemInUseRightHand && HoldableItemInUseRightHand.ItemSwitchID == id && RightHand == true)
                return;

            //Disable Aiming State and Shot State
            IsAiming = false; UsedItem = false;
            if (JUPauseGame.IsPaused || IsReloading || IsDead || IsDriving || IsRagdolled) return;

            //if you have an item forcing double wielding before switching items do the left hand item switch
            if (oldDualItem != null)
            {
                Inventory.SwitchToItem(-1, false);
                oldDualItem.gameObject.SetActive(false);
                oldDualItem = null;
            }
            //Switch
            Inventory.SwitchToItem(id, RightHand);

            //Get IDs
            CurrentItemIDRightHand = Inventory.CurrentRightHandItemID;
            CurrentItemIDLeftHand = Inventory.CurrentLeftHandItemID;

            //Get Holdable Itens
            HoldableItemInUseLeftHand = Inventory.HoldableItemInUseInLeftHand;
            HoldableItemInUseRightHand = Inventory.HoldableItemInUseInRightHand;

            IsItemEquiped = Inventory.IsItemSelected;
            IsDualWielding = Inventory.IsDualWielding;

            //Force Dual Wielding
            if (RightHand == true)
            {
                if (HoldableItemInUseRightHand != null)
                {
                    if (HoldableItemInUseRightHand.ForceDualWielding && HoldableItemInUseRightHand.DualItemToWielding != null)
                    {
                        JUHoldableItem dualItem = HoldableItemInUseRightHand.DualItemToWielding;
                        SwitchToItem(dualItem.ItemSwitchID, false);
                        oldDualItem = dualItem;
                    }
                }
                else
                {
                    SwitchToItem(-1, false);
                    oldDualItem = null;
                }
            }
            else if (HoldableItemInUseLeftHand == null)
            {
                oldDualItem = null;
            }

            if (HoldableItemInUseRightHand != null || HoldableItemInUseLeftHand != null)
            {
                IsWeaponSwitching = true;
                WeaponSwitchingCurrentTime = 0;
                PlayWeaponSwitchAnimation();

                //IK
                ArmsWeightIK = 0;
                if (CurrentItemIDRightHand != -1) BothArmsLayerWeight = 0;
            }

            // Resetting flags.
            IsMeleeAttacking = false;
        }
        public enum SwitchDirection { Forward, Backward }
        public virtual void SwitchItems(SwitchDirection Direction, bool RightHand = true)
        {
            //Disable Aiming State and Shot State
            IsAiming = false; UsedItem = false;

            if (Inventory == null || JUPauseGame.IsPaused || IsReloading || IsReloading || IsDead || IsDriving || IsRagdolled || DisableAllMove) { return; }



            switch (Direction)
            {
                case SwitchDirection.Forward:
                    if (RightHand) CurrentItemIDRightHand = Inventory.GetNextUnlockedItemID(CurrentItemIDRightHand); else CurrentItemIDLeftHand = Inventory.GetNextUnlockedItemID(CurrentItemIDLeftHand, transform, false);
                    break;
                case SwitchDirection.Backward:
                    if (RightHand)
                    {
                        if (CurrentItemIDRightHand > -1)
                        {
                            CurrentItemIDRightHand = Inventory.GetPreviousUnlockedItemID(CurrentItemIDRightHand);
                        }
                        else
                        {
                            CurrentItemIDRightHand = Inventory.GetLastUnlockedItemID(CurrentItemIDRightHand);
                        }
                    }
                    else
                    {
                        CurrentItemIDLeftHand = Inventory.GetPreviousUnlockedItemID(CurrentItemIDLeftHand, transform, false);
                    }
                    break;
            }


            SwitchToItem(RightHand ? CurrentItemIDRightHand : CurrentItemIDLeftHand, RightHand);
        }

        protected virtual void PlayWeaponSwitchAnimation()
        {
            if (HoldableItemInUseRightHand != null)
            {
                if (HoldableItemInUseRightHand.PushItemFrom == JUHoldableItem.ItemSwitchPosition.Back)
                {
                    anim.Play("Weapon Switch Back", 5, 0);
                }
                else
                {
                    anim.Play("Weapon Switch Hips", 5, 0);
                }
            }
        }
        public virtual void PullWeaponBolt()
        {
            if (RightHandWeapon == null) return;

            if ((RightHandWeapon.FireMode == Weapon.WeaponFireMode.BoltAction) && RightHandWeapon.IsUsingItem == true)
            {
                IsAiming = false;

                anim.SetTrigger(AnimatorParameters.PullWeaponSlider);
            }
        }

        #endregion

        #region [ IK ] Inverse Kinematics Utilities Functions
        public void DoHandPositioningNoSmoothing()
        {
            IKPositionLeftHand.position = LeftHandIKPositionTarget.position;
            IKPositionRightHand.position = RightHandIKPositionTarget.position;

            IKPositionLeftHand.rotation = LeftHandIKPositionTarget.rotation;
            IKPositionRightHand.rotation = RightHandIKPositionTarget.rotation;
        }
        public void SmoothRightHandPosition(float Speed = 8)
        {
            // If I DON'T have an item in my left hand
            if (HoldableItemInUseLeftHand == null)
            {
                //Set Right Hand Parent
                IKPositionRightHand.parent = transform;

                if (HoldableItemInUseRightHand != null)
                {
                    //Get target transformations
                    Quaternion rightHandRotation = WeaponHoldingPositions.WeaponPositionTransform[HoldableItemInUseRightHand.ItemWieldPositionID].rotation;
                    Vector3 rightHandPosition = WeaponHoldingPositions.WeaponPositionTransform[HoldableItemInUseRightHand.ItemWieldPositionID].position;

                    //Set Right Hand IK Target Position
                    SetRightHandIKPosition(rightHandPosition, rightHandRotation);

                    //Smooth Right Hand Transformation
                    IKPositionRightHand.position = IsAiming ? rightHandPosition : Vector3.Lerp(IKPositionRightHand.position, RightHandIKPositionTarget.position, Speed * Time.deltaTime);
                    IKPositionRightHand.rotation = IsAiming ? rightHandRotation : Quaternion.Lerp(IKPositionRightHand.rotation, RightHandIKPositionTarget.rotation, Speed * Time.deltaTime);
                }
            }
            else
            {
                // If i HAVE a item in the left hand
                if (HoldableItemInUseLeftHand.OppositeHandPosition != null && HoldableItemInUseRightHand == null)
                {
                    //Set Right Hand Parent
                    IKPositionRightHand.parent = HoldableItemInUseLeftHand.OppositeHandPosition.transform;
                    if (IKPositionRightHand.position != HoldableItemInUseLeftHand.OppositeHandPosition.transform.position ||
                        RightHandIKPositionTarget.position != HoldableItemInUseLeftHand.OppositeHandPosition.transform.position)
                    {
                        IKPositionRightHand.position = HoldableItemInUseLeftHand.OppositeHandPosition.transform.position;
                        IKPositionRightHand.rotation = HoldableItemInUseLeftHand.OppositeHandPosition.rotation;
                        RightHandIKPositionTarget.position = HoldableItemInUseLeftHand.OppositeHandPosition.transform.position;
                        RightHandIKPositionTarget.rotation = HoldableItemInUseLeftHand.OppositeHandPosition.rotation;
                    }
                }
                else
                {
                    //Set Right Hand Parent
                    IKPositionRightHand.parent = transform;

                    if (HoldableItemInUseRightHand != null)
                    {
                        //Get target transformations
                        Quaternion rightHandRotation = WeaponHoldingPositions.WeaponPositionTransform[HoldableItemInUseRightHand.ItemWieldPositionID].rotation;
                        Vector3 rightHandPosition = WeaponHoldingPositions.WeaponPositionTransform[HoldableItemInUseRightHand.ItemWieldPositionID].position;

                        //Set Right Hand IK Target Position
                        SetRightHandIKPosition(rightHandPosition, rightHandRotation);

                        //Smooth Right Hand Transformation
                        IKPositionRightHand.position = Vector3.Lerp(IKPositionRightHand.position, RightHandIKPositionTarget.position, Speed * Time.deltaTime);
                        IKPositionRightHand.rotation = Quaternion.Lerp(IKPositionRightHand.rotation, RightHandIKPositionTarget.rotation, Speed * Time.deltaTime);
                    }
                }
            }
            if (IKPositionRightHand.parent != null) RightHandIKPositionTarget.parent = IKPositionRightHand.parent;
        }
        public void SmoothLeftHandPosition(float Speed = 8)
        {
            //No item on the right hand
            if (HoldableItemInUseRightHand == null)
            {
                //Set Left Hand Parent
                IKPositionLeftHand.parent = transform;

                if (HoldableItemInUseLeftHand != null)
                {
                    //Get target transformations
                    Quaternion leftHandRotation = WeaponHoldingPositions.WeaponPositionTransform[HoldableItemInUseLeftHand.ItemWieldPositionID].rotation;
                    Vector3 lefttHandPosition = WeaponHoldingPositions.WeaponPositionTransform[HoldableItemInUseLeftHand.ItemWieldPositionID].position;

                    //Set Left Hand IK Target Position
                    SetLeftHandIKPosition(lefttHandPosition, leftHandRotation);

                    //Smooth Left Hand Transformation
                    IKPositionLeftHand.position = Vector3.Lerp(IKPositionLeftHand.position, LeftHandIKPositionTarget.position, Speed * Time.deltaTime);
                    IKPositionLeftHand.rotation = Quaternion.Lerp(IKPositionLeftHand.rotation, LeftHandIKPositionTarget.rotation, Speed * Time.deltaTime);
                }
            }
            else
            {
                //Has an item on the right hand
                if (HoldableItemInUseRightHand.OppositeHandPosition != null && HoldableItemInUseLeftHand == null)
                {
                    //Set Left Hand Parent
                    IKPositionLeftHand.parent = HoldableItemInUseRightHand.OppositeHandPosition.transform;
                    if (IKPositionLeftHand.position != HoldableItemInUseRightHand.OppositeHandPosition.transform.position ||
                        LeftHandIKPositionTarget.position != HoldableItemInUseRightHand.OppositeHandPosition.transform.position)
                    {
                        IKPositionLeftHand.position = HoldableItemInUseRightHand.OppositeHandPosition.transform.position;
                        IKPositionLeftHand.rotation = HoldableItemInUseRightHand.OppositeHandPosition.rotation;
                        LeftHandIKPositionTarget.position = HoldableItemInUseRightHand.OppositeHandPosition.transform.position;
                        LeftHandIKPositionTarget.rotation = HoldableItemInUseRightHand.OppositeHandPosition.rotation;
                    }
                }
                else
                {
                    //Set Left Hand Parent
                    IKPositionLeftHand.parent = transform;

                    if (HoldableItemInUseLeftHand != null)
                    {
                        //Get target transformations
                        Quaternion leftHandRotation = WeaponHoldingPositions.WeaponPositionTransform[HoldableItemInUseLeftHand.ItemWieldPositionID].rotation;
                        Vector3 lefttHandPosition = WeaponHoldingPositions.WeaponPositionTransform[HoldableItemInUseLeftHand.ItemWieldPositionID].position;

                        //Set Left Hand IK Target Position
                        SetLeftHandIKPosition(lefttHandPosition, leftHandRotation);

                        //Smooth Left Hand Transformation
                        IKPositionLeftHand.position = Vector3.Lerp(IKPositionLeftHand.position, LeftHandIKPositionTarget.position, Speed * Time.deltaTime);
                        IKPositionLeftHand.rotation = Quaternion.Lerp(IKPositionLeftHand.rotation, LeftHandIKPositionTarget.rotation, Speed * Time.deltaTime);
                    }
                }
            }
            if (IKPositionLeftHand.parent != null) LeftHandIKPositionTarget.parent = IKPositionLeftHand.parent;
        }

        public void SetRightHandWieldingPositionAndSpace(Transform targetTransform, Transform parent)
        {
            RightHandIKPositionTarget.parent = parent;
            if (targetTransform != null)
            {
                if (RightHandIKPositionTarget.position != targetTransform.position)
                {
                    RightHandIKPositionTarget.position = targetTransform.position;
                    RightHandIKPositionTarget.rotation = targetTransform.rotation;
                }
            }
            IKPositionRightHand.parent = parent;
        }
        public void SetLeftHandWieldingPositionAndSpace(Transform targetTransform, Transform parent)
        {
            LeftHandIKPositionTarget.parent = parent;
            if (targetTransform != null)
            {
                if (LeftHandIKPositionTarget.position != targetTransform.position)
                {
                    LeftHandIKPositionTarget.position = targetTransform.position;
                    LeftHandIKPositionTarget.rotation = targetTransform.rotation;
                }
            }
            IKPositionRightHand.parent = parent;
        }


        public void SetRightHandIKPosition(Vector3 Position, Quaternion Rotation)
        {
            RightHandIKPositionTarget.position = Position;
            RightHandIKPositionTarget.rotation = Rotation;
        }
        public void SetLeftHandIKPosition(Vector3 Position, Quaternion Rotation)
        {
            LeftHandIKPositionTarget.position = Position;
            LeftHandIKPositionTarget.rotation = Rotation;
        }

        public void RightHandToRespectiveIKPosition(float IKWeight, float ElbowAdjustWeight = 0)
        {
            if (IKWeight == 0) return;
            anim.SetIKRotationWeight(AvatarIKGoal.RightHand, IKWeight);
            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, IKWeight);

            anim.SetIKPosition(AvatarIKGoal.RightHand, IKPositionRightHand.position);
            anim.SetIKRotation(AvatarIKGoal.RightHand, IKPositionRightHand.rotation);

            if (ElbowAdjustWeight == 0) return;
            anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, ElbowAdjustWeight);
            Vector3 hintPos = PivotItemRotation.transform.position + PivotItemRotation.transform.right * 2 + PivotItemRotation.transform.forward * 1 - PivotItemRotation.transform.up * 3f;
            anim.SetIKHintPosition(AvatarIKHint.RightElbow, hintPos);
        }
        public void LeftHandToRespectiveIKPosition(float IKWeight, float ElbowAdjustWeight = 0)
        {
            if (IKWeight == 0) return;
            anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, IKWeight);
            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, IKWeight);

            anim.SetIKPosition(AvatarIKGoal.LeftHand, IKPositionLeftHand.position);
            anim.SetIKRotation(AvatarIKGoal.LeftHand, IKPositionLeftHand.rotation);

            if (ElbowAdjustWeight == 0) return;
            anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, ElbowAdjustWeight);
            Vector3 hintPos = PivotItemRotation.transform.position - PivotItemRotation.transform.right * 2 + PivotItemRotation.transform.forward * 1 - PivotItemRotation.transform.up * 3f;
            anim.SetIKHintPosition(AvatarIKHint.LeftElbow, hintPos);
        }


        public void LookAtIK(Vector3 position, float IKWeight = 1, float BodyIKWeight = 0.5f, float HeadIKWeight = 1)
        {
            anim.NormalLookAt(position, HeadIKWeight, BodyIKWeight, IKWeight);
        }

        [HideInInspector] protected Transform SpineLookATTransform;
        [HideInInspector] protected Quaternion OriginalSpineRotation;
        [HideInInspector] protected Vector3 SmoothedSpineLookAtPosition, TargetSpineLookAtPosition;

        public void SpineLookAt(Vector3 position, float GlobalWeight, float WorldUpWeight = 0.2f, float SpineInclination = 0, float SmoothTime = 5f)
        {
            TargetSpineLookAtPosition = position;
            SmoothedSpineLookAtPosition = Vector3.Lerp(SmoothedSpineLookAtPosition, TargetSpineLookAtPosition, SmoothTime * Time.deltaTime);

            if (SpineLookATTransform == null)
            {
                SpineLookATTransform = new GameObject("SpineIKDirection").transform;
                SpineLookATTransform.position = anim.GetBoneTransform(HumanBodyBones.Spine).position;
                SpineLookATTransform.rotation = anim.GetBoneTransform(HumanBodyBones.Spine).rotation;
                SpineLookATTransform.SetParent(anim.GetBoneTransform(HumanBodyBones.Spine).parent);
            }
            else
            {
                SpineLookATTransform.LookAt(position, Vector3.Lerp(anim.GetBoneTransform(HumanBodyBones.Spine).up + anim.GetBoneTransform(HumanBodyBones.Spine).right * GlobalWeight * SpineInclination, Vector3.up, WorldUpWeight));
                Quaternion LocalSpineRotation = Quaternion.Lerp(OriginalSpineRotation, SpineLookATTransform.localRotation, GlobalWeight);
                if (SpineInclination == 0) LocalSpineRotation.z = OriginalSpineRotation.z;
                anim.SetBoneLocalRotation(HumanBodyBones.Spine, LocalSpineRotation);
            }
        }
        #endregion
    }


    [System.Serializable]
    public class JUAnimatorParameters
    {
        [Header("Default Layers IDs")]
        public int _BaseLayerIndex = 0;
        public int _LegsLayerIndex = 1;
        public int _RightArmLayerIndex = 2;
        public int _LeftArmLayerIndex = 3;
        public int _BothArmsLayerIndex = 4;
        public int _SwitchWeaponLayerIndex = 5;
        public int _ThrowSystemLayer = 11;

        [Header("Default States Names")]
        public string LocomotionStateName = "Locomotion Blend Tree";

        [Header("Default Parameters Names")]
        public string Moving = "Moving";
        public string Running = "Running";
        public string Speed = "Speed";
        public string HorizontalInput = "Horizontal";
        public string VerticalInput = "Vertical";
        public string IdleTurn = "IdleTurn";
        public string MovingTurn = "MovingTurn";
        public string Grounded = "Grounded";
        public string Jumping = "Jumping";
        public string ItemEquiped = "ItemEquiped";
        public string FireMode = "FireMode";
        public string Crouch = "Crouched";
        public string Prone = "Prone";
        public string Driving = "Driving";
        public string Dying = "Die";
        public string Punch = "Punch";
        public string Roll = "Roll";
        public string ReloadRightWeapon = "ReloadRightWeapon";
        public string ReloadLeftWeapon = "ReloadLeftWeapon";
        public string PullWeaponSlider = "PullWeaponSlider";
        public string LandingIntensity = "LandingIntensity";
        public string ItemWieldingRightHandPoseID = "ItemWieldingRightHandPoseID";
        public string ItemWieldingLeftHandPoseID = "ItemWieldingLeftHandPoseID";

        public string ItemsWieldingIdentifier = "ItemsWieldingIdentifier";
    }

}