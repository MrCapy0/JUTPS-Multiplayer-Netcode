using JU.TPS.Netcode.Matchs;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.UI;

namespace JU.TPS.Netcode.UI
{
    /// <summary>
    /// Displays the name of a spawned player on the selected team.
    /// </summary>
    public class JU_UIListTeamPlayerItem : JU_UIListPlayerItemBase
    {
        private class TeamListObserver : MonoBehaviour
        {
            private JU_UIListTeamPlayerItem _template;
            private JUNetcodeMatchManagerBase _manager;
            private ITeamAB _teamMatch;

            public void Setup(JU_UIListTeamPlayerItem template)
            {
                _template = template;
                UpdateManager();
            }

            private void Update()
            {
                if (_template == null)
                {
                    Destroy(this);
                    return;
                }

                UpdateManager();
            }

            private void UpdateManager()
            {
                JUNetcodeMatchManagerBase manager = JUNetcodeMatchManagerBase.RawInstance;
                if (_manager == manager && (_teamMatch == null || manager != null))
                {
                    return;
                }

                Unsubscribe();
                _manager = manager;
                _teamMatch = manager as ITeamAB;
                if (_teamMatch != null)
                {
                    _teamMatch.TeamsChanged += Refresh;
                    _manager.SubscribeOnPlayerSpawned(OnPlayerChanged);
                    _manager.SubscribeOnPlayerLeft(OnPlayerChanged);
                }

                Refresh();
            }

            private void OnPlayerChanged(JUPlayerPropertiesBase player)
            {
                Refresh();
            }

            private void Refresh()
            {
                if (_template != null)
                {
                    _template.RefreshPlayerList();
                }
            }

            private void Unsubscribe()
            {
                if (_teamMatch != null)
                {
                    _teamMatch.TeamsChanged -= Refresh;
                    if (_manager != null)
                    {
                        _manager.UnsubscribeOnPlayerSpawned(OnPlayerChanged);
                        _manager.UnsubscribeOnPlayerLeft(OnPlayerChanged);
                    }
                }

                _teamMatch = null;
                _manager = null;
            }

            private void OnDestroy()
            {
                Unsubscribe();
            }
        }

        [Tooltip("Team whose players are displayed in this list.")]
        [SerializeField]
        private ITeamAB.Teams _team;

        [Tooltip("Text that displays the player name.")]
        [SerializeField]
        private Text _playerNameText;

        protected override void Start()
        {
            if (!IsListItem)
            {
                SubscribeRuleToShowPlayer(IsPlayerOnTeam);
            }

            base.Start();

            if (!IsListItem)
            {
                transform.parent.gameObject.AddComponent<TeamListObserver>().Setup(this);
            }
        }

        private bool IsPlayerOnTeam(IReadOnlyPlayer player)
        {
            if (JUNetcodeMatchManagerBase.RawInstance is not ITeamAB match)
            {
                return false;
            }

            return match.TryGetTeam(player, out ITeamAB.Teams team) && team == _team;
        }

        protected override void OnPlayerUpdated()
        {
            if (_playerNameText != null && Player != null)
            {
                _playerNameText.text = JUNetcodeMatchManagerBase.GetPlayerName(Player);
            }
        }
    }
}
