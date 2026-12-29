using UnityEngine;
using UnityEngine.UI;

namespace JU.TPS.Netcode.UI
{
    /// <summary>
    /// Player list item that displays the player name.
    /// </summary>
    public class JU_UIListPlayerNameItem : JU_UIListPlayerItemBase
    {
        [Tooltip("Text that displays the player name.")]
        [SerializeField] private Text _playerNameText;

        /// <summary>
        /// Text that displays the player name. It is updated when assigned.
        /// </summary>
        public Text PlayerNameText
        {
            get => _playerNameText;
            set
            {
                _playerNameText = value;
                RefreshPlayerName();
            }
        }

        protected override void OnPlayerUpdated()
        {
            RefreshPlayerName();
        }

        private void RefreshPlayerName()
        {
            // Without a player there is no name to show, keep the text as it is.
            if (_playerNameText != null && Player != null)
            {
                _playerNameText.text = JUNetcodeMatchManagerBase.GetPlayerName(Player);
            }
        }
    }
}
