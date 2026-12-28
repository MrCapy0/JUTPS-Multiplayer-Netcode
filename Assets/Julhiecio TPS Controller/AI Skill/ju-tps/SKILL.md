---
name: ju-tps
description: Set up and extend JU TPS 3 (Julhiecio TPS Controller), the Unity third person shooter framework. Use when the project has an "Assets/Julhiecio TPS Controller" folder or the user mentions JU TPS, JUTPS, JUCharacterController, a JU setup wizard or profile, JU AI, zombie AI, patrol AI or JU vehicles. Typical requests - "set up this character", "set up these 10 characters with my saved profile", "turn these models into JU zombies", "enemies that shoot / patrol waypoints", "turn this model into a gun or sword", "align the weapon", "reload animation", "ragdoll or hitboxes", "playable scene with camera and UI", "make this car or motorcycle drivable", "motorcycle suspension", "wheelie", "pick up items", "save and load", "respawn", "custom JU AI", "why does my JU character not move". Also in Portuguese and Spanish, like "faça setup desse personagem com o JU TPS", "configure esses zumbis", "transforme esse modelo em arma", "configurar personaje con JU TPS".
---

# JU TPS 3

JU TPS 3 lives in `Assets/Julhiecio TPS Controller`. It is a humanoid shooter framework for Unity 2022.3 LTS and Unity 6 (URP by default): character controller, inventory (guns, melee, throwables, armor), Zombie and Patrol AI, cars, motorcycles and bicycles, cover, ragdoll, save/load, mobile controls. Inputs use the Input System package.

Three setup wizards do most of the editor work, and every one of them has a public C# API: characters, items and vehicles. Prefer them over adding components one by one.

## How to act inside Unity

You cannot click the Unity UI. Use the first route that is available:

1. **A tool that runs C# in the Unity Editor is connected** (a Unity MCP server or similar): run the editor code from the templates and reference files directly, then read the Console and the scene to check the result.
2. **No Unity tool**: write an editor script under `Assets/Editor/JU AI Tools/` (outside the JU TPS folder), then tell the user exactly what to select and which menu to click, and ask for the Console output or the result dialog.
3. **One character, item or vehicle, and the user prefers doing it by hand**: give the wizard steps from the matching reference file.

Before the first change, look at what is there: the selected objects or the scene hierarchy, the rig type of the models, and saved profiles (`t:JUCharacterSetupProfile`, `t:JUItemSetupProfile`, `t:JUVehicleSetupProfile`). When a name or signature in these files does not match the project, the project is right: the user may have another JU TPS version.

Never say something works in Play Mode unless you or the user ran it. Say what was done, what was only written, and what is left to test.

Never edit the scripts inside `Assets/Julhiecio TPS Controller` to complete a setup request. Integrate from the outside. Never rename serialized fields of JU scripts: it wipes values saved in scenes and prefabs.

## Rules that break setups when ignored

- **Humanoid only.** The model's rig must be Animation Type = Humanoid with a valid Avatar. Check with `JUItemProfileUtility.IsHumanoid(animator)`.
- **One player.** The player is the object tagged `Player` (layer `Character`, index 9). Camera, HUD, inventory UI and respawn find it through `JUGameManager.PlayerController`, which is `FindWithTag("Player")`. Quick setup tags every new character `Player`, so after a batch keep the tag only on the controlled one.
- **AI characters** use tag `Enemy` (set by the wizard) and layer `Character`. AI vision only targets the tags `Player`, `Character`, `Vehicle` and `Distractable`, so AIs tagged `Enemy` never attack each other.
- **Items live on the character.** Every weapon or item a character can ever use is already a child of the character: holdable items under the hand bone, armor and backpacks under body bones. Each has `Unlocked` true or false. Picking up an item in the world only unlocks the copy on the character with the same `ItemName`. To give the player a new weapon, the weapon prefab must be added to the character first.
- **AI navigation is code driven.** JU AI paths come from `NavMesh` queries. Never add `NavMeshAgent`. A baked NavMesh is required.
- **An item placed on a hand by code has no grip pose.** Item prefabs do not store it, so a gun added to the hand bone points about 80 degrees to the side. Align every item after adding it: `JUBatchCharacterSetup.AlignItemToHand(character, item)` for the demo items, the Item Alignment tab for the others.
- **Ragdoll first, hitboxes after.** Unity's Ragdoll Builder deletes every active collider under the bones, including the ones of hitboxes and held items. The JU wizard protects only the hitboxes, the template protects both.
- **Some setup functions act on the current selection.** `JUTPSQuickSetup.SetupHitBoxes`, `AddZombieAI`, `AddPatrolAI` and the Weapon Aim Rotation Center creation read `Selection.activeGameObject`. Set it before calling them.
- **Never run quick setup twice.** `JUTPSQuickSetup.SetupCharacterController` on an object that already has `JUCharacterController` adds a second one. For existing JU characters, apply a profile instead.
- **Tags and layers.** JU TPS expects its own tags and layers (Character 9, Bones 15, Item, Walls, Vehicle, Terrain...). If `LayerMask.NameToLayer("Character")` is -1, the package's ProjectSettings were not imported: tell the user before setting anything up.
- **Version compatibility.** When code must find objects, use `#if UNITY_2022_2_OR_NEWER` with `FindAnyObjectByType` / `FindObjectsByType(FindObjectsSortMode.None)` and `#else` with `FindObjectOfType` / `FindObjectsOfType`. Do not use `FindFirstObjectByType`.

