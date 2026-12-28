using JUTPS.ActionScripts;
using JUTPS.CameraSystems;
using JUTPS.ItemSystem;
using JUTPS.Utilities;
using JUTPS.WeaponSystem;
using UnityEngine;

namespace JUTPS.FPSAnimation
{
    [AddComponentMenu("JU TPS/First Person System/FPS Procedural Animation")]
    [RequireComponent(typeof(JUCharacterController))]
    [RequireComponent(typeof(JUCharacterHandPose))]
    // Needs to run after the animator and before the camera, the camera follows the gun when aiming.
    [DefaultExecutionOrder(-50)]
    public class JUFPSProceduralAnimation : MonoBehaviour
    {
        [Header("Animations")]
        // The items use the animations from their own FPS Animations field.
        public JUFPSAnimationSet UnarmedAnimations;

        [Header("Arms")]
        // Moves the shoulders away from the center of the body, helps to hide the arms of characters with a different size.
        public Vector3 ShoulderOffset = new Vector3(0.05f, -0.03f, 0);

        [Header("Transitions")]
        [Range(0.05f, 1)] public float EnterTime = 0.3f;
        [Range(0.05f, 1)] public float ExitTime = 0.2f;
        // Seconds without shooting or aiming to go back to the run animation.
        [Range(0, 2)] public float RunDelayAfterShot = 0.6f;
        [Range(0.05f, 0.5f)] public float RaiseGunTime = 0.12f;
        // Shooting while running waits until the weapon is this close to the idle rotation, in degrees.
        [Range(1, 90)] public float MaxShotAngle = 4;

        [Header("Look Sway")]
        [Range(0, 2)] public float LookSwayRotation = 0.8f;
        [Range(0, 2)] public float LookSwayPosition = 0.6f;
        [Range(0.02f, 0.5f)] public float LookSwaySmoothTime = 0.09f;

        [Header("Motion")]
        [Range(0, 1)] public float AimMotionMultiplier = 0.15f;
        [Range(0, 0.2f)] public float LandingForce = 0.05f;
        [Range(0, 0.2f)] public float JumpForce = 0.02f;

        private const float ComboResetTime = 0.7f;
        private const float MaxLookSwaySpeed = 400;
        private const float StepFollowSpeed = 8;

        private JUCharacterController Character;
        private JUCharacterHandPose HandPose;
        private JUCharacterReloadIK ReloadIK;
        private JUFPSArms Arms;

        private readonly JUHandTransition RightTransition = new JUHandTransition();
        private readonly JUHandTransition LeftTransition = new JUHandTransition();
        private readonly JUProceduralSpring LandingSpring = new JUProceduralSpring();

        private JUFPSAnimationSet CurrentSet;
        private int RightWieldPositionID;
        private int LeftWieldPositionID;

        private bool IsEntering;
        private float ShoulderWeight;
        private float RightBlendTime;
        private float LeftBlendTime;
        private bool WasSupportHandRight;
        private bool WasSupportHandLeft;

        private float AnimationTime;
        private JUFPSMotion Motion;
        private float MotionWeight = 1;
        private float ItemOffsetWeight = 1;
        private float ItemOffsetVelocity;
        private float StepWeight;
        private float StepTime;
        private float StepDelta;
        private float TimeSinceShotOrAim = 10;
        private bool IsWeaponLowered;
        private bool IsTryingToShoot;
        private bool IsShotQueued;

        private int NextAttackIndex;
        private bool IsAttackQueued;
        private bool IsDamaging;
        private float TimeSinceAttack;

        private Quaternion LastViewRotation;
        private Vector2 LookSway;
        private Vector2 LookSwayVelocity;
        private Vector3 MotionPosition;
        private Quaternion MotionRotation;
        private bool WasGrounded = true;
        private float FallSpeed;

        public JUFPSAnimation CurrentAnimation { get; private set; }
        public float Weight { get; private set; }
        public bool IsAttacking => CurrentAnimation && CurrentSet && CurrentSet.Attacks.Contains(CurrentAnimation);

