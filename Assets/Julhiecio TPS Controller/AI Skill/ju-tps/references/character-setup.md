# Character setup

## Character Setup Wizard (manual route)

Menu `Window > JUTPS Tools > Character Setup Wizard`. Top fields: **Character** (a scene GameObject) and **Profile** (a `JUCharacterSetupProfile` asset, or empty for defaults). The wizard edits a working copy of the profile; changes only reach the asset with **Save Profile** or **Save as New Profile**.

| Tab | Footer button | What it does |
|---|---|---|
| Character Setup | `Setup Character` (no controller yet) / `Apply Profile To Character` (already a JU character) | Full setup, or writes the profile values onto an existing JU character |
| Setup Ragdoll | `Open Ragdoll Wizard` | Opens Unity's Ragdoll Wizard with every humanoid bone filled in; on close, ragdoll bones go to layer `Bones` |
| Item Loader | `Load Items Into Character` | Drop item prefabs into the profile, then instance them on the character at the saved bone and pose. Sets the character up first if needed |
| Item Alignment | Adjust / Edit Hand Items, then Save in Profile | Move held items in the Scene view and save their pose into the profile |
| AI NPC Setup | `Apply AI To Character` | Applies only the AI modules (Zombie or Patrol) of the profile. The character must be set up first |

Character Setup tab sections:
- **Profile Options**: Read Settings From Character, Reset To Defaults, Save Profile, Save as New Profile.
- **Load Default Presets**: Advanced, Simple, Sidescroller, TopDown.
- **Hit Box Setup**: toggle `SetupHitboxes`, or Setup Hitboxes On Character.
- **Weapon Aim Rotation Center**: Rebuild On Character from the profile.
- **Profile Settings**: every module (script) with its variables. "Edit Variables" adds or removes scripts and variables.

Manual steps for one character:
1. Select the model in the scene (Humanoid rig).
2. Open the wizard, drag it into Character, pick a Profile or click a preset.
3. Click `Setup Character`. If the profile has Ragdoll enabled, Unity's Ragdoll Wizard opens: click Create.
4. Optional: Item Loader tab, `Load Items Into Character`.

The old one-click menus still exist under `GameObject > JUTPS Create > Quick Setup > JU Character` (Advanced TPS Controller, Simple TPS Controller, 2.5D Sidescroller Controller, TopDown Controller) and `... > Quick Setup > Add` (Setup Character Hit Boxes, Add Zombie AI Behaviour Model, Add Patrol AI Behaviour Model). They act on the selected object and show a message window.

## Presets

All presets set `Speed` 3 and enable `JUFootstep`.

| Preset | RotationSpeed | StoppingSpeed | RootMotion | Foot Placement, Body Lean, Ragdoll + Muscles | Inventory, Interaction, Drive Vehicles + Driving Animation | Mouse / stick aim scripts | Sidescroller locomotion |
|---|---|---|---|---|---|---|---|
| Advanced | 3 | 4 | on | on | on | off | off |
| Simple | 6 | 3 | off | off | off | off | off |
| Sidescroller | 6 | 3 | off | off | off | on (2D aim) | on |
| TopDown | 3 | 4 | on | on | on | on | off |

Simple and Sidescroller disable `JUInventory`, so those characters cannot hold weapons until the inventory is enabled.

## Profile data model (`JUTPSEditor.JUCharacterSetupProfile`, ScriptableObject)

Create menu: `Assets > Create > JU TPS > Character Setup Profile`. Find saved ones with `AssetDatabase.FindAssets("t:JUCharacterSetupProfile")`.

- `bool SetupHitboxes`: add the 4 hitbox damagers (lower arms and lower legs) from `Resources/HitBox.prefab`.
- `List<JUComponentModule> Modules`: one entry per script.
  - `ComponentTypeName` (full name, e.g. `JUTPS.JUCharacterController`), `Category` (Character or AI), `Enabled`, `IsLocked` (the controller module is locked on), `CharacterTag` (AI modules: `Enemy`).
  - `Properties`: `JUPropertyOverride` list with `PropertyPath` (serialized path, nested with dots), `Type` and the value field (`BoolValue`, `IntValue` for int/enum index/LayerMask, `FloatValue`, `StringValue`, `VectorValue`, `ColorValue`, `ObjectValue`, `StringListValue`).
