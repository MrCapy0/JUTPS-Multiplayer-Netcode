using JUTPS.WeaponSystem;
using UnityEngine;

namespace JUTPS.ActionScripts
{
    [AddComponentMenu("JU TPS/Third Person System/Additionals/Character Reload IK")]
    [RequireComponent(typeof(JUCharacterController))]
    // Needs to run after the controller and the weapon.
    [DefaultExecutionOrder(100)]
    public class JUCharacterReloadIK : MonoBehaviour
    {
        [Header("Animator States")]
        public string ReloadRightHandWeaponState = "Reload Right Hand Weapon";
        public string ReloadLeftHandWeaponState = "Reload Left Hand Weapon";
        public string PullBoltState = "Pull Bolt";

        private JUCharacterController Character;
        private Weapon CurrentWeapon;
        private JUWeaponReloadAnimation WeaponAnimation;

        private string ReloadState;
        private Transform ReloadHand;
        private AvatarIKGoal ReloadHandGoal;

        private ReloadStep CurrentReloadStep;
        private float RemoveMagazineTime;
        private float RemoveMovementStartTime;
        private float RemoveMovementDuration;
        private float InsertMovementStartTime;
        private float InsertMagazineTime;
        private bool IsPullingSlide;

        private float MagazineHandWeight;
        private float MagazineHandWeightVelocity;
        private Vector3 MagazineHandOffset;
        private float SlideHandWeight;
        private float ControllerHandIKRelease;

        private float HandWeight => Mathf.Clamp01(MagazineHandWeight + SlideHandWeight);

        private enum ReloadStep { None, ReachingMagazine, HoldingMagazine, MagazineDropped, HoldingNewMagazine, Finished }

        private void Awake()
        {
            Character = GetComponent<JUCharacterController>();
        }

        private void Update()
        {
            RefreshCurrentWeapon();

            if (!WeaponAnimation) return;

            PlayWeaponAnimation();
        }

        private void OnDisable()
        {
            StopWeaponAnimation();
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (Character.IsDead || Character.IsDriving || !Character.InverseKinematics) return;

            if (HandWeight < 0.001f && ControllerHandIKRelease <= 0) return;

            MoveReloadHandToTarget();
        }

        #region WEAPON
        private void RefreshCurrentWeapon()
        {
            Weapon weaponWithFreeHand = GetWeaponWithFreeHand();
            if (weaponWithFreeHand == CurrentWeapon) return;

            StopWeaponAnimation();

            CurrentWeapon = weaponWithFreeHand;
            WeaponAnimation = CurrentWeapon ? CurrentWeapon.GetComponent<JUWeaponReloadAnimation>() : null;

            if (!WeaponAnimation) return;

            bool isRightHandWeapon = CurrentWeapon == Character.RightHandWeapon;

            ReloadState = isRightHandWeapon ? ReloadRightHandWeaponState : ReloadLeftHandWeaponState;
            ReloadHandGoal = isRightHandWeapon ? AvatarIKGoal.LeftHand : AvatarIKGoal.RightHand;
            ReloadHand = Character.anim.GetBoneTransform(isRightHandWeapon ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        }

        private Weapon GetWeaponWithFreeHand()
        {
            if (!Character.HoldableItemInUseLeftHand) return Character.RightHandWeapon;
            if (!Character.HoldableItemInUseRightHand) return Character.LeftHandWeapon;

            return null;
        }

        private void PlayWeaponAnimation()
        {
            bool isReloading = TryGetState(ReloadState, out AnimatorStateInfo reloadState);

            RefreshControllerHandIKRelease(isReloading);
            MagazineReload(isReloading, reloadState);
            PullSlide(isReloading, reloadState.normalizedTime);
        }

        private void StopWeaponAnimation()
        {
            MagazineHandWeight = 0;
            MagazineHandWeightVelocity = 0;
            ControllerHandIKRelease = 0;

            StopMagazineReload();
            StopPullSlide();
        }
        #endregion

        #region MAGAZINE
        private void MagazineReload(bool isReloading, AnimatorStateInfo reloadState)
        {
            if (!WeaponAnimation.HasMagazine) return;

            float reloadTime = reloadState.normalizedTime;
            float curveWeight = isReloading ? WeaponAnimation.MagazineHandWeight.Evaluate(reloadTime) : 0;

            MagazineHandWeight = Mathf.SmoothDamp(MagazineHandWeight, curveWeight, ref MagazineHandWeightVelocity, WeaponAnimation.MagazineHandSmoothTime);

            if (!isReloading)
            {
                StopMagazineReload();
                return;
            }

            if (CurrentReloadStep == ReloadStep.None)
            {
                StartMagazineReload(reloadState.length);
            }

            MagazineHandOffset = GetMagazineHandOffset(reloadTime);
            MagazineReloadSteps(reloadTime, curveWeight);
        }

        private void StartMagazineReload(float reloadLength)
        {
            RemoveMagazineTime = WeaponAnimation.GetRemoveMagazineTime();
            InsertMagazineTime = WeaponAnimation.GetInsertMagazineTime();

            RemoveMovementDuration = WeaponAnimation.MagazineRemoveDuration / reloadLength;
            InsertMovementStartTime = InsertMagazineTime - WeaponAnimation.MagazineInsertDuration / reloadLength;

            CurrentReloadStep = ReloadStep.ReachingMagazine;
        }

        private Vector3 GetMagazineHandOffset(float reloadTime)
        {
            if (reloadTime < WeaponAnimation.TakeNewMagazineTime)
            {
                if (!WeaponAnimation.EnableMagazineRemoveMovement || CurrentReloadStep == ReloadStep.ReachingMagazine) return Vector3.zero;

                float removeMovementEndTime = RemoveMovementStartTime + RemoveMovementDuration;
                return WeaponAnimation.GetMagazineRemoveOffset(GetMovementProgress(RemoveMovementStartTime, removeMovementEndTime, reloadTime));
            }

            if (!WeaponAnimation.EnableMagazineInsertMovement) return Vector3.zero;

            return WeaponAnimation.GetMagazineInsertOffset(GetMovementProgress(InsertMovementStartTime, InsertMagazineTime, reloadTime));
        }

        private float GetMovementProgress(float startTime, float endTime, float reloadTime)
        {
            return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(startTime, endTime, reloadTime));
        }

