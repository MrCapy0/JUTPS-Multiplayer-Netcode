using System.Collections.Generic;
using UnityEngine;

namespace JUTPS.VehicleSystem
{
    public interface IVehicleDriver
    {
        // Every MonoBehaviour already has it.
        Transform transform { get; }

        // Shows the dashboard and allows the camera shake.
        bool IsPlayer { get; }

        // Can be null.
        Camera DriverCamera { get; }

        // Colliders that throw the driver off the vehicle when they hit something.
        IEnumerable<Collider> BodyColliders { get; }

        // Called on crashes strong enough to throw the driver off.
        void FallFromVehicle();
    }
}
