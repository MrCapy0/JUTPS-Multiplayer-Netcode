
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
#endif

namespace JUTPSEditor.Utility
{
    public static class JU_SaveTransformInRuntime
    {
#if UNITY_EDITOR
        private const string Prefix = "JU_SaveTransformInRuntime.";
        private const string ScenePathKey = Prefix + "ScenePath";
        private const string SceneNameKey = Prefix + "SceneName";
        private const string HierarchyKey = Prefix + "Hierarchy";
        private const string PositionKey = Prefix + "Position";
        private const string RotationKey = Prefix + "Rotation";
        private const string ScaleKey = Prefix + "Scale";

        static JU_SaveTransformInRuntime()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }
#endif

        /// <summary>
        /// Saves the local transform to restore after exiting Play Mode.
        /// </summary>
        public static void SaveTransform(Transform target)
        {
#if UNITY_EDITOR
            if (target == null || !EditorApplication.isPlaying)
                return;

            List<int> hierarchy = new List<int>();
            Transform current = target;

            while (current != null)
            {
                hierarchy.Insert(0, current.GetSiblingIndex());
                current = current.parent;
            }

            EditorPrefs.SetString(ScenePathKey, target.gameObject.scene.path);
            EditorPrefs.SetString(SceneNameKey, target.gameObject.scene.name);
            EditorPrefs.SetString(HierarchyKey, JsonUtility.ToJson(new IntArrayData(hierarchy.ToArray())));
            EditorPrefs.SetString(PositionKey, JsonUtility.ToJson(new Vector3Data(target.localPosition)));
            EditorPrefs.SetString(RotationKey, JsonUtility.ToJson(new QuaternionData(target.localRotation)));
            EditorPrefs.SetString(ScaleKey, JsonUtility.ToJson(new Vector3Data(target.localScale)));
#endif
        }

#if UNITY_EDITOR
        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode && EditorPrefs.HasKey(HierarchyKey))
                EditorApplication.delayCall += RestoreTransform;
        }

        private static void RestoreTransform()
        {
            string scenePath = EditorPrefs.GetString(ScenePathKey);
            string sceneName = EditorPrefs.GetString(SceneNameKey);

            int[] hierarchy = JsonUtility.FromJson<IntArrayData>(EditorPrefs.GetString(HierarchyKey)).values;

            Vector3 position = JsonUtility.FromJson<Vector3Data>(EditorPrefs.GetString(PositionKey)).ToVector3();
            Quaternion rotation = JsonUtility.FromJson<QuaternionData>(EditorPrefs.GetString(RotationKey)).ToQuaternion();
            Vector3 scale = JsonUtility.FromJson<Vector3Data>(EditorPrefs.GetString(ScaleKey)).ToVector3();

            ClearSavedData();

            Scene scene = default;

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene loadedScene = SceneManager.GetSceneAt(i);

                if ((!string.IsNullOrEmpty(scenePath) && loadedScene.path == scenePath) ||
                    (string.IsNullOrEmpty(scenePath) && loadedScene.name == sceneName))
                {
                    scene = loadedScene;
                    break;
                }
            }

            if (!scene.IsValid() || !scene.isLoaded || hierarchy == null || hierarchy.Length == 0)
            {
                Debug.LogWarning("JU_SaveTransformInRuntime: Scene or hierarchy could not be found.");
                return;
            }

            GameObject[] roots = scene.GetRootGameObjects();

            if (hierarchy[0] < 0 || hierarchy[0] >= roots.Length)
                return;

            Transform target = roots[hierarchy[0]].transform;

            for (int i = 1; i < hierarchy.Length; i++)
            {
                int index = hierarchy[i];

                if (index < 0 || index >= target.childCount)
                {
                    Debug.LogWarning("JU_SaveTransformInRuntime: Target Transform could not be found.");
                    return;
                }

                target = target.GetChild(index);
            }

            Undo.RecordObject(target, "Restore Transform");

            target.localPosition = position;
            target.localRotation = rotation;
            target.localScale = scale;
        }

        private static void ClearSavedData()
        {
            EditorPrefs.DeleteKey(ScenePathKey);
            EditorPrefs.DeleteKey(SceneNameKey);
            EditorPrefs.DeleteKey(HierarchyKey);
            EditorPrefs.DeleteKey(PositionKey);
            EditorPrefs.DeleteKey(RotationKey);
            EditorPrefs.DeleteKey(ScaleKey);
        }

        [System.Serializable]
        private struct IntArrayData
        {
            public int[] values;

            public IntArrayData(int[] values)
            {
                this.values = values;
            }
        }

        [System.Serializable]
        private struct Vector3Data
        {
            public float x, y, z;

            public Vector3Data(Vector3 value)
            {
                x = value.x;
                y = value.y;
                z = value.z;
            }

            public Vector3 ToVector3() => new Vector3(x, y, z);
        }

        [System.Serializable]
        private struct QuaternionData
        {
            public float x, y, z, w;

            public QuaternionData(Quaternion value)
            {
                x = value.x;
                y = value.y;
                z = value.z;
                w = value.w;
            }

            public Quaternion ToQuaternion() => new Quaternion(x, y, z, w);
        }
#endif
    }
}