        private void MagazineReloadSteps(float reloadTime, float curveWeight)
        {
            if (CurrentReloadStep == ReloadStep.ReachingMagazine && reloadTime >= RemoveMagazineTime && IsHandOnMagazine(curveWeight))
            {
                WeaponAnimation.RemoveMagazine(ReloadHand);
                RemoveMovementStartTime = reloadTime;
                CurrentReloadStep = ReloadStep.HoldingMagazine;
            }

            if (CurrentReloadStep == ReloadStep.HoldingMagazine && reloadTime >= WeaponAnimation.DropMagazineTime)
            {
                WeaponAnimation.DropMagazine(Character.HitBoxes);
                CurrentReloadStep = ReloadStep.MagazineDropped;
            }

            if (CurrentReloadStep == ReloadStep.MagazineDropped && reloadTime >= WeaponAnimation.TakeNewMagazineTime)
            {
                WeaponAnimation.TakeNewMagazine();
                CurrentReloadStep = ReloadStep.HoldingNewMagazine;
            }

            if (CurrentReloadStep == ReloadStep.HoldingNewMagazine && reloadTime >= InsertMagazineTime)
            {
                WeaponAnimation.InsertMagazine();
                CurrentReloadStep = ReloadStep.Finished;
            }
        }

        // Waits for the smoothed hand before grabbing the magazine.
        private bool IsHandOnMagazine(float curveWeight)
        {
            return MagazineHandWeight >= curveWeight - 0.02f;
        }

        private void StopMagazineReload()
        {
            if (CurrentReloadStep == ReloadStep.None) return;

            if (WeaponAnimation)
            {
                WeaponAnimation.InsertMagazine();
            }

            CurrentReloadStep = ReloadStep.None;
        }
        #endregion

        #region PULL SLIDE
        private void PullSlide(bool isReloading, float reloadTime)
        {
            if (!WeaponAnimation.Slide) return;

            float pullSlideTime = GetPullSlideTime(isReloading, reloadTime);

            if (pullSlideTime <= 0 || pullSlideTime >= 1)
            {
                StopPullSlide();
                return;
            }

            WeaponAnimation.MoveSlide(WeaponAnimation.SlideMovement.Evaluate(pullSlideTime));

            if (WeaponAnimation.SlideHandPosition)
            {
                SlideHandWeight = WeaponAnimation.SlideHandWeight.Evaluate(pullSlideTime);
            }

            IsPullingSlide = true;
        }

        private float GetPullSlideTime(bool isReloading, float reloadTime)
        {
            if (isReloading)
            {
                if (!WeaponAnimation.EnablePullSlideOnReload) return 0;

                return Mathf.InverseLerp(WeaponAnimation.ReloadPullSlideStart, WeaponAnimation.ReloadPullSlideEnd, reloadTime);
            }

            if (TryGetState(PullBoltState, out AnimatorStateInfo pullBoltState))
            {
                return Mathf.InverseLerp(WeaponAnimation.BoltActionPullSlideStart, WeaponAnimation.BoltActionPullSlideEnd, pullBoltState.normalizedTime);
            }

            if (CurrentWeapon.FireMode == Weapon.WeaponFireMode.Shotgun)
            {
                float shotgunPullSlideEnd = WeaponAnimation.ShotgunPullSlideDelay + WeaponAnimation.ShotgunPullSlideDuration;
                return Mathf.InverseLerp(WeaponAnimation.ShotgunPullSlideDelay, shotgunPullSlideEnd, WeaponAnimation.TimeSinceLastShot);
            }

            return 0;
        }

