#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using JUTPS.VehicleSystem;
using UnityEngine;

namespace JUTPSEditor
{
    public enum JUVehicleType { Car, Motorcycle, Bicycle, Hover }

    public enum JUWheelSide { Left, Right, Center }

    public enum JUDriverPoint { CharacterPosition, LeftHand, RightHand, LeftFoot, RightFoot, FirstPersonCamera, RevPivot }

    [Serializable]
    public class JUVehicleBodySettings
    {
        public float Mass = 900;
        public float Drag;
        public float AngularDrag = 0.05f;
        public RigidbodyInterpolation Interpolation = RigidbodyInterpolation.None;
        public CollisionDetectionMode CollisionDetection = CollisionDetectionMode.ContinuousSpeculative;
        public bool GenerateBodyCollider = true;
        public string VehicleTag = "Vehicle";
        public int VehicleLayer;
    }

    [Serializable]
    public class JUWheelFriction
    {
        public float ExtremumSlip;
        public float ExtremumValue;
        public float AsymptoteSlip;
        public float AsymptoteValue;
        public float Stiffness;

        public JUWheelFriction(float extremumSlip, float extremumValue, float asymptoteSlip, float asymptoteValue, float stiffness)
        {
            ExtremumSlip = extremumSlip;
            ExtremumValue = extremumValue;
            AsymptoteSlip = asymptoteSlip;
            AsymptoteValue = asymptoteValue;
            Stiffness = stiffness;
        }

        public WheelFrictionCurve ToCurve()
        {
            return new WheelFrictionCurve
            {
                extremumSlip = ExtremumSlip,
                extremumValue = ExtremumValue,
                asymptoteSlip = AsymptoteSlip,
                asymptoteValue = AsymptoteValue,
                stiffness = Stiffness
            };
        }

        public static JUWheelFriction FromCurve(WheelFrictionCurve curve)
        {
            return new JUWheelFriction(curve.extremumSlip, curve.extremumValue, curve.asymptoteSlip, curve.asymptoteValue, curve.stiffness);
        }
    }

    [Serializable]
    public class JUWheelColliderSettings
    {
        public float Radius = 0.35f;
        public float Mass = 20;
        public float WheelDampingRate = 0.25f;
        public float SuspensionDistance = 0.25f;
        public float ForceAppPointDistance;
        public float Spring = 35000;
        public float Damper = 4500;
        [Range(0, 1)] public float TargetPosition = 0.5f;
        public JUWheelFriction ForwardFriction = new JUWheelFriction(0.4f, 1, 0.8f, 0.5f, 1);
        public JUWheelFriction SidewaysFriction = new JUWheelFriction(0.2f, 2, 0.5f, 0.75f, 1);
    }

    [Serializable]
    public class JUAxleSettings
    {
        [Range(0, 1)] public float ThrottleInfluence = 1;
        [Range(0, 1)] public float BrakeInfluence = 1;
        [Range(-180, 180)] public float MaxSteerAngle;
    }

    // Paths from the vehicle root.
    [Serializable]
    public class JUWheelEntry
    {
        public string Path;
        public int AxleIndex;
        public JUWheelSide Side;
    }

    [Serializable]
    public class JUDriverPointData
    {
        public JUDriverPoint Point;
        public string ParentPath;
        public Vector3 LocalPosition;
        public Quaternion LocalRotation = Quaternion.identity;
    }

    [Serializable]
    public class JUInteractionAreaData
    {
        public bool HasData;
        public Vector3 Center;
        public Vector3 Size = Vector3.one;
    }

    // The green axis (Y) points to the driver.
    [Serializable]
    public class JUSteeringPivotData
    {
        public bool HasData;
        public Vector3 PositionOffset;
        public Quaternion LocalRotation = Quaternion.identity;
    }

    // The fork axis points up the fork.
    [Serializable]
    public class JUVisualSuspensionData
    {
        public bool EnableVisualSuspension = true;
        public float MaxCompression = 0.1f;
        public float MaxExtension = 0.1f;

        public bool HasForkAxis;
        public Vector3 ForkAxis = Vector3.up;

        public bool HasSwingarmPivot;
        public Vector3 SwingarmPivotOffset;
    }

    [Serializable]
    public class JUVehiclePartPaths
    {
        public string SteeringWheel;
        public string PedalBar;
        public string LeftPedal;
        public string RightPedal;
        public string TailStrike;
        public string WheelieVisualPivot;
        public string FrontFork;
        public string Swingarm;
    }

    [CreateAssetMenu(fileName = "Vehicle Setup Profile", menuName = "JU TPS/Vehicle Setup Profile")]
    public class JUVehicleSetupProfile : ScriptableObject
    {
        [Header("Vehicle")]
        public JUVehicleType VehicleType;
        public JUVehicleBodySettings Body = new JUVehicleBodySettings();
        public List<JUComponentModule> Modules = new List<JUComponentModule>();
        public List<JUVehicleEngineSound.EngineSoundLayer> EngineSoundLayers = new List<JUVehicleEngineSound.EngineSoundLayer>();

        [Header("Wheels")]
        public JUWheelColliderSettings WheelColliders = new JUWheelColliderSettings();
        public List<JUAxleSettings> Axles = new List<JUAxleSettings>();
        public List<JUWheelEntry> Wheels = new List<JUWheelEntry>();

