using System.Linq;
using JUTPS.ItemSystem;
using JUTPS.PoolSystem;
using JUTPS.UI;
using JUTPS.Utilities;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;

namespace JUTPS.WeaponSystem
{

    [AddComponentMenu("JU TPS/Weapon System/Weapon")]
    [RequireComponent(typeof(AudioSource))]
    public class Weapon : JUHoldableItem
    {
        private Collider[] ListToIgnoreBulletCollision = new Collider[0];
        private bool enableBulletDirectionCorrection = true;

        [Header("Weapon Setting")]
        public LayerMask RaycastingLayers;
        //Bullets
        [Range(1, 200)]
        public int BulletsPerMagazine = 10;
        public int TotalBullets = 150;
        public int BulletsAmounts = 10;
        public int NumberOfShotgunBulletsPerShot = 12;
        public bool InfiniteAmmo = false;
        public WeaponReloadMode ReloadMode;
        // Name of the inventory item that stores the bullets. When the character doesn't have it, the weapon uses its own Total Bullets.
        public string AmmoItemName;
        //Fire Rate
        public float Fire_Rate = 0.3f;
        public float CurrentFireRateToShoot { get; set; }

        //Precision
        [Range(0.1f, 50f)]
        public float Precision = 0.5f;
        [Range(0.01f, 1f)]
        public float LossOfAccuracyPerShot = 1;
        public float ShotErrorProbability { get; set; }

        //Shooting 
        public GameObject BulletPrefab;
        public GameObject MuzzleFlashParticlePrefab;
        public Transform Shoot_Position;

        //Aim Mode
        public WeaponFireMode FireMode;
        public WeaponAimMode AimMode;
        public Vector3 CameraAimingPosition = new Vector3(0, 0.1f, -0.2f);
        public Sprite ScopeTexture;
        public float CameraFOV = 30f;


        [Header("Procedural Animation")]
        public bool GenerateProceduralAnimation = true;

        // Seconds between the shot and the recoil. The slider moves back and ejects the shell in the first half.
        [Range(0f, 0.15f)]
        public float RecoilDelay = 0.06f;
        [Range(0f, 0.3f)]
        public float RecoilForce = 0.1f;
        [Range(-100, 100)]
        public float RecoilForceRotation = 20;
        [Range(10, 120)]
        public float RecoilKickSpeed = 60;
        [Range(0, 0.9f)]
        public float RecoilBounce = 0.4f;
        [Range(0, 1)]
        public float RecoilSideAmount = 0.3f;
        [Range(0, 1)]
        public float AimRecoilMultiplier = 0.25f;
        public Axis SliderMovementAxis;
        public Transform GunSlider;
        [Range(-0.1f, 0.1f)]
        public float SliderMovementOffset;
        [Range(0, 2)]
        public float SliderMovementSpeed = 0.5f;
        [HideInInspector] public Vector3 SliderStartLocalPosition;
        public float WeaponPositionSpeed = 20;
        public float WeaponRotationSpeed = 20;
        public float CameraRecoilMultiplier = 1;

        private readonly JUProceduralSpring RecoilPosition = new JUProceduralSpring();
        private readonly JUProceduralSpring RecoilRotation = new JUProceduralSpring();
        private int RecoilWieldPositionID;

        private float TimeSinceShot;
        private bool IsSliderMovingBack;
        private bool IsRecoilPending;

        [Header("Bullet Casing Emitter")]
        public GameObject BulletCasingPrefab;
        public ParticleSystem BulletCasingParticle;
        public bool IsParticle;

        [Header("Weapon Sounds")]
        public AudioClip ShootAudio;
        public AudioClip ReloadAudio;
        public AudioClip EmptyMagazineAudio;
        public AudioClip WeaponEquipAudio;
        private AudioSource mAudioSource;
        private bool PlayedEmptySound;
        private int SyncedBullets;

        [Header("Events")]
        public UnityEvent OnShot;
        public UnityEvent OnReload;

        public UnityAction<Bullet> OnSpawnBullet;