        private JUHoldableItem RightItem => Character.HoldableItemInUseRightHand;
        private JUHoldableItem LeftItem => Character.HoldableItemInUseLeftHand;
        private Quaternion ViewRotation => Character.MyPivotCamera.mCamera.transform.rotation;
        // The physics moves the arms while the ragdoll is active.
        private bool IsRagdollActive => Character.Ragdoller && Character.Ragdoller.IsOnRagdoll;

        private void Awake()
        {
            Character = GetComponent<JUCharacterController>();
            HandPose = GetComponent<JUCharacterHandPose>();
            ReloadIK = GetComponent<JUCharacterReloadIK>();
        }

        private void OnEnable()
        {
            Character.CustomMeleeAttack += TryMeleeAttack;
            Character.CustomShotInput += WaitWeaponRaise;
        }

        private void Update()
        {
            if (Arms == null || IsRagdollActive || JUPauseGame.IsPaused) return;

            Arms.ResetShoulders();
        }

        private void LateUpdate()
        {
            if (JUPauseGame.IsPaused) return;
            if (Arms == null) CreateArms();

            if (!IsFirstPerson() || IsRagdollActive)
            {
                ResetAnimation();
                return;
            }

            RefreshView();
            RefreshItems();
            RefreshWeight();
            SelectAnimation();
            PlayAnimation();
            RefreshMotion();
            MoveHands();
            RefreshWeaponLowered();
        }

        private void OnDisable()
        {
            Character.CustomMeleeAttack -= TryMeleeAttack;
            Character.CustomShotInput -= WaitWeaponRaise;
            ResetAnimation();
            if (Arms != null) Arms.ResetShoulders();
        }

        #region STATE
        private void RefreshView()
        {
            Arms.ViewPosition = Character.HumanoidSpine.position;
            Arms.ViewRotation = ViewRotation;
            Arms.ShoulderOffset = ShoulderOffset;
        }

        private void RefreshItems()
        {
            if (Arms.RightItem == RightItem && Arms.LeftItem == LeftItem && CurrentSet) return;

            StopDamage();

            // The camera can change with the item already in the hands.
            bool hasNewItem = Arms.RightItem != RightItem || Arms.LeftItem != LeftItem;

            Arms.RightItem = RightItem;
            Arms.LeftItem = LeftItem;
            CurrentSet = GetAnimationSet();
            CurrentAnimation = null;
            IsAttackQueued = false;
            IsShotQueued = false;
            NextAttackIndex = 0;
            WasSupportHandRight = false;
            WasSupportHandLeft = false;

            if (!CurrentSet) return;

            if (CurrentSet.Equip && hasNewItem && (RightItem || LeftItem)) ChangeAnimation(CurrentSet.Equip);
        }

        private JUFPSAnimationSet GetAnimationSet()
        {
            JUHoldableItem item = RightItem ? RightItem : LeftItem;
            if (!item) return UnarmedAnimations;

            return item.FPSAnimations ? item.FPSAnimations.GetSet(LeftItem) : null;
        }

        private bool CanAnimate()
        {
            if (!CurrentSet) return false;
            if (Character.IsDead || Character.IsRagdolled || Character.IsDriving || Character.IsRolling || Character.IsProne) return false;
            if (Character.IsReloading || Character.IsInThrowStance || Character.IsPunching) return false;

            return !IsPlayingArmsAnimation();
        }

        private bool IsFirstPerson()
        {
            return Character.MyPivotCamera is FPSCameraController fpsCamera && fpsCamera.isActiveAndEnabled && fpsCamera.mCamera;
        }

        // Reload, bolt and custom actions still play in the animator.
        private bool IsPlayingArmsAnimation()
        {
            Animator animator = Character.anim;
            int armsLayer = Character.AnimatorParameters._BothArmsLayerIndex;

            if (IsReloadState(animator.GetCurrentAnimatorStateInfo(armsLayer)) && !animator.IsInTransition(armsLayer)) return true;
            if (animator.IsInTransition(armsLayer) && IsReloadState(animator.GetNextAnimatorStateInfo(armsLayer))) return true;

            for (int i = Character.AnimatorParameters._SwitchWeaponLayerIndex + 1; i < animator.layerCount; i++)
            {
                if (animator.GetLayerWeight(i) > 0.3f) return true;
            }

            return false;
        }

        private bool IsReloadState(AnimatorStateInfo state)
        {
            return state.IsName("Reload Right Hand Weapon") || state.IsName("Reload Left Hand Weapon") || state.IsName("Pull Bolt");
        }

