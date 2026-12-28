using System.Collections.Generic;
using UnityEngine;
using JUTPS;
using JUTPS.VehicleSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(JUVehicle))]
public class JURagdollImpactDetector : MonoBehaviour
{
    [Header("Detection")]
    // Horizontal speed lost in a single physics step.
    public float VelocityChangeThreshold = 12;

    // Speed the collision impulse takes from the vehicle.
    public float CollisionImpactThreshold = 8;

    public float ImpactCooldown = 0.5f;

    [Header("Driver")]
    public bool RagdollDriverOnImpact = true;

    // Time to start detecting impacts after entering the vehicle.
    public float DelayAfterDriverEnter = 1;

    [Header("Driver Body Collision")]
    public bool UseDriverBodyCollision = true;

    // Leave empty to use Default, Terrain, Walls and the vehicle layers.
    public LayerMask DriverCollisionLayers;

    // Slower touches do not throw the driver off.
    public float DriverCollisionMinSpeed = 1;

    [Header("Steep Angle")]
    public bool UseSteepAngleCheck = true;

    // Angle between the vehicle up and the world up.
    [Range(0, 180)] public float SteepAngle = 60;

    // Above this speed the vehicle can ride steep surfaces.
    public float SteepAngleMaxSpeed = 5;
    public float SteepAngleTime = 0.3f;

    private JUVehicle Vehicle;
    private JUVehicleWheelieAbility Wheelie;
    private IVehicleDriver LastDriver;
    private float LastHorizontalSpeed;
    private float LastImpactTime;
    private float DriverEnterTimer;

    private float SteepAngleTimer;
    private bool WasUprightWithDriver;

    private readonly List<Collider> DriverBodyColliders = new List<Collider>();
    private readonly Collider[] TouchedColliders = new Collider[32];

    private bool CanDetectImpact => RagdollDriverOnImpact && Vehicle.IsOn && Vehicle.VehicleDriver != null && DriverEnterTimer <= 0 && Time.time >= LastImpactTime + ImpactCooldown;

    private bool IsOnSteepAngle => Vector3.Angle(transform.up, Vector3.up) > SteepAngle;

    private bool IsDoingWheelie => Wheelie && Wheelie.isActiveAndEnabled && Wheelie.IsRotatingVehicle;

    private void Awake()
    {
        Vehicle = GetComponent<JUVehicle>();
        Wheelie = GetComponent<JUVehicleWheelieAbility>();

        if (DriverCollisionLayers == 0) DriverCollisionLayers = LayerMask.GetMask("Default", "Terrain", "Walls", "VehicleMeshCollider", "Vehicle");
    }

    private void FixedUpdate()
    {
        DriverChangeCheck();
        VelocityChangeCheck();
        SteepAngleCheck();
    }

    private void Update()
    {
        DriverBodyCollisionCheck();
    }

    private void OnCollisionEnter(Collision collision)
    {
        CollisionImpactCheck(collision);
    }

    private void DriverChangeCheck()
    {
        if (Vehicle.VehicleDriver != LastDriver)
        {
            LastDriver = Vehicle.VehicleDriver;
            DriverEnterTimer = DelayAfterDriverEnter;
            SteepAngleTimer = 0;
            WasUprightWithDriver = false;
            UpdateDriverBodyColliders();
        }

        if (DriverEnterTimer > 0)
        {
            DriverEnterTimer -= Time.fixedDeltaTime;
        }
    }

    private void VelocityChangeCheck()
    {
        float horizontalSpeed = Vector3.ProjectOnPlane(Vehicle.RigidBody.linearVelocity, Vector3.up).magnitude;
        float speedLoss = LastHorizontalSpeed - horizontalSpeed;
        LastHorizontalSpeed = horizontalSpeed;

        if (!CanDetectImpact) return;

        if (speedLoss > VelocityChangeThreshold)
        {
            RagdollDriver();
        }
    }

    private void CollisionImpactCheck(Collision collision)
    {
        if (!CanDetectImpact) return;

        if (collision.impulse.magnitude / Vehicle.RigidBody.mass > CollisionImpactThreshold)
        {
            RagdollDriver();
        }
    }

    #region DRIVER BODY COLLISION
    private void UpdateDriverBodyColliders()
    {
        DriverBodyColliders.Clear();

        if (LastDriver == null) return;

        foreach (Collider bodyCollider in LastDriver.BodyColliders)
        {
            if (!bodyCollider || bodyCollider.isTrigger) continue;

            DriverBodyColliders.Add(bodyCollider);
        }
    }

    private void DriverBodyCollisionCheck()
    {
        if (!UseDriverBodyCollision || !CanDetectImpact || !WasUprightWithDriver) return;

        foreach (Collider bodyCollider in DriverBodyColliders)
        {
            if (!bodyCollider || !bodyCollider.enabled || !bodyCollider.gameObject.activeInHierarchy) continue;

            if (IsBodyColliderHit(bodyCollider))
            {
                RagdollDriver();
                return;
            }
        }
    }

    private bool IsBodyColliderHit(Collider bodyCollider)
    {
        Bounds bounds = bodyCollider.bounds;
        float radius = Mathf.Min(bounds.extents.x, bounds.extents.y, bounds.extents.z);
        Vector3 bodyVelocity = Vehicle.RigidBody.GetPointVelocity(bounds.center);

        // The collider bounds are only updated on physics steps, the sweep covers the distance between two updates.
        Vector3 sweepEnd = bounds.center + bodyVelocity * (Time.deltaTime + Time.fixedDeltaTime);
        int touchedCount = Physics.OverlapCapsuleNonAlloc(bounds.center, sweepEnd, radius, TouchedColliders, DriverCollisionLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < touchedCount; i++)
        {
            Collider touchedCollider = TouchedColliders[i];
            if (touchedCollider.transform.IsChildOf(Vehicle.transform) || touchedCollider.transform.IsChildOf(Vehicle.VehicleDriver.transform)) continue;

            Vector3 relativeVelocity = bodyVelocity;
            if (touchedCollider.attachedRigidbody) relativeVelocity -= touchedCollider.attachedRigidbody.GetPointVelocity(bounds.center);

            if (relativeVelocity.magnitude >= DriverCollisionMinSpeed) return true;
        }

        return false;
    }
    #endregion

    #region STEEP ANGLE
    private void SteepAngleCheck()
    {
        if (Vehicle.VehicleDriver == null) return;

        if (!IsOnSteepAngle)
        {
            WasUprightWithDriver = true;
            SteepAngleTimer = 0;
            return;
        }

        bool isTooSlow = Vehicle.RigidBody.linearVelocity.magnitude < SteepAngleMaxSpeed;

        if (!UseSteepAngleCheck || !WasUprightWithDriver || !isTooSlow || IsDoingWheelie || !CanDetectImpact)
        {
            SteepAngleTimer = 0;
            return;
        }

        SteepAngleTimer += Time.fixedDeltaTime;

        if (SteepAngleTimer >= SteepAngleTime)
        {
            SteepAngleTimer = 0;
            RagdollDriver();
        }
    }
    #endregion

    private void RagdollDriver()
    {
        LastImpactTime = Time.time;
        Vehicle.RagdollDriver();
    }
}