        public JUCharacterController TPSControllerUser { get; private set; }
        public JUItem AmmoItem { get; private set; }
        public Vector3 ShootDirection { get; private set; }
        public Vector3 CameraPosition { get; private set; }
        public RaycastHit CameraRaycastHit { get; private set; }

        public enum WeaponFireMode { Auto, SemiAuto, BoltAction, Shotgun }
        public enum WeaponAimMode { None, CameraApproach, Scope }
        public enum WeaponReloadMode { UseGameManager, KeepBullets, LoseBullets }
        public enum Axis { Z, X, Y }

        protected override void Start()
        {
            base.Start();

            CurrentFireRateToShoot = Fire_Rate - 0.05f;
            mAudioSource = GetComponent<AudioSource>();

            if (RaycastingLayers.value == 0)
            {
                RaycastingLayers = LayerMask.GetMask("Character", "Bones", "Default", "Walls", "Terrain", "Vehicle", "VehicleMeshCollider");
            }

            RefreshWeaponUser();

            if (GunSlider != null)
            {
                SliderStartLocalPosition = GunSlider.localPosition;
            }

            if (BulletCasingPrefab != null && IsParticle)
            {
                BulletCasingParticle = BulletCasingPrefab.GetComponent<ParticleSystem>();
            }
        }
        private void RefreshWeaponUser()
        {
            TPSControllerUser = TPSOwner;
            if (WeaponHolder != null) ListToIgnoreBulletCollision = WeaponHolder.HitBoxes.ToArray();

            if (Owner == null) return;

            if (Owner.TryGetComponent(out JUTPS.ActionScripts.AimOnMousePosition aimOnMousePos))
            {
                enableBulletDirectionCorrection = false;
            }
            if (Owner.TryGetComponent(out JUTPS.ActionScripts.AimOnRightJoystickDirection aimOnJoystickPos))
            {
                enableBulletDirectionCorrection = false;
            }
        }
        protected virtual void OnEnable()
        {
            if (mAudioSource != null && WeaponEquipAudio != null)
            {
                mAudioSource.clip = null;
                mAudioSource.PlayOneShot(WeaponEquipAudio);
            }
        }
        protected virtual void OnDisable()
        {
            ResetRecoil();
        }
        public override void Update()
        {
            WeaponControl();

            if (GenerateProceduralAnimation == false) return;
            ShotAnimation();
            ProceduralAnimation();
        }
        // >>> Control
        private void WeaponControl()
        {
            // >>> Fire Rate Control
            if (CanUseItem == false)
            {
                CurrentFireRateToShoot += Time.deltaTime;
                if (CurrentFireRateToShoot >= Fire_Rate)
                {
                    CanUseItem = true;
                    IsUsingItem = false;
                    CancelInvoke("StopUseItemDelayed");
                }
            }
            else
            {
                if (CurrentFireRateToShoot < Fire_Rate)
                {
                    CanUseItem = false;
                }
            }
            // >>> Blocks the shot when bullets == 0
            if (BulletsAmounts == 0 && CanUseItem == true)
            {
                CanUseItem = false;
            }

            // >>> Weapon Accuracy Control
            ShotErrorProbability = Mathf.Lerp(ShotErrorProbability, 0, Precision * Time.deltaTime);
        }
        private void StartShotAnimation()
        {
            // Fast shots can start before the last one ends.
            if (IsSliderMovingBack) FinishSliderBackMovement();
            if (IsRecoilPending) FinishRecoilDelay();

            TimeSinceShot = 0;
            IsSliderMovingBack = true;
            IsRecoilPending = true;
        }
        private void ShotAnimation()
        {
            if (IsRecoilPending == false) return;

            TimeSinceShot += Time.deltaTime;

            if (IsSliderMovingBack)
            {
                float sliderBackTime = RecoilDelay * 0.5f;

                if (TimeSinceShot >= sliderBackTime)
                {
                    FinishSliderBackMovement();
                }
                else if (GunSlider != null)
                {
                    float sliderBackSpeed = Mathf.Abs(SliderMovementOffset) / sliderBackTime;
                    GunSlider.localPosition = Vector3.MoveTowards(GunSlider.localPosition, GetSliderBackPosition(), sliderBackSpeed * Time.deltaTime);
                }
            }

            if (TimeSinceShot >= RecoilDelay) FinishRecoilDelay();
        }
        private void FinishSliderBackMovement()
        {
            IsSliderMovingBack = false;

            if (GunSlider != null) GunSlider.localPosition = GetSliderBackPosition();
            if (IsAutomaticEjection()) EmitBulletShell();
        }
        private void FinishRecoilDelay()
        {
            IsRecoilPending = false;
            WeaponRecoil();
        }
        private Vector3 GetSliderBackPosition()
        {
            switch (SliderMovementAxis)
            {
                case Axis.X: return SliderStartLocalPosition + Vector3.left * SliderMovementOffset;
                case Axis.Y: return SliderStartLocalPosition + Vector3.down * SliderMovementOffset;
                default: return SliderStartLocalPosition + Vector3.back * SliderMovementOffset;
            }
        }
        // Shotguns and bolt action weapons eject the shell in the pull bolt animation.
        private bool IsAutomaticEjection()
        {
            return FireMode == WeaponFireMode.Auto || FireMode == WeaponFireMode.SemiAuto;
        }
        private void ProceduralAnimation()
        {
            // >>> Weapon Slider/Bolt Animation
            if (GunSlider != null && IsSliderMovingBack == false && BulletsAmounts > 0 && FireMode != WeaponFireMode.BoltAction)
            {
                GunSlider.transform.localPosition = Vector3.MoveTowards(GunSlider.transform.localPosition, SliderStartLocalPosition, SliderMovementSpeed * Time.deltaTime);
            }

            // >>> Recoil Animation
            if (WeaponRotationCenter == null) return;
            if (ItemWieldPositionID >= WeaponRotationCenter.WeaponPositionTransform.Count) { ItemWieldPositionID -= 1; return; }

            if (RecoilWieldPositionID != ItemWieldPositionID)
            {
                SetWieldPositionOffset(RecoilWieldPositionID, Vector3.zero, Vector3.zero);
                RecoilWieldPositionID = ItemWieldPositionID;
            }

            RecoilPosition.Simulate(RecoilKickSpeed, WeaponPositionSpeed, RecoilBounce, Time.deltaTime);
            RecoilRotation.Simulate(RecoilKickSpeed, WeaponRotationSpeed, RecoilBounce, Time.deltaTime);

            SetWieldPositionOffset(ItemWieldPositionID, RecoilPosition.Value, RecoilRotation.Value);
        }
        // The offsets follow the aim direction instead of the hand axes, which are mirrored on the left hand.
        private void SetWieldPositionOffset(int wieldPositionID, Vector3 positionOffset, Vector3 rotationOffset)
        {
            Transform wieldPosition = WeaponRotationCenter.WeaponPositionTransform[wieldPositionID];
            Quaternion aimToWieldSpace = Quaternion.Inverse(wieldPosition.parent.rotation) * WeaponRotationCenter.transform.rotation;
            Quaternion localRotationOffset = aimToWieldSpace * Quaternion.Euler(rotationOffset) * Quaternion.Inverse(aimToWieldSpace);

            wieldPosition.localPosition = WeaponRotationCenter._storedLocalPositions[wieldPositionID] + aimToWieldSpace * positionOffset;
            wieldPosition.localRotation = localRotationOffset * WeaponRotationCenter._storedLocalRotations[wieldPositionID];
        }
        private void ResetRecoil()
        {
            bool isWieldPositionDisplaced = RecoilPosition.Value != Vector3.zero || RecoilRotation.Value != Vector3.zero;

            IsSliderMovingBack = false;
            IsRecoilPending = false;
            RecoilPosition.Reset();
            RecoilRotation.Reset();

            if (isWieldPositionDisplaced == false || WeaponRotationCenter == null) return;

            SetWieldPositionOffset(RecoilWieldPositionID, Vector3.zero, Vector3.zero);
        }