        private void RefreshWeight()
        {
            if (CanAnimate())
            {
                IsEntering = Weight < 1;
                Weight = 1;
                ShoulderWeight = Mathf.MoveTowards(ShoulderWeight, 1, Time.deltaTime / EnterTime);
                Arms.ShoulderWeight = Mathf.SmoothStep(0, 1, ShoulderWeight);
                return;
            }

            Weight = Mathf.MoveTowards(Weight, 0, Time.deltaTime / ExitTime);
            ShoulderWeight = Mathf.Min(ShoulderWeight, Weight);
            if (!IsAttacking) return;

            StopDamage();
            CurrentAnimation = null;
        }

        private void SelectAnimation()
        {
            if (!CurrentSet) return;

            bool isUsingGun = Character.IsAiming || IsTryingToShoot || IsShooting(RightItem) || IsShooting(LeftItem);
            IsTryingToShoot = false;
            TimeSinceShotOrAim = isUsingGun ? 0 : TimeSinceShotOrAim + Time.deltaTime;
            TimeSinceAttack += Time.deltaTime;

            if (IsAttacking)
            {
                if (IsAttackQueued && AnimationTime >= CurrentAnimation.NextAttackTime)
                {
                    StartAttack();
                    return;
                }

                if (AnimationTime < 1) return;
            }

            bool isEquipping = CurrentAnimation && CurrentAnimation == CurrentSet.Equip && AnimationTime < 1;
            if (isEquipping && !isUsingGun) return;

            bool useRunAnimation = CurrentSet.Run && IsRunningForward() && TimeSinceShotOrAim >= RunDelayAfterShot;

            ChangeAnimation(useRunAnimation ? CurrentSet.Run : CurrentSet.Idle);
        }

        // Going to the sides and backwards keeps the weapon ready.
        private bool IsRunningForward()
        {
            return Character.IsRunning && Character.IsMoving && Character.IsGrounded && !Character.IsCrouched && Character.VerticalY > 0.5f;
        }

        private bool IsShooting(JUHoldableItem item)
        {
            return item && item is MeleeWeapon == false && item.IsUsingItem;
        }

        private void ChangeAnimation(JUFPSAnimation animation)
        {
            if (animation == CurrentAnimation) return;

            CurrentAnimation = animation;
            AnimationTime = CurrentAnimation && CurrentAnimation.SyncWithSteps ? StepTime : 0;

            if (!CurrentAnimation) return;

            bool isRaisingGun = TimeSinceShotOrAim < RunDelayAfterShot;
            StartTransitions(isRaisingGun ? Mathf.Min(RaiseGunTime, CurrentAnimation.BlendTime) : CurrentAnimation.BlendTime);
        }

        private void PlayAnimation()
        {
            if (!CurrentAnimation) return;

            RefreshSteps();

            if (CurrentAnimation.SyncWithSteps)
            {
                AnimationTime = Mathf.Repeat(AnimationTime + StepDelta * CurrentAnimation.Speed, 1);
            }
            else
            {
                AnimationTime += Time.deltaTime / CurrentAnimation.PlayDuration;
            }

            if (IsAttacking) RefreshDamage();
        }

        private void ResetAnimation()
        {
            StopDamage();
            Weight = 0;
            ShoulderWeight = 0;
            CurrentSet = null;
            CurrentAnimation = null;
            IsWeaponLowered = false;
            IsShotQueued = false;
            RightTransition.Reset();
            LeftTransition.Reset();
            LandingSpring.Reset();
        }
        #endregion

        #region SHOT DELAY
        // A quick click while running is stored, the shot comes out when the weapon is raised.
        private void WaitWeaponRaise(ref bool shotInput, ref bool shotInputDown)
        {
            if (RightItem is Weapon == false && LeftItem is Weapon == false) return;

            IsShotQueued |= shotInputDown && IsWeaponLowered;
            IsTryingToShoot = shotInput || IsShotQueued;

            if (IsWeaponLowered)
            {
                shotInput = false;
                shotInputDown = false;
                return;
            }

            shotInput |= IsShotQueued;
            shotInputDown |= IsShotQueued;
            IsShotQueued = false;
        }

