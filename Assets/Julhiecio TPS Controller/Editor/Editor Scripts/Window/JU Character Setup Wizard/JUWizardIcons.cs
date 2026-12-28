#if UNITY_EDITOR

using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    public static class JUWizardIcons
    {
        public const string CharacterSetupTab = "Avatar Icon";
        public const string SetupRagdollTab = "Rigidbody Icon";
        public const string AINPCSetupTab = "NavMeshAgent Icon";
        public const string ItemLoaderTab = "Prefab Icon";
        public const string ItemAlignmentTab = "Transform Icon";

        public const string ReadSettingsFromCharacter = "Avatar Icon";
        public const string ResetToDefaults = "Refresh";
        public const string SaveProfile = "SaveActive";
        public const string SaveAsNewProfile = "SaveAs";
        public const string SetupHitboxes = "BoxCollider Icon";
        public const string RebuildAimRotationCenter = "RotateTool";
        public const string EditVariables = "editicon.sml";
        public const string ReadItemsFromCharacter = "Prefab Icon";
        public const string EditHandItems = "editicon.sml";

        public const string ItemSetupTab = "Prefab Icon";
        public const string IKPositionsTab = "AvatarMask Icon";
        public const string ReloadAnimationTab = "AnimationClip Icon";
        public const string BatchSetupTab = "Folder Icon";

        public const string ReadSettingsFromItem = "Prefab Icon";
        public const string CreatePoint = "Toolbar Plus";
        public const string FrameItem = "ViewToolZoom";

        public const string VehicleSetupTab = "Rigidbody Icon";
        public const string WheelsTab = "WheelCollider Icon";
        public const string DriverIKTab = "Avatar Icon";
        public const string AbilitiesTab = "ParticleSystem Icon";
        public const string AIVehicleSetupTab = "NavMeshAgent Icon";

        public const string ReadSettingsFromVehicle = "Rigidbody Icon";
        public const string RemoveWheel = "Toolbar Minus";
        public const string DetectSteeringAxis = "RotateTool";

        private static readonly MethodInfo LoadIconMethod = typeof(EditorGUIUtility).GetMethod("LoadIcon", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(string) }, null);
        private static readonly Dictionary<string, Texture> LoadedIcons = new Dictionary<string, Texture>();

        public static GUIContent Content(string iconName, string text, string tooltip = null)
        {
            Texture icon = Load(iconName);
            return new GUIContent(icon != null ? " " + text : text, icon, tooltip);
        }

        public static Texture Load(string iconName)
        {
            if (LoadedIcons.TryGetValue(iconName, out Texture icon) && icon != null) return icon;

            if (LoadIconMethod != null) icon = LoadIconMethod.Invoke(null, new object[] { iconName }) as Texture;
            if (icon == null && EditorGUIUtility.isProSkin) icon = EditorGUIUtility.FindTexture("d_" + iconName);
            if (icon == null) icon = EditorGUIUtility.FindTexture(iconName);

            LoadedIcons[iconName] = icon;
            return icon;
        }
    }
}

#endif
