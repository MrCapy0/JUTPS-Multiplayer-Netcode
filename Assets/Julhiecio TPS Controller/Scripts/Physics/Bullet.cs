using JU;
using JUTPS.ArmorSystem;
using JUTPS.FX;
using JUTPS.GameSettings;
using JUTPS.PoolSystem;
using System.Collections.Generic;
using UnityEngine;

namespace JUTPS.WeaponSystem
{

    [AddComponentMenu("JU TPS/Weapon System/Bullet")]
    [RequireComponent(typeof(Rigidbody))]
    public class Bullet : MonoBehaviour
    {
        public enum BulletMovementType
        {
            Physics,
            Calculated,
            Teleport,
        }

        private Collider _selfCollider;
        private Vector3 _startPosition;

        private GameObject Owner;
        private Vector3 OldPosition;
        private bool checkedCollision;
        private int checkedNumber = 0;
        private Rigidbody rb;

        private TrailRenderer[] Trails;
        private readonly List<Collider> IgnoredColliders = new List<Collider>();
        private BulletMovementType DefaultMovementType;
        private bool DefaultUseGravity;
        private bool IsWaitingDestroy;

        [Header("Bullet Settings")]
        public float BulletVelocity;
        public float BulletDamage = 20;
        public float DestroyTime = 0;
        // Turn it off for projectiles with scripts that only work once, like the timed explosion of the rocket.
        public bool UsePool = true;
        public bool HightPrecisionCollisionDetection = true;
        public bool ImpactAddForce = true;
        [Header("Ricochet")]
        public bool Ricochet = false;
        public float RicochetAngle = 45;
        public int MaxRicochets = 1;
        [HideInInspector] public int RicochetsCount;



        [Header("Physics: It is calculated by physics")]
        [Header("Calculated: Follow a path between two points")]
        [Header("Teleport: It is teleported to the hit point.")]
        public BulletMovementType MovementType;

        [HideInInspector] public Vector3 FinalPoint;  //It's the camera raycast hit position
        [HideInInspector] public Vector3 FinalPointNormal;

        private string CollidedGameObjectTag;

        public SurfaceFX[] ImpactFX;

        private void Awake()
        {
            _selfCollider = GetComponent<Collider>();
            rb = GetComponent<Rigidbody>();
            Trails = GetComponentsInChildren<TrailRenderer>();

            DefaultMovementType = MovementType;
            DefaultUseGravity = rb.useGravity;
        }
        private void OnEnable()
        {
            checkedCollision = false;
            checkedNumber = 0;
            IsWaitingDestroy = false;
        }
        void Start()
        {
            Launch();
        }
        void FixedUpdate()
        {
            if (IsWaitingDestroy)
            {
                JUPool.Release(gameObject);
                return;
            }

            if (MovementType == BulletMovementType.Teleport) return;

            // >>> Check Collision
            if (HightPrecisionCollisionDetection)
            {
                CheckCollisionDetection();
            }

            // >>> Calculated/Translation Movement
            if (MovementType == BulletMovementType.Calculated && FinalPoint != Vector3.zero)
            {
                MoveToFinalPoint();
            }
            else if (MovementType == BulletMovementType.Calculated)
            {
                MovePhysically();
            }

            // >>> Physically Movement
            if (MovementType == BulletMovementType.Physics)
            {
                MovePhysically();
            }


            if (transform.position == FinalPoint && MovementType != BulletMovementType.Physics)
            {
                MovementType = BulletMovementType.Physics;
            }

        }

        /// <summary>
        /// Put a bullet reused from the pool back to the prefab state. Call it before setting the owner and the final point.
        /// </summary>
        public void ResetBullet()
        {
            foreach (Collider ignoredCollider in IgnoredColliders)
            {
                if (ignoredCollider != null)
                {
                    Physics.IgnoreCollision(_selfCollider, ignoredCollider, false);
                }
            }
            IgnoredColliders.Clear();

            MovementType = DefaultMovementType;
            RicochetsCount = 0;
            FinalPoint = Vector3.zero;
            FinalPointNormal = Vector3.zero;
        }