        [Header("Driver And Parts")]
        public List<JUDriverPointData> DriverPoints = new List<JUDriverPointData>();
        public JUInteractionAreaData InteractionArea = new JUInteractionAreaData();
        public JUVehiclePartPaths Parts = new JUVehiclePartPaths();
        public JUSteeringPivotData SteeringPivot = new JUSteeringPivotData();
        public JUVisualSuspensionData VisualSuspension = new JUVisualSuspensionData();

        public string ControllerTypeName => JUVehicleModuleCatalog.GetControllerTypeName(VehicleType);
        public bool HasWheels => VehicleType != JUVehicleType.Hover;
        public bool IsTwoWheeler => VehicleType == JUVehicleType.Motorcycle || VehicleType == JUVehicleType.Bicycle;

        private void Reset()
        {
            ResetToDefaults(JUVehicleType.Car);
        }

        #region DEFAULTS
        public void ResetToDefaults(JUVehicleType vehicleType)
        {
            VehicleType = vehicleType;
            Modules = JUVehicleModuleCatalog.CreateDefaultModules(vehicleType);
            ResetTypeSettings();

            EngineSoundLayers = new List<JUVehicleEngineSound.EngineSoundLayer>();
            Wheels = new List<JUWheelEntry>();
            DriverPoints = new List<JUDriverPointData>();
            InteractionArea = new JUInteractionAreaData();
            Parts = new JUVehiclePartPaths();
            SteeringPivot = new JUSteeringPivotData();
            VisualSuspension = new JUVisualSuspensionData();
        }

        public void ChangeVehicleType(JUVehicleType vehicleType)
        {
            VehicleType = vehicleType;
            List<JUComponentModule> defaultModules = JUVehicleModuleCatalog.CreateDefaultModules(vehicleType);

            Modules.RemoveAll(module => JUVehicleModuleCatalog.IsController(module.ComponentTypeName));
            Modules.Insert(0, defaultModules[0]);

            foreach (JUComponentModule defaultModule in defaultModules)
            {
                JUComponentModule module = FindModule(defaultModule.ComponentTypeName);

                if (module == null)
                {
                    Modules.Add(defaultModule);
                }
                else
                {
                    module.Enabled = defaultModule.Enabled;
                }
            }

            ResetTypeSettings();
        }

        private void ResetTypeSettings()
        {
            Body = JUVehicleModuleCatalog.CreateBodySettings(VehicleType);
            WheelColliders = JUVehicleModuleCatalog.CreateWheelColliderSettings(VehicleType);
            Axles = JUVehicleModuleCatalog.CreateAxleSettings(VehicleType);
        }
        #endregion

        #region MODULES
        public int CountMissingDefaultModules(JUModuleCategory category)
        {
            int missingModuleCount = 0;

            foreach (string componentTypeName in JUVehicleModuleCatalog.GetModuleTypeNames(VehicleType, category))
            {
                if (FindModule(componentTypeName) == null) missingModuleCount++;
            }

            return missingModuleCount;
        }

        public int AddMissingDefaultModules(JUModuleCategory category)
        {
            int addedModuleCount = 0;

            foreach (JUComponentModule defaultModule in JUVehicleModuleCatalog.CreateDefaultModules(VehicleType))
            {
                if (defaultModule.Category != category || FindModule(defaultModule.ComponentTypeName) != null) continue;

                Modules.Add(defaultModule);
                addedModuleCount++;
            }

            return addedModuleCount;
        }

        public int UpdateDefaultVariables()
        {
            int changedVariableCount = 0;

            foreach (JUComponentModule defaultModule in JUVehicleModuleCatalog.CreateDefaultModules(VehicleType))
            {
                JUComponentModule module = FindModule(defaultModule.ComponentTypeName);
                if (module != null) changedVariableCount += JUCharacterSetupProfile.MergeDefaultProperties(module, defaultModule);
            }

            return changedVariableCount;
        }

        public JUComponentModule FindModule(string componentTypeName)
        {
            return Modules.Find(module => module.ComponentTypeName == componentTypeName);
        }

        public bool IsModuleEnabled(string componentTypeName)
        {
            JUComponentModule module = FindModule(componentTypeName);
            return module != null && module.Enabled;
        }
        #endregion

        #region WHEELS
        public int AxleCount
        {
            get
            {
                int axleCount = 0;

                foreach (JUWheelEntry wheel in Wheels)
                {
                    axleCount = Mathf.Max(axleCount, wheel.AxleIndex + 1);
                }

                return axleCount;
            }
        }

        public JUAxleSettings GetAxle(int axleIndex)
        {
            while (Axles.Count <= axleIndex)
            {
                Axles.Add(new JUAxleSettings());
            }

            return Axles[axleIndex];
        }
        #endregion

        #region DRIVER POINTS
        public JUDriverPointData FindDriverPoint(JUDriverPoint point)
        {
            return DriverPoints.Find(pointData => pointData.Point == point);
        }

        public JUDriverPointData GetDriverPoint(JUDriverPoint point)
        {
            JUDriverPointData pointData = FindDriverPoint(point);
            if (pointData != null) return pointData;

            pointData = new JUDriverPointData { Point = point };
            DriverPoints.Add(pointData);

            return pointData;
        }
        #endregion
    }
}

#endif
