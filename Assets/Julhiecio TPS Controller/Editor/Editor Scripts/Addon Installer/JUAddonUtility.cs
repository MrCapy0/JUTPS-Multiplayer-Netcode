#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine.Rendering;

namespace JUTPSEditor.JUAddonInstallationWizard
{
    public enum JUAddonState { NotInstalled, Installed, UpdateAvailable, PackageMissing }

    [InitializeOnLoad]
    public static class JUAddonUtility
    {
        private const string ImportedVersionPrefsKey = "JUTPS_ImportedAddonVersion_";

        public static bool IsUsingURP => GraphicsSettings.currentRenderPipeline && GraphicsSettings.currentRenderPipeline.GetType().Name.Contains("Universal");

        static JUAddonUtility()
        {
            AssetDatabase.importPackageCompleted += SaveImportedVersion;
        }

        #region SEARCH
        public static List<JUAddonProfile> FindAllAddons()
        {
            List<JUAddonProfile> addons = new List<JUAddonProfile>();

            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(JUAddonProfile)))
            {
                JUAddonProfile addon = AssetDatabase.LoadAssetAtPath<JUAddonProfile>(AssetDatabase.GUIDToAssetPath(guid));
                if (addon) addons.Add(addon);
            }

            addons.Sort((first, second) => string.Compare(first.AddonName, second.AddonName, StringComparison.OrdinalIgnoreCase));
            return addons;
        }
        #endregion

        #region STATE
        public static JUAddonState GetState(JUAddonProfile addon)
        {
            if (!addon.Package) return JUAddonState.PackageMissing;

            string importedVersion = EditorPrefs.GetString(GetImportedVersionKey(addon), string.Empty);
            bool hasImportRecord = !string.IsNullOrEmpty(importedVersion);
            bool isInstalled = string.IsNullOrEmpty(addon.InstalledMarkerGuid) ? hasImportRecord : IsMarkerInProject(addon.InstalledMarkerGuid);

            if (!isInstalled) return JUAddonState.NotInstalled;
            if (hasImportRecord && IsNewerVersion(addon.Version, importedVersion)) return JUAddonState.UpdateAvailable;

            return JUAddonState.Installed;
        }

        public static bool IsRecommended(JUAddonProfile addon)
        {
            return addon.RecommendWhenUsingURP && IsUsingURP;
        }

        private static bool IsMarkerInProject(string markerGuid)
        {
            string markerPath = AssetDatabase.GUIDToAssetPath(markerGuid);
            return !string.IsNullOrEmpty(markerPath) && (File.Exists(markerPath) || Directory.Exists(markerPath));
        }

        private static bool IsNewerVersion(string availableVersion, string importedVersion)
        {
            if (Version.TryParse(availableVersion, out Version available) && Version.TryParse(importedVersion, out Version imported))
            {
                return available > imported;
            }

            return availableVersion != importedVersion;
        }
        #endregion

        #region IMPORT
        public static void ImportAddon(JUAddonProfile addon)
        {
            if (!addon.Package) return;

            AssetDatabase.ImportPackage(AssetDatabase.GetAssetPath(addon.Package), interactive: true);
        }

        private static void SaveImportedVersion(string packageName)
        {
            foreach (JUAddonProfile addon in FindAllAddons())
            {
                if (addon.Package && addon.Package.name == packageName)
                {
                    EditorPrefs.SetString(GetImportedVersionKey(addon), addon.Version);
                }
            }
        }

        private static string GetImportedVersionKey(JUAddonProfile addon)
        {
            string addonGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(addon));
            return ImportedVersionPrefsKey + PlayerSettings.productGUID + "_" + addonGuid;
        }
        #endregion
    }
}

#endif
