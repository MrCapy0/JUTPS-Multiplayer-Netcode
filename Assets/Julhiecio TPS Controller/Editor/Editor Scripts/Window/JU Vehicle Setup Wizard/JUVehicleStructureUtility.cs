#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using JUTPS;
using JUTPS.InteractionSystem.Interactables;
using JUTPS.VehicleSystem;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace JUTPSEditor
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static partial class JUVehicleStructureUtility
    {
        public const string PivotSuffix = " Pivot";

        private const string InteractionAreaName = "Vehicle Area";
        private const string InteractableTag = "Interactable";
        private const string InteractionAreaLayerName = "Ignore Raycast";
        private const string DriverPointUndoName = "Place Driver Point";
        private const int MaxUnpackDepth = 8;
        private const int MaxVertexCount = 20000;

        private const float HandGripPercent = 0.85f;

        private static readonly Vector3 InteractionAreaPadding = new Vector3(0.6f, 0.2f, 0.6f);

        private static readonly string[] DriverPointNames = { "Character Position", "Left Hand IK", "Right Hand IK", "Left Foot IK", "Right Foot IK", "First Person Camera Position", "Rev Pivot Rotation" };

        private static readonly JUDriverPoint[] SteeringPoints = { JUDriverPoint.RevPivot, JUDriverPoint.LeftHand, JUDriverPoint.RightHand };

        // From the wrist to the grip, in the hand space.
        private static readonly Vector3 HandGripOffset = new Vector3(0, -0.04f, 0.08f);

        #region PIVOTS
        public static Transform FindPart(Transform root, string path)
        {
            if (root == null || string.IsNullOrEmpty(path)) return null;

            Transform part = root;

            foreach (string partName in path.Split('/'))
            {
                part = FindChildOrPivotContent(part, partName);
                if (part == null) return FindMovedPart(root, path.Substring(path.LastIndexOf('/') + 1));
            }

            return part;
        }

        public static string GetSavedPartPath(Transform root, Transform part, IEnumerable<string> savedPaths)
        {
            foreach (string savedPath in savedPaths)
            {
                if (FindPart(root, savedPath) == part) return savedPath;
            }

            return GetPartPath(root, part);
        }

        private static Transform FindChildOrPivotContent(Transform parent, string childName)
        {
            Transform child = parent.Find(childName);
            if (child != null) return child;

            Transform pivot = parent.Find(childName + PivotSuffix);
            return pivot != null ? pivot.Find(childName) : null;
        }

        private static Transform FindMovedPart(Transform root, string partName)
        {
            List<Transform> namedParts = new List<Transform>();

            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child != root && child.name == partName) namedParts.Add(child);
            }

            if (namedParts.Count == 1) return namedParts[0];

            List<Transform> movedParts = namedParts.FindAll(namedPart => IsInsideOtherPivot(root, namedPart));
            return movedParts.Count == 1 ? movedParts[0] : null;
        }

        private static bool IsInsideOtherPivot(Transform root, Transform part)
        {
            for (Transform parent = part.parent; parent != null && parent != root; parent = parent.parent)
            {
                Transform pivotContent = GetPivotContent(parent);
                if (pivotContent != null && pivotContent.name != part.name) return true;
            }

            return false;
        }

        public static string GetPartPath(Transform root, Transform part)
        {
            Transform pivot = GetPivot(part);
            string path = JUHierarchyPathUtility.GetPath(root, pivot != null ? pivot : part);

            return pivot != null && path.Length > 0 ? path.Substring(0, path.Length - PivotSuffix.Length) : path;
        }

        public static Transform GetPivot(Transform part)
        {
            Transform parent = part != null ? part.parent : null;
            return parent != null && parent.name == part.name + PivotSuffix ? parent : null;
        }

        public static Transform GetPivotContent(Transform pivot)
        {
            if (pivot == null || !pivot.name.EndsWith(PivotSuffix)) return null;

            return pivot.Find(pivot.name.Substring(0, pivot.name.Length - PivotSuffix.Length));
        }

        public static Transform CreatePivot(Transform part, Pose worldPose, string undoName)
        {
            GameObject pivotObject = new GameObject(part.name + PivotSuffix);
            Undo.RegisterCreatedObjectUndo(pivotObject, undoName);
            pivotObject.layer = part.gameObject.layer;

            Transform pivot = pivotObject.transform;
            pivot.SetParent(part.parent, false);
            pivot.SetSiblingIndex(part.GetSiblingIndex());
            pivot.SetPositionAndRotation(worldPose.position, worldPose.rotation);

            Undo.SetTransformParent(part, pivot, undoName);
            return pivot;
        }

        public static void SetPivotPose(Transform pivot, Pose worldPose, string undoName)
        {
            List<Transform> children = new List<Transform>();

            foreach (Transform child in pivot)
            {
                children.Add(child);
            }

            List<Pose> childPoses = children.ConvertAll(child => new Pose(child.position, child.rotation));

            Undo.RecordObject(pivot, undoName);
            pivot.SetPositionAndRotation(worldPose.position, worldPose.rotation);
            PrefabUtility.RecordPrefabInstancePropertyModifications(pivot);

            for (int i = 0; i < children.Count; i++)
            {
                Undo.RecordObject(children[i], undoName);
                children[i].SetPositionAndRotation(childPoses[i].position, childPoses[i].rotation);
                PrefabUtility.RecordPrefabInstancePropertyModifications(children[i]);
            }
        }

        public static List<Transform> FindWheelsBlockedByPrefab(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            List<Transform> blockedWheels = new List<Transform>();

            foreach (JUWheelParts wheel in parts.Wheels)
            {
                if (PrefabUtility.IsPartOfPrefabInstance(wheel.Mesh) && JUVehicleWheelUtility.NeedsWheelPivot(parts.Vehicle.transform, wheel.Mesh, profile.VehicleType))
                {
                    blockedWheels.Add(wheel.Mesh);
                }
            }

            return blockedWheels;
        }

        public static void UnpackPrefabsOf(List<Transform> parts)
        {
            foreach (Transform part in parts)
            {
                for (int depth = 0; depth < MaxUnpackDepth && PrefabUtility.IsPartOfPrefabInstance(part); depth++)
                {
                    GameObject prefabRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(part);
                    if (prefabRoot == null) break;

                    PrefabUtility.UnpackPrefabInstance(prefabRoot, PrefabUnpackMode.OutermostRoot, InteractionMode.UserAction);
                }
            }
        }
        #endregion

        #region BOUNDS
        public static bool TryGetLocalBounds(Transform space, Transform target, ICollection<Transform> excludedParts, out Bounds bounds)
        {
            bounds = default;
            bool hasBounds = false;

            foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
            {
                if (!TryGetMeshBounds(renderer, out Bounds meshBounds) || IsInsideAny(renderer.transform, excludedParts)) continue;

                Vector3 extents = meshBounds.extents;

                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = meshBounds.center + Vector3.Scale(extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 localCorner = space.InverseTransformPoint(renderer.transform.TransformPoint(corner));

                    if (hasBounds)
                    {
                        bounds.Encapsulate(localCorner);
                    }
                    else
                    {
                        bounds = new Bounds(localCorner, Vector3.zero);
                        hasBounds = true;
                    }
                }
            }

            return hasBounds;
        }

        public static List<Vector3> GetWorldVertices(Transform part, ICollection<Transform> excludedParts)
        {
            List<Vector3> vertices = new List<Vector3>();

            foreach (Renderer partRenderer in part.GetComponentsInChildren<Renderer>(true))
            {
                if (IsInsideAny(partRenderer.transform, excludedParts)) continue;

                Mesh mesh = JUWizardSceneHandles.GetMesh(partRenderer);
                if (mesh == null || (!mesh.isReadable && Application.isPlaying)) continue;

                Vector3[] meshVertices = mesh.vertices;
                int step = Mathf.Max(1, meshVertices.Length / MaxVertexCount);

                for (int i = 0; i < meshVertices.Length; i += step)
                {
                    vertices.Add(partRenderer.transform.TransformPoint(meshVertices[i]));
                }
            }

            return vertices;
        }

        public static Bounds GetBodyBounds(GameObject vehicle, ICollection<Transform> wheelMeshes)
        {
            if (TryGetLocalBounds(vehicle.transform, vehicle.transform, wheelMeshes, out Bounds bounds)) return bounds;

            return new Bounds(Vector3.up * 0.5f, Vector3.one);
        }

        public static bool IsInsideAny(Transform target, ICollection<Transform> parts)
        {
            if (parts == null) return false;

            foreach (Transform part in parts)
            {
                if (part != null && target.IsChildOf(part)) return true;
            }

            return false;
        }

        private static bool TryGetMeshBounds(Renderer renderer, out Bounds meshBounds)
        {
            Mesh mesh = JUWizardSceneHandles.GetMesh(renderer);
            meshBounds = mesh != null ? mesh.bounds : default;

            return mesh != null;
        }
        #endregion

        #region BODY
        public static void SetupBody(GameObject vehicle, JUVehicleBodySettings body, List<JUWheelParts> wheels, JUProfileReport report)
        {
            Rigidbody rigidbody = vehicle.GetComponent<Rigidbody>();

            if (rigidbody == null)
            {
                rigidbody = Undo.AddComponent<Rigidbody>(vehicle);
                report.AddedComponentCount++;
            }

            Undo.RecordObject(rigidbody, "Setup Vehicle Body");
            rigidbody.mass = body.Mass;
#if UNITY_6000_0_OR_NEWER
            rigidbody.linearDamping = body.Drag;
            rigidbody.angularDamping = body.AngularDrag;
#else
            rigidbody.drag = body.Drag;
            rigidbody.angularDrag = body.AngularDrag;
#endif
            rigidbody.interpolation = body.Interpolation;
            rigidbody.collisionDetectionMode = body.CollisionDetection;

            ApplyTagAndLayer(vehicle, body, report);

            if (body.GenerateBodyCollider && !HasBodyCollider(vehicle))
            {
                CreateBodyCollider(vehicle, wheels);
                report.AddedComponentCount++;
            }
        }

        public static void CaptureBody(GameObject vehicle, JUVehicleBodySettings body)
        {
            Rigidbody rigidbody = vehicle.GetComponent<Rigidbody>();

            if (rigidbody != null)
            {
                body.Mass = rigidbody.mass;
#if UNITY_6000_0_OR_NEWER
                body.Drag = rigidbody.linearDamping;
                body.AngularDrag = rigidbody.angularDamping;
#else
                body.Drag = rigidbody.drag;
                body.AngularDrag = rigidbody.angularDrag;
#endif
                body.Interpolation = rigidbody.interpolation;
                body.CollisionDetection = rigidbody.collisionDetectionMode;
            }

            body.VehicleTag = vehicle.tag;
            body.VehicleLayer = vehicle.layer;
        }

        private static void ApplyTagAndLayer(GameObject vehicle, JUVehicleBodySettings body, JUProfileReport report)
        {
            Undo.RecordObject(vehicle, "Setup Vehicle Body");
            vehicle.layer = body.VehicleLayer;

            if (string.IsNullOrEmpty(body.VehicleTag) || vehicle.CompareTag(body.VehicleTag)) return;

            if (Array.IndexOf(InternalEditorUtility.tags, body.VehicleTag) < 0)
            {
                report.Warnings.Add($"The tag '{body.VehicleTag}' does not exist, so the vehicle tag was not changed.");
                return;
            }

            vehicle.tag = body.VehicleTag;
        }

        private static bool HasBodyCollider(GameObject vehicle)
        {
            foreach (Collider collider in vehicle.GetComponentsInChildren<Collider>(true))
            {
                if (!(collider is WheelCollider) && !collider.isTrigger) return true;
            }

            return false;
        }

        private static void CreateBodyCollider(GameObject vehicle, List<JUWheelParts> wheels)
        {
            List<Transform> wheelMeshes = GetWheelMeshes(wheels);
            Bounds bounds = GetBodyBounds(vehicle, wheelMeshes);

            if (TryGetAxleHeight(vehicle.transform, wheels, out float axleHeight) && axleHeight < bounds.max.y)
            {
                bounds.SetMinMax(new Vector3(bounds.min.x, Mathf.Max(bounds.min.y, axleHeight), bounds.min.z), bounds.max);
            }

            BoxCollider bodyCollider = Undo.AddComponent<BoxCollider>(vehicle);
            bodyCollider.center = bounds.center;
            bodyCollider.size = bounds.size;
        }

        private static bool TryGetAxleHeight(Transform root, List<JUWheelParts> wheels, out float axleHeight)
        {
            int wheelCount = 0;
            axleHeight = 0;

            foreach (JUWheelParts wheel in wheels)
            {
                if (!TryGetLocalBounds(root, wheel.Mesh, null, out Bounds wheelBounds)) continue;

                axleHeight += wheelBounds.center.y;
                wheelCount++;
            }

            if (wheelCount == 0) return false;

            axleHeight /= wheelCount;
            return true;
        }

        public static List<Transform> GetWheelMeshes(List<JUWheelParts> wheels)
        {
            List<Transform> wheelMeshes = new List<Transform>();

            foreach (JUWheelParts wheel in wheels)
            {
                if (wheel.Mesh != null) wheelMeshes.Add(wheel.Mesh);
            }

            return wheelMeshes;
        }
        #endregion

        #region INTERACTION AREA
        public static Transform FindInteractionArea(GameObject vehicle)
        {
            JUVehicleInteractable interactable = vehicle.GetComponentInChildren<JUVehicleInteractable>(true);
            if (interactable != null) return interactable.transform;

            return vehicle.transform.Find(InteractionAreaName);
        }

        public static Transform CreateInteractionArea(GameObject vehicle, JUInteractionAreaData area, Bounds vehicleBounds, JUProfileReport report)
        {
            GameObject areaObject = new GameObject(InteractionAreaName);
            Undo.RegisterCreatedObjectUndo(areaObject, "Create Vehicle Area");

            Transform areaTransform = areaObject.transform;
            areaTransform.SetParent(vehicle.transform, false);
            areaTransform.localRotation = Quaternion.identity;

            areaTransform.localPosition = area.HasData ? area.Center : vehicleBounds.center;

            BoxCollider trigger = areaObject.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = area.HasData ? area.Size : vehicleBounds.size + InteractionAreaPadding;

            areaObject.layer = Mathf.Max(0, LayerMask.NameToLayer(InteractionAreaLayerName));

            if (Array.IndexOf(InternalEditorUtility.tags, InteractableTag) >= 0)
            {
                areaObject.tag = InteractableTag;
            }
            else
            {
                report.Warnings.Add($"The tag '{InteractableTag}' does not exist, so '{InteractionAreaName}' kept the Untagged tag.");
            }

            return areaTransform;
        }

        public static void FitInteractionArea(GameObject vehicle, JUInteractionAreaData area)
        {
            Bounds bounds = GetBodyBounds(vehicle, null);

            area.Center = bounds.center;
            area.Size = bounds.size + InteractionAreaPadding;
            area.HasData = true;
        }

        public static void CaptureInteractionArea(GameObject vehicle, JUInteractionAreaData area)
        {
            Transform areaTransform = FindInteractionArea(vehicle);
            BoxCollider trigger = areaTransform != null ? areaTransform.GetComponent<BoxCollider>() : null;

            if (trigger == null) return;

            Transform root = vehicle.transform;
            area.Center = root.InverseTransformPoint(areaTransform.TransformPoint(trigger.center));
            area.Size = Vector3.Scale(trigger.size, DivideScale(areaTransform.lossyScale, root.lossyScale));
            area.HasData = true;
        }

        private static Vector3 DivideScale(Vector3 scale, Vector3 divisor)
        {
            return new Vector3(
                divisor.x != 0 ? scale.x / divisor.x : scale.x,
                divisor.y != 0 ? scale.y / divisor.y : scale.y,
                divisor.z != 0 ? scale.z / divisor.z : scale.z);
        }

        public static void ApplyInteractionArea(Transform areaTransform, JUInteractionAreaData area)
        {
            BoxCollider trigger = areaTransform.GetComponent<BoxCollider>();
            if (trigger == null || !area.HasData) return;

            Undo.RecordObject(areaTransform, "Apply Vehicle Area");
            Undo.RecordObject(trigger, "Apply Vehicle Area");

            areaTransform.localPosition = area.Center;
            areaTransform.localRotation = Quaternion.identity;
            areaTransform.localScale = Vector3.one;
            trigger.center = Vector3.zero;
            trigger.size = area.Size;
        }
        #endregion

        #region DRIVER POINTS
        public static string GetDriverPointName(JUDriverPoint point)
        {
            return DriverPointNames[(int)point];
        }

        public static bool IsSteeringPoint(JUDriverPoint point)
        {
            return point == JUDriverPoint.LeftHand || point == JUDriverPoint.RightHand || point == JUDriverPoint.RevPivot;
        }

        // Without the camera point the camera stays on the driver head, so it is only created when asked.
        public static bool IsOptionalPoint(JUDriverPoint point, JUVehicleSetupProfile profile)
        {
            if (point == JUDriverPoint.RevPivot) return profile.VehicleType != JUVehicleType.Motorcycle;

            return point == JUDriverPoint.FirstPersonCamera;
        }

        public static Transform GetDriverTarget(JUVehicleCharacterIK characterIK, JUDriverPoint point)
        {
            if (point == JUDriverPoint.FirstPersonCamera)
            {
                return characterIK.FirstPersonCameraOptions != null ? characterIK.FirstPersonCameraOptions.CameraPosition : null;
            }

            JUVehicleCharacterIK.IKTargetPositions targets = characterIK.InverseKinematicTargetPositions;
            if (targets == null) return null;

            switch (point)
            {
                case JUDriverPoint.LeftHand: return targets.LeftHandPositionIK;
                case JUDriverPoint.RightHand: return targets.RightHandPositionIK;
                case JUDriverPoint.LeftFoot: return targets.LeftFootPositionIK;
                case JUDriverPoint.RightFoot: return targets.RightFootPositionIK;
                case JUDriverPoint.RevPivot: return targets.RevPivotRotation;
                default: return targets.CharacterPosition;
            }
        }

        public static void BuildDriverPoints(JUVehicleCharacterIK characterIK, JUVehicleSetupProfile profile, JUVehicleParts parts, JUProfileReport report)
        {
            SerializedObject serializedCharacterIK = new SerializedObject(characterIK);

            foreach (JUDriverPoint point in Enum.GetValues(typeof(JUDriverPoint)))
            {
                Transform target = GetDriverTarget(characterIK, point);
                bool isNewTarget = target == null;

                if (isNewTarget && IsOptionalPoint(point, profile) && profile.FindDriverPoint(point) == null) continue;

                if (isNewTarget)
                {
                    target = CreateDriverPoint(point, parts.Vehicle.transform);
                    serializedCharacterIK.FindProperty(GetDriverTargetPath(point)).objectReferenceValue = target;
                    serializedCharacterIK.ApplyModifiedProperties();
                }

                // Without the handlebar the hands would go to the vehicle root.
                if (!isNewTarget && IsSteeringPoint(point) && JUVehicleSteeringUtility.UsesSteeringPivot(profile) && parts.SteeringWheel == null) continue;

                PlaceDriverPoint(target, point, profile, parts, isNewTarget, report);
            }

            WarnHandsOutsideSteering(characterIK, profile, parts, report);
        }

        public static void MoveHandsIntoSteeringPivot(JUVehicleCharacterIK characterIK, JUVehicleParts parts, JUProfileReport report)
        {
            if (characterIK == null || parts.SteeringPivot == null) return;

            // The rev pivot goes first, because it can hold a hand.
            foreach (JUDriverPoint point in SteeringPoints)
            {
                Transform target = GetDriverTarget(characterIK, point);
                if (target != null && !target.IsChildOf(parts.SteeringPivot)) SetDriverPointParent(target, parts.SteeringPivot, report);
            }
        }

        public static List<Transform> FindHandsOutsideSteering(JUVehicleCharacterIK characterIK, JUVehicleSetupProfile profile, JUVehicleParts parts)
        {
            List<Transform> outsidePoints = new List<Transform>();
            if (characterIK == null || !JUVehicleSteeringUtility.UsesSteeringPivot(profile)) return outsidePoints;

            Transform steeringPart = GetSteeringPart(parts);

            foreach (JUDriverPoint point in SteeringPoints)
            {
                Transform target = GetDriverTarget(characterIK, point);
                if (target != null && (steeringPart == null || !target.IsChildOf(steeringPart))) outsidePoints.Add(target);
            }

            return outsidePoints;
        }

        private static Transform GetSteeringPart(JUVehicleParts parts)
        {
            if (parts.SteeringPivot != null) return parts.SteeringPivot;
            if (parts.SteeringWheel != null) return parts.SteeringWheel;

            JUVehicleSteerWheel steerWheel = parts.Vehicle.GetComponent<JUVehicleSteerWheel>();
            return steerWheel != null ? steerWheel.SteeringWheel : null;
        }

        private static void WarnHandsOutsideSteering(JUVehicleCharacterIK characterIK, JUVehicleSetupProfile profile, JUVehicleParts parts, JUProfileReport report)
        {
            if (parts.SteeringWheel != null) return;

            List<Transform> outsidePoints = FindHandsOutsideSteering(characterIK, profile, parts);
            if (outsidePoints.Count == 0) return;

            string steeringName = profile.IsTwoWheeler ? "Handlebar" : "Steering Wheel";
            string pointNames = string.Join(", ", outsidePoints.ConvertAll(outsidePoint => $"'{outsidePoint.name}'"));

            report.Warnings.Add($"{pointNames} will not turn with the steering, because the {steeringName} was not found. Assign it in Vehicle Parts and apply the Driver IK.");
        }

        public static Transform CreateMissingDriverPoint(JUVehicleCharacterIK characterIK, JUDriverPoint point, JUVehicleSetupProfile profile, JUVehicleParts parts, JUProfileReport report)
        {
            Transform target = CreateDriverPoint(point, parts.Vehicle.transform);

            SerializedObject serializedCharacterIK = new SerializedObject(characterIK);
            serializedCharacterIK.FindProperty(GetDriverTargetPath(point)).objectReferenceValue = target;
            serializedCharacterIK.ApplyModifiedProperties();

            PlaceDriverPoint(target, point, profile, parts, isNewTarget: true, report);
            return target;
        }

        public static void CaptureDriverPoints(GameObject vehicle, JUVehicleSetupProfile profile, List<string> warnings)
        {
            JUVehicleCharacterIK characterIK = vehicle.GetComponent<JUVehicleCharacterIK>();

            if (characterIK == null)
            {
                warnings.Add("The vehicle has no JU Vehicle Character IK, so the driver points were not read.");
                return;
            }

            Transform root = vehicle.transform;
            Transform revPivot = GetDriverTarget(characterIK, JUDriverPoint.RevPivot);

            foreach (JUDriverPoint point in Enum.GetValues(typeof(JUDriverPoint)))
            {
                Transform target = GetDriverTarget(characterIK, point);

                if (target == null)
                {
                    if (IsOptionalPoint(point, profile)) continue;

                    warnings.Add($"{GetDriverPointName(point)} is not assigned on the JU Vehicle Character IK.");
                    continue;
                }

                Transform parent = JUHierarchyPathUtility.IsChildPart(root, target.parent) ? target.parent : root;

                // Hands are saved outside the rev pivot, because the next vehicle may not have it.
                if (revPivot != null && parent == revPivot) parent = revPivot.parent;

                JUDriverPointData pointData = profile.GetDriverPoint(point);

                pointData.ParentPath = JUHierarchyPathUtility.GetPath(root, parent);
                pointData.LocalPosition = parent.InverseTransformPoint(target.position);
                pointData.LocalRotation = Quaternion.Inverse(parent.rotation) * target.rotation;
            }
        }

        public static Pose GetDefaultDriverPose(JUDriverPoint point, JUVehicleSetupProfile profile, JUVehicleParts parts)
        {
            if (point == JUDriverPoint.RevPivot) return GetDefaultRevPivotPose(profile, parts);

            Transform root = parts.Vehicle.transform;
            return new Pose(root.TransformPoint(GetDefaultDriverPosition(point, profile, parts)), root.rotation);
        }

        private static Pose GetDefaultRevPivotPose(JUVehicleSetupProfile profile, JUVehicleParts parts)
        {
            JUVehicleCharacterIK characterIK = parts.Vehicle.GetComponent<JUVehicleCharacterIK>();
            JUDriverPoint revPoint = GetRevPoint(characterIK.RevOptions.Target);
            Transform revTarget = GetDriverTarget(characterIK, revPoint);

            Pose targetPose = revTarget != null ? new Pose(revTarget.position, revTarget.rotation) : GetDefaultDriverPose(revPoint, profile, parts);

            // The axis points to the left of the vehicle, so the grip turns towards the driver.
            Quaternion axisRotation = Quaternion.FromToRotation(characterIK.RevOptions.PivotAxis, Vector3.left);

            return new Pose(targetPose.position + targetPose.rotation * HandGripOffset, parts.Vehicle.transform.rotation * axisRotation);
        }

        private static JUDriverPoint GetRevPoint(JUVehicleCharacterIK.RevTargetLimb limb)
        {
            switch (limb)
            {
                case JUVehicleCharacterIK.RevTargetLimb.LeftHand: return JUDriverPoint.LeftHand;
                case JUVehicleCharacterIK.RevTargetLimb.LeftFoot: return JUDriverPoint.LeftFoot;
                case JUVehicleCharacterIK.RevTargetLimb.RightFoot: return JUDriverPoint.RightFoot;
                default: return JUDriverPoint.RightHand;
            }
        }

        private static Vector3 GetDefaultDriverPosition(JUDriverPoint point, JUVehicleSetupProfile profile, JUVehicleParts parts)
        {
            Transform root = parts.Vehicle.transform;
            Bounds body = GetBodyBounds(parts.Vehicle, GetWheelMeshes(parts.Wheels));
            float groundHeight = TryGetAxleHeight(root, parts.Wheels, out float axleHeight) ? axleHeight - profile.WheelColliders.Radius / Mathf.Abs(root.lossyScale.y) : body.min.y;
            float sideSign = point == JUDriverPoint.LeftHand || point == JUDriverPoint.LeftFoot ? -1 : 1;

            Vector3 seat;
            Vector3 footOffset;
            Vector3 handOffset;
            Vector3 cameraOffset;

            switch (profile.VehicleType)
            {
                case JUVehicleType.Motorcycle:
                case JUVehicleType.Bicycle:
                    seat = new Vector3(0, groundHeight + body.size.y * 0.45f, body.center.z - body.extents.z * 0.35f);
                    footOffset = new Vector3(0.2f, 0, 0.28f);
                    handOffset = new Vector3(0.27f, 0.45f, 0.55f);
                    cameraOffset = new Vector3(0, 0.85f, 0.3f);
                    break;
                case JUVehicleType.Hover:
                    seat = new Vector3(0, body.max.y, body.center.z);
                    footOffset = new Vector3(0.15f, 0, 0.3f);
                    handOffset = new Vector3(0.25f, 0.4f, 0.4f);
                    cameraOffset = new Vector3(0, 0.85f, 0.15f);
                    break;
                default:
                    seat = new Vector3(body.center.x - body.extents.x * 0.45f, groundHeight + 0.1f, body.center.z);
                    footOffset = new Vector3(0.16f, 0.25f, 0.74f);
                    handOffset = new Vector3(0.2f, 0.75f, 0.45f);
                    cameraOffset = new Vector3(0, 1.15f, 0);
                    break;
            }

            switch (point)
            {
                case JUDriverPoint.LeftFoot:
                case JUDriverPoint.RightFoot:
                    return seat + new Vector3(footOffset.x * sideSign, footOffset.y, footOffset.z);
                case JUDriverPoint.LeftHand:
                case JUDriverPoint.RightHand:
                    if (JUVehicleSteeringUtility.TryGetSteeringBounds(parts, out Bounds steeringBounds))
                    {
                        return steeringBounds.center + Vector3.right * (steeringBounds.extents.x * HandGripPercent * sideSign);
                    }

                    return seat + new Vector3(handOffset.x * sideSign, handOffset.y, handOffset.z);
                case JUDriverPoint.FirstPersonCamera:
                    return seat + cameraOffset;
                default:
                    return seat;
            }
        }

        public static Transform GetDriverParent(JUDriverPoint point, JUDriverPointData pointData, JUVehicleParts parts)
        {
            if (IsSteeringPoint(point) && parts.SteeringPivot != null) return parts.SteeringPivot;

            Transform savedParent = pointData != null ? FindSavedParent(parts.Vehicle.transform, pointData) : null;
            if (savedParent != null) return savedParent;

            Transform root = parts.Vehicle.transform;

            switch (point)
            {
                case JUDriverPoint.LeftHand:
                case JUDriverPoint.RightHand:
                case JUDriverPoint.RevPivot:
                    return parts.SteeringWheel != null ? parts.SteeringWheel : root;
                case JUDriverPoint.LeftFoot:
                    return parts.LeftPedal != null ? parts.LeftPedal : root;
                case JUDriverPoint.RightFoot:
                    return parts.RightPedal != null ? parts.RightPedal : root;
                default:
                    return root;
            }
        }

        private static string GetDriverTargetPath(JUDriverPoint point)
        {
            switch (point)
            {
                case JUDriverPoint.LeftHand: return "InverseKinematicTargetPositions.LeftHandPositionIK";
                case JUDriverPoint.RightHand: return "InverseKinematicTargetPositions.RightHandPositionIK";
                case JUDriverPoint.LeftFoot: return "InverseKinematicTargetPositions.LeftFootPositionIK";
                case JUDriverPoint.RightFoot: return "InverseKinematicTargetPositions.RightFootPositionIK";
                case JUDriverPoint.FirstPersonCamera: return "FirstPersonCameraOptions.CameraPosition";
                case JUDriverPoint.RevPivot: return "InverseKinematicTargetPositions.RevPivotRotation";
                default: return "InverseKinematicTargetPositions.CharacterPosition";
            }
        }

        private static Transform CreateDriverPoint(JUDriverPoint point, Transform root)
        {
            GameObject pointObject = new GameObject(GetDriverPointName(point));
            Undo.RegisterCreatedObjectUndo(pointObject, "Create Driver Point");
            pointObject.transform.SetParent(root, false);

            if (point == JUDriverPoint.FirstPersonCamera || point == JUDriverPoint.RevPivot) return pointObject.transform;

            JUGizmoDrawer gizmoDrawer = pointObject.AddComponent<JUGizmoDrawer>();
            gizmoDrawer.DrawMode = JUGizmoDrawer.DrawType.Both;
            gizmoDrawer.MirrorX = point == JUDriverPoint.RightHand || point == JUDriverPoint.RightFoot;

            switch (point)
            {
                case JUDriverPoint.LeftHand:
                case JUDriverPoint.RightHand:
                    gizmoDrawer.ModelToDraw = JUGizmoDrawer.DrawMesh.ClosedHand;
                    break;
                case JUDriverPoint.LeftFoot:
                case JUDriverPoint.RightFoot:
                    gizmoDrawer.ModelToDraw = JUGizmoDrawer.DrawMesh.Foot;
                    break;
                default:
                    gizmoDrawer.ModelToDraw = JUGizmoDrawer.DrawMesh.Humanoid;
                    break;
            }

            return pointObject.transform;
        }

        private static void PlaceDriverPoint(Transform target, JUDriverPoint point, JUVehicleSetupProfile profile, JUVehicleParts parts, bool isNewTarget, JUProfileReport report)
        {
            Transform root = parts.Vehicle.transform;
            JUDriverPointData pointData = profile.FindDriverPoint(point);
            Pose worldPose = new Pose(target.position, target.rotation);

            if (pointData != null)
            {
                Transform savedParent = FindSavedParent(root, pointData);
                if (savedParent == null) savedParent = GetDriverParent(point, null, parts);

                worldPose = new Pose(savedParent.TransformPoint(pointData.LocalPosition), savedParent.rotation * pointData.LocalRotation);
            }
            else if (isNewTarget)
            {
                worldPose = GetDefaultDriverPose(point, profile, parts);
            }

            SetDriverPointParent(target, GetDriverParent(point, pointData, parts), report);

            if (point == JUDriverPoint.RevPivot)
            {
                SetPivotPose(target, worldPose, DriverPointUndoName);
                return;
            }

            Undo.RecordObject(target, DriverPointUndoName);
            target.SetPositionAndRotation(worldPose.position, worldPose.rotation);
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }

        private static Transform FindSavedParent(Transform root, JUDriverPointData pointData)
        {
            return string.IsNullOrEmpty(pointData.ParentPath) ? root : FindPart(root, pointData.ParentPath);
        }

        private static void SetDriverPointParent(Transform target, Transform parent, JUProfileReport report)
        {
            if (target == null || target.parent == parent) return;

            if (PrefabUtility.IsPartOfPrefabInstance(target))
            {
                report.Warnings.Add($"'{target.name}' belongs to a prefab and can't be moved inside '{parent.name}'. Unpack the prefab to change its parent.");
                return;
            }

            Undo.SetTransformParent(target, parent, DriverPointUndoName);
        }
        #endregion

        #region PARTS
        public static int DetectParts(GameObject vehicle, JUVehicleSetupProfile profile)
        {
            Transform root = vehicle.transform;
            JUVehiclePartPaths parts = profile.Parts;
            int detectedPartCount = 0;

            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child == root || child.GetComponent<WheelCollider>() != null || GetPivotContent(child) != null) continue;

                string childName = child.name;

                if (TryDetectPart(ref parts.SteeringWheel, root, child, JUVehiclePartNames.IsSteeringWheelName(childName))) detectedPartCount++;
                if (TryDetectPart(ref parts.PedalBar, root, child, JUVehiclePartNames.IsPedalBarName(childName))) detectedPartCount++;
                if (TryDetectPart(ref parts.LeftPedal, root, child, JUVehiclePartNames.IsPedalName(childName, JUNameSide.Left))) detectedPartCount++;
                if (TryDetectPart(ref parts.RightPedal, root, child, JUVehiclePartNames.IsPedalName(childName, JUNameSide.Right))) detectedPartCount++;
                if (TryDetectPart(ref parts.TailStrike, root, child, JUVehiclePartNames.IsTailName(childName))) detectedPartCount++;
            }

            if (profile.IsTwoWheeler) detectedPartCount += DetectSuspensionParts(root, parts);

            return detectedPartCount;
        }

        private static int DetectSuspensionParts(Transform root, JUVehiclePartPaths parts)
        {
            Transform steeringWheel = FindPart(root, parts.SteeringWheel);
            int detectedPartCount = 0;

            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child == root || child.GetComponent<WheelCollider>() != null || GetPivotContent(child) != null) continue;

                bool isFrontFork = JUVehiclePartNames.IsFrontForkName(child.name) && (steeringWheel == null || !steeringWheel.IsChildOf(child));

                if (TryDetectPart(ref parts.FrontFork, root, child, isFrontFork)) detectedPartCount++;
                if (TryDetectPart(ref parts.Swingarm, root, child, JUVehiclePartNames.IsSwingarmName(child.name))) detectedPartCount++;
            }

            return detectedPartCount;
        }

        private static bool TryDetectPart(ref string partPath, Transform root, Transform child, bool isMatch)
        {
            if (!isMatch || FindPart(root, partPath) != null) return false;

            partPath = GetPartPath(root, child);
            return true;
        }
        #endregion
    }
}

#endif