        private void RefreshWeaponLowered()
        {
            if (!CurrentAnimation || Weight < 1)
            {
                IsWeaponLowered = false;
                return;
            }

            if (CurrentAnimation == CurrentSet.Run && CurrentAnimation != CurrentSet.Idle)
            {
                IsWeaponLowered = true;
                return;
            }

            float rightAngle = RightItem ? RightTransition.AngleToTarget : 0;
            float leftAngle = LeftItem ? LeftTransition.AngleToTarget : 0;
            if (Mathf.Max(rightAngle, leftAngle) <= MaxShotAngle) IsWeaponLowered = false;
        }
        #endregion

        #region MELEE ATTACK
        private bool TryMeleeAttack()
        {
            if (!IsFirstPerson() || !CurrentSet || CurrentSet.Attacks.Count == 0 || !CanAnimate()) return false;

            if (IsAttacking)
            {
                IsAttackQueued = true;
                return true;
            }

            if (TimeSinceAttack > ComboResetTime) NextAttackIndex = 0;

            StartAttack();
            return true;
        }

        private void StartAttack()
        {
            StopDamage();
            IsAttackQueued = false;

            // Playing the same attack again needs a new transition too.
            CurrentAnimation = null;
            ChangeAnimation(CurrentSet.Attacks[NextAttackIndex % CurrentSet.Attacks.Count]);
            NextAttackIndex++;
        }

        private void RefreshDamage()
        {
            TimeSinceAttack = 0;

            bool isDamageTime = AnimationTime >= CurrentAnimation.DamageStart && AnimationTime < CurrentAnimation.DamageEnd;

            if (isDamageTime && !IsDamaging)
            {
                if (CurrentAnimation.UseRightHandDamage) StartHandDamage(Character.RightHandMeleeWeapon, Character.RightHandDamager);
                if (CurrentAnimation.UseLeftHandDamage) StartHandDamage(Character.LeftHandMeleeWeapon, Character.LeftHandDamager);
                IsDamaging = true;
            }

            if (!isDamageTime) StopDamage();
        }

        private void StartHandDamage(MeleeWeapon meleeWeapon, Damager punchDamager)
        {
            if (meleeWeapon) meleeWeapon.UseItem();
            if (!RightItem && !LeftItem && punchDamager) punchDamager.gameObject.SetActive(true);
        }

        private void StopDamage()
        {
            if (!IsDamaging) return;

            if (Arms.RightItem) Arms.RightItem.StopUseItem();
            if (Arms.LeftItem) Arms.LeftItem.StopUseItem();
            if (Character.RightHandDamager) Character.RightHandDamager.gameObject.SetActive(false);
            if (Character.LeftHandDamager) Character.LeftHandDamager.gameObject.SetActive(false);
            IsDamaging = false;
        }
        #endregion

        #region PROCEDURAL MOTION
        private void RefreshSteps()
        {
            int legsLayer = Character.AnimatorParameters._LegsLayerIndex;
            bool isStepping = Character.IsMoving && Character.IsGrounded;

            AnimatorStateInfo legs = Character.anim.IsInTransition(legsLayer) ? Character.anim.GetNextAnimatorStateInfo(legsLayer) : Character.anim.GetCurrentAnimatorStateInfo(legsLayer);

            // The legs time jumps when the locomotion state changes, the hands follow it slowly.
            float difference = Mathf.DeltaAngle(StepTime * 360, legs.normalizedTime * 360) / 360;
            float follow = StepWeight <= 0 ? 1 : 1 - Mathf.Exp(-StepFollowSpeed * Time.deltaTime);

            StepDelta = Time.deltaTime / Mathf.Max(legs.length, 0.2f) + difference * follow;
            StepTime = Mathf.Repeat(StepTime + StepDelta, 1);
            StepWeight = Mathf.MoveTowards(StepWeight, isStepping ? 1 : 0, 4 * Time.deltaTime);
        }

