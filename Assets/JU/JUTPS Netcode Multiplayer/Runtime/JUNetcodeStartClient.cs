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
        [Tooltip("Objects disabled once the connection starts.")]
        private GameObject[] _disableOnConnect;

        [SerializeField]
        [Tooltip("Prefabs instantiated locally while the session is active.")]
        private GameObject[] _spawnOnConnect;

        private bool _sessionStarted;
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
                JUNetcodeMatchManagerBase.LocalPlayerSpawned += OnStartSession;
                if (matchManager.RawLocalPlayer != null)
                {
                    OnStartSession();
                }
            }
            else
            {
                _networkManager.OnClientStarted += OnStartSession;
                if (_networkManager.IsHost || _networkManager.IsClient)
                {
                    OnStartSession();
                }
            }
        }

        private void StartHost()
        {
            _networkManager.StartHost();
        }

        private void StartClient()
        {
            _networkManager.StartClient();
        }

        private void OnStartSession()
        {
            if (_sessionStarted)
            {
                return;
            }

            _sessionStarted = true;
            DisableForSession(gameObject);
            foreach (GameObject obj in _disableOnConnect)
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

        private void EndSession(bool restoreOwner = true)
        {
            if (_sessionStarted == false)
            {
                return;
            }

            _sessionStarted = false;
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
                if (obj != null && (restoreOwner || obj != gameObject))
                {
                    obj.SetActive(true);
                }
            }
            _disabledObjects.Clear();
        }

        private void OnDestroy()
        {
            JUNetcodeMatchManagerBase.LocalPlayerSpawned -= OnStartSession;
            if (_networkManager != null)
            {
                _networkManager.OnClientStarted -= OnStartSession;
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

            EndSession(restoreOwner: false);
        }
    }
}