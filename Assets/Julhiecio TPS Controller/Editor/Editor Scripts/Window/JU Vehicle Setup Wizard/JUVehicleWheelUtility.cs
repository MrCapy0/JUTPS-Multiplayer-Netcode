#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPS.VehicleSystem;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    public static class JUVehicleWheelUtility
    {
        private const string WheelCollidersName = "Wheel Colliders";
        private const string WheelPivotUndoName = "Create Wheel Pivot";

        private class WheelPlacement
        {
            public Transform Mesh;
            public Vector3 Center;
            public float Radius;
            public int AxleIndex;
        }

        #region DETECTION
        public static int DetectWheels(GameObject vehicle, JUVehicleSetupProfile profile, List<string> warnings)
        {
            Transform root = vehicle.transform;
            List<Transform> candidates = FindWheelCandidates(root);

            RemoveWheelGroups(root, candidates);
            RemoveNestedWheels(candidates);

            return SetWheels(vehicle, profile, candidates, warnings);
        }

        public static int UseSelectedWheels(GameObject vehicle, JUVehicleSetupProfile profile, Transform[] selection, List<string> warnings)
        {
            List<Transform> wheelMeshes = new List<Transform>();

            foreach (Transform selected in selection)
            {
                if (!JUHierarchyPathUtility.IsChildPart(vehicle.transform, selected))
                {
                    warnings.Add($"'{selected.name}' is not a child of {vehicle.name} and was skipped.");
                    continue;
                }

                if (selected.GetComponent<WheelCollider>() != null)
                {
                    warnings.Add($"'{selected.name}' is a wheel collider. Select the wheel meshes instead.");
                    continue;
                }

                Transform pivotContent = JUVehicleStructureUtility.GetPivotContent(selected);
                wheelMeshes.Add(pivotContent != null ? pivotContent : selected);
            }

            return SetWheels(vehicle, profile, wheelMeshes, warnings);
        }

        private static List<Transform> FindWheelCandidates(Transform root)
        {
            List<Transform> candidates = new List<Transform>();
            Transform wheelColliders = root.Find(WheelCollidersName);

            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child == root || JUVehicleStructureUtility.GetPivotContent(child) != null || !JUVehiclePartNames.IsWheelName(child.name)) continue;
                if (child.GetComponent<WheelCollider>() != null || child.GetComponentInChildren<Renderer>(true) == null) continue;
                if (wheelColliders != null && child.IsChildOf(wheelColliders)) continue;

                candidates.Add(child);
            }

            return candidates;
        }

        private static void RemoveWheelGroups(Transform root, List<Transform> candidates)
        {
            List<Transform> wheelGroups = candidates.FindAll(candidate => IsWheelGroup(root, candidate, candidates));

            foreach (Transform wheelGroup in wheelGroups)
            {
                candidates.Remove(wheelGroup);
            }
        }

        private static bool IsWheelGroup(Transform root, Transform candidate, List<Transform> candidates)
        {
            int innerWheelCount = 0;
            float largestWheelSize = 0;

            foreach (Transform otherCandidate in candidates)
            {
                if (otherCandidate == candidate || !otherCandidate.IsChildOf(candidate)) continue;
                if (!JUVehicleStructureUtility.TryGetLocalBounds(root, otherCandidate, null, out Bounds wheelBounds)) continue;

                innerWheelCount++;
                largestWheelSize = Mathf.Max(largestWheelSize, wheelBounds.size.magnitude);
            }

            if (innerWheelCount < 2 || !JUVehicleStructureUtility.TryGetLocalBounds(root, candidate, null, out Bounds groupBounds)) return false;

            return groupBounds.size.magnitude > largestWheelSize * 1.5f;
        }

        private static void RemoveNestedWheels(List<Transform> candidates)
        {
            List<Transform> nestedWheels = candidates.FindAll(candidate => candidates.Exists(otherCandidate => otherCandidate != candidate && candidate.IsChildOf(otherCandidate)));

            foreach (Transform nestedWheel in nestedWheels)
            {
                candidates.Remove(nestedWheel);
            }
        }

        private static int SetWheels(GameObject vehicle, JUVehicleSetupProfile profile, List<Transform> wheelMeshes, List<string> warnings)
        {
            Transform root = vehicle.transform;
            List<WheelPlacement> placements = new List<WheelPlacement>();

            foreach (Transform wheelMesh in wheelMeshes)
            {
                if (!JUVehicleStructureUtility.TryGetLocalBounds(root, wheelMesh, null, out Bounds bounds))
                {
                    warnings.Add($"'{wheelMesh.name}' has no mesh and was skipped.");
                    continue;
                }

                placements.Add(new WheelPlacement { Mesh = wheelMesh, Center = bounds.center, Radius = Mathf.Max(bounds.extents.y, bounds.extents.z) });
            }

            if (placements.Count == 0) return 0;

            List<string> savedPaths = profile.Wheels.ConvertAll(wheel => wheel.Path);
            profile.Wheels.Clear();

            int axleCount = SetAxleIndexes(placements);

            if (profile.IsTwoWheeler && placements.Count > 2)
            {
                warnings.Add($"{placements.Count} wheels were found, but a {profile.VehicleType} uses only the front and the back wheel. Remove the extra ones from the list.");
            }

            CheckWheelNames(placements, axleCount, warnings);

            foreach (WheelPlacement placement in placements)
            {
                if (!JUHierarchyPathUtility.HasUniquePath(root, placement.Mesh))
                {
                    warnings.Add($"'{placement.Mesh.name}' has a sibling with the same name. Rename one of them, or the profile can find the wrong wheel.");
                }

                profile.Wheels.Add(new JUWheelEntry
                {
                    Path = JUVehicleStructureUtility.GetSavedPartPath(root, placement.Mesh, savedPaths),
                    AxleIndex = placement.AxleIndex,
                    Side = profile.IsTwoWheeler ? JUWheelSide.Center : GetWheelSide(placement)
                });
            }

            profile.GetAxle(axleCount - 1);
            return placements.Count;
        }

        // The wheels with the biggest Z are the front axle.
        private static int SetAxleIndexes(List<WheelPlacement> placements)
        {
            placements.Sort((placement, otherPlacement) => otherPlacement.Center.z.CompareTo(placement.Center.z));

            int axleIndex = 0;

            for (int i = 0; i < placements.Count; i++)
            {
                if (i > 0 && placements[i - 1].Center.z - placements[i].Center.z > placements[i].Radius * 0.8f) axleIndex++;

                placements[i].AxleIndex = axleIndex;
            }

            return axleIndex + 1;
        }

        private static JUWheelSide GetWheelSide(WheelPlacement placement)
        {
            float centerTolerance = placement.Radius * 0.25f;

            if (placement.Center.x < -centerTolerance) return JUWheelSide.Left;
            if (placement.Center.x > centerTolerance) return JUWheelSide.Right;

            JUVehiclePartNames.GetNamePosition(placement.Mesh.name, out _, out JUNameSide nameSide);

            if (nameSide == JUNameSide.Left) return JUWheelSide.Left;
            if (nameSide == JUNameSide.Right) return JUWheelSide.Right;

            return JUWheelSide.Center;
        }

        private static void CheckWheelNames(List<WheelPlacement> placements, int axleCount, List<string> warnings)
        {
            bool isAxleNameInverted = false;
            bool isSideNameInverted = false;

            foreach (WheelPlacement placement in placements)
            {
                JUVehiclePartNames.GetNamePosition(placement.Mesh.name, out JUNameAxle nameAxle, out JUNameSide nameSide);

                bool isFrontAxle = placement.AxleIndex == 0;
                bool isRearAxle = placement.AxleIndex == axleCount - 1;

                if (axleCount > 1 && ((nameAxle == JUNameAxle.Front && isRearAxle) || (nameAxle == JUNameAxle.Rear && isFrontAxle)))
                {
                    isAxleNameInverted = true;
                }

                float centerTolerance = placement.Radius * 0.25f;

                if ((nameSide == JUNameSide.Left && placement.Center.x > centerTolerance) || (nameSide == JUNameSide.Right && placement.Center.x < -centerTolerance))
                {
                    isSideNameInverted = true;
                }
            }

            if (isAxleNameInverted)
            {
                warnings.Add("The wheel names say the front is where the detection found the rear. JU vehicles move along the blue axis (Z): if the model faces the other way, rotate it inside a parent object and detect again.");
            }
            else if (isSideNameInverted)
            {
                warnings.Add("Some wheel names say left where the detection found right. Check if the model is mirrored on the X axis.");
            }
        }

        public static bool TryDetectRadius(GameObject vehicle, JUVehicleSetupProfile profile, out float radius)
        {
            Transform root = vehicle.transform;
            Vector3 rootScale = root.lossyScale;
            int wheelCount = 0;
            radius = 0;

            foreach (JUWheelEntry entry in profile.Wheels)
            {
                Transform wheelMesh = JUVehicleStructureUtility.FindPart(root, entry.Path);

                if (wheelMesh == null || !JUVehicleStructureUtility.TryGetLocalBounds(root, wheelMesh, null, out Bounds bounds)) continue;

                radius += Mathf.Max(bounds.extents.y * Mathf.Abs(rootScale.y), bounds.extents.z * Mathf.Abs(rootScale.z));
                wheelCount++;
            }

            if (wheelCount == 0) return false;

            radius /= wheelCount;
            return true;
        }
        #endregion

        #region FIND
        public static Transform GetWheelVisual(Transform wheelMesh)
        {
            Transform pivot = JUVehicleStructureUtility.GetPivot(wheelMesh);
            return pivot != null ? pivot : wheelMesh;
        }

        public static WheelCollider FindWheelCollider(GameObject vehicle, JUVehicleSetupProfile profile, JUWheelEntry entry, Transform wheelMesh)
        {
            Transform wheelVisual = GetWheelVisual(wheelMesh);
            WheelCollider wheelCollider = FindControllerWheelCollider(vehicle.GetComponent<JUWheeledVehicle>(), wheelMesh, wheelVisual);

            if (wheelCollider != null) return wheelCollider;

            Transform colliderTransform = vehicle.transform.Find(WheelCollidersName + "/" + GetWheelColliderName(entry, profile));
            return colliderTransform != null ? colliderTransform.GetComponent<WheelCollider>() : null;
        }

        private static WheelCollider FindControllerWheelCollider(JUWheeledVehicle wheeledVehicle, Transform wheelMesh, Transform wheelVisual)
        {
            if (wheeledVehicle is CarController carController && carController.WheelAxles != null)
            {
                foreach (CarController.WheelAxle axle in carController.WheelAxles)
                {
                    if (axle.LeftWheelCollider != null && IsSameWheel(axle.LeftWheelMesh, wheelMesh, wheelVisual)) return axle.LeftWheelCollider;
                    if (axle.RightWheelCollider != null && IsSameWheel(axle.RightWheelMesh, wheelMesh, wheelVisual)) return axle.RightWheelCollider;
                }
            }

            if (wheeledVehicle is MotorcycleController motorcycleController)
            {
                if (motorcycleController.FrontWheel.WheelCollider != null && IsSameWheel(motorcycleController.FrontWheel.WheelMesh, wheelMesh, wheelVisual))
                {
                    return motorcycleController.FrontWheel.WheelCollider;
                }

                if (motorcycleController.BackWheel.WheelCollider != null && IsSameWheel(motorcycleController.BackWheel.WheelMesh, wheelMesh, wheelVisual))
                {
                    return motorcycleController.BackWheel.WheelCollider;
                }
            }

            return null;
        }

        private static bool IsSameWheel(Transform assignedMesh, Transform wheelMesh, Transform wheelVisual)
        {
            return assignedMesh != null && (assignedMesh == wheelMesh || assignedMesh == wheelVisual);
        }

        public static string GetWheelColliderName(JUWheelEntry entry, JUVehicleSetupProfile profile)
        {
            string colliderName = GetBaseColliderName(entry, profile);
            int sameNameIndex = 0;

            foreach (JUWheelEntry otherEntry in profile.Wheels)
            {
                if (otherEntry == entry) break;
                if (GetBaseColliderName(otherEntry, profile) == colliderName) sameNameIndex++;
            }

            return sameNameIndex > 0 ? $"{colliderName} {sameNameIndex + 1}" : colliderName;
        }

        public static string GetMissingWheelMessage(string wheelPath, GameObject vehicle)
        {
            return string.IsNullOrEmpty(wheelPath) ? "A wheel in the list has no mesh assigned." : $"The wheel '{wheelPath}' was not found on {vehicle.name}.";
        }

        public static string GetAxleName(int axleIndex, int axleCount, bool isTwoWheeler)
        {
            if (isTwoWheeler) return axleIndex == 0 ? "Front Wheel" : "Back Wheel";
            if (axleIndex == 0) return "Front Axle";

            return axleIndex == axleCount - 1 ? "Rear Axle" : $"Middle Axle {axleIndex}";
        }

        private static string GetBaseColliderName(JUWheelEntry entry, JUVehicleSetupProfile profile)
        {
            if (profile.IsTwoWheeler)
            {
                return entry.AxleIndex == 0 ? "Front Wheel Collider" : "Back Wheel Collider";
            }

            int axleCount = profile.AxleCount;
            string axleName = entry.AxleIndex == 0 ? "Front" : entry.AxleIndex == axleCount - 1 ? "Rear" : $"Middle {entry.AxleIndex}";
            string sideName = entry.Side == JUWheelSide.Center ? string.Empty : " " + entry.Side;

            return $"{axleName}{sideName} Wheel Collider";
        }
        #endregion

        #region WHEEL COLLIDERS
        public static JUVehicleParts BuildWheelColliders(GameObject vehicle, JUVehicleSetupProfile profile, JUProfileReport report)
        {
            JUVehicleParts parts = new JUVehicleParts(vehicle, profile);

            foreach (string missingWheelPath in parts.MissingWheelPaths)
            {
                report.Warnings.Add(GetMissingWheelMessage(missingWheelPath, vehicle));
            }

            if (parts.Wheels.Count == 0)
            {
                report.Warnings.Add("There are no wheels in the profile. Detect or select the wheels in the Wheels tab.");
                return parts;
            }

            AddMissingRigidbody(vehicle, profile, report);

            Transform root = vehicle.transform;
            Transform container = GetWheelCollidersContainer(root);

            foreach (JUWheelParts wheel in parts.Wheels)
            {
                CreateWheelPivot(root, wheel.Mesh, profile.VehicleType, report);

                if (wheel.Collider == null)
                {
                    wheel.Collider = CreateWheelCollider(container, GetWheelColliderName(wheel.Entry, profile));
                    report.AddedComponentCount++;
                }

                PlaceWheelCollider(root, wheel);
                ApplyWheelColliderSettings(wheel.Collider, profile.WheelColliders);
            }

            return parts;
        }

        public static void ApplyWheelColliderSettings(WheelCollider wheelCollider, JUWheelColliderSettings settings)
        {
            float scale = GetColliderScale(wheelCollider);

            Undo.RecordObject(wheelCollider, "Apply Wheel Collider Settings");

            wheelCollider.radius = settings.Radius / scale;
            wheelCollider.mass = settings.Mass;
            wheelCollider.wheelDampingRate = settings.WheelDampingRate;
            wheelCollider.suspensionDistance = settings.SuspensionDistance / scale;
            wheelCollider.forceAppPointDistance = settings.ForceAppPointDistance / scale;

            wheelCollider.center = Vector3.up * (settings.SuspensionDistance * (1 - settings.TargetPosition) / scale);

            JointSpring suspensionSpring = wheelCollider.suspensionSpring;
            suspensionSpring.spring = settings.Spring;
            suspensionSpring.damper = settings.Damper;
            suspensionSpring.targetPosition = settings.TargetPosition;
            wheelCollider.suspensionSpring = suspensionSpring;

            wheelCollider.forwardFriction = settings.ForwardFriction.ToCurve();
            wheelCollider.sidewaysFriction = settings.SidewaysFriction.ToCurve();
        }

        public static void CaptureWheelColliderSettings(WheelCollider wheelCollider, JUWheelColliderSettings settings)
        {
            float scale = GetColliderScale(wheelCollider);

            settings.Radius = wheelCollider.radius * scale;
            settings.Mass = wheelCollider.mass;
            settings.WheelDampingRate = wheelCollider.wheelDampingRate;
            settings.SuspensionDistance = wheelCollider.suspensionDistance * scale;
            settings.ForceAppPointDistance = wheelCollider.forceAppPointDistance * scale;
            settings.Spring = wheelCollider.suspensionSpring.spring;
            settings.Damper = wheelCollider.suspensionSpring.damper;
            settings.TargetPosition = wheelCollider.suspensionSpring.targetPosition;
            settings.ForwardFriction = JUWheelFriction.FromCurve(wheelCollider.forwardFriction);
            settings.SidewaysFriction = JUWheelFriction.FromCurve(wheelCollider.sidewaysFriction);
        }

        private static float GetColliderScale(WheelCollider wheelCollider)
        {
            float scale = Mathf.Abs(wheelCollider.transform.lossyScale.y);
            return scale > 0.0001f ? scale : 1;
        }

        private static void AddMissingRigidbody(GameObject vehicle, JUVehicleSetupProfile profile, JUProfileReport report)
        {
            if (vehicle.GetComponent<Rigidbody>() != null) return;

            Rigidbody rigidbody = Undo.AddComponent<Rigidbody>(vehicle);
            rigidbody.mass = profile.Body.Mass;
            report.AddedComponentCount++;
        }

        private static Transform GetWheelCollidersContainer(Transform root)
        {
            Transform container = root.Find(WheelCollidersName);
            if (container != null) return container;

            GameObject containerObject = new GameObject(WheelCollidersName);
            Undo.RegisterCreatedObjectUndo(containerObject, "Create Wheel Colliders");

            containerObject.layer = root.gameObject.layer;
            containerObject.transform.SetParent(root, false);

            return containerObject.transform;
        }

        private static WheelCollider CreateWheelCollider(Transform container, string colliderName)
        {
            GameObject colliderObject = new GameObject(colliderName);
            Undo.RegisterCreatedObjectUndo(colliderObject, "Create Wheel Collider");

            colliderObject.layer = container.gameObject.layer;
            colliderObject.transform.SetParent(container, false);

            return colliderObject.AddComponent<WheelCollider>();
        }

        private static void PlaceWheelCollider(Transform root, JUWheelParts wheel)
        {
            if (!JUVehicleStructureUtility.TryGetLocalBounds(root, wheel.Mesh, null, out Bounds bounds)) return;

            Transform colliderTransform = wheel.Collider.transform;

            Undo.RecordObject(colliderTransform, "Place Wheel Collider");
            colliderTransform.SetPositionAndRotation(root.TransformPoint(bounds.center), root.rotation);
        }
        #endregion

        #region WHEEL PIVOTS
        public static bool NeedsWheelPivot(Transform root, Transform wheelMesh, JUVehicleType vehicleType)
        {
            if (GetWheelVisual(wheelMesh) != wheelMesh) return false;
            if (!JUVehicleStructureUtility.TryGetLocalBounds(root, wheelMesh, null, out Bounds bounds)) return false;

            float centerTolerance = Mathf.Max(bounds.extents.y, bounds.extents.z) * 0.02f;
            bool isCentered = Vector3.Distance(root.InverseTransformPoint(wheelMesh.position), bounds.center) <= centerTolerance;

            return !isCentered || Quaternion.Angle(wheelMesh.rotation, GetWheelPivotRotation(root, wheelMesh, vehicleType)) > 0.5f;
        }

        private static void CreateWheelPivot(Transform root, Transform wheelMesh, JUVehicleType vehicleType, JUProfileReport report)
        {
            if (!NeedsWheelPivot(root, wheelMesh, vehicleType)) return;

            if (PrefabUtility.IsPartOfPrefabInstance(wheelMesh))
            {
                report.Warnings.Add($"'{wheelMesh.name}' needs a centered pivot, but it belongs to a prefab. Unpack the prefab and generate the wheel colliders again.");
                return;
            }

            JUVehicleStructureUtility.TryGetLocalBounds(root, wheelMesh, null, out Bounds bounds);
            Pose pivotPose = new Pose(root.TransformPoint(bounds.center), GetWheelPivotRotation(root, wheelMesh, vehicleType));

            JUVehicleStructureUtility.CreatePivot(wheelMesh, pivotPose, WheelPivotUndoName);
        }

        public static void AlignWheelPivot(Transform root, Transform wheelMesh, JUVehicleType vehicleType, JUProfileReport report)
        {
            Transform wheelVisual = GetWheelVisual(wheelMesh);

            if (wheelVisual == wheelMesh)
            {
                CreateWheelPivot(root, wheelMesh, vehicleType, report);
                return;
            }

            if (Quaternion.Angle(wheelVisual.rotation, wheelVisual.parent.rotation) < 0.01f) return;

            JUVehicleStructureUtility.SetPivotPose(wheelVisual, new Pose(wheelVisual.position, wheelVisual.parent.rotation), WheelPivotUndoName);
        }

        private static Quaternion GetWheelPivotRotation(Transform root, Transform wheelMesh, JUVehicleType vehicleType)
        {
            bool usesParentRotation = vehicleType == JUVehicleType.Motorcycle || vehicleType == JUVehicleType.Bicycle;
            return usesParentRotation && wheelMesh.parent != null ? wheelMesh.parent.rotation : root.rotation;
        }
        #endregion

        #region CONTROLLER
        public static void AssignWheelsToController(GameObject vehicle, JUVehicleSetupProfile profile, JUVehicleParts parts, JUProfileReport report)
        {
            if (parts.Wheels.Count == 0) return;

            JUWheeledVehicle wheeledVehicle = vehicle.GetComponent<JUWheeledVehicle>();

            if (wheeledVehicle == null)
            {
                report.Warnings.Add("The vehicle has no wheeled controller yet. The wheels will be assigned when you run Setup Vehicle.");
                return;
            }

            if (wheeledVehicle is CarController carController)
            {
                AssignCarWheels(carController, profile, parts);
            }
            else if (wheeledVehicle is MotorcycleController motorcycleController)
            {
                AssignMotorcycleWheels(motorcycleController, profile, parts, report);
            }
            else
            {
                report.Warnings.Add($"{wheeledVehicle.GetType().Name} is not a car or a motorcycle controller, assign its wheels manually.");
            }
        }

        private static void AssignCarWheels(CarController carController, JUVehicleSetupProfile profile, JUVehicleParts parts)
        {
            List<int> axleIndexes = new List<int>();

            for (int i = 0; i < profile.AxleCount; i++)
            {
                if (parts.Wheels.Exists(wheel => wheel.Entry.AxleIndex == i)) axleIndexes.Add(i);
            }

            SerializedObject serializedController = new SerializedObject(carController);
            SerializedProperty axles = serializedController.FindProperty("_wheelAxles");
            axles.arraySize = axleIndexes.Count;

            for (int i = 0; i < axleIndexes.Count; i++)
            {
                int axleIndex = axleIndexes[i];
                SerializedProperty axleProperty = axles.GetArrayElementAtIndex(i);
                JUAxleSettings axle = profile.GetAxle(axleIndex);

                JUWheelParts leftWheel = parts.FindWheel(axleIndex, JUWheelSide.Left) ?? parts.FindWheel(axleIndex, JUWheelSide.Center);
                JUWheelParts rightWheel = parts.FindWheel(axleIndex, JUWheelSide.Right) ?? parts.FindWheel(axleIndex, JUWheelSide.Center);

                axleProperty.FindPropertyRelative("ThrottleInfluence").floatValue = axle.ThrottleInfluence;
                axleProperty.FindPropertyRelative("BrakeInfluence").floatValue = axle.BrakeInfluence;
                axleProperty.FindPropertyRelative("MaxSteerAngle").floatValue = axle.MaxSteerAngle;

                axleProperty.FindPropertyRelative("LeftWheelCollider").objectReferenceValue = leftWheel != null ? leftWheel.Collider : null;
                axleProperty.FindPropertyRelative("LeftWheelMesh").objectReferenceValue = leftWheel != null ? leftWheel.Visual : null;
                axleProperty.FindPropertyRelative("RightWheelCollider").objectReferenceValue = rightWheel != null ? rightWheel.Collider : null;
                axleProperty.FindPropertyRelative("RightWheelMesh").objectReferenceValue = rightWheel != null ? rightWheel.Visual : null;
            }

            serializedController.ApplyModifiedProperties();
        }

        private static void AssignMotorcycleWheels(MotorcycleController motorcycleController, JUVehicleSetupProfile profile, JUVehicleParts parts, JUProfileReport report)
        {
            JUWheelParts frontWheel = parts.FrontWheel;
            JUWheelParts backWheel = parts.RearWheel;

            if (frontWheel == null || backWheel == null || frontWheel == backWheel)
            {
                report.Warnings.Add("A motorcycle needs a Front Wheel and a Back Wheel. Check the wheel list in the Wheels tab.");
                return;
            }

            SerializedObject serializedController = new SerializedObject(motorcycleController);

            SetMotorcycleWheel(serializedController, "FrontWheel", frontWheel, profile.GetAxle(frontWheel.Entry.AxleIndex));
            SetMotorcycleWheel(serializedController, "BackWheel", backWheel, profile.GetAxle(backWheel.Entry.AxleIndex));

            serializedController.ApplyModifiedProperties();
        }

        private static void SetMotorcycleWheel(SerializedObject serializedController, string wheelPath, JUWheelParts wheel, JUAxleSettings axle)
        {
            serializedController.FindProperty(wheelPath + ".MaxSteerAngle").floatValue = axle.MaxSteerAngle;
            serializedController.FindProperty(wheelPath + ".ThrottleIntensity").floatValue = axle.ThrottleInfluence;
            serializedController.FindProperty(wheelPath + ".BrakeIntensity").floatValue = axle.BrakeInfluence;
            serializedController.FindProperty(wheelPath + ".WheelCollider").objectReferenceValue = wheel.Collider;
            serializedController.FindProperty(wheelPath + ".WheelMesh").objectReferenceValue = wheel.Visual;
        }
        #endregion

        #region CAPTURE
        public static void CaptureWheels(GameObject vehicle, JUVehicleSetupProfile profile, List<string> warnings)
        {
            JUWheeledVehicle wheeledVehicle = vehicle.GetComponent<JUWheeledVehicle>();
            if (wheeledVehicle == null) return;

            Transform root = vehicle.transform;
            WheelCollider firstWheelCollider = null;
            List<string> savedPaths = profile.Wheels.ConvertAll(wheel => wheel.Path);

            profile.Wheels.Clear();
            profile.Axles.Clear();

            if (wheeledVehicle is CarController carController && carController.WheelAxles != null)
            {
                for (int i = 0; i < carController.WheelAxles.Length; i++)
                {
                    CarController.WheelAxle axle = carController.WheelAxles[i];
                    bool isCenterWheel = axle.LeftWheelMesh == axle.RightWheelMesh;

                    profile.Axles.Add(new JUAxleSettings { ThrottleInfluence = axle.ThrottleInfluence, BrakeInfluence = axle.BrakeInfluence, MaxSteerAngle = axle.MaxSteerAngle });

                    AddCapturedWheel(root, profile, axle.LeftWheelMesh, i, isCenterWheel ? JUWheelSide.Center : JUWheelSide.Left, savedPaths, warnings);
                    if (!isCenterWheel) AddCapturedWheel(root, profile, axle.RightWheelMesh, i, JUWheelSide.Right, savedPaths, warnings);

                    if (firstWheelCollider == null) firstWheelCollider = axle.LeftWheelCollider != null ? axle.LeftWheelCollider : axle.RightWheelCollider;
                }
            }
            else if (wheeledVehicle is MotorcycleController motorcycleController)
            {
                CaptureMotorcycleWheel(root, profile, motorcycleController.FrontWheel, 0, savedPaths, warnings);
                CaptureMotorcycleWheel(root, profile, motorcycleController.BackWheel, 1, savedPaths, warnings);

                firstWheelCollider = motorcycleController.FrontWheel.WheelCollider != null ? motorcycleController.FrontWheel.WheelCollider : motorcycleController.BackWheel.WheelCollider;
            }
            else
            {
                warnings.Add($"{wheeledVehicle.GetType().Name} is not a car or a motorcycle controller, so its wheels were not read.");
            }

            if (firstWheelCollider != null) CaptureWheelColliderSettings(firstWheelCollider, profile.WheelColliders);
        }

        private static void CaptureMotorcycleWheel(Transform root, JUVehicleSetupProfile profile, MotorcycleController.Wheel wheel, int axleIndex, List<string> savedPaths, List<string> warnings)
        {
            profile.Axles.Add(new JUAxleSettings { ThrottleInfluence = wheel.ThrottleIntensity, BrakeInfluence = wheel.BrakeIntensity, MaxSteerAngle = wheel.MaxSteerAngle });
            AddCapturedWheel(root, profile, wheel.WheelMesh, axleIndex, JUWheelSide.Center, savedPaths, warnings);
        }

        private static void AddCapturedWheel(Transform root, JUVehicleSetupProfile profile, Transform wheelVisual, int axleIndex, JUWheelSide side, List<string> savedPaths, List<string> warnings)
        {
            if (wheelVisual == null) return;

            Transform pivotContent = JUVehicleStructureUtility.GetPivotContent(wheelVisual);
            Transform wheelMesh = pivotContent != null ? pivotContent : wheelVisual;

            if (!JUHierarchyPathUtility.IsChildPart(root, wheelMesh))
            {
                warnings.Add($"The wheel '{wheelMesh.name}' is not a child of {root.name} and was not saved.");
                return;
            }

            profile.Wheels.Add(new JUWheelEntry { Path = JUVehicleStructureUtility.GetSavedPartPath(root, wheelMesh, savedPaths), AxleIndex = axleIndex, Side = side });
        }
        #endregion
    }
}

#endif