        /// <summary>
        /// Start the bullet movement. New bullets do it on Start, bullets reused from the pool need this call.
        /// </summary>
        public void Launch()
        {
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            if (IsDestinationAHead() == false && MovementType != BulletMovementType.Physics) MovementType = BulletMovementType.Physics;

            //If movement is physic type
            if (MovementType == BulletMovementType.Physics)
            {
                rb.useGravity = DefaultUseGravity;
                rb.linearVelocity = transform.forward * BulletVelocity;
            }
            else
            {
                rb.useGravity = false;
                rb.linearVelocity = Vector3.zero;
            }

            rb.angularVelocity = Vector3.zero;

            _startPosition = transform.position;
            OldPosition = transform.position;

            foreach (TrailRenderer trail in Trails)
            {
                trail.Clear();
            }

            //If movement is teleport type
            if (MovementType == BulletMovementType.Teleport && FinalPoint != Vector3.zero)
            {
                transform.position = FinalPoint;
            }
        }

        private void MovePhysically()
        {
            rb.linearVelocity = transform.forward * BulletVelocity;
        }
        private void MoveForward()
        {
            transform.Translate(0, 0, BulletVelocity * Time.deltaTime);
        }
        private void MoveToFinalPoint()
        {
            transform.position = Vector3.MoveTowards(transform.position, FinalPoint, BulletVelocity * Time.deltaTime);
        }


        private void CheckCollisionDetection()
        {
            if (checkedCollision) return;

            if (Physics.Linecast(transform.position, OldPosition, out RaycastHit hit))
            {
                FinalPoint = hit.point;
                FinalPointNormal = hit.normal;
                transform.position = hit.point;
                MovementType = BulletMovementType.Calculated;
                checkedNumber += 1;
            }
            if (checkedNumber > 3) checkedCollision = true;

            OldPosition = transform.position;
        }

        void OnCollisionEnter(Collision col)
        {
            if (col.gameObject.tag != "Bullet")
            {
                float RealDamage = BulletDamage;

                IHealth.DamageInfo damageInfo = new IHealth.DamageInfo
                {
                    Damage = BulletDamage,
                    HitDirection = -transform.forward,
                    HitPosition = transform.position,
                    HitOriginPosition = _startPosition,
                    DamageOwner = Owner
                };

                //Check Character and Bones Layers
                if (col.gameObject.layer == JULayerSettings.Bones || col.gameObject.layer == JULayerSettings.Character)
                {
                    // >>> Ignore Owner Sliping Capsule
                    if (col.gameObject.TryGetComponent(out JUTPS.PhysicsScripts.JUSlipCapsule slipCapsule))
                    {
                        if (slipCapsule.defaultCapsuleCollider.gameObject == Owner.gameObject)
                        {
                            IgnoreCollider(slipCapsule.slipCapsule);
                            return;
                        }
                    }

                    // If there are bones and damageable parts -> ignore primary capsule collider
                    if (col.gameObject.layer == JULayerSettings.Character && col.gameObject.GetComponentInChildren<DamageableBodyPart>() != null)
                    {
                        IgnoreCollider(col.collider);
                        return;
                    }
                    // >>> Character taking damage
                    if (col.gameObject.TryGetComponent(out DamageableBodyPart bodyPart))
                    {
                        //Take body part damage
                        RealDamage = bodyPart.DoDamage(damageInfo);
                    }
                    else
                    {
                        CharacterBrain.JUCharacterBrain otherCharacter = col.gameObject.GetComponentInParent<JUTPS.CharacterBrain.JUCharacterBrain>();
                        if (otherCharacter)
                        {
                            //Take Damage
                            otherCharacter.TakeDamage(damageInfo);
                        }
                        else
                        {
                            IHealth targetHealth = col.gameObject.GetComponentInParent<IHealth>();
                            if (targetHealth != null)
                            {
                                targetHealth.DoDamage(damageInfo);
                            }
                        }
                    }
                }
                else
                {
                    if (col.gameObject.TryGetComponent(out IHealth health))
                    {
                        health.DoDamage(damageInfo);
                    }
                }

                // >>> Impact Add Force
                if (ImpactAddForce)
                {
                    if (col.gameObject.TryGetComponent(out Rigidbody other))
                    {
                        other.AddForce(transform.forward * BulletVelocity * rb.mass, ForceMode.Impulse);
                    }
                }

                //Set a new final point
                if (Physics.Raycast(transform.position, transform.forward, out RaycastHit hit, 1))
                {
                    FinalPoint = hit.point;
                    FinalPointNormal = hit.normal;
                }

                //Get hitted gameobject tag
                CollidedGameObjectTag = col.gameObject.tag;

                //Instantiate hitted Surface Impact Particle
                SurfaceFX.InstantiateParticleFX(ImpactFX, col.gameObject.tag, FinalPoint, Quaternion.FromToRotation(transform.forward, FinalPointNormal) * transform.rotation, col.gameObject.transform);

                //Hit Marker
                if (GetOwner() != null && GetOwner().CompareTag("Player"))
                {
                    if (col.gameObject.layer == JULayerSettings.Bones || col.gameObject.layer == JULayerSettings.Character)
                    {
                        if (col.gameObject.GetComponentInParent<IHealth>() != null)
                        {
                                HitMarkerEffect.HitCheck(CollidedGameObjectTag, FinalPoint, RealDamage);
                        }
                    }
                    else
                    {
                        HitMarkerEffect.HitCheck(CollidedGameObjectTag, FinalPoint, RealDamage);
                    }
                }

                //Check Ricochet Angle
                if (Ricochet)
                {
                    if (Vector3.Dot(transform.forward, FinalPointNormal) < -(RicochetAngle / 360))
                    {
                        //Destroy bullet
                        DestroyBullet(DestroyTime);
                    }
                    else
                    {
                        RicochetBullet(FinalPointNormal);
                    }
                }
                else
                {
                    DestroyBullet(DestroyTime);
                }
            }
        }

