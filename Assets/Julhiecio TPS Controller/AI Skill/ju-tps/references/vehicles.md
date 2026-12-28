# Vehicles

Namespaces: `JUTPS.VehicleSystem` (controllers, abilities, suspension, `JUVehicleCharacterIK`), `JUTPS.InteractionSystem.Interactables` (`JUVehicleInteractable`), `JUTPS.ActionScripts` (`DriveVehicles`), `JUTPS.AI` (`VehicleAI`, `WaypointPath`). `JURagdollImpactDetector` has no namespace. Scripts: `Scripts/Physics/Vehicle Physics/`, `Scripts/Libraries/Vehicle System Libs/`.

## Which route

| Request | Route |
|---|---|
| "add a car to the scene" | Drop a prefab from `Demos/Demo Prefabs/Vehicles/` (`Car`, `Motorcycle`, `Bike`, `NinJU Super Bike`) |
| "make this car / bike model drivable" | Vehicle Setup Wizard, or the editor API below |
| "make an NPC car that drives around" | `Demos/Demo Prefabs/Vehicles/AI/` (`Car AI`, `Motorcycle AI`), or the wizard's AI tab |
| "the fork / swingarm does not follow the wheel" | Visual suspension section |
| "wheelie", "nitro", "jump", "skidmarks" | Abilities section |

The driver needs `JUInteractionSystem` + `DriveVehicles` (+ `ProceduralDrivingAnimation` for hands and feet). The Advanced and TopDown presets enable them, Simple and Sidescroller do not.

## Vehicle Setup Wizard

Menu `Window > JUTPS Tools > Vehicle Setup Wizard`. Top fields: **Vehicle** (scene object) and **Profile** (`Assets > Create > JU TPS > Vehicle Setup Profile`). Shipped profiles: `Car Vehicle Profile.asset`, `Motorcycle Vehicle Profile.asset`.

| Tab | Footer button | What it does |
|---|---|---|
| Vehicle Setup | `Setup Vehicle` / `Apply Profile To Vehicle` | Everything: body, wheels, controller, steering pivot, suspension, driver points, enabled abilities and AI |
| Wheels | `Generate Wheel Colliders` | Wheel list, axles, wheel collider settings, front wheel in the handlebar, visual suspension |
| Driver IK | `Apply Driver IK To Vehicle` | Seat, hand and foot targets, steering pivot |
| Abilities | `Apply Abilities To Vehicle` | Nitro, wheelie, tail strike, jump, air rotation, pedals, skidmarks |
| AI Vehicle Setup | `Apply AI To Vehicle` | Adds `VehicleAI`, turns the engine on and `UsePlayerInputs` off |

Manual steps:
1. Put the model in the scene with the front facing the blue axis (+Z). Every wheel must be a separate mesh.
2. Assign it to **Vehicle** and pick the **Vehicle Type**: Car (also trucks, karts), Motorcycle, Bicycle, Hover (no wheels).
3. Vehicle Setup tab: `Detect Parts By Name` (handlebar or steering wheel, pedals, tail, fork, swingarm). Assign by hand what it does not find.
4. Wheels tab: `Detect Wheels By Name`, or select the wheel meshes and use Use Selected Objects. Check the axle and side of each one, and the radius.
5. `Setup Vehicle`. If it asks to unpack the prefab, accept: wheels, handlebar and fork need new pivots, and parts inside a prefab instance cannot be moved.
6. Driver IK tab: move the seat, hands and feet in the Scene view, then `Save in Profile`.

`Remove Disabled Scripts` deletes the scripts that are off in the profile. Leave it off unless the user wants to strip the vehicle.

Names are detected in English, Portuguese, Spanish and a few other languages (`Wheel_FL`, `Roda Traseira`, `Rueda Delantera`). If detection finds nothing, rename the parts or assign them; do not guess the paths.

## Editor API (`JUTPSEditor`)