        // >>> Actions
        public override void UseItem()
        {
            // >>> FireModes
            if (CanUseItem && BulletsAmounts > 0)
            {
                Shot();
            }
            else
            {
                if (BulletsAmounts <= 0)
                {
                    RecoilRotation.AddKick(new Vector3(2, 0, 0));
                    if (mAudioSource != null && EmptyMagazineAudio != null)
                    {
                        mAudioSource.PlayOneShot(EmptyMagazineAudio);
                    }
                }
            }

            if (BulletsAmounts <= 0)
            {
                if (mAudioSource != null && EmptyMagazineAudio != null && PlayedEmptySound == false && IsInvoking("enableEmptyGunSound") == false)
                {
                    mAudioSource.PlayOneShot(EmptyMagazineAudio);
                    PlayedEmptySound = true;
                    Invoke("enableEmptyGunSound", 0.2f);
                }
            }

            base.UseItem();
        }
        private void enableEmptyGunSound()
        {
            PlayedEmptySound = false;
        }
        private void BulletSpawn(Vector3 position, Quaternion rotation, Vector3 finalPoint, Vector3 finalPointNormal)
        {
            GameObject bulletObject;
            bool isReused = false;

            if (BulletPrefab.TryGetComponent(out Bullet prefabBullet) && prefabBullet.UsePool)
            {
                isReused = JUPool.Get(BulletPrefab, position, rotation, out bulletObject) == JUPool.ResultModes.Reused;
            }
            else
            {
                bulletObject = Instantiate(BulletPrefab, position, rotation);
            }

            if (bulletObject.TryGetComponent(out Bullet bullet))
            {
                if (isReused)
                {
                    bullet.ResetBullet();
                }

                bullet.FinalPoint = finalPoint;
                bullet.FinalPointNormal = finalPointNormal;

                bullet.SetOwner(Owner != null ? Owner : gameObject);
                bullet.Ignore(ListToIgnoreBulletCollision);

                OnSpawnBullet?.Invoke(bullet);

                if (isReused)
                {
                    bullet.Launch();
                }
            }

            JUPool.Release(bulletObject, 10f);
        }
        private void SpawnMuzzleFlash()
        {
            if (MuzzleFlashParticlePrefab == null) return;

            JUPool.ResultModes result = JUPool.Get(MuzzleFlashParticlePrefab, out GameObject muzzleFlash);

            muzzleFlash.transform.SetParent(transform, false);
            muzzleFlash.transform.localScale = MuzzleFlashParticlePrefab.transform.localScale;
            muzzleFlash.transform.SetPositionAndRotation(Shoot_Position.position, Shoot_Position.rotation);

            if (result == JUPool.ResultModes.Reused)
            {
                // The light of the flash turns itself off after the shot.
                foreach (AutoDisable autoDisable in muzzleFlash.GetComponentsInChildren<AutoDisable>(true))
                {
                    autoDisable.Restart();
                }
            }

            JUPool.Release(muzzleFlash, 2);
        }
        /// <summary>
        /// Call it before shooting. Creates an orientation for the shot. 
        /// Leave the cameraPosition null if you want to take a shot that doesn't go towards the center of the camera. call it before the shooting
        /// </summary>
        /// <param name="cameraPosition"></param>
        /// <param name="shootDirection"></param>
        public void SetWeaponOrientation(Vector3 cameraPosition = default(Vector3), Vector3 shootDirection = default(Vector3))
        {
            CameraPosition = cameraPosition;
            ShootDirection = shootDirection;
        }
        // The arms can be between the camera and the target in first person.
        private bool CameraRaycast(out RaycastHit cameraHit)
        {
            cameraHit = default(RaycastHit);
            bool hasHit = false;

            foreach (RaycastHit hit in Physics.RaycastAll(CameraPosition, ShootDirection, 500, RaycastingLayers))
            {
                if (Owner != null && hit.collider.transform.IsChildOf(Owner.transform)) continue;
                if (hasHit && hit.distance >= cameraHit.distance) continue;

                cameraHit = hit;
                hasHit = true;
            }

            return hasHit;
        }
        public void Shot()
        {
            if (CanUseItem == false)
            {
                return;
            }
            if (TPSOwner == null)
            {
                RefreshItemDependencies();
                RefreshWeaponUser();
            }
            RaycastHit CrosshairHit;

            if (FireMode != Weapon.WeaponFireMode.Shotgun)
            {
                if (enableBulletDirectionCorrection && CameraPosition != Vector3.zero)
                {
                    if (CameraRaycast(out RaycastHit CameraHit))
                    {
                        CameraRaycastHit = CameraHit;
                        ShootDirection = (CameraRaycastHit.point - Shoot_Position.position).normalized;
                        if (Vector3.Dot(ShootDirection, Shoot_Position.forward) < 0.7f)
                        {
                            ShootDirection = Shoot_Position.forward;
                        }
                    }
                }

                if (Vector3.Dot(ShootDirection, Shoot_Position.forward) < 0.7f)
                {
                    ShootDirection = Shoot_Position.forward;
                }

                // Generate Random Direction
                var BulletRotationPrecision = ShootDirection;
                BulletRotationPrecision.x += Random.Range(-ShotErrorProbability / 2, ShotErrorProbability / 2);
                BulletRotationPrecision.y += Random.Range(-ShotErrorProbability / 2, ShotErrorProbability / 2);
                BulletRotationPrecision.z += Random.Range(-ShotErrorProbability / 2, ShotErrorProbability / 2);

                // If raycast collide, apply random direction
                if (Physics.Raycast(Shoot_Position.transform.position, BulletRotationPrecision, out CrosshairHit, 500, RaycastingLayers))
                {
                    Shoot_Position.LookAt(CrosshairHit.point);
                    ShotErrorProbability += LossOfAccuracyPerShot;
                    BulletSpawn(Shoot_Position.position, Shoot_Position.rotation, CrosshairHit.point, CrosshairHit.normal);

                    //Audio
                    if (ShootAudio != null)
                    {
                        mAudioSource.pitch = Random.Range(0.7f, 1.3f);
                        mAudioSource.PlayOneShot(ShootAudio);
                    }
                }
                else
                {
                    Shoot_Position.rotation = Quaternion.LookRotation(BulletRotationPrecision);
                    BulletSpawn(Shoot_Position.position, Quaternion.LookRotation(BulletRotationPrecision), Vector3.zero, -Shoot_Position.forward);
                    ShotErrorProbability += LossOfAccuracyPerShot;


                    //Audio
                    if (ShootAudio != null && mAudioSource != null)
                    {
                        mAudioSource.pitch = Random.Range(0.7f, 1.1f);
                        mAudioSource.PlayOneShot(ShootAudio);
                    }
                }
            }
            else
            {
                if (enableBulletDirectionCorrection && CameraPosition != Vector3.zero)
                {
                    if (CameraRaycast(out RaycastHit CameraHit))
                    {
                        CameraRaycastHit = CameraHit;
                        ShootDirection = (CameraRaycastHit.point - Shoot_Position.position).normalized;
                        if (Vector3.Dot(ShootDirection, Shoot_Position.forward) < 0.7f)
                        {
                            ShootDirection = Shoot_Position.forward;
                        }
                    }
                }

                if (Vector3.Dot(ShootDirection, Shoot_Position.forward) < 0.7f)
                {
                    ShootDirection = Shoot_Position.forward;
                }

                // >>> Shotgun Shoots
                for (int i = 0; i < NumberOfShotgunBulletsPerShot; i++)
                {
                    //Generate Random Direction
                    var BulletRotationPrecision = ShootDirection;
                    BulletRotationPrecision.x += Random.Range(-LossOfAccuracyPerShot, LossOfAccuracyPerShot);
                    BulletRotationPrecision.y += Random.Range(-LossOfAccuracyPerShot, LossOfAccuracyPerShot);
                    BulletRotationPrecision.z += Random.Range(-LossOfAccuracyPerShot, LossOfAccuracyPerShot);
                    ShotErrorProbability = ShotErrorProbability + 5 * LossOfAccuracyPerShot;

                    //If raycast collide, apply random direction
                    if (Physics.Raycast(Shoot_Position.transform.position, BulletRotationPrecision, out CrosshairHit, 500, RaycastingLayers))
                    {
                        Shoot_Position.LookAt(CrosshairHit.point);
                        Debug.DrawLine(Shoot_Position.transform.position, CrosshairHit.point, Color.red);

                        //Spawn bullet
                        BulletSpawn(Shoot_Position.position, Shoot_Position.rotation, CrosshairHit.point, CrosshairHit.normal);
                    }
                    else
                    {
                        //Generate Random Direction
                        var BulletRotationPrecisionShootgun = Shoot_Position.transform.rotation;
                        BulletRotationPrecisionShootgun.x += Random.Range(-LossOfAccuracyPerShot, LossOfAccuracyPerShot);
                        BulletRotationPrecisionShootgun.y += Random.Range(-LossOfAccuracyPerShot, LossOfAccuracyPerShot);
                        BulletRotationPrecisionShootgun.z += Random.Range(-LossOfAccuracyPerShot, LossOfAccuracyPerShot);
                        BulletRotationPrecisionShootgun.w += Random.Range(-LossOfAccuracyPerShot, LossOfAccuracyPerShot);

                        //Spawn bullet
                        BulletSpawn(Shoot_Position.position, BulletRotationPrecisionShootgun, Vector3.zero, Vector3.zero);
                    }
                }

                //Audio
                if (ShootAudio != null)
                {
                    mAudioSource.pitch = Random.Range(0.7f, 1.1f);
                    mAudioSource.PlayOneShot(ShootAudio);
                }
            }

            //Update shooting state
            IsUsingItem = true;

            //Reset Shoot Direction
            Shoot_Position.localEulerAngles = Vector3.zero;

            //Spawn Muzzle Flash
            SpawnMuzzleFlash();


            //Reset Fire Rate
            CurrentFireRateToShoot = 0;
            CanUseItem = false;

            //Subtracts Ammunition
            if (!InfiniteAmmo) BulletsAmounts -= 1;

            //Procedural Animation Trigger
            if (GenerateProceduralAnimation == true)
            {
                StartShotAnimation();
            }
            else if (IsAutomaticEjection())
            {
                EmitBulletShell();
            }

            OnShot.Invoke();
        }
        public void EmitBulletShell()
        {
            //Spawn Bullet Casing
            if (BulletCasingPrefab != null)
            {
                if (IsParticle)
                {
                    BulletCasingParticle.Emit(1);
                }
                else
                {
                    var bulletcasing = (GameObject)Instantiate(BulletCasingPrefab, GunSlider.position, transform.rotation);
                    bulletcasing.hideFlags = HideFlags.HideInHierarchy;
                    Destroy(bulletcasing, 5f);
                }
            }
        }
        public void WeaponRecoil()
        {
            if (WeaponHolder != null) WeaponHolder.CameraRecoil(CameraRecoilMultiplier * 20 * RecoilForce);
            if (WeaponRotationCenter == null) return;

            float recoilMultiplier = WeaponHolder != null && WeaponHolder.IsAiming ? AimRecoilMultiplier : 1;
            // Left hand weapons can use a negative rotation force, the gun still kicks up.
            float upRotation = Mathf.Abs(RecoilForceRotation) * Random.Range(0.5f, 1f);
            float sideRotation = RecoilForceRotation * RecoilSideAmount * Random.Range(-1f, 1f);
            float rollRotation = RecoilForceRotation * Random.Range(-0.125f, 0.125f);

            RecoilPosition.AddKick(new Vector3(0, 0, -RecoilForce) * recoilMultiplier);
            RecoilRotation.AddKick(new Vector3(-upRotation, sideRotation, rollRotation) * recoilMultiplier);
        }
        public void Reload()
        {
            SyncAmmoItem();

            //Reload
            if (BulletsAmounts < BulletsPerMagazine)
            {
                int bulletsToLoad = Mathf.Min(BulletsPerMagazine - BulletsAmounts, TotalBullets);
                bool isLosingBullets = IsKeepingBulletsOnReload() == false && TotalBullets >= BulletsPerMagazine;

                BulletsAmounts += bulletsToLoad;
                TotalBullets -= isLosingBullets ? BulletsPerMagazine : bulletsToLoad;
            }

            SyncAmmoItem();

            //Play reloading audio
            mAudioSource.PlayOneShot(ReloadAudio);
            OnReload.Invoke();
        }

