using System;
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

            public void Refresh()
            {
                ISession room = JUNetcodeMatchManagerBase.CurrentRoom;
                IReadOnlyList<IReadOnlyPlayer> players = room != null && room.State == SessionState.Connected
                    ? room.Players
                    : null;

                RemoveMissingPlayers(players);
                if (players != null)
                {
                    foreach (IReadOnlyPlayer player in players)
                    {
                        if (!_template.ShouldShowPlayer(player))
                        {
                            continue;
                        }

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
                foreach (string id in _items.Keys.ToArray())
                {
                    if (players == null || !players.Any(p => p.Id == id && _template.ShouldShowPlayer(p)))
                    {
                        JU_UIListPlayerItemBase item = _items[id];
                        _items.Remove(id);

                        if (item != null)
                        {
                            item.gameObject.SetActive(false);
                            Destroy(item.gameObject);
                        }
                    }
                }
            }
        }

        private bool _isListItem;
        private ListPlayersManager _listManager;
        private readonly List<Predicate<IReadOnlyPlayer>> _showPlayerRules = new();

        /// <summary>
        /// Room player displayed by this item.
        /// </summary>
        public IReadOnlyPlayer Player { get; private set; }

        /// <summary>
        /// Whether this component is a cloned list item rather than the template.
        /// </summary>
        protected bool IsListItem => _isListItem;

        /// <summary>
        /// Adds a rule to the template. A player is shown only when all rules accept it.
        /// </summary>
        public void SubscribeRuleToShowPlayer(Predicate<IReadOnlyPlayer> rule)
        {
            if (rule == null)
            {
                throw new ArgumentNullException(nameof(rule));
            }

            _showPlayerRules.Add(rule);
            RefreshPlayerList();
        }

        /// <summary>
        /// Removes a previously registered rule from the template.
        /// </summary>
        public void UnsubscribeRuleToShowPlayer(Predicate<IReadOnlyPlayer> rule)
        {
            if (rule == null)
            {
                throw new ArgumentNullException(nameof(rule));
            }

            _showPlayerRules.Remove(rule);
            RefreshPlayerList();
        }

        /// <summary>
        /// Reevaluates the template's rules when their external state changes.
        /// </summary>
        public void RefreshPlayerList()
        {
            if (_listManager != null)
            {
                _listManager.Refresh();
            }
        }

        private bool ShouldShowPlayer(IReadOnlyPlayer player)
        {
            foreach (var rule in _showPlayerRules)
            {
                if (!rule(player))
                {
                    return false;
                }
            }
            return true;
        }

        protected virtual void Start()
        {
            if (_isListItem)
            {
                return;
            }

            Debug.Assert(transform.parent, $"The {name} template must be a child of the list container.");

            gameObject.SetActive(false);
            _listManager = transform.parent.gameObject.AddComponent<ListPlayersManager>();
            _listManager.Setup(this);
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