- `List<JUItemEntry> Items`: `Prefab`, `ItemName`, `IsHoldable`, `IsLeftHandItem`, `UseCharacterRoot`, `ParentBone` (HumanBodyBones), local position, rotation and scale.
- `JUAimRotationCenterData AimRotationCenter`: saved Weapon Aim Rotation Center hierarchy (`HasData`, nodes, weapon positions, rotation limits).

Profile methods: `ResetToDefaults()`, `FindModule(type)`, `IsModuleEnabled(type)`, `SetModuleEnabled(type, enabled)` (ignored on locked modules), `GetFloat/GetBool/SetFloat/SetBool(type, propertyPath, ...)`, `UpdateDefaultVariables()` (merges variables added to the scripts since the profile was saved), `AddMissingDefaultModules(category)`.

## Modules (`JUTPSEditor.JUModuleCatalog` constants)

| Constant | Component | Default |
|---|---|---|
| `CharacterControllerType` | `JUTPS.JUCharacterController` | on, locked |
| `InventoryType` | `JUTPS.InventorySystem.JUInventory` | on |
| `InteractionSystemType` | `JUTPS.InteractionSystem.JUInteractionSystem` | off |
| `DriveVehiclesType` | `JUTPS.ActionScripts.DriveVehicles` | off |
| `DrivingAnimationType` | `JUTPS.FX.ProceduralDrivingAnimation` | off |
| `FootPlacementType` | `JUTPS.JUFootPlacement` | on |
| `FootstepType` | `JUTPS.FX.JUFootstep` | on |
| `BodyLeanType` | `JUTPS.FX.BodyLeanInert` | off |
| `FallDamageType` | `JUTPS.ActionScripts.FallDamage` | off |
| `CoverControllerType` | `JUTPS.CoverSystem.JUCoverController` | off |
| `RagdollType` | `JUTPS.PhysicsScripts.AdvancedRagdollController` | off |
| `RagdollMusclesType` | `JUTPS.PhysicsScripts.RagdollSoftMuscles` | off |
| `ResizableCapsuleType` | `JUTPS.PhysicsScripts.ResizableCapsuleCollider` | off (quick setup always adds it) |
| `SlipCapsuleType` | `JUTPS.PhysicsScripts.JUSlipCapsule` | off |
| `DamageableBodyType` | `JUTPS.ArmorSystem.DamageableBody` | off |
| `LookAtIKType` | `JUTPS.ActionScripts.JULookAtIK` | off |
| `SidescrollerLocomotionType` | `JUTPS.ActionScripts.SidescrollerLocomotion` | off |
| `AimOnMousePositionType` | `JUTPS.ActionScripts.AimOnMousePosition` | off |
| `AimOnRightJoystickType` | `JUTPS.ActionScripts.AimOnRightJoystickDirection` | off |
| `AimControllSwitcherType` | `JUTPS.CrossPlataform.AimControllSwitcher` | off |
| `AnimationEventReceiverType` | `JUTPS.Events.JUAnimationEventReceiver` | off |
| `ZombieAIType` | `JU.CharacterSystem.AI.JU_AI_Zombie` | off, AI category |
| `PatrolAIType` | `JU.CharacterSystem.AI.JU_AI_PatrolCharacter` | off, AI category |

Useful controller property paths: `Speed`, `WalkSpeed`, `RunSpeed`, `CrouchSpeed`, `JumpForce`, `RotationSpeed`, `StoppingSpeed`, `RootMotion`, `LocomotionMode` (enum: Free, AwaysInFireMode, JuTpsClassic), `AimMode`, `ItemToEquipOnStart`, `AllowBareHands`, `RagdollWhenDie`, `UseDefaultControllerInput`, `EnableRoll`, `EnableProne`, `EnablePunchAttacks`, `EnableShot`, `EnableAim`, `SprintingSkill`, `WhatIsGround`, `PhysicalDamage`, `PhysicalDamageIgnoreTags`.

## What "Setup Character" does, in order

This is `JUCharacterSetupWizard.ExecuteSetup` (private). The batch template repeats it with public APIs.

