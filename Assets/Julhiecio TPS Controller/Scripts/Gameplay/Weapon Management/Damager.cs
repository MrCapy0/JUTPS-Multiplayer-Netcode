using System;
using System.Linq;
using UnityEngine;
using JUTPS.FX;
using JUTPS.GameSettings;
using JUTPS.ArmorSystem;
using JUTPSEditor.JUHeader;
using System.Collections.Generic;
using JUTPS.CharacterBrain;
using JU;

namespace JUTPS
{
    /// <summary>
    /// A hit detector that apply damage to another collider with <see cref="IHealth"/> or a <see cref="DamageableBodyPart"/>.
    /// </summary>
    [AddComponentMenu("JU TPS/Armor System/JU Damager")]
    public class Damager : MonoBehaviour
    {
        private JUCharacterController _characterOwner;

        private Vector3 _lastPosition;
        private Vector3 _startLocalPosition;
        private Quaternion _startLocalRotation;
        private Collider _oldHit;
        private bool _hasStarted;

        /// <summary>
        /// If true, show an UI indicator with the damage force on the other hitted collider.
        /// </summary>
        public bool ShowHitMarker;

        /// <summary>
        /// Starts the game with this <see cref="Damager"/> disabled by default?
        /// </summary>
        public bool DisableOnStart;

        /// <summary>
        /// The damage force.
        /// </summary>
        [JUHeader("Damager Settings")]
        public float Damage;

        /// <summary>
        /// Used to avoid multi damage calls, set the damage interval on each hit.
        /// </summary>
        public float HitMinTime = 0.5f;

        /// <summary>
        /// Detect hit using raycast.
        /// </summary>
        [JUHeader("Damage Detection Settings")]
        public bool RaycastingMode;
        public float RaycastDistance;
        public LayerMask RaycastLayer;

        [JUHeader("Collision Detection Mode Settings")]
        public bool IgnoreRootColliders;
        public bool LockStartPosition;
        public Collider[] AllCollidersToIgnore;

        [JUHeader("FX Settings")]
        public string[] TagsToDamage = { "Untagged", "Skin", "Player", "Enemy" };
        public AudioClip[] SwingSounds;
        public SurfaceAudiosWithFX[] HitParticlesList;
        public AudioSource HitSoundsAudioSource;

        public bool CanHit { get; private set; }
        public bool IsColliding { get; private set; }
        public Rigidbody Rigidbody { get; private set; }

        public Damager()
        {
            CanHit = true;

            Damage = 20;
            HitMinTime = 0.5f;
            DisableOnStart = true;
            ShowHitMarker = false;

            RaycastingMode = true;
            RaycastDistance = 0.9f;
            RaycastLayer = 1;

            IgnoreRootColliders = true;
            LockStartPosition = true;

            TagsToDamage = new string[] { "Untagged", "Skin", "Player", "Enemy" };
            SwingSounds = new AudioClip[0];
            HitParticlesList = new SurfaceAudiosWithFX[0];
            HitSoundsAudioSource = null;
        }

        private void Awake()
        {
            _startLocalPosition = transform.localPosition;
            _startLocalRotation = transform.localRotation;
            Rigidbody = GetComponent<Rigidbody>();

            if (transform.root)
                _characterOwner = transform.root.GetComponentInChildren<JUCharacterController>();

            if (IgnoreRootColliders)
                AddRootCollidersToIgnoreList();

            if (_characterOwner && _characterOwner.CharacterHealth != null)
                _characterOwner.CharacterHealth.OnDeath += DisableOnOwnerDeath;
        }
        private void Start()
        {
            _hasStarted = true;

            if (DisableOnStart)
                gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
            ApplyIgnoreCollisions();
            PlaySwingSound();
        }

        private void OnDisable()
        {
            _oldHit = null;
        }

        private void OnDestroy()
        {
            if (_characterOwner && _characterOwner.CharacterHealth != null)
                _characterOwner.CharacterHealth.OnDeath -= DisableOnOwnerDeath;
        }

        private void Update()
        {
            if (_characterOwner && (_characterOwner.IsDead || _characterOwner.IsRagdolled))
            {
                DisableOnOwnerDeath();
                return;
            }

            if (LockStartPosition)
            {
                transform.localPosition = _startLocalPosition;
                transform.localRotation = _startLocalRotation;
                if (Rigidbody)
                {
                    Rigidbody.linearVelocity = Vector3.zero;
                    Rigidbody.angularVelocity = Vector3.zero;
                    Rigidbody.isKinematic = false;
                }
            }

            if (RaycastingMode)
                CheckRaycastHit();
        }

        private void OnCollisionEnter(Collision collision)
        {
            Collider collider = collision.collider;
            Vector3 point = collision.contacts[0].point;
            Vector3 normal = collision.contacts[0].normal;

            if (collider is BoxCollider || collider is SphereCollider || collider is CapsuleCollider)
                point = collider.ClosestPoint(point);

            CheckCollisionHit(collision.collider, point, normal);
        }

        private void OnTriggerEnter(Collider other)
        {
            Vector3 point = transform.position;
            Vector3 normal = -transform.forward;

            if (other is BoxCollider || other is SphereCollider || other is CapsuleCollider)
                point = other.ClosestPoint(point);

            CheckCollisionHit(other, point, normal);
        }

        private void CheckCollisionHit(Collider other, Vector3 point, Vector3 normal)
        {
            if (!CanHit)
                return;

            if (other.isTrigger)
                return;

            if (AllCollidersToIgnore.Contains(other))
                return;

            if (_characterOwner && other.transform.IsChildOf(_characterOwner.transform))
                return;

            if (!TagsToDamage.Contains(other.tag))
                return;

            if (other.gameObject.layer == JULayerSettings.Character)
            {
                if (other.gameObject.GetComponentInChildren<DamageableBodyPart>() != null)
                    return;
            }

            IsColliding = true;
            DoDamage(other, point, normal, Damage, HitParticlesList, HitSoundsAudioSource);
            Invoke(nameof(DisableCollidedState), 0.1f);
            DisableDamagingForSeconds(HitMinTime);
        }

