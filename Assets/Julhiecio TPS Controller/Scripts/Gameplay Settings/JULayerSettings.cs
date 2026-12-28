using UnityEngine;

namespace JUTPS.GameSettings
{
    // Only loaded from a Resources folder and with this exact file name. Without the asset the default layers are used.
    [CreateAssetMenu(fileName = "JU Layer Settings", menuName = "JU TPS/Layer Settings")]
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
#endif
    public partial class JULayerSettings : ScriptableObject
    {
        [Range(0, 31)] public int CharacterLayer = 9;
        [Range(0, 31)] public int BonesLayer = 15;
        [Range(0, 31)] public int ItemLayer = 14;

        private static JULayerSettings CachedSettings;

        public static int Character => Settings.CharacterLayer;
        public static int Bones => Settings.BonesLayer;
        public static int Item => Settings.ItemLayer;

        private static JULayerSettings Settings
        {
            get
            {
                if (CachedSettings == null) CachedSettings = Resources.Load<JULayerSettings>("JU Layer Settings");
                if (CachedSettings == null) CachedSettings = CreateInstance<JULayerSettings>();

                return CachedSettings;
            }
        }
    }
}
