# Scene and systems

## Playable scene

Minimum for a third person scene:

1. **Game Manager**: `GameObject > JUTPS Create > Game Manager` (or `Quick Scene Setup`). `JUGameManager` (`JUTPS`) exposes `JUGameManager.PlayerController`, `Instance`, `IsMobileControls`, `OnPlayerChanged`. `_simulateMobileDevice` tests mobile controls in the editor.
2. **Player**: a set up JU character, tag `Player`, layer `Character`. Or drop `Demos/Demo Prefabs/Character Prefabs/TPS Character.prefab`.
3. **Camera**: drop `Prefabs/Game/Camera Prefabs/ThirdPerson Camera Controller.prefab` (TopDown, FirstPerson and Sidescroller versions in the same folder). Remove any other `MainCamera`. The camera follows the `Player` automatically (`TargetToFollow` empty → player's spine).
4. **HUD**: drop `Prefabs/Game/UI Interfaces/JUTPS Default User Interface.prefab` (or the TopDown / Sidescroller versions). Optional `JUTPS Pause Screen.prefab`, `JUTPS Settings Screen.prefab`. The HUD includes crosshair, health bar, item info, damage indicator, interact messages and the inventory screen.
5. **Ground** on layer `Default`, `Terrain` or `Walls` (the controller's `WhatIsGround`). Walls on `Walls`.
6. **AI**: a baked NavMesh.

Match the camera, HUD and preset: TPS (Advanced or Simple) → ThirdPerson camera + Default UI; TopDown preset → TopDown camera + TopDown UI; Sidescroller preset → Sidescroller camera + Sidescroller UI + `Player Sidescroller Character Inputs.asset`.

Demo scenes to compare against: `Demos/Demo Scenes/ThirdPerson Shooter Demo`, `Top Down Demo`, `Sidescroller Demo`, `Sidescroller Mobile`, `FPS Sample`, `Cover Demo`, `Gravity Switch Demo`, `Camera Switch Demo`, `Interaction System Demo`, `Save Load`, `Vehicle AI Demo`, `Menu`.

## Cameras (`JUTPS.CameraSystems`)

`TPSCameraController` (`JU TPS/Cameras/JU Third Person Camera Controller`): `InputAsset`, `characterTarget`, camera states `NormalCameraState`, `FireModeCameraState`, `AimModeCameraState`, `DrivingVehicleCameraState`, `DeadPlayerCameraState`, auto rotation, aiming sway. Also `FPSCameraController`, `TDCameraController`, `JUCameraSwitch` (switch between cameras), `CameraStateTrigger` (`GameObject > JUTPS Create > Camera > Create Camera State Trigger`), `JUCameraAimAssistent` / `JUIgnoreAimAssist`.

## Inputs

- The `JUTPS` assembly references `Unity.InputSystem`: the Input System package must be installed and Player Settings > Active Input Handling set to "Input System Package" or "Both".
- `JUPlayerCharacterInputAsset` (ScriptableObject) holds `InputAction`s (move, look, jump, run, punch, melee, shot, aim, reload, ...). Default: `Input Controls/Player Character Inputs.asset`. Vehicles: `Advanced Vehicle Input.asset`, `Classic Vehicle Input.asset` (`Assets > Create > JU TPS > Vehicles > ...`).
- `JUCharacterController.UseDefaultControllerInput` on = reads its `Inputs` asset. Off = drive it from code: `_Move(horizontal, vertical, running)`, `_Jump()`, `_Crouch()`, `_Prone()`, `_Roll()`, `_DoPunch()`, `DefaultUseOfAllItems(...)`, `ControllerInputs(moveAxis:, shotInput:, ...)`, `LookAtPosition`, `FiringMode`.
- Mobile: `Prefabs/UI/Mobile Rig/Mobile Rig TPS.prefab` or `Mobile Rig Sidescroller.prefab` (`MobileRig`, `JUJoystickVirtual`, `JUButtonVirtual`, `JUTouchfield`). `JUActiveOnMobile` shows objects only on mobile.

## Health and damage

- `JUHealth` (`JU`, sealed, implements `IHealth`): `Health`, `MaxHealth`, `NormalizedHealth`, `Protection`, `IsInvencible`, `HealthRegeneration` (`Delay`, `Speed`). Methods `DoDamage(float)` / `DoDamage(IHealth.DamageInfo)`, `AddHealth(...)`, `SetHealth`, `SetMaxHealth`, `ResetHealth()`, `Kill()`, `SubscribeOnBeforeDamaged`. Events `OnDamaged`, `OnDeath`, `OnHealthAdded`, `OnResetHealth`, static `IHealth.OnAnyDamaged` (only in Unity 6000.3 or newer).
- Damage anything with health: `GetComponentInParent<IHealth>()?.DoDamage(new IHealth.DamageInfo { Damage = 20, HitPosition = point, HitDirection = direction, DamageOwner = gameObject })`.
- Character: `JUCharacterController.TakeDamage(...)`, `KillCharacter()`, `IsDead`, `RagdollWhenDie`, physical damage from impacts (`PhysicalDamage`, `PhysicalDamageStartAt`, `PhysicalDamageIgnoreTags`), events in `Events` (`OnDeath`, `OnRessurect`, `OnJump`, `OnRoll`, ...).
- Damage sources: `Bullet` (`BulletDamage`, ricochet, `SetOwner`), `Damager` (`Damage`, `TagsToDamage`, raycasting mode; melee and hitboxes), `Explosion` (`JUTPS.PhysicsScripts`), `JUDamageTrigger`, `FallDamage`, `DestructibleObject`.
- Body multipliers: `DamageableBody` + `DamageableBodyPart` (needs ragdoll colliders on layer `Bones`). Armor: `Armor` items.
- UI: `UIHealhBar`, `BloodScreen`, `HitMarkerEffect`, `JU_UIStandardDamageIndicator`.

Vehicles are in `vehicles.md`.

## Interaction (`JUTPS.InteractionSystem`)

`JUInteractionSystem` on the character finds the nearest `JUInteractable` (`FindInteractables.Layer`, `CheckRange`, `AutoCheck`) and interacts with the interact input. Interactables: `JUGeneralInteractable` (UnityEvents), `JUVehicleInteractable`, `JUSimpleDoor`. Custom: subclass `JUInteractable`, override `CanInteract` and `Interact`.

## Cover (`JUTPS.CoverSystem`)

`JUCoverController` on the character (module in the wizard). Cover spots: `GameObject > JUTPS Create > Cover Trigger` creates a `JUCoverTrigger` (box trigger, tag `CoverTrigger`, layer Ignore Raycast) placed along the wall; `IsCrouchingCover` for low walls. Demo: `Cover Demo`.

## Save and load

- Core: `JUSaveLoad` (static): `Save()`, `Load()`, `DeleteAllSaves()`, `SetGlobalValue/GetGlobalValue`, `SetSceneValue/GetSceneValue`, events `Saved`, `Loaded`. File at `SaveFilePath`.
- `JUSaveLoadManager.SaveOnFile()` asks every registered component to save, then writes the file.
- Components (`JU TPS/Save Load/...`): `JUSaveLoadCharacter`, `JUSaveLoadHealth`, `JUSaveLoadWeapon`, `JUSaveLoadMeleeWeapon`, `JUSaveLoadThrowableItem`, `JUSaveLoadArmor`, `JUSaveLoadItem`, `JUSaveLoadInventorySlotUI`, `JUSaveLoadWheeledVehicle`, `JUSaveLoadTransform`, `JUSaveLoadDestroyedObject`. Each has `SaveLoadMode` (scene or global data). Triggers: `JUSavePointTrigger`, `JUAutoSave` (`TimeToSave`).
- Custom data: inherit `JUSaveLoadComponent` and override `Save()` / `Load()`, or implement `ISave` / `ILoad`.
- Menu `Window > JU TPS > Save Load > Delete All Saves`. Demo: `Save Load Demo`.

## Respawn and levels

`JURespawnController` (`JUTPS`): `RespawnDelay`, static `RespawnPlayer()`, `ResetLevel()`. `LevelLoader`, `SimpleLevelTransition`, `QuitApplication`, `JUPauseGame`.

## Other systems

- Foot placement: `JUFootPlacement` (`JU Foot Placement/`). Footsteps: `JUFootstep` with surface tags `Grass`, `Stone`, `Tiles`, `Water`.
- Ragdoll: `AdvancedRagdollController` (`TimeToGetUp`, `BlendSpeed`), `RagdollSoftMuscles`, `JURagdollImpactDetector`.
- Gravity: `JUGravitySwitcher`, `GravityBox`, `GravitySphere`.
- Object pooling: `JUPool` (`JUTPS.PoolSystem`): `JUPool.Get(prefab, position, rotation, out GameObject spawned)`, `JUPool.Release(spawned)` / `Release(spawned, time)`.
- Optimization: `JUDistanceOptimizer`, `PixelQualityScale`, `JUAnimatorStepScheduler`.
- Settings menu: `JUGameSettings`, `JU_UISettings`, `JUApplyCameraSettings`, `JUApplyAudioVolumeSettings`.
- Addons: `Window > JU TPS > Addons Installer` imports Dash (`JUDashSkill`), Double Jump (`JUCharacterDoubleJump`) and Zipline (`JUZipline`, `JUZiplineSkill`) into `Assets/JUTPS Addons/`. Check that the folder exists before using these classes. The user's own packages show in the window with an addon profile (`Assets > Create > JU TPS > Addon Profile`).
- Tools: `JUIconGenerator` (item icons), `FractureTool`, `JUBonePoseEditor`, `JUGizmoDrawer`.
- Help: `Window > JU TPS > Help > Open Documentation` (online docs), `Open OFFLINE Documentation` (PDF in the asset root).
