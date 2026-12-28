#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPS.VehicleSystem;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    // The steering wheel turns around the local green axis (Y).
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static partial class JUVehicleSteeringUtility
    {
        public const string UndoName = "Setup Steering Pivot";
        public const string FrontWheelUndoName = "Put Front Wheel In Handlebar";

        private const int AxisIterations = 32;

        // Steering axes of the JU demo car and motorcycle.
        private static readonly Vector3 DefaultCarSteeringAxis = new Vector3(0, 0.446f, -0.895f);
        private static readonly Vector3 DefaultTwoWheelerSteeringAxis = new Vector3(0, 0.91f, -0.41f);

        private static readonly Vector3 DriverDirection = new Vector3(0, 0.5f, -1).normalized;

        private static Transform cachedSteeringWheel;
        private static Matrix4x4 cachedSteeringMatrix;
        private static Vector3 cachedRootScale;
        private static Vector3 cachedSteeringAxis;

        #region PIVOT
        public static bool UsesSteeringPivot(JUVehicleSetupProfile profile)
        {
            return profile.HasWheels && profile.IsModuleEnabled(JUVehicleModuleCatalog.SteerWheelType);
        }

        public static bool NeedsSteeringPivot(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            return UsesSteeringPivot(profile) && parts.SteeringWheel != null && parts.SteeringPivot == null;
        }

        public static bool IsBlockedByPrefab(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            return NeedsSteeringPivot(parts, profile) && PrefabUtility.IsPartOfPrefabInstance(parts.SteeringWheel);
        }

        public static Transform SetupSteeringPivot(JUVehicleParts parts, JUVehicleSetupProfile profile, JUProfileReport report)
        {
            if (!UsesSteeringPivot(profile) || parts.SteeringWheel == null) return null;

            if (parts.SteeringPivot != null)
            {
                if (profile.SteeringPivot.HasData) JUVehicleStructureUtility.SetPivotPose(parts.SteeringPivot, GetPivotPose(parts, profile), UndoName);
                return parts.SteeringPivot;
            }

            if (PrefabUtility.IsPartOfPrefabInstance(parts.SteeringWheel))
            {
                report.Warnings.Add($"'{parts.SteeringWheel.name}' needs a steering pivot, but it belongs to a prefab. Unpack the prefab and set up the vehicle again.");
                return null;
            }

            parts.SteeringPivot = JUVehicleStructureUtility.CreatePivot(parts.SteeringWheel, GetPivotPose(parts, profile), UndoName);
            return parts.SteeringPivot;
        }

        public static Pose GetPivotPose(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            Transform root = parts.Vehicle.transform;
            JUSteeringPivotData pivotData = profile.SteeringPivot;
            Vector3 center = GetSteeringCenter(parts);

            Vector3 localPosition = pivotData.HasData ? center + pivotData.PositionOffset : center;
            Quaternion localRotation = pivotData.HasData ? pivotData.LocalRotation : GetAutoRotation(parts, profile);

            return new Pose(root.TransformPoint(localPosition), root.rotation * localRotation);
        }

        public static Pose GetAutoPivotPose(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            Transform root = parts.Vehicle.transform;
            return new Pose(root.TransformPoint(GetSteeringCenter(parts)), root.rotation * GetAutoRotation(parts, profile));
        }

        public static void CaptureSteeringPivot(JUVehicleParts parts, JUSteeringPivotData pivotData)
        {
            Transform pivot = GetCurrentPivot(parts);
            if (pivot == null) return;

            Transform root = parts.Vehicle.transform;

            pivotData.HasData = true;
            pivotData.PositionOffset = root.InverseTransformPoint(pivot.position) - GetSteeringCenter(parts);
            pivotData.LocalRotation = Quaternion.Inverse(root.rotation) * pivot.rotation;
        }

        private static Transform GetCurrentPivot(JUVehicleParts parts)
        {
            if (parts.SteeringPivot != null) return parts.SteeringPivot;

            JUVehicleSteerWheel steerWheel = parts.Vehicle.GetComponent<JUVehicleSteerWheel>();
            return steerWheel != null && JUHierarchyPathUtility.IsChildPart(parts.Vehicle.transform, steerWheel.SteeringWheel) ? steerWheel.SteeringWheel : null;
        }
        #endregion

        #region FRONT WHEEL
        public static bool IsFrontWheelInPivot(JUVehicleParts parts)
        {
            Transform steeringPart = parts.SteeringPivot != null ? parts.SteeringPivot : parts.SteeringWheel;
            return parts.FrontWheel != null && steeringPart != null && parts.FrontWheel.Visual.IsChildOf(steeringPart);
        }

        public static bool NeedsFrontWheelInPivot(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            return profile.IsTwoWheeler && UsesSteeringPivot(profile) && parts.SteeringWheel != null && parts.FrontWheel != null && !IsFrontWheelInPivot(parts);
        }

        public static bool IsFrontWheelBlockedByPrefab(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            return NeedsFrontWheelInPivot(parts, profile) && PrefabUtility.IsPartOfPrefabInstance(parts.FrontWheel.Visual);
        }

        public static void PutFrontWheelInPivot(JUVehicleParts parts, JUVehicleSetupProfile profile, JUProfileReport report)
        {
            if (!profile.IsTwoWheeler || parts.FrontWheel == null || parts.SteeringPivot == null) return;

            Transform frontWheel = parts.FrontWheel.Visual;

            if (!frontWheel.IsChildOf(parts.SteeringPivot))
            {
                if (PrefabUtility.IsPartOfPrefabInstance(frontWheel))
                {
                    report.Warnings.Add($"'{frontWheel.name}' has to go inside the handlebar pivot to turn, but it belongs to a prefab. Unpack the prefab and try again.");
                    return;
                }

                if (parts.SteeringPivot.IsChildOf(frontWheel))
                {
                    report.Warnings.Add($"The handlebar is inside '{frontWheel.name}', so the front wheel can't go inside the handlebar pivot.");
                    return;
                }

                Undo.SetTransformParent(frontWheel, parts.SteeringPivot, FrontWheelUndoName);
            }

            if (frontWheel.parent == parts.SteeringPivot) JUVehicleWheelUtility.AlignWheelPivot(parts.Vehicle.transform, parts.FrontWheel.Mesh, profile.VehicleType, report);
        }
        #endregion

        #region STEERING AXIS
        public static bool TryGetSteeringBounds(JUVehicleParts parts, out Bounds bounds)
        {
            bounds = default;
            if (parts.SteeringWheel == null) return false;

            return JUVehicleStructureUtility.TryGetLocalBounds(parts.Vehicle.transform, parts.SteeringWheel, JUVehicleStructureUtility.GetWheelMeshes(parts.Wheels), out bounds);
        }

        public static Vector3 GetSteeringCenter(JUVehicleParts parts)
        {
            if (TryGetSteeringBounds(parts, out Bounds bounds)) return bounds.center;

            return parts.SteeringWheel != null ? parts.Vehicle.transform.InverseTransformPoint(parts.SteeringWheel.position) : Vector3.zero;
        }

        public static Vector3 GetSteeringAxis(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            if (parts.SteeringPivot != null) return parts.SteeringPivot.up;
            if (parts.SteeringWheel != null) return GetPivotPose(parts, profile).rotation * Vector3.up;

            Vector3 defaultAxis = profile.IsTwoWheeler ? DefaultTwoWheelerSteeringAxis : DefaultCarSteeringAxis;
            return parts.Vehicle.transform.rotation * defaultAxis.normalized;
        }

        public static Quaternion GetAutoRotation(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            return GetAxisRotation(profile.IsTwoWheeler ? GetHandlebarAxis(parts) : GetSteeringWheelAxis(parts));
        }

        public static Quaternion GetAxisRotation(Vector3 steeringAxis)
        {
            Vector3 forward = Vector3.ProjectOnPlane(Vector3.forward, steeringAxis);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.ProjectOnPlane(Vector3.up, steeringAxis);

            return Quaternion.LookRotation(forward, steeringAxis);
        }

        private static Vector3 GetHandlebarAxis(JUVehicleParts parts)
        {
            Transform root = parts.Vehicle.transform;
            JUWheelParts frontWheel = parts.FrontWheel;

            if (frontWheel == null || !JUVehicleStructureUtility.TryGetLocalBounds(root, frontWheel.Mesh, null, out Bounds wheelBounds)) return DefaultTwoWheelerSteeringAxis;

            Vector3 localAxis = GetSteeringCenter(parts) - wheelBounds.center;
            localAxis.x = 0;

            Vector3 axis = ToRotationSpace(root, localAxis);
            if (axis.sqrMagnitude < 0.0001f) return DefaultTwoWheelerSteeringAxis;

            axis.Normalize();
            return axis.y >= 0 ? axis : -axis;
        }

        private static Vector3 GetSteeringWheelAxis(JUVehicleParts parts)
        {
            if (parts.SteeringWheel == null) return DefaultCarSteeringAxis;

            Transform root = parts.Vehicle.transform;
            Matrix4x4 steeringMatrix = root.worldToLocalMatrix * parts.SteeringWheel.localToWorldMatrix;

            if (parts.SteeringWheel == cachedSteeringWheel && steeringMatrix == cachedSteeringMatrix && root.lossyScale == cachedRootScale) return cachedSteeringAxis;

            List<Vector3> vertices = GetVertices(root, parts.SteeringWheel, JUVehicleStructureUtility.GetWheelMeshes(parts.Wheels));
            Vector3 axis = vertices.Count < 3 ? DefaultCarSteeringAxis : GetLeastSpreadDirection(vertices);

            cachedSteeringWheel = parts.SteeringWheel;
            cachedSteeringMatrix = steeringMatrix;
            cachedRootScale = root.lossyScale;
            cachedSteeringAxis = Vector3.Dot(axis, DriverDirection) >= 0 ? axis : -axis;

            return cachedSteeringAxis;
        }

        private static List<Vector3> GetVertices(Transform root, Transform part, ICollection<Transform> excludedParts)
        {
            Quaternion inverseRootRotation = Quaternion.Inverse(root.rotation);
            return JUVehicleStructureUtility.GetWorldVertices(part, excludedParts).ConvertAll(worldVertex => inverseRootRotation * (worldVertex - root.position));
        }

        private static Vector3 GetLeastSpreadDirection(List<Vector3> points)
        {
            Vector3 mean = Vector3.zero;

            foreach (Vector3 point in points)
            {
                mean += point;
            }

            mean /= points.Count;

            float xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;

            foreach (Vector3 point in points)
            {
                Vector3 offset = point - mean;

                xx += offset.x * offset.x;
                xy += offset.x * offset.y;
                xz += offset.x * offset.z;
                yy += offset.y * offset.y;
                yz += offset.y * offset.z;
                zz += offset.z * offset.z;
            }

            float trace = xx + yy + zz;
            Vector3 direction = DefaultCarSteeringAxis;

            for (int i = 0; i < AxisIterations; i++)
            {
                Vector3 nextDirection = new Vector3(
                    (trace - xx) * direction.x - xy * direction.y - xz * direction.z,
                    -xy * direction.x + (trace - yy) * direction.y - yz * direction.z,
                    -xz * direction.x - yz * direction.y + (trace - zz) * direction.z);

                if (nextDirection.sqrMagnitude < 1e-12f) break;

                direction = nextDirection.normalized;
            }

            return direction;
        }

        private static Vector3 ToRotationSpace(Transform root, Vector3 localVector)
        {
            return Quaternion.Inverse(root.rotation) * root.TransformVector(localVector);
        }
        #endregion

        #region PREVIEW
        public static float GetFullSteeringAngle(JUVehicleSetupProfile profile)
        {
            JUComponentModule steerWheelModule = profile.FindModule(JUVehicleModuleCatalog.SteerWheelType);
            JUPropertyOverride rotationMultiplier = steerWheelModule != null ? steerWheelModule.FindProperty("RotationMultiplier") : null;

            float maxSteerAngle = profile.Axles.Count > 0 ? profile.Axles[0].MaxSteerAngle : 0;
            return maxSteerAngle * (rotationMultiplier != null ? rotationMultiplier.FloatValue : 1);
        }
        #endregion
    }
}

#endif
