using UnityEngine;

namespace JU.SaveLoad
{
    /// <summary>
    /// Save Modes.
    /// </summary>
    public enum SaveLoadModes
    {
        /// <summary>
        /// Save the data into a specific scene.
        /// </summary>
        Scene,

        /// <summary>
        /// Save the data to be avaliable on any scene.
        /// </summary>
        Global
    }

    /// <summary>
    /// Specify the save mode used by save load components of this gameObjects or child components.
    /// </summary>
    [AddComponentMenu("JU/Save Load/JU Save Load Mode")]
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
#endif
    public partial class JUSaveLoadModeComponent : MonoBehaviour
    {
        private static JUSaveLoadModeComponent _instance;

        /// <summary>
        /// The save mode for the gameObject.
        /// </summary>
        public SaveLoadModes Mode;

        /// <summary>
        /// Return the instance, if have.
        /// </summary>
        public static JUSaveLoadModeComponent Instance
        {
            get
            {
                if (!_instance)
#if UNITY_2022_2_OR_NEWER
                    _instance = FindAnyObjectByType<JUSaveLoadModeComponent>();
#else
                    _instance = FindObjectOfType<JUSaveLoadModeComponent>();
#endif

                return _instance;
            }
        }

        private void Awake()
        {
            if (_instance && _instance != this)
            {
                Destroy(this);
                return;
            }

            _instance = this;
        }
    }
}