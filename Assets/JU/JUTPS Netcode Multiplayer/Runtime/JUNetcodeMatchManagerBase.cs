using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine.Events;
using Unity.Netcode.Components;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Multiplayer;
using System.Linq;

namespace JU.TPS.Netcode
{
    /// <summary>
    /// Base serializable settings used to start a match. Extend it to add mode-specific options.
    /// </summary>
    [Serializable]
    public abstract class MatchSettingsBase
    {
        [Tooltip("Name of the multiplayer room to create or join.")]
        [SerializeField]
        private string _roomName;

        [Tooltip("Name of the local player.")]
        [SerializeField]
        private string _playerName;

        /// <summary>
        /// Room password used to join the match.
        /// </summary>
        public string RoomPassword { get; internal set; }

        /// <summary>
        /// Name of the room to create or join.
        /// </summary>
        public string RoomName
        {
            get => _roomName;
            internal set => _roomName = value;
        }

        /// <summary>
        /// Name of the local player.
        /// </summary>
        public string PlayerName
        {
            get => _playerName;
            internal set => _playerName = value;
        }

        /// <summary>
        /// Room maximum number of players.
        /// </summary>
        public virtual int MatchMaxPlayers
        {
            get
            {
                throw new Exception($"Missing 'get' implementation for {nameof(MatchMaxPlayers)} on {GetType().Name}");
            }
        }

        /// <summary>
        /// Name of the scene to load when the match starts.
        /// </summary>
        public virtual string StartScene
        {
            get
            {
                throw new Exception($"Missing 'get' implementation for {nameof(StartScene)} on {GetType().Name}");
            }
            internal set
            {
                throw new Exception($"Missing 'set' implementation for {nameof(StartScene)} on {GetType().Name}");
            }
        }

        /// <summary>
        /// Name of the map to be displayed in the match or main menu on room list.
        /// </summary>
        public virtual string MapName
        {
            get
            {
                throw new Exception($"Missing 'get' implementation for {nameof(MapName)} on {GetType().Name}");
            }
            internal set
            {
                throw new Exception($"Missing 'set' implementation for {nameof(MapName)} on {GetType().Name}");
            }
        }

        /// <summary>
        /// Player prefab to be used for this match.
        /// </summary>
        public virtual NetworkObject PlayerPrefab
        {
            get
            {
                throw new Exception($"Missing 'get' implementation for {nameof(PlayerPrefab)} on {GetType().Name}");
            }
        }

        /// <param name="roomName">Initial value of <see cref="RoomName"/>.</param>
        /// <param name="playerName">Initial value of <see cref="PlayerName"/>.</param>
        /// <param name="sessionPassword">Initial value of <see cref="RoomPassword"/>.</param>
        protected MatchSettingsBase(string roomName, string playerName, string sessionPassword = null)
        {
            _roomName = roomName;
            _playerName = playerName;
            RoomPassword = sessionPassword;
        }
    }

    /// <summary>
    /// Base networked component that holds the properties of a player in a match.
    /// </summary>
    public abstract class JUPlayerPropertiesBase : NetworkBehaviour
    {
        private static bool _setupDone;

        private (Vector3 position, Quaternion rotation)? _spawnTransform;

        private static event UnityAction<JUPlayerPropertiesBase> _onPlayerSpawned;
        private static event UnityAction<JUPlayerPropertiesBase> _onPlayerDespawned;

        private IHealth _health;
        private NetworkVariable<FixedString64Bytes> _netPlayerName;

        /// <summary>
        /// Display name of this player.
        /// </summary>
        public string PlayerName { get; private set; }

        /// <summary>
        /// Collider attached to this GameObject, if any.
        /// </summary>
        public Collider Collider { get; private set; }

        /// <summary>
        /// The health component attached to this player, if any.
        /// </summary>
        public IHealth Health
        {
            get
            {
                if (_health == null)
                {
                    _health = GetComponent<IHealth>();
                }

                return _health;
            }
        }

        /// <summary>
        /// Maximum health, or zero if there is no <see cref="IHealth"/> component.
        /// </summary>
        public float MaxHealth
        {
            get
            {
                if (_health == null)
                {
                    return 0f;
                }

                return _health.MaxHealth;
            }
        }

        /// <summary>
        /// Current health, or zero if there is no <see cref="IHealth"/> component.
        /// </summary>
        public float HealthValue
        {
            get
            {
                if (_health == null)
                {
                    return 0f;
                }

                return _health.Health;
            }
        }

        /// <summary>
        /// Current health from 0 to 1, or zero if there is no <see cref="IHealth"/> component.
        /// </summary>
        public float NormalizedHealth
        {
            get
            {
                if (_health == null)
                {
                    return 0f;
                }

                return _health.NormalizedHealth;
            }
        }

        /// <summary>
        /// Whether the player has a health component and is dead.
        /// </summary>
        public bool IsDead
        {
            get
            {
                if (_health == null)
                {
                    return false;
                }

                return _health.IsDead;
            }
        }

        /// <summary>
        /// Bounds of <see cref="Collider"/>, or a small box at this position if there is none.
        /// </summary>
        public Bounds Bounds
        {
            get
            {
                if (Collider == null)
                {
                    return new Bounds(transform.position, Vector3.one * 0.1f);
                }

                return Collider.bounds;
            }
        }

        /// <summary>
        /// Top center point of <see cref="Bounds"/>.
        /// </summary>
        public Vector3 UpperCenter
        {
            get
            {
                return Bounds.center + (Vector3.up * Bounds.extents.y);
            }
        }

        /// <summary>
        /// Session of the active <see cref="JUNetcodeMatchManagerBase"/>.
        /// </summary>
        public ISession CurrentSession
        {
            get => JUNetcodeMatchManagerBase.CurrentRoom;
        }

        /// <summary>
        /// Spawn position and rotation of the player.
        /// </summary>
        public virtual (Vector3 position, Quaternion rotation) Spawn
        {
            get
            {
                if (_spawnTransform == null)
                {
                    if (IsSpawned == false)
                    {
                        throw new InvalidOperationException("The player spawn transform is unavailable before the NetworkObject is spawned.");
                    }

                    (Vector3 position, Quaternion rotation) spawn = JUNetcodeMatchManagerBase.RawInstance.GenerateSpawnPosition(OwnerClientId);
                    _spawnTransform = spawn;
                }

                return _spawnTransform.Value;
            }
        }

        /// <summary>
        /// Creates <see cref="_netPlayerName"/>.
        /// </summary>
        protected JUPlayerPropertiesBase()
        {
            _netPlayerName = new(new FixedString64Bytes(), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        }

        /// <summary>
        /// Unity message. Extension point for derived classes.
        /// </summary>
        protected virtual void Awake()
        {
            if (_setupDone == false)
            {
                _setupDone = true;
                Application.quitting += Cleanup;
            }
        }

        /// <summary>
        /// Unity message. Starts listening to <see cref="_netPlayerName"/> changes.
        /// </summary>
        protected virtual void OnEnable()
        {
            _netPlayerName.OnValueChanged += OnPlayerNameChanged;
        }

        /// <summary>
        /// Unity message. Stops listening to <see cref="_netPlayerName"/> changes.
        /// </summary>
        protected virtual void OnDisable()
        {
            _netPlayerName.OnValueChanged -= OnPlayerNameChanged;
        }

        /// <summary>
        /// Unity message. Caches <see cref="Collider"/> and the <see cref="IHealth"/> component.
        /// </summary>
        protected virtual void Start()
        {
            _health = GetComponent<IHealth>();
            Collider = GetComponent<Collider>();
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (IsOwner)
            {
                _netPlayerName.Value = JUNetcodeMatchManagerBase.RawInstance.RawMatchSettings.PlayerName;
            }

            PlayerName = _netPlayerName.Value.ToString();

            StartCoroutine(WaitForSpawned(() =>
            {
                _onPlayerSpawned?.Invoke(this);
            }));
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            _onPlayerDespawned?.Invoke(this);
        }

        private void OnPlayerNameChanged(FixedString64Bytes oldValue, FixedString64Bytes newValue)
        {
            if (IsSpawned == false)
            {
                return;
            }

            PlayerName = newValue.ToString();
        }

        protected IEnumerator WaitForSpawned(UnityAction onSpawned)
        {
            while (IsSpawned == false)
            {
                yield return null;
            }

            onSpawned?.Invoke();
        }

        private void Cleanup()
        {
            _onPlayerSpawned = null;
            _onPlayerDespawned = null;
        }

        /// <summary>
        /// Subscribes to the event raised when a player is spawned in the network.
        /// </summary>
        /// <param name="callback"></param>
        public static void SubscribeOnPlayerSpawned(UnityAction<JUPlayerPropertiesBase> callback)
        {
            _onPlayerSpawned += callback;
        }

        /// <summary>
        /// Unsubscribes from the event raised when a player is spawned in the network.
        /// </summary>
        /// <param name="callback"></param>
        public static void UnsubscribeOnPlayerSpawned(UnityAction<JUPlayerPropertiesBase> callback)
        {
            _onPlayerSpawned -= callback;
        }

        /// <summary>
        /// Subscribes to the event raised when a player is despawned in the network.
        /// </summary>
        /// <param name="callback"></param>
        public static void SubscribeOnPlayerDespawned(UnityAction<JUPlayerPropertiesBase> callback)
        {
            _onPlayerDespawned += callback;
        }

        /// <summary>
        /// Unsubscribes from the event raised when a player is despawned in the network.
        /// </summary>
        /// <param name="callback"></param>
        public static void UnsubscribeOnPlayerDespawned(UnityAction<JUPlayerPropertiesBase> callback)
        {
            _onPlayerDespawned -= callback;
        }
    }

