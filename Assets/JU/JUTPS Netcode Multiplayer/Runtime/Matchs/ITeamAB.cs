using System;
using System.Collections.Generic;
using Unity.Services.Multiplayer;

namespace JU.TPS.Netcode.Matchs
{
    /// <summary>
    /// Score of a player in a team match. Implement it to add mode specific values, like kills or deaths.
    /// </summary>
    public interface ScoreData
    {
        /// <summary>
        /// Points of the player, added to the score of its team.
        /// </summary>
        public int Score { get; set; }
    }

    /// <summary>
    /// Implemented by match managers where players are divided into two teams.
    /// The server owns the teams and scores, clients only read them.
    /// </summary>
    public interface ITeamAB
    {
        /// <summary>
        /// The teams of a match.
        /// </summary>
        public enum Teams
        {
            /// <summary>
            /// First team.
            /// </summary>
            TeamA,

            /// <summary>
            /// Second team.
            /// </summary>
            TeamB
        }

        /// <summary>
        /// Players currently registered in team A.
        /// </summary>
        public IEnumerable<JUPlayerPropertiesBase> TeamAPlayers { get; }

        /// <summary>
        /// Players currently registered in team B.
        /// </summary>
        public IEnumerable<JUPlayerPropertiesBase> TeamBPlayers { get; }

        /// <summary>Raised when a player's synchronized team changes.</summary>
        public event Action TeamsChanged;

        /// <summary>
        /// Return the team of a player.
        /// </summary>
        /// <param name="player">A player of this match.</param>
        public Teams GetTeam(JUPlayerPropertiesBase player);

        /// <summary>
        /// Return the team of a player.
        /// </summary>
        /// <param name="clientId">A client ID of a player in this match.</param>
        public Teams GetTeam(ulong clientId);

        /// <summary>
        /// Return the team of a player.
        /// </summary>
        /// <param name="player">A player of this match.</param>
        public Teams GetTeam(IReadOnlyPlayer player);

        /// <summary>
        /// Attempts to find the synchronized team of a session player.
        /// Returns false while the client mapping or player object is unavailable.
        /// </summary>
        public bool TryGetTeam(IReadOnlyPlayer player, out Teams team);
    }

    /// <summary>
    /// Implemented by match managers where players are divided into two teams.
    /// The server owns the teams and scores, clients only read them.
    /// </summary>
    /// <typeparam name="TScore">Score data kept for each player.</typeparam>
    /// <typeparam name="TPlayerProperties">Player properties type of the match.</typeparam>
    public interface ITeamAB<

        // Score data type for players.
        TScore,

        // Player properties type for this manager.
        TPlayerProperties
    > : ITeamAB
    where TScore : ScoreData
    where TPlayerProperties : JUPlayerPropertiesBase
    {
        /// <summary>
        /// Return the team of a player.
        /// </summary>
        /// <param name="player">A player of this match.</param>
        public Teams GetTeam(TPlayerProperties player);

        /// <summary>
        /// Return the total score of a team.
        /// </summary>
        /// <param name="team">The team to read.</param>
        public int GetScore(Teams team);

        /// <summary>
        /// Return the score of a player.
        /// </summary>
        /// <param name="player">A player of this match.</param>
        public TScore GetScore(TPlayerProperties player);

        /// <summary>
        /// Fill a list with the players of a team, from the highest to the lowest score.
        /// </summary>
        /// <param name="team">The team to read.</param>
        /// <param name="sortedScores">List that receives the result, it is cleared first.</param>
        public void GetSortedScores(Teams team, List<(TPlayerProperties player, TScore score)> sortedScores);

        /// <summary>
        /// Replace the score of a player, updating the total of its team. Server only.
        /// </summary>
        /// <param name="team">Team of the player.</param>
        /// <param name="score">New score of the player.</param>
        /// <param name="player">A player of <paramref name="team"/>.</param>
        public void SetScore(Teams team, TScore score, TPlayerProperties player);

        /// <summary>
        /// Clear the score of all players and teams. Server only.
        /// </summary>
        public void ResetScore();
    }
}