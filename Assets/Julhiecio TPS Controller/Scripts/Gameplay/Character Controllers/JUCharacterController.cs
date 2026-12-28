using JU;
using JUTPS.CharacterBrain;
using JUTPS.ItemSystem;
using JUTPS.JUInputSystem;
using JUTPS.PhysicsScripts;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace JUTPS
{
    [AddComponentMenu("JU TPS/Third Person System/Character Controllers/JU Character Controller")]
    [RequireComponent(typeof(Rigidbody), typeof(Animator), typeof(CapsuleCollider))]
    public partial class JUCharacterController : JUCharacterBrain, IControllable
    {
        public JUPlayerCharacterInputAsset Inputs;
        public int ItemToEquipOnStart;

        [Header("Controller Options")]
        public bool UseDefaultControllerInput = true;
        public bool AutoRun = true;
        public bool WalkOnRunButton = true;

        public bool DecreaseSpeedOnJump = false;
        public bool BlockVerticalInput;
        public bool BlockHorizontalInput;
        public bool BlockFireModeOnCursorVisible = false;
        public bool BlockFireModeOnPunching = true;
        public bool EnablePunchAttacks = true;
        public bool EnableMeleeWeaponsAttacks = true;
        public bool EnableShot = true;
        public bool EnableRoll = true;
        public bool EnableAim = true;
        public bool EnableProne = true;

        [Header("Physical Damage")]
        public bool PhysicalDamage = true;
        public bool DoRagdollPhysicalDamage = true;
        public float PhysicalDamageStartAt = 25;
        public float PhysicalDamageMultiplier = 0.8f;
        public float RagdollStartAtDamage = 10;
        public string[] PhysicalDamageIgnoreTags = new string[] { "Player", "Enemy", "Bullet" };

        [Header("IK Settings")]
        public float RightElbowAdjustWeight = 0.5f;
        public float LeftElbowAdjustWeight = 0f;
        public float LookAtBodyWeight = 0.5f;
        public float HeadIKBodyWeight = 1;

        public bool BlockFiringMode { get; set; }

        public bool EnableControls
        {
            get => UseDefaultControllerInput;
            set => UseDefaultControllerInput = value;
        }

        public JUCharacterController() : base()
        {
            ItemToEquipOnStart = -1;
        }

        protected override void Start()
        {
            IEnumerator EquipeSelectedItem()
            {
                yield return new WaitForEndOfFrame();

                if (!AllowBareHands && Inventory != null)
                {
                    if (ItemToEquipOnStart <= -1 || !Inventory.HoldableItensRightHand[ItemToEquipOnStart].Unlocked)
                    {
                        ItemToEquipOnStart = Inventory.NextUnlockedItemLocalIndexRightHand(ItemToEquipOnStart);
                    }
                }

                SwitchToItem(ItemToEquipOnStart);
            }

            base.Start();

            StartCoroutine(EquipeSelectedItem());

            if (Inputs)
            {
                Inputs.SetActiveInputs(true);
            }
        }

        void FixedUpdate()
        {
            if (JUPauseGame.IsPaused) return;

            if (IsDead || DisableAllMove)
            {
                ResetStepCorrection();
                return;
            }

            Movement();
            ColliderSlipnessController();
            SlopeSlide();
            StepCorrectionMovement();
        }
        private void LateUpdate()
        {
            if (IsDead == true || DisableAllMove == true || JUPauseGame.IsPaused) { return; }

            RefreshItemAimRotationPivotPosition();
        }
        void Update()
        {
            if (JUPauseGame.IsPaused) return;

            FootPlacementIKController();

            GroundCheck();
            HealthCheck();

            SetAnimatorParameters();
            SetupDefaultLayersWeights();

            if (IsDead) return;

            WallAHeadCheck();

            if (DisableAllMove == false)
            {
                ControllerInputs();

                StepCorrectionCalculation();

                Rotate(HorizontalX, VerticalY);

                WieldingIKWeightController();
                RefreshItemAimRotationPivot();
                WeaponOrientator();
            }
            else
            {
                LegsLayerWeight = Mathf.Lerp(LegsLayerWeight, 0, 8 * Time.deltaTime);
            }

            Events.UpdateRuntimeEventsCallbacks(this);
        }

        #region INPUTS
        public virtual void DisableControlsAndResetInputs()
        {
            EnableControls = false;
            IsAiming = false;
            FiringMode = false;

            _Move(0, 0, false);
        }

        public virtual void ControllerInputs()
        {
            if (!UseDefaultControllerInput)
                return;

            if (!Inputs)
            {
                Debug.LogError($"The player character {name} doesn't have a {nameof(JUPlayerCharacterInputAsset)} assigned.");
                return;
            }

            // Get Input Values
            bool shotInput = Inputs.IsShotPressed;
            bool shotInputDown = Inputs.IsShotTriggered;
            bool meleeAttackInput = Inputs.IsMeleeWeaponAttackTriggered;
            bool punchInputDown = Inputs.IsPunchTriggered;
            bool reloadTriggered = Inputs.IsReloadTriggered;
            bool aimInput = Inputs.IsAimPressed;
            bool aimInputDown = Inputs.IsAimTriggered;
            bool isProneTriggered = Inputs.IsProneTriggered;
            bool isCrouchTriggered = Inputs.IsCrouchTriggered;
            bool isRunPressed = Inputs.IsRunPressed;
            bool isRunPerformed = Inputs.IsRunPerformed;
            bool isRollTriggered = Inputs.IsRollTriggered;
            bool isNextItemTriggered = Inputs.IsEquipeNextItemTriggered;
            bool isPreviousItemTriggered = Inputs.IsEquipePreviousItemTriggered;
            bool isJumpTriggered = Inputs.IsJumpTriggered;
            Vector2 moveAxis = Inputs.MoveAxis;

            // Force Blocking Movement Axis Input
            if (BlockHorizontalInput) moveAxis.x = 0;
            if (BlockVerticalInput) moveAxis.y = 0;

            // Firing Mode timer

            // Item switching
            if (isNextItemTriggered) SwitchToNextItem();
            if (isPreviousItemTriggered) SwitchToPreviousItem();
            if (Inputs.IsEquipSlot1Triggered) SwitchToItemInSequentialSlot(InventorySystem.JUInventory.SequentialSlotsEnum.first);
            if (Inputs.IsEquipSlot2Triggered) SwitchToItemInSequentialSlot(InventorySystem.JUInventory.SequentialSlotsEnum.second);
            if (Inputs.IsEquipSlot3Triggered) SwitchToItemInSequentialSlot(InventorySystem.JUInventory.SequentialSlotsEnum.third);
            if (Inputs.IsEquipSlot4Triggered) SwitchToItemInSequentialSlot(InventorySystem.JUInventory.SequentialSlotsEnum.fourth);
            if (Inputs.IsEquipSlot5Triggered) SwitchToItemInSequentialSlot(InventorySystem.JUInventory.SequentialSlotsEnum.fifth);
            if (Inputs.IsEquipSlot6Triggered) SwitchToItemInSequentialSlot(InventorySystem.JUInventory.SequentialSlotsEnum.sixth);
            if (Inputs.IsEquipSlot7Triggered) SwitchToItemInSequentialSlot(InventorySystem.JUInventory.SequentialSlotsEnum.seventh);
            if (Inputs.IsEquipSlot8Triggered) SwitchToItemInSequentialSlot(InventorySystem.JUInventory.SequentialSlotsEnum.eighth);
            if (Inputs.IsEquipSlot9Triggered) SwitchToItemInSequentialSlot(InventorySystem.JUInventory.SequentialSlotsEnum.ninth);
            if (Inputs.IsEquipSlot10Triggered) SwitchToItemInSequentialSlot(InventorySystem.JUInventory.SequentialSlotsEnum.tenth);

            if (EnableProne == false)
            {
                isProneTriggered = false;
            }

            //Block a necessary Inputs if cursor is not visible
            if (Cursor.visible == true && Cursor.lockState != CursorLockMode.Locked && JUGameManager.IsMobileControls == false && BlockFireModeOnCursorVisible)
            {
                shotInput = false;
                shotInputDown = false;
                aimInput = false;
                aimInputDown = false;
                punchInputDown = false;
                meleeAttackInput = false;
                IsItemInputBlocked = true;
            }

            ControllerInputs(
                moveAxis: moveAxis,
                shotInput: shotInput,
                shotInputDown: shotInputDown,
                meleeAttackInput: meleeAttackInput,
                punchInputDown: punchInputDown,
                reloadTriggered: reloadTriggered,
                aimInput: aimInput,
                aimInputDown: aimInputDown,
                isRunPressed: isRunPressed,
                isRunPerformed: isRunPerformed,
                isRollTriggered: isRollTriggered,
                isJumpTriggered: isJumpTriggered
            );

            //Crouch
            if (isCrouchTriggered)
            {
                if (IsCrouched == false || IsProne == true)
                {
                    _Crouch();
                }
                else
                {
                    _GetUp();
                }
            }

            //Prone
            if (isProneTriggered)
            {
                if (IsProne == false)
                {
                    _Prone();
                }
                else
                {
                    _GetUp();
                    _GetUp();
                }
            }

            //Mobile Run Button Auto-Run
            if (JUGameManager.IsMobileControls && BlockVerticalInput == false)
            {
                if (isRunPressed && HorizontalX == 0 && VerticalY == 0)
                {
                    if (SprintOnRunButton)
                    {
                        IsSprinting = true;
                        if (UnlimitedSprintDuration) ReachedMaxSprintSpeed = false;
                    }

                    IsRunning = true;
                    IsCrouched = false;
                    IsMoving = true;
                    VerticalY = Mathf.Lerp(VerticalY, 1f, 8 * Time.deltaTime);

                }
            }

            //Auto Run
            if (WalkOnRunButton)
            {
                if (AutoRun && isRunPressed == false && IsCrouched == false)
                {
                    if (Mathf.Abs(HorizontalX) > 0.5f || Mathf.Abs(VerticalY) > 0.5f)
                    {
                        IsRunning = true;
                    }
                }
            }
            else
            {
                if (AutoRun && IsCrouched == false)
                {
                    if (Mathf.Abs(HorizontalX) > 0.5f || Mathf.Abs(VerticalY) > 0.5f)
                    {
                        IsRunning = true;
                    }
                }
            }
        }

        public virtual void ControllerInputs(Vector2 moveAxis, bool shotInput, bool shotInputDown, bool meleeAttackInput, bool punchInputDown, bool reloadTriggered, bool aimInput, bool aimInputDown, bool isRunPressed, bool isRunPerformed, bool isRollTriggered, bool isJumpTriggered)
        {
            if (EnableShot == false)
            {
                shotInput = false;
                shotInputDown = false;
                IsItemInputBlocked = true;
            }

            if (EnableMeleeWeaponsAttacks == false)
            {
                meleeAttackInput = false;
            }

            if (EnablePunchAttacks == false)
            {
                punchInputDown = false;
            }

            if (EnableAim == false)
            {
                aimInput = false;
                aimInputDown = false;
            }

            if (EnableRoll == false)
            {
                isRollTriggered = false;
            }

            // Force Blocking Movement Axis Input
            if (BlockHorizontalInput) moveAxis.x = 0;
            if (BlockVerticalInput) moveAxis.y = 0;

            HorizontalX = moveAxis.x;
            VerticalY = moveAxis.y;

            // Firing Mode timer
            FireModeTimer(shotInput, aimInput);

            // Prone Get Up
            if (MaxWalkableAngle > 0 && (GroundAngle > MaxWalkableAngle / 1.5f && IsProne))
            {
                _GetUp();
            }

            //Get Up
            if (IsCrouched == true && isRunPressed)
            {
                _GetUp();
            }

            //Jump
            if (isJumpTriggered && IsJumping == false)
            {
                _Jump();
            }
            //New Jump Delay
            _NewJumpDelay(0.2f, DecreaseSpeedOnJump);


            //Roll
            if (isRollTriggered)
            {
                _Roll();
            }

            //Running
            if (isRunPressed && IsMoving)
            {
                if (AutoRun && WalkOnRunButton)
                {
                    IsRunning = false;
                }
                else
                {
                    IsRunning = true;
                }
                if (SprintingSkill)
                {
                    //Force Sprinting
                    if (SprintOnRunButton == true && FiringMode == false && IsCrouched == false && CanSprint && (Mathf.Abs(HorizontalX) > 0.5f || Mathf.Abs(VerticalY) > 0.5f))
                    {
                        IsRunning = true;
                        IsSprinting = true;
                        CanSprint = true;
                    }
                }
            }
            else
            {
                IsRunning = false;
                if (SprintingSkill == true && SprintOnRunButton == true && IsCrouched == false && CanSprint)
                {
                    IsSprinting = false;
                }
            }

            //Force stop sprinting
            if (isRunPerformed && SprintOnRunButton == true)
            {
                IsSprinting = false;
            }

            //Infinite Sprinting
            if (SprintingSkill && IsSprinting == true && UnlimitedSprintDuration && FiringMode == false) ReachedMaxSprintSpeed = false;

            //Disable Aiming if isnt in Fire Mode
            if (!FiringMode) IsAiming = false;

            //All Items Using. Tags: Weapon, Melee, Gun, Shot, Reload, Aim
            if (Inventory != null)
            {
                DefaultUseOfAllItems(shotInput, meleeAttackInput, shotInputDown, Inventory.IsPickingItem ? false : reloadTriggered, aimInput, aimInputDown, punchInputDown);
            }
            else
            {
                DefaultUseOfAllItems(shotInput, meleeAttackInput, shotInputDown, reloadTriggered, aimInput, aimInputDown, punchInputDown);
            }
            // >>> Firing Mode Trigger
            if ((shotInput || aimInput) && FiringMode == false && IsRolling == false && IsDriving == false && IsReloading == false && LocomotionMode != MovementMode.JuTpsClassic)
            {
                if ((BlockFireModeOnPunching && IsPunching) == false)
                {
                    FiringModeIK = true;
                    FiringMode = true;
                }
            }
            if (BlockFireModeOnPunching && (IsPunching || !IsItemEquiped) && LocomotionMode != MovementMode.AwaysInFireMode)
            {
                FiringMode = false;
                FiringModeIK = false;
            }

            if (!EnablePunchAttacks && !HoldableItemInUseRightHand)
            {
                FiringMode = false;
                FiringModeIK = false;
            }

            // >>> Force Block Firing Mode
            if (IsBlockingFireMode(HoldableItemInUseRightHand)) { FiringMode = false; FiringModeIK = false; }


            // Block Firing Mode if cursor is not visible
            if (Cursor.visible == true && Cursor.lockState != CursorLockMode.Locked && JUGameManager.IsMobileControls == false && BlockFireModeOnCursorVisible)
            {
                FiringMode = false;
                FiringModeIK = false;
            }

            if (BlockFiringMode)
            {
                FiringMode = false;
                FiringModeIK = false;
            }


        }
        #endregion




        #region ANIMATOR
        protected virtual void SetupDefaultLayersWeights()
        {
            SetDefaultAnimatorsLayersWeight(AnimatorParameters, LegsLayerWeight, RightArmLayerWeight, LeftArmLayerWeight, BothArmsLayerWeight, WeaponSwitchLayerWeight);

            if (IsMeleeAttacking)
            {
                return;
            }

            // >>> Firing Mode Legs Animation Weight
            bool LegMotionEnabledCondition = (FiringMode == true && IsRolling == false && IsDriving == false && DisableAllMove == false);
            LegsLayerWeight = Mathf.Lerp(LegsLayerWeight, (LegMotionEnabledCondition) ? 1 : 0, 5 * Time.deltaTime);

            //Reloading Condition
            bool isReloading = (IsReloading || anim.GetCurrentAnimatorStateInfo(AnimatorParameters._BothArmsLayerIndex).IsName("Reload Right Hand Weapon")
                                            || anim.GetCurrentAnimatorStateInfo(AnimatorParameters._BothArmsLayerIndex).IsName("Reload Left Hand Weapon"));

            // >>> Righ Arm Layer Weight
            if (HoldableItemInUseRightHand != null)
            {
                bool EnabledCondition = (!IsDriving && !IsRolling && !IsReloading);

                if (HoldableItemInUseRightHand.HoldPose != JUHoldableItem.ItemHoldingPose.Free)
                {
                    RightArmLayerWeight = Mathf.MoveTowards(RightArmLayerWeight, EnabledCondition ? 0.8f : 0, 2 * Time.deltaTime);
                }
                else
                {
                    RightArmLayerWeight = Mathf.MoveTowards(RightArmLayerWeight, 0.0f, 2 * Time.deltaTime);
                }
            }
            else
            {
                RightArmLayerWeight = Mathf.MoveTowards(RightArmLayerWeight, 0, 2f * Time.deltaTime);
            }

            // >>> Left Arm Layer Weight
            if (HoldableItemInUseLeftHand != null)
            {
                bool EnabledCondition = (!IsDriving && !IsRolling && !IsReloading && !IsWeaponSwitching);
                LeftArmLayerWeight = Mathf.MoveTowards(LeftArmLayerWeight, EnabledCondition ? 0.8f : 0, 2 * Time.deltaTime);
            }
            else
            {
                LeftArmLayerWeight = Mathf.MoveTowards(LeftArmLayerWeight, 0, 2f * Time.deltaTime);
            }

            bool LeftHandWielding = HoldableItemInUseLeftHand == null ? false : true;
            bool RightHandWielding = HoldableItemInUseRightHand == null ? false : true;

            // >>> Both Arms Layer Weight
            if ((LeftHandWielding || RightHandWielding))
            {
                //Right Hand (!= | ==)
                if (HoldableItemInUseRightHand != null && HoldableItemInUseLeftHand == null)
                {
                    if (HoldableItemInUseRightHand.OppositeHandPosition != null || isReloading)
                    {
                        BothArmsLayerWeight = Mathf.MoveTowards(BothArmsLayerWeight, 1, 2f * Time.deltaTime);
                    }
                    else
                    {
                        BothArmsLayerWeight = Mathf.MoveTowards(BothArmsLayerWeight, 0, 2f * Time.deltaTime);
                    }
                }
                //Left Hand ( == | !=)
                if (HoldableItemInUseRightHand == null && HoldableItemInUseLeftHand != null)
                {
                    if (HoldableItemInUseLeftHand.OppositeHandPosition != null || isReloading)
                    {
                        BothArmsLayerWeight = Mathf.MoveTowards(BothArmsLayerWeight, isReloading ? 1 : 0, 2f * Time.deltaTime);
                    }
                    else
                    {
                        BothArmsLayerWeight = Mathf.MoveTowards(BothArmsLayerWeight, 0, 2f * Time.deltaTime);
                    }
                }
                //Dual ( != | != )
                if (HoldableItemInUseRightHand != null && HoldableItemInUseLeftHand != null)
                {
                    BothArmsLayerWeight = Mathf.MoveTowards(BothArmsLayerWeight, isReloading ? 1 : 0, 2f * Time.deltaTime);
                }
            }
            else
            {
                BothArmsLayerWeight = Mathf.MoveTowards(BothArmsLayerWeight, isReloading ? 1 : 0, 2f * Time.deltaTime);
            }
            if (isReloading)
            {
                BothArmsLayerWeight = 1;
            }

            if (IsWeaponSwitching)
            {
                FiringModeIK = false;
                WeaponSwitchLayerWeight = 1;
            }
            else
            {
                WeaponSwitchLayerWeight = Mathf.MoveTowards(WeaponSwitchLayerWeight, 0, 3 * Time.deltaTime);
            }
        }
        public virtual void SetAnimatorParameters()
        {
            //Get World Space blend tree values from horizontal and vertical inputs
            Vector3 CorrectBlendTreeValues = WordSpaceToBlendTreeSpace(GetLookPosition(), DirectionTransform);
            float VY = 0;
            float HX = 0;

            if (FiringMode)
            {
                //Different movement on mobile to avoid joystick bugs. 
                if (JUGameManager.IsMobileControls)
                {
                    VY = Mathf.Lerp(anim.GetFloat(AnimatorParameters.VerticalInput), 8 * VelocityMultiplier * CorrectBlendTreeValues.z, 8 * Time.deltaTime);
                    HX = Mathf.Lerp(anim.GetFloat(AnimatorParameters.HorizontalInput), 8 * VelocityMultiplier * CorrectBlendTreeValues.x, 8 * Time.deltaTime);
                }
                else
                {
                    VY = Mathf.Lerp(anim.GetFloat(AnimatorParameters.VerticalInput), 6 * VelocityMultiplier * CorrectBlendTreeValues.z, 4 * Time.deltaTime);
                    HX = Mathf.Lerp(anim.GetFloat(AnimatorParameters.HorizontalInput), 6 * VelocityMultiplier * CorrectBlendTreeValues.x, 4 * Time.deltaTime);
                }
            }

            //Set health parameters
            if (AnimatorParameters.Dying != "") anim.SetBool(AnimatorParameters.Dying, IsDead);

            //Set move direction parameters
            if (AnimatorParameters.VerticalInput != "") anim.SetFloat(AnimatorParameters.VerticalInput, VY);
            if (AnimatorParameters.HorizontalInput != "") anim.SetFloat(AnimatorParameters.HorizontalInput, HX);

            //Set velocity parameter
            if (AnimatorParameters.Speed != "") anim.SetFloat(AnimatorParameters.Speed, VelocityMultiplier);

            //Set locomotion parameters
            if (AnimatorParameters.Moving != "") anim.SetBool(AnimatorParameters.Moving, IsMoving);
            if (AnimatorParameters.Running != "") anim.SetBool(AnimatorParameters.Running, IsRunning);

            //Ungrounded parameters
            if (AnimatorParameters.Grounded != "") anim.SetBool(AnimatorParameters.Grounded, IsGrounded);
            if (AnimatorParameters.Jumping != "") anim.SetBool(AnimatorParameters.Jumping, IsJumping);

            //Crouch parameters
            if (AnimatorParameters.Crouch != "") anim.SetBool(AnimatorParameters.Crouch, IsCrouched);

            //Prone parameters
            if (AnimatorParameters.Prone != "") anim.SetBool(AnimatorParameters.Prone, IsProne);

            //Roll
            //The roll action is a trigger, call "_Roll();" when you want the character roll
            //Moving Body Rotation Animation
            if (AnimatorParameters.MovingTurn != "")
            {
                CalculateBodyRotation(ref BodyRotation);
                anim.SetFloat(AnimatorParameters.MovingTurn, BodyRotation);
            }

            //Idle Turn/Rotating Animation
            if (AnimatorParameters.IdleTurn != "")
            {
                CalculateRotationIntensity(ref IdleTurn);
                anim.SetFloat(AnimatorParameters.IdleTurn, IdleTurn);
            }

            //Fire mode parameters
            if (AnimatorParameters.ItemEquiped != "") anim.SetBool(AnimatorParameters.ItemEquiped, IsItemEquiped);
            if (AnimatorParameters.FireMode != "") anim.SetBool(AnimatorParameters.FireMode, FiringMode);

            //Reset Switch Animation
            if (IsWeaponSwitching == false && WeaponSwitchLayerWeight == 0 && AnimatorParameters._SwitchWeaponLayerIndex > -1) anim.Play("Empty", AnimatorParameters._SwitchWeaponLayerIndex);

            //Set Item Wielding
            if (AnimatorParameters.ItemsWieldingIdentifier != "") anim.SetInteger(AnimatorParameters.ItemsWieldingIdentifier, GetWieldingID());

            //Set Item Wielding
            if (AnimatorParameters.ItemWieldingRightHandPoseID != "") anim.SetFloat(AnimatorParameters.ItemWieldingRightHandPoseID, (HoldableItemInUseRightHand != null) ? HoldableItemInUseRightHand.GetWieldingPoseIndex() : 0);
            if (AnimatorParameters.ItemWieldingLeftHandPoseID != "") anim.SetFloat(AnimatorParameters.ItemWieldingLeftHandPoseID, (HoldableItemInUseLeftHand != null) ? HoldableItemInUseLeftHand.GetWieldingPoseIndex() : 0);
        }
        #endregion



        #region CONTROLLER LOCOMOTION
        protected virtual void Movement()
        {
            LocomotionModeController();

            if (IsCrouched)
            {
                if (IsRunning && AutoRun == true)
                {
                    CanSprint = true;
                    IsRunning = false;
                    ReachedMaxSprintSpeed = false;
                    CurrentSprintSpeedIntensity = 0;
                }
            }

            //Ragdoll Controll
            if (Ragdoller != null)
            {
                if (Ragdoller.State != AdvancedRagdollController.RagdollState.Animated)
                {
                    IsRagdolled = true;
                    IsAiming = false;
                    FiringMode = false;
                    ArmsWeightIK = 0;
                    LeftHandWeightIK = 0;
                    RightHandWeightIK = 0;
                    IsArmedWeight = 0;
                    BothArmsLayerWeight = 0;
                    DisableLocomotion();
                }
                else
                {
                    IsRagdolled = false;
                }
            }

            //Handle Root Motion
            if (RootMotion)
            {
                if (IsGrounded == true && IsJumping == false && IsRolling == false && FiringMode == false)
                {
                    anim.applyRootMotion = true;
                }
                else
                {
                    anim.applyRootMotion = false;
                }
            }

            // >>> Rolling Movement
            if (IsRolling && (RootMotion == false || FiringMode))
            {
                if (IsGrounded == false) IsRolling = false;
                if (CurvedMovement) { MoveForward(1.5f); } else { MoveDirectional(1.5f); }
            }

            // >>> No move condition
            if (CanMove == false) { VelocityMultiplier = 0; return; }

            // >>> In Air Movement Controller
            InAirMovementControl(JumpInert: true);

            //Moving Check
            IsMoving = (Mathf.Abs(VerticalY) != 0 || Mathf.Abs(HorizontalX) != 0);

            //>>> Locomotion / Movement <<<
            //If you want to edit the movement, you can edit it in the script "JUCharacterControllerCore.cs" or override the methods below.

            // Default Free Locomotion
            DoFreeMovement(FiringMode);
            //Default Fire Mode Locomotion
            DoFireModeMovement(FiringMode);


            //Weapon Switching Animation Timer
            if (WeaponSwitchingCurrentTime <= 1 && IsWeaponSwitching)
            {
                WeaponSwitchingCurrentTime += Time.deltaTime;
                if (WeaponSwitchingCurrentTime >= 0.3f)
                {
                    if (FiringMode) { FiringModeIK = true; }

                    IsWeaponSwitching = false;
                    WeaponSwitchingCurrentTime = 0;
                }
            }
        }
        protected virtual void LocomotionModeController()
        {
            switch (LocomotionMode)
            {
                case MovementMode.AwaysInFireMode:
                    if (!FiringMode) FiringModeIK = true;

                    FiringMode = true;
                    CurrentTimeToDisableFireMode = 0;

                    if (IsReloading) FiringModeIK = false;
                    break;
                case MovementMode.JuTpsClassic:
                    FiringMode = IsItemEquiped;
                    CurrentTimeToDisableFireMode = IsItemEquiped ? 0 : CurrentTimeToDisableFireMode;
                    break;
            }
        }

        public void DisableLocomotion(float duration = 0)
        {
            HorizontalX = 0;
            VerticalY = 0;
            VelocityMultiplier = 0;
            DisableAllMove = true;

            if (LocomotionMode != MovementMode.AwaysInFireMode)
                FiringMode = false;

            CanMove = false;

            if (duration > 0) Invoke(nameof(enableMove), duration);
        }
        public void EnableMove()
        {
            DisableAllMove = false;
        }

        #endregion



        #region ITEM MANAGEMENT
        private void WeaponOrientator()
        {
            if (Inventory != null)
            {
                CurrentItemIDRightHand = Inventory.CurrentRightHandItemID;
                CurrentItemIDLeftHand = Inventory.CurrentLeftHandItemID;

                IsItemEquiped = Inventory.IsItemSelected;
            }
            //Weapon Control
            if (IsItemEquiped)
            {
                //Weapon Orientation with camera
                if (ViewCamera != null)
                {
                    if (RightHandWeapon != null)
                    {
                        Vector3 orientation = (LookAtPosition != Vector3.zero) ? GetCurrentWeaponLookDirection() : ViewCamera.transform.forward;
                        RightHandWeapon.SetWeaponOrientation(ViewCamera.transform.position, orientation);
                    }
                    if (LeftHandWeapon != null)
                    {
                        Vector3 orientation = (LookAtPosition != Vector3.zero) ? GetCurrentWeaponLookDirection() : ViewCamera.transform.forward;
                        LeftHandWeapon.SetWeaponOrientation(ViewCamera.transform.position, orientation);
                    }
                }
                else
                {
                    //Weapon orientation without camera
                    if (RightHandWeapon != null)
                    {
                        RightHandWeapon.SetWeaponOrientation(Vector3.zero, GetCurrentWeaponLookDirection());
                    }
                    if (LeftHandWeapon != null)
                    {
                        LeftHandWeapon.SetWeaponOrientation(Vector3.zero, GetCurrentWeaponLookDirection());
                    }
                }
            }

            //If is Armed
            if (CurrentItemIDRightHand == -1 && CurrentItemIDLeftHand == -1)
            {
                IsItemEquiped = false;
            }
            else
            {
                IsItemEquiped = true;
            }

            if (IsBlockingFireMode(HoldableItemInUseRightHand) || IsBlockingFireMode(HoldableItemInUseLeftHand))
            {
                FiringMode = false;
                FiringModeIK = false;
            }
        }
        private void WieldingIKWeightController()
        {
            //Disable FireMode IK when isn't in FireMode
            if (FiringMode == false) FiringModeIK = false;

            // Hands IK
            if (IsItemEquiped)
            {
                SmoothLeftHandPosition(25);
                SmoothRightHandPosition(25);
                if (IsAiming)
                {
                    DoHandPositioningNoSmoothing();
                }
            }

            // Look IK Weight Control (Head, Spine)
            if (FiringMode && IsReloading == false)
            {
                LookWeightIK = Mathf.Lerp(LookWeightIK, 1f, 5f * Time.deltaTime);
            }
            else
            {
                LookWeightIK = Mathf.Lerp(LookWeightIK, 0f, 6f * Time.deltaTime);
            }

            // Arms IK Weight Control
            if (FiringModeIK == true && IsWeaponSwitching == false && IsRolling == false)
            {
                ArmsWeightIK = Mathf.Lerp(ArmsWeightIK, 1f, 1 * Time.deltaTime);
            }
            else
            {
                ArmsWeightIK = Mathf.Lerp(ArmsWeightIK, 0f, 10 * Time.deltaTime);
            }

            if (IsWeaponSwitching)
            {
                LeftHandWeightIK = 0;
                RightHandWeightIK = 0;
            }
            else
            {
                float IKTransitionSpeed = 15;
                if (IsRolling == false && IsReloading == false)
                {
                    // >>> Left Hand IK Weight 
                    if (HoldableItemInUseLeftHand != null)
                    {
                        if (HoldableItemInUseLeftHand.HoldPose != JUHoldableItem.ItemHoldingPose.Free)
                        {
                            if (FiringModeIK)
                            {
                                LeftHandWeightIK = Mathf.Lerp(LeftHandWeightIK, 1, IKTransitionSpeed * Time.deltaTime);
                            }
                            else
                            {
                                LeftHandWeightIK = Mathf.Lerp(LeftHandWeightIK, 0, IKTransitionSpeed * Time.deltaTime);
                            }
                        }
                        else
                        {
                            if (HoldableItemInUseRightHand != null)
                            {
                                if (HoldableItemInUseRightHand.OppositeHandPosition != null)
                                {
                                    LeftHandWeightIK = Mathf.Lerp(LeftHandWeightIK, 1, IKTransitionSpeed * Time.deltaTime);
                                }
                                else
                                {
                                    LeftHandWeightIK = Mathf.Lerp(LeftHandWeightIK, 0, IKTransitionSpeed * Time.deltaTime);
                                }
                            }
                            else
                            {
                                LeftHandWeightIK = Mathf.Lerp(LeftHandWeightIK, 0, IKTransitionSpeed * Time.deltaTime);
                            }
                        }
                    }
                    else
                    {
                        if (HoldableItemInUseRightHand != null)
                        {
                            if (HoldableItemInUseRightHand.OppositeHandPosition != null)
                            {
                                LeftHandWeightIK = Mathf.Lerp(LeftHandWeightIK, (!FiringModeIK && FiringMode) ? 0 : 1, IKTransitionSpeed * Time.deltaTime);
                            }
                            else
                            {
                                LeftHandWeightIK = Mathf.Lerp(LeftHandWeightIK, 0, IKTransitionSpeed * Time.deltaTime);
                            }
                        }
                        else
                        {
                            LeftHandWeightIK = Mathf.Lerp(LeftHandWeightIK, 0, IKTransitionSpeed * Time.deltaTime);
                        }
                    }

                    // >>> Right Hand IK Weight
                    if (HoldableItemInUseRightHand != null)
                    {
                        if (HoldableItemInUseRightHand.HoldPose != JUHoldableItem.ItemHoldingPose.Free)
                        {
                            if (FiringModeIK)
                            {
                                RightHandWeightIK = Mathf.Lerp(RightHandWeightIK, 1, IKTransitionSpeed * Time.deltaTime);
                            }
                            else
                            {
                                RightHandWeightIK = Mathf.Lerp(RightHandWeightIK, 0, IKTransitionSpeed * Time.deltaTime);
                            }
                        }
                        else
                        {
                            if (HoldableItemInUseLeftHand != null)
                            {
                                if (HoldableItemInUseLeftHand.OppositeHandPosition != null)
                                {
                                    RightHandWeightIK = Mathf.Lerp(RightHandWeightIK, 1, IKTransitionSpeed * Time.deltaTime);
                                }
                                else
                                {
                                    RightHandWeightIK = Mathf.Lerp(RightHandWeightIK, 0, IKTransitionSpeed * Time.deltaTime);
                                }
                            }
                            else
                            {
                                RightHandWeightIK = Mathf.Lerp(RightHandWeightIK, 0, IKTransitionSpeed * Time.deltaTime);
                            }
                        }
                    }
                    else
                    {
                        if (HoldableItemInUseLeftHand != null)
                        {
                            if (HoldableItemInUseLeftHand.OppositeHandPosition != null)
                            {
                                RightHandWeightIK = Mathf.Lerp(RightHandWeightIK, (!FiringModeIK && FiringMode) ? 0 : 1, IKTransitionSpeed * Time.deltaTime);
                            }
                            else
                            {
                                RightHandWeightIK = Mathf.Lerp(RightHandWeightIK, 0, IKTransitionSpeed * Time.deltaTime);
                            }
                        }
                        else
                        {
                            RightHandWeightIK = Mathf.Lerp(RightHandWeightIK, 0, IKTransitionSpeed * Time.deltaTime);
                        }
                    }
                }
                else
                {
                    // Keep IK in Rolling
                    if (IsRolling && HoldableItemInUseRightHand != null)
                    {
                        if (HoldableItemInUseRightHand.OppositeHandPosition != null)
                        {
                            LeftHandWeightIK = 1;
                            return;
                        }
                    }
                    LeftHandWeightIK = Mathf.Lerp(LeftHandWeightIK, 0, IKTransitionSpeed * Time.deltaTime);
                    RightHandWeightIK = Mathf.Lerp(RightHandWeightIK, 0, IKTransitionSpeed * Time.deltaTime);
                }
            }
        }
        Quaternion storedAimPivotRotation = Quaternion.identity;
        private void RefreshItemAimRotationPivot()
        {
            //>> Pivot Weapons Rotation
            Vector3 CamEuler = GetLookDirectionEulerAngles();

            //Refresh item wielding rotation center rotation
            if (FiringMode)
            {
                storedAimPivotRotation = Quaternion.Lerp(storedAimPivotRotation, Quaternion.Euler(CamEuler), 16 * Time.deltaTime);
            }
            else
            {
                storedAimPivotRotation = Quaternion.Lerp(storedAimPivotRotation, transform.rotation, 16 * Time.deltaTime);
            }

            PivotItemRotation.transform.rotation = storedAimPivotRotation;
            if (IsAiming)
            {
                PivotItemRotation.transform.rotation = Quaternion.Euler(CamEuler);
                for (int i = 0; i < WeaponHoldingPositions.WeaponPositionTransform.Count; i++)
                {
                    WeaponHoldingPositions.WeaponPositionTransform[i].localPosition = WeaponHoldingPositions._storedLocalPositions[i];
                }
            }
        }
        private void RefreshItemAimRotationPivotPosition()
        {
            //>> Pivot Weapon Position

            //Prone IK Adjust
            Vector3 HumanoidSpinePronePosition = HumanoidSpine.position + transform.forward * 0.2f - transform.up * 0.2f;
            Vector3 TargetHumanoidSpinePosition = IsProne == false ? HumanoidSpine.position : HumanoidSpinePronePosition;

            // Items/Weapons Aim Rotation Center Rotation
            PivotItemRotation.transform.position = TargetHumanoidSpinePosition;
        }

        #endregion



        #region JU FOOT PLACEMENT INTEGRATION
        private void FootPlacementIKController()
        {
            if (FootPlacerIK != null)
            {
                if (!IsGrounded || IsJumping || IsDriving || IsDead || IsRolling || IsRagdolled || IsProne)
                {
                    FootPlacerIK.SmoothIKTransition = false;
                    FootPlacerIK.BlockBodyPositioning = true;
                    FootPlacerIK.EnableDynamicBodyPlacing = false;
                }
                else
                {
                    //Enable Foot Placement
                    FootPlacerIK.SmoothIKTransition = true;
                    if (!IsCrouched)
                    {
                        FootPlacerIK.EnableDynamicBodyPlacing = true;
                    }
                    else
                    {
                        FootPlacerIK.EnableDynamicBodyPlacing = false;
                    }
                }
            }
        }
        #endregion

        #region PHYSICAL DAMAGE FUNCTIONS
        public void EnablePhysicalDamage() => PhysicalDamage = true;
        public void DisablePhysicalDamage() => PhysicalDamage = false;
        public void DisablePhysicalDamageForSeconds(float seconds = 1)
        {
            DisablePhysicalDamage();
            if (IsInvoking(nameof(EnablePhysicalDamage))) { CancelInvoke(nameof(EnablePhysicalDamage)); }
            Invoke(nameof(EnablePhysicalDamage), seconds);
        }

        #endregion

        #region Physics Check
        void OnTriggerEnter(Collider other)
        {
            if (other.gameObject.tag == "DeadZone")
            {
                KillCharacter();
            }
            if (other.gameObject.tag == "RagdollZone" && Ragdoller != null && !IsDriving)
            {
                Ragdoller.State = AdvancedRagdollController.RagdollState.Ragdolled;
                IsArmedWeight = 0;
            }
        }

        void OnCollisionEnter(Collision other)
        {
            if (other.gameObject.tag == "DeadZone")
            {
                KillCharacter();
            }
            if (other.gameObject.tag == "RagdollZone" && Ragdoller != null)
            {
                Ragdoller.State = AdvancedRagdollController.RagdollState.Ragdolled;
            }

            // >>> Physical Damage System
            if (PhysicalDamage == false) return;

            for (int i = 0; i < PhysicalDamageIgnoreTags.Length; i++)
            {
                if (other.collider.CompareTag(PhysicalDamageIgnoreTags[i]))
                    return;
            }

            if (other.gameObject.TryGetComponent(out Rigidbody rbOtherPhysicObject))
            {
                Vector3 contactPoint = other.contacts[0].point;
                Vector3 contactDirection = (contactPoint - transform.position).normalized;

                Vector3 otherRbVelocity = rbOtherPhysicObject.linearVelocity;
                Vector3 otherRbMoveDirection = otherRbVelocity.normalized;

                // -1 = a physical object is moving into character direction
                // 1 = a physical object is moving in character oposite direction
                float CollisionPressure = Vector3.Dot(contactDirection, otherRbMoveDirection);

                if (CollisionPressure > -0.1) return;
                float physicalDamage = PhysicalDamageMultiplier * (rbOtherPhysicObject.linearVelocity.magnitude / 20 * rbOtherPhysicObject.mass);

                // Do physical damage
                if (physicalDamage > PhysicalDamageStartAt)
                {
                    IHealth.DamageInfo damageInfo = new IHealth.DamageInfo
                    {
                        Damage = physicalDamage,
                        HitDirection = otherRbMoveDirection.magnitude > 0.9f ? -otherRbMoveDirection : contactDirection,
                        HitPosition = contactPoint,
                        HitOriginPosition = contactPoint,
                        DamageOwner = rbOtherPhysicObject.gameObject
                    };
                    TakeDamage(damageInfo);
                }
                // Do ragdoll
                if (Ragdoller)
                {
                    if (physicalDamage > RagdollStartAtDamage) Ragdoller.State = AdvancedRagdollController.RagdollState.Ragdolled;
                }

            }
        }


        #endregion


        void OnAnimatorIK(int layerIndex)
        {
            if (IsDead || InverseKinematics == false) return;

            //Get Original Spine Rotation
            OriginalSpineRotation = anim.GetBoneTransform(HumanBodyBones.Spine).transform.localRotation;

            //Firing Mode IK
            if (IsDriving == false)
            {
                //If you have problems with the elbow ik on your left arm, uncomment the line below
                //LeftHandToRespectiveIKPosition(LeftHandWeightIK, LeftHandWeightIK / 1.2f);

                LeftHandToRespectiveIKPosition(LeftHandWeightIK, LeftHandWeightIK * LeftElbowAdjustWeight);

                if (IsDualWielding == false && IsRolling) return;
                RightHandToRespectiveIKPosition(RightHandWeightIK, RightHandWeightIK * RightElbowAdjustWeight);


                // Firing Mode Look At
                Vector3 LookingPosition = GetLookPosition();

                // Body Look At IK
                float ProneBodyWeight = (LookAtBodyWeight == 0) ? 0 : 0.1f;
                float BodyWeight = (IsProne) ? ProneBodyWeight : LookAtBodyWeight;

                float LookingIntensity = Vector3.Dot(transform.forward, (LookingPosition - transform.position).normalized);
                LookAtIK(LookingPosition, LookingIntensity * LookWeightIK, BodyWeight, HeadIKBodyWeight);
            }
        }

        private void OnAnimatorMove()
        {
            ApplyRootMotionOnLocomotion();
        }

    }

}