```csharp
public static JUProfileReport SetupVehicle(GameObject vehicle, JUVehicleType vehicleType)
{
    JUVehicleSetupProfile profile = ScriptableObject.CreateInstance<JUVehicleSetupProfile>();
    profile.ResetToDefaults(vehicleType);

    foreach (Transform child in vehicle.GetComponentsInChildren<Transform>(true))
    {
        if (!PrefabUtility.IsOutermostPrefabInstanceRoot(child.gameObject)) continue;

        PrefabUtility.UnpackPrefabInstance(child.gameObject, PrefabUnpackMode.Completely, InteractionMode.UserAction);
    }

    List<string> warnings = new List<string>();
    JUVehicleWheelUtility.DetectWheels(vehicle, profile, warnings);
    JUVehicleStructureUtility.DetectParts(vehicle, profile);

    if (JUVehicleWheelUtility.TryDetectRadius(vehicle, profile, out float wheelRadius))
    {
        profile.WheelColliders.Radius = wheelRadius;
    }

    JUVehicleParts parts = new JUVehicleParts(vehicle, profile);
    warnings.AddRange(JUVehicleSetupValidation.FindProblems(parts, profile));

    if (profile.HasWheels && profile.Wheels.Count == 0)
    {
        JUProfileReport failedReport = new JUProfileReport();
        failedReport.Warnings.AddRange(warnings);
        return failedReport;
    }

    if (profile.HasWheels && !parts.SteeringWheel)
    {
        profile.FindModule(JUVehicleModuleCatalog.SteerWheelType).Enabled = false;
    }

    JUProfileReport report = JUVehicleProfileSerializer.SetupVehicle(vehicle, profile, isRemovingDisabledScripts: false);
    report.Warnings.InsertRange(0, warnings);

    return report;
}
```

Rules this code follows:

- **No wheels found: stop.** Setting the vehicle up anyway gives a car without wheel colliders. List the child objects, find the wheel meshes, and call `UseSelectedWheels`.
- **No steering wheel or handlebar found: turn `JUVehicleSteerWheel` off.** With an empty `SteeringWheel` it throws an exception every frame in Play Mode.
- **"The wheel names say the front is where the detection found the rear"**: the model faces -Z. Put it inside an empty parent, turn the child 180 degrees, and set up the parent.
- Report the remaining `Warnings` to the user: they name the wheels or parts that were not found.

Scripts that a new profile turns on:

| Type | On by default |
|---|---|
| Car | `CarController`, `JUVehicleInteractable`, `JUVehicleEngineSound`, `JUVehicleSteerWheel`, `JUHealth`, `JUVehicleCharacterIK`, `JUSkidmarkSystem` |
| Motorcycle | `MotorcycleController`, `JUVehicleInteractable`, `JUVehicleEngineSound`, `JUVehicleSteerWheel`, `JURagdollImpactDetector`, `JUVehicleCharacterIK`, `JUSkidmarkSystem` |
| Bicycle | The same as Motorcycle, plus `BikePedal` |
| Hover | `CustomGenericVehicle`, `JUVehicleInteractable`, `JUVehicleCharacterIK` |

Nitro, wheelie, tail strike, jump, air rotation and the vehicle AI are off: enable them only when the user asks.

| Call | Use |
|---|---|
| `JUVehicleWheelUtility.UseSelectedWheels(vehicle, profile, transforms, warnings)` | Wheels chosen by hand |
| `JUVehicleProfileSerializer.GenerateWheelColliders(vehicle, profile)` | Only the wheel colliders |
| `JUVehicleProfileSerializer.ApplyCategory(vehicle, profile, category, isRemovingDisabledScripts)` | Only `JUModuleCategory.VehicleDriver`, `VehicleAbility` or `VehicleAI` |
| `JUVehicleProfileSerializer.SetupVisualSuspension(vehicle, profile)` | Only the visual suspension |
| `JUVehicleProfileSerializer.CaptureVehicle(vehicle, profile)` | Read a finished vehicle into a profile |
| `profile.FindModule(JUVehicleModuleCatalog.WheelieType).Enabled = true` | Turn a script on before the setup |

`JUVehicleModuleCatalog` has a constant for each script: `NitroType`, `AirRotationType`, `JumpType`, `WheelieType`, `TailStrikeType`, `BikePedalType`, `SkidmarkType`, `WheelColliderHelperType`, `VehicleAIType`, `RandomDestinationType`, `EngineSoundType`, `SteerWheelType`, `HealthType`, `RagdollImpactDetectorType`, `SaveLoadType`.

## Components

- Base `JUVehicle`: `IsOn`, `ControlsEnabled`, `UsePlayerInputs`, `Driver`, `ForwardSpeed`, `IsGrounded`, `RagdollDriver()`.
- `JUWheeledVehicle`: engine settings `MaxForwardSpeed`, `MaxRearSpeed`, `TorqueForce`, `BrakeForce`, `AccelerationCurve`, `CenterOfMass`.
- `CarController`: `WheelAxles` (each axle with left and right `WheelCollider` + mesh, `ThrottleInfluence`, `BrakeInfluence`, `MaxSteerAngle`), `OverturnCheck`.
- `MotorcycleController`: `FrontWheel`, `BackWheel`, `Inclination`, `EnableLooping` with `LoopTag`.
- `CustomGenericVehicle`: hover vehicle, and the shortest example of a custom `JUVehicle`.
- `JUVehicleInteractable`: enter and exit by interaction, with speed limits in `EnterExitVehicle`.
- `JUVehicleCharacterIK`: `InverseKinematicTargetPositions` (seat, hands, feet), lean and look weights, foot placement when stopped.
- `JUVehicleEngineSound`, `JUVehicleSteerWheel`, `JURagdollImpactDetector` (drops the driver on a crash).