    /// <summary>
    /// <see cref="JUPlayerPropertiesBase"/> bound to a match manager and a concrete player type.
    /// Raises <see cref="_onPlayerSpawned"/> and <see cref="_onPlayerDespawned"/> for the manager.
    /// </summary>
    /// <typeparam name="TManager">Match manager type that owns these players.</typeparam>
    /// <typeparam name="TPlayerProperties">Concrete player properties type (the deriving class itself).</typeparam>
    public abstract class JUPlayerPropertiesBase<
        // Match manager type that owns these players.
        TManager,
        // Concrete player properties type (the deriving class itself).
        TPlayerProperties
    > : JUPlayerPropertiesBase
    where TManager : JUNetcodeMatchManagerBase
    where TPlayerProperties : JUPlayerPropertiesBase<TManager, TPlayerProperties>
    {
        private static event UnityAction<TPlayerProperties> _onPlayerSpawned;
        private static event UnityAction<TPlayerProperties> _onPlayerDespawned;

        /// <summary>
        /// Active match manager.
        /// </summary>
        public TManager MatchManager
        {
            get => (TManager)JUNetcodeMatchManagerBase.RawInstance;
        }

        protected override void Awake()
        {
            base.Awake();
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            StartCoroutine(WaitForSpawned(() =>
            {
                _onPlayerSpawned?.Invoke((TPlayerProperties)this);
            }));
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            _onPlayerDespawned?.Invoke((TPlayerProperties)this);
            base.OnNetworkDespawn();
        }

        /// <summary>
        /// Subscribes to the event raised when a player is spawned on the network.
        /// </summary>
        /// <param name="callback"></param>
        public static void SubscribeOnPlayerSpawned(UnityAction<TPlayerProperties> callback)
        {
            _onPlayerSpawned += callback;
        }

        /// <summary>
        /// Unsubscribes from the event raised when a player is spawned on the network.
        /// </summary>
        /// <param name="callback"></param>
        public static void UnsubscribeOnPlayerSpawned(UnityAction<TPlayerProperties> callback)
        {
            _onPlayerSpawned -= callback;
        }

        /// <summary>
        /// Subscribes to the event raised when a player is despawned from the network.
        /// </summary>
        /// <param name="callback"></param>
        public static void SubscribeOnPlayerDespawned(UnityAction<TPlayerProperties> callback)
        {
            _onPlayerDespawned += callback;
        }

        /// <summary>
        /// Unsubscribes from the event raised when a player is despawned from the network.
        /// </summary>
        /// <param name="callback"></param>
        public static void UnsubscribeOnPlayerDespawned(UnityAction<TPlayerProperties> callback)
        {
            _onPlayerDespawned -= callback;
        }
    }

    /// <summary>
    /// Non-generic base of every match manager. Handles the session lifecycle and exposes player events.
    /// </summary>
    public abstract class JUNetcodeMatchManagerBase : NetworkBehaviour
    {
        /// <summary>
        /// The filter options for rooms based on password requirement.
        /// </summary>
        public enum PasswordFilter
        {
            /// <summary>
            /// All rooms, regardless of password requirement.
            /// </summary>
            None,
            /// <summary>
            /// Rooms that do not require a password.
            /// </summary>
            WithoutPassword,
            /// <summary>
            /// Rooms that require a password.
            /// </summary>
            WithPassword,
        }

        /// <summary>
        /// Filter options for rooms based on lock status.
        /// </summary>
        public enum LockedFilter
        {
            /// <summary>
            /// All rooms, regardless of lock status.
            /// </summary>
            None,
            /// <summary>
            /// Rooms that are not locked.
            /// </summary>
            OnlyUnlocked,
            /// <summary>
            /// Only locked rooms.
            /// </summary>
            OnlyLocked
        }

        /// <summary>
        /// Filter options for rooms based on anonymity.
        /// </summary>
        public enum AnonymousRoomsFilter
        {
            /// <summary>
            /// All rooms, regardless of anonymity.
            /// </summary>
            None,
            /// <summary>
            /// Rooms that are not anonymous.
            /// </summary>
            ExcludeAnonymous,
            /// <summary>
            /// Only anonymous rooms.
            /// </summary>
            OnlyAnonymous
        }

        /// <summary>
        /// Configuration for when a player can respawn.
        /// </summary>
        [Serializable]
        public struct RespawnSettings
        {
            [Tooltip("If true, the player will respawn after being eliminated.")]
            [SerializeField]
            private bool _enabled;

            [Tooltip("Time it takes for the player to respawn.")]
            [SerializeField]
            [Min(0f)]
            private float _respawnTime;

            [Tooltip("Time it takes for the player to be able to respawn.")]
            [SerializeField]
            [Min(0f)]
            private float _enableRespawnTime;

            /// <summary>
            /// If true, the player will respawn after being eliminated.
            /// </summary>
            public bool Enabled
            {
                get => _enabled;
            }

            /// <summary>
            /// Time it takes for the player to respawn.
            /// </summary>
            public float RespawnTime
            {
                get => _respawnTime;
            }

            /// <summary>
            /// Time it takes for the player to be able to respawn.
            /// </summary>
            public float EnableRespawnTime
            {
                get => _enableRespawnTime;
            }

            public RespawnSettings(bool enabled, float respawnTime, float enableRespawnTime)
            {
                _enabled = enabled;
                _respawnTime = respawnTime;
                _enableRespawnTime = enableRespawnTime;
            }
        }

        protected readonly static char[] _invalidRoomNameChars = new char[] { ' ', '\t', '\n', '\r' };

        /// <summary>
        /// Minimum length of a room password.
        /// </summary>
        public const int MinRoomPasswordLength = 8;

        /// <summary>
        /// Maximum length of a room password.
        /// </summary>
        public const int MaxRoomPasswordLength = 32;

        private static bool _setupQuitApplicationDone;
        private static bool _setupExitPlayModeDone;

        private static bool _isLeavingRoom;
        private static float _lastRoomSearchTime;
        private static JUNetcodeMatchManagerBase _rawInstance;
        protected static Task<Exception> PendingRoomOperation { get; set; }

        private readonly static string _roomPropertyStartScene = "startScene";
        private readonly static string _roomPropertyMapName = "mapName";
        private readonly static string _roomPropertyMatchType = "matchType";
        private readonly static string _roomPropertyIsAnonymous = "isAnonymous";

        [SerializeField]
        private RespawnSettings _respawnSettings;

        /// <summary>
        /// Raised when the local player creates or joins a room.
        /// </summary>
        public static event UnityAction<ISession> JoinRoom;

        /// <summary>
        /// Raised when exiting playmode in the editor.
        /// </summary>
        public static event UnityAction ExitingPlayMode;

        /// <summary>
        /// Active match manager in the scene.
        /// </summary>
        public static JUNetcodeMatchManagerBase RawInstance
        {
            get
            {
                if (_rawInstance == null)
                {
                    _rawInstance = FindAnyObjectByType<JUNetcodeMatchManagerBase>(FindObjectsInactive.Include);
                }

                return _rawInstance;
            }
        }

        /// <summary>
        /// Room the local player is in, or null.
        /// </summary>
        public static ISession CurrentRoom { get; internal set; }

        /// <summary>
        /// Local player properties.
        /// </summary>
        public JUPlayerPropertiesBase RawLocalPlayer { get; private set; }

        /// <summary>
        /// If true, the player will respawn after <see cref="LocalPlayerEnableRespawnTimer"/> reaches zero.
        /// </summary>
        public bool LocalPlayerRespawnTriggered { get; protected set; }

        /// <summary>
        /// Time remaining until the local player respawns.
        /// </summary>
        public float LocalPlayerRespawnTimer { get; protected set; }

        /// <summary>
        /// Time remaining until the local player *can* respawn.
        /// It does not respawn the player automatically. Just allow the player to respawn when the timer reaches zero.
        /// </summary>
        public float LocalPlayerEnableRespawnTimer { get; protected set; }

        /// <summary>
        /// Respawn settings for the local player.
        /// </summary>
        public RespawnSettings Respawn
        {
            get => _respawnSettings;
            protected set => _respawnSettings = value;
        }

        /// <summary>
        /// Number of players in the match.
        /// </summary>
        public virtual int PlayersCount
        {
            get
            {
                throw new NotImplementedException($"Missing implementation for {nameof(PlayersCount)} property in {GetType().Name}");
            }
        }

        /// <summary>
        /// Settings used to start the match.
        /// </summary>
        public virtual MatchSettingsBase RawMatchSettings
        {
            get
            {
                throw new NotImplementedException($"Missing implementation for {nameof(RawMatchSettings)} property in {GetType().Name}");
            }
        }

        /// <summary>
        /// Checks if the player is currently connecting to Unity Services. 
        /// </summary>
        public static bool IsConnecting
        {
            get
            {
                if (UnityServices.Instance == null)
                {
                    return false;
                }

                return UnityServices.State == ServicesInitializationState.Initializing;
            }
        }

        /// <summary>
        /// Checks if the player is connected to Unity Services and authenticated.
        /// </summary>
        public static bool IsConnectedAndAuthenticated
        {
            get
            {
                if (UnityServices.Instance == null)
                {
                    return false;
                }

                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    return false;
                }

                if (AuthenticationService.Instance == null || AuthenticationService.Instance.IsSignedIn == false)
                {
                    return false;
                }

                return true;
            }
        }

        /// <summary>
        /// Checks if the player can search for rooms.
        /// </summary>
        public static bool CanSearchRooms
        {
            get
            {
                if (IsConnectedAndAuthenticated == false)
                {
                    return false;
                }

                return Time.unscaledTime - _lastRoomSearchTime >= 1;
            }
        }

        protected virtual void Reset()
        {
            Respawn = new RespawnSettings(
                enabled: true,
                respawnTime: 3f,
                enableRespawnTime: 3f
            );
        }

        protected virtual void Awake()
        {
            SetupIfNeeded();

            if (_rawInstance == null)
            {
                _rawInstance = this;
            }

            Debug.Assert(_rawInstance == this, $"Another Match Manager ({_rawInstance.name}) already exists. Multiple instances are not allowed.");

            JUPlayerPropertiesBase.SubscribeOnPlayerSpawned(OnPlayerSpawned);
            JUPlayerPropertiesBase.SubscribeOnPlayerDespawned(OnPlayerDespawned);
        }

