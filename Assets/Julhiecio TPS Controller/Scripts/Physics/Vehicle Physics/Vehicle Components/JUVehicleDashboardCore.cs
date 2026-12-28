using UnityEngine;
using UnityEngine.UI;

namespace JUTPS.VehicleSystem
{
    public abstract class JUVehicleDashboardCore : MonoBehaviour
    {
        [Header("Dashboard")]
        // Must be a child, this component has to stay active to show the panel again.
        public GameObject DashboardPanel;
        public Text GearText;

        [Header("RPM Bar")]
        public Image RPMBarImage;
        public float RPMBarMaxValue = 13000;

        // Number of segments drawn on the bar sprite.
        [Min(1)]
        public int RPMBarSegments = 65;
        public Color HighRPMColor = Color.red;

        // Fraction of the engine Max RPM where the bar changes color.
        [Range(0, 1)]
        public float HighRPMStart = 0.95f;

        private const float METERS_PER_SECOND_TO_KMH = 3.6f;
        private const float REVERSE_SPEED = 1;

        private JUVehicle vehicle;
        private JUVehicleEngineSound engine;
        private Color normalRPMColor;

        protected float SpeedKMH => Mathf.Abs(vehicle.ForwardSpeed) * METERS_PER_SECOND_TO_KMH;
        private bool IsDrivenByPlayer => vehicle.IsOn && vehicle.VehicleDriver != null && IsPlayerDriver;
        private bool IsPlayerDriver => vehicle.Driver ? vehicle.Driver == JUGameManager.PlayerController : vehicle.VehicleDriver.IsPlayer;

        protected virtual void Start()
        {
            vehicle = GetComponentInParent<JUVehicle>();
            engine = vehicle.GetComponent<JUVehicleEngineSound>();
            normalRPMColor = RPMBarImage.color;
        }

        private void Update()
        {
            DashboardPanel.SetActive(IsDrivenByPlayer);
            if (!DashboardPanel.activeSelf) return;

            UpdateSpeed();
            UpdateRPMBar();
            UpdateGear();
        }

        protected abstract void UpdateSpeed();

        #region DASHBOARD
        private void UpdateRPMBar()
        {
            if (!engine) return;

            float filledSegments = Mathf.Round(engine.CurrentRPM / RPMBarMaxValue * RPMBarSegments);
            RPMBarImage.fillAmount = filledSegments / RPMBarSegments;
            RPMBarImage.color = engine.CurrentRPM >= engine.MaxRPM * HighRPMStart ? HighRPMColor : normalRPMColor;
        }

        private void UpdateGear()
        {
            if (!engine) return;

            GearText.text = vehicle.ForwardSpeed < -REVERSE_SPEED ? "R" : (engine.CurrentGear + 1).ToString();
        }

        protected void WriteScaleLabels(Text[] scaleLabels, float maxValue)
        {
            for (int i = 0; i < scaleLabels.Length; i++)
            {
                scaleLabels[i].text = (maxValue * i / Mathf.Max(scaleLabels.Length - 1, 1)).ToString("0.#");
            }
        }
        #endregion
    }
}
