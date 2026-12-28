using System.Collections.Generic;
using UnityEngine;

namespace JUTPS.WeaponSystem
{
    [AddComponentMenu("JU TPS/Weapon System/Weapon Reload Animation")]
    [RequireComponent(typeof(Weapon))]
    public class JUWeaponReloadAnimation : MonoBehaviour
    {
        [Header("Magazine")]
        public Transform Magazine;
        public Transform MagazineHandPosition;

        // X is the reload animation normalized time and Y the hand weight.
        public AnimationCurve MagazineHandWeight = new AnimationCurve(
            new Keyframe(0.05f, 0), new Keyframe(0.18f, 1), new Keyframe(0.26f, 1), new Keyframe(0.34f, 0),
            new Keyframe(0.48f, 0), new Keyframe(0.58f, 1), new Keyframe(0.68f, 1), new Keyframe(0.8f, 0));

        [Min(0)]
        public float MagazineHandSmoothTime = 0.1f;

        [Range(0, 1)]
        public float DropMagazineTime = 0.35f;
        [Range(0, 1)]
        public float TakeNewMagazineTime = 0.45f;
        public float DroppedMagazineLifetime = 10;

        [Header("Magazine Remove")]
        public bool EnableMagazineRemoveMovement;
        public Vector3 MagazineRemoveOffset = new Vector3(0, -0.08f, 0);
        [Min(0.01f)]
        public float MagazineRemoveSpeed = 0.4f;

        [Header("Magazine Insert")]
        public bool EnableMagazineInsertMovement;
        public Vector3 MagazineInsertOffset = new Vector3(0, -0.08f, 0);
        [Min(0.01f)]
        public float MagazineInsertSpeed = 0.4f;

        [Header("Pull Slide")]
        public Transform Slide;
        public Weapon.Axis SlideMovementAxis;
        public float PullSlideDistance = 0.05f;
        public Transform SlideHandPosition;

        // X is the time inside the pull slide window. On SlideMovement, 1 is fully pulled.
        public AnimationCurve SlideMovement = new AnimationCurve(
            new Keyframe(0, 0), new Keyframe(0.3f, 0), new Keyframe(0.55f, 1), new Keyframe(0.75f, 0), new Keyframe(1, 0));
        public AnimationCurve SlideHandWeight = new AnimationCurve(
            new Keyframe(0, 0), new Keyframe(0.3f, 1), new Keyframe(0.75f, 1), new Keyframe(1, 0));

        // Reload and bolt action use the normalized time of the animation, shotgun uses the time after the shot.
        [Header("Pull Slide Window")]
        public bool EnablePullSlideOnReload;
        [Range(0, 1)]
        public float ReloadPullSlideStart = 0.8f;
        [Range(0, 1)]
        public float ReloadPullSlideEnd = 0.98f;
        [Range(0, 1)]
        public float BoltActionPullSlideStart = 0.1f;
        [Range(0, 1)]
        public float BoltActionPullSlideEnd = 0.8f;
        public float ShotgunPullSlideDelay = 0.15f;
        public float ShotgunPullSlideDuration = 0.55f;

        private Transform HandMagazine;
        private Vector3 SlideStartLocalPosition;
        private float LastShotTime = Mathf.NegativeInfinity;

        public bool HasMagazine => Magazine && MagazineHandPosition;
        public float MagazineRemoveDuration => MagazineRemoveOffset.magnitude / MagazineRemoveSpeed;
        public float MagazineInsertDuration => MagazineInsertOffset.magnitude / MagazineInsertSpeed;
        public float TimeSinceLastShot => Time.time - LastShotTime;

        private void Awake()
        {
            if (Slide)
            {
                SlideStartLocalPosition = Slide.localPosition;
            }
        }

        private void OnEnable()
        {
            GetComponent<Weapon>().OnShot.AddListener(OnShot);
        }

        private void OnDisable()
        {
            GetComponent<Weapon>().OnShot.RemoveListener(OnShot);

            InsertMagazine();
            ResetSlide();
        }

        private void OnDestroy()
        {
            if (HandMagazine)
            {
                Destroy(HandMagazine.gameObject);
            }
        }

        #region MAGAZINE
        public float GetRemoveMagazineTime()
        {
            return GetHighestKeyTime(startTime: 0, endTime: DropMagazineTime, useLastPlateauKey: false);
        }

        public float GetInsertMagazineTime()
        {
            return GetHighestKeyTime(startTime: TakeNewMagazineTime, endTime: 1, useLastPlateauKey: true);
        }

        private float GetHighestKeyTime(float startTime, float endTime, bool useLastPlateauKey)
        {
            float highestKeyTime = startTime;
            float highestKeyWeight = 0;

            foreach (Keyframe key in MagazineHandWeight.keys)
            {
                if (key.time < startTime || key.time > endTime) continue;

                bool isHighestKey = useLastPlateauKey ? key.value >= highestKeyWeight : key.value > highestKeyWeight;
                if (!isHighestKey) continue;

                highestKeyTime = key.time;
                highestKeyWeight = key.value;
            }

            return highestKeyTime;
        }

