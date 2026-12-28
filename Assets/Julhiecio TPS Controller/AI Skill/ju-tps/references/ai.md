# JU AI

Namespaces: AI controllers, `FieldOfView` and actions in `JU.CharacterSystem.AI`; `HearSensor` in `JU.CharacterSystem.AI.HearSystem`; `Escape` and `JU_AIEscapeArea` in `JU.CharacterSystem.AI.EscapeSystem`; `JU_Ai` (NavMesh helpers) in `JU.AI`; `WaypointPath` in `JUTPS.AI`; `JUBoxArea` in `JU`; `JUPool` in `JUTPS.PoolSystem`. Scripts: `Scripts/AI/`.

## How JU AI works

- An AI is a component that inherits `JUCharacterAIBase` and sits next to a `JUCharacterController`. The controller moves and animates the character; the AI only fills `AIControlData` every frame: `MoveToDirection`, `LookToDirection`, `IsRunning`, `IsAttackPose`, `IsAttacking`.
- `JUCharacterAIBase.Awake` turns off `UseDefaultControllerInput`, so the character ignores the player inputs. Only one AI component per character (`DisallowMultipleComponent`).
- Navigation: `NavigationSettings.Mode = UseNavmesh` (default) computes paths with `NavMesh.CalculatePath` through `JU_Ai.CalculatePath` and `JU_Ai.ClosestToNavMesh`. `Simple` moves straight without NavMesh. Never add `NavMeshAgent`.
- When the AI does not move: first check the NavMesh bake (Window > AI > Navigation, or a `NavMeshSurface` from the AI Navigation package) and the agent radius, before touching code.
- On death the AI disables itself.

## Ready-made AI

| | `JU_AI_Zombie` (`JU TPS/AI/Zombie AI`) | `JU_AI_PatrolCharacter` (`JU TPS/AI/Patrol AI`) |
|---|---|---|
| Attack | Melee (punch hitboxes): `Attack.MeleeAttack.AttackDistance` 0.9, `StartRunDistance` 0.5 | Gun: `Attack.GunAttack` Min 4, Max 20, Stop 2, `Shooting.Precision` 15, `Shooting.MaxShotDistance` 100 |
| Needs | Hitboxes, `Animator Zombie Controller` for the zombie look | `JUInventory` + an unlocked gun in the right hand, `ItemToEquipOnStart` pointing to it |
| Vision | `FieldOfView.Distance` 10, `Angle` 90 | `FieldOfView.Distance` 20, `Angle` 90 |
| Losing target | `General.SearhLastTargetTime` 15 (field name is spelled this way) | `General.LoseTargetDelay` 10, `AlertMaxTime` 20, `MaxSearchTargetTime` 30 |
| Hearing | `Hear` | `HearSensor` |
| States | `ZombieState`: Patrolling, Attacking, MoveToLastTargetPosition, SearhLastTarget | `PatrolStates`: Patrol, MovingToPossibleTargetPosition, SearchingForLostTarget, Attacking; `IsAlert` |
| Extra | | `EscapeAreas` (flees from `JU_AIEscapeArea`, e.g. explosions) |

Shared fields: `OverrideTarget` (force a target collider), `Head` (auto-found), `PatrolPath` (`WaypointPath`), `PatrolArea` (`JUBoxArea`), `PatrolRandomlyIfNotHavePath`, `OnHearSoundBehavior` (SearchTarget / AttackTarget), `DamageDetector` (turns to whoever hit it), `MoveEnabled`, `AimSpeed`. Events: `OnSetTarget(GameObject)`, `OnHear(Vector3, GameObject)`. Property `CurrentTarget`.

Patrol behaviour without target: `PatrolPath` assigned → follows waypoints; else `PatrolArea` → wanders inside the box; else `PatrolRandomlyIfNotHavePath` → wanders around the spawn point.

