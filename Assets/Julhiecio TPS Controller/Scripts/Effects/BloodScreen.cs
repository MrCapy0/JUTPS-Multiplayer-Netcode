using JU;
using UnityEngine;
using UnityEngine.UI;

namespace JUTPS.FX
{
    [AddComponentMenu("JU TPS/FX/Blood Screen")]
    [RequireComponent(typeof(Image))]
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
#endif
    public partial class BloodScreen : MonoBehaviour
    {
        private static BloodScreen _instance;

        public static BloodScreen Instance;
        private JUCharacterController _player;
        private IHealth _playerHealth;
        private Image img;
        private float healthvalue;
        private Color currentColor;

        private void Start()
        {
            Debug.Assert(_instance == null || _instance == this, $"{nameof(BloodScreen)}: ({name}) Multiple instances are not allowed.");

            img = GetComponent<Image>();
            Instance = this;

            IHealth.OnAnyDamaged += OnHealthDamaged;
        }

        private void OnDestroy()
        {
            IHealth.OnAnyDamaged -= OnHealthDamaged;
        }

        private void Update()
        {
            RefreshPlayer();

            if (_playerHealth == null)
            {
                return;
            }

            healthvalue = Mathf.Lerp(healthvalue, _playerHealth.NormalizedHealth, 15 * Time.deltaTime);
            currentColor = Color.Lerp(Color.white, Color.clear, healthvalue);
            img.color = Color.Lerp(img.color, currentColor, 5 * Time.deltaTime);
        }

        private void RefreshPlayer()
        {
            if (_player == JUGameManager.PlayerController)
            {
                return;
            }

            _player = JUGameManager.PlayerController;
            _playerHealth = _player ? _player.GetComponent<IHealth>() : null;
        }

        private void PlayerHasHited()
        {
            img.color = Color.white;
        }

        public static void Show()
        {
            if (Instance == null)
            {
                return;
            }

            Instance.PlayerHasHited();
        }

        private void OnHealthDamaged(IHealth.DamageResultInfo info)
        {
            RefreshPlayer();

            if (!_player || !(info.DamagedObject is MonoBehaviour script) || script.gameObject != _player.gameObject)
            {
                return;
            }

            _playerHealth = info.DamagedObject;

#if !UNITY_6000_3_OR_NEWER
            if (script is JUHealth health && health.UseBloodScreenEffect == false)
            {
                return;
            }
#endif
            PlayerHasHited();
        }
    }
}