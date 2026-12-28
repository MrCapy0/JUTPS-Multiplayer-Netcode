#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPS.FPSAnimation;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    public static class JUFPSAnimationAssetUtility
    {
        private const string AssetsFolder = "Assets/Julhiecio TPS Controller/Animations/FPS Animations";

        // Returns null when the user cancels.
        public static T SaveNewAsset<T>(T asset, string title, string defaultName, string subfolder) where T : ScriptableObject
        {
            string folder = AssetsFolder + "/" + subfolder;
            if (!AssetDatabase.IsValidFolder(folder)) folder = "Assets";

            string path = EditorUtility.SaveFilePanelInProject(title, defaultName, "asset", "", folder);

            if (string.IsNullOrEmpty(path))
            {
                Object.DestroyImmediate(asset);
                return null;
            }

            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(asset);
            return asset;
        }

        public static JUFPSAnimationSet LoadDefaultUnarmedSet()
        {
            return AssetDatabase.LoadAssetAtPath<JUFPSAnimationSet>(AssetsFolder + "/Unarmed.asset");
        }

        public static JUFPSAnimation CreateEditableCopy(JUFPSAnimation animation)
        {
            JUFPSAnimation copy = Object.Instantiate(animation);
            copy.name = animation.name;
            copy.hideFlags = HideFlags.DontSave;
            return copy;
        }

        public static bool HasChanges(JUFPSAnimation editedAnimation, JUFPSAnimation animation)
        {
            if (!editedAnimation) return false;

            return !animation || JsonUtility.ToJson(editedAnimation) != JsonUtility.ToJson(animation);
        }

        public static void SaveChanges(JUFPSAnimation editedAnimation, JUFPSAnimation animation)
        {
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(editedAnimation), animation);
            EditorUtility.SetDirty(animation);
            AssetDatabase.SaveAssetIfDirty(animation);
        }

        public static List<(string Name, JUFPSAnimation Animation)> GetAnimations(JUFPSAnimationSet animationSet)
        {
            List<(string Name, JUFPSAnimation Animation)> animations = new List<(string Name, JUFPSAnimation Animation)>();
            if (!animationSet) return animations;

            AddAnimation(animations, "Idle", animationSet.Idle);
            AddAnimation(animations, "Run", animationSet.Run);
            AddAnimation(animations, "Equip", animationSet.Equip);

            for (int i = 0; i < animationSet.Attacks.Count; i++)
            {
                AddAnimation(animations, "Attack " + (i + 1), animationSet.Attacks[i]);
            }

            return animations;
        }

        public static bool IsAttack(JUFPSAnimationSet animationSet, JUFPSAnimation animation)
        {
            return animationSet && animationSet.Attacks.Contains(animation);
        }

        private static void AddAnimation(List<(string Name, JUFPSAnimation Animation)> animations, string name, JUFPSAnimation animation)
        {
            if (animation) animations.Add((name, animation));
        }
    }
}

#endif
