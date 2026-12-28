#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPS.ItemSystem;
using JUTPS.WeaponSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(Weapon), true)]
    public class WeaponComponentEditor : JUItemEditor
    {
        private const float MinCameraFOV = 10;
        private const float MaxCameraFOV = 75;
        private const float MaxRecoilReturnSpeed = 60;
        private const float MaxCameraRecoil = 5;
        private const float ShootingDiscRadius = 0.04f;

        private static readonly string[] ShootingProperties =
        {
            nameof(Weapon.RaycastingLayers),
            nameof(Weapon.Shoot_Position),
            nameof(Weapon.BulletPrefab),
            nameof(Weapon.MuzzleFlashParticlePrefab),
            nameof(Weapon.FireMode),
            nameof(Weapon.Fire_Rate),
            nameof(Weapon.NumberOfShotgunBulletsPerShot)
        };

        private static readonly string[] AmmoProperties =
        {
            nameof(Weapon.BulletsAmounts),
            nameof(Weapon.TotalBullets),
            nameof(Weapon.BulletsPerMagazine),
            nameof(Weapon.InfiniteAmmo),
            nameof(Weapon.ReloadMode),
            nameof(Weapon.AmmoItemName)
        };

        private static readonly string[] AimProperties =
        {
            nameof(Weapon.Precision),
            nameof(Weapon.LossOfAccuracyPerShot),
            nameof(Weapon.AimMode),
            nameof(Weapon.ScopeTexture),
            nameof(Weapon.CameraAimingPosition),
            nameof(Weapon.CameraFOV)
        };

        private static readonly string[] RecoilProperties =
        {
            nameof(Weapon.RecoilDelay),
            nameof(Weapon.RecoilForce),
            nameof(Weapon.RecoilForceRotation),
            nameof(Weapon.RecoilKickSpeed),
            nameof(Weapon.RecoilBounce),
            nameof(Weapon.RecoilSideAmount),
            nameof(Weapon.AimRecoilMultiplier)
        };

        private static readonly string[] SliderMovementProperties =
        {
            nameof(Weapon.SliderMovementAxis),
            nameof(Weapon.SliderMovementOffset),
            nameof(Weapon.SliderMovementSpeed)
        };

        private static readonly string[] AudioProperties =
        {
            nameof(Weapon.ShootAudio),
            nameof(Weapon.ReloadAudio),
            nameof(Weapon.EmptyMagazineAudio),
            nameof(Weapon.WeaponEquipAudio)
        };

        private static readonly string[] EventProperties =
        {
            nameof(Weapon.OnShot),
            nameof(Weapon.OnReload)
        };

        private bool isShootingOpen;
        private bool isAmmoOpen;
        private bool isAimOpen;
        private bool isProceduralAnimationOpen;
        private bool isBulletCasingOpen;
        private bool isAudioOpen;
        private bool isEventsOpen;

        private Weapon EditedWeapon => (Weapon)target;

        protected override void OnEnable()
        {
            base.OnEnable();
            isShootingOpen = LoadTabState(nameof(isShootingOpen), true);
            isAmmoOpen = LoadTabState(nameof(isAmmoOpen));
            isAimOpen = LoadTabState(nameof(isAimOpen));
            isProceduralAnimationOpen = LoadTabState(nameof(isProceduralAnimationOpen));
            isBulletCasingOpen = LoadTabState(nameof(isBulletCasingOpen));
            isAudioOpen = LoadTabState(nameof(isAudioOpen));
            isEventsOpen = LoadTabState(nameof(isEventsOpen));
        }

        protected override void OnDisable()
        {
            SaveTabState(nameof(isShootingOpen), isShootingOpen);
            SaveTabState(nameof(isAmmoOpen), isAmmoOpen);
            SaveTabState(nameof(isAimOpen), isAimOpen);
            SaveTabState(nameof(isProceduralAnimationOpen), isProceduralAnimationOpen);
            SaveTabState(nameof(isBulletCasingOpen), isBulletCasingOpen);
            SaveTabState(nameof(isAudioOpen), isAudioOpen);
            SaveTabState(nameof(isEventsOpen), isEventsOpen);
            base.OnDisable();
        }

        protected virtual void OnSceneGUI()
        {
            DrawShootingPositionHandle();
            DrawLeftHandHandle();
            DrawItemLabels();
        }

        #region TABS
        protected override void DrawExtraTabs()
        {
            isShootingOpen = DrawTab(isShootingOpen, "RaycastCollider Icon", "Shooting");
            DrawShooting();

            isAmmoOpen = DrawTab(isAmmoOpen, "Package Manager", "Ammo");
            DrawAmmo();

            isAimOpen = DrawTab(isAimOpen, "ToolHandleCenter", "Precision and Aim");
            DrawAim();

            isProceduralAnimationOpen = DrawTab(isProceduralAnimationOpen, "AnimationClip Icon", "Procedural Animation");
            DrawProceduralAnimation();

            isBulletCasingOpen = DrawTab(isBulletCasingOpen, "ParticleSystem Icon", "Bullet Casing");
            DrawBulletCasing();

            isAudioOpen = DrawTab(isAudioOpen, "AudioSource Icon", "Audio");
            DrawAudio();

            isEventsOpen = DrawTab(isEventsOpen, "SignalAsset Icon", "Events");
            DrawEvents();
        }

        protected override void AddTabProperties(HashSet<string> tabProperties)
        {
            base.AddTabProperties(tabProperties);

            tabProperties.UnionWith(ShootingProperties);
            tabProperties.UnionWith(AmmoProperties);
            tabProperties.UnionWith(AimProperties);
            tabProperties.UnionWith(RecoilProperties);
            tabProperties.UnionWith(SliderMovementProperties);
            tabProperties.UnionWith(AudioProperties);
            tabProperties.UnionWith(EventProperties);

            tabProperties.Add(nameof(Weapon.GenerateProceduralAnimation));
            tabProperties.Add(nameof(Weapon.WeaponPositionSpeed));
            tabProperties.Add(nameof(Weapon.WeaponRotationSpeed));
            tabProperties.Add(nameof(Weapon.CameraRecoilMultiplier));
            tabProperties.Add(nameof(Weapon.GunSlider));

            tabProperties.Add(nameof(Weapon.BulletCasingPrefab));
            tabProperties.Add(nameof(Weapon.BulletCasingParticle));
            tabProperties.Add(nameof(Weapon.IsParticle));
        }

        private void DrawShooting()
        {
            if (!isShootingOpen) return;

            DrawProperty(nameof(Weapon.RaycastingLayers));

            SerializedProperty shootPosition = DrawProperty(nameof(Weapon.Shoot_Position));
            DrawAddShootingPosition(shootPosition);

            SerializedProperty bulletPrefab = DrawProperty(nameof(Weapon.BulletPrefab));

            if (bulletPrefab.objectReferenceValue == null)
            {
                GUILayout.Label("This weapon needs a Bullet Prefab to shoot", CustomEditorStyles.WarningStyle());
            }

            DrawProperty(nameof(Weapon.MuzzleFlashParticlePrefab));

            GUILayout.Space(SectionSpace);
            SerializedProperty fireMode = DrawProperty(nameof(Weapon.FireMode));
            DrawProperty(nameof(Weapon.Fire_Rate));

            if (fireMode.intValue == (int)Weapon.WeaponFireMode.Shotgun)
            {
                DrawProperty(nameof(Weapon.NumberOfShotgunBulletsPerShot));
            }

            GUILayout.Space(SectionSpace);
        }

        private void DrawAmmo()
        {
            if (!isAmmoOpen) return;

            DrawProperties(AmmoProperties);
            GUILayout.Space(SectionSpace);
        }

        private void DrawAim()
        {
            if (!isAimOpen) return;

            DrawProperty(nameof(Weapon.Precision));
            DrawProperty(nameof(Weapon.LossOfAccuracyPerShot));

            GUILayout.Space(SectionSpace);
            int aimMode = DrawProperty(nameof(Weapon.AimMode)).intValue;

            if (aimMode == (int)Weapon.WeaponAimMode.Scope)
            {
                DrawProperty(nameof(Weapon.ScopeTexture));
            }

            if (aimMode != (int)Weapon.WeaponAimMode.None)
            {
                DrawProperty(nameof(Weapon.CameraAimingPosition));
                DrawSlider(nameof(Weapon.CameraFOV), MinCameraFOV, MaxCameraFOV);
            }

            GUILayout.Space(SectionSpace);
        }

        private void DrawProceduralAnimation()
        {
            if (!isProceduralAnimationOpen) return;

            SerializedProperty generateProceduralAnimation = DrawProperty(nameof(Weapon.GenerateProceduralAnimation));

            EditorGUI.BeginDisabledGroup(!generateProceduralAnimation.boolValue);
            DrawProperties(RecoilProperties);
            DrawSlider(nameof(Weapon.WeaponPositionSpeed), 0, MaxRecoilReturnSpeed);
            DrawSlider(nameof(Weapon.WeaponRotationSpeed), 0, MaxRecoilReturnSpeed);
            EditorGUI.EndDisabledGroup();

            DrawSlider(nameof(Weapon.CameraRecoilMultiplier), 0, MaxCameraRecoil);

            GUILayout.Space(SectionSpace);
            DrawProperty(nameof(Weapon.GunSlider));

            EditorGUI.BeginDisabledGroup(!generateProceduralAnimation.boolValue);
            DrawProperties(SliderMovementProperties);
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }

        private void DrawBulletCasing()
        {
            if (!isBulletCasingOpen) return;

            SerializedProperty bulletCasingPrefab = DrawProperty(nameof(Weapon.BulletCasingPrefab));
            SerializedProperty isParticle = DrawProperty(nameof(Weapon.IsParticle));

            EditorGUI.BeginDisabledGroup(!isParticle.boolValue);
            DrawProperty(nameof(Weapon.BulletCasingParticle));
            EditorGUI.EndDisabledGroup();

            bool hasGunSlider = serializedObject.FindProperty(nameof(Weapon.GunSlider)).objectReferenceValue != null;

            if (bulletCasingPrefab.objectReferenceValue != null && !isParticle.boolValue && !hasGunSlider)
            {
                GUILayout.Label("The casing is ejected from the Gun Slider, which is empty", CustomEditorStyles.WarningStyle());
            }

            GUILayout.Space(SectionSpace);
        }

        private void DrawAudio()
        {
            if (!isAudioOpen) return;

            DrawProperties(AudioProperties);
            GUILayout.Space(SectionSpace);
        }

        private void DrawEvents()
        {
            if (!isEventsOpen) return;

            DrawProperties(EventProperties);
            GUILayout.Space(SectionSpace);
        }

        protected override void DrawStateFields()
        {
            base.DrawStateFields();
            EditorGUILayout.FloatField("Current Fire Rate To Shoot", EditedWeapon.CurrentFireRateToShoot);
            EditorGUILayout.FloatField("Shot Error Probability", EditedWeapon.ShotErrorProbability);
            EditorGUILayout.ObjectField("Ammo Item", EditedWeapon.AmmoItem, typeof(JUItem), true);
        }

        private void DrawSlider(string propertyName, float minValue, float maxValue)
        {
            EditorGUILayout.Slider(serializedObject.FindProperty(propertyName), minValue, maxValue);
        }
        #endregion

        #region PIVOTS
        private void DrawAddShootingPosition(SerializedProperty shootPosition)
        {
            if (shootPosition.objectReferenceValue != null) return;

            GUILayout.Label("This weapon needs a Shooting Position to shoot", CustomEditorStyles.WarningStyle());

            Vector3 pivotPosition = EditedWeapon.transform.position + EditedWeapon.transform.forward * 0.15f + EditedWeapon.transform.up * 0.1f;
            DrawAddPivotButton(shootPosition, "Shooting Position", pivotPosition);
        }

        protected override void DrawHandsTools()
        {
            SerializedProperty oppositeHandPosition = serializedObject.FindProperty(nameof(Weapon.OppositeHandPosition));
            if (oppositeHandPosition.objectReferenceValue != null) return;

            DrawAddPivotButton(oppositeHandPosition, "Left Hand IK Position", EditedWeapon.transform.position + EditedWeapon.transform.forward * 0.03f);
        }

        private void DrawAddPivotButton(SerializedProperty property, string pivotName, Vector3 pivotPosition)
        {
            EditorGUI.BeginDisabledGroup(EditorUtility.IsPersistent(target));

            if (GUILayout.Button($"Add {pivotName}"))
            {
                GameObject pivot = new GameObject(pivotName);
                pivot.transform.SetPositionAndRotation(pivotPosition, EditedWeapon.transform.rotation);
                pivot.transform.SetParent(EditedWeapon.transform);
                Undo.RegisterCreatedObjectUndo(pivot, $"Add {pivotName}");

                property.objectReferenceValue = pivot.transform;
            }

            EditorGUI.EndDisabledGroup();
        }
        #endregion

        #region SCENE VIEW
        private void DrawShootingPositionHandle()
        {
            Transform shootPosition = EditedWeapon.Shoot_Position;
            if (!isShootingOpen || shootPosition == null) return;

            DrawPositionHandle(shootPosition);
            Handles.Label(shootPosition.position, "Shooting Position");
            Handles.DrawWireDisc(shootPosition.position, shootPosition.forward, ShootingDiscRadius);
        }

        private void DrawLeftHandHandle()
        {
            Transform leftHandPosition = EditedWeapon.OppositeHandPosition;
            if (!IsHandsOpen || leftHandPosition == null) return;

            EditorGUI.BeginChangeCheck();
            Quaternion rotation = Handles.RotationHandle(leftHandPosition.rotation, leftHandPosition.position);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(leftHandPosition, "Rotate Left Hand Position");
                leftHandPosition.rotation = rotation;
            }

            DrawPositionHandle(leftHandPosition);
        }

        private void DrawPositionHandle(Transform pivot)
        {
            EditorGUI.BeginChangeCheck();
            Vector3 position = Handles.PositionHandle(pivot.position, EditedWeapon.transform.rotation);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(pivot, $"Move {pivot.name}");
                pivot.position = position;
            }
        }

        private void DrawItemLabels()
        {
            if (!IsItemOpen) return;

            Vector3 weaponPosition = EditedWeapon.transform.position;
            Handles.Label(weaponPosition + Vector3.up * 0.23f, $"Name: {EditedWeapon.ItemName}");
            Handles.Label(weaponPosition + Vector3.up * 0.2f, $"Switch ID: {EditedWeapon.ItemSwitchID}");
            Handles.Label(weaponPosition + Vector3.up * 0.18f, $"Ammunition: {EditedWeapon.BulletsAmounts} / {EditedWeapon.TotalBullets} Bullets");
        }
        #endregion
    }
}

#endif
