using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.Events;

namespace JU.TPS.Netcode
{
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
        private Dictionary<ulong, uint> _pendingPlayerPrefabIds;

        private event UnityAction<TPlayerProperties> _playerSpawnedT;
        private event UnityAction<TPlayerProperties> _playerLeftT;

        private event UnityAction<JUPlayerPropertiesBase> _playerSpawned;
        private event UnityAction<JUPlayerPropertiesBase> _playerLeft;

        private event UnityAction<(JUPlayerPropertiesBase player, IHealth.DamageResultInfo damageInfo)> _playerTakeDamage;
        private event UnityAction<JUPlayerPropertiesBase> _playerDie;

        private event UnityAction<JUPlayerPropertiesBase> _playerRespawn;
        private event UnityAction<TPlayerProperties> _playerRespawnT;

        /// <summary>
        /// Settings used when no match was configured before the scene loaded. Instances using the same room name can join the same debug match.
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
        public override IEnumerable<JUPlayerPropertiesBase> RawPlayers
        {
            get => _playerProperties.Values;
        }

        /// <inheritdoc/>
        public override int PlayersCount
        {
            get => _playerProperties.Count;
        }

        /// <inheritdoc/>
        public override MatchSettingsBase RawMatchSettings
        {
            get => StartMatchSettings;
        }

        protected JUNetcodeMatchManagerBase()
        {
            _playerProperties = new();
            _pendingPlayerPrefabIds = new();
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
                    Debug.LogWarning($"Reusing existing session with ID: {session.Id}. Player mapping must have been enabled when joining it.");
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
                    isAnonymousRoom: anonymousRoom,
                    playerName: matchSettings.PlayerName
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

            if (IsServer)
            {
                _ = OnStartMatch();
            }
        }

        private void OnPlayerLeft(TPlayerProperties playerProperties)
        {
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

            if (StartMatchMode == StartMatchModes.WaitAllPlayers && CurrentMatchState == MatchState.Waiting)
            {
                _pendingPlayerPrefabIds[clientOwner] = playerPrefabId;

                foreach (ulong pendingClientId in _pendingPlayerPrefabIds.Keys.ToArray())
                {
                    if (networkManager.ConnectedClients.ContainsKey(pendingClientId) == false)
                    {
                        _pendingPlayerPrefabIds.Remove(pendingClientId);
                    }
                }

                if (_pendingPlayerPrefabIds.Count < RawMatchSettings.MatchMaxPlayers)
                {
                    return;
                }

                KeyValuePair<ulong, uint>[] pendingRequests = _pendingPlayerPrefabIds.ToArray();
                _pendingPlayerPrefabIds.Clear();

                foreach (KeyValuePair<ulong, uint> pendingRequest in pendingRequests)
                {
                    SpawnPlayerForClient(networkManager, pendingRequest.Key, pendingRequest.Value);
                }

                return;
            }

            SpawnPlayerForClient(networkManager, clientOwner, playerPrefabId);
        }

        private void SpawnPlayerForClient(NetworkManager networkManager, ulong clientOwner, uint playerPrefabId)
        {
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

            if (string.IsNullOrWhiteSpace(_debugMatchSettings.RoomName))
            {
                Debug.LogError("Debug match settings require a room name shared by the instances joining the match.");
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