        private void RefreshMotion()
        {
            float smoothing = 1 - Mathf.Exp(-8 * Time.deltaTime);

            Motion = JUFPSMotion.Lerp(Motion, CurrentAnimation ? CurrentAnimation.Motion : default, smoothing);
            MotionWeight = Mathf.Lerp(MotionWeight, Character.IsAiming ? AimMotionMultiplier : 1, smoothing);
            ItemOffsetWeight = Mathf.SmoothDamp(ItemOffsetWeight, Character.IsAiming ? 0 : 1, ref ItemOffsetVelocity, RaiseGunTime * 0.5f);

            MotionPosition = Vector3.zero;
            MotionRotation = Quaternion.identity;

            BreathingMotion();
            StepMotion();
            LookSwayMotion();
            LandingMotion();
        }

        private void AddMotion(Vector3 position, Vector3 rotation)
        {
            MotionPosition += position * MotionWeight;
            MotionRotation *= Quaternion.Euler(rotation * MotionWeight);
        }

        private void BreathingMotion()
        {
            // Two waves with different lengths, so the loop never looks the same.
            float breath = Mathf.Sin(Time.time * 1.7f) * 0.75f + Mathf.Sin(Time.time * 0.63f) * 0.25f;
            float lateBreath = Mathf.Sin(Time.time * 1.7f - 0.7f) * 0.75f + Mathf.Sin(Time.time * 0.47f) * 0.25f;

            AddMotion(new Vector3(Motion.BreathingPosition.x * lateBreath, Motion.BreathingPosition.y * breath, Motion.BreathingPosition.z * lateBreath), Motion.BreathingRotation * lateBreath);
        }

        private void StepMotion()
        {
            float weight = Mathf.SmoothStep(0, 1, StepWeight);
            float cycle = StepTime * Mathf.PI * 2;

            // Side to side once and up and down twice in each cycle, the rotation comes a bit later than the position.
            Vector3 position = new Vector3(Mathf.Sin(cycle), Mathf.Cos(cycle * 2), Mathf.Sin(cycle * 2));
            Vector3 rotation = new Vector3(Mathf.Cos(cycle * 2 - 0.6f), Mathf.Sin(cycle - 0.4f), Mathf.Sin(cycle - 0.6f));

            AddMotion(Vector3.Scale(position, Motion.StepPosition) * weight, Vector3.Scale(rotation, Motion.StepRotation) * weight);
        }

        private void LookSwayMotion()
        {
            Vector3 viewChange = (Quaternion.Inverse(LastViewRotation) * ViewRotation).eulerAngles;
            Vector2 lookSpeed = new Vector2(Mathf.DeltaAngle(0, viewChange.x), Mathf.DeltaAngle(0, viewChange.y)) / Mathf.Max(Time.deltaTime, 0.001f);
            LastViewRotation = ViewRotation;

            LookSway = Vector2.SmoothDamp(LookSway, Vector2.ClampMagnitude(lookSpeed, MaxLookSwaySpeed) / MaxLookSwaySpeed, ref LookSwayVelocity, LookSwaySmoothTime);

            AddMotion(new Vector3(-LookSway.y, LookSway.x, 0) * (LookSwayPosition * 0.06f), new Vector3(-LookSway.x * 10, -LookSway.y * 10, -LookSway.y * 8) * LookSwayRotation);
        }

        private void LandingMotion()
        {
            if (!Character.IsGrounded) FallSpeed = Mathf.Max(0, -Character.rb.linearVelocity.y);

            if (Character.IsGrounded && !WasGrounded)
            {
                LandingSpring.AddKick(Vector3.down * (LandingForce * Mathf.Clamp(FallSpeed / 5, 0.4f, 1.6f)));
            }
            else if (!Character.IsGrounded && WasGrounded && Character.IsJumping)
            {
                LandingSpring.AddKick(Vector3.down * JumpForce);
            }

            WasGrounded = Character.IsGrounded;
            LandingSpring.Simulate(22, 9, 0.35f, Time.deltaTime);

            AddMotion(LandingSpring.Value, new Vector3(-LandingSpring.Value.y * 120, 0, 0));
        }
        #endregion

        #region HANDS
        // Reading the hands of the rig calls OnAnimatorIK, the other components need to be started before it.
        private void CreateArms()
        {
            Arms = new JUFPSArms(Character.anim);
            Arms.WieldCenter = Character.WeaponHoldingPositions;
        }

        // The transition starts when the hand moves, the support hand needs to know the new position of the item.
        private void StartTransitions(float blendTime)
        {
            RightBlendTime = blendTime;
            LeftBlendTime = blendTime;
        }

