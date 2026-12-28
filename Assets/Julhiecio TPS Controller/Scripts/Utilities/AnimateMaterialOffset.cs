using UnityEngine;

namespace JUTPS.Utility
{
    [AddComponentMenu("JU TPS/Utilities/Animate Material Offset")]
    [DisallowMultipleComponent]
    public partial class AnimateMaterialOffset : MonoBehaviour
    {
        [Header("Target")]
        [UnityEngine.Serialization.FormerlySerializedAs("materialIndex")]
        public int MaterialIndex = 0;
        [Tooltip("Empty uses _MainTex or _BaseMap.")]
        [UnityEngine.Serialization.FormerlySerializedAs("texturePropertyName")]
        public string TexturePropertyName = "";

        [Header("Animation")]
        [UnityEngine.Serialization.FormerlySerializedAs("speed")]
        public Vector2 Speed = new Vector2(1f, 0f);
        [UnityEngine.Serialization.FormerlySerializedAs("playOnStart")]
        public bool EnableAutoPlay = true;
        [UnityEngine.Serialization.FormerlySerializedAs("subtract")]
        public bool UseInvertedDirection = false;

#if UNITY_6000_5_OR_NEWER
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        private static readonly string[] DefaultTextureProperties = new string[] { "_MainTex", "_BaseMap" };

        private Material RuntimeMaterial;
        private Vector2 CurrentOffset = Vector2.zero;

        public bool IsPlaying { get; private set; }

        private void Start()
        {
            SetupMaterial();
        }

        private void Update()
        {
            MoveOffset();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (MaterialIndex < 0)
            {
                MaterialIndex = 0;
            }
        }
#endif

        #region OFFSET ANIMATION
        public void Play()
        {
            if (!enabled) return;

            IsPlaying = true;
        }

        public void Stop()
        {
            IsPlaying = false;
        }

        public void Toggle()
        {
            IsPlaying = !IsPlaying;
        }

        public void SetSpeed(Vector2 newSpeed)
        {
            Speed = newSpeed;
        }

        public void ResetOffset()
        {
            CurrentOffset = Vector2.zero;
            if (RuntimeMaterial != null)
            {
                RuntimeMaterial.SetTextureOffset(TexturePropertyName, CurrentOffset);
            }
        }

        private void MoveOffset()
        {
            if (!IsPlaying || RuntimeMaterial == null) return;

            float direction = UseInvertedDirection ? -1f : 1f;
            CurrentOffset += Speed * Time.deltaTime * direction;
            RuntimeMaterial.SetTextureOffset(TexturePropertyName, CurrentOffset);
        }
        #endregion

        #region SETUP
        private void SetupMaterial()
        {
            Renderer targetRenderer = GetComponent<Renderer>();
            if (targetRenderer == null)
            {
                enabled = false;
                return;
            }

            Material[] materials = targetRenderer.materials;
            if (materials == null || materials.Length == 0)
            {
                enabled = false;
                return;
            }

            MaterialIndex = Mathf.Clamp(MaterialIndex, 0, materials.Length - 1);
            RuntimeMaterial = materials[MaterialIndex];

            TexturePropertyName = FindTextureProperty(TexturePropertyName, RuntimeMaterial);
            if (string.IsNullOrEmpty(TexturePropertyName))
            {
                enabled = false;
                return;
            }

            CurrentOffset = RuntimeMaterial.GetTextureOffset(TexturePropertyName);

            if (EnableAutoPlay)
            {
                Play();
            }
        }

        private string FindTextureProperty(string propertyName, Material material)
        {
            if (material == null) return string.Empty;

            if (!string.IsNullOrEmpty(propertyName))
            {
                if (material.HasProperty(propertyName)) return propertyName;

                if (propertyName.EndsWith("_ST"))
                {
                    string propertyNameWithoutSuffix = propertyName.Substring(0, propertyName.Length - 3);
                    if (material.HasProperty(propertyNameWithoutSuffix)) return propertyNameWithoutSuffix;
                }
            }

            foreach (string defaultProperty in DefaultTextureProperties)
            {
                if (material.HasProperty(defaultProperty)) return defaultProperty;
            }

            return string.Empty;
        }
        #endregion
    }
}
