#if UNITY_EDITOR

using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUVehicleAnalogDashboard))]
    public class JUVehicleAnalogDashboardEditor : JUVehicleDashboardCoreEditor
    {
        private bool isSpeedometerOpen;

        private float previewSpeed;
        private RectTransform previewedNeedle;
        private Quaternion originalNeedleRotation;

        protected override string Title => "Analog Dashboard";
        private JUVehicleAnalogDashboard Dashboard => (JUVehicleAnalogDashboard)target;

        protected override void OnEnable()
        {
            base.OnEnable();
            isSpeedometerOpen = LoadTabState(nameof(isSpeedometerOpen));
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            SaveTabState(nameof(isSpeedometerOpen), isSpeedometerOpen);
            RestoreNeedle();
        }

        #region SPEEDOMETER
        protected override void DrawMissingReferences()
        {
            base.DrawMissingReferences();
            DrawMissingReference(nameof(JUVehicleAnalogDashboard.SpeedNeedle), "Speed Needle is missing.");
        }

        protected override void DrawSpeedTabs(GUIStyle tabStyle)
        {
            isSpeedometerOpen = GUILayout.Toggle(isSpeedometerOpen, JUWizardIcons.Content("RotateTool", "Speedometer"), tabStyle);
            DrawSpeedometer();
        }

        private void DrawSpeedometer()
        {
            if (!isSpeedometerOpen) return;

            DrawProperty(nameof(JUVehicleAnalogDashboard.SpeedNeedle));
            DrawProperty(nameof(JUVehicleAnalogDashboard.NeedleStartAngle));
            DrawProperty(nameof(JUVehicleAnalogDashboard.NeedleEndAngle));
            DrawProperty(nameof(JUVehicleAnalogDashboard.NeedleSmoothSpeed));
            DrawProperty(nameof(JUVehicleAnalogDashboard.MaxSpeedKMH), "Max Speed (km/h)");
            DrawProperty(nameof(JUVehicleAnalogDashboard.SpeedScaleLabels));

            DrawNeedlePreview();
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region NEEDLE PREVIEW
        private void DrawNeedlePreview()
        {
            if (Application.isPlaying) return;

            GUILayout.Space(SectionSpace);

            // The needle of a prefab asset is not visible and would be saved with the preview rotation.
            bool canPreview = Dashboard.SpeedNeedle != null && Dashboard.MaxSpeedKMH > 0 && !EditorUtility.IsPersistent(Dashboard.SpeedNeedle);
            EditorGUI.BeginDisabledGroup(!canPreview);

            Rect sliderRect = EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), new GUIContent($"Preview ({previewSpeed:0} km/h)"));

            EditorGUI.BeginChangeCheck();
            previewSpeed = GUI.HorizontalSlider(sliderRect, previewSpeed, 0, Mathf.Max(0, Dashboard.MaxSpeedKMH));

            if (EditorGUI.EndChangeCheck())
            {
                PreviewNeedle();
            }

            EditorGUI.EndDisabledGroup();

            if (GUIUtility.hotControl == 0)
            {
                RestoreNeedle();
            }
        }

        private void PreviewNeedle()
        {
            if (previewedNeedle == null)
            {
                previewedNeedle = Dashboard.SpeedNeedle;
                originalNeedleRotation = previewedNeedle.localRotation;
            }

            float needleAngle = Mathf.Lerp(Dashboard.NeedleStartAngle, Dashboard.NeedleEndAngle, previewSpeed / Dashboard.MaxSpeedKMH);
            previewedNeedle.localRotation = Quaternion.Euler(0, 0, needleAngle);
            RepaintViews();
        }

        private void RestoreNeedle()
        {
            previewSpeed = 0;
            if (previewedNeedle == null) return;

            previewedNeedle.localRotation = originalNeedleRotation;
            previewedNeedle = null;
            RepaintViews();
        }

        private static void RepaintViews()
        {
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }
        #endregion
    }
}

#endif