        private void StopPullSlide()
        {
            SlideHandWeight = 0;

            if (!IsPullingSlide) return;

            if (WeaponAnimation)
            {
                WeaponAnimation.ResetSlide();
            }

            IsPullingSlide = false;
        }
        #endregion

        #region ANIMATOR
        private bool TryGetState(string stateName, out AnimatorStateInfo stateInfo)
        {
            int bothArmsLayer = Character.AnimatorParameters._BothArmsLayerIndex;
            stateInfo = Character.anim.GetCurrentAnimatorStateInfo(bothArmsLayer);

            if (!stateInfo.IsName(stateName) && Character.anim.IsInTransition(bothArmsLayer))
            {
                stateInfo = Character.anim.GetNextAnimatorStateInfo(bothArmsLayer);
            }

            return stateInfo.IsName(stateName);
        }

        // The hand stays free until the reload state ends.
        private void RefreshControllerHandIKRelease(bool isReloading)
        {
            int bothArmsLayer = Character.AnimatorParameters._BothArmsLayerIndex;

            if (!isReloading)
            {
                ControllerHandIKRelease = 0;
                return;
            }

            if (!Character.anim.IsInTransition(bothArmsLayer))
            {
                ControllerHandIKRelease = 1;
                return;
            }

            float transitionTime = Character.anim.GetAnimatorTransitionInfo(bothArmsLayer).normalizedTime;
            bool isEnteringReload = Character.anim.GetNextAnimatorStateInfo(bothArmsLayer).IsName(ReloadState);

            ControllerHandIKRelease = isEnteringReload ? transitionTime : 1 - transitionTime;
        }
        #endregion

        #region IK
        // For systems that move the hands after the animator. Keeps the hand on the magazine or on the slide.
        public void MoveHandToWeapon(bool isRightHand, ref Vector3 position, ref Quaternion rotation)
        {
            bool isReloadHand = isRightHand == (ReloadHandGoal == AvatarIKGoal.RightHand);
            if (!WeaponAnimation || !isReloadHand || HandWeight < 0.001f) return;

            GetHandTarget(out Vector3 targetPosition, out Quaternion targetRotation);
            position = Vector3.Lerp(position, targetPosition, HandWeight);
            rotation = Quaternion.Slerp(rotation, targetRotation, HandWeight);
        }

        private void MoveReloadHandToTarget()
        {
            bool isLeftHand = ReloadHandGoal == AvatarIKGoal.LeftHand;
            float controllerWeight = (isLeftHand ? Character.LeftHandWeightIK : Character.RightHandWeightIK) * (1 - ControllerHandIKRelease);
            Transform controllerHandIK = isLeftHand ? Character.IKPositionLeftHand : Character.IKPositionRightHand;

            float weight = Mathf.Lerp(controllerWeight, 1, HandWeight);

            Character.anim.SetIKPositionWeight(ReloadHandGoal, weight);
            Character.anim.SetIKRotationWeight(ReloadHandGoal, weight);

            if (HandWeight < 0.001f) return;

            float targetBlend = HandWeight / weight;
            GetHandTarget(out Vector3 targetPosition, out Quaternion targetRotation);

            Character.anim.SetIKPosition(ReloadHandGoal, Vector3.Lerp(controllerHandIK.position, targetPosition, targetBlend));
            Character.anim.SetIKRotation(ReloadHandGoal, Quaternion.Slerp(controllerHandIK.rotation, targetRotation, targetBlend));
        }

        private void GetHandTarget(out Vector3 targetPosition, out Quaternion targetRotation)
        {
            Transform magazineTarget = WeaponAnimation.MagazineHandPosition;
            Transform slideTarget = WeaponAnimation.SlideHandPosition;

            if (SlideHandWeight <= 0)
            {
                targetPosition = magazineTarget.position + MagazineHandOffset;
                targetRotation = magazineTarget.rotation;
                return;
            }

            if (MagazineHandWeight <= 0)
            {
                targetPosition = slideTarget.position;
                targetRotation = slideTarget.rotation;
                return;
            }

            float slideBlend = SlideHandWeight / (MagazineHandWeight + SlideHandWeight);

            targetPosition = Vector3.Lerp(magazineTarget.position + MagazineHandOffset, slideTarget.position, slideBlend);
            targetRotation = Quaternion.Slerp(magazineTarget.rotation, slideTarget.rotation, slideBlend);
        }
        #endregion
    }
}