From code: `DriveVehicles.DriveVehicle(vehicle, vehicleCharacterIK, immediately)`, `ExitVehicle()`, events `OnEnterVehicle` and `OnExitVehicle`, `JUCharacterController.IsDriving`.

## Visual suspension

`VisualSuspensionController` (`JU TPS/Vehicle System/Motorcycle Visual Suspension`) moves the fork, swingarm and wheel meshes to match the `WheelCollider`. It is only visual: ride height and stiffness stay in the wheel collider.

- One component per suspension part: the front fork and the swingarm.
- `ForkAxisReference` + `ForkAxisDirection`: the line the wheel travels along. `WheelVisual`: the wheel mesh. `WheelColliderSource`: its collider.
- `PartMode`: `StretchToWheel` (fork that stretches), `FollowWheel` (lower fork that slides), `LookAtOnly` (swingarm that only turns), `None` (only the wheel moves).
- `LookAtOnly` works without `ForkAxisReference`. In the other modes the component disables itself when `ForkAxisReference` or `WheelVisual` is empty.
- Limits: `EnableWheelTravelLimit` with `MaxCompression` and `MaxExtension`.
- Call `CaptureRestPose()` after moving the parts from code.

In the wizard: Wheels tab, assign **Front Fork** and **Swingarm**, check the result with **Suspension Preview** (-1 extended, 1 compressed), then `Setup Visual Suspension`. The fork goes inside the handlebar pivot so it turns with the steering.

## Abilities

| Component | Needs | Notes |
|---|---|---|
| `JUVehicleNitro` | wheeled vehicle | `Settings`, `UseDefaultControls`, `UseNitro()`, `AddNitro(amount)` |
| `JUVehicleWheelieAbility` | `InputAsset`, `RearWheel` | Two wheels only. Starts with the nitro input + throttle. `MaxWheelieAngle`, `PointOfNoReturnAngle` (past it the bike tips back), `RagdollAngle` (driver falls), `VisualPivot` for the extra visual angle |
| `JUVehicleTailStrike` | a child object with a `Collider` at the tail, under the vehicle | Scrape effect and wobble when the tail hits the ground. A hit above `CrashImpactSpeed` ragdolls the driver |
| `JUVehicleAirRotation` | wheeled vehicle | Rotates in the air: `Force`, axes `X`, `Y`, `Z` |
| `VehicleJump` | wheeled vehicle | `JumpForce`, `Jump(force)` |
| `BikePedal` | `Bike`, pedals and foot targets | Bicycle only |
| `JUSkidmarkSystem`, `JUWheelColliderHelper` | on the wheel colliders | The wizard adds one per wheel |

Nitro and wheelie share the nitro input. With both on, the bike accelerates and lifts together: that is the intended behaviour.

## Vehicle AI

- `VehicleAI` (`JU TPS/AI/Vehicle AI`) on a car or motorcycle. With `EnablePathfinding` it goes to `Destination` (`SetVehicleDestination(position)`) over the NavMesh; without it, it follows a `WaypointPath`. `OnEndPath` (Stop, ReversePath, RestartPath), `FrontCheck`, events `OnStartPath`, `OnFollowing`, `OnEnded`.
- `VehicleAIRandomDestination` keeps choosing new destinations.
- The vehicle must have `IsOn` true and `UsePlayerInputs` false. The wizard sets both; do it by hand when the component is added from code.
- Demo: `Demos/Demo Scenes/Vehicle AI Demo`.

## Common failures

| Symptom | Cause |
|---|---|
| The player cannot enter | No `JUInteractionSystem` or `DriveVehicles` on the character, no `JUVehicleInteractable` on the vehicle, or the interaction area is outside the vehicle |
| The player enters but the vehicle does not move | `UsePlayerInputs` off (AI was applied), `PlayerInputs` empty, or the wheels are not touching the ground |
| The vehicle drives itself | `VehicleAI` is on it |
| Wheels spin around the wrong axis or away from the car | The wheel mesh pivot is wrong. Unpack the prefab and run the setup again so it creates pivots |
| The vehicle flips easily | `CenterOfMass` too high, or the wheel radius does not match the mesh |
| `UnassignedReferenceException` in `JUVehicleSteerWheel` | `SteeringWheel` is empty. Assign the handlebar or steering wheel, or remove the script |
| Hands miss the handlebar when steering | The hand targets are not inside the steering pivot: Driver IK tab, create the pivot and save |
| The wheelie never starts | `InputAsset` or `RearWheel` empty, or `UsePlayerInputs` off |
