#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using JU;
using JU.SaveLoad;
using JUTPS.AI;
using JUTPS.FX;
using JUTPS.InteractionSystem.Interactables;
using JUTPS.VehicleSystem;
using JUTPS.VehicleSystem.Inputs;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JUTPSEditor
{
    public enum JUModulePlacement { Root, InteractionArea, WheelColliders, PedalBar, TailStrike }

#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static partial class JUVehicleModuleCatalog
    {
        public const string VehicleLayerName = "Vehicle";
        public const string VehicleTag = "Vehicle";

        private const string VehicleInputsPath = "Assets/Julhiecio TPS Controller/Input Controls/Advanced Vehicle Input.asset";
        private const string VehicleAudioFolder = "Assets/Julhiecio TPS Controller/Audio/Vehicle/";
        private const string ExplosionPrefabPath = "Assets/Julhiecio TPS Controller/Prefabs/Effects/Explosion Particle.prefab";
        private const string SkidmarkPrefabPath = "Assets/Julhiecio TPS Controller/Prefabs/Effects/Skidmark Trail and Smoke Effect.prefab";

        public static readonly string CarControllerType = typeof(CarController).FullName;
        public static readonly string MotorcycleControllerType = typeof(MotorcycleController).FullName;
        public static readonly string GenericVehicleType = typeof(CustomGenericVehicle).FullName;

        public static readonly string CharacterIKType = typeof(JUVehicleCharacterIK).FullName;
        public static readonly string InteractableType = typeof(JUVehicleInteractable).FullName;
        public static readonly string EngineSoundType = typeof(JUVehicleEngineSound).FullName;
        public static readonly string SteerWheelType = typeof(JUVehicleSteerWheel).FullName;
        public static readonly string CameraShakeType = typeof(JUVehicleCameraShake).FullName;
        public static readonly string HealthType = typeof(JUHealth).FullName;
        public static readonly string RagdollImpactDetectorType = typeof(JURagdollImpactDetector).FullName;
        public static readonly string SaveLoadType = typeof(JUSaveLoadWheeledVehicle).FullName;

        public static readonly string NitroType = typeof(JUVehicleNitro).FullName;
        public static readonly string AirRotationType = typeof(JUVehicleAirRotation).FullName;
        public static readonly string JumpType = typeof(VehicleJump).FullName;
        public static readonly string WheelieType = typeof(JUVehicleWheelieAbility).FullName;
        public static readonly string TailStrikeType = typeof(JUVehicleTailStrike).FullName;
        public static readonly string BikePedalType = typeof(BikePedal).FullName;
        public static readonly string SkidmarkType = typeof(JUSkidmarkSystem).FullName;
        public static readonly string WheelColliderHelperType = typeof(JUWheelColliderHelper).FullName;

        public static readonly string VehicleAIType = typeof(VehicleAI).FullName;
        public static readonly string RandomDestinationType = typeof(VehicleAIRandomDestination).FullName;

        public static readonly string[] VehicleTypeNames = { "Car", "Motorcycle", "Bicycle", "Hover" };

        public static readonly string[] VehicleTypeDescriptions =
        {
            "Car Controller with the wheels in axles. Also works for trucks, buses and karts.",
            "Motorcycle Controller with a front and a back wheel that leans on curves.",
            "Motorcycle Controller tuned for pedaling, with Bike Pedal on the pedal bar.",
            "Custom Generic Vehicle that floats over the ground and has no wheels."
        };

        private static readonly Dictionary<string, string> DisplayNames = new Dictionary<string, string>
        {
            { GenericVehicleType, "Custom Generic Vehicle (Hover)" },
            { RagdollImpactDetectorType, "JU Ragdoll Impact Detector" }
        };

        private static readonly Dictionary<string, string> Descriptions = new Dictionary<string, string>
        {
            { CarControllerType, "engine, brakes and wheel axles" },
            { MotorcycleControllerType, "two wheels that lean on curves" },
            { GenericVehicleType, "floats over the ground" },
            { CharacterIKType, "driver seat, hands, feet and exit" },
            { InteractableType, "lets characters get in, on a child" },
            { EngineSoundType, "start, loop and rev sounds" },
            { SteerWheelType, "turns the steering wheel or handlebar" },
            { CameraShakeType, "shakes the camera with the vehicle physics" },
            { HealthType, "vehicle health and explosion" },
            { RagdollImpactDetectorType, "throws the driver off on crashes" },
            { SaveLoadType, "saves the position and rotation" },
            { NitroType, "speed boost on the nitro input" },
            { AirRotationType, "rotates the vehicle in the air" },
            { JumpType, "jumps on the jump input" },
            { WheelieType, "wheelies on the nitro input" },
            { TailStrikeType, "scrapes and wobbles, on the tail" },
            { BikePedalType, "spins the pedals, on the pedal bar" },
            { SkidmarkType, "skid marks and sound, on each wheel" },
            { WheelColliderHelperType, "keeps the wheels from getting stuck, on each wheel" },
            { VehicleAIType, "drives along a path or to a destination" },
            { RandomDestinationType, "gives the AI random destinations" }
        };

        private static readonly Dictionary<string, JUModulePlacement> Placements = new Dictionary<string, JUModulePlacement>
        {
            { InteractableType, JUModulePlacement.InteractionArea },
            { SkidmarkType, JUModulePlacement.WheelColliders },
            { WheelColliderHelperType, JUModulePlacement.WheelColliders },
            { BikePedalType, JUModulePlacement.PedalBar },
            { TailStrikeType, JUModulePlacement.TailStrike }
        };

        private static readonly HashSet<string> WheeledOnlyTypeNames = new HashSet<string>
        {
            SteerWheelType, SaveLoadType, NitroType, AirRotationType, JumpType, WheelieType,
            BikePedalType, SkidmarkType, WheelColliderHelperType, VehicleAIType, RandomDestinationType
        };

        private static readonly Dictionary<string, JUModuleCategory> Categories = new Dictionary<string, JUModuleCategory>
        {
            { CarControllerType, JUModuleCategory.Vehicle },
            { MotorcycleControllerType, JUModuleCategory.Vehicle },
            { GenericVehicleType, JUModuleCategory.Vehicle },
            { InteractableType, JUModuleCategory.Vehicle },
            { EngineSoundType, JUModuleCategory.Vehicle },
            { SteerWheelType, JUModuleCategory.Vehicle },
            { CameraShakeType, JUModuleCategory.Vehicle },
            { HealthType, JUModuleCategory.Vehicle },
            { RagdollImpactDetectorType, JUModuleCategory.Vehicle },
            { SaveLoadType, JUModuleCategory.Vehicle },
            { CharacterIKType, JUModuleCategory.VehicleDriver },
            { NitroType, JUModuleCategory.VehicleAbility },
            { AirRotationType, JUModuleCategory.VehicleAbility },
            { JumpType, JUModuleCategory.VehicleAbility },
            { WheelieType, JUModuleCategory.VehicleAbility },
            { TailStrikeType, JUModuleCategory.VehicleAbility },
            { BikePedalType, JUModuleCategory.VehicleAbility },
            { SkidmarkType, JUModuleCategory.VehicleAbility },
            { WheelColliderHelperType, JUModuleCategory.VehicleAbility },
            { VehicleAIType, JUModuleCategory.VehicleAI },
            { RandomDestinationType, JUModuleCategory.VehicleAI }
        };

        #region TYPES
        public static string GetDisplayName(string componentTypeName)
        {
            return DisplayNames.TryGetValue(componentTypeName, out string displayName) ? displayName : null;
        }

        public static string GetDescription(string componentTypeName)
        {
            return Descriptions.TryGetValue(componentTypeName, out string description) ? description : null;
        }

        public static string GetControllerTypeName(JUVehicleType vehicleType)
        {
            switch (vehicleType)
            {
                case JUVehicleType.Motorcycle:
                case JUVehicleType.Bicycle:
                    return MotorcycleControllerType;
                case JUVehicleType.Hover:
                    return GenericVehicleType;
                default:
                    return CarControllerType;
            }
        }

        public static bool IsController(string componentTypeName)
        {
            return componentTypeName == CarControllerType || componentTypeName == MotorcycleControllerType || componentTypeName == GenericVehicleType;
        }

        public static JUModulePlacement GetPlacement(string componentTypeName)
        {
            return Placements.TryGetValue(componentTypeName, out JUModulePlacement placement) ? placement : JUModulePlacement.Root;
        }

        public static bool IsWheeledOnly(string componentTypeName)
        {
            return WheeledOnlyTypeNames.Contains(componentTypeName);
        }

        public static List<string> GetModuleTypeNames(JUVehicleType vehicleType, JUModuleCategory category)
        {
            List<string> componentTypeNames = new List<string>();

            foreach (KeyValuePair<string, JUModuleCategory> moduleCategory in Categories)
            {
                if (moduleCategory.Value != category || !IsModuleOfType(moduleCategory.Key, vehicleType)) continue;

                componentTypeNames.Add(moduleCategory.Key);
            }

            return componentTypeNames;
        }

        private static bool IsModuleOfType(string componentTypeName, JUVehicleType vehicleType)
        {
            if (IsController(componentTypeName)) return componentTypeName == GetControllerTypeName(vehicleType);
            if (componentTypeName == BikePedalType) return vehicleType == JUVehicleType.Bicycle;
            if (componentTypeName == WheelieType || componentTypeName == TailStrikeType) return vehicleType == JUVehicleType.Motorcycle || vehicleType == JUVehicleType.Bicycle;

            return vehicleType != JUVehicleType.Hover || !IsWheeledOnly(componentTypeName);
        }

        public static JUVehicleType GetVehicleType(JUVehicle vehicle)
        {
            switch (vehicle)
            {
                case MotorcycleController _: return vehicle.GetComponentInChildren<BikePedal>(true) != null ? JUVehicleType.Bicycle : JUVehicleType.Motorcycle;
                case CustomGenericVehicle _: return JUVehicleType.Hover;
                default: return JUVehicleType.Car;
            }
        }

        public static T LoadAsset<T>(string assetPath) where T : Object
        {
            return AssetDatabase.LoadAssetAtPath<T>(assetPath);
        }
        #endregion

        #region TYPE SETTINGS
        public static JUVehicleBodySettings CreateBodySettings(JUVehicleType vehicleType)
        {
            JUVehicleBodySettings body = new JUVehicleBodySettings { VehicleLayer = Mathf.Max(0, LayerMask.NameToLayer(VehicleLayerName)) };

            switch (vehicleType)
            {
                case JUVehicleType.Motorcycle:
                    body.Mass = 100;
                    break;
                case JUVehicleType.Bicycle:
                    body.Mass = 20;
                    body.CollisionDetection = CollisionDetectionMode.Continuous;
                    break;
                case JUVehicleType.Hover:
                    body.Mass = 50;
                    body.Drag = 0.3f;
                    body.CollisionDetection = CollisionDetectionMode.Discrete;
                    break;
            }

            return body;
        }

        public static JUWheelColliderSettings CreateWheelColliderSettings(JUVehicleType vehicleType)
        {
            switch (vehicleType)
            {
                case JUVehicleType.Motorcycle:
                    return new JUWheelColliderSettings
                    {
                        Radius = 0.3f,
                        Mass = 10,
                        SuspensionDistance = 0.2f,
                        Spring = 2500,
                        Damper = 500,
                        ForwardFriction = new JUWheelFriction(0.1f, 1, 0.8f, 0.5f, 2),
                        SidewaysFriction = new JUWheelFriction(0.1f, 1, 0.5f, 0.75f, 2)
                    };
                case JUVehicleType.Bicycle:
                    return new JUWheelColliderSettings
                    {
                        Radius = 0.37f,
                        Mass = 10,
                        SuspensionDistance = 0.05f,
                        Spring = 350,
                        Damper = 500,
                        ForwardFriction = new JUWheelFriction(0.4f, 2, 0.8f, 0.5f, 2),
                        SidewaysFriction = new JUWheelFriction(0.1f, 1, 0.5f, 0.75f, 1.5f)
                    };
                default:
                    return new JUWheelColliderSettings();
            }
        }

        public static List<JUAxleSettings> CreateAxleSettings(JUVehicleType vehicleType)
        {
            switch (vehicleType)
            {
                case JUVehicleType.Car:
                    return new List<JUAxleSettings>
                    {
                        new JUAxleSettings { ThrottleInfluence = 1, BrakeInfluence = 1, MaxSteerAngle = 30 },
                        new JUAxleSettings { ThrottleInfluence = 1, BrakeInfluence = 1, MaxSteerAngle = 0 }
                    };
                case JUVehicleType.Motorcycle:
                case JUVehicleType.Bicycle:
                    return new List<JUAxleSettings>
                    {
                        new JUAxleSettings { ThrottleInfluence = 0, BrakeInfluence = 1, MaxSteerAngle = 35 },
                        new JUAxleSettings { ThrottleInfluence = 1, BrakeInfluence = 1, MaxSteerAngle = 0 }
                    };
                default:
                    return new List<JUAxleSettings>();
            }
        }
        #endregion

        #region DEFAULT MODULES
        public static List<JUComponentModule> CreateDefaultModules(JUVehicleType vehicleType)
        {
            Object vehicleInputs = LoadAsset<JUVehicleInputAsset>(VehicleInputsPath);
            bool isMotorcycle = vehicleType == JUVehicleType.Motorcycle;
            bool isBicycle = vehicleType == JUVehicleType.Bicycle;
            bool isHover = vehicleType == JUVehicleType.Hover;

            List<JUComponentModule> modules = new List<JUComponentModule>
            {
                CreateControllerModule(vehicleType, vehicleInputs),
                CreateInteractableModule(),
                CreateEngineSoundModule(vehicleType)
            };

            if (!isHover)
            {
                JUComponentModule steerWheelModule = Module(typeof(JUVehicleSteerWheel), JUModuleCategory.Vehicle, true, Group("Steering", "RotationMultiplier"));
                Override(steerWheelModule, "RotationMultiplier", vehicleType == JUVehicleType.Car ? 3 : 1);
                modules.Add(steerWheelModule);
            }

            modules.Add(CreateCameraShakeModule(isMotorcycle || isBicycle));
            modules.Add(CreateHealthModule(vehicleType == JUVehicleType.Car));
            modules.Add(Module(typeof(JURagdollImpactDetector), JUModuleCategory.Vehicle, isMotorcycle || isBicycle,
                Group("Detection", "VelocityChangeThreshold", "CollisionImpactThreshold", "ImpactCooldown"),
                Group("Driver", "RagdollDriverOnImpact", "DelayAfterDriverEnter")));

            if (!isHover)
            {
                modules.Add(Module(typeof(JUSaveLoadWheeledVehicle), JUModuleCategory.Vehicle, false, Group("Save", "_saveVelocity")));
            }

            modules.Add(CreateCharacterIKModule(vehicleType));

            if (!isHover)
            {
                modules.Add(CreateNitroModule());
                modules.Add(Module(typeof(JUVehicleAirRotation), JUModuleCategory.VehicleAbility, false, Group("Air Rotation", "UseInputs", "Force", "X", "Y", "Z")));
                modules.Add(Module(typeof(VehicleJump), JUModuleCategory.VehicleAbility, false, Group("Jump", "UseDefaultInput", "JumpForce")));
            }

            if (isMotorcycle || isBicycle)
            {
                modules.Add(CreateWheelieModule(vehicleInputs));
                modules.Add(CreateTailStrikeModule());
            }

            if (isBicycle)
            {
                JUComponentModule bikePedalModule = Module(typeof(BikePedal), JUModuleCategory.VehicleAbility, true, Group("Pedals", "PedalRotateSpeed"));
                Override(bikePedalModule, "PedalRotateSpeed", 80);
                modules.Add(bikePedalModule);
            }

            if (!isHover)
            {
                modules.Add(CreateSkidmarkModule());
                modules.Add(CreateWheelColliderHelperModule());
                modules.Add(CreateVehicleAIModule());
                modules.Add(Module(typeof(VehicleAIRandomDestination), JUModuleCategory.VehicleAI, false, Group("Random Destination", "RandomMode", "RefreshRate", "RefreshByDistance", "Range")));
            }

            return modules;
        }

        private static JUComponentModule CreateControllerModule(JUVehicleType vehicleType, Object vehicleInputs)
        {
            JUComponentModule module;

            if (vehicleType == JUVehicleType.Hover)
            {
                module = Module(typeof(CustomGenericVehicle), JUModuleCategory.Vehicle, true,
                    Group("Vehicle State", "IsOn", "ControlsEnabled"),
                    Group("Input", "UsePlayerInputs", "PlayerInputs"),
                    Group("Hover", "GroundLayer", "MaxHeight", "Acceleration", "Damping", "RotationSpeed"),
                    DrivePadSmoothGroup());

                Override(module, "GroundLayer", Mask("Default", "Terrain"));
            }
            else if (vehicleType == JUVehicleType.Car)
            {
                module = Module(typeof(CarController), JUModuleCategory.Vehicle, true, WheeledControllerGroups());

                SetEngine(module, maxForwardSpeed: 40, maxRearSpeed: 25, torqueForce: 600, brakeForce: 1200, autoBrakeForce: 100, centerOfMass: new Vector3(0, 0, -0.2f));
                Override(module, "SteerVsSpeed", new AnimationCurve(new Keyframe(10, 1), new Keyframe(35, 0.4f)));
                SetOverturnCheck(module, new Vector3(0, 1.22f, -0.35f), new Vector3(1.4f, 0.65f, 3.83f), Mask("Default"));
            }
            else
            {
                bool isBicycle = vehicleType == JUVehicleType.Bicycle;

                module = Module(typeof(MotorcycleController), JUModuleCategory.Vehicle, true, WheeledControllerGroups(
                    Group("Inclination", "Inclination.Sensitive", "Inclination.Speed", "Inclination.MaxAngle", "Inclination.StopedInclination", "Inclination.OnGroundDrag", "Inclination.OffGroundDrag"),
                    Group("Physical Lean", "UsePhysicalLean", "PhysicalLeanStiffness"),
                    Group("Looping", "EnableLooping", "LoopTag", "AlignWithLoopSpeed")));

                if (isBicycle)
                {
                    SetEngine(module, maxForwardSpeed: 50, maxRearSpeed: 4, torqueForce: 45, brakeForce: 60, autoBrakeForce: 0, centerOfMass: Vector3.zero);
                    SetDrivePadSmooth(module, throttle: 3, steer: 3, brake: 2);
                    Override(module, "SteerVsSpeed", new AnimationCurve(new Keyframe(3, 1), new Keyframe(20, 0.5f)));
                    SetOverturnCheck(module, new Vector3(0, 1.16f, 0), new Vector3(0.4f, 0.65f, 1.5f), Mask("Default", "Terrain", "Walls"));
                    Override(module, "Inclination.Sensitive", 4);
                    Override(module, "Inclination.Speed", 4);
                }
                else
                {
                    SetEngine(module, maxForwardSpeed: 150, maxRearSpeed: 1, torqueForce: 250, brakeForce: 120, autoBrakeForce: 50, centerOfMass: new Vector3(0, 0.1f, 0));
                    SetDrivePadSmooth(module, throttle: 6, steer: 4, brake: 4);
                    Override(module, "SteerVsSpeed", new AnimationCurve(new Keyframe(5, 1), new Keyframe(40, 0.2f)));
                    SetOverturnCheck(module, new Vector3(0, 1.06f, 0), new Vector3(0.25f, 0.35f, 1.34f), Mask("Default", "Terrain", "Walls"));
                    Override(module, "Inclination.Speed", 3.5f);
                }

                Override(module, "Inclination.StopedInclination", -10);
                Override(module, "Inclination.OnGroundDrag", 1);
                Override(module, "EnableLooping", true);
            }

            Override(module, "IsOn", false);
            Override(module, "ControlsEnabled", true);
            Override(module, "UsePlayerInputs", true);
            Override(module, "PlayerInputs", vehicleInputs);

            module.IsLocked = true;
            return module;
        }

        private static JUPropertyOverride[][] WheeledControllerGroups(params JUPropertyOverride[][] typeGroups)
        {
            List<JUPropertyOverride[]> groups = new List<JUPropertyOverride[]>
            {
                Group("Vehicle State", "IsOn", "ControlsEnabled"),
                Group("Input", "UsePlayerInputs", "PlayerInputs"),
                Group("Engine", "Engine.MaxForwardSpeed", "Engine.MaxRearSpeed", "Engine.TorqueForce", "Engine.BrakeForce", "Engine.AutoBrakeForce", "Engine.AccelerationCurve", "Engine.CenterOfMass"),
                DrivePadSmoothGroup(),
                Group("Steering", "SteerVsSpeed", "RotateToUpInAirSpeed"),
                Group("Overturn", "OverturnCheck.EnableAntiOverturn", "OverturnCheck.AntiOverturnSpeed", "OverturnCheck.CheckboxPosition", "OverturnCheck.CheckboxScale", "OverturnCheck.CheckboxLayerMask")
            };

            groups.AddRange(typeGroups);
            return groups.ToArray();
        }

        private static JUPropertyOverride[] DrivePadSmoothGroup()
        {
            return Group("Drive Pad Smooth", "DrivePadSmooth.RiseRateThrottle", "DrivePadSmooth.FallRateThrotte", "DrivePadSmooth.RiseRateSteer", "DrivePadSmooth.FallRateSteer", "DrivePadSmooth.RiseRateBrake", "DrivePadSmooth.RiseFallBrake");
        }

        private static void SetEngine(JUComponentModule module, float maxForwardSpeed, float maxRearSpeed, float torqueForce, float brakeForce, float autoBrakeForce, Vector3 centerOfMass)
        {
            Override(module, "Engine.MaxForwardSpeed", maxForwardSpeed);
            Override(module, "Engine.MaxRearSpeed", maxRearSpeed);
            Override(module, "Engine.TorqueForce", torqueForce);
            Override(module, "Engine.BrakeForce", brakeForce);
            Override(module, "Engine.AutoBrakeForce", autoBrakeForce);
            Override(module, "Engine.CenterOfMass", centerOfMass);
        }

        private static void SetDrivePadSmooth(JUComponentModule module, float throttle, float steer, float brake)
        {
            Override(module, "DrivePadSmooth.RiseRateThrottle", throttle);
            Override(module, "DrivePadSmooth.FallRateThrotte", throttle);
            Override(module, "DrivePadSmooth.RiseRateSteer", steer);
            Override(module, "DrivePadSmooth.FallRateSteer", steer);
            Override(module, "DrivePadSmooth.RiseRateBrake", brake);
            Override(module, "DrivePadSmooth.RiseFallBrake", brake);
        }

        private static void SetOverturnCheck(JUComponentModule module, Vector3 checkboxPosition, Vector3 checkboxScale, int checkboxLayerMask)
        {
            Override(module, "OverturnCheck.EnableAntiOverturn", true);
            Override(module, "OverturnCheck.AntiOverturnSpeed", 1);
            Override(module, "OverturnCheck.CheckboxPosition", checkboxPosition);
            Override(module, "OverturnCheck.CheckboxScale", checkboxScale);
            Override(module, "OverturnCheck.CheckboxLayerMask", checkboxLayerMask);
        }

        private static JUComponentModule CreateInteractableModule()
        {
            JUComponentModule module = Module(typeof(JUVehicleInteractable), JUModuleCategory.Vehicle, true,
                Group("Enter Vehicle", "InteractionEnabled", "EnterExitVehicle.MaxVehicleSpeedToEnter", "EnterExitVehicle.MaxCharacterSpeedToEnter"));

            Override(module, "InteractionEnabled", true);
            Override(module, "EnterExitVehicle.MaxVehicleSpeedToEnter", 3);
            Override(module, "EnterExitVehicle.MaxCharacterSpeedToEnter", 10);

            return module;
        }

        private static JUComponentModule CreateEngineSoundModule(JUVehicleType vehicleType)
        {
            JUComponentModule module = Module(typeof(JUVehicleEngineSound), JUModuleCategory.Vehicle, vehicleType != JUVehicleType.Hover,
                Group("Clips", "StartMotorAudioClip", "MotorLoopAudioClip", "RevAudioClip", "GearShiftAudioClip", "DownshiftAudioClips", "BackfireAudioClips", "LimiterAudioClip"),
                Group("Volume", "IdleVolume", "AccelerateVolume", "MuteOnIdle", "MuteIdleSpeed"),
                Group("Pitch", "IdlePitch", "MinPitch", "MaxPitch", "StoppingPitch"),
                Group("Response", "AccelerateSpeed", "DecelerateSpeed", "StoppingSpeed", "StartDelay", "InputInfluence", "VehicleSpeedInfluence"),
                Group("Engine RPM", "IdleRPM", "MaxRPM", "GearCount", "UseReverseGear", "TopSpeed", "GearShiftRPM", "DownshiftRPM", "GearShiftTime", "BackfireMinRPM", "DownshiftRecordedRPM"),
                Group("Nitro", "NitroPitchBoost", "NitroVolumeBoost"),
                Group("Optimization", "UseDistanceCulling"));

            switch (vehicleType)
            {
                case JUVehicleType.Motorcycle:
                    SetEngineClips(module, "motorcycle start 2.ogg", "motorcycle loop.ogg", "motorcycle rev.ogg");
                    SetEngineSound(module, idleVolume: 0.5f, idlePitch: 1, minPitch: 0.8f, maxPitch: 3.5f, accelerateSpeed: 3, decelerateSpeed: 3);
                    SetEngineRPM(module, idleRPM: 1200, maxRPM: 10000, gearCount: 6, topSpeed: 45, gearShiftRPM: 7000, downshiftRPM: 8000);
                    Override(module, "InputInfluence", 0.7f);
                    Override(module, "UseReverseGear", false);
                    break;
                case JUVehicleType.Bicycle:
                    SetEngineClips(module, null, "bike loop.ogg", null);
                    SetEngineSound(module, idleVolume: 0.7f, idlePitch: 0.7f, minPitch: 0.7f, maxPitch: 1.5f, accelerateSpeed: 3, decelerateSpeed: 5);
                    SetEngineRPM(module, idleRPM: 900, maxRPM: 6500, gearCount: 1, topSpeed: 10, gearShiftRPM: 4000, downshiftRPM: 5000);
                    Override(module, "StartDelay", 0);
                    Override(module, "InputInfluence", 0.3f);
                    Override(module, "VehicleSpeedInfluence", 0.8f);
                    Override(module, "MuteOnIdle", true);
                    break;
                default:
                    SetEngineClips(module, "carengine-start__prometheus888.wav", "motor-loop__soundjoao.wav", null);
                    SetEngineSound(module, idleVolume: 0.7f, idlePitch: 0.9f, minPitch: 0.8f, maxPitch: 3, accelerateSpeed: 3, decelerateSpeed: 2);
                    SetEngineRPM(module, idleRPM: 900, maxRPM: 6500, gearCount: 5, topSpeed: 35, gearShiftRPM: 4500, downshiftRPM: 5000);
                    Override(module, "InputInfluence", 0.5f);
                    break;
            }

            return module;
        }

        private static void SetEngineRPM(JUComponentModule module, float idleRPM, float maxRPM, int gearCount, float topSpeed, float gearShiftRPM, float downshiftRPM)
        {
            Override(module, "IdleRPM", idleRPM);
            Override(module, "MaxRPM", maxRPM);
            Override(module, "GearCount", gearCount);
            Override(module, "TopSpeed", topSpeed);
            Override(module, "GearShiftRPM", gearShiftRPM);
            Override(module, "DownshiftRPM", downshiftRPM);
        }

        private static void SetEngineClips(JUComponentModule module, string startClipName, string loopClipName, string revClipName)
        {
            Override(module, "StartMotorAudioClip", LoadVehicleClip(startClipName));
            Override(module, "MotorLoopAudioClip", LoadVehicleClip(loopClipName));
            Override(module, "RevAudioClip", LoadVehicleClip(revClipName));
        }

        private static AudioClip LoadVehicleClip(string clipName)
        {
            return string.IsNullOrEmpty(clipName) ? null : LoadAsset<AudioClip>(VehicleAudioFolder + clipName);
        }

        private static void SetEngineSound(JUComponentModule module, float idleVolume, float idlePitch, float minPitch, float maxPitch, float accelerateSpeed, float decelerateSpeed)
        {
            Override(module, "IdleVolume", idleVolume);
            Override(module, "IdlePitch", idlePitch);
            Override(module, "MinPitch", minPitch);
            Override(module, "MaxPitch", maxPitch);
            Override(module, "AccelerateSpeed", accelerateSpeed);
            Override(module, "DecelerateSpeed", decelerateSpeed);
        }

        private static JUComponentModule CreateCameraShakeModule(bool enabled)
        {
            return Module(typeof(JUVehicleCameraShake), JUModuleCategory.Vehicle, enabled,
                Group("Shake", "ShakeIntensity"),
                Group("Inertia", "SpringFrequency", "SpringDamping", "MovementIntensity", "MaxMovement", "RotationIntensity", "MaxRotationAngle"),
                Group("Speed Shake", "SpeedShakeStart", "SpeedShakeFull", "MaxSpeedShakeAngle"),
                Group("Ground Shake", "GroundShakeThreshold", "GroundShakeIntensity", "MaxGroundShakeAngle", "GroundShakeDuration"),
                Group("Noise", "NoiseFrequency"));
        }

        private static JUComponentModule CreateHealthModule(bool enabled)
        {
            JUComponentModule module = Module(typeof(JUHealth), JUModuleCategory.Vehicle, enabled,
                Group("Health", "_maxHealth", "_health", "_protection", "_isInvencible", "_spamHitTime"),
                Group("Effects", "_spawnOnHit", "_spawnOnDamage", "_spawnOnDie"));

            Override(module, "_maxHealth", 100);
            Override(module, "_health", 100);
            Override(module, "_protection", 5);
            Override(module, "_spawnOnDie", LoadAsset<GameObject>(ExplosionPrefabPath));

            return module;
        }

        private static JUComponentModule CreateCharacterIKModule(JUVehicleType vehicleType)
        {
            JUComponentModule module = Module(typeof(JUVehicleCharacterIK), JUModuleCategory.VehicleDriver, true,
                Group("Exit", "CharacterExitingPosition"),
                Group("Animations", "AnimationWeights.EnableHandIK", "AnimationWeights.EnableFootIK", "AnimationWeights.EnableHeadLook", "AnimationWeights.EnableHintMovement", "AnimationWeights.EnableForwardLean", "AnimationWeights.EnableSideLean", "AnimationWeights.FootPlacement"),
                Group("Weights", "AnimationWeights.FrontalLeanWeight", "AnimationWeights.SideLeanWeight", "AnimationWeights.LookAtDirectionWeight", "AnimationWeights.HintMovementWeight", "AnimationWeights.SpeedReference", "AnimationWeights.SteeringSmoothTime"),
                Group("Spine Lean", "AnimationWeights.LeanSmoothTime", "AnimationWeights.MaxForwardLean", "AnimationWeights.MaxBackwardLean", "AnimationWeights.MaxSideLean", "AnimationWeights.ForwardLeanSpeedDivisor", "AnimationWeights.SideLeanSpeedDivisor", "AnimationWeights.SideLeanTwist", "AnimationWeights.UseInvertedForwardLean", "AnimationWeights.UseInvertedSideLean"),
                Group("Head Look", "AnimationWeights.HeadLookDistance", "AnimationWeights.HeadLookHeight", "AnimationWeights.HeadLookSteerAmount"),
                Group("Knees", "AnimationWeights.TurnKneeAmount", "AnimationWeights.TurnKneeSpeedReference", "LimbOffsets.KneeSpacing", "LimbOffsets.KneeForwardDistance", "LimbOffsets.LeftKneeOffset", "LimbOffsets.RightKneeOffset"),
                Group("Hand And Foot Offsets", "LimbOffsets.LeftHandOffset", "LimbOffsets.RightHandOffset", "LimbOffsets.LeftHandRotationOffset", "LimbOffsets.RightHandRotationOffset", "LimbOffsets.LeftFootOffset", "LimbOffsets.RightFootOffset", "LimbOffsets.LeftFootRotationOffset", "LimbOffsets.RightFootRotationOffset"),
                Group("Foot Placement", "FootPlacementOptions.EnableLeftFootPlacer", "FootPlacementOptions.EnableRightFootPlacer", "FootPlacementOptions.RaycastStartHeight", "FootPlacementOptions.RaycastDistance", "FootPlacementOptions.RaycastSideOffset", "FootPlacementOptions.SpeedForwardRaycastFactor", "FootPlacementOptions.FootGroundOffset", "FootPlacementOptions.BlockHorizontalMovement", "FootPlacementOptions.EnableSlopeAlignment", "FootPlacementOptions.SpeedThreshold", "FootPlacementOptions.AcquireSmoothTime", "FootPlacementOptions.ReleaseSmoothTime", "FootPlacementOptions.RotationSmoothTime", "FootPlacementOptions.BlendSmoothTime"),
                Group("Rev Animation", "RevOptions.Target", "RevOptions.PivotAxis", "RevOptions.MaxAngle", "RevOptions.EnableTargetRotation", "RevOptions.ResponseTime", "RevOptions.ReleaseTime"),
                Group("Body Inertia", "BodyInertiaOptions.EnableSpineLean", "BodyInertiaOptions.EnableHipsLean", "BodyInertiaOptions.EnableHipsMovement", "BodyInertiaOptions.SpringFrequency", "BodyInertiaOptions.SpringDamping", "BodyInertiaOptions.SpineForwardLeanIntensity", "BodyInertiaOptions.SpineSideLeanIntensity", "BodyInertiaOptions.MaxSpineForwardLean", "BodyInertiaOptions.MaxSpineBackwardLean", "BodyInertiaOptions.MaxSpineSideLean", "BodyInertiaOptions.HipsForwardLeanIntensity", "BodyInertiaOptions.HipsSideLeanIntensity", "BodyInertiaOptions.MaxHipsForwardLean", "BodyInertiaOptions.MaxHipsBackwardLean", "BodyInertiaOptions.MaxHipsSideLean", "BodyInertiaOptions.HipsVerticalIntensity", "BodyInertiaOptions.HipsForwardIntensity", "BodyInertiaOptions.MaxHipsUpDistance", "BodyInertiaOptions.MaxHipsDownDistance", "BodyInertiaOptions.MaxHipsForwardDistance", "BodyInertiaOptions.MaxHipsBackwardDistance"),
                Group("Hips Curve Movement", "HipsCurveOptions.EnableHipsCurveMovement", "HipsCurveOptions.EnableSpineSideLean", "HipsCurveOptions.SideDistance", "HipsCurveOptions.DownDistance", "HipsCurveOptions.LeanAngle", "HipsCurveOptions.MinKneeDistance", "HipsCurveOptions.SpeedReference", "HipsCurveOptions.SmoothTime"),
                Group("First Person Camera", "FirstPersonCameraOptions.FieldOfView", "FirstPersonCameraOptions.EnableHeadFollow", "FirstPersonCameraOptions.EnableFreeLook", "FirstPersonCameraOptions.MaxHorizontalAngle", "FirstPersonCameraOptions.MaxUpAngle", "FirstPersonCameraOptions.MaxDownAngle", "FirstPersonCameraOptions.LookSmoothTime", "FirstPersonCameraOptions.ReturnDelay", "FirstPersonCameraOptions.ReturnSpeed"));

            if (vehicleType == JUVehicleType.Car)
            {
                Override(module, "CharacterExitingPosition", new Vector3(-2, 0.5f, 0));
                Override(module, "AnimationWeights.FrontalLeanWeight", 0);
                Override(module, "AnimationWeights.SideLeanWeight", 0.5f);
            }
            else
            {
                Override(module, "CharacterExitingPosition", new Vector3(-1, 0, 0));
                Override(module, "AnimationWeights.FootPlacement", vehicleType == JUVehicleType.Motorcycle);
            }

            module.IsLocked = true;
            return module;
        }

        private static JUComponentModule CreateNitroModule()
        {
            return Module(typeof(JUVehicleNitro), JUModuleCategory.VehicleAbility, false,
                Group("Nitro", "NitroEnabled", "UseDefaultControls", "UseOnlyGrounded", "ApplyForceMode"),
                Group("Boost", "Settings.Force", "Settings.ForceMultiplier", "Settings.MinAmountToUse", "Settings.UseSpeed"),
                Group("Reload", "Settings.AutomaticReload", "Settings.StartReloadDelay", "Settings.ReloadTime"));
        }

        private static JUComponentModule CreateWheelieModule(Object vehicleInputs)
        {
            JUComponentModule module = Module(typeof(JUVehicleWheelieAbility), JUModuleCategory.VehicleAbility, false,
                Group("Wheelie", "InputAsset", "MaxWheelieAngle", "WheelieIncreaseSpeed", "WheelieDecreaseSpeed", "MinWheelieDecay", "WheelieDamper", "RotationAffectWheelie"),
                Group("Start And Cancel", "StartGroundDistance", "ReverseCancelSpeed"),
                Group("Point Of No Return", "EnablePointOfNoReturn", "PointOfNoReturnAngle", "TipBackStartSpeed", "TipBackSpeedGain"),
                Group("Wheelie Rotation", "WheelieRotationStiffness", "WheelieLeanSpeed", "MaxWheelieLeanAngle", "MaxWheelieTurnSpeed", "LeanTurnSpeedMultiplier"),
                Group("Extra Wheelie Angle", "ExtraWheelieAngle", "ExtraAngleBlendRange", "ExtraAngleSmoothSpeed", "RagdollAngle"),
                Group("Rear Wheel Support", "SupportActivationAngle", "SupportSphereRadius", "SupportPositionOffset", "SupportAcceleration", "SupportMaxSpeed", "UseSupportLateralGrip", "SupportLateralGrip", "GroundCheckExtraDistance"),
                Group("Rear Wheel Sync", "SyncRearWheelWithSpeed", "WheelSyncSteps", "WheelSyncMaxTorque"),
                Group("Steering", "WheelieInvertSteer"));

            Override(module, "InputAsset", vehicleInputs);
            Override(module, "WheelieIncreaseSpeed", 80);
            Override(module, "WheelieDecreaseSpeed", 100);
            Override(module, "MinWheelieDecay", 0.33f);
            Override(module, "WheelieDamper", 0);
            Override(module, "WheelieRotationStiffness", 6);
            Override(module, "WheelieLeanSpeed", 5);
            Override(module, "MaxWheelieLeanAngle", 40);
            Override(module, "MaxWheelieTurnSpeed", 100);
            Override(module, "LeanTurnSpeedMultiplier", 2);
            Override(module, "ExtraAngleSmoothSpeed", 3);
            Override(module, "ExtraWheelieAngle", 30);
            Override(module, "RagdollAngle", 114.4f);
            Override(module, "SupportMaxSpeed", 10);
            Override(module, "SupportLateralGrip", 400);

            return module;
        }

        private static JUComponentModule CreateTailStrikeModule()
        {
            JUComponentModule module = Module(typeof(JUVehicleTailStrike), JUModuleCategory.VehicleAbility, false,
                Group("Scrape", "ScrapeMinSpeed", "ScrapeEffectHoldTime"),
                Group("Death Wobble", "WobbleImpactSpeed", "ContactWobbleIntensity", "WobbleFrequency", "WobbleRollAngle", "WobbleYawAngle", "WobbleDuration", "WobbleFallIntensity", "WobbleFallTime"),
                Group("Crash", "CrashImpactSpeed"),
                Group("Wheelie", "WheelieAngleDropOnHit", "ContactWheelieDropSpeed", "WobbleWheelieDropSpeed"));

            Override(module, "WobbleImpactSpeed", 2);
            Override(module, "WobbleFrequency", 8);
            Override(module, "CrashImpactSpeed", 7);

            return module;
        }

        private static JUComponentModule CreateSkidmarkModule()
        {
            JUComponentModule module = Module(typeof(JUSkidmarkSystem), JUModuleCategory.VehicleAbility, true,
                Group("Skid Marks", "skidmarkPrefab", "skidThreshold", "skidSpawnRate", "skidOffset", "driftFactor", "brakeThreshold", "rpmThreshold", "InvertSkidDirection"),
                Group("Audio", "SkidAudioClip", "MaxVolume", "AudioSpeed"));

            Override(module, "skidmarkPrefab", LoadAsset<GameObject>(SkidmarkPrefabPath));
            Override(module, "skidThreshold", 1);
            Override(module, "driftFactor", 0.8f);
            Override(module, "InvertSkidDirection", true);
            Override(module, "SkidAudioClip", LoadVehicleClip("skidsound.ogg"));
            Override(module, "MaxVolume", 2);
            Override(module, "AudioSpeed", 15);

            return module;
        }

        private static JUComponentModule CreateWheelColliderHelperModule()
        {
            JUComponentModule module = Module(typeof(JUWheelColliderHelper), JUModuleCategory.VehicleAbility, false,
                Group("Anti Stuck", "useWheelAntiStuck", "UseRightHit", "UseLeftHit", "Speed", "RaycastLayerMask", "raysNumber", "raysMaxAngle", "wheelWidth"));

            Override(module, "RaycastLayerMask", Mask("Default", "Terrain", "Walls"));
            Override(module, "raysNumber", 16);

            return module;
        }

        private static JUComponentModule CreateVehicleAIModule()
        {
            JUComponentModule module = Module(typeof(VehicleAI), JUModuleCategory.VehicleAI, false,
                Group("Destination", "EnablePathfinding", "RecalculatePathRefreshRate", "Destination"),
                Group("Path Locomotion", "DistanceToContinuePath", "VehicleDesacelerationIntensity", "CheckNearestPointOnPath", "OnEndPath"),
                Group("Front Check", "FrontCheck.OriginPosition", "FrontCheck.RayMaxDistance", "FrontCheck.RayLayerMask"));

            Override(module, "DistanceToContinuePath", 8);
            Override(module, "VehicleDesacelerationIntensity", 1000);
            Override(module, "OnEndPath", (int)WaypointPath.OnEndPathAction.RestartPath);
            Override(module, "FrontCheck.OriginPosition", new Vector3(0, 0.5f, 2));
            Override(module, "FrontCheck.RayMaxDistance", 2);
            Override(module, "FrontCheck.RayLayerMask", Mask("Default", "Vehicle", "Terrain", "Walls"));

            return module;
        }
        #endregion

        #region FACTORY
        private static JUComponentModule Module(Type componentType, JUModuleCategory category, bool enabled, params JUPropertyOverride[][] groups)
        {
            JUComponentModule module = new JUComponentModule
            {
                ComponentTypeName = componentType.FullName,
                Category = category,
                Enabled = enabled
            };

            foreach (JUPropertyOverride[] group in groups)
            {
                foreach (JUPropertyOverride property in group)
                {
                    Type fieldType = JUCharacterProfileSerializer.FindFieldType(componentType, property.PropertyPath);
                    if (JUCharacterProfileSerializer.TryGetPropertyType(fieldType, out property.Type)) module.Properties.Add(property);
                }
            }

            ReadScriptDefaults(componentType, module);
            return module;
        }

        private static void ReadScriptDefaults(Type componentType, JUComponentModule module)
        {
            GameObject temporaryObject = EditorUtility.CreateGameObjectWithHideFlags("Vehicle Defaults", HideFlags.HideAndDontSave);
            bool enabled = module.Enabled;

            try
            {
                temporaryObject.AddComponent<BoxCollider>();
                if (!typeof(JUVehicle).IsAssignableFrom(componentType)) temporaryObject.AddComponent<CarController>();

                temporaryObject.AddComponent(componentType);
                JUCharacterProfileSerializer.CaptureModule(temporaryObject, module, new JUProfileReport());
            }
            finally
            {
                Object.DestroyImmediate(temporaryObject);
                module.Enabled = enabled;
            }
        }

        private static JUPropertyOverride[] Group(string group, params string[] propertyPaths)
        {
            JUPropertyOverride[] properties = new JUPropertyOverride[propertyPaths.Length];

            for (int i = 0; i < propertyPaths.Length; i++)
            {
                properties[i] = new JUPropertyOverride(group, propertyPaths[i], JUPropertyType.Bool);
            }

            return properties;
        }

        private static void Override(JUComponentModule module, string propertyPath, object value)
        {
            JUPropertyOverride property = module.FindProperty(propertyPath);
            if (property == null) return;

            switch (property.Type)
            {
                case JUPropertyType.Bool:
                    property.BoolValue = (bool)value;
                    break;
                case JUPropertyType.Integer:
                case JUPropertyType.Enum:
                case JUPropertyType.LayerMask:
                    property.IntValue = Convert.ToInt32(value);
                    break;
                case JUPropertyType.Float:
                    property.FloatValue = Convert.ToSingle(value);
                    break;
                case JUPropertyType.String:
                    property.StringValue = (string)value;
                    break;
                case JUPropertyType.Vector2:
                case JUPropertyType.Vector3:
                    property.VectorValue = (Vector3)value;
                    break;
                case JUPropertyType.ObjectReference:
                    property.ObjectValue = value as Object;
                    break;
                case JUPropertyType.AnimationCurve:
                    property.CurveValue = (AnimationCurve)value;
                    break;
            }
        }

        private static int Mask(params string[] layerNames)
        {
            return LayerMask.GetMask(layerNames);
        }
        #endregion
    }
}

#endif
