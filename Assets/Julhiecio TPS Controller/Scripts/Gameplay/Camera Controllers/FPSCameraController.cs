using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using JUTPS.JUInputSystem;
using JUTPS.VehicleSystem;
using JUTPS.WeaponSystem;

namespace JUTPS.CameraSystems
{
    [AddComponentMenu("JU TPS/Cameras/JU FPS Camera Controller")]
    public class FPSCameraController : JUCameraController
    {
        private JUTPS.CharacterBrain.JUCharacterBrain characterTarget;
        private JUTPS.CharacterBrain.JUCharacterBrain.MovementMode defaultLocomotionMode;
        float ymouse, xmouse;
        float SmoothedYMouse, SmoothedXMouse;
        float ScopeModeRecoil;
        float weight = 1;
        Vector3 CamPosition;

        Vector3 SmoothedCameraPosition;

        private Transform characterHead;
        private Vector3 drivingHeadPosition;
        private Vector3 headMovement;
        private Vector3 headMovementVelocity;
        private bool isDrivingCameraReady;
        private Vector2 freeLookTarget;
        private Vector2 freeLookRotation;
        private Vector2 freeLookVelocity;
        private float freeLookIdleTime;

        public JUPlayerCharacterInputAsset InputAsset;
        public CameraState FPSCameraState = new CameraState("FPS Camera State", 0, 100, 50);
        public CameraState AimModeCameraState = new CameraState("FPS Camera State", 0, 100, 50);
        public CameraState DrivingModeCameraState = new CameraState("FPS Camera State", 0, 1000, 70, xAdjust: 0, yAdjust: 0.1f, zAdjust: 0.1f);

        [Header("Driving")]
        // Only for vehicles without a first person Camera Position. When disabled, the camera ignores the body lean.
        public bool EnableHeadFollowOnDriving = true;
        // Seconds the camera takes to follow the driver head. The body inertia is too fast for a first person camera.
        [Min(0)] public float HeadFollowSmoothTime = 0.1f;

        [Header("Weapon Sway Config")]
        public float AimInSpeed = 6;
        public float AimOutSpeed = 6;
        public float SwaySpeed = 5;
        public float HorizontalIntensity = 1;
        public float VerticalIntensity = 1;
        public float AimHorizontalIntensity = 1;
        public float AimVerticalIntensity = 1;
        protected override void Start()
        {
            base.Start();

            SetCameraStateTransition(GetCurrentCameraState, FPSCameraState, speed: -1);
        }

