using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using JUTPS.ItemSystem;
using JUTPSEditor.JUHeader;

namespace JUTPS.WeaponSystem
{

    [AddComponentMenu("JU TPS/Weapon System/Grenade")]
    public class Granade : ThrowableItem
    {

        [JUHeader("Grenade Settings")]
        public GameObject ExplosionPrefab;
        public float TimeToExplode;
        public float TimeToDestroyExplosionPrefab = 5;
        private float currentTimeToExplode;

        public GameObject Thrower { get; private set; }

        public override GameObject ThrowThis(float forceToThrow, float ThrowUpForce, Vector3 positionToThrow, Vector3 directionToThrow, float angularForce = 0)
        {
            GameObject thrower = Owner;
            GameObject throwedGranade = base.ThrowThis(forceToThrow, ThrowUpForce, positionToThrow, directionToThrow, angularForce);

            if (throwedGranade && throwedGranade.TryGetComponent(out Granade granade))
            {
                granade.Thrower = thrower;
            }

            return throwedGranade;
        }

        public override void Update()
        {
            base.Update();

            if (IsThrowed == true)
            {
                //Timer
                currentTimeToExplode += Time.deltaTime;
                if (currentTimeToExplode >= TimeToExplode)
                {
                    if (ExplosionPrefab != null)
                    {
                        //Spawn a explosion Prefab
                        GameObject explosion = Instantiate(ExplosionPrefab, transform.position, Quaternion.identity);

                        JUTPS.PhysicsScripts.Explosion explosionComponent = explosion.GetComponentInChildren<JUTPS.PhysicsScripts.Explosion>();

                        if (explosionComponent)
                        {
                            explosionComponent.Owner = Thrower;
                        }

                        //Destroy explosion prefab at seconds
                        Destroy(explosion, TimeToDestroyExplosionPrefab);
                    }
                    //Destroy granade imediately
                    Destroy(gameObject);
                }
            }
        }
    }

}
