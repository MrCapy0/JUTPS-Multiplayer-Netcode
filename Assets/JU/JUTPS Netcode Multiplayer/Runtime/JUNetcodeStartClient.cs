using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace JU.TPS.Netcode
{
    /// <summary>
    /// Debug UI that starts a host or client and manages local objects during a session.
    /// </summary>
    public class JUNetcodeStartClient : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Button that starts a host.")]
        private Button _startHostButton;

        [SerializeField]
        [Tooltip("Button that starts a client.")]
        private Button _startClientButton;

        [SerializeField]
        [Tooltip("Objects disabled once the local player spawns.")]
        private GameObject[] _disableOnPlayerSpawn;

        [SerializeField]
        [Tooltip("Objects disabled once the match starts.")]
        private GameObject[] _disableOnStartMatch;

        [SerializeField]
        [Tooltip("Prefabs instantiated locally while the session is active.")]
        private GameObject[] _spawnOnConnect;

        private bool _playerSpawned;
        private bool _matchStarted;
        private List<GameObject> _disabledObjects;
        private List<GameObject> _spawnedObjects;
        private NetworkManager _networkManager;

        private void Awake()
        {
            _disabledObjects = new();
            _spawnedObjects = new();
        }

        private void Start()
        {
            _networkManager = NetworkManager.Singleton;
            if (_networkManager == null)
            {
                Debug.LogError($"{nameof(JUNetcodeStartClient)} requires a NetworkManager.", this);
                return;
            }

            if (_startHostButton != null)
            {
                _startHostButton.onClick.AddListener(StartHost);
            }

            if (_startClientButton != null)
            {
                _startClientButton.onClick.AddListener(StartClient);
            }

            _networkManager.OnClientStopped += OnClientStopped;

            JUNetcodeMatchManagerBase matchManager = JUNetcodeMatchManagerBase.RawInstance;
            if (matchManager != null)
            {
                JUNetcodeMatchManagerBase.LocalPlayerSpawned += OnPlayerSpawned;
                JUNetcodeMatchManagerBase.MatchStarted += OnStartMatch;
                if (matchManager.RawLocalPlayer != null)
                {
                    OnPlayerSpawned();
                    OnStartMatch();
                }
            }
            else
            {
                _networkManager.OnClientStarted += OnPlayerSpawned;
                _networkManager.OnClientStarted += OnStartMatch;
                if (_networkManager.IsHost || _networkManager.IsClient)
                {
                    OnPlayerSpawned();
                    OnStartMatch();
                }
            }
        }

        private void OnDisable()
        {
            Debug.Log("OnDisable called.");
        }

        private void StartHost()
        {
            _networkManager.StartHost();
        }

        private void StartClient()
        {
            _networkManager.StartClient();
        }

        private void OnPlayerSpawned()
        {
            if (_playerSpawned)
            {
                return;
            }

            _playerSpawned = true;
            foreach (GameObject obj in _disableOnPlayerSpawn)
            {
                DisableForSession(obj);
            }

            foreach (GameObject prefab in _spawnOnConnect)
            {
                if (prefab == null)
                {
                    Debug.LogWarning("A session prefab is not assigned.", this);
                    continue;
                }

                _spawnedObjects.Add(Instantiate(prefab));
            }
        }

        private void OnStartMatch()
        {
            if (_matchStarted)
            {
                return;
            }

            _matchStarted = true;
            foreach (GameObject obj in _disableOnStartMatch)
            {
                if (obj != null)
                {
                    obj.SetActive(false);
                }
            }

            Debug.Log("Match started.");
        }

        private void DisableForSession(GameObject obj)
        {
            if (obj != null && obj.activeSelf)
            {
                _disabledObjects.Add(obj);
                obj.SetActive(false);
            }
        }

        private void OnClientStopped(bool wasHost)
        {
            EndSession();
        }

        private void EndSession()
        {
            if (_playerSpawned == false)
            {
                return;
            }

            _playerSpawned = false;
            foreach (GameObject obj in _spawnedObjects)
            {
                if (obj != null)
                {
                    Destroy(obj);
                }
            }
            _spawnedObjects.Clear();

            foreach (GameObject obj in _disabledObjects)
            {
                if (obj != null)
                {
                    obj.SetActive(true);
                }
            }
            _disabledObjects.Clear();
        }

        private void OnDestroy()
        {
            JUNetcodeMatchManagerBase.LocalPlayerSpawned -= OnPlayerSpawned;
            if (_networkManager != null)
            {
                _networkManager.OnClientStarted -= OnPlayerSpawned;
                _networkManager.OnClientStopped -= OnClientStopped;
            }

            if (_startHostButton != null)
            {
                _startHostButton.onClick.RemoveListener(StartHost);
            }

            if (_startClientButton != null)
            {
                _startClientButton.onClick.RemoveListener(StartClient);
            }

            EndSession();
        }
    }
}