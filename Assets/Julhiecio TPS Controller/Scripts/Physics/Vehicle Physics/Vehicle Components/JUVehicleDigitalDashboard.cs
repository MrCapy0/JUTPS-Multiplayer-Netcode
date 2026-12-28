using UnityEngine;
using UnityEngine.UI;

namespace JUTPS.VehicleSystem
{
    [AddComponentMenu("JU TPS/Vehicle System/JU Vehicle Digital Dashboard")]
    public class JUVehicleDigitalDashboard : JUVehicleDashboardCore
    {
        [Header("Speedometer")]
        public Text SpeedText;

        [Header("RPM Scale")]
        public Text[] RPMScaleLabels;

        protected override void Start()
        {
            base.Start();
            WriteScaleLabels(RPMScaleLabels, RPMBarMaxValue / 1000);
        }

        #region SPEEDOMETER
        protected override void UpdateSpeed()
        {
            SpeedText.text = Mathf.RoundToInt(SpeedKMH).ToString();
        }
        #endregion
    }
}
