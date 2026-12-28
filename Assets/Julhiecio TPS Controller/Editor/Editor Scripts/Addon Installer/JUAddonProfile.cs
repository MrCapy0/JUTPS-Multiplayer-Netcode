#if UNITY_EDITOR

using UnityEditor;
using UnityEngine;

namespace JUTPSEditor.JUAddonInstallationWizard
{
    public enum JUAddonCategory { Default, External }

    [CreateAssetMenu(fileName = "New Addon Profile", menuName = "JU TPS/Addon Profile")]
    public class JUAddonProfile : ScriptableObject
    {
        [Header("Addon")]
        public string AddonName = "New Addon";
        public string Version = "1.0";
        public JUAddonCategory Category;
        public Texture2D Cover;
        [TextArea(2, 4)] public string Description;
        [TextArea(3, 8)] public string Changelog;
        public bool RecommendWhenUsingURP;

        [Header("Package")]
        public DefaultAsset Package;

        // GUID of any asset that comes inside the package.
        public string InstalledMarkerGuid;
    }
}

#endif
