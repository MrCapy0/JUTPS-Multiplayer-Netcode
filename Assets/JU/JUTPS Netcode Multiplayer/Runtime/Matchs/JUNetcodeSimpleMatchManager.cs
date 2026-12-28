using Unity.Netcode;
using UnityEngine;

namespace JU.TPS.Netcode
{
    /// <summary>
    /// Simplest match manager: creates or joins a session with a player limit and no extra rules.
    /// </summary>
    public class JUNetcodeSimpleMatchManager : JUNetcodeMatchManagerBase<
        // This manager.
        JUNetcodeSimpleMatchManager,
        // Settings of the match.
        JUNetcodeSimpleMatchManager.MatchSettings,
        // Player properties of this manager.
        JUNetcodeSimpleMatchPlayerProperties
    >
    {
        /// <summary>
        /// Settings of the match.
        /// </summary>
        [System.Serializable]
        public class MatchSettings : MatchSettingsBase
        {
            private string _mapName;
            private string _startScene;
            private NetworkObject _playerPrefab;

            [Space]
            [SerializeField]
            [Tooltip("Maximum number of players allowed in the match.")]
            private int _maxPlayers;

            [SerializeField]
            [Tooltip("Debug player prefab used when no player prefab is assigned.")]
            private NetworkObject _debugPlayerPrefab;

            /// <inheritdoc/>
            public override string MapName
            {
                get => _mapName;
                internal set => _mapName = value;
            }

            /// <inheritdoc/>
            public override string StartScene
            {
                get => _startScene;
                internal set => _startScene = value;
            }

            /// <inheritdoc/>
            public override int MatchMaxPlayers
            {
                get => _maxPlayers;
            }

            /// <inheritdoc/>
            public override NetworkObject PlayerPrefab
            {
                get => _playerPrefab ?? _debugPlayerPrefab;
            }

            /// <param name="sessionName">Name of the session.</param>
            /// <param name="playerName">Name of the local player.</param>
            /// <param name="maxPlayers">Initial value of <see cref="_maxPlayers"/>.</param>
            /// <param name="playerPrefab">Initial value of <see cref="PlayerPrefab"/>.</param>
            /// <param name="mapName">Initial value of <see cref="MapName"/>.</param>
            /// <param name="startScene">Initial value of <see cref="StartScene"/>.</param>
            public MatchSettings(string sessionName, string playerName, int maxPlayers, NetworkObject playerPrefab, string mapName = null, string startScene = null) :
            base(sessionName, playerName)
            {
                _maxPlayers = maxPlayers;
                _playerPrefab = playerPrefab;
                _mapName = mapName;
                _startScene = startScene;
            }
        }

        [SerializeField]
        [Tooltip("Mode used to start the match.")]
        private StartMatchModes _startMatchMode;

        /// <summary>
        /// Spawn locations available to players in this match.
        /// </summary>
        [Tooltip("Spawn locations available to players in this match.")]
        public Transform[] SpawnPoints;

        /// <inheritdoc/>
        public override StartMatchModes StartMatchMode
        {
            get => _startMatchMode;
        }

        protected override void Reset()
        {
            base.Reset();
            _debugMatchSettings = new MatchSettings(
                sessionName: "Debug Session Simple Match",
                playerName: "Player 1",
                maxPlayers: 4,
                playerPrefab: null,
                mapName: $"Debug {gameObject.scene.buildIndex}",
                startScene: gameObject.scene.name
            );
        }

        /// <inheritdoc/>
        /// <exception cref="System.Exception">No spawn points are configured, or the selected spawn point is null.</exception>
        internal override (Vector3 position, Quaternion rotation) GenerateSpawnPosition(ulong ownerClientId)
        {
            if (SpawnPoints == null || SpawnPoints.Length == 0)
            {
                throw new System.Exception($"Spawn points must be set on Match Manager {name}.");
            }

            System.Random random = new System.Random(GetClientSeed(ownerClientId));
            int spawnPointIndex = random.Next(SpawnPoints.Length);
            Transform spawnPoint = SpawnPoints[spawnPointIndex];
            if (spawnPoint == null)
            {
                throw new System.Exception($"Spawn point at index {spawnPointIndex} is null on Match Manager {name}.");
            }

            return (spawnPoint.position, spawnPoint.rotation);
        }
    }
}