Demo prefabs to copy settings from: `Demos/Demo Prefabs/AI/Zombie AI.prefab`, `Patrol AI.prefab`, `Patrol AI Melee.prefab`, `Patrol AI Shotgun.prefab`. They use `RagdollWhenDie` on, hitboxes, `AdvancedRagdollController` + `RagdollSoftMuscles` + `DamageableBody`, `JU_AiAlert` indicator, `JUDistanceOptimizer`. The demo prefabs use the tags `Zombie` and `Patrol`; the wizard uses `Enemy`. Both are outside the AI target tags.

## Targets

`FieldOfView` (`Enabled`, `Distance`, `Angle`, `RefreshRate`, `MaxDetections`, `TargetsLayer`, `ObstaclesLayer`, `TargetTags`).
- Default `TargetsLayer`: Character, Characters, Player, Players, Vehicle, Vehicles (only the ones that exist).
- Default `ObstaclesLayer`: Default, Wall, Walls, Obstacle, Obstacles, Terrain.
- Default `TargetTags`: Player, Players, Character, Characters, Vehicle, Vehicles, Distractable, Distractables (only existing tags).
- A target must match a layer **and** a tag, and must not be blocked by an obstacle layer.

To make AIs fight each other, give one team a tag in the other team's `TargetTags` (for example `Character`) and keep both on layer `Character`.

## Batch: "set up these models as zombies / soldiers"

Use `templates/JUBatchCharacterSetup.cs.txt` (see `character-setup.md`). Menus `Tools > JUTPS > Batch Setup > Zombie AI` and `> Patrol AI`.
- Zombie: `JUBatchPreset.Zombie` (Advanced with the movement of the demo zombie: root motion and sprint off, `Speed` 1, `RunSpeed` 3) with Zombie AI, hitboxes, ragdoll + muscles + damageable body, `RagdollWhenDie`, no inventory, no foot placement, no body lean, no vehicles; `Animator Zombie Controller` assigned.
- Patrol: same base with Patrol AI, inventory, foot placement and body lean; the gun at `PatrolWeaponPrefabPath` (default `UMP.prefab`) is added, unlocked and set in `ItemToEquipOnStart`. Change the path for another weapon (`Benelli M4`, `P226`, `SNIPER M82`, `RPG Launcher`) or a melee weapon (`Katana`, `BaseballBat`).
- Afterwards: bake the NavMesh, check that one object is tagged `Player`, and check the weapon pose in the hand. The template copies the grip of the demo weapons from `TPS Character.prefab`. Any other weapon, or a hand without finger bones, gives a warning and needs the Item Alignment tab.

Manual route for one AI: set the character up first, then wizard tab `AI NPC Setup`, enable Zombie or Patrol in the module list, `Apply AI To Character`.

Re-applying a profile with the wizard writes `ItemToEquipOnStart` back to the profile value (-1). Set it again for Patrol AI.

## Waypoints and areas

- `GameObject > JUTPS Create > AI > Create Waypoint Path`: a `WaypointPath` object with two child waypoints. Every child transform is a waypoint, in hierarchy order. `ReverseOnStart`, `ClearWaypointsAfterGettingPathPositions`, `DrawPath`. Call `RefreshWaypoints()` after adding children from code.
- `GameObject > JUTPS Create > Box Area`: a `JUBoxArea` (uses the transform scale as `Bounds`) for `PatrolArea`.
- `FollowPatrolPath.EndPathMode` (`JU_AIActionBase.EndPathModes`): Stop, Restart, InvertPath.

## Hearing and sounds

- AI hearing: `HearSensor` (`Enabled`, `SoundsToIgnore` as `JUTag[]`). Sound sources call `HearSensor.AddSoundSource(position, distance, owner, soundTag)`.
- Components: `JU_AI_SoundSource` (`SoundDistance`, `SoundTag`, `PlayOnSpawn`, `PlayOnDestroy`, `PlayOnEnable`), `JU_AI_CharacterSoundSource` on the player (walk, run, crouch distances), `JU_AI_WeaponSoundSource` on guns (`MaxSoundDistance`).
- Tags are `JUTag` assets (`Assets > Create > JU TPS > Tag Asset`). Ready ones in `Demos/Demo Prefabs/AI/`: `Character Sound.asset`, `Enemy Weapon Sound.asset`, `Explosion Escape Area.asset`.

