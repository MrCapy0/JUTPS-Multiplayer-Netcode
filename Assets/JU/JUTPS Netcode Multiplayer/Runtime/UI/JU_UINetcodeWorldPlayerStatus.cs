using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JU.TPS.Netcode.UI
{
    /// <summary>
    /// World-space status indicator (player name) that follows a remote player on screen.
    /// The first instance found acts as the hidden template cloned for each remote player.
    /// </summary>
    public class JU_UINetcodeWorldPlayerStatus : MonoBehaviour
    {
        private class JU_PlayerStatusManager : MonoBehaviour
        {
            private static JU_PlayerStatusManager _instance;

            private readonly Dictionary<JUPlayerPropertiesBase, JU_UINetcodeWorldPlayerStatus> _indicators;
            private JUNetcodeMatchManagerBase _matchManager;

            public JU_PlayerStatusManager()
            {
                _indicators = new Dictionary<JUPlayerPropertiesBase, JU_UINetcodeWorldPlayerStatus>();
            }

            private void Awake()
            {
                if (_instance != null && _instance != this)
                {
                    Destroy(gameObject);
                    return;
                }

                _instance = this;

                UpdateMatchManager();
            }

            private void Update()
            {
                UpdateMatchManager();
            }

            private void UpdateMatchManager()
            {
                JUNetcodeMatchManagerBase manager = JUNetcodeMatchManagerBase.RawInstance;
                if (_matchManager == manager && (manager != null || _indicators.Count == 0))
                {
                    return;
                }

                // The match manager was changed, so we need to unsubscribe from the old one and clear existing indicators.

                if (_matchManager != null)
                {
                    _matchManager.UnsubscribeOnPlayerSpawned(OnPlayerSpawned);
                    _matchManager.UnsubscribeOnPlayerLeft(OnPlayerLeft);
                }

                foreach (JU_UINetcodeWorldPlayerStatus indicator in _indicators.Values)
                {
                    if (indicator != null)
                    {
                        indicator.gameObject.SetActive(false);
                        Destroy(indicator.gameObject);
                    }
                }
                _indicators.Clear();

                _matchManager = manager;
                if (_matchManager == null)
                {
                    return;
                }

                _matchManager.SubscribeOnPlayerSpawned(OnPlayerSpawned);
                _matchManager.SubscribeOnPlayerLeft(OnPlayerLeft);
                foreach (JUPlayerPropertiesBase player in _matchManager.RawPlayers)
                {
                    OnPlayerSpawned(player);
                }
            }

            private void OnDestroy()
            {
                if (_instance == this)
                {
                    _instance = null;
                }

                if (_matchManager != null)
                {
                    _matchManager.UnsubscribeOnPlayerSpawned(OnPlayerSpawned);
                    _matchManager.UnsubscribeOnPlayerLeft(OnPlayerLeft);
                }
            }

            public static void Setup()
            {
                if (_instance == null)
                {
                    // TODO: Check parent.
                    _instance = _template.transform.parent.gameObject.AddComponent<JU_PlayerStatusManager>();
                }
            }

            private void SpawnIndicator(JUPlayerPropertiesBase playerProperties)
            {
                if (playerProperties == null || _indicators.ContainsKey(playerProperties))
                {
                    return;
                }

                JU_UINetcodeWorldPlayerStatus indicator = Instantiate(_template, transform);
                indicator.PlayerProperties = playerProperties;

                _indicators.Add(playerProperties, indicator);
                indicator.gameObject.SetActive(true);
            }

            private void OnPlayerSpawned(JUPlayerPropertiesBase player)
            {
                if (player == null || player.IsLocalPlayer)
                {
                    return;
                }

                SpawnIndicator(player);
            }

            private void OnPlayerLeft(JUPlayerPropertiesBase player)
            {
                if (player == null || player.IsLocalPlayer || !_indicators.TryGetValue(player, out JU_UINetcodeWorldPlayerStatus indicator))
                {
                    return;
                }

                _indicators.Remove(player);
                if (indicator != null)
                {
                    Destroy(indicator.gameObject);
                }
            }
        }

        private static JU_UINetcodeWorldPlayerStatus _template;
        private static Camera _camera;

        [Tooltip("Smooth position speed.")]
        [SerializeField]
        [Range(1f, 10f)]
        private float _smooth;

        [Header("UI")]

        [Tooltip("Root object of the indicator, toggled on and off.")]
        [SerializeField] private GameObject _container;

        [Tooltip("Text that displays the player name.")]
        [SerializeField] private Text _playerNameText;

        [Tooltip("Slider that displays the player's health.")]
        [SerializeField] private Slider _healthSlider;

        /// <summary>Player tracked by this indicator.</summary>
        public JUPlayerPropertiesBase PlayerProperties { get; private set; }

        private void Reset()
        {
            _smooth = 5f;
        }

        private void Start()
        {
            if (_template == null)
            {
                _template = this;
                gameObject.SetActive(false);

                JU_PlayerStatusManager.Setup();
                return;
            }

            Refresh();
        }

        private void Update()
        {
            Refresh();
        }

        private void Refresh()
        {
            if (_camera == null || _camera.isActiveAndEnabled == false)
            {
                _camera = Camera.main;
            }

            Debug.Assert(_camera, "There are no active cameras in the scene.");

            if (PlayerProperties == null)
            {
                Destroy(gameObject);
                return;
            }

            if (PlayerProperties.gameObject.activeInHierarchy == false)
            {
                _container.SetActive(false);
                return;
            }

            Vector3 targetWorldPosition = PlayerProperties.UpperCenter + (Vector3.up * 0.2f);

            Vector3 directionToTarget = (targetWorldPosition - _camera.transform.position).normalized;
            targetWorldPosition = _camera.transform.position + directionToTarget; // Avoid clipping issues with the camera.

            // The target is behind the camera, hide the UI indicator.
            if (directionToTarget == Vector3.zero || Vector3.Dot(directionToTarget / directionToTarget.magnitude, _camera.transform.forward) < 0f)
            {
                _container.SetActive(false);
                return;
            }

            _container.SetActive(true);
            Vector3 screenPosition = _camera.WorldToScreenPoint(targetWorldPosition);

            // Update the UI indicator's position on the screen.
            {
                float smoothFactor = Mathf.Clamp01(Vector3.Distance(_container.transform.position, screenPosition) * _smooth * Time.deltaTime);
                _container.transform.position = Vector3.Lerp(_container.transform.position, screenPosition, smoothFactor);
            }


            if (_playerNameText != null)
            {
                _playerNameText.text = PlayerProperties.PlayerName;
            }

            if (_healthSlider != null)
            {
                if (PlayerProperties.IsDead == false)
                {
                    _healthSlider.gameObject.SetActive(true);
                    _healthSlider.minValue = 0f;
                    _healthSlider.maxValue = 1f;
                    _healthSlider.value = PlayerProperties.NormalizedHealth;
                }
                else
                {
                    _healthSlider.gameObject.SetActive(false);
                }
            }
        }
    }
}