        private bool IsKeepingBulletsOnReload()
        {
            if (ReloadMode == WeaponReloadMode.UseGameManager)
            {
                return JUGameManager.Instance != null && JUGameManager.Instance.KeepMagazineBulletsOnReload;
            }

            return ReloadMode == WeaponReloadMode.KeepBullets;
        }

        #region AMMO ITEM
        internal void LinkAmmoItem(JUItem ammoItem)
        {
            if (AmmoItem == ammoItem) return;

            AmmoItem = ammoItem;
            if (AmmoItem == null) return;

            TotalBullets = AmmoItem.Unlocked ? AmmoItem.ItemQuantity : 0;
            SyncedBullets = TotalBullets;
        }

        // Weapons can share the same ammo item, so each one only sends the difference.
        internal void SyncAmmoItem()
        {
            if (AmmoItem == null) return;

            int quantity = AmmoItem.Unlocked ? AmmoItem.ItemQuantity : 0;
            if (TotalBullets != SyncedBullets)
            {
                quantity = Mathf.Clamp(quantity + TotalBullets - SyncedBullets, 0, AmmoItem.MaxItemQuantity);
                AmmoItem.ItemQuantity = quantity;
                AmmoItem.Unlocked = quantity > 0;
            }

            TotalBullets = quantity;
            SyncedBullets = quantity;
        }
        #endregion

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            // DRAW LEFT HAND PREVIEW
            if (OppositeHandPosition != null)
            {
                var pos = OppositeHandPosition.position;
                var rot = OppositeHandPosition.eulerAngles;

                Color color = new Color(0.9F, 0.6F, 0.3F, 1F);
                JUGizmoDrawer.DrawGizmoMesh(JUGizmoDrawer.GetJUGizmoDefaultMesh(JUGizmoDrawer.DrawMesh.Hand), JUGizmoDrawer.DrawType.Solid, pos, rot);
            }

