using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace JU.TPS.Netcode
{
    /// <summary>
    /// Lobby screen that validates the player name and loads the game scene to create or join a random room.
    /// </summary>
    public class JUNetcodeStartRandomRoom : MonoBehaviour
    {
        /// <summary>
        /// Player appearance offered by the menu.
        /// </summary>
        [System.Serializable]
        public struct Player
        {
            /// <summary>
            /// Display name of the player appearance.
            /// </summary>
            public string Name;

            /// <summary>
            /// Network prefab used for this appearance.
            /// </summary>
            public NetworkObject Prefab;
        }

        [SerializeField]
        private Player[] _players;

        [Header("Lobby Settings")]
        [Tooltip("Name of the scene loaded when the match starts.")]
        [SerializeField]
        private string _gameScene;

        [Tooltip("Maximum number of players allowed in the room.")]

        [Range(2, 100)]
        [SerializeField]
        private int _maxPlayers;

        [Header("UI")]
        [Tooltip("Input field where the player types their name.")]
        [SerializeField]
        private InputField _playerNameText;

        [Tooltip("Button that switches to the next player.")]
        [SerializeField]
        private Button _nextPlayerButton;

        [Tooltip("Button that switches to the previous player.")]
        [SerializeField]
        private Button _previousPlayerButton;

        [Tooltip("Label that displays the player's name.")]
        [SerializeField]
        private Text _playerNameTextLabel;

        [Tooltip("Button that starts the matchmaking.")]
        [SerializeField]
        private Button _startButton;

        [Tooltip("Text used to display warnings to the player.")]
        [SerializeField]
        private Text _warningText;

        /// <summary>
        /// Index of the selected player appearance.
        /// </summary>
        public int SelectedPlayerIndex { get; set; }

        /// <summary>
        /// Name entered for the local player.
        /// </summary>
        public string PlayerName
        {
            get => _playerNameText.text.Trim();
        }

        /// <summary>
        /// Whether the name entered for the local player is nonempty.
        /// </summary>
        public bool PlayerHasValidName
        {
            get => string.IsNullOrEmpty(PlayerName) == false;
        }

        /// <summary>
        /// Maximum player count for the random match.
        /// </summary>
        public int MaxPlayers
        {
            get => _maxPlayers;
        }

        private void Reset()
        {
            _maxPlayers = 2;
        }

        private void Awake()
        {
            _warningText.text = string.Empty;
            _startButton.onClick.AddListener(OnClickStartButton);

            UpdateSelectedPlayer();

            if (_nextPlayerButton != null)
            {
                _nextPlayerButton.onClick.AddListener(() =>
                {
                    SelectedPlayerIndex += 1;
                    if (SelectedPlayerIndex >= _players.Length)
                    {
                        SelectedPlayerIndex = 0;
                    }
                    UpdateSelectedPlayer();
                });
            }

            if (_previousPlayerButton != null)
            {
                _previousPlayerButton.onClick.AddListener(() =>
                {
                    SelectedPlayerIndex -= 1;
                    if (SelectedPlayerIndex < 0)
                    {
                        SelectedPlayerIndex = _players.Length - 1;
                    }
                    UpdateSelectedPlayer();
                });
            }
        }

        private async void Start()
        {
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
            {
                try
                {
                    // A unique profile gives each running instance its own anonymous player ID,
                    // otherwise instances on the same machine share the cached identity.
                    InitializationOptions options = new InitializationOptions().SetProfile(Guid.NewGuid().ToString("N").Substring(0, 30));
                    await UnityServices.InitializeAsync(options);
                }
                catch (ServicesCreationException e)
                {
                    Debug.LogError($"Unity service initialization error: {e.Message}");
                    throw;
                }
            }

            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                return;
            }

            if (AuthenticationService.Instance.IsSignedIn == false)
            {
                try
                {
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }
                catch (AuthenticationException e)
                {
                    Debug.LogError($"Anonymous authentication error: {e.Message}");
                    throw;
                }
            }

            if (AuthenticationService.Instance.IsSignedIn == false)
            {
                return;
            }
        }

        private void Update()
        {

        }

        private void OnClickStartButton()
        {
            if (_playerNameText.text.Trim().Length == 0)
            {
                ShowWarning("Player name cannot be empty.");
                return;
            }

            if (JUNetcodeSimpleMatchManager.CanCreateOrJoinMatch == false)
            {
                ShowWarning("Cannot create or join a random room.\n Check your network connection or try again later. Also check if you have your unity's services configured on project settings.");
                return;
            }

            _warningText.text = string.Empty;
            _startButton.interactable = false;
            CreateOrJoinRandomRoom();
        }

        private async void CreateOrJoinRandomRoom()
        {
            JUNetcodeSimpleMatchManager.StartMatchSettings = new JUNetcodeSimpleMatchManager.MatchSettings(
                sessionName: null, // Will be generated automatically by the match manager.
                playerName: PlayerName,
                maxPlayers: MaxPlayers,
                mapName: "Map 1",
                startScene: _gameScene,
                playerPrefab: _players[SelectedPlayerIndex].Prefab
            );

            try
            {
                await JUNetcodeSimpleMatchManager.CreateOrJoinRoom(anonymousRoom: true);

                NetworkManager networkManager = NetworkManager.Singleton;

                // The multiplayer session starts the NetworkManager (host or client) by itself.
                while (networkManager.IsListening == false)
                {
                    await Task.Yield();
                }

                // Only the host loads the scene; clients are synchronized by Netcode once connected.
                if (networkManager.IsServer == true)
                {
                    SceneEventProgressStatus status = networkManager.SceneManager.LoadScene(_gameScene, LoadSceneMode.Single);
                    if (status != SceneEventProgressStatus.Started)
                    {
                        Debug.LogError($"Failed to start loading scene {_gameScene}. Error status: {status}");
                    }
                }
            }
            catch (LobbyServiceException e)
            {
                _startButton.interactable = true;
                _warningText.text = $"Error creating or joining room: {e.ErrorCode} {e.Message}";
            }
            catch (Exception e)
            {
                _startButton.interactable = true;
                _warningText.text = $"Error creating or joining room: {e.Message}";
                return;
            }
        }

        private void ShowWarning(string message)
        {
            if (_warningText != null)
            {
                _warningText.text = message;
            }
        }

        private void UpdateSelectedPlayer()
        {
            if (_playerNameTextLabel != null)
            {
                _playerNameTextLabel.text = _players[SelectedPlayerIndex].Name;
            }
        }
    }
}