        private void CheckRaycastHit()
        {
            if (!CanHit || RaycastDistance == 0)
                return;

            var hits = Physics.RaycastAll(_lastPosition, transform.forward, RaycastDistance, RaycastLayer);
            _lastPosition = transform.position;

            var hitsCount = hits.Length;
            for (int i = 0; i < hitsCount; i++)
            {
                var hitCollider = hits[i].collider;

                // Don't apply damage on the same object multiple times.
                if (hitCollider == _oldHit)
                    continue;

                if (AllCollidersToIgnore.Contains(hitCollider))
                    continue;

                if (TagsToDamage.Contains(hitCollider.tag))
                {
                    IsColliding = true;
                    _oldHit = hitCollider;
                    DoDamage(hitCollider, hits[i].point, hits[i].normal, Damage, HitParticlesList, HitSoundsAudioSource);
                    Invoke(nameof(DisableCollidedState), 0.1f);
                    DisableDamagingForSeconds(HitMinTime);
                    break;
                }
            }

            if (hitsCount == 0)
                _oldHit = null;
        }

        private void AddRootCollidersToIgnoreList()
        {
            Collider thisCollider = GetComponent<Collider>();

            // Get all root colliders.
            var rootCollidersList = transform.root.GetComponentsInChildren<Collider>(true).ToList();
            if (thisCollider)
                rootCollidersList.Remove(thisCollider);

            // Merge root colliders into AllCollidersToIgnore list.
            var rootColliders = rootCollidersList.ToArray();
            int oldLength = AllCollidersToIgnore.Length;
            int rootLength = rootColliders.Length;

            Array.Resize(ref AllCollidersToIgnore, oldLength + rootLength);
            for (int i = 0; i < rootLength; i++)
                AllCollidersToIgnore[oldLength + i] = rootColliders[i];

            // Remove all duplicated items.
            AllCollidersToIgnore = new HashSet<Collider>(AllCollidersToIgnore).ToArray();
        }

        // Unity loses the ignore state when one of the colliders is disabled.
        private void ApplyIgnoreCollisions()
        {
            Collider thisCollider = GetComponent<Collider>();
            if (!thisCollider)
                return;

            foreach (Collider collider in AllCollidersToIgnore)
                if (collider && collider != thisCollider && collider.enabled && collider.gameObject.activeInHierarchy)
                    Physics.IgnoreCollision(collider, thisCollider, true);
        }

        // With DisableOnStart the first enable does not count as a swing.
        private void PlaySwingSound()
        {
            if (DisableOnStart == true && _hasStarted == false)
                return;

            if (HitSoundsAudioSource == null || SwingSounds.Length == 0)
                return;

            HitSoundsAudioSource.PlayOneShot(SwingSounds[UnityEngine.Random.Range(0, SwingSounds.Length)]);
        }

        private void DisableOnOwnerDeath()
        {
            gameObject.SetActive(false);
        }

        private void DisableCollidedState()
        {
            _oldHit = null;
            IsColliding = false;
        }

        private void EnableDamaging()
        {
            CanHit = true;
        }

        public void DisableDamagingForSeconds(float disabledSeconds)
        {
            if (IsInvoking(nameof(EnableDamaging)))
                return;

            CanHit = false;
            Invoke(nameof(EnableDamaging), disabledSeconds);
        }

        public void DoDamage(Collider collider, Vector3 point, Vector3 normal, float damage, SurfaceAudiosWithFX[] hitParticles, AudioSource hitAudioSource)
        {
            DamageableBodyPart bodyPart = collider.GetComponentInChildren<DamageableBodyPart>();
            float realDamage = damage;

            IHealth.DamageInfo damageInfo = new IHealth.DamageInfo
            {
                Damage = damage,
                HitDirection = normal,
                HitPosition = point,
                HitOriginPosition = transform.position,
                DamageOwner = _characterOwner ? _characterOwner.gameObject : null
            };

            if (!bodyPart)
            {
                IHealth health = collider.GetComponentInParent<IHealth>();

                if (health != null)
                {
                    health.DoDamage(damageInfo);
                    if (ShowHitMarker)
                    {
                        if (!health.IsDead && realDamage > 0 && health is MonoBehaviour healthComponent)
                        {
                            HitMarkerEffect.HitCheck(healthComponent.tag, point, realDamage);
                        }
                    }
                }
            }
            else
            {
                realDamage = bodyPart.DoDamage(damageInfo);
                if (ShowHitMarker)
                {
                    if (!bodyPart.Health.IsDead && realDamage > 0)
                        HitMarkerEffect.HitCheck(bodyPart.transform.tag, point, realDamage);
                }
            }

            //Instantiate Particle FX
            Quaternion particleRotation = Quaternion.LookRotation(normal);
            string tag = collider.tag;

            GameObject fx = SurfaceAudiosWithFX.Play(hitAudioSource, hitParticles, point, particleRotation, null, tag);

            if (fx)
                fx.transform.parent = collider.transform;
        }

        private void OnDrawGizmos()
        {
            if (RaycastingMode)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(transform.position, transform.position + (transform.forward * RaycastDistance));
            }
            else
            {
                Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, transform.lossyScale);
                Gizmos.color = new Color(1, 0, 0, 0.2f);
                Gizmos.DrawCube(Vector3.zero, Vector3.one);
                Gizmos.color = new Color(1, 1, 1, 0.25f);
                Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
            }
        }
    }

}