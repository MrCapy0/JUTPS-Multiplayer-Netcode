using System.Collections.Generic;
using UnityEngine;

namespace JUTPS.WeaponSystem
{
    // Implement it in the root of anything that holds a weapon: turrets, drones, custom characters.
    public interface IWeaponHolder
    {
        GameObject gameObject { get; }

        bool IsAiming { get; }

        // Colliders that the bullets of the weapon pass through.
        IEnumerable<Collider> HitBoxes { get; }

        void CameraRecoil(float force);
    }
}
