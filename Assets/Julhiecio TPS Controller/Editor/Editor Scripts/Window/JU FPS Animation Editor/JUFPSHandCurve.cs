#if UNITY_EDITOR

using System.Linq;
using JUTPS.FPSAnimation;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    // The path of the hand during the animation, with a point on each keyframe.
    public class JUFPSHandCurve
    {
        private const int PointCount = 49;
        private const int DirectionInterval = 3;
        private const float LineWidth = 3;
        private const float DirectionLineWidth = 2;
        private const float DirectionLength = 0.03f;
        private const float KeyframeDirectionLength = 0.06f;
        private const float SceneKeyframeSize = 0.015f;
        private const float PreviewKeyframeSize = 8;
        private const float PreviewClickDistance = 10;

        private readonly Color CurveColor = new Color(0.95f, 0.75f, 0.3f);
        private readonly Color KeyframeColor = new Color(0.95f, 0.95f, 0.95f);
        private readonly Color SelectedKeyframeColor = new Color(0.35f, 0.62f, 0.95f);

        private Pose[] Points = new Pose[0];
        private Pose[] KeyframePoints = new Pose[0];
        private Vector3[] LinePositions = new Vector3[0];

        public void Refresh(JUFPSAnimationPreview preview, JUFPSAnimation animation, bool isRightHand)
        {
            Points = Enumerable.Range(0, PointCount).Select(index => GetHandPose(preview, animation, index / (PointCount - 1f), isRightHand)).ToArray();
            KeyframePoints = animation.Keyframes.Select(keyframe => GetHandPose(preview, animation, keyframe.Time, isRightHand)).ToArray();
            LinePositions = Points.Select(point => point.position).ToArray();
        }

        private Pose GetHandPose(JUFPSAnimationPreview preview, JUFPSAnimation animation, float time, bool isRightHand)
        {
            preview.Sample(animation, time);

            JUArmIK arm = preview.GetArm(isRightHand);
            return new Pose(arm.HandPosition, arm.HandRotation);
        }

        private Color GetKeyframeColor(int index, JUFPSAnimationTimeline timeline)
        {
            return timeline.IsSelected(index) ? SelectedKeyframeColor : KeyframeColor;
        }

        #region SCENE VIEW
        // Returns the keyframe that was clicked, or -1.
        public int DrawOnScene(JUFPSAnimationTimeline timeline)
        {
            if (Event.current.type == EventType.Repaint)
            {
                Handles.color = CurveColor;
                Handles.DrawAAPolyLine(LineWidth, LinePositions);

                for (int i = 0; i < Points.Length; i += DirectionInterval) DrawSceneDirections(Points[i], DirectionLength);
                foreach (Pose keyframePoint in KeyframePoints) DrawSceneDirections(keyframePoint, KeyframeDirectionLength);
            }

            int clickedKeyframe = -1;

            for (int i = 0; i < KeyframePoints.Length; i++)
            {
                Handles.color = GetKeyframeColor(i, timeline);
                if (Handles.Button(KeyframePoints[i].position, Quaternion.identity, SceneKeyframeSize, SceneKeyframeSize, Handles.SphereHandleCap)) clickedKeyframe = i;
            }

            return clickedKeyframe;
        }

        private void DrawSceneDirections(Pose point, float length)
        {
            Handles.color = Handles.zAxisColor;
            Handles.DrawAAPolyLine(DirectionLineWidth, point.position, point.position + point.forward * length);

            Handles.color = Handles.xAxisColor;
            Handles.DrawAAPolyLine(DirectionLineWidth, point.position, point.position + point.right * length);
        }
        #endregion

        #region PREVIEW
        // Returns the keyframe that was clicked, or -1.
        public int DrawOnPreview(JUFPSAnimationPreview preview, Rect rect, JUFPSAnimationTimeline timeline)
        {
            if (Event.current.type == EventType.Repaint)
            {
                GUI.BeginClip(rect);
                DrawPreviewCurve(preview, rect);
                DrawPreviewKeyframes(preview, rect, timeline);
                GUI.EndClip();
            }

            return GetClickedKeyframe(preview, rect);
        }

        private void DrawPreviewCurve(JUFPSAnimationPreview preview, Rect rect)
        {
            for (int i = 1; i < Points.Length; i++)
            {
                DrawPreviewLine(preview, rect, Points[i - 1].position, Points[i].position, CurveColor, LineWidth);
            }

            for (int i = 0; i < Points.Length; i += DirectionInterval) DrawPreviewDirections(preview, rect, Points[i], DirectionLength);
            foreach (Pose keyframePoint in KeyframePoints) DrawPreviewDirections(preview, rect, keyframePoint, KeyframeDirectionLength);
        }

        private void DrawPreviewDirections(JUFPSAnimationPreview preview, Rect rect, Pose point, float length)
        {
            DrawPreviewLine(preview, rect, point.position, point.position + point.forward * length, Handles.zAxisColor, DirectionLineWidth);
            DrawPreviewLine(preview, rect, point.position, point.position + point.right * length, Handles.xAxisColor, DirectionLineWidth);
        }

        private void DrawPreviewLine(JUFPSAnimationPreview preview, Rect rect, Vector3 start, Vector3 end, Color color, float width)
        {
            if (!GetPreviewPoint(preview, rect, start, out Vector2 startPoint) || !GetPreviewPoint(preview, rect, end, out Vector2 endPoint)) return;

            Handles.color = color;
            Handles.DrawAAPolyLine(width, startPoint, endPoint);
        }

        private void DrawPreviewKeyframes(JUFPSAnimationPreview preview, Rect rect, JUFPSAnimationTimeline timeline)
        {
            for (int i = 0; i < KeyframePoints.Length; i++)
            {
                if (!GetPreviewPoint(preview, rect, KeyframePoints[i].position, out Vector2 point)) continue;

                Rect keyframeRect = new Rect(point.x - PreviewKeyframeSize * 0.5f, point.y - PreviewKeyframeSize * 0.5f, PreviewKeyframeSize, PreviewKeyframeSize);
                EditorGUI.DrawRect(keyframeRect, GetKeyframeColor(i, timeline));
            }
        }

        private int GetClickedKeyframe(JUFPSAnimationPreview preview, Rect rect)
        {
            Event currentEvent = Event.current;
            if (currentEvent.type != EventType.MouseDown || currentEvent.button != 0 || !rect.Contains(currentEvent.mousePosition)) return -1;

            int clickedKeyframe = -1;
            float closestDistance = PreviewClickDistance;

            for (int i = 0; i < KeyframePoints.Length; i++)
            {
                if (!GetPreviewPoint(preview, rect, KeyframePoints[i].position, out Vector2 point)) continue;

                float distance = Vector2.Distance(rect.position + point, currentEvent.mousePosition);
                if (distance > closestDistance) continue;

                closestDistance = distance;
                clickedKeyframe = i;
            }

            if (clickedKeyframe >= 0) currentEvent.Use();
            return clickedKeyframe;
        }

        private bool GetPreviewPoint(JUFPSAnimationPreview preview, Rect rect, Vector3 position, out Vector2 point)
        {
            Vector3 viewportPoint = preview.GetViewportPoint(position);
            point = new Vector2(viewportPoint.x * rect.width, (1 - viewportPoint.y) * rect.height);

            return viewportPoint.z > 0;
        }
        #endregion
    }
}

#endif
