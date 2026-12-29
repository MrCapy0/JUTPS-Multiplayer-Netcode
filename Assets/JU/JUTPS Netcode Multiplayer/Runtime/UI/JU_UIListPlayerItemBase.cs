using System.Collections.Generic;
using System.Linq;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace JU.TPS.Netcode.UI
{
    /// <summary>
    /// Base item of a list with the players of the current room.
    /// The item placed on the UI is a hidden template; it adds a manager to its parent that clones it for each player.
    /// </summary>
    public abstract class JU_UIListPlayerItemBase : MonoBehaviour
    {
        private class ListPlayersManager : MonoBehaviour
        {
            private JU_UIListPlayerItemBase _template;
            private readonly Dictionary<string, JU_UIListPlayerItemBase> _items;

            public ListPlayersManager()
            {
                _items = new();
            }

            public void Setup(JU_UIListPlayerItemBase template)
            {
                _template = template;
                JUNetcodeMatchManagerBase.RoomPlayersChanged += Refresh;
                Refresh();
            }

            private void OnDestroy()
            {
                JUNetcodeMatchManagerBase.RoomPlayersChanged -= Refresh;
            }

            private void Refresh()
            {
                ISession room = JUNetcodeMatchManagerBase.CurrentRoom;
                IReadOnlyList<IReadOnlyPlayer> players = null;

                if (room != null && room.State == SessionState.Connected)
                {
                    players = room.Players;
                }

                RemoveMissingPlayers(players);

                if (players != null)
                {
                    foreach (IReadOnlyPlayer player in players)
                    {
                        AddOrUpdatePlayer(player);
                    }
                }
            }

            private void AddOrUpdatePlayer(IReadOnlyPlayer player)
            {
                if (_items.TryGetValue(player.Id, out JU_UIListPlayerItemBase item))
                {
                    item.SetPlayer(player);
                    return;
                }

                item = Instantiate(_template, transform);
                item._isListItem = true;
                item.SetPlayer(player);
                item.gameObject.SetActive(true);
                _items.Add(player.Id, item);
            }

            private void RemoveMissingPlayers(IReadOnlyList<IReadOnlyPlayer> players)
            {
                foreach (string playerId in _items.Keys.ToArray())
                {
                    if (players != null && players.Any(player => player.Id == playerId))
                    {
                        continue;
                    }

                    JU_UIListPlayerItemBase item = _items[playerId];
                    _items.Remove(playerId);

                    if (item != null)
                    {
                        item.gameObject.SetActive(false);
                        Destroy(item.gameObject);
                    }
                }
            }
        }

        private bool _isListItem;

        /// <summary>Room player displayed by this item.</summary>
        public IReadOnlyPlayer Player { get; private set; }

        protected virtual void Start()
        {
            if (_isListItem)
            {
                return;
            }

            Debug.Assert(transform.parent, $"The {name} template must be a child of the list container.");

            gameObject.SetActive(false);
            transform.parent.gameObject.AddComponent<ListPlayersManager>().Setup(this);
        }

        private void SetPlayer(IReadOnlyPlayer player)
        {
            Player = player;
            OnPlayerUpdated();
        }

        /// <summary>
        /// Called when the item receives its player and whenever the room players change.
        /// </summary>
        protected abstract void OnPlayerUpdated();
    }
}