1. `Selection.activeGameObject = character`.
2. `JUTPSQuickSetup.SetupCharacterController(character, moveSpeed, rotationSpeed, stoppingSpeed, curvedMovement, lerpRotation, useRootMotion, addFootplacer, addFootstep, addDrivingAnimation, addBodyLean, addRagdoller, addInventory)`:
   - adds `CapsuleCollider` (height 1.7, radius 0.4, center y 0.85, material `Resources/NoSlip`), `ResizableCapsuleCollider`, `Rigidbody` (mass 85, continuous, rotation frozen), `JUInteractionSystem`, `JUCharacterController`, optional FX scripts, optional `JUInventory`, `AudioSource`, `JUHealth`;
   - assigns `AnimatorTPS Controller` and `Player Character Inputs.asset`;
   - sets tag `Player` and layer 9;
   - creates the `Item Wield Rotation Center` child (`WeaponAimRotationCenter` with 6 hand position references) and links it to `PivotItemRotation`;
   - opens a small "Successful character setup" message window.
3. If `profile.SetupHitboxes`: `JUTPSQuickSetup.SetupHitBoxes()`.
4. Adds the enabled AI component (Zombie or Patrol) when missing.
5. `JUCharacterProfileSerializer.ApplyProfile(character, profile)`: adds every enabled module that is missing, writes every property through `SerializedObject`, removes other AI controllers, sets the AI tag. Returns a `JUProfileReport` (`Warnings`, counts).
6. Links `AimControllSwitcher.MouseLooker` and `JoystickLooker` when present.
7. `JUAimRotationCenterUtility.Rebuild(character, profile.AimRotationCenter, warnings)` when the profile has one.
8. If Ragdoll is enabled: `JURagdollWizardUtility.Open(character, warnings)` opens Unity's Ragdoll Wizard (needs a click). The hitboxes are turned off while that window is open and come back when it closes. The template builds the ragdoll without the window.

"Apply Profile To Character" (character already has `JUCharacterController`) runs steps 4 to 6 only. `ApplyProfile(character, profile, JUModuleCategory.AI)` applies only AI modules.

## Editor API (namespace `JUTPSEditor`, all inside the `JUTPS` assembly, `#if UNITY_EDITOR`)

The `JUTPS.asmdef` is auto-referenced, so scripts in `Assets/Editor` can use these classes. If the user's editor scripts live in their own asmdef, add `JUTPS` to its references.

| Call | Use |
|---|---|
| `JUTPSQuickSetup.SetupCharacterController(...)` | Base setup. Never on an object that already has `JUCharacterController` |
| `JUTPSQuickSetup.SetupHitBoxes()` | Hitboxes on `Selection.gameObjects[0]` |
| `JUWizardPresets.ApplyAdvanced/ApplySimple/ApplySidescroller/ApplyTopDown(profile)` | Presets |
| `JUCharacterProfileSerializer.ApplyProfile(character, profile, category = null)` | Write the profile onto a character |
| `JUCharacterProfileSerializer.CaptureProfile(character, profile)` | Read component values into a profile |
| `JUCharacterProfileSerializer.HasComponent(character, typeName)`, `ResolveComponentType(typeName)` | Helpers |
| `JUItemProfileUtility.IsHumanoid(animator)` | Humanoid check |
| `JUItemProfileUtility.CaptureItems(character, warnings)` | Read items (prefab instances only) into `List<JUItemEntry>` |
| `JUItemProfileUtility.LoadItems(character, profile, rootItemNames, warnings)` | Instance profile items on the character |
| `JUItemProfileUtility.InstantiateItemOnCharacter(character, prefab, warnings)` | Add one item prefab to the right or left hand, without a grip pose |
| `JUBatchCharacterSetup.AlignItemToHand(character, item)` | From the template. Copies the grip of a demo item to this character. Returns false when there is none to copy |
| `JUAimRotationCenterUtility.Capture/Rebuild(character, data, warnings)` | Save or rebuild the Weapon Aim Rotation Center |
| `JURagdollWizardUtility.HasRagdoll(character)`, `Open(character, warnings)` | Ragdoll check, open Unity's wizard |

Save a profile from code: `AssetDatabase.CreateAsset(Object.Instantiate(profile), "Assets/.../My Profile.asset")`, then `AssetDatabase.SaveAssets()`.

To capture a profile from a finished character (like "Read Settings From Character"): create a profile with `ResetToDefaults()`, then `profile.Items = JUItemProfileUtility.CaptureItems(...)`, `JUAimRotationCenterUtility.Capture(character, profile.AimRotationCenter, warnings)`, `JUCharacterProfileSerializer.CaptureProfile(character, profile)`.

## Batch setup with the template