        public void RicochetBullet(Vector3 WallNormal)
        {
            if (Ricochet == false || RicochetsCount > MaxRicochets)
            {
                DestroyBullet(DestroyTime);
                return;
            }
            RicochetsCount++;
            //Ricochet bullet
            MovementType = BulletMovementType.Physics;
            transform.rotation = Quaternion.FromToRotation(transform.forward, Vector3.Reflect(transform.forward, WallNormal)) * transform.rotation;
        }

        private bool IsDestinationAHead()
        {
            bool isAhead = true;

            if (FinalPoint != Vector3.zero && MovementType != BulletMovementType.Physics)
            {
                isAhead = Vector3.Dot(transform.forward, (FinalPoint - transform.position).normalized) > 0.3f;
            }

            return isAhead;
        }

        /// <summary>
        /// use this for ignore a gameobject collision, for example, player capsule collider.
        /// </summary>
        /// <param name="collider">collider to ignore</param>
        public void Ignore(Collider[] collider)
        {
            foreach (Collider col in collider)
            {
                if (col)
                {
                    IgnoreCollider(col);
                }
            }
        }

        private void IgnoreCollider(Collider collider)
        {
            Physics.IgnoreCollision(_selfCollider, collider);
            IgnoredColliders.Add(collider);
        }

        /// <summary>
        /// Set the character or gameobject that fired the bullet, some components compare the owners in some events to know whether or not to perform an action, for example the Hit Marker Component.
        /// </summary>
        /// <param name="owner">bullet owner</param>
        public void SetOwner(GameObject owner)
        {
            Owner = owner;
        }

        /// <summary>
        /// Get the character or gameobject that fired the bullet, some components compare the owners in some events to know whether or not to perform an action, for example the Hit Marker Component.
        /// </summary>
        /// <param name="owner">bullet owner</param>
        public GameObject GetOwner()
        {
            if (Owner != null)
            {
                return Owner;
            }
            else
            {
                return gameObject;
            }
        }

        public void DestroyBullet(float destroyTime = 0)
        {
            IsWaitingDestroy = destroyTime <= 0;
            JUPool.Release(gameObject, destroyTime);
        }
    }

}