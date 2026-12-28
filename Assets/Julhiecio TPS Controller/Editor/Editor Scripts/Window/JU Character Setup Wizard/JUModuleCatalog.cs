#if UNITY_EDITOR

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    public static class JUModuleCatalog
    {
        public const string CharacterControllerType = "JUTPS.JUCharacterController";
        public const string InventoryType = "JUTPS.InventorySystem.JUInventory";
        public const string InteractionSystemType = "JUTPS.InteractionSystem.JUInteractionSystem";
        public const string DriveVehiclesType = "JUTPS.ActionScripts.DriveVehicles";
        public const string DrivingAnimationType = "JUTPS.FX.ProceduralDrivingAnimation";
        public const string FootPlacementType = "JUTPS.JUFootPlacement";
        public const string FootstepType = "JUTPS.FX.JUFootstep";
        public const string BodyLeanType = "JUTPS.FX.BodyLeanInert";
        public const string FallDamageType = "JUTPS.ActionScripts.FallDamage";
        public const string CoverControllerType = "JUTPS.CoverSystem.JUCoverController";
        public const string RagdollType = "JUTPS.PhysicsScripts.AdvancedRagdollController";
        public const string RagdollMusclesType = "JUTPS.PhysicsScripts.RagdollSoftMuscles";
        public const string ResizableCapsuleType = "JUTPS.PhysicsScripts.ResizableCapsuleCollider";
        public const string SlipCapsuleType = "JUTPS.PhysicsScripts.JUSlipCapsule";
        public const string DamageableBodyType = "JUTPS.ArmorSystem.DamageableBody";
        public const string LookAtIKType = "JUTPS.ActionScripts.JULookAtIK";
        public const string HandPoseType = "JUTPS.FPSAnimation.JUCharacterHandPose";
        public const string FPSAnimationType = "JUTPS.FPSAnimation.JUFPSProceduralAnimation";
        public const string SidescrollerLocomotionType = "JUTPS.ActionScripts.SidescrollerLocomotion";
        public const string AnimationEventReceiverType = "JUTPS.Events.JUAnimationEventReceiver";
        public const string AimOnMousePositionType = "JUTPS.ActionScripts.AimOnMousePosition";
        public const string AimOnRightJoystickType = "JUTPS.ActionScripts.AimOnRightJoystickDirection";
        public const string AimControllSwitcherType = "JUTPS.CrossPlataform.AimControllSwitcher";
        public const string AIBaseType = "JU.CharacterSystem.AI.JUCharacterAIBase";
        public const string ZombieAIType = "JU.CharacterSystem.AI.JU_AI_Zombie";
        public const string PatrolAIType = "JU.CharacterSystem.AI.JU_AI_PatrolCharacter";

        private static readonly Dictionary<string, string> Descriptions = new Dictionary<string, string>
        {
            { CharacterControllerType, "movement, actions and IK" },
            { InventoryType, "stores and equips items" },
            { InteractionSystemType, "finds and uses nearby interactables" },
            { DriveVehiclesType, "enter and exit vehicles" },
            { DrivingAnimationType, "procedural IK while driving" },
            { FootPlacementType, "places the feet on the ground" },
            { FootstepType, "footstep sounds and decals" },
            { BodyLeanType, "leans the body while moving" },
            { FallDamageType, "landing damage and roll" },
            { CoverControllerType, "takes cover behind walls" },
            { RagdollType, "ragdoll physics and get up" },
            { RagdollMusclesType, "muscle simulation for the ragdoll" },
            { ResizableCapsuleType, "fits the capsule to the pose" },
            { SlipCapsuleType, "slippery capsule against walls" },
            { DamageableBodyType, "damage multiplier per body part" },
            { LookAtIKType, "head follows the camera" },
            { HandPoseType, "finger poses of the items" },
            { FPSAnimationType, "first person: procedural hands with IK" },
            { SidescrollerLocomotionType, "sidescroller: locks depth, 2D input" },
            { AnimationEventReceiverType, "named animation events" },
            { AimOnMousePositionType, "top-down and sidescroller: aims at the mouse" },
            { AimOnRightJoystickType, "top-down and sidescroller: aims with the right stick" },
            { AimControllSwitcherType, "swaps mouse and stick aim by device" },
            { ZombieAIType, "melee AI that chases targets" },
            { PatrolAIType, "shooter AI that patrols and attacks" }
        };

        private const string EnemyTag = "Enemy";
        private const string PlayerInputsAssetPath = "Assets/Julhiecio TPS Controller/Input Controls/Player Character Inputs.asset";
        private const string UnarmedAnimationsPath = "Assets/Julhiecio TPS Controller/Animations/FPS Animations/Unarmed.asset";

        private static Dictionary<string, JUModuleCategory> defaultModuleCategories;

        private static readonly Dictionary<string, string> DisplayNames = new Dictionary<string, string>
        {
            { RagdollMusclesType, "JU Ragdoll Muscles Simulation" }
        };

        public static string GetDisplayName(string componentTypeName)
        {
            return DisplayNames.TryGetValue(componentTypeName, out string displayName) ? displayName : JUItemModuleCatalog.GetDisplayName(componentTypeName) ?? JUVehicleModuleCatalog.GetDisplayName(componentTypeName);
        }

        public static string GetDescription(string componentTypeName)
        {
            return Descriptions.TryGetValue(componentTypeName, out string description) ? description : JUItemModuleCatalog.GetDescription(componentTypeName) ?? JUVehicleModuleCatalog.GetDescription(componentTypeName);
        }

        public static Dictionary<string, JUModuleCategory> GetDefaultModuleCategories()
        {
            if (defaultModuleCategories != null) return defaultModuleCategories;

            defaultModuleCategories = new Dictionary<string, JUModuleCategory>();

            foreach (JUComponentModule defaultModule in CreateDefaultModules())
            {
                defaultModuleCategories[defaultModule.ComponentTypeName] = defaultModule.Category;
            }

            return defaultModuleCategories;
        }

        public static List<JUComponentModule> CreateDefaultModules()
        {
            Object playerInputs = AssetDatabase.LoadAssetAtPath<Object>(PlayerInputsAssetPath);

            return new List<JUComponentModule>
            {
                CreateCharacterControllerModule(playerInputs),

                Module(InventoryType, JUModuleCategory.Character, true,
                    Bool("Settings", "UpdateOnBodyItemsVisibility", false),
                    Bool("Settings", "DisableAllItemsOnStart", true),
                    Bool("Pick Up", "EnablePickup", true),
                    Enum("Pick Up", "PickUpMode", 0),
                    Layer("Pick Up", "ItemLayer", Mask("Item", "Default", "Walls")),
                    Float("Pick Up", "CheckerRadius", 1),
                    Float("Pick Up", "HoldTimeToPickUp", 0.1f),
                    Bool("Pick Up", "AutoEquipPickedUpItems", true),
                    Bool("Capacity", "EnableInventoryCapacityLimit", true),
                    Integer("Capacity", "InventoryColumns", 6),
                    Integer("Capacity", "InventoryRows", 8)),

                Module(InteractionSystemType, JUModuleCategory.Character, false,
                    Bool("Interaction", "InteractionEnabled", true),
                    Bool("Interaction", "UseDefaultInputs", true),
                    ObjectReference("Interaction", "Inputs", playerInputs),
                    Layer("Find Interactables", "FindInteractables.Layer", Mask("Default", "Character", "Characters", "Ignore Raycast", "Wall", "Walls", "Obstacle", "Obstacles", "Terrain", "NPC", "NPCs", "Enemy", "Enemies")),
                    Float("Find Interactables", "FindInteractables.CheckRange", 2),
                    Bool("Find Interactables", "FindInteractables.AvoidObstacles", true),
                    Bool("Find Interactables", "FindInteractables.AutoCheck", true),
                    Float("Find Interactables", "FindInteractables.AutoCheckInterval", 0.5f)),

                Module(DriveVehiclesType, JUModuleCategory.Character, false,
                    Bool("Vehicles", "ExitVehiclesEnabled", true),
                    Bool("Vehicles", "DisableCharacterOnEnter", false),
                    Float("Vehicles", "DelayToReenableAction", 0.2f),
                    Float("Vehicles", "MaxVehicleSpeedToExit", 1000),
                    Layer("Vehicles", "GroundLayer", Mask("Ground", "Default"))),

                Module(DrivingAnimationType, JUModuleCategory.Character, false,
                    Bool("Animation", "Enabled", true),
                    Bool("Animation", "EnableHandIK", true),
                    Bool("Animation", "EnableFootIK", true),
                    Bool("Animation", "EnableHeadLookAt", true),
                    Bool("Animation", "EnableHintMovement", true),
                    Bool("Animation", "FootPlacer", false),
                    Bool("Animation", "EnableLeftFootPlacer", true),
                    Bool("Animation", "EnableRightFootPlacer", true),
                    Bool("Animation", "EnableRevAnimation", true),
                    Bool("Animation", "EnableBodyInertia", true),
                    Layer("Animation", "GroundLayer", Mask("Default", "Ground", "Terrain")),
                    Bool("Spine Lean", "SpineLean", true),
                    Enum("Spine Lean", "ForwardLeanAxis", 0),
                    Enum("Spine Lean", "SidesLeanAxis", 2),
                    Bool("Spine Lean", "InvertForwardLean", false),
                    Bool("Spine Lean", "InvertSideLean", false)),

                Module(FootPlacementType, JUModuleCategory.Character, true,
                    Bool("Foot Placement", "EnableFootPlacement", true),
                    Layer("Raycast", "GroundLayers", Mask("Default", "Terrain", "Walls", "VehicleMeshCollider", "Vehicle")),
                    Float("Raycast", "RaycastMaxDistance", 2),
                    Float("Raycast", "RaycastHeight", 1),
                    Float("Feet", "FootHeight", 0.1f),
                    Float("Feet", "MaxStepHeight", 0.6f),
                    Bool("Feet", "UseDynamicFootPlacing", true),
                    Float("Feet", "FootHeightMultiplier", 0.6f),
                    Float("Feet", "SpeedInTransition", 6),
                    Float("Feet", "SpeedOutTransition", 6),
                    Float("Feet", "GlobalWeight", 1),
                    Bool("Body Placement", "EnableDynamicBodyPlacing", true),
                    Float("Body Placement", "UpAndDownForce", 10),
                    Float("Body Placement", "MaxBodyCrouchHeight", 0.65f)),

                Module(FootstepType, JUModuleCategory.Character, true,
                    Layer("Footstep", "GroundLayers", Mask("Default", "Terrain")),
                    Float("Footstep", "MinTimeToPlayAudio", 0.3f),
                    Float("Footstep", "CheckDistance", 0.2f),
                    Float("Footstep", "UpOffset", -0.07f),
                    Float("Footstep", "ForwardOffset", 0.07f),
                    Float("Footstep", "MaxFootstepDistance", 20),
                    Bool("Footstep", "InvertX", false)),

                Module(BodyLeanType, JUModuleCategory.Character, false,
                    Float("Speed", "SpeedLeanIntensity", 0.8f),
                    Float("Acceleration", "AccelerationLeanIntensity", 2),
                    Float("Acceleration", "SideLeanIntensity", 0.8f),
                    Float("Acceleration", "AccelerationThreshold", 0.5f),
                    Float("Acceleration", "AccelerationSimulationSpeed", 20),
                    Float("Brake", "BrakeLeanIntensity", 2.5f),
                    Float("Brake", "BrakeThreshold", 2),
                    Float("Brake", "BrakeFullDeceleration", 8),
                    Float("Brake", "BrakeWhileInputWeight", 0.2f),
                    Float("Brake", "BrakeSimulationSpeed", 8),
                    Bool("Input", "UsePlayerInput", true),
                    Float("Input", "InputLeanIntensity", 4),
                    Float("Limits", "MaxForwardLean", 25),
                    Float("Limits", "MaxBackwardLean", 10),
                    Float("Limits", "MaxLeftLean", 12),
                    Float("Limits", "MaxRightLean", 12),
                    Float("Simulation", "SimulationSpeed", 10),
                    Bool("Body Drop", "EnableBodyDrop", true),
                    Float("Body Drop", "BodyDropIntensity", 0.25f),
                    Bool("Gizmos", "ShowSpineGizmos", true),
                    Bool("Gizmos", "ShowLimitGizmos", true)),

                Module(FallDamageType, JUModuleCategory.Character, false,
                    Float("Damage", "Damage", 10),
                    Float("Damage", "HeightToGetDamage", 4),
                    Bool("Landing", "RollWhenLand", false),
                    Float("Landing", "HeightToMakeCharacterRoll", 2),
                    Bool("Landing", "CameraShake", true),
                    Float("Landing", "CameraShakeIntensity", 3)),

                Module(CoverControllerType, JUModuleCategory.Character, false,
                    Bool("Cover", "EnableCover", true),
                    Bool("Cover", "AutoMode", true),
                    Float("Movement", "SneakSpeed", 1),
                    Float("Movement", "CrouchedSneakSpeed", 1.3f),
                    Float("Movement", "RotationSpeed", 10),
                    Float("Camera", "CameraRightOffset", 0.6f),
                    Float("Lean", "SpineInclination", -5),
                    Float("Fire Mode", "FireModeDurationInCover", 0.1f)),

                Module(RagdollType, JUModuleCategory.Character, false,
                    Float("Ragdoll", "TimeToGetUp", 3),
                    Float("Ragdoll", "BlendSpeed", 2),
                    Float("Ragdoll", "RagdollDrag", 0.5f),
                    Bool("Ragdoll", "UseRagdollInterpolation", true),
                    Enum("Ragdoll", "FallOrientationAxis", 0),
                    Bool("Ragdoll", "FilterByBoneLayer", true),
                    Bool("Debug", "RagdollWhenPressKeyG", false),
                    Bool("Debug", "ViewHumanBodyBones", false),
                    Bool("Debug", "ViewBodyPhysics", false),
                    Bool("Debug", "ViewBodyDirection", false),
                    Bool("Debug", "ViewFallOrientationAxis", false)),

                Module(RagdollMusclesType, JUModuleCategory.Character, false,
                    Bool("Soft Muscles", "EnableSoftMuscles", true),
                    Float("Soft Muscles", "MuscleStiffness", 40),
                    Float("Soft Muscles", "DistanceStiffnessMultiplier", 60),
                    Float("Soft Muscles", "MuscleDamping", 0.3f),
                    Bool("Soft Muscles", "UseUnlimitedJoints", true),
                    Bool("Physics Material", "UseRagdollPhysicsMaterial", false),
                    Float("Physics Material", "RagdollBounciness", 0.1f),
                    Float("Physics Material", "RagdollSlipperiness", 0.4f),
                    Bool("Debug", "BlockRagdollGravity", false),
                    Bool("Debug", "DrawRestPose", false),
                    Bool("Debug", "DrawMuscleTension", false)),

                Module(ResizableCapsuleType, JUModuleCategory.Character, false,
                    Float("Capsule", "HeightOffset", 0.73f),
                    Float("Capsule", "ProneAndRollCenterY", 0.38f),
                    Vector("Capsule", "CenterOffset", Vector3.zero)),

                Module(SlipCapsuleType, JUModuleCategory.Character, false,
                    Vector("Capsule", "Center", new Vector3(0, 0.85f, 0)),
                    Float("Capsule", "Radius", 0.5f),
                    Float("Capsule", "Height", 1.25f)),

                Module(DamageableBodyType, JUModuleCategory.Character, false,
                    Float("Damage Multipliers", "HeadDamageIntensity", 5),
                    Float("Damage Multipliers", "TorsoDamageIntensity", 1),
                    Float("Damage Multipliers", "LegsDamageIntensity", 0.8f),
                    Float("Damage Multipliers", "ArmsDamageIntensity", 0.5f)),

                Module(LookAtIKType, JUModuleCategory.Character, false,
                    Bool("Look At", "EnabledIK", true),
                    Bool("Look At", "SmoothActivate", true),
                    Float("Look At", "ActivateMotionSpeed", 4),
                    Float("Look At", "DeactivateMotionSpeed", 3),
                    Float("Weights", "HeadWeightIK", 0.3f),
                    Float("Weights", "BodyWeightIK", 0.05f),
                    Float("Weights", "TotalWeight", 0.5f),
                    Float("Weights", "ClampWeight", 0.6f)),

                Module(HandPoseType, JUModuleCategory.Character, false,
                    Float("Hand Pose", "BlendTime", 0.12f)),

                Module(FPSAnimationType, JUModuleCategory.Character, false,
                    ObjectReference("Animations", "UnarmedAnimations", AssetDatabase.LoadAssetAtPath<Object>(UnarmedAnimationsPath)),
                    Float("Transitions", "EnterTime", 0.3f),
                    Float("Transitions", "ExitTime", 0.2f),
                    Float("Transitions", "RunDelayAfterShot", 0.6f),
                    Float("Transitions", "RaiseGunTime", 0.12f),
                    Float("Transitions", "MaxShotAngle", 4),
                    Float("Look Sway", "LookSwayRotation", 0.8f),
                    Float("Look Sway", "LookSwayPosition", 0.6f),
                    Float("Look Sway", "LookSwaySmoothTime", 0.09f),
                    Float("Motion", "AimMotionMultiplier", 0.15f),
                    Float("Motion", "LandingForce", 0.05f),
                    Float("Motion", "JumpForce", 0.02f)),

                Module(SidescrollerLocomotionType, JUModuleCategory.Character, false,
                    Bool("Sidescroller", "BlockHorizontalLocomotion", true),
                    Bool("Sidescroller", "UseVerticalInputToCrouch", true),
                    Bool("Sidescroller", "BlockZPosition", true)),

                Module(AimOnMousePositionType, JUModuleCategory.Character, false,
                    Bool("Aim", "Enabled", true),
                    Float("Aim", "NormalOffset", 0.1f),
                    Bool("Aim", "PreventResetingAimPosition", false),
                    Bool("Two Dimensional", "TwoDimensional", false)),

                Module(AimOnRightJoystickType, JUModuleCategory.Character, false,
                    Bool("Aim", "Enabled", true),
                    Float("Aim", "DistanceFromCenter", 5),
                    Float("Aim", "UpOffset", 0),
                    Bool("Aim", "FireModeWhenHasJoystickDirection", true),
                    Bool("Sidescroller", "SidescrollerAimMode", false),
                    Float("Sidescroller", "AngleAdjust", 0.1f),
                    Float("Sidescroller", "AngleAdjustThreshold", 1)),

                Module(AimControllSwitcherType, JUModuleCategory.Character, false),

                Module(AnimationEventReceiverType, JUModuleCategory.Character, false),

                AIModule(ZombieAIType, EnemyTag,
                    Bool("General", "MoveEnabled", true),
                    Float("General", "AimSpeed", 200),
                    Float("General", "General.SearhLastTargetTime", 15),
                    Bool("Behaviour", "PatrolRandomlyIfNotHavePath", true),
                    Enum("Behaviour", "OnHearSoundBehavior", 0),
                    Float("Field Of View", "FieldOfView.Distance", 10),
                    Float("Field Of View", "FieldOfView.Angle", 90),
                    Float("Field Of View", "FieldOfView.RefreshRate", 0.5f),
                    Layer("Field Of View", "FieldOfView.TargetsLayer", Mask("Character", "Characters", "Player", "Players", "Vehicle", "Vehicles")),
                    Layer("Field Of View", "FieldOfView.ObstaclesLayer", Mask("Default", "Wall", "Walls", "Obstacle", "Obstacles", "Terrain")),
                    Bool("Hear", "Hear.Enabled", true),
                    Float("Melee Attack", "Attack.MeleeAttack.AttackDistance", 0.9f),
                    Float("Melee Attack", "Attack.MeleeAttack.StartRunDistance", 0.5f)),

                AIModule(PatrolAIType, EnemyTag,
                    Bool("General", "MoveEnabled", true),
                    Float("General", "AimSpeed", 200),
                    Float("General", "General.LoseTargetDelay", 10),
                    Float("General", "General.AlertMaxTime", 20),
                    Float("General", "General.MaxSearchTargetTime", 30),
                    Bool("Behaviour", "PatrolRandomlyIfNotHavePath", true),
                    Enum("Behaviour", "OnHearSoundBehavior", 0),
                    Float("Field Of View", "FieldOfView.Distance", 20),
                    Float("Field Of View", "FieldOfView.Angle", 90),
                    Float("Field Of View", "FieldOfView.RefreshRate", 0.5f),
                    Layer("Field Of View", "FieldOfView.TargetsLayer", Mask("Character", "Characters", "Player", "Players", "Vehicle", "Vehicles")),
                    Layer("Field Of View", "FieldOfView.ObstaclesLayer", Mask("Default", "Wall", "Walls", "Obstacle", "Obstacles", "Terrain")),
                    Bool("Hear", "HearSensor.Enabled", true),
                    Float("Gun Attack", "Attack.GunAttack.MinDistance", 4),
                    Float("Gun Attack", "Attack.GunAttack.MaxDistance", 20),
                    Float("Gun Attack", "Attack.GunAttack.StopDistance", 2),
                    Float("Gun Attack", "Attack.GunAttack.Shooting.Precision", 15),
                    Float("Gun Attack", "Attack.GunAttack.Shooting.MaxShotDistance", 100),
                    Layer("Gun Attack", "Attack.GunAttack.Shooting.ObstaclesLayer", Mask("Default", "Wall", "Walls", "Obstacle", "Obstacles", "Terrain")))
            };
        }

        private static JUComponentModule CreateCharacterControllerModule(Object playerInputs)
        {
            int groundMask = Mask("Default", "Terrain", "Walls", "VehicleMeshCollider", "Vehicle");

            JUComponentModule module = Module(CharacterControllerType, JUModuleCategory.Character, true,
                Bool("Input", "UseDefaultControllerInput", true),
                ObjectReference("Input", "Inputs", playerInputs),
                Bool("Input", "BlockVerticalInput", false),
                Bool("Input", "BlockHorizontalInput", false),

                Integer("Controller", "ItemToEquipOnStart", -1),
                Bool("Controller", "AllowBareHands", true),
                Bool("Controller", "RagdollWhenDie", false),

                Enum("Movement", "LocomotionMode", 0),
                Bool("Movement", "SetRigidbodyVelocity", true),
                Float("Movement", "Speed", 3),
                Float("Movement", "WalkSpeed", 0.5f),
                Float("Movement", "CrouchSpeed", 0.4f),
                Float("Movement", "RunSpeed", 1.5f),
                Float("Movement", "JumpForce", 3),
                Float("Movement", "AirInfluenceControll", 0.5f),
                Float("Movement", "StoppingSpeed", 2),
                Float("Movement", "MaxWalkableAngle", 45),
                Bool("Movement", "CurvedMovement", true),
                Bool("Movement", "AutoRun", true),
                Bool("Movement", "WalkOnRunButton", true),
                Bool("Movement", "DecreaseSpeedOnJump", false),
                Bool("Movement", "MovementAffectsWeaponAccuracy", false),
                Float("Movement", "OnMovePrecision", 4),
                Bool("Movement", "GroundAngleDesaceleration", true),
                Float("Movement", "GroundAngleDesacelerationMultiplier", 1.5f),

                Float("Rotation", "RotationSpeed", 3),
                Bool("Rotation", "LerpRotation", true),
                Bool("Rotation", "BodyInclination", true),
                Float("Rotation", "BodyInclinationMultiplier", 1),

                Bool("Root Motion", "RootMotion", false),
                Float("Root Motion", "RootMotionSpeed", 1),
                Bool("Root Motion", "RootMotionRotation", false),
                Bool("Root Motion", "EnableRootMotionTurns", true),
                Float("Root Motion", "AngleToRootMotionTurns", 90),

                Bool("Start And Stop Animations", "EnableStartAndStopAnimations", false),
                Text("Start And Stop Animations", "StartMovingAnimationStateName", "Idle To Sprint"),
                Text("Start And Stop Animations", "StopMovingAnimationStateName", "Sprint to Idle"),

                Bool("Sprint", "SprintingSkill", true),
                Bool("Sprint", "SprintOnRunButton", true),
                Bool("Sprint", "UnlimitedSprintDuration", true),
                Float("Sprint", "SprintingSpeedMax", 3),
                Float("Sprint", "SprintingAcceleration", 2),
                Float("Sprint", "SprintingDeceleration", 0.6f),

                Enum("Fire Mode", "AimMode", 0),
                Float("Fire Mode", "FireModeMaxTime", 1),
                Float("Fire Mode", "FireModeWalkSpeed", 0.5f),
                Float("Fire Mode", "FireModeRunSpeed", 1.3f),
                Float("Fire Mode", "FireModeCrouchSpeed", 0.5f),
                Bool("Fire Mode", "BlockFireModeOnCursorVisible", false),
                Bool("Fire Mode", "BlockFireModeOnPunching", true),

                Bool("Default Skills", "EnablePunchAttacks", true),
                Bool("Default Skills", "EnableMeleeWeaponsAttacks", true),
                Bool("Default Skills", "EnableShot", true),
                Bool("Default Skills", "EnableRoll", true),
                Bool("Default Skills", "EnableProne", true),
                Bool("Default Skills", "EnableAim", true),

                Bool("Physical Damage", "PhysicalDamage", true),
                Bool("Physical Damage", "DoRagdollPhysicalDamage", true),
                Float("Physical Damage", "PhysicalDamageStartAt", 25),
                Float("Physical Damage", "PhysicalDamageMultiplier", 0.8f),
                Float("Physical Damage", "RagdollStartAtDamage", 10),
                TextList("Physical Damage", "PhysicalDamageIgnoreTags", "Player", "Enemy", "Bullet"),

                Float("IK", "RightElbowAdjustWeight", 0.5f),
                Float("IK", "LeftElbowAdjustWeight", 0),
                Float("IK", "LookAtBodyWeight", 0.5f),
                Float("IK", "HeadIKBodyWeight", 1),

                Layer("Ground Check", "WhatIsGround", groundMask),
                Float("Ground Check", "GroundCheckRadius", 0.1f),
                Float("Ground Check", "GroundCheckHeighOfsset", 0.1f),
                Float("Ground Check", "GroundCheckSize", 0.5f),

                Layer("Wall Check", "WhatIsWall", groundMask),
                Float("Wall Check", "WallRayHeight", 1),
                Float("Wall Check", "WallRayDistance", 0.6f),

                Bool("Step Correction", "EnableStepCorrection", true),
                Layer("Step Correction", "StepCorrectionMask", groundMask),
                Float("Step Correction", "UpStepSpeed", 5),
                Float("Step Correction", "FootstepHeight", 0.4f),
                Float("Step Correction", "ForwardStepOffset", 0.6f),
                Float("Step Correction", "StepHeight", 0.02f),
                Bool("Step Correction", "EnableUngroundedStepUp", true),
                Float("Step Correction", "UngroundedStepUpSpeed", 4),
                Float("Step Correction", "UngroundedStepUpRayDistance", 0.1f),
                Float("Step Correction", "StoppingTimeOnStepPosition", 0.5f));

            module.IsLocked = true;
            return module;
        }

        #region FACTORY
        private static JUComponentModule Module(string componentTypeName, JUModuleCategory category, bool enabled, params JUPropertyOverride[] properties)
        {
            return new JUComponentModule
            {
                ComponentTypeName = componentTypeName,
                Category = category,
                Enabled = enabled,
                Properties = new List<JUPropertyOverride>(properties)
            };
        }

        private static JUComponentModule AIModule(string componentTypeName, string characterTag, params JUPropertyOverride[] properties)
        {
            JUComponentModule module = Module(componentTypeName, JUModuleCategory.AI, false, properties);
            module.CharacterTag = characterTag;

            return module;
        }

        private static JUPropertyOverride Bool(string group, string propertyPath, bool value)
        {
            return new JUPropertyOverride(group, propertyPath, JUPropertyType.Bool) { BoolValue = value };
        }

        private static JUPropertyOverride Integer(string group, string propertyPath, int value)
        {
            return new JUPropertyOverride(group, propertyPath, JUPropertyType.Integer) { IntValue = value };
        }

        private static JUPropertyOverride Float(string group, string propertyPath, float value)
        {
            return new JUPropertyOverride(group, propertyPath, JUPropertyType.Float) { FloatValue = value };
        }

        private static JUPropertyOverride Text(string group, string propertyPath, string value)
        {
            return new JUPropertyOverride(group, propertyPath, JUPropertyType.String) { StringValue = value };
        }

        private static JUPropertyOverride TextList(string group, string propertyPath, params string[] values)
        {
            return new JUPropertyOverride(group, propertyPath, JUPropertyType.StringArray) { StringListValue = new List<string>(values) };
        }

        private static JUPropertyOverride Layer(string group, string propertyPath, int mask)
        {
            return new JUPropertyOverride(group, propertyPath, JUPropertyType.LayerMask) { IntValue = mask };
        }

        private static int Mask(params string[] layerNames)
        {
            return LayerMask.GetMask(layerNames);
        }

        private static JUPropertyOverride Enum(string group, string propertyPath, int enumIndex)
        {
            return new JUPropertyOverride(group, propertyPath, JUPropertyType.Enum) { IntValue = enumIndex };
        }

        private static JUPropertyOverride Vector(string group, string propertyPath, Vector3 value)
        {
            return new JUPropertyOverride(group, propertyPath, JUPropertyType.Vector3) { VectorValue = value };
        }

        private static JUPropertyOverride ObjectReference(string group, string propertyPath, Object value)
        {
            return new JUPropertyOverride(group, propertyPath, JUPropertyType.ObjectReference) { ObjectValue = value };
        }
        #endregion
    }

    public static class JUWizardPresets
    {
        public static void ApplyAdvanced(JUCharacterSetupProfile profile)
        {
            SetLocomotion(profile, rotationSpeed: 3, stoppingSpeed: 4, useRootMotion: true);
            SetSystems(profile, isAdvanced: true);
            SetAimMode(profile, useAimScripts: false, isSidescroller: false);
        }

        public static void ApplySimple(JUCharacterSetupProfile profile)
        {
            SetLocomotion(profile, rotationSpeed: 6, stoppingSpeed: 3, useRootMotion: false);
            SetSystems(profile, isAdvanced: false);
            SetAimMode(profile, useAimScripts: false, isSidescroller: false);
        }

        public static void ApplySidescroller(JUCharacterSetupProfile profile)
        {
            SetLocomotion(profile, rotationSpeed: 6, stoppingSpeed: 3, useRootMotion: false);
            SetSystems(profile, isAdvanced: false);
            SetAimMode(profile, useAimScripts: true, isSidescroller: true);
        }

        public static void ApplyTopDown(JUCharacterSetupProfile profile)
        {
            SetLocomotion(profile, rotationSpeed: 3, stoppingSpeed: 4, useRootMotion: true);
            SetSystems(profile, isAdvanced: true);
            SetAimMode(profile, useAimScripts: true, isSidescroller: false);
        }

        private static void SetLocomotion(JUCharacterSetupProfile profile, float rotationSpeed, float stoppingSpeed, bool useRootMotion)
        {
            string controllerType = JUModuleCatalog.CharacterControllerType;

            profile.SetFloat(controllerType, "Speed", 3);
            profile.SetFloat(controllerType, "RotationSpeed", rotationSpeed);
            profile.SetFloat(controllerType, "StoppingSpeed", stoppingSpeed);
            profile.SetBool(controllerType, "RootMotion", useRootMotion);
        }

        private static void SetSystems(JUCharacterSetupProfile profile, bool isAdvanced)
        {
            profile.SetModuleEnabled(JUModuleCatalog.FootPlacementType, isAdvanced);
            profile.SetModuleEnabled(JUModuleCatalog.FootstepType, true);
            profile.SetModuleEnabled(JUModuleCatalog.BodyLeanType, isAdvanced);
            profile.SetModuleEnabled(JUModuleCatalog.RagdollType, isAdvanced);
            profile.SetModuleEnabled(JUModuleCatalog.RagdollMusclesType, isAdvanced);
            profile.SetModuleEnabled(JUModuleCatalog.InventoryType, isAdvanced);
            profile.SetModuleEnabled(JUModuleCatalog.InteractionSystemType, isAdvanced);
            profile.SetModuleEnabled(JUModuleCatalog.DriveVehiclesType, isAdvanced);
            profile.SetModuleEnabled(JUModuleCatalog.DrivingAnimationType, isAdvanced);
        }

        private static void SetAimMode(JUCharacterSetupProfile profile, bool useAimScripts, bool isSidescroller)
        {
            profile.SetModuleEnabled(JUModuleCatalog.SidescrollerLocomotionType, isSidescroller);
            profile.SetModuleEnabled(JUModuleCatalog.AimOnMousePositionType, useAimScripts);
            profile.SetModuleEnabled(JUModuleCatalog.AimOnRightJoystickType, useAimScripts);
            profile.SetModuleEnabled(JUModuleCatalog.AimControllSwitcherType, useAimScripts);

            profile.SetBool(JUModuleCatalog.AimOnMousePositionType, "TwoDimensional", isSidescroller);
            profile.SetBool(JUModuleCatalog.AimOnRightJoystickType, "SidescrollerAimMode", isSidescroller);
        }
    }
}

#endif
