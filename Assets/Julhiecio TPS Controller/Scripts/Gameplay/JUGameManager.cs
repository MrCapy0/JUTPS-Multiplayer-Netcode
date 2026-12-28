using JUTPS.JUInputSystem;
using UnityEngine;
using UnityEngine.Events;

namespace JUTPS
{
	/// <summary>
	/// Stores informations about player and platform input system.
	/// </summary>
	[AddComponentMenu("JU TPS/Gameplay/Game/Game Manager")]
#if UNITY_6000_5_OR_NEWER
	[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
#endif
	public partial class JUGameManager : MonoBehaviour
	{
		private static JUCharacterController _playerController;

		[SerializeField] private bool _simulateMobileDevice;

		[Header("Weapons")]
		// Off: the bullets left in the magazine are thrown away with it. Each weapon can override it in the Reload Mode.
		public bool KeepMagazineBulletsOnReload;

		/// <summary>
		/// The player controll instance.
		/// If null, will try find and return a <see cref="JUCharacterController"/> with tag "Player".
		/// </summary>
		public static JUCharacterController PlayerController
		{
			get
			{
				if (!_playerController)
				{
					GameObject playerObject = GameObject.FindWithTag("Player");

					if (playerObject)
					{
						_playerController = playerObject.GetComponent<JUCharacterController>();

						if (_playerController)
						{
							OnPlayerChanged?.Invoke(_playerController.gameObject);
						}
					}
				}

				return _playerController;
			}
			set
			{
				if (_playerController != value)
				{
					_playerController = value;
					OnPlayerChanged?.Invoke(value ? value.gameObject : null);
				}

				_playerController = value;
			}
		}

		// The player can also be a character without a JU Character Controller.
		public static GameObject PlayerObject
		{
			get => PlayerController ? _playerController.gameObject : GameObject.FindWithTag("Player");
		}

		/// <summary>
		/// The main instance.
		/// </summary>
		public static JUGameManager Instance { get; private set; }

		/// <summary>
		/// Return true if is using touch inputs.
		/// </summary>
		public static bool IsMobileControls => JUPlatform.IsMobileControls;

		public static event UnityAction<GameObject> OnPlayerChanged;

		private void Awake()
		{
			if (Instance && Instance != this)
			{
				Destroy(this);
				return;
			}

			Instance = this;
#if UNITY_ANDROID && !UNITY_EDITOR
			_simulateMobileDevice = SystemInfo.deviceType == DeviceType.Handheld;
#endif

#if !UNITY_EDITOR
            if (SystemInfo.deviceModel.Contains("iPad"))
            {
                _simulateMobileDevice = true;
            }
            else if (SystemInfo.deviceModel.Contains("iPhone"))
            {
                _simulateMobileDevice = true;
            }
            if (Application.platform == RuntimePlatform.IPhonePlayer)
            {
                _simulateMobileDevice = true;
            }
#endif

			JUPlatform.IsMobileControls = _simulateMobileDevice;
		}

		private void Update()
		{
			JUPlatform.IsMobileControls = _simulateMobileDevice;

		}

		private void OnDestroy()
		{
			PlayerController = null;
		}
	}
}