#if UNITY_EDITOR

using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    public static partial class JUVehicleSceneHandles
    {
        private const float ForkAxisLength = 1.6f;
        private const float TravelLineWidth = 6;
        private const float TravelTickPercent = 0.15f;
        private const float SwingarmDiscPercent = 0.25f;

        private static readonly Color SwingarmColor = new Color(1, 0.45f, 0.75f);

        #region VISUAL SUSPENSION
        public static bool DrawVisualSuspension(JUVehicleParts parts, JUVehicleSetupProfile profile, ref JUVehicleScenePoint selectedPoint, float suspensionPreview)
        {
            float previewHeight = JUVehicleSuspensionUtility.GetPreviewHeight(profile, suspensionPreview);

            if (parts.FrontWheel != null && DrawFork(parts, profile, previewHeight, selectedPoint == JUVehicleScenePoint.ForkDirection))
            {
                selectedPoint = JUVehicleScenePoint.ForkDirection;
            }

            if (parts.Swingarm != null && parts.RearWheel != null && DrawSwingarm(parts, profile, previewHeight, selectedPoint == JUVehicleScenePoint.SwingarmPivot))
            {
                selectedPoint = JUVehicleScenePoint.SwingarmPivot;
            }

            Transform selectedTarget = IsSuspensionPoint(selectedPoint) ? GetSceneTarget(parts, selectedPoint) : null;
            if (selectedTarget == null) return false;

            if (JUWizardSceneHandles.IsReleaseKeyPressed())
            {
                selectedPoint = JUVehicleScenePoint.None;
                return false;
            }

            return selectedPoint == JUVehicleScenePoint.ForkDirection ? EditForkDirection(parts, selectedTarget) : EditSwingarmPivot(parts, selectedTarget);
        }
        #endregion

        #region FORK
        private static bool DrawFork(JUVehicleParts parts, JUVehicleSetupProfile profile, float previewHeight, bool isSelected)
        {
            Transform root = parts.Vehicle.transform;
            Transform forkDirection = JUVehicleSuspensionUtility.FindForkDirection(parts);
            bool isPlanned = forkDirection == null;

            Vector3 forkUp = isPlanned ? JUVehicleSuspensionUtility.GetForkAxis(parts, profile) : JUVehicleSuspensionUtility.GetForkUp(parts, forkDirection);
            Vector3 wheelCenter = JUVehicleSuspensionUtility.GetWheelCenter(parts, parts.FrontWheel);
            float radius = profile.WheelColliders.Radius;
            float forkTravel = JUVehicleSuspensionUtility.GetForkTravel(profile.VisualSuspension, forkUp, root.up, previewHeight);

            DrawForkPreview(parts, forkUp * forkTravel);
            DrawForkAxis(wheelCenter, forkUp, root.right, radius, profile.VisualSuspension, isPlanned);

            if (isPlanned) return false;

            Pose handlePose = new Pose(wheelCenter + forkUp * radius * ForkAxisLength, Quaternion.LookRotation(forkUp));
            return JUWizardSceneHandles.DrawPointButton(handlePose, "Fork Direction", SteeringAxisColor, isSelected, drawArrow: false);
        }

        private static void DrawForkAxis(Vector3 wheelCenter, Vector3 forkUp, Vector3 sideDirection, float radius, JUVisualSuspensionData suspensionData, bool isPlanned)
        {
            if (Event.current.type != EventType.Repaint) return;

            Vector3 axisStart = wheelCenter - forkUp * radius;
            Vector3 axisEnd = wheelCenter + forkUp * radius * ForkAxisLength;
            Vector3 compressionEnd = wheelCenter + forkUp * suspensionData.MaxCompression;
            Vector3 extensionEnd = wheelCenter - forkUp * suspensionData.MaxExtension;
            Vector3 tickOffset = Vector3.Cross(forkUp, sideDirection).normalized * radius * TravelTickPercent;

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

                Handles.ConeHandleCap(0, axisEnd, Quaternion.LookRotation(forkUp), radius * 0.18f, EventType.Repaint);
            }

            using (new Handles.DrawingScope(isPlanned ? PlannedPivotColor : TurnDirectionColor))
            {
                Handles.DrawAAPolyLine(TravelLineWidth, extensionEnd, compressionEnd);
                Handles.DrawLine(compressionEnd - tickOffset, compressionEnd + tickOffset);
                Handles.DrawLine(extensionEnd - tickOffset, extensionEnd + tickOffset);
            }

            JUWizardSceneHandles.DrawLabel(compressionEnd + tickOffset, "Compression");
            JUWizardSceneHandles.DrawLabel(extensionEnd + tickOffset, "Extension");

            if (isPlanned) JUWizardSceneHandles.DrawLabel(axisEnd, "Fork Axis (created when applied)");
        }

        private static void DrawForkPreview(JUVehicleParts parts, Vector3 forkMove)
        {
            if (forkMove.sqrMagnitude < 0.0000001f || Event.current.type != EventType.Repaint) return;

            Matrix4x4 moveMatrix = Matrix4x4.Translate(forkMove);
            Transform frontWheel = parts.FrontWheel.Visual;
            Transform frontFork = JUVehicleSuspensionUtility.GetFrontForkProblem(parts) == null ? parts.FrontFork : null;

            JUWizardSceneHandles.DrawPartGhost(frontFork, moveMatrix, GhostColor);

            if (frontFork == null || !frontWheel.IsChildOf(frontFork)) JUWizardSceneHandles.DrawPartGhost(frontWheel, moveMatrix, GhostColor);
        }

        private static bool EditForkDirection(JUVehicleParts parts, Transform forkDirection)
        {
            Vector3 wheelCenter = JUVehicleSuspensionUtility.GetWheelCenter(parts, parts.FrontWheel);
            Quaternion rotation;

            EditorGUI.BeginChangeCheck();

            using (new Handles.DrawingScope(Handles.xAxisColor))
            {
                rotation = Handles.Disc(forkDirection.rotation, wheelCenter, parts.Vehicle.transform.right, HandleUtility.GetHandleSize(wheelCenter), false, 0);
            }

            if (!EditorGUI.EndChangeCheck()) return false;

            JUVehicleSuspensionUtility.TurnForkDirection(forkDirection, rotation * Quaternion.Inverse(forkDirection.rotation));
            return true;
        }
        #endregion

        #region SWINGARM
        private static bool DrawSwingarm(JUVehicleParts parts, JUVehicleSetupProfile profile, float previewHeight, bool isSelected)
        {
            Transform root = parts.Vehicle.transform;
            bool isPlanned = parts.SwingarmPivot == null;
            Pose pivotPose = isPlanned ? JUVehicleSuspensionUtility.GetSwingarmPivotPose(parts, profile) : new Pose(parts.SwingarmPivot.position, parts.SwingarmPivot.rotation);
            Vector3 wheelCenter = JUVehicleSuspensionUtility.GetWheelCenter(parts, parts.RearWheel);

            float lowestHeight = JUVehicleSuspensionUtility.GetPreviewHeight(profile, -1);
            float highestHeight = JUVehicleSuspensionUtility.GetPreviewHeight(profile, 1);

            DrawSwingarmPreview(parts, pivotPose.position, wheelCenter, root.up * previewHeight);
            DrawSwingarmArm(root, pivotPose.position, wheelCenter, lowestHeight, highestHeight, profile.WheelColliders.Radius, isPlanned);

            if (isPlanned) return false;

            return JUWizardSceneHandles.DrawPointButton(pivotPose, "Swingarm Pivot", SwingarmColor, isSelected, drawArrow: false);
        }

        private static void DrawSwingarmArm(Transform root, Vector3 pivotPosition, Vector3 wheelCenter, float lowestHeight, float highestHeight, float radius, bool isPlanned)
        {
            if (Event.current.type != EventType.Repaint) return;

            Vector3 sideDirection = root.right;
            Vector3 lowestDirection = Vector3.ProjectOnPlane(wheelCenter + root.up * lowestHeight - pivotPosition, sideDirection);
            Vector3 highestDirection = Vector3.ProjectOnPlane(wheelCenter + root.up * highestHeight - pivotPosition, sideDirection);
            float armLength = Vector3.ProjectOnPlane(wheelCenter - pivotPosition, sideDirection).magnitude;

            using (new Handles.DrawingScope(isPlanned ? PlannedPivotColor : SwingarmColor))
            {
                if (isPlanned)
                {
                    Handles.DrawDottedLine(pivotPosition, wheelCenter, DottedLineSpace);
                }
                else
                {
                    Handles.DrawAAPolyLine(AxisLineWidth, pivotPosition, wheelCenter);
                }

                Handles.DrawWireDisc(pivotPosition, sideDirection, radius * SwingarmDiscPercent);
            }

            if (lowestDirection.sqrMagnitude > 0.000001f)
            {
                float swingAngle = Vector3.SignedAngle(lowestDirection, highestDirection, sideDirection);

                using (new Handles.DrawingScope(isPlanned ? PlannedPivotColor : TurnDirectionColor))
                {
                    Handles.DrawWireArc(pivotPosition, sideDirection, lowestDirection.normalized, swingAngle, armLength);
                }
            }

            if (isPlanned) JUWizardSceneHandles.DrawLabel(pivotPosition, "Swingarm Pivot (created when applied)");
        }

        private static void DrawSwingarmPreview(JUVehicleParts parts, Vector3 pivotPosition, Vector3 wheelCenter, Vector3 wheelMove)
        {
            if (wheelMove.sqrMagnitude < 0.0000001f || Event.current.type != EventType.Repaint) return;

            Vector3 sideDirection = parts.Vehicle.transform.right;
            Vector3 restDirection = Vector3.ProjectOnPlane(wheelCenter - pivotPosition, sideDirection);
            Vector3 movedDirection = Vector3.ProjectOnPlane(wheelCenter + wheelMove - pivotPosition, sideDirection);

            Quaternion swing = Quaternion.FromToRotation(restDirection, movedDirection);
            Matrix4x4 swingMatrix = Matrix4x4.Translate(pivotPosition) * Matrix4x4.Rotate(swing) * Matrix4x4.Translate(-pivotPosition);
            Transform backWheel = parts.RearWheel.Visual;

            JUWizardSceneHandles.DrawPartGhost(parts.Swingarm, swingMatrix, GhostColor, new[] { backWheel });
            JUWizardSceneHandles.DrawPartGhost(backWheel, Matrix4x4.Translate(wheelMove), GhostColor);
        }

        private static bool EditSwingarmPivot(JUVehicleParts parts, Transform swingarmPivot)
        {
            Vector3 position = swingarmPivot.position;
            Quaternion rotation = swingarmPivot.rotation;

            if (!JUWizardSceneHandles.EditPose(ref position, ref rotation, canRotate: false)) return false;

            JUVehicleSuspensionUtility.MoveSwingarmPivot(parts, position);
            return true;
        }
        #endregion
    }
}

#endif