`templates/JUBatchCharacterSetup.cs.txt` goes to `Assets/Editor/JU AI Tools/JUBatchCharacterSetup.cs` (rename to `.cs`). Menus under `Tools > JUTPS > Batch Setup`:

| Menu | Profile |
|---|---|
| Advanced Preset / Simple Preset / Top Down Preset / Sidescroller Preset | Fresh profile + preset |
| Saved Profile | `SavedProfilePath`, or a file picker when empty. The asset is copied and never modified |
| Zombie AI | Zombie preset (Advanced with slower movement) + Zombie AI, hitboxes, ragdoll on death, no inventory, zombie animator |
| Patrol AI | Advanced + Patrol AI, hitboxes, ragdoll on death, inventory, a weapon from `PatrolWeaponPrefabPath` equipped on start |

Behaviour:
- Selected Hierarchy objects are set up in place. Selected Project models or prefabs are instanced in a row at the origin first. Models with a Generic rig are switched to Humanoid (reported).
- Existing JU characters get the profile applied instead of a second setup, plus the hitboxes and ragdoll they are missing. Applying a profile never removes the scripts that are disabled in it.
- Profile items are loaded on every character.
- `PrefabsFolder` not empty: each character is saved as a prefab there.
- One undo step for the whole batch. A dialog lists results and warnings.
- From another script or an editor tool: `JUBatchCharacterSetup.Setup(List<GameObject> characters, JUCharacterSetupProfile profile, JUBatchAIType aiType)` with `CreatePresetProfile(preset)` or `LoadSavedProfile(path)`.

For a different combination (for example a saved profile + Zombie AI), call `Setup` with `LoadSavedProfile(path)` and `JUBatchAIType.Zombie`. `Setup` changes the profile it receives, so never pass the asset itself. Do not edit the JU scripts.

## Ragdoll and hitboxes

- Ragdoll = Unity ragdoll colliders and joints on the bones (layer `Bones`) + `AdvancedRagdollController` on the root (+ optional `RagdollSoftMuscles`). `RagdollWhenDie` on the controller makes the character fall as ragdoll on death.
- `DamageableBody` uses the ragdoll colliders on layer 15 (`Bones`) to apply head, torso, arm and leg damage multipliers. It needs a ragdoll.
- Hitboxes are `Damager` objects with a `BoxCollider` on the lower arms and legs, used by punches and kicks. AI characters need them for melee.
- Create the ragdoll before the items. Unity's Ragdoll Builder deletes every active collider under the bones. `JURagdollWizardUtility.Open` protects the hitboxes, but not the colliders of held guns. The template protects both. In JU TPS versions without the `HideHitboxes` method in `JURagdollWizardUtility`, the hitboxes lose their colliders too: delete the `HitBox` children and click `Setup Hitboxes On Character` again.

## Common failures

| Symptom | Cause |
|---|---|
| "Humanoid Character Required" | Rig is Generic or the Avatar is invalid |
| Character has two `JUCharacterController` | Quick setup ran on an existing JU character |
| Camera does not follow, HUD empty | No object tagged `Player`, or several |
| Weapons float or point wrong | The item has no saved pose, or one made for another rig: use `AlignItemToHand` or the Item Alignment tab |
| A zombie runs absurdly fast and circles the player | Root motion and sprint are on with the zombie animator. Use `JUBatchPreset.Zombie`, or turn `RootMotion`, `SprintingSkill` and `SprintOnRunButton` off |
| Punches and zombie attacks deal no damage | The `HitBox` children have no `BoxCollider`: an older wizard or Unity's own Ragdoll Wizard created the ragdoll after them |
| An AI aims wrong only when the camera does not see it | Animator Culling Mode does not update the bones off screen. Use `Always Animate` on the armed AIs that need it |
| In a `-batchmode` test nobody holds the start item | `ItemToEquipOnStart` waits for the end of the frame, which never comes in batch mode. Test in a normal Editor, or call `SwitchToItem` |
| AI stands still | No baked NavMesh, or `MoveEnabled` off |
| The player does not answer the inputs | An AI component is on the character, `UseDefaultControllerInput` off or `Inputs` empty |
| No menu under `Tools > JUTPS` | The template was not copied, still ends in `.txt`, or the project has compile errors |
| Profile variable "could not be applied" warning | The variable no longer exists in the script. `UpdateDefaultVariables()` cleans it |
