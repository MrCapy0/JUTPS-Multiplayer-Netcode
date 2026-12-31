using Unity.Netcode;
using UnityEngine;

namespace JU.TPS.Netcode.Matchs
{
    /// <summary>
    /// Player properties for the <see cref="JUNetDeathMatchManager"/>.
    /// </summary>
    public class JUNetDeathMatchPlayerProperties : JUPlayerPropertiesBase<
        // The match manager for this player.
        JUNetDeathMatchManager,
        // This player's properties.
        JUNetDeathMatchPlayerProperties
    >
    {
        private readonly NetworkVariable<byte> _netTeam = new();
        private readonly NetworkVariable<JUNetDeathMatchManager.PlayerScore> _netScore = new();

        /// <summary>
        /// Team of this player, chosen by the server.
        /// </summary>
        public ITeamAB.Teams Team
        {
            get => (ITeamAB.Teams)_netTeam.Value;
        }

        /// <summary>
        /// Points of this player. Change it with <see cref="JUNetDeathMatchManager.SetScore"/>.
        /// </summary>
        public int Score
        {
            get => _netScore.Value.Score;
        }

        internal JUNetDeathMatchManager.PlayerScore RawScore
        {
            get => _netScore.Value;
            set => _netScore.Value = value;
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            _netTeam.OnValueChanged += OnTeamChanged;
            // Before the base call, which announces the spawned player.
            if (IsServer)
            {
                _netTeam.Value = (byte)MatchManager.GetOrAssignTeam(OwnerClientId);
            }

            base.OnNetworkSpawn();
        }

        public override void OnNetworkDespawn()
        {
            _netTeam.OnValueChanged -= OnTeamChanged;
            base.OnNetworkDespawn();
        }

        private void OnTeamChanged(byte previousTeam, byte newTeam)
        {
            MatchManager.NotifyTeamsChanged();
        }
    }
}