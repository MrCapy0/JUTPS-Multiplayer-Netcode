using JUTPS.VehicleSystem;
using UnityEngine;
using UnityEngine.UI;

namespace JUTPS.UI
{
    [AddComponentMenu("JU TPS/UI/UI Vehicle Speedometer")]
    public class UIVehicleSpeedometer : MonoBehaviour
    {
        [Header("UI Elements")]
        // Must be a child, this component has to stay active to show the panel again.
        public GameObject SpeedometerPanel;
        public Text SpeedText;
        public Image RPMBarImage;

        [Header("High RPM")]
        public Color HighRPMColor = Color.red;

        // Fraction of the engine Max RPM where the bar changes color.
        [Range(0, 1)]
        public float HighRPMStart = 0.95f;

        private const float METERS_PER_SECOND_TO_KMH = 3.6f;

        private JUVehicle currentVehicle;
        private JUVehicleEngineSound currentEngine;
        private Color normalRPMColor;

        private void Start()
        {
            normalRPMColor = RPMBarImage.color;
        }

        private void Update()
        {
            VehicleCheck();
            UpdateSpeedText();
            UpdateRPMBar();
        }

        #region VEHICLE
        private void VehicleCheck()
        {
            JUVehicle drivenVehicle = GetDrivenVehicle();

            if (drivenVehicle != currentVehicle)
            {
                currentVehicle = drivenVehicle;
                currentEngine = drivenVehicle ? drivenVehicle.GetComponent<JUVehicleEngineSound>() : null;
            }

            SpeedometerPanel.SetActive(currentVehicle);
        }

        private JUVehicle GetDrivenVehicle()
        {
            JUCharacterController player = JUGameManager.PlayerController;
            if (!player || !player.DriveVehicles || !player.DriveVehicles.IsDriving) return null;

            return player.DriveVehicles.CurrentVehicle;
        }
        #endregion

        #region SPEEDOMETER
        private void UpdateSpeedText()
        {
            if (!currentVehicle) return;

            float speed = Mathf.Abs(currentVehicle.ForwardSpeed) * METERS_PER_SECOND_TO_KMH;
            SpeedText.text = Mathf.RoundToInt(speed) + " KM/H";
        }

        private void UpdateRPMBar()
        {
            if (!currentVehicle) return;

            bool isEngineRunning = currentEngine && currentVehicle.IsOn;
            RPMBarImage.fillAmount = isEngineRunning ? currentEngine.CurrentRPM / currentEngine.MaxRPM : 0;
            RPMBarImage.color = RPMBarImage.fillAmount >= HighRPMStart ? HighRPMColor : normalRPMColor;
        }
        #endregion
    }
}
