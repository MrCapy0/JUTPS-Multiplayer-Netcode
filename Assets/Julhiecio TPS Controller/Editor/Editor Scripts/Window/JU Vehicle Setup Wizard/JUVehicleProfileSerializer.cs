#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using JUTPS.AI;
using JUTPS.FX;
using JUTPS.VehicleSystem;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JUTPSEditor
{
    public static class JUVehicleProfileSerializer
    {
        #region APPLY
        public static JUProfileReport SetupVehicle(GameObject vehicle, JUVehicleSetupProfile profile, bool isRemovingDisabledScripts)
        {
            JUProfileReport report = new JUProfileReport();
            JUVehicleParts parts = new JUVehicleParts(vehicle, profile);

            JUVehicleStructureUtility.SetupBody(vehicle, profile.Body, parts.Wheels, report);

            if (profile.HasWheels) parts = JUVehicleWheelUtility.BuildWheelColliders(vehicle, profile, report);

            JUVehicleSteeringUtility.SetupSteeringPivot(parts, profile, report);
            JUVehicleSteeringUtility.PutFrontWheelInPivot(parts, profile, report);
            ApplyModules(vehicle, profile, parts, null, report);
            RemoveOtherControllers(vehicle, profile, report);

            if (profile.HasWheels) JUVehicleWheelUtility.AssignWheelsToController(vehicle, profile, parts, report);

            JUVehicleSuspensionUtility.SetupVisualSuspension(parts, profile, report);
            BuildDriverPoints(vehicle, profile, parts, report);
            LinkReferences(vehicle, parts, report);
            LinkVehicleAI(vehicle, profile);

            if (isRemovingDisabledScripts) JUModuleRemovalUtility.RemoveDisabledModules(vehicle, profile.Modules, null, report);

            return report;
        }

        public static JUProfileReport GenerateWheelColliders(GameObject vehicle, JUVehicleSetupProfile profile)
        {
            JUProfileReport report = new JUProfileReport();
            JUVehicleParts parts = JUVehicleWheelUtility.BuildWheelColliders(vehicle, profile, report);

            JUVehicleWheelUtility.AssignWheelsToController(vehicle, profile, parts, report);
            LinkReferences(vehicle, parts, report);

            return report;
        }

        public static JUProfileReport ApplyCategory(GameObject vehicle, JUVehicleSetupProfile profile, JUModuleCategory category, bool isRemovingDisabledScripts)
        {
            JUProfileReport report = new JUProfileReport();
            JUVehicleParts parts = new JUVehicleParts(vehicle, profile);

            if (category == JUModuleCategory.VehicleDriver) JUVehicleSteeringUtility.SetupSteeringPivot(parts, profile, report);

            ApplyModules(vehicle, profile, parts, category, report);

            if (category == JUModuleCategory.VehicleDriver) BuildDriverPoints(vehicle, profile, parts, report);

            LinkReferences(vehicle, parts, report);

            if (category == JUModuleCategory.VehicleAI) LinkVehicleAI(vehicle, profile);
            if (isRemovingDisabledScripts) JUModuleRemovalUtility.RemoveDisabledModules(vehicle, profile.Modules, category, report);

            return report;
        }

        public static JUProfileReport CreateSteeringPivot(GameObject vehicle, JUVehicleSetupProfile profile)
        {
            JUProfileReport report = new JUProfileReport();
            JUVehicleParts parts = new JUVehicleParts(vehicle, profile);

            if (JUVehicleSteeringUtility.SetupSteeringPivot(parts, profile, report) == null) return report;

            JUVehicleStructureUtility.MoveHandsIntoSteeringPivot(vehicle.GetComponent<JUVehicleCharacterIK>(), parts, report);
            LinkSteerWheel(vehicle, parts, report);

            return report;
        }

        public static JUProfileReport PutFrontWheelInHandlebar(GameObject vehicle, JUVehicleSetupProfile profile)
        {
            JUVehicleParts parts = new JUVehicleParts(vehicle, profile);
            bool hadPivot = parts.SteeringPivot != null;
            JUProfileReport report = hadPivot ? new JUProfileReport() : CreateSteeringPivot(vehicle, profile);

            if (hadPivot) JUVehicleStructureUtility.MoveHandsIntoSteeringPivot(vehicle.GetComponent<JUVehicleCharacterIK>(), parts, report);

            parts = new JUVehicleParts(vehicle, profile);

            JUVehicleSteeringUtility.PutFrontWheelInPivot(parts, profile, report);
            JUVehicleWheelUtility.AssignWheelsToController(vehicle, profile, parts, report);

            return report;
        }

        public static JUProfileReport SetupVisualSuspension(GameObject vehicle, JUVehicleSetupProfile profile)
        {
            JUVehicleParts parts = new JUVehicleParts(vehicle, profile);
            bool needsForkInPivot = JUVehicleSuspensionUtility.NeedsForkInPivot(parts, profile);
            JUProfileReport report = needsForkInPivot ? PutFrontWheelInHandlebar(vehicle, profile) : new JUProfileReport();

            if (!needsForkInPivot) JUVehicleStructureUtility.MoveHandsIntoSteeringPivot(vehicle.GetComponent<JUVehicleCharacterIK>(), parts, report);

            JUVehicleSuspensionUtility.SetupVisualSuspension(new JUVehicleParts(vehicle, profile), profile, report);

            return report;
        }

        private static void ApplyModules(GameObject vehicle, JUVehicleSetupProfile profile, JUVehicleParts parts, JUModuleCategory? category, JUProfileReport report)
        {
            foreach (JUComponentModule module in profile.Modules)
            {
                if (!module.Enabled || (category.HasValue && module.Category != category.Value)) continue;

                if (!profile.HasWheels && JUVehicleModuleCatalog.IsWheeledOnly(module.ComponentTypeName))
                {
                    report.Warnings.Add($"{module.DisplayName} only works on vehicles with wheels and was skipped.");
                    continue;
                }

                foreach (GameObject target in GetModuleTargets(vehicle, profile, parts, module, report))
                {
                    PrepareModuleTarget(target, module);
                    JUCharacterProfileSerializer.ApplyModule(target, module, report);
                    if (module.ComponentTypeName == JUVehicleModuleCatalog.EngineSoundType) ApplyEngineSoundLayers(target, profile);
                }
            }
        }

        private static void ApplyEngineSoundLayers(GameObject vehicle, JUVehicleSetupProfile profile)
        {
            if (profile.EngineSoundLayers.Count == 0) return;

            JUVehicleEngineSound engineSound = vehicle.GetComponent<JUVehicleEngineSound>();

            Undo.RecordObject(engineSound, "Apply Engine Sound Layers");
            engineSound.Layers = profile.EngineSoundLayers.ConvertAll(CopyEngineSoundLayer).ToArray();
            PrefabUtility.RecordPrefabInstancePropertyModifications(engineSound);
        }

        private static JUVehicleEngineSound.EngineSoundLayer CopyEngineSoundLayer(JUVehicleEngineSound.EngineSoundLayer layer)
        {
            return new JUVehicleEngineSound.EngineSoundLayer
            {
                Clip = layer.Clip,
                RecordedRPM = layer.RecordedRPM,
                IsOffThrottle = layer.IsOffThrottle
            };
        }

        private static List<GameObject> GetModuleTargets(GameObject vehicle, JUVehicleSetupProfile profile, JUVehicleParts parts, JUComponentModule module, JUProfileReport report)
        {
            List<GameObject> targets = new List<GameObject>();

            switch (JUVehicleModuleCatalog.GetPlacement(module.ComponentTypeName))
            {
                case JUModulePlacement.InteractionArea:
                    targets.Add(GetInteractionArea(vehicle, profile, report).gameObject);
                    break;
                case JUModulePlacement.WheelColliders:
                    foreach (WheelCollider wheelCollider in parts.GetWheelColliders())
                    {
                        targets.Add(wheelCollider.gameObject);
                    }

                    if (targets.Count == 0) report.Warnings.Add($"{module.DisplayName} goes on the wheel colliders. Generate the wheel colliders first.");
                    break;
                case JUModulePlacement.PedalBar:
                    AddPartTarget(targets, parts.PedalBar, module, "pedal bar", report);
                    break;
                case JUModulePlacement.TailStrike:
                    AddPartTarget(targets, parts.TailStrike, module, "tail", report);
                    break;
                default:
                    targets.Add(vehicle);
                    break;
            }

            return targets;
        }

        private static void AddPartTarget(List<GameObject> targets, Transform part, JUComponentModule module, string partName, JUProfileReport report)
        {
            if (part != null)
            {
                targets.Add(part.gameObject);
                return;
            }

            report.Warnings.Add($"{module.DisplayName} was skipped because the {partName} is not assigned in the Vehicle Setup tab.");
        }

        private static void PrepareModuleTarget(GameObject target, JUComponentModule module)
        {
            if (module.ComponentTypeName == JUVehicleModuleCatalog.TailStrikeType && target.GetComponent<Collider>() == null)
            {
                Undo.AddComponent<BoxCollider>(target);
            }

            if (module.ComponentTypeName == JUVehicleModuleCatalog.SkidmarkType && target.GetComponent<AudioSource>() == null)
            {
                AddAudioSource(target, isLoop: false);
            }
        }

        private static Transform GetInteractionArea(GameObject vehicle, JUVehicleSetupProfile profile, JUProfileReport report)
        {
            Transform interactionArea = JUVehicleStructureUtility.FindInteractionArea(vehicle);

            if (interactionArea == null)
            {
                return JUVehicleStructureUtility.CreateInteractionArea(vehicle, profile.InteractionArea, JUVehicleStructureUtility.GetBodyBounds(vehicle, null), report);
            }

            JUVehicleStructureUtility.ApplyInteractionArea(interactionArea, profile.InteractionArea);
            return interactionArea;
        }

        private static void RemoveOtherControllers(GameObject vehicle, JUVehicleSetupProfile profile, JUProfileReport report)
        {
            if (!JUCharacterProfileSerializer.HasComponent(vehicle, profile.ControllerTypeName)) return;

            foreach (JUVehicle otherController in vehicle.GetComponents<JUVehicle>())
            {
                if (otherController.GetType().FullName == profile.ControllerTypeName) continue;

                report.Warnings.Add($"{otherController.GetType().Name} was removed because the profile uses {JUVehicleModuleCatalog.GetDisplayName(profile.ControllerTypeName)}.");
                Undo.DestroyObjectImmediate(otherController);
            }
        }

        private static void BuildDriverPoints(GameObject vehicle, JUVehicleSetupProfile profile, JUVehicleParts parts, JUProfileReport report)
        {
            JUVehicleCharacterIK characterIK = vehicle.GetComponent<JUVehicleCharacterIK>();
            if (characterIK != null) JUVehicleStructureUtility.BuildDriverPoints(characterIK, profile, parts, report);
        }

        private static AudioSource AddAudioSource(GameObject target, bool isLoop)
        {
            AudioSource audioSource = Undo.AddComponent<AudioSource>(target);
            audioSource.playOnAwake = false;
            audioSource.loop = isLoop;
            audioSource.spatialBlend = 1;

            return audioSource;
        }
        #endregion

        #region REFERENCES
        private static void LinkReferences(GameObject vehicle, JUVehicleParts parts, JUProfileReport report)
        {
            LinkSteerWheel(vehicle, parts, report);
            LinkEngineSound(vehicle);
            LinkWheelie(vehicle, parts);
            LinkBikePedal(vehicle, parts);
            LinkWheelComponents(parts);
        }

        private static void LinkSteerWheel(GameObject vehicle, JUVehicleParts parts, JUProfileReport report)
        {
            JUVehicleSteerWheel steerWheel = vehicle.GetComponent<JUVehicleSteerWheel>();
            if (steerWheel == null) return;

            SerializedObject serializedSteerWheel = new SerializedObject(steerWheel);

            SetReference(serializedSteerWheel, "SteeringWheel", parts.SteeringPivot != null ? parts.SteeringPivot : parts.SteeringWheel);
            SetReference(serializedSteerWheel, "ReferenceWheel", GetCollider(parts.FrontWheel));

            serializedSteerWheel.ApplyModifiedProperties();

            if (steerWheel.SteeringWheel == null)
            {
                report.Warnings.Add("JU Vehicle Steer Wheel has no steering wheel. Assign it in the Vehicle Setup tab.");
            }
        }

        private static void LinkEngineSound(GameObject vehicle)
        {
            JUVehicleEngineSound engineSound = vehicle.GetComponent<JUVehicleEngineSound>();
            if (engineSound == null) return;

            SerializedObject serializedEngineSound = new SerializedObject(engineSound);

            LinkAudioSource(vehicle, serializedEngineSound, "StartMotorAudioSource", engineSound.StartMotorAudioClip, isLoop: false);
            LinkAudioSource(vehicle, serializedEngineSound, "MotorLoopAudioSource", engineSound.MotorLoopAudioClip, isLoop: true);
            LinkAudioSource(vehicle, serializedEngineSound, "RevAudioSource", engineSound.RevAudioClip, isLoop: false);

            serializedEngineSound.ApplyModifiedProperties();
        }

        private static void LinkAudioSource(GameObject vehicle, SerializedObject serializedEngineSound, string sourcePath, AudioClip clip, bool isLoop)
        {
            SerializedProperty sourceProperty = serializedEngineSound.FindProperty(sourcePath);
            if (sourceProperty == null || sourceProperty.objectReferenceValue != null || clip == null) return;

            sourceProperty.objectReferenceValue = AddAudioSource(vehicle, isLoop);
        }

        private static void LinkWheelie(GameObject vehicle, JUVehicleParts parts)
        {
            JUVehicleWheelieAbility wheelie = vehicle.GetComponent<JUVehicleWheelieAbility>();
            if (wheelie == null) return;

            SerializedObject serializedWheelie = new SerializedObject(wheelie);

            SetReference(serializedWheelie, "RearWheel", GetCollider(parts.RearWheel));
            SetReference(serializedWheelie, "VisualPivot", parts.WheelieVisualPivot);

            serializedWheelie.ApplyModifiedProperties();
        }

        private static void LinkBikePedal(GameObject vehicle, JUVehicleParts parts)
        {
            BikePedal bikePedal = vehicle.GetComponentInChildren<BikePedal>(true);
            if (bikePedal == null) return;

            JUVehicleCharacterIK characterIK = vehicle.GetComponent<JUVehicleCharacterIK>();
            SerializedObject serializedBikePedal = new SerializedObject(bikePedal);

            SetReference(serializedBikePedal, "Bike", vehicle.GetComponent<MotorcycleController>());
            SetReference(serializedBikePedal, "BackWheel", GetCollider(parts.RearWheel));
            SetReference(serializedBikePedal, "LeftPedal", parts.LeftPedal);
            SetReference(serializedBikePedal, "RightPedal", parts.RightPedal);

            if (characterIK != null)
            {
                SetReference(serializedBikePedal, "LeftFootTarget", JUVehicleStructureUtility.GetDriverTarget(characterIK, JUDriverPoint.LeftFoot));
                SetReference(serializedBikePedal, "RightFootTarget", JUVehicleStructureUtility.GetDriverTarget(characterIK, JUDriverPoint.RightFoot));
            }

            serializedBikePedal.ApplyModifiedProperties();
        }

        private static void LinkWheelComponents(JUVehicleParts parts)
        {
            foreach (JUWheelParts wheel in parts.Wheels)
            {
                if (wheel.Collider == null) continue;

                JUSkidmarkSystem skidmark = wheel.Collider.GetComponent<JUSkidmarkSystem>();

                if (skidmark != null)
                {
                    SerializedObject serializedSkidmark = new SerializedObject(skidmark);
                    SetReference(serializedSkidmark, "wheelCollider", wheel.Collider);
                    SetReference(serializedSkidmark, "SkidAudioSource", wheel.Collider.GetComponent<AudioSource>());
                    serializedSkidmark.ApplyModifiedProperties();
                }

                JUWheelColliderHelper wheelColliderHelper = wheel.Collider.GetComponent<JUWheelColliderHelper>();

                if (wheelColliderHelper != null)
                {
                    SerializedObject serializedHelper = new SerializedObject(wheelColliderHelper);
                    SetReference(serializedHelper, "wheelModel", wheel.Visual);
                    serializedHelper.ApplyModifiedProperties();
                }
            }
        }

        private static void LinkVehicleAI(GameObject vehicle, JUVehicleSetupProfile profile)
        {
            JUVehicle vehicleController = vehicle.GetComponent<JUVehicle>();

            if (!profile.IsModuleEnabled(JUVehicleModuleCatalog.VehicleAIType) || vehicle.GetComponent<VehicleAI>() == null || vehicleController == null) return;

            SerializedObject serializedController = new SerializedObject(vehicleController);
            serializedController.FindProperty("IsOn").boolValue = true;
            serializedController.FindProperty("UsePlayerInputs").boolValue = false;
            serializedController.ApplyModifiedProperties();
        }

        private static void SetReference(SerializedObject serializedComponent, string propertyPath, Object value)
        {
            SerializedProperty property = serializedComponent.FindProperty(propertyPath);
            if (property != null && value != null) property.objectReferenceValue = value;
        }

        private static WheelCollider GetCollider(JUWheelParts wheel)
        {
            return wheel != null ? wheel.Collider : null;
        }
        #endregion

        #region CAPTURE
        public static JUProfileReport CaptureVehicle(GameObject vehicle, JUVehicleSetupProfile profile)
        {
            JUProfileReport report = new JUProfileReport();
            JUVehicle vehicleController = vehicle.GetComponent<JUVehicle>();

            if (vehicleController == null)
            {
                report.Warnings.Add($"{vehicle.name} has no JU vehicle controller, so only the body and the scripts were read.");
            }
            else
            {
                JUVehicleType vehicleType = JUVehicleModuleCatalog.GetVehicleType(vehicleController);
                if (vehicleType != profile.VehicleType) profile.ChangeVehicleType(vehicleType);
            }

            JUVehicleStructureUtility.CaptureBody(vehicle, profile.Body);

            if (profile.HasWheels) JUVehicleWheelUtility.CaptureWheels(vehicle, profile, report.Warnings);

            CaptureParts(vehicle, profile);
            CaptureModules(vehicle, profile, report);
            CaptureEngineSoundLayers(vehicle, profile);

            if (profile.IsTwoWheeler) JUVehicleSuspensionUtility.CaptureSuspensionSettings(new JUVehicleParts(vehicle, profile), profile.VisualSuspension);

            CapturePositions(vehicle, profile, report.Warnings);

            return report;
        }

        public static void CapturePositions(GameObject vehicle, JUVehicleSetupProfile profile, List<string> warnings)
        {
            JUVehicleParts parts = new JUVehicleParts(vehicle, profile);

            JUVehicleSteeringUtility.CaptureSteeringPivot(parts, profile.SteeringPivot);
            if (profile.IsTwoWheeler) JUVehicleSuspensionUtility.CaptureSuspensionPositions(parts, profile.VisualSuspension);

            JUVehicleStructureUtility.CaptureInteractionArea(vehicle, profile.InteractionArea);
            JUVehicleStructureUtility.CaptureDriverPoints(vehicle, profile, warnings);
        }

        private static void CaptureModules(GameObject vehicle, JUVehicleSetupProfile profile, JUProfileReport report)
        {
            foreach (JUComponentModule module in profile.Modules)
            {
                JUCharacterProfileSerializer.CaptureModule(FindModuleObject(vehicle, module), module, report);
            }
        }

        private static void CaptureEngineSoundLayers(GameObject vehicle, JUVehicleSetupProfile profile)
        {
            JUVehicleEngineSound engineSound = vehicle.GetComponent<JUVehicleEngineSound>();
            if (engineSound == null || engineSound.Layers == null) return;

            profile.EngineSoundLayers = new List<JUVehicleEngineSound.EngineSoundLayer>(Array.ConvertAll(engineSound.Layers, CopyEngineSoundLayer));
        }

        private static GameObject FindModuleObject(GameObject vehicle, JUComponentModule module)
        {
            if (JUVehicleModuleCatalog.GetPlacement(module.ComponentTypeName) == JUModulePlacement.Root) return vehicle;

            Type componentType = JUCharacterProfileSerializer.ResolveComponentType(module.ComponentTypeName);
            Component component = componentType != null ? vehicle.GetComponentInChildren(componentType, true) : null;

            return component != null ? component.gameObject : vehicle;
        }

        private static void CaptureParts(GameObject vehicle, JUVehicleSetupProfile profile)
        {
            Transform root = vehicle.transform;
            JUVehiclePartPaths parts = profile.Parts;

            JUVehicleSteerWheel steerWheel = vehicle.GetComponent<JUVehicleSteerWheel>();
            if (steerWheel != null) CapturePivotPartPath(ref parts.SteeringWheel, root, steerWheel.SteeringWheel);

            BikePedal bikePedal = vehicle.GetComponentInChildren<BikePedal>(true);

            if (bikePedal != null)
            {
                CapturePartPath(ref parts.PedalBar, root, bikePedal.transform);
                CapturePartPath(ref parts.LeftPedal, root, bikePedal.LeftPedal);
                CapturePartPath(ref parts.RightPedal, root, bikePedal.RightPedal);
            }

            JUVehicleTailStrike tailStrike = vehicle.GetComponentInChildren<JUVehicleTailStrike>(true);
            if (tailStrike != null) CapturePartPath(ref parts.TailStrike, root, tailStrike.transform);

            JUVehicleWheelieAbility wheelie = vehicle.GetComponent<JUVehicleWheelieAbility>();
            if (wheelie != null) CapturePartPath(ref parts.WheelieVisualPivot, root, wheelie.VisualPivot);

            if (profile.IsTwoWheeler) CaptureSuspensionParts(vehicle, profile);
        }

        private static void CaptureSuspensionParts(GameObject vehicle, JUVehicleSetupProfile profile)
        {
            Transform root = vehicle.transform;
            JUVehicleParts vehicleParts = new JUVehicleParts(vehicle, profile);

            VisualSuspensionController frontSuspension = JUVehicleSuspensionUtility.FindFrontSuspension(vehicleParts);
            VisualSuspensionController backSuspension = JUVehicleSuspensionUtility.FindBackSuspension(vehicleParts);

            if (frontSuspension != null && frontSuspension.PartMode != VisualSuspensionController.ForkPartMode.None)
            {
                CapturePartPath(ref profile.Parts.FrontFork, root, JUVehicleSuspensionUtility.GetSuspensionPart(frontSuspension));
            }

            if (backSuspension != null) CapturePivotPartPath(ref profile.Parts.Swingarm, root, JUVehicleSuspensionUtility.GetSuspensionPart(backSuspension));
        }

        private static void CapturePartPath(ref string partPath, Transform root, Transform part)
        {
            if (JUHierarchyPathUtility.IsChildPart(root, part)) partPath = JUVehicleStructureUtility.GetPartPath(root, part);
        }

        private static void CapturePivotPartPath(ref string partPath, Transform root, Transform part)
        {
            Transform pivotContent = JUVehicleStructureUtility.GetPivotContent(part);
            CapturePartPath(ref partPath, root, pivotContent != null ? pivotContent : part);
        }
        #endregion
    }
}

#endif