## What the user asks and where to look

| Request | What to do | Read |
|---|---|---|
| "set up this character", "make this model playable" | Wizard steps, or the batch template with one character | `references/character-setup.md` |
| "set up these N characters with the Advanced / Simple / TopDown / Sidescroller profile" | Batch template, preset menu | `references/character-setup.md` |
| "... with my saved profile", "with profile X" | Find the `.asset` (`t:JUCharacterSetupProfile`), batch template with `SavedProfilePath` | `references/character-setup.md` |
| "turn these models into zombies", "add the JU zombie AI" | Batch template, `Zombie AI` menu, then NavMesh | `references/ai.md` |
| "enemies that shoot", "soldiers that patrol", "guards on waypoints" | Batch template, `Patrol AI` menu, weapon, waypoint path | `references/ai.md` |
| "my own AI behaviour", "AI that follows / flees / guards" | Subclass `JUCharacterAIBase` with JU AI actions | `references/ai.md` |
| "add a gun / katana / grenade / armor", "align the weapon", "pickup items", "ammo" | Item workflow | `references/items-and-inventory.md` |
| "ammo in the inventory", "ammo boxes", "keep the bullets on reload" | Ammo items and reload mode | `references/items-and-inventory.md` |
| "use my own inventory", "connect another inventory system" | Subclass `JUInventoryBridge` | `references/items-and-inventory.md` |
| "turn this model into a weapon", "set up these 20 swords" | Item Setup Wizard, Batch Setup tab, or its API | `references/items-and-inventory.md` |
| "reload animation", "magazine in the hand", "sword trail" | Reload and trail sections | `references/items-and-inventory.md` |
| "playable scene", "camera", "HUD", "mobile controls", "inputs" | Scene workflow | `references/scene-and-systems.md` |
| "car", "motorcycle", "drive", "suspension", "wheelie", "nitro", "vehicle AI" | Vehicle Setup Wizard, or its API | `references/vehicles.md` |
| health, damage, death, respawn, save/load, cover, doors, interaction, pooling, addons | System notes | `references/scene-and-systems.md` |
| "it does not move / shoot / follow / attack" | "When something does not work" below, then the "Common failures" table of the matching file | |

When the user does not name a profile, use **Advanced** for players and the AI menus for NPCs, and say which one you used.

## Setting up characters (short version)

1. Find the targets: objects in the open scene, or model/prefab assets. Instance assets into the scene before setup.
2. Check each one is humanoid. A model with a Generic rig can be switched to Humanoid in its importer (the template does it and reports it).
3. Choose the profile: a preset (`JUWizardPresets`), a saved `JUCharacterSetupProfile` asset, or the shipped `Default Advanced Third Person Profile 1.asset`.
4. Copy `templates/JUBatchCharacterSetup.cs.txt` to `Assets/Editor/JU AI Tools/JUBatchCharacterSetup.cs`. Fill `SavedProfilePath` or `PrefabsFolder` if needed.
5. The user selects the characters (Hierarchy or Project) and clicks `Tools > JUTPS > Batch Setup > ...`. With an editor tool, call `JUBatchCharacterSetup.Setup(characters, profile, aiType)` directly.
6. Verify with the checklist below and report what changed.

The template mirrors the wizard's "Setup Character" button. It also builds the ragdoll without opening Unity's Ragdoll Wizard, loads profile items, assigns the zombie animator and gives Patrol AI a weapon. An existing JU character is not set up again: it gets the profile values, plus the hitboxes and ragdoll it is missing. A preset writes its default values over tuned ones, so ask before running it on a character the user already adjusted.

## Checklist after a setup

- Root has `JUCharacterController`, `Rigidbody` (85 kg, rotation frozen), `CapsuleCollider` with `NoSlip`, `ResizableCapsuleCollider`, `JUHealth`, `AudioSource`, `JUInteractionSystem`.
- Animator Controller is `AnimatorTPS Controller` (zombies: `Animator Zombie Controller`).
- A child named `Item Wield Rotation Center` has `WeaponAimRotationCenter`, and `JUCharacterController.PivotItemRotation` points to it.
- Player: tag `Player`, layer `Character`, `Inputs` = `Player Character Inputs.asset` (sidescroller: `Player Sidescroller Character Inputs.asset`). AI: tag `Enemy`, a `JU_AI_Zombie` or `JU_AI_PatrolCharacter` component.
- Ragdoll enabled: the hips bone has a `Rigidbody`, ragdoll bones are on layer `Bones`.
- Every `HitBox` child still has its `BoxCollider`. The held gun points forward along the hand, not to the side.
- Scene: a Game Manager, a camera controller prefab, a HUD prefab, a baked NavMesh when there is AI.
- In Play Mode the Console has no errors.