        /// <inheritdoc/>
        public override void OnDestroy()
        {
            if (_rawInstance == this)
            {
                _rawInstance = null;
                Application.wantsToQuit -= TryQuit;
            }

            base.OnDestroy();

            JUPlayerPropertiesBase.UnsubscribeOnPlayerSpawned(OnPlayerSpawned);
            JUPlayerPropertiesBase.UnsubscribeOnPlayerDespawned(OnPlayerDespawned);
        }

        protected virtual void OnEnable()
        {
        }

        protected virtual void OnDisable()
        {
        }

        protected virtual void OnApplicationQuit()
        {
        }

        protected virtual void Start()
        {
            ThrowIfNetworkManagerMissing();
        }

        protected virtual void Update()
        {
            if (IsSpawned == false)
            {
                return;
            }

            if (RawLocalPlayer != null && RawLocalPlayer.Health != null && RawLocalPlayer.Health.IsDead == true)
            {
                LocalPlayerEnableRespawnTimer -= Time.deltaTime;
                LocalPlayerEnableRespawnTimer = Mathf.Max(LocalPlayerEnableRespawnTimer, 0f);

                if (LocalPlayerRespawnTriggered)
                {
                    LocalPlayerRespawnTimer -= Time.deltaTime;
                    LocalPlayerRespawnTimer = Mathf.Max(LocalPlayerRespawnTimer, 0f);

                    if (LocalPlayerRespawnTimer == 0f)
                    {
                        RespawnLocalPlayerNow();
                    }
                }
            }
        }

        private static void SetupIfNeeded()
        {
            if (_setupQuitApplicationDone == false)
            {
                _setupQuitApplicationDone = true;
                Application.wantsToQuit += TryQuit;
            }

            if (_setupExitPlayModeDone == false)
            {
                _setupExitPlayModeDone = true;
#if UNITY_EDITOR
                UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
#endif
            }
        }

        private void OnPlayerSpawned(JUPlayerPropertiesBase playerProperties)
        {
            if (playerProperties.IsLocalPlayer == true)
            {
                RawLocalPlayer = playerProperties;
            }
        }

        private void OnPlayerDespawned(JUPlayerPropertiesBase playerProperties)
        {
            if (playerProperties.IsLocalPlayer == true)
            {
                RawLocalPlayer = null;
            }
        }

        /// <summary>
        /// Waits for the network manager and configures player spawning for match scenes.
        /// </summary>
        /// <exception cref="TimeoutException">The network manager was not created in time.</exception>
        public static async Task Configure()
        {
            float startTime = Time.realtimeSinceStartup;
            while (NetworkManager.Singleton == null)
            {
                if (Time.realtimeSinceStartup - startTime >= 30f)
                {
                    throw new TimeoutException($"{nameof(NetworkManager)} was not created within 30 seconds.");
                }

                await Task.Yield(); // Wait for the next frame before checking again.
            }

            NetworkManager networkManager = NetworkManager.Singleton;

            // The player is spawned by the match manager in the game scene, not during connection approval.
            networkManager.NetworkConfig.AutoSpawnPlayerPrefabClientSide = false;
            if (networkManager.IsListening == false)
            {
                networkManager.NetworkConfig.PlayerPrefab = null;
            }
        }

        /// <summary>
        /// Subscribes to the event raised when a player spawns.
        /// </summary>
        public virtual void SubscribeOnPlayerSpawned(UnityAction<JUPlayerPropertiesBase> callback)
        {
            throw new Exception($"Missing implementation for {nameof(SubscribeOnPlayerSpawned)} on {GetType().Name}");
        }

        /// <summary>
        /// Unsubscribes from the event raised when a player spawns.
        /// </summary>
        public virtual void UnsubscribeOnPlayerSpawned(UnityAction<JUPlayerPropertiesBase> callback)
        {
            throw new Exception($"Missing implementation for {nameof(UnsubscribeOnPlayerSpawned)} on {GetType().Name}");
        }

        /// <summary>
        /// Subscribes to the event raised when a player leaves.
        /// </summary>
        public virtual void SubscribeOnPlayerLeft(UnityAction<JUPlayerPropertiesBase> callback)
        {
            throw new Exception($"Missing implementation for {nameof(SubscribeOnPlayerLeft)} on {GetType().Name}");
        }

        /// <summary>
        /// Unsubscribes from the event raised when a player leaves.
        /// </summary>
        public virtual void UnsubscribeOnPlayerLeft(UnityAction<JUPlayerPropertiesBase> callback)
        {
            throw new Exception($"Missing implementation for {nameof(UnsubscribeOnPlayerLeft)} on {GetType().Name}");
        }

        /// <summary>
        /// Subscribes to the event raised when a player takes damage.
        /// </summary>
        /// <param name="callback">The callback to invoke when a player takes damage.</param>
        public virtual void SubscribeOnPlayerTakeDamage(UnityAction<(JUPlayerPropertiesBase player, IHealth.DamageResultInfo damageInfo)> callback)
        {
            throw new Exception($"Missing implementation for {nameof(SubscribeOnPlayerTakeDamage)} on {GetType().Name}");
        }

        /// <summary>
        /// Unsubscribes from the event raised when a player takes damage.
        /// </summary>
        /// <param name="callback"></param>
        /// <exception cref="Exception"></exception>
        public virtual void UnsubscribeOnPlayerTakeDamage(UnityAction<(JUPlayerPropertiesBase player, IHealth.DamageResultInfo damageInfo)> callback)
        {
            throw new Exception($"Missing implementation for {nameof(UnsubscribeOnPlayerTakeDamage)} on {GetType().Name}");
        }

        /// <summary>
        /// Subscribes to the event raised when a player dies.
        /// </summary>
        /// <param name="callback">The callback to invoke when a player dies.</param>
        public virtual void SubscribeOnPlayerDie(UnityAction<JUPlayerPropertiesBase> callback)
        {
            throw new Exception($"Missing implementation for {nameof(SubscribeOnPlayerDie)} on {GetType().Name}");
        }

        /// <summary>
        /// Unsubscribes from the event raised when a player dies.
        /// </summary>
        /// <param name="callback">The callback to invoke when a player dies.</param>
        public virtual void UnsubscribeOnPlayerDie(UnityAction<JUPlayerPropertiesBase> callback)
        {
            throw new Exception($"Missing implementation for {nameof(UnsubscribeOnPlayerDie)} on {GetType().Name}");
        }

        /// <summary>
        /// Subscribes to the event raised when a player respawns.
        /// </summary>
        /// <param name="callback">The callback to invoke when a player respawns.</param>
        public virtual void SubscribeOnPlayerRespawn(UnityAction<JUPlayerPropertiesBase> callback)
        {
            throw new Exception($"Missing implementation for {nameof(SubscribeOnPlayerRespawn)} on {GetType().Name}");
        }

        /// <summary>
        /// Unsubscribes from the event raised when a player respawns.
        /// </summary>
        /// <param name="callback">The callback to invoke when a player respawns.</param>
        public virtual void UnsubscribeOnPlayerRespawn(UnityAction<JUPlayerPropertiesBase> callback)
        {
            throw new Exception($"Missing implementation for {nameof(UnsubscribeOnPlayerRespawn)} on {GetType().Name}");
        }

        /// <summary>
        /// Finds available rooms with pagination.
        /// </summary>
        /// <param name="page">The page number to retrieve.</param>
        /// <param name="pageSize">The number of rooms per page.</param>
        /// <param name="roomNameFilter">The room name filter to apply when searching for rooms.</param>
        /// <param name="mapFilter">The map name filter to apply when searching for rooms.</param>
        /// <param name="matchType">The type of match to filter rooms by.</param>
        /// <param name="excludeFullRooms">Whether to exclude rooms that are already full.</param>
        /// <param name="lockedFilter">The filter for locked rooms.</param>
        /// <param name="passwordFilter">The password filter to apply when searching for rooms.</param>
        /// <param name="anonymousRoomsFilter">The filter for anonymous rooms.</param>
        /// <returns>A collection of rooms found.</returns>
        /// <exception cref="InvalidOperationException">Room search is not currently available.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The page or page size is invalid.</exception>
        public async static Task<IEnumerable<ISessionInfo>> FindRooms(
            int page,
            int pageSize,
            string roomNameFilter = null,
            string mapFilter = null,
            string matchType = null,
            bool excludeFullRooms = false,
            LockedFilter lockedFilter = LockedFilter.None,
            PasswordFilter passwordFilter = PasswordFilter.None,
            AnonymousRoomsFilter anonymousRoomsFilter = AnonymousRoomsFilter.ExcludeAnonymous
        )
        {
            if (CanSearchRooms == false)
            {
                throw new InvalidOperationException("Room search is not currently available.");
            }

            if (pageSize <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pageSize), "Page size must be positive.");
            }

