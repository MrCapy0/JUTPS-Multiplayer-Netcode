using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.UI;

namespace JU.TPS.Netcode.UI
{
    /// <summary>
    /// Displays how many players are in the current room.
    /// </summary>
    public class JU_UINetcodePlayersCounter : MonoBehaviour
    {
        // The inspector names use a division slash, a regular slash would create submenus on the dropdown.
        private enum CounterFormat
        {
            [InspectorName("0\u22150")] CurrentAndMax,
            [InspectorName("00\u221500")] CurrentAndMaxTwoDigits,
            [InspectorName("000\u2215000")] CurrentAndMaxThreeDigits,
            [InspectorName("0")] Current,
            [InspectorName("00")] CurrentTwoDigits,
            [InspectorName("000")] CurrentThreeDigits,
            // New options go at the end, the prefabs store the option by its index.
            [InspectorName("0 \u2215 0")] SpacedCurrentAndMax,
            [InspectorName("00 \u2215 00")] SpacedCurrentAndMaxTwoDigits,
            [InspectorName("000 \u2215 000")] SpacedCurrentAndMaxThreeDigits
        }

        [Tooltip("Text that displays the counter.")]
        [SerializeField] private Text _counterText;

        [Tooltip("How the counter is written. The first number is the players in the room, the second the room limit.")]
        [SerializeField] private CounterFormat _format;

        private void OnEnable()
        {
            JUNetcodeMatchManagerBase.RoomPlayersChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            JUNetcodeMatchManagerBase.RoomPlayersChanged -= Refresh;
        }

        private void Refresh()
        {
            if (_counterText == null)
            {
                return;
            }

            ISession room = JUNetcodeMatchManagerBase.CurrentRoom;
            bool isConnected = room != null && room.State == SessionState.Connected;

            int current = isConnected ? room.Players.Count : 0;
            int max = isConnected ? room.MaxPlayers : 0;

            _counterText.text = _format switch
            {
                CounterFormat.CurrentAndMaxTwoDigits => $"{current:00}/{max:00}",
                CounterFormat.CurrentAndMaxThreeDigits => $"{current:000}/{max:000}",
                CounterFormat.Current => $"{current}",
                CounterFormat.CurrentTwoDigits => $"{current:00}",
                CounterFormat.CurrentThreeDigits => $"{current:000}",
                CounterFormat.SpacedCurrentAndMax => $"{current} / {max}",
                CounterFormat.SpacedCurrentAndMaxTwoDigits => $"{current:00} / {max:00}",
                CounterFormat.SpacedCurrentAndMaxThreeDigits => $"{current:000} / {max:000}",
                _ => $"{current}/{max}"
            };
        }
    }
}
