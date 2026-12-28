#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPS;
using JUTPS.FX;
using JUTPS.GameSettings;
using JUTPS.ItemSystem;
using JUTPS.WeaponSystem;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JUTPSEditor
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static partial class JUItemPointUtility
    {
        public const string ShootPositionName = "Shooting Position";
        public const string LeftHandIKName = "Left Hand IK Position";
        public const string RightHandIKName = "Right Hand IK Position";
        public const string MagazineHandName = "Magazine Hand Position";
        public const string SlideHandName = "Slide Hand Position";
        public const string DamagerName = "Damager";
        public const string SwordTrailName = "Sword Trail";

        private const string UndoName = "Setup Item Points";
        private const float BladeGripPercent = 0.2f;
        private const float HitAudioMinDistance = 3;

        private static readonly string[] MagazineKeywords = { "magazine", "carregador", "clip" };
        private static readonly string[] SlideKeywords = { "slide", "bolt", "charging", "ferrolho" };

        // Poses from the P226 and UMP demo weapons.
        private static readonly Quaternion SupportHandRotation = new Quaternion(0.48881462f, 0.0505084f, 0.8288279f, 0.26749486f);
        private static readonly Quaternion SlideHandRotation = new Quaternion(0.024268514f, -0.109749295f, -0.011809553f, -0.99359286f);
        private static readonly Quaternion BulletShellRotation = Quaternion.Euler(-20, 90, 0);
        private static readonly Vector3 MagazineHandOffset = new Vector3(-0.05f, -0.11f, -0.1f);
        private static readonly Vector3 SlideHandOffset = new Vector3(-0.066f, 0.087f, -0.2f);

        #region FIND
        public static Transform GetPointTransform(GameObject itemObject, JUItemPoint point)
        {
            Weapon weapon = itemObject.GetComponent<Weapon>();
            JUHoldableItem holdableItem = itemObject.GetComponent<JUHoldableItem>();
            JUWeaponReloadAnimation reloadAnimation = itemObject.GetComponent<JUWeaponReloadAnimation>();

            switch (point)
            {
                case JUItemPoint.ShootPosition:
                    return weapon != null ? weapon.Shoot_Position : null;
                case JUItemPoint.OppositeHand:
                    return holdableItem != null ? holdableItem.OppositeHandPosition : null;
                case JUItemPoint.BulletShell:
                    return GetBulletShell(itemObject);
                case JUItemPoint.MagazineHand:
                    return reloadAnimation != null ? reloadAnimation.MagazineHandPosition : null;
                case JUItemPoint.SlideHand:
                    return reloadAnimation != null ? reloadAnimation.SlideHandPosition : null;
                case JUItemPoint.Damager:
                    Damager damager = GetDamager(itemObject);
                    return damager != null ? damager.transform : null;
                default:
                    return null;
            }
        }

        public static Damager GetDamager(GameObject itemObject)
        {
            MeleeWeapon meleeWeapon = itemObject.GetComponent<MeleeWeapon>();
            if (meleeWeapon != null && meleeWeapon.DamagerToEnable != null) return meleeWeapon.DamagerToEnable;

            return itemObject.GetComponentInChildren<Damager>(true);
        }

        public static JUSwordTrail GetSwordTrail(GameObject itemObject)
        {
            return itemObject.GetComponentInChildren<JUSwordTrail>(true);
        }

        public static Transform GetBulletShell(GameObject itemObject)
        {
            Weapon weapon = itemObject.GetComponent<Weapon>();
            if (weapon == null || weapon.BulletCasingPrefab == null) return null;

            Transform bulletShell = weapon.BulletCasingPrefab.transform;
            return bulletShell.IsChildOf(itemObject.transform) ? bulletShell : null;
        }

        public static Transform FindMagazine(GameObject itemObject, string magazinePath)
        {
            return FindPart(itemObject.transform, magazinePath, MagazineKeywords);
        }

        public static Transform FindSlide(GameObject itemObject, string slidePath)
        {
            return FindPart(itemObject.transform, slidePath, SlideKeywords);
        }

        public static bool IsTrailPoint(JUItemPoint point)
        {
            return point == JUItemPoint.SwordTrailStart || point == JUItemPoint.SwordTrailEnd;
        }

        private static Transform FindPart(Transform root, string path, string[] keywords)
        {
            if (!string.IsNullOrEmpty(path)) return JUHierarchyPathUtility.FindByPath(root, path);

            foreach (Renderer partRenderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!IsMeshRenderer(partRenderer)) continue;

                string partName = partRenderer.name.ToLowerInvariant();

                foreach (string keyword in keywords)
                {
                    if (partName.Contains(keyword)) return partRenderer.transform;
                }
            }

            return null;
        }
        #endregion

        #region SETUP
        public static void SetupPoints(GameObject itemObject, JUItemSetupProfile profile, JUProfileReport report)
        {
            if (profile.UseOppositeHandIK && itemObject.GetComponent<JUHoldableItem>() != null)
            {
                SetupOppositeHand(itemObject, profile);
            }

            if (itemObject.GetComponent<Weapon>() != null)
            {
                SetupShootPosition(itemObject, profile);
                SetupGunSlider(itemObject, profile);
                SetupBulletShell(itemObject, profile);
            }

            if (itemObject.GetComponent<JUWeaponReloadAnimation>() != null)
            {
                SetupReloadAnimation(itemObject, profile, report);
            }

            if (itemObject.GetComponent<MeleeWeapon>() != null && profile.IsModuleEnabled(JUItemModuleCatalog.DamagerType))
            {
                SetupDamager(itemObject, profile);
                if (profile.IsModuleEnabled(JUItemModuleCatalog.SwordTrailType)) SetupSwordTrail(itemObject, profile);
            }
        }

        public static void CreatePoint(GameObject itemObject, JUItemPoint point, JUItemSetupProfile profile)
        {
            switch (point)
            {
                case JUItemPoint.ShootPosition:
                    SetupShootPosition(itemObject, profile);
                    break;
                case JUItemPoint.OppositeHand:
                    SetupOppositeHand(itemObject, profile);
                    break;
                case JUItemPoint.BulletShell:
                    SetupBulletShell(itemObject, profile);
                    break;
                case JUItemPoint.MagazineHand:
                case JUItemPoint.SlideHand:
                    SetupReloadAnimation(itemObject, profile, new JUProfileReport());
                    break;
                case JUItemPoint.Damager:
                    SetupDamager(itemObject, profile);
                    break;
                case JUItemPoint.SwordTrailStart:
                case JUItemPoint.SwordTrailEnd:
                    SetupSwordTrail(itemObject, profile);
                    break;
            }
        }

        public static void SetupOppositeHand(GameObject itemObject, JUItemSetupProfile profile)
        {
            JUHoldableItem holdableItem = itemObject.GetComponent<JUHoldableItem>();
            string pointName = holdableItem.IsLeftHandItem ? RightHandIKName : LeftHandIKName;

            Transform oppositeHand = PlacePoint(itemObject, holdableItem.OppositeHandPosition, pointName, profile.GetPoint(JUItemPoint.OppositeHand), GetAutoPose(itemObject, JUItemPoint.OppositeHand, profile));
            SetReference(holdableItem, "OppositeHandPosition", oppositeHand);
        }

        public static void SetupShootPosition(GameObject itemObject, JUItemSetupProfile profile)
        {
            Weapon weapon = itemObject.GetComponent<Weapon>();

            Transform shootPosition = PlacePoint(itemObject, weapon.Shoot_Position, ShootPositionName, profile.GetPoint(JUItemPoint.ShootPosition), GetAutoPose(itemObject, JUItemPoint.ShootPosition, profile));
            SetReference(weapon, "Shoot_Position", shootPosition);
        }

        private static void SetupGunSlider(GameObject itemObject, JUItemSetupProfile profile)
        {
            Weapon weapon = itemObject.GetComponent<Weapon>();
            bool hasSlidePath = !string.IsNullOrEmpty(profile.SlidePath);
            if (weapon.GunSlider != null && !hasSlidePath) return;

            Transform slide = FindSlide(itemObject, profile.SlidePath);
            if (slide != null) SetReference(weapon, "GunSlider", slide);
        }

        public static void SetupBulletShell(GameObject itemObject, JUItemSetupProfile profile)
        {
            Weapon weapon = itemObject.GetComponent<Weapon>();
            GameObject bulletShellPrefab = profile.BulletShellPrefab;

            if (bulletShellPrefab == null) return;

            if (bulletShellPrefab.GetComponent<ParticleSystem>() == null)
            {
                SetReference(weapon, "BulletCasingPrefab", bulletShellPrefab);
                SetBool(weapon, "IsParticle", false);
                return;
            }

            Transform bulletShell = GetBulletShell(itemObject);

            if (bulletShell == null)
            {
                bulletShell = ((GameObject)PrefabUtility.InstantiatePrefab(bulletShellPrefab, itemObject.transform)).transform;
                Undo.RegisterCreatedObjectUndo(bulletShell.gameObject, UndoName);
                PlaceNewPoint(itemObject, bulletShell, profile.GetPoint(JUItemPoint.BulletShell), GetAutoPose(itemObject, JUItemPoint.BulletShell, profile));
            }
            else if (profile.GetPoint(JUItemPoint.BulletShell).Mode == JUItemPointMode.Custom)
            {
                Undo.RecordObject(bulletShell, UndoName);
                SetLocalPose(itemObject.transform, bulletShell, ToPose(profile.GetPoint(JUItemPoint.BulletShell)));
            }

            SetReference(weapon, "BulletCasingPrefab", bulletShell.gameObject);
            SetReference(weapon, "BulletCasingParticle", bulletShell.GetComponent<ParticleSystem>());
            SetBool(weapon, "IsParticle", true);
        }

        public static void SetupReloadAnimation(GameObject itemObject, JUItemSetupProfile profile, JUProfileReport report)
        {
            JUWeaponReloadAnimation reloadAnimation = itemObject.GetComponent<JUWeaponReloadAnimation>();

            if (reloadAnimation.Magazine == null || !string.IsNullOrEmpty(profile.MagazinePath))
            {
                Transform magazine = FindMagazine(itemObject, profile.MagazinePath);

                if (magazine != null)
                {
                    SetReference(reloadAnimation, "Magazine", magazine);
                }
                else
                {
                    report.Warnings.Add($"No magazine was found on '{itemObject.name}'. Set it in the Reload Animation tab.");
                }
            }

            if (reloadAnimation.Slide == null || !string.IsNullOrEmpty(profile.SlidePath))
            {
                Transform slide = FindSlide(itemObject, profile.SlidePath);
                if (slide != null) SetReference(reloadAnimation, "Slide", slide);
            }

            if (reloadAnimation.Magazine != null)
            {
                Transform magazineHand = PlacePoint(itemObject, reloadAnimation.MagazineHandPosition, MagazineHandName, profile.GetPoint(JUItemPoint.MagazineHand), GetAutoPose(itemObject, JUItemPoint.MagazineHand, profile));
                SetReference(reloadAnimation, "MagazineHandPosition", magazineHand);
            }

            if (reloadAnimation.Slide != null)
            {
                Transform slideHand = PlacePoint(itemObject, reloadAnimation.SlideHandPosition, SlideHandName, profile.GetPoint(JUItemPoint.SlideHand), GetAutoPose(itemObject, JUItemPoint.SlideHand, profile));
                SetReference(reloadAnimation, "SlideHandPosition", slideHand);
            }
        }

        public static void SetupDamager(GameObject itemObject, JUItemSetupProfile profile)
        {
            Damager damager = GetDamager(itemObject);
            JUItemPointData damagerPoint = profile.GetPoint(JUItemPoint.Damager);

            if (damager == null)
            {
                damager = CreateDamager(itemObject, profile);
            }
            else if (damagerPoint.Mode == JUItemPointMode.Custom)
            {
                Undo.RecordObject(damager.transform, UndoName);
                SetLocalPose(itemObject.transform, damager.transform, ToPose(damagerPoint));
                SetDamagerBox(damager, profile.DamagerCenter, profile.DamagerSize);
            }

            if (profile.DamagerSwingSounds.Count > 0)
            {
                Undo.RecordObject(damager, UndoName);
                damager.SwingSounds = profile.DamagerSwingSounds.ToArray();
                PrefabUtility.RecordPrefabInstancePropertyModifications(damager);
            }

            if (profile.DamagerHitEffects.Count > 0)
            {
                Undo.RecordObject(damager, UndoName);
                damager.HitParticlesList = profile.DamagerHitEffects.ConvertAll(CopyHitEffect).ToArray();
                PrefabUtility.RecordPrefabInstancePropertyModifications(damager);
            }

            if (damager.HitSoundsAudioSource == null)
            {
                SetReference(damager, "HitSoundsAudioSource", FindOrCreateHitAudioSource(itemObject, damager));
            }

            SetReference(itemObject.GetComponent<MeleeWeapon>(), "DamagerToEnable", damager);
        }

        private static Damager CreateDamager(GameObject itemObject, JUItemSetupProfile profile)
        {
            JUItemPointData damagerPoint = profile.GetPoint(JUItemPoint.Damager);
            bool isCustomPose = damagerPoint.Mode == JUItemPointMode.Custom;
            Pose autoPose = GetAutoDamagerPose(itemObject, out float bladeLength);

            GameObject damagerObject = CreateChild(itemObject.transform, DamagerName).gameObject;
            damagerObject.layer = Mathf.Max(0, LayerMask.NameToLayer(JUItemModuleCatalog.DamagerLayerName));
            SetLocalPose(itemObject.transform, damagerObject.transform, isCustomPose ? ToPose(damagerPoint) : autoPose);

            Rigidbody damagerRigidbody = Undo.AddComponent<Rigidbody>(damagerObject);
            damagerRigidbody.constraints = RigidbodyConstraints.FreezeRotation;
            damagerRigidbody.collisionDetectionMode = CollisionDetectionMode.Continuous;

            Undo.AddComponent<BoxCollider>(damagerObject);
            Damager damager = Undo.AddComponent<Damager>(damagerObject);

            Vector3 damagerSize = profile.DamagerSize;
            if (!isCustomPose) damagerSize.z = bladeLength;

            SetDamagerBox(damager, isCustomPose ? profile.DamagerCenter : Vector3.zero, damagerSize);
            damagerObject.SetActive(false);

            return damager;
        }

        private static AudioSource FindOrCreateHitAudioSource(GameObject itemObject, Damager damager)
        {
            AudioSource hitAudioSource = damager.GetComponent<AudioSource>();
            if (hitAudioSource == null) hitAudioSource = itemObject.GetComponent<AudioSource>();
            if (hitAudioSource != null) return hitAudioSource;

            hitAudioSource = Undo.AddComponent<AudioSource>(itemObject);
            hitAudioSource.playOnAwake = false;
            hitAudioSource.spatialBlend = 1;
            hitAudioSource.minDistance = HitAudioMinDistance;
            Undo.AddComponent<JUApplyAudioVolumeSettings>(itemObject);

            return hitAudioSource;
        }

        public static void SetupSwordTrail(GameObject itemObject, JUItemSetupProfile profile)
        {
            Damager damager = GetDamager(itemObject);
            if (damager == null) return;

            JUSwordTrail swordTrail = GetSwordTrail(itemObject);
            bool isNewTrail = swordTrail == null;

            if (isNewTrail)
            {
                Transform trailTransform = CreateChild(damager.transform, SwordTrailName);
                swordTrail = Undo.AddComponent<JUSwordTrail>(trailTransform.gameObject);
            }

            JUItemPointData startPoint = profile.GetPoint(JUItemPoint.SwordTrailStart);
            JUItemPointData endPoint = profile.GetPoint(JUItemPoint.SwordTrailEnd);

            if (isNewTrail || startPoint.Mode == JUItemPointMode.Custom)
            {
                SetTrailPoint(itemObject, swordTrail, JUItemPoint.SwordTrailStart, PointPosition(startPoint, GetAutoPose(itemObject, JUItemPoint.SwordTrailStart, profile)));
            }

            if (isNewTrail || endPoint.Mode == JUItemPointMode.Custom)
            {
                SetTrailPoint(itemObject, swordTrail, JUItemPoint.SwordTrailEnd, PointPosition(endPoint, GetAutoPose(itemObject, JUItemPoint.SwordTrailEnd, profile)));
            }
        }
        #endregion

        #region CAPTURE
        public static void CapturePoints(GameObject itemObject, JUItemSetupProfile profile)
        {
            foreach (JUItemPointData pointData in profile.Points)
            {
                pointData.Mode = JUItemPointMode.Auto;

                if (!TryGetPointPose(itemObject, pointData.Point, out Pose localPose)) continue;

                pointData.Mode = JUItemPointMode.Custom;
                pointData.LocalPosition = localPose.position;
                pointData.LocalRotation = localPose.rotation;
            }

            Weapon weapon = itemObject.GetComponent<Weapon>();
            JUWeaponReloadAnimation reloadAnimation = itemObject.GetComponent<JUWeaponReloadAnimation>();

            Transform magazine = reloadAnimation != null ? reloadAnimation.Magazine : null;
            Transform slide = reloadAnimation != null && reloadAnimation.Slide != null ? reloadAnimation.Slide : weapon != null ? weapon.GunSlider : null;

            profile.MagazinePath = JUHierarchyPathUtility.GetPath(itemObject.transform, magazine);
            profile.SlidePath = JUHierarchyPathUtility.GetPath(itemObject.transform, slide);
        }

        public static bool TryGetPointPose(GameObject itemObject, JUItemPoint point, out Pose localPose)
        {
            localPose = Pose.identity;

            if (IsTrailPoint(point))
            {
                JUSwordTrail swordTrail = GetSwordTrail(itemObject);
                if (swordTrail == null) return false;

                localPose.position = itemObject.transform.InverseTransformPoint(GetTrailPoint(swordTrail, point));
                return true;
            }

            Transform pointTransform = GetPointTransform(itemObject, point);
            if (pointTransform == null) return false;

            localPose = GetLocalPose(itemObject.transform, pointTransform);
            return true;
        }

        public static Vector3 GetDamagerSize(Damager damager)
        {
            BoxCollider damagerCollider = damager.GetComponent<BoxCollider>();
            return damagerCollider != null ? damagerCollider.size : Vector3.one;
        }

        public static Vector3 GetDamagerCenter(Damager damager)
        {
            BoxCollider damagerCollider = damager.GetComponent<BoxCollider>();
            return damagerCollider != null ? damagerCollider.center : Vector3.zero;
        }

        public static SurfaceAudiosWithFX CopyHitEffect(SurfaceAudiosWithFX hitEffect)
        {
            return new SurfaceAudiosWithFX
            {
                SurfaceTag = hitEffect.SurfaceTag,
                AudioClips = new List<AudioClip>(hitEffect.AudioClips),
                Effects = new List<GameObject>(hitEffect.Effects),
                EffectsLifeTime = hitEffect.EffectsLifeTime
            };
        }
        #endregion

        #region AUTO POSES
        public static Pose GetAutoPose(GameObject itemObject, JUItemPoint point, JUItemSetupProfile profile)
        {
            Bounds bounds = GetLocalBounds(itemObject);
            JUHoldableItem holdableItem = itemObject.GetComponent<JUHoldableItem>();
            bool isLeftHandItem = holdableItem != null && holdableItem.IsLeftHandItem;

            switch (point)
            {
                case JUItemPoint.ShootPosition:
                    return new Pose(new Vector3(bounds.center.x, bounds.center.y + bounds.extents.y * 0.5f, bounds.max.z), Quaternion.identity);

                case JUItemPoint.OppositeHand:
                    Vector3 handPosition = new Vector3(bounds.min.x - 0.06f, bounds.center.y - bounds.extents.y * 0.25f, bounds.center.z + bounds.extents.z * 0.35f);
                    return MirrorIfLeftHand(new Pose(handPosition, SupportHandRotation), isLeftHandItem);

                case JUItemPoint.BulletShell:
                    Vector3 shellPosition = new Vector3(bounds.center.x + bounds.extents.x * 0.5f, bounds.center.y + bounds.extents.y * 0.6f, bounds.center.z + bounds.extents.z * 0.2f);
                    return MirrorIfLeftHand(new Pose(shellPosition, BulletShellRotation), isLeftHandItem);

                case JUItemPoint.MagazineHand:
                    Vector3 magazineCenter = GetPartCenter(itemObject, FindMagazine(itemObject, profile.MagazinePath), new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
                    return MirrorIfLeftHand(new Pose(magazineCenter + MagazineHandOffset, SupportHandRotation), isLeftHandItem);

                case JUItemPoint.SlideHand:
                    Vector3 slideCenter = GetPartCenter(itemObject, FindSlide(itemObject, profile.SlidePath), new Vector3(bounds.center.x, bounds.max.y, bounds.center.z));
                    return MirrorIfLeftHand(new Pose(slideCenter + SlideHandOffset, SlideHandRotation), isLeftHandItem);

                case JUItemPoint.Damager:
                    return GetAutoDamagerPose(itemObject, out _);

                case JUItemPoint.SwordTrailStart:
                case JUItemPoint.SwordTrailEnd:
                    return new Pose(GetAutoTrailPoint(itemObject, point == JUItemPoint.SwordTrailEnd), Quaternion.identity);

                default:
                    return Pose.identity;
            }
        }

        public static Pose GetAutoDamagerPose(GameObject itemObject, out float bladeLength)
        {
            Bounds bounds = GetLocalBounds(itemObject);
            Vector3 size = bounds.size;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;

            float minAlongAxis = bounds.min[axis];
            float maxAlongAxis = bounds.max[axis];
            float gripPoint = Mathf.Clamp(0, minAlongAxis, maxAlongAxis);
            float bladeEnd = Mathf.Abs(maxAlongAxis) >= Mathf.Abs(minAlongAxis) ? maxAlongAxis : minAlongAxis;
            float bladeStart = Mathf.Lerp(gripPoint, bladeEnd, BladeGripPercent);

            bladeLength = Mathf.Max(Mathf.Abs(bladeEnd - bladeStart), 0.05f);

            Vector3 center = bounds.center;
            center[axis] = (bladeStart + bladeEnd) * 0.5f;

            Vector3 bladeDirection = Vector3.zero;
            bladeDirection[axis] = bladeEnd >= bladeStart ? 1 : -1;

            Vector3 upHint = axis == 1 ? Vector3.forward : Vector3.up;
            return new Pose(center, Quaternion.LookRotation(bladeDirection, upHint));
        }

        private static Vector3 GetAutoTrailPoint(GameObject itemObject, bool isEndPoint)
        {
            Damager damager = GetDamager(itemObject);
            if (damager == null) return Vector3.zero;

            BoxCollider damagerCollider = damager.GetComponent<BoxCollider>();
            Vector3 boxCenter = damagerCollider != null ? damagerCollider.center : Vector3.zero;
            float halfLength = (damagerCollider != null ? damagerCollider.size.z : 1) * 0.5f;

            Vector3 damagerPoint = boxCenter + Vector3.forward * (isEndPoint ? halfLength : -halfLength);
            return itemObject.transform.InverseTransformPoint(damager.transform.TransformPoint(damagerPoint));
        }

        private static Pose MirrorIfLeftHand(Pose pose, bool isLeftHandItem)
        {
            if (!isLeftHandItem) return pose;

            Vector3 mirroredPosition = new Vector3(-pose.position.x, pose.position.y, pose.position.z);
            Quaternion mirroredRotation = new Quaternion(pose.rotation.x, -pose.rotation.y, -pose.rotation.z, pose.rotation.w);

            return new Pose(mirroredPosition, mirroredRotation);
        }

        private static Vector3 GetPartCenter(GameObject itemObject, Transform part, Vector3 fallback)
        {
            if (part == null) return fallback;

            Bounds partBounds = GetLocalBounds(itemObject.transform, part);
            return partBounds.size == Vector3.zero ? itemObject.transform.InverseTransformPoint(part.position) : partBounds.center;
        }

        public static Bounds GetLocalBounds(GameObject itemObject)
        {
            Bounds bounds = GetLocalBounds(itemObject.transform, itemObject.transform);
            return bounds.size == Vector3.zero ? new Bounds(Vector3.zero, Vector3.one * 0.2f) : bounds;
        }

        private static Bounds GetLocalBounds(Transform root, Transform part)
        {
            Bounds bounds = new Bounds();
            bool hasBounds = false;

            foreach (Renderer partRenderer in part.GetComponentsInChildren<Renderer>(true))
            {
                if (!IsMeshRenderer(partRenderer)) continue;

                Mesh mesh = GetMesh(partRenderer);
                if (mesh == null) continue;

                Matrix4x4 rendererToRoot = root.worldToLocalMatrix * partRenderer.transform.localToWorldMatrix;

                foreach (Vector3 corner in GetCorners(mesh.bounds))
                {
                    Vector3 rootCorner = rendererToRoot.MultiplyPoint3x4(corner);

                    if (hasBounds)
                    {
                        bounds.Encapsulate(rootCorner);
                    }
                    else
                    {
                        bounds = new Bounds(rootCorner, Vector3.zero);
                        hasBounds = true;
                    }
                }
            }

            return bounds;
        }

        private static Mesh GetMesh(Renderer meshRenderer)
        {
            if (meshRenderer is SkinnedMeshRenderer skinnedMeshRenderer) return skinnedMeshRenderer.sharedMesh;

            MeshFilter meshFilter = meshRenderer.GetComponent<MeshFilter>();
            return meshFilter != null ? meshFilter.sharedMesh : null;
        }

        private static IEnumerable<Vector3> GetCorners(Bounds bounds)
        {
            Vector3 min = bounds.min;
            Vector3 max = bounds.max;

            yield return new Vector3(min.x, min.y, min.z);
            yield return new Vector3(min.x, min.y, max.z);
            yield return new Vector3(min.x, max.y, min.z);
            yield return new Vector3(min.x, max.y, max.z);
            yield return new Vector3(max.x, min.y, min.z);
            yield return new Vector3(max.x, min.y, max.z);
            yield return new Vector3(max.x, max.y, min.z);
            yield return new Vector3(max.x, max.y, max.z);
        }

        private static bool IsMeshRenderer(Renderer partRenderer)
        {
            return partRenderer is MeshRenderer || partRenderer is SkinnedMeshRenderer;
        }
        #endregion

        #region TRANSFORMS
        public static Pose GetLocalPose(Transform root, Transform point)
        {
            return new Pose(root.InverseTransformPoint(point.position), Quaternion.Inverse(root.rotation) * point.rotation);
        }

        public static void SetLocalPose(Transform root, Transform point, Pose localPose)
        {
            point.SetPositionAndRotation(root.TransformPoint(localPose.position), root.rotation * localPose.rotation);
        }

        public static Vector3 GetTrailPoint(JUSwordTrail swordTrail, JUItemPoint point)
        {
            return point == JUItemPoint.SwordTrailStart ? swordTrail.WorldStartPoint : swordTrail.WorldEndPoint;
        }

        public static void SetTrailPoint(GameObject itemObject, JUSwordTrail swordTrail, JUItemPoint point, Vector3 itemLocalPosition)
        {
            Vector3 trailLocalPosition = swordTrail.transform.InverseTransformPoint(itemObject.transform.TransformPoint(itemLocalPosition));
            SetVector(swordTrail, point == JUItemPoint.SwordTrailStart ? "LocalStartPoint" : "LocalEndPoint", trailLocalPosition);
        }

        public static void SetDamagerBox(Damager damager, Vector3 center, Vector3 size)
        {
            BoxCollider damagerCollider = damager.GetComponent<BoxCollider>();
            if (damagerCollider == null) return;

            Undo.RecordObject(damagerCollider, UndoName);
            damagerCollider.center = center;
            damagerCollider.size = size;
            PrefabUtility.RecordPrefabInstancePropertyModifications(damagerCollider);
        }

        private static Transform PlacePoint(GameObject itemObject, Transform existingPoint, string pointName, JUItemPointData pointData, Pose autoPose)
        {
            if (existingPoint == null)
            {
                Transform newPoint = CreateChild(itemObject.transform, pointName);
                PlaceNewPoint(itemObject, newPoint, pointData, autoPose);

                return newPoint;
            }

            if (pointData.Mode == JUItemPointMode.Custom)
            {
                Undo.RecordObject(existingPoint, UndoName);
                SetLocalPose(itemObject.transform, existingPoint, ToPose(pointData));
                PrefabUtility.RecordPrefabInstancePropertyModifications(existingPoint);
            }

            return existingPoint;
        }

        private static void PlaceNewPoint(GameObject itemObject, Transform point, JUItemPointData pointData, Pose autoPose)
        {
            SetLocalPose(itemObject.transform, point, pointData.Mode == JUItemPointMode.Custom ? ToPose(pointData) : autoPose);
        }

        private static Transform CreateChild(Transform parent, string childName)
        {
            GameObject child = new GameObject(childName);
            Undo.RegisterCreatedObjectUndo(child, UndoName);
            child.transform.SetParent(parent, false);

            return child.transform;
        }

        private static Pose ToPose(JUItemPointData pointData)
        {
            return new Pose(pointData.LocalPosition, pointData.LocalRotation);
        }

        private static Vector3 PointPosition(JUItemPointData pointData, Pose autoPose)
        {
            return pointData.Mode == JUItemPointMode.Custom ? pointData.LocalPosition : autoPose.position;
        }
        #endregion

        #region REFERENCES
        public static void SetReference(Component component, string propertyPath, Object reference)
        {
            if (component == null) return;

            SerializedObject serializedComponent = new SerializedObject(component);
            SerializedProperty property = serializedComponent.FindProperty(propertyPath);
            if (property == null) return;

            property.objectReferenceValue = reference;
            serializedComponent.ApplyModifiedProperties();
        }

        private static void SetBool(Component component, string propertyPath, bool value)
        {
            SerializedObject serializedComponent = new SerializedObject(component);
            SerializedProperty property = serializedComponent.FindProperty(propertyPath);
            if (property == null) return;

            property.boolValue = value;
            serializedComponent.ApplyModifiedProperties();
        }

        private static void SetVector(Component component, string propertyPath, Vector3 value)
        {
            SerializedObject serializedComponent = new SerializedObject(component);
            SerializedProperty property = serializedComponent.FindProperty(propertyPath);
            if (property == null) return;

            property.vector3Value = value;
            serializedComponent.ApplyModifiedProperties();
        }
        #endregion
    }
}

#endif