            if (page < 0 || (long)page * pageSize > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(page), "Page must be non-negative and its offset must fit in an integer.");
            }

            List<FilterOption> filterOptions = new();
            if (string.IsNullOrEmpty(roomNameFilter) == false)
            {
                roomNameFilter = ValidateRoomName(roomNameFilter);

                filterOptions.Add(new FilterOption(
                    field: FilterField.Name,
                    operation: FilterOperation.Equal,
                    value: roomNameFilter
                ));
            }

            if (string.IsNullOrEmpty(mapFilter) == false)
            {
                filterOptions.Add(new FilterOption(
                    field: FilterField.StringIndex1,
                    operation: FilterOperation.Equal,
                    value: mapFilter
                ));
            }

            if (string.IsNullOrEmpty(matchType) == false)
            {
                filterOptions.Add(new FilterOption(
                    field: FilterField.StringIndex2,
                    operation: FilterOperation.Equal,
                    value: matchType
                ));
            }

            if (anonymousRoomsFilter != AnonymousRoomsFilter.None)
            {
                filterOptions.Add(new FilterOption(
                    field: FilterField.StringIndex3,
                    operation: FilterOperation.Equal,
                    value: (anonymousRoomsFilter == AnonymousRoomsFilter.OnlyAnonymous).ToString()
                ));
            }

            if (passwordFilter != PasswordFilter.None)
            {
                filterOptions.Add(new FilterOption(
                    field: FilterField.HasPassword,
                    operation: FilterOperation.Equal,
                    value: passwordFilter == PasswordFilter.WithoutPassword ? "false" : "true"
                ));
            }

            if (excludeFullRooms)
            {
                filterOptions.Add(new FilterOption(
                    field: FilterField.AvailableSlots,
                    operation: FilterOperation.NotEqual,
                    value: "0"
                ));
            }

            if (lockedFilter != LockedFilter.None)
            {
                filterOptions.Add(new FilterOption(
                    field: FilterField.IsLocked,
                    operation: FilterOperation.Equal,
                    value: lockedFilter == LockedFilter.OnlyLocked ? "true" : "false"
                ));
            }

            QuerySessionsOptions queryOptions = new()
            {
                Skip = page * pageSize,
                Count = pageSize,
                FilterOptions = filterOptions
            };

            QuerySessionsResults result = await MultiplayerService.Instance.QuerySessionsAsync(queryOptions);
            _lastRoomSearchTime = Time.unscaledTime;
            return result.Sessions;
        }

        /// <summary>
        /// Checks that a listed session matches the requested match settings.
        /// </summary>
        /// <param name="session"></param>
        /// <param name="mapName"></param>
        /// <param name="startScene"></param>
        /// <param name="matchType"></param>
        /// <param name="isAnonymousRoom"></param>
        /// <param name="maxPlayers"></param>
        /// <exception cref="ArgumentNullException">The session is missing.</exception>
        /// <exception cref="LobbyServiceException">The session does not match the requested settings.</exception>
        public static void AssertSession(ISessionInfo session, string mapName, string startScene, string matchType, bool isAnonymousRoom, int maxPlayers)
        {
            if (session == null)
            {
                throw new ArgumentNullException(nameof(session));
            }

            AssertSessionProperties(session.Name, session.Properties, session.MaxPlayers, mapName, startScene, matchType, isAnonymousRoom, maxPlayers);
        }

        /// <summary>
        /// Checks that a joined session matches the requested match settings.
        /// </summary>
        /// <param name="session"></param>
        /// <param name="mapName"></param>
        /// <param name="startScene"></param>
        /// <param name="matchType"></param>
        /// <param name="isAnonymousRoom"></param>
        /// <param name="maxPlayers"></param>
        /// <exception cref="ArgumentNullException">The session is missing.</exception>
        /// <exception cref="LobbyServiceException">The session does not match the requested settings.</exception>
        public static void AssertSession(ISession session, string mapName, string startScene, string matchType, bool isAnonymousRoom, int maxPlayers)
        {
            if (session == null)
            {
                throw new ArgumentNullException(nameof(session));
            }

            AssertSessionProperties(session.Name, session.Properties, session.MaxPlayers, mapName, startScene, matchType, isAnonymousRoom, maxPlayers);
        }

        private static bool SessionPropertyMatches(IReadOnlyDictionary<string, SessionProperty> properties, string key, string expectedValue)
        {
            if (properties == null || properties.TryGetValue(key, out SessionProperty property) == false || property == null)
            {
                return string.IsNullOrEmpty(expectedValue);
            }

            return property.Value == expectedValue;
        }

        protected static bool SessionMatches(IReadOnlyDictionary<string, SessionProperty> properties, int actualMaxPlayers, string mapName, string startScene, string matchType, bool isAnonymousRoom, int maxPlayers)
        {
            return actualMaxPlayers == maxPlayers
                && SessionPropertyMatches(properties, _roomPropertyMapName, mapName?.Trim())
                && SessionPropertyMatches(properties, _roomPropertyStartScene, startScene)
                && SessionPropertyMatches(properties, _roomPropertyMatchType, matchType)
                && SessionPropertyMatches(properties, _roomPropertyIsAnonymous, isAnonymousRoom.ToString());
        }

        private static void AssertSessionProperties(string sessionName, IReadOnlyDictionary<string, SessionProperty> properties, int actualMaxPlayers, string mapName, string startScene, string matchType, bool isAnonymousRoom, int maxPlayers)
        {
            if (SessionMatches(properties, actualMaxPlayers, mapName, startScene, matchType, isAnonymousRoom, maxPlayers) == false)
            {
                throw new LobbyServiceException(LobbyExceptionReason.LobbyConflict, $"The room {sessionName} does not match the requested match settings.");
            }
        }

        /// <summary>
        /// Checks if a room with the specified room name exists.
        /// </summary>
        /// <param name="roomName">The name of the room to check for existence.</param>
        /// <returns>True if a room with the specified room name exists, otherwise false.</returns>
        /// <exception cref="InvalidOperationException">Room search is not currently available.</exception>
        /// <exception cref="ArgumentException">The room name is empty.</exception>
        public async static Task<bool> RoomExist(string roomName)
        {
            if (CanSearchRooms == false)
            {
                throw new InvalidOperationException("Room search is not currently available.");
            }

            roomName = ValidateRoomName(roomName);
            QuerySessionsOptions queryOptions = new()
            {
                FilterOptions = new()
                {
                    new(
                        field: FilterField.Name,
                        operation: FilterOperation.Equal,
                        value: roomName
                    )
                },
                Count = 1
            };

            QuerySessionsResults result = await MultiplayerService.Instance.QuerySessionsAsync(queryOptions);
            _lastRoomSearchTime = Time.unscaledTime;
            return result.Sessions.Count > 0;
        }

        private static async void OnEditorExitPlayMode()
        {
            if (CurrentRoom != null)
            {
                await LeaveCurrentRoom();
            }

            _setupQuitApplicationDone = false;
            _lastRoomSearchTime = 0f;
            _isLeavingRoom = false;
            CurrentRoom = null;
            JoinRoom = null;
            ExitingPlayMode?.Invoke();
        }

        /// <summary>
        /// Leaves <see cref="CurrentRoom"/> if one exists.
        /// parameter <paramref name="onLeft"/> is invoked after leaving the room.
        /// </summary>
        /// <exception cref="SessionException">The session service failed to leave the current room.</exception>
        protected async static Task LeaveCurrentRoom(UnityAction<bool> onLeft = null)
        {
            if (_isLeavingRoom)
            {
                onLeft?.Invoke(false);
                return;
            }

            ISession session = CurrentRoom;
            CurrentRoom = null;

            // The room may have been joined by a request still in flight, so fall back to the service's own list.
            if (session == null)
            {
                try
                {
                    foreach (ISession activeSession in MultiplayerService.Instance.Sessions.Values)
                    {
                        session = activeSession;
                        break;
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }

            if (session == null)
            {
                onLeft?.Invoke(false);
                return;
            }

            _isLeavingRoom = true;
            try
            {
                await session.LeaveAsync();
                onLeft?.Invoke(true);
            }
            catch (ObjectDisposedException)
            {
                // The multiplayer service already disposed the session, can happen when exiting play mode.
                onLeft?.Invoke(false);
            }
            catch (SessionException)
            {
                onLeft?.Invoke(false);
                throw;
            }
            finally
            {
                _isLeavingRoom = false;
                if (NetworkManager.Singleton)
                {
                    NetworkManager.Singleton.Shutdown();
                }
            }
        }

        /// <summary>
        /// Respawns the local player immediately by resetting their health.
        /// </summary>
        public void RespawnLocalPlayerNow()
        {
            IHealth playerHealth = RawLocalPlayer.Health;
            Debug.Assert(playerHealth != null, $"Player {RawLocalPlayer.name} health component is missing.");
            Debug.Assert(playerHealth.IsDead, $"Player {RawLocalPlayer.name} is not dead and cannot respawn.");

            playerHealth.ResetHealth();
        }

        /// <summary>
        /// Return the room name.
        /// </summary>
        /// <param name="session"></param>
        /// <returns></returns>
        public static string GetRoomName(ISessionInfo session)
        {
            if (session == null)
            {
                return "No Room";
            }

            return session.Name;
        }

        /// <summary>
        /// Return the room name.
        /// </summary>
        /// <param name="session"></param>
        /// <returns></returns>
        public static string GetRoomName(ISession session)
        {
            if (session == null)
            {
                return "No Room";
            }

            return session.Id;
        }

        /// <summary>
        /// Return the map name of the room.
        /// </summary>
        /// <param name="session"></param>
        /// <returns></returns>
        public static string GetMapName(ISessionInfo session)
        {
            if (session == null)
            {
                return "Unknown";
            }

            if (session.Properties == null)
            {
                return "Unknown";
            }

            if (session.Properties.TryGetValue(_roomPropertyMapName, out SessionProperty mapNameProperty))
            {
                string mapName = mapNameProperty.Value.ToString();
                mapName = string.IsNullOrEmpty(mapName) ? "Unknown" : mapName;
                return mapName;
            }
            return "Unknown";
        }

        /// <summary>
        /// Return the match type of the room.
        /// </summary>
        /// <param name="session"></param>
        /// <returns></returns>
        public static string GetMatchType(ISessionInfo session)
        {
            if (session == null || session.Properties == null)
            {
                return null;
            }

            if (session.Properties.TryGetValue(_roomPropertyMatchType, out SessionProperty matchTypeProperty))
            {
                string matchTypeName = matchTypeProperty.Value;
                if (!string.IsNullOrEmpty(matchTypeName))
                {
                    return matchTypeName;
                }
            }

            return null;
        }

        /// <summary>
        /// Return the match type of the room.
        /// </summary>
        /// <param name="session"></param>
        /// <returns></returns>
        public static string GetMatchType(ISession session)
        {
            if (session == null || session.Properties == null)
            {
                return null;
            }

            if (session.Properties.TryGetValue(_roomPropertyMatchType, out SessionProperty matchTypeProperty))
            {
                string matchTypeName = matchTypeProperty.Value;
                if (!string.IsNullOrEmpty(matchTypeName))
                {
                    return matchTypeName;
                }
            }

            return null;
        }

        /// <summary>
        /// Return the map name of the room.
        /// </summary>
        /// <param name="session"></param>
        /// <returns></returns>
        public static string GetMapName(ISession session)
        {
            if (session == null)
            {
                return "Unknown";
            }

            if (session.Properties.TryGetValue(_roomPropertyMapName, out SessionProperty mapNameProperty))
            {
                string mapName = mapNameProperty.Value;
                mapName = string.IsNullOrEmpty(mapName) ? "Unknown" : mapName;
                return mapName;
            }

            return "Unknown";
        }

        /// <summary>
        /// Return the start scene of the room.
        /// </summary>
        /// <param name="session"></param>
        /// <returns></returns>
        public static string GetStartScene(ISessionInfo session)
        {
            if (session == null)
            {
                return null;
            }

            if (session.Properties == null)
            {
                return null;
            }

            if (session.Properties.TryGetValue(_roomPropertyStartScene, out SessionProperty startSceneProperty))
            {
                string startScene = startSceneProperty.Value.ToString();
                startScene = string.IsNullOrEmpty(startScene) ? null : startScene;
                return startScene;
            }
            return null;
        }

        /// <summary>
        /// Return the start scene of the room.
        /// </summary>
        /// <param name="session"></param>
        /// <returns></returns>
        public static string GetStartScene(ISession session)
        {
            if (session == null)
            {
                return null;
            }

            if (session.Properties == null)
            {
                return null;
            }

            if (session.Properties.TryGetValue(_roomPropertyStartScene, out SessionProperty startSceneProperty))
            {
                string startScene = startSceneProperty.Value.ToString();
                startScene = string.IsNullOrEmpty(startScene) ? null : startScene;
                return startScene;
            }
            return null;
        }

        /// <summary>
        /// Returns true if the room is anonymous, false otherwise.
        /// </summary>
        /// <param name="session"></param>
        /// <returns></returns>
        public static bool GetIsAnonymousRoom(ISession session)
        {
            if (session == null)
            {
                return false;
            }

            if (session.Properties == null)
            {
                return false;
            }

            if (session.Properties.TryGetValue(_roomPropertyIsAnonymous, out SessionProperty isAnonymousRoomProperty))
            {
                if (bool.TryParse(isAnonymousRoomProperty.Value.ToString(), out bool isAnonymousRoom))
                {
                    return isAnonymousRoom;
                }
            }
            return false;
        }

        /// <summary>
        /// Returns true if the room is anonymous, false otherwise.
        /// </summary>
        /// <param name="sessionInfo"></param>
        /// <returns></returns>
        public static bool GetIsAnonymousRoom(ISessionInfo sessionInfo)
        {
            if (sessionInfo == null)
            {
                return false;
            }

            if (sessionInfo.Properties == null)
            {
                return false;
            }

            if (sessionInfo.Properties.TryGetValue(_roomPropertyIsAnonymous, out SessionProperty isAnonymousRoomProperty))
            {
                if (bool.TryParse(isAnonymousRoomProperty.Value.ToString(), out bool isAnonymousRoom))
                {
                    return isAnonymousRoom;
                }
            }
            return false;
        }

        /// <summary>
        /// Creates or joins a room, then raises <see cref="JoinRoom"/>. Does not start the match, just confirm player presence.
        /// </summary>
        /// <param name="roomName">Name of the room. Invalid characters are replaced.</param>
        /// <param name="maxPlayers">Maximum number of players in the room.</param>
        /// <param name="matchType">The type of match for the room.</param>
        /// <param name="mapName">Name of the map for the room.</param>
        /// <param name="startScene">Name of the scene to start in the room.</param>
        /// <param name="roomPassword">Password for the room, if any.</param>
        /// <param name="isAnonymousRoom">Indicates will join on a non-listed room.</param>
        /// <exception cref="LobbyServiceException">A room is already joined, its settings do not match, or the password is invalid.</exception>
        /// <exception cref="InvalidOperationException"><see cref="NetworkManager"/> is not present in the scene.</exception>
        protected async static Task<ISession> CreateOrJoinRoom(
            string roomName,
            int maxPlayers,
            string matchType,
            string mapName,
            string startScene,
            string roomPassword,
            bool isAnonymousRoom
        )
        {
            Debug.Assert(roomName != null, "room name must not be null.");
            Debug.Assert(maxPlayers > 0, "max players must be greater than zero.");

            if (CurrentRoom != null)
            {
                throw new LobbyServiceException(LobbyExceptionReason.AlreadySubscribedToLobby, "Already in a room.");
            }

            roomName = ValidateRoomName(roomName);
            SetupIfNeeded();

            if (roomPassword != null)
            {
                roomPassword = roomPassword.Trim();
            }
            if (string.IsNullOrWhiteSpace(roomPassword) == true || string.IsNullOrEmpty(roomPassword) == true)
            {
                roomPassword = null;
            }
            if (roomPassword != null)
            {
                if (roomPassword.Length < MinRoomPasswordLength || roomPassword.Length > MaxRoomPasswordLength)
                {
                    throw new LobbyServiceException(LobbyExceptionReason.IncorrectPassword, $"Room password must be between {MinRoomPasswordLength} and {MaxRoomPasswordLength} characters.");
                }
            }

            if (mapName != null)
            {
                mapName = mapName.Trim();
            }

            ThrowIfNetworkManagerMissing();

            Dictionary<string, SessionProperty> roomProperties = new();

            if (startScene != null)
            {
                if (string.IsNullOrWhiteSpace(startScene) == false && string.IsNullOrEmpty(startScene) == false)
                {
                    roomProperties[_roomPropertyStartScene] = new(startScene);
                }
            }

            if (string.IsNullOrEmpty(mapName) == false)
            {
                roomProperties[_roomPropertyMapName] = new(
                    value: mapName,
                    visibility: VisibilityPropertyOptions.Public,
                    index: PropertyIndex.String1
                );
            }

            if (matchType != null)
            {
                roomProperties[_roomPropertyMatchType] = new(
                    value: matchType,
                    visibility: VisibilityPropertyOptions.Public,
                    index: PropertyIndex.String2
                );
            }

            roomProperties[_roomPropertyIsAnonymous] = new(
                value: isAnonymousRoom.ToString(),
                visibility: VisibilityPropertyOptions.Public,
                index: PropertyIndex.String3
            );

            SessionOptions sessionOptions = new SessionOptions
            {
                Name = roomName,
                MaxPlayers = maxPlayers,
                IsLocked = false,
                IsPrivate = false,
                Password = roomPassword,
                SessionProperties = roomProperties
            }.WithRelayNetwork();

            string roomId = ValidateRoomId(roomName);

            // A previous attempt may have joined the session and failed afterwards (e.g. while starting the NetworkManager),
            // leaving the player as a member of it. Reuse it instead of joining again.
            if (MultiplayerService.Instance.Sessions.TryGetValue(roomId, out ISession existingSession))
            {
                CurrentRoom = existingSession;
            }
            else
            {
                try
                {
                    CurrentRoom = await MultiplayerService.Instance.CreateOrJoinSessionAsync(roomId, sessionOptions);
                }
                catch (Exception)
                {
                    // The session may have been joined before the failure; leave it so the next attempt starts clean.
                    if (MultiplayerService.Instance.Sessions.TryGetValue(roomId, out ISession failedSession))
                    {
                        try
                        {
                            await failedSession.LeaveAsync();
                        }
                        catch (Exception exception)
                        {
                            Debug.LogException(exception);
                        }
                    }

                    throw;
                }
            }

            try
            {
                AssertSession(
                    session: CurrentRoom,
                    mapName: mapName,
                    startScene: startScene,
                    matchType: matchType,
                    isAnonymousRoom: isAnonymousRoom,
                    maxPlayers: maxPlayers
                );
            }
            catch (LobbyServiceException)
            {
                try
                {
                    await LeaveCurrentRoom();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }

                throw;
            }

            JoinRoom?.Invoke(CurrentRoom);
            return CurrentRoom;
        }

        /// <summary>
        /// Tries to trigger the respawn for the local player. Returns true if the respawn was successfully triggered, false otherwise.
        /// After triggered, a timer will start and the player will be respawned once the timer completes.
        /// </summary>
        /// <returns></returns>
        public bool TryTriggerRespawn()
        {
            if (LocalPlayerEnableRespawnTimer > 0)
            {
                return false;
            }

            LocalPlayerRespawnTriggered = true;
            return true;
        }

        /// <summary>
        /// Generates a deterministic seed based on the client ID.
        /// </summary>
        /// <param name="clientId"></param>
        /// <returns></returns>
        public static int GetClientSeed(ulong clientId)
        {
            return unchecked((int)(clientId ^ (clientId >> 32) ^ 99UL));
        }

        /// <summary>
        /// Generates a spawn position for the given player properties.
        /// </summary>
        /// <param name="ownerClientId">The client ID that owns the player object.</param>
        /// <returns>A tuple containing the spawn position and rotation.</returns>
        internal virtual (Vector3 position, Quaternion rotation) GenerateSpawnPosition(ulong ownerClientId)
        {
            throw new NotImplementedException($"Missing implementation for {nameof(GenerateSpawnPosition)} in {GetType().Name}");
        }

        protected static string ValidateRoomName(string roomName)
        {
            if (string.IsNullOrWhiteSpace(roomName))
            {
                throw new ArgumentException("Room name cannot be null or empty.", nameof(roomName));
            }

            roomName = roomName.Trim(_invalidRoomNameChars).ToLowerInvariant();

            return roomName;
        }

        protected static string ValidateRoomId(string roomId)
        {
            roomId = ValidateRoomName(roomId);
            roomId = System.Text.RegularExpressions.Regex.Replace(roomId, "[^a-zA-Z0-9_-]", "-");
            Debug.Assert(!string.IsNullOrEmpty(roomId), "Room ID cannot be null or empty.");
            return roomId;
        }

        protected static bool IsValid(ISession session)
        {
            if (session == null)
            {
                return false;
            }

            if (string.IsNullOrEmpty(session.Name))
            {
                return false;
            }

            return true;
        }

        protected static bool IsValid(ISessionInfo session)
        {
            if (session == null)
            {
                return false;
            }

            if (string.IsNullOrEmpty(session.Name))
            {
                return false;
            }

            return true;
        }

        private static bool TryQuit()
        {
            if (_isLeavingRoom)
            {
                return false;
            }

            _ = LeaveCurrentRoom(success =>
            {
                if (success)
                {
                    Application.Quit();
                }
            });

            return CurrentRoom == null && _isLeavingRoom == false;
        }

#if UNITY_EDITOR
        private static void OnPlayModeChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode)
            {
                OnEditorExitPlayMode();
            }
        }