        private void StartTransition(JUHandTransition transition, JUHandSample target, bool isRightHand)
        {
            float blendTime = isRightHand ? RightBlendTime : LeftBlendTime;
            if (blendTime <= 0) return;

            if (isRightHand)
            {
                RightBlendTime = 0;
            }
            else
            {
                LeftBlendTime = 0;
            }

            bool wasSupportHand = isRightHand ? WasSupportHandRight : WasSupportHandLeft;

            // The hand holding the item with the other hand already follows its transition.
            if (!transition.HasLastPose || (wasSupportHand && Arms.IsSupportHand(CurrentAnimation, isRightHand))) return;

            transition.Start(target, blendTime);
        }

        private void MoveHands()
        {
            if (!CurrentAnimation || Weight <= 0)
            {
                StoreAnimatorHand(true);
                StoreAnimatorHand(false);
                return;
            }

            RefreshWieldPositions();
            StartEnterTransition();

            // The hand holding the item goes first, the other hand needs the item in the final position.
            bool isRightHandFirst = RightItem || !LeftItem;
            MoveHand(isRightHandFirst);
            MoveHand(!isRightHandFirst);

            WasSupportHandRight = Arms.IsSupportHand(CurrentAnimation, true);
            WasSupportHandLeft = Arms.IsSupportHand(CurrentAnimation, false);
        }

        private void RefreshWieldPositions()
        {
            int rightWieldPositionID = RightItem ? RightItem.ItemWieldPositionID : -1;
            int leftWieldPositionID = LeftItem ? LeftItem.ItemWieldPositionID : -1;
            if (rightWieldPositionID == RightWieldPositionID && leftWieldPositionID == LeftWieldPositionID) return;

            RightWieldPositionID = rightWieldPositionID;
            LeftWieldPositionID = leftWieldPositionID;
            StartTransitions(CurrentAnimation.BlendTime);
        }

        private void StartEnterTransition()
        {
            if (!IsEntering) return;

            IsEntering = false;
            WasSupportHandRight = false;
            WasSupportHandLeft = false;
            StartTransitions(EnterTime);
        }

        // The next transition starts from the hand that is on the screen, even when the animator is moving it.
        private void StoreAnimatorHand(bool isRightHand)
        {
            JUArmIK arm = Arms.GetArm(isRightHand);
            Quaternion toView = Quaternion.Inverse(ViewRotation);
            Quaternion removeMotion = Quaternion.Inverse(MotionRotation);

            JUHandSample hand = new JUHandSample
            {
                Position = removeMotion * (toView * (arm.HandPosition - Arms.ViewPosition) - MotionPosition),
                Rotation = removeMotion * toView * arm.HandRotation,
                ElbowAngle = arm.GetElbowAngle(ViewRotation * Vector3.down)
            };

            (isRightHand ? RightTransition : LeftTransition).StorePose(hand, Time.deltaTime);
        }

        private void MoveHand(bool isRightHand)
        {
            JUHandTransition transition = isRightHand ? RightTransition : LeftTransition;
            JUHandSample target = Arms.GetHandTarget(CurrentAnimation, AnimationTime, isRightHand, ItemOffsetWeight);

            StartTransition(transition, target, isRightHand);
            transition.Apply(ref target, Time.deltaTime);

            // The item already has the procedural motion.
            if (!Arms.IsSupportHand(CurrentAnimation, isRightHand))
            {
                target.Position = MotionRotation * target.Position + MotionPosition;
                target.Rotation = MotionRotation * target.Rotation;
            }

            target.Position = Arms.ViewPosition + ViewRotation * target.Position;
            target.Rotation = ViewRotation * target.Rotation;

            if (ReloadIK) ReloadIK.MoveHandToWeapon(isRightHand, ref target.Position, ref target.Rotation);

            Arms.MoveHand(CurrentAnimation, isRightHand, target, Mathf.SmoothStep(0, 1, Weight));
            if (Weight < 1) StoreAnimatorHand(isRightHand);

            if (Weight > 0.5f) HandPose.SetAnimationPose(isRightHand, target.HandPose, target.NextHandPose, target.HandPoseBlend);
        }
        #endregion
    }
}
