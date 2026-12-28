#if UNITY_EDITOR

using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUVehicleDigitalDashboard))]
    public class JUVehicleDigitalDashboardEditor : JUVehicleDashboardCoreEditor
    {
        private bool isSpeedometerOpen;
        private bool isRPMScaleOpen;

        protected override string Title => "Digital Dashboard";

        protected override void OnEnable()
        {
            base.OnEnable();
            isSpeedometerOpen = LoadTabState(nameof(isSpeedometerOpen));
            isRPMScaleOpen = LoadTabState(nameof(isRPMScaleOpen));
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            SaveTabState(nameof(isSpeedometerOpen), isSpeedometerOpen);
            SaveTabState(nameof(isRPMScaleOpen), isRPMScaleOpen);
        }

        #region SPEEDOMETER
        protected override void DrawMissingReferences()
        {
            base.DrawMissingReferences();
            DrawMissingReference(nameof(JUVehicleDigitalDashboard.SpeedText), "Speed Text is missing.");
        }

        protected override void DrawSpeedTabs(GUIStyle tabStyle)
        {
            isSpeedometerOpen = GUILayout.Toggle(isSpeedometerOpen, JUWizardIcons.Content("Text Icon", "Speedometer"), tabStyle);
            DrawSpeedometer();

            isRPMScaleOpen = GUILayout.Toggle(isRPMScaleOpen, JUWizardIcons.Content("Text Icon", "RPM Scale"), tabStyle);
            DrawRPMScale();
        }

        private void DrawSpeedometer()
        {
            if (!isSpeedometerOpen) return;

            DrawProperty(nameof(JUVehicleDigitalDashboard.SpeedText));
            GUILayout.Space(SectionSpace);
        }

        private void DrawRPMScale()
        {
            if (!isRPMScaleOpen) return;

            DrawProperty(nameof(JUVehicleDigitalDashboard.RPMScaleLabels));
            GUILayout.Space(SectionSpace);
        }
        #endregion
    }
}

#endif