            if (GunSlider != null)
            {
                Gizmos.color = Color.white;

                Vector3 sliderTargetPos = Vector3.zero;
                switch (SliderMovementAxis)
                {
                    case Axis.Z:
                        sliderTargetPos = GunSlider.position - GunSlider.forward * SliderMovementOffset;
                        break;
                    case Axis.X:
                        sliderTargetPos = GunSlider.position - GunSlider.right * SliderMovementOffset;
                        break;
                    case Axis.Y:
                        sliderTargetPos = GunSlider.position - GunSlider.up * SliderMovementOffset;
                        break;
                }
                Gizmos.DrawWireSphere(sliderTargetPos, 0.005f);
                Gizmos.DrawLine(GunSlider.position, sliderTargetPos);
            }

            if (AimMode != WeaponAimMode.None)
            {
                Gizmos.DrawWireSphere(transform.position + transform.right * CameraAimingPosition.x + transform.up * CameraAimingPosition.y + transform.forward * CameraAimingPosition.z, 0.01f);
                if (Application.isPlaying)
                {
                    if (Camera.current != null)
                    {
                        Transform cam = Camera.current.transform;
                        Vector3 CamCenterPos = cam.position + cam.forward * 0.2f;
                        float LineLenght = 0.01f;
                        Handles.color = Color.green;
                        Handles.DrawLine(CamCenterPos + cam.right * LineLenght, CamCenterPos - cam.right * LineLenght);
                        Handles.DrawLine(CamCenterPos + cam.up * LineLenght, CamCenterPos - cam.up * LineLenght);
                    }
                }
            }
        }
#endif
    }

}