        protected override void SetupTarget()
        {
            var defaultTargetToFollow = TargetToFollow;

            // Find the target to follow if is null.
            base.SetupTarget();

            if (TargetToFollow == null) return;

            if (TargetToFollow.root.TryGetComponent(out JUCharacterController JUcharacter))
            {
                characterTarget = JUcharacter;
                characterHead = characterTarget.anim.GetBoneTransform(HumanBodyBones.Head);
                defaultLocomotionMode = characterTarget.LocomotionMode;
                characterTarget.LocomotionMode = JUTPS.CharacterBrain.JUCharacterBrain.MovementMode.AwaysInFireMode;

                // Only use the spline only if there was not a default transform to follow.
                if (defaultTargetToFollow == null)
                    TargetToFollow = characterTarget.HumanoidSpine;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();

            if (characterTarget) characterTarget.LocomotionMode = JUTPS.CharacterBrain.JUCharacterBrain.MovementMode.AwaysInFireMode;
        }

        private void OnDisable()
        {
            isDrivingCameraReady = false;
            if (characterTarget) characterTarget.LocomotionMode = defaultLocomotionMode;
        }

        void Update()
        {
            if (HasTargetToFollow() == false) return;

            if (Cursor.lockState != CursorLockMode.Locked && JUPlatform.IsMobileControls == false)
            {
                ymouse = 0;
                xmouse = 0;
                return;
            }

            // Mouse Input
            if (InputAsset)
            {
                ymouse = (Aiming ? 30 : 100) * InputAsset.LookAxis.y / 100;
                xmouse = (Aiming ? 30 : 100) * InputAsset.LookAxis.x / 100;
            }

            if (characterTarget == null)
            {
                RotateCamera(ymouse, xmouse, upward: TargetToFollow.up);
                return;
            }

            characterTarget.IsRolling = false;

            if (characterTarget.IsDriving)
            {
                SetDrivingCameraState();
                DrivingFreeLook();
            }
            else
            {
                SetCameraStateTransition(GetCurrentCameraState, Aiming ? AimModeCameraState : FPSCameraState);
                RotateCamera(ymouse, xmouse, upward: characterTarget.transform.up);
            }

        }
        private void LateUpdate()
        {
            SetFieldOfView(GetCurrentCameraState.CameraFieldOfView);
            SetCameraPositionToScopePosition();
            SetCameraPositionToDrivingPosition();
        }
        private void FixedUpdate()
        {
            if (TargetToFollow == null) return;

            SetPivotCameraPosition(GetCurrentCameraState.GetCameraPivotPosition(TargetToFollow), false);
        }
        public override void RecoilReaction(float Force)
        {
            base.RecoilReaction(Force);

            ScopeModeRecoil -= Force / 30;
        }
        public void SetCameraPositionToScopePosition()
        {
            if (characterTarget == null || TargetToFollow == null) return;

            Aiming = characterTarget.IsAiming;

            if (characterTarget.IsDriving) return;

            SmoothedYMouse = Mathf.Lerp(SmoothedYMouse, xmouse * (Aiming ? AimHorizontalIntensity : HorizontalIntensity), SwaySpeed * Time.deltaTime);
            SmoothedXMouse = Mathf.Lerp(SmoothedXMouse, ymouse * (Aiming ? AimVerticalIntensity : VerticalIntensity), SwaySpeed * Time.deltaTime);
            ScopeModeRecoil = Mathf.Lerp(ScopeModeRecoil, 0, 5 * Time.deltaTime);

            Vector3 normalPosition = TargetToFollow.transform.position
                + mCamera.transform.parent.right * (GetCurrentCameraState.RightCameraOffset - SmoothedYMouse / 10)
                + mCamera.transform.parent.up * (GetCurrentCameraState.UpCameraOffset - SmoothedXMouse / 4)
                + mCamera.transform.parent.forward * GetCurrentCameraState.ForwardCameraOffset;

            var gun = characterTarget.RightHandWeapon;

            if (gun != null && gun.AimMode != Weapon.WeaponAimMode.None && characterTarget.FiringMode)
            {
                Vector3 scopePosition = gun.transform.position
                    + gun.transform.right * (gun.CameraAimingPosition.x - SmoothedYMouse / 20)
                    + gun.transform.up * (gun.CameraAimingPosition.y - SmoothedXMouse / 20)
                    + mCamera.transform.parent.forward * (gun.CameraAimingPosition.z - ScopeModeRecoil);

                if (Aiming == false)
                {
                    weight = Mathf.MoveTowards(weight, 1, AimOutSpeed * Time.deltaTime);
                }
                else
                {
                    weight = Mathf.MoveTowards(weight, 0, AimInSpeed * Time.deltaTime);
                }

                CamPosition = Vector3.Lerp(scopePosition, normalPosition, weight);
                SmoothedCameraPosition = Vector3.Slerp(SmoothedCameraPosition, CamPosition, 60 * Time.deltaTime);
                SetCameraPosition(CamPosition, false);

                //Set Field Of View
                AimModeCameraState.CameraFieldOfView = Mathf.Lerp(AimModeCameraState.CameraFieldOfView, gun.CameraFOV, 15 * Time.deltaTime);
            }
            else
            {
                weight = Mathf.MoveTowards(weight, 1, AimOutSpeed * Time.deltaTime);
                SetCameraPosition(Vector3.Lerp(mCamera.transform.position, normalPosition, weight), false);

                AimModeCameraState.CameraFieldOfView = GetCurrentCameraState.CameraFieldOfView;
            }
        }
        private JUVehicleCharacterIK.DrivingFirstPersonCameraSettings GetVehicleCameraOptions()
        {
            JUVehicleCharacterIK vehicleCharacterIK = characterTarget.DriveVehicles.CurrentVehicleCharacterIK;
            return vehicleCharacterIK != null ? vehicleCharacterIK.FirstPersonCameraOptions : null;
        }
        private void SetDrivingCameraState()
        {
            float currentFieldOfView = GetCurrentCameraState.CameraFieldOfView;
            SetCameraStateTransition(GetCurrentCameraState, DrivingModeCameraState);
            GetCurrentCameraState.RotationSensibility = FPSCameraState.RotationSensibility;

            var vehicleCameraOptions = GetVehicleCameraOptions();

            if (vehicleCameraOptions != null && vehicleCameraOptions.CameraPosition != null)
            {
                GetCurrentCameraState.CameraFieldOfView = Mathf.Lerp(currentFieldOfView, vehicleCameraOptions.FieldOfView, 8 * Time.deltaTime);
            }
        }
        private void DrivingFreeLook()
        {
            var vehicleCameraOptions = GetVehicleCameraOptions();

            if (vehicleCameraOptions == null || vehicleCameraOptions.EnableFreeLook == false)
            {
                freeLookTarget = Vector2.zero;
                freeLookRotation = Vector2.zero;
                freeLookVelocity = Vector2.zero;
                return;
            }

            float sensibility = GetCurrentCameraState.RotationSensibility * Time.timeScale;
            freeLookTarget.x -= ymouse * GeneralVerticalSensibility * sensibility * (InvertVertical ? -1 : 1);
            freeLookTarget.y += xmouse * GeneralSensibility * sensibility * (InvertHorizontal ? -1 : 1);

            freeLookTarget.x = Mathf.Clamp(freeLookTarget.x, -vehicleCameraOptions.MaxUpAngle, vehicleCameraOptions.MaxDownAngle);
            freeLookTarget.y = Mathf.Clamp(freeLookTarget.y, -vehicleCameraOptions.MaxHorizontalAngle, vehicleCameraOptions.MaxHorizontalAngle);

            bool isLooking = xmouse != 0 || ymouse != 0;
            freeLookIdleTime = isLooking ? 0 : freeLookIdleTime + Time.deltaTime;

            if (freeLookIdleTime >= vehicleCameraOptions.ReturnDelay)
            {
                freeLookTarget = Vector2.Lerp(freeLookTarget, Vector2.zero, vehicleCameraOptions.ReturnSpeed * Time.deltaTime);
            }

            freeLookRotation = Vector2.SmoothDamp(freeLookRotation, freeLookTarget, ref freeLookVelocity, vehicleCameraOptions.LookSmoothTime);
        }
        private void SetCameraPositionToDrivingPosition()
        {
            if (characterTarget == null || characterTarget.IsDriving == false)
            {
                isDrivingCameraReady = false;
                return;
            }

            if (isDrivingCameraReady == false)
            {
                freeLookTarget = Vector2.zero;
                freeLookRotation = Vector2.zero;
                freeLookVelocity = Vector2.zero;
                headMovement = Vector3.zero;
                headMovementVelocity = Vector3.zero;
            }

            Vector3 headPosition = characterTarget.transform.InverseTransformPoint(characterHead.position);

            // The head is still moving to the driving pose during the animator transition.
            if (isDrivingCameraReady == false || characterTarget.anim.IsInTransition(0))
            {
                drivingHeadPosition = headPosition;
                isDrivingCameraReady = true;
            }

            headMovement = Vector3.SmoothDamp(headMovement, headPosition - drivingHeadPosition, ref headMovementVelocity, HeadFollowSmoothTime);

            Transform vehicle = characterTarget.DriveVehicles.CurrentVehicle.transform;
            Transform cameraPivot = mCamera.transform.parent;

            var vehicleCameraOptions = GetVehicleCameraOptions();
            Transform vehicleCameraPosition = vehicleCameraOptions != null ? vehicleCameraOptions.CameraPosition : null;
            Quaternion forwardRotation = vehicleCameraPosition != null ? vehicleCameraPosition.rotation : vehicle.rotation;

            cameraPivot.rotation = Quaternion.AngleAxis(freeLookRotation.y, vehicle.up) * forwardRotation * Quaternion.Euler(freeLookRotation.x, 0, 0);
            SetCameraRotation(0, cameraPivot.eulerAngles.y, false);

            if (vehicleCameraPosition != null)
            {
                Vector3 cameraMovement = vehicleCameraOptions.EnableHeadFollow ? headMovement : Vector3.zero;
                SetCameraPosition(vehicleCameraPosition.position + characterTarget.transform.TransformVector(cameraMovement), false);
                return;
            }

            SetCameraPosition(characterTarget.transform.TransformPoint(EnableHeadFollowOnDriving ? drivingHeadPosition + headMovement : drivingHeadPosition)
                + cameraPivot.right * GetCurrentCameraState.RightCameraOffset
                + cameraPivot.up * GetCurrentCameraState.UpCameraOffset
                + cameraPivot.forward * GetCurrentCameraState.ForwardCameraOffset, false);
        }
    }

}