using System;
using System.Collections.Generic;
using System.Linq;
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
    >,
    ITeamAB<

        // Score data type for players.
        JUNetDeathMatchManager.PlayerScore,

        // Player properties type for this manager.
        JUNetDeathMatchPlayerProperties
    >
    {
        /// <summary>
        /// Score of a deathmatch player.
        /// </summary>
        public struct PlayerScore : ScoreData, INetworkSerializable, IEquatable<PlayerScore>
        {
            private int _score;

            /// <inheritdoc/>
            public int Score
            {
                get => _score;
                set => _score = value;
            }

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref _score);
            }

            public bool Equals(PlayerScore other)
            {
                return _score == other._score;
            }
        }

        /// <summary>
        /// Deathmatch match settings.
        /// </summary>
        [Serializable]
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

        // Server only. Kept by client id because players can spawn before being registered on the manager.
        private readonly Dictionary<ulong, ITeamAB.Teams> _clientTeams = new();

        // Kept apart from the players, so a team doesn't lose points when a player leaves.
        private readonly NetworkVariable<int> _netTeamAScore = new();
        private readonly NetworkVariable<int> _netTeamBScore = new();

        /// <inheritdoc/>
        public override StartMatchModes StartMatchMode
        {
            get => _startMatchMode;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
            }
        }

        /// <inheritdoc/>
        public ITeamAB.Teams GetTeam(JUNetDeathMatchPlayerProperties player)
        {
            return player.Team;
        }

        /// <inheritdoc/>
        public int GetScore(ITeamAB.Teams team)
        {
            return GetTeamScoreVariable(team).Value;
        }

        /// <inheritdoc/>
        public PlayerScore GetScore(JUNetDeathMatchPlayerProperties player)
        {
            return player.RawScore;
        }

        /// <inheritdoc/>
        public void GetSortedScores(ITeamAB.Teams team, List<(JUNetDeathMatchPlayerProperties player, PlayerScore score)> sortedScores)
        {
            sortedScores.Clear();

            foreach (JUNetDeathMatchPlayerProperties player in Players)
            {
                if (player.Team == team)
                {
                    sortedScores.Add((player, player.RawScore));
                }
            }

            sortedScores.Sort((a, b) => b.score.Score.CompareTo(a.score.Score));
        }

        /// <inheritdoc/>
        /// <exception cref="InvalidOperationException">Called outside the server.</exception>
        /// <exception cref="ArgumentException">The player is not a member of the team.</exception>
        public void SetScore(ITeamAB.Teams team, PlayerScore score, JUNetDeathMatchPlayerProperties player)
        {
            ThrowIfNotServer();

            if (player.Team != team)
            {
                throw new ArgumentException($"The player {player.PlayerName} is not a member of {team}.", nameof(team));
            }

            GetTeamScoreVariable(team).Value += score.Score - player.Score;
            player.RawScore = score;
        }

        /// <inheritdoc/>
        /// <exception cref="InvalidOperationException">Called outside the server.</exception>
        public void ResetScore()
        {
            ThrowIfNotServer();

            foreach (JUNetDeathMatchPlayerProperties player in Players)
            {
                player.RawScore = default;
            }

            _netTeamAScore.Value = 0;
            _netTeamBScore.Value = 0;
        }

        // Puts the client on the team with less players.
        internal ITeamAB.Teams GetTeam(ulong clientId)
        {
            if (_clientTeams.TryGetValue(clientId, out ITeamAB.Teams team))
            {
                return team;
            }

            int teamAPlayers = _clientTeams.Values.Count(assigned => assigned == ITeamAB.Teams.TeamA);
            team = teamAPlayers <= _clientTeams.Count - teamAPlayers
                ? ITeamAB.Teams.TeamA
                : ITeamAB.Teams.TeamB;

            _clientTeams.Add(clientId, team);
            return team;
        }

        private NetworkVariable<int> GetTeamScoreVariable(ITeamAB.Teams team)
        {
            return team == ITeamAB.Teams.TeamA ? _netTeamAScore : _netTeamBScore;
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
        /// <exception cref="Exception">No spawn points are configured, or the selected spawn point is null.</exception>
        internal override (Vector3 position, Quaternion rotation) GenerateSpawnPosition(ulong ownerClientId)
        {
            if (SpawnPoints == null || SpawnPoints.Length == 0)
            {
                throw new Exception($"Spawn points must be set on Match Manager {name}.");
            }

            System.Random random = new System.Random(GetClientSeed(ownerClientId));
            int spawnPointIndex = random.Next(SpawnPoints.Length);
            Transform spawnPoint = SpawnPoints[spawnPointIndex];
            if (spawnPoint == null)
            {
                throw new Exception($"Spawn point at index {spawnPointIndex} is null on Match Manager {name}.");
            }

            return (spawnPoint.position, spawnPoint.rotation);
        }

        private void OnClientDisconnected(ulong clientId)
        {
            //  This client is not in the team anymore.
            _clientTeams.Remove(clientId);
        }

        private void ThrowIfNotServer()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (IsServer == false)
            {
                throw new InvalidOperationException("Only the server can change the scores.");
            }
#endif
        }
    }
}
