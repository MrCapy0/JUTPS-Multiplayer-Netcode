using UnityEngine;
using UnityEngine.UI;

namespace JUTPS.VehicleSystem
{
    [AddComponentMenu("JU TPS/Vehicle System/JU Vehicle Analog Dashboard")]
    public class JUVehicleAnalogDashboard : JUVehicleDashboardCore
    {
        [Header("Speedometer")]
        public RectTransform SpeedNeedle;
        public float NeedleStartAngle = 105;
        public float NeedleEndAngle = -105;
        public float NeedleSmoothSpeed = 10;
        public float MaxSpeedKMH = 260;
        public Text[] SpeedScaleLabels;

        private float needleSpeed;

        protected override void Start()
        {
            base.Start();
            WriteScaleLabels(SpeedScaleLabels, MaxSpeedKMH);
        }

        #region SPEEDOMETER
        protected override void UpdateSpeed()
        {
            needleSpeed = Mathf.Lerp(needleSpeed, SpeedKMH, NeedleSmoothSpeed * Time.deltaTime);

            float needleAngle = Mathf.Lerp(NeedleStartAngle, NeedleEndAngle, needleSpeed / MaxSpeedKMH);
            SpeedNeedle.localRotation = Quaternion.Euler(0, 0, needleAngle);
        }
        #endregion
    }
}