        public void RemoveMagazine(Transform hand)
        {
            if (!HandMagazine)
            {
                HandMagazine = Instantiate(Magazine, Magazine.parent);
            }

            HandMagazine.SetParent(hand, true);
            HandMagazine.SetPositionAndRotation(Magazine.position, Magazine.rotation);

            HandMagazine.gameObject.SetActive(true);
            Magazine.gameObject.SetActive(false);
        }

        public void DropMagazine(IEnumerable<Collider> ignoredColliders)
        {
            Transform droppedMagazine = Instantiate(HandMagazine, HandMagazine.parent);
            droppedMagazine.SetParent(null, true);

            Collider droppedMagazineCollider = droppedMagazine.gameObject.AddComponent<BoxCollider>();
            droppedMagazine.gameObject.AddComponent<Rigidbody>();

            foreach (Collider ignoredCollider in ignoredColliders)
            {
                Physics.IgnoreCollision(droppedMagazineCollider, ignoredCollider);
            }

            HandMagazine.gameObject.SetActive(false);
            Destroy(droppedMagazine.gameObject, DroppedMagazineLifetime);
        }

        public void TakeNewMagazine()
        {
            HandMagazine.gameObject.SetActive(true);
        }

        public Vector3 GetMagazineRemoveOffset(float removeProgress)
        {
            return transform.TransformDirection(MagazineRemoveOffset) * removeProgress;
        }

        public Vector3 GetMagazineInsertOffset(float insertProgress)
        {
            return transform.TransformDirection(MagazineInsertOffset) * (1 - insertProgress);
        }

        public void InsertMagazine()
        {
            if (HandMagazine)
            {
                HandMagazine.gameObject.SetActive(false);
            }

            if (Magazine)
            {
                Magazine.gameObject.SetActive(true);
            }
        }
        #endregion

        #region PULL SLIDE
        private void OnShot()
        {
            LastShotTime = Time.time;
        }

        public void MoveSlide(float pullAmount)
        {
            Slide.localPosition = SlideStartLocalPosition - GetSlideDirection() * PullSlideDistance * pullAmount;
        }

        public void ResetSlide()
        {
            if (!Slide) return;

            Slide.localPosition = SlideStartLocalPosition;
        }

        private Vector3 GetSlideDirection()
        {
            switch (SlideMovementAxis)
            {
                case Weapon.Axis.X:
                    return Vector3.right;
                case Weapon.Axis.Y:
                    return Vector3.up;
                default:
                    return Vector3.forward;
            }
        }
        #endregion

#if UNITY_EDITOR
        #region GIZMOS
        private void OnDrawGizmosSelected()
        {
            DrawHandGizmo(MagazineHandPosition);
            DrawHandGizmo(SlideHandPosition);
            DrawMagazineMovementGizmo(EnableMagazineRemoveMovement, MagazineRemoveOffset);
            DrawMagazineMovementGizmo(EnableMagazineInsertMovement, MagazineInsertOffset);
            DrawPullSlideGizmo();
        }

        private void DrawMagazineMovementGizmo(bool isMovementEnabled, Vector3 offset)
        {
            if (!isMovementEnabled || !MagazineHandPosition) return;

            Vector3 offsetHandPosition = MagazineHandPosition.position + transform.TransformDirection(offset);

            JUGizmoDrawer.DrawGizmoMesh(JUGizmoDrawer.GetJUGizmoDefaultMesh(JUGizmoDrawer.DrawMesh.Hand), JUGizmoDrawer.DrawType.Wireframe, offsetHandPosition, MagazineHandPosition.eulerAngles, Color.white);
            Gizmos.DrawLine(offsetHandPosition, MagazineHandPosition.position);
        }

        private void DrawHandGizmo(Transform handPosition)
        {
            if (!handPosition) return;

            JUGizmoDrawer.DrawGizmoMesh(JUGizmoDrawer.GetJUGizmoDefaultMesh(JUGizmoDrawer.DrawMesh.Hand), JUGizmoDrawer.DrawType.Solid, handPosition.position, handPosition.eulerAngles);
        }

        private void DrawPullSlideGizmo()
        {
            if (!Slide) return;

            Vector3 pulledSlidePosition = Slide.parent.TransformPoint(Slide.localPosition - GetSlideDirection() * PullSlideDistance);

            Gizmos.color = Color.white;
            Gizmos.DrawLine(Slide.position, pulledSlidePosition);
            Gizmos.DrawWireSphere(pulledSlidePosition, 0.005f);
        }
        #endregion
#endif
    }
}