## When something does not work

Ask for the Console output first. Then check in this order, before changing any JU script:

1. **Console errors at import**: Input System package missing, or tags and layers not imported.
2. **Nothing responds to input**: Active Input Handling is not "Input System Package" or "Both", `Inputs` is empty, `UseDefaultControllerInput` is off, or an AI component is on the player (it turns the inputs off).
3. **Camera or HUD ignores the player**: zero or several objects tagged `Player`.
4. **AI stands still**: no NavMesh under its feet, or an old bake. **AI ignores the player**: the player's tag or layer is not in `FieldOfView`, or a wall layer blocks the view.
5. **AI attacks but the target loses no health**: the gun is not aligned in the hand, or the hitboxes lost their colliders to Unity's Ragdoll Wizard.
6. **Item missing in the hand**: it is locked, not a child of the hand, or `SetupItems()` did not run after adding it.
7. **Pink materials**: the project does not use URP.

## Things not to do

- Do not add `NavMeshAgent`, `CharacterController` or a second `Rigidbody` to JU characters.
- Do not put a `.cs` file that uses `UnityEditor` outside an `Editor` folder or `#if UNITY_EDITOR`.
- Do not tag NPCs `Player`. Do not create a plain Camera for the player: use the camera prefabs.
- Do not move or rename files inside the JU TPS folder: setup code loads assets by fixed paths.
- Do not add features, options or safety checks the user did not ask for. Suggest them in the chat.

## Key paths

| Asset | Path (inside `Assets/Julhiecio TPS Controller/`) |
|---|---|
| Character Setup Wizard | menu `Window > JUTPS Tools > Character Setup Wizard` |
| Item Setup Wizard | menu `Window > JUTPS Tools > Item Setup Wizard` |
| Vehicle Setup Wizard | menu `Window > JUTPS Tools > Vehicle Setup Wizard` |
| Quick create menus | menu `GameObject > JUTPS Create` (Game Manager, Quick Scene Setup, Camera, AI, Cover Trigger, Quick Setup) |
| Player animator | `Animations/Animator/AnimatorTPS Controller.controller` |
| Zombie animator | `Animations/Animator/Animator Zombie Controller.controller` |
| Player inputs | `Input Controls/Player Character Inputs.asset` (sidescroller: `Player Sidescroller Character Inputs.asset`) |
| Default profile | `Editor/Editor Scripts/Window/JU Character Setup Wizard/Default Profiles/Default Advanced Third Person Profile 1.asset` |
| Default vehicle profiles | `Editor/Editor Scripts/Window/JU Vehicle Setup Wizard/Vehicle Default Profiles/` (Car, Motorcycle) |
| Camera prefabs | `Prefabs/Game/Camera Prefabs/` (ThirdPerson, FirstPerson, TopDown, Sidescroller) |
| HUD prefabs | `Prefabs/Game/UI Interfaces/JUTPS Default User Interface.prefab` (+ TopDown, Sidescroller, Pause, Settings) |
| Mobile rigs | `Prefabs/UI/Mobile Rig/Mobile Rig TPS.prefab`, `Mobile Rig Sidescroller.prefab` |
| Ready characters | `Demos/Demo Prefabs/Character Prefabs/` (TPS Character, FPS Character, Top Down, 2D Sidescroller) |
| Ready AI | `Demos/Demo Prefabs/AI/` (Zombie AI, Patrol AI, Patrol AI Melee, Patrol AI Shotgun) |
| Items | `Demos/Demo Prefabs/Items/` (Weapons/Guns, Melee Weapons, Throwable, Armor, General) |
| Vehicles | `Demos/Demo Prefabs/Vehicles/` (Car, Motorcycle, Bike, NinJU Super Bike, AI/Car AI, AI/Motorcycle AI) |
| Hitbox prefab | `Resources/HitBox.prefab` |
| Demo scenes | `Demos/Demo Scenes/` (ThirdPerson Shooter, Top Down, Sidescroller, FPS, Cover, Vehicle AI, Save Load, AI/Examples...) |

## Reference files

- `references/character-setup.md`: wizard tabs, profiles, presets, module list, editor API, batch details, ragdoll and hitboxes.
- `references/ai.md`: Zombie and Patrol AI, sensors, actions, waypoints, custom AI.
- `references/items-and-inventory.md`: item model, Item Setup Wizard and batch, weapons, melee, throwables, armor, pickups, alignment, reload animation, sword trail.
- `references/vehicles.md`: Vehicle Setup Wizard and API, drivable cars and motorcycles, driver IK, visual suspension, abilities, vehicle AI.
- `references/scene-and-systems.md`: playable scene, camera, HUD, inputs, mobile, health and damage, interaction, cover, save/load, respawn, pooling, addons.
- `templates/JUBatchCharacterSetup.cs.txt`: editor script for batch setup (players, presets, saved profiles, Zombie AI, Patrol AI).
