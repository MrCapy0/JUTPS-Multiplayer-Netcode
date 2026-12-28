#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPS.VehicleSystem;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static partial class JUVehicleSuspensionUtility
    {
        public const string UndoName = "Setup Visual Suspension";

        private const string ForkDirectionName = "Fork Direction";
        private const string TurnForkUndoName = "Turn Fork Direction";
        private const string MoveSwingarmPivotUndoName = "Move Swingarm Pivot";

        private const float MinForkRise = 0.05f;

        // Uses the last 15% of the swingarm vertices.
        private const float PivotEndPercent = 0.85f;

        private static Transform cachedSwingarm;
        private static Matrix4x4 cachedSwingarmMatrix;
        private static Vector3 cachedWheelCenter;
        private static Vector3 cachedSwingarmPivot;

        #region SETUP
        public static bool UsesVisualSuspension(JUVehicleSetupProfile profile)
        {
            return profile.IsTwoWheeler && profile.VisualSuspension.EnableVisualSuspension;
        }

        public static bool NeedsForkInPivot(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            if (!UsesVisualSuspension(profile) || !JUVehicleSteeringUtility.UsesSteeringPivot(profile)) return false;
            if (parts.FrontFork == null || parts.FrontWheel == null || parts.SteeringWheel == null || GetFrontForkProblem(parts) != null) return false;

            return !parts.FrontFork.IsChildOf(parts.SteeringPivot != null ? parts.SteeringPivot : parts.SteeringWheel);
        }

        public static bool IsForkBlockedByPrefab(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            return NeedsForkInPivot(parts, profile) && PrefabUtility.IsPartOfPrefabInstance(parts.FrontFork);
        }

        public static bool IsSwingarmBlockedByPrefab(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            if (!UsesVisualSuspension(profile) || parts.Swingarm == null || parts.SwingarmPivot != null || parts.RearWheel == null) return false;

            return GetSwingarmProblem(parts) == null && PrefabUtility.IsPartOfPrefabInstance(parts.Swingarm);
        }

        public static void SetupVisualSuspension(JUVehicleParts parts, JUVehicleSetupProfile profile, JUProfileReport report)
        {
            if (!UsesVisualSuspension(profile)) return;

            SetupFrontSuspension(parts, profile, report);
            SetupBackSuspension(parts, profile, report);
        }

        private static void SetupFrontSuspension(JUVehicleParts parts, JUVehicleSetupProfile profile, JUProfileReport report)
        {
            JUWheelParts frontWheel = parts.FrontWheel;
            if (frontWheel == null) return;

            if (frontWheel.Collider == null)
            {
                report.Warnings.Add("The front visual suspension needs the front wheel collider. Generate the wheel colliders and set it up again.");
                return;
            }

            string forkProblem = GetFrontForkProblem(parts);
            if (forkProblem != null) report.Warnings.Add(forkProblem + " The fork was left out of the visual suspension.");

            PutForkInPivot(parts, profile, report);

            Transform frontFork = forkProblem == null ? parts.FrontFork : null;
            Transform forkDirection = SetupForkDirection(parts, profile, frontFork, report);
            if (forkDirection == null) return;

            VisualSuspensionController suspension = FindFrontSuspension(parts);

            if (suspension == null)
            {
                suspension = Undo.AddComponent<VisualSuspensionController>(frontFork != null ? frontFork.gameObject : forkDirection.gameObject);
                report.AddedComponentCount++;
            }

            Undo.RecordObject(suspension, UndoName);

            if (suspension.ForkAxisReference != forkDirection)
            {
                suspension.ForkAxisReference = forkDirection;
                suspension.ForkAxisDirection = VisualSuspensionController.AxisDirection.Forward;
            }

            Vector3 forkUp = GetForkUp(forkDirection, suspension.ForkAxisDirection, parts.Vehicle.transform.up);

            suspension.WheelVisual = frontWheel.Visual;
            suspension.WheelColliderSource = frontWheel.Collider;
            suspension.EnableWheelMovement = true;
            suspension.EnableWheelAxisLock = true;
            suspension.EnableWheelTravelLimit = true;
            suspension.MaxCompression = profile.VisualSuspension.MaxCompression;
            suspension.MaxExtension = profile.VisualSuspension.MaxExtension;

            suspension.ForkPart = frontFork;
            suspension.PartMode = frontFork != null ? VisualSuspensionController.ForkPartMode.FollowWheel : VisualSuspensionController.ForkPartMode.None;
            suspension.Orientation = VisualSuspensionController.ForkPartOrientation.None;
            suspension.EnablePartAxisLock = frontFork != null;

            suspension.FollowOffset = frontFork != null ? Vector3.Dot(frontFork.position - frontWheel.Visual.position, forkUp) - suspension.WheelAxisOffset : 0;

            PrefabUtility.RecordPrefabInstancePropertyModifications(suspension);
        }

        private static void PutForkInPivot(JUVehicleParts parts, JUVehicleSetupProfile profile, JUProfileReport report)
        {
            if (parts.SteeringPivot == null || !NeedsForkInPivot(parts, profile)) return;

            if (PrefabUtility.IsPartOfPrefabInstance(parts.FrontFork))
            {
                report.Warnings.Add($"'{parts.FrontFork.name}' has to go inside the handlebar pivot to turn, but it belongs to a prefab. Unpack the prefab and set up the visual suspension again.");
                return;
            }

            Undo.SetTransformParent(parts.FrontFork, parts.SteeringPivot, UndoName);
        }

        private static void SetupBackSuspension(JUVehicleParts parts, JUVehicleSetupProfile profile, JUProfileReport report)
        {
            JUWheelParts backWheel = parts.RearWheel;
            if (parts.Swingarm == null || backWheel == null) return;

            string swingarmProblem = GetSwingarmProblem(parts);

            if (swingarmProblem != null)
            {
                report.Warnings.Add(swingarmProblem + " The back visual suspension was skipped.");
                return;
            }

            Transform swingarmPivot = SetupSwingarmPivot(parts, profile, report);
            if (swingarmPivot == null) return;

            VisualSuspensionController suspension = FindBackSuspension(parts);

            if (suspension == null)
            {
                suspension = Undo.AddComponent<VisualSuspensionController>(swingarmPivot.gameObject);
                report.AddedComponentCount++;
            }

            Undo.RecordObject(suspension, UndoName);

            suspension.WheelVisual = backWheel.Visual;
            suspension.ForkPart = swingarmPivot;
            suspension.PartMode = VisualSuspensionController.ForkPartMode.LookAtOnly;
            suspension.PartLocalAxis = VisualSuspensionController.LocalAxis.Z;
            suspension.UseInvertedAim = false;
            suspension.UseParentPlaneConstraint = true;
            suspension.AngleOffset = Vector3.zero;

            PrefabUtility.RecordPrefabInstancePropertyModifications(suspension);
        }

        public static string GetFrontForkProblem(JUVehicleParts parts)
        {
            Transform frontFork = parts.FrontFork;
            if (frontFork == null) return null;

            if (parts.SteeringWheel != null && parts.SteeringWheel.IsChildOf(frontFork))
            {
                return $"The front fork '{frontFork.name}' holds the handlebar. Assign the lower part of the fork, the one that slides with the front wheel.";
            }

            if (parts.FrontWheel != null && frontFork.IsChildOf(parts.FrontWheel.Visual))
            {
                return $"The front fork '{frontFork.name}' is inside the front wheel, so it would spin with it.";
            }

            if (frontFork.GetComponentInChildren<WheelCollider>(true) != null)
            {
                return $"The front fork '{frontFork.name}' holds a wheel collider, so it would move the physics too. Take the wheel collider out of the fork.";
            }

            return null;
        }

        public static string GetSwingarmProblem(JUVehicleParts parts)
        {
            Transform swingarm = parts.Swingarm;
            if (swingarm == null) return null;

            if (parts.FrontWheel != null && parts.FrontWheel.Visual.IsChildOf(swingarm))
            {
                return $"The swingarm '{swingarm.name}' holds the front wheel. Assign only the swingarm, the part that turns with the back wheel.";
            }

            if (parts.RearWheel != null && swingarm.IsChildOf(parts.RearWheel.Visual))
            {
                return $"The swingarm '{swingarm.name}' is inside the back wheel, so it would spin with it.";
            }

            return null;
        }
        #endregion

        #region FIND
        public static VisualSuspensionController FindFrontSuspension(JUVehicleParts parts)
        {
            return FindSuspension(parts, parts.FrontWheel, isLookingAtWheel: false);
        }

        public static VisualSuspensionController FindBackSuspension(JUVehicleParts parts)
        {
            return FindSuspension(parts, parts.RearWheel, isLookingAtWheel: true);
        }

        public static Transform GetSuspensionPart(VisualSuspensionController suspension)
        {
            return suspension.ForkPart != null ? suspension.ForkPart : suspension.transform;
        }

        private static VisualSuspensionController FindSuspension(JUVehicleParts parts, JUWheelParts wheel, bool isLookingAtWheel)
        {
            if (wheel == null) return null;

            foreach (VisualSuspensionController suspension in parts.Vehicle.GetComponentsInChildren<VisualSuspensionController>(true))
            {
                bool isLookAtOnly = suspension.PartMode == VisualSuspensionController.ForkPartMode.LookAtOnly;
                if (isLookAtOnly == isLookingAtWheel && IsSuspensionOf(suspension, wheel)) return suspension;
            }

            return null;
        }

        private static bool IsSuspensionOf(VisualSuspensionController suspension, JUWheelParts wheel)
        {
            if (wheel.Collider != null && suspension.WheelColliderSource == wheel.Collider) return true;

            return suspension.WheelVisual != null && suspension.WheelVisual.IsChildOf(wheel.Visual);
        }

        public static Vector3 GetWheelCenter(JUVehicleParts parts, JUWheelParts wheel)
        {
            Transform root = parts.Vehicle.transform;
            return JUVehicleStructureUtility.TryGetLocalBounds(root, wheel.Mesh, null, out Bounds bounds) ? root.TransformPoint(bounds.center) : wheel.Visual.position;
        }
        #endregion

        #region FORK
        public static Transform FindForkDirection(JUVehicleParts parts)
        {
            VisualSuspensionController suspension = FindFrontSuspension(parts);

            if (suspension != null && JUHierarchyPathUtility.IsChildPart(parts.Vehicle.transform, suspension.ForkAxisReference))
            {
                return suspension.ForkAxisReference;
            }

            return GetForkDirectionParent(parts).Find(ForkDirectionName);
        }

        public static Vector3 GetForkAxis(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            JUVisualSuspensionData suspensionData = profile.VisualSuspension;

            if (suspensionData.HasForkAxis && suspensionData.ForkAxis.sqrMagnitude > 0.0001f)
            {
                return parts.Vehicle.transform.rotation * suspensionData.ForkAxis.normalized;
            }

            return GetAutoForkAxis(parts, profile);
        }

        public static Vector3 GetAutoForkAxis(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            Vector3 steeringAxis = JUVehicleSteeringUtility.GetSteeringAxis(parts, profile);
            return Vector3.Dot(steeringAxis, parts.Vehicle.transform.up) < 0 ? -steeringAxis : steeringAxis;
        }

        public static Vector3 GetForkUp(JUVehicleParts parts, Transform forkDirection)
        {
            VisualSuspensionController suspension = FindFrontSuspension(parts);
            bool usesSuspensionAxis = suspension != null && suspension.ForkAxisReference == forkDirection;
            VisualSuspensionController.AxisDirection axisDirection = usesSuspensionAxis ? suspension.ForkAxisDirection : VisualSuspensionController.AxisDirection.Forward;

            return GetForkUp(forkDirection, axisDirection, parts.Vehicle.transform.up);
        }

        // Positive tilts the top of the fork back.
        public static float GetForkAngle(JUVehicleParts parts, Transform forkDirection)
        {
            Transform root = parts.Vehicle.transform;
            Vector3 sideForkUp = Vector3.ProjectOnPlane(GetForkUp(parts, forkDirection), root.right);

            return Vector3.SignedAngle(root.up, sideForkUp, -root.right);
        }

        public static void SetForkAngle(JUVehicleParts parts, Transform forkDirection, float forkAngle)
        {
            Transform root = parts.Vehicle.transform;
            SetForkAxis(parts, forkDirection, Quaternion.AngleAxis(forkAngle, -root.right) * root.up);
        }

        public static void SetForkAxis(JUVehicleParts parts, Transform forkDirection, Vector3 forkAxis)
        {
            TurnForkDirection(forkDirection, Quaternion.FromToRotation(GetForkUp(parts, forkDirection), forkAxis));
        }

        public static void TurnForkDirection(Transform forkDirection, Quaternion turn)
        {
            Undo.RecordObject(forkDirection, TurnForkUndoName);
            forkDirection.rotation = turn * forkDirection.rotation;
            PrefabUtility.RecordPrefabInstancePropertyModifications(forkDirection);
        }

        private static Transform SetupForkDirection(JUVehicleParts parts, JUVehicleSetupProfile profile, Transform frontFork, JUProfileReport report)
        {
            Transform forkParent = GetForkDirectionParent(parts);
            Transform forkDirection = FindForkDirection(parts);

            if (forkDirection == null) return CreateForkDirection(parts, forkParent, GetForkAxis(parts, profile));

            if (frontFork != null && forkDirection.IsChildOf(frontFork))
            {
                if (PrefabUtility.IsPartOfPrefabInstance(forkDirection))
                {
                    report.Warnings.Add($"'{forkDirection.name}' is inside the front fork and would slide with it, but it belongs to a prefab. Unpack the prefab and set up the visual suspension again.");
                    return null;
                }

                Undo.SetTransformParent(forkDirection, forkParent, UndoName);
            }

            if (profile.VisualSuspension.HasForkAxis) SetForkAxis(parts, forkDirection, GetForkAxis(parts, profile));

            return forkDirection;
        }

        private static Transform CreateForkDirection(JUVehicleParts parts, Transform forkParent, Vector3 forkAxis)
        {
            GameObject forkObject = new GameObject(ForkDirectionName);
            Undo.RegisterCreatedObjectUndo(forkObject, UndoName);
            forkObject.layer = forkParent.gameObject.layer;

            Transform forkDirection = forkObject.transform;
            forkDirection.SetParent(forkParent, false);
            forkDirection.SetPositionAndRotation(GetWheelCenter(parts, parts.FrontWheel), GetForkRotation(parts.Vehicle.transform, forkAxis));

            return forkDirection;
        }

        private static Transform GetForkDirectionParent(JUVehicleParts parts)
        {
            if (parts.SteeringPivot != null) return parts.SteeringPivot;

            return parts.SteeringWheel != null ? parts.SteeringWheel : parts.Vehicle.transform;
        }

        private static Quaternion GetForkRotation(Transform root, Vector3 forkAxis)
        {
            Vector3 upDirection = Vector3.Cross(forkAxis, root.right);
            return upDirection.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(forkAxis, upDirection) : Quaternion.LookRotation(forkAxis);
        }

        private static Vector3 GetForkUp(Transform forkDirection, VisualSuspensionController.AxisDirection axisDirection, Vector3 bodyUp)
        {
            Vector3 forkAxis;

            switch (axisDirection)
            {
                case VisualSuspensionController.AxisDirection.Up:
                    forkAxis = forkDirection.up;
                    break;
                case VisualSuspensionController.AxisDirection.Right:
                    forkAxis = forkDirection.right;
                    break;
                default:
                    forkAxis = forkDirection.forward;
                    break;
            }

            return Vector3.Dot(forkAxis, bodyUp) < 0 ? -forkAxis : forkAxis;
        }
        #endregion

        #region SWINGARM
        private static Transform SetupSwingarmPivot(JUVehicleParts parts, JUVehicleSetupProfile profile, JUProfileReport report)
        {
            Pose pivotPose = GetSwingarmPivotPose(parts, profile);

            if (parts.SwingarmPivot != null)
            {
                JUVehicleStructureUtility.SetPivotPose(parts.SwingarmPivot, pivotPose, UndoName);
                return parts.SwingarmPivot;
            }

            if (PrefabUtility.IsPartOfPrefabInstance(parts.Swingarm))
            {
                report.Warnings.Add($"'{parts.Swingarm.name}' needs a pivot to turn, but it belongs to a prefab. Unpack the prefab and set up the visual suspension again.");
                return null;
            }

            parts.SwingarmPivot = JUVehicleStructureUtility.CreatePivot(parts.Swingarm, pivotPose, UndoName);
            return parts.SwingarmPivot;
        }

        public static Pose GetSwingarmPivotPose(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            JUVisualSuspensionData suspensionData = profile.VisualSuspension;
            Vector3 position;

            if (parts.SwingarmPivot != null && !suspensionData.HasSwingarmPivot)
            {
                position = parts.SwingarmPivot.position;
            }
            else
            {
                Bounds bounds = GetSwingarmBounds(parts);
                Vector3 localPosition = suspensionData.HasSwingarmPivot ? bounds.center + suspensionData.SwingarmPivotOffset : GetAutoSwingarmPivot(parts, bounds);

                position = parts.Vehicle.transform.TransformPoint(localPosition);
            }

            return new Pose(position, GetSwingarmRotation(parts, position));
        }

        public static Vector3 GetAutoSwingarmPivotPosition(JUVehicleParts parts)
        {
            return parts.Vehicle.transform.TransformPoint(GetAutoSwingarmPivot(parts, GetSwingarmBounds(parts)));
        }

        public static void MoveSwingarmPivot(JUVehicleParts parts, Vector3 position)
        {
            JUVehicleStructureUtility.SetPivotPose(parts.SwingarmPivot, new Pose(position, GetSwingarmRotation(parts, position)), MoveSwingarmPivotUndoName);
        }

        public static Quaternion GetSwingarmRotation(JUVehicleParts parts, Vector3 pivotPosition)
        {
            Transform parent = parts.SwingarmPivot != null ? parts.SwingarmPivot.parent : parts.Swingarm.parent;
            Vector3 upDirection = parent != null ? parent.up : Vector3.up;
            Vector3 lateralDirection = parent != null ? parent.right : Vector3.right;
            Vector3 aimDirection = Vector3.ProjectOnPlane(parts.RearWheel.Visual.position - pivotPosition, lateralDirection);

            if (aimDirection.sqrMagnitude < 0.000001f) return parent != null ? parent.rotation : Quaternion.identity;

            return Quaternion.LookRotation(aimDirection, upDirection);
        }

        private static Vector3 GetAutoSwingarmPivot(JUVehicleParts parts, Bounds swingarmBounds)
        {
            Transform root = parts.Vehicle.transform;
            Vector3 wheelCenter = root.InverseTransformPoint(GetWheelCenter(parts, parts.RearWheel));
            Matrix4x4 swingarmMatrix = root.worldToLocalMatrix * parts.Swingarm.localToWorldMatrix;

            if (parts.Swingarm == cachedSwingarm && swingarmMatrix == cachedSwingarmMatrix && wheelCenter == cachedWheelCenter) return cachedSwingarmPivot;

            cachedSwingarm = parts.Swingarm;
            cachedSwingarmMatrix = swingarmMatrix;
            cachedWheelCenter = wheelCenter;
            cachedSwingarmPivot = FindSwingarmEnd(parts, swingarmBounds, wheelCenter);

            return cachedSwingarmPivot;
        }

        private static Vector3 FindSwingarmEnd(JUVehicleParts parts, Bounds swingarmBounds, Vector3 wheelCenter)
        {
            Transform root = parts.Vehicle.transform;
            List<Vector3> vertices = JUVehicleStructureUtility.GetWorldVertices(parts.Swingarm, JUVehicleStructureUtility.GetWheelMeshes(parts.Wheels)).ConvertAll(root.InverseTransformPoint);

            float farthestDistance = 0;

            foreach (Vector3 vertex in vertices)
            {
                farthestDistance = Mathf.Max(farthestDistance, GetSideDistance(vertex, wheelCenter));
            }

            if (farthestDistance <= 0)
            {
                float endZ = wheelCenter.z < swingarmBounds.center.z ? swingarmBounds.max.z : swingarmBounds.min.z;
                return new Vector3(swingarmBounds.center.x, swingarmBounds.center.y, endZ);
            }

            Vector3 pivot = Vector3.zero;
            int endVertexCount = 0;

            foreach (Vector3 vertex in vertices)
            {
                if (GetSideDistance(vertex, wheelCenter) < farthestDistance * PivotEndPercent) continue;

                pivot += vertex;
                endVertexCount++;
            }

            pivot /= endVertexCount;
            pivot.x = swingarmBounds.center.x;

            return pivot;
        }

        private static float GetSideDistance(Vector3 point, Vector3 wheelCenter)
        {
            return new Vector2(point.y - wheelCenter.y, point.z - wheelCenter.z).magnitude;
        }

        private static Bounds GetSwingarmBounds(JUVehicleParts parts)
        {
            Transform root = parts.Vehicle.transform;

            if (JUVehicleStructureUtility.TryGetLocalBounds(root, parts.Swingarm, JUVehicleStructureUtility.GetWheelMeshes(parts.Wheels), out Bounds bounds)) return bounds;

            return new Bounds(root.InverseTransformPoint(parts.Swingarm.position), Vector3.zero);
        }

        private static Transform GetSwingarmTurningPart(JUVehicleParts parts)
        {
            if (parts.Swingarm == null || parts.RearWheel == null) return null;
            if (parts.SwingarmPivot != null) return parts.SwingarmPivot;

            VisualSuspensionController suspension = FindBackSuspension(parts);
            return suspension != null && GetSuspensionPart(suspension) == parts.Swingarm ? parts.Swingarm : null;
        }
        #endregion

        #region CAPTURE
        public static void CaptureSuspensionPositions(JUVehicleParts parts, JUVisualSuspensionData suspensionData)
        {
            Transform root = parts.Vehicle.transform;
            Transform forkDirection = FindForkDirection(parts);

            if (forkDirection != null)
            {
                suspensionData.HasForkAxis = true;
                suspensionData.ForkAxis = Quaternion.Inverse(root.rotation) * GetForkUp(parts, forkDirection);
            }

            Transform swingarmTurningPart = GetSwingarmTurningPart(parts);

            if (swingarmTurningPart != null)
            {
                suspensionData.HasSwingarmPivot = true;
                suspensionData.SwingarmPivotOffset = root.InverseTransformPoint(swingarmTurningPart.position) - GetSwingarmBounds(parts).center;
            }
        }

        public static void CaptureSuspensionSettings(JUVehicleParts parts, JUVisualSuspensionData suspensionData)
        {
            VisualSuspensionController frontSuspension = FindFrontSuspension(parts);
            suspensionData.EnableVisualSuspension = frontSuspension != null || FindBackSuspension(parts) != null;

            if (frontSuspension == null || !frontSuspension.EnableWheelTravelLimit) return;

            suspensionData.MaxCompression = frontSuspension.MaxCompression;
            suspensionData.MaxExtension = frontSuspension.MaxExtension;
        }
        #endregion

        #region PREVIEW
        // -1 is fully extended and 1 is fully compressed.
        public static float GetPreviewHeight(JUVehicleSetupProfile profile, float suspensionPreview)
        {
            JUWheelColliderSettings wheelColliders = profile.WheelColliders;
            float travelPercent = suspensionPreview > 0 ? 1 - wheelColliders.TargetPosition : wheelColliders.TargetPosition;

            return suspensionPreview * travelPercent * wheelColliders.SuspensionDistance;
        }

        public static float GetForkTravel(JUVisualSuspensionData suspensionData, Vector3 forkUp, Vector3 bodyUp, float height)
        {
            float forkRise = Vector3.Dot(forkUp, bodyUp);
            float travel = forkRise > MinForkRise ? height / forkRise : height * forkRise;

            return Mathf.Clamp(travel, -suspensionData.MaxExtension, suspensionData.MaxCompression);
        }
        #endregion
    }
}

#endif