#endif

        protected static void ThrowIfNetworkManagerMissing()
        {
            if (NetworkManager.Singleton == null)
            {
                throw new InvalidOperationException($"{nameof(NetworkManager)} is missing on this scene.");
            }
        }

        protected static void ThrowIfNotInRoom()
        {
            if (CurrentRoom == null)
            {
                throw new LobbyServiceException(LobbyExceptionReason.LobbyNotFound, "Not currently in a room.");
            }
        }
    }

    /// <summary>
    /// Typed base for match managers. Can be used to implement game types, like pvp, coop, battle royale or custom modes.
    /// </summary>
    /// <typeparam name="TManager">Concrete manager type (the deriving class itself).</typeparam>
    /// <typeparam name="TMatchSettings">Settings type used to start the match.</typeparam>
    /// <typeparam name="TPlayerProperties">Player properties type spawned for each player.</typeparam>
    public abstract class JUNetcodeMatchManagerBase<
        // Concrete manager type (the deriving class itself).
        TManager,
        // Settings type used to start the match.
        TMatchSettings,
        // Player properties type spawned for each player.
        TPlayerProperties
    > : JUNetcodeMatchManagerBase
    where TManager : JUNetcodeMatchManagerBase<
        TManager,
        TMatchSettings,
        TPlayerProperties
    >
    where TMatchSettings : MatchSettingsBase
    where TPlayerProperties : JUPlayerPropertiesBase<TManager, TPlayerProperties>
    {
        private static TManager _instance;

        private Dictionary<ulong, TPlayerProperties> _playerProperties;

        private NetworkList<NetworkBehaviourReference> _netPlayers;

        private event UnityAction<TPlayerProperties> _playerSpawnedT;
        private event UnityAction<TPlayerProperties> _playerLeftT;

        private event UnityAction<JUPlayerPropertiesBase> _playerSpawned;
        private event UnityAction<JUPlayerPropertiesBase> _playerLeft;

        private event UnityAction<(JUPlayerPropertiesBase player, IHealth.DamageResultInfo damageInfo)> _playerTakeDamage;
        private event UnityAction<JUPlayerPropertiesBase> _playerDie;

        private event UnityAction<JUPlayerPropertiesBase> _playerRespawn;
        private event UnityAction<TPlayerProperties> _playerRespawnT;

        /// <summary>
        /// Settings used when no match was configured before the scene loaded. Only used for debugging.
        /// </summary>
        [SerializeField]
        protected TMatchSettings _debugMatchSettings;

        /// <summary>
        /// Settings of the match to start. Set it before the scene with the manager loads.
        /// </summary>
        public static TMatchSettings StartMatchSettings { get; set; }

        /// <summary>
        /// Type of the match, return match type's name.
        /// </summary>
        public static string MatchType
        {
            get => typeof(TManager).Name;
        }

        /// <summary>
        /// Active manager of type <typeparamref name="TManager"/>.
        /// </summary>
        public static TManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindAnyObjectByType<TManager>(FindObjectsInactive.Include);
                }

                return _instance;
            }
        }

        /// <summary>
        /// Whether services are ready and no session is active or being joined.
        /// </summary>
        public static bool CanCreateOrJoinMatch
        {
            get
            {
                if (IsConnectedAndAuthenticated == false)
                {
                    return false;
                }

                if (PendingRoomOperation != null || (Instance != null && CurrentRoom != null))
                {
                    return false;
                }

                return true;
            }
        }

        /// <summary>
        /// Local player properties casted to <typeparamref name="TPlayerProperties"/>.
        /// </summary>
        public TPlayerProperties PlayerProperties
        {
            get => (TPlayerProperties)RawLocalPlayer;
        }

        /// <summary>
        /// Players spawned in the match.
        /// </summary>
        public IEnumerable<TPlayerProperties> Players
        {
            get => _playerProperties.Values;
        }

        /// <inheritdoc/>
        public override int PlayersCount
        {
            get => _netPlayers.Count;
        }

        /// <inheritdoc/>
        public override MatchSettingsBase RawMatchSettings
        {
            get => StartMatchSettings;
        }

        protected JUNetcodeMatchManagerBase()
        {
            _playerProperties = new();
            _netPlayers = new(null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        }

        /// <inheritdoc/>
        /// <exception cref="SessionException">Unity Services is not initialized, authentication is missing, or <see cref="StartMatchSettings"/> was not set.</exception>
        protected override async void Awake()
        {
            base.Awake();

            if (_instance == null)
            {
                _instance = (TManager)this;
            }
            else if (_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _playerRespawnT += player =>
            {
                _playerRespawn?.Invoke(player);
            };

            ExitingPlayMode += () =>
            {
                StartMatchSettings = null;
            };

            JUPlayerPropertiesBase<TManager, TPlayerProperties>.SubscribeOnPlayerSpawned(OnPlayerPropertiesSpawned);
            JUPlayerPropertiesBase<TManager, TPlayerProperties>.SubscribeOnPlayerDespawned(OnPlayerPropertiesDespawned);

#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (StartMatchSettings == null)
            {
                await DebugStartMatch();
                return;
            }
#endif
            // Game start
            if (StartMatchSettings != null)
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    throw new SessionException(
                        message: $"{nameof(AuthenticationService)} must be signed in before starting the match.",
                        error: SessionError.NotAuthorized,
                        innerException: null
                     );
                }

                if (AuthenticationService.Instance.IsSignedIn == false)
                {
                    throw new SessionException(
                        message: $"{nameof(AuthenticationService)} must be signed in before starting the match.",
                        error: SessionError.NotAuthorized,
                        innerException: null
                    );
                }

                await CreateMatch(StartMatchSettings);
            }
            else
            {
                throw new SessionException(
                    message: $"The multiplayer game started but the {nameof(TManager)}.{nameof(StartMatchSettings)} was not set. The match cannot proceed without it.",
                    error: SessionError.InvalidParameter,
                    innerException: null
                );
            }
        }

        protected override void OnApplicationQuit()
        {
            base.OnApplicationQuit();
            if (CurrentRoom != null)
            {
                _ = LeaveCurrentRoom();
                return;
            }
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (_instance == this)
            {
                _ = LeaveCurrentRoom();
            }
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            JUPlayerPropertiesBase<TManager, TPlayerProperties>.UnsubscribeOnPlayerSpawned(OnPlayerPropertiesSpawned);
            JUPlayerPropertiesBase<TManager, TPlayerProperties>.UnsubscribeOnPlayerDespawned(OnPlayerPropertiesDespawned);
        }

        /// <summary>
        /// Subscribes to the event raised when a player spawns.
        /// </summary>
        public void SubscribeOnPlayerSpawned(UnityAction<TPlayerProperties> callback)
        {
            _playerSpawnedT += callback;
        }

        /// <inheritdoc/>
        public override void SubscribeOnPlayerSpawned(UnityAction<JUPlayerPropertiesBase> callback)
        {
            _playerSpawned += callback;
        }

        /// <summary>
        /// Unsubscribes from the event raised when a player spawns.
        /// </summary>
        public virtual void UnsubscribeOnPlayerSpawned(UnityAction<TPlayerProperties> callback)
        {
            _playerSpawnedT -= callback;
        }

        /// <inheritdoc/>
        public override void UnsubscribeOnPlayerSpawned(UnityAction<JUPlayerPropertiesBase> callback)
        {
            _playerSpawned -= callback;
        }

        /// <summary>
        /// Subscribes to the event raised when a player leaves.
        /// </summary>
        public void SubscribeOnPlayerLeft(UnityAction<TPlayerProperties> callback)
        {
            _playerLeftT += callback;
        }

        /// <inheritdoc/>
        public override void SubscribeOnPlayerLeft(UnityAction<JUPlayerPropertiesBase> callback)
        {
            _playerLeft += callback;
        }

        /// <summary>
        /// Unsubscribes from the event raised when a player leaves.
        /// </summary>
        public virtual void UnsubscribeOnPlayerLeft(UnityAction<TPlayerProperties> callback)
        {
            _playerLeftT -= callback;
        }

        /// <inheritdoc/>
        public override void UnsubscribeOnPlayerLeft(UnityAction<JUPlayerPropertiesBase> callback)
        {
            _playerLeft -= callback;
        }

        /// <inheritdoc/>
        public override void SubscribeOnPlayerTakeDamage(UnityAction<(JUPlayerPropertiesBase player, IHealth.DamageResultInfo damageInfo)> callback)
        {
            _playerTakeDamage += callback;
        }

        /// <inheritdoc/>
        public override void UnsubscribeOnPlayerTakeDamage(UnityAction<(JUPlayerPropertiesBase player, IHealth.DamageResultInfo damageInfo)> callback)
        {
            _playerTakeDamage -= callback;
        }

        /// <inheritdoc/>
        public override void SubscribeOnPlayerDie(UnityAction<JUPlayerPropertiesBase> callback)
        {
            _playerDie += callback;
        }

        /// <inheritdoc/>
        public override void UnsubscribeOnPlayerDie(UnityAction<JUPlayerPropertiesBase> callback)
        {
            _playerDie -= callback;
        }

        /// <inheritdoc/>
        public override void SubscribeOnPlayerRespawn(UnityAction<JUPlayerPropertiesBase> callback)
        {
            _playerRespawn += callback;
        }

        /// <inheritdoc/>
        public override void UnsubscribeOnPlayerRespawn(UnityAction<JUPlayerPropertiesBase> callback)
        {
            _playerRespawn -= callback;
        }

        /// <summary>
        /// Subscribes to the event raised when a player respawns.
        /// </summary>
        /// <param name="callback"></param>
        public void SubscribeOnPlayerRespawn(UnityAction<TPlayerProperties> callback)
        {
            _playerRespawnT += callback;
        }

        /// <summary>
        /// Unsubscribes from the event raised when a player respawns.
        /// </summary>
        /// <param name="callback"></param>
        public void UnsubscribeOnPlayerRespawn(UnityAction<TPlayerProperties> callback)
        {
            _playerRespawnT -= callback;
        }

        /// <summary>
        /// Join on a room (if not already joined) and starts a match.
        /// </summary>
        /// <param name="matchSettings">Settings of the match to start.</param>
        protected virtual async Task CreateMatch(TMatchSettings matchSettings)
        {
            ThrowIfMatchSettingsInvalid(matchSettings);

            await Configure();

            Task<Exception> pendingRoomOperation = PendingRoomOperation;
            if (pendingRoomOperation != null)
            {
                Exception error = await pendingRoomOperation;
                if (error != null)
                {
                    throw new InvalidOperationException("The pending room operation failed before the match could start.", error);
                }

                if (this == null || isActiveAndEnabled == false)
                {
                    return;
                }

                if (CurrentRoom == null)
                {
                    throw new InvalidOperationException("The room is no longer available after the pending room operation completed.");
                }
            }

            if (CurrentRoom == null && MultiplayerService.Instance.Sessions.Count > 0)
            {
                // Attempt to reuse an existing session if available.
                foreach (ISession session in MultiplayerService.Instance.Sessions.Values)
                {
                    Debug.Log($"Reusing existing session with ID: {session.Id}");
                    CurrentRoom = session;
                    break;
                }
            }

            if (CurrentRoom == null)
            {
                await CreateOrJoinRoom(matchSettings, anonymousRoom: false);
            }
            else
            {
                if (GetIsAnonymousRoom(CurrentRoom) == false)
                {
                    string requestedRoomName = ValidateRoomName(matchSettings.RoomName);
                    if (requestedRoomName != CurrentRoom.Id && requestedRoomName != CurrentRoom.Name)
                    {
                        throw new LobbyServiceException(LobbyExceptionReason.LobbyConflict, $"The current room {CurrentRoom.Id} has a different room name than {typeof(TMatchSettings).Name}.{nameof(StartMatchSettings.RoomName)}.");
                    }
                }
                AssertSession(CurrentRoom, matchSettings.MapName, matchSettings.StartScene, MatchType, GetIsAnonymousRoom(CurrentRoom), matchSettings.MatchMaxPlayers);
            }

            await SpawnLocalPlayer(matchSettings);
        }

        /// <summary>
        /// Creates or joins a room for the current <see cref="StartMatchSettings"/>.
        /// For anonymous rooms (that are not listed in the room list), they do not use a password or room name. Are nice for random matches.
        /// </summary>
        /// <param name="anonymousRoom">If true, the player will join or create a anonymous room based on this manager's type and <see cref="StartMatchSettings"/>.</param>
        /// <exception cref="LobbyServiceException">Unity Services is unavailable or a room is already joined.</exception>
        /// <exception cref="InvalidOperationException"><see cref="NetworkManager"/> is not present in the scene.</exception>
        /// <exception cref="TimeoutException">Room search does not become available within the timeout.</exception>
        /// <exception cref="ArgumentException">The match settings are missing or invalid.</exception>
        public static Task<ISession> CreateOrJoinRoom(bool anonymousRoom)
        {
            return CreateOrJoinRoom(StartMatchSettings, anonymousRoom);
        }

        private async static Task<ISession> CreateOrJoinRoom(TMatchSettings matchSettings, bool anonymousRoom)
        {
            if (PendingRoomOperation != null)
            {
                throw new LobbyServiceException(LobbyExceptionReason.AlreadySubscribedToLobby, "A room operation is already in progress.");
            }

            TaskCompletionSource<Exception> completion = new TaskCompletionSource<Exception>();
            PendingRoomOperation = completion.Task;
            Exception error = null;
            try
            {
                if (IsConnectedAndAuthenticated == false)
                {
                    throw new LobbyServiceException(LobbyExceptionReason.NetworkError, "Not connected and authenticated.");
                }

                ThrowIfAlreadyOnRoom();
                ThrowIfMatchSettingsInvalid(matchSettings);
                ThrowIfNetworkManagerMissing();
                if (anonymousRoom == true)
                {
                    matchSettings.RoomPassword = null;
                }
                await Configure();

                while (IsConnecting)
                {
                    await Task.Delay(100);
                }

                ISessionInfo sessionInfo = null;
                if (anonymousRoom)
                {
                    const int pageSize = 50;
                    int page = 0;
                    while (sessionInfo == null)
                    {
                        await WaitForRoomSearch();
                        List<ISessionInfo> sessionsFound = (await FindRooms(
                            page: page,
                            pageSize: pageSize,
                            roomNameFilter: null,
                            excludeFullRooms: true,
                            passwordFilter: PasswordFilter.WithoutPassword,
                            anonymousRoomsFilter: AnonymousRoomsFilter.OnlyAnonymous,
                            mapFilter: matchSettings.MapName?.Trim(),
                            matchType: MatchType,
                            lockedFilter: LockedFilter.OnlyUnlocked
                        )).ToList();

                        foreach (ISessionInfo foundSession in sessionsFound)
                        {
                            if (SessionMatches(foundSession.Properties, foundSession.MaxPlayers, matchSettings.MapName, matchSettings.StartScene, MatchType, true, matchSettings.MatchMaxPlayers))
                            {
                                sessionInfo = foundSession;
                                break;
                            }
                        }

                        if (sessionsFound.Count < pageSize)
                        {
                            break;
                        }

                        page++;
                    }
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(matchSettings.RoomName))
                    {
                        throw new ArgumentException("Room name cannot be null or empty for non-anonymous rooms.");
                    }

                    await WaitForRoomSearch();
                    IEnumerable<ISessionInfo> sessionsFound = await FindRooms(
                        page: 0,
                        pageSize: 1, // Only need the first room,
                        roomNameFilter: matchSettings.RoomName,
                        passwordFilter: PasswordFilter.None,
                        anonymousRoomsFilter: AnonymousRoomsFilter.ExcludeAnonymous,
                        excludeFullRooms: false,
                        mapFilter: string.Empty,
                        matchType: string.Empty,
                        lockedFilter: LockedFilter.None
                    );

                    if (sessionsFound.Any())
                    {
                        sessionInfo = sessionsFound.First();
                    }
                }

                // A room was found, check if is valid.
                if (IsValid(sessionInfo) == true)
                {
                    if (anonymousRoom)
                    {
                        matchSettings.RoomName = sessionInfo.Id;
                    }
                    else
                    {
                        // This can be triggered only for non-anonymous rooms when a room is found but is already full.
                        // For anonymous rooms, this will be not triggered because the room found is already with available slots.
                        if (sessionInfo.AvailableSlots == 0)
                        {
                            throw new LobbyServiceException(LobbyExceptionReason.LobbyFull, $"The room {sessionInfo.Id} is full. Create another one with a different name or create an anonymous room (this one does not require a name).");
                        }

                        AssertSession(
                            session: sessionInfo,
                            mapName: matchSettings.MapName,
                            startScene: matchSettings.StartScene,
                            matchType: MatchType,
                            isAnonymousRoom: anonymousRoom,
                            maxPlayers: matchSettings.MatchMaxPlayers
                        );

                        if (sessionInfo.IsLocked == true)
                        {
                            throw new LobbyServiceException(LobbyExceptionReason.LobbyLocked, $"The room {sessionInfo.Id} exist, but can't join because it is locked.");
                        }

                        // Password is not used.
                        matchSettings.RoomPassword = matchSettings.RoomPassword?.Trim();
                        if (sessionInfo.HasPassword == false)
                        {
                            matchSettings.RoomPassword = string.Empty;
                        }

                        if (sessionInfo.HasPassword == true && (string.IsNullOrEmpty(matchSettings.RoomPassword) ||
                        matchSettings.RoomPassword.Length < MinRoomPasswordLength || matchSettings.RoomPassword.Length > MaxRoomPasswordLength))
                        {
                            throw new LobbyServiceException(LobbyExceptionReason.IncorrectPassword, $"The room {sessionInfo.Name} requires a password between {MinRoomPasswordLength} and {MaxRoomPasswordLength} characters.");
                        }
                    }
                }
                // No existing room found, create a new anonymous room.
                if (anonymousRoom == true && IsValid(sessionInfo) == false)
                {
                    matchSettings.RoomName = $"Anonymous_{Guid.NewGuid()}";
                }

                // Validate to create a new (non-anonymous) room.
                if (anonymousRoom == false && IsValid(sessionInfo) == false)
                {
                    if (string.IsNullOrEmpty(matchSettings.RoomName))
                    {
                        throw new ArgumentException("Room name cannot be null or empty for non-anonymous rooms when creating a new room.");
                    }
                }
                if (anonymousRoom == false && sessionInfo != null)
                {
                    matchSettings.RoomName = sessionInfo.Id;
                }

                ISession session = await CreateOrJoinRoom(
                    roomName: matchSettings.RoomName,
                    maxPlayers: matchSettings.MatchMaxPlayers,
                    roomPassword: matchSettings.RoomPassword,
                    mapName: matchSettings.MapName,
                    startScene: matchSettings.StartScene,
                    matchType: MatchType,
                    isAnonymousRoom: anonymousRoom
                );

                return session;
            }
            catch (Exception exception)
            {
                error = exception;
                throw;
            }
            finally
            {
                PendingRoomOperation = null;
                completion.SetResult(error);
            }
        }

        private static async Task WaitForRoomSearch()
        {
            float startTime = Time.realtimeSinceStartup;
            while (CanSearchRooms == false)
            {
                if (Time.realtimeSinceStartup - startTime >= 5f)
                {
                    throw new TimeoutException("Timeout while waiting to be able to find rooms.");
                }

                await Task.Delay(100);
            }
        }

        private void OnPlayerSpawned(TPlayerProperties playerProperties)
        {
            if (IsOwner == true)
            {
                _netPlayers.Add(playerProperties);
            }

            _playerProperties[playerProperties.NetworkObjectId] = playerProperties;

            if (playerProperties.gameObject.TryGetComponent(out IHealth health))
            {
                health.OnDamaged += (damageInfo) =>
                {
                    _playerTakeDamage?.Invoke((playerProperties, damageInfo));
                };

                health.OnDeath += () =>
                {
                    LocalPlayerEnableRespawnTimer = Respawn.RespawnTime;
                    LocalPlayerRespawnTimer = Respawn.RespawnTime;
                    LocalPlayerRespawnTriggered = false;
                    _playerDie?.Invoke(playerProperties);
                };

                // Respawn.
                health.OnResetHealth += () =>
                {
                    NetworkTransform playerNetTransform = playerProperties.gameObject.GetComponent<NetworkTransform>();
                    Debug.Assert(playerNetTransform != null, $"Player {name} {nameof(NetworkTransform)} component is missing.");
                    (Vector3 position, Quaternion rotation) spawn = playerProperties.Spawn;

                    if (playerProperties.IsOwner == true)
                    {
                        // Reset the physics pose before committing the teleport to NetworkTransform.
                        if (playerProperties.TryGetComponent(out Rigidbody playerRigidbody))
                        {
                            playerRigidbody.position = spawn.position;
                            playerRigidbody.rotation = spawn.rotation;
                            playerRigidbody.linearVelocity = Vector3.zero;
                            playerRigidbody.angularVelocity = Vector3.zero;
                        }

                        playerNetTransform.SetState(
                            posIn: spawn.position,
                            rotIn: spawn.rotation,
                            teleportDisabled: false
                        );
                    }

                    _playerRespawnT?.Invoke(playerProperties);
                };
            }

            _playerSpawnedT?.Invoke(playerProperties);
            _playerSpawned?.Invoke(playerProperties);
        }

        private void OnPlayerLeft(TPlayerProperties playerProperties)
        {
            // The list is unusable once the manager itself is despawned (e.g. on shutdown).
            if (IsSpawned == true && IsOwner == true)
            {
                _netPlayers.Remove(playerProperties);
            }

            _playerProperties.Remove(playerProperties.NetworkObjectId);

            _playerLeftT?.Invoke(playerProperties);
            _playerLeft?.Invoke(playerProperties);
        }

        private void OnPlayerPropertiesSpawned(TPlayerProperties playerProperties)
        {
            IEnumerator WaitForSpawn()
            {
                yield return new WaitUntil(() => IsSpawned == true && playerProperties.IsSpawned == true);
                OnPlayerSpawned(playerProperties);
            }

            StartCoroutine(WaitForSpawn());
        }

        private void OnPlayerPropertiesDespawned(TPlayerProperties playerProperties)
        {
            OnPlayerLeft(playerProperties);
        }

        private async Task SpawnLocalPlayer(TMatchSettings matchSettings)
        {
            ThrowIfNetworkManagerMissing();
            ThrowIfNotInRoom();

            NetworkManager networkManager = NetworkManager.Singleton;
            NetworkObject playerPrefab = matchSettings.PlayerPrefab;

            // Use default player prefab is none is specified in the match settings.
            if (playerPrefab == null && _debugMatchSettings != null)
            {
                playerPrefab = _debugMatchSettings.PlayerPrefab;
            }

            if (playerPrefab == null)
            {
                throw new InvalidOperationException($"A player prefab with a {nameof(NetworkObject)} component must be assigned in the {nameof(StartMatchSettings)}.");
            }

            if (playerPrefab.TryGetComponent(out TPlayerProperties _) == false)
            {
                throw new InvalidOperationException($"A player prefab with a {typeof(TPlayerProperties).Name} component must be assigned in the {nameof(StartMatchSettings)}.");
            }

            float startTime = Time.realtimeSinceStartup;
            float timeout = Mathf.Max(30f, networkManager.NetworkConfig.ClientConnectionBufferTimeout + networkManager.NetworkConfig.LoadSceneTimeOut);
            while (true)
            {
                if (this == null || networkManager == null || CurrentRoom == null)
                {
                    throw new InvalidOperationException("The match ended before the local player could be spawned.");
                }

                if (networkManager.IsConnectedClient && IsSpawned == true)
                {
                    break;
                }

                if (Time.realtimeSinceStartup - startTime >= timeout)
                {
                    throw new TimeoutException("Timed out waiting for the network connection and match manager before spawning the local player.");
                }

                await Task.Delay(100);
            }

            if (networkManager.LocalClient.PlayerObject != null)
            {
                throw new InvalidOperationException("The local client already has a player object; the selected player prefab was not spawned.");
            }

            uint playerPrefabId = playerPrefab.PrefabIdHash;
            NetworkPrefabs prefabs = networkManager.NetworkConfig.Prefabs;
            if (prefabs.NetworkPrefabOverrideLinks.ContainsKey(playerPrefabId) == false &&
                prefabs.OverrideToNetworkPrefab.TryGetValue(playerPrefabId, out uint sourcePrefabId))
            {
                playerPrefabId = sourcePrefabId;
            }

            if (prefabs.NetworkPrefabOverrideLinks.ContainsKey(playerPrefabId) == false)
            {
                throw new InvalidOperationException($"Player prefab {playerPrefab.name} is not registered with the network manager.");
            }

            ServerSpawnPlayerRpc(playerPrefabId);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ServerSpawnPlayerRpc(uint playerPrefabId, RpcParams rpcParams = default)
        {
            NetworkManager networkManager = NetworkManager.Singleton;
            ulong clientOwner = rpcParams.Receive.SenderClientId;

            if (networkManager.ConnectedClients.TryGetValue(clientOwner, out NetworkClient client) == false)
            {
                Debug.LogWarning($"Cannot spawn a player for disconnected client {clientOwner}.");
                return;
            }

            if (client.PlayerObject != null)
            {
                return;
            }

            if (networkManager.NetworkConfig.Prefabs.NetworkPrefabOverrideLinks.TryGetValue(playerPrefabId, out NetworkPrefab registration) == false)
            {
                Debug.LogError($"Client {clientOwner} requested unregistered player prefab {playerPrefabId}.");
                return;
            }

            GameObject prefab = registration.Override == NetworkPrefabOverride.None
                ? registration.Prefab
                : registration.SourcePrefabToOverride;
            GameObject spawnedPrefab = registration.Override != NetworkPrefabOverride.None && networkManager.IsClient
                ? registration.OverridingTargetPrefab
                : prefab;
            if (prefab == null || prefab.TryGetComponent(out NetworkObject playerPrefab) == false ||
                prefab.TryGetComponent(out TPlayerProperties _) == false ||
                spawnedPrefab == null || spawnedPrefab.TryGetComponent(out TPlayerProperties _) == false)
            {
                Debug.LogError($"Client {clientOwner} requested player prefab {playerPrefabId} that is unavailable or incompatible with {typeof(TManager).Name}.");
                return;
            }

            (Vector3 position, Quaternion rotation) spawn = GenerateSpawnPosition(clientOwner);
            NetworkObject player = networkManager.SpawnManager.InstantiateAndSpawn(
                networkPrefab: playerPrefab,
                position: spawn.position,
                rotation: spawn.rotation,
                ownerClientId: clientOwner,
                isPlayerObject: true
            );
            if (player == null)
            {
                Debug.LogError($"Failed to spawn player prefab {playerPrefabId} for client {clientOwner}.");
            }
        }

        private async Task DebugStartMatch()
        {
            if (_debugMatchSettings == null || _debugMatchSettings.PlayerPrefab == null)
            {
                Debug.LogError("Debug match settings require a player prefab.");
                return;
            }

            if (CurrentRoom != null)
            {
                Debug.LogWarning("A match is already in progress.");
                return;
            }

            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                // A unique profile gives each running instance its own anonymous player ID,
                // otherwise instances on the same machine share the cached identity.
                InitializationOptions options = new InitializationOptions().SetProfile(Guid.NewGuid().ToString("N").Substring(0, 30));
                await UnityServices.InitializeAsync(options);
                DebugMatchLog("Unity Services initialized.");
            }

            if (AuthenticationService.Instance.IsSignedIn == false)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
                DebugMatchLog("Signed in anonymously.");
            }

            _debugMatchSettings.RoomName = $"DEBUG_ROOM_{Guid.NewGuid().ToString("N").Substring(0, 8)}";
            _debugMatchSettings.PlayerName = $"Anonymous_{Guid.NewGuid().ToString("N").Substring(0, 4)}";
            _debugMatchSettings.MapName = $"DEBUG {gameObject.scene.buildIndex}";
            _debugMatchSettings.StartScene = gameObject.scene.name;

            StartMatchSettings = _debugMatchSettings;
            await CreateMatch(StartMatchSettings);
        }

        private static void DebugMatchLog(string message)
        {
            Debug.Log($"[DebugMatch] {message}");
        }

        protected static void ThrowIfMatchSettingsInvalid()
        {
            ThrowIfMatchSettingsInvalid(StartMatchSettings);
        }

        protected static void ThrowIfMatchSettingsInvalid(TMatchSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings), "Match settings are missing.");
            }

            if (string.IsNullOrWhiteSpace(settings.PlayerName))
            {
                throw new ArgumentException("Player name cannot be empty.", nameof(settings));
            }

            if (System.Text.Encoding.UTF8.GetByteCount(settings.PlayerName) > FixedString64Bytes.UTF8MaxLengthInBytes)
            {
                throw new ArgumentException($"Player name cannot exceed {FixedString64Bytes.UTF8MaxLengthInBytes} UTF-8 bytes.", nameof(settings));
            }

            if (settings.MatchMaxPlayers <= 0)
            {
                throw new ArgumentException("The maximum player count must be greater than zero.", nameof(settings));
            }
        }

        /// <summary>
        /// Rejects a new room operation while a room is already active.
        /// </summary>
        public static void ThrowIfAlreadyOnRoom()
        {
            if (CurrentRoom != null)
            {
                throw new InvalidOperationException("Already in a room.");
            }
        }
    }
}
