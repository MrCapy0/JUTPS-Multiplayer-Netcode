using Unity.Netcode;
using UnityEngine;

namespace JU.TPS.Netcode.Matchs
{
    /// <summary>
    /// Deathmatch match manager. Handles team-based deathmatch sessions.
    /// </summary>
    public class JUNetDeathMatchManager : JUNetcodeMatchManagerBase<

        // This manager.
        JUNetDeathMatchManager,
        // Settings of the match.
        JUNetDeathMatchManager.MatchSettings,
        // Player properties of this manager.
        JUNetDeathMatchPlayerProperties
    >
    {
        /// <summary>
        /// Deathmatch match settings.
        /// </summary>
        [System.Serializable]
        public class MatchSettings : MatchSettingsBase
        {
            private string _startScene;
            private string _mapName;
            private NetworkObject _playerPrefab;

            [SerializeField]
            private int _teamMaxPlayers;

            [SerializeField]
            private NetworkObject _debugPlayerPrefab;

            /// <summary>
            /// Maximum number of players per team in the session.
            /// </summary>
            public int TeamMaxPlayers
            {
                get => _teamMaxPlayers;
            }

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
                get => TeamMaxPlayers * 2;
            }

            /// <inheritdoc/>
            public override NetworkObject PlayerPrefab
            {
                get => _playerPrefab ?? _debugPlayerPrefab;
            }

            /// <summary>
            /// Creates the settings for a team deathmatch session.
            /// </summary>
            public MatchSettings(
                string sessionName,
                string playerName,
                int teamMaxPlayers,
                NetworkObject playerPrefab,
                string sessionPassword = null,
                string mapName = null,
                string startScene = null
            ) :
                base(sessionName, playerName, sessionPassword)
            {
                _teamMaxPlayers = teamMaxPlayers;
                _playerPrefab = playerPrefab;

                _mapName = mapName;
                _startScene = startScene;
            }
        }

        [Tooltip("The mode used to determine when the match should start.")]
        [SerializeField] private StartMatchModes _startMatchMode;

        /// <summary>
        /// Spawn locations available to players in this match.
        /// </summary>
        public Transform[] SpawnPoints;

        /// <inheritdoc/>
        public override StartMatchModes StartMatchMode
        {
            get => _startMatchMode;
        }

        protected override void Reset()
        {
            base.Reset();

            Debug.Assert(gameObject.scene != null, "The game object must be part of a valid scene. Cannot be a prefab.");

            _debugMatchSettings = new(
                sessionName: "DebugSession",
                playerName: "DebugPlayer",
                teamMaxPlayers: 2,
                playerPrefab: null,
                sessionPassword: null,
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
