#if UNITY_EDITOR

using System;
using JUTPS;
using JUTPS.VehicleSystem;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace JUTPSEditor
{
    public enum JUVehicleScenePoint { None, SteeringPivot, ForkDirection, SwingarmPivot, CharacterPosition, LeftHand, RightHand, LeftFoot, RightFoot, FirstPersonCamera, RevPivot }

#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static partial class JUVehicleSceneHandles
    {
        private const string MoveSteeringPivotUndoName = "Move Steering Pivot";
        private const string MoveDriverPointUndoName = "Move Driver Point";

        private const float TurnArcAngle = 50;
        private const float AxisLength = 1.5f;
        private const float AxisLineWidth = 3;
        private const float DottedLineSpace = 4;

        private static readonly Color SteeringAxisColor = new Color(0.45f, 1, 0.35f);
        private static readonly Color TurnDirectionColor = new Color(1, 0.75f, 0.2f);
        private static readonly Color PlannedPivotColor = new Color(1, 1, 1, 0.6f);
        private static readonly Color LeftHandColor = new Color(0.3f, 1, 0.3f, 0.7f);
        private static readonly Color RightHandColor = new Color(0.3f, 0.5f, 1, 0.7f);
        private static readonly Color FootColor = new Color(1, 0.6f, 0.2f, 0.7f);
        private static readonly Color CameraColor = new Color(1, 1, 1, 0.7f);
        private static readonly Color RevPivotColor = new Color(0, 1, 1, 0.7f);
        private static readonly Color CharacterColor = new Color(0.8f, 0.8f, 0.8f, 0.35f);
        private static readonly Color GhostColor = new Color(1, 0.6f, 0.2f, 0.45f);
        private static readonly Color VehicleAreaColor = new Color(0.3f, 0.8f, 1);
        private static readonly Color WheelColor = new Color(0.3f, 0.8f, 1, 0.8f);

        private static readonly BoxBoundsHandle VehicleAreaHandle = new BoxBoundsHandle();

        #region SCENE POINTS
        public static JUVehicleScenePoint ToScenePoint(JUDriverPoint point)
        {
            return JUVehicleScenePoint.CharacterPosition + (int)point;
        }

        public static bool IsDriverPoint(JUVehicleScenePoint point)
        {
            return point >= JUVehicleScenePoint.CharacterPosition;
        }

        public static JUDriverPoint ToDriverPoint(JUVehicleScenePoint point)
        {
            return (JUDriverPoint)(point - JUVehicleScenePoint.CharacterPosition);
        }

        public static bool IsSuspensionPoint(JUVehicleScenePoint point)
        {
            return point == JUVehicleScenePoint.ForkDirection || point == JUVehicleScenePoint.SwingarmPivot;
        }

        public static string GetScenePointName(JUVehicleScenePoint point)
        {
            if (IsDriverPoint(point)) return JUVehicleStructureUtility.GetDriverPointName(ToDriverPoint(point));

            switch (point)
            {
                case JUVehicleScenePoint.ForkDirection: return "Fork Direction";
                case JUVehicleScenePoint.SwingarmPivot: return "Swingarm Pivot";
                default: return "Steering Pivot";
            }
        }

        public static Transform GetSceneTarget(JUVehicleParts parts, JUVehicleScenePoint point)
        {
            switch (point)
            {
                case JUVehicleScenePoint.None: return null;
                case JUVehicleScenePoint.SteeringPivot: return parts.SteeringPivot;
                case JUVehicleScenePoint.ForkDirection: return parts.FrontWheel != null ? JUVehicleSuspensionUtility.FindForkDirection(parts) : null;
                case JUVehicleScenePoint.SwingarmPivot: return parts.RearWheel != null ? parts.SwingarmPivot : null;
            }

            JUVehicleCharacterIK characterIK = parts.Vehicle.GetComponent<JUVehicleCharacterIK>();
            return characterIK != null ? JUVehicleStructureUtility.GetDriverTarget(characterIK, ToDriverPoint(point)) : null;
        }

        public static void SetScenePointPose(JUVehicleScenePoint point, Transform target, Pose worldPose)
        {
            if (point == JUVehicleScenePoint.SteeringPivot)
            {
                JUVehicleStructureUtility.SetPivotPose(target, worldPose, MoveSteeringPivotUndoName);
                return;
            }

            if (point == JUVehicleScenePoint.RevPivot)
            {
                JUVehicleStructureUtility.SetPivotPose(target, worldPose, MoveDriverPointUndoName);
                return;
            }

            Undo.RecordObject(target, MoveDriverPointUndoName);
            target.SetPositionAndRotation(worldPose.position, worldPose.rotation);
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }
        #endregion

        #region DRIVER IK
        public static bool DrawDriverIK(JUVehicleParts parts, JUVehicleSetupProfile profile, ref JUVehicleScenePoint selectedPoint, float steeringPreview)
        {
            JUVehicleCharacterIK characterIK = parts.Vehicle.GetComponent<JUVehicleCharacterIK>();

            if (JUVehicleSteeringUtility.UsesSteeringPivot(profile) && parts.SteeringWheel != null)
            {
                bool isSelected = selectedPoint == JUVehicleScenePoint.SteeringPivot;
                if (DrawSteering(parts, profile, characterIK, steeringPreview, isSelected)) selectedPoint = JUVehicleScenePoint.SteeringPivot;
            }

            if (characterIK != null)
            {
                foreach (JUDriverPoint point in Enum.GetValues(typeof(JUDriverPoint)))
                {
                    Transform target = JUVehicleStructureUtility.GetDriverTarget(characterIK, point);
                    JUVehicleScenePoint scenePoint = ToScenePoint(point);

                    if (target != null && DrawDriverPointButton(target, point, selectedPoint == scenePoint)) selectedPoint = scenePoint;
                }
            }

            Transform selectedTarget = GetSceneTarget(parts, selectedPoint);
            if (selectedTarget == null) return false;

            if (JUWizardSceneHandles.IsReleaseKeyPressed())
            {
                selectedPoint = JUVehicleScenePoint.None;
                return false;
            }

            Vector3 position = selectedTarget.position;
            Quaternion rotation = selectedTarget.rotation;

            if (!JUWizardSceneHandles.EditPose(ref position, ref rotation, canRotate: true)) return false;

            SetScenePointPose(selectedPoint, selectedTarget, new Pose(position, rotation));
            return true;
        }

        private static bool DrawSteering(JUVehicleParts parts, JUVehicleSetupProfile profile, JUVehicleCharacterIK characterIK, float steeringPreview, bool isSelected)
        {
            bool isPlanned = parts.SteeringPivot == null;
            Pose pivotPose = isPlanned ? JUVehicleSteeringUtility.GetPivotPose(parts, profile) : new Pose(parts.SteeringPivot.position, parts.SteeringPivot.rotation);
            float steeringAngle = JUVehicleSteeringUtility.GetFullSteeringAngle(profile) * steeringPreview;

            DrawSteeringPreview(parts, characterIK, pivotPose, steeringAngle);
            DrawSteeringPivot(pivotPose, GetSteeringRadius(parts, pivotPose.position), isPlanned);

            if (isPlanned) return false;

            return JUWizardSceneHandles.DrawPointButton(pivotPose, "Steering Pivot", SteeringAxisColor, isSelected, drawArrow: false);
        }

        private static void DrawSteeringPivot(Pose pivotPose, float radius, bool isPlanned)
        {
            if (Event.current.type != EventType.Repaint) return;

            Vector3 center = pivotPose.position;
            Vector3 axis = pivotPose.rotation * Vector3.up;
            Vector3 top = pivotPose.rotation * Vector3.forward;
            Vector3 axisStart = center - axis * radius * 0.4f;
            Vector3 axisEnd = center + axis * radius * AxisLength;

            using (new Handles.DrawingScope(isPlanned ? PlannedPivotColor : SteeringAxisColor))
            {
                if (isPlanned)
                {
                    Handles.DrawDottedLine(axisStart, axisEnd, DottedLineSpace);
                }
                else
                {
                    Handles.DrawAAPolyLine(AxisLineWidth, axisStart, axisEnd);
                }

                Handles.ConeHandleCap(0, axisEnd, Quaternion.LookRotation(axis), radius * 0.18f, EventType.Repaint);
                Handles.DrawWireDisc(center, axis, radius);
                Handles.DrawLine(center, center + top * radius);
            }

            float arcRadius = radius * 1.15f;
            Vector3 arcEndDirection = Quaternion.AngleAxis(TurnArcAngle, axis) * top;
            Vector3 arcEnd = center + arcEndDirection * arcRadius;

            using (new Handles.DrawingScope(isPlanned ? PlannedPivotColor : TurnDirectionColor))
            {
                Handles.DrawWireArc(center, axis, top, TurnArcAngle, arcRadius);
                Handles.ConeHandleCap(0, arcEnd, Quaternion.LookRotation(Vector3.Cross(axis, arcEndDirection), axis), radius * 0.15f, EventType.Repaint);
            }

            JUWizardSceneHandles.DrawLabel(axisEnd, isPlanned ? "Steering Axis (created when applied)" : "Steering Axis");
            JUWizardSceneHandles.DrawLabel(arcEnd, "Right Turn");
        }

        private static void DrawSteeringPreview(JUVehicleParts parts, JUVehicleCharacterIK characterIK, Pose pivotPose, float steeringAngle)
        {
            if (Mathf.Approximately(steeringAngle, 0) || Event.current.type != EventType.Repaint) return;

            Vector3 axis = pivotPose.rotation * Vector3.up;
            Matrix4x4 turnMatrix = Matrix4x4.Translate(pivotPose.position) * Matrix4x4.Rotate(Quaternion.AngleAxis(steeringAngle, axis)) * Matrix4x4.Translate(-pivotPose.position);
            Transform turningPart = parts.SteeringPivot != null ? parts.SteeringPivot : parts.SteeringWheel;

            JUWizardSceneHandles.DrawPartGhost(turningPart, turnMatrix, GhostColor);

            if (characterIK == null || parts.SteeringPivot == null) return;

            DrawHandGhost(JUVehicleStructureUtility.GetDriverTarget(characterIK, JUDriverPoint.LeftHand), parts.SteeringPivot, turnMatrix);
            DrawHandGhost(JUVehicleStructureUtility.GetDriverTarget(characterIK, JUDriverPoint.RightHand), parts.SteeringPivot, turnMatrix);
        }

        private static void DrawHandGhost(Transform hand, Transform steeringPivot, Matrix4x4 turnMatrix)
        {
            if (hand == null || !hand.IsChildOf(steeringPivot)) return;

            Mesh handMesh = GetPointMesh(hand);
            if (handMesh != null) JUWizardSceneHandles.DrawGhostMesh(handMesh, turnMatrix * hand.localToWorldMatrix, GhostColor);
        }

        private static float GetSteeringRadius(JUVehicleParts parts, Vector3 pivotPosition)
        {
            if (!JUVehicleSteeringUtility.TryGetSteeringBounds(parts, out Bounds bounds)) return HandleUtility.GetHandleSize(pivotPosition) * 0.5f;

            Vector3 extents = bounds.extents;
            return Mathf.Max(extents.x, extents.y, extents.z) * Mathf.Abs(parts.Vehicle.transform.lossyScale.x);
        }

        private static bool DrawDriverPointButton(Transform target, JUDriverPoint point, bool isSelected)
        {
            Mesh pointMesh = GetPointMesh(target);
            string pointName = JUVehicleStructureUtility.GetDriverPointName(point);
            Pose worldPose = new Pose(target.position, target.rotation);

            if (pointMesh == null) return JUWizardSceneHandles.DrawPointButton(worldPose, pointName, GetPointColor(point), isSelected, drawArrow: true);

            return JUWizardSceneHandles.DrawMeshButton(pointMesh, target.localToWorldMatrix, target.position, pointName, GetPointColor(point), isSelected);
        }

        private static Mesh GetPointMesh(Transform target)
        {
            JUGizmoDrawer gizmoDrawer = target.GetComponent<JUGizmoDrawer>();
            return gizmoDrawer != null ? JUGizmoDrawer.GetJUGizmoDefaultMesh(gizmoDrawer.ModelToDraw) : null;
        }

        private static Color GetPointColor(JUDriverPoint point)
        {
            switch (point)
            {
                case JUDriverPoint.LeftHand: return LeftHandColor;
                case JUDriverPoint.RightHand: return RightHandColor;
                case JUDriverPoint.LeftFoot:
                case JUDriverPoint.RightFoot: return FootColor;
                case JUDriverPoint.FirstPersonCamera: return CameraColor;
                case JUDriverPoint.RevPivot: return RevPivotColor;
                default: return CharacterColor;
            }
        }
        #endregion

        #region VEHICLE AREA
        public static bool DrawVehicleArea(Matrix4x4 matrix, ref Vector3 center, ref Vector3 size, string label)
        {
            bool isChanged;

            using (new Handles.DrawingScope(VehicleAreaColor, matrix))
            {
                VehicleAreaHandle.center = center;
                VehicleAreaHandle.size = size;

                EditorGUI.BeginChangeCheck();
                VehicleAreaHandle.DrawHandle();
                isChanged = EditorGUI.EndChangeCheck();
            }

            JUWizardSceneHandles.DrawLabel(matrix.MultiplyPoint3x4(center + Vector3.up * size.y * 0.5f), label);

            if (!isChanged) return false;

            center = VehicleAreaHandle.center;
            size = VehicleAreaHandle.size;
            return true;
        }
        #endregion

        #region WHEELS
        public static void DrawWheels(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            if (Event.current.type != EventType.Repaint) return;

            Transform root = parts.Vehicle.transform;

            foreach (JUWheelParts wheel in parts.Wheels)
            {
                if (!JUVehicleStructureUtility.TryGetLocalBounds(root, wheel.Mesh, null, out Bounds bounds)) continue;

                Vector3 center = root.TransformPoint(bounds.center);

                using (new Handles.DrawingScope(WheelColor))
                {
                    Handles.DrawWireDisc(center, root.right, profile.WheelColliders.Radius);
                }

                JUWizardSceneHandles.DrawLabel(center, JUVehicleWheelUtility.GetWheelColliderName(wheel.Entry, profile));
            }
        }
        #endregion
    }
}

#endif
