using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using JUTPS.DestructibleSystem;
using UnityEngine.Events;
using JU;
using JUTPS.FX;
using JUTPS.ArmorSystem;

namespace JUTPS.PhysicsScripts
{

    [AddComponentMenu("JU TPS/Physics/Explosion")]
    public class Explosion : MonoBehaviour
    {
        [Header("Explosion Settings")]
        public bool ExplodeOnAwake;
        public float ExplosionForce = 5f;
        public float ExplosionUpForce = 3f;
        public float ExplosionRadious = 5f;
        public LayerMask ExplosionLayers = ~0;

        [Header("Damage Characters")]
        public bool DamageCharacters = false;
        [UnityEngine.Serialization.FormerlySerializedAs("CharacterLayer")]
        public LayerMask DamageLayers;
        public float Damage = 100;

        public UnityEvent OnExplode;

        [Header("Extra Force By Tags")]
        public bool EnableTagExtraForce = true;
        public TagExtraForce[] ExtraForceTags;

        [System.Serializable]
        public class TagExtraForce
        {
            public string Tag;
            public float ExtraForceMultiplier = 10;
            public float ExtraUpForceMultiplier = 2;
            public TagExtraForce (string tag = "Vehicle", float forceMultiplier = 10, float forceUpMultiplier = 2)
            {
                Tag = tag;
                ExtraForceMultiplier = forceMultiplier;
                ExtraUpForceMultiplier = forceUpMultiplier;

            }
        }

        public GameObject Owner { get; set; }

        void Start()
        {
            transform.Translate(0,0.2f,0);
            if (ExplodeOnAwake) Explode(Owner);
        }
        /// <summary>
        /// Create a explosion force with settings of arguments
        /// </summary>
        public void AddExplode(float ExplosionForce, float ExplosionUpForce, float ExplosionRadious)
        {
            Vector3 explosionPos = transform.position;
            Collider[] colliders = Physics.OverlapSphere(explosionPos, ExplosionRadious, ExplosionLayers);
            foreach (Collider hit in colliders)
            {
                float totalForce = ExplosionForce;
                float totalUpForce = ExplosionUpForce;
                Rigidbody rb = hit.GetComponent<Rigidbody>();

                foreach (TagExtraForce tag in ExtraForceTags)
                {
                    if (hit.tag == tag.Tag)
                    {
                        totalForce = totalForce * tag.ExtraForceMultiplier;
                        totalUpForce = totalUpForce * tag.ExtraUpForceMultiplier;
                    }
                }

                if (rb != null)
                {
                    rb.AddExplosionForce(totalForce, explosionPos, ExplosionRadious, totalUpForce, ForceMode.Impulse);
                }
            }
        }
        /// <summary>
        /// Create a explosion force with current settings
        /// </summary>
        public void Explode(GameObject owner = null)
        {
            Invoke(nameof(doExplosionForce), 0.1f);
            //>>> Character Damaging
            if (DamageCharacters == false) return;

            Vector3 selfPosition = transform.position;
            Collider[] characters = Physics.OverlapSphere(selfPosition, ExplosionRadious, DamageLayers);
            foreach (Collider hittedCharacter in characters)
            {
                //Get character
                JUTPS.CharacterBrain.JUCharacterBrain character = hittedCharacter.GetComponent<JUTPS.CharacterBrain.JUCharacterBrain>();
                IHealth health = hittedCharacter.GetComponent<IHealth>();

                if (hittedCharacter.TryGetComponent(out DestructibleObject destructible))
                {
                    destructible.FractureThisObject();
                }

                IHealth.DamageInfo damageInfo = new IHealth.DamageInfo
                {
                    HitPosition = hittedCharacter.bounds.ClosestPoint(selfPosition),
                    HitDirection = (selfPosition - hittedCharacter.bounds.center).normalized,
                    HitOriginPosition = selfPosition,
                    DamageOwner = owner,
                };

                if (character != null)
                {
                    Debug.DrawLine(character.transform.position, selfPosition, Color.yellow, 2f, true);

                    //Check visibility
                    bool isBlocked = Physics.Linecast(selfPosition, character.HumanoidSpine.position, out RaycastHit viewHit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        && viewHit.collider.transform.IsChildOf(character.transform) == false;

                    //Avoid damage a hidden character
                    if (isBlocked == false)
                    {
                        bool wasDead = character.IsDead;
                        float damage = (int)Mathf.Lerp(Damage, Damage / 10, Vector3.Distance(character.transform.position, selfPosition) / ExplosionRadious);
                        damageInfo.Damage = damage;
                        character.TakeDamage(damageInfo);

                        if (wasDead == false) ShowHitMarker(owner, hittedCharacter, damageInfo.HitPosition, damage);
                    }
                }

                if (character == null && health != null && health is MonoBehaviour healthComponent)
                {
                    //Calculate Damage
                    bool wasDead = health.IsDead;
                    float damage = (int)Mathf.Lerp(Damage, Damage / 10, Vector3.Distance(healthComponent.transform.position, selfPosition) / ExplosionRadious);
                    damageInfo.Damage = damage;
                    health.DoDamage(damageInfo);

                    if (wasDead == false) ShowHitMarker(owner, healthComponent, damageInfo.HitPosition, damage);
                }
            }

            OnExplode.Invoke();

        }
        public void doExplosionForce()
        {
            Vector3 explosionPos = transform.position;
            Collider[] colliders = Physics.OverlapSphere(explosionPos, ExplosionRadious, ExplosionLayers);
            foreach (Collider hit in colliders)
            {
                float totalForce = ExplosionForce;
                float totalUpForce = ExplosionUpForce;
                Rigidbody rb = hit.GetComponent<Rigidbody>();

                foreach (TagExtraForce tag in ExtraForceTags)
                {
                    if (hit.tag == tag.Tag)
                    {
                        totalForce = totalForce * tag.ExtraForceMultiplier;
                        totalUpForce = totalUpForce * tag.ExtraUpForceMultiplier;
                    }
                }

                if (rb != null)
                {
                    rb.AddExplosionForce(totalForce, explosionPos, ExplosionRadious, totalUpForce, ForceMode.Impulse);
                }
            }
        }
        private void ShowHitMarker(GameObject owner, Component target, Vector3 hitPosition, float damage)
        {
            if (!owner || !owner.CompareTag("Player") || damage <= 0) return;

            DamageableBodyPart bodyPart = target.GetComponentInChildren<DamageableBodyPart>();
            HitMarkerEffect.HitCheck(bodyPart ? bodyPart.tag : target.tag, hitPosition, damage);
        }
        private void OnDrawGizmos()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, ExplosionRadious);
        }
    }

}