## Custom AI

Subclass `JUCharacterAIBase`, set up actions in `Start`, build an `AIControlData` in `Update`, assign `Control`, and call `Unsetup()` on the actions in `OnDestroy`. Examples with one action each: `Demos/Demo Scenes/AI/Examples/` (Attack, Damage Detector, Escape, Field Of View Sensor, Follow Point, Follow Waypoint, Hear Sensor, Move Inside Area, Walk Random Around Point).

Actions (serializable classes, `Setup(this)` once, `Update(..., ref control)` per frame, `DrawGizmos()`): `FollowPoint`, `FollowWaypoint`, `MoveRandomAroundPoint`, `MoveRandomInsideArea`, `Attack`, `DamageDetector`, `Escape`. Speed and distance fields: `StartRunDistance` on `FollowPoint` and `MoveRandomAroundPoint`, `Run` on `FollowWaypoint` and `MoveRandomInsideArea`, `StopDistance` and `UseFirePose` on all four.

```csharp
using UnityEngine;

namespace JU.CharacterSystem.AI
{
    public class JUGuardAI : JUCharacterAIBase
    {
        public Transform Head;
        public Transform GuardPoint;
        public FieldOfView FieldOfView = new FieldOfView();
        public FollowPoint ReturnToGuardPoint = new FollowPoint();
        public Attack Attack = new Attack();

        protected override void Reset()
        {
            base.Reset();

            Head = GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
            FieldOfView.Reset();
            Attack.Reset();
        }

        protected override void Start()
        {
            base.Start();

            FieldOfView.Setup(this);
            ReturnToGuardPoint.Setup(this);
            Attack.Setup(this);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();

            ReturnToGuardPoint.Unsetup();
            Attack.Unsetup();
        }

        protected override void Update()
        {
            base.Update();
            if (Character.IsDead) return;

            UpdateControl();
        }

        private void UpdateControl()
        {
            AIControlData control = new AIControlData();
            FieldOfView.Update(Head);

            if (FieldOfView.NearestColliderInView)
            {
                Attack.Update(FieldOfView.NearestColliderInView.gameObject, ref control);
            }
            else if (GuardPoint)
            {
                ReturnToGuardPoint.Update(GuardPoint.position, ref control);
            }

            Control = control;
        }
    }
}
```

`Update` signatures:

| Class | Call |
|---|---|
| `FieldOfView` | `Update(Transform pivot)`: use the head, a pivot on the feet is blocked by the ground. Results in `NearestColliderInView`, `CollidersInView`, `IsOnView(collider)` |
| `Attack` | `Update(GameObject target, ref AIControlData control)` |
| `FollowPoint` | `Update(Vector3 destination, ref AIControlData control)` |
| `FollowWaypoint` | `Update(WaypointPath path, ref AIControlData control)` |
| `MoveRandomAroundPoint` | `Update(Vector3 center, ref AIControlData control)` |
| `MoveRandomInsideArea` | `Update(JUBoxArea area, ref AIControlData control)` |
| `DamageDetector`, `Escape` | `Update(ref AIControlData control)` |
| `HearSensor` | No `Update`. `Setup(this)`, then listen to the `OnHear` event |

- `Reset()` of `FieldOfView` and `Attack` fills layers and tags, and only runs in the editor. A component added at runtime has empty masks: spawn a prefab instead.
- Give the action `Update` calls a fresh `AIControlData` every frame. Fields left empty mean stand still.
- To react to a sound or a hit, copy how `JU_AI_PatrolCharacter.cs` uses `HearSensor` and `DamageDetector`.
- To add behaviour to the ready AIs, listen to their events (`OnSetTarget`, `OnHear`) from another component before writing a new AI.

## Spawning AI at runtime

Instantiate a ready AI prefab (or one saved by the batch template) on the NavMesh. For many AIs use `JUPool.Get(prefab, position, rotation, out GameObject spawned)` and `JUPool.Release(spawned)`. Health resets with `JUHealth.ResetHealth()`.

Vehicle AI is in `vehicles.md`.
