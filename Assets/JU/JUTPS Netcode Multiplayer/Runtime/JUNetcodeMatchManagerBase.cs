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
using JUTPS;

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
        private JUCharacterController _characterController;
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

            _characterController = GetComponent<JUCharacterController>();

            if (_characterController != null)
            {
                _characterController.DisableAllMove = true;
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
            JUNetcodeMatchManagerBase.MatchStarted += OnMatchStarted;

            JUNetcodeMatchManagerBase matchManager = JUNetcodeMatchManagerBase.RawInstance;

            if (IsOwner)
            {
                _netPlayerName.Value = matchManager.RawMatchSettings.PlayerName;
            }

            PlayerName = _netPlayerName.Value.ToString();

            StartCoroutine(WaitForSpawned(() =>
            {
                _onPlayerSpawned?.Invoke(this);
            }));

            ApplyMatchControlState();
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            JUNetcodeMatchManagerBase.MatchStarted -= OnMatchStarted;
            base.OnNetworkDespawn();
            _onPlayerDespawned?.Invoke(this);
        }

        private void ApplyMatchControlState()
        {
            JUNetcodeMatchManagerBase matchManager = JUNetcodeMatchManagerBase.RawInstance;
            if (matchManager == null || _characterController == null || IsOwner == false)
            {
                return;
            }

            _characterController.DisableAllMove = matchManager.CurrentMatchState != JUNetcodeMatchManagerBase.MatchState.Started;
        }

        private void OnMatchStarted()
        {
            if (_characterController != null && IsOwner)
            {
                _characterController.DisableAllMove = false;
            }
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
    /// Non-generic base of every match manager. Handles the session lifecycle and exposes player events.
    /// </summary>
    public abstract class JUNetcodeMatchManagerBase : NetworkBehaviour
    {
        private readonly NetworkVariable<MatchState> _networkMatchState;

        /// <summary>
        /// The modes available for starting a match.
        /// </summary>
        public enum StartMatchModes
        {
            /// <summary>
            /// Starts the match when the first player has spawned.
            /// </summary>
            [Tooltip("Starts the match when the first player has spawned.")]
            WaitFirstPlayer,

            /// <summary>
            /// Waits for all configured player slots before spawning players and starting.
            /// </summary>
            [Tooltip("Waits for all configured player slots before spawning players and starting.")]
            WaitAllPlayers,

            /// <summary>
            /// Spawns players as they join, but keeps their controls disabled until match start.
            /// </summary>
            [Tooltip("Spawns players as they join, but keeps their controls disabled until match start.")]
            WaitAllPlayersToEnableControls
        }

        /// <summary>
        /// The possible states of a match.
        /// </summary>
        public enum MatchState
        {
            /// <summary>
            /// The match is waiting to start.
            /// </summary>
            Waiting,

            /// <summary>
            /// The match has started and is running.
            /// </summary>
            Started,

            /// <summary>
            /// The match has ended.
            /// </summary>
            Ended
        }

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
        private readonly static string _playerPropertyName = "playerName";

        private static ISession _currentRoom;

        [SerializeField]
        private RespawnSettings _respawnSettings;

        /// <summary>
        /// Raised when the local player is spawned in the match.
        /// </summary>
        public static event UnityAction LocalPlayerSpawned;

        /// <summary>
        /// Raised when the match starts.
        /// </summary>
        public static event UnityAction MatchStarted;

        /// <summary>
        /// Raised when the local player creates or joins a room.
        /// </summary>
        public static event UnityAction<ISession> JoinRoom;

        /// <summary>
        /// Raised when <see cref="CurrentRoom"/>, its session data or its state changes.
        /// </summary>
        public static event UnityAction RoomPlayersChanged;

        /// <summary>
        /// Raised when exiting playmode in the editor.
        /// </summary>
        public static event UnityAction ExitingPlayMode;

        protected JUNetcodeMatchManagerBase()
        {
            _networkMatchState = new NetworkVariable<MatchState>(
                MatchState.Waiting,
                NetworkVariableReadPermission.Everyone,
                NetworkVariableWritePermission.Server
            );
        }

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
        public static ISession CurrentRoom
        {
            get => _currentRoom;
            internal set
            {
                if (_currentRoom == value)
                {
                    return;
                }

                if (_currentRoom != null)
                {
                    _currentRoom.Changed -= OnRoomChanged;
                    _currentRoom.StateChanged -= OnRoomStateChanged;
                }

                _currentRoom = value;

                if (_currentRoom != null)
                {
                    _currentRoom.Changed += OnRoomChanged;
                    _currentRoom.StateChanged += OnRoomStateChanged;
                }
                OnRoomChanged();
            }
        }

        /// <summary>
        /// Local player properties.
        /// </summary>
        public JUPlayerPropertiesBase RawLocalPlayer { get; private set; }

        /// <summary>
        /// Player properties currently registered in the match.
        /// </summary>
        public virtual IEnumerable<JUPlayerPropertiesBase> RawPlayers
        {
            get => throw new NotImplementedException($"Missing implementation for {nameof(RawPlayers)} in {GetType().Name}");
        }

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
        /// Current state of the match.
        /// </summary>
        public MatchState CurrentMatchState
        {
            get => _networkMatchState.Value;
        }

        /// <summary>
        /// Respawn settings for the local player.
        /// </summary>
        public RespawnSettings Respawn
        {
            get => _respawnSettings;
            protected set => _respawnSettings = value;
        }

        /// <summary>
        /// The mode used to determine when the match should start.
        /// </summary>
        public virtual StartMatchModes StartMatchMode
        {
            get => StartMatchModes.WaitFirstPlayer;
        }

        /// <summary>
        /// Determines if the match can be started.
        /// </summary>
        public virtual bool CanStartMatch
        {
            get
            {
                if (CurrentMatchState != MatchState.Waiting || RawMatchSettings == null)
                {
                    return false;
                }

                if (StartMatchMode == StartMatchModes.WaitFirstPlayer)
                {
                    return PlayersCount > 0;
                }

                if (StartMatchMode == StartMatchModes.WaitAllPlayers ||
                    StartMatchMode == StartMatchModes.WaitAllPlayersToEnableControls)
                {
                    return PlayersCount >= RawMatchSettings.MatchMaxPlayers;
                }

                return false;
            }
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

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _networkMatchState.OnValueChanged += OnMatchStateChanged;
        }

        public override void OnNetworkDespawn()
        {
            _networkMatchState.OnValueChanged -= OnMatchStateChanged;
            base.OnNetworkDespawn();
        }

        private void OnMatchStateChanged(MatchState previousState, MatchState currentState)
        {
            if (previousState != MatchState.Started && currentState == MatchState.Started)
            {
                MatchStarted?.Invoke();
            }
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
                LocalPlayerSpawned?.Invoke();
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
            RoomPlayersChanged = null;
            MatchStarted = null;
            LocalPlayerSpawned = null;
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

        private static void OnRoomChanged()
        {
            RoomPlayersChanged?.Invoke();
        }

        private static void OnRoomStateChanged(SessionState state)
        {
            OnRoomChanged();
        }

        /// <summary>
        /// Return the name a player used to join the room, available before the player object is spawned.
        /// </summary>
        /// <param name="player">A player of <see cref="ISession.Players"/>.</param>
        /// <returns>The player name, or an empty string if unknown.</returns>
        public static string GetPlayerName(IReadOnlyPlayer player)
        {
            if (player?.Properties != null && player.Properties.TryGetValue(_playerPropertyName, out PlayerProperty nameProperty))
            {
                return nameProperty.Value ?? string.Empty;
            }

            return string.Empty;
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
        /// Reused sessions retain their original options and must have been joined with player mapping enabled.
        /// </summary>
        /// <param name="roomName">Name of the room. Invalid characters are replaced.</param>
        /// <param name="maxPlayers">Maximum number of players in the room.</param>
        /// <param name="matchType">The type of match for the room.</param>
        /// <param name="mapName">Name of the map for the room.</param>
        /// <param name="startScene">Name of the scene to start in the room.</param>
        /// <param name="roomPassword">Password for the room, if any.</param>
        /// <param name="isAnonymousRoom">Indicates will join on a non-listed room.</param>
        /// <param name="playerName">Name of the local player, shared with the room members.</param>
        /// <exception cref="LobbyServiceException">A room is already joined, its settings do not match, or the password is invalid.</exception>
        /// <exception cref="InvalidOperationException"><see cref="NetworkManager"/> is not present in the scene.</exception>
        protected async static Task<ISession> CreateOrJoinRoom(
            string roomName,
            int maxPlayers,
            string matchType,
            string mapName,
            string startScene,
            string roomPassword,
            bool isAnonymousRoom,
            string playerName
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
            }.WithRelayNetwork().WithPlayerMapping();

            if (string.IsNullOrWhiteSpace(playerName) == false)
            {
                sessionOptions.PlayerProperties[_playerPropertyName] = new(playerName, VisibilityPropertyOptions.Member);
            }

            string roomId = ValidateRoomId(roomName);

            // A previous attempt may have joined the session and failed afterwards (e.g. while starting the NetworkManager),
            // leaving the player as a member of it. Reuse it instead of joining again.
            if (MultiplayerService.Instance.Sessions.TryGetValue(roomId, out ISession existingSession))
            {
                Debug.LogWarning("Reusing a session with its original options. Player mapping must have been enabled when joining it.");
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
        /// Tries to start the match on the server when the configured player condition is met.
        /// </summary>
        protected virtual Task OnStartMatch()
        {
            if (IsServer == false || CanStartMatch == false)
            {
                return Task.CompletedTask;
            }

            _networkMatchState.Value = MatchState.Started;
            return Task.CompletedTask;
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
        /// Gets the client ID associated with the given player.
        /// </summary>
        /// <param name="player"></param>
        /// <returns></returns>
        public static ulong GetClientId(IReadOnlyPlayer player)
        {
            if (SessionPlayerMappingExtensions.TryGetClientId(player, out ulong clientId))
            {
                return clientId;
            }

            throw new InvalidOperationException($"Cannot get client ID for player {player.Id}; the session mapping is not available.");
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
}
